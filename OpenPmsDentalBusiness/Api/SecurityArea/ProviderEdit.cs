// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.7): a provider as Edit Provider and Student Edit save them, as one request (saveProvider): the provider, their numbers, clinics and
// supplemental IDs and the user of a student or an instructor, and of that only what was changed. Somebody else's change of the same part stops the save; of another part it stays.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	///<summary>Where a provider works, as the window has it: every clinic, none, or these, those that its list does not show left out.</summary>
	public sealed class ProviderClinicChoice {
		public bool IsAll { get; }
		public IReadOnlyCollection<long> ClinicNums { get; }

		public ProviderClinicChoice(bool isAll,IEnumerable<long> enumerableClinicNums) {
			IsAll=isAll;
			ClinicNums=isAll ? new HashSet<long>() : new HashSet<long>(enumerableClinicNums);
		}

		public bool IsSameAs(ProviderClinicChoice providerClinicChoice) {
			return IsAll==providerClinicChoice.IsAll && ((HashSet<long>)ClinicNums).SetEquals(providerClinicChoice.ClinicNums);
		}
	}

	///<summary>What a provider's window has beside the row itself. A part that the window does not show is null.</summary>
	public sealed class ProviderEditRows {
		///<summary>The default numbers (ClinicNum 0) and those of the clinics.</summary>
		public List<ProviderClinic>? ProviderClinics { get; set; }
		public ProviderClinicChoice? ClinicChoice { get; set; }
		public List<ProviderIdent>? Idents { get; set; }
		///<summary>Of a student or an instructor whose user the window shows.</summary>
		public string? UserName { get; set; }

		public ProviderEditRows Copy() {
			return new ProviderEditRows { ProviderClinics=ProviderClinics?.ConvertAll(x => x.Copy()),ClinicChoice=ClinicChoice,Idents=Idents?.ConvertAll(x => x.Copy()),UserName=UserName };
		}
	}

	public static class ProviderEdit {
		public const string REASON_DEFAULT_BILLING="default_billing_provider";
		public const string REASON_CLINIC_BILLING="clinic_billing_provider";
		public const string REASON_ABBR="abbr_in_use";
		public const string REASON_SCHEDULE="future_schedule";
		private const string WHAT="provider";
		///<summary>What was sent of a new provider while its answer never came, by the window.</summary>
		private static readonly ConditionalWeakTable<object,SentNew> _conditionalWeakTableSent=new ConditionalWeakTable<object,SentNew>();

		private sealed class SentNew {
			public string Body="";
			public Provider Provider=new Provider();
			public ProviderEditRows Rows=new ProviderEditRows();
			public string PasswordHash="";
			///<summary>The API's answer, once there is one.</summary>
			public ProviderSaved? ProviderSaved;
		}

		///<summary>The provider whose place a new one takes who is to have this ItemOrder (Provider Setup gives a new one that of the provider selected): the first one there or after it; 0 for the
		///last place.</summary>
		public static long GetInsertBefore(IEnumerable<Provider> enumerableProviders,int itemOrder) {
			return enumerableProviders.Where(x => x.ItemOrder>=itemOrder).OrderBy(x => x.ItemOrder).ThenBy(x => x.ProvNum).FirstOrDefault()?.ProvNum??0;
		}

		///<summary>Saves the provider. saved: the window, by which a save that got no answer is sent again. providerOld, rowsOld: as the window opened. userodPassword: a password that was typed or
		///made for the user, with IsPasswordResetRequired of a start password, and their UserNum when they are stored; null for none. provNumInsertBefore: for a new provider, GetInsertBefore; 0 in a dental school. listConfirmed: the
		///questions that the window asked before, answered yes; it gets those asked here too. funcConfirm: asks one that the API asks; a No throws ApiConfirmDeclinedException, with nothing saved.
		///provider gets its number. Null when nothing was changed and nothing was sent. A new provider whose first save got no answer, and who was changed since, their user's password too, is first
		///looked for and then changed, as a new user is (UserEdit.Save).</summary>
		public static ProviderSaved? Save(object saved,Provider provider,Provider providerOld,ProviderEditRows rows,ProviderEditRows rowsOld,Userod? userodPassword,long provNumInsertBefore,
			List<string> listConfirmed,Func<ApiException,bool> funcConfirm)
		{
			if(provider.ProvNum!=0) {
				return Send(saved,provider,providerOld,rows,rowsOld,userodPassword,0,listConfirmed,funcConfirm);
			}
			string body=MakeBody(provider,providerOld,rows,rowsOld,userodPassword,provNumInsertBefore,true).ToJsonString()+" "+string.Join(",",listConfirmed.Distinct());
			if(_conditionalWeakTableSent.TryGetValue(saved,out SentNew? sentNew) && sentNew.ProviderSaved==null && sentNew.Body!=body) {
				try {
					sentNew.ProviderSaved=SecurityCalls.FinishKept<ProviderSaved>(saved,ApiOperations.SaveProvider,new JsonObject())?.Value;
				}
				catch(ApiException ex) when(SecurityCalls.IsRefusedForGood(ex)) {
					ApiLog.Write("MA-ROUTE-SECURITY: a new provider sent before was not made: "+ex.ToLogLine());
				}
			}
			if(sentNew?.ProviderSaved!=null) {
				sentNew.Provider.ProvNum=sentNew.ProviderSaved.ProvNum;
				Provider providerChanged=provider.Copy();
				providerChanged.ProvNum=sentNew.ProviderSaved.ProvNum;
				ProviderSaved? providerSavedChange;
				try {
					providerSavedChange=Send(saved,providerChanged,sentNew.Provider,rows,sentNew.Rows,userodPassword?.Password==sentNew.PasswordHash ? null : userodPassword,0,listConfirmed,funcConfirm);
				}
				catch(ApiException ex) when(SecurityCalls.IsRefusedForGood(ex)) {//the provider is there all the same
					throw new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,(sentNew.PasswordHash=="" || DomainLogin.IsWindowsAccountsOnly
						? Lans.g("SecurityAreaL","The provider was added with what you entered first. What you changed since is not saved:")
						: Lans.g("SecurityAreaL","The provider was added with what you entered first, the password too. What you changed since is not saved:"))
						+" "+(ex.UserDetail!="" ? ex.UserDetail : ex.Message),ex.RetryAfterSeconds,ex);
				}
				provider.ProvNum=providerChanged.ProvNum;
				_conditionalWeakTableSent.Remove(saved);
				return providerSavedChange??sentNew.ProviderSaved;
			}
			_conditionalWeakTableSent.AddOrUpdate(saved,new SentNew { Body=body,Provider=provider.Copy(),Rows=rows.Copy(),PasswordHash=userodPassword?.Password??"" });
			try {
				ProviderSaved? providerSaved=Send(saved,provider,providerOld,rows,rowsOld,userodPassword,provNumInsertBefore,listConfirmed,funcConfirm);
				_conditionalWeakTableSent.Remove(saved);
				return providerSaved;
			}
			catch(ApiException ex) when(SecurityCalls.IsRefusedForGood(ex)) {
				_conditionalWeakTableSent.Remove(saved);
				throw;
			}
		}

		private static ProviderSaved? Send(object saved,Provider provider,Provider providerOld,ProviderEditRows rows,ProviderEditRows rowsOld,Userod? userodPassword,long provNumInsertBefore,
			List<string> listConfirmed,Func<ApiException,bool> funcConfirm)
		{
			bool isNew=provider.ProvNum==0;
			JsonObject jsonObjectBody=MakeBody(provider,providerOld,rows,rowsOld,userodPassword,provNumInsertBefore,isNew);
			if(!isNew && jsonObjectBody.Count==1) {
				return null;//ProvNum alone
			}
			if(!isNew && userodPassword!=null && userodPassword.UserNum!=0 && userodPassword.UserNum==Security.CurUser?.UserNum) {//their own user: the window asked for the present password
				PasswordSaves.OpenSessionOfOwn();
			}
			while(true) {
				if(listConfirmed.Count>0) {
					jsonObjectBody[nameof(ProviderSaveRequest.Confirm)]=new JsonArray(listConfirmed.Distinct().Select(x => (JsonNode?)x).ToArray());
				}
				try {
					ProviderSaved providerSaved=SecurityCalls.Save<ProviderSaved>(saved,ApiOperations.SaveProvider,jsonObjectBody.DeepClone().AsObject(),null,
						isNew ? (Func<string>?)null : () => ReadETag(provider,providerOld,rows,rowsOld,jsonObjectBody),isNew,WHAT).Value!;
					provider.ProvNum=providerSaved.ProvNum;
					return providerSaved;
				}
				catch(ApiException ex) when(ex.Code==SetupListCalls.CodeConfirmRequired && ex.ConfirmReason!="" && !listConfirmed.Contains(ex.ConfirmReason)) {
					if(!funcConfirm(ex)) {
						throw new ApiConfirmDeclinedException(ex);
					}
					listConfirmed.Add(ex.ConfirmReason);
				}
			}
		}

		private static JsonObject MakeBody(Provider provider,Provider providerOld,ProviderEditRows rows,ProviderEditRows rowsOld,Userod? userodPassword,long provNumInsertBefore,bool isNew) {
			JsonObject jsonObject=new JsonObject();
			if(!isNew) {
				jsonObject[nameof(ProviderSaveRequest.ProvNum)]=provider.ProvNum;
			}
			else if(provNumInsertBefore!=0) {
				jsonObject[nameof(ProviderSaveRequest.InsertBeforeProvNum)]=provNumInsertBefore;
			}
			//The place is no part of it: InsertBeforeProvNum and reorderProviders.
			JsonObject jsonObjectProvider=RowEdits.MakeBody(provider,providerOld,isNew,nameof(Provider.ItemOrder));
			if(jsonObjectProvider.Count>0) {
				jsonObject[nameof(ProviderSaveRequest.Provider)]=jsonObjectProvider;
			}
			if(rows.ProviderClinics!=null) {
				ProviderClinic providerClinicDefault=GetDefault(rows.ProviderClinics);
				if(!IsSameNumbers(providerClinicDefault,GetDefault(rowsOld.ProviderClinics)) && (!isNew || !IsBlank(providerClinicDefault))) {
					jsonObject[nameof(ProviderSaveRequest.Defaults)]=ToNumbers(providerClinicDefault);
				}
				if(!IsSameNumbers(rows.ProviderClinics,rowsOld.ProviderClinics)) {
					jsonObject[nameof(ProviderSaveRequest.ProviderClinics)]=new JsonArray(GetOfClinics(rows.ProviderClinics).Where(x => IsShown(x) || !IsStored(x,rowsOld.ProviderClinics))
						.Select(x => {
							JsonObject jsonObjectNumbers=ToNumbers(x);
							jsonObjectNumbers[nameof(ProviderClinicNumbers.ClinicNum)]=x.ClinicNum;
							return (JsonNode?)jsonObjectNumbers;
						}).ToArray());
				}
			}
			if(rows.ClinicChoice!=null && (isNew || !rows.ClinicChoice.IsSameAs(rowsOld.ClinicChoice!))) {
				if(rows.ClinicChoice.IsAll) {
					jsonObject[nameof(ProviderSaveRequest.IsAllClinics)]=true;
				}
				else if(rows.ClinicChoice.ClinicNums.Count==0) {
					jsonObject[nameof(ProviderSaveRequest.IsNoClinic)]=true;
				}
				else {
					jsonObject[nameof(ProviderSaveRequest.ClinicNums)]=RowEdits.ToArray(rows.ClinicChoice.ClinicNums.OrderBy(x => x));
				}
			}
			if(rows.Idents!=null && !IsSameIdents(rows.Idents,rowsOld.Idents)) {
				jsonObject[nameof(ProviderSaveRequest.Idents)]=new JsonArray(rows.Idents.Select(x => {
					JsonObject jsonObjectIdent=new JsonObject { [nameof(ProviderIdentItem.PayorID)]=x.PayorID??"",[nameof(ProviderIdentItem.SuppIDType)]=x.SuppIDType.ToString(),
						[nameof(ProviderIdentItem.IDNumber)]=x.IDNumber??"" };
					if(x.ProviderIdentNum!=0) {
						jsonObjectIdent[nameof(ProviderIdentItem.ProviderIdentNum)]=x.ProviderIdentNum;
					}
					return (JsonNode?)jsonObjectIdent;
				}).ToArray());
			}
			if(rows.UserName!=null) {
				JsonObject jsonObjectUser=new JsonObject();
				if(isNew || rowsOld.UserName!=rows.UserName) {
					jsonObjectUser[nameof(ProviderSaveRequestUser.UserName)]=rows.UserName;
				}
				if(userodPassword!=null) {
					jsonObjectUser[nameof(ProviderSaveRequestUser.PasswordHash)]=userodPassword.Password;
					jsonObjectUser[nameof(ProviderSaveRequestUser.IsStrong)]=userodPassword.PasswordIsStrong;
					if(userodPassword.IsPasswordResetRequired) {
						jsonObjectUser[nameof(ProviderSaveRequestUser.IsPasswordResetRequired)]=true;
					}
				}
				if(jsonObjectUser.Count>0) {
					jsonObject[nameof(ProviderSaveRequest.User)]=jsonObjectUser;
				}
			}
			return jsonObject;
		}

		///<summary>READS-SETUP: the provider with every column, those too that the list in memory leaves out, and their numbers, the default ones (ClinicNum 0) first, as Edit Provider opens. Numbers of
		///hidden clinics are not among them, and a save leaves them as they are.</summary>
		public static (Provider provider,List<ProviderClinic> listProviderClinics) Read(long provNum) {
			ProviderWhole providerWhole=RowEdits.ReadWhole<ProviderWhole>(ApiOperations.GetProviderWhole,"ProvNum",provNum,nameof(ProviderWhole.Provider),out string _,out JsonObject jsonObject);
			(ProviderClinic providerClinicDefault,List<ProviderClinic> listProviderClinics)=ToNumbers(providerWhole);
			listProviderClinics.Insert(0,providerClinicDefault);
			listProviderClinics.ForEach(x => x.ProvNum=provNum);
			return ((Provider)ApiRowValues.FromRead(ApiRowTables.Get<Provider>(),jsonObject,ApiOperations.GetProviderWhole.OperationId),listProviderClinics);
		}

		///<summary>READS-SETUP: the claims for services after the provider's term date, as it is stored, that are not received; none while it is not past. countElsewhere: how many more there
		///are in clinics that this user may not use, which are not in the list.</summary>
		public static (List<OpenPmsDentalBusiness.ClaimPaySplit> listClaimPaySplits,int countElsewhere) GetOpenClaims(long provNum) {
			List<ProviderOpenClaim> listClaims=new List<ProviderOpenClaim>();
			ProviderOpenClaims providerOpenClaims;
			do {
				providerOpenClaims=SetupListCalls.SendOfRecord<ProviderOpenClaims>(new ApiCall(ApiOperations.ListProviderOpenClaims) { PathValues=SetupListCalls.Path("ProvNum",provNum),
					Query=listClaims.Count==0 ? null : new[] { KeyValuePair.Create("Offset",listClaims.Count.ToString(CultureInfo.InvariantCulture)) } },"provider");
				listClaims.AddRange(providerOpenClaims.Items);
			} while(providerOpenClaims.Next!=null && providerOpenClaims.Items.Count>0);
			return (listClaims.DistinctBy(x => x.ClaimNum).Select(x => new OpenPmsDentalBusiness.ClaimPaySplit { ClaimNum=x.ClaimNum,PatNum=x.PatNum,PatName=x.LName+", "+x.FName,Carrier=x.CarrierName,
				DateClaim=x.DateService.ToDateTime(TimeOnly.MinValue),FeeBilled=(double)x.ClaimFee,ClaimStatus=x.ClaimStatus,ClaimIdentifier="",ProvAbbr="",
				ClinicDesc=x.ClinicNum==null ? "" : Clinics.GetDesc(x.ClinicNum.Value) }).ToList(),providerOpenClaims.CountElsewhere);
		}

		///<summary>What the window says of the open claims that are not in its list, or "".</summary>
		public static string GetOpenClaimsElsewhereText(int countElsewhere) {
			if(countElsewhere==0) {
				return "";
			}
			return countElsewhere==1 ? Lans.g("FormProvEdit","One more claim is in a clinic that you cannot open.")
				: Lans.g("FormProvEdit","More claims in clinics that you cannot open:")+" "+countElsewhere.ToString(CultureInfo.CurrentCulture);
		}

		private static (ProviderClinic providerClinicDefault,List<ProviderClinic> listProviderClinics) ToNumbers(ProviderWhole providerWhole) {
			return (new ProviderClinic { DEANum=providerWhole.Defaults.DEANum,StateLicense=providerWhole.Defaults.StateLicense,StateRxID=providerWhole.Defaults.StateRxID,
				StateWhereLicensed=providerWhole.Defaults.StateWhereLicensed,CareCreditMerchantId=providerWhole.Defaults.CareCreditMerchantId },
				providerWhole.ProviderClinics.Select(x => new ProviderClinic { ClinicNum=x.ClinicNum,DEANum=x.DEANum,StateLicense=x.StateLicense,StateRxID=x.StateRxID,
					StateWhereLicensed=x.StateWhereLicensed,CareCreditMerchantId=x.CareCreditMerchantId }).ToList());
		}

		///<summary>The ETag of the provider as they are now. Throws when somebody else changed, since the window opened, a part that this save changes.</summary>
		private static string ReadETag(Provider provider,Provider providerOld,ProviderEditRows rows,ProviderEditRows rowsOld,JsonObject jsonObjectBody) {
			ProviderWhole providerWhole=RowEdits.ReadWhole<ProviderWhole>(ApiOperations.GetProviderWhole,"ProvNum",providerOld.ProvNum,nameof(ProviderWhole.Provider),out string eTag,
				out JsonObject jsonObjectStored);
			string? nameChanged=null;
			if(jsonObjectBody[nameof(ProviderSaveRequest.Provider)] is JsonObject jsonObjectProvider) {
				nameChanged=RowEdits.FindChangedElsewhere(provider,providerOld,jsonObjectProvider,jsonObjectStored,ApiOperations.GetProviderWhole.OperationId);
			}
			(ProviderClinic providerClinicDefault,List<ProviderClinic> listProviderClinicsStored)=ToNumbers(providerWhole);
			List<ProviderIdent> listProviderIdents=providerWhole.Idents.Select(x => new ProviderIdent { PayorID=x.PayorID,IDNumber=x.IDNumber,
				SuppIDType=SetupListCalls.ToEnum<ProviderSupplementalID>(x.SuppIDType,ApiOperations.GetProviderWhole.OperationId,nameof(ProviderIdentItem.SuppIDType)) }).ToList();
			bool IsAsLoaded(string name) {
				switch(name) {
					case nameof(ProviderSaveRequest.Defaults):
						return IsSameNumbers(providerClinicDefault,GetDefault(rowsOld.ProviderClinics)) || IsSameNumbers(providerClinicDefault,GetDefault(rows.ProviderClinics));
					case nameof(ProviderSaveRequest.ProviderClinics):
						return IsSameNumbers(listProviderClinicsStored,rowsOld.ProviderClinics!.FindAll(IsShown)) || IsSameNumbers(listProviderClinicsStored,rows.ProviderClinics!.FindAll(IsShown));
					case nameof(ProviderSaveRequest.IsAllClinics):
					case nameof(ProviderSaveRequest.IsNoClinic):
					case nameof(ProviderSaveRequest.ClinicNums):
						return IsSameChoice(providerWhole,rowsOld.ClinicChoice!) || IsSameChoice(providerWhole,rows.ClinicChoice!);
					case nameof(ProviderSaveRequest.Idents):
						return IsSameIdents(listProviderIdents,rowsOld.Idents) || IsSameIdents(listProviderIdents,rows.Idents);
					case nameof(ProviderSaveRequest.User):
						return !((JsonObject)jsonObjectBody[name]!).ContainsKey(nameof(ProviderSaveRequestUser.UserName)) || providerWhole.User==null
							|| providerWhole.User.UserName==(rowsOld.UserName??"") || providerWhole.User.UserName==rows.UserName;
					default:
						return true;
				}
			}
			nameChanged??=jsonObjectBody.Select(x => x.Key).FirstOrDefault(x => !IsAsLoaded(x));
			if(nameChanged!=null) {
				ApiLog.Write("MA-ROUTE-SECURITY: "+nameChanged+" of provider "+providerOld.ProvNum.ToString(CultureInfo.InvariantCulture)+" was changed elsewhere.");
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.SaveProvider,WHAT);
			}
			return eTag;
		}

		///<summary>Whether what is stored is this choice, as the window shows it: all when every clinic of the user is among them, and the ones it does not show left out.</summary>
		private static bool IsSameChoice(ProviderWhole providerWhole,ProviderClinicChoice providerClinicChoice) {
			List<Clinic> listClinics=Clinics.GetAllForUserod(Security.CurUser);
			bool isAll=providerWhole.IsAllClinics || (!providerWhole.IsNoClinic && listClinics.All(x => providerWhole.ClinicNums.Contains(x.ClinicNum)));
			return new ProviderClinicChoice(isAll,listClinics.Where(x => !x.IsHidden && providerWhole.ClinicNums.Contains(x.ClinicNum)).Select(x => x.ClinicNum)).IsSameAs(providerClinicChoice);
		}

		#region Numbers
		private static ProviderClinic GetDefault(List<ProviderClinic>? listProviderClinics) {
			return listProviderClinics?.Find(x => x.ClinicNum==0)??new ProviderClinic();
		}

		///<summary>One with nothing but blank numbers is none.</summary>
		private static List<ProviderClinic> GetOfClinics(List<ProviderClinic>? listProviderClinics) {
			return (listProviderClinics??new List<ProviderClinic>()).Where(x => x.ClinicNum!=0 && !IsBlank(x)).OrderBy(x => x.ClinicNum).ToList();
		}

		private static string[] GetNumbers(ProviderClinic providerClinic) {
			return new[] { providerClinic.StateLicense??"",providerClinic.DEANum??"",providerClinic.StateRxID??"",providerClinic.StateWhereLicensed??"",providerClinic.CareCreditMerchantId??"" };
		}

		private static bool IsBlank(ProviderClinic providerClinic) {
			return GetNumbers(providerClinic).All(x => x=="");
		}

		private static bool IsSameNumbers(ProviderClinic providerClinic1,ProviderClinic providerClinic2) {
			return GetNumbers(providerClinic1).SequenceEqual(GetNumbers(providerClinic2));
		}

		private static bool IsStored(ProviderClinic providerClinic,List<ProviderClinic>? listProviderClinicsOld) {
			return GetOfClinics(listProviderClinicsOld).Exists(x => x.ClinicNum==providerClinic.ClinicNum && IsSameNumbers(x,providerClinic));
		}

		private static bool IsSameNumbers(List<ProviderClinic>? listProviderClinics1,List<ProviderClinic>? listProviderClinics2) {
			List<ProviderClinic> list1=GetOfClinics(listProviderClinics1);
			List<ProviderClinic> list2=GetOfClinics(listProviderClinics2);
			return list1.Count==list2.Count && list1.All(x => IsStored(x,list2));
		}

		///<summary>The API answers no numbers of a hidden clinic, and keeps those that are left out.</summary>
		private static bool IsShown(ProviderClinic providerClinic) {
			return Clinics.GetClinic(providerClinic.ClinicNum)?.IsHidden==false;
		}

		private static JsonObject ToNumbers(ProviderClinic providerClinic) {
			string[] arrayNumbers=GetNumbers(providerClinic);
			return new JsonObject { [nameof(ProviderClinicNumbers.StateLicense)]=arrayNumbers[0],[nameof(ProviderClinicNumbers.DEANum)]=arrayNumbers[1],
				[nameof(ProviderClinicNumbers.StateRxID)]=arrayNumbers[2],[nameof(ProviderClinicNumbers.StateWhereLicensed)]=arrayNumbers[3],
				[nameof(ProviderClinicNumbers.CareCreditMerchantId)]=arrayNumbers[4] };
		}
		#endregion Numbers

		private static bool IsSameIdents(List<ProviderIdent> listProviderIdents1,List<ProviderIdent>? listProviderIdents2) {
			string[] ToTexts(List<ProviderIdent> listProviderIdents) {
				return listProviderIdents.Select(x => x.SuppIDType+"\t"+(x.PayorID??"")+"\t"+(x.IDNumber??"")).OrderBy(x => x,StringComparer.Ordinal).ToArray();
			}
			return ToTexts(listProviderIdents1).SequenceEqual(ToTexts(listProviderIdents2??new List<ProviderIdent>()));
		}
	}

	public static class ProviderSaves {
		///<summary>Up and Down of Provider Setup: every provider, hidden and deleted ones too, in the new order. Refused when somebody else added one meanwhile.</summary>
		public static void Reorder(List<long> listProvNums) {
			SecurityCalls.Save<ApiEmpty>(new object(),ApiOperations.ReorderProviders,new JsonObject { [nameof(ReorderProvidersRequest.ProvNums)]=RowEdits.ToArray(listProvNums) });
		}

		public static void Alphabetize() {
			SecurityCalls.Save<ApiEmpty>(new object(),ApiOperations.ReorderProviders,new JsonObject { [nameof(ReorderProvidersRequest.IsAlphabetized)]=true });
		}

		///<summary>The two colours of these students, and nothing else of them.</summary>
		public static void SetColors(List<long> listProvNums,System.Drawing.Color colorProv,System.Drawing.Color colorOutline) {
			SecurityCalls.Save<ApiEmpty>(new object(),ApiOperations.SetProviderColors,new JsonObject { [nameof(SetProviderColorsRequest.ProvNums)]=RowEdits.ToArray(listProvNums),
				[nameof(SetProviderColorsRequest.ProvColor)]=colorProv.ToArgb(),[nameof(SetProviderColorsRequest.OutlineColor)]=colorOutline.ToArgb() });
		}

		///<summary>The hidden provider of prescriptions whose prescriber nobody here is.</summary>
		public static long EnsureErxUnknown() {
			return SecurityCalls.Save<EnsureErxUnknownProviderResponse>(new object(),ApiOperations.EnsureErxUnknownProvider,new JsonObject()).Value!.ProvNum;
		}
	}
}

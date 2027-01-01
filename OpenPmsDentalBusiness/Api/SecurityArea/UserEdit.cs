// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.5): a user as Edit User and Add User save them, as one request (saveUserod): what the window showed, what it holds now, and of
// that only what the administrator changed. Somebody else's change of the same part stops the save; of another part it stays.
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
	///<summary>What Edit User has of a user beside the row itself. Lists of numbers are sets: their order says nothing.</summary>
	public sealed class UserEditRows {
		public List<long> UserGroupNums { get; set; }=new List<long>();
		///<summary>The clinics the user is restricted to, those the window does not show (hidden ones) left out.</summary>
		public List<long> ClinicNums { get; set; }=new List<long>();
		public bool IsRestricted { get; set; }
		///<summary>The user's own minutes until they are logged off, null for the practice's.</summary>
		public int? LogOffAfterMinutes { get; set; }
		///<summary>The user's IDs with the eRx service by clinic, 0 for the one of every clinic; no blank ones.</summary>
		public Dictionary<long,string> DictErxIds { get; set; }=new Dictionary<long,string>();
		public List<long> AlertCategoryNums { get; set; }=new List<long>();
		///<summary>-1 for every clinic, 0 for headquarters; those the window does not show left out.</summary>
		public List<long> AlertClinicNums { get; set; }=new List<long>();
		///<summary>Whether the subscriptions are to change, by the window's own rule.</summary>
		public bool IsAlertsChanged { get; set; }

		public UserEditRows Copy() {
			return new UserEditRows { UserGroupNums=UserGroupNums.ToList(),ClinicNums=ClinicNums.ToList(),IsRestricted=IsRestricted,LogOffAfterMinutes=LogOffAfterMinutes,
				DictErxIds=new Dictionary<long,string>(DictErxIds),AlertCategoryNums=AlertCategoryNums.ToList(),AlertClinicNums=AlertClinicNums.ToList(),IsAlertsChanged=IsAlertsChanged };
		}
	}

	public static class UserEdit {
		public const string REASON_ERX_IDS="erx_ids_in_use";
		public const string REASON_ACTS_FOR_CLIENT="acts_for_client";
		private const string WHAT="user";
		///<summary>What was sent of a new user while its answer never came, by the window. UserNum: once it is known that they were made, else 0.</summary>
		private static readonly ConditionalWeakTable<object,SentNew> _conditionalWeakTableSent=new ConditionalWeakTable<object,SentNew>();

		private sealed class SentNew {
			public string Body="";
			public Userod Userod=new Userod();
			public UserEditRows Rows=new UserEditRows();
			public PasswordContainer? PasswordContainer;
			///<summary>The API's answer, once there is one.</summary>
			public UserodSaved? UserodSaved;
		}

		///<summary>Saves the user. saved: the window, by which a save that got no answer is sent again. userodOld, rowsOld: as the window opened; for a new user empty ones.
		///passwordContainer: a password that was typed or made, null for none. funcClinicIsShown: whether the window shows this clinic. listConfirmed: the questions the window asked
		///before, answered yes; the window's own list, which gets those asked here too, so that Save pressed again after a lost answer is the same request. funcConfirm: asks one that the
		///API asks; a No throws ApiConfirmDeclinedException, with nothing saved. userod gets its number. Returns null when nothing was changed and nothing was sent.
		///A new user whose first save got no answer, and who was changed since, their password too: first it is found out whether they were made, and then the rest is saved as a change of them, so
		///that no password is taken for theirs that is not (the API gives a repeated save its first answer, whatever password hash comes with it).</summary>
		public static UserodSaved? Save(object saved,Userod userod,Userod userodOld,UserEditRows rows,UserEditRows rowsOld,PasswordContainer? passwordContainer,
			Func<long,bool> funcClinicIsShown,List<string> listConfirmed,Func<ApiException,bool> funcConfirm)
		{
			bool isNew=userod.UserNum==0;
			if(!isNew) {
				return Send(saved,userod,userodOld,rows,rowsOld,passwordContainer,funcClinicIsShown,listConfirmed,funcConfirm);
			}
			if(FinishSentNew(saved,MakeBody(userod,userodOld,rows,rowsOld,passwordContainer,isNew),listConfirmed) is SentNew sentNew) {
				return SaveChangeOfSentNew(saved,sentNew,userod,rows,passwordContainer,funcClinicIsShown,listConfirmed,funcConfirm);
			}
			try {
				UserodSaved? userodSaved=Send(saved,userod,userodOld,rows,rowsOld,passwordContainer,funcClinicIsShown,listConfirmed,funcConfirm);
				_conditionalWeakTableSent.Remove(saved);
				return userodSaved;
			}
			catch(ApiException ex) when(SecurityCalls.IsRefusedForGood(ex)) {
				_conditionalWeakTableSent.Remove(saved);
				throw;
			}
		}

		///<summary>Null when the new user is to be sent as they are now: nothing was sent before, it did nothing, or it is the same. Throws ApiException when it is still not known.</summary>
		private static SentNew? FinishSentNew(object saved,JsonObject jsonObjectBody,List<string> listConfirmed) {
			if(!_conditionalWeakTableSent.TryGetValue(saved,out SentNew? sentNew)) {
				return null;
			}
			if(sentNew.UserodSaved!=null) {
				return sentNew;
			}
			if(sentNew.Body==ToText(jsonObjectBody,listConfirmed)) {
				return null;
			}
			try {
				sentNew.UserodSaved=SecurityCalls.FinishKept<UserodSaved>(saved,ApiOperations.SaveUserod,jsonObjectBody)?.Value;
			}
			catch(ApiException ex) when(SecurityCalls.IsRefusedForGood(ex)) {
				ApiLog.Write("MA-ROUTE-SECURITY: a new user sent before was not made: "+ex.ToLogLine());
			}
			if(sentNew.UserodSaved==null) {
				_conditionalWeakTableSent.Remove(saved);
				return null;
			}
			sentNew.Userod.UserNum=sentNew.UserodSaved.UserNum;
			return sentNew;
		}

		private static string ToText(JsonObject jsonObjectBody,List<string> listConfirmed) {
			return jsonObjectBody.ToJsonString()+" "+string.Join(",",listConfirmed.Distinct());
		}

		///<summary>What differs from what they were made with.</summary>
		private static UserodSaved SaveChangeOfSentNew(object saved,SentNew sentNew,Userod userod,UserEditRows rows,PasswordContainer? passwordContainer,Func<long,bool> funcClinicIsShown,
			List<string> listConfirmed,Func<ApiException,bool> funcConfirm)
		{
			Userod userodChanged=userod.Copy();
			userodChanged.UserNum=sentNew.Userod.UserNum;
			bool isPasswordSame=passwordContainer?.ToString()==sentNew.PasswordContainer?.ToString();
			rows=rows.Copy();
			rows.IsAlertsChanged=!IsSame(rows.AlertCategoryNums,sentNew.Rows.AlertCategoryNums) || !IsSame(rows.AlertClinicNums,sentNew.Rows.AlertClinicNums);
			UserodSaved? userodSaved;
			try {
				userodSaved=Send(saved,userodChanged,sentNew.Userod,rows,sentNew.Rows,isPasswordSame ? null : passwordContainer,funcClinicIsShown,listConfirmed,funcConfirm);
			}
			catch(ApiException ex) when(SecurityCalls.IsRefusedForGood(ex)) {
				throw new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,(DomainLogin.IsWindowsAccountsOnly ? Lans.g("SecurityAreaL","The user was added with what you entered first. What you changed since is not saved:")
					: Lans.g("SecurityAreaL","The user was added with what you entered first, the password too. What you changed since is not saved:"))
					+" "+(ex.UserDetail!="" ? ex.UserDetail : ex.Message),ex.RetryAfterSeconds,ex);
			}
			userod.UserNum=sentNew.Userod.UserNum;
			_conditionalWeakTableSent.Remove(saved);
			return userodSaved??sentNew.UserodSaved!;
		}

		private static UserodSaved? Send(object saved,Userod userod,Userod userodOld,UserEditRows rows,UserEditRows rowsOld,PasswordContainer? passwordContainer,
			Func<long,bool> funcClinicIsShown,List<string> listConfirmed,Func<ApiException,bool> funcConfirm)
		{
			bool isNew=userod.UserNum==0;
			JsonObject jsonObjectBody=MakeBody(userod,userodOld,rows,rowsOld,passwordContainer,isNew);
			if(!isNew && jsonObjectBody.Count==1) {
				return null;//UserNum alone
			}
			if(!isNew && passwordContainer!=null && userod.UserNum==Security.CurUser?.UserNum) {
				PasswordSaves.OpenSessionOfOwn();
			}
			while(true) {
				if(isNew) {
					_conditionalWeakTableSent.AddOrUpdate(saved,new SentNew { Body=ToText(MakeBody(userod,userodOld,rows,rowsOld,passwordContainer,isNew),listConfirmed),Userod=userod.Copy(),
						Rows=rows.Copy(),PasswordContainer=passwordContainer });
				}
				if(listConfirmed.Count>0) {
					jsonObjectBody[nameof(UserodSaveRequest.Confirm)]=new JsonArray(listConfirmed.Distinct().Select(x => (JsonNode?)x).ToArray());
				}
				try {
					UserodSaved userodSaved=SecurityCalls.Save<UserodSaved>(saved,ApiOperations.SaveUserod,jsonObjectBody.DeepClone().AsObject(),null,
						isNew ? (Func<string>?)null : () => ReadETag(userodOld,rowsOld,jsonObjectBody,funcClinicIsShown),isNew,WHAT).Value!;
					userod.UserNum=userodSaved.UserNum;
					return userodSaved;
				}
				catch(ApiException ex) when(ex.Code==SetupListCalls.CodeConfirmRequired && ex.ConfirmReason!="" && !listConfirmed.Contains(ex.ConfirmReason)) {
					if(!funcConfirm(ex)) {
						throw new ApiConfirmDeclinedException(ex);
					}
					listConfirmed.Add(ex.ConfirmReason);
				}
			}
		}

		///<summary>Of a stored user only what differs; of a new one everything.</summary>
		private static JsonObject MakeBody(Userod userod,Userod userodOld,UserEditRows rows,UserEditRows rowsOld,PasswordContainer? passwordContainer,bool isNew) {
			JsonObject jsonObject=new JsonObject();
			if(!isNew) {
				jsonObject[nameof(UserodSaveRequest.UserNum)]=userod.UserNum;
			}
			void Add(string name,bool isChanged,JsonNode? jsonNode) {
				if(isNew || isChanged) {
					jsonObject[name]=jsonNode;
				}
			}
			Add(nameof(UserodSaveRequest.UserName),userod.UserName!=userodOld.UserName,userod.UserName??"");
			Add(nameof(UserodSaveRequest.EmployeeNum),userod.EmployeeNum!=userodOld.EmployeeNum,SetupListCalls.ToKey(userod.EmployeeNum));
			Add(nameof(UserodSaveRequest.ClinicNum),userod.ClinicNum!=userodOld.ClinicNum,SetupListCalls.ToKey(userod.ClinicNum));
			Add(nameof(UserodSaveRequest.ProvNum),userod.ProvNum!=userodOld.ProvNum,SetupListCalls.ToKey(userod.ProvNum));
			Add(nameof(UserodSaveRequest.IsHidden),userod.IsHidden!=userodOld.IsHidden,userod.IsHidden);
			Add(nameof(UserodSaveRequest.DomainUser),(userod.DomainUser??"")!=(userodOld.DomainUser??""),userod.DomainUser??"");
			Add(nameof(UserodSaveRequest.IsPasswordResetRequired),userod.IsPasswordResetRequired!=userodOld.IsPasswordResetRequired,userod.IsPasswordResetRequired);
			Add(nameof(UserodSaveRequest.UserGroupNums),!IsSame(rows.UserGroupNums,rowsOld.UserGroupNums),ToArray(rows.UserGroupNums));
			if(!isNew && rowsOld.IsRestricted && !rows.IsRestricted) {
				jsonObject[nameof(UserodSaveRequest.ClinicIsRestricted)]=false;//with every clinic of the user, hidden ones too
			}
			else if(rows.IsRestricted!=rowsOld.IsRestricted || !IsSame(rows.ClinicNums,rowsOld.ClinicNums)) {
				if(rows.IsRestricted) {
					jsonObject[nameof(UserodSaveRequest.ClinicNums)]=ToArray(rows.ClinicNums);
				}
				else {
					jsonObject[nameof(UserodSaveRequest.ClinicIsRestricted)]=false;//clinics left from an earlier restriction go
				}
			}
			Add(nameof(UserodSaveRequest.LogOffAfterMinutes),rows.LogOffAfterMinutes!=rowsOld.LogOffAfterMinutes,rows.LogOffAfterMinutes);
			if(!IsSame(rows.DictErxIds,rowsOld.DictErxIds)) {
				//One that was taken away is said by a blank one: one that is left out can stay, when its clinic is not one of the administrator's.
				jsonObject[nameof(UserodSaveRequest.ErxUserIds)]=new JsonArray(rows.DictErxIds.Concat(rowsOld.DictErxIds.Where(x => !rows.DictErxIds.ContainsKey(x.Key))
					.Select(x => new KeyValuePair<long,string>(x.Key,""))).OrderBy(x => x.Key).Select(x => (JsonNode?)new JsonObject {
						[nameof(UserodErxId.ClinicNum)]=SetupListCalls.ToKey(x.Key),[nameof(UserodErxId.ValueString)]=x.Value }).ToArray());
			}
			if(rows.IsAlertsChanged) {
				jsonObject[nameof(UserodSaveRequest.AlertCategoryNums)]=ToArray(rows.AlertCategoryNums);
				if(PrefC.HasClinicsEnabled) {
					jsonObject[nameof(UserodSaveRequest.AlertClinicNums)]=ToArray(rows.AlertClinicNums);
				}
			}
			string badgeId=IsBadgeKnown(userod) ? userod.BadgeId??"" : "";//not known and nothing typed: it stays as it is
			if(badgeId!=(IsBadgeKnown(userodOld) ? userodOld.BadgeId??"" : "")) {
				jsonObject[nameof(UserodSaveRequest.BadgeId)]=badgeId=="" ? null : badgeId;
			}
			if(passwordContainer!=null) {
				jsonObject[nameof(UserodSaveRequest.PasswordHash)]=passwordContainer.ToString();
				jsonObject[nameof(UserodSaveRequest.IsStrong)]=userod.PasswordIsStrong;
			}
			return jsonObject;
		}

		///<summary>READS-SETUP: whether the number of the badge is known. The OpenPMS API tells it to nobody.</summary>
		public static bool IsBadgeKnown(Userod userod) {
			return !ApiLeftOut.IsNotKnown(userod,nameof(Userod.BadgeId));
		}

		///<summary>Whether a password is stored. One that is not known, as the OpenPMS API tells it to nobody, counts as stored.</summary>
		public static bool HasPassword(Userod userod) {
			return ApiLeftOut.IsNotKnown(userod,nameof(Userod.Password)) || !string.IsNullOrEmpty(userod.PasswordHash);
		}

		///<summary>READS-SETUP: the same for whoever has to know it: asked where it is not known here. Throws ApiException.</summary>
		public static bool IsPasswordStored(Userod userod) {
			return ApiLeftOut.IsNotKnown(userod,nameof(Userod.Password))
				? SecurityCalls.Read<UserodWhole>(ApiOperations.GetUserodWhole,SetupListCalls.Path("UserNum",userod.UserNum)).Value!.HasPassword : !Authentication.IsNoPassword(userod.Password);
		}

		///<summary>READS-SETUP: the user as Edit User opens with them, by one question: the list in memory is without the Windows account and whether the password must be changed. userodShown: from that
		///list. The password and the number of the badge are not known; hasBadge says whether there is one.</summary>
		public static Userod GetForWindow(Userod userodShown,out bool hasBadge) {
			return GetForWindow(userodShown,out hasBadge,out _);
		}

		///<summary>listUserOdPrefs: the user's settings that the window has, their minutes until they are logged off and their IDs with the eRx service, as stored. The list in memory has the settings of the signed-in user
		///alone, and the window showed anybody else's as blank.</summary>
		public static Userod GetForWindow(Userod userodShown,out bool hasBadge,out List<UserOdPref> listUserOdPrefs) {
			UserodWhole userodWhole=SecurityCalls.Read<UserodWhole>(ApiOperations.GetUserodWhole,SetupListCalls.Path("UserNum",userodShown.UserNum)).Value!;
			ApiUserod apiUserod=userodWhole.Userod;
			Userod userod=userodShown.Copy();
			userod.UserName=apiUserod.UserName??"";
			userod.EmployeeNum=apiUserod.EmployeeNum??0;
			userod.ClinicNum=apiUserod.ClinicNum??0;
			userod.ProvNum=apiUserod.ProvNum??0;
			userod.IsHidden=apiUserod.IsHidden??false;
			userod.ClinicIsRestricted=userodWhole.ClinicIsRestricted;
			userod.TaskListInBox=apiUserod.TaskListInBox??0;
			userod.DomainUser=apiUserod.DomainUser??"";
			userod.IsPasswordResetRequired=apiUserod.IsPasswordResetRequired??false;
			userod.PasswordIsStrong=apiUserod.PasswordIsStrong??false;
			userod.DateTFail=PracticeClock.FromApi(apiUserod.DateTFail);
			userod.FailedAttempts=(byte)(apiUserod.FailedAttempts??0);
			userod.DateTLastLogin=PracticeClock.FromApi(apiUserod.DateTLastLogin);
			userod.Password="";
			userod.BadgeId="";
			List<string> listNotKnown=new List<string> { nameof(Userod.Password),nameof(Userod.UserNumCEMT),nameof(Userod.MobileWebPin),nameof(Userod.MobileWebPinFailedAttempts),
				nameof(Userod.EClipboardClinicalPin),nameof(Userod.BadgeId) };
			//Left out for somebody who may not see it: a window that shows it all the same must not open with nothing in its place.
			listNotKnown.AddRange(new[] { (nameof(Userod.DomainUser),apiUserod.DomainUser==null),(nameof(Userod.IsPasswordResetRequired),apiUserod.IsPasswordResetRequired==null),
				(nameof(Userod.PasswordIsStrong),apiUserod.PasswordIsStrong==null),(nameof(Userod.FailedAttempts),apiUserod.FailedAttempts==null) }.Where(x => x.Item2).Select(x => x.Item1));
			userod.SetColumnsNotKnown(listNotKnown.ToArray());
			hasBadge=userodWhole.HasBadge;
			listUserOdPrefs=GetSettings(userodShown.UserNum,userodWhole);
			return userod;
		}

		///<summary>As the rows of userodpref that they are; without the rows' numbers, which nothing of a save through the OpenPMS API needs.</summary>
		private static List<UserOdPref> GetSettings(long userNum,UserodWhole userodWhole) {
			List<UserOdPref> listUserOdPrefs=new List<UserOdPref>();
			if(userodWhole.LogOffAfterMinutes!=null) {
				listUserOdPrefs.Add(new UserOdPref { UserNum=userNum,FkeyType=UserOdFkeyType.LogOffTimerOverride,ValueString=userodWhole.LogOffAfterMinutes.Value.ToString(CultureInfo.InvariantCulture) });
			}
			long programNum=Programs.GetCur(ProgramName.eRx)?.ProgramNum??0;
			listUserOdPrefs.AddRange(userodWhole.ErxUserIds.Select(x => new UserOdPref { UserNum=userNum,FkeyType=UserOdFkeyType.Program,Fkey=programNum,ClinicNum=x.ClinicNum??0,ValueString=x.ValueString }));
			return listUserOdPrefs;
		}

		///<summary>The ETag of the user as they are now. Throws when somebody else changed, since the window opened, a part that this save changes.</summary>
		private static string ReadETag(Userod userodOld,UserEditRows rowsOld,JsonObject jsonObjectBody,Func<long,bool> funcClinicIsShown) {
			ApiResponse<UserodWhole> apiResponse=SecurityCalls.Read<UserodWhole>(ApiOperations.GetUserodWhole,SetupListCalls.Path("UserNum",userodOld.UserNum));
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetUserodWhole.OperationId,"its ETag");
			}
			UserodWhole userodWhole=apiResponse.Value!;
			ApiUserod apiUserod=userodWhole.Userod;
			List<long> listClinicNums=userodWhole.ClinicNums.Where(funcClinicIsShown).ToList();
			//A blank ID is none, as the window has it.
			Dictionary<long,string> dictErxIds=userodWhole.ErxUserIds.Where(x => !string.IsNullOrWhiteSpace(x.ValueString) && ((x.ClinicNum??0)==0 || rowsOld.DictErxIds.ContainsKey(x.ClinicNum??0)
				|| IsNamed(jsonObjectBody,x.ClinicNum??0))).GroupBy(x => x.ClinicNum??0).ToDictionary(x => x.Key,x => x.First().ValueString);
			List<long> listAlertClinicNums=userodWhole.AlertClinicNums.Where(x => x<=0 || funcClinicIsShown(x)).ToList();
			(string name,bool isAsLoaded)[] arrayParts={
				(nameof(UserodSaveRequest.UserName),(apiUserod.UserName??"")==(userodOld.UserName??"")),
				(nameof(UserodSaveRequest.EmployeeNum),(apiUserod.EmployeeNum??0)==userodOld.EmployeeNum),
				(nameof(UserodSaveRequest.ClinicNum),(apiUserod.ClinicNum??0)==userodOld.ClinicNum),
				(nameof(UserodSaveRequest.ProvNum),(apiUserod.ProvNum??0)==userodOld.ProvNum),
				(nameof(UserodSaveRequest.IsHidden),(apiUserod.IsHidden??false)==userodOld.IsHidden),
				//Null: left out of the answer (ApiLeftOut), so it is not compared.
				(nameof(UserodSaveRequest.DomainUser),apiUserod.DomainUser==null || apiUserod.DomainUser==(userodOld.DomainUser??"")),
				(nameof(UserodSaveRequest.IsPasswordResetRequired),apiUserod.IsPasswordResetRequired==null || apiUserod.IsPasswordResetRequired==userodOld.IsPasswordResetRequired),
				(nameof(UserodSaveRequest.UserGroupNums),IsSame(userodWhole.UserGroupNums,rowsOld.UserGroupNums)),
				(nameof(UserodSaveRequest.ClinicIsRestricted),userodWhole.ClinicIsRestricted==rowsOld.IsRestricted && IsSame(listClinicNums,rowsOld.ClinicNums)),
				(nameof(UserodSaveRequest.ClinicNums),userodWhole.ClinicIsRestricted==rowsOld.IsRestricted && IsSame(listClinicNums,rowsOld.ClinicNums)),
				(nameof(UserodSaveRequest.LogOffAfterMinutes),userodWhole.LogOffAfterMinutes==rowsOld.LogOffAfterMinutes),
				(nameof(UserodSaveRequest.ErxUserIds),IsSame(dictErxIds,rowsOld.DictErxIds)),
				(nameof(UserodSaveRequest.AlertCategoryNums),IsSame(userodWhole.AlertCategoryNums,rowsOld.AlertCategoryNums)
					&& (!PrefC.HasClinicsEnabled || IsSame(listAlertClinicNums,rowsOld.AlertClinicNums))),
				(nameof(UserodSaveRequest.BadgeId),!IsBadgeKnown(userodOld) || userodWhole.HasBadge==(UserLogOn.GetBadgeCompared(userodOld.BadgeId)!="")),//the number itself is never answered
			};
			string? nameChanged=arrayParts.Where(x => !x.isAsLoaded && jsonObjectBody.ContainsKey(x.name)).Select(x => x.name).FirstOrDefault();
			if(nameChanged!=null) {
				ApiLog.Write("MA-ROUTE-SECURITY: "+nameChanged+" of user "+userodOld.UserNum.ToString(CultureInfo.InvariantCulture)+" was changed elsewhere.");
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.SaveUserod,WHAT);
			}
			return apiResponse.ETag;
		}

		///<summary>Whether the save names an eRx ID of this clinic.</summary>
		private static bool IsNamed(JsonObject jsonObjectBody,long clinicNum) {
			return (jsonObjectBody[nameof(UserodSaveRequest.ErxUserIds)] as JsonArray)?.Any(x => (x![nameof(UserodErxId.ClinicNum)]?.GetValue<long>()??0)==clinicNum)==true;
		}

		private static JsonArray ToArray(IEnumerable<long> enumerableNums) {
			return new JsonArray(enumerableNums.Distinct().Select(x => (JsonNode?)x).ToArray());
		}

		private static bool IsSame(IEnumerable<long> enumerableNums1,IEnumerable<long> enumerableNums2) {
			return new HashSet<long>(enumerableNums1).SetEquals(enumerableNums2);
		}

		private static bool IsSame(Dictionary<long,string> dict1,Dictionary<long,string> dict2) {
			return dict1.Count==dict2.Count && dict1.All(x => dict2.TryGetValue(x.Key,out string? value) && value==x.Value);
		}
	}
}

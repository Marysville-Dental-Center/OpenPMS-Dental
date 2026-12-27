// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, 3.9 to 3.13 and S19 to S26): discount plans, the verification list, claim forms, clearinghouses, the blue book
// rules and the insurance lists through the OpenPMS API. The API writes the logs and tells the other computers. A clearinghouse's password is sent only when it
// was typed, and stands in no message or log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbClearinghouse=OpenPmsDentalBusiness.Clearinghouse;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class DiscountPlanCalls {
		///<summary>The patient's discount plan, new or changed, with the discounts of their planned procedures and the kind of their treatment plans. planNote: the
		///plan's own note, null when it was not changed. The key is put into the row.</summary>
		public static void SaveSub(DiscountPlanSub discountPlanSub,string? planNote) {
			DiscountPlanSub discountPlanSubSaved=InsuranceCalls.FromJson<DiscountPlanSub>(InsuranceCalls.Save<JsonObject>(discountPlanSub,ApiOperations.SaveDiscountPlanSub,
				new SaveDiscountPlanSubRequest { PatNum=discountPlanSub.PatNum,DiscountPlanNum=discountPlanSub.DiscountPlanNum,DateEffective=InsuranceCalls.ToDay(
					discountPlanSub.DateEffective),DateTerm=InsuranceCalls.ToDay(discountPlanSub.DateTerm),SubNote=discountPlanSub.SubNote??"",PlanNote=planNote },""),
				ApiOperations.SaveDiscountPlanSub);
			discountPlanSub.DiscountSubNum=discountPlanSubSaved.DiscountSubNum;
			discountPlanSub.IsNew=false;
		}

		///<summary>Takes the patient off the plan. isNoteKept: the subscriber's note, when there is one, becomes a commlog; subNote: the note as it is typed in the window,
		///null for the one stored. Nothing is done for one dropped already.</summary>
		public static void DropSub(long discountSubNum,bool isNoteKept,string? subNote=null) {
			try {
				InsuranceCalls.Post<ApiEmpty>(ApiOperations.DropDiscountPlanSub,new DropDiscountPlanSubRequest { SaveNote=isNoteKept,SubNote=isNoteKept ? subNote : null },
					nameof(DiscountPlanSub.DiscountSubNum),discountSubNum);
			}
			catch(ApiException ex) when(ex.Status==404) {
				//The operation that added insurance dropped it.
			}
		}

		///<summary>The patient has a discount plan and insurance: every discount plan of theirs goes, the notes are kept, and the audit trail says that it was automatic.</summary>
		public static void DropForInsurance(long discountSubNum) {
			try {
				InsuranceCalls.Post<ApiEmpty>(ApiOperations.DropDiscountPlanSub,new DropDiscountPlanSubRequest { ForInsurance=true },nameof(DiscountPlanSub.DiscountSubNum),discountSubNum);
			}
			catch(ApiException ex) when(ex.Status==404) {
				//The operation that added insurance dropped it.
			}
		}

		public static void Merge(long discountPlanNumInto,long discountPlanNumFrom) {
			InsuranceCalls.SayingWhatIsGone("discount plans",() => InsuranceCalls.Post<JsonObject>(ApiOperations.MergeDiscountPlans,
				new MergeDiscountPlansRequest { FromDiscountPlanNum=discountPlanNumFrom },nameof(DiscountPlan.DiscountPlanNum),discountPlanNumInto));
		}
	}

	public static class VerifyCalls {
		///<summary>Assigns the verifications, or sets their status or note, together. Null leaves a field as it is; 0 is none.</summary>
		public static void Assign(IEnumerable<InsVerify?> enumerableInsVerifies,long? userNum=null,long? defNum=null,string? note=null) {
			List<long> listInsVerifyNums=enumerableInsVerifies.Where(x => x!=null).Select(x => x!.InsVerifyNum).Distinct().ToList();
			if(listInsVerifyNums.Count==0) {
				return;
			}
			InsuranceCalls.Post<InsVerifyCount>(ApiOperations.AssignInsVerifies,new AssignInsVerifiesRequest { InsVerifyNums=listInsVerifyNums,UserNum=userNum,DefNum=defNum,
				Note=note });
		}

		///<summary>The coverage or the plan's benefits were verified today; a history row keeps who had it, its status and note, and the hours there were for it, counted with
		///the days as they are typed in the list.</summary>
		public static void Verify(InsVerify insVerify,int appointmentScheduledDays,int patientEnrollmentDays,int benefitEligibilityDays) {
			InsuranceCalls.Post<JsonObject>(ApiOperations.VerifyInsVerify,new VerifyInsVerifyRequest { AptNum=SetupListCalls.ToKey(insVerify.AptNum),
				AppointmentScheduledDays=appointmentScheduledDays,PatientEnrollmentDays=patientEnrollmentDays,BenefitEligibilityDays=benefitEligibilityDays },
				nameof(InsVerify.InsVerifyNum),insVerify.InsVerifyNum);
		}

		///<summary>Assignments more than 30 days old go, as opening the list does. It only tidies, so the list opens without it too.</summary>
		public static void ClearExpired() {
			if(!Security.IsAuthorized(EnumPermType.InsuranceVerification,true)) {
				return;
			}
			try {
				if(InsuranceCalls.IsRouted()) {
					InsuranceCalls.Post<InsVerifyCount>(ApiOperations.ClearExpiredInsVerifies,timeout:InsuranceCalls.TimeoutMany);
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-INS: expired verifications were not cleared: "+ex.ToLogLine());
			}
		}
	}

	public static class ClaimFormCalls {
		public static ApiWhole Whole { get; }=new ApiWhole(ApiOperations.GetClaimFormWhole,ApiOperations.SaveClaimForm,ApiOperations.DeleteClaimForm,
			nameof(ClaimForm.ClaimFormNum),"claim form");

		///<summary>Saves a form with its fields. claimFormOld: as the window loaded it, null for a new one or when it is not known. The new key is put into the
		///form.</summary>
		public static long Save(ClaimForm claimForm,ClaimForm? claimFormOld,bool isNew=false,bool hasItems=true) {
			claimForm.ClaimFormNum=SetupListsApi.SaveWhole(Whole,claimForm,ToBody(claimForm,isNew,hasItems),claimFormOld==null ? null : ToBody(claimFormOld,false,true));
			return claimForm.ClaimFormNum;
		}

		///<summary>False when a plan or a provider uses it.</summary>
		public static bool Delete(long claimFormNum) {
			try {
				SetupListsApi.DeleteWhole(Whole,claimFormNum);
				return true;
			}
			catch(ApiInUseException) {
				return false;
			}
		}

		private static JsonObject ToBody(ClaimForm claimForm,bool isNew,bool hasItems) {
			return new JsonObject {
				[nameof(ClaimFormSave.ClaimFormNum)]=isNew ? null : SetupListsApi.Key(claimForm.ClaimFormNum),
				[nameof(ClaimFormSave.Description)]=SetupListsApi.Text(claimForm.Description),
				[nameof(ClaimFormSave.IsHidden)]=claimForm.IsHidden,
				[nameof(ClaimFormSave.FontName)]=SetupListsApi.Text(claimForm.FontName),
				[nameof(ClaimFormSave.FontSize)]=SetupListsApi.Number(claimForm.FontSize),
				[nameof(ClaimFormSave.UniqueID)]=SetupListsApi.Text(claimForm.UniqueID),
				[nameof(ClaimFormSave.PrintImages)]=claimForm.PrintImages,
				[nameof(ClaimFormSave.OffsetX)]=claimForm.OffsetX,
				[nameof(ClaimFormSave.OffsetY)]=claimForm.OffsetY,
				[nameof(ClaimFormSave.Width)]=claimForm.Width,
				[nameof(ClaimFormSave.Height)]=claimForm.Height,
				[nameof(ClaimFormSave.Items)]=SetupListsApi.Rows(hasItems ? claimForm.Items : new List<ClaimFormItem>(),x => new JsonObject {
					[nameof(ClaimFormItemSave.ClaimFormItemNum)]=isNew ? null : SetupListsApi.Key(x.ClaimFormItemNum),
					[nameof(ClaimFormItemSave.ImageFileName)]=SetupListsApi.Text(x.ImageFileName),
					[nameof(ClaimFormItemSave.FieldName)]=SetupListsApi.Text(x.FieldName),
					[nameof(ClaimFormItemSave.FormatString)]=SetupListsApi.Text(x.FormatString),
					[nameof(ClaimFormItemSave.XPos)]=SetupListsApi.Number(x.XPos),
					[nameof(ClaimFormItemSave.YPos)]=SetupListsApi.Number(x.YPos),
					[nameof(ClaimFormItemSave.Width)]=SetupListsApi.Number(x.Width),
					[nameof(ClaimFormItemSave.Height)]=SetupListsApi.Number(x.Height),
				}),
			};
		}

		public static long Reassign(long claimFormNumFrom,long claimFormNumTo) {
			return InsuranceCalls.Post<ClaimFormReassigned>(ApiOperations.ReassignClaimForm,new ReassignClaimFormRequest { ToClaimFormNum=claimFormNumTo },
				nameof(ClaimForm.ClaimFormNum),claimFormNumFrom,InsuranceCalls.TimeoutMany).PlanCount;
		}
	}

	public static class ClearinghouseCalls {
		public static ApiWhole Whole { get; }=new ApiWhole(ApiOperations.GetClearinghouseEdit,ApiOperations.SaveClearinghouse,ApiOperations.DeleteClearinghouse,
			nameof(DbClearinghouse.ClearinghouseNum),"clearinghouse",typeLeftOut:typeof(DbClearinghouse));

		///<summary>Saves the practice's row with those of its clinics. The passwords are the readable ones the window shows, and one goes with the save only when it is
		///another than it was. The key is put into the rows. A clinic with several rows, from long ago, is sent once: the API keeps them alike.</summary>
		public static void Save(DbClearinghouse clearinghouseHq,DbClearinghouse clearinghouseHqOld,List<DbClearinghouse> listClinics,List<DbClearinghouse> listClinicsOld,bool isNew) {
			JsonObject jsonObjectOld=ToBody(clearinghouseHqOld,listClinicsOld);
			JsonObject jsonObject=ToBody(clearinghouseHq,listClinics);
			AddPassword(jsonObject,clearinghouseHq,isNew ? null : clearinghouseHqOld);
			foreach(JsonNode? jsonNode in jsonObject[nameof(ClearinghouseSave.Clinics)]!.AsArray()) {
				long clinicNum=(long)jsonNode![nameof(DbClearinghouse.ClinicNum)]!;
				AddPassword(jsonNode.AsObject(),listClinics.First(x => x.ClinicNum==clinicNum),listClinicsOld.FirstOrDefault(x => x.ClinicNum==clinicNum));
			}
			if(isNew) {
				jsonObject[nameof(ClearinghouseSave.ClearinghouseNum)]=null;
			}
			clearinghouseHq.ClearinghouseNum=SetupListsApi.SaveWhole(Whole,clearinghouseHq,jsonObject,isNew ? null : jsonObjectOld);
			clearinghouseHq.HqClearinghouseNum=clearinghouseHq.ClearinghouseNum;
			listClinics.ForEach(x => x.HqClearinghouseNum=clearinghouseHq.ClearinghouseNum);
		}

		private static void AddPassword(JsonObject jsonObject,DbClearinghouse clearinghouse,DbClearinghouse? clearinghouseOld) {
			if((clearinghouse.Password??"")!=(clearinghouseOld?.Password??"")) {
				jsonObject[nameof(ClearinghouseSave.Password)]=clearinghouse.Password??"";
			}
		}

		public static void Delete(long clearinghouseNum) {
			SetupListsApi.DeleteWhole(Whole,clearinghouseNum);
		}

		///<summary>Everything but the passwords, which no answer has either.</summary>
		private static JsonObject ToBody(DbClearinghouse clearinghouse,List<DbClearinghouse> listClinics) {
			JsonObject jsonObject=ToShared(clearinghouse,nameof(ClearinghouseSave.ClearinghouseNum),clearinghouse.ClearinghouseNum);
			jsonObject[nameof(ClearinghouseSave.Description)]=SetupListsApi.Text(clearinghouse.Description);
			jsonObject[nameof(ClearinghouseSave.Payors)]=SetupListsApi.Text(clearinghouse.Payors);
			jsonObject[nameof(ClearinghouseSave.Eformat)]=SetupListsApi.Name(clearinghouse.Eformat);
			jsonObject[nameof(ClearinghouseSave.CommBridge)]=SetupListsApi.Name(clearinghouse.CommBridge);
			jsonObject[nameof(ClearinghouseSave.ModemPort)]=clearinghouse.ModemPort;
			foreach((string name,string? text) in new[] { (nameof(ClearinghouseSave.ISA02),clearinghouse.ISA02),(nameof(ClearinghouseSave.ISA04),clearinghouse.ISA04),
				(nameof(ClearinghouseSave.ISA05),clearinghouse.ISA05),(nameof(ClearinghouseSave.ISA07),clearinghouse.ISA07),(nameof(ClearinghouseSave.ISA08),clearinghouse.ISA08),
				(nameof(ClearinghouseSave.ISA15),clearinghouse.ISA15),(nameof(ClearinghouseSave.GS03),clearinghouse.GS03),
				(nameof(ClearinghouseSave.SeparatorData),clearinghouse.SeparatorData),(nameof(ClearinghouseSave.ISA16),clearinghouse.ISA16),
				(nameof(ClearinghouseSave.SeparatorSegment),clearinghouse.SeparatorSegment) })
			{
				jsonObject[name]=SetupListsApi.Text(text);
			}
			jsonObject[nameof(ClearinghouseSave.Clinics)]=SetupListsApi.Rows(listClinics.GroupBy(x => x.ClinicNum).Select(x => x.First()),
				x => ToShared(x,nameof(ClearinghouseSaveClinicsItem.ClinicNum),x.ClinicNum));
			return jsonObject;
		}

		///<summary>What a clinic can have of its own.</summary>
		private static JsonObject ToShared(DbClearinghouse clearinghouse,string nameKey,long key) {
			return new JsonObject {
				[nameKey]=SetupListsApi.Key(key),
				[nameof(ClearinghouseSave.LoginID)]=SetupListsApi.Text(clearinghouse.LoginID),
				[nameof(ClearinghouseSave.ExportPath)]=SetupListsApi.Text(clearinghouse.ExportPath),
				[nameof(ClearinghouseSave.ResponsePath)]=SetupListsApi.Text(clearinghouse.ResponsePath),
				[nameof(ClearinghouseSave.ClientProgram)]=SetupListsApi.Text(clearinghouse.ClientProgram),
				[nameof(ClearinghouseSave.LocationID)]=SetupListsApi.Text(clearinghouse.LocationID),
				[nameof(ClearinghouseSave.SenderTIN)]=SetupListsApi.Text(clearinghouse.SenderTIN),
				[nameof(ClearinghouseSave.SenderName)]=SetupListsApi.Text(clearinghouse.SenderName),
				[nameof(ClearinghouseSave.SenderTelephone)]=SetupListsApi.Text(clearinghouse.SenderTelephone),
				[nameof(ClearinghouseSave.IsClaimExportAllowed)]=clearinghouse.IsClaimExportAllowed,
				[nameof(ClearinghouseSave.IsEraDownloadAllowed)]=SetupListsApi.Name(clearinghouse.IsEraDownloadAllowed),
				[nameof(ClearinghouseSave.IsAttachmentSendAllowed)]=clearinghouse.IsAttachmentSendAllowed,
				[nameof(ClearinghouseSave.EnableXConnect)]=clearinghouse.EnableXConnect,
			};
		}
	}

	///<summary>The Insurance Blue Book window's settings, saved with its rules.</summary>
	public sealed class BlueBookSettings {
		public AllowedFeeSchedsAutomate AllowedFeeSchedsAutomate;
		public int UcrFeePercent;
		public bool IsPlanNumUsed;
		public int AllowedFeeMethod;
		public InsBlueBookAnonShareEnable AnonShareEnable;
		///<summary>Make the out of network fee schedules that are missing, which the user agreed to.</summary>
		public bool IsGenerating;
	}

	public static class InsuranceListCalls {
		///<summary>Saves the blue book's settings and its rules in their order. Returns the number of plans that got an out of network schedule.</summary>
		public static long SaveBlueBook(object saved,BlueBookSettings blueBookSettings,IEnumerable<InsBlueBookRule> enumerableRules) {
			return InsuranceCalls.Save<InsBlueBookSaved>(saved,ApiOperations.SaveInsBlueBookRules,new SaveInsBlueBookRulesRequest {
				Rules=enumerableRules.Select(x => new SaveInsBlueBookRulesRequestRulesItem { InsBlueBookRuleNum=x.InsBlueBookRuleNum,LimitType=x.LimitType.ToString(),
					LimitValue=x.LimitValue }).ToList(),
				AllowedFeeSchedsAutomate=blueBookSettings.AllowedFeeSchedsAutomate.ToString(),InsBlueBookUcrFeePercent=blueBookSettings.UcrFeePercent,
				InsBlueBookUsePlanNumOverride=blueBookSettings.IsPlanNumUsed,InsBlueBookAllowedFeeMethod=blueBookSettings.AllowedFeeMethod,
				InsBlueBookAnonShareEnable=blueBookSettings.AnonShareEnable.ToString(),GenerateAllowedFeeScheds=blueBookSettings.IsGenerating },"",
				timeout:InsuranceCalls.TimeoutMany).PlanCount??0;
		}

		///<summary>Two categories trade their places; a category's place is its index in the list.</summary>
		public static void SwapCovCats(long covCatNum1,int place1,long covCatNum2,int place2) {
			SetupListsApi.SetPlaces(ApiOperations.ReorderCovCats,nameof(CovCat.CovCatNum),nameof(CovCat.CovOrder),
				new List<(long,int)> { (covCatNum1,place2),(covCatNum2,place1) });
		}

		///<summary>The categories' spans and order as they are at first.</summary>
		public static void ResetCovCats() {
			InsuranceCalls.Post<ApiEmpty>(ApiOperations.ResetCovCats);
		}

		///<summary>Numbers the filing codes in this order; only those that move are sent.</summary>
		public static void SetFilingCodeOrder(IReadOnlyList<InsFilingCode> listInsFilingCodes) {
			SetupListsApi.Reorder(ApiOperations.ReorderInsFilingCodes,nameof(InsFilingCode.InsFilingCodeNum),nameof(InsFilingCode.ItemOrder),listInsFilingCodes,
				x => x.InsFilingCodeNum,x => x.ItemOrder,(x,place) => x.ItemOrder=place);
		}

		///<summary>The payer list of a connection ("ClaimConnect", "EDS"): new payers are added, the others' attributes brought up to date.</summary>
		public static void UpsertElectIDs(string source,IEnumerable<UpsertElectIDsRequestPayersItem> enumerablePayers) {
			List<UpsertElectIDsRequestPayersItem> listPayers=enumerablePayers.ToList();
			if(listPayers.Count>0) {
				InsuranceCalls.Post<ElectIDsUpserted>(ApiOperations.UpsertElectIDs,new UpsertElectIDsRequest { Source=source,Payers=listPayers },
					timeout:InsuranceCalls.TimeoutMany);
			}
		}

		///<summary>Marks a clearinghouse payer's IDs as Medicaid, or not. Returns whether anything changed.</summary>
		public static bool MarkMedicaid(long payerNum,IEnumerable<string> enumerablePayerIds,string payerName,bool isMedicaid) {
			JsonObject jsonObject=InsuranceCalls.Post<JsonObject>(ApiOperations.MarkElectIDsMedicaid,new JsonObject { ["PayerNum"]=payerNum,
				["PayerIds"]=new JsonArray(enumerablePayerIds.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),["PayerName"]=payerName,["IsMedicaid"]=isMedicaid });
			return SetupListsApi.GetLong(jsonObject["Created"])+SetupListsApi.GetLong(jsonObject["Updated"])>0;
		}
	}
}

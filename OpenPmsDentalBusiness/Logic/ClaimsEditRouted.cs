// CLAIMS-MOVE-7 (docs/specs/claims-move-program.md, sections 4.3, 4.5 and 6): Edit Claim's, the Claim Procedure window's and the insurance payment
// windows' writes with the claims area served by the OpenPMS API. Each sends the program's whole row as the program's own write does (a blank
// date as null, which clears it), then leaves the caller's objects as the program's code leaves them, reading back from the database what the API
// changed. With the area not served the program's own code runs, unchanged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDentalBusiness {
	public static class ClaimsEditRouted {
		#region The rows as the API's update bodies
		///<summary>The program's money as the API's (a decimal; a value no decimal holds is sent as 0, which the API refuses as the program would not
		///have stored it).</summary>
		private static decimal Money(double value) {
			if(double.IsNaN(value) || double.IsInfinity(value) || Math.Abs(value)>7.9e27) {
				return 0;
			}
			return (decimal)value;
		}

		private static DateOnly? Date(DateTime date) {
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}

		///<summary>The model as JSON, with each named date blank in the program (before 1880) written as null, so the API clears it as the program's
		///whole-row write does.</summary>
		private static JsonObject ToJson(object model,IEnumerable<(string name,DateTime date)> listDates) {
			JsonObject jsonObject=(JsonObject)JsonSerializer.SerializeToNode(model,model.GetType(),ApiJson.Options)!;
			foreach((string name,DateTime date) in listDates) {
				if(date.Year<1880) {
					jsonObject[name]=null;
				}
			}
			return jsonObject;
		}

		///<summary>Every column of the claim that saveClaimEdit's ClaimUpdate takes, as the program's Claims.Update writes the whole row. The totals
		///are the API's to compute; the columns ClaimUpdate does not carry go beside it (MakeClaimEditSaveJson, G20).</summary>
		public static JsonObject MakeClaimUpdateJson(Claim claim) {
			ClaimUpdate claimUpdate=new ClaimUpdate {
				PatNum=claim.PatNum,DateService=Date(claim.DateService),DateSent=Date(claim.DateSent),ClaimStatus=claim.ClaimStatus,
				DateReceived=Date(claim.DateReceived),PlanNum=claim.PlanNum,ProvTreat=claim.ProvTreat,PreAuthString=claim.PreAuthString,
				IsProsthesis=claim.IsProsthesis,PriorDate=Date(claim.PriorDate),ReasonUnderPaid=claim.ReasonUnderPaid,ClaimNote=claim.ClaimNote,
				ClaimType=claim.ClaimType,ProvBill=claim.ProvBill,ReferringProv=claim.ReferringProv,RefNumString=claim.RefNumString,
				PlaceService=claim.PlaceService.ToString(),AccidentRelated=claim.AccidentRelated,AccidentDate=Date(claim.AccidentDate),
				AccidentST=claim.AccidentST,EmployRelated=claim.EmployRelated.ToString(),IsOrtho=claim.IsOrtho,OrthoRemainM=claim.OrthoRemainM,
				OrthoDate=Date(claim.OrthoDate),PatRelat=claim.PatRelat.ToString(),PlanNum2=claim.PlanNum2,PatRelat2=claim.PatRelat2.ToString(),
				Radiographs=claim.Radiographs,ClinicNum=claim.ClinicNum,ClaimForm=claim.ClaimForm,AttachedFlags=claim.AttachedFlags,
				AttachmentID=claim.AttachmentID,CanadianMaterialsForwarded=claim.CanadianMaterialsForwarded,
				CanadianReferralProviderNum=claim.CanadianReferralProviderNum,CanadianReferralReason=claim.CanadianReferralReason,
				CanadianIsInitialLower=claim.CanadianIsInitialLower,CanadianDateInitialLower=Date(claim.CanadianDateInitialLower),
				CanadianMandProsthMaterial=claim.CanadianMandProsthMaterial,CanadianIsInitialUpper=claim.CanadianIsInitialUpper,
				CanadianDateInitialUpper=Date(claim.CanadianDateInitialUpper),CanadianMaxProsthMaterial=claim.CanadianMaxProsthMaterial,
				InsSubNum=claim.InsSubNum,InsSubNum2=claim.InsSubNum2,CanadaTransRefNum=claim.CanadaTransRefNum,
				CanadaEstTreatStartDate=Date(claim.CanadaEstTreatStartDate),CanadaInitialPayment=Money(claim.CanadaInitialPayment),
				CanadaPaymentMode=claim.CanadaPaymentMode,CanadaTreatDuration=claim.CanadaTreatDuration,
				CanadaNumAnticipatedPayments=claim.CanadaNumAnticipatedPayments,CanadaAnticipatedPayAmount=Money(claim.CanadaAnticipatedPayAmount),
				PriorAuthorizationNumber=claim.PriorAuthorizationNumber,SpecialProgramCode=claim.SpecialProgramCode.ToString(),
				UniformBillType=claim.UniformBillType,MedType=claim.MedType.ToString(),AdmissionTypeCode=claim.AdmissionTypeCode,
				AdmissionSourceCode=claim.AdmissionSourceCode,PatientStatusCode=claim.PatientStatusCode,CustomTracking=claim.CustomTracking,
				DateResent=Date(claim.DateResent),ProvOrderOverride=claim.ProvOrderOverride,OrthoTotalM=claim.OrthoTotalM,
				ShareOfCost=Money(claim.ShareOfCost),OrderingReferralNum=claim.OrderingReferralNum,DateSentOrig=Date(claim.DateSentOrig),
				DateIllnessInjuryPreg=Date(claim.DateIllnessInjuryPreg),DateIllnessInjuryPregQualifier=claim.DateIllnessInjuryPregQualifier.ToString(),
				DateOther=Date(claim.DateOther),DateOtherQualifier=claim.DateOtherQualifier.ToString(),IsOutsideLab=claim.IsOutsideLab,
				Narrative=claim.Narrative,
			};
			return ToJson(claimUpdate,new[] { ("DateService",claim.DateService),("DateSent",claim.DateSent),("DateReceived",claim.DateReceived),
				("PriorDate",claim.PriorDate),("AccidentDate",claim.AccidentDate),("OrthoDate",claim.OrthoDate),
				("CanadianDateInitialLower",claim.CanadianDateInitialLower),("CanadianDateInitialUpper",claim.CanadianDateInitialUpper),
				("CanadaEstTreatStartDate",claim.CanadaEstTreatStartDate),("DateResent",claim.DateResent),("DateSentOrig",claim.DateSentOrig),
				("DateIllnessInjuryPreg",claim.DateIllnessInjuryPreg),("DateOther",claim.DateOther) });
		}

		///<summary>Every column of the claim procedure that ClaimProcUpdate takes, as the program's ClaimProcs.Update writes the whole row (its keys,
		///DateEntry and the security columns are the API's).</summary>
		public static JsonObject MakeClaimProcUpdateJson(ClaimProc claimProc) {
			ClaimProcUpdate claimProcUpdate=new ClaimProcUpdate {
				ProvNum=claimProc.ProvNum,FeeBilled=Money(claimProc.FeeBilled),InsPayEst=Money(claimProc.InsPayEst),DedApplied=Money(claimProc.DedApplied),
				Status=claimProc.Status.ToString(),InsPayAmt=Money(claimProc.InsPayAmt),Remarks=claimProc.Remarks,ClaimPaymentNum=claimProc.ClaimPaymentNum,
				DateCP=Date(claimProc.DateCP),WriteOff=Money(claimProc.WriteOff),CodeSent=claimProc.CodeSent,AllowedOverride=Money(claimProc.AllowedOverride),
				Percentage=claimProc.Percentage,PercentOverride=claimProc.PercentOverride,CopayAmt=Money(claimProc.CopayAmt),NoBillIns=claimProc.NoBillIns,
				PaidOtherIns=Money(claimProc.PaidOtherIns),BaseEst=Money(claimProc.BaseEst),CopayOverride=Money(claimProc.CopayOverride),
				ProcDate=Date(claimProc.ProcDate),LineNumber=claimProc.LineNumber,DedEst=Money(claimProc.DedEst),DedEstOverride=Money(claimProc.DedEstOverride),
				InsEstTotal=Money(claimProc.InsEstTotal),InsEstTotalOverride=Money(claimProc.InsEstTotalOverride),
				PaidOtherInsOverride=Money(claimProc.PaidOtherInsOverride),EstimateNote=TextFit.AtWord(claimProc.EstimateNote,ColumnWidths.Get<ClaimProc>(nameof(ClaimProc.EstimateNote))),WriteOffEst=Money(claimProc.WriteOffEst),
				WriteOffEstOverride=Money(claimProc.WriteOffEstOverride),ClinicNum=claimProc.ClinicNum,PaymentRow=claimProc.PaymentRow,
				PayPlanNum=claimProc.PayPlanNum,ClaimPaymentTracking=claimProc.ClaimPaymentTracking,DateSuppReceived=Date(claimProc.DateSuppReceived),
				DateInsFinalized=Date(claimProc.DateInsFinalized),ClaimAdjReasonCodes=claimProc.ClaimAdjReasonCodes,IsOverpay=claimProc.IsOverpay,
				Etrans835AttachNum=claimProc.Etrans835AttachNum,
			};
			return ToJson(claimProcUpdate,new[] { ("DateCP",claimProc.DateCP),("ProcDate",claimProc.ProcDate),
				("DateSuppReceived",claimProc.DateSuppReceived),("DateInsFinalized",claimProc.DateInsFinalized) });
		}

		///<summary>The claim's attached images, all of them: a save replaces the list.</summary>
		public static JsonArray MakeAttachmentsJson(Claim claim,IReadOnlyDictionary<string,ImageType>? dictImageTypes) {
			JsonArray jsonArrayAttachments=new JsonArray();
			foreach(ClaimAttach claimAttach in claim.Attachments??new List<ClaimAttach>()) {
				JsonObject jsonObjectAttach=new JsonObject { ["ActualFileName"]=claimAttach.ActualFileName??"",
					["DisplayedFileName"]=claimAttach.DisplayedFileName??"",["ImageReferenceId"]=claimAttach.ImageReferenceId };
				if(dictImageTypes!=null && claimAttach.ActualFileName!=null && dictImageTypes.TryGetValue(claimAttach.ActualFileName,out ImageType imageType)) {
					jsonObjectAttach["ImgType"]=imageType.ToString();
				}
				jsonArrayAttachments.Add(jsonObjectAttach);
			}
			return jsonArrayAttachments;
		}

		///<summary>409: a row is not stored as the window read it.</summary>
		private const string CodeRowChanged="row_changed";

		///<summary>What Edit Claim's save writes (ClaimEdit.UpdateClaim): the claim, its attached images (all of them, each with the kind recorded
		///while the window was open, else left as recorded), the value codes and condition codes when the window has them (null leaves them), and the
		///claim procedures the window changed. IsNew (G14) only at the OK of a window opened on a new claim: the API then logs "New claim created",
		///as SaveCleanup does.</summary>
		public static JsonObject MakeClaimEditSaveJson(Claim claim,List<ClaimValCodeLog>? listClaimValCodeLogs,ClaimCondCodeLog? claimCondCodeLog,
			List<ClaimProc>? listClaimProcs,IReadOnlyDictionary<string,ImageType>? dictImageTypes,bool isNew=false,bool isRecalculate=false,ClaimRowsKnown? claimRowsKnown=null)
		{
			JsonObject jsonObject=new JsonObject { ["Claim"]=MakeClaimUpdateJson(claim) };
			if(isNew) {
				jsonObject["IsNew"]=true;
			}
			//G20 (OpenPMS-Dental-API 2bbb8e5): the claim's columns Claims.Update writes that ClaimUpdate does not carry, beside it.
			jsonObject["CorrectionType"]=claim.CorrectionType.ToString();
			if(!Api.Rows.ApiLeftOut.IsNotKnown(claim,nameof(Claim.ClaimIdentifier))) {//an empty one is filled in by the save, and one that is left out stays as it is stored
				jsonObject["ClaimIdentifier"]=claim.ClaimIdentifier??"";
			}
			jsonObject["OrigRefNum"]=claim.OrigRefNum??"";
			jsonObject["AttachedImages"]=Math.Max(0,claim.AttachedImages);
			jsonObject["AttachedModels"]=Math.Max(0,claim.AttachedModels);
			if(isRecalculate) {
				jsonObject["Recalculate"]=true;//Claims.CalculateAndUpdate after the save (Recalculate, the next insurance's claims); the plain save does not
			}
			jsonObject["Attachments"]=MakeAttachmentsJson(claim,dictImageTypes);
			if(listClaimValCodeLogs!=null) {
				JsonArray jsonArrayValCodes=new JsonArray();
				foreach(ClaimValCodeLog claimValCodeLog in listClaimValCodeLogs) {
					jsonArrayValCodes.Add(new JsonObject { ["ClaimField"]=claimValCodeLog.ClaimField??"",["ValCode"]=claimValCodeLog.ValCode??"",
						["ValAmount"]=Money(claimValCodeLog.ValAmount),["Ordinal"]=claimValCodeLog.Ordinal });
				}
				jsonObject["ValueCodes"]=jsonArrayValCodes;
			}
			if(claimCondCodeLog!=null) {
				string[] arrayCodes={ claimCondCodeLog.Code0,claimCondCodeLog.Code1,claimCondCodeLog.Code2,claimCondCodeLog.Code3,claimCondCodeLog.Code4,
					claimCondCodeLog.Code5,claimCondCodeLog.Code6,claimCondCodeLog.Code7,claimCondCodeLog.Code8,claimCondCodeLog.Code9,claimCondCodeLog.Code10 };
				JsonObject jsonObjectCodes=new JsonObject();
				for(int i=0;i<arrayCodes.Length;i++) {
					jsonObjectCodes["Code"+i.ToString(CultureInfo.InvariantCulture)]=arrayCodes[i]??"";
				}
				jsonObject["ConditionCodes"]=jsonObjectCodes;
			}
			if(listClaimProcs!=null && listClaimProcs.Count>0) {
				JsonArray jsonArrayClaimProcs=new JsonArray();
				foreach(ClaimProc claimProc in listClaimProcs) {
					JsonObject jsonObjectClaimProc=MakeClaimProcUpdateJson(claimProc);
					jsonObjectClaimProc["ClaimProcNum"]=claimProc.ClaimProcNum;
					DateTime? dateTimeRead=claimRowsKnown?.GetTime(claimProc.ClaimProcNum);
					if(dateTimeRead?.Year>1880) {//another one stored: 409 row_changed, and nothing is written
						jsonObjectClaimProc[nameof(ClaimEditSaveClaimProcsItem.SecDateTEdit)]=JsonValue.Create(PracticeClock.ToApiOrByThisComputer(dateTimeRead.Value));
					}
					jsonArrayClaimProcs.Add(jsonObjectClaimProc);
				}
				jsonObject["ClaimProcs"]=jsonArrayClaimProcs;
			}
			return jsonObject;
		}

		///<summary>The insurance payment's columns that ClaimPaymentToCreate takes, DepositNum when set (CLAIMS-MOVE-13, S7: the automatic deposit);
		///for an update (isUpdate) DepositNum always, as ClaimPayments.Update writes the whole row (G21); the API keeps IsPartial, partial when the amount no longer equals the attached rows'.</summary>
		public static JsonObject MakeClaimPaymentJson(ClaimPayment claimPayment,bool isUpdate=false) {
			ClaimPaymentToUpdate claimPaymentUpdate=new ClaimPaymentToUpdate { CheckDate=Date(claimPayment.CheckDate),CheckAmt=Money(claimPayment.CheckAmt),
				CheckNum=claimPayment.CheckNum,BankBranch=claimPayment.BankBranch,Note=GetNoteToSend(claimPayment),ClinicNum=claimPayment.ClinicNum,
				CarrierName=claimPayment.CarrierName,DateIssued=Date(claimPayment.DateIssued),PayType=claimPayment.PayType,PayGroup=claimPayment.PayGroup };
			//CLAIMS-MOVE-13 (S7): createClaimPayment takes the deposit too (the automatic deposit Edit Insurance Payment's OK inserted first).
			if(isUpdate || claimPayment.DepositNum!=0) {
				claimPaymentUpdate.DepositNum=claimPayment.DepositNum;
			}
			return ToJson(claimPaymentUpdate,new[] { ("CheckDate",claimPayment.CheckDate),("DateIssued",claimPayment.DateIssued) });
		}

		///<summary>The API takes card numbers out of a changed note as the program does (updateClaimPayment), and knows itself which numbers are the payment's own. So with the claims read there, a stored payment's note
		///goes as it was typed, and those numbers are not looked up here. A new payment has none to look up.</summary>
		private static string GetNoteToSend(ClaimPayment claimPayment) {
			if(ApiRouting.IsReadInThisBuild(ApiArea.Claims)) {
				return claimPayment.ClaimPaymentNum!=0 ? claimPayment.Note : ClaimPayments.GetNoteOfNew(claimPayment);
			}
			return ClaimPayments.GetNoteToStore(claimPayment);
		}
		#endregion The rows as the API's update bodies

		#region Edit Claim
		///<summary>ClaimEdit.UpdateClaim (and the window's other whole-row claim writes) through saveClaimEdit: the claim, its attachments, the value
		///and condition codes when given, and the claim procedures given; the API's questions asked through funcAsk. With isRecalculate, the API then
		///runs Claims.CalculateAndUpdate (Edit Claim's Recalculate, the next insurance's claims; refused in the program's words when the plan was
		///dropped); OK's save and the others do not, as the program's UpdateClaim does not. False with errorText for staff when refused ("" when staff
		///cancelled a question), nothing written. On success the attachments take the claim's number, as Claims.Update sets it.</summary>
		public static bool SaveClaim(Claim claim,List<ClaimValCodeLog>? listClaimValCodeLogs,ClaimCondCodeLog? claimCondCodeLog,List<ClaimProc>? listClaimProcs,
			IReadOnlyDictionary<string,ImageType>? dictImageTypes,Func<ApiQuestion,string?> funcAsk,out string errorText,bool isNew=false,bool isRecalculate=false,
			string? context=null)
		{
			return SaveClaim(claim,listClaimValCodeLogs,claimCondCodeLog,listClaimProcs,dictImageTypes,funcAsk,out errorText,out _,isNew,isRecalculate,context);
		}

		///<summary>SaveClaim, with the claim's ETag the save answered in eTagSaved ("" when nothing was saved): SEAT-DATE-2, Edit Claim's seat buttons
		///make their call with it (docs/specs/seat-date-claims.md, section 9). claimSeen (CLAIM-SEEN): what the window knows of the row, so that a column
		///other work changed meanwhile is kept (in claim too), or the save refused when the window changed it as well. A claim set to Sent that the API receives as no payment asks about the next
		///insurance's claims first (next_insurance_claims, primary_claims): what a Print or Send answer names, the program prints or sends once the claim is saved (ClaimsNextInsurance), after
		///actionSaved, what the window still writes itself. claimToSendOfSave: for a claim that waits to be sent, whose row and check the save brings; claimSeen.AfterOwnWrite is then the caller's.
		///claimRowsKnown: the claim's rows as the window read them; when the stored ones are others, nothing is saved (ClaimRowsKnown.IsSaveRefused). Each row goes with the time that the window read, for the API
		///to compare once more before it writes. isPaymentSaved: the same press of Save has stored a payment already, and a refusal says so.</summary>
		public static bool SaveClaim(Claim claim,List<ClaimValCodeLog>? listClaimValCodeLogs,ClaimCondCodeLog? claimCondCodeLog,List<ClaimProc>? listClaimProcs,
			IReadOnlyDictionary<string,ImageType>? dictImageTypes,Func<ApiQuestion,string?> funcAsk,out string errorText,out string eTagSaved,bool isNew=false,
			bool isRecalculate=false,string? context=null,ClaimSeen? claimSeen=null,Action? actionSaved=null,Api.ClaimsArea.ClaimToSendOfSave? claimToSendOfSave=null,
			ClaimRowsKnown? claimRowsKnown=null,bool isPaymentSaved=false)
		{
			string errorTextSave="";
			string eTag="";
			if(claimRowsKnown!=null) {
				claimRowsKnown.IsSaveRefused=false;
			}
			Claim? claimSaved=ClaimsNextInsurance.SendAsking(funcAskUsed => {
				if(!SaveClaimAsking(claim,listClaimValCodeLogs,claimCondCodeLog,listClaimProcs,dictImageTypes,funcAskUsed,out errorTextSave,out eTag,isNew,isRecalculate,context,claimSeen,claimToSendOfSave,claimRowsKnown,
					isPaymentSaved))
				{
					return null;
				}
				actionSaved?.Invoke();
				return claim;
			},funcAsk);
			errorText=errorTextSave;
			eTagSaved=eTag;
			return claimSaved!=null;
		}

		private static bool SaveClaimAsking(Claim claim,List<ClaimValCodeLog>? listClaimValCodeLogs,ClaimCondCodeLog? claimCondCodeLog,List<ClaimProc>? listClaimProcs,
			IReadOnlyDictionary<string,ImageType>? dictImageTypes,Func<ApiQuestion,string?> funcAsk,out string errorText,out string eTagSaved,bool isNew,
			bool isRecalculate,string? context,ClaimSeen? claimSeen,Api.ClaimsArea.ClaimToSendOfSave? claimToSendOfSave,ClaimRowsKnown? claimRowsKnown,bool isPaymentSaved,
			bool isReadAgain=false)
		{
			errorText="";
			eTagSaved="";
			bool isKept=claimSeen!=null && Api.ClaimsArea.ClaimReads.IsOn() && Api.ClaimsArea.ClaimReads.IsKept(claim.ClaimNum);
			Api.Claim? claimApi;
			Claim claimShown=claim.Copy();
			string RefuseChanged() {
				ApiLog.Write("CLAIM-SEEN: claim "+claim.ClaimNum.ToString(CultureInfo.InvariantCulture)+" not saved: it is not as the window read it.");
				claimRowsKnown!.IsSaveRefused=true;
				return (isPaymentSaved ? Lans.g("FormClaimEdit","The payment that you typed is saved. The rest of the claim is not: it was changed after this window read it, for example by another payment that arrived.")
					: Lans.g("FormClaimEdit","This claim was changed after this window read it, for example by a payment that arrived, so nothing was saved."))+"\r\n\r\n"
					+Lans.g("FormClaimEdit","The window shows its procedures and payments as they are now, and what you typed is still there. Look at them, then press the button again.");
			}
			try {
				string? eTagRead=null;
				if(claimSeen!=null) {
					Claim? claimNow;
					List<ClaimProc>? listClaimProcsNow=null;//read after the ETag as well, and all of them before anything is compared
					if(Api.ClaimsArea.ClaimReads.IsOn()) {//READS-RD6: row and ETag are of one answer
						Api.ClaimsArea.ClaimEditData? claimEditData=Api.ClaimsArea.ClaimReads.Read(claim.ClaimNum);
						eTagRead=claimEditData?.ETag;
						claimNow=claimEditData?.Claim;
						listClaimProcsNow=claimEditData?.LoadData.ListClaimProcs.FindAll(x => x.ClaimNum==claim.ClaimNum);
					}
					else {
						eTagRead=ApiClaims.GetClaimETag(claim.ClaimNum);//first: a change after the row is read below is then refused by the API
						claimNow=ClaimsAreaRouted.ReadClaim(claim.ClaimNum);
						if(claimRowsKnown!=null) {
							listClaimProcsNow=ReadRows(claim.ClaimNum);
						}
					}
					if(claimNow!=null) {//gone: the API says so
						if(claimRowsKnown!=null && listClaimProcsNow!=null && claimRowsKnown.IsChanged(listClaimProcsNow)) {
							if(isKept && !isReadAgain) {//what the screen shows can be older than the rows: it is drawn anew only after the window's own save has returned to it
								Api.ClaimsArea.ClaimReads.ForgetKept();
								return SaveClaimAsking(claim,listClaimValCodeLogs,claimCondCodeLog,listClaimProcs,dictImageTypes,funcAsk,out errorText,out eTagSaved,isNew,isRecalculate,context,claimSeen,claimToSendOfSave,
									claimRowsKnown,isPaymentSaved,isReadAgain:true);
							}
							errorText=RefuseChanged();
							return false;
						}
						List<string> listBoth=claimSeen.Merge(claim,claimNow);
						if(listBoth.Count>0 && isKept && !isReadAgain) {//a refusal never rests on what was kept: that can be older than the window's own last save
							Api.ClaimsArea.ClaimReads.ForgetKept();
							return SaveClaimAsking(claim,listClaimValCodeLogs,claimCondCodeLog,listClaimProcs,dictImageTypes,funcAsk,out errorText,out eTagSaved,isNew,isRecalculate,context,claimSeen,claimToSendOfSave,
								claimRowsKnown,isPaymentSaved,isReadAgain:true);
						}
						if(listBoth.Count>0) {
							ApiLog.Write("CLAIM-SEEN: claim "+claim.ClaimNum.ToString(CultureInfo.InvariantCulture)+" not saved: changed meanwhile and in the window: "
								+string.Join(", ",listBoth));
							errorText=(isPaymentSaved ? Lans.g("FormClaimEdit","The payment that you typed is saved. The rest of the claim is not: while this window was open, the program changed this too:")
								: Lans.g("FormClaimEdit","Nothing was saved. While this window was open, the program changed this too:"))+" "
								+string.Join(", ",listBoth)+".\r\n"+Lans.g("FormClaimEdit","Close the window without saving and open the claim again to see the change.");
							return false;
						}
						claimSeen.BeforeOwnWrite(claimNow);
					}
				}
				//The API refuses the whole save when the recalculation of the next insurance's claims brings anything beside it.
				JsonObject jsonObjectSave=context==ApiClaims.ContextNextInsuranceRecalc ? new JsonObject { ["Recalculate"]=true }
					: MakeClaimEditSaveJson(claim,listClaimValCodeLogs,claimCondCodeLog,listClaimProcs,dictImageTypes,isNew,isRecalculate,claimRowsKnown);
				ApiResponse<Api.Claim>? apiResponse=ApiClaims.SaveClaimEditAnswered(claim.ClaimNum,jsonObjectSave,funcAsk,context,eTagRead,
					claimToSendOfSave?.GetNamed(claim.ClaimNum));
				claimApi=apiResponse==null ? null : (apiResponse.Value ?? new Api.Claim());
				eTagSaved=apiResponse?.ETag??"";
				claimToSendOfSave?.Take(apiResponse?.Screen,claim.ClaimNum);
			}
			catch(ApiPreconditionFailedException) when(isKept && !isReadAgain) {//CLICKS: it is not as shown any more. Nothing was saved, and now it is read: what is somebody else's is kept, or the save is refused
				claimSeen?.TakeBack(claim,claimShown);
				return SaveClaimAsking(claim,listClaimValCodeLogs,claimCondCodeLog,listClaimProcs,dictImageTypes,funcAsk,out errorText,out eTagSaved,isNew,isRecalculate,context,claimSeen,claimToSendOfSave,claimRowsKnown,isPaymentSaved,
					isReadAgain:true);
			}
			catch(ApiException ex) when(claimRowsKnown!=null && (ex is ApiPreconditionFailedException || ex.Code==CodeRowChanged)) {//changed between the reading and the save
				claimSeen?.TakeBack(claim,claimShown);
				errorText=RefuseChanged();
				return false;
			}
			catch(ApiException ex) {
				if(ex.IsMaybeDone) {
					claimSeen?.MaybeSaved(claim);
				}
				claimSeen?.TakeBack(claim,claimShown);
				ApiLog.Write("CLAIMS-MOVE: saveClaimEdit for claim "+claim.ClaimNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				errorText=GetTextOfRest(ClaimsAreaRouted.GetUserText(ex),isPaymentSaved);
				return false;
			}
			if(claimApi==null) {
				claimSeen?.TakeBack(claim,claimShown);
				return false;//A question cancelled: nothing saved.
			}
			if(claimSeen!=null) {
				claimSeen.Saved(claimShown,claim);
				if(claimToSendOfSave?.Item==null) {//else the window closes now, and reads it (AfterOwnWrite) when it stays open after all
					claimSeen.AfterOwnWrite(ReadClaimAfterSave(claim.ClaimNum));
				}
			}
			foreach(ClaimAttach claimAttach in claim.Attachments??new List<ClaimAttach>()) {
				claimAttach.ClaimNum=claim.ClaimNum;
			}
			return true;
		}

		///<summary>Why the claim was not saved. isPaymentSaved: the same press of Save has stored a payment already, which would else be entered again.</summary>
		public static string GetTextOfRest(string text,bool isPaymentSaved) {
			return (isPaymentSaved ? Lans.g("FormClaimEdit","The payment that you typed is saved. This is about the rest of the claim:")+"\r\n" : "")+text;
		}

		///<summary>READS-RD6: the save is done and stays reported as done, whatever becomes of this reading. Null: not known.</summary>
		private static Claim? ReadClaimAfterSave(long claimNum) {
			try {
				return ClaimsAreaRouted.ReadClaim(claimNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" not read after its save: "+ex.ToLogLine());
				return null;
			}
		}

		///<summary>Claims.InsertSplitClaim through splitClaim: the new claim read back; the original claim's totals and the moved claim procedures (now
		///on the new claim, off any payment plan) in memory as InsertSplitClaim leaves them. Null with errorText when refused.</summary>
		public static Claim? SplitClaim(Claim claimOriginal,List<ClaimProc> listClaimProcsToSplit,out string errorText) {
			errorText="";
			ClaimSplitResult claimSplitResult;
			try {
				claimSplitResult=ApiClaims.SplitClaim(claimOriginal.ClaimNum,listClaimProcsToSplit.Select(x => x.ProcNum).ToList());
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: splitClaim for claim "+claimOriginal.ClaimNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return null;
			}
			long claimNumNew=claimSplitResult.NewClaim.ClaimNum??0;
			Claim? claimNew=claimNumNew>0 ? ClaimsAreaRouted.ReadClaim(claimNumNew) : null;
			if(claimNew==null) {
				errorText=Lans.g("FormClaimEdit","The OpenPMS API split the claim, but the new claim could not be read.");
				return null;
			}
			Claim? claimOriginalDb=ClaimsAreaRouted.ReadClaim(claimOriginal.ClaimNum);
			if(claimOriginalDb!=null) {
				claimOriginal.ClaimFee=claimOriginalDb.ClaimFee;
				claimOriginal.DedApplied=claimOriginalDb.DedApplied;
				claimOriginal.InsPayEst=claimOriginalDb.InsPayEst;
				claimOriginal.InsPayAmt=claimOriginalDb.InsPayAmt;
				claimOriginal.WriteOff=claimOriginalDb.WriteOff;
			}
			for(int i=0;i<listClaimProcsToSplit.Count;i++) {
				listClaimProcsToSplit[i].ClaimNum=claimNew.ClaimNum;
				listClaimProcsToSplit[i].PayPlanNum=0;
			}
			return claimNew;
		}
		#endregion Edit Claim

		#region Claim procedures
		///<summary>The Claim Procedure window's save (ClaimProcs.Update and what follows it: the supplemental transfers, the Canadian labs' status, the
		///security log) through saveClaimProc. False with errorText when refused ("" when staff cancelled a question). CLAIMS-MOVE-13 (e404dcf):
		///funcAsk asks the API's questions (the overpaid Warn, overpaid_procedures; null: none asked, a question is a refusal); context
		///ApiClaims.ContextProcEdit for the window opened from Edit Procedure's insurance grid. claimProcRead: the row as the window was opened on it; when something of it that this save would write over was
		///changed since, nothing is saved, and isChangedElsewhere is true (StoredRowCheck).</summary>
		public static bool SaveClaimProc(ClaimProc claimProc,out string errorText,Func<ApiQuestion,string?>? funcAsk=null,string? context=null) {
			return SaveClaimProc(claimProc,null,out errorText,out _,funcAsk,context);
		}

		public static bool SaveClaimProc(ClaimProc claimProc,ClaimProc? claimProcRead,out string errorText,out bool isChangedElsewhere,Func<ApiQuestion,string?>? funcAsk=null,string? context=null) {
			errorText="";
			isChangedElsewhere=false;
			JsonObject jsonObjectNew=MakeClaimProcUpdateJson(claimProc);
			try {
				Api.ClaimProc? claimProcApi=ApiClaims.SaveClaimProc(claimProc.ClaimProcNum,jsonObjectNew,funcAsk,context,claimProcRead==null ? (Action<Api.ClaimProc>?)null : x => StoredRowCheck.ThrowIfChanged(
					ApiOperations.SaveClaimProc.OperationId,"procedure of the claim",x,MakeClaimProcUpdateJson(claimProcRead),jsonObjectNew,claimProcRead.SecDateTEdit,x.SecDateTEdit));
				if(claimProcApi?.SecDateTEdit!=null) {
					claimProc.SecDateTEdit=PracticeClock.FromApi(claimProcApi.SecDateTEdit);//the window behind may open it again without reading it
				}
				return claimProcApi!=null;
			}
			catch(ApiPreconditionFailedException ex) when(claimProcRead!=null) {
				ApiLog.Write("CLAIM-SEEN: claim procedure "+claimProc.ClaimProcNum.ToString(CultureInfo.InvariantCulture)+" not saved: it is not as the window read it.");
				isChangedElsewhere=true;
				errorText=ex.Message;
				return false;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: saveClaimProc for claim procedure "+claimProc.ClaimProcNum.ToString(CultureInfo.InvariantCulture)+" refused: "
					+ex.ToLogLine());
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return false;
			}
		}

		///<summary>The Claim Procedure window's delete (ClaimProcs.DeleteAfterValidating, the supplemental transfers) through deleteClaimProc. False
		///with errorText when refused (the program's own refusals are the API's). context: the caller's case (CLAIMS-MOVE-12: ClaimProcWindow,
		///NewProcedureCancel), null for the delete as published. opener (CLAIMS-MOVE-13): ApiClaims.ContextProcEdit with ClaimProcWindow when the
		///window was opened from Edit Procedure's insurance grid, ApiClaims.OpenerEraClaimPay when it was opened from an ERA's payment. claimProcRead: the row as the window was opened on it; one that was paid since is not deleted.</summary>
		public static bool DeleteClaimProc(ClaimProc claimProc,out string errorText,string? context=null,string? opener=null,ClaimProc? claimProcRead=null) {
			errorText="";
			try {
				ApiClaims.DeleteClaimProc(claimProc.ClaimProcNum,context,opener,actionRead:claimProcRead==null ? (Action<Api.ClaimProc>?)null
					: x => StoredRowCheck.ThrowIfPaymentChanged(ApiOperations.DeleteClaimProc.OperationId,x,claimProcRead));
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: deleteClaimProc for claim procedure "+claimProc.ClaimProcNum.ToString(CultureInfo.InvariantCulture)+" refused: "
					+ex.ToLogLine());
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return false;
			}
		}

		///<summary>CLAIMS-MOVE-13 (S6, S11): one of the program's own row updates (ClaimProcs.Update with no check of its own and no security log)
		///through updateClaimProc with its Context and only its fields (ApiClaims.ContextMarkAllReceived, ContextOrthoAutoZero,
		///ContextProcEditNoBillIns, ContextProcFieldsToRows). False with errorText (the API's words) when refused or the API did not answer.</summary>
		public static bool UpdateClaimProcFields(long claimProcNum,ClaimProcUpdate claimProcUpdate,string context,out string errorText) {
			errorText="";
			try {
				ApiClaims.UpdateClaimProc(claimProcNum,claimProcUpdate,context);
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE-13: updateClaimProc ("+context+") for claim procedure "+claimProcNum.ToString(CultureInfo.InvariantCulture)
					+" refused: "+ex.ToLogLine());
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return false;
			}
		}

		///<summary>CLAIMS-MOVE-13 (S11): what ProcFieldsToRows carries for a row (its ProcDate, ProvNum and ClinicNum, each only when it differs from
		///claimProcBefore, the row as it was stored); null when none differs, so nothing is sent.</summary>
		public static ClaimProcUpdate? MakeProcFieldsToRowsUpdate(ClaimProc claimProc,ClaimProc claimProcBefore) {
			ClaimProcUpdate claimProcUpdate=new ClaimProcUpdate();
			bool isChanged=false;
			if(claimProc.ProcDate.Date!=claimProcBefore.ProcDate.Date && claimProc.ProcDate.Year>1880) {
				claimProcUpdate.ProcDate=DateOnly.FromDateTime(claimProc.ProcDate);
				isChanged=true;
			}
			if(claimProc.ProvNum!=claimProcBefore.ProvNum) {
				claimProcUpdate.ProvNum=claimProc.ProvNum;
				isChanged=true;
			}
			if(claimProc.ClinicNum!=claimProcBefore.ClinicNum) {
				claimProcUpdate.ClinicNum=claimProc.ClinicNum;
				isChanged=true;
			}
			return isChanged ? claimProcUpdate : null;
		}

		///<summary>CLAIMS-MOVE-13 (S11): ProcFieldsToRows for a row whose date, provider or clinic differs from claimProcBefore; claimProcBefore then
		///takes the values sent, so a later call for the same row sends only what changed after. True when nothing was to send or it was saved.
		///</summary>
		public static bool SendProcFieldsToRow(ClaimProc claimProc,ClaimProc claimProcBefore,out string errorText) {
			errorText="";
			ClaimProcUpdate? claimProcUpdate=MakeProcFieldsToRowsUpdate(claimProc,claimProcBefore);
			if(claimProcUpdate==null || claimProc.ClaimProcNum==0) {
				return true;
			}
			if(!UpdateClaimProcFields(claimProc.ClaimProcNum,claimProcUpdate,ApiClaims.ContextProcFieldsToRows,out errorText)) {
				return false;
			}
			claimProcBefore.ProcDate=claimProc.ProcDate;
			claimProcBefore.ProvNum=claimProc.ProvNum;
			claimProcBefore.ClinicNum=claimProc.ClinicNum;
			return true;
		}
		#endregion Claim procedures

		#region Batch Insurance Payment
		///<summary>Tests only: reads a claim's procedures instead of the database (ClaimProcs.RefreshForClaim).</summary>
		public static Func<long,List<ClaimProc>>? FuncReadClaimProcsOverride { get; set; }

		///<summary>Every row of the claim, the labs too.</summary>
		internal static List<ClaimProc> ReadRows(long claimNum) {
			return FuncReadClaimProcsOverride!=null ? FuncReadClaimProcsOverride(claimNum) : ClaimProcs.RefreshForClaims(new List<long> { claimNum });
		}

		private static List<ClaimProc> ReadClaimProcs(long claimNum) {
			return FuncReadClaimProcsOverride!=null ? FuncReadClaimProcsOverride(claimNum) : ClaimProcs.RefreshForClaim(claimNum);
		}

		///<summary>ClaimProcs.AttachToPayment through attachClaimsToClaimPayment, then the claim's row (setClaimPaymentRowOrder), as the program's one
		///UPDATE sets both: how many of the claim's rows are on the payment afterwards (0 when none was attached, or the API refused, which is logged).
		///</summary>
		public static long AttachToPayment(long claimNum,long claimPaymentNum,int paymentRow) {
			try {
				ApiClaims.AttachClaimsToClaimPayment(claimPaymentNum,new List<long> { claimNum });
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: attachClaimsToClaimPayment of claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" to payment "
					+claimPaymentNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				return 0;
			}
			long countAttached=ReadClaimProcs(claimNum).Count(x => x.ClaimPaymentNum==claimPaymentNum);
			if(countAttached>0) {
				SetPaymentRowOrderLogged(claimPaymentNum,new List<(long,int)> { (claimNum,paymentRow) });
			}
			return countAttached;
		}

		///<summary>As AttachToPayment for all the claims that were selected, in one call each for the attaching, for what is on the payment then and for the order, however many claims there are. funcReadAttached: the
		///claims on the payment now. Returns those of listClaimNums that are on it, in their order. Throws ApiException when the API refused to attach them; what comes after that is only logged.</summary>
		public static List<long> AttachClaimsInOne(long claimPaymentNum,IReadOnlyList<long> listClaimNums,int paymentRowFirst,Func<IEnumerable<long>> funcReadAttached) {
			ApiClaims.AttachClaimsToClaimPayment(claimPaymentNum,listClaimNums.ToList());
			List<long> listAttached;
			try {
				HashSet<long> hashSetAttached=funcReadAttached().ToHashSet();
				listAttached=listClaimNums.Where(hashSetAttached.Contains).Distinct().ToList();
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: the claims of payment "+claimPaymentNum.ToString(CultureInfo.InvariantCulture)+" not read after claims were attached: "+ex.ToLogLine());
				return listClaimNums.Distinct().ToList();//they are attached; the window shows them as soon as it has an answer
			}
			if(listAttached.Count>0) {
				SetPaymentRowOrderLogged(claimPaymentNum,listAttached.Select((x,i) => (x,paymentRowFirst+i)).ToList());
			}
			return listAttached;
		}

		///<summary>CLAIMS-MOVE-12 (F9): ClaimProcs.SetPaymentRow through setClaimPaymentRowOrder: the order is cosmetic (the batch window's rows), so a
		///failure is logged with the IDs only and the window goes on, as the program's UPDATE could not fail.</summary>
		public static void SetPaymentRowOrderLogged(long claimPaymentNum,List<(long claimNum,int paymentRow)> listRows) {
			try {
				ApiClaims.SetClaimPaymentRowOrder(claimPaymentNum,listRows);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: setClaimPaymentRowOrder of payment "+claimPaymentNum.ToString(CultureInfo.InvariantCulture)+" for claims "
					+string.Join(",",listRows.Select(x => x.claimNum.ToString(CultureInfo.InvariantCulture)))+" failed: "+ex.ToLogLine()
					+"; the rows keep their order.");
			}
		}
		#endregion Batch Insurance Payment

		#region Claim tracking
		///<summary>The custom tracking window's edit of an existing entry (ClaimTrackings.Update) through updateClaimTracking: the note, the status, the
		///error code and the user, set in memory on the entry as the window sets them. Throws ApiException.</summary>
		public static void UpdateClaimTracking(ClaimTracking claimTracking,string note,long trackingDefNum,long trackingErrorDefNum,long userNum) {
			JsonObject MakeJson(string noteOf,long trackingDefNumOf,long trackingErrorDefNumOf) => new JsonObject { ["Note"]=noteOf,["TrackingDefNum"]=trackingDefNumOf,["TrackingErrorDefNum"]=trackingErrorDefNumOf };
			ApiClaims.UpdateClaimTracking(claimTracking.ClaimTrackingNum,new ClaimTrackingUpdate { Note=note,TrackingDefNum=trackingDefNum,
				TrackingErrorDefNum=trackingErrorDefNum,UserNum=userNum },x => StoredRowCheck.ThrowIfChanged(ApiOperations.UpdateClaimTracking.OperationId,"tracking entry",x,
				MakeJson(claimTracking.Note??"",claimTracking.TrackingDefNum,claimTracking.TrackingErrorDefNum),MakeJson(note,trackingDefNum,trackingErrorDefNum),DateTime.MinValue,null));
			claimTracking.Note=note;
			claimTracking.TrackingDefNum=trackingDefNum;
			claimTracking.TrackingErrorDefNum=trackingErrorDefNum;
			claimTracking.UserNum=userNum;
		}
		#endregion Claim tracking
	}

	///<summary>CLAIMS-MOVE-7: the insurance payment windows' writes of a claim payment: with the claims area served, through createClaimPayment,
	///updateClaimPayment and deleteClaimPayment; otherwise ClaimPayments' own methods, unchanged. A refusal throws ApplicationException in the API's
	///words, as the program's own methods throw theirs, so the windows show it as before.</summary>
	public static class ClaimPaymentsRouted {
		///<summary>ClaimPayments.Insert: the payment's number, and what the API set (IsPartial, the entering user, the entry date), on claimPayment.
		///CLAIMS-MOVE-13 (S7): a payment the window put on its automatic deposit (DepositNum set before the insert, as ClaimPayments.Insert stores
		///it) is made on it by createClaimPayment, which checks the deposit's amount as the update does. isWithFieldsMissing: staff saved although required fields were empty, which the API enters
		///in the Audit Trail (AuditTrailMembers.AreTaken).</summary>
		public static long Insert(ClaimPayment claimPayment,ClaimPaymentAutoDeposit? autoDeposit=null,bool isWithFieldsMissing=false) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				return ClaimPayments.Insert(claimPayment);
			}
			Api.ClaimPayment claimPaymentApi;
			JsonObject jsonObjectCreate=ClaimsEditRouted.MakeClaimPaymentJson(claimPayment);
			SetFieldsMissing(jsonObjectCreate,isWithFieldsMissing);
			try {
				claimPaymentApi=autoDeposit!=null ? SaveWithDeposit(claimPayment,jsonObjectCreate,autoDeposit) : ApiClaims.CreateClaimPayment(jsonObjectCreate,claimPayment);
			}
			catch(ApiException ex) {
				throw Refused("createClaimPayment",0,ex);
			}
			claimPayment.ClaimPaymentNum=claimPaymentApi.ClaimPaymentNum??0;
			CopyApiColumns(claimPaymentApi,claimPayment);
			return claimPayment.ClaimPaymentNum;
		}

		///<summary>ClaimPayments.Update: the payment's columns with its deposit (G21); IsPartial as the API answers it. isDepNew is the program's (a new deposit's own check); the API works it out itself and checks the deposit's
		///amount in the program's words. A CheckDate changed with claims attached moves their DateCP (SynchDateCP), and the security log is the
		///window's (InsPayCreate on a just-made payment's first save, InsPayEdit otherwise), both the API's. claimPaymentRead: the payment as the window was opened on it; when something of it that this save
		///would write over was changed since, it is refused (StoredRowCheck).</summary>
		public static void Update(ClaimPayment claimPayment,bool isDepNew=false,ClaimPaymentAutoDeposit? autoDeposit=null,bool isWithFieldsMissing=false,ClaimPayment? claimPaymentRead=null) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				ClaimPayments.Update(claimPayment,isDepNew);
				return;
			}
			JsonObject jsonObjectUpdate=ClaimsEditRouted.MakeClaimPaymentJson(claimPayment,isUpdate:true);
			SetFieldsMissing(jsonObjectUpdate,isWithFieldsMissing);
			Action<Api.ClaimPayment>? actionRead=null;
			if(claimPaymentRead!=null) {
				JsonObject jsonObjectNew=(JsonObject)jsonObjectUpdate.DeepClone();
				JsonObject jsonObjectRead=ClaimsEditRouted.MakeClaimPaymentJson(claimPaymentRead,isUpdate:true);
				jsonObjectRead["Note"]=claimPaymentRead.Note;//as it is stored
				actionRead=x => StoredRowCheck.ThrowIfChanged(ApiOperations.UpdateClaimPayment.OperationId,"insurance payment",x,jsonObjectRead,jsonObjectNew,claimPaymentRead.SecDateTEdit,x.SecDateTEdit);
			}
			if(autoDeposit!=null) {
				try {
					CopyApiColumns(SaveWithDeposit(claimPayment,jsonObjectUpdate,autoDeposit,actionRead),claimPayment);
				}
				catch(ApiException ex) {
					throw Refused("updateClaimPayment",claimPayment.ClaimPaymentNum,ex);
				}
				return;
			}
			UpdateServed(claimPayment,jsonObjectUpdate,null,actionRead);
		}

		///<summary>The note of a stored payment alone, for the answer of a card that was run on it. claimPaymentRead: as in Update.</summary>
		public static void UpdateNote(ClaimPayment claimPayment,ClaimPayment claimPaymentRead) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				ClaimPayments.Update(claimPayment);
				return;
			}
			const string NOTE=nameof(ClaimPaymentToUpdate.Note);
			JsonObject jsonObjectUpdate=new JsonObject { [NOTE]=ClaimsEditRouted.MakeClaimPaymentJson(claimPayment,isUpdate:true)[NOTE]?.DeepClone() };
			JsonObject jsonObjectRead=new JsonObject { [NOTE]=claimPaymentRead.Note };
			JsonObject jsonObjectNew=(JsonObject)jsonObjectUpdate.DeepClone();
			UpdateServed(claimPayment,jsonObjectUpdate,null,x => StoredRowCheck.ThrowIfChanged(ApiOperations.UpdateClaimPayment.OperationId,"insurance payment",x,jsonObjectRead,jsonObjectNew,
				claimPaymentRead.SecDateTEdit,x.SecDateTEdit));
		}

		private static void SetFieldsMissing(JsonObject jsonObject,bool isWithFieldsMissing) {
			if(isWithFieldsMissing) {
				jsonObject[nameof(ClaimPaymentToUpdate.SavedWithRequiredFieldsMissing)]=true;
			}
		}

		///<summary>The batch window's close, which finishes a partial payment whose claims come to its amount. IsPartial is sent alone: whoever may only enter insurance payments, or gave the check an
		///old date, finishes what they made, but the API asks Insurance Payment Edit as soon as anything else would change, such as a card number that an earlier version left in the note.
		///Refused, the payment is partial still, and the next close tries again.</summary>
		public static void Finish(ClaimPayment claimPayment) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				claimPayment.IsPartial=false;
				try {
					ClaimPayments.Update(claimPayment);
				}
				catch {
					claimPayment.IsPartial=true;
					throw;
				}
				return;
			}
			UpdateServed(claimPayment,new JsonObject { ["IsPartial"]=false },null);
			claimPayment.IsPartial=false;
		}

		///<summary>MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.25): whether an insurance payment and its automatic deposit are saved in one call.</summary>
		public static bool IsAutoDepositServed() {
			if(!ApiClaims.IsClaimsAreaServed()) {
				return false;
			}
			if(ApiRouting.FuncIsRoutedOverride!=null) {
				return true;
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilities();
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,"/claimpayments","AutoDeposit");
		}

		///<summary>The insurance payment and its automatic deposit in one save: a payment that is refused leaves no deposit, and a save that got no answer is the same save again. The payment gets
		///its deposit's number.</summary>
		private static Api.ClaimPayment SaveWithDeposit(ClaimPayment claimPayment,System.Text.Json.Nodes.JsonObject body,ClaimPaymentAutoDeposit autoDeposit,
			Action<Api.ClaimPayment>? actionRead=null)
		{
			body["AutoDeposit"]=Api.Procs.ProcedureCalls.ToBody(autoDeposit);
			if(claimPayment.DepositNum==0) {
				body.Remove("DepositNum");//the API makes one; with a number beside it, it refuses
			}
			Api.ClaimPayment claimPaymentApi=claimPayment.ClaimPaymentNum==0 ? ApiClaims.CreateClaimPayment(body,claimPayment)
				: ApiClaims.UpdateClaimPayment(claimPayment.ClaimPaymentNum,body,null,claimPayment,actionRead)??new Api.ClaimPayment();
			claimPayment.DepositNum=claimPaymentApi.DepositNum??0;
			return claimPaymentApi;
		}

		///<summary>CLAIMS-MOVE-13 (S8): Edit Deposit's save of a payment it puts on its deposit (ClaimPayments.Update in FormDepositEdit): with the
		///area served, updateClaimPayment with Context DepositEdit and DepositNum alone, which needs Deposit Slips only, as Edit Deposit checks it.
		///isDepNew is the program's, as in Update.</summary>
		public static void UpdateDeposit(ClaimPayment claimPayment,bool isDepNew=false) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				ClaimPayments.Update(claimPayment,isDepNew);
				return;
			}
			UpdateServed(claimPayment,new System.Text.Json.Nodes.JsonObject { ["DepositNum"]=claimPayment.DepositNum },ApiClaims.ContextDepositEdit);
		}

		private static void UpdateServed(ClaimPayment claimPayment,System.Text.Json.Nodes.JsonObject jsonObjectUpdate,string? context,Action<Api.ClaimPayment>? actionRead=null) {
			Api.ClaimPayment? claimPaymentApi;
			try {
				claimPaymentApi=ApiClaims.UpdateClaimPayment(claimPayment.ClaimPaymentNum,jsonObjectUpdate,context,claimPayment,actionRead);
			}
			catch(ApiException ex) {
				throw Refused("updateClaimPayment",claimPayment.ClaimPaymentNum,ex);
			}
			if(claimPaymentApi!=null) {
				CopyApiColumns(claimPaymentApi,claimPayment);
			}
		}

		///<summary>Deposits.DetachFromDeposit's and Deposits.Delete's claim payment part (UPDATE claimpayment SET DepositNum=0) through
		///updateClaimPayment with DepositNum 0 (G21; CLAIMS-MOVE-13, S8: Context DepositEdit, Deposit Slips only, as Edit Deposit checks it), each
		///payment read from the database; one no longer on the deposit is skipped, as the program's WHERE skips it. Throws ApplicationException in
		///the API's words.</summary>
		public static void DetachFromDeposit(long depositNum,IEnumerable<long> listClaimPaymentNums,Func<long,ClaimPayment?>? funcRead=null) {
			funcRead??=ClaimPayments.GetOne;
			foreach(long claimPaymentNum in listClaimPaymentNums.Distinct().ToList()) {
				ClaimPayment? claimPayment=funcRead(claimPaymentNum);
				if(claimPayment==null || claimPayment.DepositNum!=depositNum) {
					continue;
				}
				claimPayment.DepositNum=0;
				UpdateDeposit(claimPayment);
			}
		}

		///<summary>The claims on it as they are stored now. Null: the payment is gone. Throws ApiException.</summary>
		public static List<ClaimPaySplit>? ReadClaimsOf(long claimPaymentNum) {
			return Api.ClaimsArea.InsurancePaymentReads.IsOn() ? Api.ClaimsArea.InsurancePaymentReads.Read(claimPaymentNum)?.ListClaims.ToList() : Claims.GetAttachedToPayment(claimPaymentNum);
		}

		///<summary>Delete of a payment that the user looked at: refused, with nothing done, when somebody else changed it or its claims since. claimPaymentShown, listClaimsShown: as they were shown when the user
		///pressed Delete, before the question. One that is gone already is quiet, as in Delete.</summary>
		public static void DeleteShown(ClaimPayment claimPaymentShown,IReadOnlyCollection<ClaimPaySplit> listClaimsShown,Func<long,List<ClaimPaySplit>?>? funcReadClaims=null) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				ClaimPayments.Delete(claimPaymentShown);
				return;
			}
			DeleteServed(claimPaymentShown,isWithEobs:false,x => StoredRowCheck.ThrowIfPaymentToDeleteChanged(ApiOperations.DeleteClaimPayment.OperationId,x,claimPaymentShown,listClaimsShown,
				(funcReadClaims??ReadClaimsOf)(claimPaymentShown.ClaimPaymentNum)));
		}

		///<summary>ClaimPayments.Delete: its claim procedures detached, an automatic deposit removed, the security log, all the API's. For a payment that this user has just made; else DeleteShown.</summary>
		public static void Delete(ClaimPayment claimPayment) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				ClaimPayments.Delete(claimPayment);
				return;
			}
			DeleteServed(claimPayment,isWithEobs:false);
		}

		///<summary>MA-ROUTE-FORMS: a new payment whose entry is cancelled, with the EOBs that were scanned into it, files and rows (owner, 2026-12-24: without a permission of their own). With images routed
		///the API does both in one; else the EOBs are the program's, and go first, because Delete refuses a payment that has some. Nothing is deleted when the payment cannot be.</summary>
		public static void DeleteCancelled(ClaimPayment claimPayment) {
			if(ImagesCalls.IsOn() && ApiClaims.IsClaimsAreaServed()) {
				DeleteServed(claimPayment,isWithEobs:true);
				return;
			}
			ImageStore.DeleteEobAttachesOfCancelledPayment(claimPayment);
			Delete(claimPayment);
		}

		///<summary>In the detail of a delete that is refused because the payment has EOBs (ClaimPayments.Delete's words, which are the API's too).</summary>
		private const string TextEobsAttached="EOBs are attached";

		///<summary>A new payment that can no longer be deleted together with its EOBs. hours: for how long it can after it was entered; null when not known.</summary>
		public static string GetTextDeleteTimeOver(int? hours) {
			string howLong=hours==null ? "That is possible only for some time after it was entered."
				: hours.Value==0 ? "That is possible only as long as the user who entered it stays signed in."
				: "That is possible for "+(hours.Value==1 ? "1 hour" : hours.Value.ToString(CultureInfo.CurrentCulture)+" hours")+" after it was entered, or as long as the user who entered it stays signed in.";
			return "The time in which this payment could be deleted together with its EOBs has passed. "+howLong+"\r\nNothing was deleted. Delete its EOBs first, then the payment.";
		}

		private static void DeleteServed(ClaimPayment claimPayment,bool isWithEobs,Action<Api.ClaimPayment>? actionRead=null) {
			bool isPartialNow=false;
			try {
				ApiClaims.DeleteClaimPayment(claimPayment.ClaimPaymentNum,isWithEobs,x => {
					isPartialNow=x.IsPartial==true;
					actionRead?.Invoke(x);
				});
			}
			catch(ApiException ex) when(ex.Status==404) {
				//Gone already: the program's Delete returns quietly when the row is missing.
			}
			catch(ApiException ex) when(isWithEobs && isPartialNow && ex.Code==ApiClaims.CodeClaimPaymentDeleteRefused && ex.UserDetail.Contains(TextEobsAttached,StringComparison.Ordinal)) {
				//The EOBs were to go with it, and the payment is still a new one: what is over is the time for that, which the refusal does not say.
				throw Refused("deleteClaimPayment",claimPayment.ClaimPaymentNum,ex,GetTextDeleteTimeOver(ApiClaims.ReadClaimPaymentCancelHours()));
			}
			catch(ApiException ex) {
				throw Refused("deleteClaimPayment",claimPayment.ClaimPaymentNum,ex);
			}
		}

		///<summary>Whether the API writes the payment windows' security log (with the area served: the specification's create, update and delete
		///write it as the program's window does); the windows then write none of their own.</summary>
		public static bool IsLogTheApis() {
			return ApiClaims.IsClaimsAreaServed();
		}

		///<summary>The line of the batch payment window as it closes. The program's own only: the API writes it with each save, and of a window that was closed as it was opened there is nothing to say. isChanged:
		///the payment, its claims, their order or its EOBs, in this window. Never throws for an API that is away: what was saved is saved.</summary>
		public static void LogClosed(long claimPaymentNum,bool isNew,bool isChanged) {
			if((!isNew && !isChanged) || Eclaims.OpenPmsApiClearinghouse.IsClaimsAreaTheApis()) {
				return;
			}
			Api.SecurityArea.AuditTrailLines.EnterOwn(() => SecurityLogs.MakeLogEntry(isNew ? EnumPermType.InsPayCreate : EnumPermType.InsPayEdit,0,
				RecordReferenceText.Capitalize(RecordReferenceText.Of(RecordKind.InsPayment,claimPaymentNum))));//NAMES-2
		}

		private static void CopyApiColumns(Api.ClaimPayment claimPaymentApi,ClaimPayment claimPayment) {
			if(claimPaymentApi.IsPartial!=null) {
				claimPayment.IsPartial=claimPaymentApi.IsPartial.Value;
			}
			if(claimPaymentApi.SecUserNumEntry!=null) {
				claimPayment.SecUserNumEntry=claimPaymentApi.SecUserNumEntry.Value;
			}
			if(claimPaymentApi.SecDateEntry!=null) {
				claimPayment.SecDateEntry=claimPaymentApi.SecDateEntry.Value.ToDateTime(TimeOnly.MinValue);
			}
			if(claimPaymentApi.SecDateTEdit!=null) {//the window behind may open it again without reading it
				claimPayment.SecDateTEdit=PracticeClock.FromApi(claimPaymentApi.SecDateTEdit);
			}
		}

		///<summary>text: in place of the API's own words.</summary>
		private static ApplicationException Refused(string operationId,long claimPaymentNum,ApiException apiException,string? text=null) {
			ApiLog.Write("CLAIMS-MOVE: "+operationId+" for insurance payment "+claimPaymentNum.ToString(CultureInfo.InvariantCulture)+" refused: "
				+apiException.ToLogLine());
			return new ApplicationException(text??ClaimsAreaRouted.GetPlainText(apiException),apiException);//NAMES-API: an exception's message is logged: numbers only
		}
	}
}

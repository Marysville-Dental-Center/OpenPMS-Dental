// CLAIMS-MOVE-11 (docs/specs/claims-move-program.md, sections 4.1, 4.6 and 8; gaps G27, G28 and G29, answered by OpenPMS-Dental-API 8d73825):
// the last writers that were refused with the claims area served. Edit Procedure's Add Estimate (createClaimProcEstimate, its Cancel through
// deleteClaimProc with the case AddEstimateCancel), Edit Insurance Adjustment's Add and save (createInsuranceAdjustment, updateClaimProc on the
// adjustment row), and an eligibility request from the program with the 270 window's Delete (requestEligibility, deleteEligibilityRequest). Each
// leaves the caller's objects as the program's own code leaves them; a refusal is logged with its code and given back in the API's words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static partial class ClaimsLeftoversRouted {
		#region Edit Procedure's Add Estimate (G27)
		///<summary>G27: Edit Procedure's Add Estimate (butAddEstimate_Click: ClaimProcs.CreateEst for the plan and subscriber picked, a capitation row's
		///amounts, ComputeBaseEst with the window's procedure) through createClaimProcEstimate: the window's procedure as it is now (procedureWindow,
		///the typed fee procFeeTyped among its values, as the program's capitation step reads the fee box), History when the window's opener gave it a
		///history list. The row is then read back (funcRead), IsNew when the API made it now (Created), as the program's claimProc.IsNew; the plan's
		///row the procedure had is answered unchanged (Created false), as the window opens it. Null with errorText when refused. *Deviation:* the API
		///saves what ComputeBaseEst computes on the new row at once (the program holds it in memory until the Claim Procedure window's OK), and the
		///window's loop list is not sent (the operation takes none; design section 8).</summary>
		public static ClaimProc? AddEstimate(Procedure procedureWindow,double procFeeTyped,long planNum,long insSubNum,bool hasHistory,
			Func<long,ClaimProc?> funcRead,out string errorText)
		{
			errorText="";
			CreateClaimProcEstimateRequestProcedure requestProcedure=new CreateClaimProcEstimateRequestProcedure();
			ClaimEstimatesRouted.CopyByName(procedureWindow,requestProcedure);
			requestProcedure.IsLingualClassV=null;//no column: the API told it beside the row, no estimate depends on it, and it is refused among an estimate's values
			requestProcedure.ProcFee=(decimal)Math.Round(procFeeTyped,2);
			CreateClaimProcEstimateResponse response;
			try {
				response=ApiClaims.CreateClaimProcEstimate(new CreateClaimProcEstimateRequest { ProcNum=procedureWindow.ProcNum,PlanNum=planNum,
					InsSubNum=insSubNum,Procedure=requestProcedure,History=hasHistory ? true : (bool?)null });
			}
			catch(ApiException ex) {
				Refused("createClaimProcEstimate","procedure "+Num(procedureWindow.ProcNum),ex,out errorText);
				return null;
			}
			long claimProcNum=response.ClaimProc.ClaimProcNum??0;
			ClaimProc? claimProc=claimProcNum>0 ? funcRead(claimProcNum) : null;
			if(claimProc==null) {
				errorText=Lans.g("ClaimsLeftoversRouted","The OpenPMS API made the estimate, but it could not be read.");
				return null;
			}
			claimProc.IsNew=response.Created;
			return claimProc;
		}

		///<summary>G27: the Claim Procedure window's Cancel after Add Estimate made a row (ClaimProcs.Delete) through deleteClaimProc, the case
		///AddEstimateCancel (InsWriteOffEdit at the procedure's DateEntryC, as the Add checked it). False with errorText when refused.</summary>
		public static bool CancelAddedEstimate(ClaimProc claimProc,out string errorText) {
			errorText="";
			try {
				ApiClaims.DeleteClaimProc(claimProc.ClaimProcNum,ApiClaims.ContextAddEstimateCancel);
				return true;
			}
			catch(ApiException ex) {
				return Refused("deleteClaimProc","claim procedure "+Num(claimProc.ClaimProcNum),ex,out errorText);
			}
		}
		#endregion Edit Procedure's Add Estimate (G27)

		#region Edit Insurance Adjustment (G28)
		///<summary>G28: Edit Insurance Adjustment's save (FormInsAdj.butSave_Click), the window's values already in claimProc: a new row
		///(ClaimProcs.Insert of the row CreateInsPlanAdjustment made) through createInsuranceAdjustment, its number then on claimProc as Insert sets
		///it; an existing row (ClaimProcs.Update) through updateClaimProc with only ProcDate, InsPayAmt and DedApplied (its ETag from getClaimProc).
		///No permission, as the window checks none. False with errorText when refused (nothing saved). CLAIMS-MOVE-13 (S22): a blank date is sent
		///as 0001-01-01 ("no date"), so Add and an edit store no date, as the program's MinValue. claimProcRead: a stored one as the window was opened on it (StoredRowCheck).</summary>
		public static bool SaveInsAdjustment(ClaimProc claimProc,bool isNew,out string errorText,ClaimProc? claimProcRead=null) {
			errorText="";
			DateOnly dateProc=claimProc.ProcDate.Year<1880 ? DateOnly.MinValue : DateOnly.FromDateTime(claimProc.ProcDate);
			decimal insPayAmt=(decimal)Math.Round(claimProc.InsPayAmt,2);
			decimal dedApplied=(decimal)Math.Round(claimProc.DedApplied,2);
			if(isNew) {
				Api.ClaimProc claimProcApi;
				try {
					claimProcApi=ApiClaims.CreateInsuranceAdjustment(new CreateInsuranceAdjustmentRequest { PatNum=claimProc.PatNum,PlanNum=claimProc.PlanNum,
						InsSubNum=claimProc.InsSubNum,ProcDate=dateProc,InsPayAmt=insPayAmt,DedApplied=dedApplied,
						InsEditLog=IsInsAdjustmentLogged() ? true : (bool?)null },claimProc);
				}
				catch(ApiException ex) when(Api.Ledger.MoneySaves.IsMaybeUnfinishedSave(ex)) {
					Refused("createInsuranceAdjustment","plan "+Num(claimProc.PlanNum),ex,out _);
					errorText=Lans.g("FormInsAdj","The OpenPMS API did not answer, so this adjustment may be saved already.")+"\r\n\r\n"
						+Lans.g("FormInsAdj","Press Save again: it is not saved twice. Or close the window, and look in the list of adjustments first.");
					return false;
				}
				catch(ApiException ex) {
					return Refused("createInsuranceAdjustment","plan "+Num(claimProc.PlanNum),ex,out errorText);
				}
				claimProc.ClaimProcNum=claimProcApi.ClaimProcNum??0;
				return true;
			}
			try {
				ApiClaims.UpdateClaimProc(claimProc.ClaimProcNum,new ClaimProcUpdate { ProcDate=dateProc,InsPayAmt=insPayAmt,DedApplied=dedApplied },
					isInsEditLog:IsInsAdjustmentLogged(),actionRead:claimProcRead==null ? (Action<Api.ClaimProc>?)null : x => StoredRowCheck.ThrowIfChanged(ApiOperations.UpdateClaimProc.OperationId,"insurance adjustment",x,
						MakeInsAdjustmentJson(claimProcRead),MakeInsAdjustmentJson(claimProc),claimProcRead.SecDateTEdit,x.SecDateTEdit));
				return true;
			}
			catch(ApiException ex) {
				return Refused("updateClaimProc","claim procedure "+Num(claimProc.ClaimProcNum),ex,out errorText);
			}
		}

		private static System.Text.Json.Nodes.JsonObject MakeInsAdjustmentJson(ClaimProc claimProc) {
			return new System.Text.Json.Nodes.JsonObject { ["ProcDate"]=DateOnly.FromDateTime(claimProc.ProcDate).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
				["InsPayAmt"]=(decimal)Math.Round(claimProc.InsPayAmt,2),["DedApplied"]=(decimal)Math.Round(claimProc.DedApplied,2) };
		}
		#endregion Edit Insurance Adjustment (G28)

		#region Eligibility (G29)
		///<summary>Tests only: reads a transaction instead of the database (Etranss.GetEtrans).</summary>
		public static Func<long,Etrans?>? FuncReadEtransOverride { get; set; }

		private static Etrans? ReadEtrans(long etransNum) {
			if(etransNum<=0) {
				return null;
			}
			return FuncReadEtransOverride!=null ? FuncReadEtransOverride(etransNum) : Etranss.GetEtrans(etransNum);
		}

		///<summary>G29: x270Controller.RequestBenefits with the claims area served, through requestEligibility, the only eligibility path then (the
		///program builds, sends and records nothing; the CH-API transport is not used): the patient, plan and subscriber, the clinic whose clearinghouse
		///settings apply (clinicNum, as the caller's Clearinghouses.OverrideFields used it), and the Insurance Plan window's values not saved yet
		///(GroupNum, SubscriberID, CarrierNum). Returns the 270 as the program's RequestBenefits returns it (read back, with its note, AckEtransNum and
		///the answer as AckEtrans with its MessageText, which the batch insurance verification reads), or null with error: the payer's answer not come
		///yet (the 270's pending note) or an answer that is an error (997, 999, 277, 835 or the 271's processing error: the 270's note). Throws
		///ApplicationException in the API's words when refused (missing information, no default clearinghouse, a connection failure or an answer that
		///is not X12, the 270 then deleted by the API), as the program's RequestBenefits throws. CLAIMS-MOVE-12 (F28): cancellationToken (the
		///Insurance Plan window's Cancel) stops waiting for the answer; once cancelled nothing is read back (no database command starts on this
		///thread after a Cancel, as with the program's own transport) and null comes back with the pending note (the answer comes later).</summary>
		public static Etrans? RequestBenefits(long patNum,InsPlan insPlan,InsSub insSub,Carrier? carrier,long clinicNum,out string error,
			System.Threading.CancellationToken cancellationToken=default)
		{
			error="";
			RequestEligibilityResponse response;
			try {
				response=ApiClaims.RequestEligibility(MakeEligibilityRequest(patNum,insPlan,insSub,carrier,clinicNum),cancellationToken);
			}
			catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) {
				error=Eclaims.OpenPmsApiClearinghouse.MessagePending;
				return null;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: requestEligibility for plan "+Num(insPlan.PlanNum)+" refused: "+ex.ToLogLine());
				throw new ApplicationException(ClaimsAreaRouted.GetPlainText(ex),ex);//NAMES-API: an exception's message is logged: numbers only
			}
			if(cancellationToken.IsCancellationRequested) {
				error=Eclaims.OpenPmsApiClearinghouse.MessagePending;
				return null;
			}
			return MakeEligibilityResult(patNum,insPlan,insSub,response,out error);
		}

		///<summary>requestEligibility's body for RequestBenefits.</summary>
		public static RequestEligibilityRequest MakeEligibilityRequest(long patNum,InsPlan insPlan,InsSub insSub,Carrier? carrier,long clinicNum) {
			return new RequestEligibilityRequest { PatNum=patNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,
				ClinicNum=clinicNum>0 ? clinicNum : (long?)null,GroupNum=insPlan.GroupNum??"",SubscriberID=insSub.SubscriberID??"",
				CarrierNum=(carrier!=null && carrier.CarrierNum>0) ? carrier.CarrierNum : insPlan.CarrierNum>0 ? insPlan.CarrierNum : (long?)null };
		}

		///<summary>The answer as the program's RequestBenefits leaves it: null with error for a pending or an error answer, else the 270 read back
		///with the answer attached.</summary>
		public static Etrans? MakeEligibilityResult(long patNum,InsPlan insPlan,InsSub insSub,RequestEligibilityResponse response,out string error) {
			error="";
			if(response.Pending) {
				error=string.IsNullOrEmpty(response.Note) ? Eclaims.OpenPmsApiClearinghouse.MessagePending : response.Note!;
				return null;
			}
			if(!string.IsNullOrEmpty(response.Error)) {
				error=response.Error!;
				return null;
			}
			Etrans etrans270=ReadEtrans(response.EtransNum)??new Etrans { EtransNum=response.EtransNum,PatNum=patNum,PlanNum=insPlan.PlanNum,
				InsSubNum=insSub.InsSubNum,Etype=EtransType.BenefitInquiry270,DateTimeTrans=DateTime.Now };
			etrans270.Note=response.Note??etrans270.Note;
			etrans270.AckEtransNum=response.AckEtransNum??etrans270.AckEtransNum;
			Etrans etransAck=ReadEtrans(etrans270.AckEtransNum)??new Etrans { EtransNum=etrans270.AckEtransNum,PatNum=patNum,PlanNum=insPlan.PlanNum,
				InsSubNum=insSub.InsSubNum,DateTimeTrans=DateTime.Now };
			if(!string.IsNullOrEmpty(response.AckEtype) && Enum.TryParse(response.AckEtype,ignoreCase:false,out EtransType etransType)) {
				etransAck.Etype=etransType;
			}
			etransAck.MessageText=response.X12??"";//Not a column: what the batch insurance verification reads, as the program's RequestBenefits sets it.
			etrans270.AckEtrans=etransAck;
			return etrans270;
		}

		///<summary>G29: the 270 window's Delete (FormEtrans270Edit.butDelete_Click: the 271 and the 270 with their message texts) through
		///deleteEligibilityRequest, its ETag from getEtrans. False with errorText when refused.</summary>
		public static bool DeleteEligibilityRequest(long etransNum,out string errorText) {
			errorText="";
			try {
				ApiClaims.DeleteEligibilityRequest(etransNum);
				return true;
			}
			catch(ApiException ex) {
				return Refused("deleteEligibilityRequest","etrans "+Num(etransNum),ex,out errorText);
			}
		}
		#endregion Eligibility (G29)
	}
}

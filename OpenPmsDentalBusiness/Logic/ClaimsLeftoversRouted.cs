// CLAIMS-MOVE-10 (docs/specs/claims-move-program.md, sections 4.1, 4.3 and 8): the writers the close audit found still writing the claims area's
// tables with the area served by the OpenPMS API: Edit Claim's Delete (deleteClaimWithProcedures), a preauthorization's rows set back to Preauth
// by the claim's check (updateClaimProc), Overpaid/Underpaid and its To Supplemental (setPendingSupplementalClaimProc, deleteClaimProc), a new
// claim's incomplete procedures taken off (deleteClaimProc, cancelNewClaim), the Insurance Plan window's adjustment deleted (deleteClaimProc).
// Each calls its operation and leaves the caller's objects as the program's own code leaves them; a refusal is logged with its code and given
// back in the API's words, never thrown. A writer whose operation the specification does not give yet is refused (GetGapRefusalText).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static class ClaimsLeftoversRouted {
		///<summary>What a writer says when the API serves the claims area and the specification has no operation for it yet (design section 8: refused
		///with the gap's number). what names the action, e.g. "Adding an insurance adjustment".</summary>
		public static string GetGapRefusalText(string gap,string what) {
			return what+" is not available while the OpenPMS API keeps the claims: the API cannot do it yet (claims move, gap "+gap+").";
		}

		private static string Num(long num) {
			return num.ToString(CultureInfo.InvariantCulture);
		}

		private static bool Refused(string operationId,string rowText,ApiException ex,out string errorText) {
			ApiLog.Write("CLAIMS-MOVE: "+operationId+" for "+rowText+" refused: "+ex.ToLogLine());
			errorText=ClaimsAreaRouted.GetUserText(ex);
			return false;
		}

		#region Edit Claim
		///<summary>E1: Edit Claim's Delete (ClaimL.DeleteClaimHelper and the ClaimDelete security log) through deleteClaimWithProcedures, its ETag read
		///with getClaim: the API puts the procedures back to estimates or removes them as the program does, detaches the ERAs and writes the log.
		///False with errorText when refused.</summary>
		public static bool DeleteClaim(long claimNum,out string errorText) {
			errorText="";
			try {
				ApiClaims.DeleteClaimWithProcedures(claimNum);
				return true;
			}
			catch(ApiException ex) {
				return Refused("deleteClaimWithProcedures","claim "+Num(claimNum),ex,out errorText);
			}
		}

		///<summary>E7: the claim's check on a preauthorization (ClaimL.ClaimIsValid): each row whose status is not Preauth set to Preauth through
		///updateClaimProc, then in memory as the program's code sets it. A refusal stops at that row (the rows before it are saved and set) and is
		///given back in errorText.</summary>
		public static bool SetPreauthStatus(List<ClaimProc> listClaimProcs,out string errorText) {
			errorText="";
			foreach(ClaimProc claimProc in listClaimProcs.Where(x => x.Status!=ClaimProcStatus.Preauth)) {
				try {
					ApiClaims.UpdateClaimProc(claimProc.ClaimProcNum,new ClaimProcUpdate { Status=nameof(ClaimProcStatus.Preauth) });
				}
				catch(ApiException ex) {
					return Refused("updateClaimProc","claim procedure "+Num(claimProc.ClaimProcNum),ex,out errorText);
				}
				claimProc.Status=ClaimProcStatus.Preauth;
			}
			return true;
		}

		///<summary>E9: a new claim's procedures that are not complete, taken off the claim as Edit Claim's first showing does (ClaimProcs.DeleteMany of
		///their rows): each row through deleteClaimProc; when they are every procedure row of the claim, the claim through cancelNewClaim instead (the
		///API keeps a claim's last procedure, so the program's empty claim cannot be left: the claim is taken back as Cancel takes it, its rows back
		///to estimates; a deviation, design section 8). False with errorText at the first refusal.</summary>
		public static bool DeleteIncompleteProcedures(long claimNum,List<ClaimProc> listClaimProcsOnClaim,List<ClaimProc> listClaimProcsIncomplete,
			out string errorText)
		{
			errorText="";
			HashSet<long> hashSetIncomplete=new HashSet<long>(listClaimProcsIncomplete.Select(x => x.ClaimProcNum));
			if(listClaimProcsOnClaim.Where(x => x.ProcNum!=0).All(x => hashSetIncomplete.Contains(x.ClaimProcNum))) {
				try {
					ApiClaims.CancelNewClaim(claimNum);
					return true;
				}
				catch(ApiException ex) {
					return Refused("cancelNewClaim","claim "+Num(claimNum),ex,out errorText);
				}
			}
			foreach(ClaimProc claimProc in listClaimProcsIncomplete) {
				try {
					ApiClaims.DeleteClaimProc(claimProc.ClaimProcNum);
				}
				catch(ApiException ex) {
					return Refused("deleteClaimProc","claim procedure "+Num(claimProc.ClaimProcNum),ex,out errorText);
				}
			}
			return true;
		}
		#endregion Edit Claim

		#region Overpaid and underpaid
		///<summary>E2: the Overpaid/Underpaid window's save (FormClaimOverpay.Save: DeleteMany, UpdateMany, InsertMany of the pending rows) in the
		///program's order: a pending row the window clears through deleteClaimProc, a pending row it changes and a new one through
		///setPendingSupplementalClaimProc (a new one on its payment row, found by funcGetPaymentRow; a changed one on itself), the amount as the row's
		///InsEstTotalOverride (negative: overpaid). False with errorText at the first refusal; the rows before it are saved.</summary>
		public static bool SaveOverpay(List<ClaimProc> listClaimProcsDelete,List<ClaimProc> listClaimProcsUpdate,List<ClaimProc> listClaimProcsInsert,
			Func<ClaimProc,ClaimProc?> funcGetPaymentRow,out string errorText)
		{
			errorText="";
			foreach(ClaimProc claimProc in listClaimProcsDelete) {
				try {
					ApiClaims.DeleteClaimProc(claimProc.ClaimProcNum);
				}
				catch(ApiException ex) {
					return Refused("deleteClaimProc","claim procedure "+Num(claimProc.ClaimProcNum),ex,out errorText);
				}
			}
			foreach(ClaimProc claimProc in listClaimProcsUpdate) {
				if(!SetPending(claimProc.ClaimProcNum,claimProc.InsEstTotalOverride,out errorText)) {
					return false;
				}
			}
			foreach(ClaimProc claimProc in listClaimProcsInsert) {
				ClaimProc? claimProcPayment=funcGetPaymentRow(claimProc);
				if(claimProcPayment==null) {
					continue;//The program's row is made from its payment row, which the window always has.
				}
				if(!SetPending(claimProcPayment.ClaimProcNum,claimProc.InsEstTotalOverride,out errorText)) {
					return false;
				}
			}
			return true;
		}

		///<summary>The pending row's amount as the request takes it: an overpayment (insEstTotalOverride below 0) as InsOverpay, else InsUnderpay (0 for
		///a Canadian lab's parent row, which the program keeps at 0).</summary>
		public static SetPendingSupplementalClaimProcRequest MakePendingRequest(double insEstTotalOverride) {
			if(insEstTotalOverride<0) {
				return new SetPendingSupplementalClaimProcRequest { InsOverpay=(decimal)Math.Round(-insEstTotalOverride,2) };
			}
			return new SetPendingSupplementalClaimProcRequest { InsUnderpay=(decimal)Math.Round(insEstTotalOverride,2) };
		}

		private static bool SetPending(long claimProcNum,double insEstTotalOverride,out string errorText) {
			errorText="";
			try {
				ApiClaims.SetPendingSupplementalClaimProc(claimProcNum,MakePendingRequest(insEstTotalOverride));
				return true;
			}
			catch(ApiException ex) {
				return Refused("setPendingSupplementalClaimProc","claim procedure "+Num(claimProcNum),ex,out errorText);
			}
		}

		///<summary>E2: To Supplemental (FormClaimOverpay.butToSupplemental_Click: each pending row made a received supplemental payment of its amount,
		///dated today) through setPendingSupplementalClaimProc with ToSupplemental, on each pending row. False with errorText at the first refusal.
		///</summary>
		public static bool ToSupplemental(List<ClaimProc> listClaimProcsPending,out string errorText) {
			errorText="";
			foreach(ClaimProc claimProc in listClaimProcsPending) {
				try {
					ApiClaims.SetPendingSupplementalClaimProc(claimProc.ClaimProcNum,new SetPendingSupplementalClaimProcRequest { ToSupplemental=true });
				}
				catch(ApiException ex) {
					return Refused("setPendingSupplementalClaimProc","claim procedure "+Num(claimProc.ClaimProcNum),ex,out errorText);
				}
			}
			return true;
		}
		#endregion Overpaid and underpaid

		#region Insurance Plan's adjustments
		///<summary>E3: the gap of the Insurance Plan window's adjustments (Add, and an edit's save). The specification's adjustInsuranceBenefits sets
		///the benefit year's totals (it subtracts the practice's own claims and makes the year's adjustment rows one), and updateClaimProc refuses
		///adjustment rows, so neither writes the row as Edit Insurance Adjustment does (design section 8).</summary>
		public const string GapInsAdj="G28";

		///<summary>E3: Edit Insurance Adjustment's Delete (ClaimProcs.Delete) through deleteClaimProc. False with errorText when refused.</summary>
		public static bool DeleteInsAdjustment(ClaimProc claimProc,out string errorText) {
			errorText="";
			try {
				ApiClaims.DeleteClaimProc(claimProc.ClaimProcNum);
				return true;
			}
			catch(ApiException ex) {
				return Refused("deleteClaimProc","claim procedure "+Num(claimProc.ClaimProcNum),ex,out errorText);
			}
		}
		#endregion Insurance Plan's adjustments

		#region Eligibility
		///<summary>E10: the gap of eligibility from the program (x270Controller.RequestBenefits: the 270's batch number, its etrans and message text,
		///the 271's; the 270 window's Delete of both): no operation makes and records them for the program (design section 8).</summary>
		public const string GapEligibility="G29";

		///<summary>E10: the 270 window's note (FormEtrans270Edit's Save, Etranss.Update) through updateEtransNote, its ETag read with getEtrans. False
		///when the claims area is not served (the program's own write runs); throws ApiException when refused.</summary>
		public static bool SaveEligibilityNote(Etrans etrans) {
			return ClaimsEraRouted.SaveNote(etrans,isEraWindowClosed:false);
		}
		#endregion Eligibility
	}
}

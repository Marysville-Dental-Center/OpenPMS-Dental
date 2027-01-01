// CLAIMS-MOVE-10 (docs/specs/claims-move-program.md, sections 4.1, 4.3 and 8): the writers the close audit found still writing the claims area's
// tables with the area served by the OpenPMS API: Edit Claim's Delete (deleteClaimWithProcedures), a preauthorization's rows set back to Preauth
// by the claim's check (updateClaimProc), Overpaid/Underpaid and its To Supplemental (setPendingSupplementalClaimProc, deleteClaimProc), a new
// claim's incomplete procedures taken off (deleteClaimProc, cancelNewClaim), the Insurance Plan window's adjustment deleted (deleteClaimProc).
// Each calls its operation and leaves the caller's objects as the program's own code leaves them; a refusal is logged with its code and given
// back in the API's words, never thrown. CLAIMS-MOVE-11: each call names the caller's case (Context) where the program checks other permissions
// in it, and the last gaps' writers (G27 to G29) are in ClaimsLeftoversRouted.Gaps.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static partial class ClaimsLeftoversRouted {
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
		///Context EditClaim: a preauthorization's Delete needs ClaimView only, as the window enables it. False with errorText when refused. When the
		///answer to the delete got lost, funcIsGone tells whether the claim is gone: then the delete was done, and it is not told as somebody else's. eTagRead: CheckBeforeDelete's.</summary>
		public static bool DeleteClaim(long claimNum,out string errorText,Func<long,bool>? funcIsGone=null,string eTagRead="") {
			errorText="";
			try {
				ApiClaims.DeleteClaimWithProcedures(claimNum,ApiClaims.ContextEditClaim,eTagRead);
				return true;
			}
			catch(ApiException ex) when(ex.OperationId=="deleteClaimWithProcedures" && (ex.Status==0 || ex.IsEarlierTryLost) && funcIsGone?.Invoke(claimNum)==true) {
				ApiLog.Write("CLAIMS-MOVE: the answer to deleteClaimWithProcedures for claim "+Num(claimNum)+" was lost, and the claim is gone: "+ex.ToLogLine());
				return true;
			}
			catch(ApiException ex) {
				return Refused("deleteClaimWithProcedures","claim "+Num(claimNum),ex,out errorText);
			}
		}

		///<summary>Whether deleteClaimWithProcedures deletes a preauthorization's EOBs too, with their files and their lines in the Audit Trail: after everything that can refuse the delete, so that the EOBs are not gone
		///while the claim stays. isServed: whether the claims are saved through the API. When the images are not, the program deletes the EOBs before the claim, as without the API.</summary>
		public static bool AreEobsDeletedWithClaim(bool isServed) {
			return isServed && Api.ImagesArea.ImagesCalls.IsOn();
		}

		///<summary>After the last question of Edit Claim's Delete, before anything is deleted: false, with errorText, when the claim or one of its rows is not as the window's own save left it, for example since it was sent
		///or an ERA came while the question stood. claimSeen: made of the claim after that save. claimRowsKnown: the rows. eTag: read first, for the delete, so that the API refuses what changes after this. funcReadClaim,
		///funcReadRows: as they are stored; they throw ApiException when nobody knows.</summary>
		public static bool CheckBeforeDelete(long claimNum,ClaimSeen claimSeen,ClaimRowsKnown claimRowsKnown,Func<Claim?> funcReadClaim,Func<List<ClaimProc>> funcReadRows,out string eTag,out string errorText) {
			errorText="";
			eTag="";
			List<string> listChanged;
			try {
				eTag=ApiClaims.GetClaimETag(claimNum);
				Claim? claimNow=funcReadClaim();
				List<ClaimProc> listClaimProcsNow=funcReadRows();
				if(claimNow==null) {
					return true;//gone since: the delete finds it so, and that is said there
				}
				listChanged=claimSeen.GetChanged(claimNow);
				if(claimRowsKnown.IsChanged(listClaimProcsNow)) {
					listChanged.Add(Lans.g("FormClaimEdit","its procedures and payments"));
				}
			}
			catch(ApiException ex) {
				return Refused("getClaim","claim "+Num(claimNum),ex,out errorText);
			}
			if(listChanged.Count==0) {
				return true;
			}
			ApiLog.Write("CLAIM-SEEN: claim "+Num(claimNum)+" not deleted: it was changed while the question stood.");
			errorText=GetDeleteChangedText(listChanged);
			return false;
		}

		///<summary>Somebody else, or the program's own work, changed the claim that was to be deleted.</summary>
		public static string GetDeleteChangedText(IEnumerable<string> listChanged) {
			return Lans.g("FormClaimEdit","This claim was changed meanwhile, for example since it was sent or a payment arrived, so it was not deleted. What is different now:")+" "+string.Join(", ",listChanged)+".\r\n\r\n"
				+Lans.g("FormClaimEdit","Close the window and open the claim again to see it as it is now.");
		}

		///<summary>E7: the claim's check on a preauthorization (ClaimL.ClaimIsValid): each row whose status is not Preauth set to Preauth through
		///updateClaimProc (Context PreauthClaimCheck: ClaimView only, as the program writes it with no check of its own), then in memory as the
		///program's code sets it. A refusal stops at that row (the rows before it are saved and set) and is given back in errorText.</summary>
		public static bool SetPreauthStatus(List<ClaimProc> listClaimProcs,out string errorText) {
			errorText="";
			foreach(ClaimProc claimProc in listClaimProcs.Where(x => x.Status!=ClaimProcStatus.Preauth)) {
				try {
					ApiClaims.UpdateClaimProc(claimProc.ClaimProcNum,new ClaimProcUpdate { Status=nameof(ClaimProcStatus.Preauth) },
						ApiClaims.ContextPreauthClaimCheck);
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
					ApiClaims.DeleteClaimProc(claimProc.ClaimProcNum,ApiClaims.ContextNewClaimIncompleteProcedures);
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
		///InsEstTotalOverride (negative: overpaid). Each call names the case OverpaidUnderpaid: ClaimView only, as the window checks none. False with
		///errorText at the first refusal; the rows before it are saved.</summary>
		public static bool SaveOverpay(List<ClaimProc> listClaimProcsDelete,List<ClaimProc> listClaimProcsUpdate,List<ClaimProc> listClaimProcsInsert,
			Func<ClaimProc,ClaimProc?> funcGetPaymentRow,out string errorText)
		{
			errorText="";
			foreach(ClaimProc claimProc in listClaimProcsDelete) {
				try {
					ApiClaims.DeleteClaimProc(claimProc.ClaimProcNum,ApiClaims.ContextOverpaidUnderpaid);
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
		///a Canadian lab's parent row, which the program keeps at 0), with the case OverpaidUnderpaid.</summary>
		public static SetPendingSupplementalClaimProcRequest MakePendingRequest(double insEstTotalOverride) {
			if(insEstTotalOverride<0) {
				return new SetPendingSupplementalClaimProcRequest { InsOverpay=(decimal)Math.Round(-insEstTotalOverride,2),
					Context=ApiClaims.ContextOverpaidUnderpaid };
			}
			return new SetPendingSupplementalClaimProcRequest { InsUnderpay=(decimal)Math.Round(insEstTotalOverride,2),
				Context=ApiClaims.ContextOverpaidUnderpaid };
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
					ApiClaims.SetPendingSupplementalClaimProc(claimProc.ClaimProcNum,new SetPendingSupplementalClaimProcRequest { ToSupplemental=true,
						Context=ApiClaims.ContextOverpaidUnderpaid });
				}
				catch(ApiException ex) {
					return Refused("setPendingSupplementalClaimProc","claim procedure "+Num(claimProc.ClaimProcNum),ex,out errorText);
				}
			}
			return true;
		}
		#endregion Overpaid and underpaid

		#region Insurance Plan's adjustments
		///<summary>E3: Edit Insurance Adjustment's Delete (ClaimProcs.Delete) through deleteClaimProc, the case InsuranceAdjustment (no permission, as
		///the Insurance Plan window checks none). False with errorText when refused. MA-ROUTE-INS: with insurance setup on too, the API writes the coverage's edit log
		///(IsInsAdjustmentLogged).</summary>
		public static bool DeleteInsAdjustment(ClaimProc claimProc,out string errorText) {
			errorText="";
			try {
				ApiClaims.DeleteClaimProc(claimProc.ClaimProcNum,ApiClaims.ContextInsuranceAdjustment,isInsEditLog:IsInsAdjustmentLogged());
				return true;
			}
			catch(ApiException ex) {
				return Refused("deleteClaimProc","claim procedure "+Num(claimProc.ClaimProcNum),ex,out errorText);
			}
		}

		///<summary>MA-ROUTE-INS: whether the API writes the edit log (inseditpatlog) of an adjustment it saves. It is asked to once insurance setup is on, whose table that
		///is; until then the program writes it.</summary>
		public static bool IsInsAdjustmentLogged() {
			return Api.InsuranceSetup.InsuranceCalls.IsOn();
		}
		#endregion Insurance Plan's adjustments

		#region Eligibility
		///<summary>E10: the 270 window's note (FormEtrans270Edit's Save, Etranss.Update) through updateEtransNote. eTag: what the note was read with; null: it is read with getEtrans. False
		///when the claims area is not served (the program's own write runs); throws ApiException when refused.</summary>
		public static bool SaveEligibilityNote(Etrans etrans,string? eTag=null) {
			return ClaimsEraRouted.SaveNote(etrans,isEraWindowClosed:false,eTag);
		}
		#endregion Eligibility
	}
}

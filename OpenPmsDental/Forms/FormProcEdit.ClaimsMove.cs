// CLAIMS-MOVE-8 (docs/specs/claims-move-program.md, sections 4.1 and 7): Edit Procedure's estimates with the claims area served by the OpenPMS API.
// While the window is open its procedure is not saved, so the estimates it shows are the API's preview (previewClaimEstimates, saveToDb false),
// and the close's recompute (recomputeClaimEstimates) saves them after the procedure is saved, as the program's close does. The window's own
// writes of estimate rows go through saveClaimProc and deleteClaimProc.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormProcEdit {
		///<summary>Whether the claims area is served now. The API owning the area and not answering counts as served: nothing is written directly.
		///</summary>
		private static bool IsClaimsAreaServedNow() {
			try {
				return OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException) {
				return true;
			}
		}

		///<summary>saveToDb for the estimates computed while the window is open (the typed fee, the code change, Do Not Bill to Ins, the fee put
		///back at save): the program saves them at once; with the claims area served they are the API's preview, saved by the close's recompute.
		///</summary>
		private static bool IsEstimateSavedWhileOpen() {
			return !IsClaimsAreaServedNow() && !OpenPmsDentalBusiness.Api.Procs.ProceduresArea.IsOn();
		}

		///<summary>CLAIMS-MOVE-13 (S11, F19): Do Not Bill to Ins on a stored row through updateClaimProc with Context ProcEditNoBillIns and NoBillIns
		///alone (InsWriteOffEdit at the procedure's DateEntryC, as the click checks it; no log); a row the preview made is only in the window's list.
		///A refusal is shown in the API's words.</summary>
		private void SaveNoBillInsRouted(ClaimProc claimProc) {
			if(claimProc.ClaimProcNum==0) {
				return;
			}
			if(!ClaimsEditRouted.UpdateClaimProcFields(claimProc.ClaimProcNum,new OpenPmsDentalBusiness.Api.ClaimProcUpdate { NoBillIns=claimProc.NoBillIns },
				OpenPmsDentalBusiness.Api.ApiClaims.ContextProcEditNoBillIns,out string errorText))
			{
				MessageBox.Show(this,errorText);
			}
		}

		///<summary>CLAIMS-MOVE-13 (S11, F18): the procedure's date, provider and clinic carried to its stored rows through updateClaimProc with Context
		///ProcFieldsToRows (no permission, no log), each row only with what differs from the row as it was stored (listClaimProcsStored, by
		///ClaimProcNum, updated with what was sent). A refusal is shown once in the API's words; false then.</summary>
		private bool SendProcFieldsToRowsRouted(IEnumerable<ClaimProc> listClaimProcs,List<ClaimProc> listClaimProcsStored) {
			foreach(ClaimProc claimProc in listClaimProcs) {
				ClaimProc? claimProcStored=listClaimProcsStored.Find(x => x.ClaimProcNum==claimProc.ClaimProcNum);
				if(claimProc.ClaimProcNum==0 || claimProcStored==null) {
					continue;
				}
				if(!ClaimsEditRouted.SendProcFieldsToRow(claimProc,claimProcStored,out string errorText)) {
					MessageBox.Show(this,errorText);
					return false;
				}
			}
			return true;
		}

		///<summary>An estimate row deleted through deleteClaimProc (one the preview made is only taken from the list), with the Cancel's case
		///NewProcedureCancel (CLAIMS-MOVE-12, G32: the estimates the window made, no permission). A refusal is logged: the close of a new procedure
		///goes on, as the program's does (a row outside the case, on a claim, goes with the callers' Procedures.Delete).</summary>
		private static void DeleteClaimProcRouted(ClaimProc claimProc) {
			if(claimProc.ClaimProcNum==0) {
				return;
			}
			ClaimsEditRouted.DeleteClaimProc(claimProc,out _,OpenPmsDentalBusiness.Api.ApiClaims.ContextNewProcedureCancel);
		}

		///<summary>CLAIMS-MOVE-12 (F15): whether the Claim Procedure window saves the row it opens on. A row the preview made (ClaimProcNum 0) is
		///only in the window's list until the close's recompute, so the window edits it in memory.</summary>
		private static bool IsClaimProcWindowSaved(ClaimProc claimProc) {
			return !IsClaimsAreaServedNow() || claimProc.ClaimProcNum!=0;
		}

		///<summary>CLAIMS-MOVE-12 (F16): Do Not Bill to Ins with the claims area served. The click saved the rows' NoBillIns (saveClaimProc) and the
		///window shows the preview; as the program's click recomputes and saves the estimates at once, the procedure's stored estimates are
		///recomputed now (recomputeClaimEstimates), so a Cancel leaves no row with NoBillIns and its old estimate. The window's list keeps the
		///preview. A failure is shown in the API's words and logged with the IDs; the close's recompute saves them again.</summary>
		private void RecomputeAfterNoBillInsRouted() {
			if(!IsClaimsAreaServedNow()) {
				return;
			}
			List<ClaimProc> listClaimProcsStored=_listClaimProcs.Where(x => x.ClaimProcNum!=0).Select(x => x.Copy()).ToList();
			try {
				//As the click's own computation: not an initial entry, no rows removed, today's date; the window's coverage.
				ClaimEstimatesRouted.ComputeEstimates(_procedure.Copy(),_patient.PatNum,ref listClaimProcsStored,false,false,false,_listPatPlans,
					_listInsSubs);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("CLAIMS-MOVE-12: recomputeClaimEstimates after Do Not Bill to Ins for procedure "
					+_procedure.ProcNum.ToString(CultureInfo.InvariantCulture)+" failed: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
			}
		}
	}
}

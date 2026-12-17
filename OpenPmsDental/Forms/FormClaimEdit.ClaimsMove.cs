// CLAIMS-MOVE (docs/specs/claims-move-program.md, sections 4.2 and 4.3): Edit Claim's writes with the claims area served by the OpenPMS API.
// CLAIMS-MOVE-4: Cancel of a claim the window made calls cancelNewClaim (its ETag read with getClaim), which writes the security log, deletes the
// claim as the program's Delete does, and removes its blue book rows and its snapshots as the program's close does.
// CLAIMS-MOVE-7: the save (ClaimEdit.UpdateClaim with Mark All Received's rows, the claim procedures' clinic and the attachments' kinds),
// Recalculate and the next insurance's recalculation (Recalculate true, G20), and the split's status go through saveClaimEdit; the split
// through splitClaim. Finalize Payment (Batch, This Claim Only) through createClaimPaymentBatch (G22). The payment entry (By Total, By
// Procedure, Supplemental, the typed payments) is refused while the area is served, until gap G23 is built.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		///<summary>CLAIMS-MOVE-5: set while Resend's send runs: true for a replacement, false for the original again; null for a plain Send.</summary>
		private bool? _isResendReplacement;
		///<summary>CLAIMS-MOVE-7: the rows Mark All Received set received in memory, saved with the claim by saveClaimEdit (the program writes each at
		///once; with the area served they go with the save that follows, in the same button).</summary>
		private readonly List<ClaimProc> _listClaimProcsReceivedPending=new List<ClaimProc>();
		///<summary>CLAIMS-MOVE-7: the kinds of the images attached while the window is open, by file name, saved with the attachments by saveClaimEdit
		///(the program records each at once in claimattachkind).</summary>
		private readonly Dictionary<string,ImageType> _dictImageTypesPending=new Dictionary<string,ImageType>(System.StringComparer.Ordinal);
		///<summary>CLAIMS-MOVE-7: true when the last UpdateClaim was refused by the API (the window's buttons then stop, as the save did not happen).
		///Always false with the area not served.</summary>
		private bool _isClaimSaveRefused;
		///<summary>CLAIMS-MOVE-7: true during OK's save, which tells saveClaimEdit IsNew for a new claim (the API logs "New claim created").</summary>
		private bool _isOkSave;

		///<summary>CLAIMS-MOVE-7: whether the claims area is served now (ApiClaims.IsClaimsAreaServed).</summary>
		private static bool IsClaimsAreaServedNow() {
			return ApiClaims.IsClaimsAreaServed();
		}

		///<summary>CLAIMS-MOVE-7: true (with the reason shown) when the area is served and the action writes what no operation takes yet.</summary>
		private bool IsRefusedWhileServed(string gap) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				return false;
			}
			MessageBox.Show(this,Lan.g(this,"While the OpenPMS API serves claims, this cannot be done here yet.")+" ("+gap+")");
			return true;
		}

		///<summary>CLAIMS-MOVE-7: ClaimEdit.UpdateClaim through saveClaimEdit: the claim, its attachments with the kinds recorded since the window
		///opened, the value and condition codes, Mark All Received's rows and the claim procedures' clinic. Then the procedures' place of service, the
		///program's own table, as UpdateClaim writes it. Null when refused (shown) or a question cancelled: nothing written.</summary>
		private ClaimEdit.UpdateData? UpdateClaimRouted(List<Procedure> listProceduresToUpdatePlaceOfService) {
			Dictionary<long,ClaimProc> dictClaimProcs=new Dictionary<long,ClaimProc>();
			foreach(ClaimProc claimProc in _listClaimProcsReceivedPending) {
				dictClaimProcs[claimProc.ClaimProcNum]=claimProc.Copy();
			}
			foreach(ClaimProc claimProc in _listClaimProcsForClaim.Where(x => x.ClinicNum!=_claim.ClinicNum)) {
				if(!dictClaimProcs.ContainsKey(claimProc.ClaimProcNum)) {
					dictClaimProcs[claimProc.ClaimProcNum]=claimProc.Copy();
				}
				dictClaimProcs[claimProc.ClaimProcNum].ClinicNum=_claim.ClinicNum;//ClaimProcs.UpdateClinicNumForClaim
			}
			if(!ClaimsEditRouted.SaveClaim(_claim,_listClaimValCodeLogs,_claimCondCodeLog,dictClaimProcs.Values.ToList(),_dictImageTypesPending,
				ClaimsApiQuestionL.Ask,out string errorText,isNew:IsNew && _isOkSave))
			{
				if(errorText!="") {
					MessageBox.Show(this,errorText);
				}
				_isClaimSaveRefused=true;
				return null;
			}
			_listClaimProcsReceivedPending.Clear();
			_dictImageTypesPending.Clear();
			foreach(Procedure procedure in listProceduresToUpdatePlaceOfService) {
				Procedure procedureOld=procedure.Copy();
				procedure.PlaceService=_claim.PlaceService;
				Procedures.Update(procedure,procedureOld);
			}
			ClaimEdit.UpdateData updateData=new ClaimEdit.UpdateData();
			updateData.ListSendQueueItems=Claims.GetQueueList(_claim.ClaimNum,_claim.ClinicNum,0);
			return updateData;
		}

		///<summary>CLAIMS-MOVE-7: a whole-row write of a claim the window holds (Claims.Update, Claims.CalculateAndUpdate's) through saveClaimEdit, with
		///the attachments' kinds when it is this window's claim; isRecalculate for Claims.CalculateAndUpdate (G20: Recalculate and the next
		///insurance's claims; the API refuses a dropped plan in the program's words). False when refused (shown).</summary>
		private bool SaveClaimRouted(Claim claim,bool isRecalculate=false) {
			bool isThisClaim=claim.ClaimNum==_claim.ClaimNum;
			if(!ClaimsEditRouted.SaveClaim(claim,null,null,null,isThisClaim ? _dictImageTypesPending : null,ClaimsApiQuestionL.Ask,out string errorText,
				isRecalculate:isRecalculate))
			{
				if(errorText!="") {
					MessageBox.Show(this,errorText);
				}
				return false;
			}
			if(isThisClaim) {
				_dictImageTypesPending.Clear();
			}
			return true;
		}

		///<summary>CLAIMS-MOVE-5: Resend's send with the claims area served: resendClaim (its ETag read with getClaim) sets the correction type or the
		///dates resent and sends the claim as sendClaims does. False for a plain Send or the area not served (Eclaims.SendBatch runs, routed itself).
		///A refusal is shown in the API's words.</summary>
		private bool ResendClaimRouted() {
			if(_isResendReplacement==null) {
				return false;
			}
			try {
				if(!ApiClaims.IsClaimsAreaServed()) {
					return false;
				}
				ApiClaims.ResendClaim(_claim.ClaimNum,_isResendReplacement.Value);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: resendClaim for claim "+_claim.ClaimNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsSendRouted.GetRefusalText(ex));
			}
			return true;
		}

		///<summary>Cancel of a new claim, after the program's checks of the close: with the claims area served, cancelNewClaim takes the claim back.
		///Returns false when the area is not served (the program's own code runs). A refusal is shown in the API's words; one for a payment entered
		///keeps the window open, as the program's check does, and any other closes it with the claim left as it is.</summary>
		private bool CancelNewClaimRouted(CancelEventArgs e) {
			try {
				if(!ApiClaims.IsClaimsAreaServed()) {
					return false;
				}
				ApiClaims.CancelNewClaim(_claim.ClaimNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: cancelNewClaim for claim "+_claim.ClaimNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
				if(ex.Code=="payment_entered") {
					e.Cancel=true;
				}
			}
			return true;
		}
	}
}

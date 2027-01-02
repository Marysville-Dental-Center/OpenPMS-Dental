// CLAIMS-MOVE-6 (docs/specs/claims-move-program.md, section 4.6): the ERA window's close with the claims area served by the OpenPMS API: its note
// and what the close writes (the acknowledgement code, the ERA's summary, the security log) through updateEtransNote with EraWindowClosed.
// Matching, unmatching and deleting are routed where the program writes them (Etrans835Attaches, Claims.UpdateClaimIdentifier, EtransL.TryDeleteEra).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using ApiConfirmDeclinedException=OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimPayment=OpenPmsDentalBusiness.ClaimPayment;
using Etrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsDental {
	public partial class FormEtrans835Edit {
		private readonly EraNoteBegun _eraNoteBegun=new EraNoteBegun();

		///<summary>False when the claims area is not served (the program's own close writes run). True when served: the close went through
		///updateEtransNote, or its refusal was shown in the API's words. The note goes with it only when it was changed here (_isNoteToSave), and another one that somebody else wrote meanwhile is asked about.</summary>
		private bool CloseRouted(out bool isRefused) {
			isRefused=false;
			try {
				bool isServed=false;
				ChangedElsewhereL.Save(this,() => isServed=ClaimsEraRouted.CloseEraWindow(EtransCur.EtransNum,_isNoteToSave ? EtransCur.Note??"" : null,_eraNoteBegun),entered:EtransCur.Note??"");
				return isServed;
			}
			catch(ApiConfirmDeclinedException) {//the user knows: the window stays open with what was typed
				isRefused=true;
				return true;
			}
			catch(ApiException ex) {
				isRefused=true;
				ApiLog.Write("CLAIMS-MOVE: updateEtransNote (ERA window closed) for etrans "+EtransCur.EtransNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(ClaimsAreaRouted.GetUserText(ex));
				return true;
			}
		}

		///<summary>While the window closes: its note is another than the stored one.</summary>
		private bool _isNoteToSave;

		///<summary>CLAIMS-MOVE-6 follow-up (G16): the identifier the claim picked by hand takes from the ERA claim (sent with the match).</summary>
		private static string? GetClaimIdentifierPicked(Hx835_Claim hx835_Claim) {
			return ClaimsEraRouted.GetClaimIdentifierPicked(hx835_Claim.ClaimTrackingNumber);
		}

		///<summary>Whether the claims area is served. CLAIMS-MOVE-12 (F13): null when the API owns it and does not answer, which is shown here, so the
		///caller stops (nothing is written, and nothing else is shown).</summary>
		private bool? IsClaimsAreaServedShown() {
			try {
				return ApiClaims.IsClaimsAreaServed();
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return null;
			}
		}

		///<summary>IsClaimsAreaServedShown's answer, once there is one.</summary>
		private static bool IsServed(bool? isServedShown) {
			return isServedShown==true;
		}

		///<summary>CLAIMS-MOVE-12 (F10): one of the window's match or detach writes (Etrans835Attaches.CreateForClaim, DetachEraClaim, routed through
		///attachEraClaim and detachEraClaim with the area served); a failure is logged and shown in the API's words. False when it failed.</summary>
		private bool RunEraClaimWrite(System.Action action,Hx835_Claim hx835_Claim,string what) {
			try {
				action();
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: "+what+" for etrans "+EtransCur.EtransNum+" ERA claim "+hx835_Claim.ClpSegmentIndex+" failed: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
				return false;
			}
		}

		///<summary>CLAIMS-MOVE-12 (F10): after a write stopped partway, the grid filled again from the database (the rows written before it are kept).
		///</summary>
		private void FillClaimDetailsFromDb() {
			RefreshFromDb();
			FillClaimDetails();
		}

		///<summary>CLAIMS-MOVE-6 follow-up (G19): Auto Process through autoProcessEra, after the program's permission checks: the window then shows
		///what the program's code shows (the ERA read again, the note the API wrote, the result's message) and closes when the ERA is finalized.
		///</summary>
		private void AutoProcessRouted() {
			AutoProcessEraResponse autoProcessEraResponse;
			string noteBefore=textNote.Text;
			Cursor=Cursors.WaitCursor;
			try {
				autoProcessEraResponse=new AutoProcessEraResponse();
				ChangedElsewhereL.Save(this,() => autoProcessEraResponse=ClaimsEraRouted.AutoProcess(EtransCur.EtransNum,textNote.Text,_eraNoteBegun),entered:textNote.Text);
			}
			catch(ApiConfirmDeclinedException) {//nothing was processed
				Cursor=Cursors.Default;
				return;
			}
			catch(ApiException ex) {
				Cursor=Cursors.Default;
				ApiLog.Write("CLAIMS-MOVE: autoProcessEra for etrans "+EtransCur.EtransNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
				if(OpenPmsDentalBusiness.Api.Ledger.MoneySaves.IsMaybeUnfinished(ex)) {//some of its claims may be posted by now
					FillClaimDetailsFromDb();
				}
				return;
			}
			RefreshFromDb();
			FillClaimDetails();
			EraAutomationResult eraAutomationResult=ClaimsEraRouted.MakeAutomationResult(autoProcessEraResponse,_x835,noteBefore);
			string automationResultMessage=EraAutomationResult.CreateMessage(new List<EraAutomationResult> { eraAutomationResult },isForSingleEra:true);
			if(autoProcessEraResponse.Note!=null) {
				textNote.Text=autoProcessEraResponse.Note;//The API wrote the ERA's note as the program's CreateEtransNote makes it.
			}
			EtransCur.Note=textNote.Text;
			_eraNoteBegun.Take(textNote.Text);//it is stored
			Cursor=Cursors.Default;
			if(ClaimsEraRouted.GetStatus(autoProcessEraResponse,eraAutomationResult)==X835Status.Finalized) {
				MessageBox.Show(automationResultMessage);
				DialogResult=DialogResult.OK;
				Close();
				return;
			}
			MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(automationResultMessage);
			msgBoxCopyPaste.Show();
		}

		///<summary>CLAIMS-MOVE-6 follow-up (G17): Batch through finalizeEraPayment with Partial (its question, its refusals in the API's words), then
		///the program's payment windows on the payment it made (their saves and Cancel are the claim payment operations, CLAIMS-MOVE-7; the date
		///finalized is finalizeClaimPaymentDates). True when the windows ran, as EtransL.FinalizeBatchPayment returns.</summary>
		private bool FinalizeBatchRouted() {
			string question="";
			if(_eraRead?.HasTypedPayments==true) {//the API refuses an empty payment, and asks about money on no claim itself
				return EtransL.MayFinalize(EraTypedBefore.GetQuestionFinalize("",_eraRead.IsFinalized)) && FinalizeBatchOfApi();
			}
			try {//the OpenPMS API would make a second, empty payment
				List<OpenPmsDentalBusiness.ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaims(_x835.ListClaimsPaid.Where(x => !x.IsPreauth && x.IsAttachedToClaim && x.ClaimNum!=0).Select(x => x.ClaimNum).Distinct().ToList());
				if(Etranss.IsFinalizedAlready(listClaimProcs)) {
					MessageBox.Show(this,Lan.g("X835",Etranss.TextFinalizedAlready));
					return false;
				}
				//A claim that is not received is refused by the API, in its words.
				if(_x835.ListClaimsPaid.All(x => x.StateOfApi!=null && (x.IsPreauth || x.ClaimNum==0 || x.StateOfApi.Claim?.ClaimStatus=="R"))) {
					question=EraTypedBefore.GetQuestionFinalize(_x835,listClaimProcs,x => x.StateOfApi!.IsEntered,isFinalized:_eraRead?.IsFinalized==true);
				}
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
				return false;
			}
			return EtransL.MayFinalize(question) && FinalizeBatchOfApi();
		}

		private bool FinalizeBatchOfApi() {
			ClaimPayment? claimPayment=ClaimsEraRouted.FinalizeBatchPartial(EtransCur.EtransNum,ClaimsApiQuestionL.Ask,ClaimPayments.GetOne,out string errorText);
			if(claimPayment==null) {
				if(errorText!="") {
					using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(errorText);
					msgBoxCopyPaste.ShowDialog();
				}
				return false;
			}
			//CLAIMS-MOVE-12 (F27): finalizeEraPayment detached the skipped preauthorizations; the claim is found without detaching them again.
			Claim? claim=IsReadThroughApi ? _x835.ListClaimsPaid.Where(x => !x.IsPreauth && x.IsAttachedToClaim).Select(x => x.StateOfApi?.Claim).FirstOrDefault(x => x!=null)
				: _x835.GetClaimsForFinalization(isDetachingSkippedPreauths:false).FirstOrDefault(x => x.ClaimNum!=0);
			if(claim==null) {//matched just now, and not read since
				MessageBox.Show(this,ClaimsEraRouted.GetTextPaymentMade(claimPayment));
				FillClaimDetailsFromDb();
				return false;
			}
			Patient patient=Patients.GetPat(claim.PatNum);
			FormClaimEdit.FormFinalizePaymentHelper(claimPayment,claim,patient,Patients.GetFamily(patient.PatNum));
			return true;
		}
	}
}

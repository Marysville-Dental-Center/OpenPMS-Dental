// CLAIMS-MOVE (docs/specs/claims-move-program.md, sections 4.2 and 4.3): Edit Claim's writes with the claims area served by the OpenPMS API.
// CLAIMS-MOVE-4: Cancel of a claim the window made calls cancelNewClaim (its ETag read with getClaim), which writes the security log, deletes the
// claim as the program's Delete does, and removes its blue book rows and its snapshots as the program's close does.
// CLAIMS-MOVE-7: the save (ClaimEdit.UpdateClaim with Mark All Received's rows, the claim procedures' clinic and the attachments' kinds),
// Recalculate and the next insurance's recalculation (Recalculate true, G20), and the split's status go through saveClaimEdit; the split
// through splitClaim. Finalize Payment (Batch, This Claim Only) through createClaimPaymentBatch (G22); the payment entry (By Total, By Procedure,
// Supplemental, the typed payments) through receiveClaimPayment with the window's rows, new ones by key (G23).
// CLAIMS-MOVE-10: Delete through deleteClaimWithProcedures (E1); a new claim's incomplete procedures through deleteClaimProc or cancelNewClaim (E9).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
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
		///<summary>Somebody else deleted the claim, and staff have been told: closing asks and writes nothing.</summary>
		private bool _isClaimGone;
		///<summary>CLAIMS-MOVE-7: true during OK's save, which tells saveClaimEdit IsNew for a new claim (the API logs "New claim created").</summary>
		private bool _isOkSave;
		///<summary>This press of Save has stored the payments that were typed into the rows. When the claim itself is refused after it, that is said.</summary>
		private bool _isPaymentSavedByOk;
		///<summary>CLAIM-SEEN: what the window knows of the claim's row, so that its save undoes nothing the API's own work wrote meanwhile. Made again
		///whenever the claim is read again and the form filled from it.</summary>
		private ClaimSeen _claimSeen;

		///<summary>CLAIMS-MOVE-7: whether the claims area is served now (ApiClaims.IsClaimsAreaServed).</summary>
		private static bool IsClaimsAreaServedNow() {
			return ApiClaims.IsClaimsAreaServed();
		}

		///<summary>CLAIMS-MOVE-12 (F32): Canadian Reverse with the claims area served, or the API owning it and not answering: no operation sends the
		///reversal and its claim write (CanadaTransRefNum cleared), so the button is disabled and its click refuses.</summary>
		private static bool IsReverseRefusedServed() {
			try {
				return ApiClaims.IsClaimsAreaServed();
			}
			catch(ApiException) {
				return true;
			}
		}

		///<summary>LEGACY-SEND (slice LS-7): true, having said so, when the claim goes to a Canadian network and the API keeps the claims. Asked before anything is saved or sent.</summary>
		private bool IsCanadaRefused(Clearinghouse? clearinghouse) {
			string refusal=ClaimsLegacySetting.GetCanadaSendRefusal(clearinghouse);
			if(refusal=="") {
				return false;
			}
			MsgBox.Show(this,refusal);
			return true;
		}

		///<summary>Why a write of this window's claim was refused, "" for nothing to say (a question cancelled). When somebody deleted the claim while the
		///window was open, that is said in place of the API's "Not found", and the window closes as after a delete, so that what is behind it is
		///filled again.</summary>
		private void ShowRefusal(string errorText) {
			if(errorText=="") {
				return;
			}
			if(!IsClaimDeleted()) {
				MessageBox.Show(this,errorText);
				return;
			}
			_isClaimGone=true;//first: the window may be closed while the message is open (the program's end), and there is nothing to ask or to lose
			bool isPayment=_claim.ClaimType!="PreAuth";//a preauthorization's are estimates
			if(isPayment && _countPayStored>0) {
				MsgBox.Show(this,"Somebody else deleted this claim while this window was open. A payment that you entered here had been saved before that; the rest was not, and the window closes. "
					+"Look at the patient's account before you enter the payment again.");
			}
			else if(isPayment && _isAnyPaymentMaybeSaved) {
				MsgBox.Show(this,"Somebody else deleted this claim while this window was open. It isn't known whether the payment that you entered here was saved before that; the rest was not, and the window closes. "
					+"Look at the patient's account before you enter the payment again.");
			}
			else {
				MsgBox.Show(this,"Somebody else deleted this claim while this window was open. Nothing was saved, and the window closes.");
			}
			DialogResult=IsNew ? DialogResult.Cancel : DialogResult.OK;//as Delete: a new claim's caller goes on only after OK
			CloseIfBesideProgram();
		}

		///<summary>A write of this window's own that may change the claim's rows: they are known afterwards by the times it left (ClaimProcsSeen), so that the API does not take it for somebody
		///else's change when it refuses a payment.</summary>
		private bool OwnRowsWrite(System.Func<bool> funcWrite,System.Func<bool>? funcIsClosing=null) {
			using(Reads_BeginSaves()) {
				return ClaimProcsSeen.OwnWrite(GetClaimProcsShown().Union(_listClaimProcsForClaim),ReadRowsSeen,funcWrite,funcIsClosing,x => _actionStaysOpen=x,_claimRowsKnown);
			}
		}

		///<summary>The claim's rows as the window read them last, or as its own writes left them: its save does not go over others.</summary>
		private readonly ClaimRowsKnown _claimRowsKnown=new ClaimRowsKnown();

		///<summary>After a save that did not go because the claim is not as the window read it: its rows are shown as they are now, so that they are seen behind the message. What was typed elsewhere stays.</summary>
		private void ShowRowsAfterRefusal() {
			if(!_claimRowsKnown.IsSaveRefused) {
				return;
			}
			_claimRowsKnown.IsSaveRefused=false;
			_listClaimProcsReceivedPending.Clear();//Mark All Received was of the rows as they were
			RefreshRows();
			FillGrids();
		}

		///<summary>Before a write of single rows, whose versions are read with each: true, with text said, when the claim's rows are not as the window read them last. The window then shows them as they are.</summary>
		private bool ShowRowsWhenChanged(string text) {
			if(!_claimRowsKnown.IsChanged(ReadRowsSeen())) {
				return false;
			}
			RefreshRows();
			FillGrids();
			MsgBox.Show(this,text);
			return true;
		}

		///<summary>CLICKS: Save of a claim that waits to be sent brought what is checked, and the claim was not read again after it, since the window closes. Null: nothing is open.</summary>
		private System.Action? _actionStaysOpen;

		///<summary>The window does not close after its Save: something is missing on the claim. What the window knows of the claim is brought up to date, for the next Save.</summary>
		private void StayOpenAfterSave() {
			System.Action? actionRows=_actionStaysOpen;
			_actionStaysOpen=null;
			if(actionRows!=null) {
				using(Reads_BeginSaves()) {//one question for both
					actionRows();
					_claimSeen.AfterOwnWrite(ReadClaimSeen());
				}
			}
			FillGridsWhenOlder();
		}

		///<summary>After a save of the window's own that left other values in the claim's rows, such as the claim's clinic. Not within the save: what follows it may go by the selected rows.</summary>
		private void FillGridsWhenOlder() {
			if(!_claimRowsKnown.IsShownOlder) {
				return;
			}
			_claimRowsKnown.IsShownOlder=false;
			FillGrids();
		}

		///<summary>Every row of the claim as this window read it, the labs too.</summary>
		private List<ClaimProc> GetClaimProcsShown() {
			return _listClaimProcs.FindAll(x => x.ClaimNum==_claim.ClaimNum);
		}

		///<summary>CLAIMS-MOVE-7 follow-up (G23): a payment window's rows saved through receiveClaimPayment in the mode given (a row deleted in the
		///Claim Procedure window is left out, as the program's update of it writes nothing); for InPlace each row's SecDateTEdit as typed on. The
		///questions are asked first; a refusal is shown in the API's words. False when nothing was written. CLAIMS-MOVE-13 (S1): listClaimProcsOld,
		///the rows as the window was opened on them, so the other columns the window changed are sent too.</summary>
		private bool ReceivePaymentRouted(string mode,IEnumerable<ClaimProc> listClaimProcs,IReadOnlyDictionary<long,System.DateTime>? dictSecDateTEdit=null,
			IEnumerable<ClaimProc>? listClaimProcsOld=null)
		{
			ClaimPaymentEntry claimPaymentEntry=ClaimsPaymentRouted.MakePaymentEntry(mode,listClaimProcs.Where(x => !x.DoDelete),dictSecDateTEdit,listClaimProcsOld);
			return ReceivePaymentRouted(claimPaymentEntry);
		}

		///<summary>This window's payments, for ApiClaims.SaveMoney: another one entered while nobody knows whether the last one was saved can't make a second payment.</summary>
		private readonly object _savedPayment=new object();
		///<summary>The server may have saved the last payment, though this window got no answer.</summary>
		private bool _isPaymentMaybeSaved;
		///<summary>The same of any payment entered in this window since the last one that was certainly saved.</summary>
		private bool _isAnyPaymentMaybeSaved;

		///<summary>A row of the claim by its procedure's code and tooth; "" for a total payment.</summary>
		private string DescribeRow(long claimProcNum) {
			Procedure procedure=Procedures.GetProcFromList(_listProcedures,_listClaimProcs.Find(x => x.ClaimProcNum==claimProcNum)?.ProcNum??0);
			return procedure.ProcNum==0 ? "" : ProcedureCodes.GetStringProcCode(procedure.CodeNum)+(string.IsNullOrEmpty(procedure.ToothNum) ? "" : " #"+Tooth.Display(procedure.ToothNum));
		}

		///<summary>CLAIMS-MOVE-13: the entry through receiveClaimPayment, its questions asked; a refusal shown in the API's words. When nobody knows whether it was saved, the user is asked whether to send the
		///same one again, since what was typed is not in a window any more; else the claim is read again. On a claim that was changed meanwhile nothing is sent: it is shown anew, with the payments that are stored and what was typed, and for By
		///Total and Supplemental, which make new rows, the user says whether it is another payment (ClaimsPaymentRouted.CheckRows).</summary>
		private bool ReceivePaymentRouted(ClaimPaymentEntry claimPaymentEntry) {
			string errorText="";
			bool isReceived;
			_isPaymentMaybeSaved=false;
			bool AskAgain(string text) {
				_isPaymentMaybeSaved=true;
				_isAnyPaymentMaybeSaved=true;
				return ClaimL.AskSaveAgain(this,text);
			}
			string textClaimChanged="";
			bool isByTotal=claimPaymentEntry.Mode==ClaimsPaymentRouted.ModeByTotal;
			//Read before the rows are compared: a change after it refuses the payment. Through the API both are of one answer.
			string ReadVersion() => OpenPmsDentalBusiness.Api.ClaimsArea.ClaimReads.Read(_claim.ClaimNum)?.ETag??throw OpenPmsDentalBusiness.Api.Ledger.MoneySaves.MakeClaimChanged();
			List<long>? listNumsBefore=null;
			void VersionRead() {
				_claimSeen.BeforeOwnWrite(ReadClaimSeen());//what was saved until then is not the payment's
				List<ClaimProc> listClaimProcsNow=ReadRowsSeen();
				listNumsBefore=listClaimProcsNow.ConvertAll(x => x.ClaimProcNum);
				ClaimsPaymentRouted.CheckRows(claimPaymentEntry,_claimRowsKnown,listClaimProcsNow);
			}
			using(Reads_BeginSaves()) {
				isReceived=_claimSeen.OwnWrite(ReadClaimSeen,
					() => OwnRowsWrite(() => ClaimsPaymentRouted.ReceiveClaimPayment(_claim.ClaimNum,claimPaymentEntry,ClaimsApiQuestionL.Ask,out errorText,
						actionVersionRead:VersionRead,funcAskAgain:AskAgain,saved:_savedPayment,funcReadVersion:IsReadThroughApi ? ReadVersion : (System.Func<string>?)null,
						actionClaimChanged:x => textClaimChanged=x,funcNumsBefore:() => listNumsBefore)));
			}
			if(textClaimChanged!="") {
				if(IsClaimDeleted()) {
					ShowRefusal(textClaimChanged);
					return false;
				}
				RefreshRows();
				FillGrids();
				string text=textClaimChanged+"\r\n\r\n"+ClaimsPaymentRouted.GetStoredText(GetClaimProcsShown())+"\r\n\r\n"+ClaimsPaymentRouted.GetEntryText(claimPaymentEntry,DescribeRow);
				if(!ClaimsPaymentRouted.IsNewPayment(claimPaymentEntry)) {//entered again from the rows as they are now; what was typed into the grid is still there
					MessageBox.Show(this,text);
					return false;
				}
				if(!ClaimL.AskWarning(text+"\r\n\r\n"+Lan.g(this,"Enter it as another payment?"))) {
					return false;
				}
				ClaimsPaymentRouted.TakeTimes(claimPaymentEntry,_claimRowsKnown);
				return ReceivePaymentRouted(claimPaymentEntry);
			}
			if(!isReceived) {
				ShowRefusal(errorText);
				if(_isPaymentMaybeSaved && errorText=="" && !isByTotal && claimPaymentEntry.Mode!=ClaimsPaymentRouted.ModeInPlace) {//By Total reads them after every try
					RefreshRows();
					FillGrids();
				}
				return false;
			}
			_isPaymentMaybeSaved=false;
			if(claimPaymentEntry.Procedures?.Count>0) {//else By Total whose total row was deleted in its own window: the procedures are received, without a payment
				_countPayStored++;
				_isAnyPaymentMaybeSaved=false;
			}
			return true;
		}

		///<summary>CLAIMS-MOVE-7: ClaimEdit.UpdateClaim through saveClaimEdit: the claim, its attachments with the kinds recorded since the window
		///opened, the value and condition codes, Mark All Received's rows and the claim procedures' clinic. Then the procedures' place of service, the
		///program's own table, as UpdateClaim writes it; with the procedures through the API too it goes first, since this save may mark the claim as sent
		///(MA-ROUTE-PROC, 34). Null when refused (shown) or a question cancelled: nothing written.</summary>
		private ClaimEdit.UpdateData? UpdateClaimRouted(List<Procedure> listProceduresToUpdatePlaceOfService) {
			Dictionary<long,ClaimProc> dictClaimProcs=new Dictionary<long,ClaimProc>();
			foreach(ClaimProc claimProc in _listClaimProcsReceivedPending) {
				dictClaimProcs[claimProc.ClaimProcNum]=claimProc.Copy();
			}
			foreach(ClaimProc claimProc in _listClaimProcsForClaim.Where(x => _claim.ClinicNum>=0 && x.ClinicNum!=_claim.ClinicNum)) {
				if(!dictClaimProcs.ContainsKey(claimProc.ClaimProcNum)) {
					dictClaimProcs[claimProc.ClaimProcNum]=claimProc.Copy();
				}
				dictClaimProcs[claimProc.ClaimProcNum].ClinicNum=_claim.ClinicNum;//ClaimProcs.UpdateClinicNumForClaim
			}
			string errorTextSave="";
			_claimStatusOfSave=null;
			bool isWaitingToSend=comboClaimStatus.SelectedIndex==_listClaimStatuses.IndexOf(ClaimStatus.WaitingToSend);
			OpenPmsDentalBusiness.Api.ClaimsArea.ClaimToSendOfSave? claimToSendOfSave=_isOkSave && isWaitingToSend ? new OpenPmsDentalBusiness.Api.ClaimsArea.ClaimToSendOfSave() : null;
			bool SaveClaim(System.Action? actionSaved) {
				return ClaimsEditRouted.SaveClaim(_claim,_listClaimValCodeLogs,_claimCondCodeLog,dictClaimProcs.Values.ToList(),_dictImageTypesPending,
					ClaimsApiQuestionL.Ask,out errorTextSave,out _eTagSaved,isNew:IsNew && _isOkSave,claimSeen:_claimSeen,actionSaved:actionSaved,
					claimToSendOfSave:claimToSendOfSave,claimRowsKnown:_claimRowsKnown,isPaymentSaved:_isOkSave && _isPaymentSavedByOk);
			}
			bool isSaved=OwnRowsWrite(() => {
				if(!OpenPmsDentalBusiness.Api.Procs.ProceduresArea.IsOn()) {//the place of service before the next insurance's claims are printed or sent
					return SaveClaim(() => Procedures.UpdatePlaceServiceOfClaim(listProceduresToUpdatePlaceOfService,_claim.PlaceService));
				}
				try {
					return OpenPmsDentalBusiness.Api.Procs.ProcedureSaves.SaveClaimWithPlace(listProceduresToUpdatePlaceOfService,_claim.PlaceService,() => SaveClaim(null));
				}
				catch(ApiException ex) {//told below, as a refusal of the claim: with what is saved already, and when the claim is gone, that
					string text=OpenPmsDentalBusiness.Api.Procs.ProcedureCalls.GetUserText(ex);
					if(text!="") {
						text=ClaimsEditRouted.GetTextOfRest(text,_isOkSave && _isPaymentSavedByOk);
					}
					errorTextSave=text!="" && LogOffL.IsToldLater(text) ? "" : text;
					return false;
				}
			},() => claimToSendOfSave?.Item!=null);
			if(!isSaved) {
				_isClaimSaveRefused=true;
				ShowRowsAfterRefusal();
				ShowRefusal(errorTextSave);
				return null;
			}
			_listClaimProcsReceivedPending.Clear();
			_dictImageTypesPending.Clear();
			ShowOrigRefNumOfSave();
			_typedEditWatch?.MarkUnchanged();
			ClaimEdit.UpdateData updateData=new ClaimEdit.UpdateData();
			if(_isOkSave && !isWaitingToSend) {//CLICKS: Save looks only at a claim that waits to be sent
				updateData.ListSendQueueItems=System.Array.Empty<ClaimSendQueueItem>();
				return updateData;
			}
			ClaimSendQueueItem? claimSendQueueItem=claimToSendOfSave?.Item;
			if(claimSendQueueItem!=null && (_claim.ClinicNum<=0 || claimSendQueueItem.ClinicNum==_claim.ClinicNum)) {//as Claims.GetQueueList
				updateData.ListSendQueueItems=new[] { claimSendQueueItem };
				_claimStatusOfSave=(claimSendQueueItem.ClaimStatus,DataConnectionBase.ProgramWrites.Count);
				return updateData;
			}
			updateData.ListSendQueueItems=Claims.GetQueueList(_claim.ClaimNum,_claim.ClinicNum,0);
			return updateData;
		}

		///<summary>CLAIMS-MOVE-7: a whole-row write of a claim the window holds (Claims.Update, Claims.CalculateAndUpdate's) through saveClaimEdit, with
		///the attachments' kinds when it is this window's claim; isRecalculate for Claims.CalculateAndUpdate (G20: Recalculate and the next
		///insurance's claims; the API refuses a dropped plan in the program's words). False when refused (shown).</summary>
		///CLAIMS-MOVE-13 (S12): context ContextNextInsuranceRecalc for OK's recalculation of the next insurance's claims (ClaimView, no log).
		private bool SaveClaimRouted(Claim claim,bool isRecalculate=false,string? context=null) {
			bool isThisClaim=claim.ClaimNum==_claim.ClaimNum;
			string errorText="";
			bool SaveClaim() {
				return ClaimsEditRouted.SaveClaim(claim,null,null,null,isThisClaim ? _dictImageTypesPending : null,ClaimsApiQuestionL.Ask,out errorText,
					out _,isRecalculate:isRecalculate,context:context,claimSeen:isThisClaim ? _claimSeen : null,claimRowsKnown:isThisClaim && isRecalculate ? _claimRowsKnown : null);
			}
			if(!(isThisClaim ? OwnRowsWrite(SaveClaim) : SaveClaim())) {
				if(isThisClaim) {
					ShowRowsAfterRefusal();
					ShowRefusal(errorText);
				}
				else if(errorText!="") {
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
		///A refusal is shown in the API's words. CLAIMS-MOVE-13 (S14): the API then receives the claim as no payment when the practice does that, and
		///asks the next insurance's question, asked here as Send Claims asks it (a Print answer's claims printed by the program). LEGACY-SEND: isSent and
		///claimLaunchReport say what became of it. While the program sends, Eclaims.SendBatch sends it, told by claimLaunchReport that it goes again.</summary>
		private bool ResendClaimRouted(ClaimLaunchReport claimLaunchReport,out bool isSent) {
			isSent=false;
			if(_isResendReplacement==null) {
				return false;
			}
			try {
				if(!ApiClaims.IsSendingTheApis()) {
					return false;
				}
			}
			catch(ApiException ex) {//The API owns the claims area and does not answer: nothing is sent.
				MessageBox.Show(this,ClaimsSendRouted.GetRefusalText(ex));
				return true;
			}
			isSent=ClaimsSendRouted.Resend(_claim.ClaimNum,_isResendReplacement.Value,x => MessageBox.Show(this,x),ClaimsApiQuestionL.Ask,claimLaunchReport);
			return true;
		}

		///<summary>CLAIMS-MOVE-13 (S6, F24): Mark All Received from By Procedure and Pay in Place, written at once as the program writes each row:
		///updateClaimProc with Context MarkAllReceived (Status Received; the API sets today's DateCP and DateEntry now), for the row and its labs.
		///A refusal is shown once in the API's words and the rest are left; the rows are read again so the window shows what was saved. When they are not as the window read them last, for example since a payment
		///arrived while its question was open, nothing is marked: UpdateClaimProc looks at each one's status once more, with the version that it goes with.</summary>
		private void MarkAllReceivedRouted(List<ClaimProc> listClaimProcsToMark) {
			using ApiSaveScope? apiSaveScope=Reads_BeginSaves();
			if(ShowRowsWhenChanged("This claim was changed after this window read it, for example by a payment that arrived, so nothing was marked received. The window shows it as it is now.")) {
				return;
			}
			foreach(ClaimProc claimProc in listClaimProcsToMark) {
				if(!ClaimsEditRouted.UpdateClaimProcFields(claimProc.ClaimProcNum,new ClaimProcUpdate { Status=nameof(ClaimProcStatus.Received) },
					ApiClaims.ContextMarkAllReceived,out string errorText))
				{
					MessageBox.Show(this,errorText);
					break;
				}
			}
			RefreshRows();
		}

		///<summary>CLAIMS-MOVE-10 (E1): Delete, after the window's checks, confirmations and a preauthorization's EOBs: deleteClaimWithProcedures (its
		///ETag read with getClaim) deletes the claim as ClaimL.DeleteClaimHelper does and writes the security log. False when refused (shown in the
		///API's words): the claim stays and the window stays open.</summary>
		private bool DeleteClaimRouted(string eTagRead) {
			if(ClaimsLeftoversRouted.DeleteClaim(_claim.ClaimNum,out string errorText,x => Claims.GetClaim(x)==null,eTagRead)) {
				return true;
			}
			ShowRefusal(errorText);
			return false;
		}

		///<summary>After Delete's own save, before its questions: what CheckBeforeDelete compares with. Null, which was said: the claim is not to be deleted, since its status is one that the window never showed (that
		///save keeps what somebody else changed), or nobody knows it.</summary>
		private ClaimSeen? MakeClaimSeenToDelete() {
			Claim? claimNow;
			try {
				claimNow=Claims.GetClaim(_claim.ClaimNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIM-SEEN: claim "+_claim.ClaimNum+" not read before its delete: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
				return null;
			}
			if(claimNow!=null && _claimSeen.IsStatusKnown(claimNow)) {
				return new ClaimSeen(claimNow);
			}
			ShowRefusal(ClaimsLeftoversRouted.GetDeleteChangedText(new[] { Lan.g(this,"Claim Status") }));//gone: it says so
			return null;
		}

		///<summary>After the last question of Delete, before the EOBs of a preauthorization go. False, which was said: the claim was changed meanwhile. eTag: for the delete.</summary>
		private bool CheckBeforeDelete(ClaimSeen claimSeenToDelete,out string eTag) {
			if(ClaimsLeftoversRouted.CheckBeforeDelete(_claim.ClaimNum,claimSeenToDelete,_claimRowsKnown,() => Claims.GetClaim(_claim.ClaimNum),ReadRowsNow,out eTag,out string errorText)) {
				return true;
			}
			ShowRefusal(errorText);
			return false;
		}

		///<summary>CLAIMS-MOVE-10 (E9): a new claim's procedures that are not complete, taken off it through the API (ClaimsLeftoversRouted
		///.DeleteIncompleteProcedures). A refusal is shown in the API's words; the window closes as before.</summary>
		private void DeleteIncompleteRouted(List<ClaimProc> listClaimProcsIncomplete) {
			if(!ClaimsLeftoversRouted.DeleteIncompleteProcedures(_claim.ClaimNum,_listClaimProcsForClaim,listClaimProcsIncomplete,out string errorText)) {
				MessageBox.Show(this,errorText);
			}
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

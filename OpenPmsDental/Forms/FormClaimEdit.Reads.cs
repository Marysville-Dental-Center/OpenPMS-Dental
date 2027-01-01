// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): Edit Claim read through the OpenPMS API: one question for the claim, which then follows the events. With the area off, the database is read. The
// window is filled by the same code either way (LoadClaim, FillForm). What somebody types is never filled in again by itself: a later answer changes only the Delivery row and the seat strip, and the save
// finds out what else became of the claim, as before (ClaimSeen, ClaimProcsSeen).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Eclaims;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimEditData=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimEditData;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Patient=OpenPmsDentalBusiness.Patient;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		///<summary>Null: read from the database.</summary>
		private ClaimEditScreen? _claimEditScreen;
		private ScreenLoadNotice? _screenLoadNoticeReads;
		private ScreenNoticePanel? _screenNoticePanelReads;
		private readonly List<Control> _listControlsWaiting=new List<Control>();
		private bool _isFilled;
		///<summary>The subscribers that may be of another family.</summary>
		private IReadOnlyList<Patient> _listPeople=new List<Patient>();

		///<summary>Chosen for the other coverage: one that the claim did not name yet is not among the rows that came.</summary>
		private OpenPmsDentalBusiness.Api.InsuranceSetup.InsPlanChoice? _insPlanChoiceOther;

		///<summary>Those that a row of the claim still names; _listProcedures has none, as when it is read from the database.</summary>
		private IReadOnlyList<Procedure> _listProceduresDeleted=new List<Procedure>();

		private bool IsReadThroughApi => _claimEditScreen!=null;

		///<summary>The window is open and its claim has not come yet: there is nothing to save or to lose.</summary>
		private bool IsReadsWaiting => _claimEditScreen!=null && !_isFilled;

		#region What is asked
		///<summary>CLICKS: what a caller gives the window for a stored claim: read through the API only its number, as the window reads it itself and says when it is gone. Null: it does not exist any more.</summary>
		public static Claim? GetToOpen(long claimNum,long patNum) {
			return ClaimReads.IsOn() ? new Claim { ClaimNum=claimNum,PatNum=patNum } : Claims.GetClaim(claimNum);
		}

		///<summary>Before the controls have handles: later each one, and each one in it, tells Windows by itself that it is disabled, and draws itself again.</summary>
		protected override void SetVisibleCore(bool value) {
			if(value && !IsHandleCreated && _patient!=null && ClaimReads.IsOn()) {
				Reads_Disable(this);
			}
			base.SetVisibleCore(value);
		}

		///<summary>Those that are enabled, until the claim is there.</summary>
		private void Reads_Disable(Control controlParent) {
			List<Control> listControls=controlParent.Controls.Cast<Control>().Where(x => x.Enabled).ToList();
			listControls.ForEach(x => x.Enabled=false);
			_listControlsWaiting.AddRange(listControls);
		}

		///<summary>False: not read this way. Else the rest of Load and what comes after it is done when the claim is there.</summary>
		private bool Reads_Open() {
			if(!ClaimReads.IsOn()) {
				return false;
			}
			Reads_Disable(PanelClient);//what is not disabled yet
			_screenNoticePanelReads=new ScreenNoticePanel(LayoutManager,_ => PanelClient.ClientRectangle) { Bounds=PanelClient.ClientRectangle,Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
			LayoutManager.Add(_screenNoticePanelReads,PanelClient);
			_screenLoadNoticeReads=new ScreenLoadNotice(TimeProvider.System,Reads_Invoke,(kind,text) => _screenNoticePanelReads.SetNotice(kind,text),
				Lan.g(this,"Loading..."));
			_claimEditScreen=new ClaimEditScreen(_claim.ClaimNum,new ApiScreenSurroundings { ActionInvoke=Reads_Invoke },Reads_Draw,Reads_StateChanged);
			FormClosed+=(sender,e) => {
				_claimEditScreen.Dispose();
				_screenLoadNoticeReads.Dispose();
			};
			_claimEditScreen.Ask();
			_claimEditScreen.WhenShown(Reads_Fill);//after Ask: what waits for something else is dropped there
			return true;
		}

		private void Reads_Invoke(Action action) {
			BeginInvoke(action);
		}

		///<summary>CLICKS: Save closes the window, so the times of the rows are of no use after it, and the claim before it is the one shown.</summary>
		private ApiSaveScope? Reads_BeginSaves() {
			return _claimEditScreen?.BeginSaves(isAsShown:_isOkSave);
		}
		#endregion What is asked

		///<summary>After a save through the API: a number of the payer that an import stored while the box was empty was kept by the save, and is shown now.</summary>
		private void ShowOrigRefNumOfSave() {
			if(textOrigRefNum.Text!="" || _origRefNumShown!="" || string.IsNullOrEmpty(_claim.OrigRefNum)) {
				return;
			}
			textOrigRefNum.Text=_claim.OrigRefNum;
			_origRefNumShown=_claim.OrigRefNum;
			_claimSeen.ShowOrigRefNum(_claim.OrigRefNum);
		}

		///<summary>CLICKS: Save of a claim that waits to be sent brought its row of the claims to send in place of the claim: its status as it was stored then, and how much this program had written. Null: nothing came.</summary>
		private (string claimStatus,long countWrites)? _claimStatusOfSave;

		///<summary>The claim as it is stored now, for its status: what the window's last save brought, the first time after it (CLICKS); else it is read. The status that came with a save holds only while this program has
		///written nothing since, a send for example. When another computer sends the claim meanwhile, what follows a send is done there.</summary>
		private Claim? GetClaimAfterSave() {
			(string claimStatus,long countWrites)? claimStatusOfSave=_claimStatusOfSave;
			_claimStatusOfSave=null;
			if(claimStatusOfSave!=null && claimStatusOfSave.Value.countWrites==DataConnectionBase.ProgramWrites.Count) {
				Claim claim=_claim.Copy();
				claim.ClaimStatus=claimStatusOfSave.Value.claimStatus;
				return claim;
			}
			return IsReadThroughApi && _claimEditScreen!=null ? _claimEditScreen.GetNow()?.Claim.Copy() : Claims.GetClaim(_claim.ClaimNum);
		}

		#region What came
		///<summary>The first answer fills the window, after the drawing (Reads_Fill): messages may come with it.</summary>
		private void Reads_Draw(ClaimEditData claimEditData) {
			if(IsDisposed || !_isFilled) {
				return;
			}
			Reads_ShowRows(claimEditData);
		}

		private void Reads_Fill() {
			if(IsDisposed || _isFilled || _claimEditScreen?.Shown==null) {
				return;
			}
			ClaimEditData claimEditData=_claimEditScreen.Shown;
			void fill() {
				_isFilled=true;
				using(Reads_IsToldWhileFilling(claimEditData.Claim) ? null : new DrawPause(PanelClient)) {
					_listControlsWaiting.ForEach(x => x.Enabled=true);
					_listControlsWaiting.Clear();
					Reads_FillWith(claimEditData);
				}
				if(IsDisposed || DialogResult!=DialogResult.None) {
					return;//it said why, and closes
				}
				Reads_ShowRows(claimEditData);
			}
			if(IsNew) {//its Cancel deletes the claim: it is never closed by itself, and stays as it is
				fill();
			}
			else {
				OpeningWindow.Fill(this,fill,() => {
					_isFilled=false;
					Reads_Disable(PanelClient);
				});
			}
			if(IsDisposed || DialogResult!=DialogResult.None || !_isFilled) {
				return;
			}
			ShownClaim();
		}

		///<summary>Whether LoadClaim stops at the message that the user may not edit a sent claim, or no more. The window behind it is drawn meanwhile.</summary>
		private static bool Reads_IsToldWhileFilling(Claim claim) {
			return claim.ClaimStatus.In(ClaimStatus.Sent.GetDescription(true),ClaimStatus.Received.GetDescription(true))
				&& !Security.IsAuthorized(claim.ClaimType=="PreAuth" ? EnumPermType.PreAuthSentEdit : EnumPermType.ClaimSentEdit,claim.DateSent,true);
		}

		private void Reads_FillWith(ClaimEditData claimEditData) {
			_claim=claimEditData.Claim.Copy();
			_claimOld=_claim.Copy();
			_claimSeen=new ClaimSeen(_claim);
			_loadData=claimEditData.LoadData;
			_listPeople=claimEditData.ListPeople;
			_listProceduresDeleted=claimEditData.ListProcsDeleted;
			LoadClaim();
		}

		///<summary>As Clearinghouses.OverrideFields, for what the window goes by: of the clinic's own row that is only whether attachments are sent, which came with the claim. The rest of the row is for a send,
		///which reads it itself.</summary>
		private Clearinghouse? Reads_GetClearinghouse(Clearinghouse? clearinghouseHq) {
			if(clearinghouseHq==null) {
				return null;
			}
			Clearinghouse clearinghouse=clearinghouseHq.Copy();
			ClaimEditSending claimEditSending=_claimEditScreen!.Shown!.Sending;
			clearinghouse.IsAttachmentSendAllowed=claimEditSending.IsAttachmentSendAllowed;
			clearinghouse.ClearinghouseNum=claimEditSending.ClearinghouseNum??clearinghouse.ClearinghouseNum;
			return clearinghouse;
		}

		private void Reads_StateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			if(IsDisposed || _isFilled) {
				return;//what is shown stays, and it is asked for again by itself
			}
			if(screenLoadState==ScreenLoadState.Failed && exception is ApiException apiExceptionGone && apiExceptionGone.Status==404) {
				Reads_Invoke(Reads_SayGone);
				return;
			}
			string text="";
			if(screenLoadState==ScreenLoadState.Failed) {
				text=Lan.g(this,"The claim cannot be shown now.")+"\r\n"+ApiException.GetNoticeText(exception)+"\r\n\r\n"
					+Lan.g(this,"Open PMS keeps trying. The claim shows here as soon as there is an answer.");
			}
			_screenLoadNoticeReads!.Tell(screenLoadState,text);
		}

		private void Reads_SayGone() {
			if(IsDisposed || _isClaimGone) {
				return;
			}
			_isClaimGone=true;//first: the window may be closed while the message is open
			MsgBox.Show(this,"Claim has been deleted by another user.");
			DialogResult=DialogResult.Cancel;
			CloseIfBesideProgram();
		}
		#endregion What came

		#region The Delivery row and the seat strip
		///<summary>Of every answer: nobody types there.</summary>
		private void Reads_ShowRows(ClaimEditData claimEditData) {
			if(!IsNew) {
				Delivery_Show(OpenPmsApiClaimDelivery.GetStateOfEdit(claimEditData.DeliveryState,claimEditData.Delivery,Delivery_HasPermission()));
			}
			if(!IsNew && LegacyOpenSends.IsUsed()) {
				LegacySend_Show(LegacyOpenSends.MakeOfClaim(_claim.ClaimNum,claimEditData.Facts.LegacySend));
			}
			if(ApiClaims.IsSeatDateServedKept()) {
				Seat_Show(claimEditData.Facts.SeatHold,claimEditData.Facts.ClaimStatus??"");
			}
		}

		///<summary>After something that may have changed them without a save of this window.</summary>
		private void Reads_AskAnew() {
			if(!IsDisposed) {
				_claimEditScreen?.Ask(isAnew:true);
			}
		}
		#endregion The Delivery row and the seat strip

		#region The claim again, after a save or a dialog
		///<summary>False: it could not be read, which was said; what is shown stays.</summary>
		private bool Reads_TryGetNow(out ClaimEditData? claimEditData) {
			claimEditData=null;
			try {
				claimEditData=_claimEditScreen!.GetNow();
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: claim "+_claim.ClaimNum+" not read again: "+ex.ToLogLine());
				MessageBox.Show(this,Lan.g(this,"The claim could not be read again, so the window may show it as it was before. Close the window and open the claim again before you go on.")+"\r\n"+ex.Message);
				return false;
			}
		}

		private void Reads_TakeRows(ClaimEditData? claimEditData) {
			if(claimEditData==null) {//deleted meanwhile
				_listClaimProcs=new List<ClaimProc>();
				_claimRowsKnown.Read(_listClaimProcs);
				_dataTablePayments.Clear();
				_loadData.ListCustomStatusEntries=new List<OpenPmsDentalBusiness.ClaimTracking>();
				return;
			}
			_listClaimProcs=claimEditData.LoadData.ListClaimProcs;
			_claimRowsKnown.Read(GetClaimProcsShown());
			_listProcedures=claimEditData.LoadData.ListProcs;
			_listProceduresDeleted=claimEditData.ListProcsDeleted;
			_dataTablePayments=claimEditData.LoadData.TablePayments;
			_loadData.ListCustomStatusEntries=claimEditData.LoadData.ListCustomStatusEntries;
			_loadData.ListProcsExtracted=claimEditData.LoadData.ListProcsExtracted;
		}

		///<summary>The claim's rows as they are now, for FillGrids. From the database: all of the patient's.</summary>
		private void RefreshRows() {
			if(!IsReadThroughApi) {
				_listClaimProcs=ClaimProcs.Refresh(_patient.PatNum);
				_claimRowsKnown.Read(GetClaimProcsShown());
				return;
			}
			if(Reads_TryGetNow(out ClaimEditData? claimEditData)) {
				Reads_TakeRows(claimEditData);
			}
		}

		///<summary>The claim and its rows as they are now. False: it was deleted meanwhile.</summary>
		private bool RefreshClaimAndRows() {
			Claim? claim;
			if(!IsReadThroughApi) {
				claim=Claims.GetClaim(_claim.ClaimNum);
			}
			else if(Reads_TryGetNow(out ClaimEditData? claimEditData)) {
				claim=claimEditData?.Claim.Copy();
				Reads_TakeRows(claimEditData);
			}
			else {
				return true;
			}
			if(claim==null) {
				return false;
			}
			_claim=claim;
			_claimSeen=new ClaimSeen(claim);
			if(!IsReadThroughApi) {
				_listClaimProcs=ClaimProcs.Refresh(_patient.PatNum);
				_claimRowsKnown.Read(GetClaimProcsShown());
			}
			return true;
		}

		///<summary>Whether somebody else deleted it. An API that does not answer does not say so.</summary>
		private bool IsClaimDeleted() {
			try {
				return Claims.GetClaim(_claim.ClaimNum)==null;
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: claim "+_claim.ClaimNum+" not looked up: "+ex.ToLogLine());
				return false;
			}
		}

		///<summary>For ClaimSeen, before and after a write of the window. Null: not known.</summary>
		private Claim? ReadClaimSeen() {
			try {
				return Claims.GetClaim(_claim.ClaimNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: claim "+_claim.ClaimNum+" not read beside a save: "+ex.ToLogLine());
				return null;
			}
		}

		///<summary>For ClaimProcsSeen, before and after a write of the window. Empty when they cannot be read: then no row's time is sent.</summary>
		private List<ClaimProc> ReadRowsSeen() {
			try {
				return ReadRowsNow();
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: the rows of claim "+_claim.ClaimNum+" not read beside a save: "+ex.ToLogLine());
				return new List<ClaimProc>();
			}
		}

		///<summary>As they are stored. Throws ApiException.</summary>
		private List<ClaimProc> ReadRowsNow() {
			return IsReadThroughApi ? ClaimReads.Read(_claim.ClaimNum)?.LoadData.ListClaimProcs.FindAll(x => x.ClaimNum==_claim.ClaimNum)??new List<ClaimProc>()
				: ClaimProcs.RefreshForClaims(new List<long> { _claim.ClaimNum });
		}

		private bool ExistsPreAuthEob() {
			if(!IsReadThroughApi) {
				return EobAttaches.ExistsForPreAuth(_claim.ClaimNum);
			}
			return Reads_TryGetNow(out ClaimEditData? claimEditData) && claimEditData!=null && claimEditData.HasPreAuthEob;
		}
		#endregion The claim again, after a save or a dialog

		#region What the parts bring
		///<summary>The insurance payment plans that a payment on this claim may go to. Null: they could not be read, which was said, and no payment is entered.</summary>
		private List<PayPlan>? GetPayPlansOfClaim(ClaimProc? claimProc=null) {
			if(!IsReadThroughApi) {
				return claimProc==null ? PayPlans.GetValidInsPayPlans(_claim.PatNum,_claim.PlanNum,_claim.InsSubNum,_claim.ClaimNum)
					: PayPlans.GetValidInsPayPlans(claimProc.PatNum,claimProc.PlanNum,claimProc.InsSubNum,claimProc.ClaimNum);
			}
			return TryReadPart(ClaimEditParts.PaymentEntry,out ClaimEditData? claimEditData) ? claimEditData!.ListPayPlans!.ToList() : null;
		}

		///<summary>The claim's payments with a scanned EOB. Null: they could not be read, which was said.</summary>
		private List<OpenPmsDentalBusiness.ClaimPayment>? GetClaimPaymentsWithEob() {
			if(!IsReadThroughApi) {
				return ClaimPayments.GetClaimPaymentsWithEobAttach(_listClaimProcsForClaim.FindAll(x => x.ClaimPaymentNum!=0).Select(x => x.ClaimPaymentNum).ToList());
			}
			if(!Reads_TryGetNow(out ClaimEditData? claimEditData)) {
				return null;
			}
			if(claimEditData==null || claimEditData.ListClaimPaymentNumsWithEob.Count==0) {
				return new List<OpenPmsDentalBusiness.ClaimPayment>();
			}
			try {
				return OpenPmsDentalBusiness.Api.Rows.ApiRows.GetMany<OpenPmsDentalBusiness.ClaimPayment>(claimEditData.ListClaimPaymentNumsWithEob.Distinct().ToList()).OrderBy(x => x.ClaimPaymentNum).ToList();
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: the payments of claim "+_claim.ClaimNum+" not read: "+ex.ToLogLine());
				MessageBox.Show(this,ex.Message);
				return null;
			}
		}

		///<summary>The primary's payments with scans, for Attach Images. Null: they could not be read, which was said.</summary>
		private List<PrimaryEobPayment>? GetPrimaryEobPayments() {
			try {
				return PrimaryEobs.GetPayments(_claim);
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: the primary's payments of claim "+_claim.ClaimNum+" not read: "+ex.ToLogLine());
				MessageBox.Show(this,ex.Message);
				return null;
			}
		}

		///<summary>For Delete: whether an ERA's payment was matched with the claim. listEtrans835AttachNums is filled for the program's own delete. False: it could not be read, which was said.</summary>
		private bool TryGetIsOnEra(List<long> listEtrans835AttachNums,out bool isOnEra) {
			isOnEra=false;
			if(!IsReadThroughApi) {
				listEtrans835AttachNums.AddRange(Etrans835Attaches.GetForClaimNums(_claim.ClaimNum).Select(x => x.Etrans835AttachNum));
				isOnEra=listEtrans835AttachNums.Count>0;
				return true;
			}
			if(!Reads_TryGetNow(out ClaimEditData? claimEditData)) {
				return false;
			}
			isOnEra=claimEditData!=null && claimEditData.ListEraEtransNums.Count>0;//null: deleted meanwhile, which Delete finds out
			return true;
		}

		///<summary>The claim that an ortho payment goes to; claimBanding is null when there is none. False: it could not be read, which was said.</summary>
		private bool TryGetOrthoBandingClaim(long planNum,out Claim? claimBanding) {
			claimBanding=null;
			if(!IsReadThroughApi) {
				claimBanding=Claims.GetOrthoBandingClaim(_patient.PatNum,planNum);
				return true;
			}
			if(!TryReadPart(ClaimEditParts.OrthoBanding,out ClaimEditData? claimEditData)) {
				return false;
			}
			if(claimEditData!.ClaimNumOrthoBanding>0) {
				claimBanding=new Claim { ClaimNum=claimEditData.ClaimNumOrthoBanding };//its window reads it
			}
			return true;
		}

		///<summary>To choose the seat from: the patient's procedures as they are now, or of them the completed ones with a seat code of the claim's hold. Null: they could not be read, which was said.</summary>
		private IReadOnlyList<Procedure>? GetSeatProceduresNow() {
			if(!IsReadThroughApi) {
				return Procedures.Refresh(_patient.PatNum);
			}
			return TryReadPart(ClaimEditParts.SeatProcedures,out ClaimEditData? claimEditData) ? claimEditData!.ListSeatProcedures : null;
		}

		private bool TryReadPart(ClaimEditParts claimEditParts,out ClaimEditData? claimEditData) {
			claimEditData=null;
			try {
				claimEditData=ClaimReads.Read(_claim.ClaimNum,claimEditParts);
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: "+claimEditParts+" of claim "+_claim.ClaimNum+" not read: "+ex.ToLogLine());
				MessageBox.Show(this,ex.Message);
				return false;
			}
			if(claimEditData==null) {
				Reads_SayGone();
				return false;
			}
			return true;
		}

		///<summary>What names the plan of the claim, with its subscriber.</summary>
		private string GetPlanText(long planNum,long insSubNum) {
			if(!IsReadThroughApi) {
				return InsPlans.GetDescript(planNum,_family,_listInsPlans,insSubNum,_listInsSubs);
			}
			if(_insPlanChoiceOther!=null && _insPlanChoiceOther.InsSubNum==insSubNum && _listInsSubs.All(x => x.InsSubNum!=insSubNum)) {
				string carrierName=_insPlanChoiceOther.CarrierName;
				return (carrierName.Length>20 ? carrierName.Substring(0,20)+"..." : carrierName)+" ("+_insPlanChoiceOther.SubscriberName+")";
			}
			return InsPlans.GetDescript(planNum,_family,_listInsPlans,insSubNum,_listInsSubs,x => _listPeople.FirstOrDefault(y => y.PatNum==x)??new Patient(),
				InsPlans.IsOfFamily(planNum,_family,_listInsSubs,_listPatPlans));
		}

		///<summary>For the Enter Payment windows. Null: they read the patient's procedures themselves.</summary>
		private List<Procedure>? GetProceduresForEntry() {
			return IsReadThroughApi ? _listProcedures : null;
		}
		#endregion What the parts bring
	}
}

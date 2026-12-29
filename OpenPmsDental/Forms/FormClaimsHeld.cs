// HELD-CLAIMS (docs/specs/held-claims.md, section 2): the claims the OpenPMS API holds for a person to send, and the ones that failed, with
// Send, Send by Mail and Send by Fax (HELD-FAX, section 7). CH-MAIL (docs/specs/clearinghouse-followups.md, section 4) renamed the window Claims to
// Send and added To mail: the mailings to print, with Print, View, Mark Mailed and Cancel Mailing. Opened from Insurance Claims (Manage > Send
// Claims). The API's calls run in a progress window, off the UI thread; the logic is in OpenPmsApiClaimsToSend. API-EVENTS (section 7): while it is
// open and the OpenPMS API's event stream runs, what is shown is read again quietly on clearinghouse.delivery.* (Held, Failed) and
// clearinghouse.mailing.* (To mail), the selection kept; Refresh stays. CH-DELIVERY (docs/specs/consistency-fixes.md, section 1): Failed shows Sent
// again for a claim sent again since, and Edit Claim's Claims to Send opens the window on the view holding the claim (ViewStart). CH-RETRY
// (docs/specs/clearinghouse-followups.md, section 10): Failed has Retry, Retry by Mail and Retry by Fax (shown when the payer's fax channel takes
// claims), each asking first with the delivery read again (OpenPmsApiClaimsToSend.Retry.cs). CH-AUTO-2 (docs/specs/clearinghouse-automation-program.md,
// part C): the Alerts window's Open on a work-list entry opens the window on the delivery's row (Held or Failed, DeliveryNumShown) or the mailing's
// (To mail, MailingNumShown), or says the entry no longer waits here (OpenPmsApiClaimsToSend.WorkList.cs). SEAT-DATE-2 (docs/specs/seat-date-claims.md,
// section 3): Waiting for Seat, the claims the OpenPMS API keeps until their procedures' seat (listClaimSeatHolds), with Open, Keep Waiting and Send
// on Prep Date; in the Show box only when the API serves the feature ClaimSeatDate with the claims area (ClaimsSeatDate). With clinics, every view
// shows the claims of the clinics that Insurance Claims offers the user (OpenPmsApiClaimsToSend.Clinics.cs).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using Claim=OpenPmsDentalBusiness.Claim;//the specification's Claim (OpenPMS-Dental-API 6631242) is OpenPmsDentalBusiness.Api.Claim

namespace OpenPmsDental {
	///<summary>Claims to Send: the deliveries held for staff (Show: Held), the mailings to print (To mail), and the deliveries that failed (Failed).
	///Refreshed on opening and with Refresh.</summary>
	public partial class FormClaimsHeld:FormODBase {
		private const int INDEX_HELD=0;
		private const int INDEX_MAIL=1;
		private const int INDEX_FAILED=2;
		private const int INDEX_SEAT=3;
		private ClearinghouseApiClient? _clearinghouseApiClient;
		private List<HeldClaimRow> _listRows=new List<HeldClaimRow>();
		private List<MailingRow> _listMailingRows=new List<MailingRow>();
		private List<SeatHoldRow> _listSeatRows=new List<SeatHoldRow>();
		///<summary>API-EVENTS: the read again on an event while the window is open; null when the stream does not run.</summary>
		private ApiEventRefresh<int,ClaimsToSendRead>? _apiEventRefresh;
		private readonly List<ApiEventSubscription> _listApiEventSubscriptions=new List<ApiEventSubscription>();

		///<summary>API-EVENTS: what a read again found, for the view it was read for.</summary>
		private sealed class ClaimsToSendRead {
			public List<HeldClaimRow>? ListRows;
			public List<MailingRow>? ListMailingRows;
		}

		///<summary>CH-MAIL: the clinic Insurance Claims shows, for To mail's filter; null for all (clinics off, or more than one shown).</summary>
		public long? ClinicNum { get; set; }
		///<summary>CH-DELIVERY: the view shown on opening (Edit Claim's Claims to Send opens the one holding the claim); Held by default.</summary>
		public ClaimsToSendView ViewStart { get; set; }=ClaimsToSendView.Held;
		///<summary>CH-AUTO-2: the delivery the work list's Open names: its row is selected in Held, or else in Failed; 0 for none.</summary>
		public long DeliveryNumShown { get; set; }
		///<summary>CH-AUTO-2: the mailing the work list's Open names (with ViewStart ToMail): its row is selected; 0 for none.</summary>
		public long MailingNumShown { get; set; }
		///<summary>CH-AUTO-2: the last read of what is shown came back without an error and was not cancelled.</summary>
		private bool _isReadOk;
		///<summary>The clinics whose claims the user is shown, as of the last read asked for on the UI thread; the event reads use it on their own.</summary>
		private volatile ClaimsToSendClinics _claimsToSendClinics=ClaimsToSendClinics.All;
		///<summary>The deliveries or mailings that the last read of what is shown left out: of clinics the user doesn't work in.</summary>
		private HashSet<long> _hashSetNumsNotShown=new HashSet<long>();

		public FormClaimsHeld() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			comboShow.Items.Add(Lan.g(this,"Held"));
			comboShow.Items.Add(Lan.g(this,"To mail"));
			comboShow.Items.Add(Lan.g(this,"Failed"));
			if(ApiClaims.IsSeatDateServedKept()) {//SEAT-DATE-2, section 7
				comboShow.Items.Add(Lan.g(this,"Waiting for Seat"));
			}
			comboShow.SelectedIndex=INDEX_HELD;
			comboLabels.Items.Add(Lan.g(this,"With each packet"));
			comboLabels.Items.Add(Lan.g(this,"On a label sheet"));
			comboLabels.Items.Add(Lan.g(this,"None"));
			comboLabels.SelectedIndex=0;
			FillInfo();
		}

		private void FormClaimsHeld_Load(object sender,EventArgs e) {
			if(ViewStart!=ClaimsToSendView.Held && (int)ViewStart<comboShow.Items.Count) {
				comboShow.SelectedIndex=(int)ViewStart;//ClaimsToSendView is in the order of the Show box
				FillInfo();
			}
			RefreshRows();
			ShowWorkListRow();
			StartEvents();
		}

		///<summary>CH-AUTO-2: selects the row the work list's Open names: the mailing in To mail, or the delivery in Held and then in Failed (the
		///view switched to it). When the read worked and the row is not there, says the entry no longer waits here.</summary>
		private void ShowWorkListRow() {
			if(MailingNumShown>0 && IsMailShown()) {
				int indexMailing=OpenPmsApiClaimsToSend.FindRow(_listMailingRows,MailingNumShown,x => x.MailingNum);
				if(indexMailing>=0) {
					gridMain.SetSelected(indexMailing,true);
					gridMain.ScrollToIndex(indexMailing);
				}
				else if(_isReadOk) {
					MsgBox.Show(this,_hashSetNumsNotShown.Contains(MailingNumShown) ? OpenPmsApiClaimsToSend.MessageOtherClinic
						: OpenPmsApiClaimsToSend.MessageMailingNotWaiting);
				}
				return;
			}
			if(DeliveryNumShown<=0) {
				return;
			}
			bool isHeldSeen=false;
			bool isFailedSeen=false;
			while(true) {
				ClaimsToSendView claimsToSendViewShown=(ClaimsToSendView)comboShow.SelectedIndex;
				if(!IsMailShown()) {
					if(!_isReadOk) {
						return;//the read said why
					}
					int indexDelivery=OpenPmsApiClaimsToSend.FindRow(_listRows,DeliveryNumShown,x => x.DeliveryNum);
					if(indexDelivery>=0) {
						gridMain.SetSelected(indexDelivery,true);
						gridMain.ScrollToIndex(indexDelivery);
						SetFaxButton();
						return;
					}
					if(_hashSetNumsNotShown.Contains(DeliveryNumShown)) {
						MsgBox.Show(this,OpenPmsApiClaimsToSend.MessageOtherClinic);
						return;
					}
				}
				ClaimsToSendView? claimsToSendViewNext=OpenPmsApiClaimsToSend.GetNextDeliveryView(claimsToSendViewShown,isHeldSeen,isFailedSeen);
				isHeldSeen|=claimsToSendViewShown==ClaimsToSendView.Held;
				isFailedSeen|=claimsToSendViewShown==ClaimsToSendView.Failed;
				if(claimsToSendViewNext==null) {
					MsgBox.Show(this,OpenPmsApiClaimsToSend.MessageDeliveryNotWaiting);
					return;
				}
				comboShow.SelectedIndex=(int)claimsToSendViewNext.Value;
				FillInfo();
				RefreshRows();
			}
		}

		///<summary>API-EVENTS: subscribes while the window is open, when the sign-in's event stream runs; nothing otherwise (Refresh stays).</summary>
		private void StartEvents() {
			ApiEventStream? apiEventStream=ApiConnection.GetEvents();
			if(apiEventStream==null) {
				return;
			}
			ClearinghouseApiClient clearinghouseApiClient=GetClient();
			long? clinicNum=ClinicNum;
			_apiEventRefresh=new ApiEventRefresh<int,ClaimsToSendRead>("Claims to Send",index => ReadForEvent(clearinghouseApiClient,clinicNum,
				_claimsToSendClinics,index),ApplyEventRead,x => BeginInvoke(x));
			_listApiEventSubscriptions.Add(apiEventStream.Subscribe(OpenPmsApiClearinghouseEvents.PatternDeliveries,x => RequestEventRead(false),
				() => RequestEventRead(false),x => BeginInvoke(x)));
			_listApiEventSubscriptions.Add(apiEventStream.Subscribe(OpenPmsApiClearinghouseEvents.PatternMailings,x => RequestEventRead(true),
				() => RequestEventRead(true),x => BeginInvoke(x)));
			FormClosed+=(sender,e) => EndEvents();
		}

		///<summary>On the UI thread: a read again of what is shown, when the event is about it (deliveries for Held and Failed, mailings for To mail).
		///</summary>
		private void RequestEventRead(bool isMailEvent) {
			if(IsDisposed || IsMailShown()!=isMailEvent || IsSeatShown()) {
				return;
			}
			_apiEventRefresh?.Request(comboShow.SelectedIndex);
		}

		///<summary>Off the UI thread: the rows of the view index; null when the API failed (logged; the grid keeps what it shows).</summary>
		private static ClaimsToSendRead? ReadForEvent(ClearinghouseApiClient clearinghouseApiClient,long? clinicNum,
			ClaimsToSendClinics claimsToSendClinics,int index)
		{
			if(index==INDEX_MAIL) {
				List<MailingRow>? listMailingRows=OpenPmsApiClearinghouseEvents.ReadMailingRows(clearinghouseApiClient,clinicNum,
					claimsToSendClinics,OpenPmsApiClaimsToSend.GetPatientNamesFromDb,OpenPmsApiClaimsToSend.GetClaimsFromDb);
				return listMailingRows==null ? null : new ClaimsToSendRead { ListMailingRows=listMailingRows };
			}
			List<HeldClaimRow>? listRows=OpenPmsApiClearinghouseEvents.ReadHeldRows(clearinghouseApiClient,index==INDEX_FAILED,
				claimsToSendClinics,OpenPmsApiClaimsToSend.GetPatientNamesFromDb,OpenPmsApiClaimsToSend.GetClaimsFromDb);
			return listRows==null ? null : new ClaimsToSendRead { ListRows=listRows };
		}

		///<summary>On the UI thread: the rows read, when the view is still the one they were read for, with the selection kept.</summary>
		private void ApplyEventRead(int index,ClaimsToSendRead claimsToSendRead) {
			if(IsDisposed || comboShow.SelectedIndex!=index) {
				return;
			}
			if(claimsToSendRead.ListMailingRows!=null) {
				HashSet<long> hashSetMailingNums=GetSelectedMailingRows().Select(x => x.MailingNum).ToHashSet();
				FillMailingGrid(claimsToSendRead.ListMailingRows);
				foreach(int indexRow in OpenPmsApiClearinghouseEvents.GetIndicesToSelect(_listMailingRows,hashSetMailingNums,x => x.MailingNum)) {
					gridMain.SetSelected(indexRow,true);
				}
				return;
			}
			if(claimsToSendRead.ListRows==null) {
				return;
			}
			int indexSelected=gridMain.GetSelectedIndex();
			HashSet<long> hashSetDeliveryNums=new HashSet<long>();
			if(indexSelected>-1 && gridMain.ListGridRows[indexSelected].Tag is HeldClaimRow heldClaimRowSelected) {
				hashSetDeliveryNums.Add(heldClaimRowSelected.DeliveryNum);
			}
			FillGrid(claimsToSendRead.ListRows);
			foreach(int indexRow in OpenPmsApiClearinghouseEvents.GetIndicesToSelect(_listRows,hashSetDeliveryNums,x => x.DeliveryNum)) {
				gridMain.SetSelected(indexRow,true);
			}
			SetFaxButton();
		}

		private void EndEvents() {
			foreach(ApiEventSubscription apiEventSubscription in _listApiEventSubscriptions) {
				apiEventSubscription.Dispose();
			}
			_listApiEventSubscriptions.Clear();
			_apiEventRefresh?.Dispose();
			_apiEventRefresh=null;
		}

		private bool IsFailedShown() {
			return comboShow.SelectedIndex==INDEX_FAILED;
		}

		private bool IsMailShown() {
			return comboShow.SelectedIndex==INDEX_MAIL;
		}

		private bool IsSeatShown() {
			return comboShow.SelectedIndex==INDEX_SEAT;
		}

		private ClearinghouseApiClient GetClient() {
			_clearinghouseApiClient??=OpenPmsApiClaimsToSend.CreateClient();
			return _clearinghouseApiClient;
		}

		///<summary>The line over the grid and the buttons that apply to what is shown: the send buttons for Held, the retry buttons for Failed
		///(CH-RETRY), the mailing buttons for To mail.</summary>
		private void FillInfo() {
			bool isFailed=IsFailedShown();
			bool isMail=IsMailShown();
			bool isSeat=IsSeatShown();
			if(isMail) {
				labelInfo.Text=Lan.g(this,OpenPmsApiClaimsToSend.MessageMailInfo);
			}
			else if(isSeat) {
				labelInfo.Text=Lan.g(this,ClaimsSeatDate.TextViewInfo);
			}
			else {
				labelInfo.Text=Lan.g(this,isFailed ? OpenPmsApiClaimsToSend.MessageFailedInfo : OpenPmsApiClaimsToSend.MessageHeldInfo);
			}
			panelSend.Visible=!isMail && !isFailed && !isSeat;
			panelSeat.Visible=isSeat;
			panelRetry.Visible=isFailed;
			panelMail.Visible=isMail;
			gridMain.SelectionMode=isMail ? GridSelectionMode.MultiExtended : GridSelectionMode.OneRow;
			SetFaxButton();
		}

		///<summary>Send by Fax is enabled for a selected held claim whose payer has a fax channel; a click says why when it cannot take the claim.
		///CH-RETRY: Retry by Fax is shown for a selected failed claim whose payer's fax channel is Ok with Claims837.</summary>
		private void SetFaxButton() {
			int index=gridMain.GetSelectedIndex();
			HeldClaimRow? heldClaimRow=index==-1 || IsMailShown() ? null : gridMain.ListGridRows[index].Tag as HeldClaimRow;
			butSendFax.Enabled=!IsFailedShown() && heldClaimRow!=null && heldClaimRow.HasFax;
			butRetryFax.Visible=IsFailedShown() && OpenPmsApiClaimsToSend.IsRetryFaxShown(heldClaimRow);
		}

		///<summary>Reads what is shown from the API and fills the grid; a failure is shown and leaves the grid empty.</summary>
		private void RefreshRows() {
			_isReadOk=false;
			ClaimsToSendClinics claimsToSendClinics=ClaimsToSendClinics.ForUser(Security.CurUser);
			_claimsToSendClinics=claimsToSendClinics;
			if(IsMailShown()) {
				RefreshMailingRows();
				return;
			}
			if(IsSeatShown()) {
				RefreshSeatRows();
				return;
			}
			bool isFailed=IsFailedShown();
			ClaimsToSendRows<HeldClaimRow> claimsToSendRows=new ClaimsToSendRows<HeldClaimRow>();
			string error="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the claims from the OpenPMS API...");
			progressWin.ActionMain=() => {
				try {
					claimsToSendRows=OpenPmsApiClaimsToSend.ReadHeldRows(GetClient(),isFailed,claimsToSendClinics,OpenPmsApiClaimsToSend.GetPatientNamesFromDb,
						OpenPmsApiClaimsToSend.GetClaimsFromDb);
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					error=OpenPmsApiClearinghouse.GetFailureMessage(ex);
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return;
			}
			if(error!="") {
				MessageBox.Show(this,Lan.g(this,error));
			}
			_isReadOk=error=="";
			_hashSetNumsNotShown=claimsToSendRows.HashSetNumsNotShown;
			FillGrid(claimsToSendRows.ListRows);
		}

		///<summary>CH-MAIL: reads the mailings waiting to be printed or mailed (the clinic's, when one is shown) and fills the grid. When the API does
		///not offer them the message says so; Held and Failed work as before.</summary>
		private void RefreshMailingRows() {
			ClaimsToSendRows<MailingRow> claimsToSendRows=new ClaimsToSendRows<MailingRow>();
			string error="";
			long? clinicNum=ClinicNum;
			ClaimsToSendClinics claimsToSendClinics=_claimsToSendClinics;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the mailings from the OpenPMS API...");
			progressWin.ActionMain=() => {
				try {
					claimsToSendRows=OpenPmsApiClaimsToSend.ReadMailingRows(GetClient(),clinicNum,claimsToSendClinics,OpenPmsApiClaimsToSend.GetPatientNamesFromDb,
						OpenPmsApiClaimsToSend.GetClaimsFromDb);
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					error=OpenPmsApiClearinghouse.GetFailureMessage(ex);
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return;
			}
			if(error!="") {
				MessageBox.Show(this,Lan.g(this,error));
			}
			_isReadOk=error=="";
			_hashSetNumsNotShown=claimsToSendRows.HashSetNumsNotShown;
			FillMailingGrid(claimsToSendRows.ListRows);
		}

		///<summary>SEAT-DATE-2: reads the claims waiting for their seat (the clinic's, when one is shown) and fills the grid; a failure is shown and
		///leaves the grid empty.</summary>
		private void RefreshSeatRows() {
			List<SeatHoldRow> listRows=new List<SeatHoldRow>();
			string error="";
			long? clinicNum=ClinicNum;
			ClaimsToSendClinics claimsToSendClinics=_claimsToSendClinics;
			ToothNumberingNomenclature toothNumberingNomenclature=(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers);
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the claims from the OpenPMS API...");
			progressWin.ActionMain=() => {
				try {
					List<ClaimSeatHoldListItem> listItems=OpenPmsApiClaimsToSend.GetSeatHoldsShown(ApiClaims.ListClaimSeatHolds(ApiClaims.SeatHoldWaiting,clinicNum),
						claimsToSendClinics,OpenPmsApiClaimsToSend.GetClaimsFromDb);
					listRows=ClaimsSeatDate.GetRows(listItems,OpenPmsApiClaimsToSend.GetPatientNamesFromDb,x => Procedures.GetManyProc(x,false),DateTime.Today,
						toothNumberingNomenclature,x => Lan.g(this,x));
				}
				catch(ApiException ex) {
					ApiLog.Write("SEAT-DATE: listClaimSeatHolds failed: "+ex.ToLogLine());
					error=ClaimsSeatDate.GetRefusalText(ex);
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return;
			}
			if(error!="") {
				MessageBox.Show(this,error);
			}
			_isReadOk=error=="";
			FillSeatGrid(listRows);
		}

		///<summary>SEAT-DATE-2: fills the grid with the claims waiting for their seat (the gallery passes its fictional rows here).</summary>
		private void FillSeatGrid(List<SeatHoldRow> listRows) {
			_listSeatRows=listRows;
			gridMain.BeginUpdate();
			gridMain.Title=Lan.g(this,"Claims Waiting for Seat");
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Patient"),150));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Prepared"),80,HorizontalAlignment.Center));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"What"),180){ IsWidthDynamic=true });
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Seat booked"),90,HorizontalAlignment.Center));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Days waiting"),90,HorizontalAlignment.Right));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Alert"),150));
			gridMain.ListGridRows.Clear();
			foreach(SeatHoldRow seatHoldRow in _listSeatRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(seatHoldRow.PatientName);
				gridRow.Cells.Add(seatHoldRow.DatePrepared.ToShortDateString());
				gridRow.Cells.Add(seatHoldRow.What);
				gridRow.Cells.Add(seatHoldRow.SeatBooked);
				gridRow.Cells.Add(seatHoldRow.DaysWaiting.ToString());
				gridRow.Cells.Add(seatHoldRow.Alert);
				gridRow.Tag=seatHoldRow;
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		private SeatHoldRow? GetSelectedSeatRow() {
			int index=gridMain.GetSelectedIndex();
			return index<0 || index>=gridMain.ListGridRows.Count ? null : gridMain.ListGridRows[index].Tag as SeatHoldRow;
		}

		private void butSeatOpen_Click(object sender,EventArgs e) {
			SeatHoldRow? seatHoldRow=GetSelectedSeatRow();
			if(seatHoldRow==null) {
				MsgBox.Show(this,ClaimsSeatDate.TextSelectHold);
				return;
			}
			OpenClaim(seatHoldRow.ClaimNum);
		}

		private void butSeatKeepWaiting_Click(object sender,EventArgs e) {
			SeatCallSelected(null);
		}

		private void butSeatPrepDate_Click(object sender,EventArgs e) {
			SeatCallSelected(ApiClaims.ReleaseOnPrepDate);
		}

		///<summary>Keep Waiting (on null) or Send on Prep Date for the selected row, the same calls and question as Edit Claim's, then the list read
		///again.</summary>
		private void SeatCallSelected(string? on) {
			SeatHoldRow? seatHoldRow=GetSelectedSeatRow();
			if(seatHoldRow==null) {
				MsgBox.Show(this,ClaimsSeatDate.TextSelectHold);
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {//ClaimEdit is only for the audit trail: no group can be given it.
				return;
			}
			if(on==ApiClaims.ReleaseOnPrepDate && !MsgBox.Show(this,MsgBoxButtons.YesNo,ClaimsSeatDate.TextAskPrepDate)) {
				return;
			}
			long claimNum=seatHoldRow.ClaimNum;
			SeatHoldCallResult seatHoldCallResult=new SeatHoldCallResult();
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Sending to the OpenPMS API...");
			progressWin.ActionMain=() => seatHoldCallResult=ClaimsSeatDate.CallFromList(claimNum,on);
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return;
			}
			if(!seatHoldCallResult.IsDone && seatHoldCallResult.ErrorText!="") {
				MessageBox.Show(this,seatHoldCallResult.ErrorText);
			}
			RefreshRows();
		}

		///<summary>Fills the grid with held or failed claims (the gallery passes its fictional rows here).</summary>
		private void FillGrid(List<HeldClaimRow> listRows) {
			_listRows=listRows;
			gridMain.BeginUpdate();
			gridMain.Title=Lan.g(this,IsFailedShown() ? "Failed Claims" : "Held Claims");
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Date"),120));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Patient"),150));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Carrier"),150));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Claim"),100));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"How"),110));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"State"),70));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Reason"),120){ IsWidthDynamic=true });
			gridMain.ListGridRows.Clear();
			foreach(HeldClaimRow heldClaimRow in _listRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(heldClaimRow.DateCreated.Year<1880 ? "" : heldClaimRow.DateCreated.ToString("g"));
				gridRow.Cells.Add(heldClaimRow.PatientName);
				gridRow.Cells.Add(heldClaimRow.CarrierName);
				gridRow.Cells.Add(heldClaimRow.ClaimIdentifier);
				gridRow.Cells.Add(heldClaimRow.How);
				gridRow.Cells.Add(heldClaimRow.State);
				gridRow.Cells.Add(OpenPmsApiClaimsToSend.GetReasonText(heldClaimRow.FailureClass,heldClaimRow.WaitingFor,heldClaimRow.Reason,
					x => Lan.g(this,x),OpenPmsApiClaimsToSend.GetMayBeWithPayerMessage(heldClaimRow.ListParts,x => Lan.g(this,x))));//CH-AUTO-5: the failure's class and what it waits for, in the program's words, then the API's reason
				gridRow.Tag=heldClaimRow;
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
			SetFaxButton();
		}

		///<summary>CH-MAIL: fills the grid with the mailings (the gallery passes its fictional rows here).</summary>
		private void FillMailingGrid(List<MailingRow> listRows) {
			_listMailingRows=listRows;
			gridMain.BeginUpdate();
			gridMain.Title=Lan.g(this,"Claims to Mail");
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Date"),120));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Patient"),150));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Carrier"),150));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Claim"),100));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Packet"),180){ IsWidthDynamic=true });
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"State"),70));
			gridMain.ListGridRows.Clear();
			foreach(MailingRow mailingRow in _listMailingRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(mailingRow.DateCreated.Year<1880 ? "" : mailingRow.DateCreated.ToString("g"));
				gridRow.Cells.Add(mailingRow.PatientName);
				gridRow.Cells.Add(mailingRow.CarrierName);
				gridRow.Cells.Add(mailingRow.ClaimIdentifier);
				gridRow.Cells.Add(mailingRow.Packet);
				gridRow.Cells.Add(mailingRow.State);
				gridRow.Tag=mailingRow;
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_SelectionCommitted(object? sender,EventArgs e) {
			SetFaxButton();
		}

		private void comboShow_SelectionChangeCommitted(object? sender,EventArgs e) {
			FillInfo();
			RefreshRows();
		}

		private void butSend_Click(object sender,EventArgs e) {
			SendSelected(null);
		}

		private void butSendMail_Click(object sender,EventArgs e) {
			SendSelected(ClearinghouseApiClient.ChannelMail);
		}

		private void butSendFax_Click(object sender,EventArgs e) {
			SendSelected(ClearinghouseApiClient.ChannelFax);
		}

		///<summary>Sends the selected held claim on its own channel (channel null), by mail or by fax, then refreshes. One claim at a time.</summary>
		private void SendSelected(string? channel) {
			int index=gridMain.GetSelectedIndex();
			if(index==-1) {
				MsgBox.Show(this,"Please select a claim first.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
				return;
			}
			HeldClaimRow heldClaimRow=(HeldClaimRow)gridMain.ListGridRows[index].Tag;
			if(!heldClaimRow.IsHeld) {
				MsgBox.Show(this,"This claim is not waiting to be sent.");
				return;
			}
			if(channel==ClearinghouseApiClient.ChannelFax) {
				string refusal=OpenPmsApiClaimsToSend.GetFaxRefusal(heldClaimRow);
				if(refusal!="") {
					MessageBox.Show(this,Lan.g(this,refusal));//the channel's StateDetail as the API wrote it; nothing is sent
					return;
				}
			}
			bool isSent=false;
			string message="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Sending the claim through the OpenPMS API...");
			progressWin.ActionMain=() => {
				isSent=OpenPmsApiClaimsToSend.Send(GetClient(),heldClaimRow.DeliveryNum,channel,out message);
			};
			progressWin.ShowDialog();
			if(!isSent && message!="") {
				MessageBox.Show(this,Lan.g(this,message));
			}
			else if(isSent && channel==ClearinghouseApiClient.ChannelMail) {
				MsgBox.Show(this,OpenPmsApiClaimsToSend.MessageSentByMail);
			}
			else if(isSent && channel==ClearinghouseApiClient.ChannelFax) {
				MsgBox.Show(this,OpenPmsApiClaimsToSend.MessageSentByFax);
			}
			RefreshRows();
		}

		private void butRetry_Click(object sender,EventArgs e) {
			RetrySelected(null);
		}

		private void butRetryMail_Click(object sender,EventArgs e) {
			RetrySelected(ClearinghouseApiClient.ChannelMail);
		}

		private void butRetryFax_Click(object sender,EventArgs e) {
			RetrySelected(ClearinghouseApiClient.ChannelFax);
		}

		///<summary>CH-RETRY: retries the selected failed claim on its own channel (channel null), by mail or by fax. Reads the delivery first and asks,
		///quoting its reason and parts; when the payer may already have the claim the question warns first and its default answer is No. Then
		///refreshes. One claim at a time.</summary>
		private void RetrySelected(string? channel) {
			int index=gridMain.GetSelectedIndex();
			if(index==-1) {
				MsgBox.Show(this,"Please select a claim first.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
				return;
			}
			HeldClaimRow heldClaimRow=(HeldClaimRow)gridMain.ListGridRows[index].Tag;
			string refusal=OpenPmsApiClaimsToSend.GetRetryRefusal(heldClaimRow);
			if(refusal!="") {
				MsgBox.Show(this,refusal);
				return;
			}
			ClaimRetry? claimRetry=null;
			bool isRead=false;
			string message="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the claim's delivery from the OpenPMS API...");
			progressWin.ActionMain=() => {
				isRead=OpenPmsApiClaimsToSend.ReadRetry(GetClient(),heldClaimRow.DeliveryNum,channel,out claimRetry,out message);
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return;
			}
			if(!isRead || claimRetry==null) {
				MessageBox.Show(this,Lan.g(this,message));//nothing failed any more, or the API's words
				RefreshRows();
				return;
			}
			string question=OpenPmsApiClaimsToSend.GetRetryQuestion(claimRetry,x => Lan.g(this,x));
			//The program's box with its default button (THEMED-MSGBOX): No when the payer may already have the claim, with the warning icon.
			DialogResult dialogResult=MessageBox.Show(this,question,Lan.g(this,"Retry"),MessageBoxButtons.YesNo,
				claimRetry.IsWarning ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
				claimRetry.IsWarning ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1);
			if(dialogResult!=DialogResult.Yes) {
				return;
			}
			bool isRetried=false;
			ClaimRetry claimRetryAsked=claimRetry;
			long userNum=Security.CurUser.UserNum;
			ProgressWin progressWinRetry=new ProgressWin();
			progressWinRetry.StartingMessage=Lan.g(this,"Sending the claim again through the OpenPMS API...");
			progressWinRetry.ActionMain=() => {
				//A retry is a send: once the API took it, the claim is marked Sent as the send path marks it (not by mail: its mailing's print records it).
				isRetried=OpenPmsApiClaimsToSend.RetryAndMarkSent(GetClient(),claimRetryAsked,heldClaimRow.ClaimNum,userNum,out message);
			};
			progressWinRetry.ShowDialog();
			if(isRetried) {
				MsgBox.Show(this,OpenPmsApiClaimsToSend.GetRetriedMessage(claimRetryAsked));
			}
			else if(message!="") {
				MessageBox.Show(this,Lan.g(this,message));//409 (nothing failed any more) and 422 (the channel not offered) in the API's words
			}
			RefreshRows();
		}

		///<summary>CH-MAIL: the mailing rows selected in the grid.</summary>
		private List<MailingRow> GetSelectedMailingRows() {
			return gridMain.SelectedIndices.Select(x => gridMain.ListGridRows[x].Tag).OfType<MailingRow>().ToList();
		}

		///<summary>CH-MAIL: where Print puts the labels, by the box beside it.</summary>
		private string GetLabels() {
			switch(comboLabels.SelectedIndex) {
				case 1:
					return ClearinghouseApiClient.LabelsSheet;
				case 2:
					return ClearinghouseApiClient.LabelsNone;
				default:
					return ClearinghouseApiClient.LabelsPacket;
			}
		}

		///<summary>CH-MAIL: prints the selected mailings (every waiting one when none is selected) in the PDF preview, then asks whether every packet
		///printed; Yes records them as printed and, CH-AUTO C5, as mailed today, each claim printed in its history (Mark Mailed for another date or a
		///tracking number).</summary>
		private void butPrint_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
				return;
			}
			List<long> listMailingNums=OpenPmsApiClaimsToSend.GetMailingNumsToPrint(_listMailingRows,GetSelectedMailingRows());
			if(listMailingNums.Count==0) {
				MsgBox.Show(this,OpenPmsApiClaimsToSend.MessageNoneToPrint);
				return;
			}
			string labels=GetLabels();
			byte[] pdf=Array.Empty<byte>();
			string message="";
			bool isFetched=false;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the packets from the OpenPMS API...");
			progressWin.ActionMain=() => {
				isFetched=OpenPmsApiClaimsToSend.FetchPrint(GetClient(),listMailingNums,labels,out pdf,out message);
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return;
			}
			if(!isFetched) {
				MessageBox.Show(this,Lan.g(this,message));
				return;
			}
			ShowPdf(pdf,Lan.g(this,"Claims to Mail"));
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,OpenPmsApiClaimsToSend.MessageAskPrinted)) {
				return;
			}
			List<MailingRow> listRowsPrinted=OpenPmsApiClaimsToSend.GetMailingRows(_listMailingRows,listMailingNums);
			List<long> listClaimNumsMailed=new List<long>();
			ProgressWin progressWinMark=new ProgressWin();
			progressWinMark.StartingMessage=Lan.g(this,"Recording the packets as printed and mailed...");
			progressWinMark.ActionMain=() => {
				OpenPmsApiClaimsToSend.MarkPrintedAndMailed(GetClient(),listRowsPrinted,DateTime.Today,listClaimNumsMailed.Add,
					out message);
			};
			progressWinMark.ShowDialog();
			if(message!="") {
				MessageBox.Show(this,message);
			}
			MarkClaims(listClaimNumsMailed);
			RefreshRows();
		}

		///<summary>CH-MAIL: shows one mailing's packet again, to reprint it. Nothing is recorded.</summary>
		private void butView_Click(object sender,EventArgs e) {
			List<MailingRow> listRowsSelected=GetSelectedMailingRows();
			if(listRowsSelected.Count!=1) {
				MsgBox.Show(this,OpenPmsApiClaimsToSend.MessageSelectOneMailing);
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
				return;
			}
			long mailingNum=listRowsSelected[0].MailingNum;
			byte[] pdf=Array.Empty<byte>();
			string message="";
			bool isFetched=false;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the packet from the OpenPMS API...");
			progressWin.ActionMain=() => {
				isFetched=OpenPmsApiClaimsToSend.FetchDocument(GetClient(),mailingNum,out pdf,out message);
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return;
			}
			if(!isFetched) {
				MessageBox.Show(this,Lan.g(this,message));
				return;
			}
			ShowPdf(pdf,listRowsSelected[0].ClaimIdentifier);
		}

		///<summary>CH-MAIL: the program's PDF print preview, the PDF served from memory.</summary>
		private void ShowPdf(byte[] pdf,string title) {
			using FormPdfPreview formPdfPreview=new FormPdfPreview();
			formPdfPreview.Pdf=pdf;
			formPdfPreview.Text=Lan.g(this,"Print Preview")+(title=="" ? "" : " - "+title);
			formPdfPreview.ShowDialog();
		}

		///<summary>CH-MAIL: records the selected mailings as mailed (the date, today by default, and an optional tracking number), and each claim as
		///printed in its history.</summary>
		private void butMarkMailed_Click(object sender,EventArgs e) {
			List<MailingRow> listRowsSelected=GetSelectedMailingRows();
			if(listRowsSelected.Count==0) {
				MsgBox.Show(this,OpenPmsApiClaimsToSend.MessageSelectMailing);
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
				return;
			}
			InputBox inputBox=new InputBox(MakeMarkMailedParams(DateTime.Today));
			inputBox.Text=Lan.g(this,"Mark Mailed");
			inputBox.ShowDialog();
			if(inputBox.IsDialogCancel) {
				return;
			}
			DateTime dateMailed=inputBox.DateResult.Year<1880 ? DateTime.Today : inputBox.DateResult;
			string trackingNumber=inputBox.StringResult.Trim();
			if(!OpenPmsApiClaimsToSend.IsTrackingValid(trackingNumber)) {
				MsgBox.Show(this,OpenPmsApiClaimsToSend.MessageTrackingInvalid);
				return;
			}
			string message="";
			List<long> listClaimNumsMailed=new List<long>();
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Recording the mailings as mailed...");
			progressWin.ActionMain=() => {
				OpenPmsApiClaimsToSend.MarkMailed(GetClient(),listRowsSelected,dateMailed,trackingNumber,listClaimNumsMailed.Add,
					out message);
			};
			progressWin.ShowDialog();
			if(message!="") {
				MessageBox.Show(this,message);//a cancelled mailing (409) and the rest, in the API's words
			}
			MarkClaims(listClaimNumsMailed);
			RefreshRows();
		}

		///<summary>Once every mailing is recorded, so that a claim that cannot be marked keeps none of the others from it.</summary>
		private void MarkClaims(List<long> listClaimNumsMailed) {
			ClaimPrintJob claimPrintJob=new ClaimPrintJob();
			foreach(long claimNum in listClaimNumsMailed) {
				claimPrintJob.Mark(claimNum);
			}
			_=ClaimPrintL.FollowAsync(claimPrintJob,this);
		}

		///<summary>CH-MAIL: Mark Mailed's fields: the date mailed and the tracking number (the gallery draws the same window).</summary>
		public static List<InputBoxParam> MakeMarkMailedParams(DateTime dateDefault) {
			InputBoxParam inputBoxParamDate=new InputBoxParam();
			inputBoxParamDate.InputBoxType_=InputBoxType.ValidDate;
			inputBoxParamDate.LabelText=Lans.g("FormClaimsHeld","Date mailed");
			inputBoxParamDate.Text=dateDefault.ToShortDateString();
			InputBoxParam inputBoxParamTracking=new InputBoxParam();
			inputBoxParamTracking.InputBoxType_=InputBoxType.TextBox;
			inputBoxParamTracking.LabelText=Lans.g("FormClaimsHeld","Tracking number (optional)");
			inputBoxParamTracking.MaxLengthText=OpenPmsApiClaimsToSend.MaxTrackingLength;
			return new List<InputBoxParam> { inputBoxParamDate,inputBoxParamTracking };
		}

		///<summary>CH-MAIL: Cancel Mailing's field: the reason (the gallery draws the same window).</summary>
		public static List<InputBoxParam> MakeCancelMailingParams() {
			InputBoxParam inputBoxParamReason=new InputBoxParam();
			inputBoxParamReason.InputBoxType_=InputBoxType.TextBox;
			inputBoxParamReason.LabelText=Lans.g("FormClaimsHeld","Why will this mailing not be sent? (for example: Sent another way)");
			inputBoxParamReason.MaxLengthText=OpenPmsApiClaimsToSend.MaxCancelReasonLength;
			return new List<InputBoxParam> { inputBoxParamReason };
		}

		///<summary>CH-MAIL: cancels one mailing that will not be mailed, with its reason, asked first.</summary>
		private void butCancelMailing_Click(object sender,EventArgs e) {
			List<MailingRow> listRowsSelected=GetSelectedMailingRows();
			if(listRowsSelected.Count!=1) {
				MsgBox.Show(this,OpenPmsApiClaimsToSend.MessageSelectOneMailing);
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
				return;
			}
			InputBox inputBox=new InputBox(MakeCancelMailingParams());
			inputBox.Text=Lan.g(this,"Cancel Mailing");
			inputBox.ShowDialog();
			if(inputBox.IsDialogCancel) {
				return;
			}
			string reason=inputBox.StringResult.Trim();
			if(!OpenPmsApiClaimsToSend.IsCancelReasonValid(reason)) {
				MsgBox.Show(this,OpenPmsApiClaimsToSend.MessageReasonRequired);
				return;
			}
			long mailingNum=listRowsSelected[0].MailingNum;
			bool isCancelled=false;
			string message="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Cancelling the mailing...");
			progressWin.ActionMain=() => {
				isCancelled=OpenPmsApiClaimsToSend.Cancel(GetClient(),mailingNum,reason,out message);
			};
			progressWin.ShowDialog();
			if(!isCancelled && message!="") {
				MessageBox.Show(this,Lan.g(this,message));//a mailed one (409) and the rest, in the API's words
			}
			RefreshRows();
		}

		private void gridMain_CellDoubleClick(object? sender,ODGridClickEventArgs e) {
			if(e.Row<0 || e.Row>=gridMain.ListGridRows.Count) {
				return;
			}
			object tag=gridMain.ListGridRows[e.Row].Tag;
			long claimNum=tag switch {
				MailingRow mailingRow => mailingRow.ClaimNum,
				SeatHoldRow seatHoldRow => seatHoldRow.ClaimNum,//SEAT-DATE-2
				HeldClaimRow heldClaimRow => heldClaimRow.ClaimNum,
				_ => 0
			};
			OpenClaim(claimNum);
		}

		///<summary>Edit Claim on the claim; Waiting for Seat is read again after it (its buttons may have released the claim).</summary>
		private void OpenClaim(long claimNum) {
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
				return;
			}
			Claim? claim=claimNum==0 ? null : Claims.GetClaim(claimNum);
			if(claim==null) {
				MsgBox.Show(this,"The claim has been deleted.");
				return;
			}
			using(FormClaimEdit formClaimEdit=new FormClaimEdit(claim,Patients.GetPat(claim.PatNum),Patients.GetFamily(claim.PatNum))) {
				formClaimEdit.ShowDialog();
			}
			if(IsSeatShown()) {
				RefreshRows();
			}
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			RefreshRows();
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
	}
}

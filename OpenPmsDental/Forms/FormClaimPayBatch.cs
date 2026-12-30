using System;
using System.Data;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using System.Linq;
using System.Globalization;
using ApiSaveScope=OpenPmsDentalBusiness.Api.ApiSaveScope;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormClaimPayBatch:FormODBase {
		//private bool ControlDown;
		///<summary></summary>
		public bool IsNew;
		private ClaimPayment _claimPayment;
		private bool _isDeleting;
		///<summary>The payment, its claims, their order or its EOBs were changed here. Closing the window has a line in the Audit Trail only then: before, looking at a payment said that it was edited.</summary>
		private bool _isChanged;
		///<summary>If this is not zero upon closing, then we will jump to the account module of that patient and highlight the claim.</summary>
		public long GotoClaimNum;
		///<summary>If this is not zero upon closing, then we will jump to the account module of that patient and highlight the claim.</summary>
		public long GotoPatNum;
		///<summary>The list of claims that have been detached in this window.</summary>
		private List<ClaimPaySplit> _listDetachedClaims=new List<ClaimPaySplit>();
		private List<ClaimPaySplit> _listClaimsOutstanding=null;
		private List<ClaimPaySplit> _listClaimsAttached;
		///<summary>Set to true if the batch list was accessed originally by going through a claim.  This disables the GotoAccount feature.  It also causes OK/Cancel buttons to show so that user can cancel out of a brand new check creation.</summary>
		public bool IsFromClaim;
		///<summary>A partial payment is changed and deleted with the permission to create or to edit insurance payments; looking at one from its claim needs neither (owner, 2026-12-26). A finished one needs the
		///permission to edit them, also for the order of its claims.</summary>
		private bool _isReadOnly;

		///<summary></summary>
		public FormClaimPayBatch(ClaimPayment claimPaymentCur,bool isRefreshNeeded=false) {
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			if(isRefreshNeeded && !IsReadThroughApi) {
				claimPaymentCur=ClaimPayments.GetOne(claimPaymentCur?.ClaimPaymentNum??0);
			}
			_claimPayment=claimPaymentCur;
			gridAttached.ContextMenuStrip=menuRightAttached;
			gridAttached.DoAddGridItemsToContextMenuStrip=true;
			gridOut.ContextMenuStrip=menuRightOut;
			gridOut.DoAddGridItemsToContextMenuStrip=true;
			Lan.F(this);
		}

		private void FormClaimPayEdit_Load(object sender, System.EventArgs e) {
			SetFilterControlsAndAction(() => FillGrids(doRefreshOutstandingClaims:false),textName,textClaimID);
			if(_claimPayment==null) {
				MsgBox.Show(this,"Claim payment does not exist.");
				DialogResult=DialogResult.Abort;
				if(!this.Modal) {
					Close();
				}
				return;
			}
			if(Reads_Open()) {
				return;//the rest when the payment is there
			}
			LoadPayment();
			ShowEob(EobAttaches.Exists(_claimPayment.ClaimPaymentNum));
		}

		///<summary>The rest of Load, with the payment.</summary>
		private void LoadPayment() {
			_isReadOnly=!IsNew && !ClaimPayments.IsChangeAuthorized(_claimPayment,true);//whoever opened it as a new one had the permission to create it
			if(IsFromClaim && IsNew) {
				//ok and cancel
				labelInstruct1.Visible=false;
				labelInstruct2.Visible=false;
				gridOut.Visible=false;
				groupFilters.Visible=false;
				butAttach.Visible=false;
				butViewEra.Visible=false;
			}
			else {
				butSave.Visible=false;
			}
			if(IsFromClaim) {
				//Remove context menus from the grids.  This preserves old functionality.
				//Without a ContextMenuStrip the grids make their own (Copy Cell Text, Copy Rows and the links), as the empty ContextMenu did.
				gridAttached.ContextMenuStrip=null;
				gridOut.ContextMenuStrip=null;
			}
			FillClaimPayment();
			textCarrier.Text=textCarrierName.Text;
			FillGrids();
			if(_claimPayment.IsPartial){
				//an incomplete payment that's not yet locked
				if(_isReadOnly) {
					butDelete.Enabled=false;
					butAttach.Enabled=false;
					butDetach.Enabled=false;
					butUp.Visible=false;
					butDown.Visible=false;
				}
			}
			else{//locked
				if(!Security.IsAuthorized(EnumPermType.InsPayEdit,_claimPayment.CheckDate)) {
					butDelete.Enabled=false;
					gridAttached.AllowSelection=false;
					gridAttached.CellDoubleClick-=gridAttached_CellDoubleClick;
					butClaimPayEdit.Enabled=false;
					butUp.Visible=false;
					butDown.Visible=false;
				}
				//someone with permission can double click on the top grid to edit amounts and can edit the object fields as well.
				butDetach.Visible=false;
				gridOut.Visible=false;
				groupFilters.Visible=false;
				labelInstruct1.Visible=false;
				labelInstruct2.Visible=false;
				butAttach.Visible=false;
			}
		}

		private void ShowEob(bool hasEob) {
			if(hasEob) {
				textEobIsScanned.Text=Lan.g(this,"Yes");
				butView.Text="View EOB";
			}
			else {
				textEobIsScanned.Text=Lan.g(this,"No");
				butView.Text="Scan EOB";
			}
		}

		private void FillClaimPayment() {
			textClinic.Text=Clinics.GetAbbr(_claimPayment.ClinicNum);
			if(_claimPayment.CheckDate.Year>1800) {
				textDate.Text=_claimPayment.CheckDate.ToShortDateString();
			}
			if(_claimPayment.DateIssued.Year>1800) {
				textDateIssued.Text=_claimPayment.DateIssued.ToShortDateString();
			}
			textAmount.Text=_claimPayment.CheckAmt.ToStringNetFx("F");
			textCheckNum.Text=_claimPayment.CheckNum;
			textBankBranch.Text=_claimPayment.BankBranch;
			textCarrierName.Text=_claimPayment.CarrierName;
			textNote.Text=_claimPayment.Note;
			textPayType.Text=Defs.GetName(DefCat.InsurancePaymentType,_claimPayment.PayType);
			textPayGroup.Text=Defs.GetName(DefCat.ClaimPaymentGroups,_claimPayment.PayGroup);
		}

		private void FillGrids(bool doRefreshOutstandingClaims=true){
			if(Reads_FillGrids(doRefreshOutstandingClaims)) {
				return;
			}
			Cursor.Current=Cursors.WaitCursor;
			#region gridAttached
			_listClaimsAttached=Claims.GetAttachedToPayment(_claimPayment.ClaimPaymentNum);
			List<long> listClaimNumsToUpdate=new List<long>();
			List<int> listPaymentRows=new List<int>();
			for(int i=0;i<_listClaimsAttached.Count;i++) {
				if(_listClaimsAttached[i].PaymentRow!=i+1) {
					listClaimNumsToUpdate.Add(_listClaimsAttached[i].ClaimNum);
					listPaymentRows.Add(i+1);
					_listClaimsAttached[i].PaymentRow=i+1;
				}
			}
			if(!_isReadOnly) {
				ClaimProcs.SetPaymentRow(listClaimNumsToUpdate,_claimPayment.ClaimPaymentNum,listPaymentRows);
			}
			DrawGridAttached();
			#endregion gridAttached
			if(!HasGridOut()) {
				Cursor.Current=Cursors.Default;
				return;
			}
			#region gridOutstanding
			int scrollValue=gridOut.ScrollValue;
			int selectedIdx=gridOut.GetSelectedIndex();
			if(doRefreshOutstandingClaims || _listClaimsOutstanding==null) {
				_listClaimsOutstanding=Claims.GetOutstandingClaims(textCarrier.Text,PrefC.DateClaimReceivedAfter);
				_listDetachedClaims.Clear();
			}
			else {
				//Remove ClaimPaySplits that are attached to the insurance payment.
				_listClaimsOutstanding.RemoveAll(x => _listClaimsAttached.Select(y => y.ClaimNum).Contains(x.ClaimNum));
				//Add claims that have been detached if necessary.
				for(int i=0;i<_listDetachedClaims.Count;i++) {
					if(!_listClaimsAttached.Any(x => x.ClaimNum==_listDetachedClaims[i].ClaimNum)
						&& !_listClaimsOutstanding.Any(x => x.ClaimNum==_listDetachedClaims[i].ClaimNum)) 
					{
						_listClaimsOutstanding.Add(_listDetachedClaims[i]);
					}
				}
			}
			DrawGridOut();
			gridOut.ScrollValue=scrollValue;
			gridOut.SetSelected(selectedIdx,true);
			#endregion gridOutstanding
			Cursor.Current=Cursors.Default;
		}

		///<summary>False: it isn't visible, as the new batch payment was opened from a claim, or the payment is locked (not partial). Then there is nothing to fill it with.</summary>
		private bool HasGridOut() {
			return !(IsFromClaim && IsNew) && _claimPayment.IsPartial;
		}

		private void DrawGridAttached() {
			gridAttached.BeginUpdate();
			gridAttached.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g(this,"#"),25);
			gridAttached.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Service Date"),80);
			gridAttached.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Clinic"),70);
			gridAttached.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Claim Status"),80);
			gridAttached.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Carrier"),186);
			gridAttached.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Patient"),130);
			gridAttached.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Fee"),70,HorizontalAlignment.Right);
			gridAttached.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Payment"),70,HorizontalAlignment.Right);
			gridAttached.Columns.Add(col); 
			gridAttached.ListGridRows.Clear();
			GridRow row;
			double total=0;
			for(int i=0;i<_listClaimsAttached.Count;i++) {
				total+=_listClaimsAttached[i].InsPayAmt;
				row=new GridRow();
				row.Cells.Add(_listClaimsAttached[i].PaymentRow.ToString());
				row.Cells.Add(_listClaimsAttached[i].DateClaim.ToShortDateString());
				row.Cells.Add(_listClaimsAttached[i].ClinicDesc);
				if(_listClaimsAttached[i].ClaimStatus=="S") {
					row.Cells.Add("Sent");
				}
				else if(_listClaimsAttached[i].ClaimStatus=="R") {
					row.Cells.Add("Received");
				}
				else {
					row.Cells.Add("Unknown");
				}
				row.Cells.Add(_listClaimsAttached[i].Carrier);
				row.Cells.Add(_listClaimsAttached[i].PatName);
				row.Cells.Add(_listClaimsAttached[i].FeeBilled.ToStringNetFx("F"));
				row.Cells.Add(_listClaimsAttached[i].InsPayAmt.ToStringNetFx("F"));
				row.Tag=_listClaimsAttached[i];
				gridAttached.ListGridRows.Add(row);
			}
			gridAttached.Tag=_listClaimsAttached;
			gridAttached.EndUpdate();
			textTotal.Text=total.ToStringNetFx("F");
		}

		private void DrawGridOut() {
			gridOut.BeginUpdate();
			gridOut.Columns.Clear();
			GridColumn col;
			GridRow row;
			col=new GridColumn("",25);//so that it lines up with the grid above
			gridOut.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Service Date"),80);
			gridOut.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Clinic"),70);
			gridOut.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Claim Status"),80);
			gridOut.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Carrier"),186);
			gridOut.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Patient"),130);
			gridOut.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Fee"),70,HorizontalAlignment.Right);
			gridOut.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Payment"),70,HorizontalAlignment.Right);
			gridOut.Columns.Add(col);
			gridOut.ListGridRows.Clear();
			for(int i=0;i<_listClaimsOutstanding.Count;i++) {
				if(textClaimID.Text!="" && !_listClaimsOutstanding[i].ClaimIdentifier.Contains(textClaimID.Text.Trim())) {
					continue;
				}
				if(textName.Text!="" && !_listClaimsOutstanding[i].PatName.ToLower().Contains(textName.Text.ToLower().Trim())) {
					continue;
				}
				row=new GridRow();
				row.Cells.Add("");
				row.Cells.Add(_listClaimsOutstanding[i].DateClaim.ToShortDateString());
				row.Cells.Add(_listClaimsOutstanding[i].ClinicDesc);
				if(_listClaimsOutstanding[i].ClaimStatus=="S") {
					row.Cells.Add("Sent");
				}
				else if(_listClaimsOutstanding[i].ClaimStatus=="R") {
					row.Cells.Add("Received");
				}
				else {
					row.Cells.Add("Unknown");
				}
				row.Cells.Add(_listClaimsOutstanding[i].Carrier);
				row.Cells.Add(_listClaimsOutstanding[i].PatName);
				row.Cells.Add(_listClaimsOutstanding[i].FeeBilled.ToStringNetFx("F"));
				row.Cells.Add(_listClaimsOutstanding[i].InsPayAmt.ToStringNetFx("F"));
				row.Tag=_listClaimsOutstanding[i];
				gridOut.ListGridRows.Add(row);
			}
			gridOut.Tag=_listClaimsOutstanding;
			gridOut.EndUpdate();
		}

		/// <summary>Runs aging for all families for patient's on claims attached to payment</summary>
		private void RunAgingForClaims() {
			if(Reads_RunAging()) {
				return;
			}
			List<long> listGuarNums = Patients.GetGuarantorsForPatNums(_listClaimsAttached.Select(x => x.PatNum).ToList());
			//looping through guarNums 1 at a time to avoid using the famaging table, otherwise we would need to check/set the AgingBeginDateTime pref and signal other instances
			if(StatementRunL.IsApiWay()) {
				StatementRunL.UpdateAging(this,listGuarNums);//SP-STMT: updateFamiliesAging through the OpenPMS API, all at once.
				return;
			}
			for(int i=0;i<listGuarNums.Count;i++) {
				Ledgers.ComputeAging(listGuarNums[i],DateTime.Today);
			}
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			FillGrids();
		}

		private void butClaimPayEdit_Click(object sender,EventArgs e) {
			using FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(_claimPayment);
			formClaimPayEdit.IsFinalizePayment=IsNew;
			formClaimPayEdit.DataRead=Reads_GetShown();
			using(Reads_BeginSaves()) {
				_isChanged|=formClaimPayEdit.ShowDialog()==DialogResult.OK;
			}
			_claimPayment=formClaimPayEdit.ClaimPaymentCur;
			if(formClaimPayEdit.IsChangedElsewhere) {
				_claimPayment=ClaimPayments.GetOne(_claimPayment.ClaimPaymentNum)??_claimPayment;
			}
			FillClaimPayment();
			FillGrids();//For customer 5769, who was getting ocassional Chinese chars in the Amount boxes.
		}

		private void butAttach_Click(object sender,EventArgs e) {
			if(gridOut.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select at least one paid claim from the Outstanding Claims grid below.");
				return;
			}
			bool hasClaimNoValidReceivedPayments=false;
			int paymentRow=gridAttached.ListGridRows.Count+1;//1-indexed: after the last one
			List<ClaimPaySplit> listClaimPaySplits=gridOut.SelectedTags<ClaimPaySplit>();
			using ApiSaveScope apiSaveScope=Reads_BeginSaves();
			Reads_BeginAttach();
			if(Reads_TryAttach(listClaimPaySplits.Select(x => x.ClaimNum).ToList(),"There was at least one outstanding claim selected with no valid received payments.")) {
				FillGrids();
				return;
			}
			for(int i=0;i<listClaimPaySplits.Count;i++){
				if(ClaimProcs.AttachToPayment(listClaimPaySplits[i].ClaimNum,_claimPayment.ClaimPaymentNum,_claimPayment.CheckDate,paymentRow) > 0) {
					_isChanged=true;
					paymentRow++;//Only increment the paymentRow if there were claimprocs attached to the payment.
				}
				else {
					hasClaimNoValidReceivedPayments=true;
				}
			}
			Etrans835s.UpdateStatusesForPayment(_claimPayment.ClaimPaymentNum,_claimPayment.CheckNum);
			if(hasClaimNoValidReceivedPayments) {
				MsgBox.Show(this,"There was at least one outstanding claim selected with no valid received payments.");
			}
			FillGrids();//Always refresh the outstanding claims grid just in case there were non-received claimprocs attached to the claim (e.g. pre-auth).
		}

		private void butDetach_Click(object sender,EventArgs e) {
			if(gridAttached.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select a claim from the attached claims grid above.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Remove selected claims from this check?")) {
				return;
			}
			List<ClaimPaySplit> listClaimPaySplits=gridAttached.SelectedTags<ClaimPaySplit>();
			using ApiSaveScope apiSaveScope=Reads_BeginSaves();
			try {
				ClaimProcs.DetachFromPayment(listClaimPaySplits.Select(x => x.ClaimNum).ToList(),_claimPayment.ClaimPaymentNum);
				_isChanged=true;
				Etrans835s.UpdateStatusesForDetached(listClaimPaySplits.Select(x => x.ClaimNum).ToList(),_claimPayment.CheckNum);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//CLAIMS-MOVE-7: detachClaimsFromClaimPayment refused (a payment on a deposit)
				OpenPmsDentalBusiness.Api.ApiLog.Write("CLAIMS-MOVE: detachClaimsFromClaimPayment for payment "+_claimPayment.ClaimPaymentNum+": "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
				return;
			}
			_listDetachedClaims.AddRange(listClaimPaySplits);
			FillGrids(false);
			if(IsReadThroughApi) {
				return;//it numbers the claims that are left
			}
			bool didReorder=false;
			for(int i=0;i<gridAttached.ListGridRows.Count;i++) {
				ClaimPaySplit claimPaySplitAttached=(ClaimPaySplit)gridAttached.ListGridRows[i].Tag;
				if(claimPaySplitAttached.PaymentRow!=i+1) {
					ClaimProcs.SetPaymentRow(claimPaySplitAttached.ClaimNum,_claimPayment.ClaimPaymentNum,i+1);
					didReorder=true;
				}
			}
			if(didReorder) {
				FillGrids(false);
			}
		}

		private void gridAttached_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
				return;
			}
			//top grid
			//bring up claimedit window.  User should be able to edit if not locked.
			if(e.Row<0 || e.Row>=gridAttached.ListGridRows.Count) {//If an invalid row was clicked on somehow, return.
				return;
			}
			ClaimPaySplit claimPaySplit=(ClaimPaySplit)gridAttached.ListGridRows[e.Row].Tag;
			using FormClaimEdit formClaimEdit=ClaimEditL.TryMake(this,claimPaySplit.ClaimNum);
			if(formClaimEdit==null) {
				FillGrids();
				return;
			}
			formClaimEdit.IsFromBatchWindow=true;
			formClaimEdit.ShowDialog();
			FillGrids();	
		}

		private void butUp_Click(object sender,EventArgs e) {
			if(gridAttached.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an item in the grid first.");
				return;
			}
			int[] selectedIndices=new int[gridAttached.SelectedIndices.Length];//remember the selected rows so that we can reselect them
			for(int i=0;i<gridAttached.SelectedIndices.Length;i++) {
				selectedIndices[i]=gridAttached.SelectedIndices[i];
			}
			if(selectedIndices[0]==0) {//can't go up
				return;
			}
			using ApiSaveScope apiSaveScope=Reads_BeginSaves();
			for(int i=0;i<selectedIndices.Length;i++) {
				ClaimPaySplit claimPaySplitAbove=(ClaimPaySplit)gridAttached.ListGridRows[selectedIndices[i]-1].Tag;
				ClaimPaySplit claimPaySplitSelected=(ClaimPaySplit)gridAttached.ListGridRows[selectedIndices[i]].Tag;
				//In the db, move the one above down to the current pos
				ClaimProcs.SetPaymentRow(claimPaySplitAbove.ClaimNum,_claimPayment.ClaimPaymentNum,selectedIndices[i]+1);
				//and move this row up one
				ClaimProcs.SetPaymentRow(claimPaySplitSelected.ClaimNum,_claimPayment.ClaimPaymentNum,selectedIndices[i]);
			}
			_isChanged=true;
			FillGrids(false);
			if(IsReadThroughApi) {
				return;//the claims that were moved stay selected
			}
			for(int i=0;i<selectedIndices.Length;i++) {
				gridAttached.SetSelected(selectedIndices[i]-1,true);
			}
		}

		private void butDown_Click(object sender,EventArgs e) {
			if(gridAttached.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an item in the grid first.");
				return;
			}
			int[] selectedIndices=new int[gridAttached.SelectedIndices.Length];
			for(int i=0;i<gridAttached.SelectedIndices.Length;i++) {
				selectedIndices[i]=gridAttached.SelectedIndices[i];
			}
			if(selectedIndices[selectedIndices.Length-1]==gridAttached.ListGridRows.Count-1) {//already at the bottom
				return;
			}
			using ApiSaveScope apiSaveScope=Reads_BeginSaves();
			for(int i=selectedIndices.Length-1;i>=0;i--) {//go backwards
				ClaimPaySplit claimPaySplitBelow=(ClaimPaySplit)gridAttached.ListGridRows[selectedIndices[i]+1].Tag;
				ClaimPaySplit claimPaySplitSelected=(ClaimPaySplit)gridAttached.ListGridRows[selectedIndices[i]].Tag;
				//In the db, move the one below up to the current pos
				ClaimProcs.SetPaymentRow(claimPaySplitBelow.ClaimNum,_claimPayment.ClaimPaymentNum,selectedIndices[i]+1);
				//and move this row down one
				ClaimProcs.SetPaymentRow(claimPaySplitSelected.ClaimNum,_claimPayment.ClaimPaymentNum,selectedIndices[i]+2);
			}
			_isChanged=true;
			FillGrids(false);
			if(IsReadThroughApi) {
				return;
			}
			for(int i=0;i<selectedIndices.Length;i++) {
				gridAttached.SetSelected(selectedIndices[i]+1,true);
			}
		}

		private void gridOut_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
				return;
			}
			//bottom grid
			//bring up claimedit window
			//after returning from the claim edit window, use a query to get a list of all the claimprocs that have amounts entered for that claim, but have ClaimPaymentNumber of 0.
			//Set all those claimprocs to be attached.
			if(e.Row<0 || e.Row>=gridOut.ListGridRows.Count) {//If an invalid row was clicked on, return.
				return;
			}
			ClaimPaySplit claimPaySplit=(ClaimPaySplit)gridOut.ListGridRows[e.Row].Tag;
			using FormClaimEdit formClaimEdit=ClaimEditL.TryMake(this,claimPaySplit.ClaimNum);
			if(formClaimEdit==null) {
				FillGrids();
				return;
			}
			formClaimEdit.IsFromBatchWindow=true;
			formClaimEdit.ShowDialog();
			if(formClaimEdit.DialogResult!=DialogResult.OK || _isReadOnly){
				return;
			}
			using ApiSaveScope apiSaveScope=Reads_BeginSaves();
			Reads_BeginAttach();
			if(Reads_TryAttach(new List<long> { claimPaySplit.ClaimNum },"There are no valid received payments for this claim.")) {
				FillGrids(doRefreshOutstandingClaims:false);
				return;
			}
			if(ClaimProcs.AttachToPayment(claimPaySplit.ClaimNum,_claimPayment.ClaimPaymentNum,_claimPayment.CheckDate,gridAttached.ListGridRows.Count+1)==0) {
				MsgBox.Show(this,"There are no valid received payments for this claim.");
			}
			else {
				_isChanged=true;
				Etrans835s.UpdateStatusesForPayment(_claimPayment.ClaimPaymentNum,_claimPayment.CheckNum);
			}
			FillGrids(doRefreshOutstandingClaims:false);
		}

		private void butCarrierPick_Click(object sender,EventArgs e) {
			using FormCarriers formCarriers=new FormCarriers();
			formCarriers.IsSelectMode=true;
			if(formCarriers.ShowDialog()!=DialogResult.OK) {
				return;
			}
			textCarrier.Text=formCarriers.CarrierSelected.CarrierName;
			FillGrids();
		}

		private void menuItemGotoAccount_Click(object sender,EventArgs e) {
			//for the upper grid
			if(gridAttached.SelectedIndices.Length!=1 || !Security.IsAuthorized(EnumPermType.AccountModule)) {
				return;
			}
			ClaimPaySplit claimPaySplitSelected=gridAttached.SelectedTag<ClaimPaySplit>();
			GotoPatNum=claimPaySplitSelected.PatNum;
			GotoClaimNum=claimPaySplitSelected.ClaimNum;
			Patient pat=Patients.GetPat(GotoPatNum);
			GlobalFormOpenDental.PatientSelected(pat,isRefreshCurModule:false);
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account, claimNum:GotoClaimNum);
		}

		private void menuItemGotoOut_Click(object sender,EventArgs e) {
			//for the lower grid
			if(gridOut.SelectedIndices.Length!=1 || !Security.IsAuthorized(EnumPermType.AccountModule)) {
				return;
			}
			ClaimPaySplit claimPaySplitSelected=gridOut.SelectedTag<ClaimPaySplit>();
			GotoPatNum=claimPaySplitSelected.PatNum;
			GotoClaimNum=claimPaySplitSelected.ClaimNum;
			Patient pat=Patients.GetPat(GotoPatNum);
			GlobalFormOpenDental.PatientSelected(pat,isRefreshCurModule:false);
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account, claimNum:GotoClaimNum);
		}

		//private void menuItemGoToAccount_Click(object sender,EventArgs e) {
			
			//Patient pat=Patients.GetPat(FormCS.GotoPatNum);
			//OnPatientSelected(FormCS.GotoPatNum,pat.GetNameLF(),pat.Email!="",pat.ChartNumber);
			//GotoModule.GotoClaim(FormCS.GotoClaimNum);
		//}

		private void ShowSecondaryClaims() {
			List<(DateTime dateProc,long patNum,string patName)> listSecondaryClaims;
			if(IsReadThroughApi) {
				listSecondaryClaims=_insurancePaymentDataClosing.ListSecondaryClaims.ToList();
			}
			else {
				List<ClaimPaySplit> listClaimPaySplitsAttached=(List<ClaimPaySplit>)gridAttached.Tag;
				listSecondaryClaims=Claims.GetSecondaryClaims(listClaimPaySplitsAttached).Select().Select(x => (PIn.Date(x["ProcDate"].ToString()),PIn.Long(x["PatNum"].ToString()),
					Patients.GetPat(PIn.Long(x["PatNum"].ToString())).GetNameLF())).ToList();
			}
			if(listSecondaryClaims.Count==0) {
				return;
			}
			string message="Some of the payments have secondary claims: \r\n"
				+"Date of Service | PatNum | Patient Name";
			for(int i=0;i<listSecondaryClaims.Count;i++) {
				message+="\r\n"+listSecondaryClaims[i].dateProc.ToShortDateString()
					+" | "+listSecondaryClaims[i].patNum
					+" | "+listSecondaryClaims[i].patName;
			}
			message+="\r\n\r\nPrint this list, then use it to review and send secondary claims.";
			using MsgBoxCopyPaste msgBox=new MsgBoxCopyPaste(message);
			msgBox.ShowDialog();
		}

		///<summary>Validates that the numbers behind the Amount and Total text boxes equate.
		///Shows a friendly exception message which will allow us engineers to click the Details label in order to get more information.
		///Customers have called in with very strange things happening with these two text box values not equating in the past (UI glitches?).</summary>
		private bool IsAmountAndTotalEqual(bool isSilent=false) {
			List<ClaimPaySplit> listClaimPaySplitsAttached=(List<ClaimPaySplit>)gridAttached.Tag;
			// There are instances that the check amount when this form is launched gets modified by another instance of Open Dental and the amount when the form launched
			// does not match the current amount of the check. This can lead to a claimpayment being marked as partial (it was partial when this form was launched), but in reality
			// the payment is not partial, it was modified after this window loaded to be a full payment. Checking the current value of the payment at this stage before marking the 
			// payment as partial or not should reduce this error significantly.
			ClaimPayment claimPayment=IsReadThroughApi ? _insurancePaymentDataClosing?.ClaimPayment : ClaimPayments.GetOne(_claimPayment.ClaimPaymentNum);
			double amountRaw;
			if(claimPayment==null) {
				MsgBox.Show(Lan.g(this, "Payment has been deleted in another instance of the program, please close and re-open."));
				return false;
            }
			else {
				amountRaw=claimPayment.CheckAmt;
			}
			double totalRaw=IsReadThroughApi ? _insurancePaymentDataClosing.TotalAttached
				: listClaimPaySplitsAttached.Sum(x => x.InsPayAmt);//textTotal is filled like this every time FillGrid is invoked.
			//We used to use textbox.Text which was displaying the above doubles utilizing .ToString("F")
			//which uses the "Default precision specifier: Defined by NumberFormatInfo.NumberDecimalDigits."
			//When the precision specifier controls the number of fractional digits in the result string, the result strings reflect numbers that are 
			//rounded away from zero (that is, using MidpointRounding.AwayFromZero).
			//Therefore, in order to preserve old behavior, we are going to apply rounding utilizing
			//NumberFormatInfo.NumberDecimalDigits along with MidpointRounding.AwayFromZero on both doubles in question (amount and total).
			//E.g. we need to preserve the old logic which would take the double 18934.1879 and display it to the user as 18934.19 (note the rounding).
			//see https://docs.microsoft.com/en-us/dotnet/standard/base-types/standard-numeric-format-strings#FFormatString for more details.
			int digits=NumberFormatInfo.CurrentInfo.NumberDecimalDigits;
			double amountRounded=Math.Round(amountRaw,digits,MidpointRounding.AwayFromZero);
			double totalRounded=Math.Round(totalRaw,digits,MidpointRounding.AwayFromZero);
			if(!CompareDouble.IsEqual(amountRounded,totalRounded)) {
				if(!isSilent) {
					FriendlyException.Show("Amounts do not match.",new ApplicationException("Variables:\r\n"
						+"NumberFormatInfo.CurrentInfo.NumberDecimalDigits: "+digits+"\r\n"
						+"amountRaw: "+amountRaw.ToStringNetFx()+"\r\n"
						+"amountRounded: "+amountRounded.ToStringNetFx()+"\r\n"
						+"totalRaw: "+totalRaw.ToStringNetFx()+"\r\n"
						+"totalRounded: "+totalRounded.ToStringNetFx()+"\r\n"
						+"The above values need to equate within a small epsilon to be acceptable.  See ODExtensions.IsZero().\r\n"
						+"Math.Abs("+amountRounded.ToStringNetFx()+"-"+totalRounded.ToStringNetFx()+") = "+Math.Abs(amountRounded-totalRounded).ToStringNetFx()));
				}
				return false;
			}
			return true;
		}

		private void butView_Click(object sender,EventArgs e) {
			using FormImages formImages=new FormImages();
			formImages.ClaimPaymentNum=_claimPayment.ClaimPaymentNum;
			List<long> listEobAttachNums=IsReadThroughApi ? null : GetEobAttachNums();
			using(Reads_BeginSaves()) {
				formImages.ShowDialog();
			}
			if(!IsReadThroughApi) {
				List<long> listEobAttachNumsNow=GetEobAttachNums();
				_isChanged|=!listEobAttachNumsNow.SequenceEqual(listEobAttachNums);//an EOB that was added has no other line
				ShowEob(listEobAttachNumsNow.Count>0);
			}
			FillClaimPayment();//For customer 5769, who was getting ocassional Chinese chars in the Amount boxes.
			FillGrids();//ditto
		}
		
		private List<long> GetEobAttachNums() {
			return EobAttaches.Refresh(_claimPayment.ClaimPaymentNum).Select(x => x.EobAttachNum).OrderBy(x => x).ToList();
		}

		private void butViewEra_Click(object sender,EventArgs e) {//Only clickable when IsFromClaim is true
			List<long> listClaimNums=_listClaimsAttached.Select(x => x.ClaimNum).Distinct().ToList();
			EtransL.ViewEra(listClaimNums);
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this insurance check?")){
				return;
			}
			if(_claimPayment.IsPartial) {//probably new
				//this delete button already disabled without the permission to create or edit insurance payments
			}
			else {//locked
				//this delete button already disabled if no permission
			}
			try{
				ClaimPaymentsRouted.Delete(_claimPayment);//CLAIMS-MOVE-7: deleteClaimPayment with the claims area served
			}
			catch(ApplicationException ex){
				MessageBox.Show(ex.Message);
				return;
			}
			_isDeleting=true;
			Close();
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(!Reads_TryReadForClosing() || !IsAmountAndTotalEqual()) {
				return;
			}
			if(gridAttached.ListGridRows.Count==0) {
				MsgBox.Show(this,"At least one claim must be attached to this insurance payment.");
				return;
			}
			if(!PrefC.GetBool(PrefName.AllowFutureInsPayments)
				&& !PrefC.GetBool(PrefName.FutureTransDatesAllowed)
				&& _claimPayment.CheckDate.Date>OpenPmsDentalBusiness.Api.ClaimsArea.InsurancePaymentReads.GetNow().Date)
			{
				MsgBox.Show(this,"Insurance Payment Date must not be a future date.");
				return;
			}
			//No need to prompt user about secondary claims because they already went into each Account individually.
			_isClosingRead=IsReadThroughApi;
			DialogResult=DialogResult.OK;
			Close();
		}

		private void FormClaimPayBatch_FormClosing(object sender,FormClosingEventArgs e) {
			if(DialogResult==DialogResult.Cancel && IsFromClaim && IsNew) {//This acts as a Cancel button. Happens when butClose or the red x is clicked.
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Delete this payment?")) {
					e.Cancel=true;
					return;
				}
				_isDeleting=true;//the actual deletion will be handled in FormClaimEdit.
			}
			if(DialogResult==DialogResult.Abort || _claimPayment==null) {//This means that the ClaimPayment was null or deleted, so there's nothing we can do.
				return;
			}
			if(_isDeleting){//This is here because the delete button could also set this.
				if(!ClaimPaymentsRouted.IsLogTheApis()) {//CLAIMS-MOVE-7: deleteClaimPayment writes it
					SecurityLogs.MakeLogEntry(EnumPermType.InsPayEdit,0,RecordReferenceText.Capitalize(RecordReferenceText.Of(RecordKind.InsPayment,_claimPayment.ClaimPaymentNum))+" deleted");//NAMES-2
				}
				return;
			}
			if(IsDisposed) {//This should only happen if interupted by an Auto-Logoff.
				return; //Leave the payment as partial so the user can come back and edit.
			}
			if(IsReadsWaiting || !Reads_TryReadForClosing()) {
				return;//nothing was shown to finish, or it cannot be read now, which was said: the payment stays as it is
			}
			if(_claimPayment.IsPartial) {
				if(IsAmountAndTotalEqual(isSilent:true)) {
					if((IsReadThroughApi ? _insurancePaymentDataClosing.ListClaims.Count : gridAttached.ListGridRows.Count) > 0
						&& !PrefC.GetBool(PrefName.PromptForSecondaryClaim))
					{
						//If PromptForSecondaryClaim is enabled the user was prompted to make a decision when there are secondary claims for every claim they attached.
						//No point in showing them a list of any secondary claims since they already decided how to handle them individually.
						ShowSecondaryClaims();//always continues after this dlg
					}
					try {
						ClaimPaymentsRouted.Finish(_claimPayment);//CLAIMS-MOVE-7 follow-up (G21): updateClaimPayment finishes it
						_isChanged=true;
					}
					catch(ApplicationException ex) {
						MessageBox.Show(ex.Message);
						e.Cancel=true;
						return;
					}
				}
			}
			else {//locked
				if(!IsAmountAndTotalEqual()) {
					//Someone edited a locked payment
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Amounts do not match.  Continue anyway?")) {
						e.Cancel=true;
						return;
					}
				}
			}
			if(PrefC.GetBool(PrefName.AgingCalculateOnBatchClaimReceipt)) {
				RunAgingForClaims();
			}
			ClaimPaymentsRouted.LogClosed(_claimPayment.ClaimPaymentNum,IsNew,_isChanged);
		}
	}
}
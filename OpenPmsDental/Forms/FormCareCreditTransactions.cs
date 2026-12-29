using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Bridges;

namespace OpenPmsDental {
	public partial class FormCareCreditTransactions:FormODBase {
		///<summary>READS-PAYMENTS: the list of each grid; none while they are read from the database.</summary>
		private readonly Dictionary<GridOD,ApiListWindow<List<CareCreditListItem>>> _dictApiLists=new Dictionary<GridOD,ApiListWindow<List<CareCreditListItem>>>();
		///<summary>If null, we will get transactions for all patients. If set, we will only show transactions for the patient passed in.</summary>
		private Patient _patient;

		///<summary>Menuitem events are shared between the grids in each tab. This returns the grid based on the current tab selected.</summary>
		private GridOD getGrid() {
			if(tabControl.SelectedTab==tabTrans) { // transaction tab selected
				return gridMain;
			}
			if(tabControl.SelectedTab==tabQSBatchTrans) { //quickscreen batch tab selected
				return gridQSBatchTrans;
			}
			return gridError;
		}

		public FormCareCreditTransactions(Patient patient=null) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_patient=patient;
		}

		private void FormCareCreditTransactions_Load(object sender,EventArgs e) {
			if(_patient!=null) {
				Text+=$" - {_patient.GetNameFL()}";
			}
			SetFilterControlsAndAction(() => { RefreshData(); }
				,dateRangePicker,comboClinic,checkIncludeAck,comboStatuses
			);
			dateRangePicker.SetDateTimeFrom(DateTime.Now);
			dateRangePicker.SetDateTimeTo(DateTime.Now);
			comboStatuses.Items.AddList(CareCreditWebResponses.ListQSBatchTransactions,x => x.ToString());
			comboStatuses.SetAll(true);
			ShowFilters();
			FillGrids();
		}

		private void contextMenu_Opening(object sender,System.ComponentModel.CancelEventArgs e) {
			if(getGrid().SelectedIndices.Length<=0) {
				e.Cancel=true;
				return;
			}
			if(tabControl.SelectedTab==tabTrans) { 
				CareCreditWebResponse careCreditWebResponseSelected=getGrid().SelectedTag<CareCreditWebResponse>();
				acknowledgeToolStripMenuItem.Available=false; 
				viewErrorMessageMenuItem.Available=false;
				openPaymentToolStripMenuItem.Available=careCreditWebResponseSelected.PayNum!=0;
				if(careCreditWebResponseSelected.TransType==CareCreditTransType.Purchase) {
					processRefundToolStripMenuItem.Available=true;
				}
				else {
					processRefundToolStripMenuItem.Available=false;
				}
			}
			else if(tabControl.SelectedTab==tabQSBatchTrans) { 
				acknowledgeToolStripMenuItem.Available=false;
				openPaymentToolStripMenuItem.Available=false;
				processRefundToolStripMenuItem.Available=false;
				viewErrorMessageMenuItem.Available=false;
			}
			else if(tabControl.SelectedTab==tabErrors) { 
				acknowledgeToolStripMenuItem.Available=true;
				viewErrorMessageMenuItem.Available=true;
				openPaymentToolStripMenuItem.Available=false;
				processRefundToolStripMenuItem.Available=false;
				List<CareCreditWebResponse> listCareCreditWebResponseSelected=getGrid().SelectedTags<CareCreditWebResponse>();
				if(listCareCreditWebResponseSelected.All(x => x.ProcessingStatus==CareCreditWebStatus.ErrorAcknowledged)) {
					acknowledgeToolStripMenuItem.Enabled=false;
				}
			}
		}

		private void acknowledgeToolStripMenuItem_Click(object sender,EventArgs e) {
			AcknowledgeErrors();
		}

		private void menuItemGoTo_Click(object sender,EventArgs e) {
			if(getGrid().SelectedIndices.Length<1 || !Security.IsAuthorized(EnumPermType.AccountModule)) {
				return;
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:getGrid().SelectedTag<CareCreditWebResponse>().PatNum);
		}

		private void openPaymentToolStripMenuItem_Click(object sender,EventArgs e) {
			if(getGrid().SelectedIndices.Length<1) {
				return;
			}
			Payment payment=Payments.GetPayment(getGrid().SelectedTag<CareCreditWebResponse>().PayNum);
			if(payment==null) {//The payment has been deleted
				MsgBox.Show(this,"This payment no longer exists.");
				return;
			}
			Patient patient=Patients.GetPat(payment.PatNum);
			Family family=Patients.GetFamily(patient.PatNum);
			using FormPayment formPayment=new FormPayment(patient,family,payment,false);
			using(HoldSaves()) {
				formPayment.ShowDialog();
			}
			FillGrids();
		}

		private void viewErrorMessage_Click(object sender,EventArgs e) {
			CareCreditWebResponse careCreditWebResponseError=getGrid().SelectedTag<CareCreditWebResponse>();
			if(careCreditWebResponseError==null) {
				return;
			}
			new MsgBoxCopyPaste(careCreditWebResponseError.LastResponseStr).Show();
		}

		private void processReturnToolStripMenuItem_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today)) {//CreateFromPrefill(...) date defaults to MiscData.GetNowDateTime(); 
				return;
			}
			if(getGrid().SelectedIndices.Length<1) {
				return;
			}
			CareCreditWebResponse careCreditWebResponseSelected=getGrid().SelectedTag<CareCreditWebResponse>();
			CareCreditL.RefundTransaction(careCreditWebResponseSelected,OpenPmsDentalBusiness.Api.ProgramLinks.CareCreditPageSource.TransactionList);
			ForgetLists();
			FillGrids();
		}

		private void butAck_Click(object sender,EventArgs e) {
			AcknowledgeErrors();
		}

		private void butAll_Click(object sender,EventArgs e) {
			if(getGrid()!=gridError) {
				return;
			}
			getGrid().SetAll(true);
		}

		private void butNone_Click(object sender,EventArgs e) {
			if(getGrid()!=gridError) {
				return;
			}
			getGrid().SetAll(false);
		}

		private void butButAllQSTrans_Click(object sender,EventArgs e) {
			if(getGrid()!=gridQSBatchTrans) {
				return;
			}
			getGrid().SetAll(true);
		}

		private void butNoneQSBatch_Click(object sender,EventArgs e) {
			if(getGrid()!=gridQSBatchTrans) {
				return;
			}
			getGrid().SetAll(false);
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			ForgetLists();
			RefreshData();
		}

		private void RefreshData() {
			if(dateRangePicker.GetDateTimeFrom().Date>dateRangePicker.GetDateTimeTo().Date) {
				dateRangePicker.SetDateTimeFrom(DateTime.Now);
			}
			FillGrids();
		}

		private void gridCur_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(e.Row<0 || !Security.IsAuthorized(EnumPermType.AccountModule)) {
				return;
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:getGrid().SelectedTag<CareCreditWebResponse>().PatNum);
		}

		private void tabControl_SelectedIndexChanged(object sender,EventArgs e) {
			ShowFilters();
		}

		private void butProcessBatchQS_Click(object sender,EventArgs e) {
			if(getGrid()!=gridQSBatchTrans) {
				return;
			}
			List<CareCreditWebResponse> listCareCreditWebResponseExpiredBatches=getGrid().SelectedTags<CareCreditWebResponse>()
					.FindAll(x => x.ProcessingStatus==CareCreditWebStatus.ExpiredBatch);
			if(listCareCreditWebResponseExpiredBatches.IsNullOrEmpty()) {
				MsgBox.Show(this,"No expired batches are selected to reprocess.");
				return;
			}
			//OS-VENDOR: the OpenPMS API writes the rows (reprocessCareCreditBatches): ExpiredBatch to Pending, pending from now.
			List<long> listNums=listCareCreditWebResponseExpiredBatches.Select(x => x.CareCreditWebResponseNum).ToList();
			if(!ProgramLinksL.TryRun(Lan.g(this,"Reprocessing the expired batches..."),"Reprocessing the expired batches",
				x => x.ReprocessCareCreditBatches(listNums),out OpenPmsDentalBusiness.Api.SystemCareCreditResponseChanges _,out _))
			{
				return;
			}
			ForgetLists();
			FillGrids();
			MsgBox.Show(this,"Expired batches reprocessed.");
		}

		private void AcknowledgeErrors() {
			if(getGrid()!=gridError) {
				return;
			}
			List<CareCreditWebResponse> listCareCreditWebResponses=getGrid().SelectedTags<CareCreditWebResponse>();
			if(listCareCreditWebResponses.IsNullOrEmpty()) {
				MsgBox.Show(this,"No items selected.");
				return;
			}
			//OS-VENDOR: the OpenPMS API acknowledges them (acknowledgeCareCreditErrors) and counts those it skips for a closed merchant.
			List<long> listNums=listCareCreditWebResponses.FindAll(x => x.ProcessingStatus!=CareCreditWebStatus.ErrorAcknowledged)
				.Select(x => x.CareCreditWebResponseNum).ToList();
			long countMerchantClosed=0;
			if(listNums.Count>0) {
				if(!ProgramLinksL.TryRun(Lan.g(this,"Acknowledging the errors..."),"Acknowledging the CareCredit errors",
					x => x.AcknowledgeCareCreditErrors(listNums),out OpenPmsDentalBusiness.Api.SystemCareCreditResponseChanges systemCareCreditResponseChanges,
					out _))
				{
					return;
				}
				countMerchantClosed=systemCareCreditResponseChanges?.SkippedMerchantClosed??0;
			}
			string merchantClosedError="";
			if(countMerchantClosed > 0) {
				merchantClosedError=$" {countMerchantClosed} {Lan.g(this,"transactions not allowed to retry due to merchant closed")}.";
			}
			MessageBox.Show(this,$"{Lan.g(this,"Errors acknowledged")}.{merchantClosedError}");
			ForgetLists();
			FillGrids();
		}

		private void FillGrids() {
			FillGridMain();
			FillGridQSBatchTrans();
			FillGridError();
		}

		#region READS-PAYMENTS
		///<summary>The next FillGrids reads again: what was changed here is no save of the ledger, whose answer brings a list.</summary>
		private void ForgetLists() {
			foreach(ApiListWindow<List<CareCreditListItem>> apiList in _dictApiLists.Values) {
				apiList.Forget();
			}
		}

		///<summary>For a window that saves: null while the lists are read from the database.</summary>
		private IDisposable HoldSaves() {
			return _dictApiLists.Count==0 ? null : _dictApiLists[getGrid()].Saves();
		}

		///<summary>False: not read this way.</summary>
		private bool TryAsk(GridOD grid,string view,Action<List<CareCreditListItem>> actionShow,List<CareCreditWebStatus> listStatuses=null,bool isWithAcknowledged=false) {
			if(!LedgerL.IsReadThroughApi) {
				return false;
			}
			if(!_dictApiLists.TryGetValue(grid,out ApiListWindow<List<CareCreditListItem>> apiList)) {
				apiList=new ApiListWindow<List<CareCreditListItem>>(grid,LayoutManager,"CareCredit Transactions",LedgerLists.ReadCareCredit,actionShow,() => actionShow(new List<CareCreditListItem>()),
					x => ((CareCreditWebResponse)grid.ListGridRows[x].Tag).CareCreditWebResponseNum);
				_dictApiLists[grid]=apiList;
			}
			apiList.Ask(LedgerLists.AskCareCredit(view,dateRangePicker.GetDateTimeFrom(),dateRangePicker.GetDateTimeTo(),comboClinic.ListClinicNumsToShow,_patient?.PatNum??0,listStatuses,isWithAcknowledged));
			return true;
		}

		private static List<CareCreditListItem> GetItems(List<CareCreditWebResponse> listCareCreditWebResponses) {
			Dictionary<long,string> dictNames=Patients.GetPatientNameList(listCareCreditWebResponses.Select(x => x.PatNum).ToList()).GroupBy(x => x.PatNum).ToDictionary(x => x.Key,x => x.First().Name);
			return listCareCreditWebResponses.Select(x => new CareCreditListItem { Row=x,PatientName=dictNames.TryGetValue(x.PatNum,out string name) ? name : "" }).ToList();
		}
		#endregion READS-PAYMENTS

		private void FillGridMain() {
			if(TryAsk(gridMain,"Approved",ShowMain)) {
				return;
			}
			long patNum=_patient?.PatNum??0;
			List<CareCreditWebResponse> listCareCreditWebResponses=CareCreditWebResponses.GetApprovedTransactions(comboClinic.ListClinicNumsToShow,
				dateRangePicker.GetDateTimeFrom(),dateRangePicker.GetDateTimeTo(),patNum);
			ShowMain(GetItems(listCareCreditWebResponses));
		}

		private void ShowMain(List<CareCreditListItem> listItems) {
			listItems=listItems.OrderBy(x => x.PatientName).ToList();
			List<CareCreditWebResponse> listCareCreditWebResponses=listItems.Select(x => x.Row).ToList();
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(this,"Patient"),150));
			gridMain.Columns.Add(new GridColumn(Lan.g(this,"Amount"),80,HorizontalAlignment.Right));
			gridMain.Columns.Add(new GridColumn(Lan.g(this,"Date"),100));
			gridMain.Columns.Add(new GridColumn(Lan.g(this,"Tran Type"),120));
			if(PrefC.HasClinicsEnabled) {
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Clinic"),120));
			}
			gridMain.Columns.Add(new GridColumn(Lan.g(this,"Ref ID"),110));
			gridMain.ListGridRows.Clear();
			for(int i = 0;i<listCareCreditWebResponses.Count;++i) {
				GridRow row=new GridRow();
				row.Cells.Add(listItems[i].PatientName);
				row.Cells.Add(listCareCreditWebResponses[i].Amount.ToStringNetFx("f"));
				row.Cells.Add(listCareCreditWebResponses[i].DateTimeCompleted.ToShortDateString());
				row.Cells.Add(listCareCreditWebResponses[i].TransType.GetDescription());
				if(PrefC.HasClinicsEnabled) {
					string clinicAbbr=Clinics.GetAbbr(listCareCreditWebResponses[i].ClinicNum);
					row.Cells.Add(string.IsNullOrEmpty(clinicAbbr) ? Lan.g(this,"Unassigned") : clinicAbbr);
				}
				row.Cells.Add(listCareCreditWebResponses[i].RefNumber);
				row.Tag=listCareCreditWebResponses[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void FillGridQSBatchTrans() {
			if(TryAsk(gridQSBatchTrans,"BatchScreens",ShowQSBatchTrans,comboStatuses.GetListSelected<CareCreditWebStatus>())) {
				return;
			}
			long patNum=_patient?.PatNum??0;
			List<CareCreditWebResponse> listCareCreditWebResponseQsBatchTrans=CareCreditWebResponses.GetBatchQSTransactions(comboClinic.ListClinicNumsToShow,
				comboStatuses.GetListSelected<CareCreditWebStatus>(),dateRangePicker.GetDateTimeFrom(),dateRangePicker.GetDateTimeTo(),patNum);
			ShowQSBatchTrans(GetItems(listCareCreditWebResponseQsBatchTrans));
		}

		private void ShowQSBatchTrans(List<CareCreditListItem> listItems) {
			listItems=listItems.OrderBy(x => x.Row.DateTimeEntry).ThenBy(x => x.PatientName).ThenBy(x => x.Row.ProcessingStatus).ToList();
			List<CareCreditWebResponse> listCareCreditWebResponseQsBatchTrans=listItems.Select(x => x.Row).ToList();
			gridQSBatchTrans.BeginUpdate();
			gridQSBatchTrans.Columns.Clear();
			gridQSBatchTrans.Columns.Add(new GridColumn(Lan.g(this,"Date"),90,HorizontalAlignment.Right));
			gridQSBatchTrans.Columns.Add(new GridColumn(Lan.g(this,"Patient"),175));
			gridQSBatchTrans.Columns.Add(new GridColumn(Lan.g(this,"Date Processed"),93,HorizontalAlignment.Right));
			gridQSBatchTrans.Columns.Add(new GridColumn(Lan.g(this,"Status"),197));
			if(PrefC.HasClinicsEnabled) {
				gridQSBatchTrans.Columns.Add(new GridColumn(Lan.g(this,"Clinic"),120));
			}
			gridQSBatchTrans.Columns.Add(new GridColumn(Lan.g(this,"Ref ID"),70));
			gridQSBatchTrans.ListGridRows.Clear();
			for(int i = 0;i<listCareCreditWebResponseQsBatchTrans.Count;++i) {
				GridRow row=new GridRow();
				row.Cells.Add(listCareCreditWebResponseQsBatchTrans[i].DateTimeEntry.ToShortDateString());
				row.Cells.Add(listItems[i].PatientName);
				DateTime dateProcessed=listCareCreditWebResponseQsBatchTrans[i].GetDateTimeForProcessingStatus();
				string dateProcessedStr=dateProcessed.ToShortDateString();
				if(dateProcessed.Year<1880) {
					dateProcessedStr="";
				}
				row.Cells.Add(dateProcessedStr);
				row.Cells.Add(listCareCreditWebResponseQsBatchTrans[i].ProcessingStatus.ToString());
				if(PrefC.HasClinicsEnabled) {
					string clinicAbbr=Clinics.GetAbbr(listCareCreditWebResponseQsBatchTrans[i].ClinicNum);
					row.Cells.Add(string.IsNullOrEmpty(clinicAbbr) ? Lan.g(this,"Unassigned") : clinicAbbr);
				}
				row.Cells.Add(listCareCreditWebResponseQsBatchTrans[i].RefNumber);
				row.Tag=listCareCreditWebResponseQsBatchTrans[i];
				gridQSBatchTrans.ListGridRows.Add(row);
			}
			gridQSBatchTrans.EndUpdate();
		}

		private void FillGridError() {
			if(TryAsk(gridError,"BatchErrors",ShowErrors,isWithAcknowledged:checkIncludeAck.Checked)) {
				return;
			}
			long patNum=_patient?.PatNum??0;
			List<CareCreditWebResponse> listCareCreditWebResponsesErrors=CareCreditWebResponses.GetBatchErrors(comboClinic.ListClinicNumsToShow,
				dateRangePicker.GetDateTimeFrom(),dateRangePicker.GetDateTimeTo(),checkIncludeAck.Checked,patNum);
			List<CareCreditListItem> listItems=GetItems(listCareCreditWebResponsesErrors);
			for(int i=0;i<listItems.Count;i++) {
				listItems[i].Error=CareCredit.GetBatchResponse(listItems[i].Row)?.ResponseDesc??"";
				listItems[i].IsMerchantClosed=listItems[i].Row.LastResponseStr.ToLower().Contains("merchant closed");
			}
			ShowErrors(listItems);
		}

		private void ShowErrors(List<CareCreditListItem> listItems) {
			tabErrors.Text=$"Errors({listItems.Count})";
			listItems=listItems.OrderBy(x => x.PatientName).ToList();
			List<CareCreditWebResponse> listCareCreditWebResponsesErrors=listItems.Select(x => x.Row).ToList();
			gridError.BeginUpdate();
			gridError.Columns.Clear();
			gridError.Columns.Add(new GridColumn(Lan.g(this,"Patient"),120));
			gridError.Columns.Add(new GridColumn(Lan.g(this,"Date"),80));
			if(checkIncludeAck.Checked) {
				gridError.Columns.Add(new GridColumn(Lan.g(this,"Date Ack"),80));
			}
			if(PrefC.HasClinicsEnabled) {
				gridError.Columns.Add(new GridColumn(Lan.g(this,"Clinic"),100));
			}
			gridError.Columns.Add(new GridColumn(Lan.g(this,"Status"),110));
			gridError.Columns.Add(new GridColumn(Lan.g(this,"Description"),170));
			gridError.Columns.Add(new GridColumn(Lan.g(this,"Parameter"),110));
			gridError.Columns.Add(new GridColumn(Lan.g(this,"Merchant Closed"),0,HorizontalAlignment.Center));
			gridError.ListGridRows.Clear();
			for(int i = 0;i<listCareCreditWebResponsesErrors.Count;++i) {
				GridRow row=new GridRow();
				row.Cells.Add(listItems[i].PatientName);
				row.Cells.Add(listCareCreditWebResponsesErrors[i].DateTimeLastError.ToShortDateString());
				if(checkIncludeAck.Checked) {
					row.Cells.Add(listCareCreditWebResponsesErrors[i].DateTimeCompleted.ToShortDateString());
				}
				if(PrefC.HasClinicsEnabled) {
					string clinicAbbr=Clinics.GetAbbr(listCareCreditWebResponsesErrors[i].ClinicNum);
					row.Cells.Add(string.IsNullOrEmpty(clinicAbbr) ? Lan.g(this,"Unassigned") : clinicAbbr);
				}
				string detail="";
				row.Cells.Add(listCareCreditWebResponsesErrors[i].ProcessingStatus.GetDescription());
				row.Cells.Add(listItems[i].Error);
				row.Cells.Add(detail);
				row.Cells.Add(listItems[i].IsMerchantClosed ? "X" : "");
				row.Tag=listCareCreditWebResponsesErrors[i];
				gridError.ListGridRows.Add(row);
			}
			gridError.EndUpdate();
		}

		private void ShowFilters() {
			if(tabControl.SelectedTab==tabErrors) { 
				checkIncludeAck.Visible=true;
			}
			else {
				checkIncludeAck.Visible=false;
			}
			bool isQuickScreenBatchTab=tabControl.SelectedTab==tabQSBatchTrans;
			comboStatuses.Visible=isQuickScreenBatchTab;
			labelStatus.Visible=isQuickScreenBatchTab;
		}

		private void butClose_Click(object sender,EventArgs e) {

		}
	}
}
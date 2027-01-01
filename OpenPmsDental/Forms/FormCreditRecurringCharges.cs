using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using Task=System.Threading.Tasks.Task;
using OpenPmsDental.Bridges;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	///<summary>Account > Recurring Charges. OS-BILLING (docs/specs/od-service-jobs-api.md, section 7): the list is the OpenPMS API's
	///(listDueRecurringCharges), Send asks the API to charge the chosen cards (runRecurringCharges) and shows the run until it ends
	///(getBillingChargeRun); Stop, closing the window or closing the program stops it (cancelWorkflowRun). A card whose earlier charge has an unknown
	///outcome is never charged again until a person settles it (resolveRecurringChargeInDoubt). With the feature not listed the list and the run are
	///refused; the program never charges recurring charges itself.</summary>
	public partial class FormCreditRecurringCharges:FormODBase {
		private int _pagesPrinted;
		private int _heightPrintHeader;
		private bool _isHeadingPrinted;
		///<summary>"Unassigned" (ClinicNum 0) and the clinics of the user (GetClinicsOffered); empty when clinics are not enabled.</summary>
		private List<Clinic> _listClinics=new List<Clinic>();
		///<summary>True if we are programmatically selecting indexes in listClinics.  This allows us to use the SelectedIndexChanged event handler and
		///disable the event when we are setting the selected indexes programmatically.</summary>
		private bool _isSelecting;
		///<summary>The cards due, as the API listed them last (inactive ones too; the window filters).</summary>
		private List<RecurringChargeRow> _listRows=new List<RecurringChargeRow>();
		private bool _hasClinics;
		///<summary>The processor columns shown when more than one card processor is enabled: the column's title, its width, the program link.</summary>
		private List<(string title,int width,long programNum)> _listProcessorColumns=new List<(string title,int width,long programNum)>();
		private BillingRunWatcher _billingRunWatcher;

		///<summary>Only works for XCharge,PayConnect, and PaySimple so far.</summary>
		public FormCreditRecurringCharges() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormRecurringCharges_Load(object sender,EventArgs e) {
			if(Programs.HasMultipleCreditCardProgramsEnabled()) {
				gridMain.HScrollVisible=true;
			}
			checkHideBold.Checked=true;
			checkHideBold.Visible=false;
			Program program=null;
			if(Programs.IsEnabled(ProgramName.PaySimple)) {
				program=Programs.GetCur(ProgramName.PaySimple);
				checkForceDuplicates.Checked=false;
				checkForceDuplicates.Visible=false;//PaySimple always rejects identical transactions made within 5 minutes of eachother.
			}
			if(Programs.IsEnabled(ProgramName.PayConnect)) {
				program=Programs.GetCur(ProgramName.PayConnect);
				checkForceDuplicates.Visible=true;
				checkForceDuplicates.Checked=PIn.Bool(ProgramProperties.GetPropValForClinicOrDefault(program.ProgramNum,
					PayConnect.ProgramProperties.PayConnectForceRecurringCharge,Clinics.ClinicNum));
			}
			if(Programs.IsEnabled(ProgramName.EdgeExpress)) {
				program=Programs.GetCur(ProgramName.EdgeExpress);
				checkForceDuplicates.Visible=true;
				checkForceDuplicates.Checked=PIn.Bool(ProgramProperties.GetPropValForClinicOrDefault(program.ProgramNum,
					ProgramProperties.PropertyDescs.EdgeExpress.ForceRecurringCharge,Clinics.ClinicNum));
			}
			if(Programs.IsEnabled(ProgramName.MeetInTheCloud)) {//25.4 Global Payments V2.
				program=Programs.GetCur(ProgramName.MeetInTheCloud);
				checkForceDuplicates.Visible=true;
				checkForceDuplicates.Checked=OpenPmsDentalBusiness.VendorDirect.GlobalPayments.GlobalPaymentsV2.GetConfig(Clinics.ClinicNum).ForceDuplicates;
			}
			if(Programs.IsEnabled(ProgramName.Xcharge)) {
				//OS-BILLING: the API charges X-Charge cards through X-Web; the desktop X-Charge client (its path) is not used for recurring charges.
				program=Programs.GetCur(ProgramName.Xcharge);
				checkForceDuplicates.Visible=true;
				checkForceDuplicates.Checked=PIn.Bool(ProgramProperties.GetPropValForClinicOrDefault(program.ProgramNum,
					ProgramProperties.PropertyDescs.XCharge.XChargeForceRecurringCharge,Clinics.ClinicNum));
			}
			if(program==null) {
				MsgBox.Show(this,"The PayConnect, PaySimple, Global Payments V1, or Global Payments V2 program link must be enabled in order to use the CC Recurring Charges feature.");
				Close();
				return;
			}
			_hasClinics=PrefC.HasClinicsEnabled;
			if(Programs.HasMultipleCreditCardProgramsEnabled()) {
				AddProcessorColumn(ProgramName.EdgeExpress,"Global Payments V1",121);
				AddProcessorColumn(ProgramName.MeetInTheCloud,"Global Payments V2",121);
				AddProcessorColumn(ProgramName.Xcharge,"X-Charge",_hasClinics ? 70 : 80);
				AddProcessorColumn(ProgramName.PayConnect,"PayConnect",_hasClinics ? 85 : 95);
				AddProcessorColumn(ProgramName.PaySimple,"PaySimple",_hasClinics ? 80 : 90);
			}
			_isSelecting=true;
			_listClinics=new List<Clinic>();
			if(_hasClinics) {
				_listClinics=GetClinicsOffered(Security.CurUser);
				for(int i=0;i<_listClinics.Count;i++) {
					listClinics.Items.Add(_listClinics[i].Description);
					listClinics.SetSelected(i,true);
				}
				//checkAllClin.Checked=true;//checked true by default in designer so we don't trigger the event to select all and fill grid
			}
			else {
				groupClinics.Visible=false;
			}
			_isSelecting=false;
			ODEvent.Fired+=StopRecurringCharges;//This is so we'll be alerted in case of a shutdown.
			ShowCounts(0,0,0);
			labelStatus.Text="";
			checkShowInactive.Checked=PrefC.GetBool(PrefName.RecurringChargesShowInactive);
			if(!LoadFromApi()) {
				Close();
				return;
			}
			FillGrid();
			gridMain.SetAll(true);
			labelSelected.Text=Lan.g(this,"Selected=")+gridMain.SelectedIndices.Length.ToString();
		}

		private void AddProcessorColumn(ProgramName programName,string title,int width) {
			if(!Programs.IsEnabled(programName)) {
				return;
			}
			_listProcessorColumns.Add((title,width,Programs.GetCur(programName).ProgramNum));
		}

		///<summary>The clinics that the window offers to this user. What has no clinic is shown to everybody (docs/decisions/owner-questions.md, 2026-12-27), so "Unassigned" is one of them.</summary>
		public static List<Clinic> GetClinicsOffered(Userod userod) {
			List<Clinic> listClinics=new List<Clinic> { new Clinic { Description=Lan.g(nameof(FormCreditRecurringCharges),"Unassigned") } };
			listClinics.AddRange(Clinics.GetForUserod(userod));
			return listClinics;
		}

		///<summary>The clinics to ask the OpenPMS API about: null for a user who is restricted to clinics, which is all that they may see, those without a clinic included; the API decides
		///what that is, and the window filters.</summary>
		public static List<long> GetClinicNumsToAsk(Userod userod,List<Clinic> listClinicsOffered) {
			return userod.ClinicIsRestricted ? null : listClinicsOffered.Select(x => x.ClinicNum).ToList();
		}

		///<summary>Reads the cards due from the OpenPMS API, for every clinic the user may see (the window filters by the clinics chosen). False, with
		///the reason told, when the API did not answer or does not list recurring charges.</summary>
		private bool LoadFromApi() {
			List<long> listClinicNums=_hasClinics ? GetClinicNumsToAsk(Security.CurUser,_listClinics) : null;
			if(!BillingChargesL.TryRun(BillingChargeTool.RecurringCharges,Lan.g(this,"Reading the recurring charges due from the OpenPMS API..."),
				x => x.ListDueRecurringCharges(listClinicNums,true),out List<WorkflowRecurringChargeDue> listDue))
			{
				return false;
			}
			Dictionary<long,string> dictNames=new Dictionary<long,string>();
			if(RecurringChargeReads.IsOn()) {//the rows have them
				listDue.ForEach(x => dictNames[x.PatNum]=RecurringChargeReads.GetName(x.PatientName)??"");
			}
			else {
				dictNames=Patients.GetLimForPats(listDue.Select(x => x.PatNum).Distinct().ToList()).ToDictionary(x => x.PatNum,x => x.GetNameLF());
			}
			ShowRows(RecurringChargeList.GetRows(listDue,x => dictNames.TryGetValue(x,out string name) ? name : "",
				x => _listClinics.FirstOrDefault(y => y.ClinicNum==x)?.Description??""));
			return true;
		}

		///<summary>Shows the rows (the API's list with the names read here) in the grid, the filters applied.</summary>
		private void ShowRows(List<RecurringChargeRow> listRows) {
			_listRows=listRows;
			FillGrid();
		}

		///<summary>Fills the grid from the rows last read, the clinic, inactive and date filters applied. Does not ask the API.</summary>
		private void FillGrid() {
			List<long> listSelectedClinicNums=listClinics.SelectedIndices.OfType<int>().Where(x => x<_listClinics.Count)
				.Select(x => _listClinics[x].ClinicNum).ToList();
			DateTime dateExcludeBefore=PIn.Date(textDate.Text);//If entry is invalid, all charges will be included because this will be MinDate.
			List<RecurringChargeRow> listShown=_listRows.Where(x => !_hasClinics || Clinics.IsInClinics(x.Due.ClinicNum,listSelectedClinicNums))
				.Where(x => RecurringChargeList.IsShown(x.Due,checkShowInactive.Checked,dateExcludeBefore)).ToList();
			bool hasNotes=listShown.Any(x => x.Note!="");
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","PatNum"),55));
			if(_hasClinics) {
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Name"),160));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Clinic"),60));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Date"),75,HorizontalAlignment.Right));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Family Bal"),66,HorizontalAlignment.Right));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","PayPlan Due"),77,HorizontalAlignment.Right));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Total Due"),64,HorizontalAlignment.Right));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Repeat Amt"),75,HorizontalAlignment.Right));//RptChrgAmt
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Charge Amt"),76,HorizontalAlignment.Right));
			}
			else { //Clinics disabled
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Name"),170));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Date"),80,HorizontalAlignment.Right));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Family Bal"),83,HorizontalAlignment.Right));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","PayPlan Due"),85,HorizontalAlignment.Right));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Total Due"),80,HorizontalAlignment.Right));
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Repeat Amt"),80,HorizontalAlignment.Right));//RptChrgAmt
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Charge Amt"),80,HorizontalAlignment.Right));
			}
			for(int i=0;i<_listProcessorColumns.Count;i++) {
				gridMain.Columns.Add(new GridColumn(_listProcessorColumns[i].title,_listProcessorColumns[i].width,HorizontalAlignment.Center));
			}
			gridMain.Columns.Add(new GridColumn("IsActive",70,HorizontalAlignment.Center));
			if(hasNotes) {
				gridMain.Columns.Add(new GridColumn(Lan.g("TableRecurring","Note"),200));//Fits beside the others at the window's size.
			}
			gridMain.ListGridRows.Clear();
			for(int i=0;i<listShown.Count;i++){
				WorkflowRecurringChargeDue due=listShown[i].Due;
				GridRow row=new GridRow();
				row.Cells.Add(due.PatNum.ToString());
				row.Cells.Add(listShown[i].PatName);
				if(_hasClinics) {
					row.Cells.Add(listShown[i].ClinicText);
				}
				row.Cells.Add(due.ChargeDate.ToDateTime(TimeOnly.MinValue).ToShortDateString());
				row.Cells.Add((due.FamBal??0).ToString("c"));
				row.Cells.Add((due.PayPlanDue??0)==0 ? "" : (due.PayPlanDue??0).ToString("c"));
				int indexTotalDue=row.Cells.Count;
				row.Cells.Add((due.TotalDue??0).ToString("c"));
				row.Cells.Add((due.RepeatAmt??0).ToString("c"));
				row.Cells.Add(due.ChargeAmt.ToString("c"));
				if(!checkHideBold.Checked) {//Open Dental's bold: the amounts that differ (RecurringChargeList.GetBold). Load ticks and hides Hide Bold, as Open Dental.
					RecurringChargeBold recurringChargeBold=RecurringChargeList.GetBold(due);
					if(recurringChargeBold==RecurringChargeBold.RepeatAndCharge) {
						row.Cells[indexTotalDue+1].Bold=YN.Yes;//"Repeat Amt"
						row.Cells[indexTotalDue+2].Bold=YN.Yes;//"Charge Amt"
					}
					else if(recurringChargeBold==RecurringChargeBold.TotalAndCharge) {
						row.Cells[indexTotalDue].Bold=YN.Yes;//"Total Due"
						row.Cells[indexTotalDue+2].Bold=YN.Yes;//"Charge Amt"
					}
				}
				for(int c=0;c<_listProcessorColumns.Count;c++) {
					row.Cells.Add(due.ProgramNum==_listProcessorColumns[c].programNum ? "X" : "");
				}
				row.Cells.Add(listShown[i].IsActive ? "X" : "");
				if(hasNotes) {
					row.Cells.Add(listShown[i].Note);
				}
				if(listShown[i].IsInDoubt) {
					row.ColorBackG=UiTheme.WarningSubtle;//A card in doubt: its own colour, never bold.
				}
				row.Tag=listShown[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			labelTotal.Text=Lan.g(this,"Total=")+gridMain.ListGridRows.Count.ToString();
			if(_billingRunWatcher==null) {//While a run goes on the line shows its progress.
				labelStatus.Text=RecurringChargeList.GetListNotice(listShown);
			}
			labelSelected.Text=Lan.g(this,"Selected=")+gridMain.SelectedIndices.Length.ToString();
		}

		private void ShowCounts(int charged,int failed,int inDoubt) {
			labelCharged.Text=Lan.g(this,"Charged=")+charged;
			labelFailed.Text=Lan.g(this,"Failed=")+failed;
			labelUpdated.Text=Lan.g(this,"In doubt=")+inDoubt;
		}

		private void listClinics_SelectedIndexChanged(object sender,EventArgs e) {
			//if the selected indices have not changed, don't refill the grid
			if(_isSelecting) {
				return;
			}
			RefreshRecurringCharges(isSelectAll:true,isFromApi:false);
			checkAllClin.Checked=(listClinics.SelectedIndices.Count==listClinics.Items.Count);
		}

		private void checkAllClin_Click(object sender,EventArgs e) {
			if(!checkAllClin.Checked) {
				return;
			}
			_isSelecting=true;
			for(int i=0;i<listClinics.Items.Count;i++) {
				listClinics.SetSelected(i,true);
			}
			_isSelecting=false;
			RefreshRecurringCharges(isSelectAll:true,isFromApi:false);
		}

		private void gridMain_CellClick(object sender,ODGridClickEventArgs e) {
			labelSelected.Text=Lan.g(this,"Selected=")+gridMain.SelectedIndices.Length.ToString();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.AccountModule)) {
				return;
			}
			if(e.Row<0) {
				MsgBox.Show(this,"Must select at least one recurring charge.");
				return;
			}
			long patNum=((RecurringChargeRow)gridMain.ListGridRows[e.Row].Tag).Due.PatNum;
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:patNum);
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			if(_billingRunWatcher!=null) {
				return;//The list is read again when the run ends.
			}
			RefreshRecurringCharges(isSelectAll:false,isFromApi:true);
		}

		///<summary>Fills the grid again, from the API's list read again when isFromApi, keeping the cards chosen (or choosing all). False when the API
		///did not answer (the grid keeps the rows it had).</summary>
		private bool RefreshRecurringCharges(bool isSelectAll,bool isFromApi) {
			List<long> listSelectedCreditCardNums=gridMain.SelectedTags<RecurringChargeRow>().Select(x => x.Due.CreditCardNum).ToList();
			bool isRead=true;
			if(isFromApi) {
				isRead=LoadFromApi();
				ShowCounts(0,0,0);
				labelStatus.Text="";
			}
			FillGrid();
			if(isSelectAll) {
				gridMain.SetAll(true);
			}
			else {
				for(int i=0;i<gridMain.ListGridRows.Count;i++) {
					long creditCardNum=((RecurringChargeRow)gridMain.ListGridRows[i].Tag).Due.CreditCardNum;
					if(listSelectedCreditCardNums.Contains(creditCardNum)) {
						gridMain.SetSelected(i,true);
					}
				}
			}
			labelSelected.Text=Lan.g(this,"Selected=")+gridMain.SelectedIndices.Length.ToString();
			return isRead;
		}

		private void textDate_TextChanged(object sender,EventArgs e) {
			RefreshRecurringCharges(isSelectAll:false,isFromApi:false);
		}

		private void butToday_Click(object sender,EventArgs e) {
			textDate.Text=DateTime.Today.ToShortDateString();
		}

		private void checkHideBold_Click(object sender,EventArgs e) {
			RefreshRecurringCharges(isSelectAll:false,isFromApi:false);
		}

		private void checkShowInactive_Click(object sender,EventArgs e) {
			RefreshRecurringCharges(isSelectAll:false,isFromApi:false);
		}

		private void butPrintList_Click(object sender,EventArgs e) {
			_pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.RecurringCharges),PrintoutOrientation.Landscape);
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangle=e.MarginBounds;
				//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			using Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			using Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=rectangle.Top;
			int center=rectangle.X+rectangle.Width/2;
			#region printHeading
			if(!_isHeadingPrinted) {
				text=Lan.g(this,"Recurring Charges");
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				yPos+=20;
				_isHeadingPrinted=true;
				_heightPrintHeader=yPos;
			}
			#endregion
			yPos=gridMain.PrintPage(g,_pagesPrinted,rectangle,_heightPrintHeader);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
			}
			g.Dispose();
		}

		private void butAll_Click(object sender,EventArgs e) {
			gridMain.SetAll(true);
			labelSelected.Text=Lan.g(this,"Selected=")+gridMain.SelectedIndices.Length.ToString();
		}

		private void butNone_Click(object sender,EventArgs e) {
			gridMain.SetAll(false);
			labelSelected.Text=Lan.g(this,"Selected=")+gridMain.SelectedIndices.Length.ToString();
		}

		private void butHistory_Click(object sender,EventArgs e) {
			FormRecurringChargesHistory formRecurringChargesHistory=new FormRecurringChargesHistory();
			formRecurringChargesHistory.Show();
		}

		///<summary>Asks the OpenPMS API to charge the chosen cards (Send), or to stop the run it is charging (Stop). The cards in doubt are asked about
		///first, one by one.</summary>
		private void butSend_Click(object sender,EventArgs e) {
			if(_billingRunWatcher!=null) {
				StopRun();
				return;
			}
			if(!textDate.IsValid()) {//else no charge is left out, and cards are charged that the date was to keep out
				MsgBox.Show(this,"Please enter a valid date in the 'Date Filter', or leave it blank.");
				textDate.Focus();
				return;
			}
			if(!RefreshRecurringCharges(isSelectAll:false,isFromApi:true)) {
				return;
			}
			RecurringChargeSend recurringChargeSend=RecurringChargeList.GetSend(gridMain.SelectedTags<RecurringChargeRow>());
			for(int i=gridMain.SelectedIndices.Length-1;i>=0;i--) {
				int selectedIndex=gridMain.SelectedIndices[i];
				if(recurringChargeSend.ListInactive.Contains((RecurringChargeRow)gridMain.ListGridRows[selectedIndex].Tag)) {
					gridMain.SetSelected(selectedIndex,false);
				}
			}
			if(recurringChargeSend.ListInactive.Count > 0) {
				MessageBox.Show(Lan.g(this,"Number of cards deselected because they are inactive")+": "+recurringChargeSend.ListInactive.Count);
			}
			labelSelected.Text=Lan.g(this,"Selected=")+gridMain.SelectedIndices.Length.ToString();
			if(gridMain.SelectedIndices.Length<1) {
				MsgBox.Show(this,"Must select at least one recurring charge.");
				return;
			}
			//Security.IsAuthorized will default to the minimum DateTime if none is set so we need to specify that the charge is being run today
			if(!Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today)) {
				return;
			}
			List<long> listCreditCardNums=recurringChargeSend.ListToCharge.Select(x => x.Due.CreditCardNum).ToList();
			bool isSettled=false;
			_isInDoubtGone=false;
			for(int i=0;i<recurringChargeSend.ListInDoubt.Count;i++) {
				bool? isCharged=AskInDoubt(recurringChargeSend.ListInDoubt[i]);
				if(isCharged==null) {
					continue;//Left as it is: not charged.
				}
				isSettled=true;
				if(isCharged==false) {
					listCreditCardNums.Add(recurringChargeSend.ListInDoubt[i].Due.CreditCardNum);//Not charged: charged now with the others.
				}
			}
			string notUsable=RecurringChargeList.GetNotUsableText(recurringChargeSend.ListNotUsable.Count);
			if(notUsable!="") {
				MessageBox.Show(this,notUsable,Text);
			}
			if(listCreditCardNums.Count==0) {
				if(isSettled || _isInDoubtGone) {
					RefreshRecurringCharges(isSelectAll:false,isFromApi:true);
				}
				MsgBox.Show(this,"No card is left to charge.");
				return;
			}
			bool? forceDuplicates=checkForceDuplicates.Visible ? checkForceDuplicates.Checked : (bool?)null;
			string idempotencyKey=BillingChargesClient.MakeIdempotencyKey(BillingChargesClient.FeatureRecurringCharges,
				string.Join(",",listCreditCardNums.OrderBy(x => x)),DateTimeOffset.UtcNow);
			BillingChargesClient billingChargesClient=null;
			if(!BillingChargesL.TryRun(BillingChargeTool.RecurringCharges,Lan.g(this,"Asking the OpenPMS API to charge the cards..."),x => {
					billingChargesClient=x;
					return x.RunRecurringCharges(listCreditCardNums,forceDuplicates,idempotencyKey);
				},out WorkflowBillingChargeRun workflowBillingChargeRun))
			{
				if(isSettled || _isInDoubtGone) {//otherwise the end of the run reads the list
					RefreshRecurringCharges(isSelectAll:false,isFromApi:true);
				}
				return;
			}
			SetRunning(true);
			ShowRun(workflowBillingChargeRun);
			if(BillingChargeRuns.IsEnded(workflowBillingChargeRun)) {
				Ended(workflowBillingChargeRun);
				return;
			}
			_billingRunWatcher=new BillingRunWatcher(billingChargesClient,workflowBillingChargeRun.RunNum,ShowRun,Ended,x => labelStatus.Text=x);
			_billingRunWatcher.Start();
		}

		///<summary>A charge in doubt of the list that was sent isn't in the user's clinics any more, so the list is old.</summary>
		private bool _isInDoubtGone;

		///<summary>Asks about one card in doubt and settles it in the API: true it was charged (with the processor's transaction number), false it was
		///not (charged now with the others), null left as it is (cancelled, or the API refused).</summary>
		private bool? AskInDoubt(RecurringChargeRow recurringChargeRow) {
			//The default button: Cancel unless the user picks Yes or No.
			DialogResult dialogResult=MessageBox.Show(this,RecurringChargeList.GetInDoubtPrompt(recurringChargeRow),
				Lan.g(this,"Recurring charge in doubt"),MessageBoxButtons.YesNoCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button3);
			if(dialogResult==DialogResult.Cancel) {
				return null;
			}
			bool isCharged=dialogResult==DialogResult.Yes;
			string transactionId=null;
			if(isCharged) {
				InputBox inputBox=new InputBox(Lan.g(this,"The processor's transaction number of the charge"));
				inputBox.ShowDialog();
				if(inputBox.IsDialogCancel || inputBox.StringResult.Trim()=="") {
					return null;
				}
				transactionId=inputBox.StringResult.Trim();
				if(transactionId.Length>100) {
					MsgBox.Show(this,"The transaction number is longer than 100 characters.");
					return null;
				}
			}
			long recurringChargeNum=recurringChargeRow.Due.InDoubtRecurringChargeNum??0;
			string idempotencyKey=BillingChargesClient.MakeIdempotencyKey("resolve",
				recurringChargeNum.ToString(System.Globalization.CultureInfo.InvariantCulture),DateTimeOffset.UtcNow);
			if(!BillingChargesL.TryRun(BillingChargeTool.RecurringCharges,Lan.g(this,"Settling the charge in the OpenPMS API..."),
				x => x.ResolveRecurringChargeInDoubt(recurringChargeNum,isCharged,transactionId,idempotencyKey),out WorkflowRecurringChargeAttempt _,
				x => _isInDoubtGone|=BillingChargesClient.IsNotInYourClinics(x)))
			{
				return null;
			}
			return isCharged;
		}

		private void SetRunning(bool isRunning) {
			butSend.Text=isRunning ? Lan.g(this,"&Stop") : Lan.g(this,"&Send");
			butRefresh.Enabled=!isRunning;
			gridMain.Enabled=!isRunning;
			butAll.Enabled=!isRunning;
			butNone.Enabled=!isRunning;
		}

		private void ShowRun(WorkflowBillingChargeRun workflowBillingChargeRun) {
			(int charged,int failed,int inDoubt)=BillingChargeRuns.GetRecurringCounts(workflowBillingChargeRun);
			ShowCounts(charged,failed,inDoubt);
			labelStatus.Text=BillingChargeRuns.GetProgressText(workflowBillingChargeRun,"cards");
		}

		///<summary>The run ended: the list read again (the cards charged leave it) and what the run did.</summary>
		private void Ended(WorkflowBillingChargeRun workflowBillingChargeRun) {
			_billingRunWatcher?.Dispose();
			_billingRunWatcher=null;
			SetRunning(false);
			List<long> listSelectedCreditCardNums=gridMain.SelectedTags<RecurringChargeRow>().Select(x => x.Due.CreditCardNum).ToList();
			if(LoadFromApi()) {
				FillGrid();
				for(int i=0;i<gridMain.ListGridRows.Count;i++) {
					if(listSelectedCreditCardNums.Contains(((RecurringChargeRow)gridMain.ListGridRows[i].Tag).Due.CreditCardNum)) {
						gridMain.SetSelected(i,true);
					}
				}
				labelSelected.Text=Lan.g(this,"Selected=")+gridMain.SelectedIndices.Length.ToString();
			}
			MsgBox.Show(BillingChargeRuns.GetRecurringChargesDoneText(workflowBillingChargeRun));
		}

		///<summary>Stop: asks the API to stop the run between cards; the card being charged finishes. The next read shows it stopped.</summary>
		private async void StopRun() {
			try {
				if(_billingRunWatcher==null) {
					return;
				}
				butSend.Enabled=false;
				labelStatus.Text=Lan.g(this,"Asking the OpenPMS API to stop...");
				await _billingRunWatcher.CancelAsync();
			}
			catch(ApiException ex) {
				ApiLog.Write("OS-BILLING: recurring charges stop: "+ex.ToLogLine());
				labelStatus.Text=Lan.g(this,"The run could not be stopped:")+" "+ex.Message;
			}
			finally {
				if(!IsDisposed) {
					butSend.Enabled=true;
				}
			}
		}

		///<summary>The window or the program closing while a run goes on: the API is asked to stop it, as the window stopped charging before. Not
		///waited for; a failure is logged.</summary>
		private void CancelRunOnClose() {
			BillingRunWatcher billingRunWatcher=_billingRunWatcher;
			_billingRunWatcher=null;
			if(billingRunWatcher==null) {
				return;
			}
			long runNum=billingRunWatcher.RunNum;
			Task task=billingRunWatcher.CancelAsync().ContinueWith(x => {
				if(x.Exception!=null) {
					ApiLog.Write("OS-BILLING: run "+runNum+" not stopped on close: "+(x.Exception.InnerException is ApiException apiException
						? apiException.ToLogLine() : x.Exception.InnerException?.GetType().Name));
				}
			},TaskScheduler.Default);
			billingRunWatcher.Dispose();
		}

		private void StopRecurringCharges(ODEventArgs args) {
			if(args.EventType==ODEventType.Shutdown) {
				this.InvokeIfRequired(() => CancelRunOnClose());
			}
		}

		private void FormCreditRecurringCharges_FormClosing(object sender,FormClosingEventArgs e) {
			CancelRunOnClose();
			ODEvent.Fired-=StopRecurringCharges;
		}

	}
}

using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using PdfSharp.Pdf.IO;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormBilling : FormODBase {
		private bool _isHeadingPrinted;
		private int _heightHeadingPrint;
		private int _pagesPrinted;
		private bool _isInitial=true;
		public List<long> ClinicNumsSelectedInitial=new List<long>();
		/// <summary>Determined based upon choice made in comboClinic from formBillingOptions</summary>
		public bool IsAllSelected=false;
		///<summary>This can be used to interact with FormProgressExtended.</summary>
		private ODProgressExtended _progExtended;
		public bool IsHistoryStartMinDate;
		///<summary>Used to hold this preference's state when it is different from the default.</summary>
		public bool ShowBillTransSinceZero=false;
		///<summary>ODOPTS (Statement Send Setup): the statements Billing Options just created, and those of them whose mode is E-mail. Set by the
		///caller; this window sends them as it opens when StatementAutoSendEmail or StatementAutoSendSMS says so (AutoSendCreatedStatements).</summary>
		public List<long> ListStatementNumsCreated=new List<long>();
		public List<long> ListStatementNumsEmailCreated=new List<long>();
		///<summary>There is a pref for this, but if user changed their selection for this batch, we want to use that. This then gets passed into FormStatmentOptions.</summary>
		
		///<summary></summary>
		public FormBilling(){
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormBilling_Load(object sender,System.EventArgs e) {
			//NOTE: this form can be very slow and reloads all data every time it gains focus.All data is requeried from the DB.
			//Suggestions on how to improve speed are:
			//1) use form-level signal processing to set a bool on this form to determine if it needs to refresh the grid when it regains focus.
			//2) add index to statement (IsSent, Patnum, DateSent)
			//3) split the get billing table query into two smaller querries, one that gets everything except the LastStatement column, and one to select
			//  the LastStatement, PatNum and then stitch them together in C#. 
			//  In testing this improved execution time from 1.3 seconds to return ~2500 rows down to 0.08 for the main query and 0.05 for the LastStatement date
			//  Stitching the data sets together was not tested but should be faster than MySQL.
			labelPrinted.Text=Lan.g(this,"Printed=")+"0";
			labelEmailed.Text=Lan.g(this,"E-mailed=")+"0";
			labelSentElect.Text=Lan.g(this,"SentElect=")+"0";
			comboOrder.Items.Add(Lan.g(this,"BillingType"));
			comboOrder.Items.Add(Lan.g(this,"PatientName"));
			comboOrder.SelectedIndex=0;
			if(IsAllSelected) {
				comboClinic.IsAllSelected=true;
			}
			else {
				comboClinic.ListClinicNumsSelected=ClinicNumsSelectedInitial;
			}
			FillComboEmail();
			if(StatementRunL.IsApiWay()) {
				//SP-STMT: the OpenPMS API e-mails statements from each clinic's (or the practice's) address, as the box's first entry did.
				comboEmailFrom.Enabled=false;
			}
			else {
				butPrintBatches.Visible=false;
			}
			FillGrid();
			if(ListStatementNumsCreated.Count>0 || ListStatementNumsEmailCreated.Count>0) {
				BeginInvoke((Action)AutoSendCreatedStatements);//once the window shows
			}
		}

		///<summary>ODOPTS: Statement Send Setup (Open Dental's StatementAutoSendEmail and StatementAutoSendSMS). The new e-mail statements are sent
		///through the Send path of this window (Always, or Ask and the user says yes). Texts need a texting provider (StatementAutoSend.TextSender);
		///without one nothing is texted and the user is told why.</summary>
		private void AutoSendCreatedStatements() {
			//Always is used as Ask until Statement Send Setup is saved in this program: Open Dental's window most likely meant Message-to-Pay links.
			bool isAlwaysNotSavedHere=StatementAutoSend.IsEmailAlwaysNotSavedHere();
			List<long> listStatementNumsEmail=StatementAutoSend.GetEmailStatementNumsToSend(StatementAutoSend.GetEmailModeToUse(),
				ListStatementNumsEmailCreated,count => MsgBox.Show(this,MsgBoxButtons.YesNo,StatementAutoSend.GetEmailQuestion(count,isAlwaysNotSavedHere)));
			ListStatementNumsEmailCreated=new List<long>();
			if(listStatementNumsEmail.Count>0) {
				//Select them in the grid too, so the window shows what is being sent.
				if(IsReadThroughApi && _apiList?.Shown==null) {
					_listStatementNumsToSelect=listStatementNumsEmail;//the list is on its way
				}
				else {
					SelectStatements(listStatementNumsEmail);
				}
				SendStatements(listStatementNumsEmail);
			}
			StatementTextResult statementTextResult=StatementAutoSend.SendTexts(StatementAutoSend.GetSmsMode(),ListStatementNumsCreated,
				count => MsgBox.Show(this,MsgBoxButtons.YesNo,Lan.g(this,"Text the new statements now?")+" ("+count+")"),StatementAutoSend.TextSender);
			ListStatementNumsCreated=new List<long>();
			if(statementTextResult.Message!="") {
				MsgBox.Show(this,statementTextResult.Message);
			}
		}

		private void SelectStatements(List<long> listStatementNums) {
			gridBill.SetAll(false);
			for(int i=0;i<gridBill.ListGridRows.Count;i++) {
				if(listStatementNums.Contains(GetStatementNum(i))) {
					gridBill.SetSelected(i,true);
				}
			}
		}

		public override void ProcessSignalODs(List<Signalod> listSignalods) {
			if(IsReadThroughApi) {
				return;//its events say in the title that something changed
			}
			if(listSignalods.Any(x=>x.IType==InvalidType.BillingList)){
				FillGrid();//Signals refresh about every 6 seconds so the data validation for the dates shouldn't be an issue here
			}
		}

		///<summary>Use UI selections to get statement datatable. Used to originate billing run, also called again on resume after billing pause.</summary>
		private DataTable GetBillingDataTable() {
			(DateTime dateFrom,DateTime dateTo,List<long> listClinicNums)=GetFilters();
			return Statements.GetBilling(radioSent.Checked,comboOrder.SelectedIndex,dateFrom,dateTo,listClinicNums);
		}

		private (DateTime dateFrom,DateTime dateTo,List<long> listClinicNums) GetFilters() {
			DateTime dateFrom=PIn.Date(textDateStart.Text);
			//If textDateEnd is empty then will assume dateTo is far in future(2200,1,1) in order to get all statements.
			DateTime dateTo=new DateTime(2200,1,1);
			if(textDateEnd.Text!="" && textDateEnd.IsValid()) {
				dateTo=PIn.Date(textDateEnd.Text);
			}
			//An empty list indicates to Statements.GetBilling to run for all clinics.
			List<long> clinicNums=new List<long>();
			if(PrefC.HasClinicsEnabled && comboClinic.ListClinicNumsToShow.Count>0) {
				clinicNums.AddRange(comboClinic.ListClinicNumsToShow);
			}
			return (dateFrom,dateTo,clinicNums);
		}

		///<summary>We will always try to preserve the selected bills as well as the scroll postition.</summary>
		private void FillGrid() {
			if(IsReadThroughApi) {
				Reads_Ask();
				return;
			}
			int scrollPos=gridBill.ScrollValue;
			List<long> selectedKeys=gridBill.SelectedIndices.OfType<int>().Select(x => PIn.Long(((DataRow)gridBill.ListGridRows[x].Tag)["StatementNum"].ToString())).ToList();
			ShowBills(GetBillingDataTable());
			if(_isInitial){
				gridBill.SetAll(true);
				_isInitial=false;
			}
			else {
				for(int i=0;i<gridBill.ListGridRows.Count;i++) {
					gridBill.SetSelected(i,selectedKeys.Contains(GetStatementNum(i)));
				}
			}
			gridBill.ScrollValue=scrollPos;
			ShowCounts();
		}

		private void ShowCounts() {
			labelTotal.Text=Lan.g(this,"Total=")+gridBill.ListGridRows.Count.ToString();
			labelSelected.Text=Lan.g(this,"Selected=")+gridBill.SelectedIndices.Length.ToString();
		}

		///<summary>The rows, from the database or from the OpenPMS API.</summary>
		private void ShowBills(DataTable table) {
			gridBill.BeginUpdate();
			gridBill.Columns.Clear();
			GridColumn column=null;
			if(PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {
				column=new GridColumn(Lan.g("TableBilling","Name"),150);
			}
			else {
				column=new GridColumn(Lan.g("TableBilling","Name"),176);
			}
			gridBill.Columns.Add(column);
			column=new GridColumn(Lan.g("TableBilling","BillType"),110);
			gridBill.Columns.Add(column);
			column=new GridColumn(Lan.g("TableBilling","Mode"),80);
			gridBill.Columns.Add(column);
			column=new GridColumn(Lan.g("TableBilling","LastStatement"),100);
			gridBill.Columns.Add(column);
			column=new GridColumn(Lan.g("TableBilling","BalTot"),70,HorizontalAlignment.Right);
			gridBill.Columns.Add(column);
			column=new GridColumn(Lan.g("TableBilling","-InsEst"),70,HorizontalAlignment.Right);
			gridBill.Columns.Add(column);
			column=new GridColumn(Lan.g("TableBilling","=AmtDue"),70,HorizontalAlignment.Right);
			gridBill.Columns.Add(column);
			column=new GridColumn(Lan.g("TableBilling","PayPlanDue"),74,HorizontalAlignment.Right);
			gridBill.Columns.Add(column);
			if(PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {
				column=new GridColumn(Lan.g("TableBilling","SF"),30);
				gridBill.Columns.Add(column);
			}
			gridBill.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<table.Rows.Count;++i) { 
				row=new GridRow();
				row.Cells.Add(table.Rows[i]["name"].ToString());
				row.Cells.Add(table.Rows[i]["billingType"].ToString());
				row.Cells.Add(table.Rows[i]["mode"].ToString());
				row.Cells.Add(table.Rows[i]["lastStatement"].ToString());
				row.Cells.Add(table.Rows[i]["balTotal"].ToString());
				row.Cells.Add(table.Rows[i]["insEst"].ToString());
				if(PrefC.GetBool(PrefName.BalancesDontSubtractIns)) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(table.Rows[i]["amountDue"].ToString());
				}
				row.Cells.Add(table.Rows[i]["payPlanDue"].ToString());
				if(PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)){
					if(table.Rows[i]["SuperFamily"].ToString()!="0") {
						row.Cells.Add("X");
					}
					else {
						row.Cells.Add("");
					}
				}
				row.Tag=table.Rows[i];
				gridBill.ListGridRows.Add(row);
			}
			gridBill.EndUpdate();
			ShowCounts();
		}

		private void FillComboEmail() {
			long curUserNum=Security.CurUser.UserNum;
			List<EmailAddress> listEmailAddresses=EmailAddresses.GetEmailAddressesForComboBoxes(curUserNum);
			comboEmailFrom.Items.Clear();
			comboEmailFrom.Items.AddList(listEmailAddresses,x=>EmailAddresses.GetDisplayStringForComboBox(x,curUserNum));
			comboEmailFrom.SelectedIndex=0;
		}

		private void butAll_Click(object sender, System.EventArgs e) {
			gridBill.SetAll(true);
			labelSelected.Text=Lan.g(this,"Selected=")+gridBill.SelectedIndices.Length.ToString();
		}

		private void butNone_Click(object sender, System.EventArgs e) {	
			gridBill.SetAll(false);
			labelSelected.Text=Lan.g(this,"Selected=")+gridBill.SelectedIndices.Length.ToString();
		}

		private void radioUnsent_Click(object sender,EventArgs e) {
			FillGrid();
		}

		private void radioSent_Click(object sender,EventArgs e) {
			textDateStart.Text=DateTime.Today.ToShortDateString();
			textDateEnd.Text=DateTime.Today.ToShortDateString();
			FillGrid();
		}

		private void comboOrder_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void comboClinic_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			if(!textDateStart.IsValid() || !textDateEnd.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			_apiList?.Forget();
			FillGrid();
		}

		private void gridBill_CellClick(object sender,ODGridClickEventArgs e) {
			labelSelected.Text=Lan.g(this,"Selected=")+gridBill.SelectedIndices.Length.ToString();
		}

		private void gridBill_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using IDisposable saves=Reads_BeginSaves();
			if(IsReadThroughApi) {
				ShowStatementOptions(GetStatementNum(e.Row));
				return;
			}
			Statement statement=Statements.GetStatement(PIn.Long(((DataRow)gridBill.ListGridRows[e.Row].Tag)["StatementNum"].ToString()));
			ShowStatementOptions(statement);
		}

		private void gridBill_MouseDown(object sender,MouseEventArgs e) {
			if(e.Button==MouseButtons.Right){
				gridBill.SetAll(false);
			}
		}

		private void menuItemGoTo_Click(object sender,EventArgs e) {
			if(gridBill.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select one bill first.");
				return;
			}
			long patNum=PIn.Long(((DataRow)gridBill.ListGridRows[gridBill.GetSelectedIndex()].Tag)["PatNum"].ToString());
			Patient patient=PatientL.GetForGoTo(patNum);
			if(patient==null) {
				return;
			}
			GlobalFormOpenDental.PatientSelected(patient,false);
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:0);
			SendToBack();
		}

		private void butEdit_Click(object sender,EventArgs e) {
			if(gridBill.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select one or more bills first.");
				return;
			}
			using IDisposable saves=Reads_BeginSaves();
			using FormStatementOptions FormStatementOptions=new FormStatementOptions(true);
			List<long> listStatementNums=new List<long>();
			foreach(int index in gridBill.SelectedIndices) {
				listStatementNums.Add(PIn.Long(((DataRow)gridBill.ListGridRows[index].Tag)["StatementNum"].ToString()));
			}
			if(IsReadThroughApi && listStatementNums.Count==1) {
				ShowStatementOptions(listStatementNums[0]);
				return;
			}
			List<Statement> listStatementsSelected=GetStatementsChosen(listStatementNums);
			if(listStatementsSelected==null) {
				return;
			}
			if(listStatementsSelected.Count==1) {
				ShowStatementOptions(listStatementsSelected[0]);
				return;
			}
			//At least 2 statements selected
			int countSkipped=listStatementsSelected.RemoveAll(x => x.LimitedCustomFamily!=EnumLimitedCustomFamily.None);
			string stringWarning=Lan.g(this,"Limited (Custom) Statements must be edited individually.");
			if(listStatementsSelected.IsNullOrEmpty()) {
				MsgBox.Show(stringWarning);
				return;
			}
			if(countSkipped > 0) {
				stringWarning+=$"\r\n{countSkipped} "+Lan.g(this,"item(s) skipped.");
				MsgBox.Show(stringWarning);
			}
			if(listStatementsSelected.Count==1) {
				if(IsReadThroughApi) {
					ShowStatementOptions(listStatementsSelected[0].StatementNum);
				}
				else {
					ShowStatementOptions(listStatementsSelected[0]);
				}
				return;
			}
			FormStatementOptions.ListStatements=listStatementsSelected;
			FormStatementOptions.ShowDialog();
			if(FormStatementOptions.DialogResult==DialogResult.OK){
				FillGrid();
			}
		}

		private void butPrintList_Click(object sender,EventArgs e) {
			if(_apiList?.SayIfLoading()==true) {
				return;
			}
			_pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.BillingList));
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle bounds=e.MarginBounds;
			//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			Font headingFont=new Font("Arial",13,FontStyle.Bold);
			Font subHeadingFont=new Font("Arial",10,FontStyle.Bold);
			int yPos=bounds.Top;
			int center=bounds.X+bounds.Width/2;
			#region printHeading
			if(!_isHeadingPrinted) {
				text=Lan.g(this,"Billing List");
				g.DrawString(text,headingFont,Brushes.Black,center-g.MeasureString(text,headingFont).Width/2,yPos);
				//yPos+=(int)g.MeasureString(text,headingFont).Height;
				//text=textDateFrom.Text+" "+Lan.g(this,"to")+" "+textDateTo.Text;
				//g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
				yPos+=25;
				_isHeadingPrinted=true;
				_heightHeadingPrint=yPos;
			}
			#endregion
			yPos=gridBill.PrintPage(g,_pagesPrinted,bounds,_heightHeadingPrint);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
			}
			g.Dispose();
		}

		private void butSend_Click(object sender,System.EventArgs e) {
			if(gridBill.SelectedIndices.Length==0){
				MsgBox.Show(this,"Please select items first.");
				return;
			}
			labelPrinted.Text=Lan.g(this,"Printed=")+"0";
			labelEmailed.Text=Lan.g(this,"E-mailed=")+"0";
			labelSentElect.Text=Lan.g(this,"SentElect=")+"0";
			if(StatementRunL.IsApiWay()) {
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Please be prepared to wait while all the bills get processed.\r\nOnce complete, the statements to mail are shown in a print preview, where you print them.  Continue?")){
					return;
				}
			}
			else if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Please be prepared to wait up to ten minutes while all the bills get processed.\r\nOnce complete, the pdf print preview will be launched in Adobe Reader.  You will print from that program.  Continue?")){
				return;
			}
			SendStatements(gridBill.SelectedTags<DataRow>().Select(x => PIn.Long(x["StatementNum"].ToString())).ToList());
		}

		///<summary>Sends the statements: the Send button's path, also used for the statements Statement Send Setup sends when billing creates them
		///(ODOPTS).</summary>
		private void SendStatements(List<long> listStatementNums) {
			if(!StatementRunL.CanWrite(this,out bool isRouted)) {
				return;
			}
			if(isRouted) {
				SendThroughApi(listStatementNums);
				return;
			}
			labelPrinted.Text=Lan.g(this,"Printed=")+"0";
			labelEmailed.Text=Lan.g(this,"E-mailed=")+"0";
			labelSentElect.Text=Lan.g(this,"SentElect=")+"0";
			_progExtended=new ODProgressExtended(this,tag: new ProgressBarHelper(Lan.g(this,"Billing Progress"),progressBarEventType: ProgBarEventType.Header));
			_progExtended?.Fire(new ODEventArgs(ODEventType.Billing,new ProgressBarHelper("",progressBarEventType: ProgBarEventType.BringToFront)));
			Cursor=Cursors.WaitCursor;
			//FormProgressExtended will insert new bars on top. Statment is on bottom, batch middle, and overall on top. 
			_progExtended?.Fire(new ODEventArgs(ODEventType.Billing,new ProgressBarHelper(Lan.g(this,"Statement")+"\r\n0 / 0","0%",0,100,ProgBarStyle.Blocks,"3",isTopHidden: true)));
			_progExtended?.Fire(new ODEventArgs(ODEventType.Billing,new ProgressBarHelper(Lan.g(this,"Batch")+"\r\n0 / 0","0%",0,1,ProgBarStyle.Blocks,"2",isTopHidden: true)));
			_progExtended?.Fire(new ODEventArgs(ODEventType.Billing,new ProgressBarHelper(Lan.g(this,"Overall"),"1%",0,listStatementNums.Count,ProgBarStyle.Blocks,"1",isTopHidden: true)));
			_progExtended?.Fire(new ODEventArgs(ODEventType.Billing,new ProgressBarHelper(Lan.g(this,"Progress Log"),progressBarEventType: ProgBarEventType.ProgressLog)));
			_progExtended?.Fire(new ODEventArgs(ODEventType.Billing,new ProgressBarHelper(Lan.g(this,"Preparing First Batch")+"...",progressBarEventType: ProgBarEventType.TextMsg)));
			SendStatementsIO sendStatementsIO=new SendStatementsIO();
			sendStatementsIO.Source="FormBilling";
			sendStatementsIO.ListStatementNumsToSend=listStatementNums;
			sendStatementsIO.FuncGetIsHistoryStartMinDate=() => { return IsHistoryStartMinDate; };
			sendStatementsIO.FuncAskQuestion=(question) => {
				//use a MessageBox for now until MsgBox hiding behind things is fixed
				return MessageBox.Show(question,"",MessageBoxButtons.YesNo)==DialogResult.Yes;
			};
			sendStatementsIO.ActionPrompt=(prompt,useCopyPasteDialog) => {
				if(useCopyPasteDialog) {
					MsgBoxCopyPaste msgBoxPatErrors=new MsgBoxCopyPaste(prompt);
					msgBoxPatErrors.Show(this);
				}
				else {
					MessageBox.Show(prompt);
				}				
			};
			sendStatementsIO.FuncChooseSaveFile=(initialSaveDirectory) => {
				SaveFileDialog saveFileDialog=new SaveFileDialog();
				saveFileDialog.FileName="Statements.xml";
				saveFileDialog.CheckPathExists=true;
				if(!string.IsNullOrEmpty(initialSaveDirectory)) {
					saveFileDialog.InitialDirectory=initialSaveDirectory;
				}
				ChooseSaveFile chooseSaveFile=new ChooseSaveFile();
				if(saveFileDialog.ShowDialog()==DialogResult.OK) {
					chooseSaveFile.FileName=saveFileDialog.FileName;
					chooseSaveFile.IsSelectionOk=true;
				}
				return chooseSaveFile;
			};
			sendStatementsIO.ActionProgressEvent=(odEventArgs) => {
				_progExtended?.Fire(odEventArgs);
				labelPrinted.Text=Lan.g(this,"Printed=")+sendStatementsIO.CountStatementsPrinted.ToString();
				labelEmailed.Text=Lan.g(this,"E-mailed=")+sendStatementsIO.CountStatementsEmailed.ToString();
				labelSentElect.Text=Lan.g(this,"SentElect=")+sendStatementsIO.CountStatementsSentElectronic.ToString();
				Application.DoEvents();
			};
			sendStatementsIO.FuncGetBillingDataTable=() => { return GetBillingDataTable(); };
			sendStatementsIO.FunctGetIsPaused=() => { return _progExtended?.IsPaused??false; };
			sendStatementsIO.FuncGetIsCancelled=() => { return _progExtended?.IsCanceled??true; };
			sendStatementsIO.ActionSleepDuringPause=() => { System.Threading.Thread.Sleep(100); };			
			sendStatementsIO.FuncGetSenderEmailAddress=(clinicNum) => {
				EmailAddress emailAddress;
				if(comboEmailFrom.SelectedIndex==0) { //clinic/practice default
					emailAddress=EmailAddresses.GetByClinic(clinicNum);
				}
				else {
					emailAddress=comboEmailFrom.GetSelected<EmailAddress>();
				}
				//Use clinic's Email Sender Address Override, if present.
				emailAddress=EmailAddresses.OverrideSenderAddressClinical(emailAddress,clinicNum); 
				return emailAddress;
			};
			sendStatementsIO.ActionSendEmail=(clinicNumPat,emailMessage,emailAddress) => {
				//If IsCloudStorage==true, then we will end up downloading the file again in EmailMessages.SendEmailUnsecure.
				EmailMessages.SendEmail(emailMessage,emailAddress,EmailPurpose.Statement);//OS-EMAIL: a statement always goes (never opted out of).
			};
			sendStatementsIO.FuncGetPatientPdfPath=(tempPdfFile,filePath) => {
				if(!CloudStorage.IsCloudStorage) {
					//savedPdfPath is just the filename when using DataStorageType.InDatabase
					return filePath;
				}
				//Using cloud.
				if(tempPdfFile!="") {
					//To save time by not having to download it.
					return tempPdfFile;
				}
				//We have not yet downloaded the pdf.
				string savedPdfPath=PrefC.GetRandomTempFile("pdf");
				FileAtoZ.Copy(filePath,savedPdfPath,FileAtoZSourceDestination.AtoZToLocal,uploadMessage: "Downloading statement...");
				return savedPdfPath;
			};
			sendStatementsIO.FuncGetPdfDocument=(rawBase64,savedPdfPath) => {
				if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
					byte[] rawData=ImagesInDatabase.FromRawBase64Document(rawBase64);
					using(Stream stream=new MemoryStream(rawData)) {
						return PdfReader.Open(stream,PdfDocumentOpenMode.Import);
					}
				}
				else {
					return PdfReader.Open(savedPdfPath,PdfDocumentOpenMode.Import);
				}
			};
			sendStatementsIO.FuncGetEmailAttachment=(savedPdfPath,documentStatement,patient) => {
				string attachPath=EmailAttaches.GetAttachPath();
				string fileName=DateTime.Now.ToString("yyyyMMdd")+"_"+DateTime.Now.TimeOfDay.Ticks.ToString()+ODRandom.Next(1000).ToString()+".pdf";
				string filePathAndName=FileAtoZ.CombinePaths(attachPath,fileName);
				if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
					ImageStore.Export(filePathAndName,documentStatement,patient);
				}
				else {
					FileAtoZ.Copy(savedPdfPath,filePathAndName,FileAtoZSourceDestination.LocalToAtoZ,uploadMessage: "Uploading statement...");
				}
				EmailAttach emailAttach=new EmailAttach();
				emailAttach.DisplayedFileName=Statements.GetEmailPdfDisplayName(patient);//25.3: "Statement_LastName.pdf"
				emailAttach.ActualFileName=fileName;
				return emailAttach;
			};
			sendStatementsIO.ActionDeleteTempPdfFile=(tempPdfFile) => {
				File.Delete(tempPdfFile);
			};
			sendStatementsIO.FuncSendEhgStatement=(xmlData,clincNum) => {
				OpenPmsDentalBusiness.Bridges.EHG_statements.Send(xmlData,sendStatementsIO.CurStatementBatch.ClinicNum,out string alertMsg);
				return alertMsg;
			};
			sendStatementsIO.FuncComputeAging=(dateTimeToday) => {
				//Run ComputeAging in a cancellable window. Must complete without cancel in order to return true and allow billing to continue.
				ProgressWin progressOD=new ProgressWin();
				progressOD.ActionMain=() => {
					Ledgers.ComputeAging(0,dateTimeToday);
				};
				progressOD.StartingMessage=Lan.g(this,"Calculating enterprise aging for all patients as of")+" "+dateTimeToday.ToShortDateString()+"...";
				try {
					progressOD.ShowDialog();
				}
				catch(Exception ex) {
					Ledgers.AgingExceptionHandler(ex,this);
				}
				//Exception from ActionMain will cause !IsCancelled and !IsSuccess.
				if(progressOD.IsCancelled) {
					return false;
				}
				return progressOD.IsSuccess;
			};
			StatementInserterBarcodeBatch statementInserterBarcodeBatch=StatementInserterBarcodeBatch.Attach(sendStatementsIO);//25.3 inserter barcode
			BillingL.SendStatements(sendStatementsIO);
			statementInserterBarcodeBatch.Stamp(sendStatementsIO);//Printed statements only; does nothing when the barcode is off.
			_progExtended?.Fire(new ODEventArgs(ODEventType.Billing,new ProgressBarHelper(Lan.g(this,"Overall"),"100%",100,100,ProgBarStyle.Blocks,"1")));
			_progExtended?.Close();
			#region Printing Statements
			//Check to see if any statements were added to the master document. This is the sum of all InPerson and Mail statements.
			if(sendStatementsIO.PdfMasterDocument!=null) {
				string tempFileOutputDocument = PrefC.GetRandomTempFile(".pdf");
				sendStatementsIO.PdfMasterDocument.Save(tempFileOutputDocument);
				try {
					ODFileUtils.ShellOpen(tempFileOutputDocument);
				}
				catch(Exception ex) {
					MsgBox.Show(Lan.g(this,"Error: Please make sure Adobe Reader is installed.")+ex.Message);
				}
			}
			#endregion
			Cursor=Cursors.Default;
			FillGrid();
		}

		///<summary>SP-STMT: Send through the OpenPMS API (sendStatements): each statement goes by its mode, e-mail and electronic statements by the
		///API, mail and in-person ones into the run's print batch, which this window then prints. Cancel stops the run between statements.</summary>
		private void SendThroughApi(List<long> listStatementNums) {
			labelPrinted.Text=Lan.g(this,"Printed=")+"0";
			labelEmailed.Text=Lan.g(this,"E-mailed=")+"0";
			labelSentElect.Text=Lan.g(this,"SentElect=")+"0";
			//The API sends electronic statements as they are; the question about the whole account history stays the program's (sendStatements).
			List<Statement> listStatements=GetStatementsChosen(listStatementNums);
			if(listStatements==null) {
				return;
			}
			//Each statement's mode, for the words of a skip reason that depend on it (ChannelUnavailable: e-mail or the statement service not set up).
			Dictionary<long,StatementMode> dictModes=listStatements.GroupBy(x => x.StatementNum).ToDictionary(x => x.Key,x => x.First().Mode_);
			Statement statementElectronic=listStatements.FirstOrDefault(x => x.Mode_==StatementMode.Electronic);
			if(statementElectronic!=null && (IsHistoryStartMinDate || statementElectronic.DateRangeFrom.Year<1880)) {
				if(MessageBox.Show(this,Lan.g(this,"Sending statements electronically for all account history could result in many pages. Continue?"),"",
					MessageBoxButtons.YesNo)!=DialogResult.Yes)
				{
					return;
				}
				if(!OpenPmsDentalBusiness.Api.ApiStatements.IsAllDatesLogged(listStatements)) {
					OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.EnterOwn(() => SecurityLogs.MakeLogEntry(EnumPermType.Billing,0,"User proceeded with electronic billing for all dates."));
				}
			}
			int countPrinted=0;
			int countEmailed=0;
			int countSentElect=0;
			List<List<long>> listChunks=listStatementNums.Distinct().Chunk(OpenPmsDentalBusiness.Api.ApiStatements.MaxStatementsPerSend).Select(x => x.ToList()).ToList();
			foreach(List<long> listChunk in listChunks) {
				OpenPmsDentalBusiness.Api.WorkflowStatementRun workflowStatementRun=StatementRunL.StartAndWait(this,
					() => OpenPmsDentalBusiness.Api.ApiStatements.SendStatements(listChunk),Lan.g(this,"Sending statements")+"...");
				if(workflowStatementRun==null) {
					break;
				}
				countPrinted+=workflowStatementRun.Printed;
				countEmailed+=workflowStatementRun.Emailed;
				countSentElect+=workflowStatementRun.SentElectronically;
				labelPrinted.Text=Lan.g(this,"Printed=")+countPrinted.ToString();
				labelEmailed.Text=Lan.g(this,"E-mailed=")+countEmailed.ToString();
				labelSentElect.Text=Lan.g(this,"SentElect=")+countSentElect.ToString();
				StatementRunL.ShowSendResults(this,workflowStatementRun,x => dictModes.TryGetValue(x,out StatementMode statementMode) ? statementMode : (StatementMode?)null);
				if(workflowStatementRun.State=="Cancelled") {
					break;
				}
			}
			_apiList?.Forget();//the run saves by itself, after the answer that started it
			FillGrid();
		}

		///<summary>SP-STMT: the print batches waiting to be printed (a scheduled run's, or one not printed after Send): the one chosen is shown in the
		///print preview and marked printed once every statement printed.</summary>
		private void butPrintBatches_Click(object sender,EventArgs e) {
			if(!StatementRunL.CanWrite(this,out bool isRouted) || !isRouted) {
				return;
			}
			List<OpenPmsDentalBusiness.Api.WorkflowStatementMailing> listWorkflowStatementMailings;
			try {
				listWorkflowStatementMailings=OpenPmsDentalBusiness.Api.ApiStatements.ListMailingsWaiting()
					.Where(x => x.State=="Waiting").ToList();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			if(listWorkflowStatementMailings.Count==0) {
				MsgBox.Show(this,"No print batches are waiting.");
				return;
			}
			int index=0;
			if(listWorkflowStatementMailings.Count>1) {
				InputBoxParam inputBoxParam=new InputBoxParam();
				inputBoxParam.InputBoxType_=InputBoxType.ComboSelect;
				inputBoxParam.LabelText=Lan.g(this,"Print batch");
				inputBoxParam.ListSelections=listWorkflowStatementMailings.Select(x => OpenPmsDentalBusiness.Api.StatementRunText.GetMailingText(x,
					clinicNum => clinicNum==0 ? Lan.g(this,"Unassigned") : Clinics.GetAbbr(clinicNum))).ToList();
				InputBox inputBox=new InputBox(inputBoxParam);
				inputBox.Text=Lan.g(this,"Print Batches");
				inputBox.ShowDialog();
				if(inputBox.IsDialogCancel) {
					return;
				}
				index=Math.Max(0,inputBox.SelectedIndex);
			}
			StatementRunL.PrintMailing(this,listWorkflowStatementMailings[index].MailingNum);
			_apiList?.Forget();
			FillGrid();
		}

		///<summary>Includes a FillGrid().</summary>
		private void ShowStatementOptions(Statement statement,OpenPmsDentalBusiness.Api.StatementsArea.StatementEditAnswer statementEditAnswer=null) {
			using FormStatementOptions formStatementOptions=new FormStatementOptions(true);
			if(statement==null) {
				MsgBox.Show(this,"The statement has been deleted.");
				_apiList?.Forget();
				FillGrid();
				return;
			}
			formStatementOptions.StatementCur=statement;
			formStatementOptions.StatementEditAnswerCur=statementEditAnswer;
			formStatementOptions.ShowBillTransSinceZero=ShowBillTransSinceZero;
			formStatementOptions.ShowDialog();
			//Could be changes even if not hit OK. Example: printing.
			FillGrid();
		}
		
		///<summary>A statement that waits in a print batch is unsent until staff say that it printed, so the question says how many would go with the others. "" when none, and when it is not the user who
		///closes the window: the program waits for no answer then.</summary>
		private string GetWaitingToPrintText(CloseReason closeReason) {
			if(closeReason!=CloseReason.UserClosing || !StatementRunL.IsApiWay()) {
				return "";
			}
			List<long> listStatementNumsUnsent=gridBill.ListGridRows.Select(x => (DataRow)x.Tag).Where(x => x["IsSent"].ToString()=="0").Select(x => PIn.Long(x["StatementNum"].ToString())).ToList();
			if(listStatementNumsUnsent.Count==0) {
				return "";
			}
			int? countWaiting;
			try {
				countWaiting=OpenPmsDentalBusiness.Api.StatementRunText.CountWaitingToPrint(OpenPmsDentalBusiness.Api.ApiStatements.ListMailingsWaiting(TimeSpan.FromSeconds(5)),listStatementNumsUnsent);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException) {
				countWaiting=null;//said in the question
			}
			return OpenPmsDentalBusiness.Api.StatementRunText.GetWaitingToPrintText(countWaiting);
		}

		private void FormBilling_FormClosing(object sender,FormClosingEventArgs e) {
			if(radioSent.Checked || gridBill.ListGridRows.Count==0){
				return;
			}
			if(PatientNoteL.IsLogOffForced) {
				return;//as No: nobody may be there to answer, and the question would keep the user signed in
			}
			//this MessageBox will activate every time the window is closed.
			//If the OD shutdown signal causes this window to close, the msgbox will show for a second or two and then forcefully close anyway.
			//In that case, it will not delete unsent bills.
			DialogResult result=MessageBox.Show(Lan.g(this,"You may leave this window open while you work.  If you do close it, do you want to delete all unsent bills?")
				+GetWaitingToPrintText(e.CloseReason),"",MessageBoxButtons.YesNoCancel);
			if(result==DialogResult.No){
				return;
			}
			else if(result==DialogResult.Cancel){
				e.Cancel=true;
				return;
			}
			//else yes:
			Dictionary<long,List<long>> dictionaryClinicStatmentsToDelete=null;
			int totalCount=0;
			dictionaryClinicStatmentsToDelete=gridBill.ListGridRows.Select(x => (DataRow)x.Tag)
				.Where(x => x["IsSent"].ToString()=="0")
				.GroupBy(x => PIn.Long(x["ClinicNum"].ToString()),x => PIn.Long(x["StatementNum"].ToString()))
				.ToDictionary(x => x.Key,x => x.ToList());
			totalCount=dictionaryClinicStatmentsToDelete.Values.Sum(x => x.Count);
			int runningTotal=0;
			int countDeleted=0;//one that a colleague sent since the list was read is left
			ProgressWin progressOD=new ProgressWin();
			progressOD.ActionMain=() => { 
				foreach(long clinicNum in dictionaryClinicStatmentsToDelete.Keys) {
					ODEvent.Fire(ODEventType.ProgressBar,
						Lan.g(this,"Deleting")+" "+dictionaryClinicStatmentsToDelete[clinicNum].Count+" "+Lan.g(this,"statements.")+"\r\n"
						+Lan.g(this,"Processed")+" "+runningTotal+" "+Lan.g(this,"out of")+" "+totalCount);
					countDeleted+=Statements.DeleteAllUnsent(dictionaryClinicStatmentsToDelete[clinicNum]);
					runningTotal+=dictionaryClinicStatmentsToDelete[clinicNum].Count;
				}
				//This is not an accurate permission type.
				string logText=Statements.GetLogTextDeleteAllUnsent();
				if(logText!="") {
					SecurityLogs.MakeLogEntry(EnumPermType.Accounting,0,logText);
				}
			};
			progressOD.StartingMessage="Deleting Statements...";
			try{
				progressOD.ShowDialog();
			}
			catch(Exception ex){
				FriendlyException.Show(Lan.g(this,"Error deleting statements."),ex);
				return;
			}
			if(progressOD.IsCancelled){
				return;//Before the count (S3a-1c): after a cancel not all of them were deleted.
			}
			if(dictionaryClinicStatmentsToDelete!=null) {//No error. (jordan I don't understand this line)
				MsgBox.Show(Lan.g(this,"Unsent statements deleted: ")+countDeleted);
			}
			return;
		}

		private void butDefaults_Click(object sender,EventArgs e) {
			//Before Open Dental 26.2 this opened Billing Defaults limited to its Electronic Billing box; those settings have their own window now
			//(P262-BILLING).
			using FormEbillSetup formEbillSetup=new FormEbillSetup();
			formEbillSetup.ShowDialog();
		}

		///// <summary></summary>
		//private void butSendEbill_Click(object sender,EventArgs e) {
		//	if (gridBill.SelectedIndices.Length == 0){
		//		MessageBox.Show(Lan.g(this, "Please select items first."));
		//		return;
		//	}
		//	Cursor.Current = Cursors.WaitCursor;
		//	// Populate Array And Open eBill Form
		//	ArrayList PatientList = new ArrayList();
		//	for (int i = 0; i < gridBill.SelectedIndices.Length; i++)
		//			PatientList.Add(PIn.Long(table.Rows[gridBill.SelectedIndices[i]]["PatNum"].ToString()));
		//	// Open eBill form
		//	FormPatienteBill FormPatienteBill = new FormPatienteBill(PatientList); 
		//	FormPatienteBill.ShowDialog();
		//	Cursor.Current = Cursors.Default;
		//}

		private delegate void WarningCallback();

	}
}
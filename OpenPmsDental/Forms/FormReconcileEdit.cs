using System;
using System.Collections.Generic;
using System.Drawing.Printing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using MigraDoc.DocumentObjectModel;
using CodeBase;
using OpenPmsDentalBusiness.Api.AccountingArea;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FormReconcileEdit : FormODBase {
		private Reconcile ReconcileCur;
		private List <JournalEntry> _listJournalEntries;
		///<summary></summary>
		public bool IsNew;
		///<summary>Accounting Edit, asked when the window opens. Without it nothing here can be changed.</summary>
		private bool _isEditAllowed;
		///<summary>MA-ROUTE-ACCT: the reconcile and its entries as they were loaded, null and empty for a new one.</summary>
		private Reconcile _reconcileOld;
		private List<long> _listJournalEntryNumsOld;
		///<summary>The entries that are not shown because Locked is ticked in this window, which stores nothing by itself. Null: not ticked here.</summary>
		private List<JournalEntry> _listJournalEntriesHidden;
		///<summary>The user took off the lock of a reconcile that is stored as locked.</summary>
		private bool _isUnlocked;

		///<summary></summary>
		public FormReconcileEdit(Reconcile reconcile)
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			ReconcileCur=reconcile;
		}

		private void FormReconcileEdit_Load(object sender,EventArgs e) {
			textDate.Text=ReconcileCur.DateReconcile.ToShortDateString();
			checkLocked.Checked=ReconcileCur.IsLocked;
			textStart.Text=ReconcileCur.StartingBal.ToStringNetFx("n");
			textEnd.Text=ReconcileCur.EndingBal.ToStringNetFx("n");
			textTarget.Text=(ReconcileCur.EndingBal-ReconcileCur.StartingBal).ToStringNetFx("n");
			bool doIncludeUncleared=!ReconcileCur.IsLocked;
			if(!TaskSideWindows.TryRead(this,() => _listJournalEntries=JournalEntries.GetForReconcile(ReconcileCur.AccountNum,doIncludeUncleared,ReconcileCur.ReconcileNum))) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			_reconcileOld=IsNew ? null : ReconcileCur.Copy();
			_listJournalEntryNumsOld=_listJournalEntries.FindAll(x => x.ReconcileNum!=0).ConvertAll(x => x.JournalEntryNum);
			if(checkLocked.Checked) {
				textStart.Enabled=false;
				textEnd.Enabled=false;
			}
			_isEditAllowed=AccountingAccess.IsEditAllowed();
			if(!_isEditAllowed) {//The reconcile can still be read, printed and exported.
				textDate.Enabled=false;
				textStart.Enabled=false;
				textEnd.Enabled=false;
				checkLocked.Enabled=false;
				butDelete.Enabled=false;
				butSave.Enabled=false;
			}
			FillGrid();
		}

		private void FillGrid() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableJournal","Chk #"),60,HorizontalAlignment.Center);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableJournal","Date"),78);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableJournal","Deposits"),70,HorizontalAlignment.Right);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableJournal","Withdrawals"),77,HorizontalAlignment.Right);
			gridMain.Columns.Add(col);
			col=new GridColumn("X",30,HorizontalAlignment.Center);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			decimal sum=0;//to avoid cumulative errors.
			bool hasAmountFind=false;
			double amtFind=0.00;
			if(this.textFindAmount.Text.Length>0){
				hasAmountFind=true;
				amtFind=PIn.Double(textFindAmount.Text);
			}
			for(int i=0;i<_listJournalEntries.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_listJournalEntries[i].CheckNumber);
				row.Cells.Add(_listJournalEntries[i].DateDisplayed.ToShortDateString());
				//row.Cells.Add(JournalList[i].Memo);
				//row.Cells.Add(JournalList[i].Splits);
				if(_listJournalEntries[i].DebitAmt==0) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listJournalEntries[i].DebitAmt.ToStringNetFx("n"));
					if(_listJournalEntries[i].ReconcileNum!=0){
						sum+=(decimal)_listJournalEntries[i].DebitAmt;
					}
				}
				if(_listJournalEntries[i].CreditAmt==0) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listJournalEntries[i].CreditAmt.ToStringNetFx("n"));
					if(_listJournalEntries[i].ReconcileNum!=0){
						sum-=(decimal)_listJournalEntries[i].CreditAmt;
					}
				}
				if(_listJournalEntries[i].ReconcileNum==0){
					row.Cells.Add("");
				}
				else{
					row.Cells.Add("X");
				}
				if(hasAmountFind){
					if((amtFind==0 && amtFind==_listJournalEntries[i].CreditAmt && amtFind==_listJournalEntries[i].DebitAmt)
						|| (amtFind!=0 && (amtFind==_listJournalEntries[i].CreditAmt || amtFind==_listJournalEntries[i].DebitAmt))) 
					{
						row.ColorBackG=System.Drawing.Color.Yellow;
					}
				}
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			textSum.Text=sum.ToString("n");
		}

		private void gridMain_CellClick(object sender,ODGridClickEventArgs e) {
			if(e.Col != 4){
				return;
			}
			if(checkLocked.Checked || !_isEditAllowed){
				return;
			}
			if(_listJournalEntries[e.Row].ReconcileNum==0){
				_listJournalEntries[e.Row].ReconcileNum=ReconcileCur.ReconcileNum;
			}
			else{
				_listJournalEntries[e.Row].ReconcileNum=0;
			}
			int rowClicked=e.Row;
			FillGrid();
			gridMain.SetSelected(rowClicked,true);
		}

		private void textStart_TextChanged(object sender,EventArgs e) {
			if(!textStart.IsValid() || !textEnd.IsValid()) {
				return;
			}
			textTarget.Text=(PIn.Double(textEnd.Text)-PIn.Double(textStart.Text)).ToStringNetFx("n");
		}

		private void textEnd_TextChanged(object sender,EventArgs e) {
			if(!textStart.IsValid() || !textEnd.IsValid()) {
				return;
			}
			textTarget.Text=(PIn.Double(textEnd.Text)-PIn.Double(textStart.Text)).ToStringNetFx("n");
		}

		private void checkLocked_Click(object sender,EventArgs e) {
			if(!AccountingAccess.IsEditAllowed()) {//locking and unlocking save the entries at once
				checkLocked.Checked=!checkLocked.Checked;
				return;
			}
			if(checkLocked.Checked){
				if(textTarget.Text != textSum.Text){
					MsgBox.Show(this,"Target change must match sum of transactions.");
					checkLocked.Checked=false;
					return;
				}
				textStart.Enabled=false;
				textEnd.Enabled=false;
			} 
			else {
				if(AccountingCalls.IsOn() && _listJournalEntriesHidden==null//it was opened locked
					&& !TaskSideWindows.TryRead(this,() => _listJournalEntriesHidden=JournalEntries.GetForReconcile(ReconcileCur.AccountNum,includeUncleared:true,ReconcileCur.ReconcileNum).FindAll(x => x.ReconcileNum==0)))
				{
					checkLocked.Checked=true;
					return;
				}
				textStart.Enabled=true;
				textEnd.Enabled=true;
			}
			_isUnlocked|=!checkLocked.Checked;
			if(AccountingCalls.IsOn()) {//MA-ROUTE-ACCT: nothing is stored before Save
				ShowEntriesForLock();
				return;
			}
			SaveList();
			bool doIncludeUncleared=!checkLocked.Checked;
			_listJournalEntries=JournalEntries.GetForReconcile(ReconcileCur.AccountNum,doIncludeUncleared,ReconcileCur.ReconcileNum);
			FillGrid();
		}

		///<summary>A reconcile that is stored as locked was unlocked here, changed, and is locked again.</summary>
		private bool IsReopened() {
			if(_reconcileOld==null || !_reconcileOld.IsLocked || !_isUnlocked || !ReconcileCur.IsLocked) {
				return false;
			}
			return _reconcileOld.DateReconcile!=ReconcileCur.DateReconcile || _reconcileOld.StartingBal!=ReconcileCur.StartingBal || _reconcileOld.EndingBal!=ReconcileCur.EndingBal
				|| !_listJournalEntries.FindAll(x => x.ReconcileNum!=0).ConvertAll(x => x.JournalEntryNum).OrderBy(x => x).SequenceEqual(_listJournalEntryNumsOld.OrderBy(x => x));
		}

		///<summary>Locked shows the entries it clears alone, else those that are free too.</summary>
		private void ShowEntriesForLock() {
			if(checkLocked.Checked) {
				_listJournalEntriesHidden=_listJournalEntries.FindAll(x => x.ReconcileNum==0);
				_listJournalEntries=_listJournalEntries.FindAll(x => x.ReconcileNum!=0);
				FillGrid();
				return;
			}
			_listJournalEntries=_listJournalEntries.Concat(_listJournalEntriesHidden).OrderBy(x => x.DateDisplayed).ThenBy(x => x.JournalEntryNum).ToList();
			_listJournalEntriesHidden=null;
			FillGrid();
		}

		///<summary>After a refusal because an entry was cleared by another reconcile, changed or deleted meanwhile: the entries as they are now, with the user's ticks. The lock is taken
		///off, since the sum may be another.</summary>
		private void RefreshEntries() {
			List<long> listJournalEntryNumsTicked=_listJournalEntries.FindAll(x => x.ReconcileNum!=0).ConvertAll(x => x.JournalEntryNum);
			if(!TaskSideWindows.TryRead(this,() => _listJournalEntries=JournalEntries.GetForReconcile(ReconcileCur.AccountNum,includeUncleared:true,ReconcileCur.ReconcileNum))) {
				return;
			}
			for(int i=0;i<_listJournalEntries.Count;i++) {
				_listJournalEntries[i].ReconcileNum=listJournalEntryNumsTicked.Contains(_listJournalEntries[i].JournalEntryNum) ? ReconcileCur.ReconcileNum : 0;
			}
			_listJournalEntriesHidden=null;
			if(checkLocked.Checked) {
				checkLocked.Checked=false;
				_isUnlocked=true;
				textStart.Enabled=true;
				textEnd.Enabled=true;
			}
			FillGrid();
		}

		///<summary>Saves all changes to JournalList to database.  Can only be called once when closing form.</summary>
		private void SaveList(){
			JournalEntries.SaveList(_listJournalEntries,ReconcileCur.ReconcileNum);
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(!AccountingAccess.IsEditAllowed()) {
				return;
			}
			if(checkLocked.Checked) {
				MsgBox.Show(this, "Reconcile is locked. Unlock first to delete.");
				return;
			}
			List<JournalEntry> listJournalEntries=null;
			if(!TaskSideWindows.TryRead(this,() => listJournalEntries=JournalEntries.GetForReconcile(ReconcileCur.AccountNum,includeUncleared:false,ReconcileCur.ReconcileNum))) {
				return;
			}
			if(listJournalEntries.Count>0) {
				if(MessageBox.Show(this,"This entire Reconcile will be deleted.  Are you sure you want to delete?","Reconcile Delete Warning",MessageBoxButtons.OKCancel)==DialogResult.Cancel) {
					return;
				}
			}
			if(AccountingCalls.IsOn()) {//MA-ROUTE-ACCT: its entries are detached with it
				if(!IsNew && !SetupListsL.TrySave(() => AccountingSaves.DeleteReconcile(_reconcileOld,_listJournalEntryNumsOld))) {
					return;
				}
				DialogResult=DialogResult.OK;
				return;
			}
			for(int i=0;i<_listJournalEntries.Count;i++) {
				_listJournalEntries[i].ReconcileNum=0;
			}
			SaveList();//detaches all journal entries.
			Reconciles.Delete(ReconcileCur);
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(!AccountingAccess.IsEditAllowed()) {
				return;
			}
			if(!textDate.IsValid()
				|| !textStart.IsValid()
				|| !textEnd.IsValid()) 
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			if(textDate.Text=="") {
				MsgBox.Show(this,"Please enter a date.");
				return;
			}
			Reconcile reconcileWas=ReconcileCur.Copy();
			ReconcileCur.DateReconcile=PIn.Date(textDate.Text);
			ReconcileCur.StartingBal=PIn.Double(textStart.Text);
			ReconcileCur.EndingBal=PIn.Double(textEnd.Text);
			ReconcileCur.IsLocked=checkLocked.Checked;
			if(AccountingCalls.IsOn()) {//MA-ROUTE-ACCT: the reconcile and its entries
				List<long> listJournalEntryNums=_listJournalEntries.FindAll(x => x.ReconcileNum!=0).ConvertAll(x => x.JournalEntryNum);
				string codeRefused="";
				bool isSaved=SetupListsL.TrySave(() => {
					try {
						AccountingSaves.SaveReconcile(ReconcileCur,_reconcileOld,listJournalEntryNums,_listJournalEntryNumsOld,IsReopened() || !ReconcileCur.IsLocked);
					}
					catch(OpenPmsDentalBusiness.Api.ApiException ex) {
						codeRefused=ex.Code;
						throw;
					}
				},ReconcileCur,reconcileWas);
				if(isSaved) {
					DialogResult=DialogResult.OK;
				}
				else if(codeRefused=="entry_taken" || codeRefused=="record_changed" || codeRefused=="wrong_account") {
					RefreshEntries();
				}
				return;
			}
			Reconcile reconcileStored=Reconciles.GetOne(ReconcileCur.ReconcileNum);//another computer may have locked it since
			Reconciles.Update(ReconcileCur);
			SaveList();
			Reconciles.LogLock(reconcileStored,ReconcileCur,IsReopened());
			DialogResult=DialogResult.OK;
		}

		private void FormReconcileEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(DialogResult==DialogResult.OK){
				return;
			}
			if(!IsNew || AccountingCalls.IsOn()){//MA-ROUTE-ACCT: a new one is not stored before Save
				return;
			}
			//cancel on a new item
			for(int i=0;i<_listJournalEntries.Count;i++){
				_listJournalEntries[i].ReconcileNum=0;
			}
			SaveList();//detaches all journal entries.
			Reconciles.Delete(ReconcileCur);
		}

		private void textFindAmount_TextChanged(object sender,EventArgs e) {
			FillGrid();
		}

		private void textFindAmount_Leave(object sender,EventArgs e) {
			if(this.textFindAmount.Text!="" && 
				!Regex.IsMatch(this.textFindAmount.Text,"[0-9]+(\\.[0-9]+)?")){
				MessageBox.Show("Invalid amount format in text search amount field.");
			}
		}

		private void butExport_Click(object sender,EventArgs e) {
			//List<Tuple<string,string>> listOtherDetails=new List<Tuple<string,string>>() {
			//	Tuple.Create(labelDate.Text,PIn.Date(textDate.Text).ToShortDateString()),
			//	Tuple.Create(labelStart.Text,PIn.Double(textStart.Text).ToString("n")),
			//	Tuple.Create(labelEnd.Text,PIn.Double(textEnd.Text).ToString("n")),
			//	Tuple.Create(labelTarget.Text,PIn.Double(textTarget.Text).ToString("n")),
			//	Tuple.Create(labelSum.Text,PIn.Double(textSum.Text).ToString("n"))
			//};
			//string msg=
			gridMain.ShowExportMenu(butExport,gridMain.Title);//listOtherDetails:listOtherDetails);
			//if(!string.IsNullOrEmpty(msg)) {
			//	MsgBox.Show(this,msg);
			//}
		}

		private void butPrint_Click(object sender,EventArgs e) {
			if(!textDate.IsValid() || !textStart.IsValid() || !textEnd.IsValid()) {//they are printed
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			PrintDocument printDocument=new PrintDocument();//TODO: Implement ODprintout pattern - MigraDoc
			if(!PrinterL.SetPrinter(printDocument,PrintSituation.Default,PrintedItem.Of(PrintedKind.Reconcile))) {
				return;//User cancelled.
			}
			printDocument.DefaultPageSettings.Margins=new Margins(25,25,40,40);
			if(printDocument.DefaultPageSettings.PrintableArea.Height==0) {
				printDocument.DefaultPageSettings.PaperSize=new PaperSize("default",850,1100);
			}
			MigraDoc.DocumentObjectModel.Document document=CreatePrintDocument(printDocument);
			MigraDocPrintDocument migraDocPrintDocument=new MigraDocPrintDocument();
			MigraDoc.Rendering.DocumentRenderer documentRenderer=new MigraDoc.Rendering.DocumentRenderer(document);
			documentRenderer.PrepareDocument();
			migraDocPrintDocument.PrinterSettings=printDocument.PrinterSettings;
			migraDocPrintDocument.Renderer=documentRenderer;
			if(ODBuild.IsDebug()) {
				using FormRpPrintPreview formRpPrintPreview=new FormRpPrintPreview(migraDocPrintDocument);
				formRpPrintPreview.ShowDialog();
				return;
			}
			migraDocPrintDocument.Print();
		}

		private MigraDoc.DocumentObjectModel.Document CreatePrintDocument(PrintDocument pd) {
			string text;
			MigraDoc.DocumentObjectModel.Document document=MigraDocHelper.CreateDocument();
			MigraDoc.DocumentObjectModel.PageSetup pageSetup=MigraDocHelper.GetPageSetup(document);
			pageSetup.PageWidth=Unit.FromInch((double)pd.DefaultPageSettings.PaperSize.Width/100);
			pageSetup.PageHeight=Unit.FromInch((double)pd.DefaultPageSettings.PaperSize.Height/100);
			pageSetup.TopMargin=Unit.FromInch((double)pd.DefaultPageSettings.Margins.Top/100);
			pageSetup.LeftMargin=Unit.FromInch((double)pd.DefaultPageSettings.Margins.Left/100);
			pageSetup.RightMargin=Unit.FromInch((double)pd.DefaultPageSettings.Margins.Right/100);
			pageSetup.BottomMargin=Unit.FromInch((double)pd.DefaultPageSettings.Margins.Bottom/100);
			MigraDoc.DocumentObjectModel.Section section=MigraDocHelper.AddSection(document);
			section.PageSetup.StartingNumber=1;
			MigraDoc.DocumentObjectModel.Font fontHeading=MigraDocHelper.CreateFont(13,true);
			MigraDoc.DocumentObjectModel.Font fontBodyx=MigraDocHelper.CreateFont(9,false);
			MigraDoc.DocumentObjectModel.Font fontNamex=MigraDocHelper.CreateFont(9,true);
			MigraDoc.DocumentObjectModel.Font fontTotalx=MigraDocHelper.CreateFont(9,true);
			Paragraph paragraphPageNum=new Paragraph();
			paragraphPageNum.AddText(Lan.g(this,"Page")+" ");
			paragraphPageNum.AddPageField();
			paragraphPageNum.AddText(" "+Lan.g(this,"of")+" ");
			paragraphPageNum.AddNumPagesField();
			section.Footers.Primary.Add(paragraphPageNum);
			Paragraph paragraph=section.AddParagraph();
			ParagraphFormat paragraphFormat=new ParagraphFormat();
			paragraphFormat.Alignment=ParagraphAlignment.Center;
			paragraphFormat.Font=MigraDocHelper.CreateFont(14,true);
			paragraph.Format=paragraphFormat;
			//Render the reconcile grid.
			paragraph=section.AddParagraph();
			paragraph.Format.Alignment=ParagraphAlignment.Center;
			paragraph.AddFormattedText(Lan.g(this,"RECONCILE"),fontTotalx);
			paragraph.AddLineBreak();
			text=Accounts.GetAccount(ReconcileCur.AccountNum).Description.ToUpper();
			paragraph.AddFormattedText(text,fontTotalx);
			paragraph.AddLineBreak();
			text=PrefC.GetString(PrefName.PracticeTitle);
			paragraph.AddText(text);
			paragraph.AddLineBreak();
			text=PrefC.GetString(PrefName.PracticePhone);
			if(text.Length==10) {
				text=TelephoneNumbers.ReFormat(text);
			}
			paragraph.AddText(text);
			paragraph.AddLineBreak();
			paragraph.AddText(MiscData.GetNowDateTime().ToShortDateString());
			paragraph.AddLineBreak();
			paragraph.AddText(Lan.g(this,"Reconcile Date")+": "+PIn.Date(textDate.Text).ToShortDateString());
			paragraph.AddLineBreak();
			paragraph.AddText(labelStart.Text+": "+PIn.Double(textStart.Text).ToStringNetFx("n"));
			paragraph.AddLineBreak();
			paragraph.AddText(labelEnd.Text+": "+PIn.Double(textEnd.Text).ToStringNetFx("n"));
			MigraDocHelper.InsertSpacer(section,10);
			MigraDocHelper.DrawGrid(section,gridMain);
			return document;
		}

	}
}
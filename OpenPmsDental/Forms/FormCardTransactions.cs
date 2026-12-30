// MA-ROUTE-LEDGER (docs/specs/card-transactions-window.md): Tools, Card Transactions, with the ledger saved through the OpenPMS API: every card that was run, at the desk, in the patient portal or by a
// recurring charge, what became of it, and what somebody has to settle, also a save of the ledger that stopped (docs/specs/unfinished-ledger-saves.md). The words are CardListText's and what Settle asks is CardSettle's. While the ledger isn't the API's, Patient Portal Transactions
// (FormXWebTransactions) stands in its place.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormCardTransactions:FormODBase {
		///<summary>The transaction, the recurring charge or the unfinished save that the window was opened for (an alert, a name in a text); 0 for none.</summary>
		public long CardTransactionNumShown;
		public long RecurringChargeNumShown;
		public long LedgerSaveNumShown;
		private long _patNum;
		private CardListRead _cardListRead=new CardListRead();
		private CardListNames _cardListNames=new CardListNames();
		///<summary>Why the list couldn't be read; "" when it was.</summary>
		private string _problem="";
		private bool _isLoaded;
		private bool _hasClinics;
		///<summary>The unfinished save that the window was opened for and that isn't in the list; 0 for none.</summary>
		private long _ledgerSaveNumAwaited;
		///<summary>How often the list is still read again by itself, a minute apart: a save that stopped can take a minute until the API lists it.</summary>
		private int _looksLeft;
		private const int LOOKS_AWAITED=3;
		private readonly Timer _timerLook=new Timer { Interval=60000 };

		public FormCardTransactions() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_timerLook.Tick+=timerLook_Tick;
			Activated+=(sender,e) => LookAgain(1);//somebody comes back to it, perhaps from a save that has just failed
			FormClosed+=(sender,e) => _timerLook.Dispose();
		}

		private void FormCardTransactions_Load(object sender,EventArgs e) {
			_hasClinics=PrefC.HasClinicsEnabled;
			comboClinic.Visible=_hasClinics;
			if(_hasClinics) {
				comboClinic.IsAllSelected=true;//what has to be settled may be of any clinic that the user may see
			}
			textDateFrom.Text=DateTime.Today.ToShortDateString();
			textDateTo.Text=DateTime.Today.ToShortDateString();
			textPatient.Text=Lan.g(this,"All");
			FillCombos();
			ShowStart();
			_isLoaded=true;
		}

		///<summary>Opens the window beside the program, or brings the open one to the front; on the row of a transaction, of a recurring charge or of an unfinished save of the ledger, 0 for none.</summary>
		public static void ShowFor(long cardTransactionNum,long recurringChargeNum,long ledgerSaveNum) {
			if(!Security.IsAuthorized(EnumPermType.AccountModule)) {
				return;
			}
			FormCardTransactions? formCardTransactions=System.Windows.Forms.Application.OpenForms.OfType<FormCardTransactions>().FirstOrDefault(x => !x.Modal);
			if(formCardTransactions==null) {
				formCardTransactions=new FormCardTransactions { CardTransactionNumShown=cardTransactionNum,RecurringChargeNumShown=recurringChargeNum,LedgerSaveNumShown=ledgerSaveNum };
				formCardTransactions.Show();
			}
			else if(cardTransactionNum>0 || recurringChargeNum>0 || ledgerSaveNum>0) {
				formCardTransactions.ShowRow(cardTransactionNum,recurringChargeNum,ledgerSaveNum);
			}
			if(formCardTransactions.WindowState==FormWindowState.Minimized) {
				formCardTransactions.WindowState=FormWindowState.Normal;
			}
			formCardTransactions.BringToFront();
		}

		///<summary>For a window that is open already.</summary>
		public void ShowRow(long cardTransactionNum,long recurringChargeNum,long ledgerSaveNum) {
			CardTransactionNumShown=cardTransactionNum;
			RecurringChargeNumShown=recurringChargeNum;
			LedgerSaveNumShown=ledgerSaveNum;
			_isLoaded=false;
			ShowStart();
			_isLoaded=true;
		}

		///<summary>To settle when there is something, else today's; or the row that the window was opened for, on the tab that has it.</summary>
		private void ShowStart() {
			(CardRowKind kind,long num) key=LedgerSaveNumShown>0 ? (CardRowKind.LedgerSave,LedgerSaveNumShown) : RecurringChargeNumShown>0 ? (CardRowKind.Recurring,RecurringChargeNumShown)
				: (CardRowKind.Transaction,CardTransactionNumShown);
			_ledgerSaveNumAwaited=LedgerSaveNumShown;
			LookAgain(LedgerSaveNumShown>0 ? LOOKS_AWAITED : 1);
			CardTransactionNumShown=0;
			RecurringChargeNumShown=0;
			LedgerSaveNumShown=0;
			if(key.num>0) {//whatever was chosen before must not hide it
				SetPatient(0);
				comboCompany.SelectedIndex=0;
				if(_hasClinics) {
					comboClinic.IsAllSelected=true;
				}
			}
			tabMain.SelectedIndex=0;
			FillGrid(key.num==0 ? ((CardRowKind kind,long num)?)null : key);
			if(_problem!="") {
				return;
			}
			if(key.num==0) {
				if(_cardListRead.ListRows.Count==0) {
					tabMain.SelectedIndex=1;
					FillGrid();
				}
				return;
			}
			if(GetSelected()!=null || key.kind==CardRowKind.LedgerSave) {//a save that isn't listed yet is looked for again: the box says so
				return;
			}
			if(key.kind==CardRowKind.Transaction) {//somebody has settled it since, or there was nothing to settle: it is on its day
				DateTime date=DateTime.MinValue;
				if(!LedgerL.TrySave(this,() => date=CardListReader.GetDate(key.num))) {
					return;
				}
				textDateFrom.Text=date.ToShortDateString();
				textDateTo.Text=date.ToShortDateString();
				comboStatus.SelectedIndex=0;
				tabMain.SelectedIndex=1;
				FillGrid(key);
				if(GetSelected()!=null) {
					return;
				}
			}
			if(key.kind==CardRowKind.Recurring) {//one whose clinic nobody knows, or of another clinic, is not listed for everybody
				MsgBox.Show(this,"This isn't in your list. It was settled already, or only somebody who sees all clinics can settle it.");
				return;
			}
			MsgBox.Show(this,"This was settled already.");
		}

		#region Looking again
		///<summary>Reads the list again in a minute, this many times.</summary>
		private void LookAgain(int count) {
			_looksLeft=Math.Max(_looksLeft,count);
			_timerLook.Stop();
			_timerLook.Start();
		}

		private void timerLook_Tick(object? sender,EventArgs e) {
			if(!CanFocus || !_isLoaded || !textDateFrom.IsValid() || !textDateTo.IsValid() || textDateFrom.Text=="" || textDateTo.Text=="") {
				return;//another window is open in front of it, or somebody is typing: in a minute
			}
			_looksLeft--;
			if(_looksLeft<=0) {
				_timerLook.Stop();
			}
			FillGrid();
		}
		#endregion Looking again

		#region The list
		private void FillCombos() {
			foreach((string text,CardStatusFilter cardStatusFilter) in new[] { ("All",CardStatusFilter.All),("Approved",CardStatusFilter.Approved),("Declined",CardStatusFilter.Declined),
				("Not known",CardStatusFilter.NotKnown),("Not on account",CardStatusFilter.NotOnAccount),("Not charged",CardStatusFilter.NotCharged),("Not sent",CardStatusFilter.NotSent) })
			{
				comboStatus.Items.Add(Lan.g(this,text),cardStatusFilter);
			}
			comboStatus.SelectedIndex=0;
			comboCompany.Items.Add(Lan.g(this,"All"));
			foreach(CardCompany cardCompany in Enum.GetValues(typeof(CardCompany))) {
				comboCompany.Items.Add(CardListText.GetCompanyName(cardCompany),cardCompany);
			}
			comboCompany.SelectedIndex=0;
		}

		private bool IsToSettle() {
			return tabMain.SelectedIndex==0;
		}

		private CardListFilter GetFilter() {
			CardListFilter cardListFilter=new CardListFilter { IsToSettle=IsToSettle(),PatNum=_patNum,Status=comboStatus.GetSelected<CardStatusFilter>(),DateFrom=PIn.Date(textDateFrom.Text),
				DateTo=PIn.Date(textDateTo.Text) };
			if(comboCompany.SelectedIndex>0) {
				cardListFilter.Company=comboCompany.GetSelected<CardCompany>();
			}
			if(_hasClinics && !comboClinic.IsAllSelected) {
				cardListFilter.ListClinicNums=comboClinic.ListClinicNumsSelected;
			}
			return cardListFilter;
		}

		///<summary>Reads the list and shows it, with the row selected that was, or key's. When the API can't be reached, the window says so and shows what this computer keeps.</summary>
		private void FillGrid((CardRowKind kind,long num)? key=null) {
			key??=GetSelected()?.Key??(_ledgerSaveNumAwaited>0 ? (CardRowKind.LedgerSave,_ledgerSaveNumAwaited) : ((CardRowKind kind,long num)?)null);
			CardListRead cardListRead;
			string problem="";
			Cursor=Cursors.WaitCursor;
			try {
				CardListFilter cardListFilter=GetFilter();
				cardListRead=CardListReader.Read(cardListFilter,() => LedgerL.IsReadThroughApi ? LedgerLists.ReadPortalPayments(cardListFilter)
					: XWebResponses.GetApprovedTransactions(GetClinicNumsOfPortal(cardListFilter),cardListFilter.DateFrom,cardListFilter.DateTo));
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-LEDGER: Card Transactions could not be read: "+ex.ToLogLine());
				problem=LedgerCalls.GetUserText(ex);
				cardListRead=CardListReader.ReadKept();
			}
			finally {
				Cursor=Cursors.Default;
			}
			//The list is read again by itself, so nothing may be thrown here: what only this computer knows of a card is shown also while the server is away, then without names.
			CardListNames cardListNames=CardListNames.ReadIfPossible(cardListRead.ListRows,LedgerL.IsReadThroughApi && problem=="" ? cardListRead : null,
				x => ApiLog.Write("MA-ROUTE-LEDGER: the names in Card Transactions could not be read: "+x.ToLogLine()));
			ShowRead(cardListRead,cardListNames,problem,key,CardResultsKept.GetKept().Exists(x => !x.IsRefused));
		}

		///<summary>The names for one transaction that is asked about elsewhere: CardApprovalL, before another card is run. Throws ApiException when they are read through the API.</summary>
		internal static CardListNames ReadNames(CardTransaction cardTransaction) {
			return CardListNames.Read(new List<CardRow> { new CardRow(cardTransaction) },isReadThroughApi:LedgerL.IsReadThroughApi);
		}

		///<summary>Shows what was read. isAnswerKept: this computer keeps an answer that the server doesn't have and hasn't refused.</summary>
		private void ShowRead(CardListRead cardListRead,CardListNames cardListNames,string problem,(CardRowKind kind,long num)? key,bool isAnswerKept) {
			_cardListRead=cardListRead;
			_cardListNames=cardListNames;
			_problem=problem;
			tabPageSettle.Text=Lan.g(this,"To settle")+(_problem=="" ? " ("+_cardListRead.CountToSettle+")" : "");
			tabMain.LayoutTabs();
			tabMain.Invalidate();
			foreach(Control control in new Control[] { textDateFrom,textDateTo,comboStatus }) {
				control.Enabled=!IsToSettle();
			}
			FillRows();
			SelectRow(key);
			ShowBand(isAnswerKept);
		}

		///<summary>For the program's own query: an empty list for every clinic.</summary>
		private static List<long> GetClinicNumsOfPortal(CardListFilter cardListFilter) {
			if(cardListFilter.ListClinicNums!=null) {
				return cardListFilter.ListClinicNums;
			}
			return Clinics.GetClinicNumsOfAll(Security.CurUser);
		}

		private void FillRows() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			void addColumn(string text,int width,HorizontalAlignment horizontalAlignment=HorizontalAlignment.Left) {
				gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,text),width,horizontalAlignment));
			}
			addColumn("Status",180);
			addColumn("Patient",140);
			addColumn("Amount",70,HorizontalAlignment.Right);
			addColumn("When",130);
			addColumn("Type",100);
			addColumn("Card Company",120);
			addColumn("Card",90);
			addColumn("Who",80);
			addColumn("Computer",100);
			if(_hasClinics) {
				addColumn("Clinic",80);
			}
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Payment"),120) { IsWidthDynamic=true });
			gridMain.ListGridRows.Clear();
			foreach(CardRow cardRow in _cardListRead.ListRows) {
				GridRow row=new GridRow();
				row.Cells.Add(CardListText.GetStatus(cardRow));
				row.Cells.Add(CardListText.GetPatient(cardRow,_cardListNames));
				row.Cells.Add(CardListText.GetAmount(cardRow));
				row.Cells.Add(CardListText.GetWhen(cardRow));
				row.Cells.Add(CardListText.GetTypeName(cardRow));
				row.Cells.Add(CardListText.GetCompanyCell(cardRow));
				row.Cells.Add(CardListText.GetCard(cardRow));
				row.Cells.Add(CardListText.GetWho(cardRow,_cardListNames));
				row.Cells.Add(CardListText.GetComputer(cardRow,_cardListNames));
				if(_hasClinics) {
					row.Cells.Add(CardListText.GetClinic(cardRow,_cardListNames));
				}
				row.Cells.Add(CardListText.GetPayment(cardRow,_cardListNames));
				if(cardRow.IsMarked) {
					row.Cells[0].ColorBackG=UiTheme.WarningSubtle;
				}
				row.Tag=cardRow;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private CardRow? GetSelected() {
			return gridMain.SelectedTag<CardRow>();
		}

		private void SelectRow((CardRowKind kind,long num)? key) {
			int index=key==null ? (IsToSettle() ? 0 : -1) : _cardListRead.ListRows.FindIndex(x => x.Key==key.Value);
			if(index<0 && key!=null && key.Value.kind==CardRowKind.LedgerSave) {
				index=_cardListRead.ListRows.FindIndex(x => x.Transaction?.LedgerSaveNum==key.Value.num);//the save of a card payment is that transaction's row
			}
			if(index>=0) {
				_ledgerSaveNumAwaited=0;
			}
			if(index>=0 && index<_cardListRead.ListRows.Count) {
				gridMain.SetSelected(index,true);
				gridMain.ScrollToIndex(index);
			}
			ShowSelected();
		}

		///<summary>The box says what happened to the selected row, and the buttons are what can be done with it.</summary>
		private void ShowSelected() {
			CardRow? cardRow=GetSelected();
			butSettle.Enabled=cardRow?.IsToSettle==true;
			butOpenPayment.Enabled=cardRow!=null && cardRow.PayNum>0;
			butGoToAccount.Enabled=cardRow!=null && cardRow.PatNum>0;
			butVoid.Enabled=cardRow?.Portal!=null && PortalPaymentL.CanVoid(cardRow.Portal);
			butReturn.Enabled=butVoid.Enabled;
			CardRowText cardRowText=cardRow!=null ? CardListText.GetBox(cardRow,_cardListNames) : new CardRowText { First=GetTextOfTheList() };
			textBox.Text=cardRowText.ToString().Replace("\r\n","\n");//the box keeps its lines so
			if(cardRow!=null) {
				using Font fontBold=new Font(textBox.Font,FontStyle.Bold);
				textBox.Select(0,cardRowText.First.Length);
				textBox.SelectionFont=fontBold;
			}
			textBox.Select(0,0);
		}

		///<summary>What the box says when no row is selected.</summary>
		private string GetTextOfTheList() {
			if(_problem!="") {
				return Lan.g(this,"The card transactions could not be read:")+" "+_problem;
			}
			if(_ledgerSaveNumAwaited>0) {
				return UnfinishedSaveText.GetNotListed(_looksLeft>0);
			}
			if(_cardListRead.HasMore) {
				return Lan.g(this,"There are more than these. Choose fewer days to see the others.");
			}
			if(_cardListRead.ListRows.Count==0) {
				return IsToSettle() ? Lan.g(this,"Nothing has to be settled.") : Lan.g(this,"No card transactions.");
			}
			return Lan.g(this,"Select a row to see what happened.");
		}

		///<summary>The yellow line, for which the list gives its room.</summary>
		private void ShowBand(bool isShown) {
			if(isShown==(tabMain.Top>panelKept.Top)) {
				return;
			}
			int height=panelKept.Height+LayoutManager.Scale(4);
			Rectangle rectangle=tabMain.Bounds;
			LayoutManager.Move(tabMain,isShown ? new Rectangle(rectangle.X,rectangle.Y+height,rectangle.Width,rectangle.Height-height)
				: new Rectangle(rectangle.X,rectangle.Y-height,rectangle.Width,rectangle.Height+height));
			panelKept.BackColor=UiTheme.WarningSubtle;
			labelKept.BackColor=UiTheme.WarningSubtle;
			panelKept.Visible=isShown;
		}

		///<summary>The one grid stands on the page of the selected tab; both pages are of one size.</summary>
		private void tabMain_SelectedIndexChanged(object sender,EventArgs e) {
			OpenPmsDental.UI.TabPage tabPage=tabMain.SelectedTab;
			if(tabPage!=null && gridMain?.Parent!=null && gridMain.Parent!=tabPage) {
				gridMain.Parent.Controls.Remove(gridMain);
				tabPage.Controls.Add(gridMain);
				LayoutManager.LayoutControlBoundsAndFonts(tabPage);
			}
			if(_isLoaded) {
				_ledgerSaveNumAwaited=0;
				FillGrid();
			}
		}

		private bool AreDatesValid() {
			if(textDateFrom.IsValid() && textDateTo.IsValid() && textDateFrom.Text!="" && textDateTo.Text!="") {
				return true;
			}
			MsgBox.Show(this,"Please fix data entry errors first.");
			return false;
		}

		private void Filter_Changed(object sender,EventArgs e) {
			if(_isLoaded && AreDatesValid()) {
				FillGrid();
			}
		}

		private void SetPatient(long patNum) {
			_patNum=patNum;
			textPatient.Text=patNum==0 ? Lan.g(this,"All") : Patients.GetLim(patNum).GetNameLF();
		}

		private void butPatient_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel) {
				return;
			}
			SetPatient(frmPatientSelect.PatNumSelected);
			Filter_Changed(sender,e);
		}

		private void butPatientAll_Click(object sender,EventArgs e) {
			SetPatient(0);
			Filter_Changed(sender,e);
		}

		private void gridMain_SelectionCommitted(object sender,EventArgs e) {
			_ledgerSaveNumAwaited=0;//they look at something else now
			ShowSelected();
		}
		#endregion The list

		#region Buttons
		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			GoToAccount();
		}

		private void butGoToAccount_Click(object sender,EventArgs e) {
			GoToAccount();
		}

		private void GoToAccount() {
			long patNum=GetSelected()?.PatNum??0;
			if(patNum==0 || !Security.IsAuthorized(EnumPermType.AccountModule)) {
				return;
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:patNum);
		}

		private void butOpenPayment_Click(object sender,EventArgs e) {
			CardRow? cardRow=GetSelected();
			if(cardRow!=null && cardRow.PayNum>0 && PortalPaymentL.OpenPayment(this,cardRow.PayNum)) {
				FillGrid();
			}
		}

		private void butVoid_Click(object sender,EventArgs e) {
			DataRow? dataRow=GetSelected()?.Portal;
			if(dataRow!=null && PortalPaymentL.Void(this,dataRow)) {
				FillGrid();
			}
		}

		private void butReturn_Click(object sender,EventArgs e) {
			DataRow? dataRow=GetSelected()?.Portal;
			if(dataRow!=null && PortalPaymentL.Return(this,dataRow)) {
				FillGrid();
			}
		}

		private void butSettle_Click(object sender,EventArgs e) {
			CardRow? cardRow=GetSelected();
			if(cardRow==null || !cardRow.IsToSettle) {
				return;
			}
			if(cardRow.Kind!=CardRowKind.LedgerSave && !Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today)) {//an unfinished save needs the permission that it had needed itself, which the API checks
				return;
			}
			using FormCardTransactionSettle formCardTransactionSettle=new FormCardTransactionSettle(cardRow.Kind==CardRowKind.LedgerSave ? (LedgerQuestion)new UnfinishedSaveSettle(cardRow,_cardListNames)
				: new CardSettle(cardRow,_cardListNames));
			formCardTransactionSettle.ShowDialog();
			FillGrid();//also after Cancel: the answer may have come meanwhile
		}

		private void butSendNow_Click(object sender,EventArgs e) {
			CardRunL.SendKept(this);
			FillGrid();
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
		#endregion Buttons
	}
}

using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormJournalEntryEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		//private ArrayList PosIndex=new ArrayList();
		//private ArrayList NegIndex=new ArrayList();
		///<summary></summary>
		public JournalEntry JournalEntryCur;
		///<summary>The transaction being edited, whose entries the Next check number button does not count. 0 for a new transaction.</summary>
		public long TransactionNumExcludeFromNextCheck;
		private Account _accountPicked;

		///<summary></summary>
		public FormJournalEntryEdit(){
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<JournalEntry>(textMemo,nameof(JournalEntry.Memo));
			_textLimits.Set<JournalEntry>(textCheckNumber,nameof(JournalEntry.CheckNumber));
			_textLimits.Set<JournalEntry>(textPayee,nameof(JournalEntry.Payee));
			_textLimits.Set<JournalEntry>(textNotes,nameof(JournalEntry.Notes));
			Lan.F(this);
		}

		private void FormJournalEntryEdit_Load(object sender, System.EventArgs e) {
			if(JournalEntryCur==null){
				MessageBox.Show("Entry cannot be null.");
			}
			_accountPicked=Accounts.GetAccount(JournalEntryCur.AccountNum);//might be null
			/*
			for(int i=0;i<Accounts.ListShort.Length;i++) {
				comboAccount.Items.Add(Accounts.ListShort[i].Description);
				if(Accounts.ListShort[i].AccountNum==EntryCur.AccountNum){
					comboAccount.SelectedIndex=i;
				}
			}
			if(EntryCur.AccountNum !=0 && comboAccount.SelectedIndex==-1){//must be an inactive account
				
			}*/
			FillAccount();
			if(JournalEntryCur.DebitAmt>0){
				textDebit.Text=JournalEntryCur.DebitAmt.ToStringNetFx("n");
			}
			if(JournalEntryCur.CreditAmt>0) {
				textCredit.Text=JournalEntryCur.CreditAmt.ToStringNetFx("n");
			}
			textMemo.Text=JournalEntryCur.Memo;
			textCheckNumber.Text=JournalEntryCur.CheckNumber;
			textPayee.Text=JournalEntryCur.Payee;
			textNotes.Text=JournalEntryCur.Notes;
			if(JournalEntryCur.ReconcileNum==0){//not attached
				labelReconcile.Visible=false;
				textReconcile.Visible=false;
				return;
			}
			//attached
			Reconcile reconcile=null;
			if(!TaskSideWindows.TryRead(this,() => reconcile=Reconciles.GetOne(JournalEntryCur.ReconcileNum))) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			textReconcile.Text=reconcile?.DateReconcile.ToShortDateString()??"";//null: it was deleted, and an old entry still names it
			textDebit.ReadOnly=true;
			textCredit.ReadOnly=true;
			butDelete.Enabled=false;
			butChange.Enabled=false;
		}

		///<summary>Need to set AccountPicked before calling this.</summary>
		private void FillAccount(){
			//The next check number button is for checking accounts, which are asset accounts.
			butNextCheckNumber.Visible=(_accountPicked!=null && _accountPicked.AcctType==AccountType.Asset);
			if(_accountPicked==null){
				textAccount.Text="";
				butChange.Text=Lan.g(this,"Pick");
				labelDebit.Text=Lan.g(this,"Debit");
				labelCredit.Text=Lan.g(this,"Credit");
				return;
			}
			//AccountCur=Accounts.ListShort[comboAccount.SelectedIndex];
			textAccount.Text=_accountPicked.Description;
			butChange.Text=Lan.g(this,"Change");
			if(Accounts.DebitIsPos(_accountPicked.AcctType)) {
				labelDebit.Text=Lan.g(this,"Debit")+Lan.g(this,"(+)");
				labelCredit.Text=Lan.g(this,"Credit")+Lan.g(this,"(-)");
				return;
			}
			labelDebit.Text=Lan.g(this,"Debit")+Lan.g(this,"(-)");
			labelCredit.Text=Lan.g(this,"Credit")+Lan.g(this,"(+)");
		}

		/*private void comboAccount_SelectedIndexChanged(object sender,EventArgs e) {
			FillAccount();
		}*/

		private void butChange_Click(object sender,EventArgs e) {
			using FormAccountPick formAccountPick=new FormAccountPick();
			formAccountPick.ShowDialog();
			if(formAccountPick.DialogResult!=DialogResult.OK){
				return;
			}
			_accountPicked=formAccountPick.SelectedAccount;
			FillAccount();
		}

		private void butNextCheckNumber_Click(object sender,EventArgs e) {
			if(_accountPicked==null) {
				return;
			}
			if(!TaskSideWindows.TryRead(this,() => textCheckNumber.Text=JournalEntries.GetNextCheckNumber(_accountPicked.AccountNum,TransactionNumExcludeFromNextCheck))) {
				return;
			}
			textCheckNumber.Focus();
			textCheckNumber.SelectAll();//so the user can type over it
		}

		private void butDelete_Click(object sender,System.EventArgs e) {
			JournalEntryCur=null;
			if(IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!textDebit.IsValid() || !textCredit.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			/*if(comboAccount.SelectedIndex==-1){
				MsgBox.Show(this,"Please select an account first.");
				return;
			}*/
			if(PIn.Double(textDebit.Text)<0 || PIn.Double(textCredit.Text)<0){
				MsgBox.Show(this,"Both amounts not allowed to be less than 0.");
				return;
			}
			if(PIn.Double(textDebit.Text)==0 && PIn.Double(textCredit.Text)==0) {
				MsgBox.Show(this,"One amount must be filled in.");
				return;
			}
			if(PIn.Double(textDebit.Text)>0 && PIn.Double(textCredit.Text)>0) {
				MsgBox.Show(this,"Only one amount can be filled in.");
				return;
			}
			if(_accountPicked==null || _accountPicked.AccountNum==0) {
				MsgBox.Show(this,"Please select an account.");
				return;
			}
			JournalEntryCur.AccountNum=_accountPicked.AccountNum;
			JournalEntryCur.DebitAmt=PIn.Double(textDebit.Text);
			JournalEntryCur.CreditAmt=PIn.Double(textCredit.Text);
			JournalEntryCur.Memo=textMemo.Text;
			JournalEntryCur.CheckNumber=textCheckNumber.Text;
			JournalEntryCur.Payee=textPayee.Text;
			JournalEntryCur.Notes=textNotes.Text;
			DialogResult=DialogResult.OK;
		}

		private void FormJournalEntryEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(DialogResult!=DialogResult.Cancel) {
				return;
			}
			if(IsNew){
				JournalEntryCur=null;
			}
		}

	}
}
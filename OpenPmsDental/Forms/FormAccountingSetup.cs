using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDental.Bridges;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using CodeBase;
using System.Linq;
using OpenPmsDentalBusiness.Api.AccountingArea;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormAccountingSetup : FormODBase {
		///<summary>Each item in the list is a long for an AccountNum for the deposit accounts.</summary>
		private List<long> _listDepAccountNums;
		private long _selectedDepAccountNum;
		//private ArrayList cashAL;
		private long _selectedPayAccountNum;
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		///<summary>Arraylist of AccountingAutoPays.</summary>
		private List<AccountingAutoPay> _listAccountingAutoPays;
		///<summary>MA-ROUTE-ACCT: as it was loaded.</summary>
		private OpenPmsDentalBusiness.Api.AccountingSetup _accountingSetupOld;

		///<summary></summary>
		public FormAccountingSetup()
		{
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormAccountingSetup_Load(object sender,EventArgs e) {
			comboDepositSoftware.Items.AddEnums<AccountingSoftware>();
			comboDepositSoftware.SetSelectedEnum(PrefC.GetEnum<AccountingSoftware>(PrefName.AccountingSoftware));
			checkInvoiceAttachmentsSaveInDatabase.Checked=PrefC.GetBool(PrefName.AccountingInvoiceAttachmentsSaveInDatabase);
			string strAccountingDepositAccounts=PrefC.GetString(PrefName.AccountingDepositAccounts);
			List<string> listStrings=strAccountingDepositAccounts.Split(",",StringSplitOptions.RemoveEmptyEntries).ToList();
			_listDepAccountNums=new List<long>();
			for(int i=0;i<listStrings.Count;i++) {
				_listDepAccountNums.Add(PIn.Long(listStrings[i]));
			}
			FillDepList();
			_selectedDepAccountNum=PrefC.GetLong(PrefName.AccountingIncomeAccount);
			textAccountInc.Text=Accounts.GetDescript(_selectedDepAccountNum);
			//pay----------------------------------------------------------
			_listAccountingAutoPays=AccountingAutoPays.GetDeepCopy();
			FillPayGrid();
			_selectedPayAccountNum=PrefC.GetLong(PrefName.AccountingCashIncomeAccount);
			textAccountCashInc.Text=Accounts.GetDescript(_selectedPayAccountNum);
			if(AccountingCalls.IsOn()) {
				_accountingSetupOld=AccountingSaves.MakeSetup(_listDepAccountNums,_selectedDepAccountNum,_listAccountingAutoPays,_selectedPayAccountNum);
			}
		}

		private void FillDepList(){
			listAccountsDep.Items.Clear();
			for(int i=0;i<_listDepAccountNums.Count;i++){
				listAccountsDep.Items.Add(Accounts.GetDescript(_listDepAccountNums[i]));
			}
		}

		private void FillPayGrid(){
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableAccountingAutoPay","Payment Type"),200);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableAccountingAutoPay","Pick List"),250);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listAccountingAutoPays.Count;i++){
				row=new GridRow();
				row.Cells.Add(Defs.GetName(DefCat.PaymentTypes,_listAccountingAutoPays[i].PayType));
				row.Cells.Add(AccountingAutoPays.GetPickListDesc(_listAccountingAutoPays[i]));
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void comboDepositSoftware_SelectionChangeCommitted(object sender,EventArgs e) {
			if(comboDepositSoftware.GetSelected<AccountingSoftware>()==AccountingSoftware.QuickBooksOnline
				&& !Programs.IsEnabled(ProgramName.QuickBooksOnline)) {
				//If users attempts to select QuickBooks Online but the program is not enabled, set accounting software back and alert them.
				comboDepositSoftware.SetSelectedEnum(PrefC.GetEnum<AccountingSoftware>(PrefName.AccountingSoftware));
				MsgBox.Show(this,"QuickBooks Online must be enabled in Program Links before it can be selected as your Deposit Software.");
			}
		}

		private void butAdd_Click(object sender,EventArgs e) {
			using FormAccountPick formAccountPick=new FormAccountPick();
			formAccountPick.ShowDialog();
			if(formAccountPick.DialogResult!=DialogResult.OK) {
				return;
			}
			_listDepAccountNums.Add(formAccountPick.SelectedAccount.AccountNum);
			FillDepList();
		}

		private void butRemove_Click(object sender,EventArgs e) {
			if(listAccountsDep.SelectedIndex==-1){
				MsgBox.Show(this,"Please select an item first.");
				return;
			}
			_listDepAccountNums.RemoveAt(listAccountsDep.SelectedIndex);
			FillDepList();
		}

		private void butChange_Click(object sender,EventArgs e) {
			using FormAccountPick formAccountPick=new FormAccountPick();
			formAccountPick.ShowDialog();
			if(formAccountPick.DialogResult!=DialogResult.OK) {
				return;
			}
			_selectedDepAccountNum=formAccountPick.SelectedAccount.AccountNum;
			textAccountInc.Text=Accounts.GetDescript(_selectedDepAccountNum);
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using FormAccountingAutoPayEdit formAccountingAutoPayEdit=new FormAccountingAutoPayEdit();
			formAccountingAutoPayEdit.AccountingAutoPayCur=_listAccountingAutoPays[e.Row];
			formAccountingAutoPayEdit.ShowDialog();
			if(formAccountingAutoPayEdit.AccountingAutoPayCur==null){//user deleted
				_listAccountingAutoPays.RemoveAt(e.Row);
			}
			FillPayGrid();
		}

		private void butAddPay_Click(object sender,EventArgs e) {
			AccountingAutoPay accountingAutoPay=new AccountingAutoPay();
			using FormAccountingAutoPayEdit formAccountingAutoPayEdit=new FormAccountingAutoPayEdit();
			formAccountingAutoPayEdit.AccountingAutoPayCur=accountingAutoPay;
			formAccountingAutoPayEdit.IsNew=true;
			if(formAccountingAutoPayEdit.ShowDialog()!=DialogResult.OK) {
				return;
			}
			_listAccountingAutoPays.Add(accountingAutoPay);
			FillPayGrid();
		}

		private void butChangeCash_Click(object sender,EventArgs e) {
			using FormAccountPick formAccountPick=new FormAccountPick();
			formAccountPick.ShowDialog();
			if(formAccountPick.DialogResult!=DialogResult.OK) {
				return;
			}
			_selectedPayAccountNum=formAccountPick.SelectedAccount.AccountNum;
			textAccountCashInc.Text=Accounts.GetDescript(_selectedPayAccountNum);
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(!AccountingAccess.IsEditAllowed()) {
				return;
			}
			bool isPrefChanged=false;
			if(!PrefsL.TrySave(_prefsShown,() => {//MA-ROUTE-PREFS: one request
				isPrefChanged|=Prefs.UpdateInt(PrefName.AccountingSoftware,(int)comboDepositSoftware.GetSelected<AccountingSoftware>());
				isPrefChanged|=Prefs.UpdateBool(PrefName.AccountingInvoiceAttachmentsSaveInDatabase,checkInvoiceAttachmentsSaveInDatabase.Checked);
			})) {
				return;
			}
			if(isPrefChanged) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			if(AccountingCalls.IsOn()) {//MA-ROUTE-ACCT: one save
				if(!SetupListsL.TrySave(() => AccountingSaves.SaveSetup(_listAccountingAutoPays,
					AccountingSaves.MakeSetup(_listDepAccountNums,_selectedDepAccountNum,_listAccountingAutoPays,_selectedPayAccountNum),_accountingSetupOld)))
				{
					return;
				}
				DataValid.SetInvalidNoSignal(InvalidType.Prefs,InvalidType.AccountingAutoPays);
				DialogResult=DialogResult.OK;
				return;
			}
			string accountingDepositAccounts="";
			for(int i=0;i<_listDepAccountNums.Count;i++) {
				if(i>0) {
					accountingDepositAccounts+=",";
				}
				accountingDepositAccounts+=_listDepAccountNums[i].ToString();
			}
			if(Prefs.UpdateString(PrefName.AccountingDepositAccounts,accountingDepositAccounts)) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			if(Prefs.UpdateLong(PrefName.AccountingIncomeAccount,_selectedDepAccountNum)) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			//pay------------------------------------------------------------------------------------------
			AccountingAutoPays.SaveList(_listAccountingAutoPays);//just deletes them all and starts over
			DataValid.SetInvalid(InvalidType.AccountingAutoPays);
			if(Prefs.UpdateLong(PrefName.AccountingCashIncomeAccount,_selectedPayAccountNum)) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			DialogResult=DialogResult.OK;
		}

	}
}
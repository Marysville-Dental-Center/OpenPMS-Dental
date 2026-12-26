using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDental{
	/// <summary>Allows user to edit automatic payment entries. Form can be found at Manage->Accounting->Setup->Open Dental->Double click on entry in table</summary>
	public partial class FormAccountingAutoPayEdit : FormODBase {
		///<summary></summary>
		public AccountingAutoPay AccountingAutoPayCur;
		///<summary></summary>
		public bool IsNew;
		///<summary></summary>
		private List<long> _listAccountNums;

		///<summary></summary>
		public FormAccountingAutoPayEdit()
		{
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormAccountingAutoPayEdit_Load(object sender,EventArgs e) {
			if(AccountingAutoPayCur==null) {
				MessageBox.Show("Autopay cannot be null.");//just for debugging
			}
			comboPayType.Items.AddDefs(Defs.GetDefsForCategory(DefCat.PaymentTypes,true));
			if(AccountingAutoPayCur.PayType!=0) {
				comboPayType.SetSelectedDefNum(AccountingAutoPayCur.PayType);
			}
			if(AccountingAutoPayCur.PickList==null){
				AccountingAutoPayCur.PickList="";
			}
			List<string> listStrings=AccountingAutoPayCur.PickList.Split(",",StringSplitOptions.RemoveEmptyEntries).ToList();
			_listAccountNums=new List<long>();
			for(int i=0;i<listStrings.Count;i++) {
				_listAccountNums.Add(PIn.Long(listStrings[i]));
			}
			FillList();
		}

		private void FillList() {
			listAccounts.Items.Clear();
			for(int i=0;i<_listAccountNums.Count;i++) {
				listAccounts.Items.Add(Accounts.GetDescript((long)_listAccountNums[i]));
			}
		}

		private void butAdd_Click(object sender,EventArgs e) {
			using FormAccountPick formAccountPick=new FormAccountPick();
			formAccountPick.ShowDialog();
			if(formAccountPick.DialogResult!=DialogResult.OK) {
				return;
			}
			_listAccountNums.Add(formAccountPick.SelectedAccount.AccountNum);
			FillList();
		}

		private void butRemove_Click(object sender,EventArgs e) {
			if(listAccounts.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select an item first.");
				return;
			}
			_listAccountNums.RemoveAt(listAccounts.SelectedIndex);
			FillList();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			AccountingAutoPayCur=null;
			if(IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(comboPayType.GetSelectedDefNum()==0){
				MsgBox.Show(this,"Please select a pay type first.");
				return;
			}
			if(_listAccountNums.Count==0) {
				MsgBox.Show(this,"Please add at least one account to the pick list first.");
				return;
			}
			if(TextLimits.IsTooLong<AccountingAutoPay>(string.Join(",",_listAccountNums),nameof(AccountingAutoPay.PickList),Lan.g(this,"Pick List"))) {
				return;//an account number cut short would be another account
			}
			AccountingAutoPayCur.PayType=comboPayType.GetSelectedDefNum();
			AccountingAutoPayCur.PickList="";
			for(int i=0;i<_listAccountNums.Count;i++){
				if(i>0){
					AccountingAutoPayCur.PickList+=",";
				}
				AccountingAutoPayCur.PickList+=_listAccountNums[i].ToString();
			}
			DialogResult=DialogResult.OK;
		}

	}
}
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SuppliesArea;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	public partial class FormSupplierEdit:FormODBase {
		public Supplier SupplierCur;

		public FormSupplierEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			//CRM-3c (docs/specs/click-to-call.md): the call button in the supplier's phone field.
			ClickToCall.AddToField(textPhone,CallKind.Supplier);
			Lan.F(this);
		}

		private void FormSupplierEdit_Load(object sender,EventArgs e) {
			textName.Text=SupplierCur.Name;
			textPhone.Text=SupplierCur.Phone;
			textCustomerId.Text=SupplierCur.CustomerId;
			textWebsite.Text=SupplierCur.Website;
			textUserName.Text=SupplierCur.UserName;
			textPassword.Text=SupplierCur.Password;
			textNote.Text=SupplierCur.Note;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(SupplierCur.IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")){
				return;
			}
			try{
				if(!SetupListsL.TrySave(() => Suppliers.DeleteObject(SupplierCur))) {
					return;
				}
			}
			catch(ApplicationException ex){
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			//if(textDate.errorProvider1.GetError(textDate)!=""){
			//	MsgBox.Show(this,"Please fix data entry errors first.");
			//	return;
			//}
			if(textName.Text==""){
				MsgBox.Show(this,"Please enter a name.");
				return;
			}
			Supplier supplierOld=new Supplier { SupplierNum=SupplierCur.SupplierNum,Name=SupplierCur.Name,Phone=SupplierCur.Phone,CustomerId=SupplierCur.CustomerId,
				Website=SupplierCur.Website,UserName=SupplierCur.UserName,Password=SupplierCur.Password,Note=SupplierCur.Note };
			SupplierCur.Name=textName.Text;
			SupplierCur.Phone=textPhone.Text;
			SupplierCur.CustomerId=textCustomerId.Text;
			SupplierCur.Website=textWebsite.Text;
			SupplierCur.UserName=textUserName.Text;
			SupplierCur.Password=textPassword.Text;
			SupplierCur.Note=textNote.Text;
			if(SupplyCalls.IsOn()) {//MA-ROUTE-ACCT
				if(SetupListsL.TrySave(() => SupplySaves.SaveSupplier(SupplierCur,SupplierCur.IsNew ? null : supplierOld),SupplierCur,supplierOld)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(SupplierCur.IsNew) {
				Suppliers.Insert(SupplierCur);
			}
			else {
				Suppliers.Update(SupplierCur);
			}
			DialogResult=DialogResult.OK;
		}

	}
}
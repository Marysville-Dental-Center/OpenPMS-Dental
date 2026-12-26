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
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public Supplier SupplierCur;

		public FormSupplierEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Supplier>(textName,nameof(Supplier.Name));
			_textLimits.Set<Supplier>(textPhone,nameof(Supplier.Phone));
			_textLimits.Set<Supplier>(textCustomerId,nameof(Supplier.CustomerId));
			_textLimits.Set<Supplier>(textWebsite,nameof(Supplier.Website));
			_textLimits.Set<Supplier>(textUserName,nameof(Supplier.UserName));
			_textLimits.Set<Supplier>(textPassword,nameof(Supplier.Password));
			_textLimits.Set<Supplier>(textNote,nameof(Supplier.Note));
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

		///<summary>Shows the password, or hides it again. Hidden, Windows lets nobody copy it, so a copy is a look too.</summary>
		private void butShowPassword_Click(object sender,EventArgs e) {
			bool isShowing=textPassword.UseSystemPasswordChar;
			if(isShowing) {
				if(!Security.IsAuthorized(EnumPermType.SupplierEdit)) {
					return;
				}
				if(!SupplierCur.IsNew) {//of a new one only what was typed just now shows
					string password="";
					if(!SetupListsL.TrySave(() => password=Suppliers.ShowPassword(SupplierCur.SupplierNum,SupplierCur.Password))) {
						return;
					}
					if(password!="" && textPassword.Text==SupplierCur.Password) {//else it was typed over
						textPassword.Text=password;
					}
				}
			}
			textPassword.UseSystemPasswordChar=!isShowing;
			butShowPassword.Text=isShowing ? Lan.g(this,"Hide") : Lan.g(this,"Show");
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
			if(_textLimits.IsTooLong()) {
				return;
			}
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
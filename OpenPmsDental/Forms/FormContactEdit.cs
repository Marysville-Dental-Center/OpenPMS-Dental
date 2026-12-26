using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;
using System.Collections.Generic;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormContactEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		public Contact ContactCur;
		private List<Def> _listDefsContactCategories;
		///<summary>As loaded.</summary>
		private Contact _contactOld;

		///<summary></summary>
		public FormContactEdit()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Contact>(textLName,nameof(Contact.LName));
			_textLimits.Set<Contact>(textFName,nameof(Contact.FName));
			_textLimits.Set<Contact>(textWkPhone,nameof(Contact.WkPhone));
			_textLimits.Set<Contact>(textFax,nameof(Contact.Fax));
			_textLimits.Set<Contact>(textNotes,nameof(Contact.Notes));
			//CRM-3c (docs/specs/click-to-call.md): the call button in the contact's work phone field (not the fax).
			ClickToCall.AddToField(textWkPhone,CallKind.Contact);
			Lan.F(this);
		}

		private void FormContactEdit_Load(object sender, System.EventArgs e) {
			_contactOld=SetupListRefusal.CopyOf(ContactCur);
			_listDefsContactCategories=Defs.GetDefsForCategory(DefCat.ContactCategories,true);
			for(int i=0;i<_listDefsContactCategories.Count;i++){
				listCategory.Items.Add(_listDefsContactCategories[i].ItemName);
				if(ContactCur.Category==_listDefsContactCategories[i].DefNum){
					listCategory.SelectedIndex=i;
				}
			}
			textLName.Text=ContactCur.LName;
			textFName.Text=ContactCur.FName;
			textWkPhone.Text=ContactCur.WkPhone;
			textFax.Text=ContactCur.Fax;
			textNotes.Text=ContactCur.Notes;
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(MessageBox.Show(Lan.g(this,"Delete contact"),"",MessageBoxButtons.OKCancel)!=DialogResult.OK){
				return;
			}
			if(IsNew){
				DialogResult=DialogResult.Cancel;
			}
			else{
				if(!SetupSaveL.TrySave(() => Contacts.Delete(ContactCur))) {
					return;
				}
				DialogResult=DialogResult.OK;
			}
		}

		private void textLName_TextChanged(object sender, System.EventArgs e) {
			if(textLName.Text.Length==1){
				textLName.Text=textLName.Text.ToUpper();
				textLName.SelectionStart=1;
			}
		}

		private void textFName_TextChanged(object sender, System.EventArgs e) {
			if(textFName.Text.Length==1){
				textFName.Text=textFName.Text.ToUpper();
				textFName.SelectionStart=1;
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textLName.Text==""){
				MessageBox.Show(Lan.g(this,"Last Name cannot be blank."));
				return;
			}
			//a category will always be selected because of the manner in which Contact is accessed
			ContactCur.Category=_listDefsContactCategories[listCategory.SelectedIndex].DefNum;
			ContactCur.LName=textLName.Text;
			ContactCur.FName=textFName.Text;
			ContactCur.WkPhone=textWkPhone.Text;
			ContactCur.Fax=textFax.Text;
			ContactCur.Notes=textNotes.Text;
			bool isSaved=SetupSaveL.TrySave(() => {
				if(IsNew){
					Contacts.Insert(ContactCur);
				}
				else{
					Contacts.Update(ContactCur,_contactOld);
				}
			},ContactCur,_contactOld);
			if(!isSaved) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}
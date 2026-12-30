using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormAllergyDefEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public AllergyDef AllergyDefCur;
		///<summary>A new allergy to convert a patient's "Other" one to: one the list has by that name, also a hidden one, is taken instead of making a second.</summary>
		public bool IsForConvert;
		///<summary>The medication the window shows. It goes into AllergyDefCur at Save, so that the save finds it changed, and a window that is cancelled leaves the list's own object alone.</summary>
		private long _medicationNum;

		public FormAllergyDefEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<AllergyDef>(textDescription,nameof(AllergyDef.Description));
			_textLimits.Set<AllergyDef>(textUnii,nameof(AllergyDef.UniiCode));
			Lan.F(this);
		}

		private void FormAllergyDefEdit_Load(object sender,EventArgs e) {
			textDescription.Text=AllergyDefCur?.Description??"";//set description if available. New allergies can be added with descriptions. 
			if(!AllergyDefCur.IsNew) { 
				checkHidden.Checked=AllergyDefCur.IsHidden;
			}
			for(int i=0;i<Enum.GetNames(typeof(SnomedAllergy)).Length;i++) {
				comboSnomedAllergyType.Items.Add(Enum.GetNames(typeof(SnomedAllergy))[i]);
			}
			comboSnomedAllergyType.SelectedIndex=(int)AllergyDefCur.SnomedType;
			_medicationNum=AllergyDefCur.MedicationNum;
			textMedication.Text=Medications.GetDescription(_medicationNum);
			textUnii.Text=AllergyDefCur.UniiCode;
			if(!Security.IsAuthorized(EnumPermType.AllergyDefEdit)) {
				butSave.Enabled=false;
				butDelete.Enabled=false;
			}
		}

		private void butUniiToSelect_Click(object sender,EventArgs e) {
			//using FormSnomeds formSnowmeds=new FormSnomeds();
			//formSnowmeds.IsSelectionMode=true;
			//if(formSnowmeds.ShowDialog()==DialogResult.OK) {
			//	snomedAllergicTo=formSnowmeds.SelectedSnomed;
			//	//textSnomedAllergicTo.Text=snomedAllergicTo.Description;
			//}
			//TODO: Implement similar code for Unii
		}

		private void butMedicationSelect_Click(object sender,EventArgs e) {
			using FormMedications formMedications=new FormMedications();
			formMedications.IsSelectionMode=true;
			formMedications.CanSelectHidden=false;//Hidden medications are not offered here.
			formMedications.ShowDialog();
			if(formMedications.DialogResult!=DialogResult.OK){
				return;
			}
			_medicationNum=formMedications.SelectedMedicationNum;
			textMedication.Text=Medications.GetDescription(_medicationNum);
		}

		private void butNoneUniiTo_Click(object sender,EventArgs e) {
			//TODO: Implement this
		}

		private void butNone_Click(object sender,EventArgs e) {
			_medicationNum=0;
			textMedication.Text="";
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDescription.Text.Trim()=="") {
				MsgBox.Show(this,"Description cannot be blank.");
				return;
			}
			if(textUnii.Text!="" && textMedication.Text!="") {
				MsgBox.Show(this,"Only one code is allowed per allergy def.");
				return;
			}
			string validChars="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=0;i<textUnii.Text.Length;i++) {
				if(validChars.IndexOf(textUnii.Text[i])==-1) {//Not found.
					stringBuilder.Append(textUnii.Text[i]);
				}
			}
			if(stringBuilder.ToString()!="") {
				MessageBox.Show(Lan.g(this,"UNII code has invalid characters: ")+stringBuilder);
				return;
			}
			if(textUnii.Text!="" && textUnii.Text.Length!=10) {
				MsgBox.Show(this,"UNII code must be 10 characters in length.");
				return;
			}
			AllergyDef allergyDefSame=IsForConvert && AllergyDefCur.IsNew ? AllergyDefs.GetForName(textDescription.Text) : null;
			if(allergyDefSame!=null) {//a second one of the name would have none of its alerts
				MsgBox.Show(Lan.g(this,"The allergy list has this allergy already, and it is used for the patient:")+" "+allergyDefSame.Description);
				AllergyDefCur=allergyDefSame;
				DialogResult=DialogResult.OK;
				return;
			}
			AllergyDef allergyDefOld=AllergyDefCur.Copy();
			AllergyDefCur.Description=textDescription.Text;
			AllergyDefCur.IsHidden=checkHidden.Checked;
			AllergyDefCur.SnomedType=(SnomedAllergy)comboSnomedAllergyType.SelectedIndex;
			AllergyDefCur.UniiCode=textUnii.Text;
			AllergyDefCur.MedicationNum=_medicationNum;
			//if(snomedAllergicTo!=null) { //TODO: Do UNII check once the table is added
			//	AllergyDefCur.SnomedAllergyTo=snomedAllergicTo.SnomedCode;
			//}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART
				if(ClinicalL.TrySave(() => HealthSaves.SaveRow(AllergyDefCur,allergyDefOld,AllergyDefCur.IsNew),AllergyDefCur,allergyDefOld)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(AllergyDefCur.IsNew) {
				AllergyDefs.Insert(AllergyDefCur);
			}
			else {
				AllergyDefs.Update(AllergyDefCur);
			}
			DialogResult=DialogResult.OK;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(AllergyDefCur.IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(AllergyDefs.DefIsInUse(AllergyDefCur.AllergyDefNum)) {
				MsgBox.Show(this,"Cannot delete allergies in use.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete Allergy?")) {
				return;
			}
			if(!ClinicalL.TrySave(() => AllergyDefs.Delete(AllergyDefCur.AllergyDefNum))) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}
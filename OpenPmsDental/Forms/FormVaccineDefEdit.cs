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
	public partial class FormVaccineDefEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public VaccineDef VaccineDefCur;
		public bool IsNew;
		private List<DrugManufacturer> _listDrugManufacturers;

		public FormVaccineDefEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<VaccineDef>(textCVXCode,nameof(VaccineDef.CVXCode));
			_textLimits.Set<VaccineDef>(textVaccineName,nameof(VaccineDef.VaccineName));
			Lan.F(this);
		}

		private void FormVaccineDefEdit_Load(object sender,EventArgs e) {
			textCVXCode.Text=VaccineDefCur.CVXCode;
			textVaccineName.Text=VaccineDefCur.VaccineName;
			_listDrugManufacturers=DrugManufacturers.GetDeepCopy();
			for(int i=0;i<_listDrugManufacturers.Count;i++) {
				comboManufacturer.Items.Add(_listDrugManufacturers[i].ManufacturerCode + " - " + _listDrugManufacturers[i].ManufacturerName);
				if(_listDrugManufacturers[i].DrugManufacturerNum==VaccineDefCur.DrugManufacturerNum) {
					comboManufacturer.SelectedIndex=i;
				}
			}
		}

		private void butCvxSelect_Click(object sender,EventArgs e) {
			using FormCvxs formCvxs=new FormCvxs();
			formCvxs.IsSelectionMode=true;
			formCvxs.ShowDialog();
			if(formCvxs.DialogResult!=DialogResult.OK) {
				return;
			}
			textCVXCode.Text=formCvxs.CvxSelected.CvxCode;
			textVaccineName.Text=formCvxs.CvxSelected.Description;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")) {
				return;
			}
			try {
				if(!ClinicalL.TrySave(() => VaccineDefs.Delete(VaccineDefCur.VaccineDefNum))) {
					return;
				}
			}
			catch(ApplicationException ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			ClinicalL.SetInvalid(InvalidType.Vaccines);//the three lists of vaccines, on every computer
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textCVXCode.Text=="" || textVaccineName.Text=="") {
				MsgBox.Show(this,"Blank fields are not allowed.");
				return;
			}
			if(comboManufacturer.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select a manufacturer.");
				return;
			}
			VaccineDef vaccineDefOld=VaccineDefCur.Copy();
			VaccineDefCur.CVXCode=textCVXCode.Text;
			VaccineDefCur.VaccineName=textVaccineName.Text;
			VaccineDefCur.DrugManufacturerNum=_listDrugManufacturers[comboManufacturer.SelectedIndex].DrugManufacturerNum;
			if(IsNew) {
				if(VaccineDefs.GetExists(x => x.CVXCode==textCVXCode.Text
					&& x.DrugManufacturerNum==VaccineDefCur.DrugManufacturerNum)) 
				{
					MsgBox.Show(this,"CVX Code already exists for the chosen manufacturer.");
					return;
				}
				if(!ClinicalL.TrySave(() => VaccineDefs.Insert(VaccineDefCur),VaccineDefCur,vaccineDefOld)) {
					return;
				}
			}
			else if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART
				if(!ClinicalL.TrySave(() => HealthSaves.SaveRow(VaccineDefCur,vaccineDefOld,isNew:false),VaccineDefCur,vaccineDefOld)) {
					return;
				}
			}
			else {
				VaccineDefs.Update(VaccineDefCur);
			}
			ClinicalL.SetInvalid(InvalidType.Vaccines);//the three lists of vaccines, on every computer
			DialogResult=DialogResult.OK;
		}
	}
}
using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormMedicationEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		///<summary></summary>
		public bool IsGenericOnly;
		///<summary></summary>
		private List<string> _listPatNameMeds;
		private string[] _stringArrayPatNameAllergies;
		///<summary></summary>
		private List<string> _listBrands;
		public Medication MedicationCur;
		///<summary>A copy of MedicationCur as it was when the window opened, to log a change to the Hidden flag.</summary>
		private Medication _medicationOld;

		///<summary></summary>
		public FormMedicationEdit()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Medication>(textMedName,nameof(Medication.MedName));
			_textLimits.Set<Medication>(textNotes,nameof(Medication.Notes));
			Lan.F(this);
		}

		private void MedicationEdit_Load(object sender, System.EventArgs e) {
			//Medications.RefreshCache() should have already been run.
			if(!Security.IsAuthorized(EnumPermType.MedicationDefEdit)) {
				butSave.Enabled=false;
				butDelete.Enabled=false;
			}
			_medicationOld=MedicationCur.Copy();
			FillForm();
		}

		private void FillForm() {
			textMedName.Text=MedicationCur.MedName;
			checkHidden.Checked=MedicationCur.IsHidden;
			if(!IsNew) {
				textMedName.ReadOnly=true;
			}
			if(MedicationCur.GenericNum==0 && MedicationCur.MedicationNum!=0) {//a new one saved through the API has no number yet (MA-ROUTE-CHART)
				//Probably occurred from a previous bug.  This makes sure we have a generic num that is not 0. 
				MedicationCur.GenericNum=MedicationCur.MedicationNum;
				MsgBox.Show(this, "This medication had a missing generic name.  The generic name has been set to the medication name.");
			}
			if(MedicationCur.MedicationNum==MedicationCur.GenericNum) {
				textGenericName.Text=MedicationCur.MedName;
				textNotes.Text=MedicationCur.Notes;
				textNotes.ReadOnly=false;
				_listBrands=Medications.GetBrands(MedicationCur.MedicationNum);
				comboBrands.Items.Clear();
				comboBrands.Items.AddList(_listBrands);
				if(_listBrands.Count>0) {
					comboBrands.SelectedIndex=0;
				}
			}
			else {
				Medication medicationGeneric=Medications.GetMedicationOrDeleted(MedicationCur.GenericNum);
				textGenericName.Text=medicationGeneric.MedName;
				textNotes.Text=medicationGeneric.Notes;
				textNotes.ReadOnly=true;
				_listBrands=new List<string>();
				comboBrands.Visible=false;
				labelBrands.Visible=false;
			}
			_listPatNameMeds=Medications.GetPatNamesForMed(MedicationCur.MedicationNum);
			comboPatients.Items.Clear();
			comboPatients.Items.AddList(_listPatNameMeds);
			if(_listPatNameMeds.Count>0) {
				comboPatients.SelectedIndex=0;
			}
			AllergyDef allergyDef=AllergyDefs.GetAllergyDefFromMedication(MedicationCur.MedicationNum);
			if(allergyDef!=null) {
				_stringArrayPatNameAllergies=Allergies.GetPatNamesForAllergy(allergyDef.AllergyDefNum);
				comboPatientAllergy.Items.Clear();
				comboPatientAllergy.Items.AddList(_stringArrayPatNameAllergies);
				if(_stringArrayPatNameAllergies.Length>0) {
					comboPatientAllergy.SelectedIndex=0;
				}
			}
			if(CultureInfo.CurrentCulture.Name.EndsWith("US")) {//United States
				textRxNormDesc.Text=RxNorms.GetDescByRxCui(MedicationCur.RxCui.ToString());
				return;
			}
			labelRxNorm.Visible=false;
			textRxNormDesc.Visible=false;
			butRxNormSelect.Visible=false;
		}
	
		private void textMedName_TextChanged(object sender, System.EventArgs e) {
			//this causes immediate display update with each keypress
			if(MedicationCur.MedicationNum==MedicationCur.GenericNum){
				textGenericName.Text=textMedName.Text;
			}
		}

		private void butRxNorm_Click(object sender,EventArgs e) {
			using FormRxNorms formRxNorms=new FormRxNorms();
			formRxNorms.IsSelectionMode=true;
			formRxNorms.InitSearchCodeOrDescript=textMedName.Text;
			formRxNorms.ShowDialog();
			if(formRxNorms.DialogResult!=DialogResult.OK) {
				return;
			}
			MedicationCur.RxCui=PIn.Long(formRxNorms.RxNormSelected.RxCui);
			textRxNormDesc.Text=RxNorms.GetDescByRxCui(MedicationCur.RxCui.ToString());
			if(IsNew) {
				textMedName.Text=RxNorms.GetDescByRxCui(MedicationCur.RxCui.ToString());
			}
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(!IsNew) {//Only ask user if they want to delete if not new.
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Delete this medication?")) {
					return;
				}
			}
			try {
				if(!ClinicalCalls.IsOn() || MedicationCur.MedicationNum!=0) {//else a new one: nothing is stored (MA-ROUTE-CHART)
					Medications.Delete(MedicationCur);
				}
			}
			catch(Exception ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			ClinicalL.SetInvalid(InvalidType.Medications);
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			//generic num already handled
			MedicationCur.MedName=textMedName.Text;
			if(MedicationCur.MedName=="") {
				MsgBox.Show(this,"Not allowed to save a medication without a Drug Name.");
				return;
			}
			if(CultureInfo.CurrentCulture.Name.EndsWith("US")) {//United States
				if(MedicationCur.RxCui==0 && !MsgBox.Show(this,MsgBoxButtons.OKCancel,"Warning: RxNorm was not picked.  "
					+"RxNorm uniquely identifies drugs in the United States and helps you keep your medications organized.  "
					+"RxNorm is used to send information to and from eRx if you are using or plan to use eRx.\r\n"
					+"Click OK to continue without an RxNorm, or click Cancel to stay in this window."))
				{
					return;
				}
				else if(MedicationCur.RxCui!=0) {
					List <Medication> listMedicationsExistingMeds=Medications.GetAllMedsByRxCui(MedicationCur.RxCui);
					if(listMedicationsExistingMeds.FindAll(x => x.MedicationNum!=MedicationCur.MedicationNum).Count > 0) {
						MsgBox.Show(this,"A medication in the medication list is already using the selected RxNorm.\r\n"
							+"Please select a different RxNorm or use the other medication instead.");
						return;
					}
				}
			}
			if(checkHidden.Checked && !_medicationOld.IsHidden && MedicationCur.MedicationNum==MedicationCur.GenericNum && MedicationCur.MedicationNum!=0) {
				//Hiding a generic does not hide its brands.
				List<string> listBrandsVisible=Medications.GetVisibleBrands(MedicationCur.MedicationNum);
				if(listBrandsVisible.Count>0 && !MsgBox.Show(MsgBoxButtons.OKCancel,
					Lan.g(this,"Hiding this generic medication does not hide its brands.  These brands will still be offered:")+"\r\n"
					+string.Join("\r\n",listBrandsVisible)+"\r\n"
					+Lan.g(this,"Click OK to hide only this generic, or Cancel to stay in this window.")))
				{
					return;
				}
			}
			MedicationCur.IsHidden=checkHidden.Checked;
			if(MedicationCur.MedicationNum==MedicationCur.GenericNum){
				MedicationCur.Notes=textNotes.Text;
			}
			else{
				MedicationCur.Notes="";
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: the patients' rows with it, and the security log's line of a change to Hidden
				bool isAdded=MedicationCur.MedicationNum==0;
				if(!ClinicalL.TrySave(() => HealthSaves.SaveRow(MedicationCur,_medicationOld,isAdded),MedicationCur,_medicationOld)) {
					return;
				}
				if(isAdded && MedicationCur.IsHidden) {//The API writes the line for a stored one alone.
					SecurityLogs.MakeLogEntry(EnumPermType.MedicationDefEdit,0,Medications.GetHiddenChangedLogText(MedicationCur,_medicationOld));
				}
				ClinicalL.SetInvalid(InvalidType.Medications);
				DialogResult=DialogResult.OK;
				return;
			}
			//MedicationCur has its RxCui set when the butRxNormSelect button is pressed.
			//The following behavior must match what happens when the user clicks the RxNorm column in FormMedications to pick RxCui.
			Medications.Update(MedicationCur);
			MedicationPats.UpdateRxCuiForMedication(MedicationCur.MedicationNum,MedicationCur.RxCui);
			string logText=Medications.GetHiddenChangedLogText(MedicationCur,_medicationOld);
			if(logText!="") {
				SecurityLogs.MakeLogEntry(EnumPermType.MedicationDefEdit,0,logText);
			}
			DataValid.SetInvalid(InvalidType.Medications);
			DialogResult=DialogResult.OK;
		}

		private void FormMedicationEdit_Closing(object sender, System.ComponentModel.CancelEventArgs e) {
			if(DialogResult==DialogResult.OK)
				return;
			if(IsNew && !ClinicalCalls.IsOn()){//through the API nothing is stored before Save (MA-ROUTE-CHART)
				try {
					Medications.Delete(MedicationCur);
				}
				catch {
					MsgBox.Show(this,"The medication failed to delete due to existing dependencies.");
				}
			}
		}

	}
}
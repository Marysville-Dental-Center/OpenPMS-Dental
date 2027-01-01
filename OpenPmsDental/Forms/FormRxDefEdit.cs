using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormRxDefEdit : FormODBase {
		///<summary></summary>
		public bool IsNew;
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private RxDef _rxDef;
		private List<RxAlert> _listRxAlerts;

		///<summary>Must have already saved it to db so that we have a RxDefNum to work with.</summary>
		public FormRxDefEdit(RxDef rxDefCur){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			_textLimits.Set<RxDef>(textDrug,nameof(RxDef.Drug));
			_textLimits.Set<RxDef>(textSig,nameof(RxDef.Sig));
			_textLimits.Set<RxDef>(textDisp,nameof(RxDef.Disp));
			_textLimits.Set<RxDef>(textRefills,nameof(RxDef.Refills));
			_textLimits.Set<RxDef>(textNotes,nameof(RxDef.Notes));
			_textLimits.Set<RxDef>(textPatInstruction,nameof(RxDef.PatientInstruction));
			Lan.F(this);
			_rxDef=rxDefCur.Copy();
			_rxDefEdit=new RxDefEdit(_rxDef);
		}

		///<summary>The template with its alerts: saved row by row while the window is open, or, through the OpenPMS API, whole by Save.</summary>
		private readonly RxDefEdit _rxDefEdit;

		private void FormRxDefEdit_Load(object sender, System.EventArgs e) {
			textDrug.Text=_rxDef.Drug;
			textSig.Text=_rxDef.Sig;
			textDisp.Text=_rxDef.Disp;
			textRefills.Text=_rxDef.Refills;
			textNotes.Text=_rxDef.Notes;
			textPatInstruction.Text=_rxDef.PatientInstruction;
			checkControlled.Checked=_rxDef.IsControlled;
			if(PrefC.GetBool(PrefName.RxHasProc)) {
				checkProcRequired.Enabled=true;
				checkProcRequired.Checked=_rxDef.IsProcRequired;
			}
			FillAlerts();
			FillRxCui();
		}

		private void FillRxCui() {
			if(!CultureInfo.CurrentCulture.Name.EndsWith("US")) {//Not United States
				labelRxNorm.Visible=false;
				textRxCui.Visible=false;
				butRxNormSelect.Visible=false;
				return;
			}
			if(_rxDef.RxCui==0) {
				textRxCui.Text="";
			}
			else {
				textRxCui.Text=_rxDef.RxCui.ToString()+" - "+RxNorms.GetDescByRxCui(_rxDef.RxCui.ToString());
			}
		}

		private void FillAlerts(){
			_listRxAlerts=_rxDefEdit.GetAlerts();
			listAlerts.Items.Clear();
			List<AllergyDef> listAllergyDefs=AllergyDefs.GetMultAllergyDefs(_listRxAlerts.ConvertAll(x => x.AllergyDefNum));
			if(_listRxAlerts.Exists(x => x.MedicationNum>0)) {
				Medications.RefreshCache();
			}
			for(int i=0;i<_listRxAlerts.Count;i++) {
				listAlerts.Items.Add(GetAlertName(_listRxAlerts[i],listAllergyDefs));//one line for each, since the place in the list says which alert it is
			}
		}

		///<summary>The problem, allergy or medication of an alert, or that it is gone. Never blank.</summary>
		public static string GetAlertName(RxAlert rxAlert,List<AllergyDef> listAllergyDefs) {
			string name="";
			string textGone="(nothing chosen)";
			if(rxAlert.DiseaseDefNum>0) {
				name=DiseaseDefs.GetName(rxAlert.DiseaseDefNum);
				textGone="(problem deleted)";
			}
			else if(rxAlert.AllergyDefNum>0) {
				name=listAllergyDefs.Find(x => x.AllergyDefNum==rxAlert.AllergyDefNum)?.Description;
				textGone="(allergy deleted)";
			}
			else if(rxAlert.MedicationNum>0) {
				name=Medications.GetMedication(rxAlert.MedicationNum)?.MedName;
				textGone="(medication deleted)";
			}
			return string.IsNullOrWhiteSpace(name) ? Lan.g("FormRxDefEdit",textGone) : name;
		}

		private void listAlerts_DoubleClick(object sender,EventArgs e) {
			if(listAlerts.SelectedIndex==-1) {
				MsgBox.Show(this,"Select at least one Alert.");
				return;
			}
			using FormRxAlertEdit formRxAlertEdit=new FormRxAlertEdit(_listRxAlerts[listAlerts.SelectedIndex],_rxDef,_rxDefEdit);
			formRxAlertEdit.ShowDialog();
			FillAlerts();
		}

		private void butAddProblem_Click(object sender,EventArgs e) {
			using FormDiseaseDefs formDiseaseDefs=new FormDiseaseDefs();
			formDiseaseDefs.IsSelectionMode=true;
			formDiseaseDefs.IsMultiSelect=true;
			formDiseaseDefs.ShowDialog();
			if(formDiseaseDefs.DialogResult!=DialogResult.OK) {
				return;
			}
			for(int i=0;i<formDiseaseDefs.ListDiseaseDefsSelected.Count;i++) {
				RxAlert rxAlert=new RxAlert();
				rxAlert.DiseaseDefNum=formDiseaseDefs.ListDiseaseDefsSelected[i].DiseaseDefNum;
				_rxDefEdit.InsertAlert(rxAlert);
			}
			FillAlerts();
		}

		private void butAddMedication_Click(object sender,EventArgs e) {
			using FormMedications formMedications=new FormMedications();
			formMedications.IsSelectionMode=true;
			formMedications.ShowDialog();
			if(formMedications.DialogResult!=DialogResult.OK) {
				return;
			}
			RxAlert rxAlert=new RxAlert();
			rxAlert.MedicationNum=formMedications.SelectedMedicationNum;
			_rxDefEdit.InsertAlert(rxAlert);
			FillAlerts();
		}

		private void butAddAllergy_Click(object sender,EventArgs e) {
			using FormAllergySetup formAllergySetup=new FormAllergySetup();
			formAllergySetup.IsSelectionMode=true;
			formAllergySetup.ShowDialog();
			if(formAllergySetup.DialogResult!=DialogResult.OK) {
				return;
			}
			RxAlert rxAlert=new RxAlert();
			rxAlert.AllergyDefNum=formAllergySetup.AllergyDefNumSelected;
			_rxDefEdit.InsertAlert(rxAlert);
			FillAlerts();
		}

		private void butRxNormSelect_Click(object sender,EventArgs e) {
			using FormRxNorms formRxNorms=new FormRxNorms();
			formRxNorms.IsSelectionMode=true;
			formRxNorms.InitSearchCodeOrDescript=textDrug.Text;
			formRxNorms.ShowDialog();
			if(formRxNorms.DialogResult!=DialogResult.OK) {
				return;
			}
			_rxDef.RxCui=PIn.Long(formRxNorms.RxNormSelected.RxCui);
			FillRxCui();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this prescription template?")){
				return;
			}
			if(_rxDef.RxDefNum!=0 && !SetupListsL.TrySave(() => RxDefs.Delete(_rxDef))) {//0: a new one that nothing has saved
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			//RxCui is set when butRxNormSelect is clicked.
			if(CultureInfo.CurrentCulture.Name.EndsWith("US") && _rxDef.RxCui==0) {//United States
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Warning: RxNorm was not picked.  "
					+"RxNorm uniquely identifies drugs in the United States and helps you keep your medications organized.  "
					+"RxNorm is used to send information to and from eRx if you are using or plan to use eRx.\r\n"
					+"Click OK to continue without an RxNorm, or click Cancel to stay in this window."))
				{
					return;
				}
			}
			_rxDef.Drug=textDrug.Text;
			_rxDef.Sig=textSig.Text;
			_rxDef.Disp=textDisp.Text;
			_rxDef.Refills=textRefills.Text;
			_rxDef.Notes=textNotes.Text;
			_rxDef.IsControlled=checkControlled.Checked;
			_rxDef.IsProcRequired=checkProcRequired.Checked;
			_rxDef.PatientInstruction=textPatInstruction.Text;
			if(!SetupListsL.TrySave(_rxDefEdit.Save)) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void FormRxDefEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(DialogResult==DialogResult.OK){
				return;//close as normal
			}
			if(IsNew && !_rxDefEdit.IsInMemory){
				RxDefs.Delete(_rxDef);
			}
		}

	}
}
using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormDiseaseDefEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		public DiseaseDef DiseaseDefCur;
		///<summary>The security log message text for inserting/updating problems.  The messages will be written to the log after syncing changes.</summary>
		public string SecurityLogMsgText;
		private bool _isSheetField;
		///<summary>The codes picked in this window.  They go into DiseaseDefCur with Save, not before: it is the row of the list that opened this window.</summary>
		private string _icd9Code;
		private string _icd10Code;
		private string _snomedCode;

		///<summary></summary>
		public FormDiseaseDefEdit(DiseaseDef diseaseDef,bool isSheetField=false)
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<DiseaseDef>(textName,nameof(DiseaseDef.DiseaseName));
			Lan.F(this);
			DiseaseDefCur=diseaseDef;
			_isSheetField=isSheetField;
		}

		private void FormDiseaseDefEdit_Load(object sender,EventArgs e) {
			//Half filled, Save would show a hidden problem again.
			if(!TaskSideWindows.TryRead(this,FillWindow)) {
				DialogResult=DialogResult.Cancel;
			}
		}

		private void FillWindow() {
			_icd9Code=DiseaseDefCur.ICD9Code;
			_icd10Code=DiseaseDefCur.Icd10Code;
			_snomedCode=DiseaseDefCur.SnomedCode;
			textName.Text=DiseaseDefCur.DiseaseName;
			string icd9Description=ICD9s.GetCodeAndDescription(DiseaseDefCur.ICD9Code);
			textICD9.Text=icd9Description;
			if(icd9Description=="") {
				textICD9.Text=DiseaseDefCur.ICD9Code;
			}
			textIcd10.Text=DiseaseDefCur.Icd10Code;
			Icd10 icd10=Icd10s.GetByCode(DiseaseDefCur.Icd10Code);
			if(icd10!=null) {
				textIcd10.Text=icd10.Icd10Code+"-"+icd10.Description;
			}
			string snomedDescription=Snomeds.GetCodeAndDescription(DiseaseDefCur.SnomedCode);
			textSnomed.Text=snomedDescription;
			if(snomedDescription=="") {
				textSnomed.Text=DiseaseDefCur.SnomedCode;
			}
			checkIsHidden.Checked=DiseaseDefCur.IsHidden;
			if(!Security.IsAuthorized(EnumPermType.ProblemDefEdit)) {
				butSave.Enabled=false;
				butDelete.Enabled=false;
			}
			if(_isSheetField) {
				butDelete.Enabled=false;
			}
		}

		private void butSnomed_Click(object sender,EventArgs e) {
			using FormSnomeds formSnomeds=new FormSnomeds();
			formSnomeds.IsSelectionMode=true;
			formSnomeds.ShowDialog();
			if(formSnomeds.DialogResult!=DialogResult.OK) {
				return;
			}
			if(DiseaseDefs.ContainsSnomed(formSnomeds.SnomedSelected.SnomedCode,DiseaseDefCur.DiseaseDefNum)) {//DiseaseDefNum could be zero
				MsgBox.Show(this,"Snomed code already exists in the problems list.");
				return;
			}
			_snomedCode=formSnomeds.SnomedSelected.SnomedCode;
			string snomedDescription=Snomeds.GetCodeAndDescription(formSnomeds.SnomedSelected.SnomedCode);
			textSnomed.Text=snomedDescription;
			if(snomedDescription=="") {
				textSnomed.Text=formSnomeds.SnomedSelected.SnomedCode;
			}
		}

		private void butIcd9_Click(object sender,EventArgs e) {
			using FormIcd9s formIcd9s=new FormIcd9s();
			formIcd9s.IsSelectionMode=true;
			formIcd9s.ShowDialog();
			if(formIcd9s.DialogResult!=DialogResult.OK) {
				return;
			}
			if(DiseaseDefs.ContainsICD9(formIcd9s.ICD9Selected.ICD9Code,DiseaseDefCur.DiseaseDefNum)) {
				MsgBox.Show(this,"ICD-9 code already exists in the problems list.");
				return;
			}
			_icd9Code=formIcd9s.ICD9Selected.ICD9Code;
			string icd9Description=ICD9s.GetCodeAndDescription(formIcd9s.ICD9Selected.ICD9Code);
			textICD9.Text=icd9Description;
			if(icd9Description=="") {
				textICD9.Text=formIcd9s.ICD9Selected.ICD9Code;
			}
		}

		private void butIcd10_Click(object sender,EventArgs e) {
			using FormIcd10s formIcd10s=new FormIcd10s();
			formIcd10s.IsSelectionMode=true;
			formIcd10s.ShowDialog();
			if(formIcd10s.DialogResult!=DialogResult.OK) {
				return;
			}
			if(DiseaseDefs.ContainsIcd10(formIcd10s.Icd10Selected.Icd10Code,DiseaseDefCur.DiseaseDefNum)) {
				MsgBox.Show(this,"ICD-10 code already exists in the problems list.");
				return;
			}
			_icd10Code=formIcd10s.Icd10Selected.Icd10Code;
			textIcd10.Text=formIcd10s.Icd10Selected.Icd10Code+"-"+formIcd10s.Icd10Selected.Description;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(DiseaseDefs.IsDiseaseDefInUse(DiseaseDefCur.DiseaseDefNum)) {
				MsgBox.Show(this,"This problem def is currently in use and cannot be deleted.");
				return;
			}
			SecurityLogMsgText=DiseaseDefCur.DiseaseName+" "+Lan.g(this,"deleted.");
			DiseaseDefCur=null;//Flags this disease for removal in outside forms.
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textName.Text=="") {
				MsgBox.Show(this,"Not allowed to create a Disease Definition without a description.");
				return;
			}
			DiseaseDefCur.ICD9Code=_icd9Code;
			DiseaseDefCur.Icd10Code=_icd10Code;
			DiseaseDefCur.SnomedCode=_snomedCode;
			DiseaseDefCur.DiseaseName=textName.Text;
			DiseaseDefCur.IsHidden=checkIsHidden.Checked;
			//Possibly remove this part and let the sync take care of insert/update in FormDiseaseDefs.cs
			SecurityLogMsgText=DiseaseDefCur.DiseaseName;
			if(IsNew) {
				SecurityLogMsgText+=" added.";
			}
			//Cache invalidation done in FormDiseaseDefs.cs
			DialogResult=DialogResult.OK;
		}

	}
}
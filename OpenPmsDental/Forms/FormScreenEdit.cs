using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using Screen=OpenPmsDentalBusiness.Screen;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormScreenEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		public OpenPmsDentalBusiness.Screen ScreenCur;
		public ScreenGroup ScreenGroupCur;
		public ScreenPat ScreenPatCur;
		public bool IsDeleted;
		private bool _isValid;
		private readonly UI.PatientFieldBox _patientFieldBoxBirthdate;

		///<summary></summary>
		private OpenPmsDentalBusiness.Screen _screenOpened;

		public FormScreenEdit()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_patientFieldBoxBirthdate=new UI.PatientFieldBox(textBirthdate);
			_textLimits.Set<Screen>(textComments,nameof(Screen.Comments));
			Lan.F(this);
		}

		private void FormScreenEdit_Load(object sender, System.EventArgs e) {
			_screenOpened=ScreenCur.Copy();
			textScreenGroupOrder.Text=ScreenCur.ScreenGroupOrder.ToString();
			switch(ScreenCur.Gender){
				case PatientGender.Unknown:
					radioUnknown.Checked=true;
					break;
				case PatientGender.Male:
					radioM.Checked=true;
					break;
				case PatientGender.Female:
					radioF.Checked=true;
					break;
			}
			listRace.Items.Clear();
			listRace.Items.AddEnums<PatientRaceOld>();
			listRace.SetSelectedEnum(ScreenCur.RaceOld);
			comboGradeLevel.Items.Clear();
			comboGradeLevel.Items.AddList(Enum.GetNames(typeof(PatientGrade)));
			comboGradeLevel.SelectedIndex=(int)ScreenCur.GradeLevel;
			ArrayList items=new ArrayList();
			if(ScreenCur.Age==0) {
				textAge.Text="";
			}
			else {
				textAge.Text=ScreenCur.Age.ToString();
			}
			listUrgency.Items.Clear();
			listUrgency.Items.AddEnums<TreatmentUrgency>();
			listUrgency.SetSelectedEnum(ScreenCur.Urgency);
			SetCheckState(checkHasCaries,ScreenCur.HasCaries);
			SetCheckState(checkNeedsSealants,ScreenCur.NeedsSealants);
			SetCheckState(checkCariesExperience,ScreenCur.CariesExperience);
			SetCheckState(checkEarlyChildCaries,ScreenCur.EarlyChildCaries);
			SetCheckState(checkExistingSealants,ScreenCur.ExistingSealants);
			SetCheckState(checkMissingAllTeeth,ScreenCur.MissingAllTeeth);
			if(ScreenPatCur!=null) {
				//One that the OpenPMS API left out is there, and shows as its mask: an empty box would take another date in its place.
				_patientFieldBoxBirthdate.Set(OpenPmsDentalBusiness.Api.Rows.ApiLeftOut.IsNotKnown(ScreenCur,nameof(ScreenCur.Birthdate))
					? PatientFieldShown.BirthdateLeftOut(ScreenPatCur.PatNum,OpenPmsDentalBusiness.Api.PatientsArea.PatientImports.FieldViewPlace.ScreeningEdit)
					: PatientFieldShown.Birthdate(ScreenPatCur.PatNum,ScreenCur.Birthdate,OpenPmsDentalBusiness.Api.PatientsArea.PatientImports.FieldViewPlace.ScreeningEdit));
			}
			else if(ScreenCur.Birthdate.Year<1880) {
				textBirthdate.Text="";
			}
			else {//nobody's: the screening is anonymous
				textBirthdate.Text=ScreenCur.Birthdate.ToShortDateString();
			}
			textComments.Text=ScreenCur.Comments;
			if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				checkCariesExperience.Visible=false;
				checkEarlyChildCaries.Visible=false;
				checkExistingSealants.Visible=false;
				checkMissingAllTeeth.Visible=false;
				checkNeedsSealants.Visible=false;
				checkHasCaries.Visible=false;
				checkCariesExperience.CheckState=CheckState.Unchecked;
				checkEarlyChildCaries.CheckState=CheckState.Unchecked;
				checkExistingSealants.CheckState=CheckState.Unchecked;
				checkMissingAllTeeth.CheckState=CheckState.Unchecked;
				checkNeedsSealants.CheckState=CheckState.Unchecked;
				checkHasCaries.CheckState=CheckState.Unchecked;
			}
			if(ScreenPatCur==null) {
				textName.Text="Anonymous";
				ScreenCur.ScreenPatNum=0;
			}
			else {
				textName.Text=Patients.GetPat(ScreenPatCur.PatNum).GetNameLF();
				ScreenCur.ScreenPatNum=ScreenPatCur.ScreenPatNum;
			}
			_isValid=true;
		}

		private void SetCheckState(UI.CheckBox checkBox,YN state){
			switch(state){
				case YN.Unknown:
					checkBox.CheckState=CheckState.Indeterminate;
					break;
				case YN.Yes:
					checkBox.CheckState=CheckState.Checked;
					break;
				case YN.No:
					checkBox.CheckState=CheckState.Unchecked;
					break;
			}
		}

		private void textScreenGroupOrder_Validating(object sender,System.ComponentModel.CancelEventArgs e){
			try{
				Convert.ToInt32(textScreenGroupOrder.Text);
			}
			catch{
				MessageBox.Show("Order invalid.");
				_isValid=false;
				e.Cancel=true;
			}
		}

		private void textAge_Validating(object sender, System.ComponentModel.CancelEventArgs e) {
			if(textAge.Text=="")
				return;
			if(textAge.Text=="0"){
				textAge.Text="";
				return;
			}
			try{
				Convert.ToInt32(textAge.Text);
			}
			catch{
				MessageBox.Show("Age invalid.");
				_isValid=false;
				e.Cancel=true;
			}
		}

		private void updownAgeArrows_MouseDown(object sender, System.Windows.Forms.MouseEventArgs e) {
			//this is necessary because Microsoft's updown control is too buggy to be useful
			int currentValue=0;
			try{
				currentValue=PIn.Int(textAge.Text);
			}
			catch{
				return;
			}
			if(e.Y<8){//up
				textAge.Text=(currentValue+1).ToString();
			}
			else{//down
				if(textAge.Text=="") {
					return;
				}
				if(textAge.Text=="1"){
					textAge.Text="";
					return;
				}
				textAge.Text=(currentValue-1).ToString();
			}
		}

		private void textBirthdate_Validating(object sender, System.ComponentModel.CancelEventArgs e) {
			if(textBirthdate.Text=="" || _patientFieldBoxBirthdate.IsHidden) {
				return;
			}
			try{
				DateTime.Parse(textBirthdate.Text);
			}
			catch{
				MessageBox.Show("Birthdate invalid.");
				_isValid=false;
				e.Cancel=true;
			}
		}

		///<summary>Used by all 6 checkboxes to customize order of 3-state checking.</summary>
		private void checkBox_Click(object sender, System.EventArgs e) {
			switch(((UI.CheckBox)sender).CheckState){
				case CheckState.Indeterminate:
					((UI.CheckBox)sender).CheckState=CheckState.Unchecked;
					break;
				case CheckState.Checked:
					((UI.CheckBox)sender).CheckState=CheckState.Indeterminate;
					break;
				case CheckState.Unchecked:
					((UI.CheckBox)sender).CheckState=CheckState.Checked;
					break;
			}
		}

		private YN GetCheckState(UI.CheckBox checkBox){
			switch(checkBox.CheckState){
				case CheckState.Indeterminate:
					return YN.Unknown;
				case CheckState.Checked:
					return YN.Yes;
				case CheckState.Unchecked:
					return YN.No;
			}
			return YN.Unknown;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew) {//nothing is saved yet, so there is nothing to delete
				DialogResult=DialogResult.Cancel;
				if(ScreenPatCur!=null) {
					ScreenPatCur.PatScreenPerm=PatScreenPerm.Unknown;
				}
				IsDeleted=true;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Are you sure you want to delete this screening?")){
				return;
			}
			if(!SetupListsL.TrySave(() => Screens.Delete(ScreenCur))) {
				return;
			}
			if(ScreenPatCur!=null) {
				ScreenPatCur.PatScreenPerm=PatScreenPerm.Unknown;
			}
			IsDeleted=true;
			DialogResult=DialogResult.Cancel;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			//the first 6 fields are handled when the ScreenGroup is saved.
			if(!_isValid) {//If validation failed and they still want to continue, do Cancel instead.
				DialogResult=DialogResult.Cancel;
				return;
			}
			ScreenCur.ScreenPatNum=ScreenPatCur?.ScreenPatNum??0;
			ScreenCur.ScreenGroupOrder=PIn.Int(textScreenGroupOrder.Text);
			ScreenCur.ScreenGroupNum=ScreenGroupCur.ScreenGroupNum;
			if(radioUnknown.Checked) {
				ScreenCur.Gender=PatientGender.Unknown;
			}
			else if(radioM.Checked) {
				ScreenCur.Gender=PatientGender.Male;
			}
			else if(radioF.Checked) {
				ScreenCur.Gender=PatientGender.Female;
			}
			ScreenCur.RaceOld=listRace.GetSelected<PatientRaceOld>();
			ScreenCur.GradeLevel=(PatientGrade)comboGradeLevel.SelectedIndex;
			string textBirth=_patientFieldBoxBirthdate.IsHidden ? _patientFieldBoxBirthdate.PatientFieldShown.TextFull : textBirthdate.Text;//never the mask
			if(textBirth!="" && textAge.Text=="") {//Birthdate is present but age isn't entered, calculate it.
				ScreenCur.Age=PIn.Byte(Patients.DateToAge(PIn.DateT(textBirth)).ToString());
			}
			else if(textAge.Text!="") {//Age was manually entered, use it.
				ScreenCur.Age=PIn.Byte(textAge.Text);
			}
			else {//No age information was entered at all.
				ScreenCur.Age=0;
			}
			ScreenCur.Urgency=listUrgency.GetSelected<TreatmentUrgency>();
			ScreenCur.HasCaries=GetCheckState(checkHasCaries);
			ScreenCur.NeedsSealants=GetCheckState(checkNeedsSealants);
			ScreenCur.CariesExperience=GetCheckState(checkCariesExperience);
			ScreenCur.EarlyChildCaries=GetCheckState(checkEarlyChildCaries);
			ScreenCur.ExistingSealants=GetCheckState(checkExistingSealants);
			ScreenCur.MissingAllTeeth=GetCheckState(checkMissingAllTeeth);
			ScreenCur.Birthdate=PIn.Date(textBirth);//"" is OK
			ScreenCur.Comments=textComments.Text;
			if(!SetupListsL.TrySave(() => {
				if(IsNew) {
					Screens.Insert(ScreenCur);
				}
				else {
					Screens.Update(ScreenCur,_screenOpened);
				}
			},ScreenCur,_screenOpened))//refused, the group's list has it as it is stored
			{
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}
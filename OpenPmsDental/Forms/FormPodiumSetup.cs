using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ProgramLinks;
using System.Linq;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	///<summary>OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5): the OpenPMS API sends the invitations. The integration name Podium issued the
	///practice is a property here (required, no default, never Open Dental's); the API token goes to the API (setSystemProgramLinkCredentials) and is
	///shown only as set or not set. The computer name and "use service" are gone.</summary>
	public partial class FormPodiumSetup:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private Program _program;
		private ProgramProperty _programPropertyIntegrationName;
		//list is used to store changes for each clinic to be updated or inserted when saving to DB.
		private List<ProgramProperty> _listProgramPropertiesChanged;
		///<summary>The program link as the API served it when the window opened; null until read, or when it could not be.</summary>
		private SystemProgramLink _systemProgramLink;
		private ProgramProperty _programPropertyApptSetCompleteMins;
		private ProgramProperty _programPropertyApptTimeArrivedMins;
		private ProgramProperty _programPropertyApptTimeDismissedMins;
		private ProgramProperty _programPropertyNewPatTriggerType;
		private ProgramProperty _programPropertyExistingPatTriggerType;
		private ProgramProperty _programPropertyShowCommlogsInChartAndAccount;
		private ReviewInvitationTrigger _reviewInvitationTriggerExistingPat;
		private ReviewInvitationTrigger _reviewInvitationTriggerNewPat;
		private bool _hasProgramPropertyChanged;
		private List<ProgramProperty> _listProgramProperties;
		///<summary>Can be 0 for "Headquarters" or non clinic users.</summary>
		private long _clinicNum;

		public FormPodiumSetup() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<ProgramProperty>(textLocationID,nameof(ProgramProperty.PropertyValue));
			Lan.F(this);
		}

		private void FormPodiumSetup_Load(object sender,EventArgs e) {
			if(PrefC.HasClinicsEnabled) {//Using clinics
				if(Security.CurUser.ClinicIsRestricted) {
					if(checkEnabled.Checked) {
						checkEnabled.Enabled=false;
					}
				}
				comboClinic.ClinicNumSelected=Clinics.ClinicNum;
				_clinicNum=comboClinic.ClinicNumSelected;
			}
			else {//clinics are not enabled, use ClinicNum 0 to indicate 'Headquarters' or practice level program properties
				_clinicNum=0;
			}
			_program=Programs.GetCur(ProgramName.Podium);
			if(_program==null) {
				MsgBox.Show(this,"The Podium bridge is missing from the database.");//should never happen
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(Podium.EnsureIntegrationNameRow(_program.ProgramNum)) {
				SetupListsL.SetInvalid(InvalidType.Programs);
			}
			List<long> listUserClinicNums;
			long clinicNum=0;
			if(Security.CurUser.ClinicIsRestricted) {//user is clinic restricted and shouldn't have access to HQ
					listUserClinicNums=Clinics.GetForUserod(Security.CurUser).Select(x => x.ClinicNum).ToList();
			}
			else {
					listUserClinicNums=Clinics.GetForUserod(Security.CurUser,true).Select(x => x.ClinicNum).ToList();
			}
			if(!comboClinic.IsUnassignedSelected) {
					clinicNum=comboClinic.ClinicNumSelected;
			}
			_listProgramProperties=ProgramProperties.GetListForProgramAndClinicWithDefault(_program.ProgramNum,clinicNum);
			_programPropertyApptSetCompleteMins=_listProgramProperties.Find(x => x.PropertyDesc==Podium.PropertyDescs.ApptSetCompletedMinutes);
			_programPropertyApptTimeArrivedMins=_listProgramProperties.Find(x => x.PropertyDesc==Podium.PropertyDescs.ApptTimeArrivedMinutes);
			_programPropertyApptTimeDismissedMins=_listProgramProperties.Find(x => x.PropertyDesc==Podium.PropertyDescs.ApptTimeDismissedMinutes);
			_programPropertyIntegrationName=ProgramProperties.GetForProgram(_program.ProgramNum)
				.Find(x => x.PropertyDesc==Podium.PropertyDescs.IntegrationName && x.ClinicNum==0);
			List<ProgramProperty> listProgramPropertiesLocationID=ProgramProperties.GetForProgram(_program.ProgramNum).FindAll(x => x.PropertyDesc==Podium.PropertyDescs.LocationID);
			_listProgramPropertiesChanged=new List<ProgramProperty>();
			for(int i=0;i<listProgramPropertiesLocationID.Count;i++) {//If clinics is off, this will only grab the program property with a 0 clinic num (_listUserClinicNums will only have 0).
				if(_listProgramPropertiesChanged.Exists(x => x.ClinicNum==listProgramPropertiesLocationID[i].ClinicNum)
					|| !listUserClinicNums.Contains(listProgramPropertiesLocationID[i].ClinicNum)) {
					continue;
				}
				_listProgramPropertiesChanged.Add(listProgramPropertiesLocationID[i]);
			}
			_programPropertyNewPatTriggerType=_listProgramProperties.Find(x => x.PropertyDesc==Podium.PropertyDescs.NewPatientTriggerType);
			_programPropertyExistingPatTriggerType=_listProgramProperties.Find(x => x.PropertyDesc==Podium.PropertyDescs.ExistingPatientTriggerType);
			_programPropertyShowCommlogsInChartAndAccount=_listProgramProperties.Find(x => x.PropertyDesc==Podium.PropertyDescs.ShowCommlogsInChartAndAccount);
			if(_programPropertyApptSetCompleteMins==null
				|| _programPropertyApptTimeArrivedMins==null
				|| _programPropertyApptTimeDismissedMins==null
				|| _programPropertyIntegrationName==null
				|| _programPropertyNewPatTriggerType==null
				|| _programPropertyExistingPatTriggerType==null
				|| _programPropertyShowCommlogsInChartAndAccount==null)
			{
				MsgBox.Show(this,"You are missing a program property for Podium.  Please contact support to resolve this issue.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			FillForm();
		}

		///<summary>OS-VENDOR: whether the API token is set, read from the API once the window shows (never the token itself).</summary>
		private async void FormPodiumSetup_Shown(object sender,EventArgs e) {
			try {
				if(_program==null) {
					return;
				}
				(SystemProgramLink link,string error)=await ProgramLinksL.ReadLinkAsync(ProgramLinksClient.PartPodium,_program.ProgramNum);
				if(IsDisposed) {
					return;
				}
				_systemProgramLink=link;
				FillTokenState(error);
			}
			catch(Exception ex) {
				ApiLog.Write("Podium Setup: the program link could not be read: "+ex.GetType().Name);
				labelAPITokenState.Text=Lan.g(this,"Unknown");
			}
		}

		///<summary>The token's state beside its box; "Unknown" when the API could not be read (the reason is logged; Save tells it again).</summary>
		private void FillTokenState(string error) {
			if(_systemProgramLink==null) {
				labelAPITokenState.Text=Lan.g(this,"Unknown");
				return;
			}
			labelAPITokenState.Text=ProgramLinkRules.GetCredentialStateText(_systemProgramLink,ProgramLinksClient.CredentialPodiumApiToken,0);
		}

		private void comboClinic_SelectionChangeCommitted(object sender,EventArgs e) {
			SaveClinicCurProgramPropertiesToList();
			_clinicNum=comboClinic.ClinicNumSelected;
			//This will either display the HQ value, or the clinic specific value.
			ProgramProperty programProperty=_listProgramPropertiesChanged.Find(x => x.ClinicNum==_clinicNum);
			if(programProperty==null){
				textLocationID.Text=GetLocationIdHq();//Default to showing the HQ value when filling info for a clinic with no program property.
				return;
			}
			textLocationID.Text=programProperty.PropertyValue;
		}
		
		///<summary>The practice's location ID. The list in memory has it only for a user who may change it; another user still sees it as the start of a
		///clinic that has none of its own.</summary>
		private string GetLocationIdHq() {
			ProgramProperty programProperty=_listProgramPropertiesChanged.Find(x => x.ClinicNum==0)
				??ProgramProperties.GetForProgram(_program.ProgramNum).Find(x => x.ClinicNum==0 && x.PropertyDesc==Podium.PropertyDescs.LocationID);
			return programProperty?.PropertyValue??"";
		}

		///<summary>Updates the in memory _listProgramPropertiesChanged with any changes made to the current locationID for each clinic before showing the next one.</summary>
		private void SaveClinicCurProgramPropertiesToList() {
			ProgramProperty programProperty;//Reused throughout method for different purposes
			//First check if Headquarters (default) is selected.
			if(_clinicNum==0) {
				//Headquarters is selected so only update the location ID (might have changed) on all other location ID properties that match the "old" location ID of HQ.
				programProperty=_listProgramPropertiesChanged.Find(x => x.ClinicNum==_clinicNum);
				if(programProperty==null) {//should never happen, just in case
					return;
				}
				//Get the location ID so that we correctly update all program properties with a matching location ID.
				string locationIdOld=programProperty.PropertyValue;
				for(int i=0;i<_listProgramPropertiesChanged.Count;i++) {
					if(_listProgramPropertiesChanged[i].PropertyValue==locationIdOld) {
						_listProgramPropertiesChanged[i].PropertyValue=textLocationID.Text;
					}
				}
				return;//No other clinic specific changes could have been made, we need to return.
			}
			//Update or Insert clinic specific properties into memory
			ProgramProperty programPropertyLocationID=new ProgramProperty();
			programProperty=_listProgramPropertiesChanged.Find(x => x.ClinicNum==_clinicNum);
			if(textLocationID.Text=="" && GetLocationIdHq()=="" && (programProperty==null || programProperty.ProgramPropertyNum==0)) {
				_listProgramPropertiesChanged.Remove(programProperty);//Nothing was known for this clinic, and nothing is: no empty ID of its own.
				return;
			}
			if(programProperty==null) {//Get default programproperty from db.
				programPropertyLocationID=ProgramProperties.GetListForProgramAndClinicWithDefault(_program.ProgramNum,_clinicNum)
					.FirstOrDefault(x => x.PropertyDesc==Podium.PropertyDescs.LocationID)
					??new ProgramProperty { ProgramNum=_program.ProgramNum,PropertyDesc=Podium.PropertyDescs.LocationID,PropertyValue="",ComputerName="" };//the practice has no row either
			}
			else {
				programPropertyLocationID=programProperty;//Override the database's property with what is in memory.
			}
			if(programPropertyLocationID.ClinicNum==0) {//No program property for current clinic, since _clinicNumCur!=0
				ProgramProperty programPropertyLocationIDNew=programPropertyLocationID.Copy();
				programPropertyLocationIDNew.ProgramPropertyNum=0;
				programPropertyLocationIDNew.ClinicNum=_clinicNum;
				programPropertyLocationIDNew.PropertyValue=textLocationID.Text;
				if(!_listProgramPropertiesChanged.Exists(x => x.ClinicNum==_clinicNum)) {//Should always happen
					_listProgramPropertiesChanged.Add(programPropertyLocationIDNew);
				}
				return;
			}
			int index;
			//At this point we know that the clinicnum isn't 0 and the database has a property for that clinicnum.
			if(_listProgramPropertiesChanged.Exists(x => x.ClinicNum==_clinicNum)) {//Should always happen
				programPropertyLocationID.PropertyValue=textLocationID.Text;
				index=_listProgramPropertiesChanged.FindIndex(x => x.ClinicNum==_clinicNum);
				_listProgramPropertiesChanged[index]=programPropertyLocationID;
			}
			else {
				_listProgramPropertiesChanged.Add(programPropertyLocationID);
			}
		}

		private void FillForm() {
			if(_listProgramPropertiesChanged.Count==0) {
				MsgBox.Show(this,"User can't be clinic restricted.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			checkShowCommlogsInChart.Checked=PIn.Bool(_programPropertyShowCommlogsInChartAndAccount.PropertyValue);
			checkEnabled.Checked=_program.Enabled;
			textApptSetComplete.Text=PrefC.GetDoubleText(_programPropertyApptSetCompleteMins.PropertyValue);
			textApptTimeArrived.Text=PrefC.GetDoubleText(_programPropertyApptTimeArrivedMins.PropertyValue);
			textApptTimeDismissed.Text=PrefC.GetDoubleText(_programPropertyApptTimeDismissedMins.PropertyValue);
			textIntegrationName.Text=ProgramLinkRules.GetIdentifierShown(_programPropertyIntegrationName.PropertyValue,isPodium:true);
			textAPIToken.Text="";//Write-only: the token is the API's; a typed one is sent on Save.
			ProgramProperty programProperty=_listProgramPropertiesChanged.Find(x => x.ClinicNum==_clinicNum);
			if(programProperty==null) {
				textLocationID.Text=GetLocationIdHq();//Default to showing the HQ value when filling info for a clinic with no program property.
			}
			else {
				textLocationID.Text=programProperty.PropertyValue;
			}
			_reviewInvitationTriggerExistingPat=PIn.Enum<ReviewInvitationTrigger>(_programPropertyExistingPatTriggerType.PropertyValue);
			_reviewInvitationTriggerNewPat=PIn.Enum<ReviewInvitationTrigger>(_programPropertyNewPatTriggerType.PropertyValue);
			switch(_reviewInvitationTriggerExistingPat) {
				case ReviewInvitationTrigger.AppointmentCompleted:
					radioSetCompleteExistingPat.Checked=true;
					break;
				case ReviewInvitationTrigger.AppointmentTimeArrived:
					radioTimeArrivedExistingPat.Checked=true;
					break;
				case ReviewInvitationTrigger.AppointmentTimeDismissed:
					radioTimeDismissedExistingPat.Checked=true;
					break;
			}
			switch(_reviewInvitationTriggerNewPat) {
				case ReviewInvitationTrigger.AppointmentCompleted:
					radioSetCompleteNewPat.Checked=true;
					break;
				case ReviewInvitationTrigger.AppointmentTimeArrived:
					radioTimeArrivedNewPat.Checked=true;
					break;
				case ReviewInvitationTrigger.AppointmentTimeDismissed:
					radioTimeDismissedNewPat.Checked=true;
					break;
			}
			if(_programPropertyApptSetCompleteMins==null
				|| _programPropertyApptTimeArrivedMins==null
				|| _programPropertyApptTimeDismissedMins==null
				|| _programPropertyIntegrationName==null
				|| _programPropertyNewPatTriggerType==null
				|| _programPropertyExistingPatTriggerType==null
				|| _programPropertyShowCommlogsInChartAndAccount==null) 
			{
				MsgBox.Show(this,"You are missing a program property from the database.  Please call support to resolve this issue.");
				DialogResult=DialogResult.Cancel;
				return;
			}
		}

		private void RadioButton_CheckChanged(object sender,EventArgs e) {
			if(sender.GetType()!=typeof(RadioButton)) {
				return;
			}
			RadioButton radioButton=(RadioButton)sender;
			if(!radioButton.Checked) {
				return;
			}
			switch(radioButton.Name) {
				case "radioSetCompleteExistingPat":
					_reviewInvitationTriggerExistingPat=ReviewInvitationTrigger.AppointmentCompleted;
					break;
				case "radioTimeArrivedExistingPat":
					_reviewInvitationTriggerExistingPat=ReviewInvitationTrigger.AppointmentTimeArrived;
					break;
				case "radioTimeDismissedExistingPat":
					_reviewInvitationTriggerExistingPat=ReviewInvitationTrigger.AppointmentTimeDismissed;
					break;
				case "radioSetCompleteNewPat":
					_reviewInvitationTriggerNewPat=ReviewInvitationTrigger.AppointmentCompleted;
					break;
				case "radioTimeArrivedNewPat":
					_reviewInvitationTriggerNewPat=ReviewInvitationTrigger.AppointmentTimeArrived;
					break;
				case "radioTimeDismissedNewPat":
					_reviewInvitationTriggerNewPat=ReviewInvitationTrigger.AppointmentTimeDismissed;
					break;
				default:
					throw new Exception("Unknown Radio Button Name");
			}
		}

		private void SaveProgram() {
			SaveClinicCurProgramPropertiesToList();
			_program.Enabled=checkEnabled.Checked;
			UpdateProgramProperty(_programPropertyShowCommlogsInChartAndAccount,POut.Bool(checkShowCommlogsInChart.Checked));
			UpdateProgramProperty(_programPropertyApptSetCompleteMins,PrefC.ToStoredDouble(textApptSetComplete.Text));
			UpdateProgramProperty(_programPropertyApptTimeArrivedMins,PrefC.ToStoredDouble(textApptTimeArrived.Text));
			UpdateProgramProperty(_programPropertyApptTimeDismissedMins,PrefC.ToStoredDouble(textApptTimeDismissed.Text));
			UpdateProgramProperty(_programPropertyIntegrationName,textIntegrationName.Text.Trim());
			UpdateProgramProperty(_programPropertyNewPatTriggerType,POut.Int((int)_reviewInvitationTriggerNewPat));
			UpdateProgramProperty(_programPropertyExistingPatTriggerType,POut.Int((int)_reviewInvitationTriggerExistingPat));
			UpsertProgramPropertiesForClinics();
			Programs.Update(_program);
		}

		private void UpdateProgramProperty(ProgramProperty programPropertyFromDb,string newpropertyValue) {
			if(programPropertyFromDb.PropertyValue==newpropertyValue) {
				return;
			}
			programPropertyFromDb.PropertyValue=newpropertyValue;
			ProgramProperties.Update(programPropertyFromDb);
			_hasProgramPropertyChanged=true;
		}

		private void UpsertProgramPropertiesForClinics() {
			List<ProgramProperty> listProgramPropertyLocationIDsFromDb=ProgramProperties.GetForProgram(_program.ProgramNum).FindAll(x => x.PropertyDesc==Podium.PropertyDescs.LocationID);
			for(int i=0;i<_listProgramPropertiesChanged.Count;i++) {
				if(listProgramPropertyLocationIDsFromDb.Exists(x => x.ProgramPropertyNum == _listProgramPropertiesChanged[i].ProgramPropertyNum)) {
					UpdateProgramProperty(listProgramPropertyLocationIDsFromDb[listProgramPropertyLocationIDsFromDb.FindIndex(x => x.ProgramPropertyNum == _listProgramPropertiesChanged[i].ProgramPropertyNum)],_listProgramPropertiesChanged[i].PropertyValue);//ppCur.PropertyValue will match textLocationID.Text
					continue;
				}
				ProgramProperties.Insert(_listProgramPropertiesChanged[i]);//Program property for that clinicnum didn't exist, so insert it into the db.
				_hasProgramPropertyChanged=true;
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!textApptSetComplete.IsValid()
				|| !textApptTimeArrived.IsValid()
				|| !textApptTimeDismissed.IsValid()) 
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			//OS-VENDOR: the practice's own integration name, required to enable (blank or Open Dental's is refused); a disabled link may keep it blank.
			string problem=ProgramLinkRules.GetPodiumIntegrationNameProblem(textIntegrationName.Text);
			if(problem!="" && (checkEnabled.Checked || textIntegrationName.Text.Trim()!="")) {
				MsgBox.Show(this,problem);
				return;
			}
			if(!SetupListsL.TrySaveProgramLink(_program,SaveProgram)) {
				return;
			}
			if(_hasProgramPropertyChanged || SetupListsApi.IsOn()) {
				SetupListsL.SetInvalid(InvalidType.Programs);
			}
			//OS-VENDOR: a typed token goes to the API, never into the database. On a refusal the window stays open with the token typed.
			if(textAPIToken.Text!="") {
				Dictionary<string,string> dictValues=new Dictionary<string,string> { { ProgramLinksClient.CredentialPodiumApiToken,textAPIToken.Text } };
				if(!ProgramLinksL.TryRun(Lan.g(this,"Sending the API token to the OpenPMS API..."),"Sending Podium's API token",
					x => x.SetCredentials(ProgramLinksClient.PartPodium,_program.ProgramNum,0,ProgramLinkRules.GetCredentialsToSend(dictValues))))
				{
					return;
				}
				textAPIToken.Text="";
			}
			DialogResult=DialogResult.OK;
		}

	}
}
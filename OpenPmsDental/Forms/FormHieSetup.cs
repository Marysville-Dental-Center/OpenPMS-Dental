using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDental {
	//OS-DATA (docs/specs/od-service-jobs-api.md, section 4): the OpenPMS API's HieExport jobs write the CCDs (one job per setting here), so the
	//export folder is checked by the API (checkHieExportFolder) at Save, not on this computer, and a line under the time says what the API does
	//with the setting shown and its job's last run.
	public partial class FormHieSetup:FormODBase {
		private long _clinicNumPreviouslySelected;
		private List<HieClinic> _listHieClinics;
		///<summary>As they were opened.</summary>
		private List<HieClinic> _listHieClinicsOld;
		///<summary>OS-DATA: this computer has an OpenPMS API address.</summary>
		private bool _hasApiAddress;
		///<summary>OS-DATA: the API's HIE export jobs, read off the UI thread at load; null while reading.</summary>
		private DataJobsRead _dataJobsRead;
		///<summary>OS-DATA: Save is asking the API about the folders.</summary>
		private bool _isSaving;

		public FormHieSetup() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormHieSetup_Load(object sender,EventArgs e) {
			_listHieClinics=HieClinics.Refresh();
			_listHieClinicsOld=_listHieClinics.Select(x => SetupListsL.Copy(x)).ToList();
			AddNeededHieClinic(0);
			if(PrefC.HasClinicsEnabled) {
				comboClinic.ClinicNumSelected=0;
				_clinicNumPreviouslySelected=comboClinic.ClinicNumSelected;
			}
			_hasApiAddress=ApiConnection.GetAddress()!=null;
			FillUIFromFields();
			HieExport_Read();
		}

		private void AddNeededHieClinic(long clinicNum) {
			if(!_listHieClinics.Any(x => x.ClinicNum==clinicNum)) {
				HieClinic hieClinicHQ=_listHieClinics.FirstOrDefault(x => x.ClinicNum==0);
				if(hieClinicHQ==null) {
					//Default HQ Time of day export to 9pm and enabled
					hieClinicHQ=new HieClinic(clinicNum,TimeSpan.FromHours(21),isEnabled:true);
				}
				//Default new HIE clinics to the HQ values.
				_listHieClinics.Add(new HieClinic(clinicNum,hieClinicHQ.TimeOfDayExportCCD,
					isEnabled:true,carrierFlags:hieClinicHQ.SupportedCarrierFlags,pathExportCCD:hieClinicHQ.PathExportCCD));
			}
		}

		private void FillUIFromFields() {
			HieClinic hieClinic=_listHieClinics.FirstOrDefault(x => x.ClinicNum==comboClinic.ClinicNumSelected);
			checkEnabled.Checked=hieClinic.IsEnabled;
			checkMedicaidOnly.Checked=hieClinic.SupportedCarrierFlags.HasFlag(HieCarrierFlags.Medicaid);
			textExportPath.Text=hieClinic.PathExportCCD;
			dateTimeOfExportCCD.Value=DateTime.Today+hieClinic.TimeOfDayExportCCD;
			ShowApiLine();
		}

		///<summary>OS-DATA: the line under the time for the setting shown (its Enabled box as it is now) and what was read.</summary>
		private void ShowApiLine() {
			HieClinic hieClinic=_listHieClinics.FirstOrDefault(x => x.ClinicNum==comboClinic.ClinicNumSelected);
			labelApiExport.Text=DataJobs.GetHieText(checkEnabled.Checked,hieClinic?.HieClinicNum??0,_hasApiAddress,_dataJobsRead);
		}

		///<summary>OS-DATA: with an API address, reads the API's HIE export jobs off the UI thread; the window is usable meanwhile.</summary>
		private void HieExport_Read() {
			if(!_hasApiAddress) {
				return;
			}
			//The permissions are read here, on the UI thread: listing the jobs needs Workflow Setup.
			bool isWorkflowSetup=Security.IsAuthorized(EnumPermType.WorkflowSetup,true);
			bool isSecurityAdmin=Security.IsAuthorized(EnumPermType.SecurityAdmin,true);
			Func<EnumPermType,bool> funcIsAuthorized=x => (x==EnumPermType.WorkflowSetup && isWorkflowSetup) || (x==EnumPermType.SecurityAdmin && isSecurityAdmin);
			System.Threading.Tasks.Task.Run(() => DataJobs.Read(DataJobs.JobTypeHieExport,DataJobs.FeatureHieExport,ApiConnection.GetSession,
				ApiConnection.GetCapabilities,funcIsAuthorized)).ContinueWith(task => {
				if(task.IsFaulted) {
					ApiLog.Write("OS-DATA: HIE Setup could not read the OpenPMS API: "+task.Exception?.GetBaseException().GetType().Name);
				}
				DataJobsRead dataJobsRead=task.IsFaulted ? new DataJobsRead() : task.Result;
				if(IsDisposed || !IsHandleCreated) {
					return;
				}
				try {
					BeginInvoke(() => {
						if(IsDisposed) {
							return;
						}
						_dataJobsRead=dataJobsRead;
						ShowApiLine();
					});
				}
				catch(InvalidOperationException ex) {
					ApiLog.Write("OS-DATA: HIE Setup closed before the OpenPMS API answered: "+ex.GetType().Name);
				}
			},System.Threading.Tasks.TaskScheduler.Default);
		}

		///<summary>Updates the hieclinic values with the values on the form. Validation should happen before calling this method.</summary>
		private void FillFieldsFromUI(long clinicNum) {
			_listHieClinics.FindAll(x => x.ClinicNum==clinicNum)
				.ForEach(x => x.IsEnabled=checkEnabled.Checked);
			_listHieClinics.FindAll(x => x.ClinicNum==clinicNum)
				.ForEach(x => x.PathExportCCD=textExportPath.Text); ;
			_listHieClinics.FindAll(x => x.ClinicNum==clinicNum)
				.ForEach(x => x.TimeOfDayExportCCD=dateTimeOfExportCCD.Value.TimeOfDay);
			HieCarrierFlags hieCarrierFlagSelected=HieCarrierFlags.AllCarriers;
			if(checkMedicaidOnly.Checked) {
				hieCarrierFlagSelected|=HieCarrierFlags.Medicaid;
			}
			_listHieClinics.FindAll(x => x.ClinicNum==clinicNum)
				.ForEach(x => x.SupportedCarrierFlags=hieCarrierFlagSelected);
		}

		///<summary>An enabled setting needs a folder. Whether the OpenPMS API can write into it is asked at Save (OS-DATA): the folder is on a share the
		///API's server reaches, not necessarily on this computer.</summary>
		private bool IsValid() {
			if(!checkEnabled.Checked) {//Disabled
				return true;
			}
			//Hieclinic is enabled
			if(string.IsNullOrEmpty(textExportPath.Text)) {
				MsgBox.Show(this,$"{labelExportPath.Text} cannot be blank.");
				return false;
			}
			return true;
		}

		private void butBrowse_Click(object sender,EventArgs e) {
			folderBrowserDialog.SelectedPath=textExportPath.Text;
			if(folderBrowserDialog.ShowDialog()==DialogResult.OK) {
				textExportPath.Text=folderBrowserDialog.SelectedPath;
			}
		}

		private void checkEnabled_Click(object sender,EventArgs e) {
			ShowApiLine();
		}

		private void comboClinic_SelectionChangeCommitted(object sender,EventArgs e) {
			if(comboClinic.ClinicNumSelected==_clinicNumPreviouslySelected) {
				return;
			}
			if(!IsValid()) {
				comboClinic.ClinicNumSelected=_clinicNumPreviouslySelected;
				return;
			}
			FillFieldsFromUI(_clinicNumPreviouslySelected);
			_clinicNumPreviouslySelected=comboClinic.ClinicNumSelected;
			AddNeededHieClinic(comboClinic.ClinicNumSelected);
			FillUIFromFields();
		}

		///<summary>OS-DATA: the folders of the enabled settings are checked by the OpenPMS API off the UI thread; a folder it cannot use, or an API it
		///cannot reach, is said and the user decides whether to save anyway.</summary>
		private async void butSave_Click(object sender,EventArgs e) {
			if(_isSaving) {
				return;
			}
			try {
				if(!IsValid()) {
					return;
				}
				FillFieldsFromUI(comboClinic.ClinicNumSelected);
				bool hasClinics=PrefC.HasClinicsEnabled;
				List<HieFolderToCheck> listHieFolderToChecks=_listHieClinics.Where(x => x.IsEnabled && !string.IsNullOrWhiteSpace(x.PathExportCCD))
					.Select(x => new HieFolderToCheck { ClinicName=GetClinicName(x.ClinicNum,hasClinics),PathExportCCD=x.PathExportCCD }).ToList();
				bool hasApiAddress=_hasApiAddress;
				_isSaving=true;
				butSave.Enabled=false;
				Cursor=Cursors.WaitCursor;
				HieFolderCheckResult hieFolderCheckResult=await System.Threading.Tasks.Task.Run(() => DataJobs.CheckFolders(listHieFolderToChecks,hasApiAddress,
					ApiConnection.GetSession,ApiConnection.GetCapabilities));
				if(IsDisposed) {
					return;
				}
				Cursor=Cursors.Default;
				string question=DataJobs.GetSaveQuestion(hieFolderCheckResult);
				if(question!="" && !MsgBox.Show(this,MsgBoxButtons.YesNo,question)) {
					return;
				}
				if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART
					if(!ClinicalL.TrySave(() => ApiRows.Sync(_listHieClinics,_listHieClinicsOld))) {
						return;
					}
				}
				else {
					HieClinics.Sync(_listHieClinics);
				}
				DialogResult=DialogResult.OK;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("OS-DATA: HIE Setup could not save: "+ex.GetType().Name);
				MsgBox.Show(this,"The HIE settings could not be saved: "+ex.Message);
			}
			finally {
				_isSaving=false;
				if(!IsDisposed) {
					butSave.Enabled=true;
					Cursor=Cursors.Default;
				}
			}
		}

		///<summary>The setting's clinic for a message: "" without clinics, the clinic's abbreviation, or Headquarters.</summary>
		private string GetClinicName(long clinicNum,bool hasClinics) {
			if(!hasClinics) {
				return "";
			}
			return clinicNum==0 ? comboClinic.HqDescription : Clinics.GetAbbr(clinicNum);
		}

	}
}
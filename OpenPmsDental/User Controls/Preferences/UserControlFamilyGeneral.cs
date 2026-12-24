using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlFamilyGeneral:UserControl,IPrefsPage {
		
		#region Fields - Private
		public const string TIP_OPT_OUT_TEXT="Not in the quiet hours, and not when the patient texted STOP, which is confirmed already.";
		public const string TIP_NEEDS_API="Needs the OpenPMS API.";
		private bool _doUsePhonenumTable=false;
		private ToolTip _toolTipOptOutText;
		private bool _isOptOutTextTipShown;
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Private

		#region Constructors
		public UserControlFamilyGeneral() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
			_toolTipOptOutText=new ToolTip { AutoPopDelay=20000 };
			Disposed+=(sender,e) => _toolTipOptOutText.Dispose();
			//A greyed box gets no mouse of its own: the group around it shows its tip.
			groupBoxPatientEdit.MouseMove+=groupBoxPatientEdit_MouseMove;
			groupBoxPatientEdit.MouseLeave+=(sender,e) => ShowOptOutTextTip(false);
		}
		#endregion Constructors

		#region Events
		public event EventHandler SyncChanged;
		#endregion Events

		#region Methods - Event Handlers
		private void butSyncPhNums_Click(object sender,EventArgs e) {
			if(SyncPhoneNums()) {
				MsgBox.Show(this,"Done");
			}
		}

		private void groupBoxPatientEdit_MouseMove(object sender,MouseEventArgs e) {
			ShowOptOutTextTip(!checkDoSendOptOutText.Enabled && checkDoSendOptOutText.Bounds.Contains(e.Location));
		}

		private void ShowOptOutTextTip(bool isShown) {
			if(isShown==_isOptOutTextTipShown) {
				return;
			}
			_isOptOutTextTipShown=isShown;
			if(isShown) {
				_toolTipOptOutText.Show(TIP_NEEDS_API,groupBoxPatientEdit,checkDoSendOptOutText.Left,checkDoSendOptOutText.Bottom);
				return;
			}
			_toolTipOptOutText.Hide(groupBoxPatientEdit);
		}

		#region Methods - Event Handlers Sync
		private void checkPatientPhoneUsePhoneNumberTable_Click(object sender,EventArgs e) {
			if(!_doUsePhonenumTable && checkPatientPhoneUsePhonenumberTable.Checked) {
				string msgText="When enabling the use of the phonenumber table a one-time sync of patient phone numbers needs to take place.  This could "+
					"take a couple minutes.  Continue?";
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,msgText) || !SyncPhoneNums()) {
					checkPatientPhoneUsePhonenumberTable.Checked=false;//without its numbers a search by phone would miss patients
					return;
				}
				MsgBox.Show(this,"Done");
			}
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PatientPhoneUsePhonenumberTable);
			prefValSync.PrefVal=POut.Bool(checkPatientPhoneUsePhonenumberTable.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void textClaimSnapShotRunTime_Validating(object sender,CancelEventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotRunTime);
			DateTime timeClaimRun=DateTime.MinValue;
			if(!DateTime.TryParse(textClaimSnapshotRunTime.Text,out timeClaimRun)) {
				MsgBox.Show(this,"Service Snapshot Run Time must be a valid time value.");
				return;
			}
			timeClaimRun=new DateTime(1881,01,01,timeClaimRun.Hour,timeClaimRun.Minute,timeClaimRun.Second);
			prefValSync.PrefVal=POut.DateT(timeClaimRun,false);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void checkClaimSnapshotEnabled_Click(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotEnabled);
			prefValSync.PrefVal=POut.Bool(checkClaimSnapshotEnabled.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void comboClaimSnapshotTriggerType_ChangeCommitted(object sender,EventArgs e) {
			ClaimSnapshotTrigger claimSnapshotTriggerType=comboClaimSnapshotTriggerType.GetSelected<ClaimSnapshotTrigger>();
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotTriggerType);
			prefValSync.PrefVal=claimSnapshotTriggerType.ToString();
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void checkCloneCreateSuperFamily_Click(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.CloneCreateSuperFamily);
			prefValSync.PrefVal=POut.Bool(checkCloneCreateSuperFamily.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		#endregion Methods - Event Handlers Sync

		#endregion Methods - Event Handlers

		#region Methods - Private
		private bool SyncPhoneNums() {
			UI.ProgressWin progressOD=new UI.ProgressWin();
			progressOD.ShowCancelButton=false;
			progressOD.ActionMain=PhoneNumbers.SyncAllPats;
			progressOD.StartingMessage=Lan.g(this,"Syncing all patient phone numbers to the phonenumber table")+"...";
			try{
				progressOD.ShowDialog();
			}
			catch(Exception ex){
				MsgBox.Show(Lan.g(this,"The patient phone number sync failed with the message")+":\r\n"+ex.Message+"\r\n"+Lan.g(this,"Please try again."));
				return false;
			}
			if(progressOD.IsCancelled){
				return false;
			}
			_doUsePhonenumTable=true;//so it won't sync again if you clicked the button
			return true;
		}
		#endregion Methods - Private

		#region Methods - Public
		public void FillFamilyGeneral() {
			checkTextMsgOkStatusTreatAsNo.Checked=PrefC.GetBool(PrefName.TextMsgOkStatusTreatAsNo);
			checkDoSendOptOutText.Checked=PrefC.GetBool(PrefName.TextOptOutSendNotification);
			//settings-made-to-work.md, section 2: the OpenPMS API sends the text with the save of Edit Patient, so without it nothing can.
			checkDoSendOptOutText.Enabled=OptOutTextL.IsServed();
			_toolTipOptOutText.SetToolTip(checkDoSendOptOutText,TIP_OPT_OUT_TEXT);
			checkFamPhiAccess.Checked=PrefC.GetBool(PrefName.FamPhiAccess);
			checkGoogleAddress.Checked=PrefC.GetBool(PrefName.ShowFeatureGoogleMaps);
			checkSelectProv.Checked=PrefC.GetBool(PrefName.PriProvDefaultToSelectProv);
			if(!PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {//Keep if here so values only get set to prefName values upon FillFamilyGeneral()
				groupBoxSuperFamily.Visible=false;
			}
			//The USPS check needs the office's own USPS credentials, set up in the USPS address validation program link. Hidden until it is enabled.
			if(CultureInfo.CurrentCulture.Name!="en-US" || !Programs.IsEnabled(ProgramName.USPSAddresses)) {
				checkAddressVerifyWithUSPS.Visible=false;
			}
			//always set superFamily controls in case groupBox becomes visible after formPreferences is first opened
			foreach(SortStrategy option in Enum.GetValues(typeof(SortStrategy))) {
				comboSuperFamSort.Items.Add(option.GetDescription());
			}
			comboSuperFamSort.SelectedIndex=PrefC.GetInt(PrefName.SuperFamSortStrategy);
			checkSuperFamSync.Checked=PrefC.GetBool(PrefName.PatientAllSuperFamilySync);
			checkSuperFamAddIns.Checked=PrefC.GetBool(PrefName.SuperFamNewPatAddIns);
				//checkCloneCreateSuperFamily.Checked=PrefC.GetBool(PrefName.CloneCreateSuperFamily);
			//OS-DATA (owner, 2026-12-12): the Claim Snapshot group is always shown, with its Enabled box; the values are filled by FillSynced.
			comboClaimSnapshotTriggerType.Items.AddEnums<ClaimSnapshotTrigger>();
			checkPreferredReferrals.Checked=PrefC.GetBool(PrefName.ShowPreferedReferrals);
			checkAutoFillPatEmail.Checked=PrefC.GetBool(PrefName.AddFamilyInheritsEmail);
			//UNIQUE-EMAIL (owner, 2026-12-05): each patient has a different e-mail address, so Add Family never copies one; the setting is kept as
			//stored and shown unavailable.
			checkAutoFillPatEmail.Enabled=false;
			if(!PrefC.HasClinicsEnabled) {
				checkAllowPatsAtHQ.Visible=false;
			}
			checkAllowPatsAtHQ.Checked=PrefC.GetBool(PrefName.ClinicAllowPatientsAtHeadquarters);
			checkPatientSSNMasked.Checked=PrefC.GetBool(PrefName.PatientSSNMasked);
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				checkPatientSSNMasked.Text=Lan.g(this,"Mask patient Social Insurance Numbers");
			}
			checkPatientDOBMasked.Checked=PrefC.GetBool(PrefName.PatientDOBMasked);
			checkSameForFamily.Checked=PrefC.GetBool(PrefName.SameForFamilyCheckboxesUnchecked);
			//_doUsePhonenumTable=PrefC.GetBool(PrefName.PatientPhoneUsePhonenumberTable);
			//checkPatientPhoneUsePhonenumberTable.Checked=_doUsePhonenumTable;
			checkPreferredPronouns.Checked=PrefC.GetBool(PrefName.ShowPreferredPronounsForPats);
			checkAddressVerifyWithUSPS.Checked=PrefC.GetBool(PrefName.AddressVerifyWithUSPS);
		}

		public bool SaveFamilyGeneral() {
			DateTime claimSnapshotRunTime=DateTime.MinValue;
			if(!DateTime.TryParse(textClaimSnapshotRunTime.Text,out claimSnapshotRunTime)) {
				MsgBox.Show(this,"Service Snapshot Run Time must be a valid time value.");
				return false;
			}
			//if(!_doUsePhonenumTable && checkPatientPhoneUsePhonenumberTable.Checked) {
			//	string msgText="When enabling the use of the phonenumber table a one-time sync of patient phone numbers needs to take place.  This could "+
			//		"take a couple minutes.  Continue?";
			//	if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,msgText)) {
			//		return false;
			//	}
			//	if(!SyncPhoneNums()) {
			//		return false;
			//	}
			//	MsgBox.Show(this,"Done");
			//}
			//Changed|=Prefs.UpdateBool(PrefName.PatientPhoneUsePhonenumberTable,checkPatientPhoneUsePhonenumberTable.Checked);
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.TextMsgOkStatusTreatAsNo,checkTextMsgOkStatusTreatAsNo.Checked,checkTextMsgOkStatusTreatAsNo.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.TextOptOutSendNotification,checkDoSendOptOutText.Checked,checkDoSendOptOutText.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.FamPhiAccess,checkFamPhiAccess.Checked,checkFamPhiAccess.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ShowFeatureGoogleMaps,checkGoogleAddress.Checked,checkGoogleAddress.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.PriProvDefaultToSelectProv,checkSelectProv.Checked,checkSelectProv.Text);
			if(EditedPrefs.IsRecording || groupBoxSuperFamily.Visible) {//don't save if the groupBox was hidden after editing
				Changed|=EditedPrefs.UpdateInt(PrefName.SuperFamSortStrategy,comboSuperFamSort.SelectedIndex,labelSuperFamSort.Text);
				Changed|=EditedPrefs.UpdateBool(PrefName.PatientAllSuperFamilySync,checkSuperFamSync.Checked,checkSuperFamSync.Text);
				Changed|=EditedPrefs.UpdateBool(PrefName.SuperFamNewPatAddIns,checkSuperFamAddIns.Checked,checkSuperFamAddIns.Text);
			}
			//Changed|=Prefs.UpdateBool(PrefName.CloneCreateSuperFamily,checkCloneCreateSuperFamily.Checked);
			Changed|=EditedPrefs.UpdateBool(PrefName.ShowPreferedReferrals,checkPreferredReferrals.Checked,checkPreferredReferrals.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AddFamilyInheritsEmail,checkAutoFillPatEmail.Checked,checkAutoFillPatEmail.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClinicAllowPatientsAtHeadquarters,checkAllowPatsAtHQ.Checked,checkAllowPatsAtHQ.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.PatientSSNMasked,checkPatientSSNMasked.Checked,checkPatientSSNMasked.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.PatientDOBMasked,checkPatientDOBMasked.Checked,checkPatientDOBMasked.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.SameForFamilyCheckboxesUnchecked,checkSameForFamily.Checked,checkSameForFamily.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ShowPreferredPronounsForPats,checkPreferredPronouns.Checked,checkPreferredPronouns.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AddressVerifyWithUSPS,checkAddressVerifyWithUSPS.Checked,checkAddressVerifyWithUSPS.Text);
		}

		///<summary>OS-DATA (od-service-jobs-api.md, section 4): what this computer knows of the OpenPMS API's claim snapshot job, set by FormPreferences
		///(read off the UI thread; null while reading or not read).</summary>
		public OpenPmsDentalBusiness.Api.Workflow.DataJobsRead ClaimSnapshotRead { get; set; }
		///<summary>OS-DATA: this computer has an OpenPMS API address (set by FormPreferences before FillSynced).</summary>
		public bool HasApiAddress { get; set; }

		///<summary>OS-DATA: the group's line from the synced Enabled box and trigger and what was read (the Enabled box, trigger and run time are always
		///shown: owner, 2026-12-12).</summary>
		public void ShowClaimSnapshotLine() {
			PrefValSync prefValSyncEnabled=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotEnabled);
			PrefValSync prefValSyncTrigger=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotTriggerType);
			ClaimSnapshotTrigger claimSnapshotTrigger=PIn.Enum<ClaimSnapshotTrigger>(prefValSyncTrigger.PrefVal,isEnumAsString:true);
			labelClaimSnapshotApi.Text=OpenPmsDentalBusiness.Api.Workflow.DataJobs.GetClaimSnapshotText(PIn.Bool(prefValSyncEnabled.PrefVal),
				claimSnapshotTrigger,HasApiAddress,ClaimSnapshotRead);
		}

		public void FillSynced(){
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PatientPhoneUsePhonenumberTable);
			_doUsePhonenumTable=PIn.Bool(prefValSync.PrefVal);
			checkPatientPhoneUsePhonenumberTable.Checked=_doUsePhonenumTable;
			//-------------------------------------------------------------------------------------------------------------------------------------------
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotRunTime);
			textClaimSnapshotRunTime.Text=PIn.DateT(prefValSync.PrefVal).ToShortTimeString();
			//-------------------------------------------------------------------------------------------------------------------------------------------
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotTriggerType);
			ClaimSnapshotTrigger claimSnapshotTrigger=PIn.Enum<ClaimSnapshotTrigger>(prefValSync.PrefVal,isEnumAsString:true);
			comboClaimSnapshotTriggerType.SetSelectedEnum(claimSnapshotTrigger);
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotEnabled);
			checkClaimSnapshotEnabled.Checked=PIn.Bool(prefValSync.PrefVal);
			ShowClaimSnapshotLine();
			//-------------------------------------------------------------------------------------------------------------------------------------------
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ShowFeatureSuperfamilies);
			if(!PIn.Bool(prefValSync.PrefVal)) {
				groupBoxSuperFamily.Visible=false;
			}
			else {
				groupBoxSuperFamily.Visible=true;
			}
			//-------------------------------------------------------------------------------------------------------------------------------------------
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.CloneCreateSuperFamily);
			checkCloneCreateSuperFamily.Checked=PIn.Bool(prefValSync.PrefVal);
		}
		#endregion Methods - Public
	}
}
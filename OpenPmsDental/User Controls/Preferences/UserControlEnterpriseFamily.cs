using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlEnterpriseFamily:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Public

		#region Constructors
		public UserControlEnterpriseFamily() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Events
		public event EventHandler SyncChanged;
		#endregion Events

		#region Methods - Event Handlers

		#region Methods - Event Handlers Sync
		private void textClaimSnapShotRunTime_Validating(object sender,CancelEventArgs e) {
			DateTime timeRun=DateTime.MinValue;//we only use time component
			if(!DateTime.TryParse(textClaimSnapshotRunTime.Text,out timeRun)) {
				MsgBox.Show(this,"Service Snapshot Run Time must be a valid time value.");
				return;
			}
			timeRun=new DateTime(1881,01,01,timeRun.Hour,timeRun.Minute,timeRun.Second);
			//return Prefs.UpdateDateT(PrefName.ClaimSnapshotRunTime,dateTSnapshotRunTime);
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotRunTime);
			prefValSync.PrefVal=POut.DateT(timeRun,false);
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

		private void checkShowFeaturePatientClone_Click(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ShowFeaturePatientClone);
			prefValSync.PrefVal=POut.Bool(checkShowFeaturePatientClone.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void checkShowFeatureSuperFamilies_Click(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ShowFeatureSuperfamilies);
			prefValSync.PrefVal=POut.Bool(checkShowFeatureSuperfamilies.Checked);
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
		///<summary>Checks preferences that take user entry for errors, returns true if all entries are valid.</summary>
		private bool ValidateEntries() {
			string errorMsg="";
			//ClaimSnapshotRuntime
			if(!DateTime.TryParse(textClaimSnapshotRunTime.Text,out DateTime claimSnapshotRunTime)) {
				errorMsg+="Service Snapshot Run Time must be a valid time value.\r\n";
			}
			if(errorMsg!="") {
				MsgBox.Show(this,"Please fix the following errors:\r\n"+errorMsg);
				return false;
			}
			return true;
		}

		#endregion Methods - Private

		#region Methods - Public
		public void FillEnterpriseFamily() {
			//checkShowFeatureSuperfamilies.Checked=PrefC.GetBool(PrefName.ShowFeatureSuperfamilies);
			//checkShowFeaturePatientClone.Checked=PrefC.GetBool(PrefName.ShowFeaturePatientClone);
			//checkCloneCreateSuperFamily.Checked=PrefC.GetBool(PrefName.CloneCreateSuperFamily);
			checkShowFeeSchedGroups.Checked=PrefC.GetBool(PrefName.ShowFeeSchedGroups);
			//OS-DATA (owner, 2026-12-12): the Claim Snapshot group is always shown, with its Enabled box (editable, saved with the trigger and run time
			//by FormPreferences); the values are filled by FillSynced.
			comboClaimSnapshotTriggerType.Items.AddEnums<ClaimSnapshotTrigger>();
		}

		public bool SaveEnterpriseFamily() {
			if(!ValidateEntries()) {
				return false;
			}
			//Changed|=Prefs.UpdateBool(PrefName.ShowFeatureSuperfamilies,checkShowFeatureSuperfamilies.Checked);
			//Changed|=Prefs.UpdateBool(PrefName.ShowFeaturePatientClone,checkShowFeaturePatientClone.Checked);
			//Changed|=Prefs.UpdateBool(PrefName.CloneCreateSuperFamily,checkCloneCreateSuperFamily.Checked);
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.ShowFeeSchedGroups,checkShowFeeSchedGroups.Checked,checkShowFeeSchedGroups.Text);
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
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotRunTime);
			textClaimSnapshotRunTime.Text=PIn.DateT(prefValSync.PrefVal).ToShortTimeString();
			//--------------------------------------------------------------------------------------------------------------------------------------------------
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotTriggerType);
			ClaimSnapshotTrigger claimSnapshotTrigger=PIn.Enum<ClaimSnapshotTrigger>(prefValSync.PrefVal,isEnumAsString:true);
			comboClaimSnapshotTriggerType.SetSelectedEnum(claimSnapshotTrigger);
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimSnapshotEnabled);
			checkClaimSnapshotEnabled.Checked=PIn.Bool(prefValSync.PrefVal);
			ShowClaimSnapshotLine();
			//--------------------------------------------------------------------------------------------------------------------------------------------------
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ShowFeatureSuperfamilies);
			checkShowFeatureSuperfamilies.Checked=PIn.Bool(prefValSync.PrefVal);
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.CloneCreateSuperFamily);
			checkCloneCreateSuperFamily.Checked=PIn.Bool(prefValSync.PrefVal);
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ShowFeaturePatientClone);
			checkShowFeaturePatientClone.Checked=PIn.Bool(prefValSync.PrefVal);
		}
		#endregion Methods - Public
	}
}

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental {
	public partial class UserControlApptGeneral:UserControl,IPrefsPage {

		#region Fields - Private
		///<summary>The user wants the time of every appointment locked too, once the preferences are saved.</summary>
		private bool _isLockForAll;
		private List<Def> _listDefsPosAdjTypes;
		private List<BrokenApptProcedure> _listBrokenApptProcedures=new List<BrokenApptProcedure>();
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Public

		#region Constructors
		public UserControlApptGeneral() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Events
		public event EventHandler SyncChanged;
		#endregion Events

		#region Methods - Event Handlers
		private void checkAppointmentTimeIsLocked_MouseUp(object sender,MouseEventArgs e) {
			_isLockForAll=checkAppointmentTimeIsLocked.Checked
				&& MsgBox.Show(this,MsgBoxButtons.YesNo,"Would you like to lock appointment times for all existing appointments? They are locked when you click Save.");
		}

		private void checkApptsRequireProcs_CheckedChanged(object sender,EventArgs e) {
			textApptWithoutProcsDefaultLength.Enabled=(!checkApptsRequireProc.Checked);
		}

		#region Methods - Event Handlers Sync

		private void checkApptsRequireProc_Click(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ApptsRequireProc);	
			prefValSync.PrefVal=POut.Bool(checkApptsRequireProc.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		#endregion Methods - Event Handlers Sync

		private void butRecall_Click(object sender,EventArgs e) {
			SettingsWindowL.ShowRecall();
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		#endregion Methods - Private

		#region Methods - Public
		public void FillApptGeneral() {
			BrokenApptProcedure brokenApptCodeDB=(BrokenApptProcedure)PrefC.GetInt(PrefName.BrokenApptProcedure);
			foreach(BrokenApptProcedure option in Enum.GetValues(typeof(BrokenApptProcedure))) {
				if(option==BrokenApptProcedure.Missed && !ProcedureCodes.HasMissedCode()) {
					continue;
				}
				if(option==BrokenApptProcedure.Cancelled && !ProcedureCodes.HasCancelledCode()) {
					continue;
				}
				if(option==BrokenApptProcedure.Both && (!ProcedureCodes.HasMissedCode() || !ProcedureCodes.HasCancelledCode())) {
					continue;
				}
				_listBrokenApptProcedures.Add(option);
				int index=comboBrokenApptProc.Items.Add(Lans.g(this,option.ToString()));
				if(option==brokenApptCodeDB) {
					comboBrokenApptProc.SelectedIndex=index;
				}
			}
			if(comboBrokenApptProc.Items.Count==1) {//None
				comboBrokenApptProc.SelectedIndex=0;
				comboBrokenApptProc.Enabled=false;
			}
			checkBrokenApptAdjustment.Checked=PrefC.GetBool(PrefName.BrokenApptAdjustment);
			checkBrokenApptCommLog.Checked=PrefC.GetBool(PrefName.BrokenApptCommLog);
			_listDefsPosAdjTypes=Defs.GetPositiveAdjTypes();
			comboBrokenApptAdjType.Items.AddDefs(_listDefsPosAdjTypes);
			comboBrokenApptAdjType.SetSelectedDefNum(PrefC.GetLong(PrefName.BrokenAppointmentAdjustmentType));
			foreach(SearchBehaviorCriteria searchBehavior in Enum.GetValues(typeof(SearchBehaviorCriteria))) {
				comboSearchBehavior.Items.Add(Lan.g(this,searchBehavior.GetDescription()));
			}
			comboSearchBehavior.SelectedIndex=PrefC.GetInt(PrefName.AppointmentSearchBehavior);
			checkAppointmentTimeIsLocked.Checked=PrefC.GetBool(PrefName.AppointmentTimeIsLocked);
			checkApptTimeReset.Checked=PrefC.GetBool(PrefName.AppointmentClinicTimeReset);
			if(!PrefC.HasClinicsEnabled) {
				checkApptTimeReset.Visible=false;
			}
			checkApptModuleAdjInProd.Checked=PrefC.GetBool(PrefName.ApptModuleAdjustmentsInProd);
			checkApptModuleProductionUsesOps.Checked=PrefC.GetBool(PrefName.ApptModuleProductionUsesOps);
			//checkApptsRequireProc.Checked=PrefC.GetBool(PrefName.ApptsRequireProc);
			checkApptAllowFutureComplete.Checked=PrefC.GetBool(PrefName.ApptAllowFutureComplete);
			checkApptAllowEmptyComplete.Checked=PrefC.GetBool(PrefName.ApptAllowEmptyComplete);
			textApptWithoutProcsDefaultLength.Text=PrefC.GetString(PrefName.AppointmentWithoutProcsDefaultLength);
			EnumApptProvPrompt[] EnumApptProvPromptArray=(EnumApptProvPrompt[])Enum.GetValues(typeof(EnumApptProvPrompt));
			for(int i=0;i<EnumApptProvPromptArray.Length;i++) {
				comboApptProvChangePrompt.Items.Add(Lan.g(this,EnumApptProvPromptArray[i].GetDescription()));
			}
			comboApptProvChangePrompt.SelectedIndex=PrefC.GetInt(PrefName.ApptModuleProviderPrompt);
			textApptAutoRefreshRange.Text=PrefC.GetString(PrefName.ApptAutoRefreshRange);
			checkPreventChangesToComplAppts.Checked=PrefC.GetBool(PrefName.ApptPreventChangesToCompleted);
			checkApptsAllowOverlap.Checked=PrefC.GetBool(PrefName.ApptsAllowOverlap);
			checkApptMirrorSecondary.Checked=PrefC.GetBool(PrefName.ApptMirrorSecondary);//25.3 mirroring: default of the Mirror checkbox on new appointments.
			checkBrokenApptRequiredOnMove.Checked=PrefC.GetBool(PrefName.BrokenApptRequiredOnMove);
			//26.1: the default provider for unassigned operatories moved here from Edit Day.
			comboScheduleProvUnassigned.Items.AddProvsAbbr(Providers.GetDeepCopy(true));
			comboScheduleProvUnassigned.SetSelectedProvNum(PrefC.GetLong(PrefName.ScheduleProvUnassigned));
			groupBoxScheduleCopy.Visible=ScheduleCopies.IsInThisBuild();
			ScheduleCopySettings scheduleCopySettings=ScheduleCopySettings.FromCache();
			checkScheduleCopy.Checked=scheduleCopySettings.IsOn;
			textScheduleCopyMinutes.Value=scheduleCopySettings.Minutes;
			textScheduleCopyDays.Value=scheduleCopySettings.DaysAhead;
			checkScheduleCopyOff.Checked=ScheduleCopyComputerSetting.IsOff();
		}

		public bool SaveApptGeneral() {
			if(!textApptWithoutProcsDefaultLength.IsValid()
				| !textApptAutoRefreshRange.IsValid()
				| !textScheduleCopyMinutes.IsValid()
				| !textScheduleCopyDays.IsValid())
			{
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>What the user wanted for the existing appointments. Called when every page is saved and it is known whose value stays where another computer changed one too.</summary>
		public void ChangeExisting() {
			if(!_isLockForAll) {
				return;
			}
			PreferenceSave.AfterSaved(() => {//the OpenPMS API can still refuse the Save
				if(!PrefC.GetBool(PrefName.AppointmentTimeIsLocked)) {
					MsgBox.Show(this,"The setting of another computer stays, so the times of the existing appointments were not locked.");
					return;
				}
				if(!AppointmentL.TrySave(this,() => Appointments.SetAptTimeLocked())) {
					MsgBox.Show(this,"The preferences are saved. The times of the existing appointments were not locked.");
				}
			});
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.BrokenApptAdjustment,checkBrokenApptAdjustment.Checked,checkBrokenApptAdjustment.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.BrokenApptCommLog,checkBrokenApptCommLog.Checked,checkBrokenApptCommLog.Text);
			if(comboBrokenApptProc.SelectedIndex!=-1) {//-1: the stored choice needs a procedure code that is gone; it stays until another is chosen
				Changed|=EditedPrefs.UpdateInt(PrefName.BrokenApptProcedure,(int)_listBrokenApptProcedures[comboBrokenApptProc.SelectedIndex],label37.Text);
			}
			Changed|=EditedPrefs.UpdateInt(PrefName.AppointmentSearchBehavior,comboSearchBehavior.SelectedIndex,label13.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AppointmentTimeIsLocked,checkAppointmentTimeIsLocked.Checked,checkAppointmentTimeIsLocked.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AppointmentClinicTimeReset,checkApptTimeReset.Checked,checkApptTimeReset.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ApptModuleAdjustmentsInProd,checkApptModuleAdjInProd.Checked,checkApptModuleAdjInProd.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ApptModuleProductionUsesOps,checkApptModuleProductionUsesOps.Checked,checkApptModuleProductionUsesOps.Text);
			//Changed|=Prefs.UpdateBool(PrefName.ApptsRequireProc,checkApptsRequireProc.Checked);
			Changed|=EditedPrefs.UpdateBool(PrefName.ApptAllowFutureComplete,checkApptAllowFutureComplete.Checked,checkApptAllowFutureComplete.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ApptAllowEmptyComplete,checkApptAllowEmptyComplete.Checked,checkApptAllowEmptyComplete.Text);
			Changed|=EditedPrefs.UpdateString(PrefName.AppointmentWithoutProcsDefaultLength,textApptWithoutProcsDefaultLength.Text,labelApptWithoutProcsDefaultLength.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.ApptModuleProviderPrompt,comboApptProvChangePrompt.SelectedIndex,labelApptProvChangePrompt.Text);
			Changed|=EditedPrefs.UpdateString(PrefName.ApptAutoRefreshRange,textApptAutoRefreshRange.Text,labelApptAutoRefreshRange.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ApptPreventChangesToCompleted,checkPreventChangesToComplAppts.Checked,checkPreventChangesToComplAppts.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ApptsAllowOverlap,checkApptsAllowOverlap.Checked,checkApptsAllowOverlap.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ApptMirrorSecondary,checkApptMirrorSecondary.Checked,checkApptMirrorSecondary.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.BrokenApptRequiredOnMove,checkBrokenApptRequiredOnMove.Checked,checkBrokenApptRequiredOnMove.Text);
			if(comboBrokenApptAdjType.SelectedIndex!=-1) {
				Changed|=EditedPrefs.UpdateLong(PrefName.BrokenAppointmentAdjustmentType,comboBrokenApptAdjType.GetSelectedDefNum(),label7.Text);
			}
			if(comboScheduleProvUnassigned.SelectedIndex!=-1) {//26.1: a hidden provider stays until another one is picked, as in the old Edit Day combo.
				Changed|=EditedPrefs.UpdateLong(PrefName.ScheduleProvUnassigned,comboScheduleProvUnassigned.GetSelectedProvNum(),labelScheduleProvUnassigned.Text);
			}
			if(ScheduleCopies.IsInThisBuild()) {
				WriteScheduleCopy();
			}
		}

		private void WriteScheduleCopy() {
			void save(string key,string value,Func<ScheduleCopySettings,string> funcGetStored,string label) {
				Changed|=EditedPrefs.Save(key,value,() => funcGetStored(ScheduleCopySettings.FromCache()),() => ScheduleCopySettings.Save(key,value),label);
			}
			save(ScheduleCopySettings.KEY_ON,POut.Bool(checkScheduleCopy.Checked),x => POut.Bool(x.IsOn),checkScheduleCopy.Text);
			save(ScheduleCopySettings.KEY_MINUTES,textScheduleCopyMinutes.Value.ToString(),x => x.Minutes.ToString(),labelScheduleCopyMinutes.Text);
			save(ScheduleCopySettings.KEY_DAYS_AHEAD,textScheduleCopyDays.Value.ToString(),x => x.DaysAhead.ToString(),labelScheduleCopyDays.Text);
			bool isOff=checkScheduleCopyOff.Checked;
			EditedPrefs.Save("ScheduleCopyOffHere",POut.Bool(isOff),() => POut.Bool(ScheduleCopyComputerSetting.IsOff()),() => SaveScheduleCopyOff(isOff),checkScheduleCopyOff.Text,isProgramOwn:true);
		}

		///<summary>A file of this computer; nobody else has to hear of it.</summary>
		private bool SaveScheduleCopyOff(bool isOff) {
			try {
				ScheduleCopyComputerSetting.Save(isOff);
			}
			catch(Exception ex) when(ex is System.IO.IOException || ex is UnauthorizedAccessException) {
				Logger.WriteError("The setting of the schedule copy could not be saved: "+ex.GetType().Name,"OpenPmsApi");
				MsgBox.Show(this,"Whether this computer keeps a copy of the schedule could not be saved.");
			}
			return false;
		}

		public void FillSynced() {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ApptsRequireProc);
			checkApptsRequireProc.Checked=PIn.Bool(prefValSync.PrefVal);
		}
		#endregion Methods - Public
	}
}

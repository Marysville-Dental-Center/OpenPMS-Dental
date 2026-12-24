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
	public partial class UserControlMainWindow:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Public

		#region Constructors
		public UserControlMainWindow() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Events
		public event EventHandler SyncChanged;
		#endregion Events

		#region Methods - Event Handlers

		#region Methods - Event Handlers Sync
		private void checkPatientSelectFilterRestrictedClinics_Click(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PatientSelectFilterRestrictedClinics);
			prefValSync.PrefVal=POut.Bool(checkPatientSelectFilterRestrictedClinics.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void checkEnterpriseAllowRefreshWhileTyping_Click(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.EnterpriseAllowRefreshWhileTyping);
			prefValSync.PrefVal=POut.Bool(checkEnterpriseAllowRefreshWhileTyping.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}
		#endregion Methods - Event Handlers Sync

		#endregion Methods - Event Handlers

		#region Methods - Private
		///<summary>CHART-PATNUM: the list's row for the stored Show ID value: 0 None, 1 and 2 (ChartNumber, now the patient number) Patient number,
		///3 Birthdate.</summary>
		internal static int GetShowIdIndex(int value) {
			if(value==1 || value==2) {
				return 1;
			}
			return value==3 ? 2 : 0;
		}

		///<summary>CHART-PATNUM: the stored Show ID value for the list's row: 0 None, 1 Patient number, 3 Birthdate.</summary>
		internal static int GetShowIdValue(int index) {
			if(index==1) {
				return 1;
			}
			return index==2 ? 3 : 0;
		}

		///<summary>The time span of the two boxes, a blank one as none. False when it is not valid.</summary>
		private bool TryGetPopupsTimeSpan(out TimeSpan timeSpan) {
			string days=string.IsNullOrWhiteSpace(textPopupsDisableDays.Text) ? "0" : textPopupsDisableDays.Text;
			string time=string.IsNullOrWhiteSpace(textPopupsDisableTimeSpan.Text) ? "00:00:00" : textPopupsDisableTimeSpan.Text;
			return TimeSpan.TryParseExact(days+"."+time,"%d\\.hh\\:mm\\:ss",CultureInfo.InvariantCulture,out timeSpan);
		}

		#endregion Methods - Private

		#region Methods - Public
		public void FillWindowMain() {
			textMainWindowTitle.Text=PrefC.GetString(PrefName.MainWindowTitle);
			//CHART-PATNUM (patient-number-shown.md): the chart number is no longer shown as the ID; a stored 2 (ChartNumber) reads as Patient number
			comboShowID.Items.Add(Lan.g(this,"None"));
			comboShowID.Items.Add(Lan.g(this,"Patient number"));
			comboShowID.Items.Add(Lan.g(this,"Birthdate"));
			comboShowID.SelectedIndex=GetShowIdIndex(PrefC.GetInt(PrefName.ShowIDinTitleBar));
			checkTitleBarShowSpecialty.Checked=PrefC.GetBool(PrefName.TitleBarShowSpecialty);
			checkTitleBarShowSite.Checked=PrefC.GetBool(PrefName.TitleBarShowSite);
			checkUseClinicAbbr.Checked=PrefC.GetBool(PrefName.TitleBarClinicUseAbbr);
			if(!PrefC.HasClinicsEnabled) {
				checkUseClinicAbbr.Visible=false;
			}
			checkRefresh.Checked=!PrefC.GetBool(PrefName.PatientSelectUsesSearchButton);
			checkPrefFName.Checked=PrefC.GetBool(PrefName.PatientSelectUseFNameForPreferred);
			checkPatientSelectWindowShowGetAll.Checked=PrefC.GetBool(PrefName.PatientSelectWindowShowGetAll);
			//if(PrefC.HasClinicsEnabled){
				//checkPatientSelectFilterRestrictedClinics.Visible=true;
			//checkPatientSelectFilterRestrictedClinics.Checked=PrefC.GetBool(PrefName.PatientSelectFilterRestrictedClinics);
			//}
			checkShowInactivePatientsDefault.Checked=PrefC.GetBool(PrefName.PatientSelectShowInactive);
			//checkEnterpriseAllowRefreshWhileTyping.Checked=PrefC.GetBool(PrefName.EnterpriseAllowRefreshWhileTyping);
			if(PrefC.GetString(PrefName.PopupsDisableTimeSpan)!="") {
				TimeSpan timeSpanPopupsDisable=TimeSpan.Parse(PrefC.GetString(PrefName.PopupsDisableTimeSpan),CultureInfo.InvariantCulture);
				textPopupsDisableDays.Text=timeSpanPopupsDisable.Days.ToString("0");
				textPopupsDisableTimeSpan.Text=timeSpanPopupsDisable.Hours.ToString("00")+":"+timeSpanPopupsDisable.Minutes.ToString("00")+":"+timeSpanPopupsDisable.Seconds.ToString("00");
			}
		}

		public bool SaveMainWindow() {
			if(!TryGetPopupsTimeSpan(out _)) {
				MessageBox.Show(Lan.g(this,"Popups Disable Timespan is invalid."));
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed |=EditedPrefs.UpdateString(PrefName.MainWindowTitle,textMainWindowTitle.Text,label15.Text);
			Changed |=EditedPrefs.UpdateLong(PrefName.ShowIDinTitleBar,GetShowIdValue(comboShowID.SelectedIndex),label17.Text);
			Changed |=EditedPrefs.UpdateBool(PrefName.TitleBarShowSpecialty,checkTitleBarShowSpecialty.Checked,checkTitleBarShowSpecialty.Text);
			Changed |=EditedPrefs.UpdateBool(PrefName.TitleBarShowSite,checkTitleBarShowSite.Checked,checkTitleBarShowSite.Text);
			Changed |=EditedPrefs.UpdateBool(PrefName.TitleBarClinicUseAbbr,checkUseClinicAbbr.Checked,checkUseClinicAbbr.Text);
			Changed |=EditedPrefs.UpdateBool(PrefName.PatientSelectUsesSearchButton,!checkRefresh.Checked,checkRefresh.Text);
			Changed |=EditedPrefs.UpdateBool(PrefName.PatientSelectUseFNameForPreferred,checkPrefFName.Checked,checkPrefFName.Text);
			//Changed |=Prefs.UpdateBool(PrefName.PatientSelectFilterRestrictedClinics,checkPatientSelectFilterRestrictedClinics.Checked);
			Changed |=EditedPrefs.UpdateBool(PrefName.PatientSelectShowInactive,checkShowInactivePatientsDefault.Checked,checkShowInactivePatientsDefault.Text);
			//Changed |=Prefs.UpdateBool(PrefName.EnterpriseAllowRefreshWhileTyping,checkEnterpriseAllowRefreshWhileTyping.Checked);
			Changed |=EditedPrefs.UpdateBool(PrefName.PatientSelectWindowShowGetAll,checkPatientSelectWindowShowGetAll.Checked,checkPatientSelectWindowShowGetAll.Text);
			TryGetPopupsTimeSpan(out TimeSpan timeSpanPopup);//Save has checked it
			Changed|=EditedPrefs.UpdateString(PrefName.PopupsDisableTimeSpan,timeSpanPopup==TimeSpan.Zero ? "" : timeSpanPopup.ToString("c"),labelDays.Text);
		}

		public void FillSynced(){
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PatientSelectFilterRestrictedClinics);
			if(PrefC.HasClinicsEnabled){
				checkPatientSelectFilterRestrictedClinics.Visible=true;
				checkPatientSelectFilterRestrictedClinics.Checked=PIn.Bool(prefValSync.PrefVal);
			}
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.EnterpriseAllowRefreshWhileTyping);
			checkEnterpriseAllowRefreshWhileTyping.Checked=PIn.Bool(prefValSync.PrefVal);
		}

		///<summary>UI-12 (the layout grid): the Select Patient Window group ends 8 px under its last row shown in every office; the restricted
		///clinics row under it shows only with clinics (FillSynced). FormPreferences calls this with its LayoutManager after FillSynced: the group
		///grows to hold that row and the group under it moves down by as much. Runs once; later calls change nothing.</summary>
		public void LayOutShownRows(LayoutManagerForms layoutManager) {
			if(!checkPatientSelectFilterRestrictedClinics.Visible) {
				return;
			}
			int heightNeeded=checkPatientSelectFilterRestrictedClinics.Bottom+layoutManager.Scale(8);
			int heightAdded=heightNeeded-groupSelectPatient.Height;
			if(heightAdded<=0) {
				return;
			}
			layoutManager.MoveHeight(groupSelectPatient,heightNeeded);
			layoutManager.MoveLocation(groupBoxPopups,new Point(groupBoxPopups.Left,groupBoxPopups.Top+heightAdded));
		}
		#endregion Methods - Public
	}
}

using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.IO;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;
using System.Xml;
using System.Text;

namespace OpenPmsDental{
	///<summary>The update settings. There is no registration key here: Open Dental's registration keys were removed (docs/specs/decoupling-plan.md), and the
	///RegistrationKey preference is left as it is.</summary>
	public partial class FormUpdateSetup : FormODBase {
		private DateTime _dateTimeUpdate;

		///<summary></summary>
		public FormUpdateSetup()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormUpdateSetup_Load(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin,true)) {
				butSave.Enabled=false;
			}
			//UPDATE-SETUP (owner, 2026-12-13, "Consolidate"): Open Dental's update-server, web proxy, msi and other-databases settings are gone from
			//this window; nothing read them. Their preference rows are left as they are (docs/specs/update-setup.md).
			_dateTimeUpdate=PrefC.GetDateT(PrefName.UpdateDateTime);
			textUpdateTime.Text=_dateTimeUpdate.ToString();
			//UPDATE-CHECK: how often a running program checks the database for a new version (the program's setting UpdateCheckMinutes).
			textUpdateCheckMinutes.Text=UpdateCheck.ParseIntervalMinutes(ForkSettings.GetCachedOrDefault(UpdateCheck.KEY_INTERVAL_MINUTES,null))
				.ToString(System.Globalization.CultureInfo.CurrentCulture);
		}

		private void butRecopy_Click(object sender,EventArgs e) {
			//The compatibility version, not the release version ("0.0"): a version number passed on, never shown.
			Version versionCurrent=ForkVersions.CompatVersion;
			string folderUpdate=ODFileUtils.CombinePaths(PrefC.GetTempFolderPath(),"UpdateFiles");
			if(Directory.Exists(folderUpdate)) {
				try {
					Directory.Delete(folderUpdate,true);
				}
				catch {
					MsgBox.Show(this,"Recopy failed.  Please run as administrator then try again.");
					return;
				}
			}
			Cursor=Cursors.WaitCursor;
			if(!PrefL.CopyFromHereToUpdateFiles(versionCurrent,false,true,true)) {
				Cursor=Cursors.Default;
				return;
			}
			Cursor=Cursors.Default;
			MsgBox.Show(this,"Recopied.");
		}

		private void butChangeTime_Click(object sender,EventArgs e) {
			using FormTimePick formTimePick=new FormTimePick(true);
			if(_dateTimeUpdate!=DateTime.MinValue) {
				formTimePick.DateTimeSelected=_dateTimeUpdate;
			}
			formTimePick.ShowDialog();
			if(formTimePick.DialogResult!=DialogResult.OK) {
				return;
			}
			_dateTimeUpdate=formTimePick.DateTimeSelected;
			textUpdateTime.Text=_dateTimeUpdate.ToString();
			if(!Prefs.UpdateDateT(PrefName.UpdateDateTime,_dateTimeUpdate)) {
				return;
			}
			//Updating to db now in case the user does not have enough permission to click the OK button on this form.			
			Cursor=Cursors.WaitCursor;
			DataValid.SetInvalid(InvalidType.Prefs);
			Cursor=Cursors.Default;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			string problemInterval=UpdateCheck.GetIntervalProblem(textUpdateCheckMinutes.Text);
			if(problemInterval!="") {
				MsgBox.Show(this,problemInterval);
				return;
			}
			int minutesUpdateCheck=int.Parse(textUpdateCheckMinutes.Text.Trim(),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.CurrentCulture);
			try {
				//The program's setting: ForkSettings.Save writes the security-log entry and the preference signal.
				ForkSettings.Save(new System.Collections.Generic.List<ForkSetting> { new ForkSetting { SettingKey=UpdateCheck.KEY_INTERVAL_MINUTES,
					SettingValue=minutesUpdateCheck.ToString(System.Globalization.CultureInfo.InvariantCulture) } },EnumPermType.SecurityAdmin,"Update Setup: ");
			}
			catch(ApplicationException ex) {
				MsgBox.Show(this,ex.Message);
				return;
			}
			//The notification time is saved by Change; the window has no other preference to save.
			DialogResult=DialogResult.OK;
		}

		private void FormUpdateSetup_FormClosing(object sender,FormClosingEventArgs e) {
			EnumPermType perm=(DialogResult==DialogResult.OK ? EnumPermType.SecurityAdmin : EnumPermType.Setup);
			SecurityLogs.MakeLogEntry(perm,0,"Update Setup window accesssed.");
		}
	}
}
using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.IO;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;
using OpenPmsDental.UI;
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
			if(!PublishedReleaseL.TryLoad(this)) {//RD-9
				Close();
				return;
			}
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
			ShowReleaseKey(PrefC.GetString(PrefName.WebServiceServerName),ReleaseKeys.GetPublishedKeyRow(),IsThisComputer);
		}

		private static bool IsThisComputer(string name) {
			return !string.IsNullOrWhiteSpace(name) && ODEnvironment.IdIsThisComputer(name.Trim().ToLower());
		}

		///<summary>UPDATE-SVC (docs/specs/update-service.md section 4.1): the update server's name, read-only (it is set in Preferences), and the
		///office's release key with Create (or Replace) Release Key, enabled only on the named update server.</summary>
		private void ShowReleaseKey(string updateServerName,ReleaseKeyRow releaseKeyRow,Func<string,bool> funcIsThisComputer) {
			labelUpdateServerValue.Text=Lan.g(this,ReleaseKeys.DescribeUpdateServerForSetup(updateServerName));
			labelReleaseKeyValue.Text=Lan.g(this,ReleaseKeys.DescribeKeyForSetup(releaseKeyRow,updateServerName,funcIsThisComputer,
				ReleaseKeys.ResolveToSameComputer));
			butReleaseKey.Text=Lan.g(this,releaseKeyRow==null ? "Create Release Key" : "Replace Release Key");
			butReleaseKey.Enabled=ReleaseKeys.GetCreateKeyRefusal(updateServerName,funcIsThisComputer)=="";
			labelReleaseKeyNote.Text=Lan.g(this,ReleaseKeys.GetCreateKeyNote(updateServerName,funcIsThisComputer));
		}

		///<summary>Create or Replace Release Key (design sections 4.1 and 4.5): Security Admin; the signer helper makes the key elevated (UAC asks),
		///then its public part is published and its fingerprint shown.</summary>
		private void butReleaseKey_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			string updateServerName=PrefC.GetString(PrefName.WebServiceServerName);
			string refusal=ReleaseKeys.GetCreateKeyRefusal(updateServerName,IsThisComputer);
			if(refusal!="") {
				MsgBox.Show(this,refusal);
				return;
			}
			if(!PublishedReleaseL.TryLoad(this)) {
				return;
			}
			bool isReplace=ReleaseKeys.GetPublishedKeyRow()!=null;
			if(isReplace && MessageBox.Show(Lan.g(this,ReleaseKeys.GetReplaceQuestion()),Lan.g(this,"Replace Release Key"),MessageBoxButtons.YesNo,
				MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
			{
				return;
			}
			ReleaseSignerClient releaseSignerClient=new ReleaseSignerClient(ODFileUtils.CombinePaths(Application.StartupPath,ProgramNames.ReleaseSignerExeFileName),
				new ShellElevatedRunner(),TimeSpan.FromMinutes(5));
			ReleaseKeyCreateResult releaseKeyCreateResult=null;
			//The helper is started and waited for on the progress window's worker thread, not the UI thread.
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Waiting for an administrator to approve the release key...");
			progressWin.ActionMain=() => releaseKeyCreateResult=releaseSignerClient.CreateKey(isReplace);
			progressWin.ShowCancelButton=false;
			progressWin.ShowDialog();
			if(releaseKeyCreateResult==null || !releaseKeyCreateResult.IsCreated) {
				MsgBox.Show(this,Lan.g(this,"No release key was made")+(releaseKeyCreateResult==null || releaseKeyCreateResult.Reason=="" ? "." : ": "
					+releaseKeyCreateResult.Reason+"."));
				return;
			}
			ReleaseKeyRow releaseKeyRow;
			try {
				releaseKeyRow=ReleaseKeys.PublishKey(releaseKeyCreateResult.PublicKey,releaseKeyCreateResult.Provider,ReleaseKeys.GetThisComputerName(),
					DateTime.UtcNow,Security.CurUser.UserNum,Security.GetComplexComputerName(),isReplace);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//UPDATE-API
				MsgBox.Show(this,Lan.g(this,"The key was made on this computer but not published, so releases are not signed with it yet. Click the button again later.")+"\r\n\r\n"+ex.Message);
				return;
			}
			MsgBox.Show(this,Lan.g(this,ReleaseKeys.GetKeyCreatedMessage(releaseKeyRow,isReplace)));
			ShowReleaseKey(updateServerName,releaseKeyRow,IsThisComputer);
			OfferToSignPublished(releaseKeyRow);
		}

		///<summary>UPDATE-SVC (docs/specs/update-service.md section 5.6): right after a key is made, a published release of this build that is not
		///signed with it is offered for signing (Yes by default), with Update Install, by Recopy's publish. A release published before the key was
		///made otherwise needs an administrator on every computer until the next publish.</summary>
		private void OfferToSignPublished(ReleaseKeyRow releaseKeyRow) {
			if(!PublishedReleaseL.TryLoad(this)) {
				return;
			}
			ReleaseManifest releaseManifestPublished=ForkReleases.GetPublishedManifest(out string errorPublished);
			if(releaseManifestPublished==null || !UpdateCheck.IsSignOffered(releaseManifestPublished,ForkReleases.GetRunningIdentity(),
				ReleaseKeys.ReadPublishedSignatureState(releaseKeyRow),ReleaseKeys.GetSigningPlan(releaseKeyRow,IsThisComputer),PrefL.GetUpdateServerRole(),
				ODBuild.IsDebug()))
			{
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.UpdateInstall,true)) {
				return;
			}
			if(MessageBox.Show(Lan.g(this,UpdateCheck.GetSignNowQuestion()),Lan.g(this,"Sign the published release"),MessageBoxButtons.YesNo,
				MessageBoxIcon.Question,MessageBoxDefaultButton.Button1)!=DialogResult.Yes)
			{
				return;
			}
			Cursor=Cursors.WaitCursor;
			PrefL.CopyFromHereToUpdateFiles(ForkVersions.CompatVersion,false,true,true);
			Cursor=Cursors.Default;
			if(PublishedReleaseL.TryLoad(this) && ReleaseKeys.ReadPublishedSignatureState(releaseKeyRow)==PublishedSignatureState.SignedWithPublishedKey) {
				MsgBox.Show(this,"The published release is signed with the office's release key. The other computers update without an administrator.");
			}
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
			DateTime dateTimeUpdateNew=formTimePick.DateTimeSelected;
			bool isTimeChanged=false;
			if(!PrefsL.TrySave(() => isTimeChanged=Prefs.UpdateDateT(PrefName.UpdateDateTime,dateTimeUpdateNew))) {//MA-ROUTE-PREFS
				return;//the window goes on showing the stored time
			}
			_dateTimeUpdate=dateTimeUpdateNew;
			textUpdateTime.Text=_dateTimeUpdate.ToString();
			if(!isTimeChanged) {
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
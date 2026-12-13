using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using System;
using System.Windows.Forms;

namespace OpenPmsDental {
	///<summary>Help > Update (UPDATE-CHECK, docs/specs/update-check.md section 4): the database's version check, as the owner described it (2026-12-12,
	///"It should check the db for the version. Update if newer version exist"). It shows this computer's release, the one published in the database and
	///the update server, says what the startup rules make of them (UpdateCheck.Evaluate over ForkReleases.Decide) and offers the one action that
	///follows: Update (the startup pull itself, PrefL.PullPublishedRelease) or Publish This Build (Update Setup's Recopy, PrefL.CopyFromHereToUpdateFiles).
	///Open Dental's download controls, which did nothing in this program, are gone with this design. Setup (the menu) opens Update Setup.
	///UPDATE-SVC (docs/specs/update-service.md section 8.1): the Published row says whether the release is signed with the office's release key,
	///Updates here says whether this computer's updater installs it without an administrator, and Trust Release Key runs the updater's trust step
	///when it does not trust the published key yet.</summary>
	public partial class FormUpdate : FormODBase {
		private UpdateCheckResult _updateCheckResult;

		///<summary></summary>
		public FormUpdate() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormUpdate_Load(object sender, System.EventArgs e) {
			LayoutMenu();
			ShowResult(Evaluate());
		}

		///<summary>Reads the published release and evaluates it for this computer, as the startup check does.</summary>
		private UpdateCheckResult Evaluate() {
			ReleaseManifest releaseManifestPublished=ForkReleases.GetPublishedManifest(out string errorPublished);
			ReleaseIdentity releaseIdentityRunning=ForkReleases.GetRunningIdentity();
			UpdateCheckResult updateCheckResult=UpdateCheck.Evaluate(releaseManifestPublished,errorPublished,releaseIdentityRunning,
				PrefL.GetUpdateServerRole(),ODBuild.IsDebug(),PrefC.GetString(PrefName.WebServiceServerName));
			//The release version as About shows it, and when it was installed, from the update history as before.
			System.Reflection.Assembly assemblyProgram=typeof(FormUpdate).Assembly;
			updateCheckResult.ThisComputer=UpdateCheck.FormatRelease(AboutBoxInfo.GetReleaseVersion(assemblyProgram),releaseIdentityRunning.BuildId,
				releaseIdentityRunning.BuildUtc);
			UpdateHistory updateHistory=AboutBoxInfo.GetUpdateHistory(assemblyProgram);
			if(updateHistory!=null) {
				updateCheckResult.ThisComputer+=", "+Lan.g(this,"installed")+" "+updateHistory.DateTimeUpdated.ToShortDateString();
			}
			//UPDATE-SVC: the signature and this computer's updater (its service, the key it trusts: both readable without an administrator).
			ReleaseKeyRow releaseKeyRow=ReleaseKeys.GetPublishedKeyRow();
			PublishedSignatureState publishedSignatureState=releaseManifestPublished==null ? PublishedSignatureState.NothingPublished
				: ReleaseKeys.ReadPublishedSignatureState(releaseKeyRow);
			UpdaterClient updaterClient=new UpdaterClient();
			UpdateCheck.AddUpdater(updateCheckResult,publishedSignatureState,releaseKeyRow,updaterClient.GetService(),updaterClient.GetTrustedFingerprint());
			return updateCheckResult;
		}

		///<summary>Shows a result: the three facts, the state line and the action button, which is hidden when there is nothing to do. Publish This
		///Build is enabled only for a user with Update Install, as Recopy is.</summary>
		private void ShowResult(UpdateCheckResult updateCheckResult) {
			ShowResult(updateCheckResult,Security.IsAuthorized(EnumPermType.UpdateInstall,true));
		}

		///<summary>Shows the result; Publish This Build is enabled only for a user with Update Install (isPublishAllowed).</summary>
		private void ShowResult(UpdateCheckResult updateCheckResult,bool isPublishAllowed) {
			_updateCheckResult=updateCheckResult;
			labelThisComputerValue.Text=updateCheckResult.ThisComputer;
			labelPublishedValue.Text=Lan.g(this,updateCheckResult.Published);
			labelUpdateServerValue.Text=Lan.g(this,updateCheckResult.UpdateServer);
			labelUpdatesHereValue.Text=Lan.g(this,updateCheckResult.UpdatesHere);
			butTrust.Visible=updateCheckResult.ShowTrust;
			labelState.Text=Lan.g(this,updateCheckResult.Message);
			butAction.Visible=updateCheckResult.ActionText!="";
			butAction.Text=Lan.g(this,updateCheckResult.ActionText);
			butAction.Enabled=updateCheckResult.State!=UpdateCheckState.PublishAvailable || isPublishAllowed;
		}

		private void LayoutMenu() {
			menuMain.BeginUpdate();
			menuMain.Add(new MenuItemOD("Setup",menuItemSetup_Click));
			menuMain.EndUpdate();
		}

		private void menuItemSetup_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.UpdateInstall)) {
				return;
			}
			using FormUpdateSetup formUpdateSetup=new FormUpdateSetup();
			formUpdateSetup.ShowDialog();
		}

		private void butAction_Click(object sender,EventArgs e) {
			if(_updateCheckResult==null) {
				return;
			}
			if(_updateCheckResult.State==UpdateCheckState.UpdateAvailable) {
				//The startup pull itself: the download, its checks, the copier. The copier ends this program and starts the new one.
				PrefL.PullPublishedRelease(isSilent:false);
				ShowResult(Evaluate());
				return;
			}
			if(_updateCheckResult.State==UpdateCheckState.PublishAvailable) {
				if(!Security.IsAuthorized(EnumPermType.UpdateInstall)) {
					return;
				}
				Cursor=Cursors.WaitCursor;
				bool isPublished=PrefL.CopyFromHereToUpdateFiles(ForkVersions.CompatVersion,false,true,true);
				Cursor=Cursors.Default;
				if(isPublished) {
					MsgBox.Show(this,"This build is published. The other computers update to it.");
				}
				ShowResult(Evaluate());
			}
		}

		///<summary>The updater's trust step (design sections 4.5 and 6.2), ahead of the next update: UAC, the fingerprint, Yes. No program permission
		///beyond signing in: the gate is Windows' and the administrator's.</summary>
		private void butTrust_Click(object sender,EventArgs e) {
			if(PrefL.RunUpdaterTrustStep()) {
				MsgBox.Show(this,"This computer's updater trusts the release key. Updates need no administrator.");
			}
			ShowResult(Evaluate());
		}

		private void butShowUpdateHistory_Click(object sender,EventArgs e) {
			using FormUpdateHistory formUpdateHistory=new FormUpdateHistory();
			formUpdateHistory.ShowDialog();
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
	}
}

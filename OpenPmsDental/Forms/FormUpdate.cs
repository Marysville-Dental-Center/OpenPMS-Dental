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
	///when it does not trust the published key yet. On the named update server that holds the key, a published release of this build that is not
	///signed with it offers Sign and Publish (section 5.6), the same publish as Publish This Build.</summary>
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
			if(!PublishedReleaseL.TryLoad(this)) {//RD-9
				Close();
				return;
			}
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
			//A release 0.4 published over Remote Desktop names the session's client as its publisher: said so, never shown as the update server.
			UpdateCheck.MarkRemoteClientPublisher(updateCheckResult,releaseManifestPublished,ReleaseKeys.GetThisComputerName(),ODEnvironment.MachineName);
			//UPDATE-SVC: the signature and this computer's updater (its service, the key it trusts: both readable without an administrator).
			ReleaseKeyRow releaseKeyRow=ReleaseKeys.GetPublishedKeyRow();
			PublishedSignatureState publishedSignatureState=releaseManifestPublished==null ? PublishedSignatureState.NothingPublished
				: ReleaseKeys.ReadPublishedSignatureState(releaseKeyRow);
			UpdaterClient updaterClient=new UpdaterClient();
			UpdateCheck.AddUpdater(updateCheckResult,publishedSignatureState,releaseKeyRow,updaterClient.GetService(),updaterClient.GetTrustedFingerprint());
			//Section 5.6: the update server holding the key offers to sign its own published build.
			UpdateCheck.AddSigning(updateCheckResult,releaseManifestPublished,releaseIdentityRunning,publishedSignatureState,
				ReleaseKeys.GetSigningPlan(releaseKeyRow,IsThisComputer),PrefL.GetUpdateServerRole(),ODBuild.IsDebug());
			return updateCheckResult;
		}

		///<summary>Whether a name (the key row's computer) is this computer, by the rule the update server's role and the publish signer use.</summary>
		private static bool IsThisComputer(string name) {
			return !string.IsNullOrWhiteSpace(name) && ODEnvironment.IdIsThisComputer(name.Trim().ToLower());
		}

		///<summary>Shows a result: the three facts, the state line and the action button, which is hidden when there is nothing to do. Publish This
		///Build and Sign and Publish are enabled only for a user with Update Install, as Recopy is.</summary>
		private void ShowResult(UpdateCheckResult updateCheckResult) {
			ShowResult(updateCheckResult,Security.IsAuthorized(EnumPermType.UpdateInstall,true));
		}

		///<summary>Shows the result; Publish This Build and Sign and Publish are enabled only for a user with Update Install (isPublishAllowed).</summary>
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
			bool isPublish=updateCheckResult.State==UpdateCheckState.PublishAvailable || updateCheckResult.State==UpdateCheckState.SignAvailable;
			butAction.Enabled=!isPublish || isPublishAllowed;
		}

		///<summary>After an action. What was shown stays when the release can't be read, which was said.</summary>
		private void ShowAgain() {
			if(PublishedReleaseL.TryLoad(this)) {
				ShowResult(Evaluate());
			}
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
				ShowAgain();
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
				ShowAgain();
				return;
			}
			if(_updateCheckResult.State==UpdateCheckState.SignAvailable) {
				if(!Security.IsAuthorized(EnumPermType.UpdateInstall)) {
					return;
				}
				//Recopy's publish of this build: the signer helper signs it with the key on this computer (UAC asks), as at every publish here.
				Cursor=Cursors.WaitCursor;
				PrefL.CopyFromHereToUpdateFiles(ForkVersions.CompatVersion,false,true,true);
				Cursor=Cursors.Default;
				if(!PublishedReleaseL.TryLoad(this)) {//RD-9
					return;
				}
				UpdateCheckResult updateCheckResultAfter=Evaluate();
				if(updateCheckResultAfter.State!=UpdateCheckState.SignAvailable
					&& ReleaseKeys.ReadPublishedSignatureState(ReleaseKeys.GetPublishedKeyRow())==PublishedSignatureState.SignedWithPublishedKey)
				{
					MsgBox.Show(this,"The published release is signed with the office's release key. The other computers update without an administrator.");
				}
				ShowResult(updateCheckResultAfter);
			}
		}

		///<summary>The updater's trust step (design sections 4.5 and 6.2), ahead of the next update: UAC, the fingerprint, Yes. No program permission
		///beyond signing in: the gate is Windows' and the administrator's.</summary>
		private void butTrust_Click(object sender,EventArgs e) {
			if(PrefL.RunUpdaterTrustStep()) {
				MsgBox.Show(this,"This computer's updater trusts the release key. Updates need no administrator.");
			}
			ShowAgain();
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

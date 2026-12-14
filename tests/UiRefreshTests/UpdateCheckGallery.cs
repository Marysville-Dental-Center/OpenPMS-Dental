// The gallery of UPDATE-CHECK (docs/specs/update-check.md, sections 4 and 5; docs/port-notes/UPDATE-CHECK.md): Help > Update as FitGallery
// draws it in its states upd-update (a new version published: Update), upd-current (up to date: no button) and upd-publish (this computer may
// publish: Publish This Build, for a user with Update Install), the Alerts window with this computer's notice (state upd-notice), and Update
// Setup as Load leaves it (state upd-run: Open Dental's settings hidden, the interval 30). The before pictures are the old Help > Update as its
// Load left it (state upd-before, drawn from the commit before UPDATE-CHECK) and the old Update Setup in upd-run. UPDATE-SETUP's gallery draws
// Update Setup in upd-run too: before, with the settings Load hid; after, without them (docs/specs/update-setup.md).
// UPDATE-SVC's gallery (docs/specs/update-service.md sections 4.1 and 8.1): Help > Update with the signature and Updates here in upd-update
// (signed, this computer's updater trusts the key), upd-unsigned (not signed: an administrator once) and upd-trust (the updater does not trust
// the published key: Trust Release Key); Update Setup in upd-run (the update server named elsewhere, no key: Create Release Key disabled),
// upd-key (this computer is the update server and holds the key: Replace Release Key), upd-keyother (the key was made on a computer that is not
// the update server) and upd-noserver (no update server named). Section 5.6: Help > Update in upd-sign (the update server holds the key and
// runs the published build, which is not signed with it: Sign and Publish, for a user with Update Install).
// Fictional versions, build ids and computer names; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Workflow;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of Help > Update and the Alerts window (FitGallery, after its sample content).</summary>
	public static class UpdateCheckGallery {
		public const string WINDOW_UPDATE="OpenPmsDental.FormUpdate";
		public const string WINDOW_ALERTS="OpenPmsDental.FormAlerts";
		public const string WINDOW_SETUP="OpenPmsDental.FormUpdateSetup";
		///<summary>What Update Setup's Load hides, for the window before UPDATE-CHECK, which had no HideUnusedSettings (the same list).</summary>
		private static readonly string[] _arrayHiddenBefore={ "label1","textUpdateServerAddress","label3","textWebsitePath","groupBox1","checkShowMsi","label10" };
		public const string STATE_PREFIX="upd-";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		///<summary>A fictional release key: the P-256 base point as the public key (a valid point; nobody holds a private key for it here).</summary>
		private const string GALLERY_KEY_HEX="3059301306072a8648ce3d020106082a8648ce3d03010703420004"
			+"6b17d1f2e12c4247f8bce6e563a440f277037d812deb33a0f4a13945d898c296"
			+"4fe342e2fe1a7f9b8ee7eb4a7c0f9e162bce33576b315ececbb6406837bf51f5";

		private static ReleaseKeyRow GetGalleryKeyRow(string computer) {
			return ReleaseKeyRow.Create(Convert.FromHexString(GALLERY_KEY_HEX),ReleaseKeyProvider.Platform,computer,new DateTime(2026,12,13,18,4,11,DateTimeKind.Utc));
		}

		public static bool IsState(string window,string state) {
			return (window==WINDOW_UPDATE || window==WINDOW_ALERTS || window==WINDOW_SETUP) && state.StartsWith(STATE_PREFIX,StringComparison.Ordinal);
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			if(window==WINDOW_SETUP) {
				//UPDATE-SETUP: the window without those settings has neither the controls nor HideUnusedSettings; the windows before it are drawn as
				//their Load left them.
				MethodInfo methodHide=form.GetType().GetMethod("HideUnusedSettings",FLAGS);
				if(methodHide!=null) {
					methodHide.Invoke(form,null);
				}
				else {
					foreach(string name in _arrayHiddenBefore) {
						Control? control=Find(root,name);
						if(control!=null) {
							control.Visible=false;
						}
					}
				}
				Control? textMinutes=Find(root,"textUpdateCheckMinutes");
				if(textMinutes!=null) {
					textMinutes.Text=UpdateCheck.INTERVAL_MINUTES_DEFAULT.ToString(System.Globalization.CultureInfo.CurrentCulture);
				}
				//UPDATE-SVC: the update server and the release key rows, as Load fills them from the database.
				MethodInfo? methodShowKey=form.GetType().GetMethod("ShowReleaseKey",FLAGS);
				if(methodShowKey!=null) {
					string updateServerName=state=="upd-noserver" ? "" : "UPDATE-SERVER";
					ReleaseKeyRow? releaseKeyRow=state=="upd-key" ? GetGalleryKeyRow("UPDATE-SERVER")
						: state=="upd-keyother" ? GetGalleryKeyRow("WORKSTATION-01") : null;
					Func<string,bool> funcIsThisComputer=x => state=="upd-key" && x=="UPDATE-SERVER";
					methodShowKey.Invoke(form,new object?[] { updateServerName,releaseKeyRow,funcIsThisComputer });
				}
				return;
			}
			if(window==WINDOW_UPDATE && state=="upd-before") {
				//The window before UPDATE-CHECK as its Load left it (FormUpdate_Load of 8dfee2bdd): the version line, the message, the area under it cut.
				Find(root,"labelVersion")!.Text="Using Version: 0.3.1  Since: 12/7/2026";
				Find(root,"panelClassic")!.Visible=false;
				Find(root,"butCheck2")!.Visible=false;
				Control textMessage=Find(root,"textConnectionMessage")!;
				textMessage.Text="Checking for updates with Open Dental is not available in this build. Install new versions manually.\r\n"
					+"After a new version is installed on one computer, the other computers update themselves from this database.";
				Control controlClient=(Control?)form.GetType().GetField("PanelClient",FLAGS)?.GetValue(form) ?? form;
				object layoutManager=form.GetType().GetField("LayoutManager",FLAGS)!.GetValue(form)!;
				int pad=(int)layoutManager.GetType().GetMethod("Scale",new[] { typeof(float) })!.Invoke(layoutManager,new object[] { 8f })!;
				form.Height-=controlClient.ClientSize.Height-textMessage.Bottom-pad;
				return;
			}
			if(window==WINDOW_ALERTS) {
				form.GetType().GetField("ListAlertItems",FLAGS)!.SetValue(form,new List<AlertItem>());
				form.GetType().GetField("ListAlertReads",FLAGS)!.SetValue(form,new List<AlertRead>());
				form.GetType().GetField("UpdateNotice",FLAGS)!.SetValue(form,UpdateCheck.GetNoticeText("0.4"));
				form.GetType().GetMethod("FillGrid",FLAGS)!.Invoke(form,null);
				//The notice selected, as staff see it before Open: Open enabled, the window it opens named.
				object grid=form.GetType().GetField("gridMain",FLAGS)!.GetValue(form)!;
				grid.GetType().GetMethod("SetSelected",new[] { typeof(int),typeof(bool) })!.Invoke(grid,new object[] { 0,true });
				form.GetType().GetMethod("UpdateButtons",FLAGS)!.Invoke(form,null);
				return;
			}
			ReleaseIdentity releaseIdentityRunning=new ReleaseIdentity { ReleaseVersion="0.3.1",BuildId="783970fd4ac0aa11",
				BuildUtc=new DateTime(2026,12,7,15,36,0,DateTimeKind.Utc) };
			ReleaseManifest releaseManifestPublished=new ReleaseManifest { ReleaseVersion="0.4",BuildId="5c2e9b17d3f0bb22",
				BuildUtc=new DateTime(2026,12,12,14,2,0,DateTimeKind.Utc),PublishedUtc=new DateTime(2026,12,12,14,20,0,DateTimeKind.Utc),
				PublishedBy="WORKSTATION-01" };
			UpdateCheckResult updateCheckResult;
			switch(state) {
				case "upd-current":
					releaseManifestPublished.ReleaseVersion=releaseIdentityRunning.ReleaseVersion;
					releaseManifestPublished.BuildId=releaseIdentityRunning.BuildId;
					releaseManifestPublished.BuildUtc=releaseIdentityRunning.BuildUtc;
					updateCheckResult=UpdateCheck.Evaluate(releaseManifestPublished,"",releaseIdentityRunning,UpdateServerRole.OtherComputer,false,"WORKSTATION-01");
					break;
				case "upd-sign":
					releaseManifestPublished.ReleaseVersion=releaseIdentityRunning.ReleaseVersion;
					releaseManifestPublished.BuildId=releaseIdentityRunning.BuildId;
					releaseManifestPublished.BuildUtc=releaseIdentityRunning.BuildUtc;
					releaseManifestPublished.PublishedBy="UPDATE-SERVER";
					updateCheckResult=UpdateCheck.Evaluate(releaseManifestPublished,"",releaseIdentityRunning,UpdateServerRole.ThisComputer,false,"UPDATE-SERVER");
					break;
				case "upd-publish":
					updateCheckResult=UpdateCheck.Evaluate(releaseManifestPublished,"",new ReleaseIdentity { ReleaseVersion="0.4",BuildId="9a8b7c6d5e4f3321",
						BuildUtc=new DateTime(2026,12,12,16,45,0,DateTimeKind.Utc) },UpdateServerRole.ThisComputer,false,"WORKSTATION-01");
					break;
				default:
					updateCheckResult=UpdateCheck.Evaluate(releaseManifestPublished,"",releaseIdentityRunning,UpdateServerRole.OtherComputer,false,"WORKSTATION-01");
					break;
			}
			if(state!="upd-publish") {
				updateCheckResult.ThisComputer+=", installed 12/7/2026";
			}
			//UPDATE-SVC: the signature and this computer's updater.
			ReleaseKeyRow releaseKeyRowGallery=GetGalleryKeyRow("WORKSTATION-01");
			UpdaterServiceInfo updaterServiceInfo=new UpdaterServiceInfo { IsInstalled=true,IsRunning=true,ProcessId=4242 };
			switch(state) {
				case "upd-unsigned":
					UpdateCheck.AddUpdater(updateCheckResult,PublishedSignatureState.NotSigned,releaseKeyRowGallery,updaterServiceInfo,releaseKeyRowGallery.Fingerprint);
					break;
				case "upd-sign":
					UpdateCheck.AddUpdater(updateCheckResult,PublishedSignatureState.NotSigned,releaseKeyRowGallery,updaterServiceInfo,releaseKeyRowGallery.Fingerprint);
					UpdateCheck.AddSigning(updateCheckResult,releaseManifestPublished,releaseIdentityRunning,PublishedSignatureState.NotSigned,
						ReleaseSigningPlan.ThisComputer,UpdateServerRole.ThisComputer,false);
					break;
				case "upd-trust":
					UpdateCheck.AddUpdater(updateCheckResult,PublishedSignatureState.SignedWithPublishedKey,releaseKeyRowGallery,updaterServiceInfo,"");
					break;
				default:
					UpdateCheck.AddUpdater(updateCheckResult,PublishedSignatureState.SignedWithPublishedKey,releaseKeyRowGallery,updaterServiceInfo,
						releaseKeyRowGallery.Fingerprint);
					break;
			}
			//Publish This Build as a user with Update Install sees it (enabled); the other states do not depend on it.
			form.GetType().GetMethod("ShowResult",FLAGS,null,new[] { typeof(UpdateCheckResult),typeof(bool) },null)!.Invoke(form,new object[] { updateCheckResult,true });
		}

		private static Control? Find(Control root,string name) {
			Control[] arrayControls=root.Controls.Find(name,true);
			return arrayControls.Length==0 ? null : arrayControls[0];
		}
	}
}

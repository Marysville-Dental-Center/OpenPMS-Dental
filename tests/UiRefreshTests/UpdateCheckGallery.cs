// The gallery of UPDATE-CHECK (docs/specs/update-check.md, sections 4 and 5; docs/port-notes/UPDATE-CHECK.md): Help > Update as FitGallery
// draws it in its states upd-update (a new version published: Update), upd-current (up to date: no button) and upd-publish (this computer may
// publish: Publish This Build, for a user with Update Install), the Alerts window with this computer's notice (state upd-notice), and Update
// Setup as Load leaves it (state upd-run: Open Dental's settings hidden, the interval 30). The before pictures are the old Help > Update as its
// Load left it (state upd-before, drawn from the commit before UPDATE-CHECK) and the old Update Setup in upd-run. UPDATE-SETUP's gallery draws
// Update Setup in upd-run too: before, with the settings Load hid; after, without them (docs/specs/update-setup.md).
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
			//Publish This Build as a user with Update Install sees it (enabled); the other states do not depend on it.
			form.GetType().GetMethod("ShowResult",FLAGS,null,new[] { typeof(UpdateCheckResult),typeof(bool) },null)!.Invoke(form,new object[] { updateCheckResult,true });
		}

		private static Control? Find(Control root,string name) {
			Control[] arrayControls=root.Controls.Find(name,true);
			return arrayControls.Length==0 ? null : arrayControls[0];
		}
	}
}

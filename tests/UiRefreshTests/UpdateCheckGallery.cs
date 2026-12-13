// The gallery of UPDATE-CHECK (docs/specs/update-check.md, sections 4 and 5; docs/port-notes/UPDATE-CHECK.md): Help > Update as FitGallery
// draws it in its states upd-update (a new version published: Update), upd-current (up to date: no button) and upd-publish (this computer may
// publish: Publish This Build), and the Alerts window with this computer's notice (state upd-notice). Update Setup's new row needs no state.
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
		public const string STATE_PREFIX="upd-";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static bool IsState(string window,string state) {
			return (window==WINDOW_UPDATE || window==WINDOW_ALERTS) && state.StartsWith(STATE_PREFIX,StringComparison.Ordinal);
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			if(window==WINDOW_ALERTS) {
				form.GetType().GetField("ListAlertItems",FLAGS)!.SetValue(form,new List<AlertItem>());
				form.GetType().GetField("ListAlertReads",FLAGS)!.SetValue(form,new List<AlertRead>());
				form.GetType().GetField("UpdateNotice",FLAGS)!.SetValue(form,UpdateCheck.GetNoticeText("0.4"));
				form.GetType().GetMethod("FillGrid",FLAGS)!.Invoke(form,null);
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
			form.GetType().GetMethod("ShowResult",FLAGS)!.Invoke(form,new object[] { updateCheckResult });
		}
	}
}

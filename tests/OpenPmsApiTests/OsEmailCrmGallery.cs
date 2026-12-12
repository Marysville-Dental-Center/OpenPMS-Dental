// OS-EMAIL and OS-OPTOUT (docs/specs/od-service-jobs-api.md, section 6): Setup > CRM with the communication part's new Email group, the
// practice's unsubscribe page (Comm.Email.UnsubscribePageUrl), which the window draws from the OpenPMS API's settings catalog with no change of
// its own. Before: the catalog without the entry; after: with it, not set (as a new practice has it, when bulk e-mail is refused) and set.
// The link's lifetime (Comm.Email.UnsubscribeLinkDays) is a constant, which the window does not list.
// Opt-in: OPMS_OSEMAIL_GALLERY names the folder. Files <before|after>/crm-settings-<state>-<100|150>.png. Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class OsEmailCrmGallery {
		[TestMethod]
		public void Gallery_CrmSettings_UnsubscribePage() {
			string? folder=Environment.GetEnvironmentVariable(OsEmailGalleryNames.VARIABLE_FOLDER);
			if(string.IsNullOrWhiteSpace(folder)) {
				Assert.Inconclusive("Opt-in: set "+OsEmailGalleryNames.VARIABLE_FOLDER+" to a folder.");
			}
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					Assert.Inconclusive("WPF draws nothing in this session (disconnected or locked).");
				}
				foreach((string side,string state) in new[] { ("before","catalog"),("after","not-set"),("after","set") }) {
					string folderSide=Path.Combine(folder!,side);
					Directory.CreateDirectory(folderSide);
					foreach(float scale in new[] { 1f,1.5f }) {
						FrmCrmSettings frmCrmSettings=Build(state);
						WpfGalleryKit.Render(frmCrmSettings,Path.Combine(folderSide,"crm-settings-"+(side=="before" ? "not-set" : state)+"-"
							+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}

		///<summary>The e-mail how-to's picture (docs/how-to/set-up-email-through-the-openpms-api.md): Setup > CRM with the unsubscribe page set,
		///at 100%. Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder; file howto-email-unsubscribe-page.png. (The CRM how-to's howto-crm-setup.png
		///is CrmWindowGallery's.)</summary>
		[TestMethod]
		public void HowToScreenshot_UnsubscribePage() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrWhiteSpace(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder!);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					Assert.Inconclusive("WPF draws nothing in this session (disconnected or locked).");
				}
				WpfGalleryKit.Render(Build("set"),Path.Combine(folder!,"howto-email-unsubscribe-page.png"),1f);
			});
		}

		[TestMethod]
		public void CrmSettings_ListsTheUnsubscribePage_NotTheConstant() {
			WpfGalleryKit.RunSta(() => {
				FrmCrmSettings frmCrmSettings=Build("not-set");
				Assert.AreEqual(0,WpfGalleryKit.Audit(frmCrmSettings).Count(x => x.Contains("Unsubscribe")),"Nothing of the new row is cut or overlaps.");
			});
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(Section("not-set"),ApiSettingReferences.None);
			Assert.AreEqual("Unsubscribe page",apiSettingsEditor.GetRow("Comm.Email.UnsubscribePageUrl").Label);
			Assert.IsFalse(apiSettingsEditor.Rows.Any(x => x.Key=="Comm.Email.UnsubscribeLinkDays"));
		}

		///<summary>Setup > CRM as CrmWindowGallery draws it, with the communication part's section: "catalog" without the Email group (before),
		///"not-set" with it and no page, "set" with the practice's page.</summary>
		private static FrmCrmSettings Build(string state) {
			ApiSettingsWindowData apiSettingsWindowData=new ApiSettingsWindowData { Address="api.example.com",FuncIsAuthorized=x => true };
			FrmCrmSettings frmCrmSettings=new FrmCrmSettings(60,10,(x,y) => false,apiSettingsWindowData,Section(state));
			WpfGalleryKit.RaiseLoad(frmCrmSettings);
			return frmCrmSettings;
		}

		private static ApiSettingsSection Section(string state) {
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.SetValue("Comm","Comm.LeadSources",new JsonArray("Website","A friend","Insurance directory","Sign out front"));
			if(state=="set") {
				fakeSettingsApi.SetValue("Comm","Comm.Email.UnsubscribePageUrl",JsonValue.Create("https://www.example.com/unsubscribe"));
			}
			ApiSettingsSection apiSettingsSection=fakeSettingsApi.MakeSection("Comm");
			if(state=="catalog") {
				apiSettingsSection.Entries.RemoveAll(x => x.Key.StartsWith("Comm.Email.",StringComparison.Ordinal));
				apiSettingsSection.Values.Remove("Comm.Email.UnsubscribePageUrl");
			}
			return apiSettingsSection;
		}
	}

	///<summary>The OS-EMAIL gallery's folder variable, shared with tests/UiRefreshTests/OsEmailGallery.cs (the same folder).</summary>
	internal static class OsEmailGalleryNames {
		public const string VARIABLE_FOLDER="OPMS_OSEMAIL_GALLERY";
	}
}

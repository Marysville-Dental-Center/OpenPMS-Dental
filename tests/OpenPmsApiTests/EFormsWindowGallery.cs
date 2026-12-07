// API-SET-1 (docs/specs/api-practice-settings.md, section 4): the gallery and the layout audit of Setup > eForms with its Settings and Patient App
// tabs, and of Edit Setting on the entries those tabs add (a number with its unit, a choice, a list of problems, a derived entry's message). The real
// windows with fictional forms and the fake API's catalog, no network and no database. The audit runs everywhere; the pictures are opt-in
// (OPMS_APISET1_GALLERY: <window>-<state>-<100|150>.png; OPMS_UI_DOC_SCREENSHOTS: the how-to pictures) and need a connected desktop.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EFormsWindowGallery {
		///<summary>Every window and state of the gallery, by its file name.</summary>
		private static readonly string[] _arrayStates={
			"eforms-noapi","eforms-forms","eforms-settings","eforms-settings-changed","eforms-patientapp","eforms-patientapp-off","eforms-notanswering",
			"setting-integer","setting-choice","setting-referencelist",
		};

		[TestMethod]
		public void Gallery_EFormsWindow_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_APISET1_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_APISET1_GALLERY names the folder for Setup > eForms' pictures.");
			}
			Directory.CreateDirectory(folder!);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run the gallery on a "
						+"connected desktop.");
				}
				foreach(string state in _arrayStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						WpfGalleryKit.Render(CreateWindow(state),Path.Combine(folder!,state+"-"+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}

		///<summary>The how-to pictures (docs/how-to/set-up-patient-forms-and-the-patient-app.md), at 100%. Opt-in: OPMS_UI_DOC_SCREENSHOTS names the
		///folder (docs/screenshots/README.md).</summary>
		[TestMethod]
		public void HowToScreenshots_EForms() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder!);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run it on a connected desktop.");
				}
				WpfGalleryKit.Render(CreateWindow("eforms-settings"),Path.Combine(folder!,"howto-eforms-settings.png"),1f);
				WpfGalleryKit.Render(CreateWindow("eforms-patientapp"),Path.Combine(folder!,"howto-eforms-patient-app.png"),1f);
				WpfGalleryKit.Render(CreateWindow("setting-referencelist"),Path.Combine(folder!,"howto-eforms-edit-setting.png"),1f);
			});
		}

		[TestMethod]
		public void LayoutAudit_EveryState_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			WpfGalleryKit.RunSta(() => {
				foreach(string state in _arrayStates) {
					listProblems.AddRange(WpfGalleryKit.Audit(CreateWindow(state)).Select(x => state+": "+x));
				}
			});
			File.WriteAllLines(Path.Combine(Path.GetTempPath(),"EFormsLayoutAudit.txt"),listProblems);
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" layout problem(s): "+string.Join(" | ",listProblems));
			}
		}

		///<summary>Without an API address the window is Open Dental's list of forms, no tabs; with one, the list is the Forms tab beside Settings and
		///Patient App, each drawn from its part of the catalog (Constant entries left out, Derived ones shown).</summary>
		[TestMethod]
		public void Tabs_OnlyWithAnApiAddress_EachFromItsPart() {
			WpfGalleryKit.RunSta(() => {
				FrmEFormDefs frmEFormDefsNoApi=(FrmEFormDefs)CreateWindow("eforms-noapi");
				Assert.IsFalse(Field<WpfControls.UI.TabControl>(frmEFormDefsNoApi,"tabControl").Visible,"No tabs without an API address.");
				Assert.AreEqual(4,Field<WpfControls.UI.Grid>(frmEFormDefsNoApi,"gridMain").ListGridRows.Count);
				FrmEFormDefs frmEFormDefs=(FrmEFormDefs)CreateWindow("eforms-settings");
				Assert.IsTrue(Field<WpfControls.UI.TabControl>(frmEFormDefs,"tabControl").Visible);
				Assert.AreEqual(4,Field<WpfControls.UI.Grid>(frmEFormDefs,"gridMain").ListGridRows.Count,"The forms, now in the Forms tab.");
				List<string> listSettings=GetCells(Field<WpfControls.UI.Grid>(frmEFormDefs,"gridSettings"));
				CollectionAssert.Contains(listSettings,"Patients younger than this need a guardian's signature");
				CollectionAssert.Contains(listSettings,"Signed treatment plans");
				CollectionAssert.DoesNotContain(listSettings,"An unsigned form is kept for","A constant is not shown.");
				List<string> listPatientApp=GetCells(Field<WpfControls.UI.Grid>(frmEFormDefs,"gridPatientApp"));
				CollectionAssert.Contains(listPatientApp,"Problems listed as dental conditions");
				FrmEFormDefs frmEFormDefsOff=(FrmEFormDefs)CreateWindow("eforms-patientapp-off");
				Assert.IsFalse(Field<WpfControls.UI.Grid>(frmEFormDefsOff,"gridPatientApp").Visible);
				StringAssert.Contains(Field<WpfControls.UI.Label>(frmEFormDefsOff,"labelPatientAppMessage").Text,"turned off");
				Assert.IsTrue(Field<WpfControls.UI.Grid>(frmEFormDefsOff,"gridSettings").Visible,"The other tab is unaffected.");
			});
		}

		private static List<string> GetCells(WpfControls.UI.Grid grid) {
			return grid.ListGridRows.SelectMany(x => x.Cells.Select(y => y.Text)).ToList();
		}

		private static T Field<T>(object instance,string name) {
			return (T)instance.GetType().GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(instance)!;
		}

		///<summary>The practice's records the tabs name (fictional).</summary>
		private static ApiSettingReferences GetReferences() {
			return ApiSettingReferences.FromLists(new Dictionary<string,List<ApiSettingChoice>> {
				{ "Definition:ImageCats",new List<ApiSettingChoice> { new ApiSettingChoice(61,"Insurance"),new ApiSettingChoice(62,"Treatment Plans"),
					new ApiSettingChoice(63,"Consent Forms") } },
				{ "DiseaseDef",new List<ApiSettingChoice> { new ApiSettingChoice(31,"Bruxism"),new ApiSettingChoice(32,"Dry mouth"),
					new ApiSettingChoice(34,"Sensitive teeth"),new ApiSettingChoice(35,"Gum disease"),new ApiSettingChoice(33,"Old condition",isHidden:true) } },
				{ "Carrier",new List<ApiSettingChoice> { new ApiSettingChoice(12,"Example Dental Plan") } },
				{ "TaskList",new List<ApiSettingChoice> { new ApiSettingChoice(4,"Front desk"),new ApiSettingChoice(5,"Office manager") } },
				{ "EFormDef",new List<ApiSettingChoice> { new ApiSettingChoice(1,"Patient Registration"),new ApiSettingChoice(2,"Medical History") } },
			});
		}

		private static List<EFormDef> GetForms() {
			return new List<EFormDef> {
				new EFormDef { EFormDefNum=1,Description="Patient Registration",FormType=EnumEFormType.PatientForm },
				new EFormDef { EFormDefNum=2,Description="Medical History",FormType=EnumEFormType.MedicalHistory },
				new EFormDef { EFormDefNum=3,Description="Consent for Treatment",FormType=EnumEFormType.Consent },
				new EFormDef { EFormDefNum=4,Description="Financial Policy",FormType=EnumEFormType.PatientForm },
			};
		}

		private static ApiSettingsWindowData CreateData(string state) {
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			ApiSettingsWindowData apiSettingsWindowData=new ApiSettingsWindowData();
			apiSettingsWindowData.Address="pms.example.com:8443";
			apiSettingsWindowData.References=GetReferences();
			apiSettingsWindowData.FuncIsAuthorized=x => true;
			apiSettingsWindowData.SectionsPreloaded=new Dictionary<string,ApiSettingsSection>(StringComparer.Ordinal) {
				{ ApiSettingsParts.Forms,fakeSettingsApi.MakeSection("Forms") },
				{ ApiSettingsParts.PatientMe,fakeSettingsApi.MakeSection("PatientMe") },
			};
			if(state=="eforms-patientapp-off") {
				apiSettingsWindowData.SectionsPreloaded[ApiSettingsParts.PatientMe]=ApiSettingsSection.NotServed(ApiSettingsParts.PatientMe,
					"The OpenPMS API at pms.example.com:8443 has the patient app part turned off.");
			}
			if(state=="eforms-notanswering") {
				string message="The OpenPMS API at pms.example.com:8443 is not answering. Try again later; the forms can be edited meanwhile.";
				apiSettingsWindowData.SectionsPreloaded[ApiSettingsParts.Forms]=ApiSettingsSection.NotServed(ApiSettingsParts.Forms,message);
				apiSettingsWindowData.SectionsPreloaded[ApiSettingsParts.PatientMe]=ApiSettingsSection.NotServed(ApiSettingsParts.PatientMe,message);
			}
			return apiSettingsWindowData;
		}

		///<summary>A window in a state, laid out (its Load raised), with fictional values.</summary>
		private static System.Windows.FrameworkElement CreateWindow(string state) {
			if(state.StartsWith("eforms-",StringComparison.Ordinal)) {
				FrmEFormDefs frmEFormDefs=new FrmEFormDefs(state=="eforms-noapi" ? null! : CreateData(state),GetForms());
				WpfGalleryKit.RaiseLoad(frmEFormDefs);
				if(state=="eforms-settings-changed") {
					ApiSettingsTab apiSettingsTab=Field<ApiSettingsTab>(frmEFormDefs,"_apiSettingsTabForms");
					apiSettingsTab.Editor!.SetValue("Forms.MinorAge","16");
					apiSettingsTab.Editor!.SetValue("Forms.MinorsSignRemotely","true");
					typeof(ApiSettingsTab).GetMethod("Fill",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(apiSettingsTab,null);
				}
				frmEFormDefs.SelectTab(state.StartsWith("eforms-settings",StringComparison.Ordinal) || state=="eforms-notanswering" ? 1
					: state.StartsWith("eforms-patientapp",StringComparison.Ordinal) ? 2 : 0);
				return frmEFormDefs;
			}
			string part=state=="setting-integer" ? ApiSettingsParts.Forms : ApiSettingsParts.PatientMe;
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(new FakeSettingsApi().MakeSection(part),GetReferences());
			string key=state=="setting-integer" ? "Forms.MinorAge" : state=="setting-choice" ? "PatientMe.HealthHistory.DentalAnxietyChartedFrom"
				: "PatientMe.HealthHistory.DentalConditions";
			FrmApiSettingEdit frmApiSettingEdit=new FrmApiSettingEdit(apiSettingsEditor,apiSettingsEditor.GetRow(key));
			WpfGalleryKit.RaiseLoad(frmApiSettingEdit);
			return frmApiSettingEdit;
		}
	}
}

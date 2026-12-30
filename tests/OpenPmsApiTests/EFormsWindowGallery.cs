// API-SET-1 (docs/specs/api-practice-settings.md, section 4): the gallery and the layout audit of Setup > Forms and Notes > eForms with its Settings and Patient App
// tabs, and of Edit Setting on the entries those tabs add (a number with its unit, a choice, a list of problems, a derived entry's message). The real
// windows with fictional forms and the fake API's catalog, no network and no database. The audit runs everywhere; the pictures are opt-in
// (OPMS_APISET1_GALLERY: <window>-<state>-<100|150>.png; OPMS_UI_DOC_SCREENSHOTS: the how-to pictures) and need a connected desktop.
// API-SET-2 (section 5): the Due Rules tab (its rules, and the reason when the API does not serve them), the Forms tab's Due when column, and Edit
// Due Rule for a new rule and for each trigger (with and without clinics, with a task when signed).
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
using OpenPmsDentalBusiness.Api.Forms;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EFormsWindowGallery {
		///<summary>Every window and state of the gallery, by its file name.</summary>
		private static readonly string[] _arrayStates={
			"eforms-noapi","eforms-forms","eforms-settings","eforms-settings-changed","eforms-patientapp","eforms-patientapp-off","eforms-notanswering",
			"setting-integer","setting-choice","setting-referencelist",
			"eforms-duerules","eforms-duerules-notserved",
			"duerule-new","duerule-appointment","duerule-treatment","duerule-discountplan","duerule-interval-noclinics",
		};

		[TestMethod]
		public void Gallery_EFormsWindow_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_APISET1_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_APISET1_GALLERY names the folder for Setup > Forms and Notes > eForms' pictures.");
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
				WpfGalleryKit.Render(CreateWindow("eforms-duerules"),Path.Combine(folder!,"howto-eforms-due-rules.png"),1f);
				WpfGalleryKit.Render(CreateWindow("duerule-treatment"),Path.Combine(folder!,"howto-eforms-edit-due-rule.png"),1f);
				WpfGalleryKit.Render(CreateWindow("eforms-forms"),Path.Combine(folder!,"howto-eforms-due-when.png"),1f);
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
				Assert.AreEqual(GetForms().Count,Field<WpfControls.UI.Grid>(frmEFormDefsNoApi,"gridMain").ListGridRows.Count);
				FrmEFormDefs frmEFormDefs=(FrmEFormDefs)CreateWindow("eforms-settings");
				Assert.IsTrue(Field<WpfControls.UI.TabControl>(frmEFormDefs,"tabControl").Visible);
				Assert.AreEqual(GetForms().Count,Field<WpfControls.UI.Grid>(frmEFormDefs,"gridMain").ListGridRows.Count,"The forms, now in the Forms tab.");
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

		///<summary>API-SET-2: the Due Rules tab and the Forms tab's Due when column come with the due rules; when the API does not serve them the tab
		///says why and the Forms tab is Open Dental's list; without an API address there is neither.</summary>
		[TestMethod]
		public void DueRules_TabAndDueWhenColumn_OnlyWhenServed() {
			WpfGalleryKit.RunSta(() => {
				FrmEFormDefs frmEFormDefs=(FrmEFormDefs)CreateWindow("eforms-duerules");
				WpfControls.UI.TabControl tabControl=Field<WpfControls.UI.TabControl>(frmEFormDefs,"tabControl");
				CollectionAssert.AreEqual(new[] { "Forms","Due Rules","Settings","Patient App" },
					tabControl.Items.Cast<System.Windows.Controls.TabItem>().Select(x => x.Header.ToString()).ToList());
				WpfControls.UI.Grid gridDueRules=Field<WpfControls.UI.Grid>(frmEFormDefs,"gridDueRules");
				Assert.IsTrue(gridDueRules.Visible);
				Assert.AreEqual(GetRules().Count,gridDueRules.ListGridRows.Count);
				CollectionAssert.AreEqual(new[] { "Form","Due when","Ages","Clinic","Before visit","Staff only" },
					Enumerable.Range(0,gridDueRules.Columns.Count).Select(x => gridDueRules.Columns[x].Heading).ToList());
				List<string> listCells=GetCells(gridDueRules);
				CollectionAssert.Contains(listCells,"Planned treatment D2740-D2799, D6010-D6199, once");
				CollectionAssert.Contains(listCells,"North");
				WpfControls.UI.Grid gridMain=Field<WpfControls.UI.Grid>(frmEFormDefs,"gridMain");
				Assert.AreEqual(2,gridMain.Columns.Count);
				Assert.AreEqual("Due when",gridMain.Columns[1].Heading);
				Assert.AreEqual("Every patient, every 365 days; Before visits of New Patient Exam, each visit",gridMain.ListGridRows[1].Cells[1].Text);
				Assert.AreEqual("",gridMain.ListGridRows.Single(x => x.Cells[0].Text=="Emergency Contact").Cells[1].Text,"A form no rule makes due: blank.");
				FrmEFormDefs frmEFormDefsNotServed=(FrmEFormDefs)CreateWindow("eforms-duerules-notserved");
				Assert.IsFalse(Field<WpfControls.UI.Grid>(frmEFormDefsNotServed,"gridDueRules").Visible);
				Assert.IsFalse(Field<WpfControls.UI.Button>(frmEFormDefsNotServed,"butAddRule").Visible);
				StringAssert.Contains(Field<WpfControls.UI.Label>(frmEFormDefsNotServed,"labelDueRulesMessage").Text,"does not offer the forms' due rules");
				WpfControls.UI.Grid gridMainNotServed=Field<WpfControls.UI.Grid>(frmEFormDefsNotServed,"gridMain");
				Assert.AreEqual(1,gridMainNotServed.Columns.Count,"No Due when column without the rules.");
				Assert.AreEqual(GetForms().Count,gridMainNotServed.ListGridRows.Count,"The forms are listed as ever.");
				FrmEFormDefs frmEFormDefsNoApi=(FrmEFormDefs)CreateWindow("eforms-noapi");
				Assert.AreEqual(1,Field<WpfControls.UI.Grid>(frmEFormDefsNoApi,"gridMain").Columns.Count);
				FrmEFormDefs frmEFormDefsNoRules=new FrmEFormDefs(CreateData("eforms-settings",hasFormsRules:false),GetForms());
				WpfGalleryKit.RaiseLoad(frmEFormDefsNoRules);
				Assert.IsFalse(Field<WpfControls.UI.TabControl>(frmEFormDefsNoRules,"tabControl").Items.Cast<object>()
					.Any(x => x is WpfControls.UI.TabPage tabPage && tabPage.Name=="tabDueRules"),"No Due Rules tab without its data.");
			});
		}

		///<summary>API-SET-2: Edit Due Rule shows only the chosen trigger's rows; a saved rule's form and trigger are shown, not offered; its rows read back
		///as the rule (each trigger); a new rule's trigger can be chosen.</summary>
		[TestMethod]
		public void DueRuleEdit_OnlyTheTriggersRows_SavedRuleReadBack() {
			WpfGalleryKit.RunSta(() => {
				FormsRuleChoices formsRuleChoices=GetChoices(hasClinics:true);
				foreach(FormsRule formsRule in GetRules()) {
					FrmFormsDueRuleEdit frmFormsDueRuleEdit=new FrmFormsDueRuleEdit(formsRuleChoices,formsRule,0,null,x => true);
					WpfGalleryKit.RaiseLoad(frmFormsDueRuleEdit);
					Assert.IsFalse(Field<WpfControls.UI.ComboBox>(frmFormsDueRuleEdit,"comboForm").Visible);
					Assert.IsTrue(Field<WpfControls.UI.Label>(frmFormsDueRuleEdit,"labelFormValue").Visible);
					Assert.IsFalse(Field<WpfControls.UI.ComboBox>(frmFormsDueRuleEdit,"comboTrigger").Visible);
					foreach(string trigger in FormsTriggers.All) {
						Assert.AreEqual(trigger==formsRule.Trigger,Field<WpfControls.UI.Panel>(frmFormsDueRuleEdit,"panel"+trigger).Visibility
							==System.Windows.Visibility.Visible,formsRule.Trigger+": the panel of "+trigger);
					}
					FormsRuleUpdate? formsRuleUpdate=FormsRuleLogic.ToUpdate(frmFormsDueRuleEdit.GetDraftShown(),formsRuleChoices,formsRule,
						out List<string> listNullFields);
					Assert.IsNull(formsRuleUpdate,formsRule.Trigger+": the rows read back as the rule, so OK sends nothing.");
					Assert.AreEqual(0,listNullFields.Count);
				}
				FrmFormsDueRuleEdit frmFormsDueRuleEditNew=new FrmFormsDueRuleEdit(formsRuleChoices,null,3,null,x => true);
				WpfGalleryKit.RaiseLoad(frmFormsDueRuleEditNew);
				Assert.IsTrue(Field<WpfControls.UI.ComboBox>(frmFormsDueRuleEditNew,"comboForm").Visible);
				Assert.AreEqual(3,frmFormsDueRuleEditNew.GetDraftShown().EFormDefNum,"The form selected in the Forms tab.");
				Assert.AreEqual(FormsTriggers.Patient,frmFormsDueRuleEditNew.GetDraftShown().Trigger);
				Assert.IsTrue(frmFormsDueRuleEditNew.GetDraftShown().RequiredBeforeVisit);
				FrmFormsDueRuleEdit frmFormsDueRuleEditNoClinics=new FrmFormsDueRuleEdit(GetChoices(hasClinics:false),null,1,null,x => true);
				WpfGalleryKit.RaiseLoad(frmFormsDueRuleEditNoClinics);
				Assert.IsFalse(Field<WpfControls.UI.ComboBox>(frmFormsDueRuleEditNoClinics,"comboClinic").Visible);
			});
		}

		///<summary>A rule of a clinic that this computer does not list stays that clinic's. It was shown as one for all clinics, and Save made it one.</summary>
		[TestMethod]
		public void DueRuleEdit_ARuleOfAnUnknownClinic_KeepsIt() {
			WpfGalleryKit.RunSta(() => {
				FormsRuleChoices formsRuleChoices=GetChoices(hasClinics:true);
				FormsRule formsRule=GetRules().Single(x => x.RuleNum==204);
				formsRule.ClinicNum=987;
				FrmFormsDueRuleEdit frmFormsDueRuleEdit=new FrmFormsDueRuleEdit(formsRuleChoices,formsRule,0,null,x => true);
				WpfGalleryKit.RaiseLoad(frmFormsDueRuleEdit);
				Assert.AreEqual(987,frmFormsDueRuleEdit.GetDraftShown().ClinicNum);
				Assert.IsNull(FormsRuleLogic.ToUpdate(frmFormsDueRuleEdit.GetDraftShown(),formsRuleChoices,formsRule,out List<string> _),"Save sends nothing.");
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
				new EFormDef { EFormDefNum=5,Description="Discount Plan Agreement",FormType=EnumEFormType.Consent },
				new EFormDef { EFormDefNum=6,Description="Emergency Contact",FormType=EnumEFormType.PatientForm },
			};
		}

		///<summary>API-SET-2: the practice's records the due rules name (fictional), the forms' with their reportable names.</summary>
		private static FormsRuleChoices GetChoices(bool hasClinics) {
			FormsRuleChoices formsRuleChoices=FormsRulesTests.Choices(hasClinics);
			formsRuleChoices.Forms.Add(new FormsRuleForm(6,"Emergency Contact"));
			return formsRuleChoices;
		}

		///<summary>API-SET-2: the gallery's due rules, one or more of each trigger (fictional).</summary>
		private static List<FormsRule> GetRules() {
			DateTimeOffset dateTimeOffset=new DateTimeOffset(2026,12,1,9,0,0,TimeSpan.FromHours(-8));
			List<FormsRule> listRules=new List<FormsRule> {
				new FormsRule { RuleNum=201,EFormDefNum=1,Trigger=FormsTriggers.Patient,Frequency=FormsFrequencies.Once,RequiredBeforeVisit=true,
					StaffPresentOnly=false },
				new FormsRule { RuleNum=202,EFormDefNum=2,Trigger=FormsTriggers.Patient,Frequency=FormsFrequencies.Interval,IntervalDays=365,
					RequiredBeforeVisit=true,StaffPresentOnly=false },
				new FormsRule { RuleNum=203,EFormDefNum=2,Trigger=FormsTriggers.Appointment,Frequency=FormsFrequencies.EachVisit,
					AppointmentTypeNums=new List<long> { 8 },RequiredBeforeVisit=true,StaffPresentOnly=false },
				new FormsRule { RuleNum=204,EFormDefNum=3,Trigger=FormsTriggers.Treatment,Frequency=FormsFrequencies.Once,ClinicNum=1,
					CodeRanges=new List<FormsCodeRange> { new FormsCodeRange { From="D2740",To="D2799" },new FormsCodeRange { From="D6010",To="D6199" } },
					RequiredBeforeVisit=true,StaffPresentOnly=true },
				new FormsRule { RuleNum=205,EFormDefNum=4,Trigger=FormsTriggers.Patient,Frequency=FormsFrequencies.Once,MinAge=18,RequiredBeforeVisit=false,
					StaffPresentOnly=false },
				new FormsRule { RuleNum=206,EFormDefNum=5,Trigger=FormsTriggers.DiscountPlan,Frequency=FormsFrequencies.Once,DiscountPlanNums=null,
					ExcludeDiscountPlanNums=new List<long> { 4 },JoinedSince=new DateOnly(2026,1,1),UndatedSubsAfter=41,RequiredBeforeVisit=true,
					StaffPresentOnly=false,OnSigned=new FormsOnSigned { TaskListNum=21,PriorityDefNum=31,Text="Enroll the patient in the chosen plan.",
					IncludeFields=new List<string> { "PlanChoice","PaymentChoice" } } },
			};
			for(int i=0;i<listRules.Count;i++) {
				listRules[i].ItemOrder=i;
				listRules[i].StoredAs="Api";
				listRules[i].DateTStamp=dateTimeOffset.AddMinutes(i);
				listRules[i].CodeRanges??=new List<FormsCodeRange>();
				listRules[i].ExcludeDiscountPlanNums??=new List<long>();
			}
			return listRules;
		}

		private static ApiSettingsWindowData CreateData(string state,bool hasFormsRules=true) {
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
			if(hasFormsRules) {
				apiSettingsWindowData.FormsRules=new FormsRulesWindowData { Choices=GetChoices(hasClinics:true),Preloaded=new FormsRulesRead { Rules=GetRules() } };
			}
			if(state=="eforms-duerules-notserved") {
				apiSettingsWindowData.FormsRules!.Preloaded=FormsRulesRead.NotServed("The OpenPMS API at pms.example.com:8443 does not offer the forms' due "
					+"rules this version of Open PMS edits. The other tabs work as before.");
			}
			if(state=="eforms-notanswering") {
				string message="The OpenPMS API at pms.example.com:8443 is not answering. Try again later; the forms can be edited meanwhile.";
				apiSettingsWindowData.SectionsPreloaded[ApiSettingsParts.Forms]=ApiSettingsSection.NotServed(ApiSettingsParts.Forms,message);
				apiSettingsWindowData.SectionsPreloaded[ApiSettingsParts.PatientMe]=ApiSettingsSection.NotServed(ApiSettingsParts.PatientMe,message);
				apiSettingsWindowData.FormsRules!.Preloaded=FormsRulesRead.NotServed(message);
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
				frmEFormDefs.SelectTab(state.StartsWith("eforms-settings",StringComparison.Ordinal) || state=="eforms-notanswering" ? "tabSettings"
					: state.StartsWith("eforms-patientapp",StringComparison.Ordinal) ? "tabPatientApp"
					: state.StartsWith("eforms-duerules",StringComparison.Ordinal) ? "tabDueRules" : "tabForms");
				return frmEFormDefs;
			}
			if(state.StartsWith("duerule-",StringComparison.Ordinal)) {
				List<FormsRule> listRules=GetRules();
				FormsRule? formsRule=state=="duerule-appointment" ? listRules.Single(x => x.RuleNum==203)
					: state=="duerule-treatment" ? listRules.Single(x => x.RuleNum==204)
					: state=="duerule-discountplan" ? listRules.Single(x => x.RuleNum==206)
					: state=="duerule-interval-noclinics" ? listRules.Single(x => x.RuleNum==202)
					: null;
				FrmFormsDueRuleEdit frmFormsDueRuleEdit=new FrmFormsDueRuleEdit(GetChoices(hasClinics:state!="duerule-interval-noclinics"),formsRule,1,null,
					x => true);
				WpfGalleryKit.RaiseLoad(frmFormsDueRuleEdit);
				return frmFormsDueRuleEdit;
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

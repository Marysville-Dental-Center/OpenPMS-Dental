// API-SET-3 (docs/specs/api-practice-settings.md, sections 4 and 5): the gallery and the layout audit of Setup > Appointments > Online Scheduling (the
// list of rule sets with and without clinics, the reason in its place when the API does not serve them or does not answer) and of its Edit Rule Set
// window at each of its tabs (a new rule set, a saved one with and without clinics, a hidden record it names; SREL-2's Releases tab with an automatic
// rule the patient books, one staff schedule, one with its own times, and a new rule set's). The real windows with fictional
// rule sets and records, no network and no database. The audit runs everywhere; the pictures are opt-in (OPMS_APISET3_GALLERY:
// <window>-<state>-<100|150>.png; OPMS_UI_DOC_SCREENSHOTS: the how-to pictures) and need a connected desktop.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SchedulingRulesWindowGallery {
		///<summary>Every window and state of the gallery, by its file name.</summary>
		private static readonly string[] _arrayStates={
			"rules-list","rules-list-noclinics","rules-notserved","rules-notanswering",
			"rule-new","rule-general","rule-general-noclinics","rule-visittypes","rule-visittypes-second","rule-hours","rule-booking","rule-statuses",
			"rule-cancellation","rule-requests","rule-stafftasks","rule-releases","rule-releases-staff","rule-releases-owntimes","rule-releases-new",
		};

		[TestMethod]
		public void Gallery_OnlineScheduling_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_APISET3_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_APISET3_GALLERY names the folder for Online Scheduling's pictures.");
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

		///<summary>The how-to pictures (docs/how-to/set-up-online-scheduling.md), at 100%. Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder
		///(docs/screenshots/README.md).</summary>
		[TestMethod]
		public void HowToScreenshots_OnlineScheduling() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder!);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run it on a connected desktop.");
				}
				WpfGalleryKit.Render(CreateWindow("rules-list"),Path.Combine(folder!,"howto-online-scheduling-list.png"),1f);
				WpfGalleryKit.Render(CreateWindow("rule-general"),Path.Combine(folder!,"howto-online-scheduling-general.png"),1f);
				WpfGalleryKit.Render(CreateWindow("rule-visittypes"),Path.Combine(folder!,"howto-online-scheduling-visit-types.png"),1f);
				WpfGalleryKit.Render(CreateWindow("rule-hours"),Path.Combine(folder!,"howto-online-scheduling-hours.png"),1f);
				WpfGalleryKit.Render(CreateWindow("rule-cancellation"),Path.Combine(folder!,"howto-online-scheduling-cancellation.png"),1f);
				WpfGalleryKit.Render(CreateWindow("rule-releases"),Path.Combine(folder!,"howto-online-scheduling-releases.png"),1f);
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
			File.WriteAllLines(Path.Combine(Path.GetTempPath(),"SchedulingRulesLayoutAudit.txt"),listProblems);
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" layout problem(s): "+string.Join(" | ",listProblems));
			}
		}

		///<summary>The list: its columns (Clinic only with clinics) and each rule set's texts, by name; not served: the reason in place of the grid and its
		///buttons, Reload kept.</summary>
		[TestMethod]
		public void List_GridTexts_ClinicOnlyWithClinics_ReasonWhenNotServed() {
			WpfGalleryKit.RunSta(() => {
				FrmSchedulingRules frmSchedulingRules=(FrmSchedulingRules)CreateWindow("rules-list");
				WpfControls.UI.Grid gridRules=Field<WpfControls.UI.Grid>(frmSchedulingRules,"gridRules");
				CollectionAssert.AreEqual(new[] { "Name","Enabled","Clinic","Who may book","Open days" },
					Enumerable.Range(0,gridRules.Columns.Count).Select(x => gridRules.Columns[x].Heading).ToList());
				CollectionAssert.AreEqual(new[] { "Main office","X","South","Existing patients, new patients, links","Mon, Tue, Thu, Sat" },
					gridRules.ListGridRows[0].Cells.Select(x => x.Text).ToList());
				CollectionAssert.AreEqual(new[] { "Main office","North office, weekends","Staff only" },
					gridRules.ListGridRows.Select(x => x.Cells[0].Text).ToList(),"By name.");
				Assert.AreEqual("",gridRules.ListGridRows[2].Cells[1].Text,"Not enabled.");
				Assert.AreEqual("All",gridRules.ListGridRows[2].Cells[2].Text);
				FrmSchedulingRules frmSchedulingRulesNoClinics=(FrmSchedulingRules)CreateWindow("rules-list-noclinics");
				WpfControls.UI.Grid gridNoClinics=Field<WpfControls.UI.Grid>(frmSchedulingRulesNoClinics,"gridRules");
				CollectionAssert.AreEqual(new[] { "Name","Enabled","Who may book","Open days" },
					Enumerable.Range(0,gridNoClinics.Columns.Count).Select(x => gridNoClinics.Columns[x].Heading).ToList());
				FrmSchedulingRules frmSchedulingRulesNotServed=(FrmSchedulingRules)CreateWindow("rules-notserved");
				Assert.IsFalse(Field<WpfControls.UI.Grid>(frmSchedulingRulesNotServed,"gridRules").Visible);
				foreach(string button in new[] { "butAdd","butEdit","butDelete" }) {
					Assert.IsFalse(Field<WpfControls.UI.Button>(frmSchedulingRulesNotServed,button).Visible,button);
				}
				Assert.IsTrue(Field<WpfControls.UI.Button>(frmSchedulingRulesNotServed,"butReload").Visible);
				StringAssert.Contains(Field<WpfControls.UI.Label>(frmSchedulingRulesNotServed,"labelMessage").Text,"does not offer the online scheduling rule sets");
			});
		}

		///<summary>Edit Rule Set: the tabs of the design (SREL-2's Releases last); every tab's rows read back as the rule set, so OK sends nothing; without clinics no clinic
		///row; a hidden record the rule set names is offered, marked; a new rule set's rows are its defaults.</summary>
		[TestMethod]
		public void Edit_EveryTab_RowsReadBackAsTheRuleSet_HiddenMarked() {
			WpfGalleryKit.RunSta(() => {
				SchedulingRuleChoices schedulingRuleChoices=SchedulingRulesTests.Choices(hasClinics:true);
				FrmSchedulingRuleEdit frmSchedulingRuleEdit=(FrmSchedulingRuleEdit)CreateWindow("rule-general");
				WpfControls.UI.TabControl tabControl=Field<WpfControls.UI.TabControl>(frmSchedulingRuleEdit,"tabControl");
				CollectionAssert.AreEqual(SchedulingRuleTabs.All.ToList(),
					tabControl.Items.Cast<System.Windows.Controls.TabItem>().Select(x => x.Header.ToString()).ToList());
				SchedulingRule schedulingRule=GetRuleShown();
				Assert.IsNull(SchedulingRuleLogic.ToUpdate(frmSchedulingRuleEdit.GetDraftShown(),schedulingRuleChoices,schedulingRule),
					"The rows read back as the rule set: OK sends nothing.");
				foreach(SchedulingRule schedulingRuleOther in GetRules()) {
					FrmSchedulingRuleEdit frmOther=new FrmSchedulingRuleEdit(schedulingRuleChoices,schedulingRuleOther,null,x => true,null);
					WpfGalleryKit.RaiseLoad(frmOther);
					Assert.IsNull(SchedulingRuleLogic.ToUpdate(frmOther.GetDraftShown(),schedulingRuleChoices,schedulingRuleOther),schedulingRuleOther.Name);
				}
				WpfControls.UI.ListBox listOperatories=Field<WpfControls.UI.ListBox>(frmSchedulingRuleEdit,"listOperatories");
				List<string> listItems=Enumerable.Range(0,listOperatories.Items.Count).Select(x => listOperatories.Items.GetTextShowingAt(x)).ToList();
				CollectionAssert.Contains(listItems,"Old op (hidden)","Named by the rule set: offered, marked.");
				CollectionAssert.DoesNotContain(Enumerable.Range(0,Field<WpfControls.UI.ListBox>(frmSchedulingRuleEdit,"listBusy").Items.Count)
					.Select(x => Field<WpfControls.UI.ListBox>(frmSchedulingRuleEdit,"listBusy").Items.GetTextShowingAt(x)).ToList(),"Old op (hidden)",
					"Not named there: not offered.");
				Assert.IsTrue(Field<WpfControls.UI.ComboBox>(frmSchedulingRuleEdit,"comboClinic").Visible);
				FrmSchedulingRuleEdit frmNoClinics=(FrmSchedulingRuleEdit)CreateWindow("rule-general-noclinics");
				Assert.IsFalse(Field<WpfControls.UI.ComboBox>(frmNoClinics,"comboClinic").Visible);
				Assert.IsNull(SchedulingRuleLogic.ToUpdate(frmNoClinics.GetDraftShown(),SchedulingRulesTests.Choices(hasClinics:false),schedulingRule),
					"Without clinics the rule set's clinic is kept.");
				FrmSchedulingRuleEdit frmNew=(FrmSchedulingRuleEdit)CreateWindow("rule-new");
				SchedulingRuleDraft schedulingRuleDraftNew=frmNew.GetDraftShown();
				Assert.AreEqual("Add Rule Set",frmNew.Text);
				Assert.IsTrue(schedulingRuleDraftNew.IsEnabled);
				Assert.AreEqual("0:30",schedulingRuleDraftNew.SlotStepText);
				Assert.AreEqual(5,schedulingRuleDraftNew.Days.Count(x => x.IsOpen));
				Assert.AreEqual(0,schedulingRuleDraftNew.VisitTypes.Count);
			});
		}

		///<summary>Visit types and reasons: Add shows a new row to fill in, the rows typed are kept when another row is selected, Remove takes the row.
		///</summary>
		[TestMethod]
		public void Edit_VisitTypesAndReasons_AddSelectRemove() {
			WpfGalleryKit.RunSta(() => {
				FrmSchedulingRuleEdit frmSchedulingRuleEdit=(FrmSchedulingRuleEdit)CreateWindow("rule-visittypes");
				Field<WpfControls.UI.TextBox>(frmSchedulingRuleEdit,"textVtLabel").Text="Cleaning, about an hour";
				frmSchedulingRuleEdit.SelectVisitType(1);
				Assert.AreEqual("",Field<WpfControls.UI.TextBox>(frmSchedulingRuleEdit,"textVtLabel").Text,"The second visit type has no name of its own.");
				Invoke(frmSchedulingRuleEdit,"AddVisitType");
				SchedulingRuleDraft schedulingRuleDraft=frmSchedulingRuleEdit.GetDraftShown();
				Assert.AreEqual(4,schedulingRuleDraft.VisitTypes.Count);
				Assert.AreEqual("Cleaning, about an hour",schedulingRuleDraft.VisitTypes[0].Label);
				Assert.AreEqual(0,schedulingRuleDraft.VisitTypes[3].AppointmentTypeNum,"A new row, to be filled in.");
				Assert.AreEqual("Visit types: row 4: choose the appointment type.",
					SchedulingRuleLogic.Check(schedulingRuleDraft,SchedulingRulesTests.Choices(),out string tab));
				Assert.AreEqual(SchedulingRuleTabs.VisitTypes,tab);
				Invoke(frmSchedulingRuleEdit,"RemoveVisitType");
				Assert.AreEqual(3,frmSchedulingRuleEdit.GetDraftShown().VisitTypes.Count);
				frmSchedulingRuleEdit.SelectReason(1);
				Field<WpfControls.UI.TextBox>(frmSchedulingRuleEdit,"textReason").Text="Finish my crown";
				frmSchedulingRuleEdit.SelectReason(0);
				Assert.AreEqual("Finish my crown",frmSchedulingRuleEdit.GetDraftShown().Reasons[1].Reason);
			});
		}

		///<summary>SREL-2, the Releases tab: the rules listed with how they are scheduled; Add shows a new rule to fill in, a rule typed is kept when another
		///is selected, Remove takes it; a staff rule shows staff's preferences instead of the times; the rows read back as the rule set.</summary>
		[TestMethod]
		public void Edit_Releases_AutoRules_AddSelectRemove() {
			WpfGalleryKit.RunSta(() => {
				FrmSchedulingRuleEdit frmSchedulingRuleEdit=(FrmSchedulingRuleEdit)CreateWindow("rule-releases");
				WpfControls.UI.Grid gridAutoRules=Field<WpfControls.UI.Grid>(frmSchedulingRuleEdit,"gridAutoRules");
				CollectionAssert.AreEqual(new[] { "Online, defaults","Staff, Soon","Online, own times" },
					gridAutoRules.ListGridRows.Select(x => x.Cells[2].Text).ToList());
				Assert.AreEqual("",gridAutoRules.ListGridRows[1].Cells[1].Text,"The crowns rule is off.");
				Assert.AreEqual(System.Windows.Visibility.Visible,Field<WpfControls.UI.Panel>(frmSchedulingRuleEdit,"panelArSelf").Visibility);
				Assert.AreEqual(System.Windows.Visibility.Collapsed,Field<WpfControls.UI.Panel>(frmSchedulingRuleEdit,"panelArStaff").Visibility);
				Field<WpfControls.UI.TextBox>(frmSchedulingRuleEdit,"textArName").Text="Fillings, one surface";
				frmSchedulingRuleEdit.SelectAutoRule(1);
				Assert.AreEqual(System.Windows.Visibility.Visible,Field<WpfControls.UI.Panel>(frmSchedulingRuleEdit,"panelArStaff").Visibility);
				Assert.AreEqual("D2740, D2750",Field<WpfControls.UI.TextBox>(frmSchedulingRuleEdit,"textArCodes").Text);
				Invoke(frmSchedulingRuleEdit,"AddAutoRule");
				SchedulingRuleDraft schedulingRuleDraft=frmSchedulingRuleEdit.GetDraftShown();
				Assert.AreEqual(4,schedulingRuleDraft.AutoRules.Count);
				Assert.AreEqual("Fillings, one surface",schedulingRuleDraft.AutoRules[0].Name);
				Assert.AreEqual("Releases: automatic rule 4: type a name for the rule.",
					SchedulingRuleLogic.Check(schedulingRuleDraft,SchedulingRulesTests.Choices(),out string tab));
				Assert.AreEqual(SchedulingRuleTabs.Releases,tab);
				Invoke(frmSchedulingRuleEdit,"RemoveAutoRule");
				Assert.AreEqual(3,frmSchedulingRuleEdit.GetDraftShown().AutoRules.Count);
				FrmSchedulingRuleEdit frmNew=(FrmSchedulingRuleEdit)CreateWindow("rule-releases-new");
				SchedulingRuleDraft schedulingRuleDraftNew=frmNew.GetDraftShown();
				Assert.IsFalse(schedulingRuleDraftNew.ReleasesEnabled);
				Assert.AreEqual("45",schedulingRuleDraftNew.DefaultLatestDaysText);
				Assert.AreEqual(0,schedulingRuleDraftNew.AutoRules.Count);
				Assert.IsTrue(Field<WpfControls.UI.Label>(frmNew,"labelAutoRuleNone").Visible);
			});
		}

		///<summary>What a button's click runs (the window's private method of that name).</summary>
		private static void Invoke(object instance,string method) {
			instance.GetType().GetMethod(method,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(instance,null);
		}

		private static T Field<T>(object instance,string name) {
			return (T)instance.GetType().GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(instance)!;
		}

		///<summary>The rule set the edit window's states show: the tests' full rule set, naming a hidden operatory (fictional).</summary>
		private static SchedulingRule GetRuleShown() {
			SchedulingRule schedulingRule=SchedulingRulesTests.RuleFull();
			schedulingRule.OperatoryNums=new List<long> { 1,2,3,5 };
			schedulingRule.Releases=SchedulingReleaseRulesTests.ReleasesFull();
			schedulingRule.Releases.AutoRules!.Add(new SchedulingReleaseAutoRule { Name="Cleanings on Saturdays",IsEnabled=true,
				ProcCodes=new List<string> { "D1110","D1120" },Mode=SchedulingReleaseLogic.ModeSelf,UseProviderPreset=false,MaxMinutes=60,
				Windows=new List<SchedulingReleaseWindowPattern> { new SchedulingReleaseWindowPattern { Days=new List<string> { "Saturday" },Start="09:00",End="12:00" } },
				Preferences=new SchedulingReleasePreferences { Urgency=SchedulingReleaseLogic.UrgencyRoutine,PartsOfDay=new List<string>(),WithNextRecall=false,
					NeedsAssistant=false } });
			return schedulingRule;
		}

		///<summary>The list's rule sets (fictional).</summary>
		private static List<SchedulingRule> GetRules() {
			SchedulingRule schedulingRuleWeekends=SchedulingRulesTests.RuleFull();
			schedulingRuleWeekends.RuleNum=402;
			schedulingRuleWeekends.Name="North office, weekends";
			schedulingRuleWeekends.ClinicNum=1;
			schedulingRuleWeekends.Audiences=new List<string> { SchedulingAudiences.ExistingPatient };
			schedulingRuleWeekends.Days=new List<SchedulingDayRule> { new SchedulingDayRule { Day="Saturday",Open="09:00",Close="13:00" },
				new SchedulingDayRule { Day="Sunday",Open="10:00",Close="14:00" } };
			SchedulingRule schedulingRuleStaff=SchedulingRulesTests.RuleFull();
			schedulingRuleStaff.RuleNum=403;
			schedulingRuleStaff.Name="Staff only";
			schedulingRuleStaff.IsEnabled=false;
			schedulingRuleStaff.ClinicNum=null;
			schedulingRuleStaff.Audiences=new List<string> { SchedulingAudiences.Staff };
			schedulingRuleStaff.Days=SchedulingWeekdays.All.Take(5).Select(x => new SchedulingDayRule { Day=x,Open="07:00",Close="18:00" }).ToList();
			return SchedulingRuleLogic.Sort(new[] { schedulingRuleStaff,GetRuleShown(),schedulingRuleWeekends });
		}

		///<summary>A window in a state, laid out (its Load raised), with fictional values.</summary>
		private static System.Windows.FrameworkElement CreateWindow(string state) {
			bool hasClinics=!state.EndsWith("-noclinics",StringComparison.Ordinal);
			SchedulingRuleChoices schedulingRuleChoices=SchedulingRulesTests.Choices(hasClinics);
			if(state.StartsWith("rules-",StringComparison.Ordinal)) {
				SchedulingRulesRead schedulingRulesRead=state=="rules-notserved" ? SchedulingRulesRead.NotServed("The OpenPMS API at pms.example.com:8443 does "
					+"not offer the online scheduling rule sets this version of Open PMS edits.")
					: state=="rules-notanswering" ? SchedulingRulesRead.NotServed(SchedulingRulesClient.GetNotAnsweringMessage("pms.example.com:8443"))
					: new SchedulingRulesRead { Rules=GetRules() };
				SchedulingRulesWindowData schedulingRulesWindowData=new SchedulingRulesWindowData { Choices=schedulingRuleChoices,Preloaded=schedulingRulesRead };
				FrmSchedulingRules frmSchedulingRules=new FrmSchedulingRules(schedulingRulesWindowData,x => true);
				WpfGalleryKit.RaiseLoad(frmSchedulingRules);
				return frmSchedulingRules;
			}
			SchedulingRule? schedulingRule=state=="rule-new" || state=="rule-releases-new" ? null : GetRuleShown();
			FrmSchedulingRuleEdit frmSchedulingRuleEdit=new FrmSchedulingRuleEdit(schedulingRuleChoices,schedulingRule,null,x => true,
				state=="rule-cancellation" ? () => "D9987" : (Func<string?>?)null);
			WpfGalleryKit.RaiseLoad(frmSchedulingRuleEdit);
			string tab=state.StartsWith("rule-visittypes",StringComparison.Ordinal) ? SchedulingRuleTabs.VisitTypes
				: state=="rule-hours" ? SchedulingRuleTabs.Hours
				: state=="rule-booking" ? SchedulingRuleTabs.Booking
				: state=="rule-statuses" ? SchedulingRuleTabs.Statuses
				: state=="rule-cancellation" ? SchedulingRuleTabs.Cancellation
				: state=="rule-requests" ? SchedulingRuleTabs.Requests
				: state=="rule-stafftasks" ? SchedulingRuleTabs.StaffTasks
				: state.StartsWith("rule-releases",StringComparison.Ordinal) ? SchedulingRuleTabs.Releases
				: SchedulingRuleTabs.General;
			frmSchedulingRuleEdit.SelectTab(tab);
			if(state=="rule-visittypes-second") {
				frmSchedulingRuleEdit.SelectVisitType(1);
			}
			if(state=="rule-releases-staff") {
				frmSchedulingRuleEdit.SelectAutoRule(1);
			}
			if(state=="rule-releases-owntimes") {
				frmSchedulingRuleEdit.SelectAutoRule(2);
			}
			return frmSchedulingRuleEdit;
		}
	}
}

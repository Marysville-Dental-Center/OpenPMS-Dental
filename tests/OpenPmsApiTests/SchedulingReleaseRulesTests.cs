// SREL-2 (docs/specs/scheduling-releases.md, sections 2 and 5): the rule set window's Releases tab and each provider's defaults, against the fake API
// (FakeSchedulingRulesApi) and without a server: the Releases part both ways, a create sending it whole, an update sending it only when changed (whole,
// the automatic rules replaced whole, the providers' defaults carried back as read), the tab's checks, the days, times and codes typed, which rule sets
// cover a provider, the provider's defaults read with ETags and saved (only the rule sets changed, the other providers' kept, If-Match), 412 (read
// again), 409, 422 and 403 (what was typed kept), not served, the permission, and the tab only with an API address. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SchedulingReleaseRulesTests {
		private const long UserNum=7;
		private const long ProvNum=3;

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public SchedulingRulesClient Client { get; }

			public Rig() {
				Server=ApiTestKit.StartServer();
				Server.SchedulingRules=new FakeSchedulingRulesApi();
				Transport=ApiTestKit.CreateTransport(Server.Address,new List<string>());
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new SchedulingRulesClient(() => Session,"api.example.com");
			}

			public FakeSchedulingRulesApi Fake {
				get {
					return Server.SchedulingRules!;
				}
			}

			public List<Tuple<string,string>> Puts() {
				return Fake.ListBodies.Where(x => x.Item1.StartsWith("PUT ",StringComparison.Ordinal)).ToList();
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		///<summary>A Releases part with every member set: two automatic rules and two providers' defaults (fictional).</summary>
		internal static SchedulingReleaseRules ReleasesFull() {
			return new SchedulingReleaseRules {
				Enabled=true,DefaultLatestDays=60,SoonDays=10,ReopenOnCancel=false,NotifyStaffSchedule=true,NotifyWaitingSignature=false,ExpiryStaffTask=true,
				ExhaustedTaskListNum=23,
				Presets=new List<SchedulingReleasePreset> {
					new SchedulingReleasePreset { ProvNum=ProvNum,OperatoryNums=new List<long> { 1,2 },LatestDays=30,
						Windows=new List<SchedulingReleaseWindowPattern> {
							new SchedulingReleaseWindowPattern { Days=new List<string> { "Monday","Tuesday","Wednesday","Thursday","Friday" },Start="08:00",End="12:00" } } },
					new SchedulingReleasePreset { ProvNum=4,OperatoryNums=new List<long> { 3 } },
				},
				AutoRules=new List<SchedulingReleaseAutoRule> {
					new SchedulingReleaseAutoRule { Name="Fillings",IsEnabled=true,ProcCodes=new List<string> { "D2140-D2394" },Mode=SchedulingReleaseLogic.ModeSelf,
						UseProviderPreset=true,MaxMinutes=90,
						Preferences=new SchedulingReleasePreferences { Urgency=SchedulingReleaseLogic.UrgencyRoutine,PartsOfDay=new List<string>(),
							WithNextRecall=false,NeedsAssistant=false } },
					new SchedulingReleaseAutoRule { Name="Crowns",IsEnabled=false,ProcCodes=new List<string> { "D2740","D2750" },Mode=SchedulingReleaseLogic.ModeStaff,
						UseProviderPreset=true,LatestDays=20,MaxMinutes=120,
						Preferences=new SchedulingReleasePreferences { Urgency="Soon",PartsOfDay=new List<string> { "Morning" },WithNextRecall=true,
							NeedsAssistant=true } },
				},
			};
		}

		private static string Json(object? value) {
			return JsonSerializer.Serialize(value,ApiJson.Options);
		}

		#region The Releases tab
		[TestMethod]
		public void Releases_BothWays_EveryMember() {
			SchedulingRule schedulingRule=SchedulingRulesTests.RuleFull();
			schedulingRule.Releases=ReleasesFull();
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(schedulingRule);
			Assert.IsTrue(schedulingRuleDraft.ReleasesEnabled);
			Assert.AreEqual("60",schedulingRuleDraft.DefaultLatestDaysText);
			Assert.AreEqual("10",schedulingRuleDraft.SoonDaysText);
			Assert.IsFalse(schedulingRuleDraft.ReopenOnCancel);
			Assert.IsFalse(schedulingRuleDraft.NotifyWaitingSignature);
			Assert.AreEqual(23,schedulingRuleDraft.ExhaustedTaskListNum);
			Assert.AreEqual(2,schedulingRuleDraft.AutoRules.Count);
			Assert.AreEqual("D2740, D2750",schedulingRuleDraft.AutoRules[1].ProcCodesText);
			Assert.AreEqual("Soon",schedulingRuleDraft.AutoRules[1].Urgency);
			Assert.AreEqual(2,schedulingRuleDraft.Presets.Count,"The providers' defaults carried as read.");
			Assert.AreEqual(Json(schedulingRule.Releases),Json(SchedulingReleaseRulesLogic.BuildReleases(schedulingRuleDraft)),"Read and built: the same part.");
			Assert.IsNull(SchedulingRuleLogic.ToUpdate(schedulingRuleDraft,SchedulingRulesTests.Choices(),schedulingRule),"Nothing changed: nothing sent.");
		}

		[TestMethod]
		public void Releases_LeftOut_TheSpecificationsDefaults() {
			SchedulingRule schedulingRule=SchedulingRulesTests.RuleFull();
			schedulingRule.Releases=null;
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(schedulingRule);
			Assert.IsFalse(schedulingRuleDraft.ReleasesEnabled);
			Assert.AreEqual("45",schedulingRuleDraft.DefaultLatestDaysText);
			Assert.AreEqual("14",schedulingRuleDraft.SoonDaysText);
			Assert.IsTrue(schedulingRuleDraft.ReopenOnCancel && schedulingRuleDraft.NotifyStaffSchedule && schedulingRuleDraft.NotifyWaitingSignature
				&& schedulingRuleDraft.ExpiryStaffTask);
			Assert.AreEqual(0,schedulingRuleDraft.ExhaustedTaskListNum);
			SchedulingRuleCreate schedulingRuleCreate=SchedulingRuleLogic.ToCreate(schedulingRuleDraft,
				SchedulingRulesTests.Choices());
			Assert.AreEqual("{\"AutoRules\":[],\"DefaultLatestDays\":45,\"Enabled\":false,\"ExpiryStaffTask\":true,\"NotifyStaffSchedule\":true,"
				+"\"NotifyWaitingSignature\":true,\"Presets\":[],\"ReopenOnCancel\":true,\"SoonDays\":14}",Json(schedulingRuleCreate.Releases),
				"A create sends the part whole.");
		}

		[TestMethod]
		public void Update_Releases_OnlyWhenChanged_Whole_AutoRulesReplaced_PresetsAsRead() {
			using Rig rig=new Rig();
			SchedulingRule schedulingRuleSeed=rig.Fake.Add("Weekdays",x => x.Releases=ReleasesFull());
			ApiResponse<SchedulingRule> apiResponse=rig.Client.Get(schedulingRuleSeed.RuleNum);
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(apiResponse.Value!);
			schedulingRuleDraft.SoonDaysText="7";
			schedulingRuleDraft.ExhaustedTaskListNum=0;
			schedulingRuleDraft.AutoRules.RemoveAt(0);
			rig.Client.Save(schedulingRuleDraft,SchedulingRulesTests.Choices(),apiResponse.Value,apiResponse.ETag,"k");
			JsonObject jsonObjectSent=JsonNode.Parse(rig.Puts().Last().Item2)!.AsObject();
			CollectionAssert.AreEqual(new[] { "Releases" },jsonObjectSent.Select(x => x.Key).ToList(),"Only the part changed.");
			JsonObject jsonObjectReleases=jsonObjectSent["Releases"]!.AsObject();
			Assert.AreEqual(7,(int)jsonObjectReleases["SoonDays"]!);
			Assert.IsTrue(jsonObjectReleases.ContainsKey("ExhaustedTaskListNum") && jsonObjectReleases["ExhaustedTaskListNum"]==null,"Cleared: sent as null.");
			Assert.AreEqual(1,jsonObjectReleases["AutoRules"]!.AsArray().Count,"The rules whole: the one removed is gone.");
			Assert.AreEqual("Crowns",(string)jsonObjectReleases["AutoRules"]![0]!["Name"]!);
			Assert.AreEqual(Json(ReleasesFull().Presets),jsonObjectReleases["Presets"]!.ToJsonString(),"The providers' defaults as read.");
			SchedulingRule schedulingRuleStored=rig.Fake.Get(schedulingRuleSeed.RuleNum);
			Assert.AreEqual(7,schedulingRuleStored.Releases!.SoonDays);
			Assert.IsNull(schedulingRuleStored.Releases.ExhaustedTaskListNum);
			Assert.AreEqual(2,schedulingRuleStored.Releases.Presets!.Count);
			//An automatic rule added at the end: the list whole, with its own times when it does not use the provider's defaults.
			ApiResponse<SchedulingRule> apiResponse2=rig.Client.Get(schedulingRuleSeed.RuleNum);
			SchedulingRuleDraft schedulingRuleDraft2=SchedulingRuleLogic.FromRule(apiResponse2.Value!);
			SchedulingAutoRuleDraft schedulingAutoRuleDraft=SchedulingReleaseRulesLogic.NewAutoRule();
			schedulingAutoRuleDraft.Name=" Cleanings ";
			schedulingAutoRuleDraft.ProcCodesText="D1110 D1120";
			schedulingAutoRuleDraft.UseProviderPreset=false;
			schedulingAutoRuleDraft.WindowsText="Sa 09:00-12:00";
			schedulingRuleDraft2.AutoRules.Add(schedulingAutoRuleDraft);
			JsonObject jsonObjectAdded=SchedulingRuleLogic.ToUpdate(schedulingRuleDraft2,SchedulingRulesTests.Choices(),apiResponse2.Value!)!;
			Assert.AreEqual("{\"IsEnabled\":true,\"MaxMinutes\":90,\"Mode\":\"SelfSchedule\",\"Name\":\"Cleanings\","
				+"\"Preferences\":{\"NeedsAssistant\":false,\"PartsOfDay\":[],\"Urgency\":\"Routine\",\"WithNextRecall\":false},\"ProcCodes\":[\"D1110\",\"D1120\"],"
				+"\"UseProviderPreset\":false,\"Windows\":[{\"Days\":[\"Saturday\"],\"End\":\"12:00\",\"Start\":\"09:00\"}]}",
				jsonObjectAdded["Releases"]!["AutoRules"]![1]!.ToJsonString());
		}

		[TestMethod]
		public void Check_ReleasesTab_TheProblemAndItsTab() {
			void AssertProblem(Action<SchedulingRuleDraft> actionChange,string expected) {
				SchedulingRule schedulingRule=SchedulingRulesTests.RuleFull();
				schedulingRule.Releases=ReleasesFull();
				SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(schedulingRule);
				actionChange(schedulingRuleDraft);
				Assert.AreEqual(expected,SchedulingRuleLogic.Check(schedulingRuleDraft,SchedulingRulesTests.Choices(),out string tab));
				Assert.AreEqual(SchedulingRuleTabs.Releases,tab);
			}
			AssertProblem(x => x.DefaultLatestDaysText="0","Releases: type how many days a release stays open, 1 to 365.");
			AssertProblem(x => x.DefaultLatestDaysText="","Releases: type how many days a release stays open, 1 to 365.");
			AssertProblem(x => x.SoonDaysText="91","Releases: type what Soon means in days, 1 to 90.");
			AssertProblem(x => x.AutoRules[0].Name=" ","Releases: automatic rule 1: type a name for the rule.");
			AssertProblem(x => x.AutoRules[1].ProcCodesText="","Releases: automatic rule 2: type the procedure codes the rule covers (D1110, D2140-D2394).");
			AssertProblem(x => x.AutoRules[1].ProcCodesText="D2950-D2740","Releases: automatic rule 2: the range D2950-D2740 ends before it starts.");
			AssertProblem(x => x.AutoRules[1].ProcCodesText="D27","Releases: automatic rule 2: D27 is not a procedure code.");
			AssertProblem(x => x.AutoRules[0].MaxMinutesText="5","Releases: automatic rule 1: type the longest visit in minutes, 10 to 600.");
			AssertProblem(x => x.AutoRules[0].LatestDaysText="400","Releases: automatic rule 1: type the latest date as days, 1 to 365, or leave it blank.");
			AssertProblem(x => { x.AutoRules[0].UseProviderPreset=false; x.AutoRules[0].WindowsText="Mo 12:00-08:00"; },
				"Releases: automatic rule 1: the times: \"Mo 12:00-08:00\" ends before it starts.");
			//Times typed while the provider's defaults are used are not checked (the box is off).
			SchedulingRule schedulingRuleOk=SchedulingRulesTests.RuleFull();
			schedulingRuleOk.Releases=ReleasesFull();
			SchedulingRuleDraft schedulingRuleDraftOk=SchedulingRuleLogic.FromRule(schedulingRuleOk);
			schedulingRuleDraftOk.AutoRules[0].WindowsText="anything";
			Assert.AreEqual("",SchedulingRuleLogic.Check(schedulingRuleDraftOk,SchedulingRulesTests.Choices(),out string _));
		}

		[TestMethod]
		public void FieldLabels_Releases() {
			Assert.AreEqual("Releases, Soon means",SchedulingRuleLogic.GetFieldLabel("Releases.SoonDays"));
			Assert.AreEqual("Releases, automatic rule 2",SchedulingRuleLogic.GetFieldLabel("Releases.AutoRules[1].ProcCodes[0]"));
			Assert.AreEqual("a provider's online scheduling defaults",SchedulingRuleLogic.GetFieldLabel("Releases.Presets[0].OperatoryNums"));
			Assert.AreEqual("Releases",SchedulingRuleLogic.GetFieldLabel("Releases"));
		}

		[TestMethod]
		public void AutoRuleTexts() {
			SchedulingAutoRuleDraft schedulingAutoRuleDraft=SchedulingReleaseRulesLogic.NewAutoRule();
			Assert.AreEqual("Online, defaults",SchedulingReleaseRulesLogic.GetAutoRuleHowText(schedulingAutoRuleDraft));
			schedulingAutoRuleDraft.UseProviderPreset=false;
			Assert.AreEqual("Online, any time",SchedulingReleaseRulesLogic.GetAutoRuleHowText(schedulingAutoRuleDraft));
			schedulingAutoRuleDraft.WindowsText="Mo-Fr 08:00-12:00";
			Assert.AreEqual("Online, own times",SchedulingReleaseRulesLogic.GetAutoRuleHowText(schedulingAutoRuleDraft));
			schedulingAutoRuleDraft.Mode=SchedulingReleaseLogic.ModeStaff;
			schedulingAutoRuleDraft.Urgency="Asap";
			Assert.AreEqual("Staff, "+SchedulingReleaseLogic.GetUrgencyText("Asap"),SchedulingReleaseRulesLogic.GetAutoRuleHowText(schedulingAutoRuleDraft));
			Assert.AreEqual("Patient books online",SchedulingReleaseRulesLogic.GetModeText(SchedulingReleaseLogic.ModeSelf));
			Assert.AreEqual("Staff schedule it",SchedulingReleaseRulesLogic.GetModeText(SchedulingReleaseLogic.ModeStaff));
		}
		#endregion The Releases tab

		#region Days, times and codes
		[TestMethod]
		public void Days_ParsedAndFormatted() {
			CollectionAssert.AreEqual(new[] { "Monday","Wednesday","Friday" },SchedulingReleaseRulesLogic.ParseDays("Mo we, FRI"));
			CollectionAssert.AreEqual(new[] { "Monday","Tuesday","Wednesday","Thursday","Friday" },SchedulingReleaseRulesLogic.ParseDays("Mo - Fr"));
			Assert.AreEqual(0,SchedulingReleaseRulesLogic.ParseDays(" ")!.Count,"None: every day.");
			Assert.IsNull(SchedulingReleaseRulesLogic.ParseDays("Mo Xy"));
			Assert.IsNull(SchedulingReleaseRulesLogic.ParseDays("Fr-Mo"),"A range runs forward.");
			Assert.IsNull(SchedulingReleaseRulesLogic.ParseDays("M"),"Two letters at least: M is Monday or nothing.");
			Assert.AreEqual("Mo-Fr",SchedulingReleaseRulesLogic.FormatDays(new[] { "Friday","Monday","Tuesday","Wednesday","Thursday" }));
			Assert.AreEqual("Mo We Sa Su",SchedulingReleaseRulesLogic.FormatDays(new[] { "Monday","Wednesday","Saturday","Sunday" }));
			Assert.AreEqual("",SchedulingReleaseRulesLogic.FormatDays(SchedulingWeekdays.All));
		}

		[TestMethod]
		public void Windows_ParsedAndFormatted() {
			List<SchedulingReleaseWindowPattern> listWindows=SchedulingReleaseRulesLogic.ParseWindows("Mo-Fr 8:00-12:00\r\nSa 09:00 - 13:30; 14:00-24:00",out string problem)!;
			Assert.AreEqual("",problem);
			Assert.AreEqual("[{\"Days\":[\"Monday\",\"Tuesday\",\"Wednesday\",\"Thursday\",\"Friday\"],\"End\":\"12:00\",\"Start\":\"08:00\"},"
				+"{\"Days\":[\"Saturday\"],\"End\":\"13:30\",\"Start\":\"09:00\"},{\"End\":\"24:00\",\"Start\":\"14:00\"}]",Json(listWindows));
			Assert.AreEqual("Mo-Fr 08:00-12:00; Sa 09:00-13:30; 14:00-24:00",SchedulingReleaseRulesLogic.FormatWindows(listWindows,"; "));
			Assert.AreEqual(0,SchedulingReleaseRulesLogic.ParseWindows("  ",out problem)!.Count,"Empty: any time.");
			Assert.IsNull(SchedulingReleaseRulesLogic.ParseWindows("mornings",out problem));
			Assert.AreEqual("\"mornings\" is not days and hours (Mo-Fr 08:00-12:00).",problem);
			Assert.IsNull(SchedulingReleaseRulesLogic.ParseWindows("Mo 25:00-26:00",out problem));
			Assert.AreEqual("\"Mo 25:00-26:00\": the hours are not times of day (08:00-12:00).",problem);
			Assert.IsNull(SchedulingReleaseRulesLogic.ParseWindows("Xx 08:00-12:00",out problem));
			Assert.IsNull(SchedulingReleaseRulesLogic.ParseWindows(string.Join(";",Enumerable.Repeat("08:00-09:00",SchedulingReleaseRulesLogic.MaxWindows+1)),
				out problem));
			Assert.AreEqual("at most "+SchedulingReleaseRulesLogic.MaxWindows+" times.",problem);
		}

		[TestMethod]
		public void ProcCodes_ParsedAndFormatted() {
			CollectionAssert.AreEqual(new[] { "D1110","D2140-D2394" },SchedulingReleaseRulesLogic.ParseProcCodes("D1110, D2140 - D2394; D1110",null,out string problem));
			Assert.IsNull(SchedulingReleaseRulesLogic.ParseProcCodes("D1110-D1120-D1130",null,out problem));
			Assert.IsNull(SchedulingReleaseRulesLogic.ParseProcCodes("D1110!",null,out problem));
			Assert.AreEqual("\"D1110!\" is not a procedure code or a range of them (D2140-D2394).",problem);
			Assert.IsNotNull(SchedulingReleaseRulesLogic.ParseProcCodes("D0000-D9999",code => false,out problem),"The ends of a range need not exist.");
			Assert.AreEqual("D1110, D2140-D2394",SchedulingReleaseRulesLogic.FormatProcCodes(new[] { "D1110","D2140-D2394" }));
		}
		#endregion Days, times and codes

		#region A provider's defaults
		[TestMethod]
		public void CoversProvider_ByClinic() {
			SchedulingRule schedulingRuleAll=new SchedulingRule { Name="All",ClinicNum=null };
			SchedulingRule schedulingRuleNorth=new SchedulingRule { Name="North",ClinicNum=1 };
			Assert.IsTrue(SchedulingReleaseRulesLogic.CoversProvider(schedulingRuleNorth,hasClinics:false,new long[] { 2 }),"Without clinics: every rule set.");
			Assert.IsTrue(SchedulingReleaseRulesLogic.CoversProvider(schedulingRuleAll,hasClinics:true,new long[] { 2 }),"A rule set for all clinics.");
			Assert.IsTrue(SchedulingReleaseRulesLogic.CoversProvider(schedulingRuleNorth,hasClinics:true,new long[0]),"A provider of every clinic.");
			Assert.IsTrue(SchedulingReleaseRulesLogic.CoversProvider(schedulingRuleNorth,hasClinics:true,new long[] { 1,2 }));
			Assert.IsFalse(SchedulingReleaseRulesLogic.CoversProvider(schedulingRuleNorth,hasClinics:true,new long[] { 2 }));
			Assert.IsFalse(SchedulingReleaseRulesLogic.CoversProvider(schedulingRuleNorth,hasClinics:true,new long[] { -1 }),"A provider of no clinic.");
		}

		[TestMethod]
		public void ReadPresets_TheRuleSetsCoveringTheProvider_WithETags() {
			using Rig rig=new Rig();
			SchedulingRule schedulingRuleNorth=rig.Fake.Add("North weekdays",x => x.Releases=ReleasesFull());
			rig.Fake.Add("South weekdays",x => x.ClinicNum=2);
			SchedulingRule schedulingRuleAll=rig.Fake.Add("All clinics evenings",x => { x.ClinicNum=null; x.IsEnabled=false; });
			SchedulingPresetsRead schedulingPresetsRead=rig.Client.ReadPresets(ProvNum,hasClinics:true,new long[] { 1 });
			Assert.IsTrue(schedulingPresetsRead.IsServed);
			CollectionAssert.AreEqual(new[] { schedulingRuleAll.RuleNum,schedulingRuleNorth.RuleNum },
				schedulingPresetsRead.Rows.Select(x => x.Rule.RuleNum).ToList(),"By name; the South rule set does not cover the provider.");
			Assert.AreEqual(rig.Fake.GetETag(schedulingRuleNorth.RuleNum),schedulingPresetsRead.Rows[1].ETag);
			SchedulingPresetDraft schedulingPresetDraft=schedulingPresetsRead.Rows[1].Draft;
			CollectionAssert.AreEqual(new long[] { 1,2 },schedulingPresetDraft.OperatoryNums);
			Assert.AreEqual("Mo-Fr 08:00-12:00",schedulingPresetDraft.WindowsText);
			Assert.AreEqual("30",schedulingPresetDraft.LatestDaysText);
			Assert.AreEqual(0,schedulingPresetsRead.Rows[0].Draft.OperatoryNums.Count,"No defaults in the other rule set.");
			Assert.AreEqual("All clinics evenings (off)",SchedulingReleaseRulesLogic.GetRuleSetText(schedulingPresetsRead.Rows[0].Rule));
			Assert.AreEqual("Any time",SchedulingReleaseRulesLogic.GetPresetWindowsText(schedulingPresetsRead.Rows[0].Draft));
			Assert.AreEqual("30 days (rule set)",SchedulingReleaseRulesLogic.GetPresetLatestText(schedulingPresetsRead.Rows[0].Draft,schedulingPresetsRead.Rows[0].Rule));
			Assert.AreEqual("30 days",SchedulingReleaseRulesLogic.GetPresetLatestText(schedulingPresetDraft,schedulingPresetsRead.Rows[1].Rule));
			Assert.AreEqual("Op 1, Op 2",SchedulingReleaseRulesLogic.GetOperatoriesText(schedulingPresetDraft.OperatoryNums,SchedulingRulesTests.Choices().Operatories));
			Assert.AreEqual("Not set",SchedulingReleaseRulesLogic.GetOperatoriesText(new long[0],SchedulingRulesTests.Choices().Operatories));
			Assert.AreEqual(3,rig.Client.ReadPresets(ProvNum,hasClinics:false,new long[] { 1 }).Rows.Count,"Without clinics: every rule set.");
		}

		[TestMethod]
		public void ReadPresets_NotServed() {
			using Rig rig=new Rig();
			rig.Fake.IsServed=false;
			SchedulingPresetsRead schedulingPresetsRead=rig.Client.ReadPresets(ProvNum,false,new long[0]);
			Assert.IsFalse(schedulingPresetsRead.IsServed);
			Assert.AreEqual("The OpenPMS API at api.example.com does not offer the online scheduling rule sets this version of Open PMS edits.",
				schedulingPresetsRead.NotServedMessage);
			rig.Fake.IsServed=true;
			rig.Fake.IsPartEnabled=false;
			Assert.AreEqual("The OpenPMS API at api.example.com has the scheduling part turned off, so nobody books online.",
				rig.Client.ReadPresets(ProvNum,false,new long[0]).NotServedMessage);
		}

		[TestMethod]
		public void SavePresets_OnlyTheRuleSetsChanged_OthersProvidersKept_WithIfMatch() {
			using Rig rig=new Rig();
			SchedulingRule schedulingRuleA=rig.Fake.Add("A weekdays",x => x.Releases=ReleasesFull());
			SchedulingRule schedulingRuleB=rig.Fake.Add("B evenings");
			List<SchedulingPresetRow> listRows=rig.Client.ReadPresets(ProvNum,false,new long[0]).Rows;
			string eTagA=listRows[0].ETag;
			//Nothing changed: nothing sent.
			Assert.AreEqual(0,rig.Client.SavePresets(listRows,ProvNum).CountSaved);
			Assert.AreEqual(0,rig.Puts().Count);
			//Rule set A: the provider's times changed; B: defaults added.
			listRows[0].Draft.WindowsText="Tu Th 13:00-17:00";
			listRows[1].Draft.OperatoryNums=new List<long> { 4,3 };
			listRows[1].Draft.LatestDaysText="20";
			SchedulingPresetSaveResult schedulingPresetSaveResult=rig.Client.SavePresets(listRows,ProvNum);
			Assert.AreEqual("",schedulingPresetSaveResult.Problem);
			Assert.AreEqual(2,schedulingPresetSaveResult.CountSaved);
			Assert.AreEqual(2,rig.Puts().Count);
			RecordedRequest recordedRequestA=rig.Server.GetRequests().First(x => x.Method=="PUT");
			Assert.AreEqual(eTagA,recordedRequestA.GetHeader("If-Match"));
			JsonObject jsonObjectA=JsonNode.Parse(rig.Puts()[0].Item2)!.AsObject();
			CollectionAssert.AreEqual(new[] { "Releases" },jsonObjectA.Select(x => x.Key).ToList());
			Assert.AreEqual(60,(int)jsonObjectA["Releases"]!["DefaultLatestDays"]!,"The rule set's own settings sent back as read.");
			Assert.AreEqual(2,jsonObjectA["Releases"]!["AutoRules"]!.AsArray().Count);
			Assert.AreEqual("[{\"LatestDays\":30,\"OperatoryNums\":[1,2],\"ProvNum\":3,\"Windows\":[{\"Days\":[\"Tuesday\",\"Thursday\"],\"End\":\"17:00\",\"Start\":\"13:00\"}]},"
				+"{\"OperatoryNums\":[3],\"ProvNum\":4}]",jsonObjectA["Releases"]!["Presets"]!.ToJsonString(),"The provider's entry replaced in place, the other kept.");
			SchedulingReleasePreset schedulingReleasePresetB=rig.Fake.Get(schedulingRuleB.RuleNum).Releases!.Presets!.Single();
			Assert.AreEqual("{\"LatestDays\":20,\"OperatoryNums\":[3,4],\"ProvNum\":3}",Json(schedulingReleasePresetB),"Added; no times: Windows left out.");
			Assert.AreEqual(rig.Fake.GetETag(schedulingRuleA.RuleNum),listRows[0].ETag,"A row saved takes the new ETag.");
			//Every default cleared: the provider's entry is taken out.
			listRows[1].Draft=new SchedulingPresetDraft();
			rig.Client.SavePresets(listRows,ProvNum);
			Assert.AreEqual(0,rig.Fake.Get(schedulingRuleB.RuleNum).Releases!.Presets!.Count);
			Assert.AreEqual(3,rig.Puts().Count);
		}

		[TestMethod]
		public void SavePresets_412_ReadAgain_ShowsWhatIsSaved() {
			using Rig rig=new Rig();
			SchedulingRule schedulingRule=rig.Fake.Add("Weekdays",x => x.Releases=ReleasesFull());
			List<SchedulingPresetRow> listRows=rig.Client.ReadPresets(ProvNum,false,new long[0]).Rows;
			rig.Fake.ChangeElsewhere(schedulingRule.RuleNum);
			listRows[0].Draft.LatestDaysText="15";
			SchedulingPresetSaveResult schedulingPresetSaveResult=rig.Client.SavePresets(listRows,ProvNum);
			Assert.IsTrue(schedulingPresetSaveResult.IsChangedElsewhere);
			Assert.AreEqual(0,schedulingPresetSaveResult.IndexProblem);
			Assert.AreEqual("The rule set Weekdays was changed on another computer. Its defaults for this provider are read again and show what is saved there "
				+"now; make your change again and save.",schedulingPresetSaveResult.Problem);
			Assert.AreEqual("30",listRows[0].Draft.LatestDaysText,"The row shows what is saved.");
			Assert.AreEqual(rig.Fake.GetETag(schedulingRule.RuleNum),listRows[0].ETag);
			Assert.AreEqual(30,rig.Fake.Get(schedulingRule.RuleNum).Releases!.Presets![0].LatestDays,"Nothing saved.");
			//Typed again: saved with the new ETag.
			listRows[0].Draft.LatestDaysText="15";
			Assert.AreEqual("",rig.Client.SavePresets(listRows,ProvNum).Problem);
			Assert.AreEqual(15,rig.Fake.Get(schedulingRule.RuleNum).Releases!.Presets![0].LatestDays);
		}

		[TestMethod]
		public void SavePresets_422_409_403_KeepWhatWasTyped_StopAtTheFirst() {
			using Rig rig=new Rig();
			rig.Fake.Add("A weekdays");
			SchedulingRule schedulingRuleB=rig.Fake.Add("B evenings");
			List<SchedulingPresetRow> listRows=rig.Client.ReadPresets(ProvNum,false,new long[0]).Rows;
			//422: an operatory the API does not have; the next rule set is not sent.
			listRows[0].Draft.OperatoryNums=new List<long> { 99 };
			listRows[1].Draft.LatestDaysText="10";
			SchedulingPresetSaveResult schedulingPresetSaveResult=rig.Client.SavePresets(listRows,ProvNum);
			Assert.AreEqual(0,schedulingPresetSaveResult.IndexProblem);
			Assert.IsFalse(schedulingPresetSaveResult.IsChangedElsewhere);
			Assert.AreEqual("Rule set A weekdays: The rule set was not saved.\r\na provider's online scheduling defaults: No such operatory.",
				schedulingPresetSaveResult.Problem);
			CollectionAssert.AreEqual(new long[] { 99 },listRows[0].Draft.OperatoryNums,"What was typed is kept.");
			Assert.AreEqual(1,rig.Puts().Count,"Stopped at the first refusal.");
			Assert.AreEqual(0,rig.Fake.Get(schedulingRuleB.RuleNum).Releases!.Presets?.Count??0);
			//409: the API's message as it is.
			listRows[0].Draft.OperatoryNums=new List<long> { 1 };
			rig.Fake.ConflictNext="Another enabled rule set covers this clinic and these patients.";
			Assert.AreEqual("Rule set A weekdays: Another enabled rule set covers this clinic and these patients.",
				rig.Client.SavePresets(listRows,ProvNum).Problem);
			//403: the API checks the permission too.
			rig.Fake.UsersWithoutPermission.Add(UserNum);
			Assert.AreEqual("Rule set A weekdays: Not authorized for Patient Services Setup.",rig.Client.SavePresets(listRows,ProvNum).Problem);
			rig.Fake.UsersWithoutPermission.Clear();
			Assert.AreEqual("",rig.Client.SavePresets(listRows,ProvNum).Problem);
			Assert.AreEqual(10,rig.Fake.Get(schedulingRuleB.RuleNum).Releases!.Presets!.Single().LatestDays);
		}

		[TestMethod]
		public void Presets_Checked_BeforeSending() {
			Assert.AreEqual("",SchedulingReleaseRulesLogic.CheckPreset(new SchedulingPresetDraft { WindowsText="Mo-Fr 08:00-12:00",LatestDaysText="365" }));
			Assert.AreEqual("times: \"Mo 08:00\" is not days and hours (Mo-Fr 08:00-12:00).",
				SchedulingReleaseRulesLogic.CheckPreset(new SchedulingPresetDraft { WindowsText="Mo 08:00" }));
			Assert.AreEqual("type the latest date as days, 1 to 365, or leave it blank for the rule set's.",
				SchedulingReleaseRulesLogic.CheckPreset(new SchedulingPresetDraft { LatestDaysText="0" }));
			Assert.ThrowsExactly<ArgumentException>(() => SchedulingReleaseRulesLogic.ToPresetUpdate(new SchedulingPresetDraft { LatestDaysText="x" },
				new SchedulingRule(),ProvNum));
			Assert.IsNull(SchedulingReleaseRulesLogic.ToPreset(new SchedulingPresetDraft(),ProvNum),"Nothing set: no entry.");
		}

		[TestMethod]
		public void Permission_PatientServicesSetup_AndTheTab_OnlyWithAnApiAddress() {
			Assert.AreEqual("",SchedulingReleaseRulesLogic.GetPresetMissingPermission(x => x==EnumPermType.PatientServicesSetup));
			Assert.AreEqual("Saving a provider's online scheduling defaults needs the permission Patient Services Setup.",
				SchedulingReleaseRulesLogic.GetPresetMissingPermission(x => x==EnumPermType.Setup),"Setup alone is not enough.");
			Assert.IsTrue(SchedulingReleaseRulesLogic.IsProviderTabShown(hasAddress:true,isDeleted:false));
			Assert.IsFalse(SchedulingReleaseRulesLogic.IsProviderTabShown(hasAddress:false,isDeleted:false),"No API address: no tab.");
			Assert.IsFalse(SchedulingReleaseRulesLogic.IsProviderTabShown(hasAddress:true,isDeleted:true));
		}
		#endregion A provider's defaults
	}
}

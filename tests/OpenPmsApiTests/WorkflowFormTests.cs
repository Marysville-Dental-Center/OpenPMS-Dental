// API-2: the form generated from a JSON Schema (its kinds, references, bounds and checks), the practice's times, and the main window's alert
// monitor (docs/specs/openpms-api-mode.md, 3.7.1). No window, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class WorkflowFormTests {
		private static readonly WorkflowTime _workflowTime=WorkflowTime.FromTimeZoneInfo(TimeZoneInfo.Utc,"Etc/UTC");

		private static WorkflowForm Form(string schema,string? value=null,WorkflowTime? workflowTime=null) {
			return new WorkflowForm(WorkflowForm.ParseSchema(schema),value==null ? null : (JsonObject)JsonNode.Parse(value)!,workflowTime??_workflowTime);
		}

		[TestMethod]
		public void Kinds_FromTypesFormatsAndNames() {
			WorkflowForm workflowForm=Form(@"{""type"":""object"",""properties"":{
				""A"":{""type"":""string""},""B"":{""type"":""string"",""maxLength"":1000},""C"":{""type"":""integer""},""D"":{""type"":""number""},
				""E"":{""type"":""boolean""},""F"":{""type"":""string"",""enum"":[""X"",""Y""]},""G"":{""type"":""array"",""items"":{""type"":""string"",""enum"":[""X"",""Y""]}},
				""H"":{""type"":""array"",""items"":{""type"":""string""}},""I"":{""type"":""string"",""format"":""duration-hms""},
				""J"":{""type"":""string"",""pattern"":""^([01][0-9]|2[0-3]):[0-5][0-9]$""},""K"":{""type"":""string"",""format"":""date""},
				""L"":{""type"":""string"",""format"":""date-time""},""ClinicNum"":{""type"":[""integer"",""null""]},""PriorityDefNum"":{""type"":""integer""},
				""StartedByUserNum"":{""type"":""integer""},""M"":{""oneOf"":[{""type"":""string"",""enum"":[""P"",""Q""]},{""type"":""null""}]},
				""N"":{""oneOf"":[{""type"":""object"",""properties"":{""a"":{""type"":""string""}}},{""type"":""object"",""properties"":{""b"":{""type"":""string""}}}]},
				""O"":{""type"":""object""},""P"":{""type"":""array"",""items"":{""type"":""object"",""properties"":{""x"":{""type"":""string""}}}}}}");
			Dictionary<string,WorkflowFieldKind> dictExpected=new Dictionary<string,WorkflowFieldKind> {
				{ "A",WorkflowFieldKind.Text },{ "B",WorkflowFieldKind.TextMultiline },{ "C",WorkflowFieldKind.Integer },{ "D",WorkflowFieldKind.Number },
				{ "E",WorkflowFieldKind.Boolean },{ "F",WorkflowFieldKind.Choice },{ "G",WorkflowFieldKind.Choices },{ "H",WorkflowFieldKind.TextList },
				{ "I",WorkflowFieldKind.Duration },{ "J",WorkflowFieldKind.TimeOfDay },{ "K",WorkflowFieldKind.Date },{ "L",WorkflowFieldKind.DateTime },
				{ "ClinicNum",WorkflowFieldKind.Reference },{ "PriorityDefNum",WorkflowFieldKind.Reference },{ "StartedByUserNum",WorkflowFieldKind.Reference },
				{ "M",WorkflowFieldKind.Choice },{ "N",WorkflowFieldKind.ReadOnlyJson },{ "O",WorkflowFieldKind.ReadOnlyJson },{ "P",WorkflowFieldKind.Rows },
			};
			foreach(KeyValuePair<string,WorkflowFieldKind> keyValuePair in dictExpected) {
				Assert.AreEqual(keyValuePair.Value,workflowForm.GetField(keyValuePair.Key)!.Kind,keyValuePair.Key);
			}
			Assert.IsTrue(workflowForm.GetField("M")!.IsNullable);
			Assert.IsTrue(workflowForm.GetField("ClinicNum")!.IsNullable);
			Assert.AreEqual(WorkflowReferenceKind.Clinic,workflowForm.GetField("ClinicNum")!.ReferenceKind);
			Assert.AreEqual(WorkflowReferenceKind.TaskPriority,workflowForm.GetField("PriorityDefNum")!.ReferenceKind);
			Assert.AreEqual(WorkflowReferenceKind.User,workflowForm.GetField("StartedByUserNum")!.ReferenceKind);
		}

		[TestMethod]
		public void RefLoop_LeavingRef_AndDepth_AreReadOnly_AndTheFieldsAreBounded() {
			WorkflowForm workflowForm=Form(@"{""type"":""object"",""$defs"":{""A"":{""$ref"":""#/$defs/B""},""B"":{""$ref"":""#/$defs/A""}},""properties"":{
				""Loop"":{""$ref"":""#/$defs/A""},""Away"":{""$ref"":""https://elsewhere.example.com/schema.json""},
				""L1"":{""type"":""object"",""properties"":{""L2"":{""type"":""object"",""properties"":{""L3"":{""type"":""object"",""properties"":{
					""L4"":{""type"":""object"",""properties"":{""x"":{""type"":""string""}}}}}}}}}}}",@"{""Loop"":5}");
			Assert.AreEqual(WorkflowFieldKind.ReadOnlyJson,workflowForm.GetField("Loop")!.Kind);
			Assert.AreEqual("5",workflowForm.GetField("Loop")!.Text);
			Assert.AreEqual(WorkflowFieldKind.ReadOnlyJson,workflowForm.GetField("Away")!.Kind);
			Assert.AreEqual(WorkflowFieldKind.Group,workflowForm.GetField("L1.L2.L3")!.Kind);
			Assert.AreEqual(WorkflowFieldKind.ReadOnlyJson,workflowForm.GetField("L1.L2.L3.L4")!.Kind,"three levels deep, no more");
			StringBuilder stringBuilder=new StringBuilder(@"{""type"":""object"",""properties"":{");
			for(int i=0;i<WorkflowForm.MaxFields+50;i++) {
				stringBuilder.Append((i==0 ? "" : ",")+"\"F"+i+"\":{\"type\":\"string\"}");
			}
			stringBuilder.Append("}}");
			WorkflowForm workflowFormBig=Form(stringBuilder.ToString(),@"{""F540"":""kept""}");
			Assert.AreEqual(WorkflowForm.MaxFields,workflowFormBig.ListFields.Count);
			Assert.IsTrue(workflowFormBig.IsTruncated);
			Assert.IsTrue(workflowFormBig.TryBuild(out JsonObject jsonObjectResult,out _));
			Assert.AreEqual("kept",jsonObjectResult["F540"]!.GetValue<string>(),"a field beyond the bound is kept unchanged");
			string title=new string('T',500)+"\u0007";
			WorkflowForm workflowFormTitle=Form(@"{""type"":""object"",""properties"":{""A"":{""type"":""string"",""title"":"""+title.Replace("\u0007","\\u0007")+@"""}}}");
			Assert.AreEqual(120,workflowFormTitle.GetField("A")!.Title.Length);
			Assert.IsFalse(workflowFormTitle.GetField("A")!.Title.Contains('\u0007'));
		}

		[TestMethod]
		public void Checks_RequiredRangeLengthPattern_AndASlowPatternIsLeftToTheApi() {
			WorkflowForm workflowForm=Form(@"{""type"":""object"",""required"":[""Name""],""properties"":{""Name"":{""type"":""string"",""maxLength"":5},
				""Count"":{""type"":""integer"",""minimum"":1,""maximum"":10},""Code"":{""type"":""string"",""pattern"":""^[A-Z]{3}$""},
				""Slow"":{""type"":""string"",""pattern"":""^(a+)+$""},""Bad"":{""type"":""string"",""pattern"":""(?<!x""},
				""Opt"":{""type"":""object"",""required"":[""Inner""],""properties"":{""Inner"":{""type"":""string""}}}}}");
			Assert.IsFalse(workflowForm.TryBuild(out _,out List<string> listProblems));
			CollectionAssert.AreEqual(new[] { "Name: is required." },listProblems,"an optional group left empty asks for nothing");
			Set(workflowForm,"Name","Toolong");
			Set(workflowForm,"Count","11");
			Set(workflowForm,"Code","ab1");
			Set(workflowForm,"Slow",new string('a',40)+"!");
			Set(workflowForm,"Bad","x");
			Assert.IsFalse(workflowForm.TryBuild(out _,out listProblems));
			Stopwatch stopwatch=Stopwatch.StartNew();
			CollectionAssert.AreEqual(new[] { "Name: at most 5 characters.","Count: at most 10.","Code: not in the form the API expects." },listProblems);
			Assert.IsTrue(stopwatch.ElapsedMilliseconds<5000);
			Assert.IsTrue(WorkflowForm.IsPatternMatch("^(a+)+$",new string('a',40)+"!"),"a time-out leaves the check to the API");
			Set(workflowForm,"Name","Alex");
			Set(workflowForm,"Count","3");
			Set(workflowForm,"Code","ABC");
			Assert.IsTrue(workflowForm.TryBuild(out JsonObject jsonObjectResult,out listProblems),string.Join(" ",listProblems));
			Assert.AreEqual(3,jsonObjectResult["Count"]!.GetValue<long>());
			Assert.IsFalse(jsonObjectResult.ContainsKey("Opt"));
		}

		private static void Set(WorkflowForm workflowForm,string path,string text) {
			WorkflowField workflowField=workflowForm.GetField(path)!;
			workflowField.Text=text;
			workflowField.IsChanged=true;
		}

		[TestMethod]
		public void Values_DurationsTimesAndDates_AndAClearedFieldIsNullOrAbsent() {
			Assert.AreEqual("72:00:00",WorkflowForm.NormalizeDuration("72:00"));
			Assert.AreEqual("01:30:15",WorkflowForm.NormalizeDuration("1:30:15"));
			Assert.IsNull(WorkflowForm.NormalizeDuration("1:75"));
			Assert.AreEqual("08:00",WorkflowForm.NormalizeTimeOfDay("8:00"));
			Assert.IsNull(WorkflowForm.NormalizeTimeOfDay("24:00"));
			WorkflowForm workflowForm=Form(@"{""type"":""object"",""properties"":{""N"":{""type"":[""integer"",""null""]},""S"":{""type"":""string""},
				""T"":{""type"":""array"",""items"":{""type"":""string"",""pattern"":""^([01][0-9]|2[0-3]):[0-5][0-9]$""}}}}",@"{""N"":4,""S"":""x"",""T"":[""09:00""],""Other"":[1,2]}");
			Set(workflowForm,"N","");
			Set(workflowForm,"S","");
			Set(workflowForm,"T","9:00\r\n17:30");
			Assert.IsTrue(workflowForm.TryBuildChanges(out JsonObject jsonObjectChanges,out _));
			Assert.AreEqual("{\"N\":null,\"T\":[\"09:00\",\"17:30\"]}",jsonObjectChanges.ToJsonString(),"an emptied field that may not be null is not sent");
			Assert.IsTrue(workflowForm.TryBuild(out JsonObject jsonObjectFull,out _));
			Assert.IsFalse(jsonObjectFull.ContainsKey("S"),"not nullable: removed");
			Assert.AreEqual("[1,2]",jsonObjectFull["Other"]!.ToJsonString(),"a member the schema does not name is kept");
			Assert.AreEqual(WorkflowFieldKind.ReadOnlyJson,workflowForm.GetField("Other")!.Kind);
		}

		[TestMethod]
		public void Time_TheZoneFromCapabilities_AndTheUtcFallback() {
			WorkflowTime workflowTime=WorkflowTime.FromZoneName("America/Los_Angeles");
			Assert.IsTrue(workflowTime.IsZoneKnown);
			DateTimeOffset dateTimeOffset=new DateTimeOffset(2026,7,1,17,0,0,TimeSpan.Zero);
			string text=workflowTime.FormatForEntry(dateTimeOffset);
			StringAssert.Contains(text,"10:00");
			Assert.AreEqual(dateTimeOffset,workflowTime.ParseEntry(text)!.Value.ToUniversalTime());
			Assert.IsFalse(WorkflowTime.FromZoneName("../../etc/passwd").IsZoneKnown);
			Assert.IsFalse(WorkflowTime.FromZoneName("Mars/Olympus_Mons").IsZoneKnown);
			Assert.IsFalse(WorkflowTime.FromZoneName(new string('A',65)).IsZoneKnown);
			Assert.IsFalse(WorkflowTime.FromZoneName(null).IsZoneKnown);
			StringAssert.EndsWith(WorkflowTime.Utc.Format(dateTimeOffset)," UTC");
			Assert.AreEqual("",WorkflowTime.Utc.Format(null));
			WorkflowForm workflowForm=Form(WorkflowSchemas.Calendar,null,WorkflowTime.Utc);
			WorkflowField workflowFieldQuiet=workflowForm.GetField("QuietHours")!;
			WorkflowForm workflowFormRow=new WorkflowForm(workflowFieldQuiet.ItemSchema!,null,WorkflowTime.Utc,1);
			Assert.IsTrue(workflowFormRow.GetField("Start")!.IsReadOnly,"practice time the computer cannot place");
			Assert.AreEqual(WorkflowTime.MessageZoneUnknown,workflowFormRow.GetField("Start")!.ReadOnlyReason);
		}

		[TestMethod]
		public void View_WordsAndJobRows() {
			Assert.AreEqual("Partly succeeded",WorkflowView.Words("PartlySucceeded"));
			Assert.AreEqual("Test only",WorkflowView.Words("TestOnly"));
			Assert.AreEqual("",WorkflowView.Words(null));
			WorkflowJob workflowJob=new WorkflowJob { JobNum=1,JobType="NewKind",Name="A job",Enabled=false,State="Paused",Trigger=new WorkflowTrigger { Kind="Manual" } };
			WorkflowGrid workflowGrid=WorkflowView.GetJobs(new[] { workflowJob },new Dictionary<string,WorkflowJobType>(),_workflowTime,x => "");
			CollectionAssert.AreEqual(new[] { "A job","NewKind","Off","Off","","","" },workflowGrid.ListRows[0].ListCells,"a type this build does not know shows by name");
			Assert.IsTrue(WorkflowView.IsStartMovedEarlier(new DateTimeOffset(2026,11,1,0,0,0,TimeSpan.Zero),"2026-10-01T00:00:00Z"));
			Assert.IsFalse(WorkflowView.IsStartMovedEarlier(new DateTimeOffset(2026,11,1,0,0,0,TimeSpan.Zero),"2026-12-01T00:00:00Z"));
		}

		///<summary>INSCHECK-TIME (consistency-fixes.md, section 3): the form of a job whose schedule is the practice's has no Trigger, so a change of
		///its other fields sends none; the schedule shows read only as the Ins Verify Batch times.</summary>
		[TestMethod]
		public void PracticeSchedule_TheJobFormHasNoTrigger_AndSendsNone() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			long jobNum=workflowHarness.Server.Workflow.AddInsuranceCheckForTest(true,"05:00","13:00");
			WorkflowJob workflowJob=workflowHarness.Api.GetJob(jobNum);
			Assert.IsTrue(InsuranceCheckSchedule.IsTriggerFromPractice(workflowJob));
			WorkflowJobType workflowJobType=workflowHarness.Api.ListJobTypes().Items.Single(x => x.JobType==InsuranceCheckSchedule.JobType);
			JsonObject jsonObjectSchema=WorkflowSchemas.GetJob(workflowJobType,false,true,false);
			JsonObject jsonObjectJob=ApiWorkflow.ToJsonObject(workflowJob);
			JsonObject jsonObjectValue=new JsonObject();
			foreach(string name in new[] { "Name","Description","StartAt","Trigger","Settings" }) {
				if(jsonObjectJob.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
					jsonObjectValue[name]=jsonNode?.DeepClone();
				}
			}
			InsuranceCheckSchedule.RemoveTrigger(jsonObjectSchema,jsonObjectValue);
			Assert.IsFalse(((JsonArray)jsonObjectSchema["required"]!).Any(x => x?.GetValue<string>()=="Trigger"));
			WorkflowSchemas.RemoveEmptySettings(jsonObjectSchema,jsonObjectValue);
			WorkflowForm workflowForm=new WorkflowForm(jsonObjectSchema,jsonObjectValue,_workflowTime);
			Assert.IsFalse(workflowForm.ListFields.Any(x => x.Path.StartsWith("Trigger",StringComparison.Ordinal)),"no schedule editor");
			Assert.IsNull(workflowForm.GetField("Settings"),"a settings schema that names no setting draws no read-only {} box");
			WorkflowField workflowFieldName=workflowForm.GetField("Name")!;
			workflowFieldName.Text="Insurance check, mornings";
			workflowFieldName.IsChanged=true;
			Assert.IsTrue(workflowForm.TryBuildChanges(out JsonObject jsonObjectChanges,out List<string> listProblems),string.Join(" | ",listProblems));
			Assert.IsFalse(jsonObjectChanges.ContainsKey("Trigger"));
			Assert.IsTrue(workflowForm.TryBuild(out JsonObject jsonObjectResult,out listProblems));
			Assert.IsFalse(jsonObjectResult.ContainsKey("Trigger"));
			workflowHarness.Api.UpdateJob(jobNum,jsonObjectChanges);
			JsonObject jsonObjectStored=workflowHarness.Server.Workflow.GetJobStored(jobNum);
			Assert.AreEqual("Insurance check, mornings",jsonObjectStored["Name"]!.GetValue<string>());
			Assert.AreEqual(2,((JsonArray)jsonObjectStored["Trigger"]!["Schedule"]!["Times"]!).Count,"the schedule is the practice's, untouched");
			string text=InsuranceCheckSchedule.GetJobScheduleText(workflowJob.Trigger);
			string time5=new DateTime(2000,1,1,5,0,0).ToString("t",System.Globalization.CultureInfo.CurrentCulture);
			string time13=new DateTime(2000,1,1,13,0,0).ToString("t",System.Globalization.CultureInfo.CurrentCulture);
			Assert.AreEqual("Schedule: daily at "+time5+" and "+time13+" (practice time), the Ins Verify Batch times in Setup > Advanced Setup > Scheduled Processes.",text);
			StringAssert.Contains(InsuranceCheckSchedule.GetJobScheduleText(new WorkflowTrigger { Kind="Schedule" }),"no time is set");
			Assert.AreEqual(InsuranceCheckSchedule.TextScheduleFromPractice,InsuranceCheckSchedule.GetJobScheduleText(new WorkflowTrigger { Kind="Schedule",
				Schedule=new WorkflowSchedule { Kind="Daily",Times=new List<string> { "25:00","x" } } }),"times that are not times of day are not shown");
		}

		///<summary>The service says "no settings" with an empty list and additionalProperties false: that drew a read-only box with {}.</summary>
		[TestMethod]
		public void ASchemaThatAllowsNoSetting_DrawsNoSettingsBox_AndOneThatMayHaveOthersDoes() {
			foreach((string others,string settings,bool isDrawn) in new[] { ("false","{}",false),("true","{}",true),("{\"type\":\"string\"}","{}",true),("false","{\"Kept\":1}",true) }) {
				JsonObject jsonObjectSchema=WorkflowForm.ParseSchema("{\"type\":\"object\",\"properties\":{\"Settings\":{\"type\":\"object\",\"additionalProperties\":"+others+",\"properties\":{}}}}");
				JsonObject jsonObjectValue=(JsonObject)JsonNode.Parse("{\"Settings\":"+settings+"}")!;
				WorkflowSchemas.RemoveEmptySettings(jsonObjectSchema,jsonObjectValue);
				Assert.AreEqual(isDrawn,new WorkflowForm(jsonObjectSchema,jsonObjectValue,_workflowTime).GetField("Settings")!=null,others+" "+settings);
			}
		}

		///<summary>INSCHECK-TIME: a Trigger with a schedule for such a job is 422 trigger_from_practice, shown in plain words; {"Kind":"Schedule"} is
		///what a new one is created with. A new job is the practice's when a job of its type says so, or the feature is served for InsuranceCheck.
		///</summary>
		[TestMethod]
		public void PracticeSchedule_ATriggerSentIs422InPlainWords_AndANewJobTakesKindScheduleOnly() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			long jobNum=workflowHarness.Server.Workflow.AddInsuranceCheckForTest(true);
			workflowHarness.Api.GetJob(jobNum);
			JsonObject jsonObjectChanges=new JsonObject { ["Trigger"]=new JsonObject { ["Kind"]="Schedule",
				["Schedule"]=new JsonObject { ["Kind"]="Daily",["Times"]=new JsonArray("06:00") } } };
			ApiException apiException=Assert.Throws<ApiException>(() => workflowHarness.Api.UpdateJob(jobNum,jsonObjectChanges));
			Assert.AreEqual(422,apiException.Status);
			Assert.AreEqual(InsuranceCheckSchedule.CodeTriggerFromPractice,apiException.Code);
			Assert.AreEqual(InsuranceCheckSchedule.TextTriggerFromPractice,WorkflowView.GetMessage(apiException,"job"));
			WorkflowJob workflowJobNew=workflowHarness.Api.CreateJob(new JsonObject { ["JobType"]=InsuranceCheckSchedule.JobType,["Name"]="Insurance check 2",
				["Enabled"]=false,["Trigger"]=InsuranceCheckSchedule.GetTriggerForPractice() });
			Assert.IsTrue(InsuranceCheckSchedule.IsTriggerFromPractice(workflowJobNew));
			List<WorkflowJob> listJobs=workflowHarness.Api.ListJobs().Items;
			Assert.IsTrue(InsuranceCheckSchedule.IsTypeFromPractice(InsuranceCheckSchedule.JobType,new List<WorkflowJob>(),true));
			Assert.IsFalse(InsuranceCheckSchedule.IsTypeFromPractice(InsuranceCheckSchedule.JobType,new List<WorkflowJob>(),false),"an older service: its own");
			Assert.IsTrue(InsuranceCheckSchedule.IsTypeFromPractice(InsuranceCheckSchedule.JobType,listJobs,false),"a job of the type says Practice");
			Assert.IsFalse(InsuranceCheckSchedule.IsTypeFromPractice("AppointmentReminder",listJobs,true));
			Assert.AreEqual(2,workflowHarness.Api.ListJobs(InsuranceCheckSchedule.JobType).Items.Count,"listWorkflowJobs?JobType=");
			//The Jobs tab: no time set shows in Next run.
			WorkflowJob workflowJob=listJobs.Single(x => x.JobNum==jobNum);
			WorkflowGrid workflowGrid=WorkflowView.GetJobs(new[] { workflowJob },new Dictionary<string,WorkflowJobType>(),_workflowTime,x => "");
			Assert.AreEqual("No time set",workflowGrid.ListRows[0].ListCells[5]);
		}
	}

	[TestClass]
	public class WorkflowMonitorTests {
		private sealed class Clock {
			public DateTime Now=new DateTime(2026,11,29,10,0,0);
			public DateTime LastActivity=new DateTime(2026,11,29,10,0,0);
		}

		private static WorkflowAlertMonitor Monitor(WorkflowHarness workflowHarness,Clock clock,List<string> listLog,
			Func<ApiSession>? funcGetSession=null)
		{
			return new WorkflowAlertMonitor(funcGetSession??(() => workflowHarness.Session),workflowHarness.ETags,listLog.Add,
				() => clock.LastActivity,() => clock.Now,TimeSpan.FromMinutes(15));
		}

		[TestMethod]
		public void InactiveLimit_TheShortestSetting() {
			Assert.AreEqual(TimeSpan.FromMinutes(10),WorkflowAlertMonitor.GetInactiveLimit(10,30));
			Assert.AreEqual(TimeSpan.FromMinutes(30),WorkflowAlertMonitor.GetInactiveLimit(0,30));
			Assert.AreEqual(WorkflowAlertMonitor.InactiveLimitDefault,WorkflowAlertMonitor.GetInactiveLimit(0,0));
		}

		[TestMethod]
		public void Poll_CountsOnce_SkipsWhileInactive() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			Clock clock=new Clock();
			List<string> listLog=new List<string>();
			WorkflowAlertMonitor workflowAlertMonitor=Monitor(workflowHarness,clock,listLog);
			workflowHarness.Server.ClearRequests();
			WorkflowAlertStatus workflowAlertStatus=workflowAlertMonitor.Poll();
			Assert.AreEqual(WorkflowAlertMonitorState.Counted,workflowAlertStatus.State);
			Assert.AreEqual(1,workflowAlertStatus.Count);
			Assert.IsTrue(workflowAlertStatus.IsShown);
			Assert.AreEqual(2,workflowHarness.Server.GetRequests().Count,"the capabilities once, then one list");
			workflowAlertMonitor.Poll();
			Assert.AreEqual(3,workflowHarness.Server.GetRequests().Count,"the capabilities are read once per session");
			clock.Now=clock.Now.AddMinutes(20);
			Assert.AreEqual(WorkflowAlertMonitorState.Counted,workflowAlertMonitor.Poll().State,"the last status, kept");
			Assert.AreEqual(3,workflowHarness.Server.GetRequests().Count,"no request while the user is inactive: it would keep the session alive");
			clock.LastActivity=clock.Now;
			workflowAlertMonitor.Poll();
			Assert.AreEqual(4,workflowHarness.Server.GetRequests().Count);
		}

		[TestMethod]
		public void Poll_NotServed_Failed_AndEnded() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			workflowHarness.Server.ListPartsExtra.Clear();
			Clock clock=new Clock();
			List<string> listLog=new List<string>();
			WorkflowAlertMonitor workflowAlertMonitorNotServed=Monitor(workflowHarness,clock,listLog);
			WorkflowAlertStatus workflowAlertStatus=workflowAlertMonitorNotServed.Poll();
			Assert.AreEqual(WorkflowAlertMonitorState.NotServed,workflowAlertStatus.State);
			Assert.IsFalse(workflowAlertStatus.IsShown);
			workflowHarness.Server.ListPartsExtra.Add(FakeWorkflowApi.MakePart());
			WorkflowAlertMonitor workflowAlertMonitor=Monitor(workflowHarness,clock,listLog);
			workflowHarness.Server.Workflow.HashSetForbidden.Add("listWorkflowAlerts");
			listLog.Clear();
			Assert.AreEqual(WorkflowAlertMonitorState.Failed,workflowAlertMonitor.Poll().State);
			workflowAlertMonitor.Poll();
			Assert.AreEqual(1,listLog.Count,"logged when the state changes, not every poll: "+string.Join(" | ",listLog));
			Assert.AreEqual(" (0?)",AlertList.GetMenuText(0,workflowAlertMonitor.Status).Suffix,"ALERTS-ONE: Alerts (n) says the API's are not known.");
			workflowHarness.Server.Workflow.HashSetForbidden.Clear();
			workflowHarness.Server.EndAllSessions();
			workflowHarness.Server.RejectCurrentAccessTokens();
			Assert.AreEqual(WorkflowAlertMonitorState.Ended,workflowAlertMonitor.Poll().State);
			Assert.AreEqual(ApiSession.MessageEnded,AlertList.GetMenuText(0,workflowAlertMonitor.Status).WindowLine,"ALERTS-ONE: the window says sign in again.");
			int countRequests=workflowHarness.Server.GetRequests().Count;
			workflowAlertMonitor.Poll();
			Assert.AreEqual(countRequests,workflowHarness.Server.GetRequests().Count,"no more polls this sign-in");
		}

		[TestMethod]
		public void Poll_TheApiGone_IsAFailureWithTheMessage() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			Clock clock=new Clock();
			List<string> listLog=new List<string>();
			WorkflowAlertMonitor workflowAlertMonitor=Monitor(workflowHarness,clock,listLog);
			workflowAlertMonitor.Poll();
			workflowHarness.Server.Stop();
			WorkflowAlertStatus workflowAlertStatus=workflowAlertMonitor.Poll();
			Assert.AreEqual(WorkflowAlertMonitorState.Failed,workflowAlertStatus.State);
			StringAssert.Contains(AlertList.GetMenuText(0,workflowAlertStatus).WindowLine,"is not available right now");
		}
	}
}

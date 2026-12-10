// API-SET-3 (docs/specs/api-practice-settings.md, sections 2.3, 4 and 5): Setup > Appointments > Online Scheduling against the fake API
// (FakeSchedulingRulesApi) and without a server: the list read by name and page by page, a part not served or turned off, a create's JSON (no Links
// or Requests.MaxPreferredTimes; the Releases tab's part whole since SREL-2), an update sending only the fields changed with If-Match (a list or a part
// whole, a cleared value as null, never Links, Requests carrying the rule set's own MaxPreferredTimes), 412, 409, 422 (each field by the window's tab
// and label), 403,
// delete with If-Match, each tab's JSON both ways, the checks before sending (and the tab they are on), the times, the grid's texts, the permission,
// and the menu entry only with an API address. Synthetic data only.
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
	public class SchedulingRulesTests {
		private const long UserNum=7;

		///<summary>A server with the rule sets and a session on it.</summary>
		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public SchedulingRulesClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();

			public Rig() {
				Server=ApiTestKit.StartServer();
				Server.SchedulingRules=new FakeSchedulingRulesApi();
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new SchedulingRulesClient(() => Session,"api.example.com");
			}

			public FakeSchedulingRulesApi Fake {
				get {
					return Server.SchedulingRules!;
				}
			}

			///<summary>The body of the last request of the method, as sent.</summary>
			public string BodyLast(string method) {
				return Fake.ListBodies.Last(x => x.Item1.StartsWith(method+" ",StringComparison.Ordinal)).Item2;
			}

			public JsonObject BodyLastObject(string method) {
				return JsonNode.Parse(BodyLast(method))!.AsObject();
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		///<summary>The practice's records (fictional names); codes D0000 to D9999 are procedure codes here.</summary>
		internal static SchedulingRuleChoices Choices(bool hasClinics=true) {
			return new SchedulingRuleChoices {
				Clinics=hasClinics ? new List<ApiSettingChoice> { new ApiSettingChoice(1,"North"),new ApiSettingChoice(2,"South"),
					new ApiSettingChoice(9,"Old office",isHidden:true) } : new List<ApiSettingChoice>(),
				Operatories=new List<ApiSettingChoice> { new ApiSettingChoice(1,"Op 1"),new ApiSettingChoice(2,"Op 2"),new ApiSettingChoice(3,"Hygiene 1"),
					new ApiSettingChoice(4,"Hygiene 2"),new ApiSettingChoice(5,"Old op",isHidden:true) },
				AppointmentTypes=new List<ApiSettingChoice> { new ApiSettingChoice(8,"New Patient Exam"),new ApiSettingChoice(9,"Cleaning"),
					new ApiSettingChoice(10,"Crown Prep"),new ApiSettingChoice(11,"Emergency"),new ApiSettingChoice(12,"Old type",isHidden:true) },
				Providers=new List<ApiSettingChoice> { new ApiSettingChoice(3,"DOC1"),new ApiSettingChoice(4,"HYG1"),new ApiSettingChoice(6,"DOC2") },
				BlockoutTypes=new List<ApiSettingChoice> { new ApiSettingChoice(41,"Lunch"),new ApiSettingChoice(42,"Meeting"),new ApiSettingChoice(43,"Emergency hold") },
				ConfirmStatuses=new List<ApiSettingChoice> { new ApiSettingChoice(51,"Unconfirmed"),new ApiSettingChoice(52,"Booked online"),
					new ApiSettingChoice(53,"Confirmed") },
				TaskLists=new List<ApiSettingChoice> { new ApiSettingChoice(21,"Front desk"),new ApiSettingChoice(22,"New patients"),
					new ApiSettingChoice(23,"Scheduling") },
				Priorities=new List<ApiSettingChoice> { new ApiSettingChoice(31,"High"),new ApiSettingChoice(32,"Normal") },
				FuncIsProcCode=code => code.Length==5 && code[0]=='D' && code.Skip(1).All(char.IsDigit),
				FuncGetProcCodeText=code => code=="D9987" ? "Cancelled appointment" : "",
			};
		}

		///<summary>A new rule set's draft that passes the checks: two operatories, one visit type.</summary>
		private static SchedulingRuleDraft NewDraftValid(string name) {
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.NewDraft();
			schedulingRuleDraft.Name=name;
			schedulingRuleDraft.ClinicNum=1;
			schedulingRuleDraft.OperatoryNums=new List<long> { 2,1 };
			schedulingRuleDraft.VisitTypes.Add(new SchedulingVisitTypeDraft { AppointmentTypeNum=9,Audiences=new List<string> { SchedulingAudiences.ExistingPatient },
				IsDefault=true });
			return schedulingRuleDraft;
		}

		#region The client against the fake API
		[TestMethod]
		public void Read_ByName_PageByPage() {
			using Rig rig=new Rig();
			SchedulingRule schedulingRuleC=rig.Fake.Add("Weekend hygiene");
			SchedulingRule schedulingRuleA=rig.Fake.Add("Existing patients");
			SchedulingRule schedulingRuleB=rig.Fake.Add("new patients");
			SchedulingRulesRead schedulingRulesRead=rig.Client.Read();
			Assert.IsTrue(schedulingRulesRead.IsServed);
			CollectionAssert.AreEqual(new[] { schedulingRuleA.RuleNum,schedulingRuleB.RuleNum,schedulingRuleC.RuleNum },
				schedulingRulesRead.Rules.Select(x => x.RuleNum).ToList(),"By name, without regard to case.");
			for(int i=0;i<105;i++) {
				rig.Fake.Add("Rule "+i.ToString("000",CultureInfo.InvariantCulture));
			}
			rig.Server.ClearRequests();
			Assert.AreEqual(108,rig.Client.Read().Rules.Count);
			List<RecordedRequest> listRequests=rig.Server.GetRequests().Where(x => x.PathAndQuery.StartsWith("/api/v1/scheduling/rules",StringComparison.Ordinal))
				.ToList();
			CollectionAssert.AreEqual(new[] { "/api/v1/scheduling/rules?Offset=0&Limit=100","/api/v1/scheduling/rules?Offset=100&Limit=100" },
				listRequests.Select(x => x.PathAndQuery).ToList());
		}

		[TestMethod]
		public void Read_NotServed_TurnedOff_SaidInStaffWords() {
			using Rig rig=new Rig();
			rig.Fake.IsServed=false;
			Assert.AreEqual("The OpenPMS API at api.example.com does not offer the online scheduling rule sets this version of Open PMS edits.",
				rig.Client.Read().NotServedMessage);
			Assert.IsFalse(rig.Server.GetRequests().Any(x => x.PathAndQuery.StartsWith("/api/v1/scheduling/",StringComparison.Ordinal)),
				"Nothing asked of a server that does not list the operations.");
			rig.Fake.IsServed=true;
			rig.Fake.IsPartEnabled=false;
			Assert.AreEqual("The OpenPMS API at api.example.com has the scheduling part turned off, so nobody books online.",rig.Client.Read().NotServedMessage);
			using Rig rigNone=new Rig();
			rigNone.Server.SchedulingRules=null;
			Assert.IsFalse(rigNone.Client.Read().IsServed,"A server without the part at all.");
		}

		[TestMethod]
		public void Create_EveryTab_TheJsonSent_NoLinksOrMaxPreferredTimes_AndReadBack() {
			using Rig rig=new Rig();
			SchedulingRuleChoices schedulingRuleChoices=Choices();
			SchedulingRuleDraft schedulingRuleDraft=NewDraftValid(" Weekday booking ");
			schedulingRuleDraft.Audiences=new List<string> { SchedulingAudiences.Staff,SchedulingAudiences.ExistingPatient };
			schedulingRuleDraft.IsBusyOnlyBooked=false;
			schedulingRuleDraft.BusyOperatoryNums=new List<long> { 4,3 };
			schedulingRuleDraft.GetDay("Friday").CloseText="14:00";
			schedulingRuleDraft.GetDay("Monday").BreaksText="12:00-13:00";
			schedulingRuleDraft.GetDay("Monday").LatestStartText="16:00";
			schedulingRuleDraft.MaxFutureAppointmentsText="2";
			schedulingRuleDraft.ConfirmExistingPatient=52;
			schedulingRuleDraft.FeeProcCode="D9987";
			schedulingRuleDraft.Reasons.Add(new SchedulingReasonDraft { Reason=" Toothache ",AppointmentTypeNum=11 });
			schedulingRuleDraft.TaskListNum=21;
			schedulingRuleDraft.TaskListNewPatientBooked=22;
			SchedulingRule schedulingRule=rig.Client.Save(schedulingRuleDraft,schedulingRuleChoices,null,"","key-1");
			Assert.AreEqual("key-1",rig.Server.GetRequests().Last(x => x.Method=="POST").GetHeader("Idempotency-Key"));
			Assert.AreEqual("{\"Audiences\":[\"ExistingPatient\",\"Staff\"],\"BusyOperatoryNums\":[3,4],\"Cancellation\":{\"ExemptIfBookedInsideWindow\":true,"
				+"\"FeeMode\":\"PerHourOfVisit\",\"FeeProcCode\":\"D9987\",\"MoveInsideWindowIsLate\":true,\"PatientMayCancel\":true,\"RecordOnTimeCancellation\":true},"
				+"\"ClinicNum\":1,\"Confirmation\":{\"ExistingPatient\":52},\"Days\":[{\"Breaks\":[{\"End\":\"13:00\",\"Start\":\"12:00\"}],\"Close\":\"17:00\","
				+"\"Day\":\"Monday\",\"LatestStart\":\"16:00\",\"Open\":\"08:00\"},{\"Close\":\"17:00\",\"Day\":\"Tuesday\",\"Open\":\"08:00\"},{\"Close\":\"17:00\","
				+"\"Day\":\"Wednesday\",\"Open\":\"08:00\"},{\"Close\":\"17:00\",\"Day\":\"Thursday\",\"Open\":\"08:00\"},{\"Close\":\"14:00\",\"Day\":\"Friday\","
				+"\"Open\":\"08:00\"}],\"IsEnabled\":true,\"LeadTime\":\"01:00:00\",\"MaxDaysAhead\":90,\"MaxFutureAppointments\":2,\"Name\":\"Weekday booking\","
				+"\"OperatoryNums\":[1,2],\"Packing\":{\"EmptyDayWallsOnly\":false,\"Enabled\":false,\"MaxDeadAir\":\"00:30:00\",\"MinUsableGap\":\"01:00:00\"},"
				+"\"Releases\":{\"AutoRules\":[],\"DefaultLatestDays\":45,\"Enabled\":false,\"ExpiryStaffTask\":true,\"NotifyStaffSchedule\":true,"
				+"\"NotifyWaitingSignature\":true,\"Presets\":[],\"ReopenOnCancel\":true,\"SoonDays\":14},"
				+"\"Requests\":{\"Length\":\"01:00:00\",\"ReasonTypes\":[{\"AppointmentTypeNum\":11,\"NeedsProcedures\":false,\"Reason\":\"Toothache\"}],"
				+"\"RecallHoldDays\":30},\"SlotStep\":\"00:30:00\",\"StaffTasks\":{\"Booked\":true,\"BookedFromLink\":true,\"BookedFromRelease\":true,\"Cancelled\":true,"
				+"\"TaskListNum\":21,\"TaskLists\":{\"NewPatientBooked\":22},\"WaitlistJoined\":true},\"VisitTypes\":[{\"AppointmentTypeNum\":9,"
				+"\"Audiences\":[\"ExistingPatient\"],\"IsDefault\":true,\"Mode\":\"Book\"}],\"Waitlist\":{\"Enabled\":true,\"MinDaysOut\":7}}",rig.BodyLast("POST"));
			JsonObject jsonObjectSent=rig.BodyLastObject("POST");
			Assert.IsFalse(jsonObjectSent.ContainsKey("Links"));
			Assert.IsFalse(jsonObjectSent["Requests"]!.AsObject().ContainsKey("MaxPreferredTimes"),"A constant: the API's default.");
			//Read back: the rows are what was typed; the API's defaults for the constants are not shown and a read-back sends nothing.
			SchedulingRule schedulingRuleBack=rig.Client.Read().Rules.Single();
			Assert.AreEqual(schedulingRule.RuleNum,schedulingRuleBack.RuleNum);
			Assert.AreEqual(3,schedulingRuleBack.Requests!.MaxPreferredTimes,"The fake API's default.");
			SchedulingRuleDraft schedulingRuleDraftBack=SchedulingRuleLogic.FromRule(schedulingRuleBack);
			Assert.AreEqual("Weekday booking",schedulingRuleDraftBack.Name);
			CollectionAssert.AreEqual(new[] { SchedulingAudiences.ExistingPatient,SchedulingAudiences.Staff },schedulingRuleDraftBack.Audiences);
			Assert.IsFalse(schedulingRuleDraftBack.IsBusyOnlyBooked);
			CollectionAssert.AreEqual(new long[] { 3,4 },schedulingRuleDraftBack.BusyOperatoryNums);
			Assert.IsTrue(schedulingRuleDraftBack.IsEveryBlockout);
			Assert.AreEqual("14:00",schedulingRuleDraftBack.GetDay("Friday").CloseText);
			Assert.AreEqual("12:00-13:00",schedulingRuleDraftBack.GetDay("Monday").BreaksText);
			Assert.AreEqual("16:00",schedulingRuleDraftBack.GetDay("Monday").LatestStartText);
			Assert.IsFalse(schedulingRuleDraftBack.GetDay("Saturday").IsOpen);
			Assert.AreEqual("0:30",schedulingRuleDraftBack.SlotStepText);
			Assert.AreEqual("1:00",schedulingRuleDraftBack.LeadTimeText);
			Assert.AreEqual("2",schedulingRuleDraftBack.MaxFutureAppointmentsText);
			Assert.AreEqual(52,schedulingRuleDraftBack.ConfirmExistingPatient);
			Assert.AreEqual(0,schedulingRuleDraftBack.ConfirmNewPatient);
			Assert.IsTrue(schedulingRuleDraftBack.IsBrokenApptWindow);
			Assert.AreEqual("D9987",schedulingRuleDraftBack.FeeProcCode);
			Assert.AreEqual("Toothache",schedulingRuleDraftBack.Reasons.Single().Reason);
			Assert.AreEqual(22,schedulingRuleDraftBack.TaskListNewPatientBooked);
			Assert.AreEqual(0,schedulingRuleDraftBack.TaskListBooked);
			Assert.IsNull(SchedulingRuleLogic.ToUpdate(schedulingRuleDraftBack,schedulingRuleChoices,schedulingRuleBack),"Read and saved unchanged: nothing sent.");
		}

		[TestMethod]
		public void Update_OnlyTheFieldsChanged_WithIfMatch() {
			using Rig rig=new Rig();
			SchedulingRule schedulingRuleSeed=rig.Fake.Add("Weekdays");
			ApiResponse<SchedulingRule> apiResponse=rig.Client.Get(schedulingRuleSeed.RuleNum);
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(apiResponse.Value!);
			//Nothing changed: nothing sent.
			Assert.AreSame(apiResponse.Value,rig.Client.Save(schedulingRuleDraft,Choices(),apiResponse.Value,apiResponse.ETag,"k"));
			Assert.AreEqual(0,rig.Server.GetRequests().Count(x => x.Method=="PUT"));
			//The name and the slot step only.
			schedulingRuleDraft.Name="Weekdays, all clinics";
			schedulingRuleDraft.SlotStepText="0:15";
			SchedulingRule schedulingRuleSaved=rig.Client.Save(schedulingRuleDraft,Choices(),apiResponse.Value,apiResponse.ETag,"k");
			Assert.AreEqual("{\"Name\":\"Weekdays, all clinics\",\"SlotStep\":\"00:15:00\"}",rig.BodyLast("PUT"));
			RecordedRequest recordedRequest=rig.Server.GetRequests().Last(x => x.Method=="PUT");
			Assert.AreEqual("\"sr"+schedulingRuleSeed.RuleNum.ToString(CultureInfo.InvariantCulture)+"-1\"",recordedRequest.GetHeader("If-Match"));
			Assert.AreEqual("Weekdays, all clinics",schedulingRuleSaved.Name);
			Assert.AreEqual(21,rig.Fake.Get(schedulingRuleSeed.RuleNum).Links!.LifetimeDays,"Links kept as the API had them.");
			Assert.AreEqual(true,rig.Fake.Get(schedulingRuleSeed.RuleNum).Releases!.Enabled,"Releases kept as the API had them.");
			//A durations typed differently but the same is not a change.
			ApiResponse<SchedulingRule> apiResponse2=rig.Client.Get(schedulingRuleSeed.RuleNum);
			SchedulingRuleDraft schedulingRuleDraft2=SchedulingRuleLogic.FromRule(apiResponse2.Value!);
			schedulingRuleDraft2.LeadTimeText=" 2:00";
			schedulingRuleDraft2.GetDay("Monday").OpenText="8:00";
			Assert.IsNull(SchedulingRuleLogic.ToUpdate(schedulingRuleDraft2,Choices(),apiResponse2.Value!));
		}

		[TestMethod]
		public void Update_ListsAndPartsSentWhole_NeverLinks_ReleasesOnlyChanged_RequestsKeepMaxPreferredTimes() {
			using Rig rig=new Rig();
			SchedulingRule schedulingRuleSeed=rig.Fake.Add("Weekdays",x => x.Requests!.MaxPreferredTimes=5);
			ApiResponse<SchedulingRule> apiResponse=rig.Client.Get(schedulingRuleSeed.RuleNum);
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(apiResponse.Value!);
			schedulingRuleDraft.OperatoryNums.Add(3);
			schedulingRuleDraft.VisitTypes[1].ProvNums.Add(4);
			schedulingRuleDraft.GetDay("Saturday").IsOpen=true;
			schedulingRuleDraft.GetDay("Saturday").OpenText="09:00";
			schedulingRuleDraft.GetDay("Saturday").CloseText="13:00";
			schedulingRuleDraft.RecallHoldDaysText="14";
			rig.Client.Save(schedulingRuleDraft,Choices(),apiResponse.Value,apiResponse.ETag,"k");
			JsonObject jsonObjectSent=rig.BodyLastObject("PUT");
			CollectionAssert.AreEquivalent(new[] { "OperatoryNums","VisitTypes","Days","Requests" },jsonObjectSent.Select(x => x.Key).ToList());
			Assert.AreEqual("[1,2,3]",jsonObjectSent["OperatoryNums"]!.ToJsonString(),"The whole list, not the one added.");
			Assert.AreEqual(2,jsonObjectSent["VisitTypes"]!.AsArray().Count,"Every visit type.");
			Assert.AreEqual("[3,4]",jsonObjectSent["VisitTypes"]![1]!["ProvNums"]!.ToJsonString());
			Assert.AreEqual(6,jsonObjectSent["Days"]!.AsArray().Count,"Every open day.");
			Assert.AreEqual("{\"Length\":\"01:00:00\",\"ReasonTypes\":[{\"AppointmentTypeNum\":11,\"NeedsProcedures\":false,\"Reason\":\"Toothache\"}],"
				+"\"RecallHoldDays\":14,\"TaskListNum\":21,\"TaskPriority\":null,\"MaxPreferredTimes\":5}",jsonObjectSent["Requests"]!.ToJsonString(),
				"The part whole, its null members written, and the rule set's own MaxPreferredTimes carried back.");
			Assert.IsFalse(jsonObjectSent.ContainsKey("Links"));
			Assert.IsFalse(jsonObjectSent.ContainsKey("Releases"),"The Releases tab not changed: not sent.");
			SchedulingRule schedulingRuleStored=rig.Fake.Get(schedulingRuleSeed.RuleNum);
			Assert.AreEqual(5,schedulingRuleStored.Requests!.MaxPreferredTimes);
			Assert.AreEqual(14,schedulingRuleStored.Requests.RecallHoldDays);
			Assert.AreEqual(21,schedulingRuleStored.Links!.LifetimeDays);
			Assert.AreEqual(30,schedulingRuleStored.Releases!.DefaultLatestDays);
			//Every tab but Releases changed at once: still never Links, and Releases not sent.
			ApiResponse<SchedulingRule> apiResponse2=rig.Client.Get(schedulingRuleSeed.RuleNum);
			SchedulingRuleDraft schedulingRuleDraft2=SchedulingRuleLogic.FromRule(apiResponse2.Value!);
			schedulingRuleDraft2.IsEnabled=false;
			schedulingRuleDraft2.IsPackingEnabled=true;
			schedulingRuleDraft2.ConfirmStaff=53;
			schedulingRuleDraft2.PatientMayCancel=false;
			schedulingRuleDraft2.IsWaitlistEnabled=false;
			schedulingRuleDraft2.TaskBookedFromRelease=false;
			JsonObject jsonObjectAll=SchedulingRuleLogic.ToUpdate(schedulingRuleDraft2,Choices(),apiResponse2.Value!)!;
			CollectionAssert.AreEquivalent(new[] { "IsEnabled","Packing","Confirmation","Cancellation","Waitlist","StaffTasks" },
				jsonObjectAll.Select(x => x.Key).ToList());
		}

		[TestMethod]
		public void Update_ClearedValues_SentAsNull() {
			using Rig rig=new Rig();
			SchedulingRule schedulingRuleSeed=rig.Fake.Add("Weekdays",x => {
				x.MaxFutureAppointments=2;
				x.BusyOperatoryNums=new List<long> { 3 };
				x.BlockingBlockoutTypes=new List<long> { 41 };
				x.StaffTasks=new SchedulingStaffTasks { TaskListNum=21,TaskLists=new SchedulingStaffTasksTaskLists { Cancelled=23 } };
			});
			ApiResponse<SchedulingRule> apiResponse=rig.Client.Get(schedulingRuleSeed.RuleNum);
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(apiResponse.Value!);
			schedulingRuleDraft.ClinicNum=0;
			schedulingRuleDraft.MaxFutureAppointmentsText="";
			schedulingRuleDraft.IsBusyOnlyBooked=true;
			schedulingRuleDraft.IsEveryBlockout=true;
			schedulingRuleDraft.IsBrokenApptWindow=true;
			schedulingRuleDraft.FeeProcCode=" ";
			schedulingRuleDraft.TaskListCancelled=0;
			rig.Client.Save(schedulingRuleDraft,Choices(),apiResponse.Value,apiResponse.ETag,"k");
			JsonObject jsonObjectSent=rig.BodyLastObject("PUT");
			foreach(string field in new[] { "ClinicNum","MaxFutureAppointments","BusyOperatoryNums","BlockingBlockoutTypes" }) {
				Assert.IsTrue(jsonObjectSent.ContainsKey(field) && jsonObjectSent[field]==null,field+" sent as null.");
			}
			JsonObject jsonObjectCancellation=jsonObjectSent["Cancellation"]!.AsObject();
			Assert.IsTrue(jsonObjectCancellation.ContainsKey("Window") && jsonObjectCancellation["Window"]==null,"The practice's interval: null.");
			Assert.IsTrue(jsonObjectCancellation.ContainsKey("FeeProcCode") && jsonObjectCancellation["FeeProcCode"]==null,"No late fee: null.");
			JsonObject jsonObjectTaskLists=jsonObjectSent["StaffTasks"]!["TaskLists"]!.AsObject();
			Assert.AreEqual(6,jsonObjectTaskLists.Count,"Each kind's list written.");
			Assert.IsNull(jsonObjectTaskLists["Cancelled"]);
			SchedulingRule schedulingRuleStored=rig.Fake.Get(schedulingRuleSeed.RuleNum);
			Assert.IsNull(schedulingRuleStored.ClinicNum);
			Assert.IsNull(schedulingRuleStored.MaxFutureAppointments);
			Assert.IsNull(schedulingRuleStored.BusyOperatoryNums);
			Assert.IsNull(schedulingRuleStored.Cancellation!.Window);
			Assert.IsNull(schedulingRuleStored.Cancellation.FeeProcCode);
			Assert.AreEqual(21,schedulingRuleStored.StaffTasks!.TaskListNum);
		}

		[TestMethod]
		public void Update_412_WhenChangedElsewhere_NothingSaved() {
			using Rig rig=new Rig();
			SchedulingRule schedulingRuleSeed=rig.Fake.Add("Weekdays");
			ApiResponse<SchedulingRule> apiResponse=rig.Client.Get(schedulingRuleSeed.RuleNum);
			rig.Fake.ChangeElsewhere(schedulingRuleSeed.RuleNum);
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(apiResponse.Value!);
			schedulingRuleDraft.Name="Changed here";
			ApiPreconditionFailedException apiPreconditionFailedException=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => rig.Client.Save(schedulingRuleDraft,Choices(),apiResponse.Value,apiResponse.ETag,"k"));
			Assert.AreEqual(SchedulingRulesClient.MessageChanged,apiPreconditionFailedException.Message);
			Assert.AreEqual("Weekdays",rig.Fake.Get(schedulingRuleSeed.RuleNum).Name);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Client.Update(schedulingRuleSeed.RuleNum,"",new JsonObject { ["Name"]="X" }),
				"Never sent without the ETag of a read.");
			//Edit reads the rule set again first: one changed since the list was read is refused before the window opens.
			SchedulingRule schedulingRuleListed=rig.Client.Read().Rules.Single();
			rig.Fake.ChangeElsewhere(schedulingRuleSeed.RuleNum);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Client.GetFresh(schedulingRuleListed));
		}

		[TestMethod]
		public void Save_422_ByTheWindowsLabels_409_TheApisMessage_403() {
			using Rig rig=new Rig();
			SchedulingRuleChoices schedulingRuleChoices=Choices();
			//422 on a create: an appointment type the API does not have.
			SchedulingRuleDraft schedulingRuleDraft=NewDraftValid("Weekdays");
			schedulingRuleDraft.VisitTypes.Add(new SchedulingVisitTypeDraft { AppointmentTypeNum=99,Audiences=new List<string> { SchedulingAudiences.Staff } });
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.Save(schedulingRuleDraft,schedulingRuleChoices,null,"","k1"));
			Assert.AreEqual(422,apiException.Status);
			Assert.AreEqual("The rule set was not saved.\r\nVisit types, row 2: No such appointment type, or it is hidden.",
				SchedulingRuleLogic.GetSaveProblem(apiException));
			//422 on an update: a late fee code the API does not have.
			SchedulingRule schedulingRuleSeed=rig.Fake.Add("Weekdays");
			ApiResponse<SchedulingRule> apiResponse=rig.Client.Get(schedulingRuleSeed.RuleNum);
			SchedulingRuleDraft schedulingRuleDraftFee=SchedulingRuleLogic.FromRule(apiResponse.Value!);
			schedulingRuleDraftFee.FeeProcCode="D9999";
			apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.Save(schedulingRuleDraftFee,schedulingRuleChoices,apiResponse.Value,apiResponse.ETag,"k"));
			Assert.AreEqual("The rule set was not saved.\r\nCancellation, late fee code: No such procedure code.",SchedulingRuleLogic.GetSaveProblem(apiException));
			Assert.AreEqual("D9987",rig.Fake.Get(schedulingRuleSeed.RuleNum).Cancellation!.FeeProcCode,"Nothing saved.");
			//409: the API's message as it is.
			rig.Fake.ConflictNext="Another enabled rule set covers this clinic and these patients.";
			apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.Save(NewDraftValid("Second"),schedulingRuleChoices,null,"","k2"));
			Assert.AreEqual(409,apiException.Status);
			Assert.AreEqual("Another enabled rule set covers this clinic and these patients.",SchedulingRuleLogic.GetSaveProblem(apiException));
			//403: the API checks the permission too.
			rig.Fake.UsersWithoutPermission.Add(UserNum);
			apiException=Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.Save(NewDraftValid("Third"),schedulingRuleChoices,null,"","k3"));
			Assert.AreEqual("Not authorized for Patient Services Setup.",apiException.Message);
			Assert.AreEqual(1,rig.Fake.ListRules.Count);
		}

		[TestMethod]
		public void Delete_ReadsTheRuleSetAgain_WithIfMatch_412WhenChanged() {
			using Rig rig=new Rig();
			SchedulingRule schedulingRuleA=rig.Fake.Add("A rule set");
			SchedulingRule schedulingRuleB=rig.Fake.Add("B rule set");
			List<SchedulingRule> listRules=rig.Client.Read().Rules;
			rig.Client.DeleteListed(listRules[0]);
			Assert.IsFalse(rig.Fake.ListRules.Any(x => x.RuleNum==schedulingRuleA.RuleNum));
			RecordedRequest recordedRequest=rig.Server.GetRequests().Last(x => x.Method=="DELETE");
			Assert.AreEqual("\"sr"+schedulingRuleA.RuleNum.ToString(CultureInfo.InvariantCulture)+"-1\"",recordedRequest.GetHeader("If-Match"));
			rig.Fake.ChangeElsewhere(schedulingRuleB.RuleNum);
			ApiPreconditionFailedException apiPreconditionFailedException=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => rig.Client.DeleteListed(listRules[1]));
			Assert.AreEqual(SchedulingRulesClient.MessageChanged,apiPreconditionFailedException.Message);
			Assert.IsTrue(rig.Fake.ListRules.Any(x => x.RuleNum==schedulingRuleB.RuleNum),"Not deleted: it changed since the list was read.");
			Assert.AreEqual(1,rig.Server.GetRequests().Count(x => x.Method=="DELETE"));
		}
		#endregion The client against the fake API

		#region Each tab's JSON both ways
		///<summary>A rule set with every part set (fictional), as the API sends it.</summary>
		internal static SchedulingRule RuleFull() {
			return new SchedulingRule {
				RuleNum=401,Name="Main office",IsEnabled=true,ClinicNum=2,
				Audiences=new List<string> { SchedulingAudiences.Link,SchedulingAudiences.ExistingPatient,SchedulingAudiences.NewPatient },
				OperatoryNums=new List<long> { 1,2,3 },BusyOperatoryNums=new List<long> { 4 },BlockingBlockoutTypes=new List<long> { 41,42 },
				VisitTypes=new List<SchedulingVisitTypeRule> {
					new SchedulingVisitTypeRule { AppointmentTypeNum=9,Label="Cleaning and check-up",Description="About an hour with a hygienist.",
						Audiences=new List<string> { SchedulingAudiences.ExistingPatient,SchedulingAudiences.Link },Mode="Book",OperatoryNums=new List<long> { 3 },
						IsDefault=true },
					new SchedulingVisitTypeRule { AppointmentTypeNum=8,Audiences=new List<string> { SchedulingAudiences.NewPatient },Mode="Both",
						ProvNums=new List<long> { 3,6 } },
					new SchedulingVisitTypeRule { AppointmentTypeNum=11,Label="Toothache",Audiences=new List<string> { SchedulingAudiences.ExistingPatient },
						Mode="Request" },
				},
				Days=new List<SchedulingDayRule> {
					new SchedulingDayRule { Day="Monday",Open="08:00",Close="17:00",LatestStart="16:00",Breaks=new List<SchedulingTimeRange> {
						new SchedulingTimeRange { Start="12:00",End="13:00" } } },
					new SchedulingDayRule { Day="Tuesday",Open="08:00",Close="17:00",Breaks=new List<SchedulingTimeRange> {
						new SchedulingTimeRange { Start="12:00",End="13:00" },new SchedulingTimeRange { Start="15:00",End="15:15" } } },
					new SchedulingDayRule { Day="Thursday",Open="10:00",Close="19:00" },
					new SchedulingDayRule { Day="Saturday",Open="09:00",Close="13:00" },
				},
				SlotStep="00:15:00",LeadTime="24:00:00",MaxDaysAhead=120,MaxFutureAppointments=3,
				Packing=new SchedulingPacking { Enabled=true,MaxDeadAir="00:20:00",MinUsableGap="00:50:00",EmptyDayWallsOnly=true },
				Confirmation=new SchedulingConfirmation { ExistingPatient=52,NewPatient=51,Link=52,Staff=53,Confirmed=53 },
				Cancellation=new SchedulingCancellationRule { PatientMayCancel=true,Window="48:00:00",ExemptIfBookedInsideWindow=false,MoveInsideWindowIsLate=true,
					FeeProcCode="D9987",FeeMode="PerHourOfVisit",RecordOnTimeCancellation=false },
				Requests=new SchedulingRequestRules { TaskListNum=23,TaskPriority=31,Length="00:45:00",MaxPreferredTimes=3,RecallHoldDays=45,
					ReasonTypes=new List<SchedulingRequestRulesReasonTypesItem> {
						new SchedulingRequestRulesReasonTypesItem { Reason="Broken tooth",AppointmentTypeNum=11 },
						new SchedulingRequestRulesReasonTypesItem { Reason="Finish my treatment",AppointmentTypeNum=10,NeedsProcedures=true } } },
				Waitlist=new SchedulingWaitlistRules { Enabled=true,MinDaysOut=14 },
				StaffTasks=new SchedulingStaffTasks { Booked=true,Cancelled=true,BookedFromLink=false,WaitlistJoined=true,BookedFromRelease=true,TaskListNum=21,
					TaskLists=new SchedulingStaffTasksTaskLists { NewPatientBooked=22,WaitlistJoined=23 } },
				Links=new SchedulingLinkRules { LifetimeDays=21,ConfirmValidDaysAfter=3 },
				Releases=new SchedulingReleaseRules { Enabled=true },
				DateTStamp=new DateTimeOffset(2026,12,1,9,0,0,TimeSpan.FromHours(-8)),
			};
		}

		///<summary>The draft of RuleFull, one tab changed by actionChange; the fields its update sends.</summary>
		private static JsonObject UpdateOf(Action<SchedulingRuleDraft> actionChange) {
			SchedulingRule schedulingRule=RuleFull();
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(schedulingRule);
			actionChange(schedulingRuleDraft);
			return SchedulingRuleLogic.ToUpdate(schedulingRuleDraft,Choices(),schedulingRule)!;
		}

		[TestMethod]
		public void General_BothWays() {
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(RuleFull());
			Assert.AreEqual("Main office",schedulingRuleDraft.Name);
			Assert.AreEqual(2,schedulingRuleDraft.ClinicNum);
			CollectionAssert.AreEquivalent(new[] { SchedulingAudiences.Link,SchedulingAudiences.ExistingPatient,SchedulingAudiences.NewPatient },
				schedulingRuleDraft.Audiences);
			Assert.IsFalse(schedulingRuleDraft.IsBusyOnlyBooked);
			CollectionAssert.AreEqual(new long[] { 41,42 },schedulingRuleDraft.BlockingBlockoutTypes);
			JsonObject jsonObject=UpdateOf(x => {
				x.Audiences.Add(SchedulingAudiences.Staff);
				x.IsEveryBlockout=true;
			});
			Assert.AreEqual("{\"Audiences\":[\"ExistingPatient\",\"NewPatient\",\"Link\",\"Staff\"],\"BlockingBlockoutTypes\":null}",jsonObject.ToJsonString());
		}

		[TestMethod]
		public void VisitTypes_BothWays() {
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(RuleFull());
			Assert.AreEqual(3,schedulingRuleDraft.VisitTypes.Count);
			SchedulingVisitTypeDraft schedulingVisitTypeDraft=schedulingRuleDraft.VisitTypes[0];
			Assert.AreEqual("Cleaning and check-up",schedulingVisitTypeDraft.Label);
			Assert.IsFalse(schedulingVisitTypeDraft.IsAllOperatories);
			Assert.IsTrue(schedulingVisitTypeDraft.IsAnyProvider);
			Assert.IsTrue(schedulingVisitTypeDraft.IsDefault);
			Assert.IsTrue(schedulingRuleDraft.VisitTypes[1].IsAllOperatories);
			CollectionAssert.AreEqual(new long[] { 3,6 },schedulingRuleDraft.VisitTypes[1].ProvNums);
			JsonObject jsonObject=UpdateOf(x => {
				x.VisitTypes[2].Label="";
				x.VisitTypes[2].Mode=SchedulingVisitModes.Both;
			});
			Assert.AreEqual("{\"VisitTypes\":[{\"AppointmentTypeNum\":9,\"Audiences\":[\"ExistingPatient\",\"Link\"],\"Description\":\"About an hour with a hygienist.\","
				+"\"IsDefault\":true,\"Label\":\"Cleaning and check-up\",\"Mode\":\"Book\",\"OperatoryNums\":[3]},{\"AppointmentTypeNum\":8,\"Audiences\":[\"NewPatient\"],"
				+"\"IsDefault\":false,\"Mode\":\"Both\",\"ProvNums\":[3,6]},{\"AppointmentTypeNum\":11,\"Audiences\":[\"ExistingPatient\"],\"IsDefault\":false,"
				+"\"Mode\":\"Both\"}]}",jsonObject.ToJsonString(),"The whole list; a blank name patients see leaves the appointment type's.");
		}

		[TestMethod]
		public void Hours_BothWays() {
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(RuleFull());
			Assert.AreEqual(7,schedulingRuleDraft.Days.Count);
			CollectionAssert.AreEqual(new[] { true,true,false,true,false,true,false },schedulingRuleDraft.Days.Select(x => x.IsOpen).ToList());
			Assert.AreEqual("12:00-13:00, 15:00-15:15",schedulingRuleDraft.GetDay("Tuesday").BreaksText);
			Assert.AreEqual("16:00",schedulingRuleDraft.GetDay("Monday").LatestStartText);
			JsonObject jsonObject=UpdateOf(x => {
				x.GetDay("Thursday").IsOpen=false;
				x.GetDay("Friday").IsOpen=true;
				x.GetDay("Friday").OpenText="7:30";
				x.GetDay("Friday").CloseText="12:00";
				x.GetDay("Monday").LatestStartText="";
				x.GetDay("Tuesday").BreaksText="12:00-13:00;15:00-15:15\r\n";
			});
			Assert.AreEqual("{\"Days\":[{\"Breaks\":[{\"End\":\"13:00\",\"Start\":\"12:00\"}],\"Close\":\"17:00\",\"Day\":\"Monday\",\"Open\":\"08:00\"},"
				+"{\"Breaks\":[{\"End\":\"13:00\",\"Start\":\"12:00\"},{\"End\":\"15:15\",\"Start\":\"15:00\"}],\"Close\":\"17:00\",\"Day\":\"Tuesday\",\"Open\":\"08:00\"},"
				+"{\"Close\":\"12:00\",\"Day\":\"Friday\",\"Open\":\"07:30\"},{\"Close\":\"13:00\",\"Day\":\"Saturday\",\"Open\":\"09:00\"}]}",jsonObject.ToJsonString());
		}

		[TestMethod]
		public void Booking_BothWays() {
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(RuleFull());
			Assert.AreEqual("0:15",schedulingRuleDraft.SlotStepText);
			Assert.AreEqual("24:00",schedulingRuleDraft.LeadTimeText);
			Assert.AreEqual("120",schedulingRuleDraft.MaxDaysAheadText);
			Assert.AreEqual("3",schedulingRuleDraft.MaxFutureAppointmentsText);
			Assert.IsTrue(schedulingRuleDraft.IsPackingEnabled);
			Assert.AreEqual("0:20",schedulingRuleDraft.MaxDeadAirText);
			Assert.AreEqual("0:50",schedulingRuleDraft.MinUsableGapText);
			Assert.IsTrue(schedulingRuleDraft.IsEmptyDayWallsOnly);
			JsonObject jsonObject=UpdateOf(x => {
				x.LeadTimeText="48:00";
				x.MaxDaysAheadText="365";
				x.MinUsableGapText="1:00";
			});
			Assert.AreEqual("{\"LeadTime\":\"48:00:00\",\"MaxDaysAhead\":365,\"Packing\":{\"EmptyDayWallsOnly\":true,\"Enabled\":true,\"MaxDeadAir\":\"00:20:00\","
				+"\"MinUsableGap\":\"01:00:00\"}}",jsonObject.ToJsonString());
		}

		[TestMethod]
		public void Statuses_BothWays() {
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(RuleFull());
			Assert.AreEqual(52,schedulingRuleDraft.ConfirmExistingPatient);
			Assert.AreEqual(51,schedulingRuleDraft.ConfirmNewPatient);
			Assert.AreEqual(53,schedulingRuleDraft.ConfirmConfirmed);
			JsonObject jsonObject=UpdateOf(x => x.ConfirmNewPatient=0);
			Assert.AreEqual("{\"Confirmation\":{\"Confirmed\":53,\"ExistingPatient\":52,\"Link\":52,\"Staff\":53,\"NewPatient\":null}}",jsonObject.ToJsonString());
		}

		[TestMethod]
		public void Cancellation_BothWays() {
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(RuleFull());
			Assert.IsFalse(schedulingRuleDraft.IsBrokenApptWindow);
			Assert.AreEqual("48:00",schedulingRuleDraft.CancelWindowText);
			Assert.IsFalse(schedulingRuleDraft.ExemptIfBookedInsideWindow);
			Assert.AreEqual(SchedulingFeeModes.PerHourOfVisit,schedulingRuleDraft.FeeMode);
			Assert.IsFalse(schedulingRuleDraft.RecordOnTimeCancellation);
			JsonObject jsonObject=UpdateOf(x => {
				x.CancelWindowText="24:00";
				x.FeeMode=SchedulingFeeModes.Flat;
			});
			Assert.AreEqual("{\"Cancellation\":{\"ExemptIfBookedInsideWindow\":false,\"FeeMode\":\"Flat\",\"FeeProcCode\":\"D9987\",\"MoveInsideWindowIsLate\":true,"
				+"\"PatientMayCancel\":true,\"RecordOnTimeCancellation\":false,\"Window\":\"24:00:00\"}}",jsonObject.ToJsonString());
		}

		[TestMethod]
		public void RequestsAndWaitlist_BothWays() {
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(RuleFull());
			Assert.AreEqual(23,schedulingRuleDraft.RequestTaskListNum);
			Assert.AreEqual(31,schedulingRuleDraft.RequestTaskPriority);
			Assert.AreEqual("0:45",schedulingRuleDraft.RequestLengthText);
			Assert.AreEqual("45",schedulingRuleDraft.RecallHoldDaysText);
			Assert.AreEqual(2,schedulingRuleDraft.Reasons.Count);
			Assert.IsTrue(schedulingRuleDraft.Reasons[1].NeedsProcedures);
			Assert.AreEqual("14",schedulingRuleDraft.WaitlistMinDaysOutText);
			JsonObject jsonObject=UpdateOf(x => {
				x.Reasons.RemoveAt(0);
				x.WaitlistMinDaysOutText="0";
			});
			Assert.AreEqual("{\"Requests\":{\"Length\":\"00:45:00\",\"ReasonTypes\":[{\"AppointmentTypeNum\":10,\"NeedsProcedures\":true,\"Reason\":\"Finish my treatment\"}],"
				+"\"RecallHoldDays\":45,\"TaskListNum\":23,\"TaskPriority\":31,\"MaxPreferredTimes\":3},\"Waitlist\":{\"Enabled\":true,\"MinDaysOut\":0}}",
				jsonObject.ToJsonString());
		}

		[TestMethod]
		public void StaffTasks_BothWays_TheReleaseEventToo() {
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(RuleFull());
			Assert.IsFalse(schedulingRuleDraft.TaskBookedFromLink);
			Assert.IsTrue(schedulingRuleDraft.TaskBookedFromRelease);
			Assert.AreEqual(21,schedulingRuleDraft.TaskListNum);
			Assert.AreEqual(22,schedulingRuleDraft.TaskListNewPatientBooked);
			Assert.AreEqual(0,schedulingRuleDraft.TaskListBooked);
			JsonObject jsonObject=UpdateOf(x => {
				x.TaskBookedFromRelease=false;
				x.TaskListBookedFromRelease=23;
			});
			Assert.AreEqual("{\"StaffTasks\":{\"Booked\":true,\"BookedFromLink\":false,\"BookedFromRelease\":false,\"Cancelled\":true,\"TaskListNum\":21,"
				+"\"TaskLists\":{\"BookedFromRelease\":23,\"NewPatientBooked\":22,\"WaitlistJoined\":23,\"Booked\":null,\"BookedFromLink\":null,\"Cancelled\":null},"
				+"\"WaitlistJoined\":true}}",jsonObject.ToJsonString());
		}

		[TestMethod]
		public void PartsLeftOut_ShowTheSpecificationsDefaults_SendNothing() {
			SchedulingRule schedulingRule=new SchedulingRule { RuleNum=5,Name="Bare",IsEnabled=false,SlotStep="00:30:00",LeadTime="01:00:00",MaxDaysAhead=30 };
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(schedulingRule);
			Assert.IsTrue(schedulingRuleDraft.PatientMayCancel);
			Assert.IsTrue(schedulingRuleDraft.IsBrokenApptWindow);
			Assert.IsTrue(schedulingRuleDraft.TaskBooked && schedulingRuleDraft.TaskCancelled && schedulingRuleDraft.TaskBookedFromLink
				&& schedulingRuleDraft.TaskWaitlistJoined && schedulingRuleDraft.TaskBookedFromRelease);
			Assert.AreEqual("30",schedulingRuleDraft.RecallHoldDaysText);
			Assert.AreEqual("7",schedulingRuleDraft.WaitlistMinDaysOutText);
			Assert.AreEqual("1:00",schedulingRuleDraft.RequestLengthText);
			Assert.IsNull(SchedulingRuleLogic.ToUpdate(schedulingRuleDraft,Choices(),schedulingRule));
			//A value this build does not know is kept, not dropped.
			SchedulingRule schedulingRuleNewer=RuleFull();
			schedulingRuleNewer.Audiences.Add("Kiosk");
			SchedulingRuleDraft schedulingRuleDraftNewer=SchedulingRuleLogic.FromRule(schedulingRuleNewer);
			schedulingRuleDraftNewer.Audiences.Remove(SchedulingAudiences.Link);
			Assert.AreEqual("{\"Audiences\":[\"ExistingPatient\",\"NewPatient\",\"Kiosk\"]}",
				SchedulingRuleLogic.ToUpdate(schedulingRuleDraftNewer,Choices(),schedulingRuleNewer)!.ToJsonString());
		}
		#endregion Each tab's JSON both ways

		#region Checks, times, texts
		[TestMethod]
		public void Check_EachProblem_OnItsTab() {
			SchedulingRuleChoices schedulingRuleChoices=Choices();
			void AssertProblem(Action<SchedulingRuleDraft> actionChange,string tabExpected,string textExpected) {
				SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(RuleFull());
				actionChange(schedulingRuleDraft);
				string problem=SchedulingRuleLogic.Check(schedulingRuleDraft,schedulingRuleChoices,out string tab);
				Assert.AreEqual(textExpected,problem);
				Assert.AreEqual(tabExpected,tab);
				Assert.ThrowsExactly<ArgumentException>(() => SchedulingRuleLogic.ToUpdate(schedulingRuleDraft,schedulingRuleChoices,RuleFull()));
			}
			Assert.AreEqual("",SchedulingRuleLogic.Check(SchedulingRuleLogic.FromRule(RuleFull()),schedulingRuleChoices,out string tabNone));
			Assert.AreEqual("",tabNone);
			AssertProblem(x => x.Name=" ",SchedulingRuleTabs.General,"General: type a name for the rule set.");
			AssertProblem(x => x.Name=new string('a',101),SchedulingRuleTabs.General,"General: the name is longer than 100 characters.");
			AssertProblem(x => x.OperatoryNums.Clear(),SchedulingRuleTabs.General,"General: check the operatories that may be booked online.");
			AssertProblem(x => x.BusyOperatoryNums.Clear(),SchedulingRuleTabs.General,
				"General: check the operatories whose appointments also block a time, or choose the booked operatory only.");
			AssertProblem(x => x.BlockingBlockoutTypes.Clear(),SchedulingRuleTabs.General,
				"General: check the blockout types that block a time, or choose every blockout.");
			AssertProblem(x => x.VisitTypes.Clear(),SchedulingRuleTabs.VisitTypes,"Visit types: add the visit types patients may book.");
			AssertProblem(x => x.VisitTypes[0].AppointmentTypeNum=0,SchedulingRuleTabs.VisitTypes,"Visit types: row 1: choose the appointment type.");
			AssertProblem(x => x.VisitTypes[1].AppointmentTypeNum=9,SchedulingRuleTabs.VisitTypes,"Visit types: Cleaning is offered twice.");
			AssertProblem(x => x.VisitTypes[1].Audiences.Clear(),SchedulingRuleTabs.VisitTypes,"Visit types: New Patient Exam: check who may book it.");
			AssertProblem(x => x.VisitTypes[0].OperatoryNums.Clear(),SchedulingRuleTabs.VisitTypes,
				"Visit types: Cleaning: check its operatories, or choose all of the rule set's.");
			AssertProblem(x => x.VisitTypes[1].ProvNums.Clear(),SchedulingRuleTabs.VisitTypes,
				"Visit types: New Patient Exam: check its providers, or choose any provider.");
			AssertProblem(x => x.VisitTypes[0].Description=new string('a',501),SchedulingRuleTabs.VisitTypes,
				"Visit types: Cleaning: the description is longer than 500 characters.");
			AssertProblem(x => x.Days.ForEach(y => y.IsOpen=false),SchedulingRuleTabs.Hours,"Hours, check the days online booking is open.");
			AssertProblem(x => x.GetDay("Monday").OpenText="8",SchedulingRuleTabs.Hours,"Hours, Monday: type the open time as HH:MM (08:00).");
			AssertProblem(x => x.GetDay("Monday").CloseText="24:30",SchedulingRuleTabs.Hours,"Hours, Monday: type the close time as HH:MM (17:00).");
			AssertProblem(x => x.GetDay("Monday").CloseText="07:00",SchedulingRuleTabs.Hours,"Hours, Monday: the close time is not after the open time.");
			AssertProblem(x => x.GetDay("Monday").LatestStartText="17:00",SchedulingRuleTabs.Hours,
				"Hours, Monday: the latest start is not between the open and close times.");
			AssertProblem(x => x.GetDay("Tuesday").BreaksText="noon",SchedulingRuleTabs.Hours,"Hours, Tuesday: the break noon is not Start-End (12:00-13:00).");
			AssertProblem(x => x.GetDay("Tuesday").BreaksText="13:00-12:00",SchedulingRuleTabs.Hours,"Hours, Tuesday: the break 13:00-12:00 ends before it starts.");
			AssertProblem(x => x.GetDay("Tuesday").BreaksText="16:30-17:30",SchedulingRuleTabs.Hours,
				"Hours, Tuesday: the break 16:30-17:30 is not inside the open hours.");
			AssertProblem(x => x.SlotStepText="0:00",SchedulingRuleTabs.Booking,
				"Booking: type how often times are offered as h:mm, more than 0:00 and at most 24:00 (0:30).");
			AssertProblem(x => x.LeadTimeText="1h",SchedulingRuleTabs.Booking,"Booking: type the least notice as h:mm (1:00; 0:00 for none).");
			AssertProblem(x => x.MaxDaysAheadText="731",SchedulingRuleTabs.Booking,"Booking: type the last bookable day as days ahead, 1 to 730.");
			AssertProblem(x => x.MaxDaysAheadText="",SchedulingRuleTabs.Booking,"Booking: type the last bookable day as days ahead, 1 to 730.");
			AssertProblem(x => x.MaxFutureAppointmentsText="0",SchedulingRuleTabs.Booking,
				"Booking: type the most future appointments a patient may hold, 1 to 999, or leave it blank for no limit.");
			AssertProblem(x => x.MinUsableGapText="0:10",SchedulingRuleTabs.Booking,
				"Booking: the gaps packing does not allow start above 0:00 and end after they start (0:30 to 1:00).");
			AssertProblem(x => x.CancelWindowText="",SchedulingRuleTabs.Cancellation,
				"Cancellation: type the late window as h:mm (24:00), or choose the practice's broken appointment interval.");
			AssertProblem(x => x.FeeProcCode="X1",SchedulingRuleTabs.Cancellation,"Cancellation: X1 is not a procedure code.");
			AssertProblem(x => x.RequestLengthText="",SchedulingRuleTabs.Requests,
				"Requests and waitlist: type the length used to check preferred times as h:mm (1:00).");
			AssertProblem(x => x.RecallHoldDaysText="366",SchedulingRuleTabs.Requests,"Requests and waitlist: type the recall hold as days, 0 to 365.");
			AssertProblem(x => x.Reasons[0].Reason="",SchedulingRuleTabs.Requests,"Requests and waitlist: reason 1: type the reason a patient gives.");
			AssertProblem(x => x.Reasons[1].AppointmentTypeNum=0,SchedulingRuleTabs.Requests,"Requests and waitlist: reason 2: choose the visit type it is booked as.");
			AssertProblem(x => x.WaitlistMinDaysOutText="-1",SchedulingRuleTabs.Requests,"Requests and waitlist: type the days out for the waitlist, 0 to 3650.");
			//A rule set turned off may be saved unfinished: no operatories, visit types or days needed yet.
			SchedulingRuleDraft schedulingRuleDraftOff=SchedulingRuleLogic.NewDraft();
			schedulingRuleDraftOff.Name="Not yet";
			schedulingRuleDraftOff.IsEnabled=false;
			schedulingRuleDraftOff.Days.ForEach(x => x.IsOpen=false);
			Assert.AreEqual("",SchedulingRuleLogic.Check(schedulingRuleDraftOff,schedulingRuleChoices));
			//Packing off: its gaps are only checked as times.
			SchedulingRuleDraft schedulingRuleDraftPacking=SchedulingRuleLogic.FromRule(RuleFull());
			schedulingRuleDraftPacking.IsPackingEnabled=false;
			schedulingRuleDraftPacking.MinUsableGapText="0:10";
			Assert.AreEqual("",SchedulingRuleLogic.Check(schedulingRuleDraftPacking,schedulingRuleChoices));
		}

		[TestMethod]
		public void NewDraft_TheSpecificationsExamplesAndDefaults() {
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.NewDraft();
			Assert.IsTrue(schedulingRuleDraft.IsEnabled);
			CollectionAssert.AreEqual(SchedulingAudiences.All.ToList(),schedulingRuleDraft.Audiences);
			CollectionAssert.AreEqual(new[] { true,true,true,true,true,false,false },schedulingRuleDraft.Days.Select(x => x.IsOpen).ToList());
			Assert.AreEqual("08:00",schedulingRuleDraft.GetDay("Monday").OpenText);
			Assert.AreEqual("0:30",schedulingRuleDraft.SlotStepText);
			Assert.AreEqual("1:00",schedulingRuleDraft.LeadTimeText);
			Assert.AreEqual("90",schedulingRuleDraft.MaxDaysAheadText);
			Assert.IsFalse(schedulingRuleDraft.IsPackingEnabled);
			Assert.AreEqual("General: type a name for the rule set.",SchedulingRuleLogic.Check(schedulingRuleDraft,Choices()));
		}

		[TestMethod]
		public void Times_DurationsAndTimesOfDay() {
			Assert.IsTrue(SchedulingRuleLogic.TryParseDuration("0:30",out TimeSpan timeSpan));
			Assert.AreEqual(TimeSpan.FromMinutes(30),timeSpan);
			Assert.IsTrue(SchedulingRuleLogic.TryParseDuration(" 100:05 ",out timeSpan));
			Assert.AreEqual("100:05:00",SchedulingRuleLogic.ToApiDuration(timeSpan));
			Assert.IsFalse(SchedulingRuleLogic.TryParseDuration("0:60",out timeSpan));
			Assert.IsFalse(SchedulingRuleLogic.TryParseDuration("30",out timeSpan));
			Assert.IsFalse(SchedulingRuleLogic.TryParseDuration("1000:00",out timeSpan));
			Assert.AreEqual("00:30:00",SchedulingRuleLogic.ToApiDuration(TimeSpan.FromMinutes(30)));
			Assert.AreEqual("0:30",SchedulingRuleLogic.FromApiDuration("00:30:00",""));
			Assert.AreEqual("24:00",SchedulingRuleLogic.FromApiDuration("24:00:00",""));
			Assert.AreEqual("1:00",SchedulingRuleLogic.FromApiDuration("01:00:59",""),"Seconds dropped.");
			Assert.AreEqual("P1D",SchedulingRuleLogic.FromApiDuration("P1D",""),"Not a duration: shown as it is, for the check to name.");
			Assert.AreEqual("0:30",SchedulingRuleLogic.FromApiDuration(null,"0:30"));
			Assert.IsTrue(SchedulingRuleLogic.TryParseTimeOfDay("7:05",allow24:false,out int minutes));
			Assert.AreEqual("07:05",SchedulingRuleLogic.ToApiTimeOfDay(minutes));
			Assert.IsTrue(SchedulingRuleLogic.TryParseTimeOfDay("24:00",allow24:true,out minutes));
			Assert.IsFalse(SchedulingRuleLogic.TryParseTimeOfDay("24:00",allow24:false,out minutes));
			Assert.IsFalse(SchedulingRuleLogic.TryParseTimeOfDay("12:75",allow24:true,out minutes));
			List<SchedulingTimeRange>? listBreaks=SchedulingRuleLogic.ParseBreaks("12:00-13:00, 15:00–15:15",out string problem);
			Assert.AreEqual("",problem);
			Assert.AreEqual("12:00-13:00, 15:00-15:15",SchedulingRuleLogic.FormatBreaks(listBreaks));
			Assert.IsNull(SchedulingRuleLogic.ParseBreaks(string.Join(",",Enumerable.Repeat("12:00-12:05",11)),out problem));
			Assert.AreEqual("at most 10 breaks a day.",problem);
		}

		[TestMethod]
		public void Texts_WhoMayBook_OpenDays_Clinic_VisitType() {
			Assert.AreEqual("Existing patients, new patients, links, staff",SchedulingRuleLogic.GetAudiencesText(
				new[] { SchedulingAudiences.Staff,SchedulingAudiences.Link,SchedulingAudiences.NewPatient,SchedulingAudiences.ExistingPatient }));
			Assert.AreEqual("New patients",SchedulingRuleLogic.GetAudiencesText(new[] { SchedulingAudiences.NewPatient }));
			Assert.AreEqual("Links, staff",SchedulingRuleLogic.GetAudiencesText(new[] { SchedulingAudiences.Staff,SchedulingAudiences.Link }));
			Assert.AreEqual("Nobody",SchedulingRuleLogic.GetAudiencesText(null));
			List<SchedulingDayRule> Days(params string[] arrayDays) => arrayDays.Select(x => new SchedulingDayRule { Day=x,Open="08:00",Close="17:00" }).ToList();
			Assert.AreEqual("Mon-Fri",SchedulingRuleLogic.GetOpenDaysText(Days("Monday","Tuesday","Wednesday","Thursday","Friday")));
			Assert.AreEqual("Mon, Tue, Thu, Sat",SchedulingRuleLogic.GetOpenDaysText(Days("Saturday","Thursday","Tuesday","Monday")));
			Assert.AreEqual("Mon-Thu, Sat",SchedulingRuleLogic.GetOpenDaysText(Days("Monday","Tuesday","Wednesday","Thursday","Saturday")));
			Assert.AreEqual("Mon-Sun",SchedulingRuleLogic.GetOpenDaysText(Days(SchedulingWeekdays.All.ToArray())));
			Assert.AreEqual("Closed",SchedulingRuleLogic.GetOpenDaysText(Days()));
			Assert.AreEqual("All",SchedulingRuleLogic.GetClinicText(null,Choices()));
			Assert.AreEqual("South",SchedulingRuleLogic.GetClinicText(2,Choices()));
			Assert.AreEqual("Old office (hidden)",SchedulingRuleLogic.GetClinicText(9,Choices()));
			Assert.AreEqual("Clinic 77",SchedulingRuleLogic.GetClinicText(77,Choices()));
			SchedulingRuleDraft schedulingRuleDraft=SchedulingRuleLogic.FromRule(RuleFull());
			Assert.AreEqual("Cleaning and check-up (Cleaning)",SchedulingRuleLogic.GetVisitTypeText(schedulingRuleDraft.VisitTypes[0],Choices()));
			Assert.AreEqual("New Patient Exam",SchedulingRuleLogic.GetVisitTypeText(schedulingRuleDraft.VisitTypes[1],Choices()));
			Assert.AreEqual("(choose the appointment type)",SchedulingRuleLogic.GetVisitTypeText(new SchedulingVisitTypeDraft(),Choices()));
		}

		[TestMethod]
		public void Permission_PatientServicesSetup_CheckedFirst() {
			Assert.AreEqual("",SchedulingRuleLogic.GetMissingPermission(x => x==EnumPermType.PatientServicesSetup));
			Assert.AreEqual("Saving online scheduling rule sets needs the permission Patient Services Setup.",
				SchedulingRuleLogic.GetMissingPermission(x => x==EnumPermType.Setup),"Setup lets the window open, not save.");
		}

		[TestMethod]
		public void FieldLabels_ByTheWindowsTabs() {
			Assert.AreEqual("General, name",SchedulingRuleLogic.GetFieldLabel("Name"));
			Assert.AreEqual("General, operatories that may be booked",SchedulingRuleLogic.GetFieldLabel("OperatoryNums[2]"));
			Assert.AreEqual("Visit types, row 3",SchedulingRuleLogic.GetFieldLabel("VisitTypes[2].ProvNums[0]"));
			Assert.AreEqual("Hours",SchedulingRuleLogic.GetFieldLabel("Days[1].Breaks[0].End"));
			Assert.AreEqual("Booking, least notice",SchedulingRuleLogic.GetFieldLabel("LeadTime"));
			Assert.AreEqual("Booking, packing",SchedulingRuleLogic.GetFieldLabel("Packing.MinUsableGap"));
			Assert.AreEqual("Statuses",SchedulingRuleLogic.GetFieldLabel("Confirmation.Staff"));
			Assert.AreEqual("Cancellation, late window",SchedulingRuleLogic.GetFieldLabel("Cancellation.Window"));
			Assert.AreEqual("Requests and waitlist, reasons",SchedulingRuleLogic.GetFieldLabel("Requests.ReasonTypes[0].AppointmentTypeNum"));
			Assert.AreEqual("Requests and waitlist, waitlist",SchedulingRuleLogic.GetFieldLabel("Waitlist.MinDaysOut"));
			Assert.AreEqual("Staff tasks",SchedulingRuleLogic.GetFieldLabel("StaffTasks.TaskLists.Booked"));
			Assert.AreEqual("Something",SchedulingRuleLogic.GetFieldLabel("Something"));
		}

		///<summary>U8: Setup > Appointments > Online Scheduling is shown whenever this computer has an OpenPMS API address, whatever the API answers.
		///</summary>
		[TestMethod]
		public void MenuEntry_OnlyWithAnApiAddress() {
			Assert.IsTrue(SchedulingRuleLogic.IsMenuShown(hasAddress:true));
			Assert.IsFalse(SchedulingRuleLogic.IsMenuShown(hasAddress:false));
		}

		///<summary>The window edits every field of the specification's update but Links (design 2.3); Releases since SREL-2.</summary>
		[TestMethod]
		public void FieldsEdited_EveryUpdateFieldButLinks() {
			List<string> listUpdate=typeof(SchedulingRuleUpdate).GetProperties().Select(x => x.Name).ToList();
			CollectionAssert.AreEquivalent(listUpdate.Except(new[] { "Links" }).ToList(),SchedulingRuleLogic.FieldsEdited.ToList());
		}
		#endregion Checks, times, texts
	}
}

// API-SET-2 (docs/specs/api-practice-settings.md, section 5): Setup > Forms and Notes > eForms' due rules against the fake API (FakeFormsRulesApi) and without a server:
// the list read in order and page by page, a part not served or turned off, each trigger's JSON both ways (the draft to the body sent and the rule read
// back to the edit window's rows), an update sending only the fields changed with If-Match and the cleared ones as null, 412, 409 and 422 (each field
// by the window's label), delete and reorder with If-Match (a rule changed meanwhile stops them before anything is sent), the checks before sending,
// the summary texts, and the permission. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Forms;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FormsRulesTests {
		private const long UserNum=7;

		///<summary>A server with the due rules and a session on it.</summary>
		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public FormsRulesClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();

			public Rig() {
				Server=ApiTestKit.StartServer();
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new FormsRulesClient(() => Session,"api.example.com");
			}

			public FakeFormsRulesApi Fake {
				get {
					return Server.FormsRules;
				}
			}

			///<summary>The body of the last request of the method, as sent.</summary>
			public string BodyLast(string method) {
				return Fake.ListBodies.Last(x => x.Item1.StartsWith(method+" ",StringComparison.Ordinal)).Item2;
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		///<summary>The practice's records (fictional names); codes D0000 to D9999 are procedure codes here.</summary>
		internal static FormsRuleChoices Choices(bool hasClinics=true) {
			return new FormsRuleChoices {
				Forms=new List<FormsRuleForm> {
					new FormsRuleForm(1,"Patient Registration",new[] { "PreferredName","HowHeard" }),
					new FormsRuleForm(2,"Medical History"),
					new FormsRuleForm(3,"Consent for Treatment",new[] { "ConsentTeeth" }),
					new FormsRuleForm(4,"Financial Policy"),
					new FormsRuleForm(5,"Discount Plan Agreement",new[] { "PlanChoice","PaymentChoice","" }),
				},
				Clinics=hasClinics ? new List<ApiSettingChoice> { new ApiSettingChoice(1,"North"),new ApiSettingChoice(2,"South"),
					new ApiSettingChoice(9,"Old office",isHidden:true) } : new List<ApiSettingChoice>(),
				AppointmentTypes=new List<ApiSettingChoice> { new ApiSettingChoice(8,"New Patient Exam"),new ApiSettingChoice(9,"Cleaning"),
					new ApiSettingChoice(10,"Crown Prep"),new ApiSettingChoice(11,"Emergency"),new ApiSettingChoice(12,"Old type",isHidden:true) },
				DiscountPlans=new List<ApiSettingChoice> { new ApiSettingChoice(3,"Family Savings Plan"),new ApiSettingChoice(4,"Staff Plan"),
					new ApiSettingChoice(6,"Senior Plan") },
				TaskLists=new List<ApiSettingChoice> { new ApiSettingChoice(21,"Front desk"),new ApiSettingChoice(22,"Billing") },
				Priorities=new List<ApiSettingChoice> { new ApiSettingChoice(31,"High"),new ApiSettingChoice(32,"Normal") },
				FuncIsProcCode=code => code.Length==5 && code[0]=='D' && code.Skip(1).All(char.IsDigit),
			};
		}

		private static string ToJson(object value) {
			return JsonSerializer.Serialize(value,value.GetType(),ApiJson.Options);
		}

		#region The client against the fake API
		[TestMethod]
		public void Read_InOrder_PageByPage() {
			using Rig rig=new Rig();
			FormsRule formsRuleA=rig.Fake.Add(1,FormsTriggers.Patient,FormsFrequencies.Once,x => x.ItemOrder=2);
			FormsRule formsRuleB=rig.Fake.Add(2,FormsTriggers.Patient,FormsFrequencies.Once,x => x.ItemOrder=0);
			FormsRule formsRuleC=rig.Fake.Add(3,FormsTriggers.Patient,FormsFrequencies.Once,x => x.ItemOrder=1);
			FormsRulesRead formsRulesRead=rig.Client.Read();
			Assert.IsTrue(formsRulesRead.IsServed);
			CollectionAssert.AreEqual(new[] { formsRuleB.RuleNum,formsRuleC.RuleNum,formsRuleA.RuleNum },formsRulesRead.Rules.Select(x => x.RuleNum).ToList());
			for(int i=0;i<105;i++) {
				rig.Fake.Add(4,FormsTriggers.Patient,FormsFrequencies.Once,x => x.ItemOrder=10+i);
			}
			rig.Server.ClearRequests();
			Assert.AreEqual(108,rig.Client.Read().Rules.Count);
			List<RecordedRequest> listRequests=rig.Server.GetRequests().Where(x => x.PathAndQuery.StartsWith("/api/v1/forms/rules",StringComparison.Ordinal)).ToList();
			CollectionAssert.AreEqual(new[] { "/api/v1/forms/rules?Offset=0&Limit=100","/api/v1/forms/rules?Offset=100&Limit=100" },
				listRequests.Select(x => x.PathAndQuery).ToList());
		}

		[TestMethod]
		public void Read_NotServed_TurnedOff_SaidInStaffWords() {
			using Rig rig=new Rig();
			rig.Fake.IsServed=false;
			Assert.AreEqual("The OpenPMS API at api.example.com does not offer the forms' due rules this version of Open PMS edits. The other tabs work as "
				+"before.",rig.Client.Read().NotServedMessage);
			Assert.IsFalse(rig.Server.GetRequests().Any(x => x.PathAndQuery.StartsWith("/api/v1/forms/",StringComparison.Ordinal)),
				"Nothing asked of a server that does not list the operations.");
			rig.Fake.IsServed=true;
			rig.Fake.IsPartEnabled=false;
			Assert.AreEqual("The OpenPMS API at api.example.com has the forms part turned off, so no form is due by a rule.",rig.Client.Read().NotServedMessage);
		}

		[TestMethod]
		public void Create_EachTrigger_TheJsonSent_AndReadBack() {
			using Rig rig=new Rig();
			FormsRuleChoices formsRuleChoices=Choices();
			//Every patient: no trigger rows sent.
			FormsRuleDraft formsRuleDraftPatient=FormsRuleLogic.NewDraft(1);
			formsRuleDraftPatient.MinAgeText="18";
			FormsRule formsRulePatient=rig.Client.Save(formsRuleDraftPatient,formsRuleChoices,null,"",0,"key-1");
			Assert.AreEqual("{\"EFormDefNum\":1,\"Frequency\":\"Once\",\"ItemOrder\":0,\"MinAge\":18,\"RequiredBeforeVisit\":true,\"StaffPresentOnly\":false,"
				+"\"Trigger\":\"Patient\"}",rig.BodyLast("POST"));
			Assert.AreEqual("key-1",rig.Server.GetRequests().Last(x => x.Method=="POST").GetHeader("Idempotency-Key"));
			//Appointments: the types, sorted; every visit leaves them out (null); the clinic.
			FormsRuleDraft formsRuleDraftAppointment=FormsRuleLogic.NewDraft(4);
			formsRuleDraftAppointment.Trigger=FormsTriggers.Appointment;
			formsRuleDraftAppointment.Frequency=FormsFrequencies.EachVisit;
			formsRuleDraftAppointment.IsEveryVisit=false;
			formsRuleDraftAppointment.AppointmentTypeNums=new List<long> { 9,8,9 };
			formsRuleDraftAppointment.ClinicNum=2;
			formsRuleDraftAppointment.CodeRangesText="D1110";//another trigger's row: not sent
			FormsRule formsRuleAppointment=rig.Client.Save(formsRuleDraftAppointment,formsRuleChoices,null,"",1,"key-2");
			Assert.AreEqual("{\"AppointmentTypeNums\":[8,9],\"ClinicNum\":2,\"EFormDefNum\":4,\"Frequency\":\"EachVisit\",\"ItemOrder\":1,"
				+"\"RequiredBeforeVisit\":true,\"StaffPresentOnly\":false,\"Trigger\":\"Appointment\"}",rig.BodyLast("POST"));
			//Planned treatment: the code ranges, one a line.
			FormsRuleDraft formsRuleDraftTreatment=FormsRuleLogic.NewDraft(3);
			formsRuleDraftTreatment.Trigger=FormsTriggers.Treatment;
			formsRuleDraftTreatment.CodeRangesText="D2330-D2335\r\n\r\n  D2390 to D2394 \r\nD2740";
			formsRuleDraftTreatment.StaffPresentOnly=true;
			FormsRule formsRuleTreatment=rig.Client.Save(formsRuleDraftTreatment,formsRuleChoices,null,"",2,"key-3");
			Assert.AreEqual("{\"CodeRanges\":[{\"From\":\"D2330\",\"To\":\"D2335\"},{\"From\":\"D2390\",\"To\":\"D2394\"},{\"From\":\"D2740\",\"To\":\"D2740\"}],"
				+"\"EFormDefNum\":3,\"Frequency\":\"Once\",\"ItemOrder\":2,\"RequiredBeforeVisit\":true,\"StaffPresentOnly\":true,\"Trigger\":\"Treatment\"}",
				rig.BodyLast("POST"));
			//Discount plan: the plans, the plans never asked, the date and the undated cut-off; a task when signed.
			FormsRuleDraft formsRuleDraftPlan=FormsRuleLogic.NewDraft(5);
			formsRuleDraftPlan.Trigger=FormsTriggers.DiscountPlan;
			formsRuleDraftPlan.Frequency=FormsFrequencies.Interval;
			formsRuleDraftPlan.IntervalDaysText="365";
			formsRuleDraftPlan.IsAnyPlan=false;
			formsRuleDraftPlan.DiscountPlanNums=new List<long> { 3 };
			formsRuleDraftPlan.ExcludeDiscountPlanNums=new List<long> { 4 };
			formsRuleDraftPlan.JoinedSince=new DateOnly(2026,1,1);
			formsRuleDraftPlan.UndatedSubsAfterText="41";
			formsRuleDraftPlan.RequiredBeforeVisit=false;
			formsRuleDraftPlan.HasTask=true;
			formsRuleDraftPlan.TaskListNum=21;
			formsRuleDraftPlan.PriorityDefNum=31;
			formsRuleDraftPlan.TaskText=" Enroll the patient in the chosen plan. ";
			formsRuleDraftPlan.IncludeFields=new List<string> { "PlanChoice","PaymentChoice","PlanChoice" };
			FormsRule formsRulePlan=rig.Client.Save(formsRuleDraftPlan,formsRuleChoices,null,"",3,"key-4");
			Assert.AreEqual("{\"DiscountPlanNums\":[3],\"EFormDefNum\":5,\"ExcludeDiscountPlanNums\":[4],\"Frequency\":\"Interval\",\"IntervalDays\":365,"
				+"\"ItemOrder\":3,\"JoinedSince\":\"2026-01-01\",\"OnSigned\":{\"IncludeFields\":[\"PlanChoice\",\"PaymentChoice\"],\"PriorityDefNum\":31,"
				+"\"TaskListNum\":21,\"Text\":\"Enroll the patient in the chosen plan.\"},\"RequiredBeforeVisit\":false,\"StaffPresentOnly\":false,"
				+"\"Trigger\":\"DiscountPlan\",\"UndatedSubsAfter\":41}",rig.BodyLast("POST"));
			//Read back: each rule's rows are what was typed (the other triggers' rows empty).
			List<FormsRule> listRules=rig.Client.Read().Rules;
			Assert.AreEqual(4,listRules.Count);
			FormsRuleDraft formsRuleDraftBack=FormsRuleLogic.FromRule(listRules.First(x => x.RuleNum==formsRulePatient.RuleNum));
			Assert.AreEqual("18",formsRuleDraftBack.MinAgeText);
			Assert.AreEqual("",formsRuleDraftBack.MaxAgeText);
			Assert.AreEqual(0,formsRuleDraftBack.ClinicNum);
			formsRuleDraftBack=FormsRuleLogic.FromRule(listRules.First(x => x.RuleNum==formsRuleAppointment.RuleNum));
			Assert.IsFalse(formsRuleDraftBack.IsEveryVisit);
			CollectionAssert.AreEqual(new long[] { 8,9 },formsRuleDraftBack.AppointmentTypeNums);
			Assert.AreEqual(2,formsRuleDraftBack.ClinicNum);
			Assert.AreEqual("",formsRuleDraftBack.CodeRangesText);
			formsRuleDraftBack=FormsRuleLogic.FromRule(listRules.First(x => x.RuleNum==formsRuleTreatment.RuleNum));
			Assert.AreEqual("D2330-D2335\r\nD2390-D2394\r\nD2740",formsRuleDraftBack.CodeRangesText);
			Assert.IsTrue(formsRuleDraftBack.StaffPresentOnly);
			formsRuleDraftBack=FormsRuleLogic.FromRule(listRules.First(x => x.RuleNum==formsRulePlan.RuleNum));
			Assert.IsFalse(formsRuleDraftBack.IsAnyPlan);
			CollectionAssert.AreEqual(new long[] { 3 },formsRuleDraftBack.DiscountPlanNums);
			CollectionAssert.AreEqual(new long[] { 4 },formsRuleDraftBack.ExcludeDiscountPlanNums);
			Assert.AreEqual(new DateOnly(2026,1,1),formsRuleDraftBack.JoinedSince);
			Assert.AreEqual("41",formsRuleDraftBack.UndatedSubsAfterText);
			Assert.AreEqual("365",formsRuleDraftBack.IntervalDaysText);
			Assert.IsFalse(formsRuleDraftBack.RequiredBeforeVisit);
			Assert.IsTrue(formsRuleDraftBack.HasTask);
			Assert.AreEqual(21,formsRuleDraftBack.TaskListNum);
			Assert.AreEqual(31,formsRuleDraftBack.PriorityDefNum);
			Assert.AreEqual("Enroll the patient in the chosen plan.",formsRuleDraftBack.TaskText);
			CollectionAssert.AreEqual(new[] { "PlanChoice","PaymentChoice" },formsRuleDraftBack.IncludeFields);
			//A rule read and saved unchanged sends nothing.
			foreach(FormsRule formsRule in listRules) {
				Assert.IsNull(FormsRuleLogic.ToUpdate(FormsRuleLogic.FromRule(formsRule),formsRuleChoices,formsRule,out List<string> listNullFields),
					formsRule.Trigger+" read back sends nothing.");
				Assert.AreEqual(0,listNullFields.Count);
			}
		}

		[TestMethod]
		public void Update_OnlyTheFieldsChanged_WithIfMatch_ClearedAsNull() {
			using Rig rig=new Rig();
			FormsRuleChoices formsRuleChoices=Choices();
			FormsRule formsRuleSeed=rig.Fake.Add(4,FormsTriggers.Appointment,FormsFrequencies.Once,x => {
				x.AppointmentTypeNums=new List<long> { 8 };
				x.MaxAge=17;
				x.ClinicNum=1;
				x.OnSigned=new FormsOnSigned { TaskListNum=21,Text="Check the policy." };
			});
			ApiResponse<FormsRule> apiResponse=rig.Client.Get(formsRuleSeed.RuleNum);
			FormsRuleDraft formsRuleDraft=FormsRuleLogic.FromRule(apiResponse.Value!);
			formsRuleDraft.MinAgeText="12";
			formsRuleDraft.MaxAgeText="";
			formsRuleDraft.IsEveryVisit=true;
			formsRuleDraft.ClinicNum=0;
			formsRuleDraft.HasTask=false;
			FormsRule formsRuleSaved=rig.Client.Save(formsRuleDraft,formsRuleChoices,apiResponse.Value,apiResponse.ETag,99,"key-u");
			Assert.AreEqual("{\"MinAge\":12,\"MaxAge\":null,\"ClinicNum\":null,\"AppointmentTypeNums\":null,\"OnSigned\":null}",rig.BodyLast("PUT"));
			RecordedRequest recordedRequest=rig.Server.GetRequests().Last(x => x.Method=="PUT");
			Assert.AreEqual("/api/v1/forms/rules/"+formsRuleSeed.RuleNum.ToString(CultureInfo.InvariantCulture),recordedRequest.PathAndQuery);
			Assert.AreEqual(apiResponse.ETag,recordedRequest.GetHeader("If-Match"));
			Assert.AreEqual(12,formsRuleSaved.MinAge);
			Assert.IsNull(formsRuleSaved.MaxAge);
			Assert.IsNull(formsRuleSaved.AppointmentTypeNums,"Every visit.");
			Assert.IsNull(formsRuleSaved.OnSigned);
			Assert.AreEqual(4,formsRuleSaved.EFormDefNum,"The form never changes.");
			//Nothing changed: nothing sent.
			int countPuts=rig.Server.GetRequests().Count(x => x.Method=="PUT");
			ApiResponse<FormsRule> apiResponseAgain=rig.Client.Get(formsRuleSeed.RuleNum);
			Assert.AreSame(apiResponseAgain.Value,rig.Client.Save(FormsRuleLogic.FromRule(apiResponseAgain.Value!),formsRuleChoices,apiResponseAgain.Value,
				apiResponseAgain.ETag,99,"key-v"));
			Assert.AreEqual(countPuts,rig.Server.GetRequests().Count(x => x.Method=="PUT"));
			//A saved rule's form or trigger cannot change: refused before anything is sent.
			FormsRuleDraft formsRuleDraftTrigger=FormsRuleLogic.FromRule(apiResponseAgain.Value!);
			formsRuleDraftTrigger.Trigger=FormsTriggers.Patient;
			Assert.ThrowsExactly<ArgumentException>(() => FormsRuleLogic.ToUpdate(formsRuleDraftTrigger,formsRuleChoices,apiResponseAgain.Value!,out _));
		}

		[TestMethod]
		public void Update_412_WhenChangedElsewhere_NothingSaved() {
			using Rig rig=new Rig();
			FormsRule formsRuleSeed=rig.Fake.Add(1,FormsTriggers.Patient,FormsFrequencies.Once);
			ApiResponse<FormsRule> apiResponse=rig.Client.Get(formsRuleSeed.RuleNum);
			rig.Fake.ChangeElsewhere(formsRuleSeed.RuleNum);
			FormsRuleDraft formsRuleDraft=FormsRuleLogic.FromRule(apiResponse.Value!);
			formsRuleDraft.MinAgeText="18";
			ApiPreconditionFailedException apiPreconditionFailedException=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => rig.Client.Save(formsRuleDraft,Choices(),apiResponse.Value,apiResponse.ETag,0,"key"));
			Assert.AreEqual(FormsRulesClient.MessageChanged,apiPreconditionFailedException.Message);
			Assert.IsNull(rig.Fake.Get(formsRuleSeed.RuleNum).MinAge);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Client.Update(formsRuleSeed.RuleNum,"",new FormsRuleUpdate { MinAge=3 }),
				"Never sent without the ETag of a read.");
		}

		[TestMethod]
		public void Save_422_ByTheWindowsLabels_409_TheApisMessage_403() {
			using Rig rig=new Rig();
			FormsRuleChoices formsRuleChoices=Choices();
			//422 on a create: a form the API does not have.
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.Save(FormsRuleLogic.NewDraft(99),formsRuleChoices,null,"",0,"k1"));
			Assert.AreEqual(422,apiException.Status);
			Assert.AreEqual("The rule was not saved.\r\nForm: No such form, or it is hidden.",FormsRuleLogic.GetSaveProblem(apiException));
			//422 on an update: a range the API refuses.
			FormsRule formsRuleSeed=rig.Fake.Add(3,FormsTriggers.Treatment,FormsFrequencies.Once,
				x => x.CodeRanges=new List<FormsCodeRange> { new FormsCodeRange { From="D2330",To="D2335" } });
			ApiResponse<FormsRule> apiResponse=rig.Client.Get(formsRuleSeed.RuleNum);
			apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.Update(formsRuleSeed.RuleNum,apiResponse.ETag,new FormsRuleUpdate {
				CodeRanges=new List<FormsCodeRange> { new FormsCodeRange { From="D2330",To="D2335" },new FormsCodeRange { From="D23",To="D2399" } } }));
			Assert.AreEqual("The rule was not saved.\r\nProcedure codes: Not the same length as From.",FormsRuleLogic.GetSaveProblem(apiException));
			Assert.AreEqual(1,rig.Fake.Get(formsRuleSeed.RuleNum).CodeRanges!.Count,"Nothing saved.");
			//409: the API's message as it is.
			rig.Fake.ConflictNext="A rule like this one exists already.";
			apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.Save(FormsRuleLogic.NewDraft(1),formsRuleChoices,null,"",0,"k2"));
			Assert.AreEqual(409,apiException.Status);
			Assert.AreEqual("A rule like this one exists already.",FormsRuleLogic.GetSaveProblem(apiException));
			//403: the API checks the permission too.
			rig.Fake.UsersWithoutPermission.Add(UserNum);
			apiException=Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.Save(FormsRuleLogic.NewDraft(1),formsRuleChoices,null,"",0,"k3"));
			Assert.AreEqual("Not authorized for Patient Services Setup.",apiException.Message);
			Assert.AreEqual(1,rig.Fake.ListRules.Count);
		}

		[TestMethod]
		public void Delete_ReadsTheRuleAgain_WithIfMatch_412WhenChanged() {
			using Rig rig=new Rig();
			FormsRule formsRuleA=rig.Fake.Add(1,FormsTriggers.Patient,FormsFrequencies.Once);
			FormsRule formsRuleB=rig.Fake.Add(2,FormsTriggers.Patient,FormsFrequencies.Once);
			List<FormsRule> listRules=rig.Client.Read().Rules;
			rig.Client.DeleteListed(listRules[0]);
			Assert.IsFalse(rig.Fake.ListRules.Any(x => x.RuleNum==formsRuleA.RuleNum));
			RecordedRequest recordedRequest=rig.Server.GetRequests().Last(x => x.Method=="DELETE");
			Assert.AreEqual("\"fr"+formsRuleA.RuleNum.ToString(CultureInfo.InvariantCulture)+"-1\"",recordedRequest.GetHeader("If-Match"));
			rig.Fake.ChangeElsewhere(formsRuleB.RuleNum);
			ApiPreconditionFailedException apiPreconditionFailedException=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => rig.Client.DeleteListed(listRules[1]));
			Assert.AreEqual(FormsRulesClient.MessageChanged,apiPreconditionFailedException.Message);
			Assert.IsTrue(rig.Fake.ListRules.Any(x => x.RuleNum==formsRuleB.RuleNum),"Not deleted: it changed since the list was read.");
			Assert.AreEqual(1,rig.Server.GetRequests().Count(x => x.Method=="DELETE"));
		}

		[TestMethod]
		public void Move_TradesTheTwoOrders_EachWithIfMatch_ChangedRuleStopsIt() {
			using Rig rig=new Rig();
			FormsRule formsRuleA=rig.Fake.Add(1,FormsTriggers.Patient,FormsFrequencies.Once);
			FormsRule formsRuleB=rig.Fake.Add(2,FormsTriggers.Patient,FormsFrequencies.Once);
			FormsRule formsRuleC=rig.Fake.Add(3,FormsTriggers.Patient,FormsFrequencies.Once);
			List<FormsRule> listRules=rig.Client.Read().Rules;
			Assert.AreEqual(2,rig.Client.Move(listRules,2,isUp:true));
			List<string> listPuts=rig.Fake.ListBodies.Where(x => x.Item1.StartsWith("PUT ",StringComparison.Ordinal)).Select(x => x.Item2).ToList();
			CollectionAssert.AreEqual(new[] { "{\"ItemOrder\":1}","{\"ItemOrder\":2}" },listPuts);
			Assert.IsTrue(rig.Fake.ListCalls.Where(x => x.StartsWith("PUT ",StringComparison.Ordinal)).All(x => x.EndsWith("-1\"",StringComparison.Ordinal)),
				"Each sent with the ETag just read.");
			CollectionAssert.AreEqual(new[] { formsRuleA.RuleNum,formsRuleC.RuleNum,formsRuleB.RuleNum },rig.Client.Read().Rules.Select(x => x.RuleNum).ToList());
			//A rule changed meanwhile: nothing is sent.
			listRules=rig.Client.Read().Rules;
			rig.Fake.ChangeElsewhere(formsRuleA.RuleNum);
			int countPuts=rig.Server.GetRequests().Count(x => x.Method=="PUT");
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Client.Move(listRules,1,isUp:true));
			Assert.AreEqual(countPuts,rig.Server.GetRequests().Count(x => x.Method=="PUT"));
			Assert.AreEqual(0,rig.Client.Move(rig.Client.Read().Rules,0,isUp:true),"The first rule does not move up.");
		}
		#endregion The client against the fake API

		#region Logic without a server
		[TestMethod]
		public void OrderChanges_SharedOrMissingOrders_RenumberedByPlace() {
			List<FormsRule> listRules=new List<FormsRule> {
				new FormsRule { RuleNum=11,ItemOrder=0 },new FormsRule { RuleNum=12,ItemOrder=0 },new FormsRule { RuleNum=13,ItemOrder=5 },new FormsRule { RuleNum=14 } };
			List<KeyValuePair<long,int>> listChanges=FormsRuleLogic.GetOrderChanges(FormsRuleLogic.Sort(listRules),2,isUp:false);
			CollectionAssert.AreEqual(new[] { "12:1","14:2","13:3" },listChanges.Select(x => x.Key+":"+x.Value).ToList());
			listRules=new List<FormsRule> { new FormsRule { RuleNum=11,ItemOrder=10 },new FormsRule { RuleNum=12,ItemOrder=20 } };
			CollectionAssert.AreEqual(new[] { "12:10","11:20" },FormsRuleLogic.GetOrderChanges(listRules,1,isUp:true).Select(x => x.Key+":"+x.Value).ToList());
			Assert.AreEqual(0,FormsRuleLogic.GetOrderChanges(listRules,1,isUp:false).Count);
			Assert.AreEqual(21,FormsRuleLogic.GetItemOrderNew(listRules));
			Assert.AreEqual(0,FormsRuleLogic.GetItemOrderNew(new List<FormsRule>()));
		}

		[TestMethod]
		public void Check_EachProblem_InTheWindowsWords() {
			FormsRuleChoices formsRuleChoices=Choices();
			FormsRuleDraft Draft(Action<FormsRuleDraft> action) {
				FormsRuleDraft formsRuleDraft=FormsRuleLogic.NewDraft(1);
				action(formsRuleDraft);
				return formsRuleDraft;
			}
			Assert.AreEqual("",FormsRuleLogic.Check(Draft(x => { }),formsRuleChoices));
			Assert.AreEqual("Form: choose the form this rule makes due.",FormsRuleLogic.Check(Draft(x => x.EFormDefNum=0),formsRuleChoices));
			Assert.AreEqual("How often: type the number of days, 0 to 3650.",FormsRuleLogic.Check(Draft(x => x.Frequency=FormsFrequencies.Interval),
				formsRuleChoices));
			Assert.AreEqual("Ages: type whole years, 0 to 150, or leave a box blank for no bound.",FormsRuleLogic.Check(Draft(x => x.MinAgeText="-1"),
				formsRuleChoices));
			Assert.AreEqual("Ages: the first age is above the second.",FormsRuleLogic.Check(Draft(x => { x.MinAgeText="18";x.MaxAgeText="17"; }),
				formsRuleChoices));
			Assert.AreEqual("Due for: check at least one appointment type, or choose every visit.",FormsRuleLogic.Check(Draft(x => {
				x.Trigger=FormsTriggers.Appointment;x.IsEveryVisit=false; }),formsRuleChoices));
			Assert.AreEqual("Procedure codes: type at least one code or range.",FormsRuleLogic.Check(Draft(x => x.Trigger=FormsTriggers.Treatment),
				formsRuleChoices));
			Assert.AreEqual("Procedure codes: D2335-D2330 runs backwards; put the lower code first.",FormsRuleLogic.Check(Draft(x => {
				x.Trigger=FormsTriggers.Treatment;x.CodeRangesText="D2335-D2330"; }),formsRuleChoices));
			Assert.AreEqual("Procedure codes: in D23-D2399 both codes must have the same length.",FormsRuleLogic.Check(Draft(x => {
				x.Trigger=FormsTriggers.Treatment;x.CodeRangesText="D23-D2399"; }),formsRuleChoices));
			Assert.AreEqual("Procedure codes: X9999 is not a procedure code here.",FormsRuleLogic.Check(Draft(x => {
				x.Trigger=FormsTriggers.Treatment;x.CodeRangesText="D1110\r\nX9999"; }),formsRuleChoices));
			Assert.AreEqual("Procedure codes: write \"D1-1-D1-9\" as From-To, or From to To.",FormsRuleLogic.Check(Draft(x => {
				x.Trigger=FormsTriggers.Treatment;x.CodeRangesText="D1-1-D1-9"; }),formsRuleChoices));
			Assert.AreEqual("Due for: check at least one discount plan, or choose any plan.",FormsRuleLogic.Check(Draft(x => {
				x.Trigger=FormsTriggers.DiscountPlan;x.IsAnyPlan=false; }),formsRuleChoices));
			Assert.AreEqual("Never ask members of: Staff Plan is also a plan the form is due for.",FormsRuleLogic.Check(Draft(x => {
				x.Trigger=FormsTriggers.DiscountPlan;x.IsAnyPlan=false;x.DiscountPlanNums=new List<long> { 3,4 };x.ExcludeDiscountPlanNums=new List<long> { 4 }; }),
				formsRuleChoices));
			Assert.AreEqual("Undated after: only with a date in Joined on or after.",FormsRuleLogic.Check(Draft(x => {
				x.Trigger=FormsTriggers.DiscountPlan;x.UndatedSubsAfterText="40"; }),formsRuleChoices));
			Assert.AreEqual("Undated after: type a membership number, or leave it blank.",FormsRuleLogic.Check(Draft(x => {
				x.Trigger=FormsTriggers.DiscountPlan;x.JoinedSince=new DateOnly(2026,1,1);x.UndatedSubsAfterText="forty"; }),formsRuleChoices));
			Assert.AreEqual("When signed: choose the task list the task goes to.",FormsRuleLogic.Check(Draft(x => x.HasTask=true),formsRuleChoices));
			Assert.AreEqual("When signed: the task names at most 20 answers.",FormsRuleLogic.Check(Draft(x => {
				x.HasTask=true;x.TaskListNum=21;x.IncludeFields=Enumerable.Range(1,21).Select(y => "F"+y).ToList(); }),formsRuleChoices));
			Assert.ThrowsExactly<ArgumentException>(() => FormsRuleLogic.ToCreate(Draft(x => x.EFormDefNum=0),formsRuleChoices,0),"Never sent unchecked.");
		}

		[TestMethod]
		public void CodeRanges_OneALine_HyphenatedCodesWrittenWithTo() {
			List<FormsCodeRange> listCodeRanges=FormsRuleLogic.ParseCodeRanges("AB-1 to AB-9\r\nD0120\r\n D2330 - D2335 ",null,out string problem);
			Assert.AreEqual("",problem);
			Assert.AreEqual("[{\"From\":\"AB-1\",\"To\":\"AB-9\"},{\"From\":\"D0120\",\"To\":\"D0120\"},{\"From\":\"D2330\",\"To\":\"D2335\"}]",ToJson(listCodeRanges));
			Assert.AreEqual("AB-1 to AB-9\r\nD0120\r\nD2330-D2335",FormsRuleLogic.FormatCodeRanges(listCodeRanges));
			FormsRuleLogic.ParseCodeRanges(string.Join("\n",Enumerable.Range(1000,101).Select(x => "D"+x)),null,out problem);
			Assert.AreEqual("Procedure codes: at most 100 ranges.",problem);
		}

		[TestMethod]
		public void Texts_WhenDue_Ages_Clinic_TheFormsDueWhen() {
			CultureInfo cultureInfo=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-US");
			try {
				FormsRuleChoices formsRuleChoices=Choices();
				Assert.AreEqual("Every patient, once",FormsRuleLogic.GetWhenText(new FormsRule { Trigger="Patient",Frequency="Once" },formsRuleChoices));
				Assert.AreEqual("Every patient, every 365 days",FormsRuleLogic.GetWhenText(new FormsRule { Trigger="Patient",Frequency="Interval",
					IntervalDays=365 },formsRuleChoices));
				Assert.AreEqual("Every patient, once",FormsRuleLogic.GetWhenText(new FormsRule { Trigger="Patient",Frequency="Interval",IntervalDays=0 },
					formsRuleChoices),"0 days: never again once signed.");
				Assert.AreEqual("Before every visit, each visit",FormsRuleLogic.GetWhenText(new FormsRule { Trigger="Appointment",Frequency="EachVisit" },
					formsRuleChoices));
				Assert.AreEqual("Before visits of New Patient Exam, Cleaning, Crown Prep and 2 more, once",FormsRuleLogic.GetWhenText(new FormsRule {
					Trigger="Appointment",Frequency="Once",AppointmentTypeNums=new List<long> { 8,9,10,11,77 } },formsRuleChoices),
					"A type this computer does not have is named by its number.");
				Assert.AreEqual("Planned treatment D2330-D2335, D2740, once",FormsRuleLogic.GetWhenText(new FormsRule { Trigger="Treatment",Frequency="Once",
					CodeRanges=new List<FormsCodeRange> { new FormsCodeRange { From="D2330",To="D2335" },new FormsCodeRange { From="D2740",To="D2740" } } },
					formsRuleChoices));
				Assert.AreEqual("Joining any discount plan on or after 1/1/2026, once",FormsRuleLogic.GetWhenText(new FormsRule { Trigger="DiscountPlan",
					Frequency="Once",JoinedSince=new DateOnly(2026,1,1) },formsRuleChoices));
				Assert.AreEqual("Joining Family Savings Plan, Discount plan 77, every day",FormsRuleLogic.GetWhenText(new FormsRule { Trigger="DiscountPlan",
					Frequency="Interval",IntervalDays=1,DiscountPlanNums=new List<long> { 3,77 } },formsRuleChoices));
				Assert.AreEqual("Any",FormsRuleLogic.GetAgesText(null,null));
				Assert.AreEqual("18 and older",FormsRuleLogic.GetAgesText(18,null));
				Assert.AreEqual("up to 17",FormsRuleLogic.GetAgesText(null,17));
				Assert.AreEqual("6 to 17",FormsRuleLogic.GetAgesText(6,17));
				Assert.AreEqual("17",FormsRuleLogic.GetAgesText(17,17));
				Assert.AreEqual("All",FormsRuleLogic.GetClinicText(null,formsRuleChoices));
				Assert.AreEqual("Old office (hidden)",FormsRuleLogic.GetClinicText(9,formsRuleChoices));
				List<FormsRule> listRules=new List<FormsRule> {
					new FormsRule { RuleNum=1,EFormDefNum=2,Trigger="Appointment",Frequency="EachVisit",ItemOrder=1 },
					new FormsRule { RuleNum=2,EFormDefNum=2,Trigger="Patient",Frequency="Interval",IntervalDays=365,MinAge=18,ItemOrder=0 },
					new FormsRule { RuleNum=3,EFormDefNum=3,Trigger="Patient",Frequency="Once",ItemOrder=2 },
				};
				Assert.AreEqual("Every patient, every 365 days, ages 18 and older; Before every visit, each visit",
					FormsRuleLogic.GetDueWhenOfForm(listRules,2,formsRuleChoices));
				Assert.AreEqual("",FormsRuleLogic.GetDueWhenOfForm(listRules,4,formsRuleChoices),"No rule: blank.");
				Assert.AreEqual("Medical History",formsRuleChoices.GetFormName(2));
				Assert.AreEqual("Medical History (2026)",formsRuleChoices.GetFormName(2,"Medical History (2026)"),"The API's title first.");
				Assert.AreEqual("eForm 44",formsRuleChoices.GetFormName(44));
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfo;
			}
		}

		[TestMethod]
		public void Permission_PatientServicesSetup_CheckedFirst() {
			Assert.AreEqual("",FormsRuleLogic.GetMissingPermission(x => x==EnumPermType.PatientServicesSetup));
			Assert.AreEqual("Saving due rules needs the permission Patient Services Setup.",FormsRuleLogic.GetMissingPermission(x => x==EnumPermType.Setup),
				"Setup lets the window open, not save.");
		}

		[TestMethod]
		public void FieldLabels_ByTheWindowsRows() {
			Assert.AreEqual("Procedure codes",FormsRuleLogic.GetFieldLabel("CodeRanges[3].From"));
			Assert.AreEqual("When signed",FormsRuleLogic.GetFieldLabel("OnSigned.TaskListNum"));
			Assert.AreEqual("Never ask members of",FormsRuleLogic.GetFieldLabel("ExcludeDiscountPlanNums"));
			Assert.AreEqual("Something",FormsRuleLogic.GetFieldLabel("Something"),"A field this build does not know: as the API names it.");
		}

		[TestMethod]
		public void Forms_ReportableNames_BlankAndRepeatedLeftOut() {
			FormsRuleForm formsRuleForm=new FormsRuleForm(5,"Discount Plan Agreement",new[] { "PlanChoice"," ","PaymentChoice","PlanChoice",null! });
			CollectionAssert.AreEqual(new[] { "PlanChoice","PaymentChoice" },formsRuleForm.ReportableNames.ToList());
		}
		#endregion Logic without a server
	}
}

// PREDET-2 (docs/specs/predetermination-decision.md, sections 2, 3 and 5): the Predet column's API part against the fake API
// (FakePredeterminationsApi, FakeWorkflowApi): each procedure's state read and turned into its cell, a decision yes and no (the body, the
// idempotency key and a replay), 403, 409, 422, the API not answering (the column says so; the [PreAuth] marker, the Chart reminder and the
// appointment tag stay Open Dental's), the operations not served, no API address (no states: everything as Open Dental shows it), and the
// follow-up job's settings read and saved with If-Match (412, 403). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PredeterminationsTests {
		private const long UserNum=7;
		private const long PatNum=4001;
		private static readonly CultureInfo _cultureUs=CultureInfo.GetCultureInfo("en-US");

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public PredetClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();
			public SystemCapabilities? Capabilities { get; set; }

			public Rig(bool isServed=true) {
				Server=ApiTestKit.StartServer();
				Server.Predeterminations=new FakePredeterminationsApi { IsServed=isServed };
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Capabilities=Session.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value;
				Client=new PredetClient(() => Session,() => Capabilities,"api.example.com");
			}

			public FakePredeterminationsApi Fake {
				get {
					return Server.Predeterminations!;
				}
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		[TestMethod]
		public void Read_ListsEachProcedureState_AndTheCellsShowThem() {
			using Rig rig=new Rig();
			rig.Fake.Set(PatNum,11,PredetLogic.STATE_WAITING);
			rig.Fake.Set(PatNum,12,PredetLogic.STATE_DECLINED);
			rig.Fake.Set(PatNum,13,PredetLogic.STATE_SENT,x => { x.DateSent=new DateOnly(2026,12,6); x.ClaimNum=501; });
			rig.Fake.Set(PatNum,14,PredetLogic.STATE_ANSWERED,x => { x.PlanPays=820m; x.PatientPays=430m; x.DateLapses=new DateOnly(2027,6,6);
				x.PayerNotes="Alternate benefit applied."; });
			rig.Fake.Set(PatNum,15,PredetLogic.STATE_LAPSED,x => x.DateLapses=new DateOnly(2026,11,1));
			rig.Fake.Set(PatNum+1,21,PredetLogic.STATE_WAITING);//another patient: not read
			PredetRead predetRead=rig.Client.Read(PatNum);
			Assert.IsTrue(predetRead.IsShown,predetRead.NotShownMessage);
			CollectionAssert.AreEqual(new long[] { 11,12,13,14,15 },predetRead.Items.Select(x => x.ProcNum).ToArray());
			StringAssert.Contains(rig.Fake.ListCalls.Last(),"PatNum=4001");
			Assert.AreEqual(PredetLogic.TEXT_YES,PredetLogic.GetCell(true,predetRead.Find(11),_cultureUs).Text);
			Assert.AreEqual(PredetLogic.TEXT_NO,PredetLogic.GetCell(true,predetRead.Find(12),_cultureUs).Text);
			Assert.AreEqual("Sent 12/06",PredetLogic.GetCell(true,predetRead.Find(13),_cultureUs).Text);
			PredetCell predetCellAnswered=PredetLogic.GetCell(true,predetRead.Find(14),_cultureUs);
			Assert.AreEqual("$820 / $430",predetCellAnswered.Text);
			StringAssert.Contains(predetCellAnswered.ToolTip,"Alternate benefit applied.");
			StringAssert.Contains(predetCellAnswered.ToolTip,"6/6/2027");
			Assert.AreEqual("Lapsed",PredetLogic.GetCell(false,predetRead.Find(15),_cultureUs).Text);
			Assert.AreEqual("?",PredetLogic.GetCell(true,predetRead.Find(16),_cultureUs).Text);
			Assert.AreEqual("",PredetLogic.GetCell(false,predetRead.Find(16),_cultureUs).Text);
		}

		[TestMethod]
		public void Decide_YesThenNo_SendsTheBodyAndKey_AndTheStatesChange() {
			using Rig rig=new Rig();
			List<long> listProcNums=new List<long> { 12,11 };
			string key=PredetClient.MakeIdempotencyKey(PatNum,listProcNums,PredetLogic.DECISION_YES,new DateTimeOffset(2026,12,6,10,0,0,TimeSpan.Zero));
			List<WorkflowPredetermination> listStates=rig.Client.Decide(PatNum,listProcNums,PredetLogic.DECISION_YES,key);
			Assert.AreEqual(2,listStates.Count);
			Assert.IsTrue(listStates.All(x => x.State==PredetLogic.STATE_WAITING && x.DecidedByUserNum==UserNum));
			JsonObject jsonObjectBody=JsonNode.Parse(rig.Fake.ListBodies.Last())!.AsObject();
			Assert.AreEqual("Yes",jsonObjectBody["Decision"]!.GetValue<string>());
			Assert.AreEqual(PatNum,jsonObjectBody["PatNum"]!.GetValue<long>());
			CollectionAssert.AreEqual(new long[] { 12,11 },jsonObjectBody["ProcNums"]!.AsArray().Select(x => x!.GetValue<long>()).ToArray());
			StringAssert.EndsWith(rig.Fake.ListCalls.Last(),key);
			//The same click again replays the first answer.
			rig.Fake.Set(PatNum,11,PredetLogic.STATE_DECLINED);
			List<WorkflowPredetermination> listReplayed=rig.Client.Decide(PatNum,listProcNums,PredetLogic.DECISION_YES,key);
			Assert.IsTrue(listReplayed.All(x => x.State==PredetLogic.STATE_WAITING));
			//No.
			string keyNo=PredetClient.MakeIdempotencyKey(PatNum,new List<long> { 12 },PredetLogic.DECISION_NO,new DateTimeOffset(2026,12,6,10,1,0,TimeSpan.Zero));
			Assert.AreNotEqual(key,keyNo);
			List<WorkflowPredetermination> listNo=rig.Client.Decide(PatNum,new List<long> { 12 },PredetLogic.DECISION_NO,keyNo);
			Assert.AreEqual(PredetLogic.STATE_DECLINED,listNo.Single().State);
			Assert.AreEqual(PredetLogic.STATE_DECLINED,rig.Client.Read(PatNum).Find(12)!.State);
		}

		[TestMethod]
		public void Decide_WithoutThePermission_Is403_AndSaysWhichPermission() {
			using Rig rig=new Rig();
			rig.Fake.UsersWithoutPermission.Add(UserNum);
			ApiException ex=Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.Decide(PatNum,new List<long> { 11 },PredetLogic.DECISION_YES,"k1"));
			StringAssert.Contains(PredetClient.GetDecideFailureMessage(ex,rig.Client.Address),"Predetermination Decision permission");
			Assert.IsNull(rig.Client.Read(PatNum).Find(11),"Nothing was recorded.");
		}

		[TestMethod]
		public void Decide_OnASentOne_Is409_AndPointsToWithdraw() {
			using Rig rig=new Rig();
			rig.Fake.Set(PatNum,13,PredetLogic.STATE_SENT);
			ApiException ex=Assert.Throws<ApiException>(() => rig.Client.Decide(PatNum,new List<long> { 13 },PredetLogic.DECISION_NO,"k2"));
			Assert.AreEqual(409,ex.Status);
			StringAssert.Contains(PredetClient.GetDecideFailureMessage(ex,rig.Client.Address),"Withdraw");
			Assert.AreEqual(PredetLogic.STATE_SENT,rig.Client.Read(PatNum).Find(13)!.State);
		}

		[TestMethod]
		public void Decide_OnOneNotTreatmentPlanned_Is422_InTheApisWords() {
			using Rig rig=new Rig();
			rig.Fake.ProcNumsNotPlanned.Add(17);
			ApiException ex=Assert.Throws<ApiException>(() => rig.Client.Decide(PatNum,new List<long> { 17 },PredetLogic.DECISION_YES,"k3"));
			Assert.AreEqual(422,ex.Status);
			StringAssert.Contains(PredetClient.GetDecideFailureMessage(ex,rig.Client.Address),"not treatment planned");
		}

		[TestMethod]
		public void Read_ApiNotAnswering_SaysSo_AndTheFlagsStayOpenDentals() {
			using Rig rig=new Rig();
			rig.Fake.Set(PatNum,12,PredetLogic.STATE_DECLINED);
			rig.Server.Stop();
			PredetRead predetRead=rig.Client.Read(PatNum);
			Assert.IsFalse(predetRead.IsShown);
			StringAssert.Contains(predetRead.NotShownMessage,"not answering");
			StringAssert.Contains(predetRead.NotShownMessage,"The rest of the module works");
			PredetCell predetCell=PredetLogic.GetUnavailableCell(predetRead.NotShownMessage);
			Assert.AreEqual(PredetLogic.TEXT_UNAVAILABLE,predetCell.Text);
			Assert.IsFalse(predetCell.IsToggleable);
			//The [PreAuth] marker and the Chart reminder: every need, as without the API.
			List<long> listNeeds=new List<long> { 11,12 };
			CollectionAssert.AreEqual(listNeeds,PredetLogic.FilterNeeds(listNeeds,x => x,predetRead,isOnItsWayKept:true));
			Assert.IsFalse(rig.ListLog.Any(x => x.Contains("Synthetic detail",StringComparison.Ordinal)));
		}

		[TestMethod]
		public void Read_NotServed_SaysSo_WithoutAsking() {
			using Rig rig=new Rig(isServed:false);
			PredetRead predetRead=rig.Client.Read(PatNum);
			Assert.IsFalse(predetRead.IsShown);
			StringAssert.Contains(predetRead.NotShownMessage,"does not offer the predeterminations");
			Assert.AreEqual(0,rig.Fake.ListCalls.Count,"Nothing is asked of an API that does not serve them.");
		}

		[TestMethod]
		public void NoApiAddress_NoStates_EverythingAsOpenDentalShowsIt() {
			//Without an address the program reads no states (PredetL.CreateClient is null): the marker, the reminder and the tag see null.
			List<long> listNeeds=new List<long> { 11,12,13 };
			CollectionAssert.AreEqual(listNeeds,PredetLogic.FilterNeeds(listNeeds,x => x,null,isOnItsWayKept:false));
			List<(long ProcNum,string ProcCode)> listProcs=PredetLogic.ParsePreAuthProcs("11:D2740,12:D2950");
			Assert.AreEqual(("PreAuth","D2740,D2950"),PredetLogic.GetApptTag(listProcs,x => null,"PreAuth"));
		}

		[TestMethod]
		public void Decisions_ChangeTheMarkerTheReminderAndTheTag() {
			using Rig rig=new Rig();
			rig.Fake.Set(PatNum,11,PredetLogic.STATE_WAITING);
			rig.Fake.Set(PatNum,12,PredetLogic.STATE_DECLINED);
			PredetRead predetRead=rig.Client.Read(PatNum);
			List<long> listNeeds=new List<long> { 11,12,13 };
			CollectionAssert.AreEqual(new long[] { 11,13 },PredetLogic.FilterNeeds(listNeeds,x => x,predetRead,isOnItsWayKept:true).ToArray(),"Marker");
			CollectionAssert.AreEqual(new long[] { 13 },PredetLogic.FilterNeeds(listNeeds,x => x,predetRead,isOnItsWayKept:false).ToArray(),"Reminder");
			Assert.AreEqual(("PreAuth","D2950"),PredetLogic.GetApptTag(PredetLogic.ParsePreAuthProcs("11:D2740,12:D6010,13:D2950"),predetRead.Find,"PreAuth"));
			Assert.AreEqual((PredetLogic.TAG_ON_ITS_WAY,"D2740"),PredetLogic.GetApptTag(PredetLogic.ParsePreAuthProcs("11:D2740,12:D6010"),predetRead.Find,"PreAuth"));
			Assert.AreEqual(("",""),PredetLogic.GetApptTag(PredetLogic.ParsePreAuthProcs("12:D6010"),predetRead.Find,"PreAuth"));
		}

		[TestMethod]
		public void FollowUp_ReadAndSave_WithIfMatch_KeepingWhatItDoesNotKnow() {
			using Rig rig=new Rig();
			long jobNum=rig.Server.Workflow.AddJobForTest(PredetClient.JOB_TYPE,"Predetermination follow-up",
				"{\"PortionRiseTolerance\":300,\"DaysBeforeAppointment\":2,\"DefaultDaysToAnswer\":7,\"AnswersMeasured\":20,\"AnswersNeeded\":5,\"Task\":null,"
				+"\"FutureSetting\":\"kept\"}");
			PredetFollowUpRead predetFollowUpRead=rig.Client.ReadFollowUp();
			Assert.IsTrue(predetFollowUpRead.IsShown,predetFollowUpRead.NotShownMessage);
			Assert.AreEqual(jobNum,predetFollowUpRead.JobNum);
			Assert.AreEqual(300m,predetFollowUpRead.Settings.PortionRiseTolerance);
			Assert.AreEqual(0,predetFollowUpRead.Settings.TaskListNum);
			PredetFollowUpSettings predetFollowUpSettings=predetFollowUpRead.Settings;
			predetFollowUpSettings.PortionRiseTolerance=250m;
			predetFollowUpSettings.DaysBeforeAppointment=3;
			predetFollowUpSettings.TaskListNum=21;
			rig.Server.Workflow.CurrentIfMatch=predetFollowUpRead.ETag;
			PredetFollowUpRead predetFollowUpSaved=rig.Client.SaveFollowUp(predetFollowUpRead,predetFollowUpSettings);
			JsonObject jsonObjectStored=rig.Server.Workflow.GetJobStored(jobNum);
			JsonObject jsonObjectSettings=jsonObjectStored["Settings"]!.AsObject();
			Assert.AreEqual(250m,jsonObjectSettings["PortionRiseTolerance"]!.GetValue<decimal>());
			Assert.AreEqual(3,jsonObjectSettings["DaysBeforeAppointment"]!.GetValue<int>());
			Assert.AreEqual(21,jsonObjectSettings["Task"]!["TaskListNum"]!.GetValue<long>());
			Assert.AreEqual("kept",jsonObjectSettings["FutureSetting"]!.GetValue<string>(),"A setting this version does not know is sent back.");
			Assert.AreEqual(21,predetFollowUpSaved.Settings.TaskListNum);
			Assert.AreNotEqual(predetFollowUpRead.ETag,predetFollowUpSaved.ETag);
			//Changed on another computer: 412, in the window's words.
			rig.Server.Workflow.ChangeJobElsewhere(jobNum);
			rig.Server.Workflow.CurrentIfMatch=predetFollowUpSaved.ETag;
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => rig.Client.SaveFollowUp(predetFollowUpSaved,predetFollowUpSettings));
			StringAssert.Contains(ex.Message,"changed on another computer");
		}

		[TestMethod]
		public void FollowUp_WithoutWorkflowSetup_OrWithoutTheJob_SaysWhy() {
			using Rig rig=new Rig();
			PredetFollowUpRead predetFollowUpRead=rig.Client.ReadFollowUp();
			Assert.IsFalse(predetFollowUpRead.IsShown);
			StringAssert.Contains(predetFollowUpRead.NotShownMessage,"no predetermination follow-up job");
			rig.Server.Workflow.AddJobForTest(PredetClient.JOB_TYPE,"Predetermination follow-up","{}");
			rig.Server.Workflow.HashSetForbidden.Add("listWorkflowJobs");
			predetFollowUpRead=rig.Client.ReadFollowUp();
			Assert.IsFalse(predetFollowUpRead.IsShown);
			StringAssert.Contains(predetFollowUpRead.NotShownMessage,"Workflow Setup");
			rig.Server.Workflow.HashSetForbidden.Clear();
			predetFollowUpRead=rig.Client.ReadFollowUp();
			Assert.IsTrue(predetFollowUpRead.IsShown);
			Assert.AreEqual(PredetFollowUpSettings.TOLERANCE_DEFAULT,predetFollowUpRead.Settings.PortionRiseTolerance,"Defaults for what the job leaves out.");
			Assert.AreEqual(PredetFollowUpSettings.DAYS_TO_ANSWER_DEFAULT,predetFollowUpRead.Settings.DefaultDaysToAnswer);
		}
	}
}

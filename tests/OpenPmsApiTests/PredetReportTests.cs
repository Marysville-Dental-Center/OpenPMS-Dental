// PREDET-4 (docs/specs/predetermination-decision.md, section 3): the report of a predetermination the program could not make or send, against the
// fake API (FakePredeterminationsApi): each reason reported and turned into one workflow alert per patient and plan, a repeat counted on it; the
// operation not served yet (nothing asked, reported on the next attempt once it is), the API not answering, the same attempt's key answered once
// and the next attempt counted again; 404, 409 and 422 refused and logged; the column still shown by a server without the report. F7: 409
// declined_option expected, and DeclinedOption listed and decided. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PredetReportTests {
		private const long UserNum=7;
		private const long PatNum=4001;
		private const long PlanNum=77;
		private static readonly DateTimeOffset _dateTimeAttempt=new DateTimeOffset(2026,12,9,10,0,0,TimeSpan.FromHours(-8));

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public PredetClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();
			public SystemCapabilities? Capabilities { get; set; }

			public Rig(bool isReportServed=true) {
				Server=ApiTestKit.StartServer();
				Server.Predeterminations=new FakePredeterminationsApi { IsReportServed=isReportServed };
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				ReadCapabilities();
				Client=new PredetClient(() => Session,() => Capabilities,"api.example.com");
			}

			public FakePredeterminationsApi Fake {
				get {
					return Server.Predeterminations!;
				}
			}

			public void ReadCapabilities() {
				Capabilities=Session.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value;
			}

			///<summary>A procedure the provider decided yes, still waiting.</summary>
			public void Waiting(long procNum) {
				Fake.Set(PatNum,procNum,PredetLogic.STATE_WAITING,x => x.Decision=PredetLogic.DECISION_YES);
			}

			public int CountReportCalls() {
				return Fake.ListCalls.Count(x => x.StartsWith("POST ",StringComparison.Ordinal)
					&& x.Contains("/workflow/predeterminations/ReportNotSent",StringComparison.Ordinal));
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		private static PredetNotSent NotSent(string reason,params long[] arrayProcNums) {
			return new PredetNotSent { PatNum=PatNum,PlanNum=PlanNum,ProcNums=arrayProcNums.ToList(),Reason=reason };
		}

		private static PredetRunResult RunResult(params PredetNotSent[] arrayNotSent) {
			PredetRunResult predetRunResult=new PredetRunResult();
			predetRunResult.ListNotSent.AddRange(arrayNotSent);
			return predetRunResult;
		}

		[TestMethod]
		public void Report_EachReason_OneAlertPerPatientAndPlan_ARepeatCountsOnIt() {
			using Rig rig=new Rig();
			rig.Waiting(11);
			rig.Waiting(12);
			List<string> listReasons=PredetReasons.All.Where(x => x!=PredetReasons.NO_INSURANCE).ToList();
			for(int i=0;i<listReasons.Count;i++) {
				PredetRunResult predetRunResult=RunResult(NotSent(listReasons[i],11,12));
				PredetPreAuths.Report(rig.Client,predetRunResult,_dateTimeAttempt.AddMinutes(i));
				Assert.AreEqual(PredetReportOutcome.Reported,predetRunResult.ListReportOutcomes.Single(),listReasons[i]);
				JsonObject jsonObjectBody=JsonNode.Parse(rig.Fake.ListBodies.Last())!.AsObject();
				Assert.AreEqual(listReasons[i],jsonObjectBody["Reason"]!.GetValue<string>());
				Assert.AreEqual(PatNum,jsonObjectBody["PatNum"]!.GetValue<long>());
				Assert.AreEqual(PlanNum,jsonObjectBody["PlanNum"]!.GetValue<long>());
				CollectionAssert.AreEqual(new long[] { 11,12 },jsonObjectBody["ProcNums"]!.AsArray().Select(x => x!.GetValue<long>()).ToArray());
			}
			WorkflowAlert workflowAlert=rig.Fake.ListAlerts.Single();
			Assert.AreEqual("PredeterminationNotSent",workflowAlert.Kind);
			Assert.AreEqual("predetermination_not_sent.4001.77",workflowAlert.Code);
			Assert.AreEqual(listReasons.Count,workflowAlert.Occurrences,"Each report after the first happened again.");
			//No plan: its own alert, and the body names no plan.
			PredetRunResult predetRunResultNoPlan=RunResult(NotSent(PredetReasons.NO_INSURANCE,11));
			PredetPreAuths.Report(rig.Client,predetRunResultNoPlan,_dateTimeAttempt.AddHours(1));
			Assert.AreEqual(PredetReportOutcome.Reported,predetRunResultNoPlan.ListReportOutcomes.Single());
			Assert.IsFalse(JsonNode.Parse(rig.Fake.ListBodies.Last())!.AsObject().ContainsKey("PlanNum"));
			Assert.AreEqual(2,rig.Fake.ListAlerts.Count);
			Assert.AreEqual("predetermination_not_sent.4001.0",rig.Fake.ListAlerts[1].Code);
		}

		[TestMethod]
		public void Report_TheSameAttempt_IsAnsweredOnce_TheNextAttemptCountsAgain() {
			using Rig rig=new Rig();
			rig.Waiting(11);
			PredetNotSent predetNotSent=NotSent(PredetReasons.SEND_FAILED,11);
			predetNotSent.ClaimNum=501;
			predetNotSent.ClearinghouseNum=3;
			string key=PredetClient.MakeReportKey(predetNotSent,_dateTimeAttempt);
			Assert.AreEqual(PredetReportOutcome.Reported,rig.Client.ReportNotSent(predetNotSent,key));
			Assert.AreEqual(PredetReportOutcome.Reported,rig.Client.ReportNotSent(predetNotSent,key));
			Assert.AreEqual(1,rig.Fake.ListAlerts.Single().Occurrences,"A retried request is answered once.");
			StringAssert.EndsWith(rig.Fake.ListCalls.Last(),key);
			JsonObject jsonObjectBody=JsonNode.Parse(rig.Fake.ListBodies.Last())!.AsObject();
			Assert.AreEqual(501,jsonObjectBody["ClaimNum"]!.GetValue<long>());
			Assert.AreEqual("clearinghouse 3",jsonObjectBody["Detail"]!.GetValue<string>(),"The only detail: a number.");
			string keyNext=PredetClient.MakeReportKey(predetNotSent,_dateTimeAttempt.AddMinutes(20));
			Assert.AreNotEqual(key,keyNext);
			Assert.AreEqual(PredetReportOutcome.Reported,rig.Client.ReportNotSent(predetNotSent,keyNext));
			Assert.AreEqual(2,rig.Fake.ListAlerts.Single().Occurrences);
		}

		///<summary>Nobody knows whether it went: a reason of its own, whose alert says to ask first.</summary>
		[TestMethod]
		public void Report_MayHaveBeenSent_AsItIs() {
			using Rig rig=new Rig();
			rig.Waiting(11);
			Assert.AreEqual(PredetReportOutcome.Reported,rig.Client.ReportNotSent(NotSent(PredetReasons.MAY_HAVE_BEEN_SENT,11),"k-doubt"));
			Assert.AreEqual("MayHaveBeenSent",JsonNode.Parse(rig.Fake.ListBodies.Single())!["Reason"]!.GetValue<string>());
		}

		///<summary>A server from before the reason answers 400: it is told SendFailed, so that there is an alert at all.</summary>
		[TestMethod]
		public void Report_MayHaveBeenSent_AServerThatDoesNotKnowIt_IsToldSendFailed() {
			using Rig rig=new Rig();
			rig.Waiting(11);
			rig.Fake.IsMayHaveBeenSentKnown=false;
			Assert.AreEqual(PredetReportOutcome.Reported,rig.Client.ReportNotSent(NotSent(PredetReasons.MAY_HAVE_BEEN_SENT,11),"k-doubt"));
			CollectionAssert.AreEqual(new[] { "MayHaveBeenSent","SendFailed" },rig.Fake.ListBodies.Select(x => JsonNode.Parse(x)!["Reason"]!.GetValue<string>()).ToArray());
			Assert.AreEqual(1,rig.Fake.ListAlerts.Count);
			Assert.AreEqual(2,rig.Fake.ListCalls.Where(x => x.StartsWith("POST",StringComparison.Ordinal)).Distinct().Count(),"Another request: a key of its own.");
		}

		[TestMethod]
		public void Report_NotServedYet_AsksNothing_ThenReportsOnTheNextAttempt() {
			using Rig rig=new Rig(isReportServed:false);
			rig.Waiting(11);
			Assert.IsTrue(rig.Client.Read(PatNum).IsShown,"The column does not need the report.");
			PredetRunResult predetRunResult=RunResult(NotSent(PredetReasons.NO_CLEARINGHOUSE,11));
			PredetPreAuths.Report(rig.Client,predetRunResult,_dateTimeAttempt);
			Assert.AreEqual(PredetReportOutcome.NotServed,predetRunResult.ListReportOutcomes.Single());
			Assert.AreEqual(0,rig.CountReportCalls(),"Nothing is asked of an API that does not serve the report.");
			Assert.AreEqual(0,rig.Fake.ListAlerts.Count);
			//The API is updated; the program's next attempt (the next time the patient's Treatment Plan is read) reports it.
			rig.Fake.IsReportServed=true;
			rig.ReadCapabilities();
			PredetPreAuths.Report(rig.Client,predetRunResult,_dateTimeAttempt.AddMinutes(20));
			Assert.AreEqual(PredetReportOutcome.Reported,predetRunResult.ListReportOutcomes.Single());
			Assert.AreEqual(1,rig.CountReportCalls());
			Assert.AreEqual(1,rig.Fake.ListAlerts.Count);
		}

		[TestMethod]
		public void Report_CapabilitiesNotKnown_IsTried_AServerWithoutIt_IsRefused() {
			using Rig rig=new Rig(isReportServed:false);
			rig.Waiting(11);
			rig.Capabilities=null;
			Assert.IsTrue(PredetClient.IsReportServed(null));
			PredetReportOutcome predetReportOutcome=rig.Client.ReportNotSent(NotSent(PredetReasons.OTHER,11),"k-unknown");
			Assert.AreEqual(1,rig.CountReportCalls());
			Assert.AreEqual(PredetReportOutcome.Refused,predetReportOutcome,"No such path: 404, logged, tried again on the next attempt.");
		}

		[TestMethod]
		public void Report_ApiNotAnswering_IsNotAnswering_AndNeverThrows() {
			using Rig rig=new Rig();
			rig.Waiting(11);
			rig.Server.Stop();
			PredetRunResult predetRunResult=RunResult(NotSent(PredetReasons.MIXED_CLINICS,11),NotSent(PredetReasons.SEND_FAILED,11));
			PredetPreAuths.Report(rig.Client,predetRunResult,_dateTimeAttempt);
			CollectionAssert.AreEqual(new[] { PredetReportOutcome.NotAnswering,PredetReportOutcome.NotAnswering },predetRunResult.ListReportOutcomes);
		}

		[TestMethod]
		public void Report_Refused_404_409_422() {
			using Rig rig=new Rig();
			rig.Waiting(11);
			rig.Fake.Set(PatNum,12,PredetLogic.STATE_DECLINED,x => x.Decision=PredetLogic.DECISION_NO);
			rig.Fake.Set(PatNum,13,PredetLogic.STATE_SENT,x => x.Decision=PredetLogic.DECISION_YES);
			rig.Fake.Set(PatNum,14,PredetLogic.STATE_WAITING);//no decision: put in a preauthorization by hand
			rig.Fake.ProcNumsNotPlanned.Add(15);
			rig.Fake.ProcNumsUnknown.Add(16);
			Assert.AreEqual(PredetReportOutcome.Refused,rig.Client.ReportNotSent(NotSent(PredetReasons.OTHER,12),"k12"),"Decided no: 409.");
			Assert.AreEqual(PredetReportOutcome.SentMeanwhile,rig.Client.ReportNotSent(NotSent(PredetReasons.OTHER,13),"k13"),"Sent: 409, and nothing left to report.");
			Assert.AreEqual(PredetReportOutcome.Refused,rig.Client.ReportNotSent(NotSent(PredetReasons.OTHER,14),"k14"),"Not decided: 409.");
			Assert.AreEqual(PredetReportOutcome.Refused,rig.Client.ReportNotSent(NotSent(PredetReasons.OTHER,15),"k15"),"Not treatment planned: 422.");
			Assert.AreEqual(PredetReportOutcome.Refused,rig.Client.ReportNotSent(NotSent(PredetReasons.OTHER,16),"k16"),"Unknown: 404.");
			PredetNotSent predetNotSentNoPlan=NotSent(PredetReasons.SEND_FAILED,11);
			predetNotSentNoPlan.PlanNum=0;
			Assert.AreEqual(PredetReportOutcome.Refused,rig.Client.ReportNotSent(predetNotSentNoPlan,"k11"),"A plan is required with this reason: 422.");
			Assert.AreEqual(0,rig.Fake.ListAlerts.Count,"Nothing raised on a refusal.");
			Assert.AreEqual(PredetReportOutcome.Reported,rig.Client.ReportNotSent(NotSent(PredetReasons.OTHER,11),"k11b"));
		}

		///<summary>F7 (design section 8, specification 0c97d67): a procedure only declined treatment options hold is 409 declined_option to a report:
		///expected, its own outcome (not a refusal), nothing raised.</summary>
		[TestMethod]
		public void Report_DeclinedOption_409_IsExpected() {
			using Rig rig=new Rig();
			rig.Waiting(11);
			rig.Fake.ProcNumsDeclinedOnly.Add(11);
			PredetRunResult predetRunResult=RunResult(NotSent(PredetReasons.NO_CLEARINGHOUSE,11));
			PredetPreAuths.Report(rig.Client,predetRunResult,_dateTimeAttempt);
			Assert.AreEqual(PredetReportOutcome.DeclinedOption,predetRunResult.ListReportOutcomes.Single());
			Assert.AreEqual(1,rig.CountReportCalls());
			Assert.AreEqual(0,rig.Fake.ListAlerts.Count);
			//Another 409 is still a refusal.
			rig.Fake.Set(PatNum,12,PredetLogic.STATE_DECLINED,x => x.Decision=PredetLogic.DECISION_NO);
			Assert.AreEqual(PredetReportOutcome.Refused,rig.Client.ReportNotSent(NotSent(PredetReasons.OTHER,12),"k12"));
		}

		///<summary>F7: the API lists DeclinedOption and still takes a decision for it, answering DeclinedOption; the program shows it read-only, keeps
		///the decision, and counts it as no need.</summary>
		[TestMethod]
		public void ListAndDecide_DeclinedOption_ShownReadOnly_DecisionKept() {
			using Rig rig=new Rig();
			rig.Fake.Set(PatNum,11,PredetLogic.STATE_DECLINED_OPTION,x => x.Decision=PredetLogic.DECISION_YES);
			rig.Fake.ProcNumsDeclinedOnly.Add(11);
			PredetRead predetRead=rig.Client.Read(PatNum);
			Assert.IsTrue(predetRead.IsShown);
			WorkflowPredetermination workflowPredetermination=predetRead.Find(11)!;
			Assert.AreEqual(PredetLogic.STATE_DECLINED_OPTION,workflowPredetermination.State);
			Assert.AreEqual(PredetLogic.DECISION_YES,workflowPredetermination.Decision);
			PredetCell predetCell=PredetLogic.GetCell(true,workflowPredetermination,System.Globalization.CultureInfo.GetCultureInfo("en-US"));
			Assert.AreEqual(PredetCellKind.DeclinedOption,predetCell.Kind);
			Assert.IsFalse(predetCell.IsToggleable);
			Assert.AreEqual(PredetPreAuthNeed.NotNeeded,PredetLogic.GetPreAuthNeed(workflowPredetermination));
			List<WorkflowPredetermination> listStates=rig.Client.Decide(PatNum,new List<long> { 11 },PredetLogic.DECISION_NO,"k-decide-11");
			Assert.AreEqual(PredetLogic.STATE_DECLINED_OPTION,listStates.Single().State,"Still accepted; the answer is DeclinedOption.");
			Assert.AreEqual(PredetLogic.DECISION_NO,listStates.Single().Decision);
		}

		///<summary>With the treatment plans read through the API nothing is asked for this: the API's states name the procedures that only declined options hold.</summary>
		[TestMethod]
		public void WhatOnlyDeclinedOptionsHold_ComesFromTheStates() {
			List<WorkflowPredetermination> listStates=new List<WorkflowPredetermination> {
				new WorkflowPredetermination { PatNum=PatNum,ProcNum=11,State=PredetLogic.STATE_DECLINED_OPTION,Decision=PredetLogic.DECISION_YES },
				new WorkflowPredetermination { PatNum=PatNum,ProcNum=12,State=PredetLogic.STATE_WAITING,Decision=PredetLogic.DECISION_YES } };
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TreatmentPlans;
			try {
				Assert.AreEqual("11",string.Join(",",PredetPreAuths.GetDeclinedOnly(PatNum,listStates)));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}
	}
}

// PAYER-FREQ (docs/specs/payer-history-frequencies.md, sections 1.1 to 1.3, 2 and 3): the program's part of the payer's history against the fake
// API (FakePayerHistoryApi): the capability gate (the feature PayerHistory and both operations), the appointment's check listed by AptNum and its
// status line for each state and none, a read that fails leaving no line with its code only in the log, the button's call (the path, the
// idempotency key, the body, the waiting answer, a replay), the two refusals in the API's words and any other as every refusal, the event that is
// the appointment's and the read again it starts, the button enabled and hidden by permission, appointment and capabilities; and Edit
// Appointment's and the main window's wiring read from their source. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PayerHistoryApiTests {
		private const long UserNum=7;
		private const long PatNum=4101;
		private const long AptNum=77;
		private static readonly CultureInfo _cultureUs=CultureInfo.GetCultureInfo("en-US");

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public PayerHistoryClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();
			///<summary>The client's own log lines (ApiLog's in the program).</summary>
			public List<string> ListApiLog { get; }=new List<string>();

			public Rig(Action<FakePayerHistoryApi>? actionFake=null) {
				Server=ApiTestKit.StartServer();
				Server.PayerHistory=new FakePayerHistoryApi();
				actionFake?.Invoke(Server.PayerHistory);
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new PayerHistoryClient(() => Session,x => { lock(ListApiLog) { ListApiLog.Add(x); } });
			}

			public FakePayerHistoryApi Fake {
				get {
					return Server.PayerHistory!;
				}
			}

			public SystemCapabilities ReadCapabilities() {
				return Session.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		[TestMethod]
		public void IsServed_TheFeatureAndBothOperations() {
			using(Rig rig=new Rig()) {
				Assert.IsTrue(PayerHistoryClient.IsServed(rig.ReadCapabilities()));
			}
			using(Rig rig=new Rig(x => x.IsFeatureListed=false)) {
				Assert.IsFalse(PayerHistoryClient.IsServed(rig.ReadCapabilities()),"the operations without the feature");
			}
			using(Rig rig=new Rig(x => x.IsReadListed=false)) {
				Assert.IsFalse(PayerHistoryClient.IsServed(rig.ReadCapabilities()),"no readWorkflowFrequencyCheck: the button is hidden");
			}
			using(Rig rig=new Rig(x => x.IsServed=false)) {
				Assert.IsFalse(PayerHistoryClient.IsServed(rig.ReadCapabilities()),"an older API: as today");
			}
			Assert.IsFalse(PayerHistoryClient.IsServed(null),"the capabilities not read");
		}

		[TestMethod]
		public void List_ByAptNum_TheCheckOrNone() {
			using Rig rig=new Rig();
			rig.Fake.Set(AptNum,PatNum,PayerHistoryClient.StateRead,x => { x.PatientOwes=508m; x.DateTimeRead=new DateTimeOffset(2026,12,18,17,5,0,TimeSpan.Zero); });
			rig.Fake.Set(AptNum+1,PatNum,PayerHistoryClient.StateWaiting);//another appointment of the patient: not this one
			WorkflowFrequencyCheck? workflowFrequencyCheck=rig.Client.List(AptNum);
			Assert.IsNotNull(workflowFrequencyCheck);
			Assert.AreEqual(AptNum,workflowFrequencyCheck!.AptNum);
			Assert.AreEqual(508m,workflowFrequencyCheck.PatientOwes);
			StringAssert.StartsWith(rig.Fake.ListCalls.Last(),"GET /api/v1/workflow/frequencychecks?AptNum=77");
			Assert.IsNull(rig.Client.List(91),"an appointment the check has nothing for is not listed");
			PayerHistoryRead? payerHistoryRead=rig.Client.ReadLine(91,_cultureUs);
			Assert.IsNotNull(payerHistoryRead);
			Assert.AreEqual("",payerHistoryRead!.Line,"not listed: no line");
		}

		[TestMethod]
		public void Line_EachState() {
			DateTimeOffset dateTimeRead=new DateTimeOffset(new DateTime(2026,12,18,9,5,0,DateTimeKind.Local));
			WorkflowFrequencyCheck Check(string state,DateTimeOffset? read=null,decimal owes=0m) {
				return new WorkflowFrequencyCheck { AptNum=AptNum,PatNum=PatNum,State=state,DateTimeRead=read,PatientOwes=owes };
			}
			Assert.AreEqual("Payer history: read 12/18/2026 9:05 AM; patient owes $508.00",
				PayerHistoryClient.GetLine(Check(PayerHistoryClient.StateRead,dateTimeRead,508m),_cultureUs));
			Assert.AreEqual("Payer history: read 12/18/2026 9:05 AM; patient owes $0.00",
				PayerHistoryClient.GetLine(Check(PayerHistoryClient.StateReadEarlier,dateTimeRead),_cultureUs),"read at booking: the same line");
			Assert.AreEqual("Payer history: waiting for the payer",PayerHistoryClient.GetLine(Check(PayerHistoryClient.StateWaiting),_cultureUs));
			Assert.AreEqual("Payer history: not read (the payer could not be read)",PayerHistoryClient.GetLine(Check(PayerHistoryClient.StateUnread),_cultureUs));
			Assert.AreEqual(PayerHistoryClient.TextMissed,PayerHistoryClient.GetLine(Check(PayerHistoryClient.StateMissed),_cultureUs));
			Assert.AreEqual("",PayerHistoryClient.GetLine(Check("SomethingNew"),_cultureUs),"a state this build does not know: no line");
			Assert.AreEqual("",PayerHistoryClient.GetLine(null,_cultureUs),"not listed: no line");
			Assert.AreEqual("Payer history: read; patient owes $12.50",
				PayerHistoryClient.GetLine(Check(PayerHistoryClient.StateRead,null,12.5m),_cultureUs),"no time read given");
			Assert.AreEqual("Payer history: read 18/12/2026 09:05; patient owes 508,00 \u20ac",
				PayerHistoryClient.GetLine(Check(PayerHistoryClient.StateRead,dateTimeRead,508m),CultureInfo.GetCultureInfo("fr-FR")).Replace('\u202f',' ')
					.Replace('\u00a0',' '),"a person reads it: the culture's date, time and currency");
			Assert.AreEqual("X: waiting",
				PayerHistoryClient.GetLine(Check(PayerHistoryClient.StateWaiting),_cultureUs,x => x=="Payer history: waiting for the payer" ? "X: waiting" : x),
				"the words are translated");
		}

		[TestMethod]
		public void ReadLine_Refused_NoLine_TheCodeOnlyLogged() {
			using Rig rig=new Rig(x => x.UsersWithoutListPermission.Add(UserNum));
			rig.Fake.Set(AptNum,PatNum,PayerHistoryClient.StateWaiting);
			Assert.IsNull(rig.Client.ReadLine(AptNum,_cultureUs),"a failure to read: the window shows no line");
			string log=string.Join("\n",rig.ListApiLog);
			StringAssert.Contains(log,"PAYER-FREQ: the payer history of appointment 77 could not be read: listWorkflowFrequencyChecks: status=403 code=forbidden");
			Assert.IsFalse(log.Contains("Synthetic detail"),"never a problem's detail in the log");
		}

		[TestMethod]
		public void ReadAgain_ThePathKeyAndBody_Waiting_AndAReplay() {
			using Rig rig=new Rig();
			rig.Fake.Set(AptNum,PatNum,PayerHistoryClient.StateRead,x => x.PatientOwes=40m);
			string key=PayerHistoryClient.MakeIdempotencyKey(AptNum,new DateTimeOffset(2026,12,19,18,0,0,TimeSpan.Zero));
			Assert.AreEqual("opms-payerhist-a77-1797703200000",key);
			PayerHistoryCallResult payerHistoryCallResult=rig.Client.ReadAgain(AptNum,key);
			Assert.IsTrue(payerHistoryCallResult.IsDone,payerHistoryCallResult.ErrorText);
			Assert.AreEqual(PayerHistoryClient.StateWaiting,payerHistoryCallResult.Check!.State);
			Assert.AreEqual("POST /api/v1/workflow/frequencychecks/77/Read "+key,rig.Fake.ListCalls.Last());
			Assert.AreEqual("{}",rig.Fake.ListBodies.Last(),"no PlanNum: each plan the check reaches");
			Assert.AreEqual("Payer history: waiting for the payer",PayerHistoryClient.GetLine(rig.Client.List(AptNum),_cultureUs),"the line after the call");
			//The same click again (a retry): answered once
			rig.Fake.Set(AptNum,PatNum,PayerHistoryClient.StateRead);
			Assert.IsTrue(rig.Client.ReadAgain(AptNum,key).IsDone);
			Assert.AreEqual(PayerHistoryClient.StateRead,rig.Client.List(AptNum)!.State,"a replay changes nothing");
		}

		[TestMethod]
		public void ReadAgain_TheTwoRefusals_InTheApisWords() {
			using(Rig rig=new Rig(x => x.IsOff=true)) {
				PayerHistoryCallResult payerHistoryCallResult=rig.Client.ReadAgain(AptNum,"k1");
				Assert.IsFalse(payerHistoryCallResult.IsDone);
				Assert.AreEqual(FakePayerHistoryApi.DetailOff,payerHistoryCallResult.ErrorText,"409 payer_history_off: the problem's detail");
			}
			using(Rig rig=new Rig(x => x.AptNumsNothingToRead.Add(AptNum))) {
				PayerHistoryCallResult payerHistoryCallResult=rig.Client.ReadAgain(AptNum,"k2");
				Assert.IsFalse(payerHistoryCallResult.IsDone);
				Assert.AreEqual(FakePayerHistoryApi.DetailNothing,payerHistoryCallResult.ErrorText,"422 nothing_to_read: the problem's detail");
				string log=string.Join("\n",rig.ListApiLog);
				StringAssert.Contains(log,"status=422 code=nothing_to_read");
				Assert.IsFalse(log.Contains(FakePayerHistoryApi.DetailNothing),"the detail is shown, never logged");
			}
			using(Rig rig=new Rig(x => x.UsersWithoutPermission.Add(UserNum))) {
				PayerHistoryCallResult payerHistoryCallResult=rig.Client.ReadAgain(AptNum,"k3");
				Assert.IsFalse(payerHistoryCallResult.IsDone);
				StringAssert.StartsWith(payerHistoryCallResult.ErrorText,"Not authorized for ","another refusal as every API refusal: the operation's permission");
				Assert.IsFalse(payerHistoryCallResult.ErrorText.Contains("Synthetic detail"),"another code's detail is not shown");
			}
		}

		[TestMethod]
		public void Event_TheAppointments_ReadsTheLineAgain() {
			ApiEvent Event(string type,long? key,string resource) {
				return new ApiEvent { EventNum=1,Type=type,Key=key,Resource=resource,PatNum=PatNum };
			}
			Assert.IsTrue(PayerHistoryClient.IsEventFor(Event(PayerHistoryClient.EventUpdated,AptNum,"/workflow/frequencychecks/77"),AptNum));
			Assert.IsTrue(PayerHistoryClient.IsEventFor(Event(PayerHistoryClient.EventUpdated,null,"/workflow/frequencychecks/77"),AptNum),"by its resource");
			Assert.IsFalse(PayerHistoryClient.IsEventFor(Event(PayerHistoryClient.EventUpdated,78,"/workflow/frequencychecks/78"),AptNum),"another appointment");
			Assert.IsFalse(PayerHistoryClient.IsEventFor(Event(PayerHistoryClient.EventUpdated,null,"/workflow/frequencychecks/177"),AptNum),"not a suffix match");
			Assert.IsFalse(PayerHistoryClient.IsEventFor(Event("workflow.predetermination.updated",AptNum,"/workflow/predeterminations"),AptNum),"another type");
			Assert.IsTrue(ApiEventParser.IsMatch(PayerHistoryClient.EventUpdated,PayerHistoryClient.EventUpdated),"the type subscribed to");
			//The window's read again on the event: off the UI thread, the latest line applied
			using Rig rig=new Rig();
			rig.Fake.Set(AptNum,PatNum,PayerHistoryClient.StateWaiting);
			List<string> listLines=new List<string>();
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			using ApiEventRefresh<long,PayerHistoryRead> apiEventRefresh=new ApiEventRefresh<long,PayerHistoryRead>("test",x => rig.Client.ReadLine(x,_cultureUs),
				(aptNum,read) => { lock(listLines) { listLines.Add(read.Line); } manualResetEventSlim.Set(); });
			apiEventRefresh.Request(AptNum);
			Assert.IsTrue(manualResetEventSlim.Wait(TimeSpan.FromSeconds(10)));
			manualResetEventSlim.Reset();
			rig.Fake.Set(AptNum,PatNum,PayerHistoryClient.StateRead,x => { x.PatientOwes=508m; x.DateTimeRead=new DateTimeOffset(new DateTime(2026,12,19,8,0,0,DateTimeKind.Local)); });
			if(PayerHistoryClient.IsEventFor(Event(PayerHistoryClient.EventUpdated,AptNum,"/workflow/frequencychecks/77"),AptNum)) {
				apiEventRefresh.Request(AptNum);
			}
			Assert.IsTrue(manualResetEventSlim.Wait(TimeSpan.FromSeconds(10)));
			lock(listLines) {
				CollectionAssert.AreEqual(new List<string> { "Payer history: waiting for the payer","Payer history: read 12/19/2026 8:00 AM; patient owes $508.00" },
					listLines);
			}
		}

		[TestMethod]
		public void Button_ByPermissionAppointmentAndCapabilities() {
			PayerHistoryButton payerHistoryButtonHidden=PayerHistoryClient.GetButton(isServed:false,hasPermission:true,isSaved:true,isScheduled:true);
			Assert.IsFalse(payerHistoryButtonHidden.IsVisible,"hidden when /capabilities does not list it");
			PayerHistoryButton payerHistoryButton=PayerHistoryClient.GetButton(true,true,true,true);
			Assert.IsTrue(payerHistoryButton.IsVisible && payerHistoryButton.IsEnabled);
			PayerHistoryButton payerHistoryButtonPermission=PayerHistoryClient.GetButton(true,false,true,true);
			Assert.IsTrue(payerHistoryButtonPermission.IsVisible && !payerHistoryButtonPermission.IsEnabled);
			Assert.AreEqual(PayerHistoryClient.TipPermission,payerHistoryButtonPermission.ToolTip);
			PayerHistoryButton payerHistoryButtonNew=PayerHistoryClient.GetButton(true,true,false,true);
			Assert.IsFalse(payerHistoryButtonNew.IsEnabled);
			Assert.AreEqual(PayerHistoryClient.TipNotSaved,payerHistoryButtonNew.ToolTip);
			PayerHistoryButton payerHistoryButtonUnscheduled=PayerHistoryClient.GetButton(true,true,true,false);
			Assert.IsFalse(payerHistoryButtonUnscheduled.IsEnabled);
			Assert.AreEqual(PayerHistoryClient.TipNotScheduled,payerHistoryButtonUnscheduled.ToolTip);
			Assert.AreEqual(PayerHistoryClient.TipPermission,PayerHistoryClient.GetButton(true,false,false,false).ToolTip,"the permission says why first");
		}

		[TestMethod]
		public void Wiring_EditAppointment() {
			string sourceAppt=ClaimsReviewFailureTests.ReadSource("OpenPmsDental","Forms","FormApptEdit.cs");
			StringAssert.Contains(ClaimsReviewFailureTests.MethodBody(sourceAppt,"private void FormApptEdit_Load("),"PayerHistory_Load();");
			string source=ClaimsReviewFailureTests.ReadSource("OpenPmsDental","Forms","FormApptEdit.PayerHistory.cs");
			string load=ClaimsReviewFailureTests.MethodBody(source,"private void PayerHistory_Load(");
			StringAssert.Contains(load,"PayerHistoryClient.IsServedKept()","hidden without the capability");
			StringAssert.Contains(load,"PayerHistoryClient.EventUpdated");
			StringAssert.Contains(load,"PayerHistoryClient.IsEventFor(");
			StringAssert.Contains(load,"x => BeginInvoke(x)","applied on the UI thread");
			StringAssert.Contains(load,"FormClosed+=");
			string apply=ClaimsReviewFailureTests.MethodBody(source,"private void PayerHistory_ApplyButton() {");
			StringAssert.Contains(apply,"EnumPermType.InsuranceVerification");
			StringAssert.Contains(apply,"ApptStatus.Scheduled");
			StringAssert.Contains(ClaimsReviewFailureTests.MethodBody(source,"private bool PayerHistory_IsSaved("),"!IsNew && !_isInsertRequired");
			string show=ClaimsReviewFailureTests.MethodBody(source,"private void PayerHistory_Show(");
			StringAssert.Contains(show,"CalcEstPatientPortion();","the estimates the API recomputed");
			string click=ClaimsReviewFailureTests.MethodBody(source,"private async void butPayerHistory_Click(");
			StringAssert.Contains(click,"await Task.Run(","off the UI thread");
			StringAssert.Contains(click,"PayerHistoryClient.TextWaiting");
			StringAssert.Contains(click,"catch(");
			Assert.IsFalse(source.Contains(".Result") || source.Contains(".Wait()"),"never blocks the UI thread");
			StringAssert.Contains(ClaimsReviewFailureTests.MethodBody(source,"private static PayerHistoryShown PayerHistory_Read("),"ClaimProcs.RefreshForProcs(");
		}
	}
}

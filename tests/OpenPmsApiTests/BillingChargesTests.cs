// OS-BILLING (docs/specs/od-service-jobs-api.md, section 7; docs/port-notes/OS-BILLING.md): the billing runs the windows ask the OpenPMS API for,
// against the fake API (FakeBillingChargesApi): refused with a message when the feature is not listed (nothing sent, no fallback); Repeating
// Charges, the Recurring Charges list and the Family Balancer started, read until they end and stopped; 409 run_in_progress, not_in_doubt and
// not_open_dynamic; a repeated idempotency key answered once; a card in doubt settled (the transaction number required when charged); the card
// processors' credentials sent when they change and tested by the API; the API clearinghouse's ERAs left to the API's ERA posting; the program's
// EdgeExpress reconcile job gone. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class BillingChargesTests {
		private const long UserNum=7;
		private const string Address="api.example.com";

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public FakeBillingChargesApi Fake { get; }=new FakeBillingChargesApi();
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public BillingChargesClient Client { get; }

			public Rig(bool isBillingServed=true,Action<FakeBillingChargesApi>? actionSetup=null) {
				Server=ApiTestKit.StartServer();
				actionSetup?.Invoke(Fake);
				if(isBillingServed) {
					Server.Billing=Fake;
				}
				Transport=ApiTestKit.CreateTransport(Server.Address,new List<string>());
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new BillingChargesClient(() => Session,() => null,Address);
			}

			public int CountBillingRequests() {
				return Server.GetRequests().Count(x => x.PathAndQuery.StartsWith("/api/v1/workflow/billingcharges",StringComparison.Ordinal)
					|| x.PathAndQuery.StartsWith("/api/v1/payplans/",StringComparison.Ordinal));
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		private static WorkflowRecurringChargeDue Due(long creditCardNum,long patNum,long clinicNum=0,bool isActive=true,long? inDoubtNum=null,
			bool isUsable=true)
		{
			return new WorkflowRecurringChargeDue { CreditCardNum=creditCardNum,PatNum=patNum,Guarantor=patNum,ClinicNum=clinicNum,ProgramNum=20,
				ChargeAmt=75m,ChargeDate=new DateOnly(2026,12,1),TotalDue=75m,RepeatAmt=75m,FamBal=75m,IsRecurringActive=isActive,
				InDoubtRecurringChargeNum=inDoubtNum,ProcessorUsable=isUsable,CardLast4="4242" };
		}

		#region Not served
		[TestMethod]
		public void FeatureNotListed_EveryRunIsRefused_AndNothingIsSent() {
			using Rig rig=new Rig(actionSetup:x => x.Features.Clear());
			BillingChargesNotServedException exception=Assert.ThrowsExactly<BillingChargesNotServedException>(() => rig.Client.RunRepeatingCharges(true,"k1"));
			StringAssert.Contains(exception.Message,Address);
			StringAssert.Contains(exception.Message,"repeating charges");
			Assert.ThrowsExactly<BillingChargesNotServedException>(() => rig.Client.ListDueRecurringCharges(null,true));
			Assert.ThrowsExactly<BillingChargesNotServedException>(() => rig.Client.RunRecurringCharges(new List<long> { 1 },null,"k2"));
			Assert.ThrowsExactly<BillingChargesNotServedException>(() => rig.Client.RunFamilyBalancer(
				FamilyBalancerRuns.MakeRecreate(0,DateTime.Today,false,null),"k3"));
			Assert.ThrowsExactly<BillingChargesNotServedException>(() => rig.Client.IssueDynamicPayPlanCharges(5,"k4"));
			Assert.AreEqual(0,rig.CountBillingRequests(),"Nothing is asked of an API that does not run them; the program does not run them itself.");
			Assert.AreEqual(exception.Message,BillingChargesClient.GetFailureMessage(exception,BillingChargeTool.RepeatingCharges,Address));
		}

		[TestMethod]
		public void ServerWithoutTheBillingPart_IsRefused() {
			using Rig rig=new Rig(isBillingServed:false);
			Assert.ThrowsExactly<BillingChargesNotServedException>(() => rig.Client.RunRepeatingCharges(false,"k1"));
			Assert.IsFalse(BillingChargesClient.IsServed(null,BillingChargeTool.RepeatingCharges));
		}

		[TestMethod]
		public void OneFeatureListed_OnlyThatToolRuns() {
			using Rig rig=new Rig(actionSetup:x => { x.Features.Clear(); x.Features.Add(BillingChargesClient.FeatureRepeatingCharges); });
			rig.Client.RunRepeatingCharges(false,"k1");
			Assert.ThrowsExactly<BillingChargesNotServedException>(() => rig.Client.RunFamilyBalancer(FamilyBalancerRuns.MakeRecreate(0,DateTime.Today,false,
				null),"k2"));
		}
		#endregion Not served

		#region Repeating charges
		[TestMethod]
		public void RepeatingCharges_StartsReadsAndEnds_WithTheWindowsCounts() {
			using Rig rig=new Rig();
			WorkflowBillingChargeRun workflowBillingChargeRun=rig.Client.RunRepeatingCharges(true,"opms-billing-test-1");
			Assert.AreEqual(BillingChargeRuns.StateQueued,workflowBillingChargeRun.State);
			Assert.IsFalse(BillingChargeRuns.IsEnded(workflowBillingChargeRun));
			StringAssert.Contains(BillingChargeRuns.GetProgressText(workflowBillingChargeRun,"repeating charges"),"Waiting in the OpenPMS API for Aging");
			using(JsonDocument jsonDocument=JsonDocument.Parse(rig.Fake.ListBodies.Single())) {
				Assert.IsTrue(jsonDocument.RootElement.GetProperty("RunAging").GetBoolean(),"Run aging, as the window's box says.");
			}
			StringAssert.EndsWith(rig.Fake.ListCalls.Single(),"opms-billing-test-1","The click's key goes with the request.");
			rig.Fake.Advance(workflowBillingChargeRun.RunNum,1);
			WorkflowBillingChargeRun workflowBillingChargeRunRead=rig.Client.GetRun(workflowBillingChargeRun.RunNum);
			Assert.AreEqual("Running in the OpenPMS API: 1 of 3 repeating charges.",BillingChargeRuns.GetProgressText(workflowBillingChargeRunRead,
				"repeating charges"));
			rig.Fake.Finish(workflowBillingChargeRun.RunNum,actionMore:x => { x.ProceduresAdded=4; x.ClaimsAdded=2; x.Message="One charge was skipped."; });
			workflowBillingChargeRunRead=rig.Client.GetRun(workflowBillingChargeRun.RunNum);
			Assert.IsTrue(BillingChargeRuns.IsEnded(workflowBillingChargeRunRead));
			string doneText=BillingChargeRuns.GetRepeatingChargesDoneText(workflowBillingChargeRunRead);
			StringAssert.StartsWith(doneText,"4 procedures added.\r\n2 claims added.");
			StringAssert.Contains(doneText,"One charge was skipped.");
		}

		[TestMethod]
		public void RepeatingCharges_ASecondRunWhileOneGoesOn_Is409_WithTheWindowsWords() {
			using Rig rig=new Rig();
			rig.Client.RunRepeatingCharges(false,"k1");
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.RunRepeatingCharges(false,"k2"));
			Assert.AreEqual(409,apiException.Status);
			Assert.AreEqual(BillingChargesClient.CodeRunInProgress,apiException.Code);
			StringAssert.Contains(BillingChargesClient.GetFailureMessage(apiException,BillingChargeTool.RepeatingCharges,Address),"already waiting or running");
		}

		[TestMethod]
		public void RepeatingCharges_TheSameKeyAgain_IsAnsweredOnce() {
			using Rig rig=new Rig();
			WorkflowBillingChargeRun workflowBillingChargeRun1=rig.Client.RunRepeatingCharges(false,"opms-billing-same");
			WorkflowBillingChargeRun workflowBillingChargeRun2=rig.Client.RunRepeatingCharges(false,"opms-billing-same");
			Assert.AreEqual(workflowBillingChargeRun1.RunNum,workflowBillingChargeRun2.RunNum);
			Assert.AreEqual(1,rig.Fake.Runs.Count,"One run for one click.");
		}

		[TestMethod]
		public void Refused403_IsShownAsTheApisRefusal() {
			using Rig rig=new Rig(actionSetup:x => x.UsersWithoutPermission.Add(UserNum));
			ApiException apiException=Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.RunRepeatingCharges(false,"k1"));
			StringAssert.StartsWith(BillingChargesClient.GetFailureMessage(apiException,BillingChargeTool.RepeatingCharges,Address),"The OpenPMS API refused");
		}

		[TestMethod]
		public void IdempotencyKeys_DifferPerClickAndPerCards() {
			DateTimeOffset dateTimeClick=new DateTimeOffset(2026,12,12,9,0,0,TimeSpan.Zero);
			string key=BillingChargesClient.MakeIdempotencyKey("RecurringCharges","1,2",dateTimeClick);
			StringAssert.StartsWith(key,"opms-billing-recurringcharges-");
			Assert.AreEqual(key,BillingChargesClient.MakeIdempotencyKey("RecurringCharges","1,2",dateTimeClick));
			Assert.AreNotEqual(key,BillingChargesClient.MakeIdempotencyKey("RecurringCharges","1,3",dateTimeClick));
			Assert.AreNotEqual(key,BillingChargesClient.MakeIdempotencyKey("RecurringCharges","1,2",dateTimeClick.AddSeconds(1)));
		}
		#endregion Repeating charges

		#region Recurring charges
		[TestMethod]
		public void DueList_AsksForTheClinicsAndInactive_AndKeepsOneRowPerCard() {
			using Rig rig=new Rig();
			rig.Fake.ListDue.Add(Due(1,101,clinicNum:1));
			rig.Fake.ListDue.Add(Due(2,102,clinicNum:2,isActive:false));
			rig.Fake.ListDue.Add(Due(3,103,clinicNum:3));
			List<WorkflowRecurringChargeDue> listDue=rig.Client.ListDueRecurringCharges(new List<long> { 2,1,2 },true);
			CollectionAssert.AreEquivalent(new long[] { 1,2 },listDue.Select(x => x.CreditCardNum).ToList());
			string call=rig.Fake.ListCalls.Single();
			StringAssert.Contains(call,"ClinicNums=1,2");
			StringAssert.Contains(call,"IncludeInactive=true");
			List<WorkflowRecurringChargeDue> listAll=rig.Client.ListDueRecurringCharges(null,false);
			CollectionAssert.AreEquivalent(new long[] { 1,3 },listAll.Select(x => x.CreditCardNum).ToList(),"Without clinics: all the user may see.");
		}

		[TestMethod]
		public void DueList_FollowsNextUntilTheEnd_NeverCutShort() {
			using Rig rig=new Rig(actionSetup:x => x.DuePageSize=2);
			for(int i=1;i<=7;i++) {
				rig.Fake.ListDue.Add(Due(100+i,200+i,clinicNum:i%2));
			}
			List<WorkflowRecurringChargeDue> listDue=rig.Client.ListDueRecurringCharges(new List<long> { 0,1 },true);
			CollectionAssert.AreEqual(Enumerable.Range(101,7).Select(x => (long)x).ToList(),listDue.Select(x => x.CreditCardNum).ToList(),
				"Every page, in the API's order.");
			Assert.AreEqual(4,rig.Fake.CountCalls("GET /api/v1/workflow/billingcharges/DueRecurringCharges"));
			Assert.IsTrue(rig.Fake.ListCalls.Skip(1).All(x => x.Contains("ClinicNums=0,1") && x.Contains("Cursor=c")),
				"The later pages are the Next links, the clinics kept.");
		}

		[TestMethod]
		public void NextLink_ElsewhereOrOdd_IsRefused() {
			CollectionAssert.AreEqual(new[] { "IncludeInactive=true","Cursor=c4" },BillingChargesClient.GetNextQuery(
				"/api/v1/workflow/billingcharges/DueRecurringCharges?IncludeInactive=true&Cursor=c4",ApiOperations.ListDueRecurringCharges)
				.Select(x => x.Key+"="+x.Value).ToList());
			Assert.ThrowsExactly<ApiException>(() => BillingChargesClient.GetNextQuery("/api/v1/patients?Cursor=c4",ApiOperations.ListDueRecurringCharges));
			Assert.ThrowsExactly<ApiException>(() => BillingChargesClient.GetNextQuery("/api/v1/workflow/billingcharges/DueRecurringCharges?a.b=1",
				ApiOperations.ListDueRecurringCharges));
		}

		[TestMethod]
		public void Bold_OpenDentalsRule_AndInDoubtApart() {
			WorkflowRecurringChargeDue due=Due(1,101);//Balance 75, repeating 75.
			Assert.AreEqual(RecurringChargeBold.None,RecurringChargeList.GetBold(due));
			due.FamBal=100m;
			Assert.AreEqual(RecurringChargeBold.RepeatAndCharge,RecurringChargeList.GetBold(due),"More due than the repeating amount.");
			due.FamBal=-20m;
			due.PayPlanDue=30m;
			Assert.AreEqual(RecurringChargeBold.TotalAndCharge,RecurringChargeList.GetBold(due),"A negative balance counts as zero: 30 less 75.");
			due.CanChargeWhenNoBal=true;
			Assert.AreEqual(RecurringChargeBold.None,RecurringChargeList.GetBold(due),"Charged without a balance: not bold.");
			due.InDoubtRecurringChargeNum=5;
			Assert.AreEqual(RecurringChargeBold.None,RecurringChargeList.GetBold(due),"In doubt is marked apart from bold.");
		}

		[TestMethod]
		public void DueRows_NotesFiltersAndSend() {
			List<WorkflowRecurringChargeDue> listDue=new List<WorkflowRecurringChargeDue> {
				Due(1,101),Due(2,102,isActive:false),Due(3,103,inDoubtNum:900),Due(4,104,isUsable:false) };
			listDue[1].ChargeDate=new DateOnly(2026,11,1);
			List<RecurringChargeRow> listRows=RecurringChargeList.GetRows(listDue,x => x==101 ? "Sample, Alex" : "",x => "");
			Assert.AreEqual("Sample, Alex",listRows[0].PatName);
			Assert.AreEqual("",listRows[0].Note);
			Assert.AreEqual(RecurringChargeList.NoteInDoubt,listRows[2].Note);
			Assert.AreEqual(RecurringChargeList.NoteNotUsable,listRows[3].Note);
			Assert.IsFalse(RecurringChargeList.IsShown(listDue[1],false,DateTime.MinValue),"Inactive only with Show Inactive Charges.");
			Assert.IsFalse(RecurringChargeList.IsShown(listDue[1],true,new DateTime(2026,11,15)),"Before the date filter.");
			Assert.IsTrue(RecurringChargeList.IsShown(listDue[0],false,new DateTime(2026,11,15)));
			RecurringChargeSend recurringChargeSend=RecurringChargeList.GetSend(listRows);
			CollectionAssert.AreEqual(new long[] { 1 },recurringChargeSend.ListToCharge.Select(x => x.Due.CreditCardNum).ToList());
			CollectionAssert.AreEqual(new long[] { 2 },recurringChargeSend.ListInactive.Select(x => x.Due.CreditCardNum).ToList());
			CollectionAssert.AreEqual(new long[] { 3 },recurringChargeSend.ListInDoubt.Select(x => x.Due.CreditCardNum).ToList());
			CollectionAssert.AreEqual(new long[] { 4 },recurringChargeSend.ListNotUsable.Select(x => x.Due.CreditCardNum).ToList());
			string prompt=RecurringChargeList.GetInDoubtPrompt(listRows[2]);
			StringAssert.Contains(prompt,"ending 4242");
			StringAssert.Contains(prompt,"RC900-");
			Assert.AreEqual("1 in doubt (highlighted): Send asks about them. 1 not set up in the OpenPMS API.",RecurringChargeList.GetListNotice(listRows));
			Assert.AreEqual("",RecurringChargeList.GetListNotice(listRows.Take(2)));
			Assert.AreEqual("",RecurringChargeList.GetNotUsableText(0));
			StringAssert.StartsWith(RecurringChargeList.GetNotUsableText(1),"1 card(s) were not sent");
		}

		[TestMethod]
		public void RecurringCharges_SentStoppedAndDone() {
			using Rig rig=new Rig();
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.RunRecurringCharges(new List<long>(),null,"k0"));
			WorkflowBillingChargeRun workflowBillingChargeRun=rig.Client.RunRecurringCharges(new List<long> { 11,12,11 },true,"k1");
			using(JsonDocument jsonDocument=JsonDocument.Parse(rig.Fake.ListBodies.Single())) {
				CollectionAssert.AreEqual(new long[] { 11,12 },jsonDocument.RootElement.GetProperty("CreditCardNums").EnumerateArray().Select(x => x.GetInt64())
					.ToList(),"Each card once; saved tokens only, never a card number.");
				Assert.IsTrue(jsonDocument.RootElement.GetProperty("ForceDuplicates").GetBoolean());
			}
			rig.Fake.Advance(workflowBillingChargeRun.RunNum,1,x => { x.Charged=1; });
			rig.Client.CancelRun(workflowBillingChargeRun.RunNum);
			WorkflowBillingChargeRun workflowBillingChargeRunRead=rig.Client.GetRun(workflowBillingChargeRun.RunNum);
			Assert.AreEqual(BillingChargeRuns.StateCancelled,workflowBillingChargeRunRead.State);
			Assert.IsTrue(BillingChargeRuns.IsEnded(workflowBillingChargeRunRead));
			StringAssert.StartsWith(BillingChargeRuns.GetRecurringChargesDoneText(workflowBillingChargeRunRead),"Charging stopped.");
			Assert.AreEqual((1,0,0),BillingChargeRuns.GetRecurringCounts(workflowBillingChargeRunRead));
			Assert.AreEqual(1,rig.Fake.CountCalls("POST /api/v1/workflow/runs/"+workflowBillingChargeRun.RunNum+"/Cancel"));
		}

		[TestMethod]
		public void RecurringCharges_DoneText_HasTheInDoubtAndFailEmailCounts() {
			WorkflowBillingChargeRun workflowBillingChargeRun=new WorkflowBillingChargeRun { State=BillingChargeRuns.StatePartlySucceeded,Total=5,Done=5,
				Charged=2,Declined=1,Failed=1,InDoubt=1,FailEmailsSent=2,FailEmailsNotSent=0,Message="Line one\nLine two" };
			string doneText=BillingChargeRuns.GetRecurringChargesDoneText(workflowBillingChargeRun);
			StringAssert.StartsWith(doneText,"Done charging cards.");
			StringAssert.Contains(doneText,"1 charge(s) may have reached the card processor");
			StringAssert.Contains(doneText,"Failure e-mails sent: 2\r\nFailure e-mails not sent: 0");
			StringAssert.Contains(doneText,"Line one\r\nLine two");
			Assert.AreEqual((2,2,1),BillingChargeRuns.GetRecurringCounts(workflowBillingChargeRun));
			Assert.AreEqual("",BillingChargeRuns.GetFailEmailSummary(new WorkflowBillingChargeRun()));
		}

		[TestMethod]
		public void InDoubt_SettledByAPerson_AndNeverTwice() {
			using Rig rig=new Rig();
			rig.Fake.ListDue.Add(Due(21,201,inDoubtNum:901));
			rig.Fake.ListDue.Add(Due(22,202,inDoubtNum:902));
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.ResolveRecurringChargeInDoubt(901,true," ","k0"),"Charged needs the transaction number.");
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.ResolveRecurringChargeInDoubt(901,true,new string('9',101),"k0"));
			WorkflowRecurringChargeAttempt attempt=rig.Client.ResolveRecurringChargeInDoubt(901,true,"TX-0001","k1");
			Assert.AreEqual(901,attempt.RecurringChargeNum);
			using(JsonDocument jsonDocument=JsonDocument.Parse(rig.Fake.ListBodies.Last())) {
				Assert.AreEqual("Charged",jsonDocument.RootElement.GetProperty("Outcome").GetString());
				Assert.AreEqual("TX-0001",jsonDocument.RootElement.GetProperty("TransactionId").GetString());
			}
			rig.Client.ResolveRecurringChargeInDoubt(902,false,null,"k2");
			using(JsonDocument jsonDocument=JsonDocument.Parse(rig.Fake.ListBodies.Last())) {
				Assert.AreEqual("NotCharged",jsonDocument.RootElement.GetProperty("Outcome").GetString());
				Assert.IsFalse(jsonDocument.RootElement.TryGetProperty("TransactionId",out JsonElement transactionId)
					&& transactionId.ValueKind!=JsonValueKind.Null,"No transaction number when it was not charged.");
			}
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.ResolveRecurringChargeInDoubt(902,false,null,"k3"));
			Assert.AreEqual(BillingChargesClient.CodeNotInDoubt,apiException.Code);
			List<WorkflowRecurringChargeDue> listDue=rig.Client.ListDueRecurringCharges(null,true);
			CollectionAssert.AreEqual(new long[] { 22 },listDue.Select(x => x.CreditCardNum).ToList(),"Not charged: due again, no longer in doubt.");
			Assert.IsNull(listDue[0].InDoubtRecurringChargeNum);
		}
		#endregion Recurring charges

		#region Family Balancer
		[TestMethod]
		public void FamilyBalancer_RequestsFromTheWindowsOptions() {
			WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest=FamilyBalancerRuns.MakeIncomeTransfer(true,0,new DateTime(2026,12,10),
				new DateTime(2026,12,11),true,new DateTime(2026,11,28),null);
			Assert.AreEqual(BillingChargeRuns.ToolIncomeTransferRigorous,workflowFamilyBalancerRequest.Tool);
			Assert.IsNull(workflowFamilyBalancerRequest.PatNum,"Every family.");
			Assert.AreEqual(new DateOnly(2026,11,28),workflowFamilyBalancerRequest.DateChangedSince);
			Assert.AreEqual(true,workflowFamilyBalancerRequest.DeleteTransfers);
			WorkflowFamilyBalancerRequest workflowFamilyBalancerRequestOne=FamilyBalancerRuns.MakeIncomeTransfer(false,4001,new DateTime(2026,12,10),
				new DateTime(2026,12,11),false,new DateTime(2026,11,28),null);
			Assert.AreEqual(BillingChargeRuns.ToolIncomeTransferFifo,workflowFamilyBalancerRequestOne.Tool);
			Assert.AreEqual(4001,workflowFamilyBalancerRequestOne.PatNum);
			Assert.IsNull(workflowFamilyBalancerRequestOne.DateChangedSince,"One family: no changed-since date.");
			DateTime dateToday=new DateTime(2026,12,12);
			Assert.AreEqual("",FamilyBalancerRuns.Check(workflowFamilyBalancerRequest,dateToday));
			Assert.AreNotEqual("",FamilyBalancerRuns.Check(FamilyBalancerRuns.MakeIncomeTransfer(true,0,dateToday.AddDays(1),dateToday,false,null,null),
				dateToday),"No transfer date after today.");
			Assert.AreEqual("Select a valid Pay Type.",FamilyBalancerRuns.Check(FamilyBalancerRuns.MakeOverpay(0,dateToday,0,null),dateToday));
			Assert.AreEqual("",FamilyBalancerRuns.Check(FamilyBalancerRuns.MakeOverpay(0,dateToday,55,null),dateToday));
			Assert.AreEqual("",FamilyBalancerRuns.Check(FamilyBalancerRuns.MakeRecreate(0,dateToday,false,null),dateToday));
			Assert.AreEqual("Start Rigorous",FamilyBalancerRuns.GetButtonText("Rigorous",false));
			Assert.AreEqual("Stop Rigorous",FamilyBalancerRuns.GetButtonText("Rigorous",true));
		}

		///<summary>Server 1.0.0 deletes every payment without a type as a transfer, also one of 100 with its splits. Such a run is not asked for; without Delete All Transfers nothing is deleted, and it runs.</summary>
		[TestMethod]
		public void FamilyBalancer_DeleteAllTransfers_NotByAnApiThatDoesNotLookAtTheAmounts() {
			using Rig rig=new Rig(actionSetup:x => x.IsTransfersChecked=false);
			DateTime dateToday=DateTime.Today;
			foreach(WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest in new[] { FamilyBalancerRuns.MakeIncomeTransfer(true,0,dateToday,dateToday,true,null,null),
				FamilyBalancerRuns.MakeIncomeTransfer(false,4001,dateToday,dateToday,true,null,null),FamilyBalancerRuns.MakeRecreate(0,dateToday,true,null) })
			{
				string message=Assert.ThrowsExactly<BillingChargesNotServedException>(() => rig.Client.RunFamilyBalancer(workflowFamilyBalancerRequest,"k1")).Message;
				StringAssert.Contains(message,"payments that have an amount and no payment type");
				Assert.ThrowsExactly<BillingChargesNotServedException>(() => rig.Client.PreviewFamilyBalancer(workflowFamilyBalancerRequest));
			}
			Assert.AreEqual(0,rig.CountBillingRequests());
			rig.Client.RunFamilyBalancer(FamilyBalancerRuns.MakeRecreate(0,dateToday,false,null),"k2");
			Assert.AreEqual(1,rig.CountBillingRequests());
			//The run that starts by itself asks nobody.
			SystemCapabilities systemCapabilities=new SystemCapabilities();
			Assert.AreNotEqual("",FamilyBalancerRuns.GetProblemOfSetting(true,systemCapabilities));
			Assert.AreNotEqual("",FamilyBalancerRuns.GetProblemOfSetting(true,null));
			Assert.AreEqual("",FamilyBalancerRuns.GetProblemOfSetting(false,systemCapabilities));
			new FakeBillingChargesApi().AddToCapabilities(systemCapabilities);
			Assert.AreEqual("",FamilyBalancerRuns.GetProblemOfSetting(true,systemCapabilities));
		}

		[TestMethod]
		public void FamilyBalancer_DeleteAllTransfers_StaffReadFirstHowMany() {
			using Rig rig=new Rig();
			WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest=FamilyBalancerRuns.MakeIncomeTransfer(true,4001,DateTime.Today,DateTime.Today,true,null,null);
			FamilyBalancerPreview familyBalancerPreview=rig.Client.PreviewFamilyBalancer(workflowFamilyBalancerRequest);
			Assert.AreEqual((214,3),(familyBalancerPreview.CountToDelete,familyBalancerPreview.CountKept));
			using(JsonDocument jsonDocument=JsonDocument.Parse(rig.Fake.ListBodies.Single())) {
				Assert.IsTrue(jsonDocument.RootElement.GetProperty("PreviewOnly").GetBoolean());
				Assert.IsTrue(jsonDocument.RootElement.GetProperty("DeleteTransfers").GetBoolean());
				Assert.AreEqual(4001,jsonDocument.RootElement.GetProperty("PatNum").GetInt64());
			}
			Assert.AreEqual(0,rig.Fake.Runs.Count,"Nothing is run by it.");
			rig.Client.RunFamilyBalancer(workflowFamilyBalancerRequest,"k1");
			Assert.IsFalse(rig.Fake.ListBodies.Last().Contains("PreviewOnly",StringComparison.Ordinal));
			string question=FamilyBalancerRuns.GetDeleteQuestion(familyBalancerPreview);
			StringAssert.StartsWith(question,"214 income transfers will be deleted, whatever their date.\r\n\r\n3 payments without a payment type stay.");
			StringAssert.Contains(question,"Please look at them: in Database Maintenance, the check PaymentIncomeTransferIssues lists such payments.");
			StringAssert.EndsWith(question,"\r\n\r\nContinue?");
			Assert.AreEqual("1 income transfer will be deleted, whatever its date.\r\n\r\nContinue?",FamilyBalancerRuns.GetDeleteQuestion(new FamilyBalancerPreview(1,0)));
			StringAssert.StartsWith(FamilyBalancerRuns.GetDeleteQuestion(new FamilyBalancerPreview(0,1)),"There are no income transfers to delete.\r\n\r\n1 payment without a payment type stays.");
		}

		///<summary>An answer without the numbers, as of a run that was started in place of a look: nothing goes on from it.</summary>
		[TestMethod]
		public void FamilyBalancer_AnAnswerWithoutTheNumbers_IsNone() {
			foreach(string answer in new[] { "{}","{\"TransfersToDelete\":214}","{\"TransfersToDelete\":-1,\"PaymentsKept\":0}","{\"TransfersToDelete\":\"2\",\"PaymentsKept\":0}" }) {
				using Rig rig=new Rig(actionSetup:x => x.PreviewAnswer=answer);
				Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(
					() => rig.Client.PreviewFamilyBalancer(FamilyBalancerRuns.MakeRecreate(0,DateTime.Today,true,null))).Code,answer);
			}
		}

		[TestMethod]
		public void FamilyBalancer_RunsShowsItsOutputAndStops() {
			using Rig rig=new Rig();
			WorkflowBillingChargeRun workflowBillingChargeRun=rig.Client.RunFamilyBalancer(FamilyBalancerRuns.MakeOverpay(0,DateTime.Today,55,null),"k1");
			using(JsonDocument jsonDocument=JsonDocument.Parse(rig.Fake.ListBodies.Single())) {
				Assert.AreEqual(BillingChargeRuns.ToolInsuranceOverpayments,jsonDocument.RootElement.GetProperty("Tool").GetString());
				Assert.AreEqual(55,jsonDocument.RootElement.GetProperty("PayTypeDefNum").GetInt64());
			}
			rig.Fake.Advance(workflowBillingChargeRun.RunNum,2,x => { x.PaymentsMade=3; x.Output=new List<string> { "Guarantor 10: 1 transfer","Guarantor 11: none" }; });
			WorkflowBillingChargeRun workflowBillingChargeRunRead=rig.Client.GetRun(workflowBillingChargeRun.RunNum);
			List<string> listLines=BillingChargeRuns.GetNewOutputLines(workflowBillingChargeRunRead,0);
			CollectionAssert.AreEqual(new[] { "Guarantor 10: 1 transfer","Guarantor 11: none" },listLines);
			Assert.AreEqual(0,BillingChargeRuns.GetNewOutputLines(workflowBillingChargeRunRead,2).Count,"Lines shown are not shown again.");
			Assert.AreEqual(2,BillingChargeRuns.GetNewOutputLines(workflowBillingChargeRunRead,5).Count,"A shorter list is shown whole.");
			rig.Client.CancelRun(workflowBillingChargeRun.RunNum);
			workflowBillingChargeRunRead=rig.Client.GetRun(workflowBillingChargeRun.RunNum);
			StringAssert.StartsWith(BillingChargeRuns.GetProgressText(workflowBillingChargeRunRead,"families"),"Stopped in the OpenPMS API after 2 of 3");
		}
		#endregion Family Balancer

		#region Dynamic payment plans
		[TestMethod]
		public void DynamicPayPlan_ChargesIssued_OrNotAnOpenDynamicPlan() {
			using Rig rig=new Rig(actionSetup:x => x.PayPlanNumsOpenDynamic.Add(31));
			OpenPmsDentalBusiness.Api.PayPlan payPlan=rig.Client.IssueDynamicPayPlanCharges(31,"k1");
			Assert.AreEqual(31,payPlan.PayPlanNum);
			Assert.AreEqual(1,rig.Fake.CountCalls("POST /api/v1/payplans/31/IssueCharges"));
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.IssueDynamicPayPlanCharges(32,"k2"));
			Assert.AreEqual(BillingChargesClient.CodeNotOpenDynamic,apiException.Code);
			StringAssert.Contains(BillingChargesClient.GetFailureMessage(apiException,BillingChargeTool.PayPlanCharges,Address),"not an open dynamic");
		}
		#endregion Dynamic payment plans

		#region Credentials
		private static ProgramProperty Prop(string desc,long clinicNum,string value) {
			return new ProgramProperty { ProgramNum=20,PropertyDesc=desc,ClinicNum=clinicNum,PropertyValue=value };
		}

		[TestMethod]
		public void Credentials_OnlyWhatChangedIsSent_AndABlankClears() {
			List<ProgramProperty> listBefore=new List<ProgramProperty> {
				Prop(PayConnect.ProgramProperties.ApiKey,0,"key-1"),Prop(PayConnect.ProgramProperties.ApiSecret,0,"secret-0"),
				Prop(PayConnect.ProgramProperties.ApiSecret,3,"secret-3"),Prop(PayConnect.ProgramProperties.ApiKey,3,"ignored: practice only"),
				Prop("PaymentType",0,"12") };
			List<ProgramProperty> listAfter=new List<ProgramProperty> {
				Prop(PayConnect.ProgramProperties.ApiKey,0,"key-1"),Prop(PayConnect.ProgramProperties.ApiSecret,0,"secret-0b"),
				Prop(PayConnect.ProgramProperties.ApiSecret,3,""),Prop(PayConnect.ProgramProperties.ApiSecret,4,"secret-4"),Prop("PaymentType",0,"13") };
			List<BillingCredentialChange> listChanges=BillingCredentials.GetChanges(BillingCredentials.Read(ProgramName.PayConnect,listBefore),
				BillingCredentials.Read(ProgramName.PayConnect,listAfter));
			CollectionAssert.AreEqual(new long[] { 0,3,4 },listChanges.Select(x => x.ClinicNum).ToList());
			Assert.AreEqual("secret-0b",listChanges[0].DictValues["Secret"]);
			Assert.IsFalse(listChanges[0].DictValues.ContainsKey("ApiKey"),"An unchanged key is not sent.");
			Assert.IsNull(listChanges[1].DictValues["Secret"],"Made blank: cleared, the clinic uses the default.");
			Assert.AreEqual("secret-4",listChanges[2].DictValues["Secret"]);
			Assert.AreEqual(0,BillingCredentials.GetChanges(BillingCredentials.Read(ProgramName.PayConnect,listAfter),
				BillingCredentials.Read(ProgramName.PayConnect,listAfter)).Count,"Nothing changed: nothing sent.");
			Assert.AreEqual(0,BillingCredentials.GetCredentials(ProgramName.PaySimple).Count,"PaySimple's credentials are OS-VENDOR's.");
			CollectionAssert.AreEqual(new[] { "XWebID","AuthKey","TerminalID" },BillingCredentials.GetCredentials(ProgramName.Xcharge).Select(x => x.Name).ToList());
			CollectionAssert.AreEqual(new[] { "AppId","AppKey" },BillingCredentials.GetCredentials(ProgramName.MeetInTheCloud).Select(x => x.Name).ToList());
		}

		[TestMethod]
		public void Credentials_UnreadableValue_IsNeverSent() {
			List<ProgramProperty> listBefore=new List<ProgramProperty> { Prop(ProgramProperties.PropertyDescs.EdgeExpress.AuthKey,0,"odv2e$opaque") };
			List<ProgramProperty> listAfter=new List<ProgramProperty> { Prop(ProgramProperties.PropertyDescs.EdgeExpress.AuthKey,0,"odv2e$opaque2") };
			Assert.AreEqual(0,BillingCredentials.GetChanges(BillingCredentials.Read(ProgramName.EdgeExpress,listBefore),
				BillingCredentials.Read(ProgramName.EdgeExpress,listAfter)).Count);
		}

		///<summary>A saved credential that can't be read here: its box is blank, so a Save stores a blank. That is neither "unchanged" without a word nor a reason to clear the API's copy.</summary>
		[TestMethod]
		public void Credentials_NotKnown_AreNeitherClearedNorPassedOverInSilence() {
			const string UNREADABLE="odv2e$opaque";
			string secret=PayConnect.ProgramProperties.ApiSecret;
			Dictionary<(long clinicNum,string name),string?> Read(params ProgramProperty[] arrayProperties) {
				return BillingCredentials.Read(ProgramName.PayConnect,arrayProperties);
			}
			Dictionary<(long clinicNum,string name),string?> dictUnreadable=Read(Prop(secret,3,UNREADABLE));
			//saved as the blank that its box showed
			Assert.AreEqual(0,BillingCredentials.GetChanges(dictUnreadable,Read(Prop(secret,3,""))).Count,"Not sent as empty.");
			CollectionAssert.AreEqual(new[] { (3L,"Secret") },BillingCredentials.GetNotKnown(dictUnreadable,Read(Prop(secret,3,""))));
			//its row is gone
			CollectionAssert.AreEqual(new[] { (3L,"Secret") },BillingCredentials.GetNotKnown(dictUnreadable,Read()));
			//known before, and not told after
			Assert.AreEqual(0,BillingCredentials.GetChanges(Read(Prop(secret,3,"secret-3")),dictUnreadable).Count,"Not cleared.");
			CollectionAssert.AreEqual(new[] { (3L,"Secret") },BillingCredentials.GetNotKnown(Read(Prop(secret,3,"secret-3")),dictUnreadable));
			//a new one was typed: sent
			BillingCredentialChange billingCredentialChange=BillingCredentials.GetChanges(dictUnreadable,Read(Prop(secret,3,"secret-3b"))).Single();
			Assert.AreEqual("secret-3b",billingCredentialChange.DictValues["Secret"]);
			Assert.AreEqual(0,BillingCredentials.GetNotKnown(dictUnreadable,Read(Prop(secret,3,"secret-3b"))).Count);
			//left alone: nothing to say
			Assert.AreEqual(0,BillingCredentials.GetNotKnown(dictUnreadable,dictUnreadable).Count);
			Assert.AreEqual(0,BillingCredentials.GetNotKnown(Read(Prop(secret,3,"")),Read(Prop(secret,3,""))).Count);
			string text=BillingCredentials.GetNotKnownText(new[] { (0L,"ApiKey"),(3L,"Secret") },x => x==0 ? "Headquarters" : "North");
			StringAssert.Contains(text,"not sent to the OpenPMS API: API Key (Headquarters), API Secret (North).");
			StringAssert.Contains(text,"type them here again and Save");
			StringAssert.Contains(BillingCredentials.GetNotKnownText(new[] { (0L,"Secret") },x => ""),": API Secret.\r\n");
		}

		[TestMethod]
		public void Credentials_SentAndTested_ThroughTheApi() {
			using Rig rig=new Rig(actionSetup:x => x.ProgramNumsTestNotOffered.Add(21));
			SystemCapabilities systemCapabilities=rig.Session.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			Assert.IsTrue(BillingCredentials.IsSendServed(systemCapabilities));
			Assert.IsTrue(BillingCredentials.IsTestServed(systemCapabilities));
			BillingCredentialChange billingCredentialChange=new BillingCredentialChange(3);
			billingCredentialChange.DictValues["Secret"]=null;
			billingCredentialChange.DictValues["ApiKey"]="key-2";
			BillingCredentials.Send(rig.Session,20,billingCredentialChange);
			(long programNum,long clinicNum,string valuesJson)=rig.Fake.ListCredentialsSet.Single();
			Assert.AreEqual(20,programNum);
			Assert.AreEqual(3,clinicNum);
			using(JsonDocument jsonDocument=JsonDocument.Parse(valuesJson)) {
				Assert.AreEqual(JsonValueKind.Null,jsonDocument.RootElement.GetProperty("Secret").ValueKind,"A cleared credential goes as null.");
				Assert.AreEqual("key-2",jsonDocument.RootElement.GetProperty("ApiKey").GetString());
			}
			SystemProgramLinkTest systemProgramLinkTest=BillingCredentials.Test(rig.Session,20,0,new Dictionary<string,string> { { "ApiKey","key-2" },{ "Secret","" } });
			Assert.AreEqual("The OpenPMS API's test passed. Connected.",BillingCredentials.GetTestText(systemProgramLinkTest));
			StringAssert.Contains(rig.Fake.ListBodies.Last(),"key-2");
			Assert.IsFalse(rig.Fake.ListBodies.Last().Contains("\"Secret\""),"A blank typed value is not sent for the test.");
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => BillingCredentials.Test(rig.Session,21,0,new Dictionary<string,string>()));
			Assert.AreEqual(BillingCredentials.CodeTestNotOffered,apiException.Code);
			StringAssert.Contains(BillingCredentials.GetNotSentText("the OpenPMS API is not answering."),"saved in Open PMS");
		}

		[TestMethod]
		public void Credentials_NotSent_WithoutRecurringChargesOrTheOperation() {
			using Rig rig=new Rig(actionSetup:x => x.Features.Remove(BillingChargesClient.FeatureRecurringCharges));
			SystemCapabilities systemCapabilities=rig.Session.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			Assert.IsFalse(BillingCredentials.IsSendServed(systemCapabilities));
			using Rig rig2=new Rig(actionSetup:x => x.IsProgramLinksServed=false);
			systemCapabilities=rig2.Session.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			Assert.IsFalse(BillingCredentials.IsSendServed(systemCapabilities));
			Assert.IsFalse(BillingCredentials.IsTestServed(systemCapabilities));
			Assert.IsTrue(BillingCredentials.IsTestOffered(ProgramName.PayConnect));
			Assert.IsFalse(BillingCredentials.IsTestOffered(ProgramName.EdgeExpress),"The program has no EdgeExpress test.");
		}
		#endregion Credentials

		#region ERA posting and the removed vendor job host
		[TestMethod]
		public void GetReports_WithEraPostingListed_LeavesTheErasToTheApi() {
			foreach(bool isEraPostingListed in new[] { true,false }) {
				using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
				FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi();
				fakeApiServer.Clearinghouse=fakeClearinghouseApi;
				FakeBillingChargesApi fakeBillingChargesApi=new FakeBillingChargesApi();
				if(!isEraPostingListed) {
					fakeBillingChargesApi.Features.Remove(BillingChargesClient.FeatureEraPosting);
				}
				fakeApiServer.Billing=fakeBillingChargesApi;
				using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
				ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				ClearinghouseApiClient clearinghouseApiClient=new ClearinghouseApiClient(() => apiSession);
				foreach((long reportNum,string type,string id,string set) in new[] { (1L,"Ack999","FA","999"),(2L,"Remittance835","HP","835") }) {
					string x12=FakeClearinghouseApi.MakeInterchange(id,set,(int)reportNum);
					fakeClearinghouseApi.ListReports.Add(new ClearinghouseReport { ReportNum=reportNum,Type=type,State="Waiting",DateTimeAvailable=DateTimeOffset.UtcNow,
						Bytes=x12.Length });
					fakeClearinghouseApi.DictReportX12[reportNum]=x12;
				}
				List<long> listImported=new List<long>();
				Assert.AreEqual("",OpenPmsApiClearinghouse.RetrieveReports(clearinghouseApiClient,null,(x,x12) => listImported.Add(x.ReportNum)));
				if(isEraPostingListed) {
					CollectionAssert.AreEqual(new long[] { 1 },listImported,"The API imports, posts and acknowledges the ERA itself.");
					CollectionAssert.AreEqual(new long[] { 1 },fakeClearinghouseApi.ListAcks.Select(x => x.reportNum).ToList());
				}
				else {
					CollectionAssert.AreEqual(new long[] { 1,2 },listImported,"Without EraPosting the program imports the ERA as before.");
				}
			}
		}

		[TestMethod]
		public void VendorJobs_TheEdgeExpressReconcileJobIsTheApis() {
			//CATCHUP-PROG removed the vendor job host and its scheduler (owner, 2026-12-13), so no job class can come back to a practice computer.
			Assert.IsNull(typeof(Programs).Assembly.GetType("OpenPmsDentalBusiness.VendorDirect.VendorJobScheduler"),
				"The program's EdgeExpressReconcileJob and its scheduler are gone; the API's EdgeExpressReconcile job settles the pay page sessions.");
			Assert.IsFalse(typeof(Programs).Assembly.GetTypes().Any(x => x.Name.EndsWith("ReconcileJob",StringComparison.Ordinal)));
		}
		#endregion ERA posting and the removed vendor job host
	}
}

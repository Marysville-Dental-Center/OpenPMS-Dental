// PLAN-RECKON (docs/specs/payment-plans-reckoning.md): what the program sends to a server that works out the payment plans (PayPlanReckoning), what it makes of its answer, and that one of before gets none of it.
// Made-up numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.LedgerApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PayPlanReckoningTests {
		private const long PLAN=91;
		private LedgerApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServePayments();
			PayPlanReckoning.FuncIsServedOverride=() => true;
		}

		[TestCleanup]
		public void TestCleanup() {
			PayPlanReckoning.FuncIsServedOverride=null;
			_kit.Dispose();
		}

		///<summary>Two months of 60.00 and 40.00 for two providers; 150.00 of 200.00 are paid, all for the first. 50.00 of the second month are open, and 40.00 have to be moved to the second provider.</summary>
		private static JsonObject MakeStanding(decimal aboveCharged=0) {
			JsonObject charge(long num,long provNum,decimal paid,decimal left,decimal toMove) => new JsonObject { ["PayPlanChargeNum"]=num,["ProvNum"]=provNum,["ClinicNum"]=null,["Paid"]=paid,["Left"]=left,["InterestLeft"]=Math.Min(left,5),["ToMove"]=toMove };
			JsonObject installment(string date,bool isToCome,decimal paid,decimal left,params JsonNode[] charges) => new JsonObject { ["Date"]=date,["IsDownPayment"]=false,["IsToCome"]=isToCome,["Owed"]=paid+left,["OwedInterest"]=5,["Paid"]=paid,
				["InterestPaid"]=Math.Min(paid,5),["Left"]=left,["Charges"]=new JsonArray(charges) };
			return new JsonObject { ["PayPlanNum"]=PLAN,["DateAsOf"]="2027-01-01",["Due"]=50,["PaidAhead"]=0,["Prepaid"]=0,["Remaining"]=150,["OverdueSince"]="2026-12-01",["AboveCharged"]=aboveCharged,["ToMove"]=40,
				["Installments"]=new JsonArray(installment("2026-11-01",false,100,0,charge(931,1,60,0,0),charge(932,2,40,0,40)),installment("2026-12-01",false,50,50,charge(933,1,50,10,0),charge(934,2,0,40,0)),installment("2027-02-01",true,0,100)) };
		}

		private static B.PaySplit MakeSplit(double amt,long splitNum=0,long payPlanChargeNum=0) {
			return new B.PaySplit { SplitNum=splitNum,PatNum=5,SplitAmt=amt,ProvNum=1,PayPlanNum=PLAN,PayPlanChargeNum=payPlanChargeNum,PayPlanDebitType=B.PayPlanDebitTypes.Principal };
		}

		private static PaymentToSave MakePayment(params B.PaySplit[] arrayPaySplits) {
			return new PaymentToSave(new B.Payment { PatNum=5,PayDate=new DateTime(2027,1,1),PayType=61,PayAmt=arrayPaySplits.Sum(x => x.SplitAmt),CheckNum="",BankBranch="",PayNote="" },null,arrayPaySplits.ToList(),new List<B.PaySplit>());
		}

		[TestMethod]
		public void Standing_SaysWhatTheServerWorkedOut() {
			PayPlanStandingShown standing=PayPlanStandingShown.Of(System.Text.Json.JsonSerializer.Deserialize<PayPlanStanding>(MakeStanding(),ApiJson.Options)!);
			Assert.AreEqual(50m,standing.Due);
			Assert.AreEqual(new DateTime(2026,12,1),standing.DateOverdueSince);
			Assert.AreEqual(140m,standing.GetPrincipalPaid(),"150.00 less 5.00 of interest in each of the two");
			Assert.AreEqual(50m,standing.GetPaid(933));
			Assert.AreEqual(5m,standing.GetLeft(933,isInterest:true));
			Assert.AreEqual(5m,standing.GetLeft(933,isInterest:false));
			Assert.AreEqual(0m,standing.GetLeft(1,isInterest:false));
			Assert.IsTrue(standing.IsPaidInFull(new long[] { 931,932 }));
			Assert.IsFalse(standing.IsPaidInFull(new long[] { 933,934 }));
			Assert.IsFalse(standing.IsPaidInFull(new long[0]));
			Assert.AreEqual(40m,standing.ListToMove.Single().Amount);
			Assert.AreEqual(2,standing.ListToMove.Single().ProvNum);
		}

		///<summary>The window asks with its own splits. A new one names no charge, a stored one the one it was read with.</summary>
		[TestMethod]
		public void Preview_SendsTheSplitsOfTheScreen_AndWritesNothing() {
			_kit.Api.Serve(ApiOperations.SavePayment,call => new JsonObject { ["PayPlans"]=new JsonArray(MakeStanding(30)) });
			PayPlanStandingShown standing=PaymentSaves.PreviewPlans(MakePayment(MakeSplit(10,payPlanChargeNum:933),MakeSplit(20,splitNum:811,payPlanChargeNum:931))).Single();
			Assert.AreEqual(30m,standing.AboveCharged);
			JsonObject body=_kit.GetBody();
			Assert.IsTrue((bool)body["PreviewOnly"]!);
			Assert.IsFalse(body["Splits"]![0]!.AsObject().ContainsKey("PayPlanChargeNum"));
			Assert.AreEqual("Principal",(string?)body["Splits"]![0]!["PayPlanDebitType"],"The server enters the charge, but not the kind.");
			Assert.AreEqual(931L,(long)body["Splits"]![1]!["PayPlanChargeNum"]!);
			PaymentToSave paymentToSave=MakePayment(MakeSplit(10));
			paymentToSave.DictPlanOverpayments[PLAN]=false;
			paymentToSave.DictPlanOverpayments[90]=true;
			PaymentSaves.PreviewPlans(paymentToSave);
			AssertJson("{'PlanOverpayments':[{'PayPlanNum':90,'Becomes':'Principal'},{'PayPlanNum':91,'Becomes':'Prepayment'}]}",new JsonObject { ["PlanOverpayments"]=_kit.GetBody()["PlanOverpayments"]!.DeepClone() });
			//A stored payment is previewed without reading it first.
			B.Payment payment=paymentToSave.PaymentCur;
			payment.PayNum=700;
			PaymentSaves.PreviewPlans(new PaymentToSave(payment,payment.Clone(),paymentToSave.ListPaySplits,new List<B.PaySplit>()));
			Assert.AreEqual(700L,(long)_kit.GetBody()["PayNum"]!);
		}

		[TestMethod]
		public void AServerOfBefore_GetsTheChargeAsBefore_AndNoAnswer() {
			PayPlanReckoning.FuncIsServedOverride=() => false;
			PaymentSaves.Save(MakePayment(MakeSplit(10,payPlanChargeNum:933)),_kit.Yes);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(933L,(long)body["Splits"]![0]!["PayPlanChargeNum"]!);
			Assert.IsFalse(body.ContainsKey("PlanOverpayments"));
			Assert.IsFalse(body.ContainsKey("PreviewOnly"));
		}

		[TestMethod]
		public void Delete_AsksAboutAnInstallmentPaidInPart_OnlyWhereTheServerDoes() {
			List<B.PayPlanCharge> listPayPlanCharges=new List<B.PayPlanCharge> { new B.PayPlanCharge { PayPlanChargeNum=933,PayPlanNum=PLAN } };
			_kit.Api.Serve(ApiOperations.DeletePayPlanCharges,call => new JsonObject { ["Deleted"]=new JsonArray(933),["NotDeleted"]=new JsonArray() });
			_kit.Api.RefusalNext=ProceduresApiKit.Question("charge_partly_paid","$50.00 of this installment is paid. That money goes on to the next one. Delete it?");
			Assert.AreEqual(0,PayPlanSaves.DeleteCharges(listPayPlanCharges,_kit.Yes).Count);
			AssertJson("{'PayPlanChargeNums':[933],'Answers':{'charge_partly_paid':'Yes'}}",_kit.GetBody());
		}

		///<summary>First a preview, then the same with its Basis, so that nothing else is moved than what was shown.</summary>
		[TestMethod]
		public void MoveMoney_IsPreviewed_AndMadeAsItWasShown() {
			_kit.Api.Serve(ApiOperations.CreateIncomeTransfer,call => new JsonObject { ["Payment"]=null,["Splits"]=new JsonArray(new JsonObject { ["PatNum"]=5,["SplitAmt"]=-40,["ProvNum"]=1 },new JsonObject { ["PatNum"]=5,["SplitAmt"]=40,["ProvNum"]=2 }),
				["Warnings"]=new JsonArray(),["Errors"]=new JsonArray(),["Basis"]="b1" });
			IncomeTransferMade incomeTransferMade=PaymentSaves.PreviewPlanMove(5,PLAN,3);
			Assert.AreEqual(2,incomeTransferMade.Splits.Count);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("PayPlan",(string?)body["Logic"]);
			Assert.AreEqual(PLAN,(long)body["PayPlanNum"]!);
			Assert.IsTrue((bool)body["PreviewOnly"]!);
			PaymentSaves.MakePlanMove(new object(),5,PLAN,3,incomeTransferMade.Basis);
			body=_kit.GetBody();
			Assert.AreEqual("b1",(string?)body["Basis"]);
			Assert.IsFalse(body.ContainsKey("PreviewOnly"));
		}
	}
}

// PAYPLAN-PROJ (docs/specs/payplan-projection.md; docs/port-notes/PAYPLAN-PROJ.md): a dynamic payment plan's charges to come from the OpenPMS API
// (listProjectedPayPlanCharges), against the fake API (FakeBillingChargesApi): the charges read and made the plan's, combined with the charges in the
// database, the window's totals of those rows; the operation not listed, the API not answering, 404, a paged or bad answer each give the note and
// no charges to come; whether the window's terms are the saved ones; issueDynamicPayPlanCharges' 409 plan_busy and resolveRecurringChargeInDoubt's
// 409 no_payment_type and card_busy in staff words. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PayPlanProjectionTests {
		private const long UserNum=7;
		private const string Address="api.example.com";
		private const long PayPlanNum=41;

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public FakeBillingChargesApi Fake { get; }=new FakeBillingChargesApi();
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public BillingChargesClient Client { get; }

			public Rig(Action<FakeBillingChargesApi>? actionSetup=null) {
				Server=ApiTestKit.StartServer();
				actionSetup?.Invoke(Fake);
				Server.Billing=Fake;
				Transport=ApiTestKit.CreateTransport(Server.Address,new List<string>());
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new BillingChargesClient(() => Session,() => null,Address);
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		private static OpenPmsDentalBusiness.PayPlan MakePlan() {
			return new OpenPmsDentalBusiness.PayPlan { PayPlanNum=PayPlanNum,PatNum=101,Guarantor=100,IsDynamic=true };
		}

		private static ApiPayPlanCharge Projected(int year,int month,int day,decimal principal,decimal interest,string? linkType="Procedure") {
			return new ApiPayPlanCharge { PayPlanNum=PayPlanNum,PatNum=101,Guarantor=100,ChargeDate=new DateOnly(year,month,day),Principal=principal,
				Interest=interest,ProvNum=3,ClinicNum=2,ChargeType="Debit",FKey=900,LinkType=linkType,IsOffset=false,IsDownPayment=false,Note="" };
		}

		///<summary>A plan on the 2nd Tuesday of the month (the owner's "Charge them; bug fix"): the API's dates, which the program's own count missed.</summary>
		private static List<ApiPayPlanCharge> SecondTuesdays() {
			return new List<ApiPayPlanCharge> {
				Projected(2027,1,12,95.10m,4.90m),
				Projected(2027,2,9,96.05m,3.95m),
				Projected(2027,3,9,108.85m,1.15m),
			};
		}

		#region Read
		[TestMethod]
		public void Read_ChargesToCome_AreThePlansOwn_InTheApisDates() {
			using Rig rig=new Rig(x => x.ProjectedCharges[PayPlanNum]=SecondTuesdays());
			PayPlanProjection payPlanProjection=PayPlanProjections.Read(rig.Client,MakePlan());
			Assert.IsTrue(payPlanProjection.IsRead);
			Assert.AreEqual("",payPlanProjection.Note);
			CollectionAssert.AreEqual(new[] { new DateTime(2027,1,12),new DateTime(2027,2,9),new DateTime(2027,3,9) },
				payPlanProjection.ListCharges.Select(x => x.ChargeDate).ToList(),"Every period on the nth weekday, as the API's run charges them.");
			PayPlanCharge payPlanCharge=payPlanProjection.ListCharges[0];
			Assert.AreEqual(PayPlanNum,payPlanCharge.PayPlanNum);
			Assert.AreEqual(101,payPlanCharge.PatNum);
			Assert.AreEqual(100,payPlanCharge.Guarantor);
			Assert.AreEqual(0,payPlanCharge.PayPlanChargeNum,"Not stored: no PayPlanChargeNum.");
			Assert.AreEqual(95.10,payPlanCharge.Principal,0.0001);
			Assert.AreEqual(4.90,payPlanCharge.Interest,0.0001);
			Assert.AreEqual(PayPlanChargeType.Debit,payPlanCharge.ChargeType);
			Assert.AreEqual(PayPlanLinkType.Procedure,payPlanCharge.LinkType);
			Assert.AreEqual(900,payPlanCharge.FKey);
			Assert.AreEqual(3,payPlanCharge.ProvNum);
			Assert.AreEqual(2,payPlanCharge.ClinicNum);
			Assert.IsFalse(payPlanCharge.IsDownPayment);
			Assert.AreEqual(1,rig.Fake.CountCalls("GET /api/v1/payplancharges/Projected?PayPlanNum=41"));
		}

		[TestMethod]
		public void Read_NotListed_NothingAsked_AndTheNoteSaysSo() {
			using Rig rig=new Rig(x => { x.IsProjectionListed=false; x.ProjectedCharges[PayPlanNum]=SecondTuesdays(); });
			PayPlanProjection payPlanProjection=PayPlanProjections.Read(rig.Client,MakePlan());
			Assert.AreEqual(PayPlanProjectionState.NotServed,payPlanProjection.State);
			Assert.AreEqual(0,payPlanProjection.ListCharges.Count);
			StringAssert.Contains(payPlanProjection.Note,"does not show payment plan schedules yet");
			StringAssert.Contains(payPlanProjection.Note,Address);
			StringAssert.EndsWith(payPlanProjection.Note,"Only the charges already made are listed.");
			Assert.AreEqual(0,rig.Fake.CountCalls("GET /api/v1/payplancharges"),"Nothing is asked of an API that does not list the operation.");
		}

		[TestMethod]
		public void Read_NotFound_GivesTheNote() {
			using Rig rig=new Rig();
			PayPlanProjection payPlanProjection=PayPlanProjections.Read(rig.Client,MakePlan());
			Assert.AreEqual(PayPlanProjectionState.NotFound,payPlanProjection.State);
			Assert.AreEqual(0,payPlanProjection.ListCharges.Count);
			Assert.AreEqual("The charges to come cannot be shown: the OpenPMS API has no schedule for this plan. Only the charges already made are listed.",
				payPlanProjection.Note);
		}

		[TestMethod]
		public void Read_ApiNotAnswering_GivesTheNote() {
			BillingChargesClient billingChargesClient=new BillingChargesClient(
				() => throw new ApiUnavailableException("getCapabilities","The OpenPMS API is not answering."),() => null,Address);
			PayPlanProjection payPlanProjection=PayPlanProjections.Read(billingChargesClient,MakePlan());
			Assert.AreEqual(PayPlanProjectionState.Unavailable,payPlanProjection.State);
			Assert.AreEqual(0,payPlanProjection.ListCharges.Count);
			Assert.AreEqual("The charges to come cannot be shown right now: the OpenPMS API at api.example.com is not answering. Only the charges already "
				+"made are listed; reopen the plan when it is back.",payPlanProjection.Note);
		}

		[TestMethod]
		public void NoAddress_GivesTheNote() {
			PayPlanProjection payPlanProjection=PayPlanProjections.MakeNoAddress();
			Assert.AreEqual(PayPlanProjectionState.NoAddress,payPlanProjection.State);
			StringAssert.Contains(payPlanProjection.Note,"no OpenPMS API address");
		}

		[TestMethod]
		public void Read_PagedAnswer_IsRefusedWhole() {
			using Rig rig=new Rig(x => { x.ProjectedCharges[PayPlanNum]=SecondTuesdays(); x.ProjectedNext="/api/v1/payplancharges/Projected?PayPlanNum=41&Cursor=c2"; });
			PayPlanProjection payPlanProjection=PayPlanProjections.Read(rig.Client,MakePlan());
			Assert.AreEqual(PayPlanProjectionState.Failed,payPlanProjection.State);
			Assert.AreEqual(0,payPlanProjection.ListCharges.Count,"Never shown in part.");
			StringAssert.Contains(payPlanProjection.Note,"is in pages");
		}

		[TestMethod]
		public void Answer_BadCharges_AreRefusedWhole() {
			OpenPmsDentalBusiness.PayPlan payPlan=MakePlan();
			List<Action<ApiPayPlanCharge>> listBreaks=new List<Action<ApiPayPlanCharge>> {
				x => x.ChargeDate=null,
				x => x.ChargeDate=new DateOnly(1879,12,31),
				x => x.Principal=null,
				x => x.Interest=100000001m,
				x => x.ChargeType="Credit",
				x => x.LinkType="Something",
				x => x.LinkType="2",
				x => x.IsDownPayment=true,
				x => x.PayPlanNum=42,
			};
			foreach(Action<ApiPayPlanCharge> actionBreak in listBreaks) {
				List<ApiPayPlanCharge> listCharges=SecondTuesdays();
				actionBreak(listCharges[1]);
				PayPlanChargeList payPlanChargeList=new PayPlanChargeList { ServerDateTime=DateTimeOffset.UtcNow };
				payPlanChargeList.Items.AddRange(listCharges);
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => PayPlanProjections.ToPayPlanCharges(payPlanChargeList,payPlan));
				Assert.AreEqual("invalid_answer",apiException.Code);
				StringAssert.Contains(PayPlanProjections.FromException(apiException,Address).Note,"The charges to come cannot be shown right now: the OpenPMS API's schedule");
			}
			PayPlanChargeList payPlanChargeListLong=new PayPlanChargeList { ServerDateTime=DateTimeOffset.UtcNow };
			payPlanChargeListLong.Items.AddRange(Enumerable.Range(0,PayPlanProjections.MaxCharges+1).Select(x => Projected(2027,1,1,1m,0m)));
			Assert.ThrowsExactly<ApiException>(() => PayPlanProjections.ToPayPlanCharges(payPlanChargeListLong,payPlan));
			PayPlanChargeList payPlanChargeListNoLink=new PayPlanChargeList { ServerDateTime=DateTimeOffset.UtcNow };
			payPlanChargeListNoLink.Items.Add(Projected(2027,1,12,10m,0m,linkType:null));
			Assert.AreEqual(PayPlanLinkType.None,PayPlanProjections.ToPayPlanCharges(payPlanChargeListNoLink,payPlan)[0].LinkType);
		}
		#endregion Read

		#region The window's rows
		[TestMethod]
		public void Combine_TheChargesMadeAndToCome_AndTheTotals() {
			using Rig rig=new Rig(x => x.ProjectedCharges[PayPlanNum]=SecondTuesdays());
			List<PayPlanCharge> listChargesDb=new List<PayPlanCharge> {
				new PayPlanCharge { PayPlanChargeNum=1,PayPlanNum=PayPlanNum,ChargeDate=new DateTime(2026,11,10),Principal=50,Interest=0,IsDownPayment=true,
					ChargeType=PayPlanChargeType.Debit },
				new PayPlanCharge { PayPlanChargeNum=2,PayPlanNum=PayPlanNum,ChargeDate=new DateTime(2026,12,8),Principal=94.15,Interest=5.85,
					ChargeType=PayPlanChargeType.Debit },
			};
			PayPlanProjection payPlanProjection=PayPlanProjections.Read(rig.Client,MakePlan());
			List<PayPlanCharge> listCharges=PayPlanProjections.Combine(listChargesDb,payPlanProjection.ListCharges);
			Assert.AreEqual(5,listCharges.Count,"The down payment and the charge made from the database, the three to come from the API.");
			Assert.AreEqual(2,listCharges.Count(x => x.PayPlanChargeNum>0));
			Assert.AreEqual(444.15,listCharges.Sum(x => x.Principal),0.0001,"Principal: 50 + 94.15 + 95.10 + 96.05 + 108.85.");
			Assert.AreEqual(15.85,listCharges.Sum(x => x.Interest),0.0001,"The interest the window adds to Total Cost.");
			//A charge to come on the date of a charge already made is left out, as the program's own calculation did; the down payment's date does not count.
			List<PayPlanCharge> listToCome=new List<PayPlanCharge> {
				new PayPlanCharge { ChargeDate=new DateTime(2026,12,8),Principal=10 },
				new PayPlanCharge { ChargeDate=new DateTime(2026,11,10),Principal=10 },
			};
			List<PayPlanCharge> listCombined=PayPlanProjections.Combine(listChargesDb,listToCome);
			Assert.AreEqual(3,listCombined.Count);
			Assert.AreEqual(new DateTime(2026,11,10),listCombined[2].ChargeDate);
			Assert.AreEqual(2,PayPlanProjections.Combine(listChargesDb,new List<PayPlanCharge>()).Count,"Not read: only the charges in the database.");
		}

		[TestMethod]
		public void AreTermsSaved_OnlyTheSavedTerms() {
			PayPlanTerms payPlanTermsSaved=new PayPlanTerms { APR=12,DateFirstPayment=new DateTime(2026,12,8),Frequency=PayPlanFrequency.OrdinalWeekday,
				DynamicPayPlanTPOption=DynamicPayPlanTPOptions.AwaitComplete,DateInterestStart=DateTime.MinValue,PeriodPayment=100m,PrincipalAmount=1200.004,
				DownPayment=50 };
			PayPlanTerms MakeShown() {
				return new PayPlanTerms { APR=12,DateFirstPayment=new DateTime(2026,12,8),Frequency=PayPlanFrequency.OrdinalWeekday,
					DynamicPayPlanTPOption=DynamicPayPlanTPOptions.AwaitComplete,DateInterestStart=new DateTime(1,1,1),PeriodPayment=100.00m,PrincipalAmount=1200.00,
					DownPayment=50.00 };
			}
			Assert.IsTrue(PayPlanProjections.AreTermsSaved(MakeShown(),payPlanTermsSaved),"As the window shows them, to the cent.");
			List<Action<PayPlanTerms>> listChanges=new List<Action<PayPlanTerms>> {
				x => x.APR=11.5,
				x => x.DateFirstPayment=new DateTime(2026,12,9),
				x => x.Frequency=PayPlanFrequency.Monthly,
				x => x.DynamicPayPlanTPOption=DynamicPayPlanTPOptions.TreatAsComplete,
				x => x.DateInterestStart=new DateTime(2027,2,9),
				x => x.PeriodPayment=101m,
				x => x.PrincipalAmount=1250,
				x => x.DownPayment=0,
			};
			foreach(Action<PayPlanTerms> actionChange in listChanges) {
				PayPlanTerms payPlanTermsShown=MakeShown();
				actionChange(payPlanTermsShown);
				Assert.IsFalse(PayPlanProjections.AreTermsSaved(payPlanTermsShown,payPlanTermsSaved),"Changed and not saved: the program's preview.");
			}
		}
		#endregion The window's rows

		#region Answer codes
		[TestMethod]
		public void PlanBusy_IsToldToStaff() {
			using Rig rig=new Rig(x => { x.PayPlanNumsOpenDynamic.Add(PayPlanNum); x.PayPlanNumsBusy.Add(PayPlanNum); });
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.IssueDynamicPayPlanCharges(PayPlanNum,"k1"));
			Assert.AreEqual(409,apiException.Status);
			Assert.AreEqual(BillingChargesClient.CodePlanBusy,apiException.Code);
			Assert.AreEqual("This payment plan is being charged in the OpenPMS API right now, so its charges due were not issued now. Reopen the plan "
				+"shortly to see them.",BillingChargesClient.GetFailureMessage(apiException,BillingChargeTool.PayPlanCharges,Address));
		}

		[TestMethod]
		public void InDoubt_NoPaymentTypeAndCardBusy_ShowTheTitle() {
			const string titleNoPaymentType="No payment type is defined. Add one in Setup, Definitions, Payment Types, then resolve this charge again.";
			using Rig rig=new Rig(x => {
				x.ListDue.Add(new WorkflowRecurringChargeDue { CreditCardNum=1003,PatNum=103,Guarantor=103,ProgramNum=20,ChargeAmt=45m,TotalDue=45m,
					ChargeDate=new DateOnly(2026,12,8),InDoubtRecurringChargeNum=901,ProcessorUsable=true,CardLast4="4242" });
				x.ResolveConflictCode=BillingChargesClient.CodeNoPaymentType;
				x.ResolveConflictTitle=titleNoPaymentType;
			});
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.ResolveRecurringChargeInDoubt(901,true,"TX-0001","k1"));
			Assert.AreEqual(BillingChargesClient.CodeNoPaymentType,apiException.Code);
			Assert.AreEqual("The charge in doubt was not settled: "+titleNoPaymentType+" The charge stays in doubt and is asked about again at the next Send.",
				BillingChargesClient.GetFailureMessage(apiException,BillingChargeTool.RecurringCharges,Address));
			rig.Fake.ResolveConflictCode=BillingChargesClient.CodeCardBusy;
			rig.Fake.ResolveConflictTitle="A run in progress holds the card; try again after the run";
			apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.ResolveRecurringChargeInDoubt(901,false,null,"k2"));
			StringAssert.StartsWith(BillingChargesClient.GetFailureMessage(apiException,BillingChargeTool.RecurringCharges,Address),
				"The charge in doubt was not settled: A run in progress holds the card; try again after the run. The charge stays in doubt");
			//Neither list shows it to this user any more: only this operation's 404 says so.
			ApiException apiExceptionGone=new ApiException(ApiOperations.ResolveRecurringChargeInDoubt.OperationId,404,"not_found","","Not found");
			Assert.IsTrue(BillingChargesClient.IsNotInYourClinics(apiExceptionGone));
			StringAssert.StartsWith(BillingChargesClient.GetFailureMessage(apiExceptionGone,BillingChargeTool.RecurringCharges,Address),"This charge isn't in your clinics any more");
			ApiException apiExceptionOther=new ApiException(ApiOperations.GetBillingChargeRun.OperationId,404,"not_found","","Not found");
			Assert.IsFalse(BillingChargesClient.IsNotInYourClinics(apiExceptionOther));
			StringAssert.EndsWith(BillingChargesClient.GetFailureMessage(apiExceptionOther,BillingChargeTool.RecurringCharges,Address),": Not found");
			//No title: the program's own words.
			ApiException apiExceptionNoTitle=new ApiException(ApiOperations.ResolveRecurringChargeInDoubt.OperationId,409,BillingChargesClient.CodeCardBusy,"",
				"The OpenPMS API answered resolveRecurringChargeInDoubt with status 409.");
			StringAssert.Contains(BillingChargesClient.GetFailureMessage(apiExceptionNoTitle,BillingChargeTool.RecurringCharges,Address),
				"A run in progress holds this card. Settle the charge after the run.");
		}
		#endregion Answer codes
	}
}

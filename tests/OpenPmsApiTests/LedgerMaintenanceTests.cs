// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.22 to 4.24): Database Maintenance's fixes of payments, splits and payment plans through the OpenPMS API against the fake one. No database exists in this
// suite: a direct fix fails. Synthetic data only.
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
	public class LedgerMaintenanceTests {
		private LedgerApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		[TestMethod]
		public void EveryFix_IsTheApis_AndARefusalIsALine() {
			_kit.Api.Serve(ApiOperations.RunLedgerMaintenanceCheck,call => new JsonObject { ["Check"]=call.Body["Check"]!.DeepClone(),["Mode"]="Fix",["NumberFound"]=2,
				["Log"]="Fixed "+call.Body["Check"]+"\r\n" });
			Func<bool,B.DbmMode,string>[] arrayChecks=new Func<bool,B.DbmMode,string>[] { B.DatabaseMaintenances.InsPayPlanWithNonZeroGuarantor,B.DatabaseMaintenances.InsPayPlanWithPatientPayments,
				B.DatabaseMaintenances.PaymentDetachMissingDeposit,B.DatabaseMaintenances.PaymentMissingPaySplit,B.DatabaseMaintenances.PayPlanChargeWithInvalidPayPlanNum,
				B.DatabaseMaintenances.PayPlanLinkWithInvalidPayPlanNum,
				B.DatabaseMaintenances.PaySplitAttachedToDeletedProc,B.DatabaseMaintenances.PaySplitAttachedToItself,B.DatabaseMaintenances.PaySplitTransfersWithNoUnearnedType,
				B.DatabaseMaintenances.PaySplitWithInvalidPayPlanChargeNum,B.DatabaseMaintenances.PaySplitWithInvalidPayPlanNum,B.DatabaseMaintenances.PaymentIncomeTransferIssues };
			foreach(Func<bool,B.DbmMode,string> funcCheck in arrayChecks) {
				Assert.AreEqual("Fixed "+funcCheck.Method.Name+"\r\n",funcCheck(false,B.DbmMode.Fix));
			}
			Assert.AreEqual("Fixed PaySplitWithInvalidPayNum\r\n",B.DatabaseMaintenances.PaySplitWithInvalidPayNum(true,B.DbmMode.Fix,5));
			AssertJson("{'Check':'PaySplitWithInvalidPayNum','Mode':'Fix','PatNum':5,'Verbose':true}",_kit.GetBody());
			Assert.AreEqual("Fixed PaySplitUnearnedAttachedToCompletedProcedures\r\n",B.DatabaseMaintenances.PaySplitUnearnedAttachedToCompletedProcedures(false,B.DbmMode.Fix));
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(422,"refused","It cannot be run now.");
			StringAssert.StartsWith(B.DatabaseMaintenances.PaymentMissingPaySplit(false,B.DbmMode.Fix),"PaymentMissingPaySplit: not fixed:");
			Assert.IsTrue(_kit.TakeRequests().All(x => x=="POST /payments/MaintenanceCheck"));
		}

		[TestMethod]
		public void DetachedPayments_AreNamed_InTheProgramsWords() {
			JsonObject Make(long num,long payPlanNum) {
				return new JsonObject { ["Num"]=num,["PatNum"]=5,["Amount"]=25,["Date"]="2026-12-01",["PayPlanNum"]=payPlanNum };
			}
			_kit.Api.Serve(ApiOperations.DetachInvalidPayPlanPayments,call => new JsonObject { ["Splits"]=new JsonArray(Make(1,12)),["ClaimProcs"]=new JsonArray(Make(2,13)),["LedgerSaveNum"]=1 });
			string text=B.DatabaseMaintenances.DetachInvalidPaymentPlanPayments();
			StringAssert.Contains(text,"attached to insurance payment plan #12");
			StringAssert.Contains(text,"attached to patient payment plan #13");
			_kit.Api.Serve(ApiOperations.DetachInvalidPayPlanPayments,call => new JsonObject { ["Splits"]=new JsonArray(),["ClaimProcs"]=new JsonArray(),["LedgerSaveNum"]=1 });
			Assert.AreEqual("",B.DatabaseMaintenances.DetachInvalidPaymentPlanPayments());
		}

		[TestMethod]
		public void ConversionDates_AreOneSave() {
			_kit.Api.Serve(ApiOperations.MoveConversionIncomeTransfers,call => new JsonObject { ["Moved"]=new JsonArray(71),["Skipped"]=new JsonArray(72),["LedgerSaveNum"]=1 });
			string text=B.DatabaseMaintenances.FixConversionPaymentDates(new List<long> { 71,72,71 },new DateTime(2026,1,5));
			AssertJson("{'DateConversion':'2026-01-05','PayNums':[71,72]}",_kit.GetBody());
			StringAssert.Contains(text,": 1");
			StringAssert.Contains(text,"skipped");
		}
	}
}

// No whole card number that somebody typed into a note reaches the OpenPMS API (docs/specs/api-ledger.md, section 9, number 77; owner, 2026-12-12: "Card and bank numbers never reach the API"):
// each operation of the ledger that takes such a text. The payment's own note: LedgerPaymentTests; the card's result, also a kept one: LedgerCardTests. Published test numbers only.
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

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LedgerNotesTests {
		private const string TYPED="Call 425-555-0123, card 4111 1111 1111 1111 0530 123";
		private const string MASKED="Call 425-555-0123, card XXXX XXXX XXXX 1111 0530 ***";
		private LedgerApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServePayments();
			_kit.StorePayment(new B.Payment { PayNum=71,PatNum=5,PayAmt=50,PayDate=new DateTime(2026,12,1) });
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static PaymentToSave MakePayment() {
			return new PaymentToSave(new B.Payment { PatNum=5,PayDate=new DateTime(2026,12,1),PayType=61,PayAmt=50,PayNote=TYPED,ClinicNum=3 },null,
				new List<B.PaySplit> { new B.PaySplit { PatNum=5,SplitAmt=50,ProvNum=2,ClinicNum=3,ProcNum=41 } },new List<B.PaySplit>());
		}

		private static B.Adjustment MakeAdjustment() {
			return new B.Adjustment { AdjDate=new DateTime(2026,12,1),AdjAmt=-25,PatNum=5,AdjType=31,ProvNum=2,ClinicNum=3,AdjNote=TYPED };
		}

		private static B.PayPlan MakePayPlan(bool isDynamic) {
			return new B.PayPlan { PatNum=5,Guarantor=6,PayPlanDate=new DateTime(2026,12,1),IsDynamic=isDynamic,PayAmt=50,DatePayPlanStart=new DateTime(2027,1,1),Note=TYPED,Signature="",IsNew=true };
		}

		private static B.RepeatCharge MakeRepeatCharge() {
			return new B.RepeatCharge { RepeatChargeNum=8,PatNum=5,ProcCode="D9999",ChargeAmt=45,DateStart=new DateTime(2026,12,1),Note=TYPED,IsEnabled=true,UnearnedTypes="" };
		}

		///<summary>Every operation that takes a note, by what the program calls for it. The stand-in answers none of them: what counts is the request.</summary>
		private Dictionary<string,Action> GetSaves() {
			B.PayPlanCharge payPlanCharge=new B.PayPlanCharge { PayPlanChargeNum=0,Guarantor=6,PatNum=5,ChargeDate=new DateTime(2027,1,1),Principal=50,Note=TYPED,ProvNum=2,ClinicNum=3 };
			B.PayPlanCharge payPlanChargeOld=payPlanCharge.Copy();
			payPlanChargeOld.Note="";
			return new Dictionary<string,Action> {
				["savePayment"]=() => PaymentSaves.Save(MakePayment(),_kit.Yes),
				["refundPayment"]=() => PaymentSaves.Refund(71,MakePayment(),new List<B.Adjustment> { MakeAdjustment() },_kit.Yes),
				["startCardTransaction"]=() => CardTransactionCalls.Start(new CardStart(CardKinds.Sale,B.CreditCardSource.PayConnect,3,50) { PatNum=5,Payment=MakePayment() },_kit.Yes),
				["createCreditCard"]=() => CreditCardSaves.Create(new B.CreditCard { PatNum=5,CCNumberMasked="XXXXXXXXXXXX1111",CCExpiration=new DateTime(2030,12,1),Procedures="",Note=TYPED },null,Array.Empty<string>(),_kit.Yes),
				["createAdjustment"]=() => AdjustmentSaves.Create(MakeAdjustment(),null,false,Array.Empty<string>(),_kit.Yes),
				["createAdjustments"]=() => AdjustmentSaves.CreateMany(new object(),5,new List<B.Adjustment> { MakeAdjustment() },false,Array.Empty<string>(),_kit.Yes),
				["savePayPlan"]=() => PayPlanSaves.SaveStatic(new PayPlanToSave(MakePayPlan(false),null) { ProvNum=2,ListCharges=new List<B.PayPlanCharge> { payPlanCharge } },_kit.Yes),
				["saveDynamicPayPlan"]=() => PayPlanSaves.SaveDynamic(new PayPlanToSave(MakePayPlan(true),null),_kit.Yes),
				["createInstallmentPlan"]=() => B.InstallmentPlans.Insert(new B.InstallmentPlan { PatNum=5,DateAgreement=new DateTime(2026,12,1),DateFirstPayment=new DateTime(2027,1,1),MonthlyPayment=50,Note=TYPED }),
				["saveRepeatCharge"]=() => RepeatChargeSaves.Save(MakeRepeatCharge(),null,null,Array.Empty<string>(),_kit.Yes),
				["addRepeatChargeNow"]=() => RepeatChargeSaves.AddNow(new object(),MakeRepeatCharge(),null),
			};
		}

		private static IEnumerable<string> GetTexts(JsonNode? jsonNode) {
			if(jsonNode is JsonObject jsonObject) {
				return jsonObject.SelectMany(x => GetTexts(x.Value));
			}
			if(jsonNode is JsonArray jsonArray) {
				return jsonArray.SelectMany(GetTexts);
			}
			return jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? new[] { text??"" } : Array.Empty<string>();
		}

		[TestMethod]
		public void NoOperationOfTheLedger_GetsACardNumberThatWasTyped() {
			foreach(KeyValuePair<string,Action> pair in GetSaves()) {
				_kit.TakeRequests();
				try {
					pair.Value();
				}
				catch(ApiException) {
					//The stand-in serves none of them.
				}
				List<string> listTexts=_kit.GetBodies().SelectMany(GetTexts).ToList();
				Assert.IsTrue(listTexts.Count>0,pair.Key);
				if(pair.Key!="startCardTransaction") {//its draft takes no note: that comes with the result
					Assert.IsTrue(listTexts.Contains(MASKED),pair.Key+": "+string.Join(" | ",listTexts));
				}
				Assert.IsFalse(listTexts.Any(x => x.Contains("4111 1111") || x.Contains("0530 123")),pair.Key);
			}
		}
	}
}

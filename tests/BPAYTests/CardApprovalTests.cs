// Which approved card transactions of the Audit Trail still have no payment (SILENT-READS; docs/port-notes/SILENT-READS.md): told by the card company's number, never by amount and day.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;

namespace BPAYTests {
	[TestClass]
	public class CardApprovalTests {
		private const long PAT=11;
		private const long PAY=22;
		private static readonly DateTime _dateTime=new DateTime(2026,12,20,17,55,0);

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.UseEnglishCulture();
		}

		private static CardApproval Make(CreditCardSource source,string kind,string number,decimal amount=50m,bool isOfPayment=false,string original="") {
			return new CardApproval(source,kind,amount,number,PAT,PAY,isOfPayment,original);
		}

		private static List<CardApproval> FindOpen(IEnumerable<string> listTexts,params Payment[] arrayPayments) {
			return CardApproval.FindOpen(PAT,listTexts.Select((x,i) => (_dateTime.AddMinutes(i),x,PAY)),arrayPayments);
		}

		[TestMethod]
		public void AnApproval_IsReadBackFromItsLine_ForEveryCompanyAndKind() {
			foreach(CreditCardSource source in new[] { CreditCardSource.PayConnect,CreditCardSource.PaySimple,CreditCardSource.PaySimpleACH,CreditCardSource.XServer,CreditCardSource.XWeb,CreditCardSource.EdgeExpressRCM }) {
				foreach(string kind in new[] { CardApproval.KindSale,CardApproval.KindRefund,CardApproval.KindVoid }) {
					CardApproval cardApproval=Make(source,kind,"N-1",1234.5m,kind==CardApproval.KindVoid,kind==CardApproval.KindSale ? "" : "N-0");
					CardApproval cardApprovalRead=FindOpen(new[] { cardApproval.GetLogText() }).Single();
					string text=cardApproval.GetLogText();
					Assert.AreEqual((source,kind,1234.5m,"N-1",PAT,PAY,cardApproval.IsOfPayment,cardApproval.NumberOriginal),(cardApprovalRead.Source,cardApprovalRead.Kind,cardApprovalRead.Amount,
						cardApprovalRead.Number,cardApprovalRead.PatNum,cardApprovalRead.PayNum,cardApprovalRead.IsOfPayment,cardApprovalRead.NumberOriginal),text);
					Assert.AreEqual(_dateTime,cardApprovalRead.DateTimeApproved);
					Assert.AreEqual("N-1",CardTransactionToVoid.Parse(cardApprovalRead.Answer).Number,"The note names it: "+cardApprovalRead.Answer);
				}
			}
		}

		[TestMethod]
		public void AnApproval_OfGlobalPaymentsV2_IsReadFromItsWindowsLine_ApprovedOnly() {
			GlobalPaymentsV2Result result=new GlobalPaymentsV2Result { TransType=GpV2TransType.Sale,Outcome=GpV2Outcome.Approved,Amount=50m,TransactionId="TRN_1" };
			CardApproval cardApproval=FindOpen(new[] { GlobalPaymentsV2.BuildLogText(result) }).Single();
			Assert.AreEqual((CreditCardSource.MeetInTheCloudTerminal,CardApproval.KindSale,50m,"TRN_1"),(cardApproval.Source,cardApproval.Kind,cardApproval.Amount,cardApproval.Number));
			result.Outcome=GpV2Outcome.Declined;
			Assert.AreEqual(0,FindOpen(new[] { GlobalPaymentsV2.BuildLogText(result) }).Count);
		}

		[TestMethod]
		public void APayment_WithTheNumber_ClosesIt_NotOneOfTheSameAmountAndDay() {
			string[] arrayTexts=new[] { Make(CreditCardSource.PayConnect,CardApproval.KindSale,"100").GetLogText() };
			Assert.AreEqual(1,FindOpen(arrayTexts,new Payment { PayNum=1,PayAmt=50,PayDate=_dateTime,PayNote="Ref Number: 1001" }).Count,"100 is not 1001.");
			Assert.AreEqual(1,FindOpen(arrayTexts,new Payment { PayNum=1,PayAmt=-50,PayDate=_dateTime,PayNote="Ref Number: 100" }).Count,"Money that went back is not the sale.");
			Assert.AreEqual(0,FindOpen(arrayTexts,new Payment { PayNum=1,PayAmt=50,PayDate=_dateTime,PayNote="Ref Number: 100" }).Count);
			Assert.AreEqual(0,FindOpen(arrayTexts,new Payment { PayNum=1,PayAmt=50,PayDate=_dateTime,PayNote="",ExternalId="100" }).Count);
		}

		[TestMethod]
		public void ARefundOrVoidSince_ClosesTheSale_AndNotItself() {
			string sale=Make(CreditCardSource.PayConnect,CardApproval.KindSale,"100").GetLogText();
			foreach(string kind in new[] { CardApproval.KindRefund,CardApproval.KindVoid }) {
				CardApproval cardApproval=Make(CreditCardSource.PayConnect,kind,"200",original:"100");
				List<CardApproval> listOpen=FindOpen(new[] { sale,cardApproval.GetLogText() });
				CollectionAssert.AreEqual(new[] { "200" },listOpen.Select(x => x.Number).ToArray(),kind);
				Assert.AreEqual(0,FindOpen(new[] { sale,cardApproval.GetLogText(),cardApproval.GetStoredText(5) }).Count,kind);
				Assert.AreEqual(1,FindOpen(new[] { sale,Make(CreditCardSource.PayConnect,kind,"300",original:"299").GetStoredText(5) }).Count,"Another one's.");
			}
		}

		///<summary>Some companies answer a void with the number of the sale itself: the sale's payment and a refund of a part have it too.</summary>
		[TestMethod]
		public void AVoid_WithTheNumberOfItsSale_IsStoredOnlyAsTheWholeAmountTheOtherWay() {
			string[] arrayTexts=new[] { Make(CreditCardSource.PayConnect,CardApproval.KindVoid,"100",100m,isOfPayment:true).GetLogText() };
			Payment paymentSale=new Payment { PayNum=PAY,PayAmt=100,PayNote="Ref Number: 100" };
			Payment paymentRefund=new Payment { PayNum=PAY+1,PayAmt=-40,PayNote="Ref Number: 100" };
			Assert.AreEqual(1,FindOpen(arrayTexts,paymentSale,paymentRefund).Count);
			Assert.AreEqual(1,FindOpen(arrayTexts,paymentRefund).Count,"The sale's payment isn't known.");
			Assert.AreEqual(1,FindOpen(arrayTexts,paymentSale,new Payment { PayNum=PAY+2,PayAmt=100,PayNote="Ref Number: 100" }).Count,"Not the other way.");
			Assert.AreEqual(0,FindOpen(arrayTexts,paymentSale,paymentRefund,new Payment { PayNum=PAY+2,PayAmt=-100,PayNote="Ref Number: 100" }).Count);
			Payment paymentRefunded=new Payment { PayNum=PAY,PayAmt=-100,PayNote="Ref Number: 100" };
			Assert.AreEqual(0,FindOpen(arrayTexts,paymentRefunded,new Payment { PayNum=PAY+2,PayAmt=100,PayNote="Ref Number: 100" }).Count,"The void of a refund.");
		}

		///<summary>Version 0.5.3 wrote Global Payments V2's line without the payment: nobody can tell whether that one was stored and deleted since.</summary>
		[TestMethod]
		public void ALine_OfAnOlderVersion_IsNotOffered() {
			GlobalPaymentsV2Result result=new GlobalPaymentsV2Result { TransType=GpV2TransType.Sale,Outcome=GpV2Outcome.Approved,Amount=50m,TransactionId="TRN_1" };
			Assert.AreEqual(0,CardApproval.FindOpen(PAT,new[] { (_dateTime,GlobalPaymentsV2.BuildLogText(result),0L) },new List<Payment>()).Count);
		}

		[TestMethod]
		public void ASettledLine_ClosesIt_AndAnInsurersIsNotThePatients() {
			CardApproval cardApproval=Make(CreditCardSource.XServer,CardApproval.KindSale,"100");
			Assert.AreEqual(0,FindOpen(new[] { cardApproval.GetLogText(),cardApproval.GetSettledText() }).Count);
			Assert.AreEqual(1,FindOpen(new[] { cardApproval.GetSettledText(),Make(CreditCardSource.XServer,CardApproval.KindSale,"101").GetLogText() }).Count);
			CardApproval cardApprovalInsurer=new CardApproval(CreditCardSource.XServer,CardApproval.KindSale,50m,"102",PAT,0,isInsurers:true);
			Assert.AreEqual(0,FindOpen(new[] { cardApprovalInsurer.GetLogText() }).Count);
		}

		[TestMethod]
		public void ALine_HasNoCardNumberAndNoName() {
			string text=Make(CreditCardSource.PayConnect,CardApproval.KindSale,"R-1").GetLogText();
			Assert.AreEqual("PayConnect approved a card sale of $50.00, reference number R-1. The payment is being saved.",text);
		}

		[TestMethod]
		public void AnOtherLine_IsNoApproval() {
			Assert.AreEqual(0,FindOpen(new[] { "PayConnect declined a card sale of $50.00.","","PayConnect approved a card sale of ?. The payment is being saved." }).Count);
		}
	}
}

// A whole card number is never stored, logged or written into a payment's note (docs/specs/api-ledger.md, section 9, bugs 55 and 56): Edit Credit Card, whoever saves a card, the Audit Trail, the
// tag [MonthlyCardsOnFile] and X-Charge's answer. The fake X-Charge of CardChargeWindowTests.cs. The number is the card networks' published test number.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private const string CARD_NUMBER="4111111111111111";
		private const string CARD_MASKED="XXXXXXXXXXXX1111";

		///<summary>Edit Credit Card with these texts, then Save.</summary>
		private static List<string> SaveCard(Patient patient,CreditCard creditCard,string number,string address="") {
			return LedgerWindowRig.Run(() => {
				FormCreditCardEdit formCreditCardEdit=new FormCreditCardEdit(patient) { CreditCardCur=creditCard };
				LedgerWindowRig.WithOpen(formCreditCardEdit,() => {
					LedgerWindowRig.Get<Control>(formCreditCardEdit,"textCardNumber").Text=number;
					LedgerWindowRig.Get<Control>(formCreditCardEdit,"textAddress").Text=address;
					LedgerWindowRig.Get<Control>(formCreditCardEdit,"textExpDate").Text="1230";
					LedgerWindowRig.Call(formCreditCardEdit,"butSave_Click");
				});
			});
		}

		///<summary>A card as an earlier version stored it, with the whole number.</summary>
		private static CreditCard StoreWholeNumber(Patient patient) {
			CreditCard creditCard=CreateCard(patient,CreditCardSource.None);
			DataCore.NonQ("UPDATE creditcard SET CCNumberMasked='"+CARD_NUMBER+"' WHERE CreditCardNum="+POut.Long(creditCard.CreditCardNum));
			return CreditCards.GetOne(creditCard.CreditCardNum);
		}

		private static string LogTexts(Patient patient) {
			return string.Join("\n",DataCore.GetTable("SELECT LogText FROM securitylog WHERE PatNum="+POut.Long(patient.PatNum)).Select().Select(x => x["LogText"].ToString()));
		}

		[TestMethod]
		public void EditCreditCard_AWholeNumber_KeepsTheLastFourDigits_AndSaysSo() {
			foreach(string typed in new[] { CARD_NUMBER,"4111 1111 1111 1111","4111-1111-1111-1111" }) {
				Patient patient=BPayDb.CreatePatient("Typed");
				List<string> listMessages=SaveCard(patient,new CreditCard { IsNew=true,PatNum=patient.PatNum,Procedures="" },typed);
				string messages=string.Join("\n",listMessages);
				Assert.AreEqual(CARD_MASKED,CreditCards.Refresh(patient.PatNum).Single().CCNumberMasked,messages);
				Assert.AreEqual(1,listMessages.Count(x => x.Contains("last four digits")),messages);
				Assert.IsFalse(messages.Contains("4111"),messages);
				Assert.IsFalse(LogTexts(patient).Contains("4111"),"The Audit Trail.");
			}
		}

		[TestMethod]
		public void EditCreditCard_MoreDigitsThanACardNumber_IsRefused() {
			Patient patient=BPayDb.CreatePatient("TooLong");
			List<string> listMessages=SaveCard(patient,new CreditCard { IsNew=true,PatNum=patient.PatNum,Procedures="" },CARD_NUMBER+" 1230 123");
			Assert.AreEqual(0,CreditCards.Refresh(patient.PatNum).Count);
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("more digits than a card number")),string.Join("\n",listMessages));
		}

		///<summary>The card's own number typed over the masked one is no other card: X-Charge is not asked to change its token (this one refuses, and the window would not save).</summary>
		[TestMethod]
		public void EditCreditCard_TheSameLastFourDigits_AreTheSameCard() {
			SetUpXCharge("RESULT=FAILURE");
			Patient patient=BPayDb.CreatePatient("SameCard");
			CreditCard creditCard=CreateCard(patient,CreditCardSource.XServer,xChargeToken:"XAW7");
			creditCard.CCExpiration=new DateTime(2030,12,1);
			CreditCards.Update(creditCard);
			List<string> listMessages=SaveCard(patient,CreditCards.GetOne(creditCard.CreditCardNum),CARD_NUMBER,"1 Example Street");
			CreditCard creditCardAfter=CreditCards.GetOne(creditCard.CreditCardNum);
			Assert.AreEqual("1 Example Street",creditCardAfter.Address,string.Join("\n",listMessages));
			Assert.AreEqual(CARD_MASKED,creditCardAfter.CCNumberMasked);
			Assert.AreEqual("XAW7",creditCardAfter.XChargeToken);
		}

		[TestMethod]
		public void WhoeverSavesACard_AWholeNumberIsNotStored() {
			Patient patient=BPayDb.CreatePatient("AnyCaller");
			CreditCard creditCard=new CreditCard { PatNum=patient.PatNum,CCNumberMasked=CARD_NUMBER,CCExpiration=DateTime.Today.AddYears(2),Procedures="" };
			CreditCards.Insert(creditCard);
			Assert.AreEqual(CARD_MASKED,CreditCards.GetOne(creditCard.CreditCardNum).CCNumberMasked,"Insert");
			creditCard.CCNumberMasked="4000 0000 0000 0002";
			CreditCards.Update(creditCard);
			Assert.AreEqual("XXXXXXXXXXXX0002",CreditCards.GetOne(creditCard.CreditCardNum).CCNumberMasked,"Update");
		}

		///<summary>A card number typed into a note (number 77): whoever saves a payment, an insurance payment or a saved card, it is not stored, and the Audit Trail does not get it. The numbers that a
		///processor or the check has stay.</summary>
		[TestMethod]
		public void WhoeverSavesANote_ACardNumberInItIsNotStored() {
			const string TYPED="Call 425-555-0123, card 4111-1111-1111-1111 0530 123\r\nRef Number: "+CARD_NUMBER;
			const string STORED="Call 425-555-0123, card XXXX-XXXX-XXXX-1111 0530 ***\r\nRef Number: "+CARD_NUMBER;
			Patient patient=BPayDb.CreatePatient("Notes");
			Payment makePayment(string note) => new Payment { PatNum=patient.PatNum,PayDate=DateTime.Today,PayNote=note,Receipt=note,ExternalId="5555555555554444",CheckNum="",BankBranch="" };
			string getNotes(long payNum) => string.Join("|",DataCore.GetTable("SELECT PayNote,Receipt FROM payment WHERE PayNum="+POut.Long(payNum)).Rows[0].ItemArray);
			Payment payment=makePayment(TYPED);
			Payments.Insert(payment);
			Assert.AreEqual(STORED+"|"+STORED,getNotes(payment.PayNum),"Insert");
			payment.PayNote="Paid 5555555555554444, card "+CARD_NUMBER;
			payment.Receipt="";
			Payments.Update(payment,true);
			Assert.AreEqual("Paid 5555555555554444, card "+CARD_MASKED+"|",getNotes(payment.PayNum),"Update");
			Payment paymentOld=payment.Clone();
			payment.PayNote=TYPED;
			Payments.Update(payment,paymentOld);
			Assert.AreEqual(STORED+"|",getNotes(payment.PayNum),"Update, what changed");
			payment=makePayment(TYPED);
			Payments.InsertMany(new List<Payment> { payment });
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM payment WHERE PatNum="+POut.Long(patient.PatNum)+" AND PayNote LIKE '%4111-%'"),"InsertMany");
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,CheckAmt=50,CheckNum="378282246310005",BankBranch="",CarrierName="",Note="Check 378282246310005, "+TYPED };
			ClaimPayments.Insert(claimPayment);
			string getNote() => DataCore.GetScalar("SELECT Note FROM claimpayment WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum));
			Assert.AreEqual("Check 378282246310005, "+STORED,getNote(),"Insurance payment, insert");
			claimPayment.Note=TYPED;
			ClaimPayments.Update(claimPayment);
			Assert.AreEqual(STORED,getNote(),"Insurance payment, update");
			//The copies of a payment's note in the answers of X-Web and PayConnect; the answer's own number stays.
			XWebResponse xWebResponse=new XWebResponse { PatNum=patient.PatNum,TransactionID="5555555555554444",PayNote="Paid 5555555555554444, card "+CARD_NUMBER };
			XWebResponses.Insert(xWebResponse);
			Assert.AreEqual("Paid 5555555555554444, card "+CARD_MASKED,XWebResponses.GetOne(xWebResponse.XWebResponseNum).PayNote,"X-Web, insert");
			xWebResponse.PayNote=TYPED;
			XWebResponses.Update(xWebResponse);
			Assert.AreEqual(STORED,XWebResponses.GetOne(xWebResponse.XWebResponseNum).PayNote,"X-Web, update");
			PayConnectResponseWeb payConnectResponseWeb=new PayConnectResponseWeb { PatNum=patient.PatNum,RefNumber="5555555555554444",PayNote="Paid 5555555555554444, card "+CARD_NUMBER };
			PayConnectResponseWebs.Insert(payConnectResponseWeb);
			Assert.AreEqual("Paid 5555555555554444, card "+CARD_MASKED,PayConnectResponseWebs.GetOne(payConnectResponseWeb.PayConnectResponseWebNum).PayNote,"PayConnect, insert");
			payConnectResponseWeb.PayNote=TYPED;
			PayConnectResponseWebs.Update(payConnectResponseWeb);
			Assert.AreEqual(STORED,PayConnectResponseWebs.GetOne(payConnectResponseWeb.PayConnectResponseWebNum).PayNote,"PayConnect, update");
			CreditCard creditCard=new CreditCard { PatNum=patient.PatNum,CCNumberMasked=CARD_MASKED,CCExpiration=DateTime.Today.AddYears(2),Procedures="",Note=TYPED };
			CreditCards.Insert(creditCard);
			CreditCard creditCardOld=CreditCards.GetOne(creditCard.CreditCardNum);
			Assert.AreEqual(STORED,creditCardOld.Note,"Saved card, insert");
			creditCard.Note="Now 5555 5555 5555 4444";
			CreditCards.InsertAuditTrailEntry(creditCard,creditCardOld);
			CreditCards.Update(creditCard);
			Assert.AreEqual("Now XXXX XXXX XXXX 4444",CreditCards.GetOne(creditCard.CreditCardNum).Note,"Saved card, update");
			StringAssert.Contains(LogTexts(patient),"to Now XXXX XXXX XXXX 4444.");
			Assert.IsFalse(LogTexts(patient).Contains("5555 5555"),LogTexts(patient));
		}

		///<summary>Another field of a card that an earlier version stored with its number: the number is left as it is, and nothing shows or logs it.</summary>
		[TestMethod]
		public void AStoredWholeNumber_StaysAsItIs_AndIsNeitherShownNorLogged() {
			Patient patient=BPayDb.CreatePatient("Earlier");
			CreditCard creditCard=StoreWholeNumber(patient);
			creditCard.ItemOrder=3;
			creditCard.ChargeAmt=20;
			CreditCards.Update(creditCard);
			CreditCard creditCardStored=CreditCards.GetOne(creditCard.CreditCardNum);
			Assert.AreEqual(CARD_NUMBER,creditCardStored.CCNumberMasked);
			Assert.AreEqual(3,creditCardStored.ItemOrder);
			string cardsOnFile=CreditCards.GetMonthlyCardsOnFile(patient.PatNum);//statement e-mails and claim notes
			StringAssert.StartsWith(cardsOnFile,CARD_MASKED+" exp:");
			CreditCard creditCardNew=creditCardStored.Copy();
			creditCardNew.CCNumberMasked="XXXXXXXXXXXX2222";
			CreditCards.InsertAuditTrailEntry(creditCardNew,creditCardStored);
			string logTexts=LogTexts(patient);
			StringAssert.Contains(logTexts,"XXXXXXXXXXXX2222");
			Assert.IsFalse(logTexts.Contains("4111"),logTexts);
		}

		///<summary>X-Charge is given a card's number only when there is one; X's are no card to charge, so its window opens for the card.</summary>
		[TestMethod]
		public void XCharge_ACardWithoutTokenAndNumber_IsReadInXCharge() {
			Patient patient=BPayDb.CreatePatient("NoNumber");
			CreditCard creditCardMasked=CreateCard(patient,CreditCardSource.None);
			CreditCard creditCardWhole=StoreWholeNumber(patient);
			LedgerWindowRig.Run(() => {
				using FormPayment formPayment=new FormPayment(new Patient(),new Family(),new Payment(),false);
				foreach(int tranType in new[] { 0,1,5 }) {
					string arguments=(string)LedgerWindowRig.Call(formPayment,"GetXChargeTransactionTypeCommands",tranType,false,true,creditCardMasked,"")!;
					Assert.IsFalse(arguments.Contains("/ACCOUNT:") || arguments.Contains("/AUTOPROCESS"),tranType+" "+arguments);
					arguments=(string)LedgerWindowRig.Call(formPayment,"GetXChargeTransactionTypeCommands",tranType,false,true,creditCardWhole,"")!;
					StringAssert.Contains(arguments,"/ACCOUNT:"+CARD_NUMBER+" ","As before, for a number that is still stored.");
				}
			});
		}

		[TestMethod]
		public void XCharge_AWholeNumberInTheAnswer_IsMaskedInTheNote() {
			SetUpXCharge("RESULT=SUCCESS","TYPE=Purchase","APPROVALCODE=000064","ACCOUNT="+CARD_NUMBER,"ACCOUNTTYPE=VISA","APPROVEDAMOUNT=75.25");
			LedgerWindowRig.Run(() => {
				using FormPayment formPayment=new FormPayment(new Patient(),new Family(),new Payment(),false);
				string note=formPayment.MakeXChargeTransaction(75.25)??"";
				StringAssert.Contains(note,"ACCOUNT="+CARD_MASKED);
				Assert.IsFalse(note.Contains(CARD_NUMBER),note);
				StringAssert.Contains(note,"APPROVALCODE=000064");
			});
		}
	}
}

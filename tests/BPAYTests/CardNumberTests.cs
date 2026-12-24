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

		///<summary>A card number typed into a note (number 77): whoever saves a payment, an insurance payment or a saved card, it is not stored, and the Audit Trail does not get it.</summary>
		[TestMethod]
		public void WhoeverSavesANote_ACardNumberInItIsNotStored() {
			const string TYPED="Call 425-555-0123, card 4111-1111-1111-1111 0530 123\r\nRef Number: "+CARD_NUMBER;
			const string STORED="Call 425-555-0123, card XXXX-XXXX-XXXX-1111 0530 ***\r\nRef Number: "+CARD_MASKED;
			Patient patient=BPayDb.CreatePatient("Notes");
			Payment payment=MakePaymentWithNote(patient,TYPED);
			Payments.Insert(payment);
			Assert.AreEqual(STORED,GetPayNote(payment.PayNum),"Insert");
			payment.PayNote="Paid 5555555555554444, card "+CARD_NUMBER;
			Payments.Update(payment,true);
			Assert.AreEqual("Paid 5555555555554444, card "+CARD_MASKED,GetPayNote(payment.PayNum),"Update: the payment's own number (ExternalId) stays.");
			Payment paymentOld=payment.Clone();
			payment.PayNote=TYPED;
			Payments.Update(payment,paymentOld);
			Assert.AreEqual(STORED,GetPayNote(payment.PayNum),"Update, what changed");
			Payments.InsertMany(new List<Payment> { MakePaymentWithNote(patient,TYPED) });
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM payment WHERE PatNum="+POut.Long(patient.PatNum)+" AND PayNote LIKE '%4111%'"),"InsertMany");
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

		///<summary>The notes of adjustments, payment plans and installment plans: only a new save masks, stored ones stay as they are.</summary>
		[TestMethod]
		public void WhoeverSavesAnAdjustmentOrAPlan_ACardNumberInItsNoteIsNotStored() {
			const string TYPED="Call 425-555-0123, card 4111 1111 1111 1111 0530 123";
			const string STORED="Call 425-555-0123, card XXXX XXXX XXXX 1111 0530 ***";
			Patient patient=BPayDb.CreatePatient("PlanNotes");
			string getText(string command) => DataCore.GetScalar(command);
			Adjustment adjustment=new Adjustment { PatNum=patient.PatNum,AdjDate=DateTime.Today,ProcDate=DateTime.Today,AdjAmt=-5,AdjNote=TYPED };
			Adjustments.Insert(adjustment);
			Assert.AreEqual(STORED,getText("SELECT AdjNote FROM adjustment WHERE AdjNum="+POut.Long(adjustment.AdjNum)),"Adjustment, insert");
			adjustment.AdjNote="Again "+TYPED;
			Adjustments.Update(adjustment);
			Assert.AreEqual("Again "+STORED,getText("SELECT AdjNote FROM adjustment WHERE AdjNum="+POut.Long(adjustment.AdjNum)),"Adjustment, update");
			PayPlan payPlan=new PayPlan { PatNum=patient.PatNum,Guarantor=patient.PatNum,PayPlanDate=DateTime.Today,Note=TYPED,Signature="" };
			PayPlans.Insert(payPlan);
			Assert.AreEqual(STORED,getText("SELECT Note FROM payplan WHERE PayPlanNum="+POut.Long(payPlan.PayPlanNum)),"Payment plan, insert");
			payPlan.Note="Again "+TYPED;
			PayPlans.Update(payPlan);
			Assert.AreEqual("Again "+STORED,getText("SELECT Note FROM payplan WHERE PayPlanNum="+POut.Long(payPlan.PayPlanNum)),"Payment plan, update");
			InstallmentPlan installmentPlan=new InstallmentPlan { PatNum=patient.PatNum,DateAgreement=DateTime.Today,DateFirstPayment=DateTime.Today,MonthlyPayment=5,Note=TYPED };
			InstallmentPlans.Insert(installmentPlan);
			Assert.AreEqual(STORED,getText("SELECT Note FROM installmentplan WHERE InstallmentPlanNum="+POut.Long(installmentPlan.InstallmentPlanNum)),"Installment plan, insert");
			installmentPlan.Note="Again "+TYPED;
			InstallmentPlans.Update(installmentPlan);
			Assert.AreEqual("Again "+STORED,getText("SELECT Note FROM installmentplan WHERE InstallmentPlanNum="+POut.Long(installmentPlan.InstallmentPlanNum)),"Installment plan, update");
		}

		private static Payment MakePaymentWithNote(Patient patient,string note) {
			return new Payment { PatNum=patient.PatNum,PayDate=DateTime.Today,PayNote=note,Receipt="",ExternalId="5555555555554444",CheckNum="",BankBranch="" };
		}

		private static string GetPayNote(long payNum) {
			return DataCore.GetScalar("SELECT PayNote FROM payment WHERE PayNum="+POut.Long(payNum));
		}

		///<summary>A processor's number that looks like a card's: a card run writes it into the note, staff edit the stored note, and the void still finds it. A number of the payment's rows stays as well.
		///</summary>
		[TestMethod]
		public void AStoredNote_KeepsTheProcessorsNumber_WhenItIsEdited() {
			const string ANSWER="Transaction Type: SALE\r\nRef Number: "+CARD_NUMBER;
			Patient patient=BPayDb.CreatePatient("Edited");
			Payment payment=MakePaymentWithNote(patient,"Front desk");
			Payments.Insert(payment);
			payment.PayNote="Front desk\r\n"+ANSWER;
			payment.Receipt="Ref Number: "+CARD_NUMBER;
			payment.ProcessorNote=ANSWER;
			Payments.Update(payment,true);
			Assert.AreEqual("Front desk\r\n"+ANSWER,GetPayNote(payment.PayNum),"The card run's text.");
			payment=Payments.GetPayment(payment.PayNum);
			Assert.IsNull(payment.ProcessorNote);
			Assert.AreEqual("Ref Number: "+CARD_NUMBER,payment.Receipt);
			payment.PayNote+="\r\nCard 378282246310005 0530 1234, Reference Number: 6011111111111117";
			Payments.Update(payment,payment.Clone());
			string expected="Front desk\r\n"+ANSWER+"\r\nCard XXXXXXXXXXX0005 0530 ****, Reference Number: XXXXXXXXXXXX1117";
			Assert.AreEqual(expected,GetPayNote(payment.PayNum),"Staff's edit.");
			Assert.AreEqual(CARD_NUMBER,OpenPmsDentalBusiness.VendorDirect.CardTransactionToVoid.ParseNote(expected).RefNum);
			XWebResponses.Insert(new XWebResponse { PatNum=patient.PatNum,PaymentNum=payment.PayNum,TransactionID="378282246310005",OrderId="",PayNote="" });
			payment.PayNote="Web 378282246310005, card 6011111111111117";
			Payments.Update(payment,true);
			Assert.AreEqual("Web 378282246310005, card XXXXXXXXXXXX1117",GetPayNote(payment.PayNum),"The rows of the payment.");
			Payment paymentVoid=Payments.InsertVoidPayment(payment,new List<PaySplit>(),"",ANSWER,CreditCardSource.PayConnect);
			StringAssert.Contains(GetPayNote(paymentVoid.PayNum),"Ref Number: "+CARD_NUMBER,"A void's own text.");
		}

		///<summary>An insurance payment: a card that staff type is masked; the check's number, those of its electronic remittance advice and of a card run stay.</summary>
		[TestMethod]
		public void AnInsurancePaymentsNote_KeepsItsOwnNumbers() {
			const string ANSWER="Transaction Type: SALE\r\nRef Number: "+CARD_NUMBER;
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,CheckAmt=50,CheckNum="378282246310005",BankBranch="",CarrierName="",Note="Check 378282246310005, card "+CARD_NUMBER+" 123" };
			ClaimPayments.Insert(claimPayment);
			string getNote() => DataCore.GetScalar("SELECT Note FROM claimpayment WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum));
			Assert.AreEqual("Check 378282246310005, card "+CARD_MASKED+" ***",getNote(),"Insert");
			claimPayment.Note="Virtual card\r\n"+ANSWER;
			claimPayment.ProcessorNote=ANSWER;
			ClaimPayments.Update(claimPayment);
			Assert.AreEqual("Virtual card\r\n"+ANSWER,getNote(),"The card run's text.");
			claimPayment=ClaimPayments.GetOne(claimPayment.ClaimPaymentNum);
			claimPayment.Note+="\r\nTrace 5555555555554444";
			ClaimPayments.Update(claimPayment);
			Assert.AreEqual("Virtual card\r\n"+ANSWER+"\r\nTrace XXXXXXXXXXXX4444",getNote(),"No row has the trace number.");
			DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO etrans835 (EtransNum,TransRefNum) VALUES (990001,'5555555555554444')");
			DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO etrans835attach (EtransNum,ClaimNum) VALUES (990001,990002)");
			DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO claimproc (ClaimNum,ClaimPaymentNum) VALUES (990002,"+POut.Long(claimPayment.ClaimPaymentNum)+")");
			claimPayment.Note="Trace 5555555555554444, card 6011111111111117";
			ClaimPayments.Update(claimPayment);
			Assert.AreEqual("Trace 5555555555554444, card XXXXXXXXXXXX1117",getNote(),"The remittance advice has it.");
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

		///<summary>Number 78: a note with two card transactions. Closing the window voids neither and says so, for every company; X-Charge's adjustment names none, so that staff choose. One number is
		///taken as before.</summary>
		[TestMethod]
		public void ANoteWithTwoTransactions_NothingIsVoidedByItself() {
			SetUpEveryProcessor(BPayDb.CreatePatient("TwoNumbersCard"));
			Patient patient=BPayDb.CreatePatient("TwoNumbers");
			foreach((string line,CreditCardSource creditCardSource) in new[] { ("Ref Number: ",CreditCardSource.PayConnect),("PaySimple Transaction Number: ",CreditCardSource.PaySimple),("XCTRANSACTIONID=",CreditCardSource.XServer),
				("TRANSACTIONID: ",CreditCardSource.EdgeExpressRCM),("Global Payments V2 transaction: ",CreditCardSource.MeetInTheCloudTerminal) })
			{
				string note=line+"77001\r\nCall 425-555-0123\r\n"+line+"77002";
				int countRequests=_fakeHttpHandler.Requests.Count;
				List<string> listMessages=LedgerWindowRig.Run(() => {
					using FormPayment formPayment=new FormPayment(patient,new Family(new List<Patient> { patient }),new Payment { PatNum=patient.PatNum,PayAmt=50,PaymentSource=creditCardSource,PayNote=note },false);
					LedgerWindowRig.Get<Control>(formPayment,"textNote").Text=note;
					LedgerWindowRig.Call(formPayment,"VoidOnClosing");
				});
				Assert.AreEqual(1,listMessages.Count(x => x.Contains("No card transaction was voided.")),line+string.Join("\n",listMessages));
				Assert.AreEqual(countRequests,_fakeHttpHandler.Requests.Count,line+"Nothing was sent.");
			}
			StringAssert.Contains(LogTexts(patient),"No card transaction was voided");
			LedgerWindowRig.Run(() => {
				using FormPayment formPayment=new FormPayment(patient,new Family(),new Payment(),false);
				string getArguments(string note) {
					LedgerWindowRig.Get<Control>(formPayment,"textNote").Text=note;
					return (string)LedgerWindowRig.Call(formPayment,"GetXChargeTransactionTypeCommands",6,false,false,null,"")!;
				}
				StringAssert.Contains(getArguments("XCTRANSACTIONID=77001\r\nCall"),"/XCTRANSACTIONID:77001 ");
				Assert.IsFalse(getArguments("XCTRANSACTIONID=77001\r\nXCTRANSACTIONID=77002").Contains("/XCTRANSACTIONID:"));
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

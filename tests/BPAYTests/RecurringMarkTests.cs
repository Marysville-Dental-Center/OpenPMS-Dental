// "Apply to Recurring Charge" in the payment window (BUGS-LEDGER-2; docs/specs/api-ledger.md, section 9, number 90): the payment that is marked is joined to the card that was chosen, also when it
// is marked after it was stored, so that the recurring charges' run doesn't charge the card again. With the window itself, open but never seen. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using UnitTestsCore;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		///<summary>A card that is charged each month on today's day, for the first time some months ago.</summary>
		private static CreditCard CreateRecurringCard(Patient patient,string token) {
			CreditCard creditCard=CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:token);
			creditCard.ChargeAmt=50;
			creditCard.DateStart=DateTime.Today.AddMonths(-4);
			creditCard.ChargeFrequency=(int)ChargeFrequencyType.FixedDayOfMonth+"|"+DateTime.Today.Day;
			creditCard.IsRecurringActive=true;
			CreditCards.Update(creditCard);
			return creditCard;
		}

		///<summary>Whether the recurring charges' run of today would charge the card.</summary>
		private static bool IsDue(CreditCard creditCard) {
			DataCore.NonQ("UPDATE creditcard SET DateStart='0001-01-01' WHERE PatNum<>"+POut.Long(creditCard.PatNum));//other tests' cards, of which some have no frequency
			DataCore.NonQ("UPDATE patient SET BalTotal=500 WHERE PatNum="+POut.Long(creditCard.PatNum));
			return CreditCards.GetRecurringChargeList(new List<long>(),DateTime.Today).Any(x => x.RecurringCharge.CreditCardNum==creditCard.CreditCardNum);
		}

		private static List<RecurringCharge> GetRecurringCharges(CreditCard creditCard) {
			return RecurringCharges.GetMany(SQLWhere.Create(nameof(RecurringCharge.CreditCardNum),ComparisonOperator.Equals,creditCard.CreditCardNum));
		}

		private static void SetMark(FormPayment formPayment,bool isMarked,CreditCard? creditCard=null) {
			if(creditCard!=null) {
				OpenPmsDental.UI.ComboBox comboBox=LedgerWindowRig.Get<OpenPmsDental.UI.ComboBox>(formPayment,"comboCreditCards");
				comboBox.SelectedIndex=Enumerable.Range(0,comboBox.Items.Count).Single(x => ((CreditCard)comboBox.Items.GetObjectAt(x)).CreditCardNum==creditCard.CreditCardNum);
			}
			LedgerWindowRig.Get<OpenPmsDental.UI.CheckBox>(formPayment,"checkRecurring").Checked=isMarked;
			LedgerWindowRig.Call(formPayment,"checkRecurring_Click");
			Assert.AreEqual(isMarked,LedgerWindowRig.Get<OpenPmsDental.UI.CheckBox>(formPayment,"checkRecurring").Checked);
		}

		private static bool PressThisMonth(Form form) {
			if(!(form is FormCreditRecurringDateChoose)) {
				return false;
			}
			LedgerWindowRig.Call(form,"butThisMonth_Click");
			return true;
		}

		///<summary>The window on a stored payment: what the test does there, then Save.</summary>
		private void SaveStored(Patient patient,Payment payment,Action<FormPayment> action) {
			List<string> listMessages=RunOnStored(patient,payment,x => {
				action(x);
				Assert.AreEqual(true,LedgerWindowRig.Call(x,"SavePaymentToDb"));
			},PressThisMonth);
			Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
		}

		///<summary>A stored payment of 50.00, paid by check three days ago, with one split.</summary>
		private (Patient patient,Payment payment) NewStoredPayment() {
			(Patient patient,Payment payment)=NewPayment();
			PaySplitT.CreateOne(patient.PatNum,50,payment.PayNum,patient.PriProv);
			return (patient,payment);
		}

		[TestMethod]
		public void Recurring_MarkedOnAStoredPayment_TheCardIsNotChargedAgain() {
			(Patient patient,Payment payment)=NewStoredPayment();
			CreditCard creditCard=CreateRecurringCard(patient,"tok-1");
			CreditCard creditCardOther=CreateRecurringCard(patient,"tok-2");
			Assert.IsTrue(IsDue(creditCard));
			long creditCardNumSent=0;
			SaveStored(patient,payment,x => {
				SetMark(x,true,creditCard);
				creditCardNumSent=((PaymentToSave)LedgerWindowRig.Call(x,"MakePaymentToSave",-1L)!).CreditCardNum;
			});
			Assert.IsFalse(IsDue(creditCard),"The payment pays this month's charge.");
			Assert.IsTrue(IsDue(creditCardOther));
			Assert.AreEqual(creditCard.CreditCardNum,creditCardNumSent,"And with the ledger saved through the API it is told the card.");
			RecurringCharge recurringCharge=GetRecurringCharges(creditCard).Single();
			Assert.AreEqual(payment.PayNum,recurringCharge.PayNum);
			Assert.AreEqual(patient.PatNum,recurringCharge.PatNum);
			Assert.AreEqual(DateTime.Today,recurringCharge.DateTimeCharge.Date);
			Assert.AreEqual(RecurringChargeStatus.ChargeSuccessful,recurringCharge.ChargeStatus);
			Assert.AreEqual(50,recurringCharge.ChargeAmt,0.001);
			//Saved again, and marked again for the same card: still one.
			SaveStored(patient,payment,x => { });
			SaveStored(patient,payment,x => { SetMark(x,false); SetMark(x,true,creditCard); });
			Assert.AreEqual(1,GetRecurringCharges(creditCard).Count);
			Assert.IsFalse(IsDue(creditCard));
		}

		[TestMethod]
		public void Recurring_MarkedForAnotherCard_TheFirstOneIsDueAgain() {
			(Patient patient,Payment payment)=NewStoredPayment();
			CreditCard creditCard=CreateRecurringCard(patient,"tok-1");
			CreditCard creditCardOther=CreateRecurringCard(patient,"tok-2");
			SaveStored(patient,payment,x => SetMark(x,true,creditCard));
			SaveStored(patient,payment,x => { SetMark(x,false); SetMark(x,true,creditCardOther); });
			Assert.IsTrue(IsDue(creditCard),"One payment pays one card's charge.");
			Assert.IsFalse(IsDue(creditCardOther));
			Assert.AreEqual(0,GetRecurringCharges(creditCard).Single().PayNum,"What was recorded stays, without the payment.");
			Assert.AreEqual(payment.PayNum,GetRecurringCharges(creditCardOther).Single().PayNum);
		}

		///<summary>The mark taken off says that the payment is not the recurring charge's: the card is due. As before.</summary>
		[TestMethod]
		public void Recurring_TheMarkTakenOff_TheCardIsDueAgain() {
			(Patient patient,Payment payment)=NewStoredPayment();
			CreditCard creditCard=CreateRecurringCard(patient,"tok-1");
			SaveStored(patient,payment,x => SetMark(x,true,creditCard));
			SaveStored(patient,payment,x => SetMark(x,false));
			Assert.IsTrue(IsDue(creditCard));
			Assert.AreEqual(1,GetRecurringCharges(creditCard).Count,"What was recorded stays.");
			//and marked once more
			SaveStored(patient,payment,x => SetMark(x,true,creditCard));
			Assert.IsFalse(IsDue(creditCard));
			Assert.AreEqual(1,GetRecurringCharges(creditCard).Count);
		}

		///<summary>A payment that was marked before (an old one, or one marked while the program made no row): its window doesn't know the card, and the list of cards shows any. So Save alone joins
		///it to none; taking the mark off and setting it again asks for the card.</summary>
		[TestMethod]
		public void Recurring_MarkedBefore_SaveAloneGuessesNoCard() {
			(Patient patient,Payment payment)=NewStoredPayment();
			CreditCard creditCard=CreateRecurringCard(patient,"tok-1");
			payment.IsRecurringCC=true;
			payment.RecurringChargeDate=DateTime.Today;
			Payments.Update(payment,true);
			SaveStored(patient,payment,x => { });
			Assert.AreEqual(0,GetRecurringCharges(creditCard).Count);
			Assert.IsTrue(IsDue(creditCard));
			SaveStored(patient,payment,x => { SetMark(x,false); SetMark(x,true,creditCard); });
			Assert.IsFalse(IsDue(creditCard));
		}

		///<summary>As before.</summary>
		[TestMethod]
		public void Recurring_MarkedOnANewPayment_IsJoinedToTheCard() {
			(Patient patient,Payment payment)=NewPayment();
			CreditCard creditCard=CreateRecurringCard(patient,"tok-1");
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					SetMark(formPayment,true,creditCard);
					Assert.AreEqual(true,LedgerWindowRig.Call(formPayment,"SavePaymentToDb"));
				});
			},funcDialog:PressThisMonth);
			Assert.AreEqual(payment.PayNum,GetRecurringCharges(creditCard).Single().PayNum);
			Assert.IsFalse(IsDue(creditCard));
		}

		///<summary>With the ledger saved through the API the approval writes the payment: the recurring charge goes with the card's start, before the window is saved, if it ever is.</summary>
		[TestMethod]
		public void Routed_ASaleForARecurringCharge_NamesItsCardBeforeTheCardIsRun() {
			Patient patient=BPayDb.CreatePatient("RecurRouted");
			BPayDb.CreateProcedure(patient,ProcStat.C,200);
			SetUpPayConnect();
			CreditCard creditCard=CreateRecurringCard(patient,"tok-1");
			WithApi(kit => {
				List<string> listMessages=Sell(patient,x => { SetMark(x,true,creditCard); x.MakePayConnectTransaction(); },x => { },funcDialog:x => PressThisMonth(x) || PressSaveOnAny(x));
				System.Text.Json.Nodes.JsonNode payment=GetBodies(kit,"/Start").Single()["Payment"]!;
				string messages=payment.ToJsonString()+"\n"+string.Join("\n",listMessages);
				Assert.AreEqual(true,(bool?)payment["IsRecurringCharge"],messages);
				Assert.AreEqual(creditCard.CreditCardNum,(long?)payment["CreditCardNum"],messages);
				Assert.AreEqual(DateTime.Today.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),(string?)payment["RecurringChargeDate"],messages);
			});
		}

		///<summary>"Remaining amount is negative" was answered in the split's own window: the save and the card's start say so, and the API doesn't ask it again. Not when the split is on another
		///procedure since, or is for more.</summary>
		[TestMethod]
		public void Routed_ASplitThatOverpaysAndWasConfirmed_IsNotAskedAboutAgain() {
			(Patient patient,Payment payment)=NewPayment(300);
			long procNum=PIn.Long(DataCore.GetScalar("SELECT ProcNum FROM procedurelog WHERE PatNum="+POut.Long(patient.PatNum)));
			long provNum=ProviderT.CreateProvider("OV"+Guid.NewGuid().ToString("N").Substring(0,4));
			Cache.Refresh(InvalidType.Providers);
			DataCore.NonQ("UPDATE procedurelog SET ProvNum="+POut.Long(provNum)+" WHERE ProcNum="+POut.Long(procNum));
			PaySplitT.CreateOne(patient.PatNum,300,payment.PayNum,provNum,procNum:procNum,datePay:DateTime.Today);
			int countAsked=0;
			string messages="";
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),Payments.GetPayment(payment.PayNum),false) { IsNew=false };
				LedgerWindowRig.WithOpen(formPayment,() => {
					bool isAnswered(string method,params object?[] arrayArgs) {
						return ((PaymentToSave)LedgerWindowRig.Call(formPayment,method,arrayArgs)!).ListAnswered.Contains(AdjustmentSaves.CodeOverpaidProcedure);
					}
					List<PaySplit> listPaySplits=LedgerWindowRig.Get<List<PaySplit>>(formPayment,"_listPaySplits");
					PaySplit paySplit=listPaySplits.Single();
					Assert.IsFalse(isAnswered("MakePaymentToSave",-1L),"Nobody was asked.");
					FormPaySplitEdit formPaySplitEdit=new FormPaySplitEdit(Patients.GetFamily(patient.PatNum)) { ListPaySplits=listPaySplits,PaySplitCur=paySplit };
					LedgerWindowRig.WithOpen(formPaySplitEdit,() => {
						Assert.AreEqual(true,LedgerWindowRig.Call(formPaySplitEdit,"IsValid"),messages);
						Assert.IsTrue(formPaySplitEdit.IsOverpaidConfirmed);
						LedgerWindowRig.Call(formPayment,"RememberAnswers",paySplit,formPaySplitEdit);
					});
					Assert.IsTrue(isAnswered("MakePaymentToSave",-1L));
					Assert.IsTrue(isAnswered("MakeCardDraft",CardKinds.Sale,CreditCardSource.PayConnect,300m));
					Assert.IsTrue(isAnswered("MakeCardDraft",CardKinds.Sale,CreditCardSource.PayConnect,250m),"Less than they said it to.");
					Assert.IsFalse(isAnswered("MakeCardDraft",CardKinds.Sale,CreditCardSource.PayConnect,310m),"More than that.");
					paySplit.SplitAmt=310;
					Assert.IsFalse(isAnswered("MakePaymentToSave",-1L));
					paySplit.SplitAmt=300;
					paySplit.ProcNum++;
					Assert.IsFalse(isAnswered("MakePaymentToSave",-1L));
				});
			},text => {
				messages+=text+"\n";
				if(!text.Contains("Remaining amount is negative")) {
					return null;
				}
				countAsked++;
				return DialogResult.OK;
			});
			Assert.AreEqual(1,countAsked);
		}
	}
}

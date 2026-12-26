// BUGS-LEDGER-2 (docs/specs/api-ledger.md, section 9, number 89): work that was paid ahead is owed again when the money is given back after the work was completed. The rules on lists, then with the
// program's own rows on a scratch database; the window is in PrepaidGivenBackWindowTests.cs. The fault itself: PrepaidGivenBackFirstTests.cs. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class PrepaidGivenBackTests {
		#region The rules
		private const long PAT=1;
		private const long PROV=2;
		///<summary>The hidden type, and the visible one for money that is no longer on the work.</summary>
		private const long HIDDEN=90;
		private const long VISIBLE=91;
		private const long CROWN=501;
		private const long BRIDGE=502;
		private static readonly DateTime _datePaid=new DateTime(2026,12,1);
		private List<PaySplit> _listPaySplits=new List<PaySplit>();
		private readonly List<long> _listPayNumsTransfers=new List<long>();

		private PaySplit Add(long payNum,double amt,long procNum,long unearnedType,DateTime date) {
			PaySplit paySplit=new PaySplit { SplitNum=_listPaySplits.Count+1001,PayNum=payNum,PatNum=PAT,ProvNum=PROV,ClinicNum=1,SplitAmt=amt,ProcNum=procNum,UnearnedType=unearnedType,DatePay=date };
			_listPaySplits.Add(paySplit);
			return paySplit;
		}

		///<summary>Paid ahead on December 1, and moved to the work when it was completed. procNum 0: to visible unearned money, as the unused part at a missed visit.</summary>
		private PaySplit AddPaidAhead(long payNum,double amt,long procNum,int dayCompleted) {
			PaySplit paySplit=Add(payNum,amt,0,HIDDEN,_datePaid);
			AddTransfer(payNum+100,amt,procNum,dayCompleted);
			return paySplit;
		}

		private void AddTransfer(long payNum,double amt,long procNum,int dayCompleted) {
			_listPayNumsTransfers.Add(payNum);
			DateTime date=new DateTime(2026,12,dayCompleted);
			Add(payNum,-amt,0,HIDDEN,date);
			Add(payNum,amt,procNum,procNum==0 ? VISIBLE : 0,date);
		}

		///<summary>Gives amt of the split back (or takes a refund back, above 0), and what the rules add to it.</summary>
		private List<PrepaymentReturn> Change(PaySplit paySplit,double amt,DateTime? datePaid=null,bool isProvAllowed=true) {
			DateTime date=new DateTime(2026,12,15);
			PaySplit paySplitChange=Add(300+_listPaySplits.Count,amt,0,HIDDEN,date);
			List<PrepaymentReturn> listReturns=PrepaymentsGivenBack.Plan(new List<PrepaymentChange> { new PrepaymentChange(paySplitChange,amt,paySplit.SplitAmt,datePaid??paySplit.DatePay) },
				_listPaySplits,_listPayNumsTransfers,new List<long> { HIDDEN },VISIBLE,isProvAllowed);
			foreach(PaySplit paySplitNew in listReturns.SelectMany(x => x.ListPaySplits)) {
				paySplitNew.SplitNum=_listPaySplits.Count+1001;
				paySplitNew.PayNum=800;
				paySplitNew.DatePay=date;
				_listPaySplits.Add(paySplitNew);
			}
			Assert.AreEqual(0,listReturns.Sum(x => x.ListPaySplits.Sum(y => y.SplitAmt)),0.001,"Adds up to nothing");
			return listReturns;
		}

		private double On(long procNum) {
			return Math.Round(_listPaySplits.Where(x => x.ProcNum==procNum).Sum(x => x.SplitAmt),2);
		}

		private double Of(long unearnedType) {
			return Math.Round(_listPaySplits.Where(x => x.ProcNum==0 && x.UnearnedType==unearnedType).Sum(x => x.SplitAmt),2);
		}

		private void AssertMoney(string message,double crown,double bridge,double visible,double hidden) {
			Assert.AreEqual(crown+" "+bridge+" "+visible+" "+hidden,On(CROWN)+" "+On(BRIDGE)+" "+Of(VISIBLE)+" "+Of(HIDDEN),message+": crown, bridge, visible unearned, hidden");
		}

		[TestMethod]
		public void AllOfIt_ThenBackAgain() {
			PaySplit paySplit=AddPaidAhead(10,80,CROWN,10);
			PrepaymentReturn prepaymentReturn=Change(paySplit,-80).Single();
			AssertMoney("Refunded",0,0,0,0);
			Assert.AreEqual(80,prepaymentReturn.AmtProcedure,0.001);
			PaySplit paySplitOff=prepaymentReturn.ListPaySplits.Single(x => x.ProcNum==CROWN);
			Assert.AreEqual((-80d,PROV,1L,0L),(paySplitOff.SplitAmt,paySplitOff.ProvNum,paySplitOff.ClinicNum,paySplitOff.UnearnedType),"The opposite of the transfer's");
			prepaymentReturn=Change(new PaySplit { SplitAmt=-80 },80,new DateTime(2026,12,15)).Single();//the refund is voided
			Assert.IsFalse(prepaymentReturn.IsTakenOff);
			AssertMoney("The refund voided",80,0,0,0);
			Change(paySplit,-80);
			AssertMoney("And refunded again",0,0,0,0);
			Assert.AreEqual(0,Change(paySplit,-80).Count,"No more than there was");
		}

		///<summary>Older versions linked the splits of a transfer by FSplitNum: the one that took the money out to the prepayment, and the one on the work to that one. That is not "given back".</summary>
		[TestMethod]
		public void AnOldTransfer_LinkedInItself_IsTakenOffOnce() {
			PaySplit paySplit=AddPaidAhead(10,80,CROWN,10);
			PaySplit paySplitOut=_listPaySplits.Single(x => x.PayNum==110 && x.SplitAmt<0);
			paySplitOut.FSplitNum=paySplit.SplitNum;
			_listPaySplits.Single(x => x.PayNum==110 && x.SplitAmt>0).FSplitNum=paySplitOut.SplitNum;
			PrepaymentReturn prepaymentReturn=Change(paySplit,-80).Single();
			Assert.AreEqual(80,prepaymentReturn.AmtProcedure,0.001);
			AssertMoney("Given back",0,0,0,0);
			Assert.AreEqual(0,Change(paySplit,-80).Count,"A second time: nothing");
		}

		[TestMethod]
		public void InParts() {
			PaySplit paySplit=AddPaidAhead(10,80,CROWN,10);
			Change(paySplit,-30);
			AssertMoney("30 refunded",50,0,0,0);
			Change(paySplit,-50);
			AssertMoney("The rest too",0,0,0,0);
		}

		///<summary>The money that no longer stands on the crown comes off visible unearned money, so that the balance has it.</summary>
		[TestMethod]
		public void MovedSince_TheRestComesOffUnearnedMoney() {
			PaySplit paySplit=AddPaidAhead(10,80,CROWN,10);
			Add(40,-30,CROWN,0,new DateTime(2026,12,12));//staff moved 30 to the bridge
			Add(40,30,BRIDGE,0,new DateTime(2026,12,12));
			PrepaymentReturn prepaymentReturn=Change(paySplit,-80,isProvAllowed:false).Single();
			AssertMoney("Refunded",0,30,-30,0);
			Assert.AreEqual((50d,30d),(prepaymentReturn.AmtProcedure,prepaymentReturn.AmtUnearned));
			Assert.AreEqual(0,prepaymentReturn.ListPaySplits.Single(x => x.UnearnedType==VISIBLE).ProvNum,"Unearned money has no provider with that preference off");
			Change(new PaySplit { SplitAmt=-80 },80,new DateTime(2026,12,15));
			AssertMoney("The refund voided",50,30,0,0);
		}

		[TestMethod]
		public void TwoPrepayments_TheOneOfTheSameAmount_ElseTheWorkCompletedLast() {
			PaySplit paySplitCrown=AddPaidAhead(10,80,CROWN,10);
			PaySplit paySplitBridge=AddPaidAhead(11,50,BRIDGE,12);
			Change(paySplitCrown,-80);
			AssertMoney("The 80",0,50,0,0);
			Change(paySplitBridge,-50);
			AssertMoney("And the 50",0,0,0,0);
			_listPaySplits=new List<PaySplit>();
			_listPayNumsTransfers.Clear();
			PaySplit paySplit=AddPaidAhead(10,80,CROWN,10);
			AddPaidAhead(11,80,BRIDGE,12);
			Change(paySplit,-80);
			AssertMoney("Equal ones",80,0,0,0);
		}

		///<summary>At a missed visit a part pays the broken appointment, and the rest becomes visible unearned money.</summary>
		[TestMethod]
		public void AMissedVisit_BothPartsComeBack() {
			PaySplit paySplit=Add(10,80,0,HIDDEN,_datePaid);
			AddTransfer(110,50,BRIDGE,10);
			AddTransfer(111,30,0,10);
			AssertMoney("Missed",0,50,30,0);
			Change(paySplit,-80);
			AssertMoney("Refunded",0,0,0,0);
		}

		[TestMethod]
		public void NothingToDo() {
			PaySplit paySplit=Add(10,80,0,HIDDEN,_datePaid);
			Assert.AreEqual(0,Change(paySplit,-80).Count,"The money never left the hidden type");
			AddTransfer(110,80,CROWN,10);
			PaySplit paySplitLater=Add(11,80,0,HIDDEN,new DateTime(2026,12,14));
			Assert.AreEqual(0,Change(paySplitLater,-80).Count,"Paid after the work was completed");
			Assert.AreEqual(0,PrepaymentsGivenBack.Plan(new List<PrepaymentChange> { new PrepaymentChange(new PaySplit { PatNum=PAT,ProvNum=PROV,SplitAmt=-80,UnearnedType=HIDDEN,ProcNum=BRIDGE },-80,80,_datePaid) },
				_listPaySplits,_listPayNumsTransfers,new List<long> { HIDDEN },VISIBLE,true).Count,"Still on planned work");
		}

		///<summary>A refund that nobody knows the payment of takes off only what the hidden type is short of.</summary>
		[TestMethod]
		public void TheDayPaidIsNotKnown() {
			PaySplit paySplit=AddPaidAhead(10,80,CROWN,10);
			Add(11,50,0,HIDDEN,_datePaid);//paid ahead, for no work yet
			Change(new PaySplit { SplitAmt=-50 },-50,DateTime.MinValue);
			AssertMoney("The 50 that no work has used",80,0,0,0);
			Change(paySplit,-80,DateTime.MinValue);
			AssertMoney("The 80",0,0,0,0);
		}

		[TestMethod]
		public void AChangedPayment_OnlyWhatIsLess() {
			List<long> listTypes=new List<long> { HIDDEN };
			PaySplit paySplit=Add(10,80,0,HIDDEN,_datePaid);
			PaySplit paySplit2=Add(10,40,0,HIDDEN,_datePaid);
			List<PaySplit> listOld=new List<PaySplit> { paySplit,paySplit2 };
			string get(params PaySplit[] arrayNew) => string.Join(" ",PrepaymentsGivenBack.ForEdit(listOld,arrayNew.ToList(),_datePaid,listTypes).Select(x => x.Amt));
			PaySplit with(PaySplit paySplitOld,Action<PaySplit> action) {
				PaySplit paySplitNew=paySplitOld.Copy();
				action(paySplitNew);
				return paySplitNew;
			}
			Assert.AreEqual("",get(paySplit,paySplit2),"Not changed");
			Assert.AreEqual("-30",get(with(paySplit,x => x.SplitAmt=50),paySplit2),"Lowered");
			Assert.AreEqual("-40",get(paySplit),"Taken off");
			Assert.AreEqual("",get(with(paySplit,x => x.ProvNum=7),paySplit2),"Another provider");
			Assert.AreEqual("",get(with(paySplit,x => x.SplitAmt=100),with(paySplit2,x => x.SplitAmt=20)),"From one to the other");
			Assert.AreEqual("-80",get(with(paySplit,x => { x.ProcNum=CROWN; x.UnearnedType=0; }),paySplit2),"Put on the work by hand: it would stand there twice");
			Assert.AreEqual("",string.Join(" ",PrepaymentsGivenBack.ForNew(new List<PaySplit> { paySplit },DateTime.MinValue).Select(x => x.Amt)),"New money paid ahead");
		}
		#endregion The rules

		#region Words
		private static string Sentence(bool isDone,params PrepaymentReturn[] arrayReturns) {
			List<Procedure> listProcedures=new List<Procedure> { new Procedure { ProcNum=CROWN,CodeNum=1,ProcDate=new DateTime(2026,12,10) },new Procedure { ProcNum=BRIDGE,CodeNum=2,ProcDate=new DateTime(2026,12,12) } };
			return PrepaymentsGivenBack.GetSentence(arrayReturns.ToList(),listProcedures,x => x==1 ? "D2740" : "D6240",isDone);
		}

		private static PrepaymentReturn Return(long procNum,double amtProcedure,double amtUnearned=0) {
			return new PrepaymentReturn { PaySplitWork=new PaySplit { ProcNum=procNum },IsTakenOff=true,AmtProcedure=amtProcedure,AmtUnearned=amtUnearned };
		}

		[TestMethod]
		public void WhatStaffRead() {
			BPayDb.UseEnglishCulture();
			Assert.AreEqual("This money was paid ahead for work that is completed: D2740 of 12/10/2026 will be owed again, $80.00.",Sentence(false,Return(CROWN,80)));
			Assert.AreEqual("This money was paid ahead for work that is completed: D2740 of 12/10/2026 is owed again, $80.00.",Sentence(true,Return(CROWN,80)));
			Assert.AreEqual("This money was paid ahead for work that is completed: D2740 of 12/10/2026 will be owed again, $50.00. $30.00 will come off the patient's unearned money.",
				Sentence(false,Return(CROWN,50,30)));
			Assert.AreEqual("This money was paid ahead for work that is completed. These will be owed again:\r\nD2740 of 12/10/2026, $80.00\r\nD6240 of 12/12/2026, $120.00",
				Sentence(false,Return(CROWN,80),Return(BRIDGE,120)));
			Assert.AreEqual("This money was paid ahead and has been used since. $30.00 will come off the patient's unearned money.",Sentence(false,Return(0,0,30)));
			Assert.AreEqual("",Sentence(false));
			PrepaymentReturn prepaymentReturn=Return(CROWN,80);
			prepaymentReturn.IsTakenOff=false;
			Assert.AreEqual("",Sentence(false,prepaymentReturn),"Nothing is owed again");
		}

		[TestMethod]
		public void TheAuditTrail_NamesNobody() {
			BPayDb.UseEnglishCulture();
			Assert.AreEqual("Automatic transfer: $80.00 taken off procedure #501, because the money paid ahead for it was given back (payment #12 voided).",
				PrepaymentsGivenBack.GetLogText(Return(CROWN,80),"payment #12 voided"));
			Assert.AreEqual("Automatic transfer: $80.00 taken off procedure #501, $30.00 of it from unearned money, because the money paid ahead for it was given back (payment #12 voided).",
				PrepaymentsGivenBack.GetLogText(Return(CROWN,50,30),"payment #12 voided"));
		}
		#endregion Words

		#region With the program's own rows
		private static void Begin() {
			BPayDb.Begin();
			Security.CurUser=Security.CurUser??new Userod();
		}

		private static List<Payment> GetAdded(PrepaidWork prepaidWork,long payNumLast) {
			return Payments.Refresh(prepaidWork.PatientCur.PatNum).FindAll(x => x.PayNum>payNumLast && x.PayType==0);
		}

		[TestMethod]
		[DataRow("void")]
		[DataRow("return")]
		[DataRow("delete")]
		public void TheWorkIsOwedAgain(string way) {
			Begin();
			using PrepaidWork prepaidWork=new PrepaidWork();
			Procedure procedure=prepaidWork.Plan(80);
			Payment payment=prepaidWork.PayAhead(14,procedure);
			prepaidWork.Complete(procedure,5);
			string rowsBefore=string.Join("|",PaySplits.GetForPats(new List<long> { prepaidWork.PatientCur.PatNum }).FindAll(x => x.PayNum!=payment.PayNum).Select(x => x.SplitNum+" "+x.SplitAmt+" "+x.DatePay));
			long payNumLast=PrepaidWork.GetPayNumLast();
			if(way=="void") {
				PrepaidWork.Void(payment);
			}
			else if(way=="return") {
				Payments.InsertReturnXWebPayment(payment,"synthetic return",-80);
			}
			else {
				Payments.Delete(payment.PayNum);
			}
			Assert.AreEqual(80,prepaidWork.GetBalance(),0.001,"BalTotal");
			Assert.AreEqual(0,prepaidWork.GetHidden(),0.001,"The hidden type");
			Assert.AreEqual(0,prepaidWork.GetPaid(procedure),0.001,"On the work");
			Payment paymentTransfer=GetAdded(prepaidWork,payNumLast).Single();
			Assert.AreEqual((DateTime.Today,0d,PrepaymentsGivenBack.NOTE_RETURN),(paymentTransfer.PayDate.Date,paymentTransfer.PayAmt,paymentTransfer.PayNote));
			Assert.IsTrue(PaySplits.GetForPayment(paymentTransfer.PayNum).All(x => x.DatePay.Date==DateTime.Today));
			Assert.AreEqual(rowsBefore,string.Join("|",PaySplits.GetForPats(new List<long> { prepaidWork.PatientCur.PatNum }).FindAll(x => x.PayNum<=payNumLast && x.PayNum!=payment.PayNum)
				.Select(x => x.SplitNum+" "+x.SplitAmt+" "+x.DatePay)),"The transfer of the older day doesn't change");
			string log=DataCore.GetScalar("SELECT LogText FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.PaymentCreate)+" AND PatNum="+POut.Long(prepaidWork.PatientCur.PatNum)
				+" ORDER BY SecurityLogNum DESC LIMIT 1");
			Assert.AreEqual("Automatic transfer: $80.00 taken off procedure #"+procedure.ProcNum+", because the money paid ahead for it was given back (payment #"+payment.PayNum
				+(way=="void" ? " voided" : way=="return" ? " refunded" : " deleted")+").",log);
		}

		///<summary>The preference's type is one that the account shows: the balance has the money already.</summary>
		[TestMethod]
		public void AVisibleType_NothingIsWritten() {
			Begin();
			using PrepaidWork prepaidWork=new PrepaidWork(isHidden:false);
			Procedure procedure=prepaidWork.Plan(80);
			Payment payment=prepaidWork.PayAhead(14,procedure);
			prepaidWork.Complete(procedure);
			long payNumLast=PrepaidWork.GetPayNumLast();
			PrepaidWork.Void(payment);
			Assert.AreEqual(80,prepaidWork.GetBalance(),0.001);
			Assert.AreEqual(0,GetAdded(prepaidWork,payNumLast).Count);
		}

		[TestMethod]
		public void BeforeTheWorkIsCompleted_NothingIsWritten() {
			Begin();
			using PrepaidWork prepaidWork=new PrepaidWork();
			Procedure procedure=prepaidWork.Plan(80);
			Payment payment=prepaidWork.PayAhead(14,procedure);
			long payNumLast=PrepaidWork.GetPayNumLast();
			PrepaidWork.Void(payment);
			Assert.AreEqual(0,GetAdded(prepaidWork,payNumLast).Count);
			prepaidWork.Complete(procedure);
			Assert.AreEqual(80,prepaidWork.GetBalance(),0.001,"Completed without money");
		}

		///<summary>One payment for two procedures: both are owed again. Then the void itself is voided: both are paid again.</summary>
		[TestMethod]
		public void TwoProcedures_AndAVoidOfTheRefund() {
			Begin();
			using PrepaidWork prepaidWork=new PrepaidWork();
			Procedure procedure=prepaidWork.Plan(80);
			Procedure procedure2=prepaidWork.Plan(120);
			Payment payment=prepaidWork.PayAhead(14,procedure,procedure2);
			prepaidWork.Complete(procedure,5);
			prepaidWork.Complete(procedure2,3);
			List<PrepaymentReturn> listReturns=new List<PrepaymentReturn>();
			Payment paymentReturn=Payments.InsertReturnXWebPayment(payment,"synthetic return",-200,listReturns:listReturns);
			Assert.AreEqual(200,prepaidWork.GetBalance(),0.001);
			Assert.AreEqual(0,prepaidWork.GetHidden(),0.001);
			string sentence=PrepaymentsGivenBack.GetSentence(listReturns,isDone:true);
			StringAssert.Contains(sentence,"$80.00");
			StringAssert.Contains(sentence,"$120.00");
			PrepaidWork.Void(paymentReturn);
			Assert.AreEqual(0,prepaidWork.GetBalance(),0.001);
			Assert.AreEqual(0,prepaidWork.GetHidden(),0.001);
			Assert.AreEqual(80,prepaidWork.GetPaid(procedure),0.001);
			Assert.AreEqual(120,prepaidWork.GetPaid(procedure2),0.001);
		}
		#endregion With the program's own rows
	}
}

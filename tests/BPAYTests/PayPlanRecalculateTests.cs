// Recalculate of an old payment plan: whatever was paid, and however it is counted, the principal of all its charges is the plan's principal. Made-up plans only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.SheetFramework;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class PayPlanRecalculateTests {
		private static readonly DateTime _dateToday=DateTime.Today;
		private Patient _patient=null!;
		private Family _family=null!;
		private PayPlan _payPlan=null!;

		[TestInitialize]
		public void TestInitialize() {
			_patient=BPayDb.CreatePatient("Recalculate");
			_family=Patients.GetFamily(_patient.PatNum);
			_payPlan=PayPlanT.CreatePayPlanNoCharges(_patient.PatNum,0,_dateToday,_patient.PatNum);
		}

		///<summary>A plan with its schedule. countCharged: how many of its payments were due by today.</summary>
		private (PayPlanTerms terms,List<PayPlanCharge> listCharges) MakePlan(double principal,int payCount,int countCharged,double apr=0,double downPayment=0,bool isByAmount=false) {
			PayPlanTerms payPlanTerms=new PayPlanTerms { PrincipalAmount=principal,DownPayment=downPayment,APR=apr,PayCount=payCount,DateFirstPayment=_dateToday.AddMonths(1-countCharged),
				Frequency=PayPlanFrequency.Monthly,RoundDec=2,DateInterestStart=DateTime.MinValue };
			payPlanTerms.PeriodPayment=PayPlanEdit.CalculatePeriodPayment(apr,PayPlanFrequency.Monthly,0,payCount,2,principal,downPayment);
			if(isByAmount) {
				payPlanTerms.PayCount=0;//the window has either of them
			}
			List<PayPlanCharge> listPayPlanCharges=new List<PayPlanCharge>();
			PayPlanEdit.CreateScheduleCharges(payPlanTerms,_payPlan,_family,0,0,listPayPlanCharges);
			return (payPlanTerms,listPayPlanCharges);
		}

		private PayPlanEdit.PayPlanRecalculationData Recalculate(PayPlanTerms payPlanTerms,List<PayPlanCharge> listPayPlanCharges,double paid,bool isPrepay,bool isRecalculateInterest) {
			List<PaySplit> listPaySplits=new List<PaySplit>();
			if(paid>0) {
				listPaySplits.Add(new PaySplit { PatNum=_patient.PatNum,SplitAmt=paid,DatePay=_dateToday,PayPlanNum=_payPlan.PayPlanNum });
			}
			PayPlanEdit.PayPlanRecalculationData payPlanRecalculationData=PayPlanEdit.PayPlanRecalculationData.CreateRecalculationData(payPlanTerms,_payPlan,_family,0,0,listPayPlanCharges,listPaySplits,isPrepay,
				isRecalculateInterest);
			PayPlanEdit.RecalculateScheduleCharges(payPlanTerms,payPlanRecalculationData);
			return payPlanRecalculationData;
		}

		private static string Describe(List<PayPlanCharge> listPayPlanCharges) {
			return string.Join(" ",listPayPlanCharges.Select(x => Math.Round((decimal)x.Principal,2).ToString("0.00")));
		}

		///<summary>300.00 in three charges, one of them due, 250.00 paid: it made 100 + 150 + 0 + 100 = 350.00, as the last charge took all that was left and not only what was not paid ahead.</summary>
		[TestMethod]
		public void Prepay_TheLastCharge_IsWhatWasNotPaidAhead() {
			(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(300,3,1);
			Recalculate(terms,listCharges,250,isPrepay:true,isRecalculateInterest:false);
			Assert.AreEqual("100.00 150.00 0.00 50.00",Describe(listCharges));
		}

		///<summary>The same with "pay on principal" was right, and stays.</summary>
		[TestMethod]
		public void PayOnPrincipal_TheSamePlan_IsAsBefore() {
			(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(300,3,1);
			Recalculate(terms,listCharges,250,isPrepay:false,isRecalculateInterest:false);
			Assert.AreEqual(300m,listCharges.Sum(x => (decimal)x.Principal));
			Assert.IsTrue(listCharges.All(x => x.Principal>=0),Describe(listCharges));
		}

		///<summary>More was paid than the principal that is left, which the window lets through while interest is still open. Only the principal that is left is charged, and the rest stands as paid ahead: no charge takes anything back.</summary>
		[TestMethod]
		public void MoreWasPaidThanPrincipalIsLeft_NoMoreIsCharged() {
			foreach(bool isPrepay in new[] { true,false }) {
				(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(300,3,1);
				Recalculate(terms,listCharges,350,isPrepay,isRecalculateInterest:false);
				Assert.AreEqual(isPrepay ? "100.00 200.00 0.00 0.00" : "100.00 200.00",Describe(listCharges));
				Assert.AreEqual(-50,PayPlans.GetBalance(_payPlan.PayPlanNum,listCharges,new List<PaySplit> { new PaySplit { SplitAmt=350,DatePay=_dateToday,PayPlanNum=_payPlan.PayPlanNum } }),0.001,"Paid ahead.");
			}
		}

		private List<PayPlanCharge> StoreCharges(params (int days,double principal,double interest)[] arrayCharges) {
			foreach((int days,double principal,double interest) in arrayCharges) {
				PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=_payPlan.PayPlanNum,PatNum=_patient.PatNum,Guarantor=_patient.PatNum,ChargeDate=_dateToday.AddDays(days),Principal=principal,Interest=interest,
					ChargeType=PayPlanChargeType.Debit,Note="",ProvNum=_patient.PriProv });
			}
			return PayPlanCharges.GetForPayPlan(_payPlan.PayPlanNum);
		}

		///<summary>A charge with a principal below 0 beside its interest is a charge, not an adjustment: 300.00 and 33.44 interest in four charges, two of them due, as Recalculate leaves them.</summary>
		private List<PayPlanCharge> StorePlanWithSuchACharge() {
			return StoreCharges((-30,100,10),(-1,-8.01,16.44),(30,100,5),(60,108.01,2));
		}

		///<summary>Recalculate itself makes such charges, and they count as what they are.</summary>
		[TestMethod]
		public void Prepay_EndingInsideTheInterestOfACharge_LeavesACharge() {
			for(int paid=100;paid<1000;paid++) {
				(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(1000,10,1,apr:18);
				Recalculate(terms,listCharges,paid,isPrepay:true,isRecalculateInterest:false);
				PayPlanCharge? payPlanCharge=listCharges.FirstOrDefault(x => x.Principal<0 && x.Interest>0);
				if(payPlanCharge!=null) {
					Assert.IsFalse(PayPlanEdit.IsAdjustment(payPlanCharge));
					Assert.IsFalse(payPlanCharge.IsDebitAdjustment);
					return;
				}
			}
			Assert.Fail("No plan had such a charge.");
		}

		[TestMethod]
		public void AnAdjustment_IsADebitThatOnlyTakesPrincipalBack() {
			Assert.IsTrue(PayPlanEdit.IsAdjustment(new PayPlanCharge { ChargeType=PayPlanChargeType.Debit,Principal=-20 }));
			Assert.IsFalse(PayPlanEdit.IsAdjustment(new PayPlanCharge { ChargeType=PayPlanChargeType.Debit,Principal=-20,Interest=1 }));
			Assert.IsFalse(PayPlanEdit.IsAdjustment(new PayPlanCharge { ChargeType=PayPlanChargeType.Debit,Principal=0 }));
			Assert.IsFalse(PayPlanEdit.IsAdjustment(new PayPlanCharge { ChargeType=PayPlanChargeType.Credit,Principal=-20 }));
		}

		///<summary>The plan's window: the sums, the charge's line, and the charge opened from it.</summary>
		[TestMethod]
		public void TheWindow_CountsTheInterestOfSuchACharge() {
			StorePlanWithSuchACharge();
			LedgerWindowRig.Run(() => {
				FormPayPlan formPayPlan=new FormPayPlan(_payPlan);
				LedgerWindowRig.WithOpen(formPayPlan,() => {
					string GetText(string control) {
						return LedgerWindowRig.Get<Control>(formPayPlan,control).Text;
					}
					Assert.AreEqual("300.00",GetText("textAmount"));
					Assert.AreEqual("333.44",GetText("textTotalCost"));
					Assert.AreEqual(33.44,LedgerWindowRig.Get<double>(formPayPlan,"_totInt"),0.001);
					Assert.AreEqual("91.99 26.44 118.43 0.00",GetText("textPrincipal")+" "+GetText("textInterest")+" "+GetText("textDue")+" "+GetText("textAdjustment"),"Due by today.");
					GridRow gridRow=LedgerWindowRig.Get<GridOD>(formPayPlan,"gridCharges").ListGridRows[1];
					Assert.AreEqual("-8.01|16.44|8.43|||118.43",string.Join("|",gridRow.Cells.Skip(3).Take(6).Select(x => x.Text)));
				});
				FormPayPlanChargeEdit formPayPlanChargeEdit=new FormPayPlanChargeEdit(PayPlanCharges.GetForPayPlan(_payPlan.PayPlanNum).Single(x => x.Principal<0),_payPlan);
				LedgerWindowRig.WithOpen(formPayPlanChargeEdit,() => {
					Assert.IsTrue(LedgerWindowRig.Get<Control>(formPayPlanChargeEdit,"textInterest").Visible);
					LedgerWindowRig.Call(formPayPlanChargeEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formPayPlanChargeEdit.DialogResult);
				});
			});
		}

		///<summary>300.00 and 60.00 interest in three charges, one due, and 350.00 paid: 10.00 are still to come, as the interest is kept. All of the interest to come was dropped, and the practice owed 50.00.</summary>
		[TestMethod]
		public void InterestKept_MoreWasPaidThanPrincipalIsLeft_TheInterestIsStillOwed() {
			foreach(bool isPrepay in new[] { true,false }) {
				(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(300,3,1);
				terms.APR=12;
				listCharges.ForEach(x => x.Interest=20);
				for(int i=0;i<2;i++) {//a second time changes nothing
					Recalculate(terms,listCharges,350,isPrepay,isRecalculateInterest:false);
					string text=(isPrepay ? "Prepay: " : "Pay on principal: ")+Describe(listCharges);
					Assert.AreEqual(300m,listCharges.Sum(x => (decimal)x.Principal),text);
					Assert.AreEqual(60m,listCharges.Sum(x => (decimal)x.Interest),text);
					Assert.IsFalse(listCharges.Any(x => x.Principal<0),text);
				}
			}
		}

		///<summary>Without interest for the first two charges, and its principal paid off before the interest begins: there is none to pay, neither at once nor later. When the next charge is on that day or after it, the interest stays.</summary>
		[TestMethod]
		public void InterestKept_PaidOffBeforeTheInterestBegins_HasNone() {
			foreach((int monthsToStart,decimal expected) in new[] { (2,0m),(1,20m) }) {
				(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(300,3,1);
				terms.APR=12;
				terms.DateInterestStart=_dateToday.AddMonths(monthsToStart);
				listCharges.Last().Interest=20;
				Recalculate(terms,listCharges,310,isPrepay:false,isRecalculateInterest:false);
				Assert.AreEqual(300m,listCharges.Sum(x => (decimal)x.Principal));
				Assert.AreEqual(expected,listCharges.Sum(x => (decimal)x.Interest),"Interest begins in "+monthsToStart+" months.");
			}
		}

		///<summary>0.04 of interest that is gone by rounding, as the interest on what is overdue takes its place, in a plan whose interest has no first day: there is nothing to say, and no day to name.</summary>
		[TestMethod]
		public void InterestKept_GoneByRounding_IsNotSaidToFallAway() {
			(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(10,2,1);
			terms.APR=0.1;
			listCharges.Last().Interest=0.04;
			PayPlanEdit.PayPlanRecalculationData payPlanRecalculationData=Recalculate(terms,listCharges,0,isPrepay:true,isRecalculateInterest:false);
			Assert.AreEqual(0d,listCharges.Sum(x => x.Interest),0.001);
			Assert.AreEqual(0d,payPlanRecalculationData.InterestFallenAway,0.001);
		}

		///<summary>The window says so, once, and only when interest was to be kept.</summary>
		[TestMethod]
		public void InterestKept_PaidOffBeforeTheInterestBegins_TheWindowSaysSo() {
			StoreCharges((0,100,0),(30,100,0),(60,100,20));
			Payment payment=PaymentT.MakePaymentNoSplits(_patient.PatNum,310,_dateToday);
			PaySplitT.CreateOne(_patient.PatNum,310,payment.PayNum,_patient.PriProv,datePay:_dateToday,payPlanNum:_payPlan.PayPlanNum);
			foreach(bool isRecalculateInterest in new[] { false,true }) {
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayPlan formPayPlan=new FormPayPlan(_payPlan);
					LedgerWindowRig.WithOpen(formPayPlan,() => {
						foreach((string control,string text) in new[] { ("textAPR","12"),("textPaymentCount","3"),("textPeriodPayment",""),("textDateInterestStart",_dateToday.AddDays(60).ToShortDateString()) }) {
							LedgerWindowRig.Get<Control>(formPayPlan,control).Text=text;
						}
						LedgerWindowRig.Set(formPayPlan,"_formPayPlanRecalculate",new FormPayPlanRecalculate { IsPrepay=false,IsRecalculateInterest=isRecalculateInterest });
						LedgerWindowRig.Call(formPayPlan,"CreateOrRecalculateScheduleCharges",true);
						Assert.AreEqual("300.00",LedgerWindowRig.Get<Control>(formPayPlan,"textTotalCost").Text);
					});
				},text => DialogResult.OK);
				string expected=20d.ToString("c")+" of interest was still to come. It falls away, because the plan now ends before its interest begins on "+_dateToday.AddDays(60).ToShortDateString()+".";
				Assert.AreEqual(isRecalculateInterest ? 0 : 1,listMessages.Count(x => x.Contains(expected)),string.Join("\n",listMessages));
				Assert.AreEqual(isRecalculateInterest ? 0 : 1,listMessages.Count(x => x.Contains("still to come")),string.Join("\n",listMessages));
			}
		}

		///<summary>386.35 at 7% in payments of 23.94, the first one paid: each share of the interest was rounded up, and a charge more came at the end, of 0.02 and interest of -0.07.</summary>
		[TestMethod]
		public void InterestKept_TheRoundedShares_LeaveNoInterestBelowZero() {
			(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(386.35,17,1,apr:7,isByAmount:true);
			Recalculate(terms,listCharges,23.94,isPrepay:false,isRecalculateInterest:false);
			Assert.AreEqual(17,listCharges.Count);
			Assert.IsTrue(listCharges.All(x => x.Interest>=0),string.Join(" ",listCharges.Select(x => x.Interest)));
			Assert.AreEqual("386.35 20.58",Math.Round(listCharges.Sum(x => (decimal)x.Principal),2)+" "+Math.Round(listCharges.Sum(x => (decimal)x.Interest),2));
		}

		///<summary>1,200.00 at 5% in 12 payments of 102.73, two due and three paid: the third is prepaid, whole. As the sums of doubles were a hair apart, it became -4.18 and 3.76 of interest, and the last charge had 102.27 of principal.</summary>
		[TestMethod]
		public void Prepay_OfWholePayments_LeavesNothingOfThem() {
			(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(1200,12,2,apr:5);
			Recalculate(terms,listCharges,308.19,isPrepay:true,isRecalculateInterest:true);
			Assert.AreEqual(13,listCharges.Count,"Two due, the one for what was paid ahead, and ten to come.");
			Assert.AreEqual("102.73 0.00 0.00 Prepaid",listCharges[2].Principal.ToString("0.00")+" "+listCharges[3].Principal.ToString("0.00")+" "+listCharges[3].Interest.ToString("0.00")+" "+listCharges[3].Note);
			Assert.AreEqual("97.97 0.41",listCharges.Last().Principal.ToString("0.00")+" "+listCharges.Last().Interest.ToString("0.00"));
		}

		///<summary>All principal is due and not all of it paid, and there is a charge with the interest: it is not replaced by the interest on what is overdue.</summary>
		[TestMethod]
		public void InterestKept_LessWasPaidThanIsDue_TheInterestStays() {
			(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(300,3,3,apr:0);
			terms.APR=12;
			listCharges.Add(new PayPlanCharge { PayPlanNum=_payPlan.PayPlanNum,PatNum=_patient.PatNum,Guarantor=_patient.PatNum,ChargeType=PayPlanChargeType.Debit,ChargeDate=_dateToday.AddMonths(1),Interest=60,Note="" });
			Recalculate(terms,listCharges,250,isPrepay:true,isRecalculateInterest:false);
			Assert.AreEqual(60m,listCharges.Sum(x => (decimal)x.Interest));
		}

		///<summary>300.00 in three charges, one due, 350.00 paid and recalculated as a prepayment, stored, in its window: 50.00 paid ahead, and after Clear the Total Amount is the treatment's.</summary>
		[TestMethod]
		public void MoreWasPaidThanPrincipalIsLeft_TheWindowShowsItPaidAhead_AndClearGivesTheTotalBack() {
			(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(300,3,1);
			Recalculate(terms,listCharges,350,isPrepay:true,isRecalculateInterest:false);
			listCharges.ForEach(x => PayPlanCharges.Insert(x));
			Payment payment=PaymentT.MakePaymentNoSplits(_patient.PatNum,350,_dateToday);
			PaySplitT.CreateOne(_patient.PatNum,350,payment.PayNum,_patient.PriProv,datePay:_dateToday,payPlanNum:_payPlan.PayPlanNum);
			LedgerWindowRig.Run(() => {
				FormPayPlan formPayPlan=new FormPayPlan(_payPlan);
				LedgerWindowRig.WithOpen(formPayPlan,() => {
					string GetText(string control) {
						return LedgerWindowRig.Get<Control>(formPayPlan,control).Text;
					}
					Assert.AreEqual("300.00 300.00 350.00 -50.00",GetText("textAmount")+" "+GetText("textPrincipal")+" "+GetText("textPayment")+" "+GetText("textBalance"));
					LedgerWindowRig.Call(formPayPlan,"butClear_Click");
					Assert.AreEqual("300.00",GetText("textAmount"));
				});
			},text => DialogResult.Yes);
		}

		///<summary>The last charge of a plan that was recalculated before may take principal back and have no interest: nothing tells it from an adjustment, and the sums are right with it.</summary>
		[TestMethod]
		public void TheWindow_ALastChargeBelowZero_LeavesTheSumsRight() {
			StoreCharges((-30,100,10),(0,250,0),(30,-50,0));
			LedgerWindowRig.Run(() => {
				FormPayPlan formPayPlan=new FormPayPlan(_payPlan);
				LedgerWindowRig.WithOpen(formPayPlan,() => {
					Assert.AreEqual("300.00",LedgerWindowRig.Get<Control>(formPayPlan,"textAmount").Text);
					Assert.AreEqual("310.00",LedgerWindowRig.Get<Control>(formPayPlan,"textTotalCost").Text);
					Assert.AreEqual("310.00",LedgerWindowRig.Get<GridOD>(formPayPlan,"gridCharges").ListGridRows[2].Cells[8].Text);
				});
			});
		}

		///<summary>The printed plan: the same line, and a balance that ends at all that is to be paid.</summary>
		[TestMethod]
		public void ThePaper_CountsTheInterestOfSuchACharge() {
			StorePlanWithSuchACharge();
			Sheet sheet=PayPlans.PayPlanToSheet(_payPlan);
			Assert.AreEqual(33.44,Convert.ToDouble(SheetParameter.GetParamByName(sheet.Parameters,"totalFinanceCharge").ParamValue),0.001);
			Assert.AreEqual("333.44",SheetParameter.GetParamByName(sheet.Parameters,"totalCostOfLoan").ParamValue.ToString());
			using DataTable table=SheetDataTableUtil.GetDataTableForGridType(sheet,null,"PayPlanMain",null,null);
			Assert.AreEqual("110.00 118.43 223.43 333.44",string.Join(" ",table.Rows.Cast<DataRow>().Take(4).Select(x => x["Balance"])));
			Assert.AreEqual("-8.01 16.44 8.43 0.00",string.Join(" ",new[] { "Principal","Interest","Due","Adjustment" }.Select(x => table.Rows[1][x])));
			Assert.AreEqual("300.00 33.44 333.44",string.Join(" ",new[] { "Principal","Interest","Due" }.Select(x => table.Rows[4][x])),"The row of the sums.");
		}

		///<summary>A charge whose principal is further below 0 than its interest is lowers the printed balance.</summary>
		[TestMethod]
		public void ThePaper_TakesAChargeBelowZeroFromTheBalance() {
			StoreCharges((-30,100,10),(-1,-20,5),(30,220,0));
			using DataTable table=SheetDataTableUtil.GetDataTableForGridType(PayPlans.PayPlanToSheet(_payPlan),null,"PayPlanMain",null,null);
			Assert.AreEqual("110.00 95.00 315.00",string.Join(" ",table.Rows.Cast<DataRow>().Take(3).Select(x => x["Balance"])));
		}

		///<summary>An adjustment goes onto the charges to come and puts the earlier adjustments in order again; a charge with interest stays as it is.</summary>
		[TestMethod]
		public void AddingAnAdjustment_KeepsSuchACharge() {
			PayPlanCharge NewDebit(int months,double principal,double interest) {
				return new PayPlanCharge { ChargeType=PayPlanChargeType.Debit,ChargeDate=_dateToday.AddMonths(months),Principal=principal,Interest=interest,Note="" };
			}
			PayPlanCharge payPlanCharge=NewDebit(1,-8.01,16.44);
			List<PayPlanCharge> listPayPlanCharges=new List<PayPlanCharge> { payPlanCharge,NewDebit(2,100,5),NewDebit(3,108.01,2),NewDebit(3,-10,0) };
			listPayPlanCharges=PayPlanEdit.CreatePayPlanAdjustments(-20,listPayPlanCharges,totalNegFutureAdjs:-10);
			CollectionAssert.Contains(listPayPlanCharges,payPlanCharge);
			Assert.AreEqual(23.44m,listPayPlanCharges.Sum(x => (decimal)x.Interest));
			Assert.AreEqual(-30m,listPayPlanCharges.Where(x => PayPlanEdit.IsAdjustment(x)).Sum(x => (decimal)x.Principal));
			Assert.AreEqual(170m,listPayPlanCharges.Sum(x => (decimal)x.Principal));
		}

		///<summary>What a payment is asked for by today: 110.00 of the first charge, and of such a charge its interest less the principal that it takes back, 8.43.</summary>
		[TestMethod]
		public void APayment_IsAskedForTheInterestOfSuchACharge() {
			StorePlanWithSuchACharge();
			PaymentEdit.LoadData loadData=new PaymentEdit.LoadData { ConstructChargesData=PaymentEdit.GetConstructChargesData(_patient.PatNum,new List<long> { _patient.PatNum }) };
			List<AccountEntry> listAccountEntries=PaymentEdit.ConstructAndLinkChargeCredits(_patient.PatNum,new List<long> { _patient.PatNum },loadData:loadData).ListAccountEntries;
			Assert.AreEqual(18.43m,listAccountEntries.OfType<FauxAccountEntry>().Where(x => x.Interest>0).Sum(x => x.AmountEnd));
			Assert.AreEqual(118.43m,listAccountEntries.OfType<FauxAccountEntry>().Sum(x => x.AmountEnd));
		}

		///<summary>Over many made-up plans: with and without interest, by the number of payments or by their amount, with a down payment or none, one to all payments due, and nothing to too much paid.</summary>
		[TestMethod]
		[Timeout(600000)]
		public void ThePrincipalOfAllCharges_IsThePlans() {
			Random random=new Random(20270101);
			List<string> listWrong=new List<string>();
			int countPaidAhead=0;
			for(int i=0;i<6000;i++) {
				double principal=random.Next(2000,600000)/100d;
				int payCount=random.Next(1,25);
				int countCharged=random.Next(1,payCount+1);
				double apr=new[] { 0,0,3.5,7,12,18 }[random.Next(6)];
				double downPayment=random.Next(4)==0 ? Math.Round(principal*random.Next(1,40)/100,2) : 0;
				bool isByAmount=random.Next(3)==0;
				bool isPrepay=random.Next(3)!=0;
				bool isRecalculateInterest=random.Next(2)==0;
				(PayPlanTerms terms,List<PayPlanCharge> listCharges)=MakePlan(principal,payCount,countCharged,apr,downPayment,isByAmount);
				double due=listCharges.Where(x => x.ChargeDate<=_dateToday).Sum(x => x.Principal+x.Interest);
				double total=listCharges.Sum(x => x.Principal+x.Interest);
				decimal interestBefore=Math.Round(listCharges.Sum(x => (decimal)x.Interest),2);
				double paid=Math.Round(random.Next(5) switch { 0 => 0,1 => due*random.NextDouble(),2 => due,3 => due+(total-due)*random.NextDouble(),_ => total*(1+random.NextDouble()/3) },2);
				Recalculate(terms,listCharges,paid,isPrepay,isRecalculateInterest);
				countPaidAhead+=paid>due ? 1 : 0;
				decimal sum=listCharges.Any(x => !double.IsFinite(x.Principal) || !double.IsFinite(x.Interest)) ? -1 : Math.Round(listCharges.Sum(x => (decimal)x.Principal),2);
				decimal interest=sum==-1 ? 0 : Math.Round(listCharges.Sum(x => (decimal)x.Interest),2);
				//A charge that is paid but for a part of its interest has a small negative principal beside that interest. Nobody typed an adjustment here, so there is none, and no interest is below 0. Interest that is kept stays what it was.
				if(sum!=(decimal)principal || listCharges.Any(x => PayPlanEdit.IsAdjustment(x) || Math.Round(x.Interest,2)<0) || (!isRecalculateInterest && paid>=Math.Round(due,2) && interest!=interestBefore)) {
					listWrong.Add(principal+" in "+payCount+(isByAmount ? " by amount" : "")+", "+countCharged+" due, "+apr+"%, down "+downPayment+", paid "+paid+" of "+Math.Round(total,2)+(isPrepay ? ", prepay" : ", on principal")
						+(isRecalculateInterest ? ", interest anew" : ", interest "+interestBefore+" became "+interest)+": "+sum+" = "+Describe(listCharges)+", interest "+string.Join(" ",listCharges.Select(x => Math.Round(x.Interest,2))));
				}
			}
			Assert.IsTrue(countPaidAhead>2000,countPaidAhead+" plans were paid ahead.");
			Assert.AreEqual(0,listWrong.Count,listWrong.Count+" of 6000, the first ones:\n"+string.Join("\n",listWrong.Take(12)));
		}
	}
}

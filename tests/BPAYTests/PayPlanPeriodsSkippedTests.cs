// A payment plan's charge that staff delete stays deleted (docs/specs/api-ledger.md, section 9, number 75; owner, 2026-12-24): its period counts from then on like one that has its charge, when today's charges
// are made, in the charges to come and in the plan's window. The amount stays owed, and the plan ends a period later. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class PayPlanPeriodsSkippedTests {
		private Patient _patient=null!;
		private Procedure _procedure=null!;
		///<summary>100.00 in payments of 20.00 a month, the first one today: five periods.</summary>
		private PayPlan _payPlan=null!;

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(EnumPermType.AccountModule,EnumPermType.PayPlanEdit,EnumPermType.PayPlanChargeDateEdit);
			_patient=BPayDb.CreatePatient("Skipped");
			_procedure=BPayDb.CreateProcedure(_patient,ProcStat.C,100);
			_payPlan=NewPlan(_procedure);
		}

		private PayPlan NewPlan(Procedure procedure,double downPayment=0) {
			return PayPlans.GetOne(PayPlanT.CreateDynamicPaymentPlan(_patient.PatNum,_patient.PatNum,DateTime.Today,downPayment,0,20,new List<Procedure> { procedure },new List<Adjustment>(),
				PayPlanFrequency.Monthly,dynamicPayPlanTPOptions:DynamicPayPlanTPOptions.TreatAsComplete,runService:false,doInsertChargeForToday:false).PayPlanNum);
		}

		///<summary>The date of a period; 0 is today.</summary>
		private static DateTime Period(int period) {
			return PayPlanEdit.CalcNextPeriodDate(DateTime.Today,period,PayPlanFrequency.Monthly);
		}

		///<summary>What makes the due charges.</summary>
		private void IssueToday() {
			LogWriter logWriter=new LogWriter(LogLevel.Information,"PaymentPlan");
			PayPlanEdit.IssueChargesDueForDynamicPaymentPlans(new List<PayPlan> { PayPlans.GetOne(_payPlan.PayPlanNum) },logWriter);
		}

		private List<PayPlanCharge> Charges() {
			return PayPlanCharges.GetForPayPlan(_payPlan.PayPlanNum).OrderBy(x => x.ChargeDate).ToList();
		}

		private PayPlanCharge AddCharge(DateTime date,double principal=20,bool isDownPayment=false) {
			PayPlanCharge payPlanCharge=PayPlanEdit.CreateDebitChargeDynamic(_payPlan,Patients.GetFamily(_patient.PatNum),0,0,principal,0,date,"",_procedure.ProcNum,PayPlanLinkType.Procedure);
			payPlanCharge.IsDownPayment=isDownPayment;
			payPlanCharge.PayPlanChargeNum=PayPlanCharges.Insert(payPlanCharge);
			return payPlanCharge;
		}

		private List<PayPlanCharge> Expected(bool isNextPeriodOnly=false) {
			List<PayPlanLink> listPayPlanLinks=PayPlanLinks.GetListForPayplan(_payPlan.PayPlanNum);
			return PayPlanEdit.GetListExpectedCharges(Charges(),PayPlanEdit.GetPayPlanTerms(_payPlan,listPayPlanLinks),Patients.GetFamily(_patient.PatNum),listPayPlanLinks,_payPlan,isNextPeriodOnly);
		}

		private static List<DateTime> Dates(IEnumerable<PayPlanCharge> listPayPlanCharges) {
			return listPayPlanCharges.Select(x => x.ChargeDate.Date).ToList();
		}

		private static List<DateTime> Periods(int first,int last) {
			return Enumerable.Range(first,last-first+1).Select(x => Period(x)).ToList();
		}

		///<summary>Neither made again, nor the next period's charge a month early, however often the plans are gone through that day.</summary>
		[TestMethod]
		public void DeletedOnItsDay_IsNotMadeAgain_NorIsTheNextOneEarly() {
			IssueToday();
			PayPlanCharge payPlanCharge=Charges().Single();
			Assert.AreEqual(DateTime.Today,payPlanCharge.ChargeDate.Date);
			PayPlanCharges.Delete(payPlanCharge);
			IssueToday();
			IssueToday();
			Assert.AreEqual("",string.Join(", ",Dates(Charges()).Select(x => x.ToString("yyyy-MM-dd"))));
		}

		///<summary>The same fault by another way: today's period had no charge left, so it got a second one.</summary>
		[TestMethod]
		public void MovedOnItsDay_IsNotMadeASecondTime() {
			IssueToday();
			PayPlanCharge payPlanCharge=Charges().Single();
			PayPlanCharge payPlanChargeOld=payPlanCharge.Copy();
			payPlanCharge.ChargeDate=DateTime.Today.AddDays(3);
			PayPlanCharges.Update(payPlanCharge,payPlanChargeOld);
			IssueToday();
			CollectionAssert.AreEqual(new List<DateTime> { DateTime.Today.AddDays(3) },Dates(Charges()));
			CollectionAssert.AreEqual(new List<DateTime> { DateTime.Today },PayPlanPeriodsSkipped.GetDates(_payPlan.PayPlanNum));
		}

		[TestMethod]
		public void AChangeOfTheAmount_MarksNothing() {
			PayPlanCharge payPlanCharge=AddCharge(DateTime.Today);
			PayPlanCharge payPlanChargeOld=payPlanCharge.Copy();
			payPlanCharge.Principal=15;
			PayPlanCharges.Update(payPlanCharge,payPlanChargeOld);
			Assert.AreEqual(0,PayPlanPeriodsSkipped.GetDates(_payPlan.PayPlanNum).Count);
		}

		///<summary>The amount stays owed: five charges of 20.00 still come, the last one a period later.</summary>
		[TestMethod]
		public void TheChargesToCome_LeaveThePeriodOut_AndEndAPeriodLater() {
			CollectionAssert.AreEqual(Periods(0,4),Dates(Expected()));
			PayPlanCharges.Delete(AddCharge(DateTime.Today));
			List<PayPlanCharge> listExpected=Expected();
			CollectionAssert.AreEqual(Periods(1,5),Dates(listExpected));
			Assert.AreEqual(100,listExpected.Sum(x => x.Principal),0.001);
			DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=PayPlanEdit.GetDynamicPaymentPlanModuleData(_payPlan);
			CollectionAssert.AreEqual(Periods(1,5),Dates(dynamicPaymentPlanModuleData.ListPayPlanChargesExpected),"The plan's window.");
		}

		///<summary>Add Charge made next month's charge early, and it was deleted: the next one is the month after.</summary>
		[TestMethod]
		public void TheNextPeriodOnly_IsTheNextOneThatIsNotSkipped() {
			AddCharge(DateTime.Today);
			PayPlanCharges.Delete(AddCharge(Period(1)));
			CollectionAssert.AreEqual(new List<DateTime> { Period(2) },Dates(Expected(isNextPeriodOnly:true)));
		}

		///<summary>A charge moved onto the next period's date and deleted there skips both periods: each date had its charge once.</summary>
		[TestMethod]
		public void MovedOntoAnotherPeriod_AndDeletedThere_SkipsBoth() {
			PayPlanCharge payPlanCharge=AddCharge(DateTime.Today);
			PayPlanCharge payPlanChargeOld=payPlanCharge.Copy();
			payPlanCharge.ChargeDate=Period(1);
			PayPlanCharges.Update(payPlanCharge,payPlanChargeOld);
			PayPlanCharges.Delete(payPlanCharge);
			CollectionAssert.AreEqual(Periods(2,6),Dates(Expected()));
		}

		///<summary>Two charges of one date are one period, with who deleted them and when; what has a payment stays, and marks nothing.</summary>
		[TestMethod]
		public void SeveralChargesOfOneDate_AreOnePeriod() {
			List<PayPlanCharge> listPayPlanCharges=new List<PayPlanCharge> { AddCharge(DateTime.Today,12),AddCharge(DateTime.Today,8) };
			PayPlanCharge payPlanChargePaid=AddCharge(Period(1));
			Payment payment=PaymentT.MakePaymentNoSplits(_patient.PatNum,20,payType:Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum);
			PaySplitT.CreateOne(_patient.PatNum,20,payment.PayNum,0,procNum:_procedure.ProcNum,payPlanNum:_payPlan.PayPlanNum,payPlanChargeNum:payPlanChargePaid.PayPlanChargeNum);
			listPayPlanCharges.Add(payPlanChargePaid);
			Assert.AreEqual(payPlanChargePaid.PayPlanChargeNum,PayPlanCharges.DeleteDebitsWithoutPayments(listPayPlanCharges,doDelete:false).Single().PayPlanChargeNum);
			Assert.AreEqual(0,PayPlanPeriodsSkipped.GetDates(_payPlan.PayPlanNum).Count,"Only asked.");
			PayPlanCharges.DeleteDebitsWithoutPayments(listPayPlanCharges,doDelete:true);
			PayPlanPeriodSkipped payPlanPeriodSkipped=PayPlanPeriodsSkipped.GetForPayPlans(new List<long> { _payPlan.PayPlanNum }).Single();
			Assert.AreEqual(DateTime.Today,payPlanPeriodSkipped.PeriodDate);
			Assert.AreEqual(Security.CurUser.UserNum,payPlanPeriodSkipped.SecUserNumEntry);
			Assert.AreEqual(DateTime.Today.Year,payPlanPeriodSkipped.SecDateTEntry.Year);
			Assert.AreEqual(1,Charges().Count);
		}

		///<summary>No person deleted the charge of the period, or it was no period's charge.</summary>
		[TestMethod]
		public void ADownPayment_AStaticPlan_AndRemovedProduction_MarkNothing() {
			PayPlanCharges.Delete(AddCharge(DateTime.Today,isDownPayment:true));
			Assert.AreEqual(0,PayPlanPeriodsSkipped.GetDates(_payPlan.PayPlanNum).Count,"A down payment.");
			AddCharge(DateTime.Today);
			DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=PayPlanEdit.GetDynamicPaymentPlanModuleData(_payPlan);
			PayPlanEdit.RemoveProductionFromDynamicPaymentPlan(dynamicPaymentPlanModuleData.ListPayPlanProductionEntries.ToList(),dynamicPaymentPlanModuleData);
			Assert.AreEqual(0,Charges().Count);
			Assert.AreEqual(0,PayPlanPeriodsSkipped.GetDates(_payPlan.PayPlanNum).Count,"Production removed from the plan.");
			PayPlan payPlanStatic=PayPlanT.CreatePayPlanNoCharges(_patient.PatNum,30,DateTime.Today,_patient.PatNum);
			PayPlanCharge payPlanCharge=new PayPlanCharge { PayPlanNum=payPlanStatic.PayPlanNum,PatNum=_patient.PatNum,Guarantor=_patient.PatNum,ChargeDate=DateTime.Today,Principal=30,
				ChargeType=PayPlanChargeType.Debit,Note="" };
			payPlanCharge.PayPlanChargeNum=PayPlanCharges.Insert(payPlanCharge);
			PayPlanCharges.Delete(payPlanCharge);
			Assert.AreEqual(0,PayPlanPeriodsSkipped.GetDates(payPlanStatic.PayPlanNum).Count,"A plan whose charges are all there from the start.");
		}

		///<summary>Whoever wants the charge back uses Add Charge. It stays the period's only one.</summary>
		[TestMethod]
		public void AddCharge_OnASkippedDate_IsStored_AndThePeriodStaysMarked() {
			PayPlanCharges.Delete(AddCharge(DateTime.Today));
			AddCharge(DateTime.Today);
			IssueToday();
			CollectionAssert.AreEqual(new List<DateTime> { DateTime.Today },Dates(Charges()));
			CollectionAssert.AreEqual(new List<DateTime> { DateTime.Today },PayPlanPeriodsSkipped.GetDates(_payPlan.PayPlanNum));
			CollectionAssert.AreEqual(Periods(1,4),Dates(Expected()));
		}

		[TestMethod]
		public void DeletingThePlan_DeletesItsSkippedPeriods_AndNoOthers() {
			PayPlanCharges.Delete(AddCharge(DateTime.Today));
			PayPlan payPlanDeleted=_payPlan;
			_procedure=BPayDb.CreateProcedure(_patient,ProcStat.C,100);
			_payPlan=NewPlan(_procedure);
			PayPlanCharges.Delete(AddCharge(DateTime.Today));
			PayPlans.Delete(payPlanDeleted);
			Assert.AreEqual(0,PayPlanPeriodsSkipped.GetDates(payPlanDeleted.PayPlanNum).Count);
			Assert.AreEqual(1,PayPlanPeriodsSkipped.GetDates(_payPlan.PayPlanNum).Count);
		}

		#region The windows
		///<summary>The dynamic plan's window, a charge whose date was changed; and Payment Plan Charge Selection, where one was deleted.</summary>
		[TestMethod]
		public void TheWindows_MarkWhatTheyMoveAndDelete() {
			PayPlanCharge payPlanCharge=AddCharge(DateTime.Today);
			LedgerWindowRig.Run(() => {
				FormPayPlanDynamic formPayPlanDynamic=new FormPayPlanDynamic(_payPlan);
				LedgerWindowRig.WithOpen(formPayPlanDynamic,() => {
					PayPlanCharge payPlanChargeOld=payPlanCharge.Copy();
					payPlanCharge.ChargeDate=DateTime.Today.AddDays(3);
					LedgerWindowRig.Call(formPayPlanDynamic,"SaveEditedCharge",payPlanCharge,payPlanChargeOld,new List<string> { "Charge Date" });
				});
			});
			CollectionAssert.AreEqual(new List<DateTime> { DateTime.Today },PayPlanPeriodsSkipped.GetDates(_payPlan.PayPlanNum));
			List<PayPlanCharge> listPayPlanCharges=new List<PayPlanCharge> { AddCharge(Period(1),12),AddCharge(Period(1),8) };
			DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=PayPlanEdit.GetDynamicPaymentPlanModuleData(_payPlan);
			LedgerWindowRig.Run(() => {
				FormPayPlanChargeSelection formPayPlanChargeSelection=new FormPayPlanChargeSelection(listPayPlanCharges,dynamicPaymentPlanModuleData);
				LedgerWindowRig.WithOpen(formPayPlanChargeSelection,() => {
					object listBox=LedgerWindowRig.Get<object>(formPayPlanChargeSelection,"listBoxPayPlanCharges");
					listBox.GetType().GetProperty("SelectedIndex")!.SetValue(listBox,0);
					LedgerWindowRig.Call(formPayPlanChargeSelection,"listBoxPayPlanCharges_DoubleClick");
				});
			},funcDialog:form => {
				if(!(form is FormPayPlanChargeEdit)) {
					return false;
				}
				LedgerWindowRig.Call(form,"butDelete_Click");
				return true;
			});
			CollectionAssert.AreEqual(new List<DateTime> { DateTime.Today,Period(1) },PayPlanPeriodsSkipped.GetDates(_payPlan.PayPlanNum));
		}

		///<summary>No window saves a change of a charge, or deletes one, by the ways that mark nothing. An invoice only sets the charge's StatementNum.</summary>
		[TestMethod]
		public void NoWindow_GoesPastTheMarking() {
			string folder=Path.GetDirectoryName(TestDb.FindRepoFile(@"OpenPmsDental\OpenPmsDental.csproj"))!;
			List<string> listProblems=new List<string>();
			foreach(string file in Directory.GetFiles(folder,"*.cs",SearchOption.AllDirectories)) {
				string text=File.ReadAllText(file);
				if(text.Contains("PayPlanCharges.DeleteMany(")) {
					listProblems.Add(Path.GetFileName(file)+": DeleteMany");
				}
				foreach(Match match in Regex.Matches(text,@"[^\n]*\n[^\n]*PayPlanCharges\.Update\([^,\n]*\);")) {
					if(!match.Value.Contains("payPlanCharge.StatementNum=")) {
						listProblems.Add(Path.GetFileName(file)+": "+match.Value.Trim());
					}
				}
			}
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
		}
		#endregion The windows
	}
}

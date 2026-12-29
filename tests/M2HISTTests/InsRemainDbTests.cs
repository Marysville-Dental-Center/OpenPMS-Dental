// READS-TP (docs/port-notes/READS-TP.md, 1.6): the insurance figures of the Insurance Remaining window, now made in the same place as those of the Account and the Treatment Plan. The amounts expected here are those the
// window showed with its own copy of the calculation. On the scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace M2HISTTests {
	[TestClass]
	public class InsRemainDbTests {
		private const string CODE="Z7311";
		private static int _counter;

		[TestInitialize]
		public void TestInitialize() {
			M2HistDb.Begin();
		}

		///<summary>Two coverages with an amount paid and one still expected. What the second has paid and expects is more than its maximum: nothing is left of it, and never less than nothing.</summary>
		[TestMethod]
		public void TwoCoverages_ShowTheAmountsOfBefore() {
			Patient patient=NewPatient();
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Remaining first");
			insuranceInfo.AddInsurance(patient,"Remaining second",ordinal:2);
			ProcedureCodeT.CreateProcCode(CODE);
			Procedure procedure=ProcedureT.CreateProcedure(patient,CODE,ProcStat.C,"",900,procDate:DateTime.Today);
			AddCoverage(patient,procedure,insuranceInfo.PriInsPlan.PlanNum,insuranceInfo.PriInsSub.InsSubNum,annualMax:1000,paid:300.25,expected:80.5,deductibleApplied:20);
			AddCoverage(patient,procedure,insuranceInfo.SecInsPlan.PlanNum,insuranceInfo.SecInsSub.InsSubNum,annualMax:400,paid:350,expected:75,deductibleApplied:50);
			Assert.AreEqual("2500.00|150.00|1000.00|50.00|30.00|300.25|80.50|619.25",GetBox(patient,"Pri"));
			Assert.AreEqual("2500.00|150.00|400.00|50.00|0.00|350.00|75.00|0.00",GetBox(patient,"Sec"));
		}

		///<summary>A plan without a maximum and a deductible shows only what was paid and what is expected; without a second coverage its box is empty.</summary>
		[TestMethod]
		public void AmountsThePlanDoesNotHave_StayEmpty() {
			Patient patient=NewPatient();
			InsuranceT.AddInsurance(patient,"Remaining bare");
			Assert.AreEqual("|||||0.00|0.00|",GetBox(patient,"Pri"));
			Assert.AreEqual("|||||||",GetBox(patient,"Sec"));
		}

		[TestMethod]
		public void WithoutInsurance_BothBoxesAreEmpty() {
			Patient patient=NewPatient();
			Assert.AreEqual("|||||||",GetBox(patient,"Pri"));
			Assert.AreEqual("|||||||",GetBox(patient,"Sec"));
		}

		///<summary>A number of services by service year on a plan without a renewal month: its year begins in January, as in the estimates. The window broke off.</summary>
		[TestMethod]
		public void ServiceYearOfAPlanWithoutARenewalMonth_BeginsInJanuary() {
			Patient patient=NewPatient();
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Remaining service year");
			ProcedureCodeT.CreateProcCode(CODE);
			Procedure procedure=ProcedureT.CreateProcedure(patient,CODE,ProcStat.C,"",100,procDate:DateTime.Today);
			ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insuranceInfo.PriInsPlan.PlanNum,insuranceInfo.PriInsSub.InsSubNum);
			CovCat covCat=CovCats.GetForEbenCat(EbenefitCategory.General);
			Benefits.Insert(new Benefit { PlanNum=insuranceInfo.PriInsPlan.PlanNum,CovCatNum=covCat.CovCatNum,BenefitType=InsBenefitType.Limitations,Percent=-1,MonetaryAmt=-1,
				TimePeriod=BenefitTimePeriod.ServiceYear,QuantityQualifier=BenefitQuantity.NumberOfServices,Quantity=2,CoverageLevel=BenefitCoverageLevel.Individual });
			Assert.AreEqual(0,InsPlans.RefreshOne(insuranceInfo.PriInsPlan.PlanNum).MonthRenew);
			Assert.AreEqual(covCat.Description+"|2|0.00|2.00",GetLimits(patient));
		}

		///<summary>A limit of the patient's own (a benefit by PatPlanNum, without a plan) by service year: the year is that of the coverage's plan. The window broke off.</summary>
		[TestMethod]
		public void ServiceYearOfTheOwnLimitOfAPatient_IsThatOfTheCoveragesPlan() {
			Patient patient=NewPatient();
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Remaining own limit");
			DateTime dateRenew=DateTime.Today.AddMonths(-1);
			InsPlan insPlan=InsPlans.RefreshOne(insuranceInfo.PriInsPlan.PlanNum);
			insPlan.MonthRenew=(byte)dateRenew.Month;
			InsPlans.Update(insPlan);
			AddDone(patient,insuranceInfo,1,DateTime.Today);
			AddDone(patient,insuranceInfo,0.5,DateTime.Today);
			AddDone(patient,insuranceInfo,4,new DateTime(dateRenew.Year,dateRenew.Month,1).AddDays(-1));//the year before
			AddLimit(0,PatPlans.Refresh(patient.PatNum).Single().PatPlanNum,BenefitTimePeriod.ServiceYear,3);
			Assert.AreEqual(GetCategory().Description+"|3|1.50|1.50",GetLimits(patient));
		}

		///<summary>Two coverages with the same kinds of limits, and nothing done: everything is left, and the window says so. It listed nothing. Then what is done counts for the coverage that has it, and never
		///leaves less than nothing.</summary>
		[TestMethod]
		public void LimitsThatNothingWasUsedOf_AreListed() {
			Patient patient=NewPatient();
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Remaining unused");
			insuranceInfo.AddInsurance(patient,"Remaining unused second",ordinal:2);
			AddLimit(insuranceInfo.PriInsPlan.PlanNum,0,BenefitTimePeriod.CalendarYear,8);
			AddLimit(insuranceInfo.SecInsPlan.PlanNum,0,BenefitTimePeriod.NumberInLast12Months,1);
			string category=GetCategory().Description+"|";
			Assert.AreEqual(category+"8|0.00|8.00;"+category+"1|0.00|1.00",GetLimits(patient));
			AddDone(patient,insuranceInfo,2,DateTime.Today);
			Assert.AreEqual(category+"8|2.00|6.00;"+category+"1|0.00|1.00",GetLimits(patient));
			AddDone(patient,insuranceInfo,0.5,DateTime.Today.AddYears(-1).AddDays(1),isSecond:true);
			AddDone(patient,insuranceInfo,1.5,DateTime.Today,isSecond:true);
			AddDone(patient,insuranceInfo,7,DateTime.Today.AddYears(-1),isSecond:true);//a day exactly a year ago is out
			Assert.AreEqual(category+"8|2.00|6.00;"+category+"1|2.00|0",GetLimits(patient));
		}

		private static CovCat GetCategory() => CovCats.GetForEbenCat(EbenefitCategory.General);

		private static void AddLimit(long planNum,long patPlanNum,BenefitTimePeriod benefitTimePeriod,byte quantity) {
			Benefits.Insert(new Benefit { PlanNum=planNum,PatPlanNum=patPlanNum,CovCatNum=GetCategory().CovCatNum,BenefitType=InsBenefitType.Limitations,Percent=-1,MonetaryAmt=-1,
				TimePeriod=benefitTimePeriod,QuantityQualifier=BenefitQuantity.NumberOfServices,Quantity=quantity,CoverageLevel=BenefitCoverageLevel.Individual });
		}

		///<summary>A completed procedure of so many units, with a claim procedure for one of the coverages. Its code falls into the general category.</summary>
		private static void AddDone(Patient patient,InsuranceInfo insuranceInfo,double units,DateTime date,bool isSecond=false) {
			string code="D39X"+(++_counter).ToString("000");//no code that a practice has, with units of its own
			ProcedureCodeT.CreateProcCode(code,canadaTimeUnits:units);
			Assert.IsTrue(CovSpans.GetCats(code).Contains(GetCategory().CovCatNum),"The code is of the category.");
			Procedure procedure=ProcedureT.CreateProcedure(patient,code,ProcStat.C,"",100,procDate:date);
			ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,(isSecond ? insuranceInfo.SecInsPlan : insuranceInfo.PriInsPlan).PlanNum,(isSecond ? insuranceInfo.SecInsSub : insuranceInfo.PriInsSub).InsSubNum);
		}

		///<summary>The category, the quantity, what is used and what remains.</summary>
		private static string GetLimits(Patient patient) {
			return OnWindow(patient,(formInsRemain,flags) => {
				typeof(FormInsRemain).GetMethod("SetGridCols",flags)!.Invoke(formInsRemain,null);
				typeof(FormInsRemain).GetMethod("FillGrid",flags)!.Invoke(formInsRemain,null);
				OpenPmsDental.UI.GridOD gridOD=(OpenPmsDental.UI.GridOD)typeof(FormInsRemain).GetField("gridRemainTimeUnits",flags)!.GetValue(formInsRemain)!;
				return string.Join(";",gridOD.ListGridRows.Select(x => string.Join("|",x.Cells.Skip(2).Select(y => y.Text))));
			});
		}

		private static void AddCoverage(Patient patient,Procedure procedure,long planNum,long insSubNum,double annualMax,double paid,double expected,double deductibleApplied) {
			BenefitT.CreateAnnualMax(planNum,annualMax);
			BenefitT.CreateAnnualMaxFamily(planNum,2500);
			BenefitT.CreateDeductibleGeneral(planNum,BenefitCoverageLevel.Individual,50);
			BenefitT.CreateDeductibleGeneral(planNum,BenefitCoverageLevel.Family,150);
			ClaimProcT.AddInsPaid(patient.PatNum,planNum,procedure.ProcNum,paid,insSubNum,deductibleApplied,0);
			ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,planNum,insSubNum,insPayEst:expected);
		}

		private static Patient NewPatient() {
			return PatientT.CreatePatient("InsRemain"+(++_counter),lName:"M2hist",fName:"Synthetic",birthDate:DateTime.Today.AddYears(-40));
		}

		///<summary>The family's maximum and deductible, then the patient's maximum, deductible, deductible left, used, pending and remaining, as the window writes them.</summary>
		private static string GetBox(Patient patient,string coverage) {
			return OnWindow(patient,(formInsRemain,flags) => {
				typeof(FormInsRemain).GetMethod("FillSummary",flags)!.Invoke(formInsRemain,null);
				string[] arrayNames=new[] { "textFam"+coverage+"Max","textFam"+coverage+"Ded" }.Concat(new[] { "Max","Ded","DedRem","Used","Pend","Rem" }.Select(x => "text"+coverage+x)).ToArray();
				return string.Join("|",arrayNames.Select(x => ((System.Windows.Forms.TextBox)typeof(FormInsRemain).GetField(x,flags)!.GetValue(formInsRemain)!).Text));
			});
		}

		private static string OnWindow(Patient patient,Func<FormInsRemain,BindingFlags,string> funcRead) {
			string text="";
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			Thread thread=new Thread(() => {
				try {
					M2HistDb.Begin();//the connection is the thread's own
					using FormInsRemain formInsRemain=new FormInsRemain(patient.PatNum);
					text=funcRead(formInsRemain,BindingFlags.Instance|BindingFlags.NonPublic);
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			Assert.IsTrue(thread.Join(TimeSpan.FromMinutes(1)));
			exceptionDispatchInfo?.Throw();
			return text;
		}
	}
}

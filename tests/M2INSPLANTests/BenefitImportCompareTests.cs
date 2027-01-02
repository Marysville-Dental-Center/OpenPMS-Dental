// The payer's benefits beside the plan's, before an eligibility answer is imported (docs/specs/eligibility-import-compare.md): what is one thing, what changes, what goes, and what a person has to decide. Without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2INSPLANTests {
	[TestClass]
	public class BenefitImportCompareTests {
		private const long PLAN=20;
		private const long PATPLAN=30;
		private const long GENERAL=1;
		private const long FILLINGS=3;
		private const long CROWN=41;
		private const long GROUP_OF_CROWN=7;

		[TestInitialize]
		public void TestInitialize() {
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");//translation is skipped, so no database is needed
		}

		#region Benefits
		private static Benefit Percentage(int percent,long covCatNum=FILLINGS) => new Benefit { BenefitType=InsBenefitType.CoInsurance,CovCatNum=covCatNum,Percent=percent,PlanNum=PLAN };

		private static Benefit Maximum(double amount,BenefitTimePeriod benefitTimePeriod=BenefitTimePeriod.CalendarYear,BenefitCoverageLevel benefitCoverageLevel=BenefitCoverageLevel.Individual,long covCatNum=0) =>
			new Benefit { BenefitType=InsBenefitType.Limitations,CoverageLevel=benefitCoverageLevel,CovCatNum=covCatNum,MonetaryAmt=amount,TimePeriod=benefitTimePeriod,PlanNum=PLAN };

		private static Benefit Every(int quantity,BenefitQuantity benefitQuantity=BenefitQuantity.Years,long codeNum=CROWN) =>
			new Benefit { BenefitType=InsBenefitType.Limitations,CodeNum=codeNum,QuantityQualifier=benefitQuantity,Quantity=(byte)quantity,PlanNum=PLAN };

		private static Benefit PerYear(int quantity,BenefitTimePeriod benefitTimePeriod=BenefitTimePeriod.CalendarYear) {
			Benefit benefit=Every(quantity,BenefitQuantity.NumberOfServices);
			benefit.TimePeriod=benefitTimePeriod;
			return benefit;
		}

		private static Benefit OfPatient(Benefit benefit) {
			benefit.PlanNum=0;
			benefit.PatPlanNum=PATPLAN;
			return benefit;
		}

		private static Benefit With(Benefit benefit,Action<Benefit> action) {
			action(benefit);
			return benefit;
		}

		private static List<BenefitCompareRow> Compare(List<Benefit> listPlan,params Benefit[] arrayPayer) => Compare(listPlan,out int _,arrayPayer);

		private static List<BenefitCompareRow> Compare(List<Benefit> listPlan,out int countSame,params Benefit[] arrayPayer) =>
			new BenefitImportCompare(GENERAL,(x,codeGroupNum) => x.CodeNum==CROWN && codeGroupNum==GROUP_OF_CROWN).Compare(listPlan,arrayPayer.Select(x => new BenefitOfPayer(x)).ToList(),out countSame);

		///<summary>"old > new", X when it is ticked, and its notes.</summary>
		private static string Describe(List<BenefitCompareRow> listRows) => string.Join(" | ",listRows.Select(x => string.Join("+",x.ListInPlan.Select(BenefitImportCompare.GetTextOfValue))+" > "
			+BenefitImportCompare.GetTextOfValue(x.Payer)+(x.IsTaken ? " X" : "")+(x.Notes==0 ? "" : " ("+x.Notes+")")));

		private static string Describe(List<Benefit> listPlan) => string.Join(", ",listPlan.Select(x => x.BenefitNum+" "+BenefitImportCompare.GetTextOfValue(x)));
		#endregion Benefits

		#region One line in the plan
		///<summary>80% became 80% and 70%; a maximum of $1,000 stood beside the new one of $1,500. The plan's line keeps its key and gets the value.</summary>
		[TestMethod]
		public void AnotherValue_TakesThePlaceOfTheOldOne() {
			Benefit maximum=With(Maximum(1000),x => { x.BenefitNum=502; x.YearlyMaximum=(EnumYearlyMaximum)1; });
			List<Benefit> listPlan=new List<Benefit> { With(Percentage(80),x => x.BenefitNum=501),maximum,With(Percentage(50,9),x => x.BenefitNum=503) };
			Benefit[] arrayPayer={ Percentage(70),Percentage(70),Maximum(1500,covCatNum:GENERAL),Every(5) };
			List<BenefitCompareRow> listRows=Compare(listPlan,out int countSame,arrayPayer);
			Assert.AreEqual("80% > 70% X | $1,000.00, Calendar Year > $1,500.00, Calendar Year X |  > every 5 years X",Describe(listRows));
			Assert.AreEqual(0,countSame);
			BenefitImportCompare.SetTaken(listRows[0],false);
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual("501 80%, 502 $1,500.00, Calendar Year, 503 50%, 0 every 5 years",Describe(listPlan));
			Assert.AreEqual((EnumYearlyMaximum)1,maximum.YearlyMaximum,"What the payer says nothing of stays.");
			Assert.AreEqual(0,maximum.CovCatNum,"The line stays as Edit Benefits knows it.");
			listRows=Compare(listPlan,out countSame,arrayPayer.Skip(2).ToArray());
			Assert.AreEqual((0,2),(listRows.Count,countSame),"Imported again, nothing is left to do.");
		}

		///<summary>Edit Benefits stores a general maximum without a category, an answer with General; and each has a level or none.</summary>
		[TestMethod]
		public void GeneralAndNone_IndividualAndNone_AreOneThing() {
			foreach((long category,BenefitCoverageLevel level) in new[] { (0L,BenefitCoverageLevel.Individual),(GENERAL,BenefitCoverageLevel.Individual),(0L,BenefitCoverageLevel.None) }) {
				Assert.AreEqual("$1,000.00, Calendar Year > $1,500.00, Calendar Year X",Describe(Compare(new List<Benefit> { Maximum(1000,benefitCoverageLevel:level,covCatNum:category) },Maximum(1500,covCatNum:GENERAL))));
			}
			Assert.AreEqual(" > $1,500.00, Calendar Year X",Describe(Compare(new List<Benefit> { Maximum(3000,benefitCoverageLevel:BenefitCoverageLevel.Family) },Maximum(1500))),"The family's is another one.");
		}

		[TestMethod]
		public void WhatHoldsForLife_IsNotWhatHoldsForAYear() {
			Benefit lifetime=Maximum(5000,BenefitTimePeriod.Lifetime);
			Assert.AreEqual(" > $5,000.00, Lifetime X",Describe(Compare(new List<Benefit> { Maximum(1000) },lifetime)));
			Assert.AreEqual("$1,000.00, Calendar Year > $1,500.00 X",Describe(Compare(new List<Benefit> { lifetime,Maximum(1000) },Maximum(1500,BenefitTimePeriod.None))),"Without a period it is the year's,");
			List<Benefit> listPlan=new List<Benefit> { Maximum(1000,BenefitTimePeriod.Lifetime,covCatNum:5) };
			List<BenefitCompareRow> listRows=Compare(listPlan,Maximum(1500,BenefitTimePeriod.None,covCatNum:5));
			Assert.AreEqual("$1,000.00, Lifetime > $1,500.00 X",Describe(listRows),"or the lifetime's, when the plan has no other.");
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual("0 $1,500.00, Lifetime",Describe(listPlan),"The plan keeps the period that the payer doesn't say.");
			listPlan=new List<Benefit> { Maximum(1000,BenefitTimePeriod.None) };
			listRows=Compare(listPlan,Maximum(1500),Maximum(5000,BenefitTimePeriod.Lifetime));
			Assert.AreEqual("$1,000.00 > $1,500.00, Calendar Year X |  > $5,000.00, Lifetime X",Describe(listRows),"One line of the plan is not taken twice.");
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual("0 $1,500.00, Calendar Year, 0 $5,000.00, Lifetime",Describe(listPlan));
		}

		///<summary>The plan says which year it is (InsPlan.MonthRenew).</summary>
		[TestMethod]
		public void CalendarAndServiceYear_AreOneYear() {
			List<Benefit> listPlan=new List<Benefit> { Maximum(1000,BenefitTimePeriod.ServiceYear),PerYear(2,BenefitTimePeriod.ServiceYear) };
			Assert.AreEqual(0,Compare(listPlan,out int countSame,Maximum(1000),PerYear(2)).Count);
			Assert.AreEqual(2,countSame);
			BenefitImportCompare.Apply(listPlan,Compare(listPlan,Maximum(1500),PerYear(1)));
			Assert.AreEqual("0 $1,500.00, Service Year, 0 1 per Service Year",Describe(listPlan));
		}

		///<summary>An amount, a frequency and an age are three things.</summary>
		[TestMethod]
		public void WhatIsAnotherThing_StandsBeside() {
			Benefit age=Every(19,BenefitQuantity.AgeLimit);
			Assert.AreEqual(" > every 5 years X",Describe(Compare(new List<Benefit> { age,Maximum(500),With(Every(3),x => x.ToothRange="8") },Every(5))));
			Assert.AreEqual("through age 19 > through age 14 X",Describe(Compare(new List<Benefit> { age },Every(14,BenefitQuantity.AgeLimit))));
			Assert.AreEqual("every 6 months > every 5 years X",Describe(Compare(new List<Benefit> { Every(6,BenefitQuantity.Months) },With(Every(5),x => x.CovCatNum=FILLINGS))),"A category beside a procedure says nothing more.");
		}

		[TestMethod]
		public void AnAreaThatThePayerDoesNotName_StaysThePlans() {
			List<Benefit> listPlan=new List<Benefit> { With(Every(5),x => x.TreatArea=TreatmentArea.Tooth) };
			Assert.AreEqual(0,Compare(listPlan,Every(5)).Count);
			BenefitImportCompare.Apply(listPlan,Compare(listPlan,Every(7)));
			Assert.AreEqual(("0 every 7 years",TreatmentArea.Tooth),(Describe(listPlan),listPlan[0].TreatArea));
		}

		///<summary>As an earlier version imported it: with the level Individual, and with a category beside the procedure.</summary>
		[TestMethod]
		public void AFrequencyOfAnOldImport_IsStoredAsAPersonEntersIt_WhenTaken() {
			List<Benefit> listPlan=new List<Benefit> { With(PerYear(2),x => { x.CoverageLevel=BenefitCoverageLevel.Individual; x.CovCatNum=FILLINGS; }) };
			Assert.AreEqual(0,Compare(listPlan,PerYear(2)).Count,"It says the same.");
			BenefitImportCompare.Apply(listPlan,Compare(listPlan,PerYear(1)));
			Assert.AreEqual("0 1 per Calendar Year",Describe(listPlan));
			Assert.IsTrue(Benefits.IsFrequencyLimitation(listPlan.Single()));
			Assert.AreEqual(0,listPlan[0].CovCatNum,"With a category beside the procedure, Edit Benefit refuses it.");
		}

		[TestMethod]
		public void AMaximumOfZero_IsNotTaken_ADeductibleIs() {
			Assert.AreEqual("$1,000.00, Calendar Year > $0.00, Calendar Year (NoAmount)",Describe(Compare(new List<Benefit> { Maximum(1000) },Maximum(0))));
			Assert.AreEqual(" > $0.00, Calendar Year (NoAmount)",Describe(Compare(new List<Benefit>(),Maximum(0))));
			Benefit Deductible(double amount) => With(Maximum(amount),x => x.BenefitType=InsBenefitType.Deductible);
			Assert.AreEqual("$50.00, Calendar Year > $0.00, Calendar Year X",Describe(Compare(new List<Benefit> { Deductible(50) },Deductible(0))));
		}
		#endregion One line in the plan

		#region Several lines
		///<summary>What the old import left: 80% and 70%. One line stays, with the payer's value; that takes a click.</summary>
		[TestMethod]
		public void SeveralLinesForOneValue_BecomeOne() {
			Benefit Numbered(Benefit benefit,long benefitNum) => With(benefit,x => x.BenefitNum=benefitNum);
			List<Benefit> listPlan=new List<Benefit> { Numbered(Percentage(80),1),Numbered(Percentage(70),2),Numbered(Percentage(80),3),Numbered(Percentage(70,9),4) };
			List<BenefitCompareRow> listRows=Compare(listPlan,Percentage(70));
			Assert.AreEqual("80%+70%+80% > 70% (RemovesOthers)",Describe(listRows));
			CollectionAssert.AreEqual(new long[] { 1,3 },listRows[0].ListRemoved.Select(x => x.BenefitNum).ToArray(),"The line that has the value already stays.");
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual(4,listPlan.Count,"Not ticked, nothing goes.");
			BenefitImportCompare.SetTaken(listRows[0],true);
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual("2 70%, 4 70%",Describe(listPlan));
			listPlan=new List<Benefit> { Numbered(Maximum(1000),5),Numbered(Maximum(1200,covCatNum:GENERAL),6) };
			listRows=Compare(listPlan,Maximum(1500));
			BenefitImportCompare.SetTaken(listRows[0],true);
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual("5 $1,500.00, Calendar Year",Describe(listPlan));
			listPlan=new List<Benefit> { Percentage(80),Percentage(80) };
			Assert.AreEqual(0,Compare(listPlan,Percentage(80)).Count,"The same twice makes no estimate wrong.");
		}

		///<summary>"2 a year" and "1 every 6 months" can both be true: a person chooses.</summary>
		[TestMethod]
		public void SeveralFrequencies_AreChosenFrom() {
			List<Benefit> listPlan=new List<Benefit> { PerYear(2),Every(6,BenefitQuantity.Months) };
			Assert.AreEqual(0,Compare(listPlan,PerYear(2)).Count,"The plan has it.");
			List<BenefitCompareRow> listRows=Compare(listPlan,PerYear(1));
			Assert.AreEqual("2 per Calendar Year+every 6 months > 1 per Calendar Year (ChooseLine)",Describe(listRows));
			CollectionAssert.AreEqual(new Benefit?[] { listPlan[0],listPlan[1],null },BenefitImportCompare.GetChoices(listRows[0]));
			BenefitImportCompare.SetTaken(listRows[0],true,listPlan[1]);
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual("0 2 per Calendar Year, 0 1 per Calendar Year",Describe(listPlan));
			listPlan=new List<Benefit> { PerYear(2),Every(6,BenefitQuantity.Months) };
			listRows=Compare(listPlan,PerYear(1));
			BenefitImportCompare.SetTaken(listRows[0],true,null);
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual("0 2 per Calendar Year, 0 every 6 months, 0 1 per Calendar Year",Describe(listPlan));
		}

		///<summary>In and out of network: none is ticked, the payer's words stand beside each, and one goes only.</summary>
		[TestMethod]
		public void SeveralValuesInTheAnswer_AreOneChoice() {
			List<Benefit> listPlan=new List<Benefit> { Percentage(80) };
			List<BenefitCompareRow> listRows=new BenefitImportCompare(GENERAL,(x,y) => false).Compare(listPlan,new List<BenefitOfPayer> { new BenefitOfPayer(Percentage(70),"In network"),
				new BenefitOfPayer(Percentage(50),"Out of network"),new BenefitOfPayer(Percentage(90,9),"In network") },out int _);
			Assert.AreEqual("80% > 70% (SeveralInAnswer) | 80% > 50% (SeveralInAnswer) |  > 90% X",Describe(listRows));
			CollectionAssert.AreEqual(new[] { "In network","Out of network","" },listRows.Select(x => x.Words).ToArray());
			BenefitImportCompare.SetTaken(listRows[1],true);
			BenefitImportCompare.SetTaken(listRows[0],true);
			Assert.AreEqual("True, False, True",string.Join(", ",listRows.Select(x => x.IsTaken)));
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual("0 70%, 0 90%",Describe(listPlan));
			listRows=Compare(new List<Benefit>(),PerYear(2),Every(6,BenefitQuantity.Months));
			BenefitImportCompare.SetTaken(listRows[0],true);
			BenefitImportCompare.SetTaken(listRows[1],true);
			Assert.IsTrue(listRows.TrueForAll(x => x.IsTaken),"Two frequencies can both be true.");
			listPlan=new List<Benefit> { Every(3) };
			listRows=Compare(listPlan,PerYear(2),Every(6,BenefitQuantity.Months));
			BenefitImportCompare.SetTaken(listRows[0],true);
			BenefitImportCompare.SetTaken(listRows[1],true);
			Assert.AreEqual("False, True",string.Join(", ",listRows.Select(x => x.IsTaken)),"But not in the place of one line.");
		}

		///<summary>An amount with and without its period is one value; the period is not lost.</summary>
		[TestMethod]
		public void WhatTheAnswerSaysTwice_IsThereOnce() {
			Assert.AreEqual(" > $1,500.00, Calendar Year X",Describe(Compare(new List<Benefit>(),Maximum(1500,BenefitTimePeriod.None),Maximum(1500),Maximum(1500,BenefitTimePeriod.ServiceYear))));
		}

		[TestMethod]
		public void AProcedureOfACodeGroup_IsNotTickedBesideTheGroups() {
			Benefit OfGroup(Benefit benefit) => With(benefit,x => { x.CodeNum=0; x.CodeGroupNum=GROUP_OF_CROWN; });
			Assert.AreEqual(" > every 5 years (InCodeGroup)",Describe(Compare(new List<Benefit> { OfGroup(Every(3)) },Every(5))));
			Assert.AreEqual(" > through age 14 (InCodeGroup)",Describe(Compare(new List<Benefit> { OfGroup(Every(19,BenefitQuantity.AgeLimit)) },Every(14,BenefitQuantity.AgeLimit))));
			Assert.AreEqual(0,Compare(new List<Benefit> { OfGroup(Every(5)) },Every(5)).Count,"The group has the same.");
			Assert.AreEqual(" > every 5 years X",Describe(Compare(new List<Benefit> { OfGroup(Every(3)) },Every(5,codeNum:99))),"Not in the group.");
		}
		#endregion Several lines

		#region The patient's own
		///<summary>A dependent's answer never touches the plan's line, and makes no line of their own when it says the same.</summary>
		[TestMethod]
		public void ADependentsAnswer_IsOnlyForThisPatient() {
			List<Benefit> listPlan=new List<Benefit> { Percentage(80) };
			List<BenefitCompareRow> listRows=Compare(listPlan,out int countSame,OfPatient(Percentage(80)));
			Assert.AreEqual((0,1),(listRows.Count,countSame));
			listRows=Compare(listPlan,OfPatient(Percentage(70)));
			Assert.AreEqual(" > 70% X (OnlyThisPatient)",Describe(listRows));
			Assert.AreSame(listPlan[0],listRows[0].ListBeside.Single(),"What everybody has is shown.");
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual("0 80%, 0 70%",Describe(listPlan));
			Assert.AreEqual(PATPLAN,listPlan[1].PatPlanNum);
			listRows=Compare(listPlan,OfPatient(Percentage(60)));
			Assert.AreEqual("70% > 60% X (OnlyThisPatient)",Describe(listRows));
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual("0 80%, 0 60%",Describe(listPlan));
		}

		[TestMethod]
		public void ThePlansLineChanges_AndThePatientsOwnStillCounts() {
			List<Benefit> listPlan=new List<Benefit> { Percentage(80),OfPatient(Percentage(60)) };
			List<BenefitCompareRow> listRows=Compare(listPlan,Percentage(70));
			Assert.AreEqual("80% > 70% X (PatientsOwnCounts)",Describe(listRows));
			BenefitImportCompare.Apply(listPlan,listRows);
			Assert.AreEqual("0 70%, 0 60%",Describe(listPlan));
			Assert.AreEqual("every 3 years > every 5 years X (PatientsOwnCounts)",Describe(Compare(new List<Benefit> { Every(3),OfPatient(Every(7)) },Every(5))));
		}
		#endregion The patient's own
	}
}

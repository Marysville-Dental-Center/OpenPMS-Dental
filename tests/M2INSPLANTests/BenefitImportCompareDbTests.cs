// Compare with the Plan (docs/specs/eligibility-import-compare.md) on the scratch database: the texts of its rows, and the plan's edit log after the plan is saved: a changed value with both values, a removed line with all it
// said. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2INSPLANTests {
	[TestClass]
	public class BenefitImportCompareDbTests {
		private const long PLAN=277001;
		private const string CODE_CROWN="Z2740";

		private static Benefit Percentage(int percent) => new Benefit { BenefitType=InsBenefitType.CoInsurance,CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Restorative).CovCatNum,Percent=percent,PlanNum=PLAN };

		private static Benefit Maximum(double amount,long covCatNum=0) => new Benefit { BenefitType=InsBenefitType.Limitations,CoverageLevel=BenefitCoverageLevel.Individual,CovCatNum=covCatNum,MonetaryAmt=amount,
			TimePeriod=BenefitTimePeriod.CalendarYear,PlanNum=PLAN };

		[TestMethod]
		public void WhatIsTaken_IsInThePlansEditLog_WithBothValues() {
			InsPlanDb.Begin();
			DataCore.NonQ("DELETE FROM benefit WHERE PlanNum="+POut.Long(PLAN));
			DataCore.NonQ("DELETE FROM inseditlog WHERE ParentKey="+POut.Long(PLAN));
			List<Benefit> listPlan=new List<Benefit> { Percentage(80),Percentage(70),Maximum(1000) };
			listPlan.ForEach(x => x.BenefitNum=Benefits.Insert(x));
			DataCore.NonQ("DELETE FROM inseditlog WHERE ParentKey="+POut.Long(PLAN));
			List<Benefit> listBefore=listPlan.Select(x => x.Copy()).ToList();
			long benefitNumRemoved=listPlan[0].BenefitNum;
			long benefitNumMaximum=listPlan[2].BenefitNum;
			long covCatNumGeneral=CovCats.GetForEbenCat(EbenefitCategory.General).CovCatNum;
			Assert.AreNotEqual(0,covCatNumGeneral,"As an answer says it.");
			List<BenefitCompareRow> listRows=BenefitImportCompare.Make().Compare(listPlan,new List<BenefitOfPayer> { new BenefitOfPayer(Percentage(70)),new BenefitOfPayer(Maximum(1500,covCatNumGeneral)) },out int _);
			string restorative=CovCats.GetDesc(CovCats.GetForEbenCat(EbenefitCategory.Restorative).CovCatNum);
			Assert.AreEqual("The plan has more than one line for it. If you take it, one line stays, with the payer's value. Removed: Coinsurance: 80%, Category: "+restorative,BenefitImportCompare.GetTextOfNotes(listRows[0]));
			Assert.AreEqual(restorative+", Coinsurance",BenefitImportCompare.GetTextOfThing(listRows[0].Payer));
			BenefitImportCompare.SetTaken(listRows[0],true);
			BenefitImportCompare.Apply(listPlan,listRows);
			Benefits.UpdateList(listBefore,listPlan);
			List<InsEditLog> listInsEditLogs=OpenPmsDentalBusiness.Crud.InsEditLogCrud.SelectMany("SELECT * FROM inseditlog WHERE ParentKey="+POut.Long(PLAN));
			Assert.AreEqual("80 > DELETED",GetLogged(listInsEditLogs,benefitNumRemoved,"Percent"));
			Assert.AreEqual("1000 > 1500",GetLogged(listInsEditLogs,benefitNumMaximum,"MonetaryAmt"));
			Assert.AreEqual(1,listInsEditLogs.Count(x => x.FKey==benefitNumMaximum),"Only what changed.");
			CollectionAssert.AreEquivalent(new[] { (70,-1d),(-1,1500d) },OpenPmsDentalBusiness.Crud.BenefitCrud.SelectMany("SELECT * FROM benefit WHERE PlanNum="+POut.Long(PLAN)).Select(x => (x.Percent,x.MonetaryAmt)).ToArray());
		}

		private static string GetLogged(List<InsEditLog> listInsEditLogs,long benefitNum,string field) {
			InsEditLog insEditLog=listInsEditLogs.Single(x => x.FKey==benefitNum && x.FieldName==field);
			return insEditLog.OldValue+" > "+insEditLog.NewValue;
		}

		[TestMethod]
		public void TheTexts_SayWhatTheRowDoes() {
			InsPlanDb.Begin();
			long codeNum=OpenPmsDentalBusiness.Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=CODE_CROWN,Descript="Crown",AbbrDesc="Crown",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats)[0].DefNum });
			ProcedureCodes.RefreshCache();
			Benefit frequency=new Benefit { BenefitType=InsBenefitType.Limitations,CodeNum=codeNum,QuantityQualifier=BenefitQuantity.Years,Quantity=5,PlanNum=PLAN };
			Benefit ofPatient=Percentage(60);
			ofPatient.PlanNum=0;
			ofPatient.PatPlanNum=5;
			List<BenefitCompareRow> listRows=BenefitImportCompare.Make().Compare(new List<Benefit> { Percentage(80),Maximum(1000) },new List<BenefitOfPayer> { new BenefitOfPayer(ofPatient),new BenefitOfPayer(frequency),
				new BenefitOfPayer(Maximum(0)) },out int _);
			Assert.AreEqual("80% (for everybody)",BenefitImportCompare.GetTextInPlan(listRows[0]));
			Assert.AreEqual("Only for this patient. The plan's own line stays as it is for everybody else.",BenefitImportCompare.GetTextOfNotes(listRows[0]));
			StringAssert.StartsWith(BenefitImportCompare.GetTextOfThing(listRows[1].Payer),CODE_CROWN);
			StringAssert.EndsWith(BenefitImportCompare.GetTextOfThing(listRows[1].Payer),", Frequency");
			Assert.AreEqual(("","every 5 years",""),(BenefitImportCompare.GetTextInPlan(listRows[1]),BenefitImportCompare.GetTextOfValue(listRows[1].Payer),BenefitImportCompare.GetTextOfNotes(listRows[1])));
			Assert.AreEqual("General, Maximum, Individual",BenefitImportCompare.GetTextOfThing(listRows[2].Payer));
			StringAssert.StartsWith(BenefitImportCompare.GetTextOfNotes(listRows[2]),"Many payers send 0");
			ofPatient.Percent=50;
			listRows=BenefitImportCompare.Make().Compare(new List<Benefit> { Percentage(80),ofPatient },new List<BenefitOfPayer> { new BenefitOfPayer(Percentage(70),"In network"),new BenefitOfPayer(Percentage(60),"Out of network") },out int _);
			Assert.AreEqual("The payer has more than one value for it. This one: In network\r\nThis patient has a line of their own, which still counts: 50%",BenefitImportCompare.GetTextOfNotes(listRows[0]));
			//What the payer calls it: the network, the plan's description and the message.
			EB271 eB271=new EB271(new X12Segment("EB*A*IND*25**PREMIER***.2****Y",new X12Separators()),true,false);
			eB271.SupplementalSegments.Add(new X12Segment("MSG*SYNTHETIC NOTE",new X12Separators()));
			Assert.AreEqual("In network, PREMIER, SYNTHETIC NOTE",eB271.GetPayersWords());
			Assert.AreEqual("network not stated",new EB271(new X12Segment("EB*A*IND*25*****.2",new X12Separators()),true,false).GetPayersWords());
		}
	}
}

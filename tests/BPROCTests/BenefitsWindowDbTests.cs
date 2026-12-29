// Edit Benefits (FormInsBenefits): what the plan has is kept when the window is saved. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class BenefitsWindowDbTests {
		private const long PLAN_NUM=890011;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		private static Benefit Create(long benefitNum,InsBenefitType insBenefitType,EbenefitCategory? ebenefitCategory,double amount=-1,int percent=-1,BenefitCoverageLevel benefitCoverageLevel=BenefitCoverageLevel.None) {
			return new Benefit { BenefitNum=benefitNum,PlanNum=PLAN_NUM,BenefitType=insBenefitType,CovCatNum=ebenefitCategory==null ? 0 : CovCats.GetForEbenCat(ebenefitCategory.Value).CovCatNum,MonetaryAmt=amount,
				Percent=percent,CoverageLevel=benefitCoverageLevel,TimePeriod=BenefitTimePeriod.CalendarYear };
		}

		///<summary>Opens the window with these benefits, does the action, saves, and returns the texts of the message boxes.</summary>
		private static List<string> OpenAndSave(List<Benefit> listBenefits,Action<FormInsBenefits> action) {
			return WindowRig.Run(() => {
				using FormInsBenefits formInsBenefits=new FormInsBenefits(PLAN_NUM,0) { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,ListBenefits=listBenefits,Note="" };
				formInsBenefits.Show();
				action(formInsBenefits);
				WindowRig.Call(formInsBenefits,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formInsBenefits.DialogResult);
			});
		}

		///<summary>One box of the simplified view for two benefits: one of them was deleted by Save, without a word.</summary>
		[TestMethod]
		[DataRow("maximum")]
		[DataRow("family maximum")]
		[DataRow("deductible")]
		[DataRow("percentage")]
		public void TwoOfOneKind_OpenWithTheFullList_AndBothStay(string kind) {
			BenefitCoverageLevel benefitCoverageLevel=kind.StartsWith("family") ? BenefitCoverageLevel.Family : BenefitCoverageLevel.Individual;
			List<Benefit> listBenefits=kind switch {
				"deductible" => new List<Benefit> { Create(1,InsBenefitType.Deductible,null,50,benefitCoverageLevel:benefitCoverageLevel),
					Create(2,InsBenefitType.Deductible,EbenefitCategory.General,75,benefitCoverageLevel:benefitCoverageLevel) },
				"percentage" => new List<Benefit> { Create(1,InsBenefitType.CoInsurance,EbenefitCategory.Crowns,percent:50),Create(2,InsBenefitType.CoInsurance,EbenefitCategory.Crowns,percent:60) },
				_ => new List<Benefit> { Create(1,InsBenefitType.Limitations,null,1500,benefitCoverageLevel:benefitCoverageLevel),
					Create(2,InsBenefitType.Limitations,EbenefitCategory.General,1000,benefitCoverageLevel:benefitCoverageLevel) }
			};
			listBenefits.Add(Create(3,InsBenefitType.CoInsurance,EbenefitCategory.Restorative,percent:80));
			string expected=string.Join("\n",listBenefits.OrderBy(x => x.BenefitNum));
			List<string> listTexts=OpenAndSave(listBenefits,formInsBenefits => {
				OpenPmsDental.UI.CheckBox checkSimplified=WindowRig.Get<OpenPmsDental.UI.CheckBox>(formInsBenefits,"checkSimplified");
				Assert.IsFalse(checkSimplified.Checked);
				checkSimplified.Checked=true;
				WindowRig.Call(formInsBenefits,"checkSimplified_Click");
				Assert.IsFalse(checkSimplified.Checked);
			});
			Assert.AreEqual(1,listTexts.Count,string.Join(" | ",listTexts));
			StringAssert.Contains(listTexts[0],"room for one benefit of each kind");
			foreach(Benefit benefit in listBenefits.Where(x => x.BenefitNum<3)) {
				StringAssert.Contains(listTexts[0],benefit.ToString());
			}
			Assert.AreEqual(expected,string.Join("\n",listBenefits.OrderBy(x => x.BenefitNum)));
		}

		///<summary>The simplified view's box is in months. One year was saved as 12 years.</summary>
		[TestMethod]
		public void AWaitingPeriodInYears_StaysAsLong() {
			Benefit benefit=Create(1,InsBenefitType.WaitingPeriod,EbenefitCategory.Crowns);
			benefit.QuantityQualifier=BenefitQuantity.Years;
			benefit.Quantity=1;
			List<Benefit> listBenefits=new List<Benefit> { benefit };
			List<string> listTexts=OpenAndSave(listBenefits,formInsBenefits => Assert.AreEqual("12",WindowRig.Get<Control>(formInsBenefits,"textWaitCrowns").Text));
			Assert.AreEqual("",string.Join(" | ",listTexts));
			Assert.AreEqual("12 Months",string.Join(" | ",listBenefits.Select(x => x.Quantity+" "+x.QuantityQualifier)));
		}

		[TestMethod]
		public void OneOfEachKind_OpensSimplified() {
			List<Benefit> listBenefits=new List<Benefit> { Create(1,InsBenefitType.Limitations,EbenefitCategory.General,1500,benefitCoverageLevel:BenefitCoverageLevel.Individual),
				Create(2,InsBenefitType.Limitations,null,3000,benefitCoverageLevel:BenefitCoverageLevel.Family),Create(3,InsBenefitType.CoInsurance,EbenefitCategory.Crowns,percent:50) };
			Benefit benefitPat=Create(4,InsBenefitType.Limitations,null,900,benefitCoverageLevel:BenefitCoverageLevel.Individual);//the patient's own is no second one: it is in the grid
			benefitPat.PlanNum=0;
			benefitPat.PatPlanNum=890012;
			listBenefits.Add(benefitPat);
			List<string> listTexts=OpenAndSave(listBenefits,formInsBenefits => {
				Assert.IsTrue(WindowRig.Get<OpenPmsDental.UI.CheckBox>(formInsBenefits,"checkSimplified").Checked);
				Assert.AreEqual("1,500.00",WindowRig.Get<Control>(formInsBenefits,"textAnnualMax").Text);
			});
			Assert.AreEqual("",string.Join(" | ",listTexts));
			Assert.AreEqual("1 2 3 4",string.Join(" ",listBenefits.Select(x => x.BenefitNum).OrderBy(x => x)));
		}
	}
}

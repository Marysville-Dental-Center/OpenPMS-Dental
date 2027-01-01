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
using UnitTestsCore;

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

		///<summary>ALT+S with the amount still being typed in the list: the benefit kept the old one.</summary>
		[TestMethod]
		public void TheAmountTypedLast_IsSaved_WithAltS() {
			List<Benefit> listBenefits=new List<Benefit> { Create(1,InsBenefitType.Limitations,EbenefitCategory.Crowns,800,benefitCoverageLevel:BenefitCoverageLevel.Individual) };
			DialogResult dialogResult=DialogResult.None;
			List<string> listTexts=WindowRig.Run(() => {
				using FormInsBenefits formInsBenefits=new FormInsBenefits(PLAN_NUM,0) { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,ListBenefits=listBenefits,Note="" };
				formInsBenefits.Show();
				OpenPmsDental.UI.CheckBox checkSimplified=WindowRig.Get<OpenPmsDental.UI.CheckBox>(formInsBenefits,"checkSimplified");
				if(checkSimplified.Checked) {
					checkSimplified.Checked=false;
					WindowRig.Call(formInsBenefits,"checkSimplified_Click");
				}
				OpenPmsDental.UI.GridOD gridBenefits=WindowRig.Get<OpenPmsDental.UI.GridOD>(formInsBenefits,"gridBenefits");
				int row=gridBenefits.ListGridRows.ToList().FindIndex(x => x.Cells[5].Text.StartsWith("8"));
				WindowRig.PressAlt(WindowRig.TypeInCell(gridBenefits,5,row,"900"),'s');
				dialogResult=formInsBenefits.DialogResult;
			});
			Assert.AreEqual("",string.Join(" | ",listTexts));
			Assert.AreEqual(DialogResult.OK,dialogResult);
			Assert.AreEqual(900,listBenefits.Single().MonetaryAmt,0.001);
		}

		///<summary>The same for a substitution code of the plan.</summary>
		[TestMethod]
		public void TheSubstitutionCodeTypedLast_IsSaved_WithAltS() {
			foreach(string procCode in new[] { "D2740","D2751","D8080" }) {
				ProcedureCodeT.CreateProcCode(procCode);
			}
			Cache.Refresh(InvalidType.ProcCodes);
			long codeNum=ProcedureCodes.GetCodeNum("D2740");
			List<SubstitutionLink>? listSubstitutionLinks=null;
			List<string> listTexts=WindowRig.Run(() => {
				using FormInsPlanSubstitution formInsPlanSubstitution=new FormInsPlanSubstitution(new InsPlan { PlanNum=PLAN_NUM }) { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,
					ListSubstitutionLinksOriginal=new List<SubstitutionLink> { new SubstitutionLink { PlanNum=PLAN_NUM,CodeNum=codeNum,SubstitutionCode="D2751" } } };
				formInsPlanSubstitution.Show();
				OpenPmsDental.UI.GridOD gridMain=WindowRig.Get<OpenPmsDental.UI.GridOD>(formInsPlanSubstitution,"gridMain");
				int row=gridMain.ListGridRows.ToList().FindIndex(x => x.Cells[0].Text=="D2740");
				WindowRig.PressAlt(WindowRig.TypeInCell(gridMain,3,row,"D8080"),'s');
				listSubstitutionLinks=formInsPlanSubstitution.ListSubstitutionLinks;
			});
			Assert.IsNotNull(listSubstitutionLinks,string.Join(" | ",listTexts));
			Assert.AreEqual("D8080",listSubstitutionLinks.Single(x => x.CodeNum==codeNum).SubstitutionCode);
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

		///<summary>Two benefits that differ by their category only, one of them without any: Delete took the first of the two, whichever was selected.</summary>
		[TestMethod]
		[DataRow(1)]
		[DataRow(2)]
		public void Delete_TakesTheSelectedBenefit(int benefitNum) {
			List<Benefit> listBenefits=new List<Benefit> { Create(1,InsBenefitType.Limitations,null,1500,benefitCoverageLevel:BenefitCoverageLevel.Individual),
				Create(2,InsBenefitType.Limitations,EbenefitCategory.Crowns,800,benefitCoverageLevel:BenefitCoverageLevel.Individual) };
			List<string> listTexts=OpenAndSave(listBenefits,formInsBenefits => {
				OpenPmsDental.UI.CheckBox checkSimplified=WindowRig.Get<OpenPmsDental.UI.CheckBox>(formInsBenefits,"checkSimplified");
				checkSimplified.Checked=false;
				WindowRig.Call(formInsBenefits,"checkSimplified_Click");
				OpenPmsDental.UI.GridOD gridBenefits=WindowRig.Get<OpenPmsDental.UI.GridOD>(formInsBenefits,"gridBenefits");
				gridBenefits.SetSelected(new Point(5,gridBenefits.ListGridRows.ToList().FindIndex(x => x.Cells[5].Text.StartsWith(benefitNum==1 ? "1" : "8"))));
				WindowRig.Call(formInsBenefits,"butClear_Click");
			});
			Assert.AreEqual("",string.Join(" | ",listTexts));
			Assert.AreEqual(3-benefitNum,listBenefits.Single().BenefitNum);
		}

		#region Separate from the yearly maximum
		private static List<Benefit> CreateWithCrowns(EnumYearlyMaximum yearlyMaximum=EnumYearlyMaximum.Undecided,EbenefitCategory ebenefitCategory=EbenefitCategory.Crowns) {
			ProcedureCodeT.CreateProcCode("D2740");
			ProcedureCodeT.CreateProcCode("D8080");
			Benefit benefit=Create(2,InsBenefitType.Limitations,ebenefitCategory,900,benefitCoverageLevel:BenefitCoverageLevel.Individual);
			benefit.YearlyMaximum=yearlyMaximum;
			return new List<Benefit> { Create(1,InsBenefitType.Limitations,null,1500,benefitCoverageLevel:BenefitCoverageLevel.Individual),benefit };
		}

		///<summary>Opens Edit Benefit on the benefit, does the action and saves.</summary>
		private static Benefit EditBenefit(Benefit benefit,List<Benefit> listBenefits,Action<FormBenefitEdit,OpenPmsDental.UI.CheckBox> action,long patPlanNum=0) {
			List<string> listTexts=WindowRig.Run(() => {
				using FormBenefitEdit formBenefitEdit=new FormBenefitEdit(patPlanNum,PLAN_NUM) { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,BenefitCur=benefit,ListBenefitsAll=listBenefits };
				formBenefitEdit.Show();
				action(formBenefitEdit,WindowRig.Get<OpenPmsDental.UI.CheckBox>(formBenefitEdit,"checkYearlyMax"));
				WindowRig.Call(formBenefitEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formBenefitEdit.DialogResult);
			});
			Assert.AreEqual("",string.Join(" | ",listTexts));
			return benefit;
		}

		private static void Click(FormBenefitEdit formBenefitEdit,OpenPmsDental.UI.CheckBox checkBox) {
			checkBox.Checked=!checkBox.Checked;//as the box does before its Click
			WindowRig.Call(formBenefitEdit,"checkYearlyMax_Click");
		}

		///<summary>The box shows what the estimate does. Only a click decides: the plans that are entered already keep their estimates.</summary>
		[TestMethod]
		public void EditBenefit_ALimitThatNobodyDecided_StaysSo_UntilAClick() {
			List<Benefit> listBenefits=CreateWithCrowns();
			Benefit benefit=EditBenefit(listBenefits[1],listBenefits,(formBenefitEdit,checkBox) => {
				Assert.AreEqual((true,CheckState.Checked),(checkBox.Enabled,checkBox.CheckState));
				Assert.AreEqual("Not decided. Today it is separate from the yearly maximum.",WindowRig.Get<Control>(formBenefitEdit,"labelYearlyMax").Text);
				Assert.IsFalse(WindowRig.Get<Control>(formBenefitEdit,"labelPreview").Text.Contains("yearly"));
				WindowRig.Get<Control>(formBenefitEdit,"textAmount").Text="1000";
			});
			Assert.AreEqual((1000d,EnumYearlyMaximum.Undecided),(benefit.MonetaryAmt,benefit.YearlyMaximum));
			EditBenefit(benefit,listBenefits,(formBenefitEdit,checkBox) => {
				Click(formBenefitEdit,checkBox);
				Assert.AreEqual((CheckState.Unchecked,""),(checkBox.CheckState,WindowRig.Get<Control>(formBenefitEdit,"labelYearlyMax").Text));
				StringAssert.EndsWith(WindowRig.Get<Control>(formBenefitEdit,"labelPreview").Text,", counts toward the yearly maximum");
			});
			Assert.AreEqual(EnumYearlyMaximum.Counts,benefit.YearlyMaximum);
			benefit.YearlyMaximum=EnumYearlyMaximum.Undecided;
			EditBenefit(benefit,listBenefits,(formBenefitEdit,checkBox) => {
				Click(formBenefitEdit,checkBox);
				Click(formBenefitEdit,checkBox);
			});
			Assert.AreEqual(EnumYearlyMaximum.Separate,benefit.YearlyMaximum,"Clicked twice, it looks as before, but now it is decided.");
			listBenefits.Add(Create(3,InsBenefitType.Limitations,null,3000,benefitCoverageLevel:BenefitCoverageLevel.Family));
			benefit.YearlyMaximum=EnumYearlyMaximum.Undecided;
			EditBenefit(benefit,listBenefits,(formBenefitEdit,checkBox) => Assert.AreEqual(CheckState.Indeterminate,checkBox.CheckState));
			Assert.AreEqual(EnumYearlyMaximum.Undecided,benefit.YearlyMaximum);
		}

		[TestMethod]
		public void EditBenefit_TheBoxIsForALimitOnOneKindOfService() {
			List<Benefit> listBenefits=CreateWithCrowns(EnumYearlyMaximum.Separate);
			EditBenefit(listBenefits[0],listBenefits,(formBenefitEdit,checkBox) => Assert.AreEqual((false,CheckState.Unchecked),(checkBox.Enabled,checkBox.CheckState),"The yearly maximum itself."));
			Benefit benefit=EditBenefit(listBenefits[1],listBenefits,(formBenefitEdit,checkBox) => {
				Assert.AreEqual((true,CheckState.Checked,""),(checkBox.Enabled,checkBox.CheckState,WindowRig.Get<Control>(formBenefitEdit,"labelYearlyMax").Text));
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(formBenefitEdit,"listBenefitType").SetSelectedEnum(InsBenefitType.Deductible);
				WindowRig.Call(formBenefitEdit,"listBenefitType_SelectedIndexChanged");
				Assert.AreEqual((false,CheckState.Unchecked),(checkBox.Enabled,checkBox.CheckState));
			});
			Assert.AreEqual((InsBenefitType.Deductible,EnumYearlyMaximum.Undecided),(benefit.BenefitType,benefit.YearlyMaximum));
		}

		///<summary>A limit for a period that is neither a year nor a life has no decision, in the window, in the list, and stored; the OpenPMS API stores the same.</summary>
		[TestMethod]
		[DataRow(BenefitTimePeriod.None)]
		[DataRow(BenefitTimePeriod.NumberInLast12Months)]
		public void EditBenefit_AnotherKindOfPeriod_TakesTheDecisionAway(BenefitTimePeriod benefitTimePeriod) {
			List<Benefit> listBenefits=CreateWithCrowns(EnumYearlyMaximum.Separate);
			Benefit benefit=EditBenefit(listBenefits[1],listBenefits,(formBenefitEdit,checkBox) => {
				Assert.IsTrue(checkBox.Enabled);
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(formBenefitEdit,"listTimePeriod").SetSelectedEnum(benefitTimePeriod);
				WindowRig.Call(formBenefitEdit,"input_Changed");
				Assert.AreEqual((false,CheckState.Unchecked),(checkBox.Enabled,checkBox.CheckState));
			});
			Assert.AreEqual((benefitTimePeriod,EnumYearlyMaximum.Undecided),(benefit.TimePeriod,benefit.YearlyMaximum));
			listBenefits=CreateWithCrowns(EnumYearlyMaximum.Separate);
			OpenAndSave(listBenefits,formInsBenefits => {
				OpenPmsDental.UI.GridRow gridRow=WindowRig.Get<OpenPmsDental.UI.GridOD>(formInsBenefits,"gridBenefits").ListGridRows.Single();
				gridRow.Cells[COL_YEARLY_MAX+1].ComboSelectedIndex=(int)benefitTimePeriod;
				WindowRig.CallWith(formInsBenefits,"gridBenefits_CellSelectionCommitted",new OpenPmsDental.UI.ODGridClickEventArgs(COL_YEARLY_MAX+1,0,MouseButtons.Left));
				Assert.AreEqual("",gridRow.Cells[COL_YEARLY_MAX].Text);
			});
			benefit=listBenefits.Single(x => x.BenefitNum==2);
			Assert.AreEqual((benefitTimePeriod,EnumYearlyMaximum.Undecided),(benefit.TimePeriod,benefit.YearlyMaximum));
		}

		///<summary>A limit that staff add starts not ticked; without a click it is kept so.</summary>
		[TestMethod]
		public void EditBenefit_ANewLimit_Counts() {
			List<Benefit> listBenefits=CreateWithCrowns().Take(1).ToList();
			Benefit benefit=new Benefit { IsNew=true,PlanNum=PLAN_NUM,BenefitType=InsBenefitType.CoInsurance,CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Crowns).CovCatNum,TimePeriod=BenefitTimePeriod.CalendarYear };
			EditBenefit(benefit,listBenefits,(formBenefitEdit,checkBox) => {
				Assert.IsFalse(checkBox.Enabled);
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(formBenefitEdit,"listBenefitType").SetSelectedEnum(InsBenefitType.Limitations);
				WindowRig.Call(formBenefitEdit,"listBenefitType_SelectedIndexChanged");
				WindowRig.Get<Control>(formBenefitEdit,"textAmount").Text="900";
				Assert.AreEqual((true,CheckState.Unchecked),(checkBox.Enabled,checkBox.CheckState));
			});
			Assert.AreEqual((900d,EnumYearlyMaximum.Counts),(benefit.MonetaryAmt,benefit.YearlyMaximum));
		}

		///<summary>An OpenPMS API that cannot keep a decision yet: the box is grey, but what was decided is shown.</summary>
		[TestMethod]
		public void WhenTheApiDoesNotKeepIt_TheBoxIsGrey_AndADecisionIsStillShown() {
			OpenPmsDentalBusiness.Api.InsuranceSetup.InsuranceCalls.FuncIsYearlyMaximumKeptOverride=() => false;
			try {
				List<Benefit> listBenefits=CreateWithCrowns(EnumYearlyMaximum.Counts);
				Benefit benefit=EditBenefit(listBenefits[1],listBenefits,(formBenefitEdit,checkBox) => {
					Assert.AreEqual((false,CheckState.Unchecked),(checkBox.Enabled,checkBox.CheckState));
					Assert.AreEqual("The OpenPMS API of this practice does not keep this yet.",WindowRig.Get<Control>(formBenefitEdit,"labelYearlyMax").Text);
				});
				Assert.AreEqual(EnumYearlyMaximum.Counts,benefit.YearlyMaximum);
				Assert.AreEqual("",string.Join(" | ",OpenAndSave(listBenefits,formInsBenefits => {
					OpenPmsDental.UI.GridOD gridBenefits=WindowRig.Get<OpenPmsDental.UI.GridOD>(formInsBenefits,"gridBenefits");
					Assert.AreEqual("Counts",gridBenefits.ListGridRows.Single().Cells[COL_YEARLY_MAX].Text);
					Assert.IsFalse(gridBenefits.FuncCellIsEditable(COL_YEARLY_MAX,0));
				})));
				Assert.AreEqual(EnumYearlyMaximum.Counts,listBenefits.Single(x => x.BenefitNum==2).YearlyMaximum);
			}
			finally {
				OpenPmsDentalBusiness.Api.InsuranceSetup.InsuranceCalls.FuncIsYearlyMaximumKeptOverride=null;
			}
		}

		private const int COL_YEARLY_MAX=6;

		///<summary>The list says it for each limit and lets it be chosen there. Opened and saved, or with another amount, nothing is decided.</summary>
		[TestMethod]
		public void EditBenefits_TheColumnShowsAndTakesIt() {
			List<Benefit> listBenefits=CreateWithCrowns();
			void edit(string expectedBefore,string expectedAfter,Action<FormInsBenefits,OpenPmsDental.UI.GridRow> action) {
				Assert.AreEqual("",string.Join(" | ",OpenAndSave(listBenefits,formInsBenefits => {
					OpenPmsDental.UI.GridOD gridBenefits=WindowRig.Get<OpenPmsDental.UI.GridOD>(formInsBenefits,"gridBenefits");
					Assert.AreEqual("Yearly Max",gridBenefits.Columns[COL_YEARLY_MAX].Heading);
					Assert.IsTrue(gridBenefits.FuncCellIsEditable(COL_YEARLY_MAX,0));
					Assert.AreEqual(expectedBefore,gridBenefits.ListGridRows.Single().Cells[COL_YEARLY_MAX].Text);
					action(formInsBenefits,gridBenefits.ListGridRows.Single());
					WindowRig.CallWith(formInsBenefits,"gridBenefits_CellSelectionCommitted",new OpenPmsDental.UI.ODGridClickEventArgs(COL_YEARLY_MAX,0,MouseButtons.Left));
					Assert.AreEqual(expectedAfter,gridBenefits.ListGridRows.Single().Cells[COL_YEARLY_MAX].Text);
				})));
			}
			EnumYearlyMaximum getDecision() => listBenefits.Single(x => x.BenefitNum==2).YearlyMaximum;
			edit("(Separate)","(Separate)",(formInsBenefits,gridRow) => { });
			Assert.AreEqual(EnumYearlyMaximum.Undecided,getDecision());
			edit("(Separate)","(Separate)",(formInsBenefits,gridRow) => gridRow.Cells[5].Text="1000");
			Assert.AreEqual((1000d,EnumYearlyMaximum.Undecided),(listBenefits.Single(x => x.BenefitNum==2).MonetaryAmt,getDecision()));
			edit("(Separate)","Counts",(formInsBenefits,gridRow) => {
				gridRow.Cells[COL_YEARLY_MAX].ComboSelectedIndex=(int)EnumYearlyMaximum.Counts;
				gridRow.Cells[COL_YEARLY_MAX].Text="Counts";
			});
			Assert.AreEqual(EnumYearlyMaximum.Counts,getDecision());
			edit("Counts","Counts",(formInsBenefits,gridRow) => gridRow.Cells[5].Text="900");
			Assert.AreEqual((900d,EnumYearlyMaximum.Counts),(listBenefits.Single(x => x.BenefitNum==2).MonetaryAmt,getDecision()));
		}

		///<summary>The simplified view has a box for the limit of orthodontics, but no place for this decision: the plan opens with the full list, as one with two benefits for one box.</summary>
		[TestMethod]
		public void OrthodonticsThatCounts_OpensWithTheFullList() {
			List<Benefit> listBenefits=CreateWithCrowns(EnumYearlyMaximum.Counts,EbenefitCategory.Orthodontics);
			Benefit benefitOrtho=listBenefits[1];
			benefitOrtho.TimePeriod=BenefitTimePeriod.Lifetime;
			benefitOrtho.CoverageLevel=BenefitCoverageLevel.None;
			Assert.IsTrue(Benefits.IsOrthoMaxBenefit(benefitOrtho));
			List<string> listTexts=OpenAndSave(listBenefits,formInsBenefits => {
				OpenPmsDental.UI.CheckBox checkSimplified=WindowRig.Get<OpenPmsDental.UI.CheckBox>(formInsBenefits,"checkSimplified");
				Assert.IsFalse(checkSimplified.Checked);
				checkSimplified.Checked=true;
				WindowRig.Call(formInsBenefits,"checkSimplified_Click");
				Assert.IsFalse(checkSimplified.Checked);
			});
			StringAssert.Contains(listTexts.Single(),"pick another choice under Yearly Max");
			Assert.AreEqual(EnumYearlyMaximum.Counts,listBenefits.Single(x => x.BenefitNum==2).YearlyMaximum);
			benefitOrtho.YearlyMaximum=EnumYearlyMaximum.Separate;
			OpenAndSave(listBenefits,formInsBenefits => Assert.IsTrue(WindowRig.Get<OpenPmsDental.UI.CheckBox>(formInsBenefits,"checkSimplified").Checked));
			Assert.AreEqual(EnumYearlyMaximum.Separate,listBenefits.Single(x => x.BenefitNum==2).YearlyMaximum);
		}

		///<summary>View Insurance Edit Log shows who changed the decision, with the words as they are.</summary>
		[TestMethod]
		public void TheEditLog_ShowsAChangeOfIt() {
			Benefit benefit=CreateWithCrowns()[1];
			benefit.BenefitNum=0;
			Benefits.Insert(benefit);
			try {
				Benefit benefitNew=benefit.Copy();
				benefitNew.YearlyMaximum=EnumYearlyMaximum.Separate;
				Benefits.Update(benefitNew,benefit);
				List<string> listTexts=WindowRig.Run(() => {
					using FormInsEditLogs formInsEditLogs=new FormInsEditLogs(new InsPlan { PlanNum=PLAN_NUM },new List<Benefit>()) { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
					formInsEditLogs.Show();
					List<OpenPmsDental.UI.GridRow> listGridRows=WindowRig.Get<OpenPmsDental.UI.GridOD>(formInsEditLogs,"gridMain").ListGridRows.ToList();
					Assert.AreEqual(1,listGridRows.Count(x => string.Join("|",x.Cells.Skip(6).Select(y => y.Text))=="YearlyMaximum|Undecided|Separate"),
						string.Join("; ",listGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text)))));
				});
				Assert.AreEqual("",string.Join(" | ",listTexts));
			}
			finally {
				DataCore.NonQ("DELETE FROM benefityearlymax WHERE BenefitNum="+POut.Long(benefit.BenefitNum));
				DataCore.NonQ("DELETE FROM benefit WHERE BenefitNum="+POut.Long(benefit.BenefitNum));
				DataCore.NonQ("DELETE FROM inseditlog WHERE ParentKey="+POut.Long(PLAN_NUM));
			}
		}
		#endregion Separate from the yearly maximum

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

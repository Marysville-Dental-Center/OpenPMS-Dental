// The mark "Separate from the yearly maximum" of a limit (docs/specs/yearly-maximum-mark.md): kept with its benefit in benefityearlymax, read wherever benefits are read, copied and deleted with it, carried over by content, and what the
// windows say about it. The amounts are in EstimateCases.json. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace InsuranceTests {
	[TestClass]
	public class YearlyMaximumDbTests {
		private const string TEXT_SEPARATE="separate from the yearly maximum";
		private const string TEXT_COUNTS="counts toward the yearly maximum";
		private static long _planNumLast=996000;
		private long _planNum;

		[TestInitialize]
		public void TestInitialize() {
			InsDb.Begin();
			_planNum=++_planNumLast;
			ProcedureCodeT.CreateProcCode("D2740");
			ProcedureCodeT.CreateProcCode("D8080");
		}

		[TestCleanup]
		public void TestCleanup() {
			if(InsDb.SkipReason!=null) {
				return;
			}
			DataCore.NonQ("DELETE FROM benefityearlymax");
			DataCore.NonQ("DELETE FROM benefit WHERE PlanNum="+POut.Long(_planNum));
			DataCore.NonQ("DELETE FROM inseditlog WHERE ParentKey="+POut.Long(_planNum));
		}

		private Benefit Limit(EbenefitCategory? ebenefitCategory,double amount,EnumYearlyMaximum yearlyMaximum=EnumYearlyMaximum.Undecided,BenefitCoverageLevel benefitCoverageLevel=BenefitCoverageLevel.Individual,long codeNum=0) {
			return new Benefit { PlanNum=_planNum,BenefitType=InsBenefitType.Limitations,CovCatNum=ebenefitCategory==null ? 0 : CovCats.GetForEbenCat(ebenefitCategory.Value).CovCatNum,CodeNum=codeNum,Percent=-1,
				MonetaryAmt=amount,TimePeriod=BenefitTimePeriod.CalendarYear,CoverageLevel=benefitCoverageLevel,YearlyMaximum=yearlyMaximum };
		}

		private Benefit Insert(EbenefitCategory? ebenefitCategory,double amount,EnumYearlyMaximum yearlyMaximum=EnumYearlyMaximum.Undecided) {
			Benefit benefit=Limit(ebenefitCategory,amount,yearlyMaximum);
			Benefits.Insert(benefit);
			return benefit;
		}

		private Benefit Read(Benefit benefit) {
			return Benefits.GetForPlanOrPatPlan(_planNum,0).Single(x => x.BenefitNum==benefit.BenefitNum);
		}

		private static string CountRows(string where="TRUE") {
			return DataCore.GetScalar("SELECT COUNT(*) FROM benefityearlymax WHERE "+where);
		}

		[TestMethod]
		public void TheDecision_IsKeptWithItsBenefit_AndGoesWithIt() {
			Benefit benefit=Insert(EbenefitCategory.Crowns,900);
			Assert.AreEqual((EnumYearlyMaximum.Undecided,"0"),(Read(benefit).YearlyMaximum,CountRows()),"Nobody decided: no row.");
			foreach(EnumYearlyMaximum yearlyMaximum in new[] { EnumYearlyMaximum.Counts,EnumYearlyMaximum.Separate }) {
				Benefit benefitOld=Read(benefit);
				benefit=benefitOld.Copy();
				benefit.YearlyMaximum=yearlyMaximum;
				Benefits.Update(benefit,benefitOld);
				Assert.AreEqual((yearlyMaximum,"1"),(Read(benefit).YearlyMaximum,CountRows()));
			}
			Benefit benefitAmount=Read(benefit).Copy();
			benefitAmount.MonetaryAmt=1000;
			Benefits.Update(benefitAmount,Read(benefit));
			Assert.AreEqual(EnumYearlyMaximum.Separate,Read(benefit).YearlyMaximum,"Another amount changes nothing of it.");
			Benefit benefitChanged=Read(benefit).Copy();
			benefitChanged.BenefitType=InsBenefitType.CoInsurance;//no limit any more
			benefitChanged.Percent=50;
			benefitChanged.MonetaryAmt=-1;
			Benefits.Update(benefitChanged,Read(benefit));
			Assert.AreEqual((EnumYearlyMaximum.Undecided,"0"),(Read(benefit).YearlyMaximum,CountRows()));
			Benefit benefitDeleted=Insert(EbenefitCategory.Endodontics,500,EnumYearlyMaximum.Counts);
			Assert.AreEqual(EnumYearlyMaximum.Counts,Read(benefitDeleted).YearlyMaximum,"Inserted with it.");
			Benefits.Delete(benefitDeleted);
			Assert.AreEqual("0",CountRows());
			Insert(null,1500,EnumYearlyMaximum.Counts);
			Assert.AreEqual("0",CountRows(),"The yearly maximum itself has none.");
		}

		///<summary>A subscription whose plan is gone: its number of a plan is 0, which every benefit of one patient alone has too.</summary>
		[TestMethod]
		public void WithoutThePlan_NobodyElsesBenefitsAreRead() {
			DataCore.NonQ("DELETE FROM benefit WHERE PatPlanNum IN (996101,996102)");
			Benefit benefitOwn=new Benefit { PatPlanNum=996101,BenefitType=InsBenefitType.CoInsurance,Percent=50,MonetaryAmt=-1 };
			Benefit benefitOfAnother=new Benefit { PatPlanNum=996102,BenefitType=InsBenefitType.CoInsurance,Percent=10,MonetaryAmt=-1 };
			Benefits.Insert(benefitOwn);
			Benefits.Insert(benefitOfAnother);
			List<Benefit> listBenefits=Benefits.Refresh(new List<PatPlan> { new PatPlan { PatPlanNum=996101,InsSubNum=996103 } },new List<InsSub> { new InsSub { InsSubNum=996103 } });
			DataCore.NonQ("DELETE FROM benefit WHERE PatPlanNum IN (996101,996102)");
			CollectionAssert.AreEqual(new[] { benefitOwn.BenefitNum },listBenefits.Select(x => x.BenefitNum).ToList());
		}

		///<summary>View Insurance Edit Log: a change of the decision is logged as a column's is. A new benefit has its one line only, whatever was decided; a deleted one has a line for each of its values.</summary>
		[TestMethod]
		public void TheDecision_IsInTheEditLog_AsAColumnIs() {
			Benefit benefit=Insert(EbenefitCategory.Crowns,900);
			Benefit benefitNew=Insert(EbenefitCategory.Endodontics,500,EnumYearlyMaximum.Separate);
			string getLog(Benefit benefitLogged) => string.Join("; ",DataCore.GetTable("SELECT FieldName,OldValue,NewValue,ParentKey FROM inseditlog WHERE LogType="+POut.Int((int)InsEditLogType.Benefit)+" AND FKey="
				+POut.Long(benefitLogged.BenefitNum)+" AND FieldName IN ('BenefitNum','YearlyMaximum','MonetaryAmt') ORDER BY InsEditLogNum").Rows.Cast<System.Data.DataRow>()
				.Select(x => x["FieldName"]+" "+x["OldValue"]+" > "+x["NewValue"]+(x["ParentKey"].ToString()==_planNum.ToString() ? "" : " of another plan")));
			string logNew="BenefitNum NEW > "+benefit.BenefitNum;
			Assert.AreEqual((logNew,"BenefitNum NEW > "+benefitNew.BenefitNum),(getLog(benefit),getLog(benefitNew)));
			void change(Action<Benefit> action) {
				Benefit benefitOld=Read(benefit);
				Benefit benefitChanged=benefitOld.Copy();
				action(benefitChanged);
				Benefits.Update(benefitChanged,benefitOld);
			}
			change(x => x.YearlyMaximum=EnumYearlyMaximum.Counts);
			change(x => x.MonetaryAmt=1000);
			change(x => x.YearlyMaximum=EnumYearlyMaximum.Separate);
			change(x => x.YearlyMaximum=EnumYearlyMaximum.Undecided);
			string logChanged=logNew+"; YearlyMaximum Undecided > Counts; MonetaryAmt 900 > 1000; YearlyMaximum Counts > Separate; YearlyMaximum Separate > Undecided";
			Assert.AreEqual(logChanged,getLog(benefit));
			Benefits.Delete(Read(benefit));
			Benefits.Delete(Read(benefitNew));
			StringAssert.StartsWith(getLog(benefit),logChanged+"; BenefitNum "+benefit.BenefitNum+" > DELETED; ");
			StringAssert.Contains(getLog(benefit),"; YearlyMaximum Undecided > DELETED");
			StringAssert.Contains(getLog(benefitNew),"; YearlyMaximum Separate > DELETED");
		}

		///<summary>Every read of a plan's benefits has it, else the estimate would go one way here and another there.</summary>
		[TestMethod]
		public void EveryRead_HasTheDecision() {
			Benefit benefit=Insert(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate);
			Patient patient=PatientT.CreatePatient();
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,_planNum);
			PatPlan patPlan=PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
			List<PatPlan> listPatPlans=new List<PatPlan> { patPlan };
			List<InsSub> listInsSubs=new List<InsSub> { insSub };
			foreach((string name,List<Benefit> listBenefits) in new (string,List<Benefit>)[] {
				("Refresh",Benefits.Refresh(listPatPlans,listInsSubs)),
				("GetAllForPatPlans",Benefits.GetAllForPatPlans(listPatPlans,listInsSubs)),
				("GetForPlanOrPatPlan",Benefits.GetForPlanOrPatPlan(_planNum,patPlan.PatPlanNum)) })
			{
				Assert.AreEqual(EnumYearlyMaximum.Separate,listBenefits.Single(x => x.BenefitNum==benefit.BenefitNum).YearlyMaximum,name);
			}
		}

		///<summary>A database that is restarted can give the number of a deleted benefit to a new one. Its row must not decide for the new one.</summary>
		[TestMethod]
		public void ARowOfAnEarlierBenefitWithTheNumber_DecidesNothing_AndMaintenanceRemovesIt() {
			Benefit benefit=Insert(EbenefitCategory.Crowns,900);
			Benefit benefitDecided=Insert(EbenefitCategory.Endodontics,500,EnumYearlyMaximum.Counts);
			DataCore.NonQ("INSERT INTO benefityearlymax (BenefitNum,BenefitDateTEntry,IsSeparate) VALUES ("+POut.Long(benefit.BenefitNum)+",'2020-01-02 03:04:05',1),(99999999,'2020-01-02 03:04:05',1)");
			Assert.AreEqual(EnumYearlyMaximum.Undecided,Read(benefit).YearlyMaximum);
			StringAssert.EndsWith(DatabaseMaintenances.BenefitYearlyMaxWithInvalidBenefit(false,DbmMode.Check),": 2\r\n");
			StringAssert.EndsWith(DatabaseMaintenances.BenefitYearlyMaxWithInvalidBenefit(false,DbmMode.Fix),": 2\r\n");
			Assert.AreEqual("",DatabaseMaintenances.BenefitYearlyMaxWithInvalidBenefit(false,DbmMode.Check));
			Assert.AreEqual(EnumYearlyMaximum.Counts,Read(benefitDecided).YearlyMaximum);
			//Decided now, the row is this benefit's.
			DataCore.NonQ("INSERT INTO benefityearlymax (BenefitNum,BenefitDateTEntry,IsSeparate) VALUES ("+POut.Long(benefit.BenefitNum)+",'2020-01-02 03:04:05',1)");
			Benefit benefitNew=Read(benefit).Copy();
			benefitNew.YearlyMaximum=EnumYearlyMaximum.Counts;
			Benefits.Update(benefitNew,Read(benefit));
			Assert.AreEqual(EnumYearlyMaximum.Counts,Read(benefit).YearlyMaximum);
		}

		///<summary>A benefit without an entry time has zeros or 0001-01-01, and Dates With Zeros changes the one into the other in one of the two tables. The decision is the benefit's either way: maintenance keeps it, and does
		///not take the limit for a duplicate of one that nobody decided.</summary>
		[TestMethod]
		[DataRow("0000-00-00","0001-01-01")]
		[DataRow("0001-01-01","0000-00-00")]
		public void WithoutAnEntryTime_ZerosAndTheFirstDay_AreTheSame(string entryBenefit,string entryMark) {
			Benefit benefit=Insert(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate);
			Insert(EbenefitCategory.Crowns,900);
			DataCore.NonQ("UPDATE benefit SET SecDateTEntry='"+entryBenefit+"'");
			DataCore.NonQ("UPDATE benefityearlymax SET BenefitDateTEntry='"+entryMark+"'");
			Assert.AreEqual("",DatabaseMaintenances.BenefitYearlyMaxWithInvalidBenefit(false,DbmMode.Check));
			Assert.AreEqual("",DatabaseMaintenances.BenefitYearlyMaxWithInvalidBenefit(false,DbmMode.Fix));
			Assert.AreEqual("",DatabaseMaintenances.BenefitsWithExactDuplicatesForInsPlan(false,DbmMode.Fix));
			Assert.AreEqual(EnumYearlyMaximum.Separate,Read(benefit).YearlyMaximum);
			Assert.AreEqual(2,Benefits.GetForPlanOrPatPlan(_planNum,0).Count);
		}

		///<summary>Whoever saves it: a limit for a period that is neither a year nor a life keeps no decision.</summary>
		[TestMethod]
		public void AnotherKindOfPeriod_LeavesNoRow() {
			foreach(BenefitTimePeriod benefitTimePeriod in new[] { BenefitTimePeriod.None,BenefitTimePeriod.NumberInLast12Months }) {
				Benefit benefit=Insert(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate);
				Assert.AreEqual("1",CountRows());
				Benefit benefitNew=Read(benefit).Copy();
				benefitNew.TimePeriod=benefitTimePeriod;
				Benefits.Update(benefitNew,Read(benefit));
				Assert.AreEqual(("0",EnumYearlyMaximum.Undecided),(CountRows(),Read(benefit).YearlyMaximum));
			}
		}

		///<summary>A change of the tick alone must be saved, and must be seen where plans and lists of benefits are compared.</summary>
		[TestMethod]
		public void TheDecisionAlone_IsAChange() {
			Benefit benefit=Insert(EbenefitCategory.Crowns,900);
			Benefit benefitNew=benefit.Copy();
			benefitNew.YearlyMaximum=EnumYearlyMaximum.Separate;
			Assert.IsFalse(benefitNew.IsSimilar(benefit));
			Assert.AreNotEqual(InsPlanMergeMismatches.GetBenefitKeys(new List<Benefit> { benefit })[0],InsPlanMergeMismatches.GetBenefitKeys(new List<Benefit> { benefitNew })[0]);
			Benefits.UpdateList(new List<Benefit> { benefit },new List<Benefit> { benefitNew });
			Assert.AreEqual(EnumYearlyMaximum.Separate,Read(benefit).YearlyMaximum);
			Assert.AreEqual(benefit+", "+TEXT_SEPARATE,Read(benefit).ToString(),"The benefit in words, as the lists and questions show it.");
		}

		///<summary>Two benefits that differ in the decision only: a person has to say which is right.</summary>
		[TestMethod]
		public void ExactDuplicates_AreThoseWithTheSameDecision() {
			Benefit benefitCounts=Insert(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Counts);
			Insert(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate);
			Insert(EbenefitCategory.Crowns,900);
			DatabaseMaintenances.BenefitsWithExactDuplicatesForInsPlan(false,DbmMode.Fix);
			Assert.AreEqual(3,Benefits.GetForPlanOrPatPlan(_planNum,0).Count);
			Insert(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Counts);
			DatabaseMaintenances.BenefitsWithExactDuplicatesForInsPlan(false,DbmMode.Fix);
			List<Benefit> listBenefits=Benefits.GetForPlanOrPatPlan(_planNum,0);
			Assert.AreEqual((3,benefitCounts.BenefitNum,"2"),(listBenefits.Count,listBenefits.Single(x => x.YearlyMaximum==EnumYearlyMaximum.Counts).BenefitNum,CountRows()));
		}

		[TestMethod]
		public void APlansBenefitsDeletedTogether_LeaveNoRow() {
			Insert(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Counts);
			Insert(EbenefitCategory.Endodontics,500,EnumYearlyMaximum.Separate);
			List<Benefit> listBenefits=Benefits.GetForPlanOrPatPlan(_planNum,0);
			Assert.AreEqual("2",CountRows());
			Benefits.DeleteForPlan(_planNum);
			Assert.AreEqual((0,"0"),(Benefits.GetForPlanOrPatPlan(_planNum,0).Count,CountRows()));
			Assert.AreEqual(2,listBenefits.Count);
		}

		///<summary>Trojan's file replaces the benefits and says nothing of it: the new limit for the same codes takes it, whatever its amount, when only one can be meant.</summary>
		[TestMethod]
		public void BenefitsWrittenAnew_TakeTheDecisionOfTheOneTheyReplace() {
			string carryOver(params Benefit[] arrayBenefitsOld) {
				Benefit benefitNew=Limit(EbenefitCategory.Crowns,1000);
				BenefitYearlyMaxes.CarryOver(arrayBenefitsOld.ToList(),new List<Benefit> { benefitNew });
				return benefitNew.YearlyMaximum.ToString();
			}
			Assert.AreEqual("Separate",carryOver(Limit(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate),Limit(EbenefitCategory.Endodontics,900,EnumYearlyMaximum.Counts)));
			Assert.AreEqual("Undecided",carryOver(Limit(EbenefitCategory.Crowns,900)),"Nobody decided the old one either.");
			Assert.AreEqual("Undecided",carryOver(Limit(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate),Limit(EbenefitCategory.Crowns,800,EnumYearlyMaximum.Separate)),"Two can be meant.");
			Assert.AreEqual("Undecided",carryOver(Limit(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate,BenefitCoverageLevel.Family)),"The family's is another one.");
			Assert.AreEqual("Undecided",carryOver(Limit(EbenefitCategory.Restorative,900,EnumYearlyMaximum.Separate)),"Other codes.");
			Benefit benefitLifetime=Limit(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate);
			benefitLifetime.TimePeriod=BenefitTimePeriod.Lifetime;
			Assert.AreEqual("Undecided",carryOver(benefitLifetime));
			Benefit benefitServiceYear=Limit(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate);
			benefitServiceYear.TimePeriod=BenefitTimePeriod.ServiceYear;
			Assert.AreEqual("Separate",carryOver(benefitServiceYear),"A year is a year.");
			Benefit benefitPat=Limit(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate);
			benefitPat.PatPlanNum=5;
			benefitPat.PlanNum=0;
			Assert.AreEqual("Undecided",carryOver(benefitPat),"A patient's own.");
		}

		///<summary>What Edit Benefit says about a limit that nobody decided is what the estimate does with it.</summary>
		[TestMethod]
		public void NotDecided_TheWindowsSayWhatTheEstimateDoes() {
			string describe(Benefit benefit,params Benefit[] arrayMaximums) {
				List<Benefit> listBenefits=arrayMaximums.Append(benefit).ToList();
				(EnumYearlyMaximumToday person,EnumYearlyMaximumToday family) today=BenefitYearlyMaxRules.GetToday(benefit,benefit,listBenefits,_planNum,0);
				bool? isTicked=BenefitYearlyMaxRules.IsTicked(benefit.YearlyMaximum,today);
				return (isTicked==null ? "third" : isTicked.Value ? "ticked" : "not ticked")+" | "+BenefitYearlyMaxRules.GetText(benefit.YearlyMaximum,today)+" | "+BenefitYearlyMaxRules.GetColumnText(benefit.YearlyMaximum,today);
			}
			Benefit person=Limit(null,1500);
			Benefit family=Limit(null,3000,benefitCoverageLevel:BenefitCoverageLevel.Family);
			Assert.AreEqual("not ticked | Not decided. The plan has no yearly maximum. | ",describe(Limit(EbenefitCategory.Crowns,900)));
			Assert.AreEqual("ticked | Not decided. Today it is separate from the yearly maximum. | (Separate)",describe(Limit(EbenefitCategory.Crowns,900),person));
			Assert.AreEqual("not ticked | Not decided. Today it counts toward the family's yearly maximum. | (Counts)",describe(Limit(EbenefitCategory.Crowns,900),family));
			Assert.AreEqual("third | Not decided. Today it is separate from the person's yearly maximum and counts toward the family's. | (Mixed)",describe(Limit(EbenefitCategory.Crowns,900),person,family));
			Assert.AreEqual("ticked | Not decided. Today it is separate from the yearly maximum. | (Separate)",describe(Limit(EbenefitCategory.Orthodontics,900),person,family));
			CodeGroup codeGroup=CodeGroupDbTests.NewCodeGroup("D2740");
			Benefit benefitGroup=Limit(null,900);
			benefitGroup.CodeGroupNum=codeGroup.CodeGroupNum;
			Assert.AreEqual("not ticked | Not decided. Today it counts toward the yearly maximum. | (Counts)",describe(benefitGroup,person,family));
			Assert.AreEqual("ticked |  | Separate",describe(Limit(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate),person,family));
			Assert.AreEqual("not ticked |  | Counts",describe(Limit(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Counts),person));
			//A limit for one of the codes that is more specific, and decided, says nothing about the others.
			ProcedureCode procedureCode=ProcedureCodeT.CreateProcCode("D2750");
			Assert.AreEqual("ticked | Not decided. Today it is separate from the yearly maximum. | (Separate)",
				describe(Limit(EbenefitCategory.Crowns,900),person,Limit(null,500,EnumYearlyMaximum.Counts,codeNum:procedureCode.CodeNum)));
		}

		///<summary>The owner's choice: a limit that staff add counts. Not orthodontics, which most plans keep apart; and a patient's own follows the plan's.</summary>
		[TestMethod]
		public void ANewLimit_Counts() {
			EnumYearlyMaximum get(Benefit benefit,params Benefit[] arrayBenefits) => BenefitYearlyMaxRules.GetToSave(benefit,new Benefit { BenefitType=InsBenefitType.CoInsurance,Percent=80,MonetaryAmt=-1 },null,arrayBenefits.ToList(),_planNum,7);
			Assert.AreEqual(EnumYearlyMaximum.Counts,get(Limit(EbenefitCategory.Crowns,900)));
			Assert.AreEqual(EnumYearlyMaximum.Undecided,get(Limit(EbenefitCategory.Orthodontics,900)));
			Assert.AreEqual(EnumYearlyMaximum.Undecided,get(Limit(null,1500)),"The yearly maximum itself.");
			Benefit benefitPat=Limit(EbenefitCategory.Crowns,1200);
			benefitPat.PlanNum=0;
			benefitPat.PatPlanNum=7;
			Assert.AreEqual(EnumYearlyMaximum.Counts,get(benefitPat));
			Assert.AreEqual(EnumYearlyMaximum.Separate,get(benefitPat,Limit(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Separate)));
			Assert.AreEqual(EnumYearlyMaximum.Undecided,get(benefitPat,Limit(EbenefitCategory.Crowns,900)));
			//A limit that was there keeps what it had, also when its codes change; a choice in the window goes before everything.
			Assert.AreEqual(EnumYearlyMaximum.Undecided,BenefitYearlyMaxRules.GetToSave(Limit(EbenefitCategory.Crowns,900),Limit(EbenefitCategory.Endodontics,900),null,new List<Benefit>(),_planNum,0));
			Assert.AreEqual(EnumYearlyMaximum.Separate,BenefitYearlyMaxRules.GetToSave(Limit(EbenefitCategory.Crowns,900),Limit(EbenefitCategory.Endodontics,900,EnumYearlyMaximum.Separate),null,new List<Benefit>(),_planNum,0));
			Assert.AreEqual(EnumYearlyMaximum.Counts,
				BenefitYearlyMaxRules.GetToSave(Limit(EbenefitCategory.Crowns,900),Limit(EbenefitCategory.Endodontics,900,EnumYearlyMaximum.Separate),EnumYearlyMaximum.Counts,new List<Benefit>(),_planNum,0));
			StringAssert.EndsWith(BenefitEditRules.GetPreviewText(Limit(EbenefitCategory.Crowns,900,EnumYearlyMaximum.Counts),"Crowns","","","",isPat:false),", "+TEXT_COUNTS);
		}
	}
}

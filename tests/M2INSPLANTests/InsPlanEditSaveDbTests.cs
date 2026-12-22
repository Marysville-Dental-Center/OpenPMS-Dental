// BUGS-INSURANCE, bugs 1 to 4, 26 and the ones found with them (docs/specs/api-insurance-setup.md, section 9): what the Edit Insurance Plan
// window's Save writes for each choice (InsPlanEditSave), on the scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using static M2INSPLANTests.InsTestData;

namespace M2INSPLANTests {
	[TestClass]
	public class InsPlanEditSaveDbTests {
		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
		}

		///<summary>The save as the window prepares it: opened on the subscription's plan, or with planPicked chosen from the list.</summary>
		private static InsPlanEditSave Open(Covered covered,InsPlan? planPicked=null,bool isNewPlan=false) {
			InsPlan planOpened=InsPlans.GetPlan(covered.InsSub.PlanNum,new List<InsPlan>());
			InsPlan planShown=(planPicked??planOpened).Copy();
			List<Benefit> listBenefits=Benefits.GetForPlanOrPatPlan(planShown.PlanNum,covered.PatPlan.PatPlanNum);
			return new InsPlanEditSave { PlanOpened=planOpened,PlanShown=planShown,PlanShownOriginal=planShown.Copy(),Sub=covered.InsSub,
				PatNum=covered.Patient.PatNum,ListBenefitsOriginal=listBenefits.Select(x => x.Copy()).ToList(),ListBenefits=listBenefits,IsNewPlan=isNewPlan,
				CanEditPlan=true };
		}

		private static SubstitutionLink NewLink(long planNum,long codeNum) {
			SubstitutionLink substitutionLink=new SubstitutionLink { PlanNum=planNum,CodeNum=codeNum,SubstitutionCode="Z0001",SubstOnlyIf=SubstitutionCondition.Molar };
			SubstitutionLinks.Insert(substitutionLink);
			return substitutionLink;
		}

		private static string GetLinks(long planNum) {
			return string.Join(",",SubstitutionLinks.GetAllForPlans(planNum).Select(x => x.CodeNum).OrderBy(x => x));
		}

		private static void NewOverride(long planNum,long codeNum) {
			InsPlanPreferences.Insert(new InsPlanPreference { PlanNum=planNum,FKey=codeNum,FKeyType=InsPlanPrefFKeyType.ProcCodeNoBillIns,
				ValueString=NoBillInsOverride.DoNotUsuallyBillToIns.ToString() });
		}

		private static string GetOverrides(long planNum) {
			return Scalar("SELECT GROUP_CONCAT(FKey ORDER BY FKey) FROM insplanpreference WHERE PlanNum="+planNum);
		}

		#region The choice
		[TestMethod]
		public void GetWrite_EveryCase() {
			//fromList, new, picked, planChanged, listsChanged, forAll, others -> written
			(bool,bool,bool,bool,bool,bool,int,InsPlanWrite)[] arrayCases={
				(true,false,false,false,true,false,5,InsPlanWrite.None),
				(true,false,false,true,false,false,5,InsPlanWrite.Update),
				//The patient's own plan.
				(false,false,false,false,false,false,1,InsPlanWrite.None),
				(false,false,false,false,true,false,1,InsPlanWrite.InsertCopy),
				(false,false,false,true,false,false,1,InsPlanWrite.InsertCopy),
				(false,false,false,false,true,false,0,InsPlanWrite.None),
				(false,false,false,true,false,false,0,InsPlanWrite.Update),
				(false,false,false,false,true,true,1,InsPlanWrite.None),
				(false,false,false,true,true,true,1,InsPlanWrite.Update),
				//A plan picked for existing coverage.
				(false,false,true,false,false,false,1,InsPlanWrite.None),
				(false,false,true,false,true,false,1,InsPlanWrite.InsertCopy),
				(false,false,true,true,false,false,1,InsPlanWrite.InsertCopy),
				(false,false,true,true,false,false,0,InsPlanWrite.Update),
				(false,false,true,true,false,true,1,InsPlanWrite.Update),
				//New insurance.
				(false,true,false,true,true,false,0,InsPlanWrite.Update),
				(false,true,false,false,true,false,0,InsPlanWrite.None),
				(false,true,true,false,false,false,1,InsPlanWrite.None),
				(false,true,true,false,true,false,1,InsPlanWrite.FillNewPlan),
				(false,true,true,true,false,false,0,InsPlanWrite.FillNewPlan),
				(false,true,true,true,false,true,1,InsPlanWrite.Update),
			};
			foreach((bool isFromList,bool isNew,bool isPicked,bool isPlan,bool areLists,bool isForAll,int others,InsPlanWrite expected) in arrayCases) {
				Assert.AreEqual(expected,InsPlanEditSave.GetWrite(isFromList,isNew,isPicked,isPlan,areLists,isForAll,others),
					$"list {isFromList}, new {isNew}, picked {isPicked}, plan {isPlan}, benefits {areLists}, all {isForAll}, others {others}");
			}
		}
		#endregion The choice

		#region Bug 1
		[TestMethod]
		public void OnlyBenefitsChanged_CreateNew_GivesThisCoverageItsOwnPlan_TheSharedOneStays() {
			InsPlan plan=NewPlan();
			NewBenefit(plan.PlanNum,1000);
			NewBenefit(plan.PlanNum,50);
			NewLink(plan.PlanNum,11);
			NewOverride(plan.PlanNum,21);
			Covered covered=Cover(plan.PlanNum);
			Covered other=Cover(plan.PlanNum);
			InsPlanEditSave save=Open(covered);
			save.ListBenefits.Single(x => x.MonetaryAmt==1000).MonetaryAmt=1500;
			Assert.AreEqual(InsPlanWrite.InsertCopy,save.Save());
			long planNumNew=covered.InsSub.PlanNum;
			Assert.AreNotEqual(plan.PlanNum,planNumNew);
			Assert.AreEqual(planNumNew,save.PlanShown.PlanNum);
			Assert.AreEqual("50,1000",GetAmounts(plan.PlanNum),"The others' benefits are as they were.");
			Assert.AreEqual("50,1500",GetAmounts(planNumNew));
			Assert.AreEqual(plan.PlanNum,GetSub(other.InsSub.InsSubNum).PlanNum);
			Assert.IsTrue(InsPlans.AreEqualValue(plan,InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>())));
			Assert.AreEqual(plan.GroupNum,InsPlans.GetPlan(planNumNew,new List<InsPlan>()).GroupNum);
			Assert.AreEqual("11",GetLinks(planNumNew));
			Assert.AreEqual("11",GetLinks(plan.PlanNum));
			Assert.AreEqual("21",GetOverrides(planNumNew),"The billing overrides come along.");
			Assert.AreEqual("21",GetOverrides(plan.PlanNum));
			Assert.IsNotNull(InsVerifies.GetOneByFKey(planNumNew,VerifyTypes.InsuranceBenefit));
		}

		[TestMethod]
		public void OnlyBenefitsChanged_ForAll_ChangesTheSharedPlan() {
			InsPlan plan=NewPlan();
			NewBenefit(plan.PlanNum,1000);
			Covered covered=Cover(plan.PlanNum);
			Cover(plan.PlanNum);
			InsPlanEditSave save=Open(covered);
			save.IsForAll=true;
			save.ListBenefits[0].MonetaryAmt=1500;
			Assert.AreEqual(InsPlanWrite.None,save.Save());
			Assert.AreEqual(plan.PlanNum,covered.InsSub.PlanNum);
			Assert.AreEqual("1500",GetAmounts(plan.PlanNum));
		}

		[TestMethod]
		public void OnlyBenefitsChanged_NobodyElseOnThePlan_NoNewPlan() {
			InsPlan plan=NewPlan();
			NewBenefit(plan.PlanNum,1000);
			Covered covered=Cover(plan.PlanNum);
			InsPlanEditSave save=Open(covered);
			save.ListBenefits.Clear();
			Assert.AreEqual(InsPlanWrite.None,save.Save());
			Assert.AreEqual(plan.PlanNum,covered.InsSub.PlanNum);
			Assert.AreEqual("",GetAmounts(plan.PlanNum));
		}

		[TestMethod]
		public void OnlyTheSubstitutionCodesChanged_CreateNew_TheSharedPlanKeepsItsCodes() {
			InsPlan plan=NewPlan();
			SubstitutionLink link=NewLink(plan.PlanNum,11);
			Covered covered=Cover(plan.PlanNum);
			Cover(plan.PlanNum);
			InsPlanEditSave save=Open(covered);
			save.ListSubstitutionLinksOriginal=SubstitutionLinks.GetAllForPlans(plan.PlanNum);
			save.ListSubstitutionLinks=SubstitutionLinks.GetAllForPlans(plan.PlanNum);
			save.ListSubstitutionLinks.Add(new SubstitutionLink { PlanNum=plan.PlanNum,CodeNum=12,SubstitutionCode="Z0002" });
			Assert.AreEqual(InsPlanWrite.InsertCopy,save.Save());
			Assert.AreEqual("11,12",GetLinks(covered.InsSub.PlanNum));
			Assert.AreEqual("11",GetLinks(plan.PlanNum));
			Assert.AreEqual(link.SubstitutionLinkNum,SubstitutionLinks.GetAllForPlans(plan.PlanNum).Single().SubstitutionLinkNum);
		}

		[TestMethod]
		public void TheSubstitutionCodesChanged_ForAll_AreSavedOnThePlan() {
			InsPlan plan=NewPlan();
			NewLink(plan.PlanNum,11);
			Covered covered=Cover(plan.PlanNum);
			Cover(plan.PlanNum);
			InsPlanEditSave save=Open(covered);
			save.IsForAll=true;
			save.ListSubstitutionLinksOriginal=SubstitutionLinks.GetAllForPlans(plan.PlanNum);
			save.ListSubstitutionLinks=new List<SubstitutionLink> { new SubstitutionLink { PlanNum=plan.PlanNum,CodeNum=12,SubstitutionCode="Z0002" } };
			save.Save();
			Assert.AreEqual("12",GetLinks(plan.PlanNum));
		}
		#endregion Bug 1

		#region Bugs 2 to 4
		[TestMethod]
		public void PickedPlanWithOneOtherSubscriber_CreateNew_TheirPlanStays() {
			InsPlan plan=NewPlan();
			Covered covered=Cover(plan.PlanNum);
			InsPlan planPicked=NewPlan();
			NewLink(plan.PlanNum,11);
			NewLink(planPicked.PlanNum,12);
			Covered other=Cover(planPicked.PlanNum);
			Assert.AreEqual(1,InsSubs.GetSubscriberCountForPlan(planPicked.PlanNum,covered.InsSub.InsSubNum),"The other person's, though this one is not on it.");
			Assert.AreEqual(0,InsSubs.GetSubscriberCountForPlan(planPicked.PlanNum,other.InsSub.InsSubNum));
			InsPlanEditSave save=Open(covered,planPicked);
			save.PlanShown.GroupName="Another Group";
			Assert.AreEqual(InsPlanWrite.InsertCopy,save.Save());
			Assert.AreEqual("Synthetic Group",InsPlans.GetPlan(planPicked.PlanNum,new List<InsPlan>()).GroupName);
			Assert.AreEqual("Another Group",InsPlans.GetPlan(covered.InsSub.PlanNum,new List<InsPlan>()).GroupName);
			Assert.AreEqual("12",GetLinks(covered.InsSub.PlanNum),"The substitution codes of the plan picked, not of the one before (bug 4).");
		}

		[TestMethod]
		public void OnlyTheRxBinOrACanadianCodeChanged_IsSaved() {
			foreach(Action<InsPlan> actionSet in new Action<InsPlan>[] { x => x.RxBIN="123456",x => x.CanadianDiagnosticCode="A1",
				x => x.CanadianInstitutionCode="B2",x => x.SopCode="C3" })
			{
				InsPlan plan=NewPlan();
				Covered covered=Cover(plan.PlanNum);
				InsPlanEditSave save=Open(covered);
				actionSet(save.PlanShown);
				Assert.AreEqual(InsPlanWrite.Update,save.Save());
				InsPlan planDb=InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>());
				Assert.AreEqual("123456A1B2C3".Contains(planDb.RxBIN+planDb.CanadianDiagnosticCode+planDb.CanadianInstitutionCode+planDb.SopCode),true);
				Assert.IsFalse(InsPlans.AreEqualValue(plan,planDb));
			}
		}

		[TestMethod]
		public void AreEqualValue_NullAndEmptyAreTheSameCode() {
			Assert.IsTrue(InsPlans.AreEqualValue(new InsPlan { RxBIN="",SopCode="" },new InsPlan()));
		}
		#endregion Bugs 2 to 4

		#region Bug 26
		[TestMethod]
		public void CreateNew_AlsoSavesThePatientsOwnBenefits() {
			InsPlan plan=NewPlan();
			NewBenefit(plan.PlanNum,1000);
			Covered covered=Cover(plan.PlanNum);
			Cover(plan.PlanNum);
			long patPlanNum=covered.PatPlan.PatPlanNum;
			NewBenefit(0,20,patPlanNum);
			NewBenefit(0,30,patPlanNum);
			InsPlanEditSave save=Open(covered);
			save.PlanShown.GroupName="Another Group";
			save.ListBenefits.Single(x => x.MonetaryAmt==20).MonetaryAmt=25;
			save.ListBenefits.RemoveAll(x => x.MonetaryAmt==30);
			save.ListBenefits.Add(new Benefit { PatPlanNum=patPlanNum,BenefitType=InsBenefitType.Limitations,Percent=-1,MonetaryAmt=40 });
			Assert.AreEqual(InsPlanWrite.InsertCopy,save.Save());
			Assert.AreEqual("25,40",Join(Benefits.GetForPlanOrPatPlan(-1,patPlanNum)),"Changed, deleted and added.");
			Assert.AreEqual("1000",GetAmounts(plan.PlanNum));
			Assert.AreEqual("1000",GetAmounts(covered.InsSub.PlanNum));
		}

		[TestMethod]
		public void OnlyThePatientsOwnBenefitChanged_NoNewPlan() {
			InsPlan plan=NewPlan();
			Covered covered=Cover(plan.PlanNum);
			Cover(plan.PlanNum);
			NewBenefit(0,20,covered.PatPlan.PatPlanNum);
			InsPlanEditSave save=Open(covered);
			save.ListBenefits[0].MonetaryAmt=25;
			Assert.AreEqual(InsPlanWrite.None,save.Save());
			Assert.AreEqual(plan.PlanNum,covered.InsSub.PlanNum);
			Assert.AreEqual("25",Join(Benefits.GetForPlanOrPatPlan(-1,covered.PatPlan.PatPlanNum)));
		}
		#endregion Bug 26

		#region New insurance with a plan picked
		[TestMethod]
		public void NewInsurance_PickedAndChanged_CreateNew_FillsTheEmptyPlan() {
			InsPlan planEmpty=NewPlan();
			NewBenefit(planEmpty.PlanNum,1);//a default benefit
			Covered covered=Cover(planEmpty.PlanNum);
			InsPlan planPicked=NewPlan();
			NewBenefit(planPicked.PlanNum,1000);
			NewLink(planPicked.PlanNum,12);
			NewOverride(planPicked.PlanNum,22);
			Cover(planPicked.PlanNum);
			InsPlanEditSave save=Open(covered,planPicked,isNewPlan:true);
			save.ListBenefits[0].MonetaryAmt=1500;
			Assert.AreEqual(InsPlanWrite.FillNewPlan,save.Save());
			Assert.AreEqual(planEmpty.PlanNum,covered.InsSub.PlanNum);
			Assert.AreEqual(planPicked.GroupNum,InsPlans.GetPlan(planEmpty.PlanNum,new List<InsPlan>()).GroupNum);
			Assert.AreEqual("1500",GetAmounts(planEmpty.PlanNum),"The default is gone, the picked plan's benefit is copied.");
			Assert.AreEqual("1000",GetAmounts(planPicked.PlanNum));
			Assert.AreEqual("12",GetLinks(planEmpty.PlanNum));
			Assert.AreEqual("22",GetOverrides(planEmpty.PlanNum));
		}

		[TestMethod]
		public void NewInsurance_PickedAndChanged_ForAll_SavesTheBenefitsToo() {
			InsPlan planEmpty=NewPlan();
			NewBenefit(planEmpty.PlanNum,1);
			Covered covered=Cover(planEmpty.PlanNum);
			InsPlan planPicked=NewPlan();
			NewBenefit(planPicked.PlanNum,1000);
			NewBenefit(planPicked.PlanNum,50);
			InsPlanEditSave save=Open(covered,planPicked,isNewPlan:true);
			save.IsForAll=true;
			save.PlanShown.GroupName="Another Group";
			save.ListBenefits.RemoveAll(x => x.MonetaryAmt==50);
			save.ListBenefits[0].MonetaryAmt=1500;
			Assert.AreEqual(InsPlanWrite.Update,save.Save());
			Assert.AreEqual(planPicked.PlanNum,covered.InsSub.PlanNum);
			Assert.AreEqual("1500",GetAmounts(planPicked.PlanNum));
			Assert.IsNull(InsPlans.GetPlan(planEmpty.PlanNum,new List<InsPlan>()),"The empty plan is deleted.");
			Assert.AreEqual(0,Count("benefit WHERE PlanNum="+planEmpty.PlanNum));
		}

		[TestMethod]
		public void NewInsurance_EmptyPlanCannotBeDeleted_NothingIsWritten() {
			InsPlan planEmpty=NewPlan();
			Covered covered=Cover(planEmpty.PlanNum);
			Cover(planEmpty.PlanNum);//a second subscription: InsPlans.Delete refuses
			InsPlan planPicked=NewPlan();
			InsPlanEditSave save=Open(covered,planPicked,isNewPlan:true);
			save.IsForAll=true;
			save.PlanShown.GroupName="Another Group";
			Assert.ThrowsExactly<ApplicationException>(() => save.Save());
			Assert.IsTrue(save.IsDeletingNewPlan);
			Assert.AreEqual("Synthetic Group",InsPlans.GetPlan(planPicked.PlanNum,new List<InsPlan>()).GroupName);
		}
		#endregion New insurance with a plan picked

		[TestMethod]
		public void WithoutInsPlanEdit_OnlyThePickIsSaved() {
			Covered covered=Cover(NewPlan().PlanNum);
			InsPlan planPicked=NewPlan();
			Cover(planPicked.PlanNum);
			InsPlanEditSave save=Open(covered,planPicked);
			save.CanEditPlan=false;
			save.PlanShown.ClaimFormNum=99;//the window fills in the default claim form
			Assert.AreEqual(InsPlanWrite.None,save.Save());
			Assert.AreEqual(planPicked.PlanNum,covered.InsSub.PlanNum);
			Assert.AreEqual(planPicked.ClaimFormNum,InsPlans.GetPlan(planPicked.PlanNum,new List<InsPlan>()).ClaimFormNum);
		}

		[TestMethod]
		public void FromTheListOfPlans_ChangesThePlanForEveryone() {
			InsPlan plan=NewPlan();
			NewBenefit(plan.PlanNum,1000);
			Covered covered=Cover(plan.PlanNum);
			InsPlanEditSave save=Open(covered);
			save.Sub=null;
			save.PlanShown.GroupName="Another Group";
			save.ListBenefits[0].MonetaryAmt=1500;
			Assert.AreEqual(InsPlanWrite.Update,save.Save());
			Assert.AreEqual("Another Group",InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>()).GroupName);
			Assert.AreEqual("1500",GetAmounts(plan.PlanNum));
		}
	}
}

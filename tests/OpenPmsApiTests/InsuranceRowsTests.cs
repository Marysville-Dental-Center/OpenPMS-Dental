// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the plain readers of InsSubs, InsPlans and PatPlans through the OpenPMS API, against the fake API's rows, with the questions counted. That both ways give the same
// rows is the trial's (tests/ApiTrialTests/Reads/PlainReads.cs). No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using Benefit=OpenPmsDentalBusiness.Benefit;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using InsSub=OpenPmsDentalBusiness.InsSub;
using PatPlan=OpenPmsDentalBusiness.PatPlan;
using Patient=OpenPmsDentalBusiness.Patient;
using SubstitutionLink=OpenPmsDentalBusiness.SubstitutionLink;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsuranceRowsTests {
		private const long MOTHER=11;
		private const long CHILD=12;
		private const long GRANDFATHER=13;
		private PlainRowsKit _kit=null!;
		private long _planNum;
		private long _planNumOther;
		private long _insSubNumMother;
		private long _insSubNumGrandfather;
		private long _patPlanNumSecond;
		private long _patPlanNumFirst;

		///<summary>The child is covered by the mother's plan and, first, by the grandfather's, who is of another family.</summary>
		[TestInitialize]
		public void TestInitialize() {
			_kit=new PlainRowsKit(ApiArea.InsuranceSetup,ApiArea.Patients);
			_planNum=_kit.Add<InsPlan>(new JsonObject { ["GroupNum"]="G100" });
			_planNumOther=_kit.Add<InsPlan>(new JsonObject { ["GroupNum"]="" });
			_insSubNumMother=_kit.Add<InsSub>(new JsonObject { ["Subscriber"]=MOTHER,["PlanNum"]=_planNum,["SubscriberID"]="EX-1",["DateEffective"]="2025-01-01" });
			_insSubNumGrandfather=_kit.Add<InsSub>(new JsonObject { ["Subscriber"]=GRANDFATHER,["PlanNum"]=_planNumOther,["SubscriberID"]="EX-2",["DateEffective"]="2020-01-01" });
			_patPlanNumSecond=_kit.Add<PatPlan>(new JsonObject { ["PatNum"]=CHILD,["InsSubNum"]=_insSubNumMother,["Ordinal"]=2 });
			_patPlanNumFirst=_kit.Add<PatPlan>(new JsonObject { ["PatNum"]=CHILD,["InsSubNum"]=_insSubNumGrandfather,["Ordinal"]=1 });
			_kit.TakeRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		[TestMethod]
		public void OneOfEach_IsOneQuestion_AndNobodyIsNull() {
			Assert.AreEqual("EX-1",InsSubs.GetOne(_insSubNumMother).SubscriberID);
			Assert.AreEqual("G100",InsPlans.RefreshOne(_planNum).GroupNum);
			Assert.AreEqual(2,(int)PatPlans.GetByPatPlanNum(_patPlanNumSecond).Ordinal);
			CollectionAssert.AreEqual(new[] { "GET /inssubs/"+_insSubNumMother,"GET /insplans/"+_planNum,"GET /patplans/"+_patPlanNumSecond },_kit.TakeRequests());
			Assert.IsNull(InsSubs.GetOne(999999));
			Assert.IsNull(InsPlans.RefreshOne(999999));
			Assert.IsNull(PatPlans.GetByPatPlanNum(999999));
			_kit.TakeRequests();
			Assert.IsNull(InsPlans.RefreshOne(0));
			Assert.IsNull(InsSubs.GetOne(0));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>What is in the list that a caller brings along is not asked for.</summary>
		[TestMethod]
		public void APlanThatIsInTheList_IsNotAskedFor() {
			List<InsPlan> listInsPlans=InsPlans.GetPlans(new List<long> { _planNum });
			List<InsSub> listInsSubs=InsSubs.GetMany(new List<long> { _insSubNumMother });
			_kit.TakeRequests();
			Assert.AreEqual("G100",InsPlans.GetPlan(_planNum,listInsPlans).GroupNum);
			Assert.AreEqual("EX-1",InsSubs.GetSub(_insSubNumMother,listInsSubs).SubscriberID);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void Coverage_StandsInItsOrder() {
			CollectionAssert.AreEqual(new[] { _patPlanNumFirst,_patPlanNumSecond },PatPlans.Refresh(CHILD).Select(x => x.PatPlanNum).ToList());
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			Assert.AreEqual(_insSubNumGrandfather,PatPlans.GetPatPlan(CHILD,1).InsSubNum);
			Assert.IsNull(PatPlans.GetPatPlan(CHILD,3));
			Assert.AreEqual(0,PatPlans.Refresh(MOTHER).Count);
			CollectionAssert.AreEqual(new[] { _patPlanNumFirst,_patPlanNumSecond },PatPlans.GetPatPlansForPats(new List<long> { MOTHER,CHILD }).Select(x => x.PatPlanNum).ToList());
			CollectionAssert.AreEquivalent(new[] { _patPlanNumFirst,_patPlanNumSecond },PatPlans.GetPatPlans(new List<long> { _patPlanNumFirst,_patPlanNumSecond,999999 }).Select(x => x.PatPlanNum).ToList());
		}

		///<summary>What the family has, and what covers it: also the plan of somebody of another family. The oldest first, each once.</summary>
		[TestMethod]
		public void AFamilysSubscriptions_AreItsOwn_AndThoseThatCoverIt() {
			Family family=new Family(new List<Patient> { new Patient { PatNum=MOTHER },new Patient { PatNum=CHILD } });
			CollectionAssert.AreEqual(new[] { _insSubNumGrandfather,_insSubNumMother },InsSubs.RefreshForFam(family).Select(x => x.InsSubNum).ToList());
			Assert.AreEqual(4,_kit.TakeRequests().Count,"one for each member, one for the coverage, one for the subscriptions of others");
			Assert.AreEqual(0,InsSubs.RefreshForFam(new Family()).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>A plan of several subscriptions once, and none for a subscription without a plan.</summary>
		[TestMethod]
		public void ThePlansOfSubscriptions_AreOneQuestion() {
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(new List<InsSub> { new InsSub { PlanNum=_planNum },new InsSub { PlanNum=_planNum },new InsSub { PlanNum=0 },new InsSub { PlanNum=_planNumOther } });
			CollectionAssert.AreEqual(new[] { _planNum,_planNumOther },listInsPlans.Select(x => x.PlanNum).ToList());
			Assert.AreEqual(1,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void TheNumbersOfAPatientsPlans() {
			CollectionAssert.AreEquivalent(new[] { "EX-1","G100","EX-2" },InsSubs.GetNumbersOfPlans(CHILD,isFamily:false));
			Assert.AreEqual(3,_kit.TakeRequests().Count);
		}

		///<summary>Those of the plan and those of the patient's own coverage. A subscription whose plan is gone adds nothing: a benefit of one patient alone has no plan either.</summary>
		[TestMethod]
		public void Benefits_OfThePlan_AndOfThePatient() {
			long ofPlan=_kit.Add<Benefit>(new JsonObject { ["PlanNum"]=_planNum,["BenefitType"]="CoInsurance",["Percent"]=80 });
			long ofPatient=_kit.Add<Benefit>(new JsonObject { ["PatPlanNum"]=_patPlanNumFirst,["BenefitType"]="CoInsurance",["Percent"]=50 });
			_kit.Add<Benefit>(new JsonObject { ["PatPlanNum"]=999,["BenefitType"]="CoInsurance",["Percent"]=10 });
			_kit.TakeRequests();
			List<PatPlan> listPatPlans=new List<PatPlan> { new PatPlan { PatPlanNum=_patPlanNumFirst,InsSubNum=7 } };
			CollectionAssert.AreEquivalent(new[] { ofPlan,ofPatient },Benefits.Refresh(listPatPlans,new List<InsSub> { new InsSub { InsSubNum=7,PlanNum=_planNum } }).Select(x => x.BenefitNum).ToList());
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			CollectionAssert.AreEqual(new[] { ofPatient },Benefits.Refresh(listPatPlans,new List<InsSub> { new InsSub { InsSubNum=7 } }).Select(x => x.BenefitNum).ToList());
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			//The fee of a new procedure
			CollectionAssert.AreEquivalent(new[] { ofPlan,ofPatient },Benefits.GetForPlanOrPatPlan(_planNum,_patPlanNumFirst).Select(x => x.BenefitNum).ToList());
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			CollectionAssert.AreEqual(new[] { ofPlan },Benefits.GetForPlanOrPatPlan(_planNum,0).Select(x => x.BenefitNum).ToList());
			Assert.AreEqual(1,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void SubstitutionsOfPlans_AreOneQuestion() {
			long first=_kit.Add<SubstitutionLink>(new JsonObject { ["PlanNum"]=_planNum,["CodeNum"]=5 });
			_kit.Add<SubstitutionLink>(new JsonObject { ["PlanNum"]=_planNumOther,["CodeNum"]=5 });
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { first },SubstitutionLinks.GetAllForPlans(_planNum,_planNum,0).Select(x => x.SubstitutionLinkNum).ToList());
			Assert.AreEqual(1,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void InsideKeepDirect_TheApiIsNotAsked() {
			Assert.IsTrue(InsuranceRows.IsOn());
			using(InsuranceCalls.KeepDirect()) {
				Assert.IsFalse(InsuranceRows.IsOn());
			}
		}
	}
}

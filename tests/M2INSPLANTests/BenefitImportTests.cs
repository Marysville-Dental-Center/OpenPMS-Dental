// Import in the history of electronic benefits: whose the benefits of an answer are (docs/specs/api-insurance-setup.md, section 9, 60), without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2INSPLANTests {
	[TestClass]
	public class BenefitImportTests {
		private const long PLAN=20;
		private const long PATPLAN=30;

		[TestInitialize]
		public void TestInitialize() {
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");//translation is skipped, so no database is needed
		}

		///<summary>A deductible for each level: of the person, of the family, and without a level.</summary>
		private static List<EB271> MakeAnswer() {
			return new[] { BenefitCoverageLevel.Individual,BenefitCoverageLevel.Family,BenefitCoverageLevel.None }.Select(x => new EB271(null,true,false) {
				Benefitt=new Benefit { BenefitType=InsBenefitType.Deductible,CoverageLevel=x,MonetaryAmt=50 } }).ToList();
		}

		///<summary>Level, plan and coverage of each benefit.</summary>
		private static string ToText(List<EB271> listEB271s) {
			return string.Join(", ",listEB271s.Select(x => x.Benefitt.CoverageLevel+" "+x.Benefitt.PlanNum+" "+x.Benefitt.PatPlanNum));
		}

		[TestMethod]
		public void AnotherMembersAnswer_GivesOnlyTheFamilysBenefits() {
			List<EB271> listEB271s=MakeAnswer();
			Assert.AreEqual("Family 20 0",ToText(BenefitImport.SetOwners(listEB271s,PLAN,PATPLAN,isDependent:true,isForItsPatient:false,out int countLeftOut)));
			Assert.AreEqual(2,countLeftOut);
			Assert.AreEqual("Individual 0 0, Family 20 0, None 0 0",ToText(listEB271s),"What stays out is nobody's.");
			Assert.AreEqual("",ToText(BenefitImport.SetOwners(MakeAnswer().Take(1).ToList(),PLAN,PATPLAN,isDependent:true,isForItsPatient:false,out countLeftOut)));
			Assert.AreEqual(1,countLeftOut);
			Assert.AreEqual("This answer is about Ava Sample. Open Ava Sample's insurance plan to import the individual benefits.",BenefitImport.GetTextLeftOut("Ava Sample"));
		}

		[TestMethod]
		public void TheDependentsOwnAnswer_AndTheSubscribers_AreImportedAsBefore() {
			Assert.AreEqual("Individual 0 30, Family 20 0, None 0 30",ToText(BenefitImport.SetOwners(MakeAnswer(),PLAN,PATPLAN,isDependent:true,isForItsPatient:true,out int countLeftOut)));
			Assert.AreEqual(0,countLeftOut);
			foreach(bool isForItsPatient in new[] { true,false }) {//the subscriber's answer is the plan's, in the window of a dependent too
				Assert.AreEqual("Individual 20 0, Family 20 0, None 20 0",ToText(BenefitImport.SetOwners(MakeAnswer(),PLAN,PATPLAN,isDependent:false,isForItsPatient,out countLeftOut)));
				Assert.AreEqual(0,countLeftOut);
			}
		}

		///<summary>The windows say whose plan is open, and Import asks whom the answer is about.</summary>
		[TestMethod]
		public void TheWindows_CompareTheAnswersPatientWithThePlans() {
			string Read(string file) {
				return string.Concat(File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms",file))).Where(x => !char.IsWhiteSpace(x)));
			}
			StringAssert.Contains(Read("FormInsPlan.cs"),"_insSub.Subscriber,_insPlan.CarrierNum,_patPlan.PatNum);");
			StringAssert.Contains(Read("FormBenefitElectHistory.cs"),"formEtrans270Edit.PatNumPlan=_patNumPlan;");
			string source=Read("FormEtrans270Edit.cs");
			StringAssert.Contains(source,"longpatNumAnswer=EtransCur.PatNum==0?_patNum:EtransCur.PatNum;");
			StringAssert.Contains(source,"isForItsPatient:IsInitialResponse||patNumAnswer==PatNumPlan,");
			StringAssert.Contains(source,"BenefitImport.GetTextLeftOut(");
			StringAssert.Contains(source,"if(!TakeIntoPlan(ListEB271sImported)){ListEB271sImported=listEB271sBefore;return;}");
		}
	}
}

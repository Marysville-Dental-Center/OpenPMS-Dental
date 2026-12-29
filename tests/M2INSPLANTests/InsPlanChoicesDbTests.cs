// READS-INS, piece 1 (docs/port-notes/READS-INS.md): Select Insurance Plan read from the database: the same rows in the same order as the OpenPMS API's answer is described with, how often each is used, the
// only coverage chosen without asking, and a subscription whose plan is gone, at which the window used to fail. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using static M2INSPLANTests.InsTestData;

namespace M2INSPLANTests {
	[TestClass]
	public class InsPlanChoicesDbTests {
		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
		}

		private static InsSub NewSub(long patNum,long planNum,DateTime dateEffective) {
			InsSub insSub=new InsSub { PlanNum=planNum,Subscriber=patNum,SubscriberID="SUB"+planNum,BenefitNotes="",SubscNote="",DateEffective=dateEffective };
			InsSubs.Insert(insSub);
			return insSub;
		}

		private static string ToText(InsPlanChoice insPlanChoice) {
			return insPlanChoice.InsSubNum+" "+insPlanChoice.PlanNum+" "+insPlanChoice.IsOfPatient+" "+insPlanChoice.PatPlanCount+" "+insPlanChoice.IsMedical+" "+insPlanChoice.IsPlanGone;
		}

		[TestMethod]
		public void Rows_ByDateThenKey_WithHowOftenEachIsUsed() {
			InsPlan insPlanMedical=NewPlan(x => x.IsMedical=true);
			Covered covered=Cover(NewPlan().PlanNum);
			long patNum=covered.Patient.PatNum;
			InsSub insSubLater=NewSub(patNum,insPlanMedical.PlanNum,new DateTime(2026,3,1));
			InsSub insSubEarlier=NewSub(patNum,covered.InsSub.PlanNum,new DateTime(2025,3,1));
			Patient patientOther=NewPatient();
			NewPatPlan(patientOther.PatNum,insSubLater.InsSubNum);
			NewPatPlan(NewPatient().PatNum,insSubLater.InsSubNum);
			InsPlanChoices insPlanChoices=InsPlanChoices.Read(patNum);
			Assert.AreEqual(covered.InsSub.InsSubNum+" "+covered.InsSub.PlanNum+" True 1 False False / "+insSubEarlier.InsSubNum+" "+covered.InsSub.PlanNum+" False 0 False False / "
				+insSubLater.InsSubNum+" "+insPlanMedical.PlanNum+" False 2 True False",string.Join(" / ",insPlanChoices.Items.Select(ToText)));
			Assert.AreEqual(Patients.GetPat(patNum).GetNameLF(),insPlanChoices.Items[0].SubscriberName);
			Assert.AreEqual(Carriers.GetName(insPlanMedical.CarrierNum),insPlanChoices.Items[2].CarrierName);
			Assert.AreEqual(covered.InsSub.InsSubNum,insPlanChoices.Only!.InsSubNum);
			//Covered by the subscription of somebody of another family: the subscriber is named all the same.
			insPlanChoices=InsPlanChoices.Read(patientOther.PatNum);
			Assert.AreEqual(Patients.GetPat(patNum).GetNameLF(),insPlanChoices.Items.Single().SubscriberName);
			NewPatPlan(patientOther.PatNum,insSubEarlier.InsSubNum);
			Assert.IsNull(InsPlanChoices.Read(patientOther.PatNum).Only,"Two coverages: somebody has to choose.");
		}

		[TestMethod]
		public void PlanThatIsGone_IsARow_AndNotTheOnlyCoverage() {
			Covered covered=Cover(NewPlan().PlanNum);
			DataCore.NonQ("DELETE FROM insplan WHERE PlanNum="+covered.InsSub.PlanNum);
			InsPlanChoices insPlanChoices=InsPlanChoices.Read(covered.Patient.PatNum);
			Assert.IsTrue(insPlanChoices.Items.Single().IsPlanGone);
			Assert.AreEqual("",insPlanChoices.Items.Single().CarrierName);
			Assert.IsNull(insPlanChoices.Only);
		}
	}
}

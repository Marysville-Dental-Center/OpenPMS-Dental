// Who uses a fee schedule, a referral source, a medication: what the setup windows say before something is hidden or merged, and in Edit Medication. On this
// run's scratch database (ScratchDb) with made-up rows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class SetupUseCountsTests {
		///<summary>What this test added, deleted again after it.</summary>
		private readonly List<(string table,string column,long num)> _listRows=new List<(string,string,long)>();

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
		}

		[TestCleanup]
		public void TestCleanup() {
			foreach((string table,string column,long num) in _listRows) {
				DataCore.NonQ("DELETE FROM "+table+" WHERE "+column+"="+POut.Long(num));
			}
		}

		///<summary>Hiding a fee schedule asks when plans use it. A plan can name it in four places, and one that names it twice is one plan.</summary>
		[TestMethod]
		public void FeeSchedHidden_CountsThePlansOfAllFourPlaces() {
			const long feeSchedNum=9123456701;
			long carrierNum=Added("carrier","CarrierNum",CarrierT.CreateCarrier(SetupBugKit.NewName("Carrier ")).CarrierNum);
			List<long> listPlanNums=new List<long>();
			long AddPlan(long feeSched=0,long copay=0,long allowed=0,long manual=0) {
				InsPlan insPlan=new InsPlan { CarrierNum=carrierNum,FeeSched=feeSched,CopayFeeSched=copay,AllowedFeeSched=allowed,ManualFeeSchedNum=manual,PlanType="" };
				return Added("insplan","PlanNum",OpenPmsDentalBusiness.Crud.InsPlanCrud.Insert(insPlan));
			}
			listPlanNums.Add(AddPlan(feeSched:feeSchedNum));
			listPlanNums.Add(AddPlan(copay:feeSchedNum));
			listPlanNums.Add(AddPlan(allowed:feeSchedNum));
			listPlanNums.Add(AddPlan(manual:feeSchedNum));
			listPlanNums.Add(AddPlan(feeSched:feeSchedNum,allowed:feeSchedNum));
			AddPlan(feeSched:feeSchedNum+1,copay:feeSchedNum+1,allowed:feeSchedNum+1,manual:feeSchedNum+1);
			CollectionAssert.AreEqual(listPlanNums,InsPlans.GetForFeeSchedNum(feeSchedNum).Select(x => x.PlanNum).OrderBy(x => x).ToList());
		}

		///<summary>Before two referral sources are merged the window says to how many patients the first is attached.</summary>
		[TestMethod]
		public void ReferralsMerged_CountsPatientsNotAttachments() {
			Patient patientTwice=AddPatient("Twice");
			Patient patientOnce=AddPatient("Once");
			long referralNum=Added("referral","ReferralNum",ReferralT.CreateReferralWithoutRefAttach(0).ReferralNum);
			foreach(Patient patient in new[] { patientTwice,patientTwice,patientOnce }) {
				Added("refattach","RefAttachNum",OpenPmsDentalBusiness.Crud.RefAttachCrud.Insert(new RefAttach { ReferralNum=referralNum,PatNum=patient.PatNum,RefType=ReferralType.RefFrom,Note="" }));
			}
			Assert.AreEqual(2,Referrals.CountReferralAttach(referralNum));
			Assert.AreEqual(0,Referrals.CountReferralAttach(referralNum+1000));
		}

		///<summary>Edit Medication names each patient once, by name; two patients of the same name are two.</summary>
		[TestMethod]
		public void MedicationPatients_EachOnceByName() {
			(Patient patientB,Patient patientA,Patient patientA2)=(AddPatient("B"),AddPatient("A"),AddPatient("A"));
			long medicationNum=Added("medication","MedicationNum",MedicationT.CreateMedication(SetupBugKit.NewName("Med ")).MedicationNum);
			foreach(Patient patient in new[] { patientB,patientA,patientB,patientA2,patientB }) {
				Added("medicationpat","MedicationPatNum",MedicationPatT.CreateMedicationPat(patient.PatNum,medicationNum).MedicationPatNum);
			}
			Assert.AreEqual(string.Join("|",new[] { patientA,patientA,patientB }.Select(GetNameShown)),string.Join("|",Medications.GetPatNamesForMed(medicationNum)));
			Assert.AreEqual(Medications.CountPats(medicationNum),Medications.GetPatNamesForMed(medicationNum).Count,"As many as Merge Medications says.");
		}

		///<summary>The same for the patients with the allergy that belongs to the medication.</summary>
		[TestMethod]
		public void AllergyPatients_EachOnceByName() {
			(Patient patientB,Patient patientA)=(AddPatient("B"),AddPatient("A"));
			long allergyDefNum=Added("allergydef","AllergyDefNum",AllergyDefT.CreateAllergyDef(SetupBugKit.NewName("Allergy ")).AllergyDefNum);
			foreach(Patient patient in new[] { patientB,patientA,patientB }) {
				Added("allergy","AllergyNum",AllergyT.CreateAllergy(patient.PatNum,allergyDefNum).AllergyNum);
			}
			CollectionAssert.AreEqual(new[] { patientA,patientB }.Select(GetNameShown).ToList(),Allergies.GetPatNamesForAllergy(allergyDefNum));
		}

		///<summary>As the two methods put a name together: last name, first name, preferred name.</summary>
		private static string GetNameShown(Patient patient) {
			return patient.LName+", "+patient.FName+" "+patient.Preferred;
		}

		private Patient AddPatient(string suffix) {
			Patient patient=PatientT.CreatePatient(lName:"UseCount"+suffix,fName:"Casey");//without a name it gets one at random
			Added("patient","PatNum",patient.PatNum);
			return patient;
		}

		private long Added(string table,string column,long num) {
			_listRows.Add((table,column,num));
			return num;
		}
	}
}

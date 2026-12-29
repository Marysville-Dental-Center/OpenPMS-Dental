// The names in the lists of insurance (DbHelper.NameLF): an old row can have NULL where a first name was never filled in, and CONCAT gives nothing at all then, so the patient's name was blank.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class InsuranceNamesDbTests {
		private const string NAMES="SampleA, /SampleB, Bea/SampleC, Cyr";
		private Carrier _carrier=null!;
		private InsPlan _insPlan=null!;
		private readonly List<Patient> _listPatients=new List<Patient>();

		///<summary>Three subscribers of one plan, the first without a first name, entered in another order than that of their names.</summary>
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//what the test saves goes to this database, as the API would save it
			_carrier=CarrierT.CreateCarrier("Sample Dental "+Guid.NewGuid().ToString("N").Substring(0,8));
			_insPlan=InsPlanT.CreateInsPlan(_carrier.CarrierNum);
			DataCore.NonQ("UPDATE insplan SET OrthoType="+POut.Int((int)OrthoClaimType.InitialPlusPeriodic)+" WHERE PlanNum="+POut.Long(_insPlan.PlanNum));
			foreach((string lName,string fName) in new[] { ("SampleC","Cyr"),("SampleA","Ann"),("SampleB","Bea") }) {
				Patient patient=PatientT.CreatePatient(lName:lName,fName:fName,priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
				PatPlan patPlan=PatPlanT.CreatePatPlan(1,patient.PatNum,InsSubT.CreateInsSub(patient.PatNum,_insPlan.PlanNum).InsSubNum);
				DataCore.NonQ("UPDATE patplan SET OrthoAutoNextClaimDate="+POut.Date(DateTime.Today.AddDays(-1))+" WHERE PatPlanNum="+POut.Long(patPlan.PatPlanNum));
				_listPatients.Add(patient);
			}
			DataCore.NonQ("UPDATE patient SET FName=NULL WHERE PatNum="+POut.Long(_listPatients[1].PatNum));
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
		}

		[TestMethod]
		public void ACarrierInUse_IsNotDeleted_AndEachSubscriberIsNamed() {
			ApplicationException applicationException=Assert.ThrowsExactly<ApplicationException>(() => Carriers.Delete(_carrier));
			StringAssert.EndsWith(applicationException.Message,NAMES.Replace("/","; "));
			Assert.AreEqual(NAMES,string.Join("/",Carriers.DependentPlans(_carrier)));
		}

		[TestMethod]
		public void TheOtherSubscribersOfAPlan_AreNamed_AndOneWhoIsGoneIsNot() {
			Assert.AreEqual(NAMES,string.Join("/",InsSubs.GetSubscribersForPlan(_insPlan.PlanNum,0)));
			InsSubT.CreateInsSub(_listPatients.Max(x => x.PatNum)+1000000,_insPlan.PlanNum);
			Assert.AreEqual("/"+NAMES,string.Join("/",InsSubs.GetSubscribersForPlan(_insPlan.PlanNum,0)),"As before: a subscription without a patient.");
		}

		[TestMethod]
		public void AutomaticOrthoClaims_NameEachPatient() {
			List<long> listPatNums=_listPatients.Select(x => x.PatNum).ToList();
			List<string> listNames=PatPlans.GetOutstandingOrtho().Rows.Cast<DataRow>().Where(x => listPatNums.Contains(PIn.Long(x["PatNum"].ToString()))).Select(x => x["Patient"].ToString()!).ToList();
			CollectionAssert.AreEquivalent(NAMES.Split('/'),listNames);
		}
	}
}

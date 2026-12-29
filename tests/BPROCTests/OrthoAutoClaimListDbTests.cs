// The list of automatic ortho claims (docs/port-notes/READS-ORTHO.md, OB1): the date, the provider and the clinic of the banding are those of one procedure, the first completed one; and the order of the Ortho Chart's rows (OB2). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class OrthoAutoClaimListDbTests {
		private const string CODE_BANDING="D8080";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//what the test saves goes to this database, as the API would save it
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
		}

		///<summary>A patient whose next claim is due, under a plan that pays orthodontics periodically.</summary>
		private static Patient NewPatientDue(string fName) {
			Patient patient=PatientT.CreatePatient(lName:"Sample",fName:fName,priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Sample Dental").CarrierNum);
			PatPlan patPlan=PatPlanT.CreatePatPlan(1,patient.PatNum,InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum).InsSubNum);
			DataCore.NonQ("UPDATE insplan SET OrthoType="+POut.Int((int)OrthoClaimType.InitialPlusPeriodic)+" WHERE PlanNum="+POut.Long(insPlan.PlanNum));
			DataCore.NonQ("UPDATE patplan SET OrthoAutoNextClaimDate="+POut.Date(DateTime.Today.AddDays(-1))+" WHERE PatPlanNum="+POut.Long(patPlan.PatPlanNum));
			return patient;
		}

		private static void AddBanding(Patient patient,DateTime date,long provNum,long clinicNum,ProcStat procStat=ProcStat.C) {
			ProcedureT.CreateProcedure(patient,CODE_BANDING,procStat,"",4000,date,provNum:provNum,clinicNum:clinicNum);
		}

		///<summary>Date, provider and clinic of the patient's one row.</summary>
		private static string GetBanding(Patient patient) {
			DataRow[] arrayRows=PatPlans.GetOutstandingOrtho().Select("PatNum="+POut.Long(patient.PatNum));
			Assert.AreEqual(1,arrayRows.Length);
			DateTime date=PIn.Date(arrayRows[0]["DateBanding"].ToString());
			return (date.Year<1880 ? "" : date.ToString("yyyy-MM-dd"))+" "+arrayRows[0]["ProvNum"]+" "+arrayRows[0]["ClinicNum"];
		}

		///<summary>The first by its date, though it was entered last: the provider and the clinic were those of the row that the database came upon.</summary>
		[TestMethod]
		public void ASecondBanding_ChangesNeitherProviderNorClinic() {
			long provNumFirst=ProviderT.CreateProvider("OrthoOne");
			long provNumLater=ProviderT.CreateProvider("OrthoTwo");
			Patient patient=NewPatientDue("Twice");
			AddBanding(patient,new DateTime(2025,9,1),provNumLater,8);
			AddBanding(patient,new DateTime(2023,2,1),provNumFirst,7);
			AddBanding(patient,new DateTime(2022,1,1),provNumLater,8,ProcStat.TP);//not completed
			Assert.AreEqual("2023-02-01 "+provNumFirst+" 7",GetBanding(patient));
		}

		[TestMethod]
		public void TwoBandingsOfOneDay_TheOneEnteredFirstCounts() {
			long provNumFirst=ProviderT.CreateProvider("OrthoThree");
			long provNumLater=ProviderT.CreateProvider("OrthoFour");
			Patient patient=NewPatientDue("SameDay");
			AddBanding(patient,new DateTime(2024,3,4),provNumFirst,7);
			AddBanding(patient,new DateTime(2024,3,4),provNumLater,8);
			Assert.AreEqual("2024-03-04 "+provNumFirst+" 7",GetBanding(patient));
		}

		///<summary>OB2: rows of one moment stood as the database gave them.</summary>
		[TestMethod]
		public void RowsOfTheOrthoChart_OfOneMoment_AreInTheOrderOfTheirNumbers() {
			OrthoChartRow NewRow(long orthoChartRowNum,int day) => new OrthoChartRow { OrthoChartRowNum=orthoChartRowNum,DateTimeService=new DateTime(2026,3,day) };
			List<OrthoChartRow> listOrthoChartRows=OrthoChartRows.GetInOrder(new List<OrthoChartRow> { NewRow(9,2),NewRow(7,2),NewRow(8,1) });
			Assert.AreEqual("8,7,9",string.Join(",",listOrthoChartRows.Select(x => x.OrthoChartRowNum)));
		}

		[TestMethod]
		public void WithoutABanding_TheRowStays() {
			Patient patient=NewPatientDue("None");
			ProcedureT.CreateProcedure(patient,"Z0120",ProcStat.C,"",50,new DateTime(2024,3,4),provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			Assert.AreEqual("  ",GetBanding(patient));
		}
	}
}

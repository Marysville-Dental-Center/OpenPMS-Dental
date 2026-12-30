// READS-TP (docs/port-notes/READS-TP.md, Deviations): the dashboard's insurance box, told of a patient by a module that has no claim history for it, reads that patient's own. On the scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace M2HISTTests {
	[TestClass]
	public class DashboardInsuranceDbTests {
		[TestInitialize]
		public void TestInitialize() {
			M2HistDb.Begin();
		}

		///<summary>paidBefore: what insurance paid this year for the patient shown before; -1 when there was nobody.</summary>
		[DataTestMethod]
		[DataRow(-1d)]
		[DataRow(0d)]
		[DataRow(410d)]
		public void APatientWithoutTheHistory_GetsTheirOwn(double paidBefore) {
			Patient? patientBefore=paidBefore==-1 ? null : MakePatient(paidBefore);
			Patient patient=MakePatient(120);
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			Thread thread=new Thread(() => {
				try {
					M2HistDb.Begin();//the connection is the thread's own
					using DashIndividualInsurance dashIndividualInsurance=new DashIndividualInsurance();
					if(patientBefore!=null) {
						dashIndividualInsurance.RefreshData(DashboardFacts.Read(patientBefore,MakeSheetDef()),null);
					}
					PatientDashboardDataEventArgs patientDashboardDataEventArgs=new PatientDashboardDataEventArgs { Pat=patient,ListPatPlans=PatPlans.Refresh(patient.PatNum),
						ListInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(patient.PatNum)) };
					patientDashboardDataEventArgs.ListInsPlans=InsPlans.RefreshForSubList(patientDashboardDataEventArgs.ListInsSubs);
					patientDashboardDataEventArgs.ListBenefits=Benefits.Refresh(patientDashboardDataEventArgs.ListPatPlans,patientDashboardDataEventArgs.ListInsSubs);
					dashIndividualInsurance.SetData(patientDashboardDataEventArgs,null);
					dashIndividualInsurance.RefreshView();
					Assert.AreEqual("120.00 880.00",dashIndividualInsurance.GetPriUsed()+" "+dashIndividualInsurance.GetPriRem());
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			Assert.IsTrue(thread.Join(TimeSpan.FromMinutes(1)));
			exceptionDispatchInfo?.Throw();
		}

		private static SheetDef MakeSheetDef() {
			SheetDef sheetDef=new SheetDef { SheetFieldDefs=new List<SheetFieldDef>(),SheetType=SheetTypeEnum.PatientDashboardWidget };
			sheetDef.SheetFieldDefs.Add(SheetFieldDef.NewSpecial(DashboardFacts.INDIVIDUAL_INSURANCE,0,0,193,160));
			return sheetDef;
		}

		private static Patient MakePatient(double paid) {
			Patient patient=PatientT.CreatePatient("DashIns"+paid.ToString("F0"),lName:"M2hist",fName:"Synthetic",birthDate:DateTime.Today.AddYears(-40));
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Dashboard sample");
			BenefitT.CreateAnnualMax(insuranceInfo.PriInsPlan.PlanNum,1000);
			ClaimProcT.AddInsPaidAsTotal(patient.PatNum,insuranceInfo.PriInsPlan.PlanNum,patient.PriProv,paid,insuranceInfo.PriInsSub.InsSubNum,0,0);
			return patient;
		}
	}
}

// BUGS-INSURANCE: synthetic patients, carriers, plans and coverage for the insurance fixes' tests, on the scratch database (InsPlanDb).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;

namespace M2INSPLANTests {
	///<summary>A patient covered by a subscription of their own.</summary>
	internal class Covered {
		public Patient Patient=new Patient();
		public InsSub InsSub=new InsSub();
		public PatPlan PatPlan=new PatPlan();
	}

	internal static class InsTestData {
		private static int _count;

		internal static int Next() {
			return ++_count;
		}

		internal static Patient NewPatient(string fName="Fixture",string lName="Synthetic",long guarantor=0) {
			Patient patient=new Patient { FName=fName+Next(),LName=lName,PatStatus=PatientStatus.Patient,Birthdate=new DateTime(1980,1,1),
				Address="",City="",State="",Zip="",WirelessPhone="" };
			Patients.Insert(patient,false);
			Patient patientOld=patient.Copy();
			patient.Guarantor=guarantor==0 ? patient.PatNum : guarantor;
			Patients.Update(patient,patientOld);
			return patient;
		}

		internal static Carrier NewCarrier(Action<Carrier>? actionSet=null) {
			Carrier carrier=new Carrier { CarrierName="Synthetic Dental "+Next(),Address="",Address2="",City="",State="",Zip="",Phone="",ElectID="",
				CDAnetVersion="",TIN="" };
			actionSet?.Invoke(carrier);
			Carriers.Insert(carrier);
			Carriers.RefreshCache();
			return carrier;
		}

		internal static InsPlan NewPlan(Action<InsPlan>? actionSet=null,long carrierNum=0) {
			InsPlan insPlan=new InsPlan { CarrierNum=carrierNum==0 ? NewCarrier().CarrierNum : carrierNum,GroupName="Synthetic Group",GroupNum="SG"+Next(),
				PlanNote="",PlanType="",TrojanID="",DivisionNo="",CanadianPlanFlag="",CanadianDiagnosticCode="",CanadianInstitutionCode="",RxBIN="",SopCode="" };
			actionSet?.Invoke(insPlan);
			InsPlans.Insert(insPlan);
			return InsPlans.GetPlan(insPlan.PlanNum,new List<InsPlan>());//as read from the database
		}

		///<summary>Covers a new patient by a subscription of their own to the plan.</summary>
		internal static Covered Cover(long planNum,string subscriberId="") {
			Covered covered=new Covered { Patient=NewPatient() };
			covered.InsSub=new InsSub { PlanNum=planNum,Subscriber=covered.Patient.PatNum,SubscriberID=subscriberId=="" ? "SUB"+Next() : subscriberId,
				BenefitNotes="",SubscNote="",ReleaseInfo=true,AssignBen=true };
			InsSubs.Insert(covered.InsSub);
			covered.PatPlan=NewPatPlan(covered.Patient.PatNum,covered.InsSub.InsSubNum);
			return covered;
		}

		internal static PatPlan NewPatPlan(long patNum,long insSubNum) {
			PatPlan patPlan=new PatPlan { PatNum=patNum,InsSubNum=insSubNum,PatID="",Relationship=Relat.Self,Ordinal=1 };
			PatPlans.Insert(patPlan);
			return patPlan;
		}

		///<summary>An annual maximum of the plan, or of one patient when patPlanNum is given.</summary>
		internal static Benefit NewBenefit(long planNum,double amount,long patPlanNum=0) {
			Benefit benefit=new Benefit { PlanNum=patPlanNum==0 ? planNum : 0,PatPlanNum=patPlanNum,BenefitType=InsBenefitType.Limitations,Percent=-1,
				MonetaryAmt=amount,TimePeriod=BenefitTimePeriod.CalendarYear,CoverageLevel=BenefitCoverageLevel.Individual };
			Benefits.Insert(benefit);
			return benefit;
		}

		internal static Appointment NewAppt(long patNum,long planNum) {
			Appointment appointment=new Appointment { PatNum=patNum,AptDateTime=DateTime.Today.AddDays(3).AddHours(9),AptStatus=ApptStatus.Scheduled,
				InsPlan1=planNum,Pattern="//XX//",Note="",ProcDescript="" };
			Appointments.Insert(appointment);
			return appointment;
		}

		///<summary>The amounts of the plan's own benefits, "1000,50" in order.</summary>
		internal static string GetAmounts(long planNum) {
			return Join(Benefits.GetForPlanOrPatPlan(planNum,0));
		}

		internal static string Join(List<Benefit> listBenefits) {
			return string.Join(",",listBenefits.Select(x => x.MonetaryAmt).OrderBy(x => x).Select(x => x.ToString("0")));
		}

		internal static long Count(string tableAndWhere) {
			return Convert.ToInt64(DataCore.GetTable("SELECT COUNT(*) FROM "+tableAndWhere).Rows[0][0]);
		}

		internal static string Scalar(string command) {
			System.Data.DataTable table=DataCore.GetTable(command);
			return table.Rows.Count==0 ? "" : table.Rows[0][0].ToString()??"";
		}

		internal static InsSub GetSub(long insSubNum) {
			return InsSubs.GetOne(insSubNum);
		}
	}
}

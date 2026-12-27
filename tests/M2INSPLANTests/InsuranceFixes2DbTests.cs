// BUGS-INSURANCE-2 (docs/specs/api-insurance-setup.md, section 9): the global updates and a procedure that is completed while they run (bug 47), the plans of a patient's
// appointments after coverage came or went outside the plan window (48), and Trojan's dropped plans (53), on the scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using static M2INSPLANTests.InsTestData;

namespace M2INSPLANTests {
	[TestClass]
	public class InsuranceFixes2DbTests {
		private readonly List<long> _listProcNums=new List<long>();
		private bool _isClinicsOffOld;

		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
			_isClinicsOffOld=PrefC.GetBool(PrefName.EasyNoClinics);
		}

		///<summary>The global updates go through every planned procedure of the database, so none is left for another test's.</summary>
		[TestCleanup]
		public void TestCleanup() {
			if(InsPlanDb.SkipReason!=null) {
				return;
			}
			Prefs.UpdateBool(PrefName.EasyNoClinics,_isClinicsOffOld);
			if(_listProcNums.Count>0) {
				DataCore.NonQ("DELETE FROM claimproc WHERE ProcNum IN ("+string.Join(",",_listProcNums)+")");
				DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum IN ("+string.Join(",",_listProcNums)+")");
			}
		}

		#region The global updates (47)
		private static Clinic NewClinic() {
			Prefs.UpdateBool(PrefName.EasyNoClinics,false);
			Clinic clinic=new Clinic { Abbr="Synth"+Next(),Description="Synthetic clinic" };
			Clinics.Insert(clinic);
			Clinics.RefreshCache();
			return clinic;
		}

		private long NewProc(Patient patient,long clinicNum,long codeNum,double fee) {
			_listProcNums.Add(OpenPmsDentalBusiness.Crud.ProcedureCrud.Insert(new Procedure { PatNum=patient.PatNum,CodeNum=codeNum,ProcStatus=ProcStat.TP,ProcFee=fee,ClinicNum=clinicNum,
				ProcDate=DateTime.Today,DateTP=DateTime.Today }));
			return _listProcNums.Last();
		}

		///<summary>Completes the procedure when the tool says text, as someone at another computer could.</summary>
		private static T RunAndCompleteAt<T>(string text,long procNum,Func<T> func) {
			bool isDone=false;
			void Complete(ODEventArgs e) {
				if(!isDone && e.Tag is ProgressBarHelper progressBarHelper && progressBarHelper.LabelValue==text) {
					isDone=true;
					DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+(int)ProcStat.C+" WHERE ProcNum="+procNum);
				}
			}
			ODEvent.Fired+=Complete;
			try {
				T result=func();
				Assert.IsTrue(isDone,"The tool said: "+text);
				return result;
			}
			finally {
				ODEvent.Fired-=Complete;
			}
		}

		[TestMethod]
		public void GlobalUpdateFees_AProcedureCompletedMeanwhile_KeepsItsFee_AndIsNotCounted() {
			Clinic clinic=NewClinic();
			FeeSched feeSched=new FeeSched { Description="Synthetic update "+Next(),FeeSchedType=FeeScheduleType.Normal };
			FeeScheds.Insert(feeSched);
			FeeScheds.RefreshCache();
			long codeNum=PIn.Long(DataCore.GetScalar("SELECT MIN(CodeNum) FROM procedurecode"));
			Fees.Insert(new Fee { FeeSched=feeSched.FeeSchedNum,CodeNum=codeNum,Amount=150 });
			Patient patient=NewPatient();
			DataCore.NonQ("UPDATE patient SET FeeSched="+POut.Long(feeSched.FeeSchedNum)+" WHERE PatNum="+POut.Long(patient.PatNum));
			long procNumPlanned=NewProc(patient,clinic.ClinicNum,codeNum,100);
			long procNumCompleted=NewProc(patient,clinic.ClinicNum,codeNum,100);
			Assert.AreEqual(1,RunAndCompleteAt("Updating fees...",procNumCompleted,() => Procedures.GlobalUpdateFees(Fees.GetByClinicNum(0),clinic.ClinicNum,clinic.Abbr)));
			Assert.AreEqual(150,Procedures.GetOneProc(procNumPlanned,false).ProcFee);
			Assert.AreEqual(100,Procedures.GetOneProc(procNumCompleted,false).ProcFee,"It is on the patient's ledger.");
		}

		///<summary>SILENT-READS: a part of the update that the database refused is said, and the tool can be run again.</summary>
		[TestMethod]
		public void GlobalUpdateFees_ThatCouldNotWriteEveryFee_SaysSo_AndRunsAgain() {
			Clinic clinic=NewClinic();
			FeeSched feeSched=new FeeSched { Description="Synthetic refused "+Next(),FeeSchedType=FeeScheduleType.Normal };
			FeeScheds.Insert(feeSched);
			FeeScheds.RefreshCache();
			long codeNum=PIn.Long(DataCore.GetScalar("SELECT MIN(CodeNum) FROM procedurecode"));
			Fees.Insert(new Fee { FeeSched=feeSched.FeeSchedNum,CodeNum=codeNum,Amount=150 });
			Patient patient=NewPatient();
			DataCore.NonQ("UPDATE patient SET FeeSched="+POut.Long(feeSched.FeeSchedNum)+" WHERE PatNum="+POut.Long(patient.PatNum));
			long procNum=NewProc(patient,clinic.ClinicNum,codeNum,100);
			DataCore.NonQ("CREATE TRIGGER silentfees BEFORE UPDATE ON procedurelog FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='refused by the test'");
			try {
				ApplicationException exception=Assert.ThrowsExactly<ApplicationException>(() => Procedures.GlobalUpdateFees(Fees.GetByClinicNum(0),clinic.ClinicNum,clinic.Abbr));
				StringAssert.Contains(exception.Message,"Not all");
				Assert.IsFalse(exception.Message.Contains("refused by the test"),exception.Message);
			}
			finally {
				DataCore.NonQ("DROP TRIGGER silentfees");
			}
			Assert.AreEqual(1,Procedures.GlobalUpdateFees(Fees.GetByClinicNum(0),clinic.ClinicNum,clinic.Abbr));
			Assert.AreEqual(150,Procedures.GetOneProc(procNum,false).ProcFee);
		}

		[TestMethod]
		public void GlobalUpdateWriteoffs_AProcedureCompletedMeanwhile_KeepsItsEstimate_AndIsNotCounted() {
			Clinic clinic=NewClinic();
			long codeNum=PIn.Long(DataCore.GetScalar("SELECT MIN(CodeNum) FROM procedurecode"));
			Covered covered=Cover(NewPlan().PlanNum);
			long NewProcWithEstimate() {
				long procNum=NewProc(covered.Patient,clinic.ClinicNum,codeNum,100);
				ClaimProcs.Insert(new ClaimProc { ProcNum=procNum,PatNum=covered.Patient.PatNum,PlanNum=covered.InsSub.PlanNum,InsSubNum=covered.InsSub.InsSubNum,ClinicNum=clinic.ClinicNum,
					Status=ClaimProcStatus.Estimate,FeeBilled=77,BaseEst=77,InsEstTotal=77,WriteOffEst=-1,WriteOffEstOverride=-1,AllowedOverride=-1,Percentage=-1,PercentOverride=-1,
					CopayAmt=-1,CopayOverride=-1,DedEst=-1,DedEstOverride=-1,InsEstTotalOverride=-1,PaidOtherIns=-1,PaidOtherInsOverride=-1,ProcDate=DateTime.Today,
					EstimateNote="",Remarks="" });
				return procNum;
			}
			long procNumPlanned=NewProcWithEstimate();
			long procNumCompleted=NewProcWithEstimate();
			double GetBaseEst(long procNum) => PIn.Double(Scalar("SELECT BaseEst FROM claimproc WHERE ProcNum="+procNum));
			//Without its window, which the constructor opens.
			ODProgressExtended progressExtended=(ODProgressExtended)RuntimeHelpers.GetUninitializedObject(typeof(ODProgressExtended));
			long count=RunAndCompleteAt("Updating write-off estimates for patients...",procNumCompleted,
				() => FeeScheds.GlobalUpdateWriteoffs(new List<long> { clinic.ClinicNum },progressExtended));
			Assert.AreEqual(1,count);
			Assert.AreNotEqual(77d,GetBaseEst(procNumPlanned),"Worked out again.");
			Assert.AreEqual(77d,GetBaseEst(procNumCompleted),"It is completed.");
		}

		[TestMethod]
		public void DiscountAmounts_OfACompletedProcedure_Stay() {
			Patient patient=NewPatient();
			long codeNum=PIn.Long(DataCore.GetScalar("SELECT MIN(CodeNum) FROM procedurecode"));
			long procNumPlanned=NewProc(patient,0,codeNum,100);
			long procNumCompleted=NewProc(patient,0,codeNum,100);
			List<Procedure> listProcedures=Procedures.GetManyProc(new List<long> { procNumPlanned,procNumCompleted },false);
			DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+(int)ProcStat.C+" WHERE ProcNum="+procNumCompleted);
			listProcedures.ForEach(x => x.DiscountPlanAmt=30);
			Procedures.UpdateDiscountPlanAmts(listProcedures);
			Assert.AreEqual("30 0",Procedures.GetOneProc(procNumPlanned,false).DiscountPlanAmt+" "+Procedures.GetOneProc(procNumCompleted,false).DiscountPlanAmt);
		}
		#endregion The global updates (47)

		#region The plans of the appointments (48)
		private static long GetPlanOfAppt(long aptNum) {
			return Appointments.GetOneApt(aptNum).InsPlan1;
		}

		[TestMethod]
		public void SheetImport_TheAppointmentsGetThePlan() {
			Patient patient=NewPatient();
			long aptNum=NewAppt(patient.PatNum,0).AptNum;
			InsPlan plan=NewPlan();
			InsSub insSub=new InsSub { PlanNum=plan.PlanNum,Subscriber=patient.PatNum,SubscriberID="SHEET"+Next(),BenefitNotes="",SubscNote="" };
			InsSubs.Insert(insSub);
			NewPatPlan(patient.PatNum,insSub.InsSubNum);
			SheetImportInsurance.UpdateForNewCoverage(patient,Patients.GetFamily(patient.PatNum));
			Assert.AreEqual(plan.PlanNum,GetPlanOfAppt(aptNum));
			Assert.AreEqual("I",Patients.GetPat(patient.PatNum).HasIns);
		}

		[TestMethod]
		public void PendingInsurance_Converted_TheAppointmentsGetThePlan() {
			Patient patient=NewPatient();
			long aptNum=NewAppt(patient.PatNum,0).AptNum;
			InsPlan plan=NewPlan();
			InsPending insPending=new InsPending { PatNum=patient.PatNum,PatNumSubscriber=patient.PatNum,Relationship=Relat.Self,Ordinal=1,SubscriberID="PEND"+Next(),
				CarrierName="Synthetic Dental",Phone="",GroupName="",GroupNum="",Employer="" };
			InsPendings.Insert(insPending);
			InsPendings.Convert(insPending,plan.CarrierNum,plan.PlanNum,1);
			Assert.AreEqual(plan.PlanNum,GetPlanOfAppt(aptNum));
		}

		[TestMethod]
		public void CloneSync_TheAppointmentsOfTheCloneGetThePlan() {
			Covered covered=Cover(NewPlan().PlanNum);
			Patient clone=NewPatient(guarantor:covered.Patient.PatNum);
			long aptNum=NewAppt(clone.PatNum,0).AptNum;
			Family family=Patients.GetFamily(covered.Patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			Patients.SynchClonePatPlans(covered.Patient,clone,family,listInsPlans,listInsSubs,new List<Benefit>(),PatPlans.Refresh(covered.Patient.PatNum),new List<PatPlan>());
			Assert.AreEqual(covered.InsSub.PlanNum,GetPlanOfAppt(aptNum));
		}

		[TestMethod]
		public void MoveSubscribers_TheAppointmentsGetTheOtherPlan() {
			InsPlan plan=NewPlan();
			InsPlan planTo=NewPlan();
			Covered covered=Cover(plan.PlanNum);
			long aptNum=NewAppt(covered.Patient.PatNum,plan.PlanNum).AptNum;
			Assert.AreEqual(1,InsSubs.MoveSubscribers(plan.PlanNum,planTo.PlanNum));
			Assert.AreEqual(planTo.PlanNum,GetPlanOfAppt(aptNum));
		}

		///<summary>BUGS-PREFERENCES (docs/specs/api-preferences.md, bug 17): "Allow estimates to be created for backdated completed procedures" is the practice's setting, not a
		///switch of this run: off for a moment, it stayed off when the run failed, and other computers could read it.</summary>
		[TestMethod]
		public void MoveSubscribers_NeverWritesThePracticesSetting() {
			InsPlan plan=NewPlan();
			InsPlan planTo=NewPlan();
			Covered covered=Cover(plan.PlanNum);
			string valueOld=PrefC.GetString(PrefName.ClaimProcsAllowedToBackdate);
			Prefs.UpdateString(PrefName.ClaimProcsAllowedToBackdate,"1");
			long codeNum=PIn.Long(DataCore.GetScalar("SELECT MIN(CodeNum) FROM procedurecode"));
			long procNumCompleted=OpenPmsDentalBusiness.Crud.ProcedureCrud.Insert(new Procedure { PatNum=covered.Patient.PatNum,CodeNum=codeNum,ProcStatus=ProcStat.C,ProcFee=100,
				ProcDate=DateTime.Today.AddDays(-30),DateTP=DateTime.Today.AddDays(-30) });
			_listProcNums.Add(procNumCompleted);
			long procNumPlanned=NewProc(covered.Patient,0,codeNum,100);
			DataCore.NonQ("CREATE TRIGGER synthetic_setting BEFORE UPDATE ON preference FOR EACH ROW IF NEW.PrefName='ClaimProcsAllowedToBackdate' THEN "
				+"SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='the setting was written'; END IF");
			try {
				Assert.AreEqual(1,InsSubs.MoveSubscribers(plan.PlanNum,planTo.PlanNum));
			}
			finally {
				DataCore.NonQ("DROP TRIGGER synthetic_setting");
				Prefs.RefreshCache();
				Prefs.UpdateString(PrefName.ClaimProcsAllowedToBackdate,valueOld);
			}
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM claimproc WHERE ProcNum="+POut.Long(procNumCompleted)),"A completed procedure of before today still gets no estimate.");
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM claimproc WHERE ProcNum="+POut.Long(procNumPlanned)));
		}
		#endregion The plans of the appointments (48)

		#region Trojan (48, 53)
		private static void DropTrojanPlans(string trojanID) {
			Type type=Type.GetType("OpenPmsDental.Bridges.Trojan, WpfControlsOD",throwOnError:true)!;//an assembly this project does not reference
			type.GetMethod("DropPlans")!.Invoke(null,new object[] { trojanID });
		}

		[TestMethod]
		public void TrojanDrop_TheAppointmentsLoseThePlan_AndTheIdGoesLast() {
			string trojanID="T"+Next();
			InsPlan plan=NewPlan(x => x.TrojanID=trojanID);
			Covered covered=Cover(plan.PlanNum);
			long aptNum=NewAppt(covered.Patient.PatNum,plan.PlanNum).AptNum;
			DataCore.NonQ("CREATE TRIGGER synthetic_stop BEFORE DELETE ON patplan FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='synthetic stop'");
			try {
				Assert.Throws<Exception>(() => DropTrojanPlans(trojanID));
			}
			finally {
				DataCore.NonQ("DROP TRIGGER synthetic_stop");
			}
			Assert.AreEqual(trojanID,InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>()).TrojanID,"The next try finds the plan.");
			DropTrojanPlans(trojanID);
			Assert.AreEqual(0,PatPlans.GetPatPlansForPat(covered.Patient.PatNum).Count);
			Assert.AreEqual(0,GetPlanOfAppt(aptNum));
			InsPlan planNow=InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>());
			Assert.AreEqual("",planNow.TrojanID);
			StringAssert.StartsWith(planNow.PlanNote,"PLAN DROPPED BY TROJAN");
		}
		#endregion Trojan (48, 53)
	}
}

// docs/specs/api-procedures.md, section 9, 39 and 40: in Canada the estimate of a lab is made with its procedure's. A lab computed in the same run as its procedure leaves the
// procedure's estimate alone and counts once toward the maximum, and a computation that saves nothing saves the labs' rows neither. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace M2ESTTests {
	[TestClass]
	public class CanadaLabEstimatesDbTests {
		private const string CODE="Z7410";
		private const string CODE_LAB="Z7411";
		private static int _counter;
		private Patient _patient=null!;
		private InsuranceInfo _insuranceInfo=null!;
		private Procedure _procedure=null!;
		private Procedure _procedureLab=null!;

		///<summary>A plan that pays everything up to 1000 a year, 400 of it paid already; a procedure of 800 with a lab of 300.</summary>
		[TestInitialize]
		public void TestInitialize() {
			EstDb.Begin();
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-CA");
			_patient=PatientT.CreatePatient("Lab"+(++_counter),lName:"M2est",fName:"Synthetic",birthDate:DateTime.Today.AddYears(-40));
			_insuranceInfo=InsuranceT.AddInsurance(_patient,"M2-EST carrier");
			foreach(string procCode in new[] { CODE,CODE_LAB }) {
				BenefitT.CreatePercentForProc(_insuranceInfo.PriInsPlan.PlanNum,ProcedureCodeT.CreateProcCode(procCode,isCanadianLab:procCode==CODE_LAB).CodeNum,100);
			}
			BenefitT.CreateAnnualMax(_insuranceInfo.PriInsPlan.PlanNum,1000);
			Procedure procedureDone=ProcedureT.CreateProcedure(_patient,CODE,ProcStat.C,"",400);
			ClaimProcT.AddInsPaid(_patient.PatNum,_insuranceInfo.PriInsPlan.PlanNum,procedureDone.ProcNum,400,_insuranceInfo.PriInsSub.InsSubNum,0,0,DateTime.Today);
			_insuranceInfo.ListBenefits=Benefits.Refresh(_insuranceInfo.ListPatPlans,_insuranceInfo.ListInsSubs);
		}

		[TestCleanup]
		public void TestCleanup() {
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
		}

		private Procedure NewProcedure(double fee,ProcStat procStat=ProcStat.TP,long procNumLab=0,long aptNum=0) {
			return ProcedureT.CreateProcedure(_patient,procNumLab==0 ? CODE : CODE_LAB,procStat,"",fee,procNumLab:procNumLab,aptNum:aptNum);
		}

		private void NewProcedureWithLab(ProcStat procStat=ProcStat.TP,long aptNum=0) {
			_procedure=NewProcedure(800,procStat,aptNum:aptNum);
			_procedureLab=NewProcedure(300,procStat,_procedure.ProcNum,aptNum);
		}

		private static string Stored(Procedure procedure) {
			return string.Join(",",ClaimProcs.RefreshForProc(procedure.ProcNum).Select(x => x.InsEstTotal.ToString("0",CultureInfo.InvariantCulture)));
		}

		///<summary>As the programs' loops compute a visit: one after the other, each with those before it.</summary>
		private void Compute(bool saveToDb,params Procedure[] arrayProcedures) {
			List<ClaimProc> listClaimProcs=ClaimProcs.Refresh(_patient.PatNum);
			List<ClaimProcHist> listHist=ClaimProcs.GetHistList(_patient.PatNum,_insuranceInfo.ListBenefits,_insuranceInfo.ListPatPlans,_insuranceInfo.ListInsPlans,DateTime.Today,
				_insuranceInfo.ListInsSubs);
			List<ClaimProcHist> listLoop=new List<ClaimProcHist>();
			foreach(Procedure procedure in arrayProcedures) {
				Procedures.ComputeEstimates(procedure,_patient.PatNum,ref listClaimProcs,false,_insuranceInfo.ListInsPlans,_insuranceInfo.ListPatPlans,_insuranceInfo.ListBenefits,listHist,listLoop,
					saveToDb,_patient.Age,_insuranceInfo.ListInsSubs);
				if(procedure.ProcNumLab==0) {
					listLoop.AddRange(ClaimProcs.GetHistForProc(listClaimProcs,procedure,procedure.CodeNum));
				}
			}
		}

		[TestMethod]
		public void ALabComputedAfterItsProcedure_LeavesItsEstimateAlone() {
			NewProcedureWithLab();
			Compute(true,_procedure);
			Assert.AreEqual("300 300",Stored(_procedure)+" "+Stored(_procedureLab),"1000 less 400 paid: the lab has its part first.");
			Compute(true,_procedure,_procedureLab);
			Assert.AreEqual("300 300",Stored(_procedure)+" "+Stored(_procedureLab));
			_procedureLab.ProcFee=100;
			Procedures.Update(_procedureLab,NewCopy(_procedureLab,300));
			Compute(true,_procedure,_procedureLab);
			Assert.AreEqual("500 100",Stored(_procedure)+" "+Stored(_procedureLab),"The lab's old amount is not written back.");
			Compute(true,_procedureLab,_procedure);
			Assert.AreEqual("500 100",Stored(_procedure)+" "+Stored(_procedureLab),"In any order.");
		}

		private static Procedure NewCopy(Procedure procedure,double fee) {
			Procedure procedureOld=procedure.Copy();
			procedureOld.ProcFee=fee;
			return procedureOld;
		}

		///<summary>Edit Procedure of a lab: with the history it has.</summary>
		[TestMethod]
		public void ALabComputedAlone_ComputesItsProcedure_WithTheHistory() {
			NewProcedureWithLab();
			Compute(true,_procedure);
			Compute(true,_procedureLab);
			Assert.AreEqual("300 300",Stored(_procedure)+" "+Stored(_procedureLab));
		}

		[TestMethod]
		public void SetComplete_TheLabCountsOnce() {
			Appointment appointment=AppointmentT.CreateAppointment(_patient.PatNum,DateTime.Today.AddHours(9),0,_patient.PriProv);
			NewProcedureWithLab(aptNum:appointment.AptNum);
			_procedure.ProcFee=100;
			Procedures.Update(_procedure,NewCopy(_procedure,800));
			Procedure procedureLast=NewProcedure(800,aptNum:appointment.AptNum);
			foreach(Procedure procedure in new[] { _procedure,procedureLast }) {//as Edit Appointment left them
				Compute(true,procedure);
			}
			Procedures.SetCompleteInApptInList(appointment,_insuranceInfo.ListInsPlans,_insuranceInfo.ListPatPlans,_patient,new List<Procedure> { _procedure,_procedureLab,procedureLast },
				_insuranceInfo.ListInsSubs,Security.CurUser);
			Assert.AreEqual("100 300 200",Stored(_procedure)+" "+Stored(_procedureLab)+" "+Stored(procedureLast),"600 is left: 300 for the lab, 100, and 200 for the last one.");
		}

		[TestMethod]
		public void AClaim_KeepsTheMaximum() {
			NewProcedureWithLab(ProcStat.C);
			Compute(true,_procedure);
			_insuranceInfo.ListAllClaimProcs=ClaimProcs.Refresh(_patient.PatNum);//else the helper makes a second estimate of each
			Claim claim=ClaimT.CreateClaim(new List<Procedure> { _procedure,_procedureLab },_insuranceInfo);
			Assert.AreEqual("300 300",Stored(_procedure)+" "+Stored(_procedureLab));
			Claims.CalculateAndUpdate(new List<Procedure> { _procedure,_procedureLab },_insuranceInfo.ListInsPlans,claim,_insuranceInfo.ListPatPlans,_insuranceInfo.ListBenefits,_patient,
				_insuranceInfo.ListInsSubs);
			Assert.AreEqual("300 300",Stored(_procedure)+" "+Stored(_procedureLab));
		}

		///<summary>40: looking at a plan as of another day, or asking whether a frequency limit is met, changed the labs' stored estimates.</summary>
		[TestMethod]
		public void AComputationThatSavesNothing_SavesTheLabsNeither() {
			NewProcedureWithLab();
			Compute(false,_procedure,_procedureLab);
			Assert.AreEqual(" ",Stored(_procedure)+" "+Stored(_procedureLab),"No row is made.");
			Procedures.CheckFrequency(new List<Procedure> { _procedure,_procedureLab },_patient.PatNum,DateTime.Today);
			Assert.AreEqual(" ",Stored(_procedure)+" "+Stored(_procedureLab));
			Compute(true,_procedure);
			_procedureLab.ProcFee=100;
			Procedures.Update(_procedureLab,NewCopy(_procedureLab,300));
			Compute(false,_procedure,_procedureLab);
			Compute(false,_procedureLab);
			Assert.AreEqual("300 300",Stored(_procedure)+" "+Stored(_procedureLab),"No row is changed.");
		}

		///<summary>The Treatment Plan module: the labs' estimates are shown, and saved with the others when the plan is shown as of today.</summary>
		[TestMethod]
		public void TheTreatmentPlanModule_ShowsThem_AndSavesThemAsOfTodayOnly() {
			NewProcedureWithLab();
			DateTime dateOther=DateTime.Today.AddDays(DateTime.Today.AddDays(1).DayOfYear==1 ? -1 : 1);//of the same benefit year, whose maximum it is
			foreach(bool isFrequency in new[] { true,false }) {
				ProcedureT.SetPriority(_procedure,0);
				if(isFrequency) {
					Assert.AreEqual("300 300",Shown(dateOther,isFrequency));
					Assert.AreEqual(" ",Stored(_procedure)+" "+Stored(_procedureLab),"Another day than today is only looked at.");
				}
				Assert.AreEqual("300 300",Shown(DateTime.Today,isFrequency));
				Assert.AreEqual("300 300",Stored(_procedure)+" "+Stored(_procedureLab),"Once each. Frequency checking "+isFrequency);
			}
			Prefs.UpdateBool(PrefName.InsChecksFrequency,true);
		}

		private string Shown(DateTime dateTimeTP,bool isFrequency) {
			TpEstimateAsOfDbTests.TpResult tpResult=TpEstimateAsOfDbTests.LoadActiveTp(_patient,dateTimeTP,isFrequency);
			return string.Join(" ",new[] { _procedure,_procedureLab }.Select(x => string.Join(",",tpResult.ListClaimProcs.Where(y => y.ProcNum==x.ProcNum)
				.Select(y => y.InsEstTotal.ToString("0",CultureInfo.InvariantCulture)))));
		}
	}
}

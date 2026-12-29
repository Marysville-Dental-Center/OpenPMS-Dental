// An estimate that somebody typed in, on a procedure over a plan's frequency limit, as the Treatment Plan shows it: the same for the first and the second coverage, and whether or not "Use Ins Max and
// Deduct" is checked. Through the same calls the module makes, on a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace M2ESTTests {
	[TestClass]
	public class TpTypedEstimateDbTests {
		private const string CODE="Z7301";
		private const double FEE=200;
		private static int _counter;
		private Procedure? _procedure;

		[TestInitialize]
		public void TestInitialize() {
			EstDb.Begin();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(EstDb.SkipReason==null) {
				Prefs.UpdateBool(PrefName.InsChecksFrequency,true);
			}
		}

		///<summary>A fee of 200. The first coverage pays 50 %, the second 40 %, both without a maximum or deductible. A plan with a limit pays one in five years, and one was done a year ago.
		///typed: the estimate somebody typed in, -1 for none.</summary>
		[DataTestMethod]
		//limit on 1st, 2nd; typed on 1st, 2nd; box on; the columns Pri Ins, Sec Ins, Pat
		[DataRow(false,false,-1,-1,true,100,80,20)]
		[DataRow(false,false,-1,-1,false,100,80,20)]
		[DataRow(true,false,-1,-1,true,0,80,120)]
		[DataRow(true,false,-1,-1,false,0,80,120)]
		[DataRow(true,false,30,-1,true,30,80,90)]
		[DataRow(true,false,30,-1,false,30,80,90)]
		[DataRow(false,true,-1,-1,true,100,0,100)]
		[DataRow(false,true,-1,-1,false,100,0,100)]
		[DataRow(false,true,-1,30,true,100,30,70)]
		[DataRow(false,true,-1,30,false,100,30,70)]
		[DataRow(true,true,-1,-1,true,0,0,200)]
		[DataRow(true,true,-1,-1,false,0,0,200)]
		[DataRow(true,true,30,20,true,30,20,150)]
		[DataRow(true,true,30,20,false,30,20,150)]
		[DataRow(false,true,-1,0,true,100,0,100)]
		[DataRow(false,true,-1,0,false,100,0,100)]
		public void OverALimit_WhatWasTypedCounts(bool isLimitPri,bool isLimitSec,double typedPri,double typedSec,bool isMaxDeductUsed,double priIns,double secIns,double pat) {
			TpRow tpRow=Show(isLimitPri,isLimitSec,typedPri,typedSec,isMaxDeductUsed);
			CheckRow(tpRow,priIns,secIns,pat);
		}

		///<summary>Without a limit the box decides: checked, what was typed; not checked, the plan's percentage. The same for both coverages.</summary>
		[DataTestMethod]
		[DataRow(30,20,true,30,20,150)]
		[DataRow(30,20,false,100,80,20)]
		public void WithoutALimit_TheBoxDecides(double typedPri,double typedSec,bool isMaxDeductUsed,double priIns,double secIns,double pat) {
			TpRow tpRow=Show(false,false,typedPri,typedSec,isMaxDeductUsed);
			CheckRow(tpRow,priIns,secIns,pat);
		}

		///<summary>The row of the module and of the printed plan, and the amounts that Save TP and a signature store.</summary>
		private void CheckRow(TpRow tpRow,double priIns,double secIns,double pat) {
			string expected=$"{priIns:F2} {secIns:F2} {pat:F2}";
			Assert.AreEqual(expected,$"{tpRow.PriIns:F2} {tpRow.SecIns:F2} {tpRow.Pat:F2}","shown");
			ProcTP procTP=ProcTPs.GetProcTPsFromTpRows(_procedure!.PatNum,new List<TpRow> { tpRow },new List<Procedure> { _procedure },
				new List<TreatPlanAttach> { new TreatPlanAttach { ProcNum=_procedure.ProcNum } }).Single();
			Assert.AreEqual(expected,$"{procTP.PriInsAmt:F2} {procTP.SecInsAmt:F2} {procTP.PatAmt:F2}","saved");
		}

		private TpRow Show(bool isLimitPri,bool isLimitSec,double typedPri,double typedSec,bool isMaxDeductUsed) {
			Prefs.UpdateBool(PrefName.InsChecksFrequency,true);
			Patient patient=PatientT.CreatePatient("Typed"+(++_counter),lName:"M2est",fName:"Synthetic",birthDate:DateTime.Today.AddYears(-40));
			long codeNum=ProcedureCodeT.CreateProcCode(CODE).CodeNum;
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"M2-EST first");
			insuranceInfo.AddInsurance(patient,"M2-EST second",ordinal:2);
			long planNumPri=insuranceInfo.PriInsPlan.PlanNum;
			long planNumSec=insuranceInfo.SecInsPlan.PlanNum;
			BenefitT.CreatePercentForProc(planNumPri,codeNum,50);
			BenefitT.CreatePercentForProc(planNumSec,codeNum,40);
			if(isLimitPri) {
				BenefitT.CreateFrequencyProc(planNumPri,CODE,BenefitQuantity.Years,5);
			}
			if(isLimitSec) {
				BenefitT.CreateFrequencyProc(planNumSec,CODE,BenefitQuantity.Years,5);
			}
			Procedure procedureDone=ProcedureT.CreateProcedure(patient,CODE,ProcStat.C,"",FEE,procDate:DateTime.Today.AddYears(-1));
			ClaimProcT.AddInsPaid(patient.PatNum,planNumPri,procedureDone.ProcNum,100,insuranceInfo.PriInsSub.InsSubNum,0,0,DateTime.Today.AddYears(-1));
			ClaimProcT.AddInsPaid(patient.PatNum,planNumSec,procedureDone.ProcNum,80,insuranceInfo.SecInsSub.InsSubNum,0,0,DateTime.Today.AddYears(-1));
			Procedure procedure=ProcedureT.CreateProcedure(patient,CODE,ProcStat.TP,"",FEE,procDate:DateTime.Today);
			_procedure=procedure;
			TpEstimateAsOfDbTests.LoadActiveTp(patient,DateTime.Today,isFrequency:true);//makes the estimates
			SetTyped(procedure.ProcNum,planNumPri,typedPri);
			SetTyped(procedure.ProcNum,planNumSec,typedSec);
			TpEstimateAsOfDbTests.TpResult tpResult=TpEstimateAsOfDbTests.LoadActiveTp(patient,DateTime.Today,isFrequency:true,isMaxDeductUsed:isMaxDeductUsed);
			return tpResult.ListTpRows.Single(x => x.RowType==TpRowType.TpRow);
		}

		private static void SetTyped(long procNum,long planNum,double typed) {
			ClaimProc claimProc=ClaimProcs.RefreshForProc(procNum).Single(x => x.PlanNum==planNum);
			ClaimProc claimProcOld=claimProc.Copy();
			claimProc.InsEstTotalOverride=typed;
			ClaimProcs.Update(claimProc,claimProcOld);
		}
	}
}

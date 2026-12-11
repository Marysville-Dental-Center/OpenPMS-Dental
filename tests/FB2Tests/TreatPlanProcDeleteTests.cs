// FB-3d (docs/specs/fb3-revisions.md, section 5): deleting the selected procedures of the active treatment plan. The rule for each procedure
// (TreatPlanProcDelete.GetSkip) without a database; the deletion on the scratch database (Fb2Db): treatment-planned procedures deleted, a
// completed one and one with a payment split skipped, the question's text. Synthetic patients only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class TreatPlanProcDeleteRulesTests {
		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();//a new Procedure reads the preferences
		}

		private static Procedure Proc(long procNum,ProcStat procStat) {
			return new Procedure { ProcNum=procNum,ProcStatus=procStat,DateEntryC=new DateTime(2026,12,1) };
		}

		private static EnumTpDeleteSkip Skip(Procedure procedure,List<long>? listSelected=null,List<ClaimProc>? listClaimProcs=null,
			List<PaySplit>? listPaySplits=null,List<OrthoProcLink>? listOrthoProcLinks=null,bool isAuthorized=true)
		{
			return TreatPlanProcDelete.GetSkip(procedure,listSelected??new List<long> { procedure.ProcNum },listClaimProcs??new List<ClaimProc>(),
				listPaySplits??new List<PaySplit>(),listOrthoProcLinks??new List<OrthoProcLink>(),date => isAuthorized);
		}

		[TestMethod]
		public void TreatmentPlanned_IsDeleted() {
			Assert.AreEqual(EnumTpDeleteSkip.None,Skip(Proc(1,ProcStat.TP)));
			Assert.AreEqual(EnumTpDeleteSkip.None,Skip(Proc(1,ProcStat.TPi)));
		}

		[TestMethod]
		public void CompletedExistingOrLocked_AreSkipped() {
			Assert.AreEqual(EnumTpDeleteSkip.NotTreatmentPlanned,Skip(Proc(1,ProcStat.C)));
			Assert.AreEqual(EnumTpDeleteSkip.NotTreatmentPlanned,Skip(Proc(1,ProcStat.EC)));
			Assert.AreEqual(EnumTpDeleteSkip.NotTreatmentPlanned,Skip(Proc(1,ProcStat.D)));
			Procedure procedureLocked=Proc(1,ProcStat.TP);
			procedureLocked.IsLocked=true;
			Assert.AreEqual(EnumTpDeleteSkip.NotTreatmentPlanned,Skip(procedureLocked));
		}

		[TestMethod]
		public void WithoutPermission_IsSkipped_CheckedAtTheEntryDate() {
			DateTime dateAsked=DateTime.MinValue;
			Procedure procedure=Proc(1,ProcStat.TP);
			EnumTpDeleteSkip skip=TreatPlanProcDelete.GetSkip(procedure,new List<long> { 1 },new List<ClaimProc>(),new List<PaySplit>(),
				new List<OrthoProcLink>(),date => { dateAsked=date; return false; });
			Assert.AreEqual(EnumTpDeleteSkip.Security,skip);
			Assert.AreEqual(procedure.DateEntryC,dateAsked);
		}

		[TestMethod]
		public void OrthoCaseAndPaySplit_AreSkipped() {
			Assert.AreEqual(EnumTpDeleteSkip.OrthoCase,Skip(Proc(1,ProcStat.TP),listOrthoProcLinks:new List<OrthoProcLink> { new OrthoProcLink { ProcNum=1 } }));
			Assert.AreEqual(EnumTpDeleteSkip.PaySplit,Skip(Proc(1,ProcStat.TP),listPaySplits:new List<PaySplit> { new PaySplit { ProcNum=1 } }));
		}

		[TestMethod]
		public void Preauth_SkippedOnlyWhenEveryProcedureOnItIsSelected() {
			List<ClaimProc> listClaimProcs=new List<ClaimProc> {
				new ClaimProc { ClaimNum=50,ProcNum=1,Status=ClaimProcStatus.Preauth },
				new ClaimProc { ClaimNum=50,ProcNum=2,Status=ClaimProcStatus.Preauth },
			};
			Assert.AreEqual(EnumTpDeleteSkip.None,Skip(Proc(1,ProcStat.TP),new List<long> { 1 },listClaimProcs),"another procedure stays on the preauth");
			Assert.AreEqual(EnumTpDeleteSkip.Preauth,Skip(Proc(1,ProcStat.TP),new List<long> { 1,2 },listClaimProcs),"the preauth would be left empty");
		}

		[TestMethod]
		public void SkippedMessage_OneLinePerReason() {
			TpDeleteResult result=new TpDeleteResult();
			Assert.AreEqual("",TreatPlanProcDelete.GetSkippedMessage(result));
			result.DictSkipped[EnumTpDeleteSkip.PaySplit]=2;
			result.DictSkipped[EnumTpDeleteSkip.Security]=1;
			string[] arrayLines=TreatPlanProcDelete.GetSkippedMessage(result).Split(new[] { "\r\n" },StringSplitOptions.None);
			Assert.AreEqual(2,arrayLines.Length);
			StringAssert.Contains(arrayLines[0],"security");
			StringAssert.Contains(arrayLines[1],"payments");
		}
	}

	[TestClass]
	public class TreatPlanProcDeleteDbTests {
		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
			Fb2Db.LogInWith(EnumPermType.ProcDelete);
		}

		[TestMethod]
		public void Delete_TreatmentPlanned_SkipsCompletedAndPaid() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Delete"+Guid.NewGuid().ToString("N").Substring(0,6));
			Procedure procedureCrown=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.TP,"14",1260);
			Procedure procedureBuildup=ProcedureT.CreateProcedure(patient,"D2950",ProcStat.TP,"14",305);
			Procedure procedureDone=ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",62);
			Procedure procedurePaid=ProcedureT.CreateProcedure(patient,"D0220",ProcStat.TP,"14",32);
			PaySplits.Insert(new PaySplit { PatNum=patient.PatNum,ProcNum=procedurePaid.ProcNum,SplitAmt=32,DatePay=DateTime.Today });
			TpDeleteResult result=TreatPlanProcDelete.Delete(patient.PatNum,new List<long> { procedureCrown.ProcNum,procedureBuildup.ProcNum,
				procedureDone.ProcNum,procedurePaid.ProcNum });
			Assert.AreEqual("",result.Refusal);
			CollectionAssert.AreEquivalent(new[] { procedureCrown.ProcNum,procedureBuildup.ProcNum },result.ListProcNumsDeleted);
			Assert.AreEqual(1,result.DictSkipped[EnumTpDeleteSkip.NotTreatmentPlanned]);
			Assert.AreEqual(1,result.DictSkipped[EnumTpDeleteSkip.PaySplit]);
			Assert.AreEqual(ProcStat.D,Procedures.GetOneProc(procedureCrown.ProcNum,false).ProcStatus);
			Assert.AreEqual(ProcStat.D,Procedures.GetOneProc(procedureBuildup.ProcNum,false).ProcStatus);
			Assert.AreEqual(ProcStat.C,Procedures.GetOneProc(procedureDone.ProcNum,false).ProcStatus);
			Assert.AreEqual(ProcStat.TP,Procedures.GetOneProc(procedurePaid.ProcNum,false).ProcStatus);
		}

		[TestMethod]
		public void Delete_AnotherPatientsProcedure_IsIgnored() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Owner"+Guid.NewGuid().ToString("N").Substring(0,6));
			Patient patientOther=PatientT.CreatePatient(lName:"Sampleton",fName:"Other"+Guid.NewGuid().ToString("N").Substring(0,6));
			Procedure procedureOther=ProcedureT.CreateProcedure(patientOther,"D2740",ProcStat.TP,"14",1260);
			TpDeleteResult result=TreatPlanProcDelete.Delete(patient.PatNum,new List<long> { procedureOther.ProcNum });
			Assert.AreEqual(0,result.ListProcNumsDeleted.Count);
			Assert.AreEqual(ProcStat.TP,Procedures.GetOneProc(procedureOther.ProcNum,false).ProcStatus);
		}

		[TestMethod]
		public void Question_NamesOneProcedure_OrCountsSeveral() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Ask"+Guid.NewGuid().ToString("N").Substring(0,6));
			Procedure procedureCrown=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.TP,"14",1260);
			Procedure procedureBuildup=ProcedureT.CreateProcedure(patient,"D2950",ProcStat.TP,"14",305);
			StringAssert.StartsWith(TreatPlanProcDelete.GetQuestion(new List<Procedure> { procedureCrown }),"Delete D2740 ");
			StringAssert.EndsWith(TreatPlanProcDelete.GetQuestion(new List<Procedure> { procedureCrown })," from the treatment plan?");
			Assert.AreEqual("Delete 2 procedures from the treatment plan?",TreatPlanProcDelete.GetQuestion(new List<Procedure> { procedureCrown,procedureBuildup }));
		}
	}
}

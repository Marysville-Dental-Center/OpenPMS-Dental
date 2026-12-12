// TP-DECLINE (docs/specs/declined-treatment-plans.md): the declined treatment plan options in the Treatment Plan module. The plan list's columns
// (Open Dental's unless the plans need more; each kind of data in its own column, owner 2026-12-11) and cells, Sign's refusal, and the decline lookup on the scratch database (rows written as
// the OpenPMS API writes them; the program never writes the table). F7: the rule for a procedure only declined options hold
// (TreatPlanDeclines.GetDeclinedOnly), pure and on the scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BTPTests {
	[TestClass]
	public class TreatPlanDeclineTests {
		private static readonly DateTime _dateDeclined=new DateTime(2026,12,10,14,5,0);

		private static List<TreatPlan> MakePlans() {
			return new List<TreatPlan> {
				new TreatPlan { TreatPlanNum=1,Heading="Option A: crown",TPStatus=TreatPlanStatus.Saved,DateTP=new DateTime(2026,12,9),Signature="" },
				new TreatPlan { TreatPlanNum=2,Heading="Option B: implant",TPStatus=TreatPlanStatus.Saved,DateTP=new DateTime(2026,12,9),Signature="sig",DateTSigned=new DateTime(2026,12,10,14,5,0) },
				new TreatPlan { TreatPlanNum=3,Heading="Option C: bridge",TPStatus=TreatPlanStatus.Saved,DateTP=new DateTime(2026,12,9),Signature="sig",DateTSigned=new DateTime(2026,12,1,9,0,0) },
			};
		}

		[TestMethod]
		public void Columns_OpenDentalsUnlessThePlansNeedMore() {
			List<TreatPlan> listPlans=MakePlans();
			Dictionary<long,TreatPlanDecline> dictNone=new Dictionary<long,TreatPlanDecline>();
			List<GridColumn> listColumns=TreatPlanListGrid.GetColumns(listPlans,dictNone);
			CollectionAssert.AreEqual(new[] { "Date","Status","Heading","Signed" },listColumns.Select(x => x.Heading).ToArray(),"No decline, no responsible party: Open Dental's list.");
			Assert.IsFalse(TreatPlanListGrid.NeedsHorizontalScroll(listColumns));
			Dictionary<long,TreatPlanDecline> dictDeclines=new Dictionary<long,TreatPlanDecline> { { 1,new TreatPlanDecline { TreatPlanNum=1,TreatPlanNumChosen=2,DateTDeclined=_dateDeclined } } };
			listPlans[2].ResponsParty=55;
			listColumns=TreatPlanListGrid.GetColumns(listPlans,dictDeclines);
			CollectionAssert.AreEqual(new[] { "Date","Status","Heading","Signed","Declined","Chose","Resp Party" },listColumns.Select(x => x.Heading).ToArray());
			Assert.IsTrue(TreatPlanListGrid.NeedsHorizontalScroll(listColumns),"More than Open Dental's columns: the list scrolls sideways.");
		}

		[TestMethod]
		public void Cells_EachKindInItsOwnColumn_TheHeadingAlone() {
			CultureInfo cultureInfo=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			try {
				List<TreatPlan> listPlans=MakePlans();
				listPlans[2].ResponsParty=55;
				Dictionary<long,TreatPlanDecline> dictDeclines=new Dictionary<long,TreatPlanDecline> {
					{ 1,new TreatPlanDecline { TreatPlanNum=1,TreatPlanNumChosen=2,DateTDeclined=_dateDeclined } },
					{ 3,new TreatPlanDecline { TreatPlanNum=3,TreatPlanNumChosen=99,DateTDeclined=_dateDeclined } },
				};
				Func<long,string> funcName=x => x==55 ? "Example, Pat" : throw new AssertFailedException("Asked a name for "+x);
				CollectionAssert.AreEqual(new[] { "12/9/2026","Saved","Option A: crown","","12/10/2026","Option B: implant","" },
					TreatPlanListGrid.GetCells(listPlans[0],listPlans,dictDeclines,funcName).ToArray(),"An unsigned option declined; its heading alone.");
				CollectionAssert.AreEqual(new[] { "12/9/2026","Saved","Option B: implant","X","","","" },
					TreatPlanListGrid.GetCells(listPlans[1],listPlans,dictDeclines,funcName).ToArray(),"The chosen plan: signed, not declined.");
				CollectionAssert.AreEqual(new[] { "12/9/2026","Saved","Option C: bridge","X","12/10/2026","","Example, Pat" },
					TreatPlanListGrid.GetCells(listPlans[2],listPlans,dictDeclines,funcName).ToArray(),
					"Signed, later declined; the chosen plan is gone; the responsible party in its column, not under the heading.");
				Assert.AreEqual("The patient declined this plan on 12/10/2026 and chose Option B: implant. To offer it again, save the option again.",
					TreatPlanDeclines.GetSignRefusal(dictDeclines[1],listPlans));
				Assert.AreEqual("The patient declined this plan on 12/10/2026. To offer it again, save the option again.",
					TreatPlanDeclines.GetSignRefusal(dictDeclines[3],listPlans),"A chosen plan that is gone is left out.");
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfo;
			}
		}

		[TestMethod]
		public void GetForPat_ReadsThePatientsDeclinesOnly() {
			TpDb.Begin();
			Patient patient=PatientT.CreatePatient("Decline",lName:"Btp",fName:"Synthetic");
			Patient patientOther=PatientT.CreatePatient("DeclineOther",lName:"Btp",fName:"Other");
			long treatPlanNumA=InsertSaved(patient.PatNum,"Option A");
			long treatPlanNumB=InsertSaved(patient.PatNum,"Option B");
			long treatPlanNumOther=InsertSaved(patientOther.PatNum,"Other option");
			long treatPlanNumOtherChosen=InsertSaved(patientOther.PatNum,"Other chosen");
			DataCore.NonQ("INSERT INTO treatplandecline (TreatPlanNum,TreatPlanNumChosen,DateTDeclined) VALUES ("+treatPlanNumA+","+treatPlanNumB
				+",'2026-12-10 14:05:00'),("+treatPlanNumOther+","+treatPlanNumOtherChosen+",'2026-12-10 15:00:00')");
			Dictionary<long,TreatPlanDecline> dictDeclines=TreatPlanDeclines.GetForPat(patient.PatNum);
			Assert.AreEqual(1,dictDeclines.Count,"Only the patient's own plans.");
			Assert.AreEqual(treatPlanNumB,dictDeclines[treatPlanNumA].TreatPlanNumChosen);
			Assert.AreEqual(_dateDeclined,dictDeclines[treatPlanNumA].DateTDeclined);
			Assert.IsFalse(dictDeclines.ContainsKey(treatPlanNumB),"The chosen plan is not declined.");
		}

		#region Held only by declined options (F7)
		private static TreatPlanSavedProc Row(long treatPlanNum,long procNum,ProcStat procStat=ProcStat.TP,TreatPlanStatus treatPlanStatus=TreatPlanStatus.Saved) {
			return new TreatPlanSavedProc { TreatPlanNum=treatPlanNum,ProcNumOrig=procNum,TPStatus=treatPlanStatus,ProcStatus=procStat };
		}

		///<summary>The OpenPMS API's rule (specification 0c97d67, DeclinedOption): "the procedure is TP or TPi, its ProcNum appears as
		///proctp.ProcNumOrig on at least one saved plan (TPStatus 0) that has a treatplandecline row, and on no saved plan without one".</summary>
		[TestMethod]
		public void DeclinedOnly_TheApisRule() {
			//Saved plans 1 (option A) and 3 (option C) declined for 2 (option B, chosen); 4 an option saved later, not declined.
			Dictionary<long,TreatPlanDecline> dictDeclines=new Dictionary<long,TreatPlanDecline> {
				{ 1,new TreatPlanDecline { TreatPlanNum=1,TreatPlanNumChosen=2,DateTDeclined=_dateDeclined } },
				{ 3,new TreatPlanDecline { TreatPlanNum=3,TreatPlanNumChosen=2,DateTDeclined=_dateDeclined.AddDays(-5) } },
			};
			List<TreatPlanSavedProc> listRows=new List<TreatPlanSavedProc> {
				Row(1,11),//TP, only on declined option A: held only by declined options
				Row(1,12,ProcStat.TPi),Row(3,12,ProcStat.TPi),//TPi, on two declined options: held only by them, the latest decline's date
				Row(1,13),Row(2,13),//also on the chosen option B: no
				Row(3,14),Row(4,14),//also on an option saved later, not declined: no
				Row(1,15,ProcStat.C),//done: not treatment planned
				Row(1,16,ProcStat.D),//deleted
				Row(1,17),Row(9,17,treatPlanStatus:TreatPlanStatus.Active),//an active plan is not a saved option: still only declined ones
				Row(2,18),//only on the chosen option
				Row(1,0),//a proctp row with no procedure of its own
			};
			Dictionary<long,DateTime> dictDeclinedOnly=TreatPlanDeclines.GetDeclinedOnly(listRows,dictDeclines);
			CollectionAssert.AreEquivalent(new long[] { 11,12,17 },dictDeclinedOnly.Keys.ToArray());
			Assert.AreEqual(_dateDeclined,dictDeclinedOnly[11]);
			Assert.AreEqual(_dateDeclined,dictDeclinedOnly[12],"The latest of the declines that hold it.");
			//A procedure on no saved plan is never held only by declined options; no declines, none.
			Assert.AreEqual(0,TreatPlanDeclines.GetDeclinedOnly(new List<TreatPlanSavedProc>(),dictDeclines).Count);
			Assert.AreEqual(0,TreatPlanDeclines.GetDeclinedOnly(listRows,new Dictionary<long,TreatPlanDecline>()).Count);
		}

		[TestMethod]
		public void GetDeclinedOnlyForPat_ReadsTheSavedPlansOfThePatient() {
			TpDb.Begin();
			Patient patient=PatientT.CreatePatient("DeclinedOnly",lName:"Btp",fName:"Synthetic");
			Patient patientOther=PatientT.CreatePatient("DeclinedOnlyOther",lName:"Btp",fName:"Other");
			Procedure procedureImplant=InsertProc(patient,"Z7191",ProcStat.TPi);
			Procedure procedureBridge=InsertProc(patient,"Z7192",ProcStat.TP);
			Procedure procedureExam=InsertProc(patient,"Z7193",ProcStat.TP);
			Procedure procedureOther=InsertProc(patientOther,"Z7191",ProcStat.TP);
			Assert.AreEqual(0,TreatPlanDeclines.GetDeclinedOnlyForPat(patient.PatNum).Count,"No decline: none.");
			long treatPlanNumA=InsertSaved(patient.PatNum,"Option A: implant");
			long treatPlanNumB=InsertSaved(patient.PatNum,"Option B: bridge");
			long treatPlanNumOther=InsertSaved(patientOther.PatNum,"Other option");
			InsertProcTp(treatPlanNumA,patient.PatNum,procedureImplant);
			InsertProcTp(treatPlanNumA,patient.PatNum,procedureExam);
			InsertProcTp(treatPlanNumB,patient.PatNum,procedureBridge);
			InsertProcTp(treatPlanNumB,patient.PatNum,procedureExam);
			InsertProcTp(treatPlanNumOther,patientOther.PatNum,procedureOther);
			Assert.AreEqual(0,TreatPlanDeclines.GetDeclinedOnlyForPat(patient.PatNum).Count,"Saved options, none declined: none.");
			//The patient signs option B: the API records option A declined.
			DataCore.NonQ("INSERT INTO treatplandecline (TreatPlanNum,TreatPlanNumChosen,DateTDeclined) VALUES ("+treatPlanNumA+","+treatPlanNumB
				+",'2026-12-10 14:05:00'),("+treatPlanNumOther+","+treatPlanNumOther+",'2026-12-10 15:00:00')");
			Dictionary<long,DateTime> dictDeclinedOnly=TreatPlanDeclines.GetDeclinedOnlyForPat(patient.PatNum);
			CollectionAssert.AreEqual(new[] { procedureImplant.ProcNum },dictDeclinedOnly.Keys.ToArray(),"The implant only: the exam is on the chosen option too.");
			Assert.AreEqual(_dateDeclined,dictDeclinedOnly[procedureImplant.ProcNum]);
			//The implant done: no longer treatment planned.
			DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+(int)ProcStat.C+" WHERE ProcNum="+procedureImplant.ProcNum);
			Assert.AreEqual(0,TreatPlanDeclines.GetDeclinedOnlyForPat(patient.PatNum).Count);
		}

		private static Procedure InsertProc(Patient patient,string procCode,ProcStat procStat) {
			long codeNum=ProcedureCodeT.CreateProcCode(procCode,descript:"B-TP synthetic option code",abbrDesc:"BtpO").CodeNum;
			Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=codeNum,ProcStatus=procStat,ProcDate=new DateTime(2026,12,9),ToothNum="",Surf="",
				ToothRange="",Prosthesis="",ProcFee=100 };
			Procedures.Insert(procedure);
			return procedure;
		}

		private static void InsertProcTp(long treatPlanNum,long patNum,Procedure procedure) {
			ProcTPs.Insert(new ProcTP { TreatPlanNum=treatPlanNum,PatNum=patNum,ProcNumOrig=procedure.ProcNum,ProcCode="",Descript="",ToothNumTP=procedure.ToothNum,
				Surf="",Prognosis="",Dx="",FeeAmt=procedure.ProcFee,ProcAbbr="" });
		}
		#endregion Held only by declined options (F7)

		private static long InsertSaved(long patNum,string heading) {
			return TreatPlans.Insert(new TreatPlan { PatNum=patNum,Heading=heading,TPStatus=TreatPlanStatus.Saved,DateTP=new DateTime(2026,12,9),Note="",
				Signature="",SignaturePractice="" });
		}
	}
}

// FB-2a step 2: ProcNoteEditing's save and sign on the scratch database (Fb2Db): one new procnote row per save and nothing else of the procedure
// changed, the merge check, the permission recheck, a deleted procedure, and Sign Note. Synthetic patients and notes only.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class ProcNoteEditingDbTests {
		private Userod _userod=null!;

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
			_userod=Fb2Db.LogInWith(EnumPermType.ProcedureNoteFull,EnumPermType.ProcedureNoteUser,EnumPermType.ProcCompleteNote,
				EnumPermType.ProcCompleteEdit,EnumPermType.ProcExistingEdit);
		}

		private static Procedure NewProcedure(ProcStat procStat,string note) {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Test"+Guid.NewGuid().ToString("N").Substring(0,6));
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D0120",procStat,"",50);
			if(note!="") {
				Procedure procedureOld=procedure.Copy();
				procedure.Note=note;
				procedure.UserNum=Security.CurUser.UserNum;
				Procedures.Update(procedure,procedureOld);
			}
			return ProcNoteEditing.LoadProcedure(procedure.ProcNum)!;
		}

		private static int CountNoteRows(long procNum) {
			return int.Parse(Fb2Db.Scalar("SELECT COUNT(*) FROM procnote WHERE ProcNum="+procNum)!);
		}

		[TestMethod]
		public void Save_WritesOneNoteRow_AndNothingElse() {
			Procedure procedure=NewProcedure(ProcStat.TP,"Periodic exam.");
			string feeBefore=Fb2Db.Scalar("SELECT ProcFee FROM procedurelog WHERE ProcNum="+procedure.ProcNum)!;
			string statusBefore=Fb2Db.Scalar("SELECT ProcStatus FROM procedurelog WHERE ProcNum="+procedure.ProcNum)!;
			int rowsBefore=CountNoteRows(procedure.ProcNum);
			ProcNote procNoteAtLoad=ProcNotes.GetNewestForProc(procedure.ProcNum);
			ProcNoteSaveResult result=ProcNoteEditing.Save(procedure.ProcNum,procNoteAtLoad,"Periodic exam.\r\nNo changes since last visit.",_userod.UserNum,false);
			Assert.AreEqual(ProcNoteSaveStatus.Saved,result.Status,result.Reason);
			Assert.AreEqual(rowsBefore+1,CountNoteRows(procedure.ProcNum),"one new procnote row");
			ProcNote procNoteNew=ProcNotes.GetNewestForProc(procedure.ProcNum);
			Assert.AreEqual("Periodic exam.\r\nNo changes since last visit.",procNoteNew.Note);
			Assert.AreEqual(_userod.UserNum,procNoteNew.UserNum);
			Assert.AreEqual("",procNoteNew.Signature??"");
			Assert.AreEqual(feeBefore,Fb2Db.Scalar("SELECT ProcFee FROM procedurelog WHERE ProcNum="+procedure.ProcNum),"fee unchanged");
			Assert.AreEqual(statusBefore,Fb2Db.Scalar("SELECT ProcStatus FROM procedurelog WHERE ProcNum="+procedure.ProcNum),"status unchanged");
		}

		[TestMethod]
		public void Save_SameText_WritesNothing() {
			Procedure procedure=NewProcedure(ProcStat.TP,"Same note.");
			int rowsBefore=CountNoteRows(procedure.ProcNum);
			ProcNoteSaveResult result=ProcNoteEditing.Save(procedure.ProcNum,ProcNotes.GetNewestForProc(procedure.ProcNum),"Same note.",_userod.UserNum,false);
			Assert.AreEqual(ProcNoteSaveStatus.NothingToSave,result.Status);
			Assert.AreEqual(rowsBefore,CountNoteRows(procedure.ProcNum));
		}

		[TestMethod]
		public void Save_NewerNoteByAnotherUser_AsksForMerge() {
			Procedure procedure=NewProcedure(ProcStat.TP,"First.");
			ProcNote procNoteAtLoad=ProcNotes.GetNewestForProc(procedure.ProcNum);
			//Another workstation saves a newer note meanwhile (a later entry time, so it is the newest).
			Procedure procedureOther=ProcNoteEditing.LoadProcedure(procedure.ProcNum)!;
			Procedure procedureOtherOld=procedureOther.Copy();
			procedureOther.Note="First. Added at the front desk.";
			Procedures.Update(procedureOther,procedureOtherOld);
			Fb2Db.Execute("UPDATE procnote SET EntryDateTime=DATE_ADD(EntryDateTime,INTERVAL 5 SECOND) WHERE ProcNum="+procedure.ProcNum
				+" AND ProcNoteNum="+ProcNotes.GetNewestForProc(procedure.ProcNum).ProcNoteNum);
			int rowsBefore=CountNoteRows(procedure.ProcNum);
			ProcNoteSaveResult result=ProcNoteEditing.Save(procedure.ProcNum,procNoteAtLoad,"First. Typed in the row.",_userod.UserNum,false);
			if(ProcNoteMerges.IsAutoMergeOn()) {
				Assert.Inconclusive("The seed uses the older automatic merge.");
			}
			Assert.AreEqual(ProcNoteSaveStatus.MergeNeeded,result.Status);
			Assert.AreEqual("First. Added at the front desk.",result.ProcNoteNewer!.Note);
			Assert.AreEqual(rowsBefore,CountNoteRows(procedure.ProcNum),"nothing written before the merge is resolved");
			//After the merge window, the row saves again with the newer note as its baseline.
			result=ProcNoteEditing.Save(procedure.ProcNum,result.ProcNoteNewer,"First. Added at the front desk. Typed in the row.",_userod.UserNum,false);
			Assert.AreEqual(ProcNoteSaveStatus.Saved,result.Status,result.Reason);
			Assert.AreEqual(rowsBefore+1,CountNoteRows(procedure.ProcNum));
		}

		[TestMethod]
		public void Save_LockedMeanwhile_Refused() {
			Procedure procedure=NewProcedure(ProcStat.C,"Completed note.");
			ProcNote procNoteAtLoad=ProcNotes.GetNewestForProc(procedure.ProcNum);
			Fb2Db.Execute("UPDATE procedurelog SET IsLocked=1 WHERE ProcNum="+procedure.ProcNum);
			ProcNoteSaveResult result=ProcNoteEditing.Save(procedure.ProcNum,procNoteAtLoad,"Completed note, changed.",_userod.UserNum,false);
			Assert.AreEqual(ProcNoteSaveStatus.Refused,result.Status);
			StringAssert.Contains(result.Reason,"Locked");
		}

		[TestMethod]
		public void Save_WithoutNotePermission_Refused() {
			Procedure procedure=NewProcedure(ProcStat.TP,"Note.");
			Userod userNoNote=Fb2Db.LogInWith(EnumPermType.Setup);
			ProcNoteSaveResult result=ProcNoteEditing.Save(procedure.ProcNum,ProcNotes.GetNewestForProc(procedure.ProcNum),"Note, changed.",userNoNote.UserNum,false);
			Assert.AreEqual(ProcNoteSaveStatus.Refused,result.Status);
		}

		[TestMethod]
		public void Save_AuditMode_Refused() {
			Procedure procedure=NewProcedure(ProcStat.TP,"Note.");
			ProcNoteSaveResult result=ProcNoteEditing.Save(procedure.ProcNum,ProcNotes.GetNewestForProc(procedure.ProcNum),"Note, changed.",_userod.UserNum,true);
			Assert.AreEqual(ProcNoteSaveStatus.Refused,result.Status);
		}

		[TestMethod]
		public void Save_DeletedProcedure() {
			ProcNoteSaveResult result=ProcNoteEditing.Save(987654321,null,"Note.",_userod.UserNum,false);
			Assert.AreEqual(ProcNoteSaveStatus.Deleted,result.Status);
		}

		[TestMethod]
		public void Sign_SignsUnsigned_SkipsSignedAndDraft() {
			Procedure procedureA=NewProcedure(ProcStat.C,"Exam complete.");
			Procedure procedureB=NewProcedure(ProcStat.C,"Prophy complete.");
			Procedure procedureC=NewProcedure(ProcStat.C,"Fluoride.");
			//B is signed already.
			List<ProcNoteSignResult> listFirst=ProcNoteEditing.Sign(new List<long> { procedureB.ProcNum },_userod,keyData => ("SIG"+keyData.Length,false),procNum => false);
			Assert.IsTrue(listFirst[0].IsSigned,listFirst[0].Reason);
			int rowsA=CountNoteRows(procedureA.ProcNum);
			string keyDataSigned="";
			List<ProcNoteSignResult> listResults=ProcNoteEditing.Sign(new List<long> { procedureA.ProcNum,procedureB.ProcNum,procedureC.ProcNum },_userod,
				keyData => { keyDataSigned=keyData; return ("SIGNED",false); },procNum => procNum==procedureC.ProcNum);
			Assert.IsTrue(listResults[0].IsSigned,listResults[0].Reason);
			Assert.IsFalse(listResults[1].IsSigned);
			StringAssert.Contains(listResults[1].Reason,"Already signed");
			Assert.IsFalse(listResults[2].IsSigned);
			StringAssert.Contains(listResults[2].Reason,"unsaved");
			Assert.AreEqual(rowsA+1,CountNoteRows(procedureA.ProcNum));
			ProcNote procNoteA=ProcNotes.GetNewestForProc(procedureA.ProcNum);
			Assert.AreEqual("Exam complete.",procNoteA.Note,"the text is unchanged");
			Assert.AreEqual("SIGNED",procNoteA.Signature);
			Assert.AreEqual(_userod.UserNum,procNoteA.UserNum);
			Assert.AreEqual("Exam complete."+_userod.UserNum,keyDataSigned,"Procedure Info's key data: the note and the signer");
		}
	}
}
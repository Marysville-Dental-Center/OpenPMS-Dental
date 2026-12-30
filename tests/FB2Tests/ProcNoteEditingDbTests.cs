// FB-2a step 2: ProcNoteEditing's save and sign on the scratch database (Fb2Db): one new procnote row per save and nothing else of the procedure
// changed, the merge check, the permission recheck, a deleted procedure, and Sign Note. Synthetic patients and notes only.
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

		///<summary>Many procedures with their notes, as one by itself: a note without a text can be signed.</summary>
		[TestMethod]
		public void GetManyProc_ANoteWithoutText_KeepsItsSignature() {
			Procedure procedure=NewProcedure(ProcStat.C,"");
			ProcNotes.Insert(new ProcNote { PatNum=procedure.PatNum,ProcNum=procedure.ProcNum,UserNum=_userod.UserNum,Note="",Signature="SIGNED",Signature2="" });
			Procedure procedureOfMany=Procedures.GetManyProc(new List<long> { procedure.ProcNum },includeNote:true)[0];
			Assert.AreEqual("SIGNED",procedureOfMany.Signature);
			Assert.AreEqual(_userod.UserNum,procedureOfMany.UserNum);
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

		///<summary>3.6: a completed exam and prophy under one group note, its text "Group visit note.", with a second signature by another user.</summary>
		private static Procedure NewGroupNoteCoSigned(long userNum2) {
			long codeNumGroup=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
			if(codeNumGroup==0) {
				Assert.Inconclusive("The scratch database has no group note code.");
			}
			Procedure procedureA=NewProcedure(ProcStat.C,"");
			Patient patient=Patients.GetPat(procedureA.PatNum);
			Procedure procedureB=ProcedureT.CreateProcedure(patient,"D1110",ProcStat.C,"",60);
			Procedure procedureGroup=new Procedure { PatNum=patient.PatNum,CodeNum=codeNumGroup,ProcStatus=ProcStat.EC,ProcDate=DateTime.Today,
				DateTP=DateTime.Today,DateEntryC=DateTime.Today,ProvNum=procedureA.ProvNum,ToothNum="",Surf="",ToothRange="" };
			procedureGroup.ProcNum=Procedures.Insert(procedureGroup);
			ProcGroupItems.Insert(new ProcGroupItem { GroupNum=procedureGroup.ProcNum,ProcNum=procedureA.ProcNum });
			ProcGroupItems.Insert(new ProcGroupItem { GroupNum=procedureGroup.ProcNum,ProcNum=procedureB.ProcNum });
			Procedure procedureOld=procedureGroup.Copy();
			procedureGroup.Note="Group visit note.";
			procedureGroup.UserNum=Security.CurUser.UserNum;
			procedureGroup.UserNum2=userNum2;
			procedureGroup.Signature2="COSIGNED";
			Procedures.Update(procedureGroup,procedureOld);
			return ProcNoteEditing.LoadProcedure(procedureGroup.ProcNum)!;
		}

		[TestMethod]
		public void GroupNote_SaveClearsTheSecondSignature() {
			_userod=Fb2Db.LogInWith(EnumPermType.ProcCompleteNote,EnumPermType.ProcCompleteEdit,EnumPermType.ProcExistingEdit,
				EnumPermType.GroupNoteEditSigned);
			Procedure procedureGroup=NewGroupNoteCoSigned(_userod.UserNum+1000);
			Assert.IsTrue(ProcNoteEditing.IsGroupNote(procedureGroup));
			Assert.AreEqual(2,ProcNoteEditing.GetGroupProcStats(procedureGroup.ProcNum).Count);
			CollectionAssert.Contains(ProcNoteEditing.GetOtherSignersCleared(procedureGroup,_userod.UserNum),_userod.UserNum+1000);
			ProcNoteSaveResult result=ProcNoteEditing.Save(procedureGroup.ProcNum,ProcNotes.GetNewestForProc(procedureGroup.ProcNum),
				"Group visit note.\r\nBoth teeth cleaned.",_userod.UserNum,false);
			Assert.AreEqual(ProcNoteSaveStatus.Saved,result.Status,result.Reason);
			ProcNote procNote=ProcNotes.GetNewestForProc(procedureGroup.ProcNum);
			Assert.AreEqual("Group visit note.\r\nBoth teeth cleaned.",procNote.Note);
			Assert.AreEqual("",procNote.Signature2??"","the co-signer's signature goes with the old text");
			Assert.AreEqual(0,procNote.UserNum2);
		}

		[TestMethod]
		public void GroupNote_SignsWithTheGroupKey_RefusesTheCoSigner() {
			_userod=Fb2Db.LogInWith(EnumPermType.ProcCompleteNote,EnumPermType.ProcCompleteEdit,EnumPermType.ProcExistingEdit,
				EnumPermType.GroupNoteEditSigned);
			Procedure procedureCoSignedByMe=NewGroupNoteCoSigned(_userod.UserNum);
			List<ProcNoteSignResult> listRefused=ProcNoteEditing.Sign(new List<long> { procedureCoSignedByMe.ProcNum },_userod,
				keyData => ("SIGNED",false),procNum => false);
			Assert.IsFalse(listRefused[0].IsSigned,"the co-signer may not sign the first signature too");
			Procedure procedureGroup=NewGroupNoteCoSigned(0);
			string keyExpected=GroupNotes.GetSignatureKey(procedureGroup,ProcGroupItems.GetForGroup(procedureGroup.ProcNum));
			string keyDataSigned="";
			List<ProcNoteSignResult> listResults=ProcNoteEditing.Sign(new List<long> { procedureGroup.ProcNum },_userod,
				keyData => { keyDataSigned=keyData; return ("SIGNED",false); },procNum => false);
			Assert.IsTrue(listResults[0].IsSigned,listResults[0].Reason);
			Assert.AreEqual(keyExpected,keyDataSigned,"the Group Note window's key");
		}

		[TestMethod]
		public void OtherSignersCleared_BothSignersButTheEditor() {
			Procedure procedureOld=new Procedure { UserNum=7,Signature="sig1",UserNum2=8,Signature2="sig2" };
			CollectionAssert.AreEquivalent(new List<long> { 7,8 },ProcNoteEditing.GetOtherSignersCleared(procedureOld,5));
			CollectionAssert.AreEquivalent(new List<long> { 8 },ProcNoteEditing.GetOtherSignersCleared(procedureOld,7));
			Procedure procedureUnsigned=new Procedure { UserNum=7,Signature="",UserNum2=0,Signature2="" };
			Assert.AreEqual(0,ProcNoteEditing.GetOtherSignersCleared(procedureUnsigned,5).Count);
		}
	}
}

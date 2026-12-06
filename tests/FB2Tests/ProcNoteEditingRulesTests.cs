// FB-2a step 2 (docs/specs/fb2-chart-notes-and-claims.md, sections 3.2, 3.4 and 8): ProcNoteEditing's rules, without a database or window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace FB2Tests {
	[TestClass]
	public class ProcNoteEditingRulesTests {
		///<summary>A user with ProcedureNoteFull on an unlocked treatment-planned procedure: editable. Each test changes one thing.</summary>
		private static ProcNoteEditRights Rights() {
			return new ProcNoteEditRights {
				ProcStatus=ProcStat.TP,
				HasNoteFull=true,
				HasNoteUser=true,
				UserNumCur=5,
				UserNumNote=5,
				IsSignatureBlank=true,
				HasCompletedNotePermission=true,
			};
		}

		[TestMethod]
		public void FullPermission_Editable() {
			ProcNoteEditCheck check=ProcNoteEditing.CanEdit(Rights());
			Assert.IsTrue(check.CanEdit);
			Assert.AreEqual("",check.Reason);
		}

		[TestMethod]
		public void AuditMode_ReadOnly() {
			ProcNoteEditRights rights=Rights();
			rights.IsAuditMode=true;
			Assert.AreEqual(ProcNoteEditState.AuditMode,ProcNoteEditing.CanEdit(rights).State);
		}

		[TestMethod]
		public void Deleted_NotTypedInPlace_EveryOtherStatusIs() {
			ProcNoteEditRights rights=Rights();
			rights.ProcStatus=ProcStat.D;
			Assert.AreEqual(ProcNoteEditState.Status,ProcNoteEditing.CanEdit(rights).State);
			foreach(ProcStat procStat in new[] { ProcStat.TP,ProcStat.C,ProcStat.EC,ProcStat.EO,ProcStat.R,ProcStat.Cn,ProcStat.TPi }) {
				Assert.IsTrue(ProcNoteEditing.IsStatusTypedInPlace(procStat),procStat.ToString());
			}
		}

		[TestMethod]
		public void Locked_ReadOnlyWithAppend() {
			ProcNoteEditRights rights=Rights();
			rights.ProcStatus=ProcStat.C;
			rights.IsLocked=true;
			ProcNoteEditCheck check=ProcNoteEditing.CanEdit(rights);
			Assert.AreEqual(ProcNoteEditState.Locked,check.State);
			Assert.IsTrue(check.CanAppend,"Append with the note permission");
			rights.HasNoteFull=false;
			rights.HasNoteUser=false;
			Assert.IsFalse(ProcNoteEditing.CanEdit(rights).CanAppend,"no Append without it");
		}

		[TestMethod]
		public void NoNotePermission_ReadOnly() {
			ProcNoteEditRights rights=Rights();
			rights.HasNoteFull=false;
			rights.HasNoteUser=false;
			ProcNoteEditCheck check=ProcNoteEditing.CanEdit(rights);
			Assert.AreEqual(ProcNoteEditState.NoNotePermission,check.State);
			StringAssert.Contains(check.Reason,"permission");
		}

		[TestMethod]
		public void NoteUserOnly_OwnOrUnsignedNote() {
			ProcNoteEditRights rights=Rights();
			rights.HasNoteFull=false;
			rights.UserNumNote=9;//another user's note
			rights.IsSignatureBlank=true;
			Assert.IsTrue(ProcNoteEditing.CanEdit(rights).CanEdit,"another user's unsigned note");
			rights.IsSignatureBlank=false;
			Assert.AreEqual(ProcNoteEditState.OtherUsersSignedNote,ProcNoteEditing.CanEdit(rights).State,"another user's signed note");
			rights.UserNumNote=5;
			Assert.IsTrue(ProcNoteEditing.CanEdit(rights).CanEdit,"one's own signed note");
		}

		[TestMethod]
		public void Completed_NeedsDatePermission() {
			ProcNoteEditRights rights=Rights();
			rights.ProcStatus=ProcStat.C;
			rights.HasCompletedNotePermission=false;
			Assert.AreEqual(ProcNoteEditState.CompletedNoteDate,ProcNoteEditing.CanEdit(rights).State);
			rights.HasCompletedNotePermission=true;
			Assert.IsTrue(ProcNoteEditing.CanEdit(rights).CanEdit);
		}

		[TestMethod]
		public void IsSaveNeeded_IgnoresLineBreakKind() {
			Assert.IsFalse(ProcNoteEditing.IsSaveNeeded("Line one\r\nLine two","Line one\nLine two"));
			Assert.IsFalse(ProcNoteEditing.IsSaveNeeded("",""));
			Assert.IsTrue(ProcNoteEditing.IsSaveNeeded("Line one","Line one."));
			Assert.IsTrue(ProcNoteEditing.IsSaveNeeded("","x"));
		}

		[TestMethod]
		public void NoteError_FiftyBlankLines() {
			Assert.AreEqual("",ProcNoteEditing.GetNoteError("Short note.\r\n\r\nEnd."));
			string fifty=string.Concat(System.Linq.Enumerable.Repeat("\n",50));
			Assert.AreNotEqual("",ProcNoteEditing.GetNoteError("Top"+fifty+"bottom"),"\\n breaks count as well");
		}

		[TestMethod]
		public void ApplyDraft_SetsNoteUserAndClearsSignature() {
			Procedure procedureOld=new Procedure { ProcNum=0,Note="Old",UserNum=9,Signature="abc",SigIsTopaz=true };
			Procedure procedure=procedureOld.Copy();
			ProcNoteEditing.ApplyDraft(procedure,procedureOld,"New\nnote",5);
			Assert.AreEqual("New\r\nnote",procedure.Note);
			Assert.AreEqual(5,procedure.UserNum);
			Assert.AreEqual("",procedure.Signature);
			Assert.IsFalse(procedure.SigIsTopaz);
		}

		[TestMethod]
		public void OtherUsersSignatureCleared() {
			Assert.IsTrue(ProcNoteEditing.IsOtherUsersSignatureCleared(new Procedure { UserNum=9,Signature="abc" },5));
			Assert.IsFalse(ProcNoteEditing.IsOtherUsersSignatureCleared(new Procedure { UserNum=5,Signature="abc" },5),"one's own");
			Assert.IsFalse(ProcNoteEditing.IsOtherUsersSignatureCleared(new Procedure { UserNum=9,Signature="" },5),"unsigned");
		}

		[TestMethod]
		public void SignRefusal_EachReason() {
			ProcNoteEditCheck editable=ProcNoteEditing.CanEdit(Rights());
			Assert.AreEqual("",ProcNoteEditing.GetSignRefusal(editable,true,"Exam done.",false,false,true));
			StringAssert.Contains(ProcNoteEditing.GetSignRefusal(editable,false,"Exam done.",false,false,true),"providers");
			StringAssert.Contains(ProcNoteEditing.GetSignRefusal(editable,true,"Exam done.",false,true,true),"unsaved");
			StringAssert.Contains(ProcNoteEditing.GetSignRefusal(editable,true,"Exam done.",true,false,true),"Already signed");
			StringAssert.Contains(ProcNoteEditing.GetSignRefusal(editable,true,"  ",false,false,true),"empty");
			string withPrompt="Shade: [Prompt:\"Shade\"]";
			StringAssert.Contains(ProcNoteEditing.GetSignRefusal(editable,true,withPrompt,false,false,true),"prompts");
			Assert.AreEqual("",ProcNoteEditing.GetSignRefusal(editable,true,withPrompt,false,false,false),"prompts allowed when the preference is off");
			ProcNoteEditRights locked=Rights();
			locked.ProcStatus=ProcStat.C;
			locked.IsLocked=true;
			StringAssert.Contains(ProcNoteEditing.GetSignRefusal(ProcNoteEditing.CanEdit(locked),true,"Exam done.",false,false,true),"Locked");
		}
	}
}
// FB-2a, design 3.6 (docs/specs/fb2-chart-notes-and-claims.md): a group note typed in its row of Progress Notes follows the Group Note window's
// rules: its procedures' note permission, a signed note only by its signer(s) or with Group Note Edit Signed, both signatures cleared by an edit,
// both signers asked about and alerted; the Signed column "Unsigned" or the signers' names. No database or window. Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Drawing;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace FB2Tests {
	[TestClass]
	public class GroupNoteInRowTests {
		///<summary>An unsigned, unlocked group note the user may edit (user 5). Each test changes one thing.</summary>
		private static ProcNoteEditRights GroupRights() {
			return new ProcNoteEditRights {
				IsGroupNote=true,
				ProcStatus=ProcStat.EC,
				UserNumCur=5,
				UserNumNote=5,
				IsSignatureBlank=true,
				HasCompletedNotePermission=true,
			};
		}

		[TestMethod]
		public void GroupNote_Editable_WithoutTheProcedureNotePermissions() {
			//The Group Note window does not check Procedure Note (full or user): its own rules only.
			ProcNoteEditCheck check=ProcNoteEditing.CanEdit(GroupRights());
			Assert.IsTrue(check.CanEdit,check.Reason);
		}

		[TestMethod]
		public void GroupNote_SignedByAnother_NeedsGroupNoteEditSigned() {
			ProcNoteEditRights rights=GroupRights();
			rights.UserNumNote=7;
			rights.IsSignatureBlank=false;
			Assert.AreEqual(ProcNoteEditState.OtherUsersSignedNote,ProcNoteEditing.CanEdit(rights).State);
			rights.HasGroupNoteEditSigned=true;
			Assert.IsTrue(ProcNoteEditing.CanEdit(rights).CanEdit);
		}

		[TestMethod]
		public void GroupNote_CoSignedByAnother_NeedsGroupNoteEditSigned() {
			ProcNoteEditRights rights=GroupRights();
			rights.UserNumNote2=8;
			rights.IsSignature2Blank=false;
			Assert.AreEqual(ProcNoteEditState.OtherUsersSignedNote,ProcNoteEditing.CanEdit(rights).State);
		}

		[TestMethod]
		public void GroupNote_WithoutItsProceduresNotePermission_Refused() {
			ProcNoteEditRights rights=GroupRights();
			rights.HasCompletedNotePermission=false;
			Assert.AreEqual(ProcNoteEditState.CompletedNoteDate,ProcNoteEditing.CanEdit(rights).State);
		}

		[TestMethod]
		public void GroupNote_Locked_AppendWhenTheNoteMayBeEdited() {
			ProcNoteEditRights rights=GroupRights();
			rights.IsLocked=true;
			ProcNoteEditCheck check=ProcNoteEditing.CanEdit(rights);
			Assert.AreEqual(ProcNoteEditState.Locked,check.State);
			Assert.IsTrue(check.CanAppend);
			rights.HasCompletedNotePermission=false;
			Assert.IsFalse(ProcNoteEditing.CanEdit(rights).CanAppend);
		}

		[TestMethod]
		public void GroupNote_AuditModeAndInvalidated_ReadOnly() {
			ProcNoteEditRights rights=GroupRights();
			rights.IsAuditMode=true;
			Assert.AreEqual(ProcNoteEditState.AuditMode,ProcNoteEditing.CanEdit(rights).State);
			rights=GroupRights();
			rights.ProcStatus=ProcStat.D;
			Assert.AreEqual(ProcNoteEditState.Status,ProcNoteEditing.CanEdit(rights).State);
		}

		[TestMethod]
		public void SignedColumn_UnsignedOrTheSigners() {
			Assert.AreEqual("Unsigned",ProcNoteEditing.GetSignedColumnText("","Alex"));
			Assert.AreEqual("Alex",ProcNoteEditing.GetSignedColumnText("Signed","Alex"));
			Assert.AreEqual("Alex, Riley",ProcNoteEditing.GetSignedColumnText("Signed: Alex, Riley","Alex"));
		}

		///<summary>The width is of 96 dpi and the grid scales it, so what it is measured on, which has the screen's resolution, makes no difference.</summary>
		[TestMethod]
		public void SignedColumnWidth_IsTheSameOnEveryScreen() {
			MethodInfo methodInfo=typeof(OpenPmsDental.ControlChart).GetMethod("NoteRow_GetSignedColumnWidth",BindingFlags.Static|BindingFlags.NonPublic,null,new[] { typeof(int),typeof(Bitmap) },null)!;
			int[] arrayWidths=new[] { 96,120,144,192 }.Select(dpi => {
				using Bitmap bitmap=new Bitmap(1,1);
				bitmap.SetResolution(dpi,dpi);
				return (int)methodInfo.Invoke(null,new object[] { 10,bitmap })!;
			}).ToArray();
			Assert.IsTrue(arrayWidths[0]>40,"\"Unsigned\" is measured: "+arrayWidths[0]);
			Assert.AreEqual(1,arrayWidths.Distinct().Count(),string.Join(", ",arrayWidths));
		}
	}
}

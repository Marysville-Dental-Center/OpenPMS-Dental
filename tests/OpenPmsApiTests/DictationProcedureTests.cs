// SCRIBE-1 (docs/specs/scribe-1-dictation.md, section 4; owner, 2026-12-21): Dictate in Edit Procedure. While the procedure's own note takes no text, the
// group note of its visit opens over the window and the dictation starts there: which note, when one is made, what is said when nothing starts, the
// press that a held key or button becomes, and the worn Note button. The host with fakes; the database's part is in DictationNoteWindowTests.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api.Speech;
using Tone=OpenPmsDentalBusiness.Api.Speech.DictationTone;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DictationProcedureTests {
		private const long ProcNum=500;

		///<summary>Edit Procedure, whose note is read only; a group note that opens.</summary>
		private static FakeNotePlace MakePlace(DictationHostRig rig,Form form,bool isNew=false) {
			FakeNotePlace place=new FakeNotePlace(null) { Window=form,Procedure=new DictationProcedure(DictationRig.PatNum,ProcNum,isNew) };
			rig.Host.AddPlace(place);
			rig.Records.NoteOfProcedure=DictationNoteChoice.Of(DictationHostRig.GroupNote());
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			return place;
		}

		[TestMethod]
		public void Dictate_OpensTheVisitsGroupNoteOverTheWindow_AndRecordsIntoIt() {
			using DictationHostRig rig=new DictationHostRig();
			using Form form=new Form();
			rig.Host.Start();
			FakeNotePlace place=MakePlace(rig,form);
			rig.Host.Dictate(place);
			CollectionAssert.AreEqual(new[] { "note GroupNote 345" },rig.Desk.ListOpened,"The Chart is not touched: the user comes back to Edit Procedure.");
			Assert.AreSame(form,rig.Desk.FormOwnerOfNote);
			Assert.AreEqual(1,rig.Desk.CountPrepared,"A note typed in its row is saved first.");
			Assert.IsTrue(rig.Host.IsRecordingFor(rig.Desk.PlaceOpened!));
			Assert.IsFalse(rig.Host.IsRecordingFor(place));
			Assert.AreEqual(DictationRig.ProcNum,rig.Desk.Window.Flow.Target.ProcNum);
			Assert.IsTrue(rig.Host.CanClose(place,isSaving:true),"Edit Procedure is not held up by it.");
			rig.Host.Dictate(rig.Desk.PlaceOpened!);
			long jobNum=rig.Transcribe("Composite placed.");
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddToNote("Composite placed."));
			CollectionAssert.AreEqual(new[] { jobNum },rig.Desk.PlaceOpened!.ListInserted);
			Assert.AreEqual(0,place.ListInserted.Count);
		}

		[TestMethod]
		public void SignedNote_OpensInItsWindow_LockedInAppendNote() {
			foreach(DictationOpenAs dictationOpenAs in new[] { DictationOpenAs.GroupNote,DictationOpenAs.AppendNote }) {
				using DictationHostRig rig=new DictationHostRig();
				using Form form=new Form();
				rig.Host.Start();
				FakeNotePlace place=MakePlace(rig,form);
				rig.Records.OpenAs=dictationOpenAs;//as DictationRecords says it of a signed and of a locked note
				rig.Host.Dictate(place);
				Assert.AreEqual("note "+dictationOpenAs+" 345",rig.Desk.ListOpened.Single());
				Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
			}
		}

		[TestMethod]
		public void NoGroupNoteYet_OneIsMade() {
			using DictationHostRig rig=new DictationHostRig();
			using Form form=new Form();
			rig.Host.Start();
			FakeNotePlace place=MakePlace(rig,form);
			rig.Records.NoteOfProcedure=DictationNoteChoice.Make();
			rig.Host.Dictate(place);
			CollectionAssert.AreEqual(new[] { "new note for 500" },rig.Desk.ListOpened);
			Assert.AreSame(form,rig.Desk.FormOwnerOfNote);
			Assert.AreEqual(888,rig.Desk.Window.Flow.Target.ProcNum,"The new note's own number: its dictation is found again.");
		}

		[TestMethod]
		public void OwnNoteThatCanBeTypedIn_IsDictatedInto() {
			using DictationHostRig rig=new DictationHostRig();
			using Form form=new Form();
			rig.Host.Start();
			FakeNotePlace place=MakePlace(rig,form);
			place.Target=new DictationTarget(DictationPlaceKind.ProcedureNote,DictationRig.PatNum,ProcNum);
			rig.Host.Dictate(place);
			Assert.AreEqual(0,rig.Desk.ListOpened.Count);
			Assert.AreEqual(0,rig.Records.CountNoteOfProcedure);
			Assert.IsTrue(rig.Host.IsRecordingFor(place));
		}

		[TestMethod]
		public void NothingStarts_AndItSaysWhy() {
			using DictationHostRig rig=new DictationHostRig();
			using Form form=new Form();
			rig.Host.Start();
			rig.Host.Dictate(MakePlace(rig,form,isNew:true));
			Assert.AreEqual(DictationVisitNote.TextSaveFirst,rig.Desk.ListMessages.Last());
			Assert.AreEqual(0,rig.Records.CountNoteOfProcedure);
			FakeNotePlace place=MakePlace(rig,form);
			rig.Records.NoteOfProcedure=DictationNoteChoice.Refused(DictationVisitNote.TextMoreThanOne);
			rig.Host.Dictate(place);
			Assert.AreEqual(DictationVisitNote.TextMoreThanOne,rig.Desk.ListMessages.Last());
			rig.Records.NoteOfProcedure=DictationNoteChoice.Of(DictationHostRig.GroupNote());
			rig.Desk.ProblemNote=DictationTexts.NoteHasDraft;
			rig.Host.Dictate(place);
			Assert.AreEqual(DictationTexts.NoteHasDraft,rig.Desk.ListMessages.Last());
			rig.Desk.ProblemNote="";
			rig.Desk.PlaceOpened=null;
			rig.Host.Dictate(place);
			Assert.AreEqual(DictationVisitNote.TextNotOpened,rig.Desk.ListMessages.Last());
			Assert.AreEqual(4,rig.Desk.ListMessages.Count);
			Assert.AreEqual(0,rig.Rig.ListRecorders.Count);
			Assert.AreEqual(0,rig.Desk.ListWindows.Count);
		}

		///<summary>Opening another window breaks a hold: from Edit Procedure Dictate is pressed to start and pressed again, in the note, to stop.</summary>
		[TestMethod]
		public void HoldToTalk_BecomesAPress_FromHere() {
			using DictationHostRig rig=new DictationHostRig { IsHoldToTalk=true };
			using Form form=new Form();
			rig.Computer.ShortcutKey="F9";
			rig.Host.Start();
			FakeNotePlace place=MakePlace(rig,form);
			bool isDown=true;
			using DictationHold dictationHold=new DictationHold(rig.Host,place,x => isDown);
			dictationHold.MouseDown();
			Assert.AreEqual(0,rig.Desk.ListOpened.Count,"The button's click opens the note, not its press.");
			isDown=false;
			dictationHold.Click();
			Assert.IsTrue(rig.Host.IsRecordingFor(rig.Desk.PlaceOpened!));
			dictationHold.CheckReleased();
			Assert.IsTrue(rig.Host.IsRecordingFor(rig.Desk.PlaceOpened!),"Letting go ends nothing.");
			rig.Host.Dictate(rig.Desk.PlaceOpened!);
			Assert.AreEqual(DictationFlowState.Waiting,rig.Desk.Window.Flow.State);
			//The key: Windows repeats it to the window that opens while it is still down.
			isDown=true;
			dictationHold.KeyDown(Keys.F9);
			FakeNotePlace placeNote=rig.Desk.PlaceOpened!;
			using DictationHold dictationHoldNote=new DictationHold(rig.Host,placeNote,x => isDown);
			dictationHoldNote.IgnoreKeyStillDown();
			for(int i=0;i<3;i++) {
				dictationHoldNote.KeyDown(Keys.F9);
				dictationHoldNote.CheckReleased();
				dictationHold.CheckReleased();
			}
			Assert.IsTrue(rig.Host.IsRecordingFor(placeNote));
			isDown=false;
			dictationHoldNote.CheckReleased();
			dictationHold.CheckReleased();
			Assert.IsTrue(rig.Host.IsRecordingFor(placeNote),"Letting go ends nothing.");
			isDown=true;
			dictationHoldNote.KeyDown(Keys.F9);
			Assert.AreEqual(DictationFlowState.Waiting,rig.Desk.Window.Flow.State,"Pressed again: stopped and sent.");
			Assert.AreEqual(0,rig.Desk.ListMessages.Count);
		}

		[TestMethod]
		public void WornNoteButton_DoesTheSame_WhileEditProcedureIsInFront() {
			using DictationHostRig rig=new DictationHostRig();
			using Form form=new Form();
			rig.WearDevices();
			rig.Records.VisitNote=DictationHostRig.GroupNote(999);
			rig.Host.Start();
			MakePlace(rig,form);
			rig.Desk.FormBlocking=form;
			rig.Desk.TitleBlocking="\"Procedure Info\"";
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual("note GroupNote 345",rig.Desk.ListOpened.Single(),"The procedure's visit, not today's note of the patient selected.");
			Assert.AreEqual(3,rig.Desk.Window.Flow.ProvNum,"Who wears it speaks.");
			CollectionAssert.AreEqual(new[] { Tone.Started },rig.ListTones);
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(DictationFlowState.Waiting,rig.Desk.Window.Flow.State);
			rig.ListTones.Clear();
			rig.Records.NoteOfProcedure=DictationNoteChoice.Make();
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual("new note for 500",rig.Desk.ListOpened.Last());
			rig.Press(DictationHostRig.ButtonNote);
			rig.ListTones.Clear();
			rig.Records.NoteOfProcedure=DictationNoteChoice.Refused(DictationVisitNote.TextMoreThanOne);
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(DictationVisitNote.TextMoreThanOne,rig.Desk.Window.Flow.StatusText);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			Assert.AreEqual(2,rig.Rig.ListRecorders.Count);
		}

		///<summary>An Edit Procedure window beside the program can be of another day than the Chart in use: it counts while it has the keyboard.</summary>
		[TestMethod]
		public void WornNoteButton_EditProcedureBesideTheProgram_CountsWhileItIsUsed() {
			using DictationHostRig rig=new DictationHostRig();
			using Form form=new Form();
			rig.WearDevices();
			rig.Records.VisitNote=DictationHostRig.GroupNote(999);
			rig.Host.Start();
			MakePlace(rig,form);
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual("note GroupNote 999",rig.Desk.ListOpened.Single(),"Today's note, as with no window open.");
			rig.Press(DictationHostRig.ButtonNote);
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Desk.FormActive=form;
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual("note GroupNote 345",rig.Desk.ListOpened.Last());
		}
	}
}

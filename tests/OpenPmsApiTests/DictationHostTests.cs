// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 2, 4, 5 and 7): the rules of dictation's host without a window: whether Dictate and Dictations are
// there, one dictation at a time, the text into its own note and no other, the accept of a saved note, recordings never sent, My dictations, the worn
// microphone's buttons and tones, log off, and nothing of the patient or the text in the log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using Tone=OpenPmsDentalBusiness.Api.Speech.DictationTone;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DictationHostTests {
		private const string TextDictated="Prepared number three, two surfaces, composite placed.";

		#region Whether it is there
		[TestMethod]
		public void Shown_FromTheSignInsAnswer_AndKeptForTheSignIn() {
			using DictationHostRig rig=new DictationHostRig();
			Assert.IsFalse(rig.Host.IsShown);
			rig.Rig.IsHeld=true;
			rig.Host.Start();
			Assert.IsFalse(rig.Host.IsShown,"Nothing is shown before the answer.");
			Assert.AreEqual("",rig.Desk.Toolbar);
			rig.Rig.IsHeld=false;
			rig.Rig.RunBackground();
			Assert.IsTrue(rig.Host.IsShown);
			Assert.AreEqual("Dictations",rig.Desk.Toolbar);
			Assert.AreEqual("",rig.Host.UnavailableText);
			rig.Setup=SpeechSetup.ForTests(rig.Rig.MakeFolder(),isAnswering:false);
			rig.Host.ReadSetupAgain();
			Assert.IsTrue(rig.Host.IsShown,"It stays while the API does not answer (U8).");
			Assert.AreEqual(SpeechEntry.TextNotAnswering,rig.Host.UnavailableText);
			rig.Setup=SpeechSetup.FromValues(new SystemCapabilities(),new System.Text.Json.Nodes.JsonObject());
			rig.Host.ReadSetupAgain();
			Assert.IsTrue(rig.Host.IsShown,"Turned off while staff work: nothing disappears before the next sign-in.");
			Assert.AreEqual(SpeechEntry.TextTurnedOff,rig.Host.UnavailableText);
			rig.Host.Stop();
			Assert.IsFalse(rig.Host.IsShown);
			Assert.AreEqual("",rig.Desk.Toolbar);
		}

		[TestMethod]
		public void TurnedOff_NothingIsShown_AndNoButtonIsListenedTo() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Setup=SpeechSetup.FromValues(new SystemCapabilities(),new System.Text.Json.Nodes.JsonObject());
			rig.Host.Start();
			Assert.IsFalse(rig.Host.IsShown);
			Assert.AreEqual(0,rig.Buttons.DeviceKeys!.Count);
			rig.Setup=SpeechSetup.ForTests(rig.Rig.MakeFolder());
			rig.Host.Tick();
			Assert.IsTrue(rig.Host.IsShown,"Turned on in Setup: it is there within the minute, or at once with ReadSetupAgain.");
			CollectionAssert.AreEqual(new[] { DictationHostRig.KeyButtons },rig.Buttons.DeviceKeys!.ToArray());
		}

		[TestMethod]
		public void AnswerOfAnEarlierSignIn_IsDropped() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Rig.IsHeld=true;
			rig.Host.Start();
			rig.Host.Stop();
			rig.Rig.RunBackground();
			Assert.IsFalse(rig.Host.IsShown);
		}
		#endregion Whether it is there

		#region One dictation, into its own note
		[TestMethod]
		public void Dictate_StopsWithTheSamePress_AndItsTextGoesIntoTheNote() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.AddPlace(place);
			rig.Host.Dictate(place);
			FakeDictationWindow window=rig.Desk.Window;
			Assert.AreEqual("Jane Sample",window.Options.PatientName);
			Assert.AreEqual("Group note, 12/21/2026",window.Options.Where);
			Assert.AreEqual(DictationFlowState.Recording,window.Flow.State);
			Assert.AreEqual(4,window.Flow.ProvNum,"A desk microphone nobody is assigned to: the appointment's provider speaks.");
			Assert.IsTrue(rig.Host.IsRecordingFor(place));
			Assert.AreEqual(0,rig.ListTones.Count,"No tone for a dictation started on the screen.");
			rig.Host.Dictate(place);
			Assert.AreEqual(DictationFlowState.Waiting,window.Flow.State);
			long jobNum=rig.Transcribe(TextDictated);
			Assert.AreEqual("",window.Options.FuncAddToNote(TextDictated));
			CollectionAssert.AreEqual(new[] { jobNum },place.ListInserted);
			Assert.IsTrue(window.IsClosed);
			Assert.AreEqual("Ready",rig.Rig.Fake.Get(jobNum).State,"Not accepted before the note is saved.");
			rig.Host.NoteSaved(new[] { jobNum });
			Assert.AreEqual("Accepted",rig.Rig.Fake.Get(jobNum).State);
			Assert.AreEqual("Dictations",rig.Desk.Toolbar);
			Assert.AreEqual(0,rig.Rig.GetOutboxFiles().Length);
		}

		[TestMethod]
		public void NoteClosedMeanwhile_TheTextOpensTheNoteAgain_NeverGoesIntoAnother() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.AddPlace(place);
			rig.Host.Dictate(place);
			rig.Host.Dictate(place);
			long jobNum=rig.Transcribe(TextDictated);
			place.Target=DictationHostRig.GroupNote(999);//the row's box holds another note by now
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddToNote(TextDictated));
			Assert.AreEqual(0,place.ListInserted.Count,"Not into the other note.");
			CollectionAssert.AreEqual(new[] { "chart 12","note GroupNote 345" },rig.Desk.ListOpened);
			CollectionAssert.AreEqual(new[] { jobNum },rig.Desk.PlaceOpened.ListInserted);
		}

		[TestMethod]
		public void NoteThatNoLongerOpens_KeepsTheDictation_AndSaysSo() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.Dictate(place);
			rig.Host.Dictate(place);
			long jobNum=rig.Transcribe(TextDictated);
			place.Target=null;
			rig.Records.OpenAs=DictationOpenAs.ChartAndCopyText;
			Assert.AreEqual(DictationTexts.NoRecord,rig.Desk.Window.Options.FuncAddToNote(TextDictated));
			Assert.IsFalse(rig.Desk.Window.IsClosed);
			rig.Records.OpenAs=DictationOpenAs.GroupNote;
			rig.Desk.FormBlocking=new Form();
			rig.Desk.TitleBlocking="\"Edit Appointment\"";
			Assert.AreEqual("Finish \"Edit Appointment\" first.",rig.Desk.Window.Options.FuncAddToNote(TextDictated));
			rig.Desk.FormBlocking.Dispose();
			Assert.AreEqual("Ready",rig.Rig.Fake.Get(jobNum).State);
		}

		[TestMethod]
		public void AnotherDictation_WaitsForOneThatRecords_AndPutsAwayOneThatIsReady() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			FakeNotePlace placeOther=new FakeNotePlace(DictationHostRig.GroupNote(777));
			rig.Host.Dictate(place);
			rig.Host.Dictate(placeOther);
			Assert.AreEqual(DictationTexts.FinishFirst,rig.Desk.ListMessages.Single());
			Assert.AreEqual(1,rig.Desk.ListWindows.Count);
			Assert.AreEqual(1,rig.Desk.Window.CountForward);
			rig.Host.Dictate(place);
			long jobNum=rig.Transcribe(TextDictated);
			rig.Desk.Window.HasCorrectedText=true;
			rig.Host.Dictate(placeOther);
			Assert.AreEqual(DictationTexts.AddFirst,rig.Desk.ListMessages.Last(),"A correction is not thrown away without a word.");
			rig.Desk.Window.HasCorrectedText=false;
			rig.Host.Dictate(placeOther);
			Assert.AreEqual(2,rig.Desk.ListWindows.Count);
			Assert.IsTrue(rig.Desk.ListWindows[0].IsClosed);
			Assert.AreEqual("Ready",rig.Rig.Fake.Get(jobNum).State,"It is in My dictations.");
		}

		[TestMethod]
		public void NoteWindow_StaysWhileItsDictationRecords_AndTheWindowAsks() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			Assert.IsTrue(rig.Host.CanClose(place,isSaving:true));
			rig.Host.Dictate(place);
			Assert.IsFalse(rig.Host.CanClose(place,isSaving:true));
			Assert.IsFalse(rig.Host.CanClose(place,isSaving:false));
			Assert.AreEqual(2,rig.Desk.Window.CountAsked);
			Assert.IsTrue(rig.Host.CanClose(new FakeNotePlace(DictationHostRig.GroupNote(777)),isSaving:true),"Another window's Save is not held up.");
			rig.Desk.Window.Flow.StopAndSend();
			Assert.IsTrue(rig.Host.CanClose(place,isSaving:true),"A dictation being transcribed holds nothing up.");
			rig.Transcribe(TextDictated);
			Assert.IsFalse(rig.Host.CanClose(place,isSaving:true),"The text is there and not in the note: it would be saved without it.");
			Assert.AreEqual(DictationTexts.NotInNote,rig.Desk.Window.NoticeShown);
			Assert.IsTrue(rig.Host.CanClose(place,isSaving:false),"Cancel leaves the dictation in My dictations.");
			rig.Desk.Window.HasCorrectedText=true;
			Assert.IsFalse(rig.Host.CanClose(place,isSaving:false),"Not with corrections in it.");
			rig.Desk.Window.HasCorrectedText=false;
			rig.Host.PlaceClosed(place);
			Assert.IsTrue(rig.Desk.Window.IsClosed,"Its window goes with the note's.");
			Assert.AreEqual(1,rig.Rig.Fake.ListJobs.Count);
		}

		[TestMethod]
		public void NoteWindowClosedByForce_KeepsTheRecordingOnThisComputer() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.Dictate(place);
			rig.Host.KeepRecording();
			Assert.IsTrue(rig.Desk.Window.IsClosed);
			Assert.AreEqual(1,rig.Rig.MakeOutbox().GetUnsent().Count);
			Assert.AreEqual(0,rig.Rig.Fake.ListJobs.Count);
		}

		[TestMethod]
		public void AcceptThatFails_IsTriedEachMinute() {
			using DictationHostRig rig=new DictationHostRig();
			SpeechJob speechJob=rig.Rig.Fake.Add(DictationRig.UserNum,"Ready",x => x.Transcript=TextDictated);
			rig.Host.Start();
			Assert.AreEqual("Dictations (1)",rig.Desk.Toolbar);
			rig.Rig.Fake.HashSetDown.Add("accept");
			rig.Host.NoteSaved(new[] { speechJob.JobNum });
			Assert.AreEqual("Dictations",rig.Desk.Toolbar,"Its text is in a note: it is no longer waiting for staff.");
			Assert.AreEqual("Ready",rig.Rig.Fake.Get(speechJob.JobNum).State);
			Assert.AreEqual(1,rig.Rig.GetOutboxFiles().Length);
			rig.Rig.Fake.HashSetDown.Clear();
			rig.Host.Tick();
			Assert.AreEqual("Accepted",rig.Rig.Fake.Get(speechJob.JobNum).State);
			Assert.AreEqual(0,rig.Rig.GetOutboxFiles().Length);
		}
		#endregion One dictation, into its own note

		#region Press or hold
		[TestMethod]
		public void PressToStartAndStop_AKeyKeptDownIsOnePress() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Computer.ShortcutKey="Ctrl+Shift+D";
			rig.Host.Start();
			Assert.AreEqual(Keys.Control|Keys.Shift|Keys.D,rig.Host.KeyDictate);
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			bool isDown=true;
			using DictationHold dictationHold=new DictationHold(rig.Host,place,x => isDown);
			for(int i=0;i<5;i++) {
				dictationHold.KeyDown(Keys.D);//Windows repeats it
				dictationHold.CheckReleased();
			}
			Assert.IsTrue(rig.Host.IsRecordingFor(place));
			isDown=false;
			dictationHold.CheckReleased();
			Assert.IsTrue(rig.Host.IsRecordingFor(place),"Letting go ends nothing.");
			isDown=true;
			dictationHold.KeyDown(Keys.D);
			Assert.AreEqual(DictationFlowState.Waiting,rig.Desk.Window.Flow.State);
			dictationHold.MouseDown();
			Assert.AreEqual(1,rig.Desk.ListWindows.Count,"The button's click starts, not its press.");
			dictationHold.Click();
			Assert.AreEqual(2,rig.Desk.ListWindows.Count);
		}

		[TestMethod]
		public void HoldToTalk_RecordsWhileTheButtonOrKeyIsDown() {
			using DictationHostRig rig=new DictationHostRig { IsHoldToTalk=true };
			rig.Host.Start();
			Assert.IsTrue(rig.Host.IsHoldToTalk);
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			bool isDown=true;
			using DictationHold dictationHold=new DictationHold(rig.Host,place,x => isDown);
			dictationHold.MouseDown();
			Assert.IsTrue(rig.Host.IsRecordingFor(place));
			dictationHold.CheckReleased();
			Assert.IsTrue(rig.Host.IsRecordingFor(place));
			isDown=false;
			dictationHold.CheckReleased();
			dictationHold.Click();//the mouse button came up on Dictate
			Assert.AreEqual(DictationFlowState.Waiting,rig.Desk.Window.Flow.State);
			Assert.AreEqual(1,rig.Desk.ListWindows.Count,"The click that ends it starts no other.");
			isDown=true;
			dictationHold.KeyDown(Keys.F13);
			dictationHold.KeyDown(Keys.F13);
			Assert.IsTrue(rig.Host.IsRecordingFor(place));
			isDown=false;
			dictationHold.CheckReleased();
			Assert.AreEqual(DictationFlowState.Waiting,rig.Desk.Window.Flow.State);
			Assert.AreEqual(2,rig.Rig.Fake.ListJobs.Count);
		}

		[TestMethod]
		public void HoldToTalk_LetGoBeforeTheMicrophoneIsOpen_RecordsNothing() {
			using DictationHostRig rig=new DictationHostRig { IsHoldToTalk=true };
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Rig.IsHeld=true;
			using DictationHold dictationHold=new DictationHold(rig.Host,place,x => false);
			dictationHold.MouseDown();
			dictationHold.CheckReleased();
			Assert.IsTrue(rig.Desk.Window.IsClosed);
			rig.Rig.IsHeld=false;
			rig.Rig.RunBackground();
			Assert.AreEqual(0,rig.Rig.Fake.ListJobs.Count);
			Assert.AreEqual(0,rig.Rig.GetOutboxFiles().Length);
		}
		#endregion Press or hold

		#region Recordings never sent, My dictations
		[TestMethod]
		public void RecordingNeverSent_IsOfferedAtTheStart_AndCountedUntilItIsSent() {
			using DictationHostRig rig=new DictationHostRig();
			using(DictationClaim dictationClaim=rig.Rig.MakeOutbox().Begin(DictationHostRig.GroupNote(),3)) {
				File.WriteAllBytes(dictationClaim.PathWav,FakeDictationRecorder.MakeWav(2,isFinished:false));//the program ended while it recorded
			}
			rig.Host.Start();
			Assert.AreEqual("Dictations (1)",rig.Desk.Toolbar);
			FakeDictationWindow window=rig.Desk.Window;
			Assert.AreEqual(DictationTexts.NotSent,window.Flow.StatusText);
			window.Flow.Close();
			Assert.AreEqual(1,rig.Desk.ListWindows.Count,"Offered once in a sign-in.");
			Assert.AreEqual("Dictations (1)",rig.Desk.Toolbar);
			rig.Host.ShowMyDictations();
			MyDictationRow myDictationRow=rig.Desk.MyDictations!.FuncRows(0).Single();
			Assert.AreEqual(DictationTexts.StateNotSent,myDictationRow.State);
			Assert.IsTrue(myDictationRow.CanRetry && myDictationRow.CanThrowAway && !myDictationRow.CanCopyText);
			rig.Desk.MyDictations.ActionOpen(myDictationRow);
			rig.Desk.Window.Flow.Retry();
			Assert.AreEqual(1,rig.Rig.Fake.ListJobs.Count);
			Assert.AreEqual(DictationFlowState.Waiting,rig.Desk.Window.Flow.State);
		}

		[TestMethod]
		public void RecordingNeverSent_ThrownAwayInTheList() {
			using DictationHostRig rig=new DictationHostRig();
			using(DictationClaim dictationClaim=rig.Rig.MakeOutbox().Begin(DictationHostRig.GroupNote(),3)) {
				File.WriteAllBytes(dictationClaim.PathWav,FakeDictationRecorder.MakeWav(2));
			}
			rig.Host.Start();
			rig.Desk.Window.Flow.Close();
			rig.Host.ShowMyDictations();
			MyDictationRow myDictationRow=rig.Desk.MyDictations!.FuncRows(0).Single();
			rig.Desk.MyDictations.ActionOpen(myDictationRow);
			string problem="";
			rig.Desk.MyDictations.ActionThrowAway(myDictationRow,x => problem=x);
			Assert.AreEqual(DictationTexts.InUse,problem,"The window on it holds it.");
			rig.Desk.Window.Flow.Close();
			rig.Desk.MyDictations.ActionThrowAway(myDictationRow,x => problem=x);
			Assert.AreEqual("",problem);
			Assert.AreEqual(0,rig.Rig.GetOutboxFiles().Length);
			Assert.AreEqual("Dictations",rig.Desk.Toolbar);
		}

		[TestMethod]
		public void Open_OpensTheNoteWithItsText_OrTheChartWithCopyText() {
			using DictationHostRig rig=new DictationHostRig();
			SpeechJob speechJob=rig.Rig.Fake.Add(DictationRig.UserNum,"Ready",x => x.Transcript=TextDictated);
			rig.Host.Start();
			rig.Host.ShowMyDictations();
			MyDictationRow myDictationRow=rig.Desk.MyDictations!.FuncRows(0).Single();
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Desk.MyDictations.ActionOpen(myDictationRow);
			CollectionAssert.AreEqual(new[] { "chart 12","note GroupNote 345" },rig.Desk.ListOpened);
			Assert.AreEqual(TextDictated,rig.Desk.Window.Flow.Text);
			Assert.IsTrue(rig.Desk.Window.Options.CanAddToNote);
			Assert.AreEqual("Dictations",rig.Desk.Toolbar,"The one being looked at is not counted.");
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddToNote(TextDictated));
			CollectionAssert.AreEqual(new[] { speechJob.JobNum },rig.Desk.PlaceOpened.ListInserted);
			rig.Records.OpenAs=DictationOpenAs.ChartAndCopyText;
			rig.Desk.ListOpened.Clear();
			rig.Desk.MyDictations.ActionOpen(myDictationRow);
			CollectionAssert.AreEqual(new[] { "chart 12" },rig.Desk.ListOpened);
			Assert.IsFalse(rig.Desk.Window.Options.CanAddToNote);
			string textRead="";
			rig.Desk.MyDictations.ActionReadText(myDictationRow,(x,y) => textRead=x);
			Assert.AreEqual(TextDictated,textRead);
		}

		[TestMethod]
		public void List_SaysWhatFailed_AndKeepsWhatItHas() {
			using DictationHostRig rig=new DictationHostRig();
			SpeechJob speechJob=rig.Rig.Fake.Add(DictationRig.UserNum,"Failed",x => x.Failure=new SpeechFailure { Reason="engine_error" });
			rig.Host.Start();
			rig.Host.ShowMyDictations();
			MyDictationRow myDictationRow=rig.Desk.MyDictations!.FuncRows(0).Single();
			rig.Rig.Fake.HashSetDown.UnionWith(new[] { "retry","list" });
			string problem="";
			rig.Desk.MyDictations.ActionRetry(myDictationRow,x => problem=x);
			StringAssert.StartsWith(problem,"The dictation could not be sent again: ");
			Assert.AreEqual(1,rig.Desk.MyDictations.FuncRows(0).Count,"A list that could not be read again keeps its rows.");
			Assert.AreNotEqual("",rig.Desk.MyDictations.FuncMessage());
			rig.Rig.Fake.HashSetDown.Clear();
			rig.Desk.MyDictations.ActionRetry(myDictationRow,x => problem=x);
			Assert.AreEqual("",problem);
			Assert.AreEqual("Waiting",rig.Rig.Fake.Get(speechJob.JobNum).State);
			Assert.AreEqual("",rig.Desk.MyDictations.FuncMessage());
		}
		#endregion Recordings never sent, My dictations

		#region The worn buttons
		[TestMethod]
		public void NoteButton_OpensTheVisitsNote_AndEndsWhatItStarted() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Records.VisitNote=DictationHostRig.GroupNote();
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Host.Start();
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual("note GroupNote 345",rig.Desk.ListOpened.Single());
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
			Assert.AreEqual("{worn}",rig.Rig.Recorder.DeviceId);
			Assert.AreEqual(3,rig.Desk.Window.Flow.ProvNum,"The provider who wears them speaks.");
			rig.Press(DictationHostRig.ButtonPause);
			Assert.IsTrue(rig.Desk.Window.Flow.IsPaused);
			rig.Press(DictationHostRig.ButtonPause);
			Assert.IsFalse(rig.Desk.Window.Flow.IsPaused);
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(DictationFlowState.Waiting,rig.Desk.Window.Flow.State);
			CollectionAssert.AreEqual(new[] { Tone.Started,Tone.Ended },rig.ListTones);
		}

		[TestMethod]
		public void NoteButton_TakesTheNoteInFront() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Records.VisitNote=DictationHostRig.GroupNote(999);
			rig.Host.Start();
			using Form form=new Form();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote()) { Window=form };
			rig.Host.AddPlace(place);
			rig.Desk.FormBlocking=form;
			rig.Desk.TitleBlocking="\"Group Note\"";
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(0,rig.Desk.ListOpened.Count);
			Assert.AreEqual(DictationRig.ProcNum,rig.Desk.Window.Flow.Target.ProcNum);
			Assert.IsTrue(rig.Host.IsRecordingFor(place));
		}

		[TestMethod]
		public void Refused_SaysWhy_WithTheThirdTone_AndNothingRecords() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Host.Start();
			void PressRefused(string button,string message) {
				rig.ListTones.Clear();
				rig.Press(button);
				Assert.AreEqual(message,rig.Desk.Window.Flow.StatusText);
				Assert.AreEqual(DictationActions.Close,rig.Desk.Window.Flow.Actions);
				CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones,message);
			}
			PressRefused(DictationHostRig.ButtonNote,DictationVisitNote.TextNone);
			PressRefused(DictationHostRig.ButtonTreatment,DictationHost.TextObservationsNotOpened);
			PressRefused(DictationHostRig.ButtonObservations,DictationHost.TextObservationsNotOpened);
			using Form form=new Form();
			rig.Desk.FormBlocking=form;
			rig.Desk.TitleBlocking="\"Edit Appointment\"";
			PressRefused(DictationHostRig.ButtonNote,"Finish \"Edit Appointment\" first.");
			Assert.AreSame(form,rig.Desk.Window.Options.FormOwner,"Said above the window in front.");
			rig.Desk.FormBlocking=null;
			rig.Desk.TitleBlocking="";
			rig.Desk.PatNumSelected=0;
			PressRefused(DictationHostRig.ButtonNote,DictationButtons.TextNoPatient);
			Assert.AreEqual(0,rig.Rig.ListRecorders.Count);
			rig.ListTones.Clear();
			rig.Press(DictationHostRig.ButtonPause);
			Assert.AreEqual(0,rig.ListTones.Count,"Pause with nothing under way does nothing.");
		}

		[TestMethod]
		public void Treatment_PressedWhileANoteIsDictated_TheNoteIsSent() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Records.VisitNote=DictationHostRig.GroupNote();
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Host.Start();
			rig.Press(DictationHostRig.ButtonNote);
			_=new FakeObservationPlace(rig);
			rig.Press(DictationHostRig.ButtonTreatment);
			Assert.AreEqual(1,rig.Rig.Fake.ListJobs.Count);
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
			Assert.AreEqual(DictationPlaceKind.Treatment,rig.Desk.Window.Flow.Target.Kind);
			Assert.AreEqual(2,rig.Desk.ListWindows.Count);
		}

		[TestMethod]
		public void MicrophoneThatDoesNotStart_SoundsTheThirdTone_AndTonesCanBeOff() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Records.VisitNote=DictationHostRig.GroupNote();
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Rig.StartProblem="The microphone is used by another program.";
			rig.Host.Start();
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(DictationFlowState.Failed,rig.Desk.Window.Flow.State);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			rig.ListTones.Clear();
			rig.Computer.AreTonesOn=false;
			rig.Host.ReadSetupAgain();
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(0,rig.ListTones.Count);
		}

		[TestMethod]
		public void SetupOpen_ItsPressesStartNothing_AndTheListIsListenedToAgainAfter() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Records.VisitNote=DictationHostRig.GroupNote();
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Host.Start();
			Assert.AreSame(rig.Buttons,rig.Host.ButtonSource);
			rig.Host.RunSetup(() => {
				rig.Host.ButtonSource.SetDevices(null);//Press the Button
				rig.Press(DictationHostRig.ButtonNote);
				rig.Host.ReadSetupAgain();//Setup saved a device
				rig.Host.Tick();
				Assert.IsNull(rig.Buttons.DeviceKeys,"What is listened to is Setup's while it is open.");
				rig.Press(DictationHostRig.ButtonNote);
			});
			Assert.AreEqual(0,rig.Desk.ListWindows.Count);
			CollectionAssert.AreEqual(new[] { DictationHostRig.KeyButtons },rig.Buttons.DeviceKeys!.ToArray());
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
		}
		#endregion The worn buttons

		[TestMethod]
		public void LogOff_KeepsARecordingUnderWay_AndHearsNothingMore() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.Dictate(place);
			rig.Host.Stop();
			Assert.IsTrue(rig.Desk.Window.IsClosed);
			Assert.AreEqual(1,rig.Rig.MakeOutbox().GetUnsent().Count,"Offered at this user's next start here.");
			Assert.AreEqual(0,rig.Buttons.DeviceKeys!.Count);
			Assert.IsFalse(rig.Rig.Events.IsSubscribed);
			int countCalls=rig.Rig.Fake.ListCalls.Count;
			rig.Host.Tick();
			Assert.AreEqual(countCalls,rig.Rig.Fake.ListCalls.Count);
			rig.Host.Dispose();
			Assert.IsTrue(rig.Buttons.IsDisposed);
		}

		[TestMethod]
		public void Prompt_ThePracticesTerms_AreReadOnceInASignIn() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			for(int signIn=1;signIn<=2;signIn++) {
				rig.Host.Start();
				for(int i=0;i<2;i++) {
					FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
					rig.Host.AddPlace(place);
					rig.Host.Dictate(place);
					rig.Host.Dictate(place);//stops, and sends it with its prompt
					rig.Transcribe(TextDictated);
					Assert.AreEqual("",rig.Desk.Window.Options.FuncAddToNote(TextDictated));
					Assert.AreEqual(signIn,rig.CountTermsRead,"sign-in "+signIn+", dictation "+(i+1));
				}
				rig.Host.Stop();
			}
		}

		[TestMethod]
		public void Privacy_NoPatientOrTextInTheLogOrAFileName() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Rig.Prompt="Dr. Promptonly.";
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.Dictate(place);
			rig.Host.Dictate(place);
			long jobNum=rig.Transcribe(TextDictated);
			rig.Desk.Window.Options.FuncAddToNote(TextDictated);
			rig.Rig.Fake.HashSetDown.UnionWith(new[] { "accept","list","create" });
			rig.Host.NoteSaved(new[] { jobNum });
			rig.Host.Dictate(place);
			rig.Host.Dictate(place);
			rig.Host.Stop();
			List<string> listTexts=rig.Rig.ListLog.Concat(Directory.GetFiles(rig.Rig.FolderTemp,"*",SearchOption.AllDirectories)
				.Select(x => Path.GetFileName(x))).ToList();
			CodeBase.Logger.CloseLogger();
			foreach(string path in Directory.GetFiles(rig.Rig.FolderLog,"*",SearchOption.AllDirectories)) {
				listTexts.Add(File.ReadAllText(path));
			}
			Assert.IsTrue(listTexts.Count>2,"There is a log to look at.");
			foreach(string word in new[] { "Sample","composite","Promptonly" }) {
				Assert.IsFalse(listTexts.Any(x => x.Contains(word,StringComparison.OrdinalIgnoreCase)),word+" is in the log or a file name.");
			}
		}
	}
}

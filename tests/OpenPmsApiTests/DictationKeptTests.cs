// SCRIBE-1 (docs/specs/scribe-1-dictation.md, sections 2, 4 and 5): what must never be lost or go to the wrong place: a note typed in its row while its
// dictation opens the note's window; a recording, an accept or a job still on its way when another user signs in; a text corrected in a window that
// closes without its user, or whose job was closed on another computer; and a worn button's press that is answered after its note closed. The host with
// fakes, and the Dictation window itself, never shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using Tone=OpenPmsDentalBusiness.Api.Speech.DictationTone;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DictationKeptTests {
		private const string TextDictated="Prepared number three, two surfaces, composite placed.";
		private const string TextCorrected="Prepared number three, two surfaces, composite placed. Shade A2.";

		#region The note's draft in its row
		[TestMethod]
		public void NoteTypedInItsRow_IsAskedForFirst_AndAddToNoteKeepsTheDictation() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.Dictate(place);
			rig.Host.Dictate(place);
			long jobNum=rig.Transcribe(TextDictated);
			place.Target=null;
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Desk.ProblemNote=DictationTexts.NoteHasDraft;
			FakeDictationWindow window=rig.Desk.Window;
			Assert.AreEqual(DictationTexts.NoteHasDraft,window.Options.FuncAddToNote(TextCorrected));
			Assert.IsFalse(window.IsClosed,"The dictation, and its corrections, stay in the window.");
			Assert.AreEqual(DictationFlowState.Ready,window.Flow.State);
			Assert.AreEqual(0,rig.Desk.ListOpened.Count);
			rig.Desk.ProblemNote="";
			Assert.AreEqual("",window.Options.FuncAddToNote(TextCorrected));
			CollectionAssert.AreEqual(new[] { jobNum },rig.Desk.PlaceOpened.ListInserted);
		}

		[TestMethod]
		public void NoteTypedInItsRow_StopsOpen_AndTheWornButton() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Rig.Fake.Add(DictationRig.UserNum,"Ready",x => x.Transcript=TextDictated);
			rig.Records.VisitNote=DictationHostRig.GroupNote();
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Host.Start();
			rig.Host.ShowMyDictations();
			rig.Desk.ProblemNote=DictationTexts.NoteHasDraft;
			rig.Desk.MyDictations!.ActionOpen(rig.Desk.MyDictations.FuncRows(0).Single());
			Assert.AreEqual(DictationTexts.NoteHasDraft,rig.Desk.ListMessages.Single());
			Assert.AreEqual(0,rig.Desk.ListWindows.Count);
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(DictationTexts.NoteHasDraft,rig.Desk.Window.Flow.StatusText);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			Assert.AreEqual(0,rig.Rig.ListRecorders.Count);
			rig.Desk.ProblemNote="";
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
		}

		///<summary>The note could not be opened after the dictation had left its window: opened again from My dictations, it has the corrections.</summary>
		[TestMethod]
		public void NoteThatDoesNotOpenAfterAll_KeepsTheCorrections() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.Dictate(place);
			rig.Host.Dictate(place);
			rig.Transcribe(TextDictated);
			place.Target=null;
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddToNote(TextCorrected));
			Assert.AreEqual(DictationTexts.NoteNotOpened,rig.Desk.ListMessages.Single());
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			Assert.AreEqual(TextCorrected,OpenAgain(rig));
			Assert.AreEqual("",rig.Desk.Window.Options.FuncTakeCorrection(),"Once.");
		}

		///<summary>Opens the one row of My dictations; what its window is given of the user's corrections.</summary>
		private static string OpenAgain(DictationHostRig rig) {
			rig.Host.ShowMyDictations();
			rig.Desk.MyDictations!.ActionOpen(rig.Desk.MyDictations.FuncRows(0).Single());
			Assert.AreEqual(DictationFlowState.Ready,rig.Desk.Window.Flow.State);
			return rig.Desk.Window.Options.FuncTakeCorrection();
		}
		#endregion The note's draft in its row

		#region Log off
		[TestMethod]
		public void AutomaticLogOff_IsHeard_AndOnlyWhenItEndsARecording() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.Dictate(place);
			rig.Host.KeepRecording();
			CollectionAssert.AreEqual(new[] { Tone.Ended },rig.ListTones,"Whoever speaks across the room knows that it ended.");
			rig.Host.Stop();
			Assert.AreEqual(1,rig.ListTones.Count);
			Assert.AreEqual(1,rig.Rig.MakeOutbox().GetUnsent().Count);
		}

		[TestMethod]
		public void SpeakingAndWornButtons_CountAsActivity_ARefusedPressDoesNot() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Records.VisitNote=DictationHostRig.GroupNote();
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Host.Start();
			rig.Desk.PatNumSelected=0;
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(0,rig.CountActivity,"Refused.");
			rig.Desk.PatNumSelected=DictationRig.PatNum;
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(1,rig.CountActivity);
			rig.Rig.Recorder.RaiseLevel(0.1f);
			rig.Rig.Clock.Advance(DictationJobFlow.ActivityEvery);
			rig.Desk.Window.Flow.Tick();
			Assert.AreEqual(2,rig.CountActivity,"Speaking.");
			rig.Press(DictationHostRig.ButtonPause);
			rig.Press(DictationHostRig.ButtonPause);
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(5,rig.CountActivity,"Pause, resume and stop.");
		}

		///<summary>Nothing is asked of the API while a long dictation is spoken, so its session would end by idleness: each minute one call is the user's own.
		///</summary>
		[TestMethod]
		public void Speaking_KeepsTheApisSession_SilenceDoesNot() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			rig.Host.Dictate(new FakeNotePlace(DictationHostRig.GroupNote()));
			foreach(bool isSpeaking in new[] { true,false }) {
				rig.Rig.Recorder.RaiseLevel(isSpeaking ? 0.1f : 0);
				rig.Rig.Clock.Advance(TimeSpan.FromMinutes(1));
				rig.Desk.Window.Flow.Tick();
				int countBefore=rig.Rig.Server.GetRequests().Count;
				rig.Host.Tick();
				Assert.AreEqual(isSpeaking ? 1 : 0,rig.Rig.Server.GetRequests().Skip(countBefore).Count(x => x.GetHeader(ApiTransport.HeaderBackground)==""),
					"speaking: "+isSpeaking);
			}
			rig.Desk.Window.Flow.Cancel();
		}

		///<summary>Two people share a computer: what the first one's sign-in still had to send is never sent, accepted or deleted as the second.</summary>
		[TestMethod]
		public void WorkOfASignInThatEnded_NeverRunsAsTheNextUser() {
			using DictationHostRig rig=new DictationHostRig();
			long jobNum=rig.Rig.Fake.Add(DictationRig.UserNum,"Ready",x => x.Transcript=TextDictated).JobNum;
			rig.Host.Start();
			rig.Rig.IsHeld=true;
			rig.Host.NoteSaved(new[] { jobNum });
			rig.Rig.QueueHeld.Dequeue()();//noted here that it is to be accepted; asking the API is on its way
			Assert.AreEqual(1,rig.Rig.QueueHeld.Count);
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.Dictate(place);
			RunHeld(rig);
			rig.Host.Dictate(place);
			Assert.AreEqual(DictationFlowState.Sending,rig.Desk.Window.Flow.State);
			rig.EndSignIn(DictationRig.UserNum+1);
			rig.Host.Start();
			rig.Rig.IsHeld=false;
			rig.Rig.RunBackground();
			Assert.AreEqual(1,rig.Rig.Fake.ListJobs.Count,"No job of the next user's.");
			Assert.AreEqual("Dictations",rig.Desk.Toolbar);
			CollectionAssert.AreEqual(new[] { jobNum },rig.Rig.MakeOutbox().GetAccepts().ToArray(),"Still to be accepted.");
			Assert.AreEqual(1,rig.Rig.MakeOutbox().GetUnsent().Count,"Kept for the one who spoke it.");
			rig.EndSignIn(DictationRig.UserNum);
			rig.Host.Start();
			Assert.AreEqual("Accepted",rig.Rig.Fake.Get(jobNum).State);
			rig.Desk.Window.Flow.Retry();
			Assert.AreEqual(2,rig.Rig.Fake.ListJobs.Count);
			Assert.IsTrue(rig.Rig.Fake.ListJobs.All(x => x.AuthorUserNum==DictationRig.UserNum));
		}

		///<summary>Runs what is held but the accept, which came first and stays on its way.</summary>
		private static void RunHeld(DictationHostRig rig) {
			Action actionAccept=rig.Rig.QueueHeld.Dequeue();
			while(rig.Rig.QueueHeld.Count>0) {
				rig.Rig.QueueHeld.Dequeue()();
			}
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
			rig.Rig.QueueHeld.Enqueue(actionAccept);
		}

		[TestMethod]
		public void TextCorrected_AtALogOff_IsThereAgain_ForItsUserAlone_AndNeverOnTheDisk() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.Dictate(place);
			rig.Host.Dictate(place);
			rig.Transcribe(TextDictated);
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Desk.Window.HasCorrectedText=true;
			rig.Desk.Window.CorrectedText=TextCorrected;
			rig.Host.KeepRecording();
			Assert.IsTrue(rig.Desk.Window.IsClosed);
			rig.EndSignIn(DictationRig.UserNum+1);
			Assert.IsFalse(System.IO.Directory.GetFiles(rig.Rig.FolderTemp,"*",System.IO.SearchOption.AllDirectories).Where(x => !x.Contains(rig.Rig.FolderLog))
				.Any(x => System.IO.File.ReadAllText(x).Contains("Shade")));
			rig.Rig.Fake.Add(DictationRig.UserNum+1,"Ready",x => x.Transcript="Another user's dictation.");
			rig.Host.Start();
			Assert.AreEqual("",OpenAgain(rig));
			rig.EndSignIn(DictationRig.UserNum);
			rig.Host.Start();
			Assert.AreEqual(TextCorrected,OpenAgain(rig));
		}
		#endregion Log off

		#region The worn button and a note that closes
		[TestMethod]
		public void NoteThatClosesWhileAPressIsAnswered_SaysPressAgain_AndTheNextPressWorks() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Records.VisitNote=DictationHostRig.GroupNote();
			rig.Host.Start();
			using Form form=new Form();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote()) { Window=form };
			rig.Host.AddPlace(place);
			rig.Desk.FormBlocking=form;
			rig.Desk.TitleBlocking="\"Group Note\"";
			rig.Rig.IsHeld=true;
			rig.Press(DictationHostRig.ButtonNote);
			place.Target=null;
			rig.Host.PlaceClosed(place);
			rig.Desk.FormBlocking=null;
			rig.Desk.TitleBlocking="";
			rig.Rig.IsHeld=false;
			rig.Rig.RunBackground();
			Assert.AreEqual(DictationTexts.PressAgain,rig.Desk.Window.Flow.StatusText);
			Assert.AreEqual(0,rig.Rig.ListRecorders.Count,"Nothing records for a note that is gone.");
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
		}

		[TestMethod]
		public void WindowThatCannotBeOpened_LeavesDictationFree() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Desk.ExceptionOpening=new ObjectDisposedException("Form");
			Assert.ThrowsExactly<ObjectDisposedException>(() => rig.Host.Dictate(place));
			Assert.IsTrue(rig.Host.CanClose(place,isSaving:true));
			Assert.AreEqual(0,rig.Rig.GetOutboxFiles().Length);
			rig.Desk.ExceptionOpening=null;
			rig.Host.Dictate(place);
			Assert.AreEqual(0,rig.Desk.ListMessages.Count,"No dictation that nobody sees is said to be under way.");
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
		}
		#endregion The worn button and a note that closes

		#region The Dictation window
		private static FrmDictation Open(DictationRig rig,DictationJobFlow dictationJobFlow,Action<DictationWindowOptions>? actionOptions=null) {
			DictationWindowOptions dictationWindowOptions=new DictationWindowOptions(dictationJobFlow) { PatientName="Jane Sample",Where="Group note, 12/21/2026" };
			dictationWindowOptions.ListSpeakers.Add(new System.Collections.Generic.KeyValuePair<long,string>(3,"Alex Example, DDS"));
			actionOptions?.Invoke(dictationWindowOptions);
			FrmDictation frmDictation=new FrmDictation(dictationWindowOptions);
			WpfGalleryKit.RaiseLoad(frmDictation);
			WpfGalleryKit.LayOut(frmDictation);
			return frmDictation;
		}

		private static WpfControls.UI.TextBox GetText(FrmDictation frmDictation) {
			return (WpfControls.UI.TextBox)frmDictation.FindName("textTranscript");
		}

		private static string GetLabel(FrmDictation frmDictation,string name) {
			WpfControls.UI.Label label=(WpfControls.UI.Label)frmDictation.FindName(name);
			return label.Visible ? label.Text : "";
		}

		///<summary>Esc, or the X: true when the window may close (its frame, which is not made here, then does).</summary>
		private static bool Close(FrmDictation frmDictation) {
			CancelEventArgs cancelEventArgs=new CancelEventArgs();
			typeof(FrmDictation).GetMethod("FrmDictation_FormClosing",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmDictation,
				new object?[] { frmDictation,cancelEventArgs });
			return !cancelEventArgs.Cancel;
		}

		private static void Run(Action<DictationRig> action) {
			WpfGalleryKit.RunSta(() => {
				using DictationRig rig=new DictationRig();
				action(rig);
			});
		}

		[TestMethod]
		public void Closing_WithACorrectedText_Asks() {
			Run(rig => {
				string textAdded="";
				DictationJobFlow flow=rig.MakeReady(TextDictated);
				long jobNum=flow.Job!.JobNum;
				FrmDictation frmDictation=Open(rig,flow,x => x.FuncAddToNote=y => {
					textAdded=y;
					return flow.AddToNote(y)==0 ? "not added" : "";
				});
				GetText(frmDictation).Text=TextCorrected;
				Assert.IsFalse(Close(frmDictation));
				Assert.AreEqual(DictationTexts.AskChanges,GetLabel(frmDictation,"labelStatus"));
				Assert.IsTrue(frmDictation.Press("Go Back"));
				Assert.AreEqual(TextCorrected,GetText(frmDictation).Text);
				Assert.AreEqual(DictationFlowState.Ready,flow.State);
				Assert.IsFalse(Close(frmDictation));
				Assert.IsTrue(frmDictation.Press("Add to Note"));
				Assert.AreEqual(TextCorrected,textAdded);
				Assert.AreEqual(DictationFlowEnd.AddedToNote,flow.End);
				Assert.AreEqual("Ready",rig.Fake.Get(jobNum).State);
			});
			Run(rig => {
				DictationJobFlow flow=rig.MakeReady(TextDictated);
				FrmDictation frmDictation=Open(rig,flow);
				GetText(frmDictation).Text=TextCorrected;
				Assert.IsFalse(Close(frmDictation));
				Assert.IsTrue(frmDictation.Press("Close Without the Changes"));
				Assert.IsFalse(frmDictation.HasCorrectedText);
				Assert.IsTrue(Close(frmDictation));
				Assert.AreEqual(DictationFlowEnd.InMyDictations,flow.End);
			});
			Run(rig => {
				DictationJobFlow flow=rig.MakeReady(TextDictated);
				FrmDictation frmDictation=Open(rig,flow);
				Assert.IsTrue(Close(frmDictation),"With no change nothing is asked: it waits in Dictations.");
				Assert.AreEqual(DictationFlowEnd.InMyDictations,flow.End);
			});
		}

		[TestMethod]
		public void DictateAgain_WithACorrectedText_Asks() {
			Run(rig => {
				int countAgain=0;
				DictationJobFlow flow=rig.MakeReady(TextDictated);
				FrmDictation frmDictation=Open(rig,flow,x => x.ActionDictateAgain=() => countAgain++);
				GetText(frmDictation).Text=TextCorrected;
				Assert.IsTrue(frmDictation.Press("Dictate Again"));
				Assert.AreEqual(0,countAgain);
				Assert.AreEqual(DictationTexts.AskDictateAgain,GetLabel(frmDictation,"labelStatus"));
				Assert.IsTrue(frmDictation.Press("Go Back"));
				Assert.AreEqual(TextCorrected,GetText(frmDictation).Text);
				Assert.IsTrue(frmDictation.Press("Dictate Again"));
				Assert.IsTrue(frmDictation.Press("Dictate Again"));
				Assert.AreEqual(1,countAgain);
				flow.Dispose();
			});
		}

		[TestMethod]
		public void ClosedOnAnotherComputer_KeepsTheCorrectedTextOnTheScreen_ToBeCopied() {
			foreach(bool isCorrected in new[] { true,false }) {
				Run(rig => {
					DictationJobFlow flow=rig.MakeReady(TextDictated);
					FrmDictation frmDictation=Open(rig,flow);
					if(isCorrected) {
						GetText(frmDictation).Text=TextCorrected;
					}
					rig.Fake.SetState(flow.Job!.JobNum,"Accepted");
					rig.Events.Send("speech.job.accepted",flow.Job.JobNum);
					Assert.AreEqual(DictationFlowState.Failed,flow.State);
					Assert.AreEqual(isCorrected,GetText(frmDictation).Visible);
					Assert.AreEqual(isCorrected,frmDictation.HasCorrectedText);
					Assert.IsFalse(frmDictation.Press("Add to Note"),"It is in a note already.");
					Assert.IsFalse(((WpfControls.UI.ComboBox)frmDictation.FindName("comboSpeaking")).Visible,"Nothing is left to send for anyone.");
					if(!isCorrected) {
						Assert.AreEqual(DictationTexts.ClosedAccepted,GetLabel(frmDictation,"labelStatus"));
						Assert.IsTrue(Close(frmDictation));
						return;
					}
					Assert.AreEqual(TextCorrected,GetText(frmDictation).Text);
					Assert.AreEqual(DictationTexts.ClosedAccepted+" "+DictationTexts.ChangesHere,GetLabel(frmDictation,"labelProblem"));
					Assert.IsFalse(Close(frmDictation));
					Assert.IsTrue(frmDictation.Press("Copy Text"),"Of the question; the clipboard is Windows', so what it answers is not asked here.");
					Assert.IsFalse(Close(frmDictation) && frmDictation.HasCorrectedText);
					frmDictation.CloseNow();
					flow.Dispose();
				});
			}
		}

		[TestMethod]
		public void CorrectionsKept_AreShownInTheWindow_AndCountAsCorrected() {
			Run(rig => {
				DictationJobFlow flow=rig.MakeReady(TextDictated);
				FrmDictation frmDictation=Open(rig,flow,x => x.FuncTakeCorrection=() => TextCorrected);
				Assert.AreEqual(TextCorrected,GetText(frmDictation).Text);
				Assert.IsTrue(frmDictation.HasCorrectedText);
				Assert.AreEqual(TextCorrected,frmDictation.CorrectedText);
				frmDictation.CloseNow();
				flow.Dispose();
			});
		}
		#endregion The Dictation window
	}
}

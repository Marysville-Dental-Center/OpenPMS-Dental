// SCRIBE-1 (docs/specs/scribe-1-dictation.md, section 10): one dictation from Dictate to the note, with a fake recorder and the fake API and no window:
// every state of section 2 and every way out of it, the limits and warnings of section 3, waiting in every state of the transcription computer, a
// failure at each step and its Retry, playback, and that no transcript, prompt or patient reaches a log or a file. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DictationTests {
		private const string Transcript="Crown prep on number three, shade A2.";

		#region Recording
		[TestMethod]
		public void Recorded_Sent_Transcribed_AddedToTheNote() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			Assert.AreEqual(DictationFlowState.New,flow.State);
			flow.ProvNum=4;
			flow.Start("mic-1");
			Assert.AreEqual(DictationFlowState.Recording,flow.State);
			Assert.AreEqual("mic-1",rig.Recorder.DeviceId);
			Assert.AreEqual(DictationActions.Pause|DictationActions.StopAndSend|DictationActions.Cancel,flow.Actions);
			Assert.IsTrue(flow.MustAskOnClose);
			rig.Recorder.RaiseLevel(0.4f);
			Assert.AreEqual(0.4f,flow.Level);
			flow.StopAndSend();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
			Assert.IsTrue(rig.Recorder.IsDisposed);
			Assert.AreEqual(DictationTexts.Transcribing,flow.StatusText);
			Assert.AreEqual(DictationActions.Close,flow.Actions);
			//The job as the API has it, and its file.
			SpeechJob speechJob=rig.Fake.Get(flow.Job!.JobNum);
			Assert.AreEqual("Note",speechJob.Kind);
			Assert.AreEqual(DictationRig.PatNum,speechJob.PatNum);
			Assert.AreEqual(4L,speechJob.ProvNum);
			Assert.AreEqual("FormProcEdit",speechJob.Place.Window);
			Assert.AreEqual(rig.Prompt,speechJob.Prompt);
			Assert.AreEqual(2m,speechJob.AudioSeconds);
			string path=rig.GetShareFiles().Single();
			Assert.AreEqual(speechJob.AudioFileName,Path.GetFileName(path));
			CollectionAssert.AreEqual(FakeDictationRecorder.MakeWav(2),File.ReadAllBytes(path));
			Assert.AreEqual(0,rig.GetOutboxFiles().Length,"Sent: nothing is left on this computer.");
			//The transcript comes with the event.
			rig.Fake.Transcribe(speechJob.JobNum,Transcript+"\u0007");
			rig.Events.Send("speech.job.transcribed",speechJob.JobNum);
			Assert.AreEqual(DictationFlowState.Ready,flow.State);
			Assert.AreEqual(Transcript,flow.Text,"Without control characters.");
			Assert.AreEqual(DictationActions.AddToNote|DictationActions.Play|DictationActions.DictateAgain|DictationActions.ThrowAway,flow.Actions);
			Assert.AreEqual(0L,flow.AddToNote("  "),"Nothing to add.");
			Assert.AreEqual(speechJob.JobNum,flow.AddToNote(Transcript));
			Assert.AreEqual(DictationFlowState.Closed,flow.State);
			Assert.AreEqual(DictationFlowEnd.AddedToNote,flow.End);
			Assert.AreEqual("Ready",speechJob.State,"Accepted only when the note is saved.");
			Assert.IsFalse(rig.Events.IsSubscribed);
		}

		[TestMethod]
		public void Start_TheMicrophoneOrTheSetupRefuses_SaidAndNothingKept() {
			using DictationRig rig=new DictationRig { StartProblem="The microphone is used by another program." };
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			Assert.AreEqual(DictationFlowState.Failed,flow.State);
			Assert.AreEqual(rig.StartProblem,flow.StatusText);
			Assert.AreEqual(DictationActions.Close|DictationActions.DictateAgain,flow.Actions);
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
			rig.StartProblem="";
			flow.DictateAgain("");
			Assert.AreEqual(DictationFlowState.Recording,flow.State);
			flow.Cancel();
			//The API was not answering at the last read: Dictate is greyed, and a press by the shortcut says why.
			DictationJobFlow flowDown=rig.MakeFlow(speechSetup:SpeechSetup.ForTests(rig.MakeFolder(),isAnswering:false));
			flowDown.Start("");
			Assert.AreEqual(SpeechEntry.TextNotAnswering,flowDown.StatusText);
			flowDown.Close();
			Assert.AreEqual(DictationFlowEnd.Nothing,flowDown.End);
		}

		[TestMethod]
		public void Pause_Resume_AndNoSound() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			rig.Recorder.RaiseLevel(0.3f);
			rig.Clock.Advance(TimeSpan.FromSeconds(4));
			rig.Recorder.RaiseLevel(DictationJobFlow.LevelFloor);
			flow.Tick();
			Assert.AreEqual("",flow.StatusText);
			int countChanged=0;
			flow.Changed+=() => countChanged++;
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			flow.Tick();
			Assert.AreEqual(DictationTexts.NoSound,flow.StatusText);
			Assert.AreEqual(1,countChanged,"The window is told once.");
			flow.Tick();
			Assert.AreEqual(1,countChanged);
			flow.Pause();
			Assert.IsTrue(flow.IsPaused);
			Assert.AreEqual("",flow.StatusText,"Silence is right while paused.");
			Assert.AreEqual(0f,flow.Level);
			Assert.AreEqual(DictationActions.Resume|DictationActions.StopAndSend|DictationActions.Cancel,flow.Actions);
			rig.Clock.Advance(TimeSpan.FromMinutes(3));
			flow.Resume();
			Assert.AreEqual("",flow.StatusText,"The 5 seconds start again.");
			rig.Clock.Advance(TimeSpan.FromSeconds(6));
			Assert.AreEqual(DictationTexts.NoSound,flow.StatusText);
			rig.Recorder.RaiseLevel(0.1f);
			Assert.AreEqual("",flow.StatusText);
			flow.Cancel();
		}

		[TestMethod]
		public void Limits_WarnedAt25_SentBefore30() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			rig.Recorder.Elapsed=TimeSpan.FromMinutes(25)-TimeSpan.FromSeconds(1);
			flow.Tick();
			Assert.AreEqual("",flow.StatusText);
			rig.Recorder.Elapsed=TimeSpan.FromMinutes(25);
			flow.Tick();
			Assert.AreEqual(DictationTexts.LimitNear,flow.StatusText);
			rig.Recorder.Elapsed=DictationJobFlow.LimitStop+TimeSpan.FromMilliseconds(400);//a tick comes late
			rig.Recorder.SecondsWritten=1798;
			flow.Tick();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
			Assert.IsTrue(flow.IsStoppedAtLimit);
			Assert.IsTrue(rig.Fake.Get(flow.Job!.JobNum).AudioSeconds<=1800m,"The API refuses more than 30 minutes.");
		}

		[TestMethod]
		public void Cancel_LeavesNothing() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			flow.Cancel();
			Assert.AreEqual(DictationFlowEnd.ThrownAway,flow.End);
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
			Assert.AreEqual(0,rig.GetShareFiles().Length);
			Assert.AreEqual(0,rig.Fake.ListJobs.Count);
			Assert.IsTrue(rig.Recorder.IsDisposed);
		}

		[TestMethod]
		public void MicrophoneDisconnected_AsksThenSendsOrThrowsAway() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			rig.Recorder.EndEarly(DictationRecorderEnd.DeviceLost);
			Assert.AreEqual(DictationFlowState.Interrupted,flow.State);
			Assert.AreEqual(DictationTexts.Disconnected,flow.StatusText);
			Assert.AreEqual(DictationActions.Send|DictationActions.ThrowAway,flow.Actions);
			flow.Close();
			Assert.AreEqual(DictationFlowState.Interrupted,flow.State,"Closing asks first.");
			flow.StopAndSend();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
			DictationJobFlow flowThrown=rig.MakeFlow();
			flowThrown.Start("");
			rig.Recorder.EndEarly(DictationRecorderEnd.DeviceLost);
			flowThrown.ThrowAway();
			Assert.AreEqual(DictationFlowEnd.ThrownAway,flowThrown.End);
			Assert.AreEqual(1,rig.Fake.ListJobs.Count);
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
		}

		[TestMethod]
		public void DiskFull_WhatWasSaidCanBeSent_OrDictatedAgain() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			rig.Recorder.EndEarly(DictationRecorderEnd.WriteFailed);
			Assert.AreEqual(DictationFlowState.Interrupted,flow.State);
			Assert.AreEqual(DictationTexts.CutShort,flow.StatusText);
			Assert.AreEqual(DictationActions.Send|DictationActions.DictateAgain|DictationActions.ThrowAway,flow.Actions);
			flow.DictateAgain("");
			Assert.AreEqual(DictationFlowState.Recording,flow.State);
			Assert.AreEqual(1,rig.GetOutboxFiles().Count(x => x.EndsWith(".wav",StringComparison.Ordinal)),"The one cut short is thrown away.");
			rig.Recorder.EndEarly(DictationRecorderEnd.DeviceLost);
			Assert.AreEqual(DictationTexts.Disconnected,flow.StatusText,"The next one ends for its own reason.");
			Assert.AreEqual(DictationActions.Send|DictationActions.ThrowAway,flow.Actions);
			flow.Cancel();
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
		}

		[TestMethod]
		public void DiskFull_AsTheRecordingIsStopped_AsksBeforeItsBeginningIsSent() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			rig.Recorder.EndOfStop=DictationRecorderEnd.WriteFailed;
			flow.StopAndSend();
			Assert.AreEqual(DictationFlowState.Interrupted,flow.State);
			Assert.AreEqual(DictationTexts.CutShort,flow.StatusText);
			Assert.AreEqual(0,rig.Fake.ListJobs.Count,"Nothing is sent without being asked.");
			flow.StopAndSend();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
			Assert.AreEqual(1,rig.Fake.ListJobs.Count);
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
		}

		[TestMethod]
		public void DiskFull_BeforeAnythingWasSaid_DictateAgain() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			rig.Recorder.Elapsed=TimeSpan.Zero;
			rig.Recorder.SecondsWritten=0;
			rig.Recorder.EndEarly(DictationRecorderEnd.WriteFailed);
			Assert.AreEqual(DictationTexts.NothingRecorded,flow.StatusText);
			Assert.AreEqual(DictationActions.ThrowAway|DictationActions.DictateAgain,flow.Actions);
			flow.Close();
			Assert.AreEqual(0,rig.GetOutboxFiles().Length,"Nothing in it could be sent.");
		}

		///<summary>Review finding 4: a recorder that cannot say what it saved (a slow disk, a scanner that holds the file) says WriteFailed with no
		///length. The recording is there all the same: it is never deleted on that word.</summary>
		[TestMethod]
		public void SlowDiskAtStop_KeepsTheRecording_AndRetrySendsIt() {
			using DictationRig rig=new DictationRig();
			rig.ActionRecorderMade=x => x.IsFileHeldAtEnd=true;
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			flow.StopAndSend();
			Assert.AreEqual(DictationTexts.NotFinished,flow.StatusText);
			Assert.AreEqual(DictationActions.ThrowAway|DictationActions.Retry,flow.Actions);
			flow.Retry();
			Assert.AreEqual(DictationTexts.NotFinished,flow.StatusText,"Still held.");
			rig.Recorder.LetFileGo();
			flow.Retry();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State,flow.StatusText);
			Assert.AreEqual(1,rig.Fake.ListJobs.Count);
			Assert.AreEqual(2m,rig.Fake.ListJobs[0].AudioSeconds);
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
		}

		[TestMethod]
		public void SlowDiskAtStop_WindowClosed_TheRecordingIsOfferedAgain() {
			foreach(string how in new[] { "closed after","closed while it is saved","ended early","log off" }) {
				using DictationRig rig=new DictationRig();
				rig.ActionRecorderMade=x => x.IsFileHeldAtEnd=true;
				DictationJobFlow flow=rig.MakeFlow();
				flow.Start("");
				switch(how) {
					case "closed after":
						flow.StopAndSend();
						flow.Close();
						Assert.AreEqual(DictationFlowEnd.KeptHere,flow.End);
						break;
					case "closed while it is saved":
						rig.IsHeld=true;
						flow.SendAndClose();
						rig.IsHeld=false;
						rig.RunBackground();
						break;
					case "ended early":
						rig.Recorder.EndEarly(DictationRecorderEnd.WriteFailed);
						Assert.AreEqual(DictationTexts.NotFinished,flow.StatusText);
						flow.Close();
						break;
					default:
						flow.Dispose();
						break;
				}
				Assert.AreEqual(1,rig.MakeOutbox().GetUnsent().Count,how+": still held, and not deleted.");
				rig.Recorder.LetFileGo();
				DictationUnsent dictationUnsent=rig.MakeOutbox().GetUnsent().Single();
				DictationJobFlow flowAgain=rig.MakeFlow();
				flowAgain.OpenUnsent(dictationUnsent.Id);
				flowAgain.Retry();
				Assert.AreEqual(DictationFlowState.Waiting,flowAgain.State,how+": "+flowAgain.StatusText);
				Assert.AreEqual(1,rig.Fake.ListJobs.Count,how);
			}
		}

		///<summary>Dictate Again throws the dictation before away once the microphone runs: not when it is gone at once.</summary>
		[TestMethod]
		public void DictateAgain_WithAMicrophoneThatIsGoneAtOnce_KeepsTheDictationBefore() {
			using DictationRig rig=new DictationRig();
			using DictationJobFlow flow=rig.MakeReady("Composite placed.");
			long jobNum=flow.Job!.JobNum;
			rig.IsLostAtOnce=true;
			flow.DictateAgain("");
			Assert.AreEqual(DictationFlowState.Interrupted,flow.State);
			Assert.AreEqual("Ready",rig.Fake.Get(jobNum).State);
			flow.Cancel();
			Assert.AreEqual("Ready",rig.Fake.Get(jobNum).State,"It waits in My dictations.");
		}

		[TestMethod]
		public void FileWithLessThanWasSaid_IsSentOnlyWhenStaffSaySo() {
			using DictationRig rig=new DictationRig();
			rig.ActionRecorderMade=x => x.IsFileHeldAtEnd=true;
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			rig.Recorder.Elapsed=TimeSpan.FromSeconds(30);
			flow.StopAndSend();
			rig.Recorder.LetFileGo();
			flow.Retry();
			Assert.AreEqual(DictationTexts.CutShort,flow.StatusText,"2 of 30 seconds reached the disk.");
			Assert.AreEqual(0,rig.Fake.ListJobs.Count);
			flow.StopAndSend();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
		}

		#region Speaking is using the program (review finding 2)
		[TestMethod]
		public void Speaking_CountsAsActivity_EveryFewSeconds_SilenceAndAPauseDoNot() {
			using DictationRig rig=new DictationRig();
			int countActivity=0;
			DictationJobFlow flow=rig.MakeFlow(actionActivity:() => countActivity++);
			Action<float,int> speak=(level,seconds) => {
				for(int i=0;i<seconds*10;i++) {
					rig.Recorder.RaiseLevel(level);
					rig.Clock.Advance(TimeSpan.FromMilliseconds(100));
					flow.Tick();
				}
			};
			flow.Start("");
			speak(0.1f,30);
			Assert.IsTrue(countActivity>=9 && countActivity<=11,"Each 3 seconds, not each tenth of one: "+countActivity);
			countActivity=0;
			speak(0.001f,60);
			Assert.IsTrue(countActivity<=1,"A microphone that hears nothing does not hold the log off.");
			countActivity=0;
			flow.Pause();
			speak(0.1f,60);
			Assert.AreEqual(0,countActivity,"Nor does a paused one, whatever is said beside it.");
			flow.Resume();
			speak(0.1f,4);
			Assert.IsTrue(countActivity>=1);
			countActivity=0;
			flow.StopAndSend();
			rig.Clock.Advance(TimeSpan.FromMinutes(1));
			flow.Tick();
			Assert.AreEqual(0,countActivity);
		}

		///<summary>The API's session is idle past its time-out while a long dictation asks it nothing: speaking opens it again for the send, as typing a
		///long note does; a recording that heard nothing does not.</summary>
		[TestMethod]
		public void LongDictation_IsSent_ThoughTheSessionWasIdle() {
			foreach(bool isSpeaking in new[] { true,false }) {
				using DictationRig rig=new DictationRig();
				DateTimeOffset dateTimeActivity=rig.Clock.GetUtcNow();
				rig.Server.SessionIdleTimeout="00:10:00";
				using ApiTransport apiTransport=ApiTestKit.CreateTransport(rig.Server.Address,rig.ListLog,rig.Clock);
				ApiSignInSession apiSignInSession=new ApiSignInSession(() => ApiSession.Open(apiTransport,rig.Clock,DictationRig.UserNum,ApiAuthMethod.Password,
					"WS-EXAMPLE"),rig.Clock,() => dateTimeActivity,rig.ListLog.Add);
				long generationSignIn=apiSignInSession.GetGenerationSignIn();
				ApiSession apiSessionFirst=apiSignInSession.GetSession(generationSignIn);
				using DictationJobFlow flow=rig.MakeFlow(actionActivity:() => dateTimeActivity=rig.Clock.GetUtcNow(),
					speechClient:new SpeechClient(() => apiSignInSession.GetSession(generationSignIn)));
				flow.Start("");
				for(int i=0;i<25*6;i++) {
					rig.Recorder.RaiseLevel(isSpeaking ? 0.1f : 0);
					rig.Clock.Advance(TimeSpan.FromSeconds(10));
					flow.Tick();
				}
				rig.Server.EndAllSessions("Idle");
				flow.StopAndSend();
				Assert.IsFalse(apiSessionFirst.IsOpen,"25 minutes without a call: it ended.");
				Assert.AreEqual(isSpeaking ? DictationFlowState.Waiting : DictationFlowState.Failed,flow.State,flow.StatusText);
				flow.Dispose();
			}
		}
		#endregion Speaking is using the program (review finding 2)

		[TestMethod]
		public void Closing_WhileRecording_SendsInTheBackground() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			flow.Close();
			Assert.AreEqual(DictationFlowState.Recording,flow.State,"The window asks.");
			rig.IsHeld=true;
			flow.SendAndClose();
			Assert.AreEqual(DictationFlowEnd.InMyDictations,flow.End);
			Assert.AreEqual(0,rig.Fake.ListJobs.Count);
			rig.RunBackground();
			Assert.AreEqual(1,rig.Fake.ListJobs.Count,"Sent all the same.");
			Assert.AreEqual(DictationFlowState.Closed,flow.State);
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
		}

		[TestMethod]
		public void Closed_WhileSending_AFailureIsSaidAndKept() {
			using DictationRig rig=new DictationRig();
			rig.Fake.HashSetDown.Add("create");
			DictationJobFlow flow=rig.MakeFlow();
			string failed="";
			flow.FailedAfterClose+=x => failed=x;
			flow.Start("");
			rig.IsHeld=true;
			flow.SendAndClose();
			rig.RunBackground();
			StringAssert.Contains(failed,DictationTexts.KeptHere);
			DictationUnsent dictationUnsent=rig.MakeOutbox().GetUnsent().Single();
			Assert.AreEqual(DictationRig.ProcNum,dictationUnsent.GetTarget().ProcNum);
		}

		[TestMethod]
		public void ClosedWhileTheMicrophoneOpens_NothingIsRecorded() {
			using DictationRig rig=new DictationRig { IsHeld=true };
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			Assert.AreEqual(DictationTexts.Starting,flow.StatusText);
			Assert.AreEqual(DictationActions.Close,flow.Actions);
			flow.Close();
			rig.RunBackground();
			Assert.AreEqual(DictationFlowEnd.Nothing,flow.End);
			Assert.IsFalse(rig.Recorder.IsRecording);
			Assert.IsTrue(rig.Recorder.IsDisposed);
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
		}

		[TestMethod]
		public void TheMicrophoneIsGoneAsSoonAsItOpens_Asks() {
			using DictationRig rig=new DictationRig { IsLostAtOnce=true };
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			Assert.AreEqual(DictationFlowState.Interrupted,flow.State);
			Assert.IsTrue(rig.Recorder.IsDisposed);
			flow.StopAndSend();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
		}

		[TestMethod]
		public void StoppingIsSlow_TheWindowSaysSaving() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			rig.IsHeld=true;
			flow.StopAndSend();
			Assert.AreEqual(DictationTexts.Saving,flow.StatusText);
			Assert.IsTrue(rig.Recorder.IsRecording,"Not stopped on the UI thread.");
			flow.Tick();
			rig.RunBackground();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
		}

		[TestMethod]
		public void LogOffWhileRecording_KeptAndOfferedAgain() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			flow.ProvNum=4;
			flow.Start("");
			flow.Dispose();
			Assert.AreEqual(DictationFlowEnd.KeptHere,flow.End);
			DictationUnsent dictationUnsent=rig.MakeOutbox().GetUnsent().Single();
			DictationJobFlow flowNext=rig.MakeFlow(dictationUnsent.GetTarget("Procedure note"));
			flowNext.OpenUnsent(dictationUnsent.Id);
			Assert.AreEqual(DictationTexts.NotSent,flowNext.StatusText);
			Assert.AreEqual(4L,flowNext.ProvNum);
			Assert.AreEqual(DictationActions.Retry|DictationActions.ThrowAway,flowNext.Actions);
			Assert.AreEqual(0,rig.MakeOutbox().GetUnsent().Count,"In a window now.");
			flowNext.Retry();
			Assert.AreEqual(DictationFlowState.Waiting,flowNext.State);
			Assert.AreEqual(1,rig.Fake.ListJobs.Count);
			DictationJobFlow flowGone=rig.MakeFlow();
			flowGone.OpenUnsent(dictationUnsent.Id);
			Assert.AreEqual(DictationTexts.InUse,flowGone.StatusText);
		}
		#endregion Recording

		#region Sending
		[TestMethod]
		public void FolderGone_KeptHere_RetrySendsIt() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			Directory.Delete(rig.FolderShare);
			flow.StopAndSend();
			Assert.AreEqual(DictationFlowState.Failed,flow.State);
			StringAssert.StartsWith(flow.StatusText,DictationTexts.FolderNotReached);
			Assert.AreEqual(DictationActions.Retry|DictationActions.ThrowAway,flow.Actions);
			Directory.CreateDirectory(rig.FolderShare);
			flow.Retry();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
			Assert.AreEqual(1,rig.GetShareFiles().Length);
		}

		[TestMethod]
		public void ProviderRefused_AnotherIsChosen() {
			using DictationRig rig=new DictationRig();
			rig.Fake.ProvNumRefused=4;
			DictationJobFlow flow=rig.MakeFlow();
			flow.ProvNum=4;
			flow.Start("");
			flow.StopAndSend();
			Assert.AreEqual(DictationTexts.ProviderRefused,flow.StatusText);
			flow.ProvNum=5;
			flow.Retry();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
			Assert.AreEqual(5L,flow.Job!.ProvNum);
			Assert.AreEqual(1,rig.GetShareFiles().Length,"The copy made first is used.");
		}

		[TestMethod]
		public void ApiDown_ThrownAwayOrClosed() {
			using DictationRig rig=new DictationRig();
			rig.Fake.HashSetDown.Add("create");
			DictationJobFlow flow=rig.MakeFlow();
			flow.Start("");
			flow.StopAndSend();
			StringAssert.Contains(flow.StatusText,DictationTexts.KeptHere);
			flow.ThrowAway();
			Assert.AreEqual(DictationFlowEnd.ThrownAway,flow.End);
			Assert.AreEqual(0,rig.GetShareFiles().Length,"The copy no job names is deleted.");
			Assert.AreEqual(0,rig.GetOutboxFiles().Length);
			DictationJobFlow flowClosed=rig.MakeFlow();
			flowClosed.Start("");
			flowClosed.StopAndSend();
			flowClosed.Close();
			Assert.AreEqual(DictationFlowEnd.KeptHere,flowClosed.End);
			Assert.AreEqual(1,rig.MakeOutbox().GetUnsent().Count);
		}

		[TestMethod]
		public void AnOlderApi_NoProviderSent_NoTranscriberAsked() {
			using DictationRig rig=new DictationRig();
			rig.Fake.IsNewer=false;
			DictationJobFlow flow=rig.MakeFlow(speechSetup:SpeechSetup.ForTests(rig.MakeFolder(),false,false,false));
			flow.ProvNum=4;
			flow.Start("");
			flow.StopAndSend();
			Assert.IsNull(flow.Job!.ProvNum);
			Assert.IsFalse(rig.Fake.ListCalls.Contains("GET /speech/transcriber"));
			Assert.AreEqual(DictationTexts.Transcribing,flow.StatusText);
			rig.Clock.Advance(TimeSpan.FromSeconds(15));
			flow.Tick();
			Assert.AreEqual(DictationTexts.WaitingForComputer,flow.StatusText);
			rig.Fake.SetState(flow.Job.JobNum,"Transcribing");
			rig.Events.Send("speech.job.claimed",flow.Job.JobNum);
			Assert.AreEqual(DictationTexts.Transcribing,flow.StatusText);
		}
		#endregion Sending

		#region Waiting
		[TestMethod]
		public void Waiting_NoStateEndsIt_AndEachSaysWhy() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeWaiting();
			foreach((string state,string text) in new[] { ("Loading",DictationTexts.Loading),("PausedForOtherProgram",DictationTexts.Paused),
				("Offline",DictationTexts.Offline),("Ready",DictationTexts.Transcribing),("Newer state",DictationTexts.Transcribing) })
			{
				rig.Fake.Transcriber.State=state;
				rig.Events.Send("speech.transcriber.changed",null);
				Assert.AreEqual(text,flow.StatusText,state);
				rig.Clock.Advance(TimeSpan.FromHours(3));
				flow.Tick();
				Assert.AreEqual(DictationFlowState.Waiting,flow.State,state+": the recording waits as long as it takes.");
			}
			rig.Fake.Transcriber.Problem="FolderUnreachable";
			rig.Events.Send("speech.transcriber.changed",null);
			Assert.AreEqual(DictationTexts.FolderUnreachable,flow.StatusText);
			flow.Close();
			Assert.AreEqual(DictationFlowEnd.InMyDictations,flow.End);
			Assert.AreEqual("Waiting",rig.Fake.ListJobs.Single().State);
		}

		[TestMethod]
		public void StreamDown_ItAsks_AndAFailedReadChangesNothing() {
			using DictationRig rig=new DictationRig();
			rig.Events.IsConnected=false;
			DictationJobFlow flow=rig.MakeWaiting();
			long jobNum=flow.Job!.JobNum;
			rig.Fake.Transcribe(jobNum,Transcript);
			flow.Tick();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State,"Not yet due.");
			rig.Fake.HashSetDown.Add("get");
			rig.Clock.Advance(DictationJobFlow.PollStreamDown);
			flow.Tick();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
			rig.Fake.HashSetDown.Clear();
			rig.Clock.Advance(DictationJobFlow.PollStreamDown);
			flow.Tick();
			Assert.AreEqual(DictationFlowState.Ready,flow.State);
			//Reading on the program's own account never keeps an idle session open.
			Assert.IsTrue(rig.Server.GetRequests().Where(x => x.Method=="GET" && x.PathAndQuery.Contains("/speech/jobs/")).All(x => x.GetHeader("Openpms-Background")=="true"));
		}

		[TestMethod]
		public void StreamUp_ASafetyRead_AndAReadAfterAGap() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeWaiting();
			rig.Fake.Transcribe(flow.Job!.JobNum,Transcript);
			rig.Clock.Advance(DictationJobFlow.PollStreamDown);
			flow.Tick();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
			rig.Events.Send("speech.job.transcribed",flow.Job.JobNum+1);
			Assert.AreEqual(DictationFlowState.Waiting,flow.State,"Another job's event.");
			rig.Clock.Advance(DictationJobFlow.PollStreamUp);
			flow.Tick();
			Assert.AreEqual(DictationFlowState.Ready,flow.State);
			DictationJobFlow flowReset=rig.MakeWaiting();
			rig.Fake.Transcribe(flowReset.Job!.JobNum,Transcript);
			rig.Events.Reset();
			Assert.AreEqual(DictationFlowState.Ready,flowReset.State);
		}

		[TestMethod]
		public void Failed_ByReason_RetryOrDictateAgain() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeWaiting();
			long jobNum=flow.Job!.JobNum;
			rig.Fake.Fail(jobNum,"missing_file");
			rig.Events.Send("speech.job.failed",jobNum);
			Assert.AreEqual("The recording could not be reached.",flow.StatusText);
			Assert.AreEqual(DictationActions.Retry|DictationActions.ThrowAway,flow.Actions);
			rig.Fake.HashSetDown.Add("retry");
			flow.Retry();
			Assert.AreEqual(DictationFlowState.Failed,flow.State);
			StringAssert.StartsWith(flow.Problem,"The dictation could not be sent again");
			rig.Fake.HashSetDown.Clear();
			flow.Retry();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
			Assert.AreEqual("",flow.Problem);
			rig.Fake.Fail(jobNum,"no_speech");
			rig.Events.Send("speech.job.failed",jobNum);
			Assert.AreEqual(DictationActions.DictateAgain|DictationActions.ThrowAway,flow.Actions);
			flow.DictateAgain("");
			Assert.AreEqual(DictationFlowState.Recording,flow.State);
			Assert.AreEqual("Discarded",rig.Fake.Get(jobNum).State);
			//Retried on another computer meanwhile: its state is taken.
			flow.StopAndSend();
			rig.Fake.Fail(flow.Job!.JobNum,"engine_error");
			rig.Events.Send("speech.job.failed",flow.Job.JobNum);
			rig.Fake.SetState(flow.Job.JobNum,"Transcribing");
			flow.Retry();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State);
		}

		[TestMethod]
		public void ReviewedOrGoneElsewhere_IsSaid() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeReady(Transcript);
			rig.Fake.SetState(flow.Job!.JobNum,"Accepted");
			rig.Events.Send("speech.job.closed",flow.Job.JobNum);
			Assert.AreEqual(DictationTexts.ClosedAccepted,flow.StatusText);
			Assert.AreEqual(DictationActions.Close,flow.Actions);
			flow.Close();
			Assert.AreEqual(DictationFlowEnd.Nothing,flow.End);
			DictationJobFlow flowGone=rig.MakeWaiting();
			long jobNum=flowGone.Job!.JobNum;
			rig.Fake.ListJobs.RemoveAll(x => x.JobNum==jobNum);
			rig.Events.Send("speech.job.closed",jobNum);
			Assert.AreEqual(DictationTexts.Gone,flowGone.StatusText);
		}
		#endregion Waiting

		#region The review
		[TestMethod]
		public void DictateAgain_TheOldResultGoesOnlyOnceTheMicrophoneRuns() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeReady(Transcript);
			long jobNum=flow.Job!.JobNum;
			rig.StartProblem="No microphone.";
			flow.DictateAgain("");
			Assert.AreEqual(DictationFlowState.Ready,flow.State);
			Assert.AreEqual("No microphone.",flow.Problem);
			Assert.AreEqual(Transcript,flow.Text);
			Assert.AreEqual("Ready",rig.Fake.Get(jobNum).State);
			rig.StartProblem="";
			rig.Fake.HashSetDown.Add("discard");
			flow.DictateAgain("");
			Assert.AreEqual(DictationFlowState.Recording,flow.State);
			Assert.AreEqual("",flow.Text);
			Assert.AreEqual("Ready",rig.Fake.Get(jobNum).State,"The API did not answer: it stays in My dictations.");
			flow.Cancel();
		}

		[TestMethod]
		public void ThrowAway_OnlyWhenTheApiDidIt() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeReady(Transcript);
			long jobNum=flow.Job!.JobNum;
			rig.Fake.HashSetDown.Add("discard");
			flow.ThrowAway();
			Assert.AreEqual(DictationFlowState.Ready,flow.State);
			StringAssert.StartsWith(flow.Problem,"The dictation could not be thrown away");
			rig.Fake.HashSetDown.Clear();
			rig.IsHeld=true;
			flow.ThrowAway();
			Assert.IsTrue(flow.IsBusy);
			Assert.AreEqual(DictationActions.Close,flow.Actions);
			rig.RunBackground();
			Assert.AreEqual(DictationFlowEnd.ThrownAway,flow.End);
			Assert.AreEqual("Discarded",rig.Fake.Get(jobNum).State);
		}

		[TestMethod]
		public void OpenJob_InTheStateItIsIn() {
			using DictationRig rig=new DictationRig();
			SpeechJob speechJobReady=rig.Fake.Add(DictationRig.UserNum,"Ready",x => x.Transcript=Transcript);
			DictationJobFlow flow=rig.MakeFlow(DictationTarget.FromJob(speechJobReady));
			flow.OpenJob(speechJobReady.JobNum);
			Assert.AreEqual(DictationFlowState.Ready,flow.State);
			Assert.AreEqual(TimeSpan.FromSeconds(42.5),flow.Length);
			flow.Close();
			Assert.AreEqual(DictationFlowEnd.InMyDictations,flow.End);
			Assert.AreEqual("Ready",speechJobReady.State);
			SpeechJob speechJobFailed=rig.Fake.Add(DictationRig.UserNum,"Failed",x => x.Failure=new SpeechFailure { Reason="lease_lapsed" });
			DictationJobFlow flowFailed=rig.MakeFlow();
			flowFailed.OpenJob(speechJobFailed.JobNum);
			Assert.AreEqual("The transcription computer could not finish it.",flowFailed.StatusText);
			DictationJobFlow flowOther=rig.MakeFlow();
			flowOther.OpenJob(rig.Fake.Add(99,"Ready").JobNum);
			Assert.AreEqual(DictationTexts.Gone,flowOther.StatusText,"Another user's job is not there.");
			rig.Fake.HashSetDown.Add("get");
			DictationJobFlow flowDown=rig.MakeFlow();
			flowDown.OpenJob(speechJobReady.JobNum);
			StringAssert.StartsWith(flowDown.StatusText,"The dictation could not be opened.");
		}

		[TestMethod]
		public void Play_TheCheckedRecording_ItsFileNotHeld() {
			using DictationRig rig=new DictationRig();
			DictationJobFlow flow=rig.MakeReady(Transcript);
			DictationAudio? dictationAudio=null;
			flow.Play(x => dictationAudio=x);
			Assert.AreEqual("",dictationAudio!.Problem);
			CollectionAssert.AreEqual(FakeDictationRecorder.MakeWav(2),dictationAudio.Bytes);
			File.Delete(rig.GetShareFiles().Single());//as the service does once the job is accepted, while it still plays
			Assert.AreEqual(0,rig.GetShareFiles().Length);
			flow.Play(x => dictationAudio=x);
			Assert.AreEqual(DictationFolder.TextGone,dictationAudio.Problem);
			//An answer that comes after the window went on is not played.
			dictationAudio=null;
			rig.IsHeld=true;
			flow.Play(x => dictationAudio=x);
			flow.AddToNote(Transcript);
			rig.RunBackground();
			Assert.IsNull(dictationAudio);
		}
		#endregion The review

		#region Privacy
		[TestMethod]
		public void NoTranscriptPromptOrPatient_InALogOrAFile() {
			const string transcript="Zebrawood transcript of Quillfeather";
			const string prompt="Dr. Marzipan. Umbrellacrown.";
			const string patient="Quillfeather";
			using DictationRig rig=new DictationRig { Prompt=prompt };
			DictationTarget dictationTarget=new DictationTarget(DictationPlaceKind.ProcedureNote,DictationRig.PatNum,DictationRig.ProcNum,0,patient+", Procedure note");
			//A run with failures at each step, so every line there is gets written.
			DictationJobFlow flow=rig.MakeFlow(dictationTarget);
			flow.Start("");
			Directory.Delete(rig.FolderShare);
			flow.StopAndSend();
			CheckFilesHere(rig,transcript,prompt,patient);
			Directory.CreateDirectory(rig.FolderShare);
			rig.Fake.HashSetDown.Add("create");
			flow.Retry();
			CheckFilesHere(rig,transcript,prompt,patient);
			rig.Fake.HashSetDown.Clear();
			rig.Fake.CountCreateAnswersLost=2;
			flow.Retry();
			flow.Retry();
			Assert.AreEqual(DictationFlowState.Waiting,flow.State,flow.StatusText);
			long jobNum=flow.Job!.JobNum;
			Assert.AreEqual(prompt,rig.Fake.Get(jobNum).Prompt);
			rig.Fake.Transcribe(jobNum,transcript);
			rig.Events.Send("speech.job.transcribed",jobNum);
			Assert.AreEqual(transcript,flow.Text);
			File.WriteAllText(rig.GetShareFiles().Single(),"changed");
			flow.Play(x => Assert.AreEqual(DictationFolder.TextNotTheRecording,x.Problem));
			rig.Fake.HashSetDown.Add("discard");
			flow.ThrowAway();
			flow.AddToNote(transcript);
			DictationOutbox dictationOutbox=rig.MakeOutbox();
			dictationOutbox.QueueAccept(jobNum);
			rig.Fake.HashSetDown.Add("accept");
			dictationOutbox.SendAccepts(rig.Client);
			CheckFilesHere(rig,transcript,prompt,patient);
			rig.Fake.HashSetDown.Clear();
			rig.Fake.SetState(jobNum,"Discarded");
			dictationOutbox.SendAccepts(rig.Client);//already closed: logged with its number
			CodeBase.Logger.CloseLogger();//its lines written out
			//The logs: ApiLog's own files, the transport's lines and the flow's.
			string log=string.Join("\n",rig.ListLog)+"\n"+string.Join("\n",Directory.GetFiles(rig.FolderLog,"*",SearchOption.AllDirectories).Select(File.ReadAllText));
			StringAssert.Contains(log,"Speech job "+jobNum+" was already closed","The program's own log was read.");
			StringAssert.Contains(log,"createSpeechJob");
			foreach(string text in new[] { transcript,"Zebrawood",prompt,"Umbrellacrown","Marzipan",patient }) {
				Assert.IsFalse(log.Contains(text,StringComparison.OrdinalIgnoreCase),"In a log: "+text);
			}
			//And no request but the job's own body carries the prompt.
			foreach(RecordedRequest recordedRequest in rig.Server.GetRequests()) {
				bool isCreate=recordedRequest.Method=="POST" && recordedRequest.PathAndQuery.EndsWith("/speech/jobs",StringComparison.Ordinal);
				Assert.IsTrue(isCreate || !recordedRequest.GetAllText().Contains("Umbrellacrown"));
				Assert.IsFalse(recordedRequest.GetAllText().Contains(patient));
			}
		}

		///<summary>The files on this computer and in the dictation folder: named by IDs and holding none of texts.</summary>
		private static void CheckFilesHere(DictationRig rig,params string[] texts) {
			foreach(string path in rig.GetOutboxFiles().Concat(Directory.Exists(rig.FolderShare) ? rig.GetShareFiles() : Array.Empty<string>())) {
				string name=Path.GetFileNameWithoutExtension(path);
				Assert.IsTrue(DictationFolder.IsId(name) || name.StartsWith("accept-7-",StringComparison.Ordinal),name);
				if(Path.GetExtension(path)==".lock") {
					continue;//held, and empty
				}
				string content=Encoding.UTF8.GetString(File.ReadAllBytes(path));
				foreach(string text in texts) {
					Assert.IsFalse(content.Contains(text,StringComparison.OrdinalIgnoreCase),Path.GetExtension(path)+" holds "+text);
				}
			}
		}
		#endregion Privacy
	}
}

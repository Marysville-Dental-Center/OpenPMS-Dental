// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3): a recorded visit from the announcement to its end: "Did everyone agree?" and what each
// answer, and none, leaves; every way it can end, before and after the Yes; a crash at each moment; another patient, dictation and voice charting meanwhile;
// the bar; what the log and the files say. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class VisitFlowTests {
		#region Did everyone agree
		[TestMethod]
		public void Recorded_FromTheFirstMoment_ThenSentAsTheVisitsJob() {
			using VisitRig visitRig=new VisitRig();
			VisitFlowOptions visitFlowOptions=visitRig.MakeOptions();
			visitFlowOptions.ProvNum=4;
			DateTimeOffset dateTimeBegun=visitRig.Rig.Clock.GetLocalNow();
			VisitRecordingFlow flow=visitRig.MakeAnnouncing(visitFlowOptions);
			Assert.IsTrue(visitRig.Rig.Recorder.IsRecording,"The announcement is the start of the recording.");
			Assert.AreEqual(VisitRig.Announcement,flow.Announcement);
			Assert.AreEqual(VisitActions.AnswerEveryone,flow.Actions,"Nothing but Yes or No.");
			Assert.IsFalse(flow.Close());
			flow.AnswerEveryoneAgreed(true);
			Assert.AreEqual("",flow.Announcement);
			Assert.IsTrue(visitRig.Rig.Recorder.IsRecording);
			visitRig.Pass(flow,TimeSpan.FromMinutes(3));
			Assert.AreEqual(0,visitRig.Rig.GetShareFiles().Length,"Nothing leaves the computer while it records.");
			flow.Stop();
			Assert.AreEqual(VisitFlowState.Closed,flow.State,flow.StatusText);
			Assert.AreEqual(VisitFlowEnd.Sent,flow.End);
			Assert.AreEqual(VisitStopReason.User,flow.StopReason);
			SpeechJob speechJob=visitRig.Rig.Fake.Get(flow.JobNum);
			Assert.AreEqual("Ambient",speechJob.Kind);
			Assert.AreEqual(VisitRig.PatNum,speechJob.PatNum);
			Assert.AreEqual(VisitRig.AptNum,speechJob.AptNum);
			Assert.AreEqual(4L,speechJob.ProvNum);
			Assert.AreEqual("VisitRecording",speechJob.Place.Window);
			Assert.IsTrue(speechJob.Place.Keys!.Value.EnumerateObject().All(x => x.Value.TryGetInt64(out long _)),"The API takes whole numbers alone.");
			Assert.AreEqual(long.Parse(dateTimeBegun.ToString("yyyyMMddHHmm",System.Globalization.CultureInfo.InvariantCulture)),
				speechJob.Place.Keys.Value.GetProperty("DateTimeRecorded").GetInt64(),"When it was recorded, not when it was sent.");
			Assert.AreEqual(Path.GetFileName(visitRig.Rig.GetShareFiles().Single()),speechJob.AudioFileName);
			Assert.IsTrue(VisitNoteReview.IsVisit(speechJob));
			Assert.AreEqual(DictationPlaceKind.Unknown,DictationTarget.FromJob(speechJob).Kind,"It is no dictation into a note.");
			Assert.AreEqual(0,visitRig.GetFiles().Length);
			Assert.IsTrue(visitRig.Rig.Recorder.IsDisposed);
		}

		[TestMethod]
		public void No_DeletesItOnTheSpot_AndNothingWasSent() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeAnnouncing();
			Assert.AreEqual(2,visitRig.GetFiles().Length);
			visitRig.Rig.Server.ClearRequests();
			flow.AnswerEveryoneAgreed(false);
			Assert.AreEqual(VisitFlowEnd.NotAgreed,flow.End);
			StringAssert.Contains(flow.StatusText,"was deleted");
			visitRig.AssertNothingKept();
			Assert.AreEqual(0,visitRig.Rig.Server.GetRequests().Count,"The API was told nothing.");
			Assert.IsTrue(visitRig.Rig.Recorder.IsDisposed);
			flow.AnswerEveryoneAgreed(true);
			flow.Stop();
			Assert.AreEqual(VisitFlowState.Closed,flow.State,"It is over.");
		}

		[TestMethod]
		public void No_WhileAnotherProgramHoldsTheFile_ItIsDeletedAsSoonAsItCanBe() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeAnnouncing();
			string pathWav=visitRig.GetFiles().Single(x => x.EndsWith(".wav",StringComparison.Ordinal));
			using(new FileStream(pathWav,FileMode.Open,FileAccess.Read,FileShare.Read)) {
				flow.AnswerEveryoneAgreed(false);
				Assert.AreEqual(VisitFlowEnd.NotAgreed,flow.End);
				Assert.IsTrue(File.Exists(pathWav));
				Assert.AreEqual(0,visitRig.MakeOutbox().GetUnsent().Count,"Never offered.");
				Assert.AreEqual(1,visitRig.MakeOutbox().Tidy(visitRig.Rig.MakeFolder(),visitRig.Rig.Client),"Still held.");
			}
			Assert.AreEqual(0,visitRig.MakeOutbox().Tidy(visitRig.Rig.MakeFolder(),visitRig.Rig.Client));
			visitRig.AssertNothingKept();
		}

		[TestMethod]
		public void NoAnswer_IsNoAgreement() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeAnnouncing();
			visitRig.Pass(flow,TimeSpan.FromMinutes(2));
			Assert.AreEqual(VisitFlowState.Announcing,flow.State,"The time to read it aloud comes on top.");
			visitRig.Pass(flow,TimeSpan.FromSeconds(10));
			Assert.AreEqual(VisitFlowEnd.NoAnswer,flow.End);
			StringAssert.Contains(flow.StatusText,"was not answered, so the recording was deleted");
			visitRig.AssertNothingKept();
		}
		#endregion Did everyone agree

		#region Every way it ends
		private static readonly Dictionary<VisitStopReason,Action<VisitRig,VisitRecordingFlow>> _dictEnds=new Dictionary<VisitStopReason,Action<VisitRig,VisitRecordingFlow>> {
			[VisitStopReason.TimeLimit]=(visitRig,flow) => {
				visitRig.Rig.Recorder.Elapsed=new TimeSpan(0,59,58);
				flow.Tick();
			},
			[VisitStopReason.AppointmentCompleted]=(visitRig,flow) => {
				visitRig.SetAppointment(ApptStatus.Complete);
				visitRig.Pass(flow,VisitRecordingFlow.AppointmentEvery);
			},
			[VisitStopReason.AppointmentMoved]=(visitRig,flow) => {
				visitRig.SetAppointment(daysFromToday:7);
				flow.ReadAppointment();
			},
			[VisitStopReason.OtherPatient]=(visitRig,flow) => {
				flow.SelectPatient(VisitRig.PatNumOther);
				flow.AnswerOtherPatient(isStop:true);
			},
			[VisitStopReason.MicrophoneLost]=(visitRig,flow) => visitRig.Rig.Recorder.EndEarly(DictationRecorderEnd.DeviceLost),
			[VisitStopReason.DiskFull]=(visitRig,flow) => visitRig.Rig.Recorder.EndEarly(DictationRecorderEnd.WriteFailed),
			[VisitStopReason.LogOff]=(visitRig,flow) => flow.Dispose(),
			[VisitStopReason.ProgramClosing]=(visitRig,flow) => flow.Dispose(VisitStopReason.ProgramClosing),
		};

		[TestMethod]
		public void BeforeEveryoneAgreed_EveryEndDeletesIt() {
			foreach(KeyValuePair<VisitStopReason,Action<VisitRig,VisitRecordingFlow>> end in _dictEnds) {
				using VisitRig visitRig=new VisitRig();
				VisitRecordingFlow flow=visitRig.MakeAnnouncing();
				end.Value(visitRig,flow);
				Assert.AreEqual(VisitFlowState.Closed,flow.State,end.Key.ToString());
				Assert.AreEqual(VisitFlowEnd.NoAnswer,flow.End,end.Key.ToString());
				Assert.AreEqual(end.Key,flow.StopReason);
				StringAssert.Contains(flow.StatusText,"so the recording was deleted",end.Key.ToString());
				Assert.IsFalse(flow.Indicator.IsShown);
				Assert.IsFalse(visitRig.Rig.Recorder.IsRecording);
				visitRig.AssertNothingKept(end.Key.ToString());
				Assert.AreEqual(0,visitRig.Rig.Fake.ListJobs.Count);
			}
		}

		[TestMethod]
		public void AfterEveryoneAgreed_EveryEndSendsIt_OrKeepsItHereAtLogOff() {
			foreach(KeyValuePair<VisitStopReason,Action<VisitRig,VisitRecordingFlow>> end in _dictEnds) {
				using VisitRig visitRig=new VisitRig();
				VisitRecordingFlow flow=visitRig.MakeRecording();
				end.Value(visitRig,flow);
				bool isKept=end.Key==VisitStopReason.LogOff || end.Key==VisitStopReason.ProgramClosing;
				Assert.AreEqual(VisitFlowState.Closed,flow.State,end.Key.ToString());
				Assert.AreEqual(isKept ? VisitFlowEnd.KeptHere : VisitFlowEnd.Sent,flow.End,end.Key+": "+flow.StatusText);
				Assert.AreEqual(end.Key,flow.StopReason);
				Assert.AreNotEqual("",flow.StatusText,"Staff are told why it ended: "+end.Key);
				Assert.IsFalse(flow.Indicator.IsShown || visitRig.Rig.Recorder.IsRecording);
				Assert.IsTrue(visitRig.Rig.Recorder.IsDisposed);
				Assert.AreEqual(isKept ? 0 : 1,visitRig.Rig.Fake.ListJobs.Count);
				Assert.AreEqual(isKept ? 1 : 0,visitRig.MakeOutbox().GetUnsent().Count);
			}
		}

		[TestMethod]
		public void TimeLimit_IsAnnouncedFiveMinutesBefore() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			visitRig.Rig.Recorder.Elapsed=new TimeSpan(0,54,50);
			visitRig.Pass(flow,TimeSpan.FromSeconds(5));
			Assert.AreEqual("",flow.StatusText);
			visitRig.Pass(flow,TimeSpan.FromSeconds(5));
			Assert.AreEqual("The recording stops by itself at 60 minutes: 4:58 left.",flow.StatusText);
			Assert.AreEqual(flow.StatusText,flow.Indicator.Notice,"In every window.");
			visitRig.Pass(flow,TimeSpan.FromMinutes(5));
			Assert.AreEqual(VisitStopReason.TimeLimit,flow.StopReason);
			Assert.AreEqual("The recording reached 60 minutes, so the recording stopped. Its end could not be saved on this computer.",flow.StatusText,
				"The fake recorder wrote 2 seconds of it.");
			Assert.AreEqual(new TimeSpan(0,59,58),VisitRules.GetLimit(60),"The API refuses a longer one.");
			Assert.AreEqual(TimeSpan.FromMinutes(1),VisitRules.GetLimitWarning(2),"A short limit is announced half way.");
		}

		[TestMethod]
		public void Appointment_AnotherTimeToday_OrADatabaseThatDoesNotAnswer_ChangesNothing() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			visitRig.SetAppointment(hour:15);
			visitRig.Pass(flow,TimeSpan.FromMinutes(1));
			visitRig.IsDatabaseDown=true;
			visitRig.Pass(flow,TimeSpan.FromMinutes(1));
			Assert.AreEqual(VisitFlowState.Recording,flow.State);
			visitRig.IsDatabaseDown=false;
			visitRig.DictAppointments.Clear();
			visitRig.Pass(flow,TimeSpan.FromMinutes(1));
			Assert.AreEqual(VisitStopReason.AppointmentMoved,flow.StopReason,"Deleted.");
			foreach(ApptStatus apptStatus in new[] { ApptStatus.Broken,ApptStatus.UnschedList }) {
				Assert.AreEqual(VisitStopReason.AppointmentMoved,VisitRules.GetStop(new VisitAppointment(1,12,5,visitRig.Today,apptStatus),12,visitRig.Today));
			}
			Assert.AreEqual(VisitStopReason.AppointmentMoved,VisitRules.GetStop(new VisitAppointment(1,12,5,visitRig.Today,ApptStatus.Scheduled),12,visitRig.Today.AddDays(1)),
				"A recording forgotten over midnight.");
		}

		[TestMethod]
		public void DeclinedAtTheFrontDesk_WhileItRecords_DeletesIt() {
			foreach(bool isAgreed in new[] { true,false }) {
				using VisitRig visitRig=new VisitRig();
				VisitRecordingFlow flow=isAgreed ? visitRig.MakeRecording() : visitRig.MakeAnnouncing();
				visitRig.Rig.Fake.HashSetDown.Add("consents");
				visitRig.Pass(flow,TimeSpan.FromMinutes(1));
				Assert.IsTrue(flow.Indicator.IsShown,"An API that does not answer takes no agreement back.");
				visitRig.Rig.Fake.HashSetDown.Clear();
				visitRig.Rig.Fake.AddConsent(VisitRig.PatNum,false,VisitRig.ConsentVersion);
				flow.ReadConsent();
				Assert.AreEqual(VisitFlowEnd.PatientDeclined,flow.End);
				Assert.AreEqual(VisitTexts.DeletedDeclined,flow.StatusText);
				visitRig.AssertNothingKept();
			}
		}

		[TestMethod]
		public void MicrophoneLostAtOnce_IsDeleted() {
			using VisitRig visitRig=new VisitRig();
			visitRig.Rig.IsLostAtOnce=true;
			VisitRecordingFlow flow=visitRig.MakeFlow();
			flow.Start("");
			Assert.AreEqual(VisitFlowEnd.NoAnswer,flow.End);
			visitRig.AssertNothingKept();
		}

		[TestMethod]
		public void DiskFull_WhatWasSavedIsSent_AndStaffAreTold() {
			using VisitRig visitRig=new VisitRig();
			visitRig.Rig.ActionRecorderMade=x => x.SecondsWritten=40;
			VisitRecordingFlow flow=visitRig.MakeRecording();
			visitRig.Rig.Recorder.Elapsed=TimeSpan.FromSeconds(40);
			visitRig.Rig.Recorder.EndEarly(DictationRecorderEnd.WriteFailed);
			Assert.AreEqual(VisitFlowEnd.Sent,flow.End);
			Assert.AreEqual(40m,visitRig.Rig.Fake.Get(flow.JobNum).AudioSeconds);
			Assert.AreEqual("This computer could not save more than 0:40 (its disk may be full), so the recording stopped.",flow.StatusText);
		}

		[TestMethod]
		public void FileStillHeldAtTheEnd_IsSentAMinuteLater() {
			using VisitRig visitRig=new VisitRig();
			visitRig.Rig.ActionRecorderMade=x => x.IsFileHeldAtEnd=true;
			VisitRecordingFlow flow=visitRig.MakeRecording();
			flow.Stop();
			Assert.AreEqual(VisitFlowState.NotSent,flow.State);
			StringAssert.Contains(flow.StatusText,VisitTexts.TriedAgain);
			visitRig.Rig.Recorder.LetFileGo();
			visitRig.Pass(flow,VisitRecordingFlow.RetryEvery);
			Assert.AreEqual(VisitFlowEnd.Sent,flow.End);
		}

		[TestMethod]
		public void EmptyFile_IsNothing() {
			using VisitRig visitRig=new VisitRig();
			visitRig.Rig.ActionRecorderMade=x => x.SecondsWritten=0;
			VisitRecordingFlow flow=visitRig.MakeRecording();
			flow.Stop();
			Assert.AreEqual(VisitFlowEnd.Nothing,flow.End);
			Assert.AreEqual(VisitTexts.NothingRecorded,flow.StatusText);
			visitRig.AssertNothingKept();
		}

		[TestMethod]
		public void StopAndDelete_LeavesNothing_WhereverItIs() {
			//While it records.
			using(VisitRig visitRig=new VisitRig()) {
				VisitRecordingFlow flow=visitRig.MakeRecording();
				flow.ThrowAway();
				Assert.AreEqual(VisitFlowEnd.ThrownAway,flow.End);
				visitRig.AssertNothingKept();
			}
			//While it is sent: the job it became meanwhile goes too.
			foreach(bool isStarted in new[] { true,false }) {
				using VisitRig visitRig=new VisitRig();
				VisitRecordingFlow flow=visitRig.MakeRecording();
				visitRig.Rig.IsHeld=true;
				flow.Stop();
				if(isStarted) {
					visitRig.Rig.ActionRecorderMade=x => { };
					flow.Changed+=() => {
						if(flow.State==VisitFlowState.Sending && visitRig.Rig.GetShareFiles().Length>0) {
							flow.ThrowAway();//the copy is under way
						}
					};
				}
				else {
					flow.ThrowAway();
					Assert.AreEqual(VisitActions.None,flow.Actions);
					Assert.AreEqual(VisitTexts.Deleting,flow.StatusText);
				}
				visitRig.Rig.RunBackground();
				Assert.AreEqual(VisitFlowEnd.ThrownAway,flow.End);
				visitRig.AssertNothingKept();
			}
			//When it could not be sent; and when nobody knows whether the API made a job of it.
			foreach(bool isAnswerLost in new[] { true,false }) {
				using VisitRig visitRig=new VisitRig();
				VisitRecordingFlow flow;
				if(isAnswerLost) {
					flow=visitRig.MakeRecording();
					visitRig.Rig.Fake.CountCreateAnswersLost=2;
					flow.Stop();
					Assert.AreEqual(VisitFlowState.NotSent,flow.State);
					Assert.AreEqual(1,visitRig.Rig.Fake.ListJobs.Count);
				}
				else {
					flow=visitRig.MakeNotSent();
				}
				flow.ThrowAway();
				Assert.AreEqual(VisitFlowEnd.ThrownAway,flow.End);
				Assert.IsFalse(visitRig.Rig.Fake.ListJobs.Any(x => x.State!="Discarded"));
				Assert.AreEqual(0,visitRig.GetFiles().Length);
			}
		}

		[TestMethod]
		public void StopAndDelete_WithTheApiGone_TheRecordingGoesNow_AndItsJobLater() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			visitRig.Rig.Fake.CountCreateAnswersLost=2;
			flow.Stop();
			visitRig.Rig.Fake.HashSetDown.Add("list");
			flow.ThrowAway();
			Assert.IsFalse(visitRig.GetFiles().Any(x => x.EndsWith(".wav",StringComparison.Ordinal)));
			Assert.AreEqual(0,visitRig.MakeOutbox().GetUnsent().Count);
			Assert.AreEqual(1,visitRig.MakeOutbox(userNum:8).Tidy(visitRig.Rig.MakeFolder(),visitRig.Rig.Client),"Another user cannot see the job.");
			Assert.AreEqual(1,visitRig.MakeOutbox().Tidy(visitRig.Rig.MakeFolder(),visitRig.Rig.Client),"Not yet.");
			visitRig.Rig.Fake.HashSetDown.Clear();
			Assert.AreEqual(0,visitRig.MakeOutbox().Tidy(visitRig.Rig.MakeFolder(),visitRig.Rig.Client));
			Assert.AreEqual("Discarded",visitRig.Rig.Fake.ListJobs.Single().State);
			Assert.AreEqual(0,visitRig.GetFiles().Length);
		}

		///<summary>The job was made while staff said Stop and Delete, and the API does not take the discard: it is asked again until it does.</summary>
		[TestMethod]
		public void StopAndDelete_WhileItIsSent_WithTheApiGoneAfter_ItsJobGoesLater() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			visitRig.Rig.Fake.HashSetDown.Add("discard");
			visitRig.Rig.IsHeld=true;
			flow.Stop();
			visitRig.Rig.Fake.ActionJobMade=() => visitRig.Rig.OnUi(flow.ThrowAway);
			visitRig.Rig.RunBackground();
			Assert.AreEqual(VisitFlowEnd.ThrownAway,flow.End);
			Assert.AreEqual("Waiting",visitRig.Rig.Fake.ListJobs.Single().State,"The API did not take it yet.");
			visitRig.MakeOutbox().Tidy(visitRig.Rig.MakeFolder(),visitRig.Rig.Client);
			visitRig.Rig.Fake.HashSetDown.Clear();
			Assert.AreEqual(0,visitRig.MakeOutbox().Tidy(visitRig.Rig.MakeFolder(),visitRig.Rig.Client),"After a restart too.");
			Assert.AreEqual("Discarded",visitRig.Rig.Fake.ListJobs.Single().State);
			Assert.AreEqual(0,visitRig.GetFiles().Length);
		}

		[TestMethod]
		public void LogOff_WhileItIsSent_ItStaysHere_AndIsSentOnceLater() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			visitRig.Rig.IsHeld=true;
			flow.Stop();
			flow.Dispose();
			Assert.AreEqual(VisitFlowEnd.KeptHere,flow.End);
			visitRig.Rig.RunBackground();
			visitRig.Rig.IsHeld=false;
			Assert.AreEqual(0,visitRig.Rig.Fake.ListJobs.Count);
			DictationUnsent dictationUnsent=visitRig.MakeOutbox().GetUnsent().Single();
			VisitRecordingFlow flowNext=visitRig.MakeFlow(new VisitFlowOptions(0,0,SpeechSetup.ForTests(visitRig.Rig.MakeFolder()),visitRig.Rig.Client,
				visitRig.MakeOutbox(),visitRig.Rig.MakeRecorder,() => visitRig.Settings,x => null)
			{
				TimeProvider=visitRig.Rig.Clock,ActionBackground=visitRig.Rig.InBackground,ActionInvoke=visitRig.Rig.OnUi,
			});
			flowNext.OpenUnsent(dictationUnsent.Id);
			Assert.AreEqual(VisitFlowState.NotSent,flowNext.State);
			Assert.AreEqual(VisitRig.PatNum,flowNext.PatNum,"Its own patient and appointment.");
			Assert.AreEqual(VisitRig.AptNum,flowNext.AptNum);
			visitRig.Pass(flowNext,TimeSpan.FromMinutes(5));
			Assert.AreEqual(0,visitRig.Rig.Fake.ListJobs.Count,"It is offered: a person sends it.");
			VisitRecordingFlow flowThird=visitRig.MakeFlow();
			flowThird.OpenUnsent(dictationUnsent.Id);
			Assert.AreEqual(DictationTexts.InUse,flowThird.Problem);
			flowNext.Retry();
			Assert.AreEqual(VisitFlowEnd.Sent,flowNext.End);
			Assert.AreEqual(1,visitRig.Rig.Fake.ListJobs.Count);
			Assert.AreEqual(0,visitRig.GetFiles().Length);
		}

		[TestMethod]
		public void NotSent_ClosedByTheUser_IsOfferedAtTheNextStart() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeNotSent();
			Assert.AreEqual(VisitActions.Retry | VisitActions.ThrowAway | VisitActions.Close,flow.Actions);
			Assert.IsTrue(flow.Close());
			Assert.AreEqual(VisitFlowEnd.KeptHere,flow.End);
			Assert.AreEqual(1,visitRig.MakeOutbox().GetUnsent().Count);
		}
		#endregion Every way it ends

		#region A crash
		[TestMethod]
		public void Crash_BeforeTheYes_IsDeletedAtTheNextStart_WhoeverSignsIn() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeAnnouncing();
			visitRig.Pass(flow,TimeSpan.FromSeconds(30));
			VisitOutbox visitOutbox=visitRig.Crash();
			Assert.AreEqual(2,Directory.GetFiles(visitOutbox.Folder).Length);
			Assert.AreEqual(0,visitOutbox.GetUnsent().Count,"Never offered.");
			string id=Path.GetFileNameWithoutExtension(Directory.GetFiles(visitOutbox.Folder)[0]);
			Assert.IsNull(visitOutbox.TryClaim(id),"Nor opened by its name.");
			VisitOutbox visitOutboxNext=visitRig.MakeOutbox(userNum:8,api:"another.example.com",folder:visitOutbox.Folder);
			Assert.AreEqual(0,visitOutboxNext.Tidy(null,null));
			Assert.AreEqual(0,Directory.GetFiles(visitOutbox.Folder).Length);
			flow.Dispose();
		}

		[TestMethod]
		public void Crash_BetweenTheYesAndItsNote_LosesIt_RatherThanKeepingItWithoutOne() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeAnnouncing();
			visitRig.Rig.IsHeld=true;
			flow.AnswerEveryoneAgreed(true);
			VisitOutbox visitOutbox=visitRig.Crash();
			visitRig.Rig.RunBackground();
			visitRig.Rig.IsHeld=false;
			Assert.AreEqual(0,visitOutbox.GetUnsent().Count);
			visitOutbox.Tidy(null,null);
			Assert.AreEqual(0,Directory.GetFiles(visitOutbox.Folder).Length);
			//Once it is noted, the recording is offered, its lengths made right.
			visitOutbox=visitRig.Crash();
			Assert.AreEqual(0,visitOutbox.Tidy(null,null));
			Assert.AreEqual(1,visitOutbox.GetUnsent().Count);
			Assert.AreEqual("",Path.GetExtension(visitOutbox.GetUnsent().Single().Id));
			flow.Dispose();
		}

		[TestMethod]
		public void Yes_ThatCannotBeNoted_IsNotedAsSoonAsItCanBe() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeAnnouncing();
			string pathIds=visitRig.GetFiles().Single(x => x.EndsWith(".json",StringComparison.Ordinal));
			using(new FileStream(pathIds,FileMode.Open,FileAccess.Read,FileShare.Read)) {
				flow.AnswerEveryoneAgreed(true);
				Assert.AreEqual(VisitFlowState.Recording,flow.State);
				Assert.AreEqual(0,visitRig.Crash().GetUnsent().Count);
			}
			visitRig.Pass(flow,TimeSpan.FromSeconds(15));
			Assert.AreEqual(1,visitRig.Crash().GetUnsent().Count);
			flow.Dispose();
		}

		[TestMethod]
		public void Crash_WhileItIsDeleted_DeletesTheRest() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			visitRig.Rig.ListRecorders.Last().FuncIsBackground=() => {
				//The microphone is being waited for: what a crash now leaves is already one to delete.
				VisitOutbox visitOutbox=visitRig.Crash();
				Assert.AreEqual(0,visitOutbox.GetUnsent().Count);
				Assert.AreEqual(0,visitOutbox.Tidy(null,null));
				Assert.AreEqual(0,Directory.GetFiles(visitOutbox.Folder).Length);
				return true;
			};
			flow.ThrowAway();
			visitRig.AssertNothingKept();
		}
		#endregion A crash

		#region Another patient, and other uses of the microphone
		[TestMethod]
		public void AnotherPatientOpened_AsksToStop_AndTheRecordingStaysItsOwnPatients() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			flow.SelectPatient(0);
			Assert.IsFalse(flow.IsOtherPatientAsked,"No patient is no other patient.");
			flow.SelectPatient(VisitRig.PatNumOther);
			Assert.IsTrue(flow.IsOtherPatientAsked);
			Assert.AreEqual(VisitTexts.AskOtherPatient,flow.StatusText);
			Assert.IsTrue(flow.Indicator.IsShown);
			Assert.AreEqual(VisitRig.PatNum,flow.Indicator.PatNum);
			StringAssert.Contains(flow.Indicator.Text,VisitRig.PatientName);
			flow.AnswerOtherPatient(isStop:false);
			Assert.IsFalse(flow.IsOtherPatientAsked || flow.IsPaused);
			//Yet another one is asked about.
			flow.SelectPatient(14);
			Assert.IsTrue(flow.IsOtherPatientAsked);
			flow.AnswerOtherPatient(isStop:true);
			Assert.AreEqual(VisitFlowEnd.Sent,flow.End);
			Assert.AreEqual(VisitRig.PatNum,visitRig.Rig.Fake.Get(flow.JobNum).PatNum);
		}

		///<summary>Keep Recording was said of a look at B's chart, not of B's own visit later.</summary>
		[TestMethod]
		public void KeepRecording_HoldsUntilItsOwnPatientIsBack_AndFiveMinutesAtMost() {
			foreach(long patNumBetween in new[] { VisitRig.PatNum,0L }) {
				using VisitRig visitRig=new VisitRig();
				VisitRecordingFlow flow=visitRig.MakeRecording();
				flow.SelectPatient(VisitRig.PatNumOther);
				flow.AnswerOtherPatient(isStop:false);
				flow.SelectPatient(patNumBetween);
				Assert.IsFalse(flow.IsOtherPatientAsked);
				flow.SelectPatient(VisitRig.PatNumOther);
				Assert.IsTrue(flow.IsOtherPatientAsked,"Asked again.");
				flow.AnswerOtherPatient(isStop:false);
				visitRig.Pass(flow,TimeSpan.FromMinutes(5)-TimeSpan.FromSeconds(5));
				Assert.IsFalse(flow.IsOtherPatientAsked);
				visitRig.Pass(flow,TimeSpan.FromSeconds(5));
				Assert.IsTrue(flow.IsOtherPatientAsked,"Still open after 5 minutes.");
				visitRig.Pass(flow,TimeSpan.FromMinutes(1));
				Assert.IsTrue(flow.IsPaused,"And nobody answers.");
				flow.Dispose();
			}
		}

		[TestMethod]
		public void AnotherPatientOpened_AndNobodyAnswers_ItIsPaused() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			flow.SelectPatient(VisitRig.PatNumOther);
			visitRig.Pass(flow,TimeSpan.FromSeconds(55));
			Assert.IsFalse(flow.IsPaused);
			visitRig.Pass(flow,TimeSpan.FromSeconds(5));
			Assert.IsTrue(flow.IsPaused && visitRig.Rig.Recorder.IsPaused);
			Assert.AreEqual(VisitTexts.PausedOtherPatient,flow.StatusText);
			//Back at its own patient: a person says when it goes on.
			flow.SelectPatient(VisitRig.PatNum);
			Assert.IsTrue(flow.IsPaused);
			Assert.AreEqual(VisitActions.Stop | VisitActions.ThrowAway | VisitActions.Resume,flow.Actions);
			flow.Resume();
			Assert.IsFalse(visitRig.Rig.Recorder.IsPaused);
			Assert.AreEqual(VisitRig.ResumeLine,flow.LineToSay);
			//Keep Recording ends the pause too.
			flow.SelectPatient(VisitRig.PatNumOther);
			visitRig.Pass(flow,TimeSpan.FromMinutes(1));
			flow.AnswerOtherPatient(isStop:false);
			Assert.IsFalse(flow.IsPaused);
			flow.Dispose();
		}

		[TestMethod]
		public void PauseAndResume_WithTheLineToSay() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			visitRig.Pass(flow,TimeSpan.FromMinutes(1));
			TimeSpan length=flow.Length;
			flow.Pause();
			Assert.IsTrue(visitRig.Rig.Recorder.IsPaused);
			Assert.IsTrue(flow.Indicator.IsShown && flow.Indicator.IsPaused,"The bar stays.");
			Assert.AreEqual(VisitTexts.Paused,flow.StatusText);
			visitRig.Pass(flow,TimeSpan.FromMinutes(10));
			Assert.AreEqual(length,flow.Length,"The pause does not count.");
			Assert.AreEqual(VisitTexts.Paused,flow.StatusText,"No warning of silence while paused.");
			flow.Resume();
			Assert.IsFalse(visitRig.Rig.Recorder.IsPaused);
			Assert.AreEqual("Say: "+VisitRig.ResumeLine,flow.StatusText);
			visitRig.Pass(flow,VisitRecordingFlow.LineShown);
			Assert.AreEqual("",flow.StatusText);
			flow.Dispose();
		}

		[TestMethod]
		public void DictationAndVoiceCharting_PauseIt_AndItGoesOnAfterwards() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			Assert.AreEqual("",flow.BeginOther(VisitOtherMode.Dictation));
			Assert.IsTrue(visitRig.Rig.Recorder.IsPaused);
			Assert.AreEqual(VisitTexts.PausedOther,flow.StatusText);
			Assert.AreEqual(VisitActions.Stop | VisitActions.ThrowAway,flow.Actions,"It goes on by itself.");
			Assert.AreEqual("",flow.BeginOther(VisitOtherMode.Perio));
			flow.EndOther(VisitOtherMode.Dictation);
			Assert.IsTrue(flow.IsPaused,"The other one still speaks.");
			flow.EndOther(VisitOtherMode.Perio);
			Assert.IsFalse(visitRig.Rig.Recorder.IsPaused);
			Assert.AreEqual(VisitRig.ResumeLine,flow.LineToSay);
			//What the user paused stays paused.
			flow.Pause();
			flow.BeginOther(VisitOtherMode.Observations);
			flow.EndOther(VisitOtherMode.Observations);
			Assert.IsTrue(visitRig.Rig.Recorder.IsPaused);
			flow.EndOther(VisitOtherMode.Observations);
			flow.Resume();
			//And so it is beside another patient whom nobody answered about.
			flow.SelectPatient(VisitRig.PatNumOther);
			visitRig.Pass(flow,TimeSpan.FromMinutes(1));
			flow.BeginOther(VisitOtherMode.Dictation);
			flow.EndOther(VisitOtherMode.Dictation);
			Assert.IsTrue(visitRig.Rig.Recorder.IsPaused);
			flow.BeginOther(VisitOtherMode.Dictation);
			flow.Stop();
			Assert.AreEqual(VisitFlowEnd.Sent,flow.End);
			flow.EndOther(VisitOtherMode.Dictation);
			Assert.AreEqual("",flow.BeginOther(VisitOtherMode.Dictation),"Over: nothing stands in the way.");
		}

		[TestMethod]
		public void OtherUses_WaitForTheRoomsAnswer() {
			using VisitRig visitRig=new VisitRig(isAgreed:false);
			VisitRecordingFlow flow=visitRig.MakeFlow();
			Assert.AreEqual("",flow.BeginOther(VisitOtherMode.Dictation));
			flow.Start("");
			Assert.AreEqual(VisitTexts.StartingFirst,flow.BeginOther(VisitOtherMode.Dictation));
			flow.AnswerConsent(VisitConsentAnswer.Agreed);
			Assert.AreEqual(VisitTexts.AnswerFirst,flow.BeginOther(VisitOtherMode.Perio));
			Assert.IsFalse(visitRig.Rig.Recorder.IsPaused);
			flow.Dispose();
		}
		#endregion Another patient, and other uses of the microphone

		#region The bar, the sound, the log
		[TestMethod]
		public void Bar_SaysWhoseVisitAndHowLong() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeFlow();
			Assert.IsFalse(flow.Indicator.IsShown);
			flow.Start("");
			Assert.IsTrue(flow.Indicator.IsShown,"From the first moment.");
			Assert.AreEqual(VisitTexts.AskEveryone,flow.Indicator.Notice);
			flow.AnswerEveryoneAgreed(true);
			visitRig.Rig.Recorder.Elapsed=new TimeSpan(0,12,41);
			flow.Tick();
			Assert.AreEqual("Recording this visit: Xaviera Recognisable, 12:41",flow.Indicator.Text);
			Assert.AreEqual(new TimeSpan(0,12,41),flow.Indicator.Length);
			flow.Pause();
			Assert.AreEqual("Paused, not recording this visit: Xaviera Recognisable, 12:41",flow.Indicator.Text);
			flow.Stop();
			Assert.AreSame(VisitIndicator.None,flow.Indicator);
		}

		[TestMethod]
		public void NoSound_IsSaid_AndSpeakingKeepsTheUserSignedIn() {
			using VisitRig visitRig=new VisitRig();
			VisitRecordingFlow flow=visitRig.MakeRecording();
			visitRig.Pass(flow,VisitRecordingFlow.SilenceWarning,isSilent:true);
			Assert.AreEqual(VisitTexts.NoSound,flow.StatusText);
			Assert.AreEqual(0f,flow.Level);
			Assert.AreEqual(0,visitRig.CountActivity);
			visitRig.Pass(flow,TimeSpan.FromSeconds(10));
			Assert.AreEqual("",flow.StatusText);
			Assert.AreEqual(2,visitRig.CountActivity);
			Assert.AreEqual(0.1f,flow.Level);
			flow.Dispose();
		}

		[TestMethod]
		public void NoNameAndNoText_InALogOrAFile() {
			using VisitRig visitRig=new VisitRig(isAgreed:false);
			//A run with failures at each step, so every line there is gets written.
			visitRig.IsDatabaseDown=true;
			VisitRecordingFlow flow=visitRig.MakeFlow();
			flow.Start("");
			visitRig.IsDatabaseDown=false;
			flow.Retry();
			visitRig.Rig.Fake.HashSetDown.Add("recordconsent");
			flow.AnswerConsent(VisitConsentAnswer.Agreed);
			visitRig.Rig.Fake.HashSetDown.Clear();
			flow.AnswerConsent(VisitConsentAnswer.Agreed);
			CheckFiles(visitRig);
			flow.AnswerEveryoneAgreed(true);
			visitRig.IsDatabaseDown=true;
			visitRig.Rig.Fake.HashSetDown.Add("consents");
			visitRig.Pass(flow,TimeSpan.FromMinutes(2));
			visitRig.IsDatabaseDown=false;
			flow.Stop();
			Assert.AreEqual(VisitFlowState.NotSent,flow.State);
			visitRig.Rig.Fake.HashSetDown.Clear();
			Directory.Delete(visitRig.Rig.FolderShare);
			flow.Retry();
			Directory.CreateDirectory(visitRig.Rig.FolderShare);
			visitRig.Rig.Fake.IsAmbientOn=false;
			flow.Retry();
			CheckFiles(visitRig);
			visitRig.Rig.Fake.HashSetDown.Add("list");
			flow.ThrowAway();
			visitRig.MakeOutbox().Tidy(visitRig.Rig.MakeFolder(),visitRig.Rig.Client);
			CodeBase.Logger.CloseLogger();//its lines written out
			string log=string.Join("\n",visitRig.Rig.ListLog)+"\n"
				+string.Join("\n",Directory.GetFiles(visitRig.Rig.FolderLog,"*",SearchOption.AllDirectories).Select(File.ReadAllText));
			StringAssert.Contains(log,"ambient_off");
			foreach(string text in new[] { "Xaviera","Recognisable","database's message",VisitRig.ConsentText,VisitRig.Announcement,visitRig.Rig.Prompt }) {
				Assert.IsFalse(log.Contains(text,StringComparison.OrdinalIgnoreCase),"In a log: "+text);
			}
			Assert.IsFalse(visitRig.Rig.Server.GetRequests().Any(x => x.GetAllText().Contains("Recognisable")),"Nor is it sent.");
		}

		private static void CheckFiles(VisitRig visitRig) {
			string[] arrayPaths=visitRig.GetFiles().Concat(visitRig.Rig.GetShareFiles()).ToArray();
			Assert.IsTrue(arrayPaths.Length>=2);
			foreach(string path in arrayPaths) {
				Assert.IsTrue(DictationFolder.IsId(Path.GetFileNameWithoutExtension(path)),"A random name: "+Path.GetFileName(path));
				string content=Encoding.UTF8.GetString(File.ReadAllBytes(path));
				foreach(string text in new[] { "Xaviera","Recognisable",VisitRig.ConsentText,visitRig.Rig.Prompt }) {
					Assert.IsFalse(content.Contains(text,StringComparison.OrdinalIgnoreCase));
				}
			}
		}
		#endregion The bar, the sound, the log
	}
}

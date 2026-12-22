// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 2, 5 and 10): the Dictation window in every state and My dictations, built from the real flow
// over the fake API. Always: each state's layout (nothing cut, nothing over another, nothing outside the window) and its buttons. Opt-in, the gallery:
// OPMS_DICTATION_GALLERY names the folder; each state is drawn off screen at 100% and 150%. Run it alone (WpfGalleryKit.RendersWpf).
// Nothing is shown on the screen, no microphone is opened. Fictional patients and providers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DictationWindowGallery {
		public const string VARIABLE_FOLDER="OPMS_DICTATION_GALLERY";
		private const string TextShort="Composite on number 3, two surfaces, occlusal and distal. Isolated with a rubber dam. Etched, bonded and "
			+"light cured in layers. Occlusion checked and adjusted. The patient tolerated the procedure well.";

		///<summary>A state: its name, the buttons it shows from the right, the one at the left ("" for none), and how it is reached.</summary>
		private sealed class WindowState {
			public string Name="";
			public string Buttons="";
			public string ButtonLeft="";
			public Action<DictationRig,DictationJobFlow> ActionReach=(x,y) => { };
			public Action<FrmDictation>? ActionShown;
			public Action<DictationWindowOptions>? ActionOptions;
		}

		///<summary>The job of the state being built is closed on another computer, once the text in the window was corrected.</summary>
		private static Action? _actionClosedElsewhere;

		private static void Correct(FrmDictation frmDictation) {
			((WpfControls.UI.TextBox)frmDictation.FindName("textTranscript")).Text=TextShort+" Shade A2.";
		}

		///<summary>Esc: the window's frame, which is not made here, would close.</summary>
		private static void Close(FrmDictation frmDictation) {
			typeof(FrmDictation).GetMethod("FrmDictation_FormClosing",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
				.Invoke(frmDictation,new object?[] { frmDictation,new System.ComponentModel.CancelEventArgs() });
		}

		private static List<WindowState> GetStates() {
			Action<DictationRig,DictationJobFlow> record=(rig,flow) => {
				flow.Start("");
				rig.Recorder.Elapsed=TimeSpan.FromSeconds(42);
				rig.Recorder.SecondsWritten=42;
				rig.Recorder.RaiseLevel(0.12f);
				flow.Tick();
			};
			Action<DictationRig,DictationJobFlow> wait=(rig,flow) => {
				record(rig,flow);
				flow.StopAndSend();
			};
			Action<DictationRig,DictationJobFlow,string> ready=(rig,flow,text) => {
				wait(rig,flow);
				rig.Fake.Transcribe(flow.Job!.JobNum,text);
				rig.Events.Send("speech.job.transcribed",flow.Job.JobNum);
			};
			Action<DictationRig,DictationJobFlow,string> fail=(rig,flow,reason) => {
				wait(rig,flow);
				rig.Fake.Fail(flow.Job!.JobNum,reason);
				rig.Events.Send("speech.job.failed",flow.Job.JobNum);
			};
			return new List<WindowState> {
				new WindowState { Name="01-starting",Buttons="Close",ActionReach=(rig,flow) => {
					rig.IsHeld=true;
					flow.Start("");
				} },
				new WindowState { Name="02-recording",Buttons="Stop and Send|Pause",ButtonLeft="Cancel",ActionReach=record },
				new WindowState { Name="03-recording-no-sound",Buttons="Stop and Send|Pause",ButtonLeft="Cancel",ActionReach=(rig,flow) => {
					record(rig,flow);
					rig.Recorder.RaiseLevel(0);
					rig.Clock.Advance(TimeSpan.FromSeconds(6));
					flow.Tick();
				} },
				new WindowState { Name="04-recording-computer-off",Buttons="Stop and Send|Pause",ButtonLeft="Cancel",ActionReach=(rig,flow) => {
					rig.Fake.Transcriber.State="Offline";
					rig.Fake.Transcriber.Problem="FolderUnreachable";
					record(rig,flow);
				} },
				new WindowState { Name="05-recording-paused",Buttons="Stop and Send|Resume",ButtonLeft="Cancel",ActionReach=(rig,flow) => {
					record(rig,flow);
					flow.Pause();
				} },
				new WindowState { Name="06-recording-closing",Buttons="Send|Keep Recording",ButtonLeft="Throw Away",ActionReach=record,ActionShown=x => x.AskOnClose() },
				new WindowState { Name="07-recording-cancel",Buttons="Keep Recording",ButtonLeft="Throw Away",ActionReach=record,ActionShown=x => x.Press("Cancel") },
				new WindowState { Name="08-microphone-disconnected",Buttons="Send",ButtonLeft="Throw Away",ActionReach=(rig,flow) => {
					record(rig,flow);
					rig.Recorder.EndEarly(DictationRecorderEnd.DeviceLost);
				} },
				new WindowState { Name="09-disk-full",Buttons="Send|Dictate Again",ButtonLeft="Throw Away",ActionReach=(rig,flow) => {
					record(rig,flow);
					rig.Recorder.EndEarly(DictationRecorderEnd.WriteFailed);
				} },
				new WindowState { Name="10-sending",Buttons="",ActionReach=(rig,flow) => {
					record(rig,flow);
					rig.IsHeld=true;
					flow.StopAndSend();
				} },
				new WindowState { Name="11-transcribing",Buttons="Close",ActionReach=wait },
				new WindowState { Name="12-waiting-computer-busy",Buttons="Close",ActionReach=(rig,flow) => {
					rig.Fake.Transcriber.State="PausedForOtherProgram";
					wait(rig,flow);
				} },
				new WindowState { Name="13-waiting-longest",Buttons="Close",ActionReach=(rig,flow) => {
					rig.Fake.Transcriber.State="Offline";
					rig.Fake.Transcriber.Problem="FolderUnreachable";
					flow.Start("");
					rig.Recorder.Elapsed=DictationJobFlow.LimitStop;
					rig.Recorder.SecondsWritten=(int)DictationJobFlow.LimitStop.TotalSeconds;
					flow.Tick();

				} },
				new WindowState { Name="14-ready",Buttons="Add to Note|Dictate Again|Play",ButtonLeft="Throw Away",ActionReach=(rig,flow) => ready(rig,flow,TextShort) },
				new WindowState { Name="15-ready-long-text",Buttons="Add to Note|Dictate Again|Play",ButtonLeft="Throw Away",
					ActionReach=(rig,flow) => ready(rig,flow,string.Join("\n\n",Enumerable.Repeat(TextShort,6))) },
				new WindowState { Name="16-ready-not-thrown-away",Buttons="Add to Note|Dictate Again|Play",ButtonLeft="Throw Away",ActionReach=(rig,flow) => {
					ready(rig,flow,TextShort);
					rig.Fake.HashSetDown.Add("discard");
				},ActionShown=x => {
					x.Press("Throw Away");
					x.Press("Throw Away");
				} },
				new WindowState { Name="17-throw-away",Buttons="Keep It",ButtonLeft="Throw Away",ActionReach=(rig,flow) => ready(rig,flow,TextShort),
					ActionShown=x => x.Press("Throw Away") },
				new WindowState { Name="18-ready-no-note",Buttons="Copy Text|Dictate Again|Play",ButtonLeft="Throw Away",ActionReach=(rig,flow) => ready(rig,flow,TextShort),
					ActionOptions=x => x.CanAddToNote=false,ActionShown=x => x.Notice(DictationTexts.Copied) },
				new WindowState { Name="25-ready-note-saved-without-it",Buttons="Add to Note|Dictate Again|Play",ButtonLeft="Throw Away",
					ActionReach=(rig,flow) => ready(rig,flow,TextShort),ActionShown=x => x.Notice(DictationTexts.NotInNote) },
				new WindowState { Name="26-ready-closing-with-changes",Buttons="Add to Note|Go Back",ButtonLeft="Close Without the Changes",
					ActionReach=(rig,flow) => ready(rig,flow,TextShort),ActionShown=x => {
						Correct(x);
						Close(x);
					} },
				new WindowState { Name="27-ready-no-note-closing-with-changes",Buttons="Copy Text|Go Back",ButtonLeft="Close Without the Changes",
					ActionReach=(rig,flow) => ready(rig,flow,TextShort),ActionOptions=x => x.CanAddToNote=false,ActionShown=x => {
						Correct(x);
						Close(x);
					} },
				new WindowState { Name="28-dictate-again-with-changes",Buttons="Go Back",ButtonLeft="Dictate Again",ActionReach=(rig,flow) => ready(rig,flow,TextShort),
					ActionShown=x => {
						Correct(x);
						x.Press("Dictate Again");
					} },
				new WindowState { Name="29-closed-elsewhere-with-changes",Buttons="Copy Text|Close",ActionReach=(rig,flow) => {
					ready(rig,flow,TextShort);
					rig.Fake.SetState(flow.Job!.JobNum,"Expired");
					_actionClosedElsewhere=() => rig.Events.Send("speech.job.expired",flow.Job.JobNum);
				},ActionShown=x => {
					Correct(x);
					_actionClosedElsewhere!();
				} },
				new WindowState { Name="30-not-finished-saving",Buttons="Retry",ButtonLeft="Throw Away",ActionReach=(rig,flow) => {
					rig.ActionRecorderMade=x => x.IsFileHeldAtEnd=true;
					wait(rig,flow);
					rig.Recorder.LetFileGo();
				} },
				new WindowState { Name="31-ready-heard-from-a-passage",Buttons="Add to Note|Dictate Again|Stop",ButtonLeft="Throw Away",ActionReach=(rig,flow) => {
					wait(rig,flow);
					rig.Fake.Transcribe(flow.Job!.JobNum,TextShort,TextShort.Split(". ").Select((x,i) => (x,i*4m,i*4m+3)));
					rig.Events.Send("speech.job.transcribed",flow.Job.JobNum);
				},ActionOptions=x => x.SoundOutput=new FakeSoundOutput(),ActionShown=x => DictationDraftWindowGallery.ClickText(x,"textTranscript",
					TextShort.IndexOf("rubber dam",StringComparison.Ordinal)) },
				new WindowState { Name="19-failed-nothing-heard",Buttons="Dictate Again",ButtonLeft="Throw Away",ActionReach=(rig,flow) => fail(rig,flow,"no_speech") },
				new WindowState { Name="20-failed-computer",Buttons="Retry",ButtonLeft="Throw Away",ActionReach=(rig,flow) => fail(rig,flow,"engine_error") },
				new WindowState { Name="21-not-sent",Buttons="Retry",ButtonLeft="Throw Away",ActionReach=(rig,flow) => {
					rig.Fake.HashSetDown.Add("create");
					wait(rig,flow);
				} },
				new WindowState { Name="22-microphone-in-use",Buttons="Dictate Again|Close",ActionReach=(rig,flow) => {
					rig.StartProblem="Another program is using the microphone. Close it, then dictate again.";
					flow.Start("");
				} },
				new WindowState { Name="23-button-refused",Buttons="Close",ActionReach=(rig,flow) => flow.Refuse(DictationVisitNote.TextNone),ActionOptions=x => {
					x.Where="Dictation";
					x.ListSpeakers.Clear();
				} },
				new WindowState { Name="24-long-names",Buttons="Stop and Send|Pause",ButtonLeft="Cancel",ActionReach=record,ActionOptions=x => {
					x.PatientName="Alexandria \"Alexandra\" Example-Sampleton-Placeholder III";
					x.Where="Added to a signed note, #A,B,C,D,E,F,G,H,I,J D9999, 12/21/2026";
					x.ListSpeakers[1]=new KeyValuePair<long,string>(4,"Bartholomew Example-Sampleton, DDS, MS");
				} },
			};
		}

		///<summary>The window of a state, laid out as it opens.</summary>
		private static FrmDictation Build(DictationRig rig,WindowState windowState) {
			DictationJobFlow flow=rig.MakeFlow(new DictationTarget(DictationPlaceKind.GroupNote,DictationRig.PatNum,DictationRig.ProcNum));
			flow.ProvNum=4;
			DictationWindowOptions options=new DictationWindowOptions(flow) {
				PatientName="Jane Sample",Where="Group note, 12/21/2026",
				ListSpeakers=new List<KeyValuePair<long,string>> { new KeyValuePair<long,string>(3,"Alex Example, DDS"),
					new KeyValuePair<long,string>(4,"Robin Specimen, DMD") },
			};
			windowState.ActionOptions?.Invoke(options);
			windowState.ActionReach(rig,flow);
			FrmDictation frmDictation=new FrmDictation(options);
			WpfGalleryKit.RaiseLoad(frmDictation);
			WpfGalleryKit.LayOut(frmDictation);
			windowState.ActionShown?.Invoke(frmDictation);
			frmDictation.RefreshSpeaker();//draws again, now that the level's bar has its width
			return frmDictation;
		}

		///<summary>Lets go of everything, so the rig's folder can be deleted.</summary>
		private static void End(DictationRig rig,FrmDictation frmDictation) {
			rig.IsHeld=false;
			rig.RunBackground();
			frmDictation.CloseNow();
			frmDictation.Flow.Dispose();
		}

		private static string GetButtons(FrmDictation frmDictation) {
			return string.Join("|",new[] { "butFirst","butSecond","butThird" }.Select(x => (WpfControls.UI.Button)frmDictation.FindName(x)).Where(x => x.Visible)
				.Select(x => x.Text));
		}

		[TestMethod]
		public void EveryState_IsLaidOutWhole_WithItsButtons() {
			WpfGalleryKit.RunSta(() => {
				List<string> listProblems=new List<string>();
				foreach(WindowState windowState in GetStates()) {
					using DictationRig rig=new DictationRig();
					FrmDictation frmDictation=Build(rig,windowState);
					listProblems.AddRange(WpfGalleryKit.Audit(frmDictation).Select(x => windowState.Name+": "+x));
					if(GetButtons(frmDictation)!=windowState.Buttons) {
						listProblems.Add(windowState.Name+": the buttons are "+GetButtons(frmDictation));
					}
					WpfControls.UI.Button butLeft=(WpfControls.UI.Button)frmDictation.FindName("butLeft");
					if((butLeft.Visible ? butLeft.Text : "")!=windowState.ButtonLeft) {
						listProblems.Add(windowState.Name+": the button at the left is "+(butLeft.Visible ? butLeft.Text : "none"));
					}
					End(rig,frmDictation);
				}
				Assert.AreEqual(0,listProblems.Count,string.Join("\n",listProblems));
			});
		}

		[TestMethod]
		public void MyDictations_IsLaidOutWhole() {
			WpfGalleryKit.RunSta(() => {
				foreach(string state in new[] { "list","empty","not-answering" }) {
					List<string> listProblems=WpfGalleryKit.Audit(BuildMyDictations(state));
					Assert.AreEqual(0,listProblems.Count,state+": "+string.Join("\n",listProblems));
				}
			});
		}

		private static FrmMyDictations BuildMyDictations(string state) {
			DateTimeOffset dateTimeNow=new DateTimeOffset(2026,12,21,15,30,0,TimeSpan.Zero);
			List<SpeechJob> listJobs=new List<SpeechJob> {
				MakeJob(501,"Ready",12,dateTimeNow.AddMinutes(-12),42,null),
				MakeJob(502,"Ready",13,dateTimeNow.AddDays(-6).AddHours(2),95,null),
				MakeJob(503,"Transcribing",14,dateTimeNow.AddMinutes(-2),305,null),
				MakeJob(504,"Failed",15,dateTimeNow.AddHours(-3),20,"no_speech"),
				MakeJob(505,"Failed",16,dateTimeNow.AddDays(-1),61,"engine_error"),
			};
			Dictionary<long,string> dictNames=new Dictionary<long,string> { { 12,"Jane Sample" },{ 13,"Sam Example" },{ 14,"Alexandria Example-Sampleton" },
				{ 15,"Robin Specimen" },{ 16,"Alex Placeholder" },{ 17,"Kim Fictional" } };
			DictationUnsent dictationUnsent=new DictationUnsent { Id=DictationFolder.MakeId(),PatNum=17,ProcNum=99,Kind="GroupNote",Seconds=73,
				DateTimeCreated=dateTimeNow.AddHours(-4) };
			Func<OpenPmsDentalBusiness.Api.Speech.DictationTarget,string> funcWhere=x => x.Kind==DictationPlaceKind.AppendNote ? "Added to a signed note, 12/18" : "Group note, 12/21";
			MyDictationsUi myDictationsUi=new MyDictationsUi {
				FuncShowList=() => state!="list" ? new List<MyDictationsShow> { new MyDictationsShow(0,"Mine") }
					: new List<MyDictationsShow> { new MyDictationsShow(0,"Mine"),new MyDictationsShow(4,"Robin Specimen, DMD") },
				FuncRows=x => state=="empty" ? new List<MyDictationRow>() : MyDictationsLogic.GetUnsentRows(new[] { dictationUnsent },7,y => dictNames[y],funcWhere,
					dateTimeNow,TimeZoneInfo.Utc,System.Globalization.CultureInfo.GetCultureInfo("en-US"))
					.Concat(MyDictationsLogic.GetRows(listJobs,0,7,3,Array.Empty<long>(),y => dictNames[y],funcWhere,dateTimeNow,TimeZoneInfo.Utc,
						System.Globalization.CultureInfo.GetCultureInfo("en-US"))).ToList(),
				FuncMessage=() => state=="not-answering" ? SpeechEntry.TextNotAnswering : "",
			};
			FrmMyDictations frmMyDictations=new FrmMyDictations(myDictationsUi);
			WpfGalleryKit.RaiseLoad(frmMyDictations);
			WpfGalleryKit.LayOut(frmMyDictations);
			if(state=="list") {
				((WpfControls.UI.Grid)frmMyDictations.FindName("gridMain")).SetSelected(2);
				frmMyDictations.RefreshRows();
			}
			return frmMyDictations;
		}

		private static SpeechJob MakeJob(long jobNum,string state,long patNum,DateTimeOffset dateTimeCreated,int seconds,string? reason) {
			return new SpeechJob { JobNum=jobNum,State=state,Kind="Note",PatNum=patNum,AuthorUserNum=7,DateTimeCreated=dateTimeCreated,AudioSeconds=seconds,
				DateTimeExpires=dateTimeCreated.AddDays(7),Failure=reason==null ? null : new SpeechFailure { Reason=reason },
				Place=new SpeechPlace { Window=jobNum==502 ? "FormProcNoteAppend" : "FormProcGroup",Field="Note" } };
		}

		[TestMethod]
		public void Gallery_DictationWindows_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrWhiteSpace(folder)) {
				Assert.Inconclusive("Opt-in: set "+VARIABLE_FOLDER+" to a folder.");
			}
			Directory.CreateDirectory(folder);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					Assert.Inconclusive("WPF draws nothing in this session (disconnected or locked).");
				}
				foreach(float scale in new[] { 1f,1.5f }) {
					string suffix="-"+(int)Math.Round(scale*100)+".png";
					foreach(WindowState windowState in GetStates()) {
						using DictationRig rig=new DictationRig();
						FrmDictation frmDictation=Build(rig,windowState);
						WpfGalleryKit.Render(frmDictation,Path.Combine(folder,"dictation-"+windowState.Name+suffix),scale);
						End(rig,frmDictation);
					}
					foreach(string state in new[] { "list","empty","not-answering" }) {
						WpfGalleryKit.Render(BuildMyDictations(state),Path.Combine(folder,"my-dictations-"+state+suffix),scale);
					}
				}
			});
		}
	}
}

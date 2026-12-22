// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): the Record Visit window in every state, the review of a
// visit's note, and the answer asked anew from Medical: the real windows over the real flow and the fake API. Always: each state's layout (nothing cut,
// nothing over another, nothing outside the window) and its buttons, and what a press does. Opt-in, the gallery: OPMS_VISITS_GALLERY names the folder; each
// state is drawn off screen at 100% and 150%. Run it alone (WpfGalleryKit.RendersWpf). Nothing is shown, no microphone is opened. Fictional patients only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class VisitWindowGallery {
		public const string VARIABLE_FOLDER="OPMS_VISITS_GALLERY";
		private const string _consentText="We would like to record what we say in your visits, so that your dentist can listen to you instead of typing. The recording is "
			+"turned into a note for your chart and then deleted. You can say no, and you can change your mind at any time: your care does not depend on it.";
		private const string _announcement="Before we begin: I would like to record this visit so I can listen instead of typing. The recording becomes a note in the chart and is "
			+"then deleted. Is that all right with everyone in the room?";

		///<summary>A state: its name, its buttons from the right (the two large ones first), the one at the left, and how it is reached.</summary>
		private sealed class WindowState {
			public string Name="";
			public string Buttons="";
			public string ButtonLeft="";
			public bool IsAgreed=true;
			public Action<VisitRig> ActionRig=x => { };
			public Action<VisitRig,VisitRecordingFlow> ActionReach=(x,y) => { };
			public Action<FrmVisit>? ActionShown;
		}

		private static void Announce(VisitRig rig,VisitRecordingFlow flow) {
			flow.Start("");
			rig.Pass(flow,TimeSpan.FromSeconds(10));
		}

		private static void Record(VisitRig rig,VisitRecordingFlow flow) {
			Announce(rig,flow);
			flow.AnswerEveryoneAgreed(true);
			rig.Rig.Recorder.Elapsed=new TimeSpan(0,12,36);
			rig.Rig.Recorder.SecondsWritten=761;
			rig.Pass(flow,TimeSpan.FromSeconds(5));
		}

		private static List<WindowState> GetStates() {
			return new List<WindowState> {
				new WindowState { Name="01-checking",Buttons="Close",ActionReach=(rig,flow) => {
					rig.Rig.IsHeld=true;
					flow.Start("");
				} },
				new WindowState { Name="02-consent-first",Buttons="Agreed|Declined",ButtonLeft="Not Now",IsAgreed=false,ActionReach=(rig,flow) => flow.Start("") },
				new WindowState { Name="03-consent-text-changed",Buttons="Agreed|Declined",ButtonLeft="Not Now",IsAgreed=false,
					ActionRig=x => x.Rig.Fake.AddConsent(VisitRig.PatNum,true,VisitRig.ConsentVersion-1),ActionReach=(rig,flow) => flow.Start("") },
				new WindowState { Name="04-consent-saving",Buttons="",IsAgreed=false,ActionReach=(rig,flow) => {
					flow.Start("");
					rig.Rig.IsHeld=true;
					flow.AnswerConsent(VisitConsentAnswer.Agreed);
				} },
				new WindowState { Name="05-consent-not-saved",Buttons="Agreed|Declined",ButtonLeft="Not Now",IsAgreed=false,ActionReach=(rig,flow) => {
					flow.Start("");
					rig.Rig.Fake.HasConsents=false;
					flow.AnswerConsent(VisitConsentAnswer.Agreed);
				} },
				new WindowState { Name="06-consent-declined",Buttons="Close",IsAgreed=false,ActionReach=(rig,flow) => {
					flow.Start("");
					flow.AnswerConsent(VisitConsentAnswer.Declined);
				} },
				new WindowState { Name="07-refused-declined-before",Buttons="Try Again|Close",IsAgreed=false,ActionRig=x => x.Rig.Fake.AddConsent(VisitRig.PatNum,false,VisitRig.ConsentVersion),
					ActionReach=(rig,flow) => flow.Start("") },
				new WindowState { Name="08-refused-drafts-off",Buttons="Try Again|Close",ActionRig=x => x.Settings=MakeSettings(areDraftsOn:false),ActionReach=(rig,flow) => flow.Start("") },
				new WindowState { Name="09-refused-no-consent-text",Buttons="Try Again|Close",ActionRig=x => x.Settings=MakeSettings(consentText:""),
					ActionReach=(rig,flow) => flow.Start("") },
				new WindowState { Name="10-refused-disk-full",Buttons="Try Again|Close",ActionRig=x => x.BytesFree=1000,ActionReach=(rig,flow) => flow.Start("") },
				new WindowState { Name="11-announcing",Buttons="Yes, Everyone Agreed|No, Stop and Delete",ActionReach=Announce },
				new WindowState { Name="12-announcing-time-nearly-up",Buttons="Yes, Everyone Agreed|No, Stop and Delete",ActionReach=(rig,flow) => {
					Announce(rig,flow);
					rig.Pass(flow,flow.AnswerLeft-TimeSpan.FromSeconds(12));
				} },
				new WindowState { Name="13-announcing-other-patient",Buttons="Yes, Everyone Agreed|No, Stop and Delete",ActionReach=(rig,flow) => {
					Announce(rig,flow);
					flow.SelectPatient(VisitRig.PatNumOther);
				} },
				new WindowState { Name="14-recording",Buttons="Stop|Pause",ButtonLeft="Stop and Delete",ActionReach=Record },
				new WindowState { Name="15-recording-no-sound",Buttons="Stop|Pause",ButtonLeft="Stop and Delete",ActionReach=(rig,flow) => {
					Record(rig,flow);
					rig.Pass(flow,TimeSpan.FromSeconds(20),isSilent:true);
				} },
				new WindowState { Name="16-recording-limit-near",Buttons="Stop|Pause",ButtonLeft="Stop and Delete",ActionReach=(rig,flow) => {
					Record(rig,flow);
					rig.Rig.Recorder.Elapsed=new TimeSpan(0,56,10);
					rig.Pass(flow,TimeSpan.FromSeconds(5));
				} },
				new WindowState { Name="17-paused",Buttons="Stop|Resume",ButtonLeft="Stop and Delete",ActionReach=(rig,flow) => {
					Record(rig,flow);
					flow.Pause();
				} },
				new WindowState { Name="18-resumed-line-to-say",Buttons="Stop|Pause",ButtonLeft="Stop and Delete",ActionReach=(rig,flow) => {
					Record(rig,flow);
					flow.Pause();
					flow.Resume();
					rig.Pass(flow,TimeSpan.FromSeconds(5));
				} },
				new WindowState { Name="19-paused-for-dictation",Buttons="Stop",ButtonLeft="Stop and Delete",ActionReach=(rig,flow) => {
					Record(rig,flow);
					flow.BeginOther(VisitOtherMode.Dictation);
				} },
				new WindowState { Name="20-other-patient",Buttons="Stop|Keep Recording",ButtonLeft="Stop and Delete",ActionReach=(rig,flow) => {
					Record(rig,flow);
					flow.SelectPatient(VisitRig.PatNumOther);
					rig.Pass(flow,TimeSpan.FromSeconds(15));
				} },
				new WindowState { Name="21-other-patient-paused",Buttons="Stop|Keep Recording",ButtonLeft="Stop and Delete",ActionReach=(rig,flow) => {
					Record(rig,flow);
					flow.SelectPatient(VisitRig.PatNumOther);
					rig.Pass(flow,TimeSpan.FromSeconds(65));
				} },
				new WindowState { Name="22-paused-bar-not-shown",Buttons="Stop",ButtonLeft="Stop and Delete",ActionReach=(rig,flow) => {
					Record(rig,flow);
					flow.SetNotShown(VisitTexts.GetNotShown("Example Window"));
				} },
				new WindowState { Name="23-paused-locked",Buttons="Stop",ButtonLeft="Stop and Delete",ActionReach=(rig,flow) => {
					Record(rig,flow);
					flow.SetNotShown(VisitTexts.Locked);
				} },
				new WindowState { Name="24-stop-and-delete",Buttons="Keep Recording",ButtonLeft="Stop and Delete",ActionReach=Record,ActionShown=x => x.Press("Stop and Delete") },
				new WindowState { Name="25-sending",Buttons="Close",ButtonLeft="Stop and Delete",ActionReach=(rig,flow) => {
					Record(rig,flow);
					rig.Rig.IsHeld=true;
					flow.Stop();
				} },
				new WindowState { Name="26-not-sent",Buttons="Retry|Close",ButtonLeft="Throw Away",ActionReach=NotSent },
				new WindowState { Name="27-not-sent-throw-away",Buttons="Keep It",ButtonLeft="Throw Away",ActionReach=NotSent,ActionShown=x => x.Press("Throw Away") },
				new WindowState { Name="28-sent",Buttons="Review Note|Close",ActionReach=(rig,flow) => {
					Record(rig,flow);
					flow.Stop();
				} },
				new WindowState { Name="29-sent-time-limit",Buttons="Review Note|Close",ActionReach=(rig,flow) => {
					Record(rig,flow);
					rig.Rig.Recorder.Elapsed=new TimeSpan(1,0,0);
					rig.Rig.Recorder.SecondsWritten=3600;
					flow.Tick();
				} },
				new WindowState { Name="30-sent-appointment-complete",Buttons="Review Note|Close",ActionReach=(rig,flow) => {
					Record(rig,flow);
					rig.SetAppointment(ApptStatus.Complete);
					flow.ReadAppointment();
				} },
				new WindowState { Name="31-sent-microphone-lost",Buttons="Review Note|Close",ActionReach=(rig,flow) => {
					Record(rig,flow);
					rig.Rig.Recorder.EndEarly(DictationRecorderEnd.DeviceLost);
				} },
				new WindowState { Name="32-not-everyone-agreed",Buttons="Close",ActionReach=(rig,flow) => {
					Announce(rig,flow);
					flow.AnswerEveryoneAgreed(false);
				} },
				new WindowState { Name="33-not-answered",Buttons="Close",ActionReach=(rig,flow) => {
					Announce(rig,flow);
					rig.Pass(flow,TimeSpan.FromMinutes(3));
				} },
				new WindowState { Name="35-locked-before-the-yes",Buttons="Close",ActionReach=(rig,flow) => {
					Announce(rig,flow);
					flow.SetNotShown(VisitTexts.Locked,isGoingOn:false);
				} },
				new WindowState { Name="36-bar-not-shown-before-the-yes",Buttons="Close",ActionReach=(rig,flow) => {
					Announce(rig,flow);
					flow.SetNotShown(VisitTexts.GetNotShown("Example Window"));
				} },
				new WindowState { Name="37-refused-other-copy",Buttons="Try Again|Close",ActionRig=x => x.OtherRecording=VisitTexts.OtherCopy,ActionReach=(rig,flow) => flow.Start("") },
				new WindowState { Name="38-refused-locked-meanwhile",Buttons="Try Again|Close",ActionReach=(rig,flow) => {
					flow.SetNotShown(VisitTexts.Locked,isGoingOn:false);
					flow.Start("");
				} },
				new WindowState { Name="39-paused-asleep",Buttons="Stop",ButtonLeft="Stop and Delete",ActionReach=(rig,flow) => {
					Record(rig,flow);
					flow.SetNotShown(VisitTexts.Asleep,isGoingOn:false);
				} },
				new WindowState { Name="40-review-note-behind-a-window",Buttons="Review Note|Close",ActionReach=(rig,flow) => {
					Record(rig,flow);
					flow.Stop();
				},ActionShown=x => x.Press("Review Note") },
				new WindowState { Name="34-declined-while-recording",Buttons="Close",ActionReach=(rig,flow) => {
					Record(rig,flow);
					rig.Rig.Fake.AddConsent(VisitRig.PatNum,false,VisitRig.ConsentVersion);
					flow.ReadConsent();
				} },
			};
		}

		private static void NotSent(VisitRig rig,VisitRecordingFlow flow) {
			Record(rig,flow);
			Directory.Delete(rig.Rig.FolderShare,recursive:true);
			flow.Stop();
			Directory.CreateDirectory(rig.Rig.FolderShare);
		}

		private static VisitSettings MakeSettings(string consentText=_consentText,bool areDraftsOn=true) {
			return VisitRig.MakeSettings(consentText,announcement:_announcement,areDraftsOn:areDraftsOn);
		}

		private static FrmVisit Build(VisitRig rig,WindowState windowState,string patientName="Jane Sample") {
			rig.Settings=MakeSettings();
			windowState.ActionRig(rig);
			VisitRecordingFlow flow=rig.MakeFlow();
			VisitConsent? visitConsentShown=null;
			FrmVisit frmVisit=new FrmVisit(new VisitWindowOptions(flow) { PatientName=patientName,Where="Consultation, 12/21/2026 9:00 AM",
				FuncReviewProblem=() => "Finish \"Edit Appointment - Jane Sample\" first.",
				FuncConsentLine=x => {
					visitConsentShown=x;
					return x.GetLine("Alex",System.Globalization.CultureInfo.GetCultureInfo("en-US"),TimeZoneInfo.Utc);
				} });
			windowState.ActionReach(rig,flow);
			WpfGalleryKit.RaiseLoad(frmVisit);
			WpfGalleryKit.LayOut(frmVisit);
			windowState.ActionShown?.Invoke(frmVisit);
			WpfGalleryKit.LayOut(frmVisit);
			return frmVisit;
		}

		private static void End(VisitRig rig,FrmVisit frmVisit) {
			rig.Rig.IsHeld=false;
			rig.Rig.RunBackground();
			frmVisit.CloseNow();
			frmVisit.Flow.Dispose();
		}

		private static string GetButtons(System.Windows.FrameworkElement frm,params string[] arrayNames) {
			return string.Join("|",arrayNames.Select(x => (WpfControls.UI.Button)frm.FindName(x)).Where(x => x.Visible && x.IsEnabled).Select(x => x.Text));
		}

		[TestMethod]
		public void RecordVisit_EveryState_IsLaidOutWhole_WithItsButtons() {
			WpfGalleryKit.RunSta(() => {
				List<string> listProblems=new List<string>();
				foreach(WindowState windowState in GetStates()) {
					using VisitRig rig=new VisitRig(windowState.IsAgreed);
					FrmVisit frmVisit=Build(rig,windowState);
					listProblems.AddRange(WpfGalleryKit.Audit(frmVisit).Select(x => windowState.Name+": "+x));
					string buttons=GetButtons(frmVisit,"butYes","butNo","butFirst","butSecond");
					if(buttons!=windowState.Buttons) {
						listProblems.Add(windowState.Name+": the buttons are "+buttons);
					}
					if(GetButtons(frmVisit,"butLeft")!=windowState.ButtonLeft) {
						listProblems.Add(windowState.Name+": the button at the left is "+GetButtons(frmVisit,"butLeft"));
					}
					End(rig,frmVisit);
				}
				Assert.AreEqual(0,listProblems.Count,string.Join("\n",listProblems));
			});
		}

		[TestMethod]
		public void RecordVisit_NoKeyAnswers_AndTheQuestionKeepsItsWindow() {
			WpfGalleryKit.RunSta(() => {
				using VisitRig rig=new VisitRig();
				FrmVisit frmVisit=Build(rig,GetStates().Single(x => x.Name.StartsWith("11")));
				foreach(System.Windows.Input.Key key in new[] { System.Windows.Input.Key.Enter,System.Windows.Input.Key.Escape,System.Windows.Input.Key.Y,System.Windows.Input.Key.Space }) {
					System.Windows.Input.KeyEventArgs keyEventArgs=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
						new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("keys")),0,key) { RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent };
					frmVisit.RaiseEvent(keyEventArgs);
				}
				Assert.AreEqual(VisitFlowState.Announcing,frmVisit.Flow.State);
				System.ComponentModel.CancelEventArgs e=new System.ComponentModel.CancelEventArgs();
				typeof(FrmVisit).GetMethod("FrmVisit_FormClosing",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(frmVisit,new object?[] { frmVisit,e });
				Assert.IsTrue(e.Cancel,"The X does not leave the question open and unseen.");
				Assert.AreEqual(VisitTexts.AnswerHere,((WpfControls.UI.Label)frmVisit.FindName("labelFoot")).Text);
				Assert.IsTrue(frmVisit.Press(VisitTexts.Yes));
				Assert.AreEqual(VisitFlowState.Recording,frmVisit.Flow.State);
				End(rig,frmVisit);
			});
		}

		[TestMethod]
		public void ReviewNote_ThatHasToWait_KeepsItsWindow() {
			WpfGalleryKit.RunSta(() => {
				using VisitRig rig=new VisitRig();
				FrmVisit frmVisit=Build(rig,GetStates().Single(x => x.Name.StartsWith("28")));
				string problem="Finish \"Edit Claim\" first.";
				List<long> listOpened=new List<long>();
				VisitWindowOptions visitWindowOptions=(VisitWindowOptions)typeof(FrmVisit).GetField("_options",System.Reflection.BindingFlags.Instance
					| System.Reflection.BindingFlags.NonPublic)!.GetValue(frmVisit)!;
				visitWindowOptions.FuncReviewProblem=() => problem;
				visitWindowOptions.ActionReviewNote=listOpened.Add;
				bool isEnded=false;
				frmVisit.Ended+=() => isEnded=true;
				Assert.IsTrue(frmVisit.Press("Review Note"));
				StringAssert.StartsWith(((WpfControls.UI.Label)frmVisit.FindName("labelStatus")).Text,problem);
				Assert.IsFalse(isEnded);
				Assert.AreEqual(0,listOpened.Count);
				problem="";
				Assert.IsTrue(frmVisit.Press("Review Note"),"It can be pressed again.");
				Assert.IsTrue(isEnded);
				CollectionAssert.AreEqual(new[] { frmVisit.Flow.JobNum },listOpened);
				End(rig,frmVisit);
			});
		}

		#region The review
		private static readonly string[] _arrayReviewStates={ "01-waiting","02-transcription-computer-off","03-making","04-to-check","05-sentence-looked-at","06-tick-marked",
			"07-all-ticked","08-left-out-and-corrected","09-no-note-to-add-to","10-failed-try-again","11-throw-away","12-closed-elsewhere","13-nothing-heard","14-other-appointments-note" };

		private static FrmVisitReview BuildReview(VisitRig rig,string state,string patientName="Jane Sample") {
			rig.Rig.Fake.FuncDraft=(x,y) => VisitNoteKit.Example();
			bool isReady=!state.StartsWith("01") && !state.StartsWith("02") && !state.StartsWith("13");
			if(state.StartsWith("02")) {
				rig.Rig.Fake.Transcriber.State="Offline";
			}
			SpeechJob speechJob=rig.Rig.Fake.Add(DictationRig.UserNum,isReady ? "Ready" : state.StartsWith("13") ? "Failed" : "Pending",x => {
				x.Kind=SpeechClient.KindAmbient;
				x.PatNum=VisitRig.PatNum;
				x.AptNum=VisitRig.AptNum;
				x.Transcript=isReady ? VisitNoteKit.Said : null;
				x.Failure=state.StartsWith("13") ? new SpeechFailure { Reason="no_speech" } : null;
			});
			if(state.StartsWith("10")) {
				rig.Rig.Fake.FuncDraft=(x,y) => new System.Text.Json.Nodes.JsonObject();
			}
			DictationJobFlow flow=rig.Rig.MakeFlow(new DictationTarget(DictationPlaceKind.Unknown,VisitRig.PatNum,0,VisitRig.AptNum));
			bool isHeldForNote=state.StartsWith("03");
			FrmVisitReview frmVisitReview=new FrmVisitReview(new VisitReviewWindowOptions(flow,x => {
				rig.Rig.IsHeld=isHeldForNote;
				return new VisitNoteReview(x,new VisitNoteOptions(rig.Rig.Client) { ActionBackground=rig.Rig.InBackground,ActionInvoke=rig.Rig.OnUi,ActionLog=rig.Rig.ListLog.Add });
			}) {
				PatientName=patientName,Where="Recorded visit, 12/21/2026",FuncAddToNote=x => state.StartsWith("09") ? VisitTexts.NoVisitNote+VisitTexts.NoVisitNoteTodo
					: state.StartsWith("14") ? VisitTexts.OtherVisitsNote : "",
				FuncGetText=x => x.GetText("Jane"),
			});
			WpfGalleryKit.RaiseLoad(frmVisitReview);
			flow.OpenJob(speechJob.JobNum);
			WpfGalleryKit.LayOut(frmVisitReview);
			VisitNoteReview? visitNoteReview=frmVisitReview.Review;
			switch(state.Substring(0,2)) {
				case "05":
					((WpfControls.UI.Grid)frmVisitReview.FindName("gridChecks")).SetSelected(0);
					frmVisitReview.Panels[0].TextNote.Select(40,0);
					break;
				case "06":
					Tick(frmVisitReview,VisitSectionKind.PlanDiscussed);
					break;
				case "07":
				case "09":
				case "14":
					frmVisitReview.Press(FrmVisitReview.TextTickAll);
					Tick(frmVisitReview,VisitSectionKind.PlanDiscussed);
					frmVisitReview.Press("It Is Right");
					if(!state.StartsWith("07")) {
						frmVisitReview.Press("Add to Note");
					}
					break;
				case "08":
					visitNoteReview!.LeaveOut(VisitSectionKind.PlanDiscussed);
					visitNoteReview.SetText(VisitSectionKind.Complaint,"Pain in the upper left when chewing, since two weeks.");
					frmVisitReview.Press(FrmVisitReview.TextTickAll);
					break;
				case "11":
					frmVisitReview.Press("Throw Away");
					break;
				case "12":
					rig.Rig.Client.DiscardJob(speechJob.JobNum);
					rig.Rig.Events.Send("speech.job.discarded",speechJob.JobNum);
					break;
			}
			WpfGalleryKit.LayOut(frmVisitReview);
			return frmVisitReview;
		}

		private static void Tick(FrmVisitReview frmVisitReview,VisitSectionKind visitSectionKind) {
			typeof(FrmVisitReview).GetMethod("Tick",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
				.Invoke(frmVisitReview,new object[] { visitSectionKind });
		}

		private static void End(VisitRig rig,FrmVisitReview frmVisitReview) {
			rig.Rig.IsHeld=false;
			rig.Rig.RunBackground();
			frmVisitReview.CloseNow();
			frmVisitReview.Review?.Dispose();
		}

		private static string GetReviewButtons(string state) {
			switch(state.Substring(0,2)) {
				case "01": case "02": return "Close|";
				case "03": return "Close|Throw Away";
				case "04": case "05": return "Tick What Is Not Marked|Throw Away";
				case "06": return "It Is Right|Go Back|";
				case "07": case "08": return "Add to Note|Throw Away";
				case "09": case "14": return "Add to Note|Copy Text|Throw Away";
				case "11": return "Keep It|Throw Away";
				case "12": return "Close|";
				default: return "Close|Throw Away";
			}
		}

		[TestMethod]
		public void Review_EveryState_IsLaidOutWhole_WithItsButtons() {
			WpfGalleryKit.RunSta(() => {
				List<string> listProblems=new List<string>();
				foreach(string state in _arrayReviewStates) {
					using VisitRig rig=new VisitRig();
					FrmVisitReview frmVisitReview=BuildReview(rig,state);
					listProblems.AddRange(WpfGalleryKit.Audit(frmVisitReview).Select(x => state+": "+x));
					string buttons=GetButtons(frmVisitReview,"butFirst","butSecond");
					buttons+="|"+GetButtons(frmVisitReview,"butLeft");
					if(buttons.TrimEnd('|')!=GetReviewButtons(state).TrimEnd('|')) {
						listProblems.Add(state+": the buttons are "+buttons);
					}
					foreach(VisitSectionPanel visitSectionPanel in frmVisitReview.Panels.Where(x => x.ActualWidth>0)) {
						if(!visitSectionPanel.IsTextWhole) {
							listProblems.Add(state+": "+visitSectionPanel.Kind+" is not as high as its text.");
						}
						if(visitSectionPanel.Check.ActualWidth+visitSectionPanel.LabelMarks.ActualWidth+visitSectionPanel.ButtonLeaveOut.ActualWidth>visitSectionPanel.ActualWidth+0.5) {
							listProblems.Add(state+": the head of "+visitSectionPanel.Kind+" does not fit.");
						}
					}
					End(rig,frmVisitReview);
				}
				Assert.AreEqual(0,listProblems.Count,string.Join("\n",listProblems));
			});
		}

		[TestMethod]
		public void Review_TickLeaveOutAndAdd_AreTheReviewsOwn() {
			WpfGalleryKit.RunSta(() => {
				using VisitRig rig=new VisitRig();
				FrmVisitReview frmVisitReview=BuildReview(rig,"04-to-check");
				VisitNoteReview visitNoteReview=frmVisitReview.Review!;
				Assert.IsFalse(frmVisitReview.Press("Add to Note"),"Nothing is ticked yet.");
				Assert.AreEqual(4,frmVisitReview.Panels.Count);
				VisitSectionPanel panelPlan=frmVisitReview.Panels.Single(x => x.Kind==VisitSectionKind.PlanDiscussed);
				Assert.AreEqual("1 sentence to check",panelPlan.LabelMarks.Text);
				Tick(frmVisitReview,VisitSectionKind.PlanDiscussed);
				Assert.AreEqual(VisitSectionState.Open,visitNoteReview.Sections.Single(x => x.Kind==VisitSectionKind.PlanDiscussed).State,"It asks first.");
				Assert.IsFalse(panelPlan.Check.Checked==true,"The tick is not there before the answer.");
				Assert.IsTrue(frmVisitReview.Press("Go Back"));
				panelPlan.TextNote.Text="A crown was discussed.";
				Assert.AreEqual("A crown was discussed.",visitNoteReview.Sections.Single(x => x.Kind==VisitSectionKind.PlanDiscussed).Text);
				Assert.IsTrue(frmVisitReview.Press(FrmVisitReview.TextTickAll));
				Assert.IsTrue(panelPlan.Check.Checked);
				panelPlan.TextNote.Text="A crown was discussed today.";
				Assert.IsFalse(panelPlan.Check.Checked==true,"Its tick was for the text before.");
				Tick(frmVisitReview,VisitSectionKind.PlanDiscussed);
				Assert.IsTrue(visitNoteReview.CanAdd,visitNoteReview.AddRefusal);
				Assert.IsTrue(frmVisitReview.Press("Add to Note"));
				End(rig,frmVisitReview);
			});
		}
		#endregion The review

		///<summary>Dictations with a visit's note among them.</summary>
		private static FrmMyDictations BuildDictations() {
			DateTimeOffset dateTimeNow=new DateTimeOffset(2026,12,21,15,30,0,TimeSpan.Zero);
			SpeechJob Job(long jobNum,string kind,string state,int minutesAgo,int seconds) {
				return new SpeechJob { JobNum=jobNum,State=state,Kind=kind,PatNum=jobNum,AuthorUserNum=7,DateTimeCreated=dateTimeNow.AddMinutes(-minutesAgo),AudioSeconds=seconds,
					DateTimeExpires=dateTimeNow.AddDays(7),Place=new SpeechPlace { Window="FormProcGroup",Field="Note" } };
			}
			List<SpeechJob> listJobs=new List<SpeechJob> { Job(1,SpeechClient.KindAmbient,"Ready",25,2354),Job(2,SpeechClient.KindNote,"Ready",70,42),
				Job(3,SpeechClient.KindAmbient,"Transcribing",3,1475) };
			FrmMyDictations frmMyDictations=new FrmMyDictations(new MyDictationsUi {
				FuncRows=x => MyDictationsLogic.GetRows(listJobs,0,7,3,Array.Empty<long>(),y => y==1 ? "Jane Sample" : y==2 ? "Sam Example" : "Robin Specimen",y => "Group note, 12/21",
					dateTimeNow,TimeZoneInfo.Utc,System.Globalization.CultureInfo.GetCultureInfo("en-US")) });
			WpfGalleryKit.RaiseLoad(frmMyDictations);
			WpfGalleryKit.LayOut(frmMyDictations);
			((WpfControls.UI.Grid)frmMyDictations.FindName("gridMain")).SetSelected(1);
			frmMyDictations.RefreshRows();
			return frmMyDictations;
		}

		private static FrmVisitConsent BuildConsent(string state) {
			FrmVisitConsent frmVisitConsent=new FrmVisitConsent(new VisitConsentWindowOptions { PatientName="Jane Sample",ConsentText=_consentText,ConsentVersion=3,
				LastAnswer="Recording visits: declined, 12/3/2026 9:41 AM, asked by Alex",ActionRecord=(x,y,actionDone) => actionDone(VisitTexts.ConsentTextChanged,_consentText+" Ask us anything.",4) });
			WpfGalleryKit.RaiseLoad(frmVisitConsent);
			if(state=="text-changed") {
				frmVisitConsent.Answer(true);
			}
			return frmVisitConsent;
		}

		[TestMethod]
		public void NewAnswer_IsLaidOutWhole() {
			WpfGalleryKit.RunSta(() => {
				foreach(string state in new[] { "asked","text-changed" }) {
					List<string> listProblems=WpfGalleryKit.Audit(BuildConsent(state));
					Assert.AreEqual(0,listProblems.Count,state+": "+string.Join("\n",listProblems));
				}
				List<string> listProblemsDictations=WpfGalleryKit.Audit(BuildDictations());
				Assert.AreEqual(0,listProblemsDictations.Count,string.Join("\n",listProblemsDictations));
			});
		}

		[TestMethod]
		public void Gallery_VisitWindows_At100And150() {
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
						using VisitRig rig=new VisitRig(windowState.IsAgreed);
						FrmVisit frmVisit=Build(rig,windowState);
						WpfGalleryKit.Render(frmVisit,Path.Combine(folder,"record-visit-"+windowState.Name+suffix),scale);
						End(rig,frmVisit);
					}
					foreach(string state in _arrayReviewStates) {
						using VisitRig rig=new VisitRig();
						FrmVisitReview frmVisitReview=BuildReview(rig,state);
						WpfGalleryKit.Render(frmVisitReview,Path.Combine(folder,"review-"+state+suffix),scale);
						End(rig,frmVisitReview);
					}
					foreach(string state in new[] { "asked","text-changed" }) {
						WpfGalleryKit.Render(BuildConsent(state),Path.Combine(folder,"new-answer-"+state+suffix),scale);
					}
					WpfGalleryKit.Render(BuildDictations(),Path.Combine(folder,"dictations-with-a-visit"+suffix),scale);
				}
			});
		}
	}
}

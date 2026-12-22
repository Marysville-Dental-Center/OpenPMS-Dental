// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3): what VisitRecordingFlow works with and shows: its states, how it can end and why, its
// buttons, what every window's bar shows, and the parts passed in, so that it is tested without a microphone, a share, a database or a window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum VisitFlowState {
		New,
		///<summary>The appointment, the settings and the patient's answer are read; or a recording kept here is opened.</summary>
		Checking,
		///<summary>It cannot be recorded: Problem says why. Nothing was recorded.</summary>
		Refused,
		///<summary>The practice's text is shown and the patient is asked. Nothing is recorded.</summary>
		Consent,
		///<summary>The microphone is being opened.</summary>
		Opening,
		///<summary>It records, from the first moment, while the announcement is read aloud; "Did everyone agree?" is not answered yet.</summary>
		Announcing,
		///<summary>Everyone agreed. It records, or is paused (IsPaused).</summary>
		Recording,
		///<summary>It is over: the recording is copied to the dictation folder and sent, in the background.</summary>
		Sending,
		///<summary>It could not be sent and is kept here: tried again each minute, with Retry and Throw Away.</summary>
		NotSent,
		Closed,
	}

	///<summary>What became of it.</summary>
	public enum VisitFlowEnd {
		None,
		///<summary>Nothing was recorded: refused, or Not Now.</summary>
		NotStarted,
		///<summary>The patient said no to the text, or declined on another computer while it was recorded: nothing is kept.</summary>
		PatientDeclined,
		///<summary>Someone in the room said no: the recording was deleted.</summary>
		NotAgreed,
		///<summary>It ended before "Did everyone agree?" was answered: the recording was deleted.</summary>
		NoAnswer,
		ThrownAway,
		///<summary>JobNum is its job.</summary>
		Sent,
		///<summary>It is on this computer, agreed to and not sent: offered at the next start.</summary>
		KeptHere,
		///<summary>There was no sound in it, or it is gone.</summary>
		Nothing,
	}

	///<summary>Why the recording stopped.</summary>
	public enum VisitStopReason {
		None,
		User,
		TimeLimit,
		AppointmentCompleted,
		///<summary>To another day, broken, unscheduled, deleted, or given to another patient.</summary>
		AppointmentMoved,
		OtherPatient,
		MicrophoneLost,
		DiskFull,
		///<summary>Log off, or a user switch.</summary>
		LogOff,
		ProgramClosing,
		///<summary>It was locked, or went to sleep, before everyone was known to agree; after the Yes it is paused.</summary>
		ComputerLocked,
		///<summary>A window was without its red bar before everyone was known to agree; after the Yes it is paused.</summary>
		BarNotShown,
	}

	///<summary>What else uses the microphone and pauses a visit's recording for as long.</summary>
	public enum VisitOtherMode {
		Dictation,
		Perio,
		Observations,
	}

	///<summary>The buttons a state has.</summary>
	[Flags]
	public enum VisitActions {
		None=0,
		///<summary>Agreed, Declined, Not Now (AnswerConsent).</summary>
		AnswerConsent=1,
		///<summary>Yes, No (AnswerEveryoneAgreed).</summary>
		AnswerEveryone=2,
		Pause=4,
		Resume=8,
		Stop=16,
		///<summary>Stop and delete, or throw away what was not sent: ask first (VisitTexts.AskStopAndDelete).</summary>
		ThrowAway=32,
		///<summary>Stop, Keep Recording (AnswerOtherPatient).</summary>
		AnswerOtherPatient=64,
		Retry=128,
		Close=256,
	}

	///<summary>What the red bar across every window shows. Immutable; asked for again on each Changed and Tick.</summary>
	public sealed class VisitIndicator {
		public static VisitIndicator None { get; }=new VisitIndicator(false,0,"",TimeSpan.Zero,false,"");
		///<summary>Another copy of the program on this computer records a visit (VisitComputer), paused or not: whose is not known here.</summary>
		public static VisitIndicator Elsewhere { get; }=new VisitIndicator();
		///<summary>The microphone is the visit's, also while paused: the bar is there and cannot be hidden.</summary>
		public bool IsShown { get; }
		///<summary>The recording's own patient, whoever is selected.</summary>
		public long PatNum { get; }
		public string PatientName { get; }
		public TimeSpan Length { get; }
		public bool IsPaused { get; }
		///<summary>"Recording this visit: Jane Sample, 12:41"; "" when not shown. It holds a name: shown, never logged.</summary>
		public string Text { get; }
		///<summary>A question or warning that belongs beside it, "" for none.</summary>
		public string Notice { get; }

		public VisitIndicator(bool isShown,long patNum,string patientName,TimeSpan length,bool isPaused,string notice) {
			IsShown=isShown;
			PatNum=patNum;
			PatientName=patientName;
			Length=length;
			IsPaused=isPaused;
			Notice=notice;
			Text=isShown ? VisitTexts.GetIndicator(patientName,length,isPaused) : "";
		}

		private VisitIndicator() {
			IsShown=true;
			PatientName="";
			Text=VisitTexts.RecordedElsewhere;
			Notice=VisitTexts.RecordedElsewhereNotice;
		}
	}

	///<summary>What a flow works with.</summary>
	public sealed class VisitFlowOptions {
		public long PatNum { get; }
		public long AptNum { get; }
		public SpeechSetup Setup { get; }
		public SpeechClient Client { get; }
		public VisitOutbox Outbox { get; }
		///<summary>A recorder for each recording; the flow makes, starts, stops and disposes it in ActionBackground.</summary>
		public Func<IDictationRecorder> FuncRecorder { get; }
		///<summary>The practice's settings, read now (VisitSettings.Read). In the background; throws ApiException.</summary>
		public Func<VisitSettings> FuncReadSettings { get; }
		///<summary>The appointment, read now, null when it is not there. In the background.</summary>
		public Func<long,VisitAppointment?> FuncReadAppointment { get; }
		///<summary>For the bar and the window. Never sent, stored or logged.</summary>
		public string PatientName { get; set; }="";
		///<summary>The provider of the visit, 0 for the signed-in user's own.</summary>
		public long ProvNum { get; set; }
		///<summary>The patient selected in the program now, 0 for none.</summary>
		public long PatNumSelected { get; set; }
		///<summary>Why the microphone is not free: another dictation, voice perio; "" when it is. On the UI thread.</summary>
		public Func<string> FuncOtherRecording { get; set; }=() => "";
		///<summary>VisitComputer.TryTake: says to the other copies of the program on this computer that a visit is recorded, from before the microphone opens
		///until it is closed. Null for a flow no other copy is to know of (the tests).</summary>
		public Func<IDisposable?>? FuncTakeComputer { get; set; }
		///<summary>The bytes free where the recording is written, negative when not known. In the background.</summary>
		public Func<long> FuncBytesFree { get; set; }
		///<summary>A user's name as staff know it, "" when not known. In the background.</summary>
		public Func<long,string> FuncUserName { get; set; }=x => "";
		///<summary>SpeechPrompt's, in the background when a recording is sent. Never anything of the patient's.</summary>
		public Func<string> FuncPrompt { get; set; }=() => "";
		public TimeProvider TimeProvider { get; set; }=TimeProvider.System;
		public Action<Action> ActionBackground { get; set; }=x => System.Threading.Tasks.Task.Run(x);
		///<summary>Runs a result on the UI thread: the program must give it; the default runs it where it is, for tests.</summary>
		public Action<Action> ActionInvoke { get; set; }=x => x();
		public Action<string> ActionLog { get; set; }=ApiLog.Write;
		///<summary>Someone is speaking in the visit: called on the UI thread, at most every DictationJobFlow.ActivityEvery, so an automatic log off does not end
		///it in the middle.</summary>
		public Action ActionActivity { get; set; }=() => { };
		///<summary>How long Keep Recording holds while the other patient stays open; then it is asked again.</summary>
		public TimeSpan OtherPatientKept { get; set; }=TimeSpan.FromMinutes(5);

		public VisitFlowOptions(long patNum,long aptNum,SpeechSetup speechSetup,SpeechClient speechClient,VisitOutbox visitOutbox,Func<IDictationRecorder> funcRecorder,
			Func<VisitSettings> funcReadSettings,Func<long,VisitAppointment?> funcReadAppointment)
		{
			PatNum=patNum;
			AptNum=aptNum;
			Setup=speechSetup;
			Client=speechClient;
			Outbox=visitOutbox;
			FuncRecorder=funcRecorder;
			FuncReadSettings=funcReadSettings;
			FuncReadAppointment=funcReadAppointment;
			FuncBytesFree=() => VisitOutbox.GetBytesFree(visitOutbox.Folder);
		}
	}
}

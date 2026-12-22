// SCRIBE-2b (docs/specs/scribe-structured-entry.md, section 4; docs/port-notes/SCRIBE-2b.md): what the band of the Chart's Dictation tab says while an exam is dictated,
// from the session's state, with no window: listening or not, in large what the last phrase put into the list (or that it did not), the words heard, and what still waits
// for the rest of its sentence. ChartDictationControl draws it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public sealed class ObservationView {
		///<summary>"Listening", beside the dot; "" when there is nothing to show.</summary>
		public string State { get; private set; }="";
		public bool IsListening { get; private set; }
		///<summary>The microphone's level is shown beside it: not of a recording, whose window shows it.</summary>
		public bool HasLevel { get; private set; }
		///<summary>"Slow: 4 s behind", "" while the text keeps up.</summary>
		public string Slow { get; private set; }="";
		///<summary>"14 Crown", or why nothing was added.</summary>
		public string Large { get; private set; }="";
		///<summary>Under it: the words heard, or what to do.</summary>
		public string More { get; private set; }="";
		///<summary>Nothing that is said is heard now, or the last phrase was not added.</summary>
		public bool IsAlarm { get; private set; }
		///<summary>It is off for a reason that is shown until it is closed.</summary>
		public bool HasClose { get; private set; }

		public bool IsShown {
			get {
				return State!="";
			}
		}

		///<summary>isFinding: the microphone is being looked for. notice: why nothing started, or another thing to say; "" for neither. dictationRecorded: a recording for this
		///list that is under way, or whose lines are being written (SCRIBE-4b); it is one microphone, so never beside a session that is on.</summary>
		public static ObservationView Create(ObservationSession? session,bool isFinding,string notice,DictationRecorded? dictationRecorded=null) {
			ObservationView view=new ObservationView();
			if(session==null || (!session.IsOn && !isFinding)) {
				if(dictationRecorded!=null && notice=="") {
					view.SetRecorded(dictationRecorded);
					return view;
				}
				view.SetOff(session,notice);
				return view;
			}
			PerioVoiceState state=session.State;
			view.IsListening=state==PerioVoiceState.Listening;
			view.HasLevel=view.IsListening;
			view.State=GetState(state);
			if(session.Slow>TimeSpan.Zero) {
				view.Slow="Slow: "+((int)Math.Ceiling(session.Slow.TotalSeconds)).ToString(CultureInfo.InvariantCulture)+" s behind";
			}
			if(state==PerioVoiceState.Off || state==PerioVoiceState.Starting) {
				view.Large="Wait";
				view.More=PerioVoiceTexts.Starting;
				return view;
			}
			if(state==PerioVoiceState.Paused) {
				view.Large="Paused";
				view.More=session.NoticeText!="" ? session.NoticeText+" Press Resume." : "Nothing is heard until you press Resume.";
				view.IsAlarm=true;
				return view;
			}
			string heard=PerioVoiceTexts.GetHeard(session.HeardLast);
			string held=PerioVoiceTexts.GetHeard(session.Exam?.WordsHeld??"");
			view.More=heard=="" ? "" : "Heard: "+heard;
			if(notice!="") {
				view.Large=notice;
				view.IsAlarm=true;
			}
			else if(session.HasNoSound) {
				view.Large="No sound";
				view.More=PerioVoiceTexts.NoSound;
				view.IsAlarm=true;
			}
			else if(session.IsButtonWaiting) {
				view.Large="Waiting for the last words";
			}
			else if(session.IsLastUndone) {
				view.Large="Taken back";
			}
			else if(session.NoteLast!="") {
				view.Large=session.NoteLast;
			}
			else if(session.ItemsLast.Count>0) {
				view.Large=ObservationTexts.GetLarge(session.ItemsLast,session.Numbering);
			}
			else if(session.NoticeText!="") {
				view.Large=session.NoticeText;
				view.IsAlarm=true;
			}
			else if(held=="") {
				view.Large="Call out the exam";
				view.More="For example: \"missing one and sixteen\", \"crown on fourteen\".";
			}
			if(held!="") {
				view.Large=view.Large=="" ? "Go on" : view.Large;
				view.More="Waiting for the rest: "+held;
			}
			return view;
		}

		private void SetOff(ObservationSession? session,string notice) {
			string reason=notice!="" ? notice : session?.EndText??"";
			if(reason=="") {
				return;
			}
			State=PerioVoiceTexts.OffState;
			Large="Not listening";
			More=reason;
			IsAlarm=true;
			HasClose=true;
		}

		///<summary>What the Dictation window says of it, to be read from the chair too.</summary>
		private void SetRecorded(DictationRecorded dictationRecorded) {
			Large=DictationListKinds.GetName(dictationRecorded.Kind);
			More=dictationRecorded.Text;
			IsAlarm=dictationRecorded.IsProblem;
			switch(dictationRecorded.State) {
				case DictationFlowState.New:
				case DictationFlowState.Opening:
					State="Wait";
					break;
				case DictationFlowState.Recording:
					State=dictationRecorded.IsPaused ? "Paused" : "Recording";
					IsListening=!dictationRecorded.IsPaused;
					More=More!="" ? More : dictationRecorded.IsPaused ? "Nothing is heard until you press Resume." : "Say all of it, then press Stop and Send.";
					break;
				case DictationFlowState.Interrupted:
					State="Interrupted";
					break;
				case DictationFlowState.Sending:
					State="Sending";
					break;
				case DictationFlowState.Waiting:
					State="Transcribing";
					break;
				case DictationFlowState.Ready:
					State=dictationRecorded.IsWriting ? "Writing the lines" : IsAlarm ? "No lines" : "Ready to check";
					More=dictationRecorded.IsWriting ? "This can take a minute or two." : More.Replace(" The text as dictated is below.","",StringComparison.Ordinal);
					break;
				case DictationFlowState.Failed:
					State="Not sent";
					break;
				default:
					State="";
					break;
			}
		}

		private static string GetState(PerioVoiceState state) {
			switch(state) {
				case PerioVoiceState.Listening:
					return PerioVoiceTexts.Listening;
				case PerioVoiceState.Paused:
					return PerioVoiceTexts.Paused;
				case PerioVoiceState.Finishing:
					return PerioVoiceTexts.Finishing;
				default:
					return PerioVoiceTexts.Starting;
			}
		}
	}
}

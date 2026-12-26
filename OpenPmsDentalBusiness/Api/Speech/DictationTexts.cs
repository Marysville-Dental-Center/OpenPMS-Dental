// SCRIBE-1 (docs/specs/scribe-1-dictation.md, sections 2, 5, 6 and 8; scribing.md, 8.2): what staff read of a dictation: where it goes, why it waits, why
// it failed and what is offered, and the transcription computer. A reason or state this build does not know gets the general words, never its code.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>A failure in staff words and what is offered for it. Throw Away is always offered.</summary>
	public sealed class DictationFailure {
		public string Text { get; }
		public bool CanRetry { get; }
		public bool CanDictateAgain { get; }

		public DictationFailure(string text,bool canRetry,bool canDictateAgain) {
			Text=text;
			CanRetry=canRetry;
			CanDictateAgain=canDictateAgain;
		}
	}

	public static class DictationTexts {
		///<summary>Of Play, where the recording can be played from a passage.</summary>
		public const string PlayFromPassage="Plays the recording from its start. Click in the text to hear it from there.";
		public const string Transcribing="Transcribing. This can take a few seconds.";
		public const string YouCanClose="You can close this window. The dictation then waits for you in Dictations, on the main toolbar.";
		public const string Saving="Saving the recording";
		public const string Opening="Opening the dictation";
		public const string Starting="Starting the microphone";
		public const string NoSound="No sound from the microphone. Check Setup > Chart > Dictation.";
		public const string Disconnected="The microphone was disconnected. Send what was recorded?";
		public const string LimitNear="Less than 5 minutes are left: at 30 minutes the recording is stopped and sent.";
		public const string StoppedAtLimit="The recording reached 30 minutes, so it was stopped and sent.";
		public const string AskOnClose="The dictation is still recording. Send it, or throw it away?";
		public const string AskThrowAway="Throw this dictation away? Its text and recording are deleted. This cannot be undone.";
		public const string FinishFirst="Another dictation is still recording on this computer. Finish it first.";
		///<summary>Dictate pressed while the text of the dictation before was corrected and is not in its note yet.</summary>
		public const string AddFirst="The last dictation's text was changed and is not in its note yet. Add it or throw it away first.";
		///<summary>SCRIBE-2b: the same of an exam.</summary>
		public const string AddFirstExam="The last exam's text was changed and is not in its list yet. Add it or throw it away first.";
		public const string AskChangesExam="Your changes to the text are not in the list. Close without them?";
		///<summary>The same, for a dictation that was added or thrown away on another computer meanwhile: it can only be copied.</summary>
		public const string CopyFirst="The last dictation's text was changed and is only in its window. Copy it, or close that window first.";
		///<summary>The note's Save pressed while its dictation's text is there to check.</summary>
		public const string NotInNote="This text is not in the note yet. Add it, or close this window to leave it in Dictations.";
		///<summary>My dictations' state of a recording kept on this computer.</summary>
		public const string StateNotSent="Not sent yet. It is on this computer only.";
		public const string AskThrowAwayUnsent="Throw this recording away? It was never sent and will be deleted. This cannot be undone.";
		public const string NoRecord="This note can no longer be opened here. Copy the text and paste it where it belongs.";
		public const string Copied="The text was copied. Paste it where it belongs, then throw this dictation away.";
		public const string CopiedOnly="The text was copied. Paste it where it belongs.";
		public const string AskChanges="Your changes to the text are not in the note. Close without them?";
		public const string AskDictateAgain="Dictate it again? The text and your changes to it are thrown away.";
		///<summary>After why the dictation is gone (GetClosed), when its text had been corrected here.</summary>
		public const string ChangesHere="Your changes are only in this window: copy the text if you need it.";
		///<summary>A note has an unsaved draft in its row of Progress Notes: the Group Note window would not know of it.</summary>
		public const string NoteHasDraft="A note in the Chart's Progress Notes has changes that are not saved. Save them there first (Ctrl+Enter), or drop them (Esc).";
		///<summary>A worn button's press was answered after the note it was meant for closed, or another window opened.</summary>
		public const string PressAgain="The screen changed meanwhile. Press the button again.";
		///<summary>The dictation could not be put into its note; its text is still here.</summary>
		public const string StillWaits="The dictation still waits in Dictations, on the main toolbar.";
		public const string NoteNotOpened="The note could not be opened, so nothing was added. "+StillWaits;
		public const string NotSent="This recording was not sent.";
		public const string WriteFailed="The recording could not be saved on this computer. Dictate it again.";
		///<summary>The disk was too slow, or another program held the file: what was recorded may well be there.</summary>
		public const string NotFinished="This computer has not finished saving the recording. Press Retry.";
		///<summary>The disk filled up while recording: what was said until then is whole.</summary>
		public const string CutShort="The rest could not be saved on this computer (its disk may be full). Send what was recorded so far, or dictate it again.";
		public const string LocalGone="The recording is no longer on this computer. Dictate it again.";
		public const string NothingRecorded="Nothing was recorded. Dictate it again.";
		public const string KeptHere="It is kept on this computer.";
		public const string FolderNotReached="The recording could not be saved to the dictation folder.";
		public const string ProviderRefused="The OpenPMS API does not take this provider. Choose who is speaking, then press Retry.";
		public const string InUse="This recording is open in another window.";
		public const string ClosedAccepted="This dictation was already added to a note.";
		public const string ClosedDiscarded="This dictation was already thrown away.";
		public const string ClosedExpired="This dictation was not reviewed in time and was deleted.";
		public const string Gone="This dictation is no longer there.";
		public const string WaitingForComputer="Waiting for the transcription computer.";
		public const string Loading="The transcription computer is getting ready.";
		public const string Paused="The transcription computer is busy with another program. Your recording will be transcribed when it is free.";
		public const string Offline="The transcription computer is off. Your recording is kept and will be transcribed when it is back.";
		public const string FolderUnreachable="The transcription computer cannot reach the dictation folder. Tell whoever looks after the network. "
			+"Recordings wait or fail until it can.";
		public const string DeviceCpu="Working without the graphics card: much slower";
		///<summary>With an API that does not say how the transcription computer is, nothing is said until a job has waited this long.</summary>
		public static readonly TimeSpan WaitUnknown=TimeSpan.FromSeconds(15);

		#region Where
		///<summary>"Procedure note, #3 D2392, 12/21/2026"; for a list (isShort), "12/21". tooth: as staff number it, "" for none; date: the procedure's.
		///</summary>
		public static string GetWhere(DictationPlaceKind kind,string tooth,string procCode,DateTime date,CultureInfo culture,bool isShort=false) {
			List<string> listParts=new List<string>();
			switch(kind) {
				case DictationPlaceKind.ProcedureNote:
					listParts.Add("Procedure note");
					break;
				case DictationPlaceKind.GroupNote:
					listParts.Add("Group note");
					break;
				case DictationPlaceKind.AppendNote:
					listParts.Add("Added to a signed note");
					break;
				case DictationPlaceKind.Exam:
					return "Exam, for the tooth chart";
				case DictationPlaceKind.Treatment:
					listParts.Add(procCode=="" ? "Treatment, for the chart" : "Treatment done");
					break;
				case DictationPlaceKind.NextSteps:
				case DictationPlaceKind.LabCase:
				case DictationPlaceKind.MedHistory:
					return DictationListKinds.GetName(kind);
				default:
					return "Dictation";
			}
			string procedure=((tooth=="" ? "" : "#"+tooth+" ")+procCode).Trim();
			if(procedure!="" && kind!=DictationPlaceKind.GroupNote) {//a group note's own procedure code means nothing to staff
				listParts.Add(procedure);
			}
			if(date.Year>1880 && kind!=DictationPlaceKind.Treatment) {//the planned procedure's date says nothing of when it was done
				listParts.Add(FormatDate(date,culture,isShort));
			}
			return string.Join(", ",listParts);
		}

		///<summary>The culture's short date, or its day and month alone when isShort ("12/28").</summary>
		public static string FormatDate(DateTime date,CultureInfo culture,bool isShort) {
			if(!isShort) {
				return date.ToString("d",culture);
			}
			string pattern=culture.DateTimeFormat.ShortDatePattern;
			bool isDayFirst=pattern.IndexOf('d')<pattern.IndexOf('M');
			return date.ToString(isDayFirst ? "d/M" : "M/d",culture);//"/" is the culture's own date separator
		}

		///<summary>"0:42", "12:05": minutes and seconds.</summary>
		public static string FormatLength(TimeSpan length) {
			TimeSpan timeSpan=length<TimeSpan.Zero ? TimeSpan.Zero : length;
			return ((int)timeSpan.TotalMinutes).ToString(CultureInfo.InvariantCulture)+":"+timeSpan.Seconds.ToString("00",CultureInfo.InvariantCulture);
		}
		#endregion Where

		#region Waiting
		///<summary>What the transcription computer's state says before recording and while waiting; "" when it is ready with nothing known to be wrong, or
		///its state is not known (null).</summary>
		public static string GetTranscriber(SpeechTranscriber? speechTranscriber) {
			if(speechTranscriber==null) {
				return "";
			}
			string text="";
			switch(speechTranscriber.State) {
				case "Loading":
					text=Loading;
					break;
				case "PausedForOtherProgram":
					text=Paused;
					break;
				case "Offline":
					text=Offline;
					break;
			}
			if(speechTranscriber.Problem=="FolderUnreachable") {
				text=(text+" "+FolderUnreachable).Trim();
			}
			return text;
		}

		///<summary>Why a job waits: the transcription computer's state when it has something to say, else that it is being transcribed; once waitedFor
		///passes WaitUnknown with no state known and no computer at work on it, that it waits for one.</summary>
		public static string GetWaiting(SpeechTranscriber? speechTranscriber,string jobState,TimeSpan waitedFor) {
			string text=GetTranscriber(speechTranscriber);
			if(text!="") {
				return text;
			}
			if(speechTranscriber==null && jobState!=SpeechJobStates.Transcribing && waitedFor>=WaitUnknown) {
				return WaitingForComputer;
			}
			return Transcribing;
		}

		///<summary>The Transcription Computer tab's state, one word or a sentence.</summary>
		public static string GetTranscriberState(SpeechTranscriber speechTranscriber) {
			string text=GetTranscriber(speechTranscriber);
			return text=="" ? "Ready" : text;
		}

		///<summary>What it runs on: the graphics card's name, or DeviceCpu, a warning (isWarning); "" while the model is not loaded.</summary>
		public static string GetTranscriberDevice(SpeechTranscriber speechTranscriber,out bool isWarning) {
			isWarning=speechTranscriber.Device=="Cpu";
			if(isWarning) {
				return DeviceCpu;
			}
			if(speechTranscriber.Device!="Gpu") {
				return "";
			}
			string name=ApiTransport.CleanText(speechTranscriber.DeviceName,100);
			return name=="" ? "Graphics card" : name;
		}
		#endregion Waiting

		#region Failures
		///<summary>A Failed job's reason (SpeechFailure.Reason) in words, and what is offered. An unknown one can be tried again.</summary>
		public static DictationFailure GetFailure(string? reason) {
			switch(reason) {
				case "no_speech":
					return new DictationFailure("Nothing was heard in the recording.",false,true);
				case "missing_file":
					return new DictationFailure("The recording could not be reached.",true,false);
				case "wrong_hash":
				case "bad_format":
				case "bad_name":
				case "outside_folder":
					return new DictationFailure("The recording could not be read. Dictate it again.",false,true);
				case "too_long":
					return new DictationFailure("The recording is too long to transcribe. Dictate it again in shorter parts.",false,true);
				default://engine_error, lease_lapsed
					return new DictationFailure("The transcription computer could not finish it.",true,false);
			}
		}

		///<summary>What became of a job closed elsewhere; Gone for one no longer there.</summary>
		public static string GetClosed(string state) {
			switch(state) {
				case SpeechJobStates.Accepted: return ClosedAccepted;
				case SpeechJobStates.Discarded: return ClosedDiscarded;
				case SpeechJobStates.Expired: return ClosedExpired;
				default: return Gone;
			}
		}

		///<summary>A job's state in My dictations.</summary>
		public static string GetState(SpeechJob speechJob) {
			switch(speechJob.State) {
				case SpeechJobStates.Ready: return "Ready to review";
				case SpeechJobStates.Transcribing: return "Being transcribed";
				case SpeechJobStates.Failed: return GetFailure(speechJob.Failure?.Reason).Text;
				case SpeechJobStates.Accepted:
				case SpeechJobStates.Discarded:
				case SpeechJobStates.Expired: return GetClosed(speechJob.State);
				default: return "Waiting to be transcribed";
			}
		}
		#endregion Failures
	}
}

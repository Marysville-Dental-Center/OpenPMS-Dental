// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3; scribing.md, section 9): what staff read while a visit is recorded, about its consent and
// about its note. The practice's own texts (the consent text, the announcement, the line said on going on) are settings and not here. A code this build does
// not know gets the general words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static class VisitTexts {
		#region Why a visit cannot be recorded
		public const string NotServed="The OpenPMS API on this server does not offer recording a visit.";
		public const string TurnedOff="Recording visits is turned off. An administrator turns it on in Setup > Chart > Dictation, Practice.";
		public const string NoConsentText="The practice has not written its consent text yet (Setup > Chart > Dictation, Practice), so nobody can be asked.";
		public const string NoAnnouncement="The practice has not written what is read aloud as a recording starts (Setup > Chart > Dictation, Practice).";
		public const string DraftsOff="Drafts by the language model are turned off (Setup > Chart > Dictation, Practice), so no note could be written from a recording.";
		public const string TypeNotOffered="Visits are not recorded at this type of appointment (Setup > Chart > Dictation, Practice).";
		public const string AppointmentGone="This patient's appointment is no longer there.";
		public const string AppointmentComplete="This appointment is set complete.";
		public const string AppointmentNotToday="Only today's scheduled appointment can be recorded.";
		public const string DiskFull="This computer has less than 1 GB free, which is too little to record a visit.";
		public const string OtherPatientOpen="Another patient was opened meanwhile, so nothing was recorded.";
		public const string SettingsNotRead="The OpenPMS API did not give the practice's settings, so nothing was recorded. Try again.";
		public const string CheckFailed="The appointment could not be checked, so nothing was recorded. Try again.";
		public const string FileFailed="The recording could not be started on this computer.";
		public const string OtherCopy="Open PMS is open more than once on this computer, and a visit is being recorded in the other one. Stop it there first.";
		public const string LockedMeanwhile="This computer was locked or asleep meanwhile, so nothing was recorded. Try again.";
		#endregion Why a visit cannot be recorded
		#region Consent
		public const string ConsentLine="Recording visits: ";
		public const string ConsentNotRead="not known, since the OpenPMS API did not answer";
		public const string ConsentSaving="saving the answer";
		public const string ConsentNotSaved="the new answer was not saved. Record it again.";
		public const string AskConsent="Read this with the patient. Do they agree to being recorded?";
		public const string AskConsentAgain="The practice's text has changed since the patient agreed. Read it with them again.";
		public const string ConsentTextChanged="The practice changed this text a moment ago, so nothing was saved. Read the new one with the patient.";
		public const string ConsentUnusable="The patient's answer could not be read, so nothing is recorded.";
		public const string AskNewAnswer="They can be recorded only after a new answer is saved, in the consent line of Medical.";
		#endregion Consent
		#region While it is recorded
		public const string Checking="Checking the appointment and the patient's answer";
		public const string ReadAloud="Recording. Read this aloud:";
		public const string AskEveryone="Did everyone agree?";
		///<summary>Under the question.</summary>
		public const string AskEveryoneNo="No deletes the recording now. It was not sent anywhere.";
		public const string AskOtherPatient="Another patient is open now. Stop this recording?";
		public const string PausedOtherPatient="Paused: another patient is open. Stop, or go on with this patient's visit.";
		public const string PausedOther="Paused while the microphone is used for something else. It goes on by itself.";
		public const string Paused="Paused: not recording.";
		public const string NoSound="No sound from the microphone. Check that it is on.";
		public const string SayLine="Say: ";
		public const string AnswerFirst="Answer \"Did everyone agree?\" in the visit's recording first.";
		public const string StartingFirst="A visit's recording is being started. Finish that first.";
		public const string UnderWay="A visit is being recorded on this computer. Stop it first.";
		public const string Locked="Paused: this computer was locked, so nobody could see that it records.";
		public const string Asleep="Paused: this computer was asleep, so nobody could see that it records.";
		///<summary>On the bars of a copy of the program that does not record itself.</summary>
		public const string RecordedElsewhere="A visit is being recorded on this computer";
		public const string RecordedElsewhereNotice="Another copy of Open PMS records it: Pause and Stop are there.";
		public const string AskStopAndDelete="Stop and delete this recording? Nothing of it is kept. This cannot be undone.";
		public const string Deleting="Deleting the recording";
		public const string SendingFirst="The last visit's recording is still being saved and sent. Try again when that is done.";
		///<summary>Under the consent text.</summary>
		public const string ConsentFoot="Nothing is recorded until they agree. Declined is saved, and recording is then not offered to this patient until a new answer is.";
		public const string AnswerHere="Answer first: did everyone agree? Without an answer the recording is deleted.";
		public const string OtherPatientAnnouncing="Another patient is open now.";
		public const string CanCloseRecording="You can close this window. The red bar stays in every window until the recording stops.";
		public const string CanCloseSending="You can close this window. The recording is sent all the same.";
		public const string Yes="Yes, Everyone Agreed";
		public const string No="No, Stop and Delete";
		///<summary>After what is to be finished before Review Note.</summary>
		public const string ReviewAgain=" Then press Review Note again.";
		///<summary>In the window once it was sent.</summary>
		public const string SentNext="The recording was sent. It is written out and made into a note in a few minutes. Review Note opens it; until then it waits in "
			+"Dictations, on the main toolbar.";
		#endregion While it is recorded
		#region Sending
		public const string Finishing="Saving the recording";
		public const string TriedAgain="It is tried again every minute.";
		public const string LocalGone="The recording is no longer on this computer.";
		public const string NothingRecorded="Nothing was recorded.";
		public const string DeletedNotAgreed="Nobody is known to have agreed to this recording, so it was deleted.";
		///<summary>Declined in the window, before anything was recorded.</summary>
		public const string DeclinedAsked="Saved: the patient declined, so nothing is recorded. "+AskNewAnswer;
		public const string DeletedDeclined="The patient has declined to be recorded since, so the recording was deleted.";
		public const string CodeNoConsent="no_consent";
		#endregion Sending
		#region The note
		///<summary>The first words of the note's last line; the reviewer's name follows.</summary>
		public const string WrittenFrom="Written from a recorded conversation, reviewed by ";
		public const string MakingNote="Writing the note. This can take a minute or two.";
		public const string ReadFirst="This note was written from a conversation: read each section, correct it, and tick it or leave it out.";
		public const string NotFound="Not found in the conversation: check";
		public const string NotUsed="A sentence could not be used, so it was left out.";
		///<summary>Where a visit has nothing charted, so there is no group note and none can be made. The review then offers Copy Text.</summary>
		public const string NoVisitNote="Nothing is charted for this visit, so it has no note yet.";
		public const string NoVisitNoteTodo=" Chart what was done and add this again, or copy the text.";
		///<summary>The patient had two appointments that day, and nothing is charted for the one recorded.</summary>
		public const string OtherVisitsNote="What is charted for that day belongs to another appointment of this patient, so nothing was added. Chart what was done at "
			+"this visit, or make its group note in the Chart, and add this again; or copy the text.";
		public const string AskThrowAway="Throw this recording and its note away? This cannot be undone.";
		public const string NothingInNote="No section is kept, so there is nothing to add.";
		private const string _transcript=" What was said is below.";
		public const string NoteUnusable="No usable note came back."+_transcript;
		public const string NoteFailed="The note could not be written."+_transcript;
		#endregion The note

		///<summary>Who declined, and when: Record Visit is not offered. userName: of who asked, "" when not known.</summary>
		public static string GetDeclined(SpeechConsent? speechConsent,string userName,CultureInfo cultureInfo,TimeZoneInfo timeZoneInfo) {
			if(speechConsent==null) {
				return "This patient has declined to be recorded. "+AskNewAnswer;
			}
			return "This patient declined to be recorded on "+TimeZoneInfo.ConvertTime(speechConsent.DateTimeRecorded,timeZoneInfo).ToString("d",cultureInfo)
				+(userName=="" ? "" : " (asked by "+userName+")")+". "+AskNewAnswer;
		}

		///<summary>Why a patient's answer could not be read or saved.</summary>
		public static string GetConsentProblem(ApiException apiException) {
			switch(apiException.Status) {
				case 0:
					return "The OpenPMS API is not answering, so the patient's answer is not known and nothing is recorded.";
				case 403:
					return SpeechEntry.TextNoPermission;
			}
			return "The patient's answer could not be read or saved: "+apiException.Message.TrimEnd('.')+". Nothing is recorded.";
		}

		///<summary>What createSpeechJob refuses of a visit, "" for what dictation's words say.</summary>
		public static string GetSendRefusal(string code) {
			switch(code) {
				case "ambient_off":
					return "Recording visits was turned off for the practice, so this one is not taken (Setup > Chart > Dictation, Practice).";
				case CodeNoConsent:
					return "The OpenPMS API has no agreement of this patient to being recorded, so the recording is not taken.";
				case "not_an_ambient_appointment":
					return "The appointment has a type now at which visits are not recorded, so the recording is not taken.";
				case "no_such_appointment":
					return "The appointment is no longer there, so the recording is not taken.";
				case "too_long":
					return "The recording is longer than the practice allows now, so it is not taken (Setup > Chart > Dictation, Practice).";
			}
			return "";
		}

		///<summary>"The recording stops by itself at 60 minutes: 4:12 left."</summary>
		public static string GetLimitNear(int maxMinutes,TimeSpan timeSpanLeft) {
			return "The recording stops by itself at "+GetMinutes(maxMinutes)+": "+DictationTexts.FormatLength(timeSpanLeft)+" left.";
		}

		public static string GetSending(VisitCopyProgress? visitCopyProgress) {
			return visitCopyProgress==null ? Finishing
				: "Saving the recording to the dictation folder: "+visitCopyProgress.Percent.ToString(CultureInfo.InvariantCulture)+"%";
		}

		///<summary>The bar's text, in every window: "Recording this visit: Jane Sample, 12:41".</summary>
		public static string GetIndicator(string patientName,TimeSpan length,bool isPaused) {
			return (isPaused ? "Paused, not recording this visit: " : "Recording this visit: ")+patientName+", "+DictationTexts.FormatLength(length);
		}

		///<summary>What to tell staff once the recording is over; "" when there is nothing they do not know. length: what was recorded.</summary>
		public static string GetEnd(VisitFlowEnd visitFlowEnd,VisitStopReason visitStopReason,TimeSpan length,int maxMinutes,bool isCutShort) {
			string why=GetWhy(visitStopReason,length,maxMinutes);
			switch(visitFlowEnd) {
				case VisitFlowEnd.NotAgreed:
					return "The recording was deleted. If the patient does not want to be recorded at all, save that in the consent line of Medical.";
				case VisitFlowEnd.NoAnswer:
					return (why=="" ? "\"Did everyone agree?\" was not answered" : why+" before everyone was known to agree")+", so the recording was deleted.";
				case VisitFlowEnd.PatientDeclined:
					return length<=TimeSpan.Zero ? DeclinedAsked : DeletedDeclined;
				case VisitFlowEnd.Sent:
				case VisitFlowEnd.KeptHere:
					string kept=visitFlowEnd==VisitFlowEnd.Sent ? "" : " The recording is on this computer and is offered again at the next start.";
					string cut=isCutShort && visitStopReason!=VisitStopReason.DiskFull ? " Its end could not be saved on this computer." : "";
					return ((why=="" ? "" : why+", so the recording stopped.")+cut+kept).Trim();
				case VisitFlowEnd.Nothing:
					return NothingRecorded;
			}
			return "";
		}

		private static string GetWhy(VisitStopReason visitStopReason,TimeSpan length,int maxMinutes) {
			switch(visitStopReason) {
				case VisitStopReason.TimeLimit:
					return "The recording reached "+GetMinutes(maxMinutes);
				case VisitStopReason.AppointmentCompleted:
					return "The appointment was set complete";
				case VisitStopReason.AppointmentMoved:
					return "The appointment was moved, broken or deleted";
				case VisitStopReason.MicrophoneLost:
					return "The microphone was disconnected at "+DictationTexts.FormatLength(length);
				case VisitStopReason.DiskFull:
					return "This computer could not save more than "+DictationTexts.FormatLength(length)+" (its disk may be full)";
				case VisitStopReason.OtherPatient:
					return "Another patient was opened";
				case VisitStopReason.LogOff:
					return "The user logged off";
				case VisitStopReason.ComputerLocked:
					return "This computer was locked or went to sleep";
				case VisitStopReason.BarNotShown:
					return "The red bar could not be shown on every window";
			}
			return "";
		}

		///<summary>Why no note takes the text, and Copy Text is offered: there is none for this visit.</summary>
		public static bool IsTextToCopy(string problem) {
			return problem.StartsWith(NoVisitNote,StringComparison.Ordinal) || problem==OtherVisitsNote;
		}

		///<summary>Paused because a window of the program is without the red bar. title: the window's, "" when it has none.</summary>
		public static string GetNotShown(string title) {
			return "Paused: the red bar could not be shown on "+(title.Trim()=="" ? "a window" : "\""+title.Trim()+"\"")+". Close that window, or stop the recording.";
		}

		///<summary>"1:48 left to answer. Without an answer the recording is deleted."</summary>
		public static string GetAnswerLeft(TimeSpan timeSpanLeft) {
			return DictationTexts.FormatLength(timeSpanLeft)+" left to answer. Without an answer the recording is deleted.";
		}

		///<summary>"Without an answer it is paused in 0:42."</summary>
		public static string GetOtherPatientLeft(TimeSpan timeSpanLeft) {
			return "Without an answer it is paused in "+DictationTexts.FormatLength(timeSpanLeft)+".";
		}

		///<summary>A visit's place in Dictations: "Recorded visit, 12/21".</summary>
		public static string GetWhere(DateTime dateRecorded,CultureInfo cultureInfo,bool isShort) {
			return "Recorded visit, "+DictationTexts.FormatDate(dateRecorded,cultureInfo,isShort);
		}

		private static string GetMinutes(int minutes) {
			return minutes.ToString(CultureInfo.InvariantCulture)+(minutes==1 ? " minute" : " minutes");
		}

		public static string GetHeading(VisitSectionKind visitSectionKind) {
			switch(visitSectionKind) {
				case VisitSectionKind.Complaint: return "Chief complaint";
				case VisitSectionKind.History: return "History";
				case VisitSectionKind.FindingsDiscussed: return "Findings discussed";
				case VisitSectionKind.PlanDiscussed: return "Plan discussed";
				default: return "Patient's questions";
			}
		}

		public static string GetWhyMarked(DictationMark dictationMark) {
			return dictationMark==DictationMark.NotFound ? NotFound : DictationDraftTexts.GetWhy(dictationMark);
		}

		///<summary>Asked when a section with marks left is ticked.</summary>
		public static string GetAskOnConfirm(int countMarked) {
			return (countMarked==1 ? "1 sentence of this section is still marked to check." : countMarked.ToString(CultureInfo.InvariantCulture)
				+" sentences of this section are still marked to check.")+" Is the section right as it stands?";
		}

		///<summary>Why Add to Note is not there yet.</summary>
		public static string GetToConfirm(int countOpen) {
			return countOpen==1 ? "1 section is not ticked yet. Tick it, or leave it out." : countOpen.ToString(CultureInfo.InvariantCulture)
				+" sections are not ticked yet. Tick each, or leave it out.";
		}

		///<summary>What the review says until the recording is written out. dictationText: what the Dictation window would say (the transcription computer busy
		///or off).</summary>
		public static string GetWaiting(string dictationText) {
			string text=dictationText==DictationTexts.Transcribing || dictationText=="" ? "The recording is being written out. An hour of it takes a minute or two."
				: ForVisit(dictationText);
			return text+"\r\n\r\nYou can close this window. The recording then waits in Dictations, on the main toolbar.";
		}

		///<summary>Why a visit's job gives no note: it failed, or was closed elsewhere (dictationText).</summary>
		public static string GetJobProblem(SpeechJob? speechJob,string dictationText) {
			if(speechJob?.State!=SpeechJobStates.Failed) {
				return ForVisit(dictationText);
			}
			switch(speechJob.Failure?.Reason) {
				case "no_speech":
					return "Nothing was heard in the recording, so there is no note of it.";
				case "wrong_hash":
				case "bad_format":
				case "bad_name":
				case "outside_folder":
				case "too_long":
					return "The recording could not be written out, so there is no note of it. Write the visit's note by hand, then throw this away.";
			}
			return ForVisit(dictationText);
		}

		private static string ForVisit(string dictationText) {
			return dictationText.Replace("This dictation","This recording",StringComparison.Ordinal).Replace("The dictation","The recording",StringComparison.Ordinal);
		}

		///<summary>What a refusal of createSpeechDraft means for a visit's note.</summary>
		public static DictationDraftProblem GetNoteProblem(ApiException apiException) {
			switch(apiException.Code) {
				case SpeechClient.CodeDraftsOff:
					return new DictationDraftProblem("Drafts are turned off for the practice (Setup > Chart > Dictation, Practice)."+_transcript,false);
				case "drafts_unconfigured":
					return new DictationDraftProblem("The OpenPMS API is not set up with a language model provider. Tell whoever looks after it."+_transcript,false);
				case "redaction_unsafe":
					return new DictationDraftProblem("The patient's name and numbers could not be taken out of the text reliably, so nothing was sent."+_transcript,false);
				case "patient_unavailable":
					return new DictationDraftProblem("The patient's chart could not be read, so nothing was sent."+_transcript,true);
				case "draft_unusable":
					return new DictationDraftProblem(NoteUnusable,true);
				case "draft_rejected":
					return new DictationDraftProblem("The language model provider refused this request; asking again will not help."+_transcript,false);
				case "provider_unavailable":
					return new DictationDraftProblem("The language model provider is not answering. Try again in a few minutes."+_transcript,true);
				case SpeechClient.CodeWrongState:
					return new DictationDraftProblem("This recording is no longer waiting to be reviewed.",false);
			}
			switch(apiException.Status) {
				case 0:
					return new DictationDraftProblem("The OpenPMS API did not answer."+_transcript,true);
				case 403:
					return new DictationDraftProblem(SpeechEntry.TextNoPermission,false);
				case 404:
					return new DictationDraftProblem("This recording is no longer there.",false);
			}
			return new DictationDraftProblem("The note could not be written: "+apiException.Message.TrimEnd('.')+"."+_transcript,apiException.Status>=500);
		}
	}
}

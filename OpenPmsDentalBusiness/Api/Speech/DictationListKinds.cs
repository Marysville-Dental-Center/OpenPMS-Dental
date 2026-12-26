// SCRIBE-4b and SCRIBE-6 (docs/port-notes/SCRIBE-4b.md and SCRIBE-6.md): the dictations whose result is a list of lines, not a note: what the Chart's Dictate offers, the
// place and the kind of job each has, and what staff read of it. An exam is read by the program's own reader; of the others the practice's API makes a draft.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static class DictationListKinds {
		private const string FieldTreatment="Treatment";
		private const string FieldNextSteps="NextSteps";
		private const string FieldLabCase="LabCase";
		private const string FieldMedHistory="MedHistory";

		///<summary>In the order of the Chart's Dictate menu.</summary>
		public static IReadOnlyList<DictationPlaceKind> All { get; }=Array.AsReadOnly(new[] { DictationPlaceKind.Treatment,DictationPlaceKind.Exam,DictationPlaceKind.NextSteps,
			DictationPlaceKind.LabCase,DictationPlaceKind.MedHistory });

		///<summary>Its result goes into the list of the Chart's Dictation tab, or fills the window it was started in.</summary>
		public static bool IsForList(DictationPlaceKind dictationPlaceKind) {
			return All.Contains(dictationPlaceKind);
		}

		///<summary>A draft of the practice's language model makes the lines: while drafts are off there is only the text.</summary>
		public static bool IsDrafted(DictationPlaceKind dictationPlaceKind) {
			return dictationPlaceKind!=DictationPlaceKind.Exam && IsForList(dictationPlaceKind);
		}

		///<summary>SpeechPlace.Field of a list kind.</summary>
		public static string GetField(DictationPlaceKind dictationPlaceKind) {
			switch(dictationPlaceKind) {
				case DictationPlaceKind.Exam: return DictationTarget.FieldExam;
				case DictationPlaceKind.Treatment: return FieldTreatment;
				case DictationPlaceKind.NextSteps: return FieldNextSteps;
				case DictationPlaceKind.LabCase: return FieldLabCase;
				case DictationPlaceKind.MedHistory: return FieldMedHistory;
				default: throw new ArgumentOutOfRangeException(nameof(dictationPlaceKind));
			}
		}

		///<summary>The kind of its job, which is the kind of its draft too: a treatment dictated of a planned procedure is CompleteProcedure.</summary>
		public static string GetJobKind(DictationPlaceKind dictationPlaceKind,long procNum) {
			switch(dictationPlaceKind) {
				case DictationPlaceKind.Exam: return SpeechClient.KindConditions;
				case DictationPlaceKind.Treatment: return procNum>0 ? DictationDraftRequest.KindCompleteProcedure : DictationDraftRequest.KindTreatmentPlan;
				case DictationPlaceKind.NextSteps: return DictationDraftRequest.KindNextSteps;
				case DictationPlaceKind.LabCase: return DictationDraftRequest.KindLabSlip;
				case DictationPlaceKind.MedHistory: return DictationDraftRequest.KindMedHistory;
				default: throw new ArgumentOutOfRangeException(nameof(dictationPlaceKind));
			}
		}

		#region Texts
		///<summary>As Dictate offers it.</summary>
		public static string GetName(DictationPlaceKind dictationPlaceKind) {
			switch(dictationPlaceKind) {
				case DictationPlaceKind.Exam: return "Exam";
				case DictationPlaceKind.Treatment: return "Treatment";
				case DictationPlaceKind.NextSteps: return "Next Steps";
				case DictationPlaceKind.LabCase: return "Lab Case";
				case DictationPlaceKind.MedHistory: return "Medical History";
				default: return "";
			}
		}

		private static string GetWhat(DictationPlaceKind dictationPlaceKind) {
			switch(dictationPlaceKind) {
				case DictationPlaceKind.Treatment: return "treatment";
				case DictationPlaceKind.NextSteps: return "next step";
				case DictationPlaceKind.LabCase: return "lab case";
				case DictationPlaceKind.MedHistory: return "allergy, medication or problem";
				default: return "line";
			}
		}

		public const string Making="Writing the lines. This can take a minute or two; the text as dictated is below.";
		///<summary>They are made, and did not go into the list by themselves.</summary>
		public const string MadeForList="The lines are ready. Press Add to List to see them in the Chart.";
		public const string DraftsOff="Drafts are turned off for the practice (Setup > Chart > Dictation, Practice), so no lines are made from this dictation. The text as dictated is below.";
		public const string AskWithoutChanges="The lines were made from the dictation as it was transcribed, without your changes to the text. Add them all the same?";
		public const string InListAlready="This dictation is in the list already.";
		public const string ListsTooLong="The practice's lists are too long for a draft. The text as dictated is below.";
		public const string OtherKind="No lines can be made from this dictation. The text as dictated is below.";
		///<summary>Add as Dictated pressed, and today has no note that takes it.</summary>
		public const string NoVisitNote="There is no group note of today that can be typed in, or more than one. Copy the text and paste it where it belongs.";
		///<summary>The same of a dictation of another day: its text belongs to that day's visit.</summary>
		public static string GetNoVisitNote(DateTime date,DateTime dateToday) {
			return date.Date==dateToday.Date ? NoVisitNote : NoVisitNote.Replace("today",date.ToShortDateString(),StringComparison.Ordinal);
		}
		///<summary>Beside the place's name while the practice has drafts off: said before anything is spoken.</summary>
		public const string OnlyText="text only, since drafts are turned off";

		public static string GetNothingFound(DictationPlaceKind dictationPlaceKind) {
			return "No "+GetWhat(dictationPlaceKind)+" was found in this dictation. The text as dictated is below.";
		}
		#endregion Texts
	}
}

// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2): what staff read about documents drafted from the chart: that one is being written, why
// there is none, what to check in it, and why it cannot go out yet. A refusal this build does not know gets the API's own words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static class DocumentDraftTexts {
		public const string Reading="Reading the chart...";
		public const string ReadFailed="The chart could not be read. Close this window and try again.";
		public const string Choose="Untick what it should not be written from, then press Write.";
		public const string NothingToWriteFrom="There is nothing on the chart to write this from.";
		public const string NothingCompleted="Nothing is completed on this day. Set the visit's procedures complete first, or choose another visit.";
		public const string NothingTicked="Tick at least one thing to write it from.";
		public const string Writing="Writing the draft. This can take a minute or two; you can go on working in other windows.";
		public const string ReadFirst="This is a draft: read it before you use it.";
		public const string SourceTitle="The text it is written from. The patient's name, birth date and numbers are taken out before it leaves the practice.";
		public const string SourceTitleWritten="What it was written from. Click a sentence to see what it rests on.";
		public const string SourceChanged="What is ticked has changed: Write Again uses it.";
		public const string NotFound="Not found in the notes: check";
		public const string Blank="A blank: fill it in, or take it out";
		///<summary>A blank that stands for what the API took out: the patient's name or number, or a name or word that is the same.</summary>
		public const string BlankTakenOut="A name or number was taken out before sending: write in who or what it is, or take it out";
		private const string _blankTakenOutKind=" was taken out before sending: write it in, or take it out";
		///<summary>Over a draft that came with questions alone.</summary>
		public const string OnlyQuestions="No text came back. What it asks is listed below: answer it with other ticks or in What to change and press Write Again, or write the text yourself.";
		///<summary>Of a visit summary; when the API withheld it, the reason is among the draft's questions.</summary>
		public const string AftercareNotThereAsks="No aftercare came with it: see what is listed below.";
		public const string AftercareNotThere="No aftercare came with it.";
		///<summary>Of a medicine, a dose, or how often or how long, in the summary itself.</summary>
		public const string Medicine="Not said so in the notes: confirm or take out";
		public const string MedicineInAftercare="Right for this patient? Confirm or take out";
		///<summary>Where Visit Summary would be, for an OpenPMS API without Feature Aftercare.</summary>
		public const string SummaryNeedsNewerApi="A visit summary needs a newer OpenPMS API: this one does not say which part of it is general aftercare.";
		public const string SummaryNeedsNewerApiShort="Needs a newer OpenPMS API";
		public const string Question="Question";
		///<summary>What came as a question but asks nothing: why the aftercare was withheld, a word that is not in the notes.</summary>
		public const string Remark="Remark";
		public const string AftercareTitle="Aftercare: general advice, not from the visit's notes. Read it before it goes out.";
		public const string AftercareOwnTitle="Aftercare: the practice's own text. Read it before it goes out.";
		///<summary>Over the aftercare in what goes out.</summary>
		public const string AftercareHeading="Aftercare";
		public const string AftercareLeftOut="General aftercare came with the draft and was left out: it was not asked for.";
		public const string AftercareUnticked="Read the aftercare and tick \"I have read the aftercare\", or press Take Out.";
		public const string NoText="There is no text yet.";
		public const string StillWriting="Wait until the draft is written.";
		public const string AskChanges="Close this window? The text is kept nowhere else, and your changes to it are lost.";
		public const string AskWriteAgain="Write it again? The draft on the screen, with your changes, goes along as the one to change, but the new one may say things differently.";
		public const string KeepNamesPatient="The aftercare names the patient. Take the name out before you keep it for other patients.";
		public const string Kept="Kept. It is used word for word the next time these procedures are completed.";
		public const string Forgotten="The practice's text is no longer used for these procedures.";
		public const string KeepFailed="The text could not be kept.";
		public const string Failed="The draft could not be written.";

		public static string GetTitle(DocumentKind documentKind) {
			return documentKind==DocumentKind.ClaimNarrative ? "Claim Narrative" : documentKind==DocumentKind.ReferralLetter ? "Referral Letter" : "Visit Summary";
		}

		public static string GetTooLong(int countOver,DocumentSource documentSourceLongest) {
			return "What is ticked is "+countOver.ToString("N0",CultureInfo.CurrentCulture)+" characters too long to write from. Untick something; the longest is \""
				+documentSourceLongest.What+"\" ("+documentSourceLongest.Text.Length.ToString("N0",CultureInfo.CurrentCulture)+" characters).";
		}

		///<summary>What a refusal of createSpeechJob or createSpeechDraft means.</summary>
		public static string GetProblem(ApiException apiException) {
			switch(apiException.Code) {
				case SpeechClient.CodeDraftsOff:
					return "Drafts are turned off for the practice (Setup > Chart > Dictation, Practice).";
				case "drafts_unconfigured":
					return "The OpenPMS API is not set up with a language model provider. Tell whoever looks after it.";
				case "redaction_unsafe":
					return "The patient's name and numbers could not be taken out of the text reliably, so nothing was sent.";
				case "patient_unavailable":
					return "The patient's chart could not be read, so nothing was sent. Try again.";
				case "draft_unusable":
					return Unusable;
				case "draft_rejected":
					return "The language model provider refused this request; asking again will not help. Untick something, or write it yourself.";
				case "provider_unavailable":
					return "The language model provider is not answering. Try again in a few minutes.";
				case "context_too_large":
					return "What is ticked is too long to write from. Untick something.";
			}
			if(apiException.Status==0) {
				return "The OpenPMS API did not answer. Try again.";
			}
			if(apiException.Status==403) {
				return SpeechEntry.TextNoPermission;
			}
			return "The draft could not be written: "+apiException.Message.TrimEnd('.')+".";
		}

		public const string Unusable="No usable draft came back. Try again.";

		public static string GetWhyQuestion(string question) {
			return question.Contains('?') ? Question : Remark;
		}

		public static string GetWhyBlank(string blank) {
			string kind=DraftPlaceholders.GetKinds(blank);
			if(kind!="") {//the API said what it was
				return char.ToUpperInvariant(kind[0])+kind.Substring(1)+_blankTakenOutKind;
			}
			return DocumentNames.IsTakenOut(blank) ? BlankTakenOut : Blank;
		}

		///<summary>Over a draft: to read it, and how much there is to check.</summary>
		public static string GetDraftLine(int countToCheck) {
			return countToCheck==0 ? ReadFirst : ReadFirst+" "+(countToCheck==1 ? "1 place is" : countToCheck.ToString(CultureInfo.CurrentCulture)+" places are")
				+" listed below to check.";
		}

		public static string GetDrugsLeft(int count) {
			return count==1 ? "1 medicine, dose or time is to be confirmed. Select it in the list and press Confirm, or take it out."
				: count.ToString(CultureInfo.CurrentCulture)+" medicines, doses or times are to be confirmed. Select each in the list and press Confirm, or take it out.";
		}

		public static string GetBlankLeft(string blank) {
			return "The text still has "+blank+" in it. Write in what belongs there, or take it out.";
		}

		private const int _maxWordsNamed=4;

		///<summary>Why a text is not kept for other patients.</summary>
		public static string GetKeepNamesMedicine(IEnumerable<string> listWords) {
			List<string> listDistinct=listWords.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			return "The aftercare says "+string.Join(", ",listDistinct.Take(_maxWordsNamed).Select(x => "\""+x+"\""))+(listDistinct.Count>_maxWordsNamed ? " and more" : "")
				+". A medicine, a dose or how long to take one is not kept for other patients: take it out first.";
		}

		///<summary>Asked once for each draft when it is used with marks left.</summary>
		public static string GetAskOnUse(int countMarked) {
			return (countMarked==1 ? "1 sentence is" : countMarked.ToString(CultureInfo.CurrentCulture)+" sentences are")+" still marked to check. Use the text all the same?";
		}

		private const int _maxCodesNamed=3;

		///<summary>The tick for the practice's own aftercare, with the completed procedures it says nothing about.</summary>
		public static string GetUseOwn(IReadOnlyCollection<DocumentCode> listCodesWithout) {
			const string text="Use the practice's own aftercare text";
			if(listCodesWithout.Count==0) {
				return text;
			}
			int countMore=listCodesWithout.Count-_maxCodesNamed;
			return text+" (none for "+string.Join(", ",listCodesWithout.Take(_maxCodesNamed).Select(x => x.ProcCode))
				+(countMore>0 ? " and "+countMore.ToString(CultureInfo.CurrentCulture)+" more" : "")+")";
		}
	}
}

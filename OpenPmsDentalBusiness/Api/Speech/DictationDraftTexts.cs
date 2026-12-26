// SCRIBE-3 (docs/specs/scribe-structured-entry.md, section 5): what staff read about drafts: that one is being made, why there is none, what to check in
// it, and in Setup > Chart > Dictation what leaves the practice when drafts are on. A refusal this build does not know gets the API's own words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>Why there is no draft, and whether asking again can help.</summary>
	public sealed class DictationDraftProblem {
		public string Text { get; }
		public bool CanTryAgain { get; }

		public DictationDraftProblem(string text,bool canTryAgain) {
			Text=text;
			CanTryAgain=canTryAgain;
		}
	}

	public static class DictationDraftTexts {
		private const string _useAsDictated=" The text as dictated is below.";
		public const string MakingSummary="Writing the summary. This can take a minute or two; the text as dictated is below.";
		public const string MakingTemplate="Filling the template. This can take a minute or two; the text as dictated is below.";
		public const string ChooseTemplate="Press Choose Template to pick the auto note to fill. The text as dictated is below.";
		///<summary>Over a draft's own text.</summary>
		public const string ReadFirst="This is a draft: read it before you add it.";
		public const string WithoutChanges="It was made without your changes to the dictated text.";
		public const string DictatedTitle="As dictated. Click in the draft to see the words it rests on.";
		///<summary>As DictatedTitle, where the recording can be played from a passage.</summary>
		public const string DictatedTitleHeard="As dictated. Click in the draft to see and hear the words it rests on.";
		public const string NotFound="Not found in the dictation: check";
		public const string Uncertain="The draft is not sure: check";
		public const string TakenOut="The patient's name or number was taken out before sending: write it in, or take this out";
		private const string _takenOutKind=" was taken out before sending: write it in, or take this out";
		///<summary>Of more than one; as long as the other, so that it fits its line.</summary>
		private const string _takenOutKinds=" were taken out: write them in, or take this out";
		public const string Question="Question";
		public const string AskOtherTemplate="Fill another template? Your changes to this one are thrown away.";
		public const string TemplateGone="This auto note is no longer there. Choose another template."+_useAsDictated;
		public const string NothingToFill="This auto note has no blanks that a dictation can fill. Choose another template."+_useAsDictated;
		public const string OldJob="This was dictated before drafts were turned on, so no template can be filled from it. Dictate it again, or use the text as dictated below.";
		public const string Failed="The draft could not be made."+_useAsDictated;
		public const string Unusable="No usable draft came back."+_useAsDictated;
		///<summary>In Setup > Chart > Dictation, with the setting that turns drafts on.</summary>
		public const string SettingDescription="On, a user can ask for a summary of a dictation, have an auto note filled from it, or have a claim narrative, a referral letter or a visit "
			+"summary written from the chart; and a dictated treatment, next step, lab case or medical history is made into lines to check. The text of that dictation, or the chart's notes the user ticked, then leaves the "
			+"practice: the practice's OpenPMS API sends it to its language model provider, with the patient's name, birth date, numbers and address taken "
			+"out. What was said or noted can still identify a patient, so the practice needs an agreement with the provider that covers patient information. "
			+"Recordings are never sent. A document is sent when a user presses Write. A dictated note's text is sent when a user asks for a summary or a template; for a user "
			+"whose Show first (This Computer) is one of those, by itself as soon as it is ready. The text of a treatment, next step, lab case or medical history is always sent by itself. "
			+"Off, nothing leaves the practice.";
		public const string AskTurnOn="Turn drafts on?\r\n\r\nThe text of dictations, and the chart's notes a document is written from, will then leave the practice when a user asks for a draft: the practice's OpenPMS API sends it to its "
			+"language model provider, with the patient's name, birth date, numbers and address taken out. The text of a dictated treatment, next step, lab case or medical history, and "
			+"of each dictation of a user whose Show first is Summary or Filled Template, is sent by itself as soon as it is ready.\r\n\r\nTurn this on only if the practice has an agreement with the "
			+"provider that covers patient information.";
		///<summary>Beside Show first (Setup > Chart > Dictation, This Computer).</summary>
		public const string ShowFirstSends="With Summary or Filled Template, each dictation's text is then sent by itself as soon as it is ready.";
		///<summary>Asked once, when a user who saw the text as dictated first chooses one of the others.</summary>
		public const string AskShowFirst="Show a draft first?\r\n\r\nEach dictation's text is then sent by itself as soon as it is ready, without another press: the practice's OpenPMS API sends it "
			+"to its language model provider, with the patient's name, birth date, numbers and address taken out. With As Dictated first, a note's text is sent only when you choose Summary or "
			+"Filled Template for it.";
		///<summary>Under the settings while drafts are on.</summary>
		public const string SettingsNote="Drafts are on: dictated text and chart notes can go to the language model provider.";

		///<summary>What a refusal of createSpeechDraft means.</summary>
		public static DictationDraftProblem GetProblem(ApiException apiException) {
			switch(apiException.Code) {
				case SpeechClient.CodeDraftsOff:
					return new DictationDraftProblem("Drafts are turned off for the practice (Setup > Chart > Dictation, Practice)."+_useAsDictated,false);
				case "drafts_unconfigured":
					return new DictationDraftProblem("The OpenPMS API is not set up with a language model provider. Tell whoever looks after it."+_useAsDictated,false);
				case "redaction_unsafe":
					return new DictationDraftProblem("The patient's name and numbers could not be taken out of the text reliably, so nothing was sent."+_useAsDictated,false);
				case "patient_unavailable":
					return new DictationDraftProblem("The patient's chart could not be read, so nothing was sent."+_useAsDictated,true);
				case "draft_unusable":
					return new DictationDraftProblem(Unusable,true);
				case "draft_rejected":
					return new DictationDraftProblem("The language model provider refused this request; asking again will not help."+_useAsDictated,false);
				case "provider_unavailable":
					return new DictationDraftProblem("The language model provider is not answering. Try again in a few minutes."+_useAsDictated,true);
				case "context_too_large":
					return new DictationDraftProblem("This template is too long for a draft. Choose another template."+_useAsDictated,false);
				case SpeechClient.CodeWrongState:
					return new DictationDraftProblem("This dictation is no longer waiting to be reviewed.",false);
				case "no_draft_for_kind":
					return new DictationDraftProblem(OldJob,false);
			}
			if(apiException.Status==0) {
				return new DictationDraftProblem("The OpenPMS API did not answer."+_useAsDictated,true);
			}
			if(apiException.Status==403) {
				return new DictationDraftProblem(SpeechEntry.TextNoPermission,false);
			}
			if(apiException.Status==404) {
				return new DictationDraftProblem(DictationTexts.Gone,false);
			}
			return new DictationDraftProblem("The draft could not be made: "+apiException.Message.TrimEnd('.')+"."+_useAsDictated,apiException.Status>=500);
		}

		public static string GetWhy(DictationMark dictationMark) {
			switch(dictationMark) {
				case DictationMark.NotFound: return NotFound;
				case DictationMark.Uncertain: return Uncertain;
				case DictationMark.TakenOut: return TakenOut;
				default: return "";
			}
		}

		///<summary>As the other; of something taken out it says what it was, when the draft does ("A birth date was taken out ...").</summary>
		public static string GetWhy(DictationDraftSpan dictationDraftSpan) {
			string kinds=dictationDraftSpan.Mark==DictationMark.TakenOut ? DraftPlaceholders.GetKinds(dictationDraftSpan.What) : "";
			if(kinds=="") {
				return GetWhy(dictationDraftSpan.Mark);
			}
			return char.ToUpperInvariant(kinds[0])+kinds.Substring(1)+(kinds.Contains(" and ",StringComparison.Ordinal) ? _takenOutKinds : _takenOutKind);
		}

		///<summary>Of a blank whose answer is not one of the practice's responses: the answer is not used.</summary>
		public static string GetNotAResponse(string prompt,string answer) {
			string text=string.Join(" ",answer.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
			return prompt+": \""+(text.Length<=80 ? text : text.Substring(0,80)+"...")+"\" is not one of its responses, so it was left open.";
		}

		///<summary>Something was said about a pick list, but not which of its responses.</summary>
		public static string GetUnclear(string prompt) {
			return prompt+": what was said about it was not clear, so it was left open.";
		}

		public static string GetNotUsed(string prompt) {
			return prompt+": the answer could not be used, so it was left open.";
		}

		///<summary>Over a draft: to read it, how much is marked, and the blanks nobody spoke about.</summary>
		public static string GetDraftLine(int countMarked,int countOpen,bool isDictationCorrected) {
			string text=ReadFirst;
			if(countMarked>0) {
				text+=" "+(countMarked==1 ? "1 place is" : countMarked+" places are")+" marked to check.";
			}
			if(countOpen>0) {
				text+=" "+(countOpen==1 ? "1 blank stays open: nothing was said about it." : countOpen+" blanks stay open: nothing was said about them.");
			}
			return isDictationCorrected ? text+" "+WithoutChanges : text;
		}

		///<summary>Asked once when a draft is added with marks left.</summary>
		public static string GetAskOnAdd(int countMarked) {
			return (countMarked==1 ? "1 place of this draft is still marked to check." : countMarked+" places of this draft are still marked to check.")
				+" Add it to the note all the same?";
		}
	}
}

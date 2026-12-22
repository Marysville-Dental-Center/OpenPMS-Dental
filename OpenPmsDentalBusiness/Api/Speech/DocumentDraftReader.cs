// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, sections 2 and 4): reads a document's draft, as DictationDraftReader reads a summary's and with its
// bounds and checks: untrusted text, refused as a whole when it is of another shape or too long. Each sentence is a span with the words its paragraph
// rests on in the text it was written from, marked while the paragraph is not found there; words found only in what was typed for the request, not in the
// chart's texts, do not count. The names are put in here, after the draft came back. General aftercare stands apart from the rest, and is left out when it was not asked for. The practice's letter prints its own
// greeting and signature, so a letter's are taken off. No message holds a word of a draft.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>A document's draft as staff see it.</summary>
	public sealed class DocumentDraftTextParts {
		public DictationDraftText Main { get; }
		///<summary>The model's general aftercare, null for none.</summary>
		public DictationDraftText? Aftercare { get; }

		public DocumentDraftTextParts(DictationDraftText dictationDraftTextMain,DictationDraftText? dictationDraftTextAftercare) {
			Main=dictationDraftTextMain;
			Aftercare=dictationDraftTextAftercare;
		}
	}

	public static class DocumentDraftReader {
		public const string KindDocument="Document";
		public const string BetweenParagraphs="\r\n\r\n";
		private const int _maxGreeting=80;
		private const int _maxGreetingWords=6;
		private const int _maxSignature=160;
		private static readonly Regex _regexGreeting=new Regex(@"^(?:dear|hello|hi)\b(?:[^.\r\n]|(?<=\b(?:dr|mr|mrs|ms|prof|[a-z]))\.)*[,:]$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
		///<summary>What closes a letter, before the comma or the line's end; a sentence that goes on after it is the letter's ("Thank you, and please ...").</summary>
		private static readonly Regex _regexClosing=new Regex(@"^(?:(?:very\s+)?sincerely(?:\s+yours)?|(?:(?:with\s+)?(?:kind|best|warm|warmest)\s+)?regards|respectfully(?:\s+yours)?|yours\s+(?:sincerely|truly|faithfully)"
			+@"|(?:many\s+)?thanks|thank\s+you)\s*(?:[,\r\n]|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
		private static readonly Regex _regexSignatureWord=new Regex(@"^(?:\p{Lu}[\p{L}\p{N}'\u2019.-]*|de|der|den|van|von|la|di|del|da|the|and|at|of|your|doctor|dentist|provider|hygienist|practice|office|team|staff|&)$",
			RegexOptions.CultureInvariant);

		///<summary>documentRequestText: what the draft was written from. isAftercareAsked: general aftercare may be in it. Main has no words when the draft only
		///asks: its questions say why. Throws InvalidDataException for one that is no document or has nothing in it.</summary>
		public static DocumentDraftTextParts Read(SpeechDraft speechDraft,DocumentKind documentKind,DocumentRequestText documentRequestText,DocumentNames documentNames,
			bool isAftercareAsked)
		{
			if(speechDraft.Kind!=KindDocument || speechDraft.Content.ValueKind!=JsonValueKind.Object) {
				throw new InvalidDataException("not a draft of the kind asked for");
			}
			DictationDraftReader.Reading reading=new DictationDraftReader.Reading(documentRequestText.Text);
			List<(string text,List<DictationQuote> quotes,bool isVerified)> listMain=new List<(string,List<DictationQuote>,bool)>();
			List<(string text,List<DictationQuote> quotes,bool isVerified)> listAftercare=new List<(string,List<DictationQuote>,bool)>();
			List<string> listQuestions=DictationDraftReader.ReadQuestions(speechDraft.Content);
			bool isAftercareLeftOut=false;
			List<JsonElement> listParagraphs=DictationDraftReader.GetItems(speechDraft.Content,"Paragraphs",isOptional:true);
			foreach(JsonElement jsonElement in listParagraphs) {
				string text=documentNames.Fill(reading.Take(DictationDraftReader.GetText(jsonElement,"Text")));
				List<DictationQuote> listQuotes=reading.GetQuotes(jsonElement,out bool isVerified);
				if(text=="") {
					continue;
				}
				if(DictationDraftReader.GetBoolean(jsonElement,"Aftercare")) {
					if(isAftercareAsked && documentKind==DocumentKind.VisitSummary) {
						listAftercare.Add((text,new List<DictationQuote>(),true));//general advice rests on nothing; the whole of it has a tick of its own
					}
					else {
						isAftercareLeftOut=true;
					}
					continue;
				}
				if(listQuotes.RemoveAll(x => x.Start+x.Length>documentRequestText.LengthChart)>0) {
					isVerified=false;
				}
				listMain.Add((text,listQuotes,isVerified));
			}
			if(listParagraphs.Count==0) {//without paragraphs nothing says what it rests on; with them the whole text could hide aftercare
				foreach(string text in documentNames.Fill(reading.Take(DictationDraftReader.GetText(speechDraft.Content,"Text")))
					.Split(BetweenParagraphs,StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
				{
					listMain.Add((text,new List<DictationQuote>(),false));
				}
			}
			if(documentKind==DocumentKind.ReferralLetter) {
				TakeOffGreeting(listMain,documentNames);
			}
			if(listMain.Count==0 && listQuestions.Count==0) {
				throw new InvalidDataException("nothing in it");
			}
			if(isAftercareLeftOut) {
				listQuestions.Add(DocumentDraftTexts.AftercareLeftOut);
			}
			return new DocumentDraftTextParts(Join(listMain,listQuestions),listAftercare.Count==0 ? null : Join(listAftercare,Array.Empty<string>()));
		}

		private static void TakeOffGreeting(List<(string text,List<DictationQuote> quotes,bool isVerified)> listParagraphs,DocumentNames documentNames) {
			if(listParagraphs.Count>1 && listParagraphs[0].text.Length<=_maxGreeting && _regexGreeting.IsMatch(listParagraphs[0].text+(IsDearSomeone(listParagraphs[0].text) ? "," : ""))
				&& CountWords(listParagraphs[0].text)<=_maxGreetingWords)
			{
				listParagraphs.RemoveAt(0);
			}
			for(int i=listParagraphs.Count-1;i>=Math.Max(1,listParagraphs.Count-4);i--) {//the name may be a paragraph of its own after it
				if(IsSignature(string.Join("\n",listParagraphs.Skip(i).Select(x => x.text)),documentNames)) {
					listParagraphs.RemoveRange(i,listParagraphs.Count-i);
					return;
				}
			}
		}

		///<summary>"Dear Doctor", its comma forgotten.</summary>
		private static bool IsDearSomeone(string text) {
			return text.StartsWith("Dear ",StringComparison.OrdinalIgnoreCase) && !text.EndsWith(',') && !text.EndsWith(':');
		}

		private static int CountWords(string text) {
			return text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Length;
		}

		///<summary>A closing with nothing after it but a name or a title.</summary>
		private static bool IsSignature(string text,DocumentNames documentNames) {
			Match match=_regexClosing.Match(text);
			if(text.Length>_maxSignature || !match.Success) {
				return false;
			}
			string after=text.Substring(match.Length);
			foreach(string name in DocumentNames.Tokens.Concat(new[] { documentNames.DoctorName,documentNames.PracticeName,documentNames.PracticePhone })
				.Concat(DraftPlaceholders.All).Where(x => x!="").OrderByDescending(x => x.Length))
			{
				after=after.Replace(name," ",StringComparison.OrdinalIgnoreCase);
			}
			return after.Split(new[] { ' ',',','\r','\n','\t' },StringSplitOptions.RemoveEmptyEntries).All(x => x=="." || _regexSignatureWord.IsMatch(x));
		}

		private static DictationDraftText Join(List<(string text,List<DictationQuote> quotes,bool isVerified)> listParagraphs,IReadOnlyList<string> listQuestions) {
			StringBuilder stringBuilder=new StringBuilder();
			List<DictationDraftSpan> listSpans=new List<DictationDraftSpan>();
			foreach((string text,List<DictationQuote> listQuotes,bool isVerified) in listParagraphs) {
				if(stringBuilder.Length>0) {
					stringBuilder.Append(BetweenParagraphs);
				}
				foreach((int start,int length) in TextSentences.Split(text)) {
					listSpans.Add(new DictationDraftSpan(stringBuilder.Length+start,length,text.Substring(start,length),listQuotes,isVerified ? DictationMark.None : DictationMark.NotFound));
				}
				stringBuilder.Append(text);
			}
			return new DictationDraftText(stringBuilder.ToString(),listSpans,listQuestions,isUntilConfirmed:true);
		}

		///<summary>A text of the practice's own, as a draft with nothing to check.</summary>
		public static DictationDraftText FromText(string text) {
			return new DictationDraftText(text,new List<DictationDraftSpan> { new DictationDraftSpan(0,text.Length,text,Array.Empty<DictationQuote>(),DictationMark.None) },
				Array.Empty<string>(),isUntilConfirmed:true);
		}
	}
}

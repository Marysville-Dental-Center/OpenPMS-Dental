// SCRIBE-3 (docs/specs/scribe-structured-entry.md, section 5): a draft as staff correct it: its text, and for each sentence or filled blank the words of
// the dictation it rests on and whether it is marked. Edit follows the user's typing, so each stays on its own words; one the user changed has been
// looked at and loses its mark. DictationDraftReader makes it. No window; nothing is logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>Why a sentence or blank is marked.</summary>
	public enum DictationMark {
		None,
		///<summary>Not every quote was found in the dictation, or it has none.</summary>
		NotFound,
		///<summary>A filled blank the draft itself was unsure of.</summary>
		Uncertain,
		///<summary>It holds the placeholder of something of the patient's that was taken out before sending.</summary>
		TakenOut,
	}

	///<summary>Words of the dictation, as it is shown to staff.</summary>
	public sealed class DictationQuote {
		public int Start { get; }
		public int Length { get; }

		public DictationQuote(int start,int length) {
			Start=start;
			Length=length;
		}
	}

	///<summary>A sentence or a filled blank in the draft's text.</summary>
	public sealed class DictationDraftSpan {
		public int Start { get; internal set; }
		public int Length { get; internal set; }
		///<summary>The sentence, or the blank's name and what it was filled with.</summary>
		public string What { get; }
		///<summary>Its words in the dictation, those that were found.</summary>
		public IReadOnlyList<DictationQuote> Quotes { get; }
		public DictationMark Mark { get; }
		///<summary>The user changed it, or took it out.</summary>
		public bool IsEdited { get; internal set; }

		public DictationDraftSpan(int start,int length,string what,IReadOnlyList<DictationQuote> listQuotes,DictationMark dictationMark) {
			Start=start;
			Length=length;
			What=what;
			Quotes=listQuotes;
			Mark=dictationMark;
		}

		public bool IsMarked {
			get {
				return Mark!=DictationMark.None && !IsEdited;
			}
		}
	}

	public sealed class DictationDraftText {
		///<summary>As the draft came.</summary>
		public string TextMade { get; }
		///<summary>With the user's corrections.</summary>
		public string Text { get; private set; }
		public IReadOnlyList<DictationDraftSpan> Spans { get; }
		///<summary>What the draft asks, and the answers that could not be used.</summary>
		public IReadOnlyList<string> Questions { get; }

		public DictationDraftText(string text,IReadOnlyList<DictationDraftSpan> listSpans,IReadOnlyList<string> listQuestions) {
			TextMade=text;
			Text=text;
			Spans=listSpans;
			Questions=listQuestions;
		}

		public List<DictationDraftSpan> GetMarked() {
			return Spans.Where(x => x.IsMarked).ToList();
		}

		///<summary>The auto note's prompts still in the text: those nobody spoke about, until staff fill them.</summary>
		public int CountOpen {
			get {
				return AutoNoteControls.GetPrompts(Text).Count(x => x.Value!=AutoNoteProcedures.GetPromptText());
			}
		}

		///<summary>The user typed: textNew is the whole text. What lies between the longest common beginning and end was changed.</summary>
		public void Edit(string textNew) {
			if(textNew==Text) {
				return;
			}
			int lengthShorter=Math.Min(Text.Length,textNew.Length);
			int start=0;
			while(start<lengthShorter && Text[start]==textNew[start]) {
				start++;
			}
			int end=0;
			while(end<lengthShorter-start && Text[Text.Length-1-end]==textNew[textNew.Length-1-end]) {
				end++;
			}
			int endOld=Text.Length-end;
			int shift=textNew.Length-Text.Length;
			foreach(DictationDraftSpan dictationDraftSpan in Spans) {
				int endSpan=dictationDraftSpan.Start+dictationDraftSpan.Length;
				if(endSpan<=start) {
					continue;//before the change
				}
				if(dictationDraftSpan.Start>=endOld) {
					dictationDraftSpan.Start+=shift;//after it
					continue;
				}
				dictationDraftSpan.IsEdited=true;
				int endSpanNew=endSpan>=endOld ? endSpan+shift : start;
				dictationDraftSpan.Start=Math.Min(dictationDraftSpan.Start,start);
				dictationDraftSpan.Length=Math.Max(0,endSpanNew-dictationDraftSpan.Start);
			}
			Text=textNew;
		}

		///<summary>The sentence or blank at a place of the text, null where the auto note's own words are.</summary>
		public DictationDraftSpan? FindAt(int index) {
			return Spans.Where(x => x.Length>0 && index>=x.Start && index<=x.Start+x.Length).OrderBy(x => index==x.Start+x.Length ? 1 : 0).FirstOrDefault();
		}
	}
}

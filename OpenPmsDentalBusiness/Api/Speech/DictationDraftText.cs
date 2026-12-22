// SCRIBE-3 (docs/specs/scribe-structured-entry.md, section 5): a draft as staff correct it: its text, and for each sentence or filled blank the words of
// the dictation it rests on and whether it is marked. Edit follows the user's typing, so each stays on its own words; one the user changed has been
// looked at and loses its mark. In a document, which leaves the practice, a sentence that was not found keeps its mark until it is confirmed or written
// anew (isUntilConfirmed). GetKept and Restore take the marks with a text into the next window, in memory alone. DictationDraftReader makes it. No
// window; nothing is logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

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
		///<summary>The user says it is right as it stands.</summary>
		public bool IsConfirmed { get; internal set; }
		///<summary>Of a document: most of its words are other ones now, or it is gone.</summary>
		internal bool IsRewritten;
		///<summary>Of a document: a change alone does not take the mark away.</summary>
		internal bool IsUntilConfirmed;
		///<summary>Of a document: its words when it was taken out, by which it is known again.</summary>
		internal string TextTakenOut="";

		public DictationDraftSpan(int start,int length,string what,IReadOnlyList<DictationQuote> listQuotes,DictationMark dictationMark) {
			Start=start;
			Length=length;
			What=what;
			Quotes=listQuotes;
			Mark=dictationMark;
		}

		public bool IsMarked {
			get {
				return Mark!=DictationMark.None && !IsConfirmed && !(IsUntilConfirmed ? IsRewritten : IsEdited);
			}
		}
	}

	///<summary>A text as the user left it, with its sentences' places and marks, for the next window. In memory alone.</summary>
	public sealed class DictationDraftTextKept {
		internal string TextMade="";
		internal readonly List<(int start,int length,bool isEdited,bool isConfirmed,bool isRewritten,string textTakenOut)> ListSpans=
			new List<(int start,int length,bool isEdited,bool isConfirmed,bool isRewritten,string textTakenOut)>();
		public string Text { get; internal set; }="";
	}

	public sealed class DictationDraftText {
		private static readonly Regex _regexWord=new Regex(@"[\p{L}\p{N}]+",RegexOptions.CultureInvariant);
		///<summary>As the draft came.</summary>
		public string TextMade { get; }
		///<summary>With the user's corrections.</summary>
		public string Text { get; private set; }
		public IReadOnlyList<DictationDraftSpan> Spans { get; }
		///<summary>What the draft asks, and the answers that could not be used.</summary>
		public IReadOnlyList<string> Questions { get; }

		///<summary>isUntilConfirmed: a document's; a marked sentence keeps its mark until it is confirmed, taken out or written anew.</summary>
		public DictationDraftText(string text,IReadOnlyList<DictationDraftSpan> listSpans,IReadOnlyList<string> listQuestions,bool isUntilConfirmed=false) {
			TextMade=text;
			Text=text;
			Spans=listSpans;
			Questions=listQuestions;
			foreach(DictationDraftSpan dictationDraftSpan in listSpans) {
				dictationDraftSpan.IsUntilConfirmed=isUntilConfirmed;
			}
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

		///<summary>The user typed: textNew is the whole text. Only what differs was changed (TextChanges).</summary>
		public void Edit(string textNew) {
			if(textNew==Text) {
				return;
			}
			List<TextChange> listChanges=TextChanges.Get(Text,textNew);
			if(listChanges.Count==1) {
				listChanges[0]=SlideToSentence(listChanges[0],textNew);
			}
			Dictionary<DictationDraftSpan,string> dictTextsBefore=Spans.Where(x => x.IsUntilConfirmed && x.Length>0)
				.ToDictionary(x => x,x => Text.Substring(x.Start,x.Length));
			for(int i=listChanges.Count-1;i>=0;i--) {//from the end, so that the places of those before stay right
				Change(listChanges[i]);
			}
			Text=textNew;
			foreach(DictationDraftSpan dictationDraftSpan in Spans.Where(x => x.IsUntilConfirmed)) {
				if(dictationDraftSpan.Length==0 && dictTextsBefore.TryGetValue(dictationDraftSpan,out string? textBefore)) {
					dictationDraftSpan.TextTakenOut=textBefore;
				}
				FindAgain(dictationDraftSpan);
				dictationDraftSpan.IsRewritten=IsWrittenAnew(dictationDraftSpan.What,Text.Substring(dictationDraftSpan.Start,dictationDraftSpan.Length));
			}
		}

		private void Change(TextChange textChange) {
			int start=textChange.Start;
			int endOld=start+textChange.LengthOld;
			int shift=textChange.LengthNew-textChange.LengthOld;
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
		}

		///<summary>"The cat. " taken out before "The dog." can as well be "cat. The ": of the places that give the same text, the one that begins with a
		///sentence is meant.</summary>
		private TextChange SlideToSentence(TextChange textChange,string textNew) {
			if((textChange.LengthOld==0)==(textChange.LengthNew==0)) {
				return textChange;
			}
			string text=textChange.LengthOld==0 ? textNew : Text;
			int length=textChange.LengthOld+textChange.LengthNew;
			for(int start=textChange.Start;;start--) {
				if(Spans.Any(x => x.Start==start && x.Length>0)) {
					return new TextChange(start,textChange.LengthOld,textChange.LengthNew);
				}
				if(start==0 || text[start-1]!=text[start+length-1]) {
					return textChange;
				}
			}
		}

		///<summary>A sentence of a document taken out and put in again (undone, or moved) has its mark again.</summary>
		private void FindAgain(DictationDraftSpan dictationDraftSpan) {
			if(dictationDraftSpan.Length>0 || dictationDraftSpan.TextTakenOut=="") {
				return;
			}
			int start=Text.IndexOf(dictationDraftSpan.TextTakenOut,StringComparison.Ordinal);
			if(start>=0) {
				dictationDraftSpan.Start=start;
				dictationDraftSpan.Length=dictationDraftSpan.TextTakenOut.Length;
			}
		}

		///<summary>Fewer than half of the sentence's words are left, in their order. One keystroke, or a word more, writes nothing anew.</summary>
		private static bool IsWrittenAnew(string textMade,string textNow) {
			List<string> listMade=_regexWord.Matches(textMade).Select(x => x.Value.ToLowerInvariant()).ToList();
			List<string> listNow=_regexWord.Matches(textNow).Select(x => x.Value.ToLowerInvariant()).ToList();
			return listNow.Count==0 || TextChanges.GetCommon(listMade,listNow).Count*2<listMade.Count;
		}

		///<summary>The user says that this marked sentence is right.</summary>
		public void Confirm(DictationDraftSpan dictationDraftSpan) {
			dictationDraftSpan.IsConfirmed=true;
		}

		public DictationDraftTextKept GetKept() {
			DictationDraftTextKept dictationDraftTextKept=new DictationDraftTextKept { TextMade=TextMade,Text=Text };
			dictationDraftTextKept.ListSpans.AddRange(Spans.Select(x => (x.Start,x.Length,x.IsEdited,x.IsConfirmed,x.IsRewritten,x.TextTakenOut)));
			return dictationDraftTextKept;
		}

		///<summary>The text and marks of an earlier window. Over another draft (the one it was corrected in is not there any more) the text is compared with
		///this one, and what is not in it counts as changed.</summary>
		public void Restore(DictationDraftTextKept dictationDraftTextKept) {
			if(dictationDraftTextKept.TextMade!=TextMade || dictationDraftTextKept.ListSpans.Count!=Spans.Count) {
				Edit(dictationDraftTextKept.Text);
				return;
			}
			Text=dictationDraftTextKept.Text;
			for(int i=0;i<Spans.Count;i++) {
				(Spans[i].Start,Spans[i].Length,Spans[i].IsEdited,Spans[i].IsConfirmed,Spans[i].IsRewritten,Spans[i].TextTakenOut)=dictationDraftTextKept.ListSpans[i];
			}
		}

		///<summary>The sentence or blank at a place of the text, null where the auto note's own words are.</summary>
		public DictationDraftSpan? FindAt(int index) {
			return Spans.Where(x => x.Length>0 && index>=x.Start && index<=x.Start+x.Length).OrderBy(x => index==x.Start+x.Length ? 1 : 0).FirstOrDefault();
		}
	}
}

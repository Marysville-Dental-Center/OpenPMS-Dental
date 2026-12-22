// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3; scribing.md, sections 7 and 9): reads the note the API's language model wrote from a
// recorded visit (an AmbientNote draft). It is untrusted text, read as DictationDraftReader reads a summary: another shape, another section or a text over the
// bounds refuses it as a whole; control characters are taken out; a sentence is verified only when its quotes are where the API says. What it gives is
// sentences in sections: text, with the marks beside it. A number, a code, a tooth or a surface a conversation spoke of is a word of that text and nothing
// else; nothing here reads one out of it, and nothing may. No message or log line holds a word of it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>The sections of a visit's note, in its order. The names are the API's.</summary>
	public enum VisitSectionKind {
		Complaint,
		History,
		FindingsDiscussed,
		PlanDiscussed,
		PatientQuestions,
	}

	///<summary>A section as the draft gave it, and as the reviewer corrects it.</summary>
	public sealed class VisitSectionText {
		public VisitSectionKind Kind { get; }
		public DictationDraftText Text { get; }

		public VisitSectionText(VisitSectionKind visitSectionKind,DictationDraftText dictationDraftText) {
			Kind=visitSectionKind;
			Text=dictationDraftText;
		}
	}

	///<summary>The draft: the sections something was said for, and what it asks.</summary>
	public sealed class VisitDraft {
		public IReadOnlyList<VisitSectionText> Sections { get; }
		public IReadOnlyList<string> Questions { get; }

		public VisitDraft(IReadOnlyList<VisitSectionText> listSections,IReadOnlyList<string> listQuestions) {
			Sections=listSections;
			Questions=listQuestions;
		}
	}

	public static class VisitNoteReader {
		///<summary>transcript: the job's, as the API has it, which the quotes' places are in. Throws InvalidDataException, saying what is wrong but none of its
		///words, for a draft that is not one or has nothing in it.</summary>
		public static VisitDraft Read(SpeechDraft speechDraft,string transcript) {
			if(speechDraft.Kind!=DictationDraftRequest.KindAmbientNote || speechDraft.Content.ValueKind!=JsonValueKind.Object) {
				throw new InvalidDataException("not a visit's note");
			}
			DictationDraftReader.Reading reading=new DictationDraftReader.Reading(transcript);
			Dictionary<VisitSectionKind,Section> dictSections=new Dictionary<VisitSectionKind,Section>();
			foreach(VisitSectionKind visitSectionKind in Enum.GetValues<VisitSectionKind>()) {
				dictSections[visitSectionKind]=new Section(visitSectionKind);
			}
			int countNotUsed=0;
			foreach(JsonElement jsonElement in DictationDraftReader.GetItems(speechDraft.Content,"Sentences",isOptional:true)) {
				if(jsonElement.ValueKind!=JsonValueKind.Object) {
					throw new InvalidDataException("a sentence is no sentence");
				}
				Section section=dictSections[GetKind(DictationDraftReader.GetText(jsonElement,"Section"))];
				string text=reading.Take(DictationDraftReader.GetText(jsonElement,"Text"));
				List<DictationQuote> listQuotes=reading.GetQuotes(jsonElement,out bool isVerified);
				countNotUsed+=section.Add(text,listQuotes,isVerified) ? 0 : 1;
			}
			foreach(Section section in dictSections.Values.Where(x => x.IsEmpty)) {
				//The section's own text is its sentences joined. One without sentences says nothing of what it rests on, so it is one sentence to check.
				foreach(string text in GetWholeTexts(speechDraft.Content,section.Kind)) {
					countNotUsed+=section.Add(reading.Take(text),new List<DictationQuote>(),false) ? 0 : 1;
				}
			}
			List<string> listQuestions=DictationDraftReader.ReadQuestions(speechDraft.Content);
			listQuestions.AddRange(Enumerable.Repeat(VisitTexts.NotUsed,Math.Min(countNotUsed,1)));
			List<VisitSectionText> listSections=dictSections.Values.Where(x => !x.IsEmpty).OrderBy(x => x.Kind).Select(x => x.ToText()).ToList();
			if(listSections.Count==0) {
				throw new InvalidDataException("nothing in it");
			}
			return new VisitDraft(listSections,listQuestions);
		}

		private static VisitSectionKind GetKind(string name) {
			foreach(VisitSectionKind visitSectionKind in Enum.GetValues<VisitSectionKind>()) {
				if(visitSectionKind.ToString()==name) {//not Enum.Parse, which also takes a number
					return visitSectionKind;
				}
			}
			throw new InvalidDataException("a section this note does not have");
		}

		private static List<string> GetWholeTexts(JsonElement jsonElement,VisitSectionKind visitSectionKind) {
			if(visitSectionKind!=VisitSectionKind.PatientQuestions) {
				return new List<string> { DictationDraftReader.GetText(jsonElement,visitSectionKind.ToString()) };
			}
			List<string> listTexts=new List<string>();
			foreach(JsonElement jsonElementQuestion in DictationDraftReader.GetItems(jsonElement,visitSectionKind.ToString(),isOptional:true)) {
				if(jsonElementQuestion.ValueKind!=JsonValueKind.String) {
					throw new InvalidDataException("a patient's question is not text");
				}
				listTexts.Add(jsonElementQuestion.GetString()!);
			}
			return listTexts;
		}

		///<summary>A section being read.</summary>
		private sealed class Section {
			private readonly StringBuilder _stringBuilder=new StringBuilder();
			private readonly List<DictationDraftSpan> _listSpans=new List<DictationDraftSpan>();
			public VisitSectionKind Kind { get; }

			public Section(VisitSectionKind visitSectionKind) {
				Kind=visitSectionKind;
			}

			public bool IsEmpty {
				get {
					return _listSpans.Count==0;
				}
			}

			///<summary>False for a text that would read as an auto note's prompt once it is in the note: it is not used.</summary>
			public bool Add(string text,List<DictationQuote> listQuotes,bool isVerified) {
				if(text=="") {
					return true;
				}
				if(AutoNoteControls.GetPrompts(text).Count>0) {
					return false;
				}
				if(_stringBuilder.Length>0) {
					_stringBuilder.Append(Kind==VisitSectionKind.PatientQuestions ? "\r\n" : " ");//a question a line
				}
				_listSpans.Add(new DictationDraftSpan(_stringBuilder.Length,text.Length,text,listQuotes,DictationDraftReader.GetMark(text,isVerified,false)));
				_stringBuilder.Append(text);
				return true;
			}

			public VisitSectionText ToText() {
				return new VisitSectionText(Kind,new DictationDraftText(_stringBuilder.ToString(),_listSpans,Array.Empty<string>()));
			}
		}
	}
}

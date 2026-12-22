// SCRIBE-3 (docs/specs/scribe-structured-entry.md, section 5; scribing.md, sections 7 and 10): reads the content of a draft. A model wrote it, so it is
// untrusted text: a draft of another shape or over the bounds is refused as a whole; control characters are taken out; markup is text like any other;
// a quote counts only when its place in the transcript is there and holds its words; a blank nobody asked for is not used, and neither is a response
// that is not the practice's or a text that would read as an auto note prompt: those become questions. No message or log line holds a word of it.
// A template's answers are read by the places of the prompts and responses (Feature TemplateAnswers), of an older API by their texts.
// A document's draft is read with the same parts (DocumentDraftReader, SCRIBE-7).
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
	public static partial class DictationDraftReader {
		///<summary>What the API writes in place of the patient's name, number, birth date or address before the text leaves the practice; by kind, one of
		///DraftPlaceholders.</summary>
		public const string Placeholder="[patient]";
		public const int MaxItems=500;
		public const int MaxText=4000;
		public const int MaxTextInAll=60000;
		public const int MaxQuotes=50;
		public const int MaxQuestions=50;
		public const int MaxQuestion=500;

		///<summary>The draft for dictationDraftRequest, as staff see it. transcript: the job's, as the API has it, which the quotes' places are in.
		///listProcedures: the note's, for the Completed Procedures prompt. Throws InvalidDataException, saying what is wrong but none of its words, for a
		///draft that is not one or has nothing in it.</summary>
		public static DictationDraftText Read(SpeechDraft speechDraft,DictationDraftRequest dictationDraftRequest,string transcript,
			List<Procedure>? listProcedures)
		{
			if(speechDraft.Kind!=dictationDraftRequest.Kind || speechDraft.Content.ValueKind!=JsonValueKind.Object || dictationDraftRequest.TreatmentLists!=null) {
				throw new InvalidDataException("not a draft of the kind asked for");//a treatment's: ReadTreatment
			}
			Reading reading=new Reading(transcript);
			return dictationDraftRequest.Template==null ? ReadSummary(speechDraft.Content,reading)
				: ReadTemplate(speechDraft.Content,reading,dictationDraftRequest,listProcedures);
		}

		///<summary>Whether a draft kept on the job answers this request: a template's names every prompt sent, and no other; one read by place has them in their
		///order, and each answer is the response that has its place now, since the practice may have changed the list meanwhile.</summary>
		public static bool IsFor(SpeechDraft speechDraft,DictationDraftRequest dictationDraftRequest) {
			if(speechDraft.Kind!=dictationDraftRequest.Kind) {
				return false;
			}
			if(dictationDraftRequest.Template==null) {
				return true;
			}
			try {
				if(dictationDraftRequest.IsByPlace) {
					List<JsonElement> listFields=GetItems(speechDraft.Content,"Fields");
					return listFields.Count==dictationDraftRequest.Prompts.Count && listFields.Select((x,i) => IsAnswerTo(x,i,dictationDraftRequest.Prompts[i])).All(x => x);
				}
				List<string> listNames=GetItems(speechDraft.Content,"Fields").Select(x => GetText(x,"Prompt")).ToList();
				return listNames.Count==dictationDraftRequest.Prompts.Count
					&& listNames.ToHashSet(StringComparer.Ordinal).SetEquals(dictationDraftRequest.Prompts.Select(x => x.Name));
			}
			catch(InvalidDataException) {
				return false;//a new one is asked for
			}
		}

		private static bool IsAnswerTo(JsonElement jsonElementField,int place,DictationDraftPrompt dictationDraftPrompt) {
			if(GetInteger(jsonElementField,"Index")!=place || !IsText(GetText(jsonElementField,"Prompt"),dictationDraftPrompt.Name)) {
				return false;
			}
			List<long>? listPlaces=GetPlaces(jsonElementField);
			if(dictationDraftPrompt.Options.Count==0) {
				return listPlaces==null;
			}
			string value=GetText(jsonElementField,"Value");
			List<string> listTexts=dictationDraftPrompt.IsSeveral ? GetItems(jsonElementField,"Values",isOptional:true)
				.Select(x => x.ValueKind==JsonValueKind.String ? x.GetString()! : throw new InvalidDataException("an answer is not text")).ToList()
				: value=="" ? new List<string>() : new List<string> { value };
			return listPlaces!=null && listPlaces.Count==listTexts.Count && listPlaces.Select((x,i) => x>=0 && x<dictationDraftPrompt.Options.Count
				&& IsText(listTexts[i],dictationDraftPrompt.Options[(int)x].Key)).All(x => x);
		}

		#region Kinds
		private static DictationDraftText ReadSummary(JsonElement jsonElement,Reading reading) {
			StringBuilder stringBuilder=new StringBuilder();
			List<DictationDraftSpan> listSpans=new List<DictationDraftSpan>();
			void Add(string text,List<DictationQuote> listQuotes,bool isVerified) {
				if(text=="") {
					return;
				}
				if(stringBuilder.Length>0) {
					stringBuilder.Append(' ');
				}
				listSpans.Add(new DictationDraftSpan(stringBuilder.Length,text.Length,text,listQuotes,GetMark(text,isVerified,false)));
				stringBuilder.Append(text);
			}
			foreach(JsonElement jsonElementSentence in GetItems(jsonElement,"Sentences",isOptional:true)) {
				string text=reading.Take(GetText(jsonElementSentence,"Text"));
				Add(text,reading.GetQuotes(jsonElementSentence,out bool isVerified),isVerified);
			}
			if(listSpans.Count==0) {
				Add(reading.Take(GetText(jsonElement,"Note")),new List<DictationQuote>(),false);//without sentences nothing says what it rests on
			}
			if(listSpans.Count==0) {
				throw new InvalidDataException("nothing in it");
			}
			return new DictationDraftText(stringBuilder.ToString(),listSpans,ReadQuestions(jsonElement));
		}

		///<summary>What was found for a blank.</summary>
		private sealed class Answer {
			public readonly List<string> ListChosen=new List<string>();
			public readonly List<DictationQuote> ListQuotes=new List<DictationQuote>();
			public bool IsVerified=true;
			public bool IsUncertain;
		}

		private static DictationDraftText ReadTemplate(JsonElement jsonElement,Reading reading,DictationDraftRequest dictationDraftRequest,
			List<Procedure>? listProcedures)
		{
			Dictionary<AutoNoteBlank,Answer> dictAnswers=new Dictionary<AutoNoteBlank,Answer>();
			HashSet<DictationDraftPrompt> hashSetAnswered=new HashSet<DictationDraftPrompt>();
			List<string> listQuestions=new List<string>();
			List<JsonElement> listFields=GetItems(jsonElement,"Fields");
			if(dictationDraftRequest.IsByPlace) {
				ReadAnswersByPlace(listFields,reading,dictationDraftRequest,dictAnswers,listQuestions);
			}
			List<string> listNames=dictationDraftRequest.Prompts.Select(x => x.Name).ToList();
			for(int i=0;i<listFields.Count && !dictationDraftRequest.IsByPlace;i++) {
				JsonElement jsonElementField=listFields[i];
				string name=GetText(jsonElementField,"Prompt");
				string value=reading.Take(GetText(jsonElementField,"Value"));
				List<DictationQuote> listQuotes=reading.GetQuotes(jsonElementField,out bool isVerified);
				int indexPrompt=Find(name,listNames,listFields.Count==listNames.Count ? i : -1);
				if(indexPrompt==-1 || value=="" || !hashSetAnswered.Add(dictationDraftRequest.Prompts[indexPrompt])) {
					continue;//not asked for, not spoken about, or answered already
				}
				DictationDraftPrompt dictationDraftPrompt=dictationDraftRequest.Prompts[indexPrompt];
				string answerUsed=value;
				if(dictationDraftPrompt.Options.Count>0) {
					int indexOption=Find(value,dictationDraftPrompt.Options.Select(x => x.Key).ToList());
					if(indexOption==-1) {
						listQuestions.Add(DictationDraftTexts.GetNotAResponse(dictationDraftPrompt.Blank.Descript,value));
						continue;
					}
					answerUsed=dictationDraftPrompt.Options[indexOption].Value;
				}
				else if(AutoNoteControls.GetPrompts(value).Count>0) {
					listQuestions.Add(DictationDraftTexts.GetNotUsed(dictationDraftPrompt.Blank.Descript));
					continue;
				}
				if(!dictAnswers.TryGetValue(dictationDraftPrompt.Blank,out Answer? answer)) {
					answer=new Answer();
					dictAnswers[dictationDraftPrompt.Blank]=answer;
				}
				answer.ListChosen.Add(answerUsed);
				answer.ListQuotes.AddRange(listQuotes);
				answer.IsVerified&=isVerified;
				answer.IsUncertain|=GetBoolean(jsonElementField,"Uncertain");
			}
			AutoNoteFilled autoNoteFilled=dictationDraftRequest.Template!.Fill(x => !dictAnswers.TryGetValue(x,out Answer? answer) ? null
				: x.Kind==AutoNoteBlankKind.MultiResponse ? AutoNoteTemplate.GetMultiAnswer(x,answer.ListChosen) : answer.ListChosen[0],listProcedures);
			List<DictationDraftSpan> listSpans=new List<DictationDraftSpan>();
			foreach(AutoNoteSpan autoNoteSpan in autoNoteFilled.Spans.Where(x => !x.IsOpen)) {
				Answer answer=dictAnswers[autoNoteSpan.Blank];
				string text=autoNoteFilled.Text.Substring(autoNoteSpan.Start,autoNoteSpan.Length);
				listSpans.Add(new DictationDraftSpan(autoNoteSpan.Start,autoNoteSpan.Length,autoNoteSpan.Blank.Descript+": "+text,answer.ListQuotes,
					GetMark(text,answer.IsVerified,answer.IsUncertain)));
			}
			return new DictationDraftText(autoNoteFilled.Text,listSpans,listQuestions.Concat(ReadQuestions(jsonElement)).ToList());
		}

		///<summary>Each field is the prompt's that has its place, and its answer the responses that have the places it names: never a text of the answer, which
		///can have a name taken out. A place that was not sent, or one answered twice, means that the answers may be other prompts': the draft is refused.
		///</summary>
		private static void ReadAnswersByPlace(List<JsonElement> listFields,Reading reading,DictationDraftRequest dictationDraftRequest,
			Dictionary<AutoNoteBlank,Answer> dictAnswers,List<string> listQuestions)
		{
			HashSet<long> hashSetPlaces=new HashSet<long>();
			foreach(JsonElement jsonElementField in listFields) {
				long place=GetInteger(jsonElementField,"Index");
				if(place<0 || place>=dictationDraftRequest.Prompts.Count || !hashSetPlaces.Add(place)) {
					throw new InvalidDataException("a prompt's place was not sent, or came twice");
				}
				DictationDraftPrompt dictationDraftPrompt=dictationDraftRequest.Prompts[(int)place];
				string value=reading.Take(GetText(jsonElementField,"Value"));
				bool isUncertain=GetBoolean(jsonElementField,"Uncertain");
				Answer answer=new Answer { IsUncertain=isUncertain };
				answer.ListQuotes.AddRange(reading.GetQuotes(jsonElementField,out answer.IsVerified));
				if(dictationDraftPrompt.Options.Count==0) {
					if(value=="") {
						continue;//not spoken about
					}
					if(AutoNoteControls.GetPrompts(value).Count>0) {
						listQuestions.Add(DictationDraftTexts.GetNotUsed(dictationDraftPrompt.Blank.Descript));
						continue;
					}
					answer.ListChosen.Add(value);
				}
				else {
					List<long>? listChosen=GetPlaces(jsonElementField)?.Distinct().ToList();
					if((listChosen==null && value!="") || (listChosen!=null && (listChosen.Any(x => x<0 || x>=dictationDraftPrompt.Options.Count)
						|| (listChosen.Count>1 && !dictationDraftPrompt.IsSeveral))))
					{
						listQuestions.Add(DictationDraftTexts.GetNotUsed(dictationDraftPrompt.Blank.Descript));
						continue;
					}
					if(listChosen==null || listChosen.Count==0) {
						if(isUncertain) {
							listQuestions.Add(DictationDraftTexts.GetUnclear(dictationDraftPrompt.Blank.Descript));
						}
						continue;
					}
					answer.ListChosen.AddRange(listChosen.Select(x => dictationDraftPrompt.Options[(int)x].Value));
				}
				dictAnswers[dictationDraftPrompt.Blank]=answer;
			}
		}

		///<summary>OptionIndexes; null for none, as a text prompt has them. One that is no whole number is -1.</summary>
		private static List<long>? GetPlaces(JsonElement jsonElementField) {
			if(!jsonElementField.TryGetProperty("OptionIndexes",out JsonElement jsonElementPlaces) || jsonElementPlaces.ValueKind==JsonValueKind.Null) {
				return null;
			}
			return GetItems(jsonElementField,"OptionIndexes").Select(x => x.ValueKind==JsonValueKind.Number && x.TryGetInt64(out long place) ? place : -1).ToList();
		}

		internal static DictationMark GetMark(string text,bool isVerified,bool isUncertain) {
			return DraftPlaceholders.IsIn(text) ? DictationMark.TakenOut : !isVerified ? DictationMark.NotFound
				: isUncertain ? DictationMark.Uncertain : DictationMark.None;
		}

		internal static List<string> ReadQuestions(JsonElement jsonElement) {
			List<string> listQuestions=new List<string>();
			foreach(JsonElement jsonElementQuestion in GetItems(jsonElement,"Questions",isOptional:true)) {
				if(jsonElementQuestion.ValueKind!=JsonValueKind.String) {
					throw new InvalidDataException("a question is not text");
				}
				string question=string.Join(" ",DictationInsertion.Clean(jsonElementQuestion.GetString()).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
				if(question!="" && listQuestions.Count<MaxQuestions) {
					listQuestions.Add(question.Length<=MaxQuestion ? question : question.Substring(0,MaxQuestion)+"...");
				}
			}
			return listQuestions;
		}

		///<summary>The index of the text sent that was answered, -1 for none. The API also takes the patient's names out of the lists (a patient named Crown,
		///a prompt Crown Shade), so a text with the placeholder stands for the one at its own place (indexSame, -1 when places say nothing), else for the only
		///one, that fits around it.</summary>
		private static int Find(string text,List<string> listSent,int indexSame=-1) {
			int index=listSent.IndexOf(text);
			if(index>=0 || !DraftPlaceholders.IsIn(text)) {
				return index;
			}
			Regex regex=GetRegexAround(text);
			if(indexSame>=0 && regex.IsMatch(listSent[indexSame])) {
				return indexSame;
			}
			index=listSent.FindIndex(x => regex.IsMatch(x));
			return index==listSent.FindLastIndex(x => regex.IsMatch(x)) ? index : -1;
		}

		///<summary>text is the one sent, or it with something of the patient's taken out.</summary>
		private static bool IsText(string text,string textSent) {
			return text==textSent || (DraftPlaceholders.IsIn(text) && GetRegexAround(text).IsMatch(textSent));
		}

		private static Regex GetRegexAround(string text) {
			return new Regex("^"+string.Join(".+",DraftPlaceholders.Split(text).Select(Regex.Escape))+"$",
				RegexOptions.NonBacktracking|RegexOptions.CultureInvariant|RegexOptions.Singleline);
		}
		#endregion Kinds

		#region The transcript
		///<summary>The text read so far, and the transcript the quotes are in.</summary>
		internal sealed class Reading {
			private readonly string _transcript;
			private readonly string _textShown;
			///<summary>For each character of the transcript, where it is in the text shown.</summary>
			private readonly int[] _arrayPlaces;
			private readonly int _lengthShown;
			private int _lengthRead;

			public Reading(string transcript) {
				_transcript=transcript;
				string textShown=DictationInsertion.Clean(transcript,out _arrayPlaces);
				int countTrimmed=textShown.Length-textShown.TrimStart().Length;//as DictationJobFlow.Text
				_textShown=textShown.Trim();
				_lengthShown=_textShown.Length;
				for(int i=0;i<_arrayPlaces.Length;i++) {
					_arrayPlaces[i]=Math.Max(0,Math.Min(_lengthShown,_arrayPlaces[i]-countTrimmed));
				}
			}

			///<summary>A text cleaned, when it is within the bounds.</summary>
			public string Take(string text) {
				_lengthRead+=text.Length;
				if(text.Length>MaxText || _lengthRead>MaxTextInAll) {
					throw new InvalidDataException("a text is too long");
				}
				return DictationInsertion.Clean(text).Trim();
			}

			///<summary>As Take, but a text over max gives its beginning.</summary>
			public string TakeBeginning(string text,int max,out bool isCut) {
				isCut=text.Length>max;
				_lengthRead+=text.Length;
				if(_lengthRead>MaxTextInAll) {
					throw new InvalidDataException("too much text");
				}
				return DictationInsertion.Clean(isCut ? DictationDraftRequest.Cut(text,max) : text).Trim();
			}

			///<summary>The words are in the transcript, as a quote's are looked for. What was taken out before sending stands for anything, so then only the rest is looked for.</summary>
			public bool Contains(string words) {
				string letters=GetLettersAndDigits(_transcript);
				return DraftPlaceholders.Split(words).All(x => letters.Contains(GetLettersAndDigits(x),StringComparison.Ordinal));
			}

			///<summary>The transcript as staff see it.</summary>
			public string TextShown {
				get {
					return _textShown;
				}
			}

			public string GetShown(DictationQuote dictationQuote) {
				return _textShown.Substring(dictationQuote.Start,dictationQuote.Length);
			}

			public bool IsQuoteFound(JsonElement jsonElementQuote) {
				try {
					return GetBoolean(jsonElementQuote,"Verified")
						&& Locate(GetText(jsonElementQuote,"Text"),GetInteger(jsonElementQuote,"Offset"),GetInteger(jsonElementQuote,"Length"))!=null;
				}
				catch(InvalidDataException) {
					return false;
				}
			}

			///<summary>The quotes found, in the text shown. isVerified: the API says so, there is one, and every one is where it says.</summary>
			public List<DictationQuote> GetQuotes(JsonElement jsonElement,out bool isVerified) {
				List<DictationQuote> listQuotes=new List<DictationQuote>();
				List<JsonElement> listItems=GetItems(jsonElement,"Quotes",isOptional:true,max:MaxQuotes);
				isVerified=GetBoolean(jsonElement,"Verified") && listItems.Count>0;
				foreach(JsonElement jsonElementQuote in listItems) {
					DictationQuote? dictationQuote=!GetBoolean(jsonElementQuote,"Verified") ? null
						: Locate(GetText(jsonElementQuote,"Text"),GetInteger(jsonElementQuote,"Offset"),GetInteger(jsonElementQuote,"Length"));
					if(dictationQuote==null) {
						isVerified=false;
					}
					else {
						listQuotes.Add(dictationQuote);
					}
				}
				return listQuotes;
			}

			private DictationQuote? Locate(string text,long offset,long length) {
				if(offset<0 || length<=0 || offset>_transcript.Length || length>_transcript.Length-offset) {
					return null;
				}
				string words=GetLettersAndDigits(_transcript.Substring((int)offset,(int)length));
				if(words=="" || (words!=GetLettersAndDigits(text) && !DraftPlaceholders.IsIn(text))) {
					return null;
				}
				return GetPlaceShown((int)offset,(int)length);
			}

			///<summary>Where a part of the transcript is in the text shown; null when nothing of it is.</summary>
			public DictationQuote? GetPlaceShown(int offset,int length) {
				int start=_arrayPlaces[offset];
				int end=offset+length==_transcript.Length ? _lengthShown : _arrayPlaces[offset+length];
				return end>start ? new DictationQuote(start,end-start) : null;
			}

			private static string GetLettersAndDigits(string text) {
				return new string(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
			}
		}
		#endregion The transcript

		#region JSON
		internal static List<JsonElement> GetItems(JsonElement jsonElement,string name,bool isOptional=false,int max=MaxItems) {
			if(jsonElement.ValueKind!=JsonValueKind.Object) {
				throw new InvalidDataException("not an object where one belongs");
			}
			if(!jsonElement.TryGetProperty(name,out JsonElement jsonElementList) || jsonElementList.ValueKind==JsonValueKind.Null) {
				return isOptional ? new List<JsonElement>() : throw new InvalidDataException("no list "+name);
			}
			if(jsonElementList.ValueKind!=JsonValueKind.Array || jsonElementList.GetArrayLength()>max) {
				throw new InvalidDataException(name+" is no list, or too long");
			}
			return jsonElementList.EnumerateArray().ToList();
		}

		///<summary>"" for null or none.</summary>
		internal static string GetText(JsonElement jsonElement,string name) {
			if(jsonElement.ValueKind!=JsonValueKind.Object) {
				throw new InvalidDataException("not an object where one belongs");
			}
			if(!jsonElement.TryGetProperty(name,out JsonElement jsonElementText) || jsonElementText.ValueKind==JsonValueKind.Null) {
				return "";
			}
			return jsonElementText.ValueKind==JsonValueKind.String ? jsonElementText.GetString()! : throw new InvalidDataException(name+" is not text");
		}

		internal static bool GetBoolean(JsonElement jsonElement,string name) {
			return jsonElement.ValueKind==JsonValueKind.Object && jsonElement.TryGetProperty(name,out JsonElement jsonElementBoolean)
				&& jsonElementBoolean.ValueKind==JsonValueKind.True;
		}

		///<summary>-1 for null, none, or a number that is not whole.</summary>
		private static long GetInteger(JsonElement jsonElement,string name) {
			return jsonElement.ValueKind==JsonValueKind.Object && jsonElement.TryGetProperty(name,out JsonElement jsonElementNumber)
				&& jsonElementNumber.ValueKind==JsonValueKind.Number && jsonElementNumber.TryGetInt64(out long value) ? value : -1;
		}
		#endregion JSON
	}
}

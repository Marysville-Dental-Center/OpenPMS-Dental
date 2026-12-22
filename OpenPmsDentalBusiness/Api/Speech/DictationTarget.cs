// SCRIBE-1 (docs/specs/scribe-1-dictation.md, sections 2 and 4): where a dictation goes, without a window: the place's names and keys for the job
// (SpeechPlace), read back from a job as untrusted input; the words staff read; how the text joins the note at the cursor; which dictations a saved
// note accepts; which window opens a place again; and the visit's note for the worn microphone's Note button.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum DictationPlaceKind {
		///<summary>A place this build does not know (a later version's, or a job that is not a note's): its text can be copied.</summary>
		Unknown,
		ProcedureNote,
		GroupNote,
		AppendNote,
		///<summary>SCRIBE-2b: no note, but the list of the Chart's Dictation tab.</summary>
		Exam,
		//SCRIBE-4b and SCRIBE-6: the same list (DictationListKinds).
		///<summary>With a ProcNum: dictated of that planned procedure being done.</summary>
		Treatment,
		NextSteps,
		LabCase,
		MedHistory,
	}

	///<summary>What Open does for a dictation in My dictations (section 4).</summary>
	public enum DictationOpenAs {
		EditProcedure,
		GroupNote,
		AppendNote,
		///<summary>No record to open: the patient's Chart, and Copy Text.</summary>
		ChartAndCopyText,
		///<summary>SCRIBE-2b: the Chart's Dictation tab, and Add to List.</summary>
		ExamList,
	}

	///<summary>A place that takes dictation. The window gives how to insert; this is the rest. Immutable.</summary>
	public sealed class DictationTarget {
		public const string KeyProcNum="ProcNum";
		public const string FieldNote="Note";
		public const string FieldExam="Exam";
		private const string WindowChart="ControlChart";
		public DictationPlaceKind Kind { get; }
		public long PatNum { get; }
		///<summary>0 for a procedure not saved yet, or a place this build does not know: the job then carries no key.</summary>
		public long ProcNum { get; }
		///<summary>The appointment, 0 for none.</summary>
		public long AptNum { get; }
		///<summary>As staff read it: "Procedure note, #3 D2392, 12/21/2026" (DictationTexts.GetWhere). Never sent, stored or logged.</summary>
		public string Words { get; }

		public DictationTarget(DictationPlaceKind kind,long patNum,long procNum,long aptNum=0,string words="") {
			Kind=kind;
			PatNum=patNum;
			ProcNum=procNum;
			AptNum=aptNum;
			Words=words;
		}

		///<summary>The client's name of the place's window, as the job keeps it; "" for Unknown.</summary>
		public static string GetWindow(DictationPlaceKind kind) {
			switch(kind) {
				case DictationPlaceKind.ProcedureNote: return "FormProcEdit";
				case DictationPlaceKind.GroupNote: return "FormProcGroup";
				case DictationPlaceKind.AppendNote: return "FormProcNoteAppend";
				default: return DictationListKinds.IsForList(kind) ? WindowChart : "";
			}
		}

		///<summary>The place for createSpeechJob. Throws InvalidOperationException for Unknown, which nothing dictates into.</summary>
		public SpeechPlace ToPlace() {
			if(Kind==DictationPlaceKind.Unknown) {
				throw new InvalidOperationException("Not a place that takes dictation.");
			}
			SpeechPlace speechPlace=new SpeechPlace { Window=GetWindow(Kind),Field=DictationListKinds.IsForList(Kind) ? DictationListKinds.GetField(Kind) : FieldNote };
			if(ProcNum>0) {
				speechPlace.Keys=JsonSerializer.SerializeToElement(new Dictionary<string,long> { { KeyProcNum,ProcNum } });
			}
			return speechPlace;
		}

		///<summary>The place of a job, whatever client made it: anything but this build's own window, field and key is Unknown.</summary>
		public static DictationTarget FromJob(SpeechJob speechJob,string words="") {
			DictationPlaceKind kind=GetKind(speechJob.Place,out long procNum);
			bool isOfKind=DictationListKinds.IsForList(kind) ? speechJob.Kind==DictationListKinds.GetJobKind(kind,procNum)
				: speechJob.Kind==SpeechClient.KindNote || speechJob.Kind==SpeechClient.KindTemplate;
			if(!isOfKind) {
				kind=DictationPlaceKind.Unknown;
				procNum=0;
			}
			return new DictationTarget(kind,speechJob.PatNum,procNum,speechJob.AptNum??0,words);
		}

		public static DictationPlaceKind GetKind(SpeechPlace? speechPlace,out long procNum) {
			procNum=0;
			DictationPlaceKind kind=speechPlace==null ? DictationPlaceKind.Unknown
				: speechPlace.Window==WindowChart ? DictationListKinds.All.FirstOrDefault(x => DictationListKinds.GetField(x)==speechPlace.Field)
				: speechPlace.Field!=FieldNote ? DictationPlaceKind.Unknown
				: new[] { DictationPlaceKind.ProcedureNote,DictationPlaceKind.GroupNote,DictationPlaceKind.AppendNote }.FirstOrDefault(x => GetWindow(x)==speechPlace.Window);
			bool isWithProcedure=kind!=DictationPlaceKind.Unknown && (kind==DictationPlaceKind.Treatment || !DictationListKinds.IsForList(kind));
			if(isWithProcedure && speechPlace!.Keys!=null && speechPlace.Keys.Value.ValueKind==JsonValueKind.Object
				&& speechPlace.Keys.Value.TryGetProperty(KeyProcNum,out JsonElement jsonElement) && jsonElement.ValueKind==JsonValueKind.Number
				&& jsonElement.TryGetInt64(out long value) && value>0)
			{
				procNum=value;
			}
			return kind;
		}

		///<summary>What Open opens. isRecordThere: the procedure still exists, is this patient's, and the user may change its note; isNoteLocked: its note
		///is locked, so it is only appended to. A note that is signed but not locked opens in its own window, which asks before a signature is
		///cleared, merges and alerts.</summary>
		public DictationOpenAs GetOpenAs(bool isRecordThere,bool isNoteLocked) {
			if(DictationListKinds.IsForList(Kind)) {
				return DictationOpenAs.ExamList;
			}
			if(Kind==DictationPlaceKind.Unknown || ProcNum==0 || !isRecordThere) {
				return DictationOpenAs.ChartAndCopyText;
			}
			if(isNoteLocked) {
				return DictationOpenAs.AppendNote;
			}
			return Kind==DictationPlaceKind.ProcedureNote ? DictationOpenAs.EditProcedure : DictationOpenAs.GroupNote;
		}
	}

	///<summary>How dictated text joins a note at the cursor; it never replaces what is there.</summary>
	public static class DictationInsertion {
		///<summary>What to insert at index cursor of noteText (the selection's end when text is selected): textDictated, cleaned, with a space or a new
		///line before it, and after it, when the text there needs one. "" when nothing was dictated.</summary>
		public static string Get(string noteText,int cursor,string textDictated) {
			string text=Clean(textDictated).Trim();
			if(text=="") {
				return "";
			}
			//Several lines start on their own line; a sentence or a few words go on after a space.
			string gap=text.Contains('\n') ? "\r\n" : " ";
			int index=Math.Max(0,Math.Min(noteText.Length,cursor));
			string before="";
			if(index>0 && !char.IsWhiteSpace(noteText[index-1]) && !(gap==" " && "([{/\"'".IndexOf(noteText[index-1])>=0)) {
				before=gap;
			}
			string after="";
			if(index<noteText.Length && !char.IsWhiteSpace(noteText[index]) && !(gap==" " && ".,;:!?)]}".IndexOf(noteText[index])>=0)) {
				after=gap;
			}
			return before+text+after;
		}

		///<summary>The transcript is untrusted text: new lines as Windows', tabs as spaces, and no other control character.</summary>
		public static string Clean(string? text) {
			return Clean(text,out _);
		}

		///<summary>arrayPlaces: for each character of text, where it is in the text returned (one that was taken out: where the next is).</summary>
		public static string Clean(string? text,out int[] arrayPlaces) {
			string textGiven=text??"";
			StringBuilder stringBuilder=new StringBuilder();
			arrayPlaces=new int[textGiven.Length];
			for(int i=0;i<textGiven.Length;i++) {
				char c=textGiven[i];
				arrayPlaces[i]=stringBuilder.Length;
				if(c=='\r' && i+1<textGiven.Length && textGiven[i+1]=='\n') {
					continue;//one new line: its \n writes it
				}
				if(c=='\n' || c=='\r') {
					stringBuilder.Append("\r\n");
				}
				else if(c=='\t') {
					stringBuilder.Append(' ');
				}
				else if(!char.IsControl(c)) {
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString();
		}
	}

	///<summary>The dictations put into one note box since it opened, remembered until the note is saved (section 2). Used on the UI thread.</summary>
	public sealed class DictationNoteInserts {
		private readonly List<KeyValuePair<long,List<string>>> _listInserts=new List<KeyValuePair<long,List<string>>>();
		private List<string> _listWordsBefore=new List<string>();

		public int Count {
			get {
				return _listInserts.Count;
			}
		}

		///<summary>Add to Note put textInserted of job jobNum into the note, which was noteTextBefore until then. An auto note's prompts left in a filled
		///template (SCRIBE-3) are not counted as its words: staff replace them.</summary>
		public void Add(long jobNum,string textInserted,string noteTextBefore) {
			if(_listInserts.Count==0) {
				_listWordsBefore=GetWords(noteTextBefore);
			}
			_listInserts.RemoveAll(x => x.Key==jobNum);//put in twice: the last time counts
			foreach(string prompt in AutoNoteControls.GetPrompts(textInserted).Select(x => x.Value).Distinct()) {
				textInserted=textInserted.Replace(prompt," ",StringComparison.Ordinal);
			}
			_listInserts.Add(new KeyValuePair<long,List<string>>(jobNum,GetWords(textInserted)));
		}

		///<summary>The jobs to accept now that the note was saved as noteTextSaved, then forgets them all: those with at least half their words still in
		///the note, beside the words it had before. The rest were taken out again (Ctrl+Z, or deleted) and stay Ready in My dictations. In doubt a job
		///stays, since accepting it deletes its text and recording. noteTextOutside: a part of the saved note that was not in the note box.</summary>
		public List<long> TakeAccepted(string noteTextSaved,string noteTextOutside="") {
			Dictionary<string,int> dictCounts=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
			foreach(string word in GetWords(noteTextSaved)) {
				dictCounts[word]=dictCounts.GetValueOrDefault(word)+1;
			}
			foreach(string word in _listWordsBefore.Concat(GetWords(noteTextOutside))) {
				Take(dictCounts,word);
			}
			List<long> listJobNums=new List<long>();
			foreach(KeyValuePair<long,List<string>> keyValuePair in _listInserts) {
				int countKept=keyValuePair.Value.Count(x => Take(dictCounts,x));
				if(countKept>0 && countKept*2>=keyValuePair.Value.Count) {
					listJobNums.Add(keyValuePair.Key);
				}
			}
			Clear();
			return listJobNums;
		}

		///<summary>The note window closed without saving: nothing is accepted.</summary>
		public void Clear() {
			_listInserts.Clear();
			_listWordsBefore=new List<string>();
		}

		private static bool Take(Dictionary<string,int> dictCounts,string word) {
			int count=dictCounts.GetValueOrDefault(word);
			if(count==0) {
				return false;
			}
			dictCounts[word]=count-1;
			return true;
		}

		private static List<string> GetWords(string text) {
			List<string> listWords=new List<string>();
			StringBuilder stringBuilder=new StringBuilder();
			foreach(char c in text+" ") {
				if(char.IsLetterOrDigit(c)) {
					stringBuilder.Append(c);
				}
				else if(stringBuilder.Length>0) {
					listWords.Add(stringBuilder.ToString());
					stringBuilder.Clear();
				}
			}
			return listWords;
		}
	}

	///<summary>A window's procedure whose own note takes no text (Edit Procedure): the group note of its visit takes it instead.</summary>
	public sealed class DictationProcedure {
		public long PatNum { get; }
		public long ProcNum { get; }
		///<summary>Added in the window that is open, and gone again when it is cancelled.</summary>
		public bool IsNew { get; }
		///<summary>A recorded visit's appointment: a note made for the procedure leaves out what belongs to another appointment of that day. 0 for none.</summary>
		public long AptNum { get; }

		public DictationProcedure(long patNum,long procNum,bool isNew,long aptNum=0) {
			PatNum=patNum;
			ProcNum=procNum;
			IsNew=isNew;
			AptNum=aptNum;
		}
	}

	///<summary>Which group note takes the text for a procedure: Target, or one to be made (IsToMake), or Problem says why there is none.</summary>
	public sealed class DictationNoteChoice {
		public DictationTarget? Target { get; private set; }
		public bool IsToMake { get; private set; }
		public string Problem { get; private set; }="";

		public static DictationNoteChoice Of(DictationTarget dictationTarget) {
			return new DictationNoteChoice { Target=dictationTarget };
		}

		public static DictationNoteChoice Make() {
			return new DictationNoteChoice { IsToMake=true };
		}

		public static DictationNoteChoice Refused(string problem) {
			return new DictationNoteChoice { Problem=problem };
		}
	}

	///<summary>The visit's note, where the worn microphone's Note button dictates (section 4).</summary>
	public static class DictationVisitNote {
		public const string TextSaveFirst="Save this procedure first. Then dictate into its visit's group note.";
		public const string TextProcedureGone="This procedure is no longer there.";
		public const string TextMoreThanOne="This visit has more than one group note that takes text. Open the right one in the Chart and dictate there.";
		public const string TextNoneYet="There is no group note for this visit yet, and it cannot be made here: ";
		public const string TextNoPermission="you need the note permission for this procedure's date.";
		public const string TextNotOpened="The visit's group note could not be opened for typing.";

		///<summary>The group note a dictation from a procedure goes into. listAttached: the group notes the procedure belongs to; listSameDate: the
		///patient's others of its date, asked for only when it belongs to none. Each is a note and why it takes no text now, "" when it does. Never a
		///guess between two. problemToMake: why none can be made, "" when one can.</summary>
		public static DictationNoteChoice ChooseForProcedure(IReadOnlyList<KeyValuePair<DictationTarget,string>> listAttached,
			Func<IReadOnlyList<KeyValuePair<DictationTarget,string>>> funcSameDate,Func<string> funcProblemToMake)
		{
			IReadOnlyList<KeyValuePair<DictationTarget,string>> listNotes=listAttached.Count>0 ? listAttached : funcSameDate();
			List<DictationTarget> listTakeText=listNotes.Where(x => x.Value=="").Select(x => x.Key).ToList();
			if(listTakeText.Count==1) {
				return DictationNoteChoice.Of(listTakeText[0]);
			}
			if(listTakeText.Count>1) {
				return DictationNoteChoice.Refused(TextMoreThanOne);
			}
			if(listNotes.Count>0) {
				return DictationNoteChoice.Refused(listNotes[0].Value);
			}
			string problem=funcProblemToMake();
			return problem=="" ? DictationNoteChoice.Make() : DictationNoteChoice.Refused(TextNoneYet+problem);
		}

		public const string TextNone="Open today's group note first: there is none yet that can be typed in, or more than one.";

		///<summary>dictationTargetInFront: the note box of the window in front when it takes dictation, else null; then today's group note of the
		///selected patient; then its procedure completed today, when there is exactly one. Null: say TextNone. With two group notes today nothing is
		///guessed either.</summary>
		public static DictationTarget? Choose(DictationTarget? dictationTargetInFront,IReadOnlyList<DictationTarget> listGroupNotesToday,
			IReadOnlyList<DictationTarget> listProceduresCompletedToday)
		{
			if(dictationTargetInFront!=null) {
				return dictationTargetInFront;
			}
			if(listGroupNotesToday.Count>0) {
				return listGroupNotesToday.Count==1 ? listGroupNotesToday[0] : null;
			}
			return listProceduresCompletedToday.Count==1 ? listProceduresCompletedToday[0] : null;
		}
	}
}

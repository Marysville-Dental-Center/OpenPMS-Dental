// SCRIBE-4b (docs/port-notes/SCRIBE-4b.md): dictated treatment in the Chart's Dictation tab: the draft's items in the same list as the exam's (ObservationItems.AddDraft), what each
// will do in words, with its fee when it sets a procedure complete, and what a person can change of it; the draft's own questions; and lines for the visit's note alone:
// endodontic measurements, and what the draft's note says that no item says.
// A completed procedure is a charge and a claim. The fee shown is the planned procedure's, which Set Complete leaves as it is.
// Nothing said is lost without a person: a sentence of the draft's note is left out only while a line writes all it says, what rests on no line is listed as said, and a line a note did
// not take comes back into the list (ReturnNotes).
// What is said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	public sealed partial class DictatedExam {
		private readonly List<NoteItem> _listNotes=new List<NoteItem>();
		///<summary>Questions of the drafts taken away by hand, or of lines dealt with; places in Items.ListDraftQuestions.</summary>
		private readonly HashSet<int> _hashSetQuestionsDone=new HashSet<int>();
		private int _idNoteLast;
		private EndoReader? _endoReader;
		///<summary>The last thing said was these measurements: "undo" takes them back.</summary>
		private NoteItem? _noteItemLast;
		private bool _isToothSaidAlone;

		///<summary>The Chart's side of Set Complete (ChartProcStatusUi); without it nothing is set complete.</summary>
		public IProcStatusChangeUi? ProcStatusChangeUi { get; set; }
		///<summary>The treatment plans selected in the Chart, which planned treatment goes into as with its own buttons; asked for at each Add to Chart.</summary>
		public Func<IReadOnlyList<long>> FuncTreatPlanNums { get; set; }=() => Array.Empty<long>();

		///<summary>The practice's priorities and prognoses that are not hidden, from the program's cache.</summary>
		public Func<DefCat,List<Def>> FuncDefs { get; set; }=x => Defs.GetDefsForCategory(x,true);

		///<summary>A line for the visit's note alone.</summary>
		private sealed class NoteItem {
			public int Id;
			///<summary>Measurements: the words they are read from again when their tooth is chosen. Null for a sentence of a draft's note.</summary>
			public EndoFound? Endo;
			public string ToothNum="";
			public string Text="";
			public string Words="";
			///<summary>What to look at in the line itself, "" for nothing.</summary>
			public string Mark="";
			///<summary>All there is to look at, as CheckNotes found it last.</summary>
			public List<string> ListMarks=new List<string>();
			public bool IsTicked;
			public bool IsUntickedByHand;
			public long JobNum;
			///<summary>As of ObservationItem.</summary>
			public DateTime? DateSaid;
			public bool IsOfToday;
			public bool IsAddedBefore;
			///<summary>The visit's note did not take it: why.</summary>
			public string Refused="";
			///<summary>Words of the dictation that no line rests on: listed as said, not for the note until a person says so.</summary>
			public bool IsWords;
			///<summary>What a sentence of the draft's note says, by its words, and what it rests on besides: drafted items and measurements. While they write all of it, it is not shown.</summary>
			public HashSet<string> HashSetContent=new HashSet<string>(StringComparer.Ordinal);
			public List<object> ListRestsOn=new List<object>();

			public bool CanAdd {
				get {
					return Text!="" && !IsWords;
				}
			}
		}

		///<summary>Dictations of which a line for the note was added.</summary>
		private readonly HashSet<long> _hashSetJobNumsSaved=new HashSet<long>();
		///<summary>What was written of drafted items and measurements that are on the chart or in the note.</summary>
		private readonly Dictionary<object,HashSet<string>> _dictWritten=new Dictionary<object,HashSet<string>>();

		#region Dictated treatment
		///<summary>Puts a draft at the end of the list, with what of its note and its measurements no item writes, and what was said and rests on none of it. False, and nothing changes,
		///when this dictation is in the list already. toothNumStarted: the tooth of the planned procedure it was dictated of, "" for none. isAddedBefore: some of it was added to the
		///chart before, here or as far as this computer knows.</summary>
		public bool AddTreatment(DictationListResult dictationListResult,string toothNumStarted="",bool isAddedBefore=false) {
			TreatmentDraft treatmentDraft=dictationListResult.Treatment??throw new ArgumentException("Not a treatment.",nameof(dictationListResult));
			isAddedBefore|=IsJobSaved(dictationListResult.JobNum);
			if(!Items.AddDraft(treatmentDraft,dictationListResult.JobNum,dictationListResult.Target.ProcNum,dictationListResult.DateDictated,isAddedBefore)) {
				return false;
			}
			if(!_listJobNums.Contains(dictationListResult.JobNum)) {
				_listJobNums.Add(dictationListResult.JobNum);
			}
			int countNotesBefore=_listNotes.Count;
			string text=dictationListResult.TextTranscribed;
			List<EndoFound> listEndoAll=EndoSaid.Find(text,_numbering,toothNumStarted);
			List<(EndoFound Endo,NoteItem Note)> listEndo=new List<(EndoFound,NoteItem)>();
			foreach(EndoFound endoFound in listEndoAll.Where(x => !treatmentDraft.Items.Any(y => EndoSaid.IsIn(x,y.Words,_numbering) || EndoSaid.IsIn(x,y.Note,_numbering)))) {
				AddEndo(endoFound);
				listEndo.Add((endoFound,_noteItemLast!));
			}
			AddDraftNote(treatmentDraft,listEndo,text);
			IEnumerable<(int,int)> enumerableTaken=treatmentDraft.Items.SelectMany(x => x.Quotes).Concat(treatmentDraft.Note==null ? Array.Empty<DictationQuote>()
				: treatmentDraft.Note.Spans.SelectMany(x => x.Quotes)).Select(x => (x.Start,x.Start+x.Length)).Concat(listEndoAll.Select(x => (x.Start,x.Start+x.Length)));
			foreach((int start,int length) in UnwrittenWords.GetUncovered(text,enumerableTaken)) {
				_listNotes.Add(new NoteItem { Id=++_idNoteLast,Text=text.Substring(start,length),Words=text.Substring(start,length),IsWords=true });
			}
			foreach(NoteItem noteItem in _listNotes.Skip(countNotesBefore)) {
				noteItem.JobNum=dictationListResult.JobNum;
				noteItem.DateSaid=dictationListResult.DateDictated;
				noteItem.IsAddedBefore=isAddedBefore;
			}
			CheckNotes();
			return true;
		}

		///<summary>What was said of each item is that item's own line of the note, so a sentence of the draft's note is not shown while lines write all it says: nothing stands twice. One
		///that says more ("tolerated well", also when it begins with the crown) would be lost, and is offered; so is one whose line is taken away.</summary>
		private void AddDraftNote(TreatmentDraft treatmentDraft,List<(EndoFound Endo,NoteItem Note)> listEndo,string textTranscribed) {
			if(treatmentDraft.Note==null) {
				return;
			}
			foreach(DictationDraftSpan dictationDraftSpan in treatmentDraft.Note.Spans) {
				string mark=DictationDraftTexts.GetWhy(dictationDraftSpan.Mark);
				List<DictationQuote> listQuotes=dictationDraftSpan.Quotes.Where(x => x.Start+x.Length<=textTranscribed.Length).ToList();
				NoteItem noteItem=new NoteItem { Id=++_idNoteLast,Text=dictationDraftSpan.What,Words=string.Join(". ",listQuotes.Select(x => textTranscribed.Substring(x.Start,x.Length))),
					Mark=mark=="" ? "" : Lans.g("Dictation",mark) };
				noteItem.IsTicked=mark=="";
				noteItem.HashSetContent=UnwrittenWords.GetContent(noteItem.Words);
				bool IsOn(int start,int length) {
					return listQuotes.Exists(x => x.Start<start+length && start<x.Start+x.Length);
				}
				noteItem.ListRestsOn.AddRange(treatmentDraft.Items.Where(x => x.Quotes.Any(y => IsOn(y.Start,y.Length))));
				noteItem.ListRestsOn.AddRange(listEndo.Where(x => IsOn(x.Endo.Start,x.Endo.Length)).Select(x => x.Note));
				_listNotes.Add(noteItem);
			}
		}

		private bool IsJobSaved(long jobNum) {
			return _hashSetJobNumsSaved.Contains(jobNum) || Items.IsJobSaved(jobNum);
		}

		///<summary>Lines that are there, or are on the chart, write all that the sentence rests on.</summary>
		private bool IsWrittenByLines(NoteItem noteItem) {
			if(noteItem.ListRestsOn.Count==0) {
				return false;
			}
			HashSet<string> hashSetLeft=noteItem.HashSetContent;
			bool isAny=false;
			foreach(object restsOn in noteItem.ListRestsOn) {
				HashSet<string>? hashSetWritten=GetWritten(restsOn);
				if(hashSetWritten!=null) {
					isAny=true;
					hashSetLeft=UnwrittenWords.GetLeft(hashSetLeft,hashSetWritten,isEntry:true);
				}
			}
			return isAny && hashSetLeft.Count==0;
		}

		///<summary>What a drafted item, or a line of measurements, writes on the chart and into the note, or wrote; null when it is gone.</summary>
		private HashSet<string>? GetWritten(object restsOn) {
			if(restsOn is NoteItem noteItem) {
				return _listNotes.Contains(noteItem) || _dictWritten.ContainsKey(noteItem) ? UnwrittenWords.GetContent(noteItem.Words) : null;
			}
			List<ObservationItem> listItems=Items.ListItems.Where(x => ReferenceEquals(x.Draft,restsOn)).ToList();
			if(listItems.Count==0) {
				return _dictWritten.GetValueOrDefault(restsOn);
			}
			return listItems.SelectMany(GetWrittenOf).ToHashSet(StringComparer.Ordinal);
		}

		private HashSet<string> GetWrittenOf(ObservationItem item) {
			ProcedureCode? procedureCode=Items.ConditionCodes.PracticeCodes.GetCode(item.ProcedurePlanned?.CodeNum??item.CodeNum);
			string teeth=string.Join(" ",item.TeethSaid.Select(x => Tooth.Display(x,_numbering)));
			string text=item.Kind==ConditionKind.MissingTooth ? "missing" : item.Kind==ConditionKind.Finding ? ObservationSaver.GetNoteLine(item,_numbering) : item.Draft!.Words+". "+item.Draft.Note;
			return UnwrittenWords.GetContent(teeth+". "+procedureCode?.Descript+". "+(item.PriorityDefNum==0 ? "" : "priority "+GetDefName(DefCat.TxPriorities,item.PriorityDefNum))+". "+text);
		}
		#endregion Dictated treatment

		#region The note's lines
		///<summary>What to look at in each, with the chart as it is now. A mark that was not there when it was ticked unticks it; without any it ticks itself, unless a person unticked
		///it.</summary>
		private void CheckNotes() {
			foreach(NoteItem noteItem in _listNotes) {
				List<string> listMarks=GetNoteMarks(noteItem);
				if(listMarks.Exists(x => !noteItem.ListMarks.Contains(x))) {
					noteItem.IsTicked=false;
				}
				else if(listMarks.Count==0 && noteItem.ListMarks.Count>0) {
					noteItem.IsTicked=noteItem.CanAdd && !noteItem.IsUntickedByHand;
				}
				noteItem.IsTicked&=noteItem.CanAdd;
				noteItem.ListMarks=listMarks;
			}
		}

		private List<string> GetNoteMarks(NoteItem noteItem) {
			if(noteItem.IsWords) {
				return new List<string> { Lans.g("Dictation","In no other line: enter it by hand, or put it in the note, if it belongs there") };
			}
			DateTime? dateOther=Items.GetDateOther(noteItem.DateSaid,noteItem.IsOfToday);
			List<string> listMarks=new List<string>();
			void Add(bool isMarked,string text) {
				if(isMarked) {
					listMarks.Add(text);
				}
			}
			Add(noteItem.Mark!="",noteItem.Mark);
			Add(noteItem.Refused!="",noteItem.Refused);
			Add(noteItem.CanAdd && Items.IsInNote(noteItem.Text,dateOther),ObservationItems.TextInNote);
			Add(dateOther!=null && noteItem.Refused=="",Lans.g("Dictation","Dictated on")+" "+(dateOther??DateTime.MinValue).ToShortDateString()+": "+Lans.g("Dictation","it goes into that day's note"));
			Add(noteItem.IsAddedBefore,ObservationItems.TextAddedBefore);
			return listMarks;
		}

		///<summary>The visit's note did not take these lines: they are in the list again, so that nothing of them is lost and their recordings stay.</summary>
		public void ReturnNotes(IEnumerable<ObservationNoteLine> listNoteLines,string reason) {
			foreach(ObservationNoteLine observationNoteLine in listNoteLines) {
				_listNotes.Add(new NoteItem { Id=++_idNoteLast,Text=observationNoteLine.Text,Words="",DateSaid=observationNoteLine.DateVisit,JobNum=observationNoteLine.JobNum,Refused=reason,
					IsTicked=true });
				if(observationNoteLine.JobNum!=0 && !_listJobNums.Contains(observationNoteLine.JobNum)) {
					_listJobNums.Add(observationNoteLine.JobNum);
				}
			}
			CheckNotes();
		}
		#endregion The note's lines

		#region Measurements
		private void AddEndo(EndoFound endoFound) {
			_noteItemLast=new NoteItem { Id=++_idNoteLast,Endo=endoFound,ToothNum=endoFound.ToothNum,Text=endoFound.Line,Words=endoFound.Words,IsTicked=endoFound.Line!="",
				Mark=endoFound.Line!="" ? "" : Lans.g("Dictation","Which tooth?"),DateSaid=Items.DateSaidNow,JobNum=Items.JobNumNow,IsAddedBefore=Items.IsAddedBeforeNow };
			_listNotes.Add(_noteItemLast);
			CheckNotes();
		}

		///<summary>A live phrase that is measurements and nothing else is their line; null for any other, which the exam's reader reads.</summary>
		private ExamAnswer? ReadEndo(PhraseHeard phraseHeard) {
			_endoReader??=new EndoReader(_numbering);
			if(phraseHeard.IsLost) {
				_endoReader.Lost();
				_noteItemLast=null;
				return null;
			}
			string words=(phraseHeard.Text??"").Trim();
			if(_noteItemLast!=null && IsUndo(words)) {
				ExamAnswer examAnswer=new ExamAnswer { IsUndone=true };
				_listNotes.Remove(_noteItemLast);
				_noteItemLast=null;
				return examAnswer;
			}
			//In the middle of a sentence of the exam ("crown on") numbers are its teeth.
			bool isMidSentence=WordsHeld!="" && !_isToothSaidAlone;
			EndoReading endoReading=_endoReader.Read(words);
			bool isToothAlone=!endoReading.IsRead && endoReading.ToothNum!="";
			bool isEndo=!isMidSentence && (endoReading.IsRead || endoReading.IsToothMissing)
				&& EndoSaid.IsSure(endoReading.IsRead ? endoReading : EndoSaid.ReadOf(words,"1",_numbering),words);
			if(!isEndo) {
				_isToothSaidAlone=isToothAlone;
				_noteItemLast=null;
				return null;
			}
			ExamAnswer? examAnswerBefore=null;
			if(WordsHeld!="") {//"Tooth thirty", said before the canals, waits in the exam's reader for what would follow it there
				ConditionReading reading=_conditionsReader.StartAnew();
				examAnswerBefore=Apply(reading);
				foreach(WordsNotRead wordsNotRead in examAnswerBefore.ListNotRead) {
					Items.RemoveNotRead(wordsNotRead);
				}
			}
			_isToothSaidAlone=false;
			AddEndo(new EndoFound { Words=words,ToothNum=endoReading.ToothNum,Line=endoReading.Line });
			return new ExamAnswer { IsAnyAdded=true,TextNote=_noteItemLast!.Text!="" ? _noteItemLast.Text : words };
		}

		private static bool IsUndo(string words) {
			return string.Equals(words.Trim('.',',','!',' '),"undo",StringComparison.OrdinalIgnoreCase);
		}

		///<summary>Undo, pressed or said: measurements that were the last thing said go. False when something else was.</summary>
		private bool TryUndoEndo() {
			if(_noteItemLast==null) {
				return false;
			}
			_listNotes.Remove(_noteItemLast);
			_noteItemLast=null;
			return true;
		}

		///<summary>The measurements of a recorded exam, and its text without them for the exam's reader: as many characters, so that the words' places stay.</summary>
		private string TakeEndo(string text) {
			foreach(EndoFound endoFound in EndoSaid.Find(text,_numbering)) {
				AddEndo(endoFound);
				text=text.Remove(endoFound.Start,endoFound.Length).Insert(endoFound.Start,new string(' ',endoFound.Length));
			}
			_noteItemLast=null;
			return text;
		}
		#endregion Measurements

		#region The list
		private IEnumerable<IChartLine> GetNoteLines() {
			return _listNotes.Where(x => !IsWrittenByLines(x)).Select(x => (IChartLine)new NoteLine(this,x));
		}

		///<summary>The drafts' own questions, as long as a line of a draft is there; nothing waits for them.</summary>
		private IEnumerable<IChartLine> GetQuestionLines() {
			if(!Items.ListItems.Any(x => x.Draft!=null)) {
				return Array.Empty<IChartLine>();
			}
			return Items.ListDraftQuestions.Select((x,i) => (Text:x,Index:i)).Where(x => !_hashSetQuestionsDone.Contains(x.Index))
				.Select(x => (IChartLine)new QuestionLine(x.Text,"question"+x.Index.ToString(CultureInfo.InvariantCulture),() => _hashSetQuestionsDone.Add(x.Index)));
		}

		private void ClearTreatment() {
			_listNotes.Clear();
			_dictWritten.Clear();
			_hashSetQuestionsDone.Clear();//Items.Clear took the questions too
			_noteItemLast=null;
			_isToothSaidAlone=false;
		}

		///<summary>Every line is dealt with: what was asked of them is too.</summary>
		private void SetQuestionsDone() {
			for(int i=0;i<Items.ListDraftQuestions.Count;i++) {
				_hashSetQuestionsDone.Add(i);
			}
		}

		///<summary>The ticked lines for the note of the visit of the day they were dictated. They go from the list; what cannot be written into the note comes back (ReturnNotes).</summary>
		private void TakeNotes(ChartLinesSaved chartLinesSaved,HashSet<int> hashSetIdsTicked,DateTime date) {
			foreach(NoteItem noteItem in _listNotes.FindAll(x => hashSetIdsTicked.Contains(x.Id) && x.IsTicked && x.CanAdd && !IsWrittenByLines(x))) {
				chartLinesSaved.ListNoteLines.Add(noteItem.Text);
				chartLinesSaved.ListVisitLines.Add(new ObservationNoteLine { Text=noteItem.Text,DateVisit=Items.GetDateOther(noteItem.DateSaid,noteItem.IsOfToday)??date,JobNum=noteItem.JobNum });
				chartLinesSaved.CountSaved++;
				if(noteItem.JobNum!=0) {
					_hashSetJobNumsSaved.Add(noteItem.JobNum);
				}
				_dictWritten[noteItem]=noteItem.HashSetContent;
				_listNotes.Remove(noteItem);
			}
			_noteItemLast=null;
		}
		#endregion The list

		#region Texts and changes of a drafted item
		///<summary>What Add to Chart does with it, in a word or two: of a drafted item, what it is of an exam's.</summary>
		private static string GetKindText(ObservationItem item) {
			switch(item.Kind) {
				case ConditionKind.MissingTooth:
					return Lans.g("Dictation","Missing");
				case ConditionKind.Finding:
					return Lans.g("Dictation","Finding");
				case ConditionKind.PlannedTreatment:
					return Lans.g("Dictation","Plan");
				case ConditionKind.CompletedTreatment:
					bool isAsked=(item.Marks&(ObservationMark.SeveralPlanned|ObservationMark.OtherPlanned))!=0;
					if(item.IsSetComplete || isAsked) {
						return item.IsSetComplete ? Lans.g("Dictation","Set complete") : Lans.g("Dictation","Completed");
					}
					return item.IsDoneHere ? Lans.g("Dictation","Done here") : Lans.g("Dictation","Existing");//as it is saved
				default:
					return item.IsDoneHere ? Lans.g("Dictation","Done here") : Lans.g("Dictation","Existing");
			}
		}

		///<summary>What will happen, plainly: "Planned 12/1/2026, fee $240.00". "" when the kind says it all, and for an exam's own lines.</summary>
		private string GetEffectText(ObservationItem item) {
			if(item.Draft==null) {
				return "";
			}
			if(item.IsSetComplete) {
				Procedure procedure=item.ProcedurePlanned!;
				string planned=(item.Marks&ObservationMark.OtherPlanned)!=0 || procedure.DateTP.Year<1880 ? ""//the mark names it
					: Lans.g("Dictation","Planned")+" "+procedure.DateTP.ToShortDateString()+", ";
				return planned+Lans.g("Dictation",planned=="" ? "Fee" : "fee")+" "+procedure.ProcFeeTotal.ToStringNetFx("c",CultureInfo.CurrentCulture);
			}
			List<string> listParts=new List<string>();
			if(item.Kind==ConditionKind.PlannedTreatment) {
				if(item.PriorityDefNum!=0) {
					listParts.Add(Lans.g("Dictation","Priority")+": "+GetDefName(DefCat.TxPriorities,item.PriorityDefNum));
				}
				if(item.PrognosisDefNum!=0) {
					listParts.Add(Lans.g("Dictation","Prognosis")+": "+GetDefName(DefCat.Prognosis,item.PrognosisDefNum));
				}
			}
			else if(item.IsDraftedTreatment && (item.Marks&(ObservationMark.NotPlanned|ObservationMark.SeveralPlanned|ObservationMark.OtherPlanned))==0) {
				listParts.Add(Lans.g("Dictation","Existing work, not billed"));
			}
			return string.Join(". ",listParts);
		}

		private string GetDefName(DefCat defCat,long defNum) {
			return FuncDefs(defCat).Find(x => x.DefNum==defNum)?.ItemName??"";
		}

		///<summary>The menu More of a drafted item: what cannot be picked with the buttons beside it. Each choice marks the one it has now.</summary>
		private List<ChartLineChoice> GetChanges(ObservationItem item) {
			List<ChartLineChoice> listChanges=new List<ChartLineChoice>();
			int id=item.Id;
			ObservationItems observationItems=Items;
			if(item.Kind!=ConditionKind.MissingTooth) {
				listChanges.AddRange(GetDateChoice(item.DateSaid,item.IsOfToday,x => observationItems.SetOfToday(id,x)));
			}
			if(item.Draft==null) {
				return listChanges;
			}
			listChanges.Add(new ChartLineChoice(Lans.g("Dictation","Kind"),GetKindOptions(item)));
			List<ChartLineChoice> listAreas=GetAreaOptions(item);
			if(listAreas.Count>0 && !item.IsSetComplete) {
				listChanges.Add(new ChartLineChoice(Lans.g("Dictation","Area"),listAreas));
			}
			if(item.Kind==ConditionKind.PlannedTreatment) {
				listChanges.Add(GetDefChoice(Lans.g("Dictation","Priority"),DefCat.TxPriorities,item.PriorityDefNum,x => observationItems.SetPriority(id,x)));
				listChanges.Add(GetDefChoice(Lans.g("Dictation","Prognosis"),DefCat.Prognosis,item.PrognosisDefNum,x => observationItems.SetPrognosis(id,x)));
			}
			if(item.IsDraftedTreatment && !item.IsSetComplete) {
				const int countUnits=12;
				listChanges.Add(new ChartLineChoice(Lans.g("Dictation","Units"),Enumerable.Range(1,countUnits).Append(item.Units).Distinct().OrderBy(x => x)
					.Select(x => new ChartLineChoice(x.ToString(CultureInfo.CurrentCulture),() => observationItems.SetUnits(id,x),isCheck:true,isChecked:item.Units==x)).ToList()));
			}
			if(item.Kind==ConditionKind.CompletedTreatment && item.ListCandidates.Count>0) {
				listChanges.Add(GetPlannedChoice(item));
			}
			return listChanges;
		}

		///<summary>The day of a line that was dictated on another: that one, or today. None for one of today.</summary>
		private IEnumerable<ChartLineChoice> GetDateChoice(DateTime? dateSaid,bool isOfToday,Action<bool> actionSetOfToday) {
			DateTime? dateOther=Items.GetDateOther(dateSaid,false);
			if(dateOther==null) {
				yield break;
			}
			yield return new ChartLineChoice(Lans.g("Dictation","Date"),new[] {
				new ChartLineChoice(dateOther.Value.ToShortDateString()+", "+Lans.g("Dictation","when it was dictated"),() => actionSetOfToday(false),isCheck:true,isChecked:!isOfToday),
				new ChartLineChoice(Lans.g("Dictation","Today")+", "+Items.DateToday.ToShortDateString(),() => actionSetOfToday(true),isCheck:true,isChecked:isOfToday) });
		}

		///<summary>A procedure as staff read it: "#3 MO D0000".</summary>
		public static string GetProcedureText(Procedure procedure,ToothNumberingNomenclature numbering) {
			return (ObservationItems.GetPlaceText(procedure,numbering)+" "+ProcedureCodes.GetStringProcCode(procedure.CodeNum,doThrowIfMissing:false)).Trim();
		}

		private List<ChartLineChoice> GetKindOptions(ObservationItem item) {
			int id=item.Id;
			ObservationItems observationItems=Items;
			return new[] { ConditionKind.PlannedTreatment,ConditionKind.CompletedTreatment,ConditionKind.ExistingWork,ConditionKind.Finding,ConditionKind.MissingTooth }
				.Select(x => new ChartLineChoice(GetKindName(x),() => observationItems.SetKind(id,x),isCheck:true,isChecked:item.Kind==x && (item.Faults&TreatmentDraftFault.Kind)==0)).ToList();
		}

		///<summary>Empty for a code of no quadrant, arch or sextant.</summary>
		private List<ChartLineChoice> GetAreaOptions(ObservationItem item) {
			int id=item.Id;
			ObservationItems observationItems=Items;
			ProcedureCode? procedureCode=observationItems.ConditionCodes.PracticeCodes.GetCode(item.CodeNum);
			return GetAreas(procedureCode).ConvertAll(x => new ChartLineChoice(GetAreaName(x,procedureCode!.TreatArea),() => observationItems.SetArea(id,x),isCheck:true,isChecked:item.Area==x));
		}

		private ChartLineChoice GetDefChoice(string text,DefCat defCat,long defNumNow,Action<long> actionSet) {
			List<ChartLineChoice> listOptions=new List<ChartLineChoice> { new ChartLineChoice(Lans.g("Dictation","None"),() => actionSet(0),isCheck:true,isChecked:defNumNow==0) };
			listOptions.AddRange(FuncDefs(defCat).Select(x => new ChartLineChoice(x.ItemName,() => actionSet(x.DefNum),isCheck:true,isChecked:x.DefNum==defNumNow)));
			return new ChartLineChoice(text,listOptions);
		}

		///<summary>The planned procedures that may be the one that was done, each with its fee, and none of them.</summary>
		private ChartLineChoice GetPlannedChoice(ObservationItem item) {
			int id=item.Id;
			ObservationItems observationItems=Items;
			List<ChartLineChoice> listOptions=item.ListCandidates.Select(x => new ChartLineChoice(observationItems.GetPlannedText(x,_numbering)+", "
				+x.ProcFeeTotal.ToStringNetFx("c",CultureInfo.CurrentCulture),() => observationItems.SetPlanned(id,x.ProcNum),isCheck:true,isChecked:item.ProcNumPlanned==x.ProcNum)).ToList();
			listOptions.Add(new ChartLineChoice(Lans.g("Dictation","None of these: existing work, not billed"),() => observationItems.SetNotPlanned(id)));
			return new ChartLineChoice(Lans.g("Dictation","Planned Procedure"),listOptions);
		}

		private static string GetKindName(ConditionKind conditionKind) {
			switch(conditionKind) {
				case ConditionKind.PlannedTreatment: return Lans.g("Dictation","Planned treatment");
				case ConditionKind.CompletedTreatment: return Lans.g("Dictation","Completed treatment");
				case ConditionKind.ExistingWork: return Lans.g("Dictation","Existing work");
				case ConditionKind.Finding: return Lans.g("Dictation","Finding");
				default: return Lans.g("Dictation","Missing tooth");
			}
		}

		private static List<string> GetAreas(ProcedureCode? procedureCode) {
			switch(procedureCode?.TreatArea) {
				case TreatmentArea.Quad: return new List<string> { "UR","UL","LL","LR" };
				case TreatmentArea.Arch: return new List<string> { "U","L" };
				case TreatmentArea.Sextant: return new List<string> { "1","2","3","4","5","6" };
				default: return new List<string>();
			}
		}

		private static string GetAreaName(string area,TreatmentArea treatmentArea) {
			return treatmentArea==TreatmentArea.Arch ? (area=="U" ? Lans.g("Dictation","Upper") : Lans.g("Dictation","Lower"))
				: treatmentArea==TreatmentArea.Sextant ? Lans.g("Dictation","Sextant")+" "+area : area;
		}

		///<summary>What a drafted item asks, answered with one press.</summary>
		private IEnumerable<ChartLineChoice> GetDraftChoices(ObservationItem item) {
			if(item.Draft==null) {
				yield break;
			}
			if((item.Marks&(ObservationMark.SeveralPlanned|ObservationMark.OtherPlanned))!=0 && item.ListCandidates.Count>0) {
				yield return new ChartLineChoice(Lans.g("Dictation","Which Planned Procedure?"),GetPlannedChoice(item).ListOptions);
			}
			if((item.Faults&TreatmentDraftFault.Kind)!=0) {
				yield return new ChartLineChoice(Lans.g("Dictation","Which Kind?"),GetKindOptions(item));
			}
			if(!item.IsPlaceFit && item.IsDraftedTreatment && !item.IsSetComplete) {
				List<ChartLineChoice> listAreas=GetAreaOptions(item);
				if(listAreas.Count>0) {
					yield return new ChartLineChoice(Lans.g("Dictation","Which Area?"),listAreas);
				}
			}
		}
		#endregion Texts and changes of a drafted item

		#region Lines
		///<summary>A line for the visit's note.</summary>
		private sealed class NoteLine:ChartTextLine {
			private readonly DictatedExam _dictatedExam;
			private readonly NoteItem _noteItem;

			public NoteLine(DictatedExam dictatedExam,NoteItem noteItem) {
				_dictatedExam=dictatedExam;
				_noteItem=noteItem;
			}

			public override string Key {
				get {
					return "note"+_noteItem.Id.ToString(CultureInfo.InvariantCulture);
				}
			}
			public override string KindText {
				get {
					return _noteItem.IsWords ? Lans.g("Dictation","Not read") : Lans.g("Dictation","For the note");
				}
			}
			public override ChartLineRole Role {
				get {
					return _noteItem.IsWords ? ChartLineRole.Words : ChartLineRole.Entry;
				}
			}
			public override IReadOnlyList<ChartLineChoice> ListChoices {
				get {
					return !_noteItem.IsWords ? Array.Empty<ChartLineChoice>() : new[] { new ChartLineChoice(Lans.g("Dictation","Put in the Note"),PutInNote) };
				}
			}
			public override IReadOnlyList<ChartLineChoice> ListChanges {
				get {
					return _noteItem.IsWords ? new List<ChartLineChoice>() : _dictatedExam.GetDateChoice(_noteItem.DateSaid,_noteItem.IsOfToday,SetOfToday).ToList();
				}
			}

			private void PutInNote() {
				_noteItem.IsWords=false;
				_noteItem.IsTicked=true;
				_noteItem.ListMarks.Clear();
				_dictatedExam.CheckNotes();
			}

			private void SetOfToday(bool isOfToday) {
				_noteItem.IsOfToday=isOfToday;
				_noteItem.Refused="";
				_dictatedExam.CheckNotes();
			}

			public override string ToothNum {
				get {
					return _noteItem.ToothNum;
				}
			}
			public override string PlaceText {
				get {
					return _noteItem.ToothNum=="" ? "" : Tooth.Display(_noteItem.ToothNum,_dictatedExam._numbering);
				}
			}
			public override string DescriptionText {
				get {
					return _noteItem.IsWords ? "" : _noteItem.Text!="" ? _noteItem.Text : Lans.g("Dictation","Working lengths");
				}
			}
			public override string WordsText {
				get {
					return _noteItem.Words;
				}
			}
			public override IReadOnlyList<string> ListMarks {
				get {
					return _noteItem.ListMarks;
				}
			}
			public override bool IsTicked {
				get {
					return _noteItem.IsTicked;
				}
			}
			public override bool CanTick {
				get {
					return _noteItem.CanAdd;
				}
			}
			public override ChartLineEdits Edits {
				get {
					return _noteItem.Endo==null ? ChartLineEdits.None : ChartLineEdits.Tooth;
				}
			}

			public override void SetTicked(bool isTicked) {
				_noteItem.IsTicked=isTicked && _noteItem.CanAdd;
				_noteItem.IsUntickedByHand=!isTicked;
			}

			public override void SetTooth(string toothNum) {
				if(!Tooth.IsValidDB(toothNum)) {
					throw new ArgumentException("Not a tooth.",nameof(toothNum));
				}
				//The words may name the tooth themselves: what a person chose holds.
				EndoReading endoReading=EndoSaid.ReadOf(_noteItem.Words,toothNum,_dictatedExam._numbering);
				int indexColon=endoReading.Line.IndexOf(':',StringComparison.Ordinal);
				if(indexColon<0) {
					return;
				}
				_noteItem.ToothNum=toothNum;
				_noteItem.Text="#"+Tooth.Display(toothNum,_dictatedExam._numbering)+endoReading.Line.Substring(indexColon);
				_noteItem.Mark="";
				_noteItem.IsTicked=true;
				_noteItem.IsUntickedByHand=false;
				_noteItem.ListMarks.Clear();
				_dictatedExam.CheckNotes();
			}

			public override void Remove() {
				_dictatedExam._listNotes.Remove(_noteItem);
			}
		}
		#endregion Lines
	}
}

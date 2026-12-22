// SCRIBE-4b (docs/port-notes/SCRIBE-4b.md): dictated treatment in the Chart's Dictation tab: the draft's items in the same list as the exam's (ObservationItems.AddDraft), what each
// will do in words, with its fee when it sets a procedure complete, and what a person can change of it; the draft's own questions; and lines for the visit's note alone:
// endodontic measurements, and what the draft's note says that no item says.
// A completed procedure is a charge and a claim. The fee shown is the planned procedure's, which Set Complete leaves as it is.
// What is said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
			///<summary>What to look at, "" for nothing.</summary>
			public string Mark="";
			public bool IsTicked;

			public bool CanAdd {
				get {
					return Text!="";
				}
			}
		}

		#region Dictated treatment
		///<summary>Puts a draft at the end of the list, with what of its note and its measurements no item has. False, and nothing changes, when this dictation is in the list
		///already, or some of it is on the chart. toothNumStarted: the tooth of the planned procedure it was dictated of, "" for none.</summary>
		public bool AddTreatment(DictationListResult dictationListResult,string toothNumStarted="") {
			TreatmentDraft treatmentDraft=dictationListResult.Treatment??throw new ArgumentException("Not a treatment.",nameof(dictationListResult));
			if(!Items.AddDraft(treatmentDraft,dictationListResult.JobNum,dictationListResult.Target.ProcNum)) {
				return false;
			}
			if(!_listJobNums.Contains(dictationListResult.JobNum)) {
				_listJobNums.Add(dictationListResult.JobNum);
			}
			List<EndoFound> listEndo=EndoSaid.Find(dictationListResult.TextTranscribed,_numbering,toothNumStarted)
				.FindAll(x => !treatmentDraft.Items.Any(y => EndoSaid.IsIn(x,y.Words,_numbering) || EndoSaid.IsIn(x,y.Note,_numbering)));
			listEndo.ForEach(AddEndo);
			AddDraftNote(treatmentDraft,listEndo,dictationListResult.TextTranscribed);
			return true;
		}

		///<summary>What was said of each item is that item's own line of the note, so a sentence of the draft's note that rests on the same words is not offered: nothing stands twice.
		///One that rests on others ("tolerated well") would be lost, and is offered.</summary>
		private void AddDraftNote(TreatmentDraft treatmentDraft,List<EndoFound> listEndo,string textTranscribed) {
			if(treatmentDraft.Note==null) {
				return;
			}
			List<(int Start,int End)> listTaken=treatmentDraft.Items.SelectMany(x => x.Quotes).Select(x => (x.Start,x.Start+x.Length))
				.Concat(listEndo.Select(x => (x.Start,x.Start+x.Length))).ToList();
			foreach(DictationDraftSpan dictationDraftSpan in treatmentDraft.Note.Spans) {
				if(dictationDraftSpan.Quotes.Any(x => listTaken.Exists(y => x.Start<y.End && y.Start<x.Start+x.Length))) {
					continue;
				}
				string mark=DictationDraftTexts.GetWhy(dictationDraftSpan.Mark);
				string words=string.Join(". ",dictationDraftSpan.Quotes.Where(x => x.Start+x.Length<=textTranscribed.Length).Select(x => textTranscribed.Substring(x.Start,x.Length)));
				_listNotes.Add(new NoteItem { Id=++_idNoteLast,Text=dictationDraftSpan.What,Words=words,Mark=mark=="" ? "" : Lans.g("Dictation",mark),IsTicked=mark=="" });
			}
		}
		#endregion Dictated treatment

		#region Measurements
		private void AddEndo(EndoFound endoFound) {
			_noteItemLast=new NoteItem { Id=++_idNoteLast,Endo=endoFound,ToothNum=endoFound.ToothNum,Text=endoFound.Line,Words=endoFound.Words,IsTicked=endoFound.Line!="",
				Mark=endoFound.Line!="" ? "" : Lans.g("Dictation","Which tooth?") };
			_listNotes.Add(_noteItemLast);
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
			return _listNotes.Select(x => (IChartLine)new NoteLine(this,x));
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

		///<summary>The ticked lines for the note, of today's visit. They go from the list: what cannot be written into the note is shown to be copied.</summary>
		private void TakeNotes(ChartLinesSaved chartLinesSaved,HashSet<int> hashSetIdsTicked,DateTime date) {
			foreach(NoteItem noteItem in _listNotes.FindAll(x => hashSetIdsTicked.Contains(x.Id) && x.IsTicked && x.CanAdd)) {
				chartLinesSaved.ListNoteLines.Add(noteItem.Text);
				chartLinesSaved.ListVisitLines.Add(new ObservationNoteLine { Text=noteItem.Text,DateVisit=date });
				chartLinesSaved.CountSaved++;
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
				return planned+Lans.g("Dictation",planned=="" ? "Fee" : "fee")+" "+procedure.ProcFeeTotal.ToString("c",CultureInfo.CurrentCulture);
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
			if(item.Draft==null) {
				return listChanges;
			}
			int id=item.Id;
			ObservationItems observationItems=Items;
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
				+x.ProcFeeTotal.ToString("c",CultureInfo.CurrentCulture),() => observationItems.SetPlanned(id,x.ProcNum),isCheck:true,isChecked:item.ProcNumPlanned==x.ProcNum)).ToList();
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
					return Lans.g("Dictation","For the note");
				}
			}
			public override ChartLineRole Role {
				get {
					return ChartLineRole.Entry;
				}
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
					return _noteItem.Text!="" ? _noteItem.Text : Lans.g("Dictation","Working lengths");
				}
			}
			public override string WordsText {
				get {
					return _noteItem.Words;
				}
			}
			public override IReadOnlyList<string> ListMarks {
				get {
					return _noteItem.Mark=="" ? Array.Empty<string>() : new[] { _noteItem.Mark };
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
			}

			public override void Remove() {
				_dictatedExam._listNotes.Remove(_noteItem);
			}
		}
		#endregion Lines
	}
}

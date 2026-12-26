// The exam of one patient as it is dictated: what the conditions reader reads, live or of a recording, into the pending list, and that list as lines of the Chart's
// Dictation tab (SCRIBE-2b; docs/specs/scribe-structured-entry.md, section 4; docs/port-notes/SCRIBE-2b.md). It belongs to its patient for as long as it lives: another
// patient has another one, so nothing said for one can come into the other's list, however late its text comes.
// What is said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>What a phrase, a recording or a command did to the list.</summary>
	public sealed class ExamAnswer {
		///<summary>The lines it added or changed, as they are now.</summary>
		public IReadOnlyList<ObservationItem> ListItems { get; internal set; }=Array.Empty<ObservationItem>();
		///<summary>A line of it is new, not only changed.</summary>
		public bool IsAnyAdded { get; internal set; }
		///<summary>Without what was lost, of which there are no words.</summary>
		public IReadOnlyList<WordsNotRead> ListNotRead { get; internal set; }=Array.Empty<WordsNotRead>();
		public bool IsLost { get; internal set; }
		public bool IsUndone { get; internal set; }
		///<summary>"Stop" was said.</summary>
		public bool IsStop { get; internal set; }
		///<summary>The phrase was endodontic measurements: their line for the note, "" for any other.</summary>
		public string TextNote { get; internal set; }="";
	}

	///<summary>See the head of this file. Not thread safe: use it from the window's thread.</summary>
	public sealed partial class DictatedExam:IChartLineSource {
		private readonly ConditionsReader _conditionsReader;
		private readonly ToothNumberingNomenclature _numbering;
		private readonly List<long> _listJobNums=new List<long>();
		private string _textCodes;

		public DictatedExam(ObservationItems observationItems,ToothNumberingNomenclature numbering) {
			Items=observationItems;
			Items.Numbering=numbering;
			_numbering=numbering;
			_conditionsReader=new ConditionsReader(numbering);
			_textCodes=GetTextCodes(observationItems.ConditionCodes.Choices,observationItems.ConditionCodes.FindingCode);
		}

		///<summary>For the patient the Chart shows.</summary>
		public static DictatedExam Create(PatientData patientData,ToothNumberingNomenclature numbering) {
			return new DictatedExam(new ObservationItems(patientData.PatNum,ConditionCodes.Load(),ChartFacts.FromPatientData(patientData)),numbering);
		}

		public ObservationItems Items { get; }

		public long PatNum {
			get {
				return Items.PatNum;
			}
		}

		public ToothNumberingNomenclature Numbering {
			get {
				return _numbering;
			}
		}

		///<summary>The last words of a phrase that wait for what follows, "" for none.</summary>
		public string WordsHeld { get; private set; }="";

		///<summary>The dictated recordings read into this list. They are closed once every line of the list is dealt with, and stay in Dictations when it is thrown away.</summary>
		public IReadOnlyList<long> ListJobNums {
			get {
				return _listJobNums;
			}
		}

		public IReadOnlyList<long> ListJobNumsTicked {
			get {
				return Items.ListItems.Where(x => x.IsTicked).Select(x => x.JobNum).Concat(_listNotes.Where(x => x.IsTicked && !IsWrittenByLines(x)).Select(x => x.JobNum))
					.Where(x => x!=0).Distinct().ToList();
			}
		}

		public bool HasPending {
			get {
				return Items.HasPending || WordsHeld!="" || _listNotes.Exists(x => !IsWrittenByLines(x));
			}
		}

		///<summary>What is said now is of this day; for tests.</summary>
		public Func<DateTime> FuncToday { get; set; }=() => DateTime.Today;

		///<summary>Whether anything was said that Undo could take back.</summary>
		public bool CanUndo { get; private set; }

		#region What was said
		///<summary>An answer of the phrase queue.</summary>
		public ExamAnswer Read(PhraseHeard phraseHeard) {
			Items.DateSaidNow=FuncToday();//an exam that goes on past midnight is entered with the day each was said
			return ReadEndo(phraseHeard)??Apply(_conditionsReader.Read(phraseHeard));
		}

		///<summary>Words were spoken that nobody will get the text of.</summary>
		public ExamAnswer Lost() {
			return Apply(_conditionsReader.Lost());
		}

		///<summary>It has been quiet for a while, or nothing more will be said.</summary>
		public ExamAnswer Finish() {
			return Apply(_conditionsReader.Finish());
		}

		///<summary>What is said next does not go on with what was said before.</summary>
		public ExamAnswer StartAnew() {
			return Apply(_conditionsReader.StartAnew());
		}

		///<summary>Takes back the last phrase, as the word does.</summary>
		public ExamAnswer Undo() {
			return TryUndoEndo() ? new ExamAnswer { IsUndone=true } : Apply(_conditionsReader.Read("undo"));
		}

		///<summary>A whole recording, read after what is in the list. A second time the same one is not read. dateDictated: the day it was said, null for today. isAddedBefore: as
		///AddTreatment.</summary>
		public ExamAnswer ReadTranscript(string text,long jobNum,DateTime? dateDictated=null,bool isAddedBefore=false) {
			if(jobNum!=0 && _listJobNums.Contains(jobNum)) {
				return new ExamAnswer();
			}
			Apply(_conditionsReader.StartAnew());
			Items.DateSaidNow=dateDictated??FuncToday();
			Items.JobNumNow=jobNum;
			Items.IsAddedBeforeNow=isAddedBefore || IsJobSaved(jobNum);
			ExamAnswer examAnswer;
			try {
				examAnswer=Apply(_conditionsReader.ReadTranscript(TakeEndo(text)));
			}
			finally {
				Items.JobNumNow=0;
				Items.IsAddedBeforeNow=false;
				Items.DateSaidNow=FuncToday();
			}
			if(jobNum!=0) {
				_listJobNums.Add(jobNum);
			}
			return examAnswer;
		}

		private ExamAnswer Apply(ConditionReading reading) {
			Items.Apply(reading);
			WordsHeld=reading.WordsHeld;
			CanUndo=Items.HasPending || _listNotes.Count>0;
			bool isLost=false;
			foreach(WordsNotRead wordsNotRead in reading.NotRead.Where(x => x.Reason==ConditionNotReadReason.Lost)) {
				Items.RemoveNotRead(wordsNotRead);//there are no words to enter by hand; what was said next carries the mark
				isLost=true;
			}
			List<int> listIds=reading.Added.Concat(reading.Changed).Select(x => x.Id).ToList();
			return new ExamAnswer { IsAnyAdded=reading.Added.Count>0,ListItems=Items.ListItems.Where(x => listIds.Contains(x.Id)).ToList(),ListNotRead=reading.NotRead.Where(x => x.Reason!=ConditionNotReadReason.Lost).ToList(),
				IsLost=isLost,IsUndone=reading.IsUndone,IsStop=reading.IsStop };
		}
		#endregion What was said

		#region The list
		public IReadOnlyList<IChartLine> ListLines {
			get {
				return Items.ListItems.Select(x => (IChartLine)new ExamLine(this,x)).Concat(GetNoteLines()).Concat(Items.ListNotRead.Select(x => new NotReadLine(this,x)))
					.Concat(GetQuestionLines()).ToList();
			}
		}

		public ChartLinesSaved Save(long provNum,DateTime date) {
			HashSet<int> hashSetNotesTicked=_listNotes.Where(x => x.IsTicked).Select(x => x.Id).ToHashSet();//as they are now: a prompt of a completed procedure lets the list be changed
			List<(int Id,object Draft,HashSet<string> HashSetWritten)> listWritten=Items.ListItems.Where(x => x.Draft!=null).Select(x => (x.Id,(object)x.Draft!,GetWrittenOf(x))).ToList();
			ObservationSaveResult result=new ObservationSaver(provNum,date,_numbering,ProcStatusChangeUi,FuncTreatPlanNums()).Save(Items);
			ChartLinesSaved chartLinesSaved=new ChartLinesSaved { Error=result.Error,CountSaved=result.CountSaved,CountFailed=result.CountFailed };
			chartLinesSaved.ListNoteLines.AddRange(result.ListNoteLines);
			chartLinesSaved.ListWarnings.AddRange(result.ListWarnings);
			chartLinesSaved.ListVisitLines.AddRange(result.ListVisitLines);
			chartLinesSaved.ListProcNumsPlanned.AddRange(result.ListProcNumsPlanned);
			chartLinesSaved.ListProcNumsCompleted.AddRange(result.ListProcNumsCompleted);
			foreach((int id,object draft,HashSet<string> hashSetWritten) in listWritten.Where(x => Items.IsSaved(x.Id))) {
				_dictWritten[draft]=_dictWritten.GetValueOrDefault(draft)?.Concat(hashSetWritten).ToHashSet(StringComparer.Ordinal)??hashSetWritten;
			}
			if(result.Error=="") {
				CheckNotes();//with the chart and the note as the saving read them
				TakeNotes(chartLinesSaved,hashSetNotesTicked,date);
			}
			return chartLinesSaved;
		}

		public void Clear() {
			Finish();//what waited goes too
			Items.Clear();
			ClearTreatment();
			_listJobNums.Clear();
		}

		///<summary>The recordings whose every line is dealt with: their jobs can be closed. They are given once.</summary>
		public List<long> TakeJobsDone() {
			if(HasPending) {
				return new List<long>();
			}
			SetQuestionsDone();
			List<long> listJobNums=_listJobNums.ToList();
			_listJobNums.Clear();
			Items.ForgetJobs();
			return listJobNums;
		}

		public void Refresh(PatientData patientData) {
			if(patientData.PatNum!=PatNum) {
				return;
			}
			RefreshCodes();
			Items.SetChartFacts(ChartFacts.FromPatientData(patientData));
			CheckNotes();
		}

		///<summary>Setup > Chart > Dictation, Words may have been saved, here or on another computer: the lines get the codes it gives now.</summary>
		public void RefreshCodes() {
			string textCodes=GetTextCodes(WorkCodeChoices.Load(),WorkCodeChoices.LoadFindingCode());
			if(textCodes!=_textCodes) {
				_textCodes=textCodes;
				Items.SetConditionCodes(ConditionCodes.Load());
			}
		}

		private static string GetTextCodes(WorkCodeChoices workCodeChoices,string findingCode) {
			return workCodeChoices.ToText()+"/"+findingCode;
		}
		#endregion The list

		#region Lines
		private string GetPlace(string toothNum,string area) {
			if(toothNum!="") {
				return Tooth.Display(toothNum,_numbering);
			}
			switch(area) {
				case "":
					return Lans.g("Dictation","Mouth");
				case "U":
					return Lans.g("Dictation","Upper");
				case "L":
					return Lans.g("Dictation","Lower");
				default:
					return area;
			}
		}

		///<summary>An item read, or put right by hand.</summary>
		private sealed class ExamLine:IChartLine {
			private readonly DictatedExam _dictatedExam;
			private readonly ObservationItem _item;

			public ExamLine(DictatedExam dictatedExam,ObservationItem item) {
				_dictatedExam=dictatedExam;
				_item=item;
			}

			private ObservationItems Items {
				get {
					return _dictatedExam.Items;
				}
			}

			private ProcedureCode? ProcedureCode {
				get {
					return Items.ConditionCodes.PracticeCodes.GetCode(_item.ProcedurePlanned?.CodeNum??_item.CodeNum);
				}
			}

			public string Key {
				get {
					return "exam"+_item.Id.ToString(CultureInfo.InvariantCulture);
				}
			}

			public string KindText {
				get {
					return DictatedExam.GetKindText(_item);
				}
			}

			public string EffectText {
				get {
					return _dictatedExam.GetEffectText(_item);
				}
			}

			public bool IsSetComplete {
				get {
					return _item.IsSetComplete;
				}
			}

			public double Fee {
				get {
					return _item.IsSetComplete ? _item.ProcedurePlanned!.ProcFeeTotal : 0;
				}
			}

			public DateTime? DateEntered {
				get {
					return Items.GetDateEntered(_item);
				}
			}

			public bool IsPlan {
				get {
					return _item.Kind==ConditionKind.PlannedTreatment;
				}
			}

			public IReadOnlyList<ChartLineChoice> ListChanges {
				get {
					return _dictatedExam.GetChanges(_item);
				}
			}

			public IReadOnlyList<string> ListTeeth {
				get {
					return _item.TeethSaid;
				}
			}

			public void SetTeeth(IReadOnlyList<string> listTeeth) {
				Items.SetTeeth(_item.Id,listTeeth);
			}

			public string ToothNum {
				get {
					return _item.ToothNum;
				}
			}

			public string PlaceText {
				get {
					if(_item.IsSetComplete) {//it is completed as it is planned
						string placePlanned=ObservationItems.GetPlaceText(_item.ProcedurePlanned!,_dictatedExam._numbering);
						return _item.ProcedurePlanned!.ToothNum!="" ? Tooth.Display(_item.ProcedurePlanned.ToothNum,_dictatedExam._numbering)
							: placePlanned=="" ? Lans.g("Dictation","Mouth") : placePlanned.TrimStart('#');
					}
					if(_item.Draft!=null && _item.ToothNum=="" && _item.ListTeeth.Count>0) {
						return (_item.Area=="" ? "" : _item.Area+" ")+string.Join(", ",_item.ListTeeth.Select(x => Tooth.Display(x,_dictatedExam._numbering)));
					}
					if(_item.Draft!=null && _item.ToothNum=="" && _item.Area=="" && !_item.IsPlaceFit) {
						return "";//not known yet
					}
					return _dictatedExam.GetPlace(_item.ToothNum,_item.Area);
				}
			}

			public string SurfacesText {
				get {
					if(_item.IsSetComplete) {
						Procedure procedure=_item.ProcedurePlanned!;
						return string.IsNullOrEmpty(procedure.ToothNum) ? "" : Tooth.SurfTidyFromDbToDisplay(procedure.Surf??"",procedure.ToothNum);
					}
					return _item.ToothNum=="" || (_item.Marks&ObservationMark.SurfacesDoNotFit)!=0 ? _item.Surfaces : Tooth.SurfTidyFromDbToDisplay(_item.Surfaces,_item.ToothNum);
				}
			}

			public string CodeText {
				get {
					return ProcedureCode?.ProcCode??"";
				}
			}

			public string DescriptionText {
				get {
					switch(_item.Kind) {
						case ConditionKind.MissingTooth:
							return Lans.g("Dictation","Missing tooth");
						case ConditionKind.Finding:
							return ProcedureCode?.Descript??Lans.g("Dictation","For the visit's note only");
						default:
							return ProcedureCode?.Descript??WorkWords.Find(_item.WorkKey)?.Name??"";
					}
				}
			}

			public string WordsText {
				get {
					return _item.Draft!=null && _item.Draft.WordsQuoted!="" ? _item.Draft.WordsQuoted : _item.Spoken.Words;
				}
			}

			public IReadOnlyList<string> ListMarks {
				get {
					return Items.GetMarkTexts(_item,_dictatedExam._numbering);
				}
			}

			public bool IsTicked {
				get {
					return _item.IsTicked;
				}
			}

			public bool CanTick {
				get {
					return _item.CanSave;
				}
			}

			public bool IsEntry {
				get {
					return true;
				}
			}

			public ChartLineEdits Edits {
				get {
					if(_item.Kind==ConditionKind.MissingTooth) {
						return ChartLineEdits.Tooth;
					}
					if(_item.IsDraftedTreatment) {
						return GetEditsOfDraft();
					}
					ChartLineEdits chartLineEdits=_item.ToothNum=="" ? ChartLineEdits.None : ChartLineEdits.Tooth;
					bool isOfSurfaces=_item.Kind==ConditionKind.Finding || WorkWords.Find(_item.WorkKey)?.Area==WorkArea.Surfaces || ProcedureCode?.TreatArea==TreatmentArea.Surf;
					if(isOfSurfaces && _item.ToothNum!="") {
						chartLineEdits|=ChartLineEdits.Surfaces;
					}
					return chartLineEdits|ChartLineEdits.Code|(_item.Kind==ConditionKind.ExistingWork ? ChartLineEdits.DoneHere : ChartLineEdits.None);
				}
			}

			///<summary>The place the code takes; any while there is no code. Of one set complete as it is planned, though something else was said, only the code, which asks again:
			///the plan itself is corrected in Edit Procedure.</summary>
			private ChartLineEdits GetEditsOfDraft() {
				if(_item.IsSetComplete && (_item.Marks&ObservationMark.OtherPlanned)!=0) {
					return ChartLineEdits.Code;
				}
				ChartLineEdits chartLineEdits=ChartLineEdits.Code|(_item.Kind==ConditionKind.ExistingWork ? ChartLineEdits.DoneHere : ChartLineEdits.None);
				ProcedureCode? procedureCode=Items.ConditionCodes.PracticeCodes.GetCode(_item.CodeNum);
				TreatmentArea treatmentArea=procedureCode?.TreatArea??TreatmentArea.Surf;
				if(treatmentArea==TreatmentArea.Surf || treatmentArea==TreatmentArea.Tooth) {
					chartLineEdits|=ChartLineEdits.Tooth;
				}
				else if(treatmentArea==TreatmentArea.ToothRange || procedureCode!.AreaAlsoToothRange) {
					chartLineEdits|=ChartLineEdits.Teeth;
				}
				return treatmentArea==TreatmentArea.Surf && _item.ToothNum!="" ? chartLineEdits|ChartLineEdits.Surfaces : chartLineEdits;
			}

			public bool IsDoneHere {
				get {
					return _item.IsDoneHere;
				}
			}

			public IReadOnlyList<ChartLineChoice> ListChoices {
				get {
					List<ChartLineChoice> listChoices=_dictatedExam.GetDraftChoices(_item).ToList();
					int id=_item.Id;
					ObservationItems observationItems=Items;
					if((_item.Marks&ObservationMark.PonticsNotSaid)!=0) {
						listChoices.Add(new ChartLineChoice(Lans.g("Dictation","Pontic"),() => observationItems.SetPontic(id,true)));
						listChoices.Add(new ChartLineChoice(Lans.g("Dictation","Retainer"),() => observationItems.SetPontic(id,false)));
					}
					if((_item.Marks&ObservationMark.MaterialNotSaid)!=0) {
						listChoices.Add(new ChartLineChoice(Lans.g("Dictation","PFM"),() => observationItems.SetMaterial(id,BridgeMaterial.Pfm)));
						listChoices.Add(new ChartLineChoice(Lans.g("Dictation","Ceramic"),() => observationItems.SetMaterial(id,BridgeMaterial.Ceramic)));
						listChoices.Add(new ChartLineChoice(Lans.g("Dictation","Metal"),() => observationItems.SetMaterial(id,BridgeMaterial.Metal)));
					}
					if(_item.CanMarkMissingToo) {
						bool isMarked=_item.IsMarkMissingToo;
						listChoices.Add(new ChartLineChoice(Lans.g("Dictation","Also mark")+" #"+PlaceText+" "+Lans.g("Dictation","missing"),
							() => observationItems.SetMarkMissingToo(id,!isMarked),isCheck:true,isChecked:isMarked));
					}
					if((_item.Marks&ObservationMark.OtherCodeSuggested)!=0) {
						long codeNum=_item.CodeNumRecommended;
						listChoices.Add(new ChartLineChoice(Lans.g("Dictation","Use")+" "+(observationItems.ConditionCodes.PracticeCodes.GetCode(codeNum)?.ProcCode??""),
							() => observationItems.SetCode(id,codeNum)));
					}
					if(CanRemember) {
						listChoices.Add(new ChartLineChoice(Lans.g("Dictation","Remember for")+" \""+(WorkWords.Find(_item.WorkKey)?.Name??"")+"\"",Remember));
					}
					return listChoices;
				}
			}

			///<summary>A code picked here for a kind of work can be the practice's from now on. Not of a bridge whose material was not said: that is always asked.</summary>
			private bool CanRemember {
				get {
					WorkWord? workWord=WorkWords.Find(_item.WorkKey);
					return _item.Kind==ConditionKind.ExistingWork && _item.CodeSource==WorkCodeSource.Picked && workWord!=null && !workWord.IsCodeAsked
						&& (_item.Marks&(ObservationMark.CodeDoesNotFit|ObservationMark.SurfacesNotSaid|ObservationMark.SurfacesDoNotFit))==0
						&& !(workWord.Area==WorkArea.Surfaces && _item.Surfaces=="");
				}
			}

			private void Remember() {
				if(!Security.IsAuthorized(EnumPermType.Setup,suppressMessage:true)) {
					throw new ApplicationException(Lans.g("Dictation","Keeping a code for a spoken word needs the Setup permission."));
				}
				Items.SetCode(_item.Id,_item.CodeNum,isRemembered:true);
			}

			public void SetTicked(bool isTicked) {
				Items.SetTicked(_item.Id,isTicked);
			}

			public void SetTooth(string toothNum) {
				Items.SetTooth(_item.Id,toothNum);
			}

			public void SetSurfaces(string surfaces) {
				Items.SetSurfaces(_item.Id,surfaces);
			}

			public void SetCode(long codeNum) {
				Items.SetCode(_item.Id,codeNum);
			}

			public void SetDoneHere(bool isDoneHere) {
				Items.SetDoneHere(_item.Id,isDoneHere);
			}

			public void Remove() {
				Items.Remove(_item.Id);
			}

			public void AddTo(PendingChart pendingChart) {
				if(_item.Kind==ConditionKind.MissingTooth) {
					pendingChart.ListTeethMissing.Add(_item.ToothNum);
					return;
				}
				if(_item.IsMarkMissingToo) {
					pendingChart.ListTeethMissing.Add(_item.ToothNum);
				}
				ProcedureCode? procedureCode=ProcedureCode;
				if(procedureCode==null || (_item.Marks&(ObservationMark.CodeDoesNotFit|ObservationMark.SurfacesDoNotFit))!=0
					|| (procedureCode.PaintType==ToothPaintingType.None && _item.ToothNum!=""))
				{
					if(_item.ToothNum!="") {
						pendingChart.HashSetTeethMarked.Add(_item.ToothNum);
					}
					return;
				}
				Procedure procedure=ObservationItems.CreateProcedure(_item,procedureCode);
				procedure.ProcStatus=_item.GetProcStatus();
				pendingChart.ListProcedures.Add(procedure);
			}
		}

		///<summary>Words given back as they were said, for a person to enter.</summary>
		private sealed class NotReadLine:IChartLine {
			private readonly DictatedExam _dictatedExam;
			private readonly WordsNotRead _wordsNotRead;

			public NotReadLine(DictatedExam dictatedExam,WordsNotRead wordsNotRead) {
				_dictatedExam=dictatedExam;
				_wordsNotRead=wordsNotRead;
			}

			public string Key {
				get {
					return "words"+_wordsNotRead.Start.ToString(CultureInfo.InvariantCulture)+"/"+_wordsNotRead.Length.ToString(CultureInfo.InvariantCulture);
				}
			}

			public string KindText {
				get {
					return Lans.g("Dictation","Not read");
				}
			}

			public string ToothNum {
				get {
					return "";
				}
			}

			public string PlaceText {
				get {
					return "";
				}
			}

			public string SurfacesText {
				get {
					return "";
				}
			}

			public string CodeText {
				get {
					return "";
				}
			}

			public string DescriptionText {
				get {
					return "";
				}
			}

			public string WordsText {
				get {
					return _wordsNotRead.Words;
				}
			}

			public IReadOnlyList<string> ListMarks {
				get {
					return new[] { GetReason() };
				}
			}

			private string GetReason() {
				switch(_wordsNotRead.Reason) {
					case ConditionNotReadReason.Treatment:
						return Lans.g("Dictation","About treatment: dictate it with Dictate, Treatment, or enter it by hand");
					case ConditionNotReadReason.Ambiguous:
						return Lans.g("Dictation","It can mean two things: enter it by hand");
					case ConditionNotReadReason.Incomplete:
						return Lans.g("Dictation","Something was missing: enter it by hand");
					case ConditionNotReadReason.Question:
						return Lans.g("Dictation","A question");
					case ConditionNotReadReason.NothingToCorrect:
						return Lans.g("Dictation","A correction, but of what?");
					default:
						return Lans.g("Dictation","Not understood: enter it by hand if it belongs on the chart");
				}
			}

			public bool IsTicked {
				get {
					return false;
				}
			}

			public bool CanTick {
				get {
					return false;
				}
			}

			public bool IsEntry {
				get {
					return false;
				}
			}

			public ChartLineEdits Edits {
				get {
					return ChartLineEdits.None;
				}
			}

			public bool IsDoneHere {
				get {
					return false;
				}
			}

			public IReadOnlyList<ChartLineChoice> ListChoices {
				get {
					return Array.Empty<ChartLineChoice>();
				}
			}

			public void SetTicked(bool isTicked) {
			}

			public void SetTooth(string toothNum) {
				throw new InvalidOperationException("Words that were not read.");
			}

			public void SetSurfaces(string surfaces) {
				throw new InvalidOperationException("Words that were not read.");
			}

			public void SetCode(long codeNum) {
				throw new InvalidOperationException("Words that were not read.");
			}

			public void SetDoneHere(bool isDoneHere) {
				throw new InvalidOperationException("Words that were not read.");
			}

			public void Remove() {
				_dictatedExam.Items.RemoveNotRead(_wordsNotRead);
			}

			public void AddTo(PendingChart pendingChart) {
			}
		}
		#endregion Lines
	}
}

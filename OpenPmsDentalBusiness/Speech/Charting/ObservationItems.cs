// The list of what was said at an exam, waiting to be added to the chart, without its window (SCRIBE-2; docs/specs/scribe-structured-entry.md, section 4;
// docs/specs/scribing.md, 7.1, "The program's checks"). Each item is checked against the practice's codes, the patient's chart and the other items; what fails a check is
// marked with the reason, never dropped, and is not ticked until a person has looked. Kept in memory only, for one patient.
// What is said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>What is to be looked at before an item is added.</summary>
	[Flags]
	public enum ObservationMark:long {
		None=0,
		///<summary>The reader doubts it (SpokenCondition.Doubts).</summary>
		HeardDoubtfully=1,
		///<summary>The same was said before, in this list.</summary>
		Repeat=2,
		///<summary>The chart has it already.</summary>
		AlreadyOnChart=4,
		///<summary>The tooth is missing or extracted, on the chart or in this list.</summary>
		ToothMissing=8,
		///<summary>An implant or a pontic where the tooth is not marked missing.</summary>
		ToothNotMissing=16,
		///<summary>A primary tooth where the chart shows the permanent one, or the other way.</summary>
		OtherDentition=32,
		SurfacesNotSaid=64,
		///<summary>An occlusal surface of an anterior tooth, an incisal one of a posterior tooth.</summary>
		SurfacesDoNotFit=128,
		///<summary>"No code for 'veneer'".</summary>
		NoCode=256,
		///<summary>The practice's AutoCodes and buttons give several.</summary>
		SeveralCodes=512,
		///<summary>The code is not in the practice's list or in a hidden category, or its treatment area does not take what was said.</summary>
		CodeDoesNotFit=1024,
		///<summary>The practice's AutoCodes suggest another code (ObservationItem.CodeNumRecommended).</summary>
		OtherCodeSuggested=2048,
		PonticsNotSaid=4096,
		///<summary>It was corrected by voice after someone changed it here: which holds?</summary>
		CorrectedAfterEdit=8192,
		///<summary>Adding it failed (ObservationItem.SaveError).</summary>
		SaveFailed=16384,
		///<summary>Of a bridge: PFM, ceramic or full metal?</summary>
		MaterialNotSaid=32768,
		//Of a drafted treatment only (SCRIBE-4; ObservationItems.Treatment.cs).
		///<summary>The words it rests on are not in the dictation, or it gave none.</summary>
		NotFoundInDictation=1L<<32,
		///<summary>The draft asks something of it (ObservationItem.Question).</summary>
		Question=1L<<33,
		///<summary>Something in the draft was not valid and is not used (ObservationItem.Faults).</summary>
		DraftNotValid=1L<<34,
		///<summary>Teeth said as a range: a line for each.</summary>
		TeethOfRange=1L<<35,
		///<summary>The practice's AutoCodes decide the code, and it is not the draft's (ObservationItem.CodeNumDrafted).</summary>
		CodeByAutoCodes=1L<<36,
		///<summary>The code is of an Auto Code that has none for this tooth and these surfaces.</summary>
		AutoCodesGiveNone=1L<<37,
		///<summary>Said, and the code has no place for it: it is not saved.</summary>
		PlaceNotKept=1L<<38,
		///<summary>More than one unit, or not as many as are planned.</summary>
		UnitsSaid=1L<<39,
		///<summary>The same is planned already.</summary>
		AlreadyPlanned=1L<<40,
		///<summary>Said to be done, and several planned procedures match: which one?</summary>
		SeveralPlanned=1L<<41,
		///<summary>Said to be done, and what is planned there is another code or other surfaces.</summary>
		OtherPlanned=1L<<42,
		///<summary>Said to be done, and nothing planned matches: it is recorded as existing work.</summary>
		NotPlanned=1L<<43,
		///<summary>The planned procedure is on an appointment of another day, and that is the date it would be completed with.</summary>
		OtherDate=1L<<44,
		///<summary>Of a completed line: its words do not say plainly that this was done (ObservationItem.ListDoubts).</summary>
		WordsToCheck=1L<<45,
		///<summary>The same code and place is complete already on the day this one would be completed with.</summary>
		CompletedThatDay=1L<<46,
		///<summary>The planned fee is another than was shown.</summary>
		FeeChanged=1L<<47,
		//Of any line, dictated or said live.
		///<summary>Dictated on another day, which it is entered with (ObservationItem.DateOther).</summary>
		OtherDay=1L<<48,
		///<summary>Some of its dictation was added to the chart before.</summary>
		AddedBefore=1L<<49,
		///<summary>A line for the note alone, and the visit's note has it.</summary>
		InNote=1L<<50,
	}

	///<summary>One line of the list. Changed only through ObservationItems.</summary>
	public sealed partial class ObservationItem {
		///<summary>SpokenCondition.Id.</summary>
		public int Id { get; internal set; }
		///<summary>As it was heard, with its words and their place in the text.</summary>
		public SpokenCondition Spoken { get; internal set; }=null!;
		public ConditionKind Kind { get; internal set; }
		///<summary>As the database has it (Universal), or "".</summary>
		public string ToothNum { get; internal set; }="";
		///<summary>UR, UL, LL, LR, U or L, or "".</summary>
		public string Area { get; internal set; }="";
		///<summary>As the database has them for this tooth (B of a posterior and F of an anterior tooth). As said when they do not fit it (SurfacesDoNotFit).</summary>
		public string Surfaces { get; internal set; }="";
		///<summary>A key of WorkWords, or "".</summary>
		public string WorkKey { get; internal set; }="";
		public bool IsDoneHere { get; internal set; }
		///<summary>0 for missing teeth, for work without a code, and for a finding that is a line in the note only.</summary>
		public long CodeNum { get; internal set; }
		public WorkCodeSource CodeSource { get; internal set; }
		///<summary>With OtherCodeSuggested.</summary>
		public long CodeNumRecommended { get; internal set; }
		public ObservationMark Marks { get; internal set; }
		///<summary>Add to Chart takes it.</summary>
		public bool IsTicked { get; internal set; }
		///<summary>A line of the visit's note only: a finding, and the practice has no code for findings that fits it.</summary>
		public bool IsNoteOnly { get; internal set; }
		///<summary>The day it was dictated; null when that is not known, which counts as today.</summary>
		public DateTime? DateSaid { get; internal set; }
		///<summary>Dictated on another day, and a person chose to enter it with today's date.</summary>
		public bool IsOfToday { get; internal set; }
		///<summary>The day before today that it is entered with; null for today, and for a missing tooth, which is marked with no date.</summary>
		public DateTime? DateOther { get; internal set; }
		///<summary>The dictation it comes from, 0 for one said live.</summary>
		public long JobNum { get; internal set; }
		///<summary>Some of that dictation was added to the chart before this line came into the list: it may be there already.</summary>
		public bool IsAddedBefore { get; internal set; }
		///<summary>Why adding it failed, to be shown; "" when it did not.</summary>
		public string SaveError { get; internal set; }="";
		///<summary>An implant or a pontic where the tooth is not marked missing: it can be marked missing with it ("Also mark #19 missing").</summary>
		public bool CanMarkMissingToo { get; internal set; }
		///<summary>A person asked for that; never set by itself.</summary>
		public bool IsMarkMissingToo { get; internal set; }

		///<summary>Changed by hand; a later correction by voice does not go over it.</summary>
		internal bool IsEdited;
		///<summary>Ticked or unticked by hand with these marks shown; null when it was not.</summary>
		internal ObservationMark? MarksSeen;

		///<summary>False when it cannot be added as it is, whoever ticks it.</summary>
		public bool CanSave {
			get {
				if(Draft!=null) {
					return CanSaveDraft();
				}
				switch(Kind) {
					case ConditionKind.MissingTooth:
						return ToothNum!="";
					case ConditionKind.ExistingWork:
						return CodeNum!=0 && (Marks&(ObservationMark.CodeDoesNotFit|ObservationMark.PonticsNotSaid|ObservationMark.SurfacesDoNotFit))==0;
					default:
						return true;
				}
			}
		}

		///<summary>The status it is added with: EO, EC when it was done here, Cn for a finding; TP for treatment planned, C when a planned procedure is set complete. Treatment
		///said to be completed that no planned procedure matches is EC: the speaker did it (IsDoneHere is set with that kind).</summary>
		public ProcStat GetProcStatus() {
			if(Kind==ConditionKind.PlannedTreatment) {
				return ProcStat.TP;
			}
			if(IsSetComplete) {
				return ProcStat.C;
			}
			return Kind==ConditionKind.Finding ? ProcStat.Cn : (IsDoneHere ? ProcStat.EC : ProcStat.EO);
		}

		internal ObservationItem Copy() {
			return (ObservationItem)MemberwiseClone();
		}

		///<summary>All that is saved of it. A line is saved only as it was when the user pressed Add to Chart. Never shown or logged.</summary>
		internal string GetSaveKey() {
			return string.Join("|",new object?[] { Kind,ToothNum,string.Join(",",ListTeeth),Area,Surfaces,CodeNum,IsNoteOnly,IsDoneHere,Units,PriorityDefNum,PrognosisDefNum,
				ProcNumPlanned,ProcedurePlanned?.ProcFeeTotal.ToStringNetFx(System.Globalization.CultureInfo.InvariantCulture),DateOther?.Ticks,IsMarkMissingToo,string.Join(",",Spoken.ListTeethReplaced),Spoken.Words });
		}

		public override string ToString() {
			return nameof(ObservationItem);
		}
	}

	///<summary>What the checks need of the patient's chart, as it was when it was loaded.</summary>
	public sealed partial class ChartFacts {
		///<summary>Missing or hidden (toothinitial), or extracted.</summary>
		public HashSet<string> HashSetTeethMissing { get; }=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The permanent numbers in whose place the chart shows the primary tooth.</summary>
		public HashSet<string> HashSetTeethPrimary { get; }=new HashSet<string>(StringComparer.Ordinal);
		///<summary>Existing, completed and condition procedures.</summary>
		public List<Procedure> ListProcedures { get; }=new List<Procedure>();
		public int Age { get; }
		///<summary>What stands in the group notes of that day's visit, "" for nothing; read when a line for the note is compared with it.</summary>
		public Func<DateTime,string> FuncGetNote { get; set; }=x => "";
		private readonly Dictionary<DateTime,string> _dictNotes=new Dictionary<DateTime,string>();

		///<summary>The visit's note of that day has these words, whatever their punctuation.</summary>
		internal bool IsInNote(DateTime date,string text) {
			if(!_dictNotes.TryGetValue(date.Date,out string? letters)) {
				letters=EndoSaid.GetLetters(FuncGetNote(date.Date));
				_dictNotes[date.Date]=letters;
			}
			string lettersText=EndoSaid.GetLetters(text);
			return lettersText!="" && letters.Contains(lettersText,StringComparison.Ordinal);
		}

		private static string ReadNote(IEnumerable<Procedure>? procedures,DateTime date) {
			long codeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
			return string.Join("\r\n",(procedures??Enumerable.Empty<Procedure>()).Where(x => x.CodeNum==codeNum && x.ProcStatus!=ProcStat.D && x.ProcDate.Date==date.Date).ToList()
				.Select(x => ProcNotes.GetNewestForProc(x.ProcNum)?.Note??""));
		}

		public ChartFacts(IEnumerable<ToothInitial>? toothInitials,IEnumerable<Procedure>? procedures,Func<long,bool> funcIsExtraction,int age) {
			List<ToothInitial> listToothInitials=(toothInitials??Enumerable.Empty<ToothInitial>()).ToList();
			HashSetTeethMissing.UnionWith(ToothInitials.GetMissingOrHiddenTeeth(listToothInitials));
			HashSetTeethPrimary.UnionWith(ToothInitials.GetPriTeeth(listToothInitials));
			ListProcedures.AddRange((procedures??Enumerable.Empty<Procedure>())
				.Where(x => x.ProcStatus==ProcStat.EO || x.ProcStatus==ProcStat.EC || x.ProcStatus==ProcStat.C || x.ProcStatus==ProcStat.Cn));
			HashSetTeethMissing.UnionWith(ListProcedures.Where(x => x.ProcStatus!=ProcStat.Cn && !string.IsNullOrEmpty(x.ToothNum) && funcIsExtraction(x.CodeNum)).Select(x => x.ToothNum));
			SetPlanned(procedures,funcIsExtraction);
			Age=age;
		}

		///<summary>From the database.</summary>
		public static ChartFacts Load(long patNum) {
			Patient patient=Patients.GetPat(patNum);
			List<Procedure> listProcedures=Procedures.Refresh(patNum);
			return new ChartFacts(ToothInitials.GetPatientData(patNum),listProcedures,IsExtraction,patient==null ? 0 : patient.Age) {
				ListAppointments=Appointments.GetPatientData(patNum),FuncGetNote=x => ReadNote(listProcedures,x) };
		}

		///<summary>From the Chart's own data, already loaded.</summary>
		public static ChartFacts FromPatientData(PatientData patientData) {
			return new ChartFacts(patientData.ListToothInitials,patientData.ListProcedures,IsExtraction,patientData.Patient==null ? 0 : patientData.Patient.Age) {
				ListAppointments=patientData.ListAppointments??new List<Appointment>(),FuncGetNote=CreateReadNote(patientData.ListProcedures) };
		}

		private static Func<DateTime,string> CreateReadNote(IEnumerable<Procedure>? procedures) {
			List<Procedure> listProcedures=(procedures??Enumerable.Empty<Procedure>()).ToList();//as they are now: the module's own list changes
			return x => ReadNote(listProcedures,x);
		}

		private static bool IsExtraction(long codeNum) {
			return ProcedureCodes.GetProcCode(codeNum).PaintType==ToothPaintingType.Extraction;
		}
	}

	///<summary>The list for one patient. Not thread safe: use it from the window's thread.</summary>
	public sealed partial class ObservationItems {
		private const ObservationMark CODE_MARKS=ObservationMark.NoCode|ObservationMark.SeveralCodes|ObservationMark.CodeDoesNotFit|ObservationMark.OtherCodeSuggested;
		private ConditionCodes _conditionCodes;
		private readonly List<ObservationItem> _listItems=new List<ObservationItem>();
		private readonly List<WordsNotRead> _listNotRead=new List<WordsNotRead>();
		private readonly List<SpokenCondition> _listChangedAfterSaving=new List<SpokenCondition>();
		private readonly HashSet<int> _hashSetIdsSaved=new HashSet<int>();
		///<summary>What was said of them, as it was saved.</summary>
		private readonly Dictionary<int,SpokenCondition> _dictSpokenSaved=new Dictionary<int,SpokenCondition>();
		///<summary>Unticked by hand: also an item that an "undo" takes out and another gives back stays so.</summary>
		private readonly HashSet<int> _hashSetIdsUnticked=new HashSet<int>();
		private ChartFacts _chartFacts;
		///<summary>Of what is said next (Apply): the day, and the recording it is in, 0 for live.</summary>
		internal DateTime? DateSaidNow;
		internal long JobNumNow;
		internal bool IsAddedBeforeNow;
		///<summary>For the lines of the note.</summary>
		internal ToothNumberingNomenclature Numbering;

		public long PatNum { get; }

		public ObservationItems(long patNum,ConditionCodes conditionCodes,ChartFacts chartFacts) {
			PatNum=patNum;
			_conditionCodes=conditionCodes;
			_chartFacts=chartFacts;
		}

		///<summary>In the order they were said.</summary>
		public IReadOnlyList<ObservationItem> ListItems {
			get {
				return _listItems;
			}
		}

		///<summary>What was said and not read, for a person to enter; with reason Treatment, for Dictate Treatment.</summary>
		public IReadOnlyList<WordsNotRead> ListNotRead {
			get {
				return _listNotRead;
			}
		}

		///<summary>Corrections and "undo" said of items already added to the chart: they are not changed there. Tell the user, then ClearChangedAfterSaving.</summary>
		public IReadOnlyList<SpokenCondition> ListChangedAfterSaving {
			get {
				return _listChangedAfterSaving;
			}
		}

		///<summary>Leaving the patient asks while this is true: Add, Throw Away, or Stay.</summary>
		public bool HasPending {
			get {
				return _listItems.Count>0 || _listNotRead.Count>0;
			}
		}

		public ConditionCodes ConditionCodes {
			get {
				return _conditionCodes;
			}
		}

		#region What was said
		///<summary>Takes over an answer of the reader, whole.</summary>
		public void Apply(ConditionReading reading) {
			foreach(int id in reading.Removed) {
				ObservationItem? item=Find(id);
				if(item==null) {
					AddChangedAfterSaving(id,null);
				}
				else if(item.IsEdited) {
					item.Marks|=ObservationMark.CorrectedAfterEdit;
				}
				else {
					_listItems.Remove(item);
				}
			}
			foreach(SpokenCondition spokenCondition in reading.Changed) {
				ObservationItem? item=Find(spokenCondition.Id);
				if(item==null) {
					AddChangedAfterSaving(spokenCondition.Id,spokenCondition);
					continue;
				}
				if(!item.IsEdited) {
					Take(item,spokenCondition);
					continue;
				}
				if(!item.Spoken.IsSameAs(spokenCondition) || spokenCondition.Doubts!=item.Spoken.Doubts) {
					item.Marks|=ObservationMark.CorrectedAfterEdit;
				}
				item.Spoken=spokenCondition;
			}
			foreach(SpokenCondition spokenCondition in reading.Added) {
				ObservationItem item=new ObservationItem { Id=spokenCondition.Id,IsUntickedByHand=_hashSetIdsUnticked.Contains(spokenCondition.Id),DateSaid=DateSaidNow,JobNum=JobNumNow,
					IsAddedBefore=IsAddedBeforeNow };
				Take(item,spokenCondition);
				_listItems.Add(item);
			}
			//An item an "undo" gave back stands where it was said.
			_listItems.Sort((x,y) => x.Id.CompareTo(y.Id));
			_listNotRead.AddRange(reading.NotRead);
			Check();
		}

		private void AddChangedAfterSaving(int id,SpokenCondition? spokenCondition) {
			if(!_hashSetIdsSaved.Contains(id)) {
				return;//thrown away by hand
			}
			if(spokenCondition!=null && _dictSpokenSaved.TryGetValue(id,out SpokenCondition? spokenConditionSaved) && spokenConditionSaved.IsSameAs(spokenCondition)) {
				return;//a doubt that came later, and no correction
			}
			_listChangedAfterSaving.Add(spokenCondition??new SpokenCondition { Id=id });
		}

		private static void Take(ObservationItem item,SpokenCondition spokenCondition) {
			item.Spoken=spokenCondition;
			item.Kind=spokenCondition.Kind;
			item.IsMarkMissingToo&=item.ToothNum==spokenCondition.ToothNum;
			item.ToothNum=spokenCondition.ToothNum;
			item.Area=spokenCondition.Area;
			item.Surfaces=spokenCondition.Surfaces;
			item.WorkKey=spokenCondition.WorkKey;
			item.IsDoneHere=spokenCondition.IsDoneHere;
			item.CodeNum=0;
			item.CodeSource=WorkCodeSource.None;
		}

		private ObservationItem? Find(int id) {
			return _listItems.Find(x => x.Id==id);
		}

		private ObservationItem Get(int id) {
			return Find(id)??throw new ArgumentException("No such item.",nameof(id));
		}
		#endregion What was said

		#region By hand
		///<summary>Ticks or unticks a line. False, and nothing changes, when it cannot be added as it is. A mark that appears later unticks it again; one that was unticked here is
		///never ticked again but here.</summary>
		public bool SetTicked(int id,bool isTicked) {
			ObservationItem item=Get(id);
			if(isTicked && !item.CanSave) {
				return false;
			}
			if(isTicked && item.IsSetComplete) {
				item.FeeSeen=(item.ProcNumPlanned,item.ProcedurePlanned!.ProcFeeTotal);//it stands beside the tick
				item.Marks&=~ObservationMark.FeeChanged;
			}
			item.MarksSeen=item.Marks;
			item.IsUntickedByHand=!isTicked;
			if(isTicked) {
				_hashSetIdsUnticked.Remove(id);
			}
			else {
				_hashSetIdsUnticked.Add(id);
			}
			item.ProcNumSeen=item.ProcNumPlanned;
			item.IsTicked=isTicked;
			return true;
		}

		///<summary>The tooth, picked by hand (as the database has it).</summary>
		public void SetTooth(int id,string toothNum) {
			if(!Tooth.IsValidDB(toothNum)) {
				throw new ArgumentException("Not a tooth.",nameof(toothNum));
			}
			ObservationItem item=Edit(id);
			item.ToothNum=toothNum;
			item.IsMarkMissingToo=false;//asked of the tooth it was on
			item.Area="";
			item.SetDraftPlace(new[] { toothNum },"");
			item.SetPlaceByHand();
			Check();
		}

		///<summary>The surfaces, picked by hand (M O I D B F V L).</summary>
		public void SetSurfaces(int id,string surfaces) {
			ObservationItem item=Edit(id);
			item.Surfaces=(surfaces??"").ToUpperInvariant();
			item.Faults&=~(TreatmentDraftFault.Surfaces|TreatmentDraftFault.OtherSurfaces);
			item.IsSurfacesByHand=true;
			item.ForgetPlanned();
			Check();
		}

		///<summary>The code, picked with the procedure code list. With isRemembered it is the practice's choice for this kind of work from now on; that throws an
		///ApplicationException to show when it cannot be saved, and the item has the code all the same.</summary>
		public void SetCode(int id,long codeNum,bool isRemembered=false) {
			ObservationItem item=Edit(id);
			item.CodeNum=codeNum;
			item.CodeSource=WorkCodeSource.Picked;
			SettleDraftCode(item);
			Check();
			if(!isRemembered || item.Kind!=ConditionKind.ExistingWork || item.WorkKey=="") {
				return;
			}
			_conditionCodes.Remember(GetWorkFacts(item),codeNum);
			Check();
		}

		///<summary>Existing Current Provider instead of Existing Other.</summary>
		public void SetDoneHere(int id,bool isDoneHere) {
			ObservationItem item=Edit(id);
			item.IsDoneHere=isDoneHere;
			item.Faults&=~TreatmentDraftFault.DoneHere;
			Check();
		}

		///<summary>Of a bridge: this tooth is a pontic, or it carries a retainer.</summary>
		public void SetPontic(int id,bool isPontic) {
			ObservationItem item=Edit(id);
			item.WorkKey=WorkWords.GetBridgePart(WorkWords.Find(item.WorkKey)?.Material??BridgeMaterial.NotSaid,isPontic ? BridgeRole.Pontic : BridgeRole.Abutment).Key;
			item.CodeNum=0;
			item.CodeSource=WorkCodeSource.None;
			Check();
		}

		///<summary>What the bridge is made of, for every tooth of it said in the same statement: a bridge is of one material.</summary>
		public void SetMaterial(int id,BridgeMaterial bridgeMaterial) {
			int statementNum=Get(id).Spoken.StatementNum;
			foreach(int idOfBridge in _listItems.Where(x => x.Id==id || x.Spoken.StatementNum==statementNum).Where(x => IsOfBridge(x.WorkKey)).Select(x => x.Id).ToList()) {
				ObservationItem item=Edit(idOfBridge);
				item.WorkKey=WorkWords.GetBridgePart(bridgeMaterial,WorkWords.GetBridgeRole(item.WorkKey)).Key;
				item.CodeNum=0;
				item.CodeSource=WorkCodeSource.None;
			}
			Check();
		}

		private static bool IsOfBridge(string workKey) {
			return WorkWords.IsBridge(workKey) || WorkWords.GetBridgeRole(workKey)!=BridgeRole.None;
		}

		///<summary>"Also mark #19 missing", ticked or unticked by a person.</summary>
		public void SetMarkMissingToo(int id,bool isMarkMissingToo) {
			ObservationItem item=Get(id);
			item.IsMarkMissingToo=isMarkMissingToo && item.CanMarkMissingToo;
			Check();
		}

		///<summary>Of a line of another day: entered with today's date after all, or with the day it was dictated.</summary>
		public void SetOfToday(int id,bool isOfToday) {
			ObservationItem item=Get(id);//no correction of what was heard: its doubts stay
			item.IsOfToday=isOfToday;
			item.MarksSeen=null;
			item.SaveError="";
			item.Marks&=~ObservationMark.SaveFailed;
			Check();
		}

		///<summary>Another kind of work, for one misheard.</summary>
		public void SetWork(int id,string workKey) {
			if(WorkWords.Find(workKey)==null) {
				throw new ArgumentException("Not a kind of work.",nameof(workKey));
			}
			ObservationItem item=Edit(id);
			item.WorkKey=workKey;
			item.CodeNum=0;
			item.CodeSource=WorkCodeSource.None;
			Check();
		}

		public void Remove(int id) {
			_listItems.Remove(Get(id));
			Check();
		}

		///<summary>Words not read, entered by hand or passed over.</summary>
		public void RemoveNotRead(WordsNotRead wordsNotRead) {
			_listNotRead.Remove(wordsNotRead);
		}

		public void ClearChangedAfterSaving() {
			_listChangedAfterSaving.Clear();
		}

		///<summary>Throw Away.</summary>
		public void Clear() {
			_listItems.Clear();
			_listNotRead.Clear();
			_listChangedAfterSaving.Clear();
			_hashSetIdsUnticked.Clear();
			ClearDrafts();
		}

		///<summary>The chart may have changed: another computer, or an entry by hand.</summary>
		public void SetChartFacts(ChartFacts chartFacts) {
			_chartFacts=chartFacts;
			Check();
		}

		///<summary>The practice's codes for the words were changed in Setup.</summary>
		public void SetConditionCodes(ConditionCodes conditionCodes) {
			_conditionCodes=conditionCodes;
			Check();
		}

		private ObservationItem Edit(int id) {
			ObservationItem item=Get(id);
			item.IsEdited=true;
			item.MarksSeen=null;
			item.SaveError="";
			item.Marks&=~(ObservationMark.CorrectedAfterEdit|ObservationMark.SaveFailed);
			return item;
		}
		#endregion By hand

		#region Saving
		internal bool IsSaved(int id) {
			return _hashSetIdsSaved.Contains(id);
		}

		internal DateTime DateToday {
			get {
				return _chartFacts.DateToday;
			}
		}

		///<summary>The day something dictated on dateSaid is entered with, when that is before today; null for today.</summary>
		internal DateTime? GetDateOther(DateTime? dateSaid,bool isOfToday) {
			return dateSaid!=null && !isOfToday && dateSaid.Value.Date<_chartFacts.DateToday.Date ? dateSaid.Value.Date : (DateTime?)null;
		}

		internal bool IsInNote(string text,DateTime? dateOther) {
			return _chartFacts.IsInNote(dateOther??_chartFacts.DateToday,text);
		}

		///<summary>item is as it was saved: the list may not have it any more, when it was removed under a prompt of its own saving.</summary>
		internal void SetSaved(ObservationItem item) {
			_hashSetIdsSaved.Add(item.Id);
			_dictSpokenSaved[item.Id]=item.Spoken.Copy();
			SetDraftSaved(item);
			_listItems.RemoveAll(x => x.Id==item.Id);
		}

		///<summary>Nothing to say of a line that was removed meanwhile.</summary>
		internal void SetSaveError(int id,string error) {
			ObservationItem? item=Find(id);
			if(item==null) {
				return;
			}
			item.SaveError=error;
			item.Marks|=ObservationMark.SaveFailed;
			item.MarksSeen=null;
			item.IsTicked=false;
		}
		#endregion Saving

		#region Checks
		///<summary>All of them again: an item's marks depend on the others.</summary>
		private void Check() {
			HashSet<string> hashSetMissing=new HashSet<string>(_listItems.Where(x => x.Kind==ConditionKind.MissingTooth).Select(x => x.ToothNum),StringComparer.Ordinal);
			hashSetMissing.UnionWith(_chartFacts.HashSetTeethMissing);
			foreach(ObservationItem item in _listItems) {
				item.CanMarkMissingToo=item.Kind==ConditionKind.ExistingWork && item.ToothNum!="" && WorkWords.Find(item.WorkKey)?.IsForMissingTooth==true && !hashSetMissing.Contains(item.ToothNum);
				item.IsMarkMissingToo&=item.CanMarkMissingToo;
			}
			hashSetMissing.UnionWith(_listItems.Where(x => x.IsMarkMissingToo).Select(x => x.ToothNum));
			for(int i=0;i<_listItems.Count;i++) {
				ObservationItem item=_listItems[i];
				ObservationMark marks=item.Marks&(ObservationMark.CorrectedAfterEdit|ObservationMark.SaveFailed);
				item.DateOther=item.Kind==ConditionKind.MissingTooth ? null : GetDateOther(item.DateSaid,item.IsOfToday);
				if(item.DateOther!=null) {
					marks|=ObservationMark.OtherDay;
				}
				if(item.IsAddedBefore) {
					marks|=ObservationMark.AddedBefore;
				}
				if(item.Draft!=null) {
					marks|=GetDraftMarks(item);
				}
				if(!item.IsEdited && item.Spoken.Doubts!=ConditionDoubt.None && item.Spoken.Doubts!=ConditionDoubt.PonticsNotSaid) {
					marks|=ObservationMark.HeardDoubtfully;
				}
				if(item.IsDraftedTreatment) {
					marks|=CheckTreatment(item,hashSetMissing,_listItems.Take(i));
				}
				else {
					marks|=CheckPlace(item,hashSetMissing);
					if(item.Kind!=ConditionKind.MissingTooth) {
						marks|=CheckCode(item,hashSetMissing.Contains(item.ToothNum));
					}
					if(item.Kind==ConditionKind.Finding && item.IsNoteOnly && IsInNote(ObservationSaver.GetNoteLine(item,Numbering),item.DateOther)) {
						marks|=ObservationMark.InNote;
					}
				}
				if(_listItems.Take(i).Any(x => IsSame(x,item))) {
					marks|=ObservationMark.Repeat;
				}
				if(IsOnChart(item)) {
					marks|=ObservationMark.AlreadyOnChart;
				}
				item.Marks=marks;
				if(item.MarksSeen!=null && (marks&~item.MarksSeen.Value)!=0) {
					item.MarksSeen=null;//Something new to look at.
				}
				if(item.MarksSeen==null) {
					item.IsTicked=marks==ObservationMark.None;
				}
				item.IsTicked&=item.CanSave && !item.IsUntickedByHand && !IsChargeToBeSeen(item);
			}
		}

		private ObservationMark CheckPlace(ObservationItem item,HashSet<string> hashSetMissing) {
			if(item.ToothNum=="") {
				return ObservationMark.None;
			}
			ObservationMark marks=ObservationMark.None;
			string toothNumPermanent=Tooth.IsPrimary(item.ToothNum) ? Tooth.PriToPerm(item.ToothNum) : item.ToothNum;
			if(_chartFacts.HashSetTeethPrimary.Contains(toothNumPermanent)!=Tooth.IsPrimary(item.ToothNum)) {
				marks|=ObservationMark.OtherDentition;
			}
			if(item.Kind==ConditionKind.MissingTooth) {
				return marks;
			}
			bool isForMissingTooth=WorkWords.Find(item.WorkKey)?.IsForMissingTooth==true;
			bool isMissing=hashSetMissing.Contains(item.ToothNum);
			if(isMissing && !isForMissingTooth && !WorkWords.IsBridge(item.WorkKey)) {
				marks|=ObservationMark.ToothMissing;
			}
			if(!isMissing && isForMissingTooth) {
				marks|=ObservationMark.ToothNotMissing;
			}
			string surfaces=FitSurfaces(item.Surfaces,item.ToothNum,out bool isFit);
			if(isFit) {
				item.Surfaces=surfaces;
			}
			else {
				marks|=ObservationMark.SurfacesDoNotFit;
			}
			return marks;
		}

		///<summary>In the order of the database, with B for a posterior and F for an anterior tooth's facial surface. isFit is false, and nothing is left out, when one cannot
		///be of this tooth.</summary>
		public static string FitSurfaces(string surfaces,string toothNum,out bool isFit) {
			bool isAnterior=Tooth.IsAnterior(toothNum);
			string letters=isAnterior ? surfaces.Replace('B','F') : surfaces.Replace('F','B');
			isFit=!letters.Any(x => "MOIDBFVL".IndexOf(x)<0 || x==(isAnterior ? 'O' : 'I'));
			return isFit ? new string("MOIDBFVL".Where(x => letters.IndexOf(x)>=0).ToArray()) : surfaces;
		}

		private ObservationMark CheckCode(ObservationItem item,bool isMissing) {
			if(WorkWords.IsBridge(item.WorkKey)) {
				item.CodeNum=0;
				item.CodeSource=WorkCodeSource.None;
				return ObservationMark.PonticsNotSaid;
			}
			string arch=item.Area.Length==1 ? item.Area : "";
			bool isFit=FitSurfaces(item.Surfaces,item.ToothNum,out bool isSurfacesFit)==item.Surfaces && isSurfacesFit;
			string surfaces=isFit || item.ToothNum=="" ? item.Surfaces : "";
			ObservationMark marks=ObservationMark.None;
			if(item.CodeSource!=WorkCodeSource.Picked) {
				WorkCode workCode=item.Kind==ConditionKind.Finding ? _conditionCodes.GetForFinding()
					: _conditionCodes.GetForWork(item.WorkKey,item.ToothNum,arch,surfaces,isMissing,_chartFacts.Age);
				item.CodeNum=workCode.CodeNum;
				item.CodeSource=workCode.Source;
				switch(workCode.Problem) {
					case WorkCodeProblem.NoCode:
						marks|=ObservationMark.NoCode;
						break;
					case WorkCodeProblem.SeveralCodes:
						marks|=ObservationMark.SeveralCodes;
						break;
					case WorkCodeProblem.MaterialNotSaid:
						marks|=ObservationMark.MaterialNotSaid;
						break;
					case WorkCodeProblem.SurfacesNotSaid:
						marks|=isSurfacesFit || item.Surfaces=="" ? ObservationMark.SurfacesNotSaid : ObservationMark.None;
						break;
				}
			}
			item.IsNoteOnly=item.Kind==ConditionKind.Finding && item.CodeNum==0;
			item.CodeNumRecommended=0;
			if(item.CodeNum==0) {
				return marks;
			}
			ProcedureCode? procedureCode=_conditionCodes.PracticeCodes.GetCode(item.CodeNum);
			if(procedureCode==null || !_conditionCodes.PracticeCodes.CanEnter(item.CodeNum) || !ConditionCodes.IsAreaFit(procedureCode.TreatArea,item.ToothNum,item.Area,item.Surfaces,
				GetToothRange(item)))
			{
				if(item.Kind==ConditionKind.Finding && item.CodeSource!=WorkCodeSource.Picked) {
					item.CodeNum=0;//The practice's one code does not take this place: the note's line says it.
					item.CodeSource=WorkCodeSource.None;
					item.IsNoteOnly=true;
					return marks;
				}
				return marks|ObservationMark.CodeDoesNotFit;
			}
			if(item.Kind==ConditionKind.ExistingWork) {
				BridgeRole bridgeRole=WorkWords.GetBridgeRole(item.WorkKey);
				bool willBeMissing=bridgeRole==BridgeRole.Pontic || (bridgeRole!=BridgeRole.Abutment && isMissing);
				long codeNumRecommended=_conditionCodes.GetRecommended(item.CodeNum,item.ToothNum,arch,surfaces,willBeMissing,_chartFacts.Age);
				if(codeNumRecommended!=item.CodeNum) {
					item.CodeNumRecommended=codeNumRecommended;
					marks|=ObservationMark.OtherCodeSuggested;
				}
			}
			return marks;
		}

		///<summary>What the item is entered as: the code and the place, and nothing else yet. As the Chart does, only what the code's treatment area has a use for.</summary>
		internal static Procedure CreateProcedure(ObservationItem item,ProcedureCode procedureCode) {
			if(item.IsDraftedTreatment) {
				return CreateTreatment(item,procedureCode);
			}
			Procedure procedure=new Procedure();
			procedure.CodeNum=item.CodeNum;
			procedure.ToothNum=item.ToothNum;
			procedure.Surf=GetSurf(item,procedureCode);
			procedure.ToothRange=procedureCode.TreatArea==TreatmentArea.ToothRange || procedureCode.AreaAlsoToothRange ? GetToothRange(item) : "";
			return procedure;
		}

		private static string GetSurf(ObservationItem item,ProcedureCode procedureCode) {
			switch(procedureCode.TreatArea) {
				case TreatmentArea.Surf:
					return item.Surfaces;
				case TreatmentArea.Quad:
				case TreatmentArea.Arch:
					return item.Area;
				default:
					return "";
			}
		}

		private static string GetToothRange(ObservationItem item) {
			return string.Join(",",item.Spoken.ListTeethReplaced);
		}

		private WorkFacts GetWorkFacts(ObservationItem item) {
			return new WorkFacts(item.WorkKey,item.ToothNum,item.Area.Length==1 ? item.Area : "",
				item.ToothNum=="" ? 0 : Tooth.SurfTidyForClaims(item.Surfaces,item.ToothNum).Length);
		}

		///<summary>The same thing of the same place. Two fillings of the same surfaces are the same place filled twice, whatever they are of.</summary>
		private static bool IsSame(ObservationItem item,ObservationItem itemOther) {
			if(item.IsDraftedTreatment || itemOther.IsDraftedTreatment) {
				return IsSameTreatment(item,itemOther);
			}
			if(item.Kind!=itemOther.Kind || item.ToothNum!=itemOther.ToothNum || item.Area!=itemOther.Area || item.Surfaces!=itemOther.Surfaces) {
				return false;
			}
			return item.WorkKey==itemOther.WorkKey || (item.Surfaces!="" && WorkWords.Find(item.WorkKey)?.Area==WorkArea.Surfaces && WorkWords.Find(itemOther.WorkKey)?.Area==WorkArea.Surfaces);
		}

		private bool IsOnChart(ObservationItem item) {
			if(item.Kind==ConditionKind.MissingTooth) {
				return _chartFacts.HashSetTeethMissing.Contains(item.ToothNum);
			}
			ProcedureCode? procedureCode=_conditionCodes.PracticeCodes.GetCode(item.CodeNum);
			if(procedureCode==null) {
				return false;
			}
			if(item.IsDraftedTreatment) {
				return IsTreatmentOnChart(item,procedureCode,_chartFacts);
			}
			string surfaces=GetSurf(item,procedureCode);
			return _chartFacts.ListProcedures.Exists(x => x.CodeNum==item.CodeNum && (x.ToothNum??"")==item.ToothNum && AreSameLetters(x.Surf??"",surfaces)
				&& (x.ProcStatus==ProcStat.Cn)==(item.Kind==ConditionKind.Finding));
		}

		private static bool AreSameLetters(string surfaces,string surfacesOther) {
			return new HashSet<char>(surfaces).SetEquals(surfacesOther);
		}
		#endregion Checks

		///<summary>What each mark of an item says, in the order to show them.</summary>
		public List<string> GetMarkTexts(ObservationItem item,ToothNumberingNomenclature numbering) {
			if(item.Draft!=null) {
				return GetDraftMarkTexts(item,numbering);
			}
			return GetSpokenMarkTexts(item,numbering);
		}

		private List<string> GetSpokenMarkTexts(ObservationItem item,ToothNumberingNomenclature numbering) {
			string tooth=Tooth.Display(item.ToothNum,numbering);
			string work=WorkWords.Find(item.WorkKey)?.Name??"";
			List<(ObservationMark Mark,string Text)> listTexts=new List<(ObservationMark,string)> {
				(ObservationMark.SaveFailed,item.SaveError),
				(ObservationMark.CorrectedAfterEdit,Lans.g("Dictation","Corrected by voice after it was changed here: check")),
				(ObservationMark.MaterialNotSaid,Lans.g("Dictation","The bridge's material was not said")),
				(ObservationMark.NoCode,Lans.g("Dictation","No code for")+" '"+work+"'"),
				(ObservationMark.SeveralCodes,Lans.g("Dictation","The practice's Auto Codes and buttons give several codes for")+" '"+work+"'"),
				(ObservationMark.PonticsNotSaid,Lans.g("Dictation","Which teeth are the pontics?")),
				(ObservationMark.SurfacesNotSaid,Lans.g("Dictation","The surfaces were not said")),
				(ObservationMark.SurfacesDoNotFit,Lans.g("Dictation","These surfaces are not of tooth")+" "+tooth),
				(ObservationMark.CodeDoesNotFit,Lans.g("Dictation","The code does not take what was said")),
				(ObservationMark.OtherCodeSuggested,Lans.g("Dictation","The Auto Codes suggest")+" "+(_conditionCodes.PracticeCodes.GetCode(item.CodeNumRecommended)?.ProcCode??"")),
				(ObservationMark.ToothMissing,Lans.g("Dictation","Missing tooth")+": "+tooth),
				(ObservationMark.ToothNotMissing,Lans.g("Dictation","Not marked missing")+": "+tooth),
				(ObservationMark.OtherDentition,Tooth.IsPrimary(item.ToothNum) ? Lans.g("Dictation","The chart shows the permanent tooth in the place of")+" "+tooth
					: Lans.g("Dictation","The chart shows the primary tooth in the place of")+" "+tooth),
				(ObservationMark.AlreadyOnChart,Lans.g("Dictation","The chart has this already")),
				(ObservationMark.InNote,TextInNote),
				(ObservationMark.Repeat,Lans.g("Dictation","Said before in this list")),
				(ObservationMark.OtherDay,GetOtherDayText(item)),
				(ObservationMark.AddedBefore,TextAddedBefore),
			};
			List<string> listResult=listTexts.FindAll(x => (item.Marks&x.Mark)!=0).ConvertAll(x => x.Text);
			if((item.Marks&ObservationMark.HeardDoubtfully)!=0) {
				listResult.AddRange(GetDoubtTexts(item.Spoken.Doubts));
			}
			return listResult;
		}

		internal static string TextInNote {
			get {
				return Lans.g("Dictation","The visit's note has this already");
			}
		}

		internal static string TextAddedBefore {
			get {
				return Lans.g("Dictation","Some of this dictation was added before: check that this is not on the chart already");
			}
		}

		private static string GetOtherDayText(ObservationItem item) {
			return item.DateOther==null ? "" : Lans.g("Dictation","Dictated on")+" "+item.DateOther.Value.ToShortDateString()+": "+Lans.g("Dictation","it is entered with that day");
		}

		private static List<string> GetDoubtTexts(ConditionDoubt doubts) {
			List<(ConditionDoubt Doubt,string Text)> listTexts=new List<(ConditionDoubt,string)> {
				(ConditionDoubt.ToothMisheard,Lans.g("Dictation","The tooth may have been heard wrongly")),
				(ConditionDoubt.MayBeCount,Lans.g("Dictation","A tooth, or how many?")),
				(ConditionDoubt.NumberCut,Lans.g("Dictation","The tooth's number may have been cut in two")),
				(ConditionDoubt.AfterLostPhrase,Lans.g("Dictation","Something said before this was not caught")),
				(ConditionDoubt.AfterWordsNotRead,Lans.g("Dictation","Something said right before this was not understood")),
				(ConditionDoubt.MayBelongToNext,Lans.g("Dictation","What was said beside it may change what is of which tooth")),
				(ConditionDoubt.MayBePlanned,Lans.g("Dictation","Existing, or planned?")),
				(ConditionDoubt.TakenForList,Lans.g("Dictation","Taken for one more of the teeth said before it")),
				(ConditionDoubt.CorrectionNotRead,Lans.g("Dictation","A correction said after this was not understood")),
			};
			return listTexts.FindAll(x => (doubts&x.Doubt)!=0).ConvertAll(x => x.Text);
		}
	}
}

// Dictated treatment in the list of what was said (SCRIBE-4; docs/specs/scribing.md, 7.1; docs/specs/scribe-structured-entry.md, section 6): the items of a draft beside the
// observations, with the program's checks. A completed procedure is a charge and a claim: an item said to be done completes only a planned procedure of this patient that it
// matches, or that a person picked; one that matches none is existing work, never a billed procedure. What fails a check is marked, never dropped, and not ticked. Once it was a
// question which planned procedure was meant, only a person answers it; and a completed line ticks itself only when its own words say plainly that this was done.
// What was said is patient data: never in a log or an exception.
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
	///<summary>What a person said a "completed" item is.</summary>
	internal enum CompletedChoice {
		None,
		///<summary>The planned procedure ObservationItem.ProcNumChosen.</summary>
		Planned,
		///<summary>Existing work.</summary>
		Existing,
		///<summary>The planned procedure that was picked is not planned any more: another that matches is asked about, never taken in its place.</summary>
		Lost,
	}

	public sealed partial class ObservationItem {
		///<summary>As it was drafted, with its quotes; null for what was read by the program's own readers. An item split by teeth has its draft in each.</summary>
		public TreatmentDraftItem? Draft { get; internal set; }
		///<summary>Of a code of a tooth range, or of a quadrant or arch that takes teeth too: as the database has them. Before a code is chosen, the teeth said when they are several.</summary>
		public IReadOnlyList<string> ListTeeth { get; internal set; }=Array.Empty<string>();
		public int Units { get; internal set; }=1;
		public long PriorityDefNum { get; internal set; }
		public long PrognosisDefNum { get; internal set; }
		///<summary>What the draft asks, until it is settled: "Porcelain or zirconia?"</summary>
		public string Question { get; internal set; }="";
		public TreatmentDraftFault Faults { get; internal set; }
		///<summary>The draft's own choice of a code, 0 for none. CodeNum is the one used.</summary>
		public long CodeNumDrafted { get; internal set; }
		///<summary>The planned procedure an item said to be done sets complete, 0 for none.</summary>
		public long ProcNumPlanned { get; internal set; }
		///<summary>That procedure as the chart had it.</summary>
		public Procedure? ProcedurePlanned { get; internal set; }
		///<summary>The patient's planned procedures to choose from (SetPlanned), for the marks SeveralPlanned, OtherPlanned and NotPlanned.</summary>
		public IReadOnlyList<Procedure> ListCandidates { get; internal set; }=Array.Empty<Procedure>();
		///<summary>With WordsToCheck: what the words of a completed line do not say, or say otherwise, as sentences for staff.</summary>
		public IReadOnlyList<string> ListDoubts { get; internal set; }=Array.Empty<string>();
		///<summary>What its words name.</summary>
		internal TreatmentSaid? Said;

		///<summary>The teeth and the area as said, or as changed by hand; ToothNum, ListTeeth and Area are these as the code takes them.</summary>
		internal IReadOnlyList<string> TeethSaid=Array.Empty<string>();
		internal string AreaSaid="";
		internal bool IsOfRange;
		///<summary>The code's treatment area has all it needs.</summary>
		internal bool IsPlaceFit;
		internal CompletedChoice Choice;
		internal long ProcNumChosen;
		///<summary>The planned procedure the dictation was started from.</summary>
		internal long ProcNumStarted;
		internal bool IsUntickedByHand;
		///<summary>ProcNumPlanned when it was ticked or unticked by hand.</summary>
		internal long ProcNumSeen;
		///<summary>The planned procedure it was matched with first, 0 for none yet: another one later is a question.</summary>
		internal long ProcNumMatched;
		///<summary>Which planned procedure it was has been a question: from then on only a person answers it.</summary>
		internal bool IsWhichAsked;
		///<summary>The fee of ProcNumPlanned as it was shown first, or when it was ticked.</summary>
		internal (long ProcNum,double Fee)? FeeSeen;
		///<summary>A person said it: what the words say of it does not matter any more.</summary>
		internal bool IsKindByHand;
		internal bool IsPlaceByHand;
		internal bool IsSurfacesByHand;

		///<summary>Of a draft, and treatment or existing work: with a code. A finding and a missing tooth of a draft are as the readers'.</summary>
		public bool IsDraftedTreatment {
			get {
				return Draft!=null && (Kind==ConditionKind.PlannedTreatment || Kind==ConditionKind.CompletedTreatment || Kind==ConditionKind.ExistingWork);
			}
		}

		///<summary>Add to Chart sets a planned procedure complete: a charge.</summary>
		public bool IsSetComplete {
			get {
				return Kind==ConditionKind.CompletedTreatment && ProcNumPlanned!=0;
			}
		}

		///<summary>The order of saving: missing teeth, existing work, findings, planned treatment, and completed treatment last.</summary>
		internal int SaveStep {
			get {
				switch(Kind) {
					case ConditionKind.MissingTooth: return 0;
					case ConditionKind.ExistingWork: return 1;
					case ConditionKind.Finding: return 2;
					case ConditionKind.PlannedTreatment: return 3;
					default: return IsSetComplete ? 4 : 1;
				}
			}
		}

		private bool CanSaveDraft() {
			if((Faults&TreatmentDraftFault.Kind)!=0) {
				return false;
			}
			switch(Kind) {
				case ConditionKind.MissingTooth:
					return ToothNum!="";
				case ConditionKind.Finding:
					return true;
				case ConditionKind.CompletedTreatment:
					if(IsSetComplete) {
						return true;
					}
					if((Marks&(ObservationMark.SeveralPlanned|ObservationMark.OtherPlanned))!=0) {
						return false;
					}
					break;
			}
			return CodeNum!=0 && IsPlaceFit && (Marks&(ObservationMark.CodeDoesNotFit|ObservationMark.SurfacesDoNotFit))==0;
		}

		///<summary>For a code not known yet, and for a finding or a missing tooth. Nothing for an item that is not of a draft.</summary>
		internal void SetDraftPlace(IReadOnlyList<string> listTeeth,string area) {
			if(Draft==null) {
				return;
			}
			TeethSaid=listTeeth;
			AreaSaid=area;
			ToothNum=listTeeth.Count==1 ? listTeeth[0] : "";
			ListTeeth=listTeeth.Count>1 ? listTeeth : Array.Empty<string>();
			Area=!IsDraftedTreatment && area.Length==1 && char.IsAsciiDigit(area[0]) ? "" : area;//a finding of a sextant has it in its words only
			IsOfRange=false;
			Faults&=~(TreatmentDraftFault.Tooth|TreatmentDraftFault.Area|TreatmentDraftFault.OtherTooth|TreatmentDraftFault.OtherArea|TreatmentDraftFault.Jaw);
			ClearChoice();
		}

		///<summary>What was done, or where, was corrected by a person: a planned procedure is looked for anew.</summary>
		internal void ForgetPlanned() {
			IsWhichAsked=false;
			ProcNumMatched=0;
		}

		internal void SetPlaceByHand() {
			IsPlaceByHand=true;
			ForgetPlanned();
		}

		internal void ClearChoice() {
			Choice=CompletedChoice.None;
			ProcNumChosen=0;
		}
	}

	public sealed partial class ChartFacts {
		///<summary>Treatment planned, in the active treatment plan (TP) and in others (TPi).</summary>
		public List<Procedure> ListProceduresPlanned { get; }=new List<Procedure>();
		///<summary>Teeth with a planned extraction in the active plan.</summary>
		public HashSet<string> HashSetTeethToExtract { get; }=new HashSet<string>(StringComparer.Ordinal);
		public List<Appointment> ListAppointments { get; internal set; }=new List<Appointment>();
		///<summary>For tests.</summary>
		public DateTime DateToday { get; internal set; }=DateTime.Today;

		private void SetPlanned(IEnumerable<Procedure>? procedures,Func<long,bool> funcIsExtraction) {
			ListProceduresPlanned.AddRange((procedures??Enumerable.Empty<Procedure>()).Where(x => x.ProcStatus==ProcStat.TP || x.ProcStatus==ProcStat.TPi));
			HashSetTeethToExtract.UnionWith(ListProceduresPlanned.Where(x => x.ProcStatus==ProcStat.TP && !string.IsNullOrEmpty(x.ToothNum) && funcIsExtraction(x.CodeNum))
				.Select(x => x.ToothNum));
		}
	}

	public sealed partial class ObservationItems {
		///<summary>Ids of drafted items: after any the readers give in a session. Each drafted item has a run of them, for its teeth.</summary>
		private const int ID_DRAFT_FIRST=1<<24;
		private const int ID_DRAFT_STEP=64;
		private int _idDraftNext=ID_DRAFT_FIRST;
		///<summary>Dictations in the list, and those of which something is on the chart.</summary>
		private readonly HashSet<long> _hashSetJobNums=new HashSet<long>();
		private readonly HashSet<long> _hashSetJobNumsSaved=new HashSet<long>();
		private readonly List<string> _listDraftQuestions=new List<string>();
		private readonly List<DictationDraftText> _listDraftNotes=new List<DictationDraftText>();
		///<summary>ObservationSaver is at work: a second press does nothing.</summary>
		internal bool IsSaving;

		///<summary>What the drafts ask of the whole, to be shown beside the list; nothing waits for them.</summary>
		public IReadOnlyList<string> ListDraftQuestions {
			get {
				return _listDraftQuestions;
			}
		}

		///<summary>The notes of the drafts (TreatmentDraft.Note), for the visit's note.</summary>
		public IReadOnlyList<DictationDraftText> ListDraftNotes {
			get {
				return _listDraftNotes;
			}
		}

		///<summary>Puts the items of a draft at the end of the list. jobNum is the dictation's; false, and nothing changes, when it is in the list already. procNumStarted: the planned
		///procedure the dictation was started from, which decides between planned procedures that match equally. dateSaid: the day it was dictated, null for today. isAddedBefore:
		///some of this dictation was added to the chart before, so that each line waits for a person; the list knows it by itself of what it saved.</summary>
		public bool AddDraft(TreatmentDraft treatmentDraft,long jobNum,long procNumStarted=0,DateTime? dateSaid=null,bool isAddedBefore=false) {
			if(!_hashSetJobNums.Add(jobNum)) {
				return false;
			}
			isAddedBefore|=_hashSetJobNumsSaved.Contains(jobNum);
			int statementNum=0;
			foreach(TreatmentDraftItem draftItem in treatmentDraft.Items) {
				statementNum++;
				ConditionKind kind=draftItem.Kind;
				ConditionDoubt doubts=ConditionDoubt.None;
				if(kind==ConditionKind.ExistingWork && draftItem.CodeNum==0 && IsSaidMissing(draftItem,treatmentDraft.Numbering,out doubts)) {
					kind=ConditionKind.MissingTooth;
				}
				if(_listItems.Count>0) {
					_idDraftNext=Math.Max(_idDraftNext,_listItems.Max(x => x.Id)+1);
				}
				ObservationItem item=new ObservationItem { Id=_idDraftNext,JobNum=jobNum,Draft=draftItem,Kind=kind,Surfaces=draftItem.Surfaces,IsDoneHere=draftItem.IsDoneHere,
					CodeNum=draftItem.CodeNum,CodeNumDrafted=draftItem.CodeNum,CodeSource=WorkCodeSource.Draft,Units=draftItem.Units,PriorityDefNum=draftItem.PriorityDefNum,
					PrognosisDefNum=draftItem.PrognosisDefNum,Question=kind==ConditionKind.MissingTooth ? "" : draftItem.Question,ProcNumStarted=procNumStarted,DateSaid=dateSaid,
					IsAddedBefore=isAddedBefore,Said=TreatmentSaid.Read(draftItem.WordsQuoted,treatmentDraft.Numbering) };
				_idDraftNext+=ID_DRAFT_STEP;
				item.SetDraftPlace(draftItem.ListTeeth,draftItem.Area);
				item.Faults=draftItem.Faults;
				item.IsOfRange=draftItem.IsRange;
				item.IsDoneHere|=kind==ConditionKind.CompletedTreatment;//the speaker did the work (owner-questions.md, 2026-12-22)
				if(kind==ConditionKind.MissingTooth || kind==ConditionKind.Finding) {
					item.CodeNum=0;//a finding's is the practice's own code for one (ConditionCodes.GetForFinding)
					item.CodeSource=WorkCodeSource.None;
				}
				item.Spoken=new SpokenCondition { Id=item.Id,StatementNum=statementNum,Kind=kind,ToothNum=item.ToothNum,Area=item.Area,Surfaces=item.Surfaces,
					IsDoneHere=draftItem.IsDoneHere,Doubts=doubts,Words=draftItem.Words!="" || kind!=ConditionKind.Finding ? draftItem.Words : draftItem.WordsQuoted };
				_listItems.Add(item);
				SplitTeeth(item);
			}
			_listItems.Sort((x,y) => x.Id.CompareTo(y.Id));
			_listDraftQuestions.AddRange(treatmentDraft.Questions);
			if(treatmentDraft.Note!=null) {
				_listDraftNotes.Add(treatmentDraft.Note);
			}
			Check();
			return true;
		}

		///<summary>The draft has no kind for a missing tooth: it comes as existing work without a code. It is one when the program's own reader reads the dictation's words so, of
		///these teeth, and nothing else in them.</summary>
		private static bool IsSaidMissing(TreatmentDraftItem draftItem,ToothNumberingNomenclature numbering,out ConditionDoubt doubts) {
			doubts=ConditionDoubt.None;
			if(draftItem.ListTeeth.Count==0 || draftItem.WordsQuoted=="") {
				return false;
			}
			ConditionReading reading=new ConditionsReader(numbering).ReadTranscript(draftItem.WordsQuoted);
			List<SpokenCondition> listMissing=reading.Added.Where(x => x.Kind==ConditionKind.MissingTooth).ToList();
			foreach(SpokenCondition spokenCondition in listMissing) {
				doubts|=spokenCondition.Doubts;
			}
			return reading.NotRead.Count==0 && listMissing.Count==reading.Added.Count && draftItem.ListTeeth.All(x => listMissing.Exists(y => y.ToothNum==x));
		}

		///<summary>A code of a tooth or its surfaces, a finding and a missing tooth are of one tooth: several teeth are a line each, as the Chart enters them.</summary>
		private void SplitTeeth(ObservationItem item) {
			if(item.Draft==null || item.TeethSaid.Count<2) {
				return;
			}
			TreatmentArea? treatArea=_conditionCodes.PracticeCodes.GetCode(item.CodeNum)?.TreatArea;
			if(item.IsDraftedTreatment && treatArea!=TreatmentArea.Tooth && treatArea!=TreatmentArea.Surf) {
				return;
			}
			List<string> listTeeth=item.TeethSaid.ToList();
			bool isOfRange=item.IsOfRange;
			int index=_listItems.IndexOf(item);
			int id=item.Id;
			for(int i=1;i<listTeeth.Count;i++) {
				do {
					id++;
				} while(Find(id)!=null || _hashSetIdsSaved.Contains(id));
				ObservationItem itemOther=item.Copy();
				itemOther.Id=id;
				itemOther.Spoken=item.Spoken.Copy();
				itemOther.Spoken.Id=id;
				TakeTooth(itemOther,listTeeth[i]);
				_listItems.Insert(index+i,itemOther);
			}
			TakeTooth(item,listTeeth[0]);
			void TakeTooth(ObservationItem itemOfTooth,string toothNum) {
				TreatmentDraftFault faults=itemOfTooth.Faults;
				itemOfTooth.SetDraftPlace(new[] { toothNum },itemOfTooth.AreaSaid);
				itemOfTooth.Faults=faults;
				itemOfTooth.IsOfRange=isOfRange;
				itemOfTooth.Spoken.ToothNum=toothNum;
			}
		}

		///<summary>None of these dictations is in the list any more; one that comes again all the same is taken in, as one of which something is on the chart.</summary>
		internal void ForgetJobs() {
			_hashSetJobNums.Clear();
		}

		private void ClearDrafts() {
			_hashSetJobNums.Clear();//thrown away: the same dictation can be drafted again, unless some of it is on the chart
			_listDraftQuestions.Clear();
			_listDraftNotes.Clear();
		}

		private void SetDraftSaved(ObservationItem item) {
			if(item.JobNum!=0) {
				_hashSetJobNumsSaved.Add(item.JobNum);
			}
		}

		///<summary>Something of this dictation was added to the chart from this list.</summary>
		internal bool IsJobSaved(long jobNum) {
			return jobNum!=0 && _hashSetJobNumsSaved.Contains(jobNum);
		}

		#region By hand
		private ObservationItem EditDraft(int id) {
			if(Get(id).Draft==null) {
				throw new ArgumentException("Not an item of a draft.",nameof(id));
			}
			return Edit(id);
		}

		///<summary>A code was picked: it answers the draft's question.</summary>
		private void SettleDraftCode(ObservationItem item) {
			if(item.Draft==null) {
				return;
			}
			item.Question="";
			item.Faults&=~TreatmentDraftFault.Code;
			item.ClearChoice();
			item.ForgetPlanned();
			SplitTeeth(item);
		}

		///<summary>Treatment planned, treatment done, existing work, a finding or a missing tooth.</summary>
		public void SetKind(int id,ConditionKind conditionKind) {
			ObservationItem item=EditDraft(id);
			if((item.Kind==ConditionKind.CompletedTreatment)!=(conditionKind==ConditionKind.CompletedTreatment)) {
				item.IsDoneHere=conditionKind==ConditionKind.CompletedTreatment || item.Draft!.IsDoneHere;
			}
			item.Kind=conditionKind;
			item.IsKindByHand=true;
			item.Faults&=~TreatmentDraftFault.Kind;
			item.ClearChoice();
			item.ForgetPlanned();
			if(!item.IsDraftedTreatment) {
				item.CodeNum=0;
				item.CodeSource=WorkCodeSource.None;
				bool isOfRange=item.IsOfRange;
				item.SetDraftPlace(item.TeethSaid,item.AreaSaid);
				item.IsOfRange=isOfRange;
			}
			else if(item.CodeSource!=WorkCodeSource.Picked) {
				item.CodeNum=item.CodeNumDrafted;
				item.CodeSource=WorkCodeSource.Draft;
			}
			SplitTeeth(item);
			Check();
		}

		///<summary>The teeth of a tooth range, picked by hand (as the database has them). For a code of one tooth it becomes a line each.</summary>
		public void SetTeeth(int id,IReadOnlyList<string> listTeeth) {
			if(listTeeth.Count==0 || listTeeth.Any(x => !Tooth.IsValidDB(x))) {
				throw new ArgumentException("Not teeth.",nameof(listTeeth));
			}
			ObservationItem item=EditDraft(id);
			item.SetDraftPlace(listTeeth.Distinct(StringComparer.Ordinal).ToList(),"");
			item.SetPlaceByHand();
			SplitTeeth(item);
			Check();
		}

		///<summary>UR UL LL LR, 1 to 6 for a sextant, or U L. The teeth said stay when the code takes both.</summary>
		public void SetArea(int id,string area) {
			if(!new[] { "UR","UL","LL","LR","1","2","3","4","5","6","U","L" }.Contains(area,StringComparer.Ordinal)) {
				throw new ArgumentException("Not an area.",nameof(area));
			}
			ObservationItem item=EditDraft(id);
			bool isTakingTeeth=_conditionCodes.PracticeCodes.GetCode(item.CodeNum)?.AreaAlsoToothRange==true && item.TeethSaid.All(x => IsInArea(x,area));
			item.SetDraftPlace(isTakingTeeth ? item.TeethSaid : Array.Empty<string>(),area);
			item.SetPlaceByHand();
			Check();
		}

		///<summary>0 for none.</summary>
		public void SetPriority(int id,long defNum) {
			ObservationItem item=EditDraft(id);
			item.PriorityDefNum=defNum;
			item.Faults&=~TreatmentDraftFault.Priority;
			Check();
		}

		///<summary>0 for none.</summary>
		public void SetPrognosis(int id,long defNum) {
			ObservationItem item=EditDraft(id);
			item.PrognosisDefNum=defNum;
			item.Faults&=~TreatmentDraftFault.Prognosis;
			Check();
		}

		public void SetUnits(int id,int units) {
			if(units<1 || units>DictationDraftReader.MaxUnits) {
				throw new ArgumentOutOfRangeException(nameof(units));
			}
			ObservationItem item=EditDraft(id);
			item.Units=units;
			item.Faults&=~TreatmentDraftFault.Units;
			Check();
		}

		///<summary>This planned procedure of the patient is what was done. One of another code or other surfaces than were said is set complete as it is planned, and stays marked
		///until it is ticked.</summary>
		public void SetPlanned(int id,long procNum) {
			if(!_chartFacts.ListProceduresPlanned.Exists(x => x.ProcNum==procNum)) {
				throw new ArgumentException("Not a planned procedure of the patient.",nameof(procNum));
			}
			if(Get(id).Kind!=ConditionKind.CompletedTreatment) {
				throw new ArgumentException("Not said to be done.",nameof(id));
			}
			ObservationItem item=EditDraft(id);
			item.Question="";
			item.Choice=CompletedChoice.Planned;
			item.ProcNumChosen=procNum;
			Check();
		}

		///<summary>None of the planned procedures is what was done: it is recorded as existing work, never billed.</summary>
		public void SetNotPlanned(int id) {
			if(Get(id).Kind!=ConditionKind.CompletedTreatment) {
				throw new ArgumentException("Not said to be done.",nameof(id));
			}
			ObservationItem item=EditDraft(id);
			item.Choice=CompletedChoice.Existing;
			item.ProcNumChosen=0;
			Check();
		}
		#endregion By hand

		#region Checks
		private static ObservationMark GetDraftMarks(ObservationItem item) {
			ObservationMark marks=ObservationMark.None;
			if(!item.Draft!.IsVerified) {
				marks|=ObservationMark.NotFoundInDictation;
			}
			if(item.Question!="") {
				marks|=ObservationMark.Question;
			}
			if(item.Faults!=TreatmentDraftFault.None) {
				marks|=ObservationMark.DraftNotValid;
			}
			if(item.IsOfRange && item.TeethSaid.Count==1) {
				marks|=ObservationMark.TeethOfRange;
			}
			return marks;
		}

		///<summary>The checks of docs/specs/scribing.md, 7.1, of treatment and existing work. enumerableEarlier: the items before it in the list.</summary>
		private ObservationMark CheckTreatment(ObservationItem item,HashSet<string> hashSetMissing,IEnumerable<ObservationItem> enumerableEarlier) {
			if(item.CodeSource==WorkCodeSource.Draft) {
				item.CodeNum=item.CodeNumDrafted;//decided again: the tooth or the surfaces may have been changed
			}
			ObservationMark marks=CheckPlaceAndCode(item,hashSetMissing);
			item.ProcNumPlanned=0;
			item.ProcedurePlanned=null;
			item.ListCandidates=Array.Empty<Procedure>();
			item.ListDoubts=Array.Empty<string>();
			if(item.Kind==ConditionKind.CompletedTreatment) {
				marks|=FindPlanned(item,enumerableEarlier);
				if(item.IsSetComplete) {
					//It is completed as it is planned: what does not fit in the code and the place as they were said does not matter.
					marks&=~(ObservationMark.NoCode|ObservationMark.CodeDoesNotFit|ObservationMark.SurfacesNotSaid|ObservationMark.SurfacesDoNotFit|ObservationMark.PlaceNotKept
						|ObservationMark.ToothMissing|ObservationMark.ToothNotMissing|ObservationMark.AutoCodesGiveNone|ObservationMark.OtherCodeSuggested|ObservationMark.UnitsSaid);
					return marks|ComparePlanned(item);
				}
			}
			ProcedureCode? procedureCode=_conditionCodes.PracticeCodes.GetCode(item.CodeNum);
			if(item.Kind==ConditionKind.PlannedTreatment && procedureCode!=null && item.IsPlaceFit
				&& _chartFacts.ListProceduresPlanned.Exists(x => x.CodeNum==item.CodeNum && IsOfPlace(x,item,procedureCode)))
			{
				marks|=ObservationMark.AlreadyPlanned;
			}
			return marks;
		}

		private ObservationMark CheckPlaceAndCode(ObservationItem item,HashSet<string> hashSetMissing) {
			ObservationMark marks=ObservationMark.None;
			ProcedureCode? procedureCode=_conditionCodes.PracticeCodes.GetCode(item.CodeNum);
			bool isKept=SetPlace(item,procedureCode);
			if(item.ToothNum!="") {
				string surfaces=FitSurfaces(item.Surfaces,item.ToothNum,out bool isFit);
				if(isFit) {
					item.Surfaces=surfaces;
				}
				else {
					marks|=ObservationMark.SurfacesDoNotFit;
				}
			}
			bool isMissing=item.ToothNum!="" && hashSetMissing.Contains(item.ToothNum);
			bool willBeMissing=isMissing || (item.ToothNum!="" && (_chartFacts.HashSetTeethToExtract.Contains(item.ToothNum)
				|| _listItems.Exists(x => x!=item && x.IsDraftedTreatment && x.ToothNum==item.ToothNum && GetPaintType(x.CodeNum)==ToothPaintingType.Extraction)));
			item.CodeNumRecommended=0;
			if(procedureCode==null) {
				item.CodeNum=0;
				return marks|ObservationMark.NoCode|CheckTeeth(item,null,isMissing,willBeMissing);
			}
			if(item.IsPlaceFit && (marks&ObservationMark.SurfacesDoNotFit)==0) {
				AutoCodeAnswer autoCodeAnswer=_conditionCodes.Decide(item.CodeNum,item.ToothNum,GetArch(item,procedureCode),item.Surfaces,willBeMissing,_chartFacts.Age,
					out long codeNumDecided);
				if(autoCodeAnswer==AutoCodeAnswer.None) {
					marks|=ObservationMark.AutoCodesGiveNone;
				}
				else if(autoCodeAnswer==AutoCodeAnswer.Other && item.CodeSource==WorkCodeSource.Picked) {
					item.CodeNumRecommended=codeNumDecided;
					marks|=ObservationMark.OtherCodeSuggested;
				}
				else if(autoCodeAnswer==AutoCodeAnswer.Other) {
					item.CodeNum=codeNumDecided;
					marks|=ObservationMark.CodeByAutoCodes;
					procedureCode=_conditionCodes.PracticeCodes.GetCode(codeNumDecided)!;
					isKept=SetPlace(item,procedureCode);
				}
			}
			if(!item.IsPlaceFit) {
				marks|=procedureCode.TreatArea==TreatmentArea.Surf && item.ToothNum!="" && item.Surfaces=="" ? ObservationMark.SurfacesNotSaid : ObservationMark.CodeDoesNotFit;
			}
			else if(!isKept) {
				marks|=ObservationMark.PlaceNotKept;
			}
			if(!_conditionCodes.PracticeCodes.CanEnter(item.CodeNum)) {
				marks|=ObservationMark.CodeDoesNotFit;
			}
			if(item.Units!=1) {
				marks|=ObservationMark.UnitsSaid;
			}
			return marks|CheckTeeth(item,procedureCode,isMissing,willBeMissing);
		}

		private ObservationMark CheckTeeth(ObservationItem item,ProcedureCode? procedureCode,bool isMissing,bool willBeMissing) {
			ObservationMark marks=ObservationMark.None;
			if(item.TeethSaid.Any(x => _chartFacts.HashSetTeethPrimary.Contains(Tooth.IsPrimary(x) ? Tooth.PriToPerm(x) : x)!=Tooth.IsPrimary(x))) {
				marks|=ObservationMark.OtherDentition;
			}
			if(item.ToothNum=="" || procedureCode==null) {
				return marks;
			}
			bool isForMissing=_conditionCodes.IsForMissingTooth(procedureCode);
			bool canBeMissing=isForMissing || procedureCode.PaintType==ToothPaintingType.BridgeDark || procedureCode.PaintType==ToothPaintingType.BridgeLight
				|| procedureCode.PaintType==ToothPaintingType.SpaceMaintainer || HasImplant(item);
			if(isMissing && !canBeMissing) {
				marks|=ObservationMark.ToothMissing;
			}
			if(!willBeMissing && isForMissing) {
				marks|=ObservationMark.ToothNotMissing;
			}
			return marks;
		}

		///<summary>Of the tooth, on the chart, planned, or in this list: its crown is on a missing tooth.</summary>
		private bool HasImplant(ObservationItem item) {
			return _chartFacts.ListProcedures.Concat(_chartFacts.ListProceduresPlanned).Any(x => x.ToothNum==item.ToothNum && GetPaintType(x.CodeNum)==ToothPaintingType.Implant)
				|| _listItems.Exists(x => x!=item && x.ToothNum==item.ToothNum && GetPaintType(x.CodeNum)==ToothPaintingType.Implant);
		}

		private ToothPaintingType GetPaintType(long codeNum) {
			return _conditionCodes.PracticeCodes.GetCode(codeNum)?.PaintType??ToothPaintingType.None;
		}

		///<summary>The tooth, the teeth and the area as the code takes them, as the Chart enters them with those teeth selected: the quadrant of its teeth when only they were said.
		///False when something said has no place in it.</summary>
		private static bool SetPlace(ObservationItem item,ProcedureCode? procedureCode) {
			item.ToothNum=item.TeethSaid.Count==1 ? item.TeethSaid[0] : "";
			item.ListTeeth=item.TeethSaid.Count>1 ? item.TeethSaid : Array.Empty<string>();
			item.Area=item.AreaSaid;
			item.IsPlaceFit=false;
			if(procedureCode==null) {
				return true;
			}
			List<string> listTeeth=item.TeethSaid.ToList();
			bool isAreaOfTeeth=item.AreaSaid=="" || listTeeth.TrueForAll(x => IsInArea(x,item.AreaSaid));
			switch(procedureCode.TreatArea) {
				case TreatmentArea.Surf:
					item.Area="";
					item.IsPlaceFit=item.ToothNum!="" && item.Surfaces!="";
					return isAreaOfTeeth;
				case TreatmentArea.Tooth:
					item.Area="";
					item.IsPlaceFit=item.ToothNum!="";
					return isAreaOfTeeth && item.Surfaces=="";
				case TreatmentArea.Quad:
				case TreatmentArea.Arch: {
					List<string> listAreas=procedureCode.TreatArea==TreatmentArea.Quad ? Tooth.GetQuadsForTeeth(listTeeth) : Tooth.GetArchesForTeeth(listTeeth);
					if(item.Area=="" && listAreas.Count==1) {
						item.Area=listAreas[0];
					}
					item.IsPlaceFit=isAreaOfTeeth && (procedureCode.TreatArea==TreatmentArea.Quad ? item.Area.Length==2 : item.Area=="U" || item.Area=="L");
					item.ToothNum="";
					item.ListTeeth=procedureCode.AreaAlsoToothRange ? SortTeeth(listTeeth) : new List<string>();
					return item.Surfaces=="" && (listTeeth.Count==0 || procedureCode.AreaAlsoToothRange);
				}
				case TreatmentArea.Sextant:
					item.IsPlaceFit=item.Area.Length==1 && char.IsAsciiDigit(item.Area[0]);
					item.ToothNum="";
					item.ListTeeth=Array.Empty<string>();
					return item.Surfaces=="" && listTeeth.Count==0;
				case TreatmentArea.ToothRange:
					item.Area="";
					item.ToothNum="";
					item.ListTeeth=SortTeeth(listTeeth);
					item.IsPlaceFit=listTeeth.Count>0;
					return item.Surfaces=="" && isAreaOfTeeth;
				default://the mouth
					item.Area="";
					item.ToothNum="";
					item.ListTeeth=Array.Empty<string>();
					item.IsPlaceFit=true;
					return listTeeth.Count==0 && item.AreaSaid=="" && item.Surfaces=="";
			}
		}

		private static List<string> SortTeeth(IEnumerable<string> listTeeth) {
			return listTeeth.OrderBy(x => Tooth.ToOrdinal(x)).ToList();
		}

		private static bool IsInArea(string toothNum,string area) {
			switch(area) {
				case "U": return Tooth.IsMaxillary(toothNum);
				case "L": return !Tooth.IsMaxillary(toothNum);
				case "UR":
				case "UL":
				case "LL":
				case "LR": return Tooth.GetQuadrant(toothNum)==area;
				default: return true;//a sextant's teeth are not checked
			}
		}

		///<summary>What the Chart asks the AutoCodes of an arch or a tooth range with; "" for one of a tooth.</summary>
		private static string GetArch(ObservationItem item,ProcedureCode procedureCode) {
			switch(procedureCode.TreatArea) {
				case TreatmentArea.Arch:
					return item.Area;
				case TreatmentArea.ToothRange:
					return item.ListTeeth.Any(x => !Tooth.IsMaxillary(x)) ? "L" : "U";
				default:
					return "";
			}
		}
		#endregion Checks

		#region Planned procedures
		///<summary>The patient's planned procedure an item said to be done is: exactly one of its code and place, or the one a person picked. A procedure another item of the list
		///completes is not there any more.</summary>
		private ObservationMark FindPlanned(ObservationItem item,IEnumerable<ObservationItem> enumerableEarlier) {
			HashSet<long> hashSetTaken=enumerableEarlier.Where(x => x.IsSetComplete).Select(x => x.ProcNumPlanned).ToHashSet();
			//One that a person picked for a later line is that line's.
			hashSetTaken.UnionWith(_listItems.Where(x => x!=item && x.Choice==CompletedChoice.Planned).Select(x => x.ProcNumChosen));
			List<Procedure> listPlanned=_chartFacts.ListProceduresPlanned.FindAll(x => !hashSetTaken.Contains(x.ProcNum));
			ProcedureCode? procedureCode=_conditionCodes.PracticeCodes.GetCode(item.CodeNum);
			List<Procedure> listExact=procedureCode==null || !item.IsPlaceFit ? new List<Procedure>()
				: listPlanned.FindAll(x => x.ProcStatus==ProcStat.TP && x.CodeNum==item.CodeNum && IsOfPlace(x,item,procedureCode));
			if(item.Choice==CompletedChoice.Planned) {
				Procedure? procedureChosen=listPlanned.Find(x => x.ProcNum==item.ProcNumChosen);
				if(procedureChosen!=null) {
					TakePlanned(item,procedureChosen);
					return listExact.Contains(procedureChosen) ? ObservationMark.None : ObservationMark.OtherPlanned;
				}
				item.ClearChoice();//gone meanwhile, or another line's
				item.Choice=CompletedChoice.Lost;
				item.MarksSeen=null;
			}
			if(item.Choice==CompletedChoice.Existing) {
				return ObservationMark.None;
			}
			if(listExact.Count>1 && listExact.Exists(x => x.ProcNum==item.ProcNumStarted)) {
				listExact.RemoveAll(x => x.ProcNum!=item.ProcNumStarted);
			}
			item.IsWhichAsked|=listExact.Count>1 || item.Choice==CompletedChoice.Lost || (item.ProcNumMatched!=0 && !listExact.Exists(x => x.ProcNum==item.ProcNumMatched));
			if(listExact.Count==1 && !item.IsWhichAsked) {
				item.ProcNumMatched=listExact[0].ProcNum;
				TakePlanned(item,listExact[0]);
				return ObservationMark.None;
			}
			if(listExact.Count>0) {//also one alone: another was meant, or could be, before it went
				item.ListCandidates=listExact;
				return ObservationMark.SeveralPlanned;
			}
			List<Procedure> listNear=listPlanned.FindAll(x => IsNear(x,item));
			if(listNear.Count==0 && item.CodeNum==0 && item.TeethSaid.Count==0 && item.AreaSaid=="") {
				listNear=listPlanned.FindAll(x => x.ProcNum==item.ProcNumStarted);//"Completed, two carpules lidocaine", dictated from it
			}
			if(listNear.Count>0) {
				item.ListCandidates=listNear;
				return ObservationMark.OtherPlanned;
			}
			//Named, so that a crown planned as another crown is seen before it is recorded as existing.
			item.ListCandidates=listPlanned.FindAll(x => GetTeeth(x).Any(y => item.TeethSaid.Contains(y)));
			return ObservationMark.NotPlanned;
		}

		///<summary>A charge is not ticked any more when the planned procedure is another than the one it was ticked for.</summary>
		private static bool IsChargeToBeSeen(ObservationItem item) {
			return item.IsSetComplete && item.MarksSeen!=null && item.ProcNumPlanned!=item.ProcNumSeen;
		}

		private static void TakePlanned(ObservationItem item,Procedure procedure) {
			item.ProcNumPlanned=procedure.ProcNum;
			item.ProcedurePlanned=procedure.Copy();
			item.ListCandidates=new[] { procedure };
		}

		private ObservationMark ComparePlanned(ObservationItem item) {
			ObservationMark marks=ObservationMark.None;
			if(item.Units!=1 && item.Units!=item.ProcedurePlanned!.UnitQty) {
				marks|=ObservationMark.UnitsSaid;
			}
			Procedure procedure=item.ProcedurePlanned!;
			DateTime dateEntered=(item.DateOther??_chartFacts.DateToday).Date;
			DateTime? date=GetDateOfAppointment(procedure);
			if(date!=null && date!=dateEntered) {
				marks|=ObservationMark.OtherDate;
			}
			if(_chartFacts.ListProcedures.Exists(x => x.ProcStatus==ProcStat.C && x.CodeNum==procedure.CodeNum && x.ProcDate.Date==(date??dateEntered) && IsSamePlace(x,procedure))) {
				marks|=ObservationMark.CompletedThatDay;
			}
			if(item.FeeSeen==null || item.FeeSeen.Value.ProcNum!=procedure.ProcNum) {
				item.FeeSeen=(procedure.ProcNum,procedure.ProcFeeTotal);
			}
			if(item.FeeSeen.Value.Fee!=procedure.ProcFeeTotal) {
				marks|=ObservationMark.FeeChanged;
			}
			if(item.Choice!=CompletedChoice.Planned) {//else a person said that this is what was done
				item.ListDoubts=GetDoubts(item,procedure);
				marks|=item.ListDoubts.Count>0 ? ObservationMark.WordsToCheck : ObservationMark.None;
			}
			return marks;
		}

		private static bool IsSamePlace(Procedure procedure,Procedure procedureOther) {
			return (procedure.ToothNum??"")==(procedureOther.ToothNum??"") && AreSameLetters(procedure.Surf??"",procedureOther.Surf??"")
				&& SplitRange(procedure.ToothRange).ToHashSet().SetEquals(SplitRange(procedureOther.ToothRange));
		}

		///<summary>What stands against ticking a charge without a person: its words do not say plainly that it was done, or the reader finds another place, other surfaces or another kind
		///of work in them. Dictated of this planned procedure (Treatment Done), its place and its kind need not be said.</summary>
		private List<string> GetDoubts(ObservationItem item,Procedure procedure) {
			List<string> listDoubts=new List<string>();
			TreatmentSaid treatmentSaid=item.Said!;
			bool isStarted=item.ProcNumStarted==procedure.ProcNum;
			if(!item.IsKindByHand && !item.Draft!.IsSaidDone) {
				listDoubts.Add(Lans.g("Dictation","The words do not say plainly that it was done: tick it if it was"));
			}
			List<string> listTeeth=GetTeeth(procedure);
			if(!item.IsPlaceByHand && (item.Faults&(TreatmentDraftFault.OtherTooth|TreatmentDraftFault.OtherArea))==0) {
				List<string> listQuadrants=treatmentSaid.Areas.Where(x => x.Length==2).ToList();
				if(item.TeethSaid.Count>0 && !treatmentSaid.AreTeethNamed(item.TeethSaid) && (!isStarted || treatmentSaid.Teeth.Count>0)) {
					listDoubts.Add(Lans.g("Dictation","The words do not name this tooth: check"));
				}
				else if(item.TeethSaid.Count==0 && item.Area!="" && !treatmentSaid.IsAreaNamed(item.Area) && !isStarted) {
					listDoubts.Add(Lans.g("Dictation","The words do not name this area: check"));
				}
				else if(listTeeth.Count>0 && listQuadrants.Count>0 && listTeeth.Exists(x => !listQuadrants.Contains(Tooth.GetQuadrant(x)))) {
					listDoubts.Add(Lans.g("Dictation","The words name another area: check"));
				}
				else if(listTeeth.Count==0 && string.IsNullOrEmpty(procedure.Surf) && treatmentSaid.Teeth.Count>0) {
					listDoubts.Add(Lans.g("Dictation","The words name a tooth, and the planned procedure has none: check"));
				}
			}
			ProcedureCode? procedureCode=_conditionCodes.PracticeCodes.GetCode(procedure.CodeNum);
			if(!item.IsSurfacesByHand && (item.Faults&TreatmentDraftFault.OtherSurfaces)==0 && procedureCode?.TreatArea==TreatmentArea.Surf && !treatmentSaid.AreSurfacesNamed(item.Surfaces) && (!isStarted || treatmentSaid.Surfaces.Count>0)) {
				listDoubts.Add(Lans.g("Dictation","The words do not name these surfaces, or others too: check"));
			}
			if(item.CodeSource!=WorkCodeSource.Picked && procedureCode!=null) {
				listDoubts.AddRange(GetDoubtsOfWork(item,procedure,procedureCode,isStarted));
			}
			return listDoubts;
		}

		private IEnumerable<string> GetDoubtsOfWork(ObservationItem item,Procedure procedure,ProcedureCode procedureCode,bool isStarted) {
			TreatmentSaid treatmentSaid=item.Said!;
			bool isWork=treatmentSaid.Works.Any(x => ConditionCodes.IsOfWork(procedureCode,x)!=false);
			bool isExtraction=procedureCode.PaintType==ToothPaintingType.Extraction;
			if((treatmentSaid.Works.Count>0 && !isWork && !(isExtraction && treatmentSaid.IsExtraction))
				|| (treatmentSaid.IsExtraction && !isExtraction && !isWork && procedureCode.PaintType!=ToothPaintingType.None))
			{
				yield return Lans.g("Dictation","The words name other work than this code: check");
				yield break;
			}
			if(isExtraction && !treatmentSaid.IsExtraction && !isStarted) {
				yield return Lans.g("Dictation","The words do not say that it was extracted: check");
				yield break;
			}
			if(treatmentSaid.Works.Count+(treatmentSaid.IsExtraction ? 1 : 0)>1 && treatmentSaid.Teeth.Count>1) {
				yield return Lans.g("Dictation","The words name several treatments and teeth: check which is of which");
				yield break;
			}
			if(treatmentSaid.Works.Count==0 && !treatmentSaid.IsExtraction && !isStarted
				&& _chartFacts.ListProceduresPlanned.Exists(x => x.ProcNum!=procedure.ProcNum && x.ProcStatus==ProcStat.TP && x.CodeNum!=procedure.CodeNum && IsOfPlaceSaid(x,item,procedureCode)))
			{
				yield return Lans.g("Dictation","The words do not say which of the treatments planned here was done: check");
			}
		}

		///<summary>A procedure of another code could be meant by the same words: "completed tooth 14", with a crown and a root canal planned there. Not of the whole mouth.</summary>
		private static bool IsOfPlaceSaid(Procedure procedure,ObservationItem item,ProcedureCode procedureCode) {
			if(item.TeethSaid.Count==0) {
				return item.Area!="" && (procedure.Surf??"")==item.Area;
			}
			return GetTeeth(procedure).ToHashSet().SetEquals(item.TeethSaid) && (procedureCode.TreatArea!=TreatmentArea.Surf || AreSameLetters(procedure.Surf??"",item.Surfaces));
		}

		///<summary>The date Set Complete gives a procedure that is on an appointment; null for one that is on none.</summary>
		private DateTime? GetDateOfAppointment(Procedure procedure) {
			Appointment? appointment=procedure.AptNum==0 ? null : _chartFacts.ListAppointments.Find(x => x.AptNum==procedure.AptNum);
			return appointment==null || appointment.AptDateTime.Year<1880 ? (DateTime?)null : appointment.AptDateTime.Date;
		}

		///<summary>The day an item is entered with when that is not today, null for today.</summary>
		internal DateTime? GetDateEntered(ObservationItem item) {
			DateTime? date=(item.IsSetComplete ? GetDateOfAppointment(item.ProcedurePlanned!) : null)??item.DateOther;
			return date==_chartFacts.DateToday.Date ? null : date;
		}

		///<summary>What was said may be this one, planned as another code of the same kind of work, with other surfaces or teeth, or in a treatment plan that is not active; or its
		///code or its place was not said.</summary>
		private bool IsNear(Procedure procedure,ObservationItem item) {
			bool isSameCode=item.CodeNum!=0 && procedure.CodeNum==item.CodeNum;
			if(item.TeethSaid.Count>0) {
				bool isCode=isSameCode || item.CodeNum==0 || _conditionCodes.AreInOneAutoCode(procedure.CodeNum,item.CodeNum);
				List<string> listTeeth=GetTeeth(procedure);
				return isCode && (listTeeth.Any(x => item.TeethSaid.Contains(x)) || (listTeeth.Count==0 && isSameCode && (procedure.Surf??"")==item.Area));
			}
			return isSameCode && (item.Area=="" || (procedure.Surf??"")==item.Area);
		}

		internal static List<string> GetTeeth(Procedure procedure) {
			return string.IsNullOrEmpty(procedure.ToothNum) ? SplitRange(procedure.ToothRange) : new List<string> { procedure.ToothNum };
		}

		private static List<string> SplitRange(string? toothRange) {
			return (toothRange??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).ToList();
		}

		///<summary>The same place, for a code of this treatment area.</summary>
		private static bool IsOfPlace(Procedure procedure,ObservationItem item,ProcedureCode procedureCode) {
			switch(procedureCode.TreatArea) {
				case TreatmentArea.Surf:
					return (procedure.ToothNum??"")==item.ToothNum && AreSameLetters(procedure.Surf??"",item.Surfaces);
				case TreatmentArea.Tooth:
					return (procedure.ToothNum??"")==item.ToothNum;
				case TreatmentArea.Quad:
				case TreatmentArea.Sextant:
				case TreatmentArea.Arch: {
					List<string> listTeeth=SplitRange(procedure.ToothRange);
					return (procedure.Surf??"")==item.Area && (listTeeth.Count==0 || item.ListTeeth.Count==0 || listTeeth.ToHashSet().SetEquals(item.ListTeeth));
				}
				case TreatmentArea.ToothRange:
					return SplitRange(procedure.ToothRange).ToHashSet().SetEquals(item.ListTeeth);
				default:
					return true;
			}
		}

		private static bool IsTreatmentOnChart(ObservationItem item,ProcedureCode procedureCode,ChartFacts chartFacts) {
			if(item.Kind==ConditionKind.PlannedTreatment || item.IsSetComplete || !item.IsPlaceFit) {
				return false;
			}
			return chartFacts.ListProcedures.Exists(x => x.ProcStatus!=ProcStat.Cn && x.CodeNum==item.CodeNum && IsOfPlace(x,item,procedureCode));
		}

		private static bool IsSameTreatment(ObservationItem item,ObservationItem itemOther) {
			bool isKind=item.Kind==itemOther.Kind || (item.SaveStep==1 && itemOther.SaveStep==1);
			return isKind && item.CodeNum==itemOther.CodeNum && item.ToothNum==itemOther.ToothNum && item.Area==itemOther.Area && AreSameLetters(item.Surfaces,itemOther.Surfaces)
				&& item.ListTeeth.ToHashSet().SetEquals(itemOther.ListTeeth);
		}

		///<summary>As the Chart fills it in, for the code's treatment area.</summary>
		private static Procedure CreateTreatment(ObservationItem item,ProcedureCode procedureCode) {
			Procedure procedure=new Procedure();
			procedure.CodeNum=item.CodeNum;
			procedure.ToothNum=item.ToothNum;
			procedure.Surf=procedureCode.TreatArea==TreatmentArea.Surf ? item.Surfaces : item.Area;
			procedure.ToothRange=string.Join(",",item.ListTeeth);
			procedure.UnitQty=item.Units;
			return procedure;
		}
		#endregion Planned procedures

		#region Texts
		///<summary>A planned procedure to choose: "Z0002, #3 MO, planned 12/1/2026".</summary>
		public string GetPlannedText(Procedure procedure,ToothNumberingNomenclature numbering) {
			string place=GetPlaceText(procedure,numbering);
			return GetProcCode(procedure.CodeNum)+(place=="" ? "" : ", "+place)
				+(procedure.DateTP.Year<1880 ? "" : ", "+Lans.g("Dictation","planned")+" "+procedure.DateTP.ToShortDateString());
		}

		internal static string GetPlaceText(Procedure procedure,ToothNumberingNomenclature numbering) {
			if(!string.IsNullOrEmpty(procedure.ToothNum)) {
				string surfaces=Tooth.SurfTidyFromDbToDisplay(procedure.Surf??"",procedure.ToothNum);
				return "#"+Tooth.Display(procedure.ToothNum,numbering)+(surfaces=="" ? "" : " "+surfaces);
			}
			string teeth=string.Join(", ",SplitRange(procedure.ToothRange).Select(x => Tooth.Display(x,numbering)));
			return string.Join(" ",new[] { procedure.Surf??"",teeth=="" ? "" : "#"+teeth }.Where(x => x!=""));
		}

		private string GetCandidatesText(ObservationItem item,ToothNumberingNomenclature numbering) {
			return string.Join("; ",item.ListCandidates.Select(x => GetPlannedText(x,numbering)));
		}

		private string GetProcCode(long codeNum) {
			return _conditionCodes.PracticeCodes.GetCode(codeNum)?.ProcCode??"";
		}

		///<summary>What each mark of a drafted item says, in the order to show them.</summary>
		private List<string> GetDraftMarkTexts(ObservationItem item,ToothNumberingNomenclature numbering) {
			List<string> listTexts=new List<string>();
			void Add(ObservationMark mark,Func<string> funcText) {
				if((item.Marks&mark)!=0) {
					listTexts.Add(funcText());
				}
			}
			Add(ObservationMark.SaveFailed,() => item.SaveError);
			Add(ObservationMark.Question,() => item.Question);
			Add(ObservationMark.NotFoundInDictation,() => Lans.g("Dictation",DictationDraftTexts.NotFound));
			if((item.Marks&ObservationMark.DraftNotValid)!=0) {
				listTexts.AddRange(GetFaultTexts(item));
			}
			Add(ObservationMark.TeethOfRange,() => Lans.g("Dictation","Said as a range of teeth: check that it is of each"));
			if(!item.IsDraftedTreatment) {
				listTexts.AddRange(GetSpokenMarkTexts(item,numbering).Skip((item.Marks&ObservationMark.SaveFailed)!=0 ? 1 : 0));//the error is there already
				return listTexts;
			}
			Add(ObservationMark.SeveralPlanned,() => Lans.g("Dictation","Which planned procedure was completed?")+" "+GetCandidatesText(item,numbering));
			Add(ObservationMark.OtherPlanned,() => item.IsSetComplete ? Lans.g("Dictation","It is completed as it is planned")+": "+GetPlannedText(item.ProcedurePlanned!,numbering)
				: Lans.g("Dictation","Was this the planned procedure?")+" "+GetCandidatesText(item,numbering));
			if((item.Marks&ObservationMark.NotPlanned)!=0) {
				listTexts.Add(Lans.g("Dictation","No planned procedure matches: it is recorded as existing work, not billed"));
				if(item.ListCandidates.Count>0) {
					listTexts.Add(Lans.g("Dictation","Planned for this tooth")+": "+GetCandidatesText(item,numbering));
				}
			}
			if((item.Marks&ObservationMark.WordsToCheck)!=0) {
				listTexts.AddRange(item.ListDoubts);
			}
			Add(ObservationMark.CompletedThatDay,() => Lans.g("Dictation","The chart has the same completed on")+" "
				+(GetDateOfAppointment(item.ProcedurePlanned!)??item.DateOther??_chartFacts.DateToday).ToShortDateString()+" "+Lans.g("Dictation","already"));
			Add(ObservationMark.FeeChanged,() => Lans.g("Dictation","The fee was")+" "+(item.FeeSeen?.Fee??0).ToStringNetFx("c",CultureInfo.CurrentCulture)+" "+Lans.g("Dictation","and is now")+" "
				+item.ProcedurePlanned!.ProcFeeTotal.ToStringNetFx("c",CultureInfo.CurrentCulture));
			Add(ObservationMark.OtherDay,() => !item.IsSetComplete ? GetOtherDayText(item) : Lans.g("Dictation","Dictated on")+" "+item.DateOther!.Value.ToShortDateString()
				+((item.Marks&ObservationMark.OtherDate)!=0 ? "" : ": "+Lans.g("Dictation","it is completed with that day")));
			Add(ObservationMark.OtherDate,() => Lans.g("Dictation","The planned procedure is on the appointment of")+" "
				+(GetDateOfAppointment(item.ProcedurePlanned!)?.ToShortDateString()??"")+(GetDateOfAppointment(item.ProcedurePlanned!)>(item.DateOther??_chartFacts.DateToday)
					? ", "+Lans.g("Dictation","after the day it was done: it cannot be completed for that day") : ". "+Lans.g("Dictation","It is completed with that date")));
			Add(ObservationMark.AddedBefore,() => TextAddedBefore);
			Add(ObservationMark.NoCode,() => Lans.g("Dictation","Choose the procedure code"));
			Add(ObservationMark.CodeByAutoCodes,() => Lans.g("Dictation","The Auto Codes give")+" "+GetProcCode(item.CodeNum)+"; "+Lans.g("Dictation","the draft chose")+" "
				+GetProcCode(item.CodeNumDrafted));
			Add(ObservationMark.AutoCodesGiveNone,() => Lans.g("Dictation","The Auto Codes have no such code for this tooth and these surfaces"));
			Add(ObservationMark.OtherCodeSuggested,() => Lans.g("Dictation","The Auto Codes suggest")+" "+GetProcCode(item.CodeNumRecommended));
			string teeth=string.Join(", ",item.TeethSaid.Select(x => Tooth.Display(x,numbering)));
			Add(ObservationMark.SurfacesNotSaid,() => Lans.g("Dictation","The surfaces were not said"));
			Add(ObservationMark.SurfacesDoNotFit,() => Lans.g("Dictation","These surfaces are not of tooth")+" "+teeth);
			Add(ObservationMark.CodeDoesNotFit,() => GetNotFitText(item));
			Add(ObservationMark.PlaceNotKept,() => Lans.g("Dictation","The code has no place for all that was said of where it is"));
			Add(ObservationMark.UnitsSaid,() => Lans.g("Dictation","Units")+": "+item.Units.ToString(CultureInfo.CurrentCulture)
				+(item.IsSetComplete ? ". "+Lans.g("Dictation","Planned")+": "+item.ProcedurePlanned!.UnitQty.ToString(CultureInfo.CurrentCulture) : ""));
			Add(ObservationMark.ToothMissing,() => Lans.g("Dictation","Missing tooth")+": "+teeth);
			Add(ObservationMark.ToothNotMissing,() => Lans.g("Dictation","Not marked missing")+": "+teeth);
			Add(ObservationMark.OtherDentition,() => (item.TeethSaid.Any(x => Tooth.IsPrimary(x)) ? Lans.g("Dictation","The chart shows the permanent tooth in the place of")
				: Lans.g("Dictation","The chart shows the primary tooth in the place of"))+" "+teeth);
			Add(ObservationMark.AlreadyPlanned,() => Lans.g("Dictation","This is planned already"));
			Add(ObservationMark.AlreadyOnChart,() => Lans.g("Dictation","The chart has this already"));
			Add(ObservationMark.Repeat,() => Lans.g("Dictation","Said before in this list"));
			return listTexts;
		}

		private string GetNotFitText(ObservationItem item) {
			if(!_conditionCodes.PracticeCodes.CanEnter(item.CodeNum)) {
				return Lans.g("Dictation","The code is in a hidden category.");
			}
			switch(_conditionCodes.PracticeCodes.GetCode(item.CodeNum)?.TreatArea) {
				case TreatmentArea.Surf:
				case TreatmentArea.Tooth: return Lans.g("Dictation","Which tooth?");
				case TreatmentArea.Quad: return Lans.g("Dictation","Which quadrant?");
				case TreatmentArea.Sextant: return Lans.g("Dictation","Which sextant?");
				case TreatmentArea.Arch: return Lans.g("Dictation","Upper or lower?");
				case TreatmentArea.ToothRange: return Lans.g("Dictation","Which teeth?");
				default: return Lans.g("Dictation","The code does not take what was said");
			}
		}

		private static List<string> GetFaultTexts(ObservationItem item) {
			List<(TreatmentDraftFault Fault,string Text)> listTexts=new List<(TreatmentDraftFault,string)> {
				(TreatmentDraftFault.Kind,Lans.g("Dictation","Planned, completed, existing or a finding?")),
				(TreatmentDraftFault.Tooth,Lans.g("Dictation","The draft's tooth is not a tooth: choose it")),
				(TreatmentDraftFault.Surfaces,Lans.g("Dictation","The draft's surfaces are not surfaces: choose them")),
				(TreatmentDraftFault.Area,Lans.g("Dictation","The draft's area is not one: choose it")),
				(TreatmentDraftFault.Code,Lans.g("Dictation","The draft's code is not one of the practice's: choose it")),
				(TreatmentDraftFault.Units,Lans.g("Dictation","The draft's units could not be read: 1 is used")),
				(TreatmentDraftFault.Priority,Lans.g("Dictation","The draft's priority is not one of the practice's: none is used")),
				(TreatmentDraftFault.Prognosis,Lans.g("Dictation","The draft's prognosis is not one of the practice's: none is used")),
				(TreatmentDraftFault.TextTooLong,Lans.g("Dictation","A text of the draft was too long and is cut")),
				(TreatmentDraftFault.Shape,Lans.g("Dictation","Something of the draft could not be read: check all of this line")),
				(TreatmentDraftFault.TakenOut,Lans.g("Dictation",DictationDraftTexts.TakenOut)),
				(TreatmentDraftFault.DoneHere,Lans.g("Dictation","Done here, or elsewhere?")),
				(TreatmentDraftFault.Jaw,Lans.g("Dictation","Check the jaw: + is upper, - is lower")),
				(TreatmentDraftFault.OtherTooth,Lans.g("Dictation","The words name another tooth: check")),
				(TreatmentDraftFault.OtherArea,Lans.g("Dictation","The words name another area: check")),
				(TreatmentDraftFault.OtherSurfaces,Lans.g("Dictation","The words name other surfaces: check")),
			};
			return listTexts.FindAll(x => (item.Faults&x.Fault)!=0).ConvertAll(x => x.Text);
		}
		#endregion Texts
	}
}

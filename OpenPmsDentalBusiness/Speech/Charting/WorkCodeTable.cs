// Setup > Chart > Dictation, Words, without its window (SCRIBE-2b; docs/specs/scribe-structured-entry.md, section 4): every kind of work a dentist may say, in every case its code
// depends on, with the practice's saved code, else what its AutoCodes and buttons answer today, else the one code of its own list that says it (WorkCodeMatcher). A person
// checks the page and saves it; until then nothing suggested here is used. Cases with the same code are one row.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>Where a row's code came from.</summary>
	public enum WorkCodeOrigin {
		None,
		Saved,
		///<summary>The practice's AutoCodes and buttons: used today already.</summary>
		PracticeSetup,
		///<summary>The words of the practice's own code list.</summary>
		CodeList,
		///<summary>Picked on this page, not saved yet.</summary>
		Picked,
	}

	///<summary>One row of the page. Immutable.</summary>
	public sealed class WorkCodeRow {
		public WorkWord Word { get; }
		///<summary>The case, and the code ("" for none).</summary>
		public WorkCodeChoice Choice { get; }
		public WorkCodeOrigin Origin { get; }
		///<summary>What is not sure, or why there is none; "" when there is nothing to say.</summary>
		public string Note { get; }
		///<summary>A code that a person should look at.</summary>
		public bool IsDoubted { get; }

		internal WorkCodeRow(WorkWord workWord,WorkCodeChoice choice,WorkCodeOrigin origin,string note,bool isDoubted) {
			Word=workWord;
			Choice=choice;
			Origin=origin;
			Note=note;
			IsDoubted=isDoubted;
		}

		///<summary>"2 surfaces, posterior, primary"; "" for a kind of work with one code for every case.</summary>
		public string GetCaseText() {
			return GetCaseText(Word,Choice);
		}

		public static string GetCaseText(WorkWord workWord,WorkCodeChoice choice) {
			List<string> listParts=new List<string>();
			if(choice.SurfaceCount>0) {
				listParts.Add(choice.SurfaceCount.ToString(CultureInfo.CurrentCulture)+(choice.SurfaceCount==1 ? " surface" : " surfaces"));
			}
			if(choice.Position!=WorkPosition.Any) {
				listParts.Add(choice.Position.ToString().ToLowerInvariant());
			}
			if(choice.Arch!="") {
				listParts.Add(choice.Arch=="U" ? "upper" : "lower");
			}
			if(choice.Dentition!=WorkDentition.Any) {
				listParts.Add(choice.Dentition.ToString().ToLowerInvariant()+((workWord.CodeFacts&WorkCodeFacts.Position)!=0 ? "" : " tooth"));
			}
			string text=string.Join(", ",listParts);
			return text=="" ? "" : char.ToUpper(text[0],CultureInfo.CurrentCulture)+text.Substring(1);
		}

		public string GetOriginText() {
			switch(Origin) {
				case WorkCodeOrigin.Saved:
					return "Saved";
				case WorkCodeOrigin.PracticeSetup:
					return "In use today";
				case WorkCodeOrigin.CodeList:
					return "Your code list";
				case WorkCodeOrigin.Picked:
					return "Picked now";
				default:
					return "";
			}
		}
	}

	///<summary>See the head of this file. Used from one thread at a time.</summary>
	public sealed class WorkCodeTable {
		private static readonly int[] _arrayAllCounts={ 1,2,3,4,5 };
		private static readonly WorkPosition[] _arrayPositions={ WorkPosition.Anterior,WorkPosition.Posterior };
		private static readonly WorkPosition[] _arrayToothTypes={ WorkPosition.Anterior,WorkPosition.Premolar,WorkPosition.Molar };
		private static readonly WorkDentition[] _arrayDentitions={ WorkDentition.Primary,WorkDentition.Permanent };
		private static readonly string[] _arrayArches={ "U","L" };
		private readonly PracticeCodes _practiceCodes;
		private readonly List<Cell> _listCells=new List<Cell>();
		private readonly string _textSaved;
		private readonly string _findingCodeSaved;

		///<summary>One kind of work in one case that has no cases within it.</summary>
		private sealed class Cell {
			public WorkWord Word=null!;
			///<summary>Without its code.</summary>
			public WorkCodeChoice Case=null!;
			public string ProcCode="";
			public WorkCodeOrigin Origin;
			public string Note="";
			public bool IsDoubted;
		}

		private WorkCodeTable(ConditionCodes conditionCodes,string findingCode) {
			_practiceCodes=conditionCodes.PracticeCodes;
			_findingCodeSaved=findingCode;
			FindingCode=findingCode;
			WorkCodeMatcher workCodeMatcher=new WorkCodeMatcher(_practiceCodes);
			foreach(WorkWord workWord in WorkWords.ListWords.Where(x => !x.IsCodeAsked)) {
				foreach(WorkCodeChoice workCase in GetCases(workWord)) {
					Cell cell=new Cell { Word=workWord,Case=workCase };
					Fill(cell,conditionCodes,workCodeMatcher);
					_listCells.Add(cell);
				}
			}
			_textSaved=GetChoices(_listCells.FindAll(x => x.Origin==WorkCodeOrigin.Saved)).ToText();
		}

		///<summary>The page for the practice as it is: with its saved choices, and filled in beforehand where it has none.</summary>
		public static WorkCodeTable Create(ConditionCodes conditionCodes,string findingCode) {
			return new WorkCodeTable(conditionCodes,findingCode);
		}

		public PracticeCodes PracticeCodes {
			get {
				return _practiceCodes;
			}
		}

		///<summary>The practice's code for a finding with no treatment planned, "" for a line in the note only.</summary>
		public string FindingCode { get; private set; }

		///<summary>What Save would write differs from what is saved: a page filled in beforehand and never saved does.</summary>
		public bool IsToSave {
			get {
				return GetChoices().ToText()!=_textSaved || FindingCode!=_findingCodeSaved;
			}
		}

		///<summary>A person picked or took away a code here.</summary>
		public bool IsChangedByHand { get; private set; }

		#region Filling in
		private static IEnumerable<WorkCodeChoice> GetCases(WorkWord workWord) {
			WorkCodeFacts codeFacts=workWord.CodeFacts;
			int[] arrayCounts=(codeFacts&WorkCodeFacts.SurfaceCount)!=0 ? _arrayAllCounts : new[] { 0 };
			WorkPosition[] arrayPositions=(codeFacts&WorkCodeFacts.ToothType)!=0 ? _arrayToothTypes : (codeFacts&WorkCodeFacts.Position)!=0 ? _arrayPositions : new[] { WorkPosition.Any };
			string[] arrayArches=(codeFacts&WorkCodeFacts.Arch)!=0 ? _arrayArches : new[] { "" };
			WorkDentition[] arrayDentitions=(codeFacts&WorkCodeFacts.Dentition)!=0 ? _arrayDentitions : new[] { WorkDentition.Any };
			return arrayCounts.SelectMany(x => arrayPositions.SelectMany(y => arrayArches.SelectMany(z => arrayDentitions.Select(w => new WorkCodeChoice(workWord.Key,"",x,y,z,w)))));
		}

		///<summary>Teeth of the case, as the database has them: the practice's AutoCodes may tell them apart.</summary>
		private static string[] GetTeeth(WorkWord workWord,WorkCodeChoice workCase) {
			if(workWord.Area!=WorkArea.Tooth && workWord.Area!=WorkArea.Surfaces) {
				return new[] { "" };
			}
			if(workCase.Dentition==WorkDentition.Primary) {
				return workCase.Position==WorkPosition.Anterior ? new[] { "E","P" } : workCase.Position==WorkPosition.Posterior ? new[] { "A","J","K","T" } : new[] { "E","A","P","T" };
			}
			switch(workCase.Position) {
				case WorkPosition.Anterior:
					return new[] { "8","10","25","27" };
				case WorkPosition.Premolar:
					return new[] { "4","13","21","29" };
				case WorkPosition.Molar:
					return new[] { "3","14","19","30" };
				case WorkPosition.Posterior:
					return new[] { "3","4","13","14","19","21","29","30" };
				default:
					return new[] { "3","4","8","10","13","14","19","21","25","27","29","30" };
			}
		}

		private static string GetSurfaces(int count,string toothNum) {
			return (toothNum!="" && Tooth.IsAnterior(toothNum) ? "MIFLD" : "OMDBL").Substring(0,count);
		}

		private void Fill(Cell cell,ConditionCodes conditionCodes,WorkCodeMatcher workCodeMatcher) {
			string[] arrayTeeth=GetTeeth(cell.Word,cell.Case);
			string procCodeSaved=conditionCodes.Choices.Find(new WorkFacts(cell.Word.Key,arrayTeeth[0],cell.Case.Arch,cell.Case.SurfaceCount));
			string noteSaved="";
			if(procCodeSaved!="") {
				ProcedureCode? procedureCodeSaved=_practiceCodes.GetCode(procCodeSaved);
				if(procedureCodeSaved!=null && _practiceCodes.CanEnter(procedureCodeSaved.CodeNum)) {
					Set(cell,procedureCodeSaved.ProcCode,WorkCodeOrigin.Saved,"",isDoubted:false);
					return;
				}
				noteSaved="The saved code "+procCodeSaved+" is not in your list any more, or is hidden. ";
			}
			WorkCodeMatch workCodeMatch=workCodeMatcher.Match(cell.Word,cell.Case);
			List<WorkCode> listWorkCodes=arrayTeeth.Select(x => conditionCodes.GetFromSetup(cell.Word,x,cell.Case.Arch,GetSurfaces(cell.Case.SurfaceCount,x),
				cell.Word.IsForMissingTooth,cell.Case.Dentition==WorkDentition.Primary ? 7 : 40)).ToList();
			List<long> listCodeNums=listWorkCodes.Where(x => x.CodeNum!=0).Select(x => x.CodeNum).Distinct().ToList();
			bool isSeveral=listCodeNums.Count>1 || listWorkCodes.Exists(x => x.Problem==WorkCodeProblem.SeveralCodes);
			if(listCodeNums.Count==1 && !isSeveral) {
				ProcedureCode procedureCode=_practiceCodes.GetCode(listCodeNums[0])!;
				List<string> listNotes=new List<string>();
				if(listWorkCodes.Exists(x => x.CodeNum==0)) {
					listNotes.Add("They give it for some of these teeth only.");
				}
				if(workCodeMatch.ProcedureCode!=null && workCodeMatch.ListDoubts.Count==0 && workCodeMatch.ProcedureCode.CodeNum!=procedureCode.CodeNum) {
					listNotes.Add("By its description, "+workCodeMatch.ProcedureCode.ProcCode+" fits too.");
				}
				string note=noteSaved+string.Join(" ",listNotes);
				Set(cell,procedureCode.ProcCode,WorkCodeOrigin.PracticeSetup,note,note!="");
				return;
			}
			if(workCodeMatch.ProcedureCode!=null) {
				string note=noteSaved+(isSeveral ? "Your Auto Codes and buttons give several codes. " : "")+string.Join(" ",workCodeMatch.ListDoubts);
				Set(cell,workCodeMatch.ProcedureCode.ProcCode,WorkCodeOrigin.CodeList,note.Trim(),note!="");
				return;
			}
			const int countNamed=4;
			string noteNone="No code found.";
			if(workCodeMatch.ListSeveral.Count>0) {
				noteNone="Several codes fit: "+string.Join(", ",workCodeMatch.ListSeveral.Take(countNamed))
					+(workCodeMatch.ListSeveral.Count>countNamed ? " and "+(workCodeMatch.ListSeveral.Count-countNamed).ToString(CultureInfo.CurrentCulture)+" more" : "")+".";
			}
			else if(isSeveral) {
				noteNone="Your Auto Codes and buttons give several codes.";
			}
			Set(cell,"",WorkCodeOrigin.None,noteSaved+noteNone,isDoubted:false);
		}

		private static void Set(Cell cell,string procCode,WorkCodeOrigin origin,string note,bool isDoubted) {
			cell.ProcCode=procCode;
			cell.Origin=origin;
			cell.Note=note;
			cell.IsDoubted=isDoubted;
		}
		#endregion Filling in

		#region Rows
		///<summary>What has no code first, then what is not sure, then the rest; within each in the order of WorkWords.</summary>
		public List<WorkCodeRow> GetRows() {
			return Join(_listCells.ConvertAll(x => new WorkCodeRow(x.Word,With(x.Case,x.ProcCode),x.Origin,x.Note,x.IsDoubted)))
				.OrderBy(x => x.Choice.ProcCode=="" ? 0 : (x.IsDoubted ? 1 : 2)).ToList();
		}

		///<summary>What Save writes: the codes of the page as it is, in as few choices as say the same.</summary>
		public WorkCodeChoices GetChoices() {
			return GetChoices(_listCells.FindAll(x => x.ProcCode!=""));
		}

		private static WorkCodeChoices GetChoices(List<Cell> listCells) {
			return new WorkCodeChoices(Join(listCells.ConvertAll(x => new WorkCodeRow(x.Word,With(x.Case,x.ProcCode),WorkCodeOrigin.None,"",false))).Select(x => x.Choice));
		}

		private static WorkCodeChoice With(WorkCodeChoice choice,string procCode) {
			return new WorkCodeChoice(choice.WorkKey,procCode,choice.SurfaceCount,choice.Position,choice.Arch,choice.Dentition);
		}

		///<summary>Rows that say the same in every value of one condition are one row without it.</summary>
		private static List<WorkCodeRow> Join(List<WorkCodeRow> listRows) {
			listRows=Join(listRows,x => _arrayDentitions.Length,x => x.Dentition!=WorkDentition.Any,x => new WorkCodeChoice(x.WorkKey,x.ProcCode,x.SurfaceCount,x.Position,x.Arch));
			listRows=Join(listRows,x => (x.CodeFacts&WorkCodeFacts.ToothType)!=0 ? _arrayToothTypes.Length : _arrayPositions.Length,x => x.Position!=WorkPosition.Any,
				x => new WorkCodeChoice(x.WorkKey,x.ProcCode,x.SurfaceCount,WorkPosition.Any,x.Arch,x.Dentition));
			listRows=Join(listRows,x => _arrayAllCounts.Length,x => x.SurfaceCount!=0,x => new WorkCodeChoice(x.WorkKey,x.ProcCode,0,x.Position,x.Arch,x.Dentition));
			return Join(listRows,x => _arrayArches.Length,x => x.Arch!="",x => new WorkCodeChoice(x.WorkKey,x.ProcCode,x.SurfaceCount,x.Position,"",x.Dentition));
		}

		private static List<WorkCodeRow> Join(List<WorkCodeRow> listRows,Func<WorkWord,int> funcCount,Func<WorkCodeChoice,bool> funcHas,Func<WorkCodeChoice,WorkCodeChoice> funcWithout) {
			List<WorkCodeRow> listJoined=new List<WorkCodeRow>();
			foreach(IGrouping<string,WorkCodeRow> grouping in listRows.GroupBy(x => funcHas(x.Choice) ? Describe(new WorkCodeRow(x.Word,funcWithout(x.Choice),x.Origin,x.Note,x.IsDoubted))
				: "alone "+Describe(x)))
			{
				WorkCodeRow rowFirst=grouping.First();
				if(funcHas(rowFirst.Choice) && grouping.Count()==funcCount(rowFirst.Word)) {
					listJoined.Add(new WorkCodeRow(rowFirst.Word,funcWithout(rowFirst.Choice),rowFirst.Origin,rowFirst.Note,rowFirst.IsDoubted));
					continue;
				}
				listJoined.AddRange(grouping);
			}
			//In the order they were in: a joined row stands where its first was.
			return listJoined.OrderBy(x => listRows.FindIndex(y => y.Word==x.Word && IsWithin(y.Choice,x.Choice))).ToList();
		}

		private static string Describe(WorkCodeRow row) {
			return new WorkCodeChoices(new[] { row.Choice }).ToText()+"/"+row.Origin+"/"+row.IsDoubted+"/"+row.Note;
		}

		///<summary>Every tooth and surface of the case is one of the row's.</summary>
		private static bool IsWithin(WorkCodeChoice workCase,WorkCodeChoice conditions) {
			return workCase.WorkKey==conditions.WorkKey && (conditions.SurfaceCount==0 || conditions.SurfaceCount==workCase.SurfaceCount)
				&& (conditions.Position==WorkPosition.Any || conditions.Position==workCase.Position) && (conditions.Arch=="" || conditions.Arch==workCase.Arch)
				&& (conditions.Dentition==WorkDentition.Any || conditions.Dentition==workCase.Dentition);
		}
		#endregion Rows

		#region By hand
		///<summary>The code picked for every case within these conditions; its ProcCode "" takes the code away.</summary>
		public void SetCode(WorkCodeChoice choice) {
			IsChangedByHand=true;
			foreach(Cell cell in _listCells.Where(x => IsWithin(x.Case,choice))) {
				Set(cell,choice.ProcCode,choice.ProcCode=="" ? WorkCodeOrigin.None : WorkCodeOrigin.Picked,choice.ProcCode=="" ? "Taken away." : "",isDoubted:false);
			}
		}

		///<summary>procCode: a code of the practice's list; "" for a finding that is a line in the note only.</summary>
		public void SetFindingCode(string procCode) {
			IsChangedByHand|=procCode!=FindingCode;
			FindingCode=procCode;
		}

		///<summary>The values a condition of this kind of work can have, for the window that picks a code; one alone when the code does not depend on it.</summary>
		public static IReadOnlyList<WorkPosition> GetPositions(WorkWord workWord) {
			return GetCases(workWord).Select(x => x.Position).Distinct().ToList();
		}

		///<summary>Why this code cannot be the one of these cases, "" when it can.</summary>
		public string GetCodeProblem(WorkCodeChoice choice) {
			ProcedureCode? procedureCode=_practiceCodes.GetCode(choice.ProcCode);
			if(procedureCode==null || !_practiceCodes.CanEnter(procedureCode.CodeNum)) {
				return "This code is not in your list, or its category is hidden.";
			}
			WorkWord workWord=WorkWords.Find(choice.WorkKey)!;
			string toothNum=GetTeeth(workWord,choice)[0];
			int count=(workWord.CodeFacts&WorkCodeFacts.SurfaceCount)==0 ? 0 : Math.Max(1,choice.SurfaceCount);
			string area=workWord.Area==WorkArea.Quadrant ? "UR" : workWord.Area==WorkArea.Arch ? "U" : "";
			bool isFit=ConditionCodes.IsAreaFit(procedureCode.TreatArea,toothNum,area,GetSurfaces(count,toothNum),"")
				|| (workWord.Area==WorkArea.Arch && procedureCode.TreatArea==TreatmentArea.ToothRange) || (workWord.Area==WorkArea.Mouth && procedureCode.TreatArea==TreatmentArea.Arch);
			return isFit ? "" : "This code is entered for "+GetAreaName(procedureCode.TreatArea)+", and "+workWord.Name.ToLowerInvariant()+" is said of "+GetAreaName(workWord.Area)+".";
		}

		private static string GetAreaName(TreatmentArea treatmentArea) {
			switch(treatmentArea) {
				case TreatmentArea.Surf:
					return "surfaces of a tooth";
				case TreatmentArea.Tooth:
					return "a tooth";
				case TreatmentArea.Quad:
					return "a quadrant";
				case TreatmentArea.Sextant:
					return "a sextant";
				case TreatmentArea.Arch:
					return "an arch";
				case TreatmentArea.ToothRange:
					return "a range of teeth";
				default:
					return "the mouth";
			}
		}

		private static string GetAreaName(WorkArea workArea) {
			switch(workArea) {
				case WorkArea.Surfaces:
					return "surfaces of a tooth";
				case WorkArea.Arch:
					return "an arch";
				case WorkArea.Quadrant:
					return "a quadrant";
				case WorkArea.Mouth:
					return "the mouth";
				default:
					return "a tooth";
			}
		}
		#endregion By hand

		///<summary>Saves the page for the practice. True when something changed. Throws an ApplicationException to show, changing nothing, as WorkCodeChoices.Save does.</summary>
		public bool Save() {
			return WorkCodeChoices.Save(GetChoices(),FindingCode);
		}
	}
}

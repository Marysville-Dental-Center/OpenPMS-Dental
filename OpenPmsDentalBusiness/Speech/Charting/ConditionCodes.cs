// From a spoken kind of work, its tooth and its surfaces to the practice's own procedure code (SCRIBE-2; docs/specs/scribe-structured-entry.md, section 4;
// docs/port-notes/SCRIBE-2.md). In this order: the practice's saved choice; what the practice's AutoCodes, procedure buttons and quick buttons of that very name decide,
// when they all decide the same; none. No code is known here, and none is ever taken because it is the nearest: AutoCodeItems.GetCodeNum gives an AutoCode's first code
// when no condition is met, this gives none.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>Where an item's code comes from.</summary>
	public enum WorkCodeSource {
		None,
		///<summary>The practice's saved choice for the word.</summary>
		SavedChoice,
		///<summary>The practice's AutoCodes and buttons.</summary>
		PracticeSetup,
		///<summary>The practice's code for a finding without treatment.</summary>
		FindingCode,
		///<summary>Picked for this item with the procedure code list.</summary>
		Picked,
		///<summary>The draft of a dictated treatment chose it from the practice's list (SCRIBE-4).</summary>
		Draft,
	}

	public enum WorkCodeProblem {
		None,
		///<summary>"No code for 'veneer'".</summary>
		NoCode,
		///<summary>The practice's AutoCodes and buttons of that name give different codes.</summary>
		SeveralCodes,
		///<summary>A filling whose surfaces were not said.</summary>
		SurfacesNotSaid,
		///<summary>Of a bridge whose material was not said (owner, 2026-12-22): asked, whatever the practice's buttons say.</summary>
		MaterialNotSaid,
	}

	///<summary>The answer for one item.</summary>
	public sealed class WorkCode {
		///<summary>procedurecode.CodeNum, 0 when there is none.</summary>
		public long CodeNum { get; internal set; }
		public WorkCodeSource Source { get; internal set; }
		public WorkCodeProblem Problem { get; internal set; }
	}

	///<summary>What of the practice's setup decides codes, as it was when it was loaded. Tests make their own.</summary>
	public sealed class PracticeCodes {
		public List<ProcedureCode> ListProcedureCodes=new List<ProcedureCode>();
		///<summary>CodeNums of codes in hidden categories.</summary>
		public HashSet<long> HashSetCodeNumsHidden=new HashSet<long>();
		///<summary>Those not hidden.</summary>
		public List<AutoCode> ListAutoCodes=new List<AutoCode>();
		///<summary>In the order AutoCodeItems.GetCodeNum goes through them.</summary>
		public List<AutoCodeItem> ListAutoCodeItems=new List<AutoCodeItem>();
		public List<AutoCodeCond> ListAutoCodeConds=new List<AutoCodeCond>();
		public List<ProcButton> ListProcButtons=new List<ProcButton>();
		public List<ProcButtonItem> ListProcButtonItems=new List<ProcButtonItem>();
		public List<ProcButtonQuick> ListProcButtonQuicks=new List<ProcButtonQuick>();

		///<summary>From the program's caches; the quick buttons, which have none, from the database.</summary>
		public static PracticeCodes Load() {
			PracticeCodes practiceCodes=new PracticeCodes {
				ListProcedureCodes=ProcedureCodes.GetListDeep(),
				ListAutoCodes=AutoCodes.GetListDeep(isShort:true),
				ListProcButtons=ProcButtons.GetDeepCopy(),
				ListProcButtonQuicks=ProcButtonQuicks.GetAll(),
			};
			practiceCodes.HashSetCodeNumsHidden=new HashSet<long>(practiceCodes.ListProcedureCodes.Where(x => Defs.GetHidden(DefCat.ProcCodeCats,x.ProcCat)).Select(x => x.CodeNum));
			practiceCodes.ListAutoCodeItems=practiceCodes.ListAutoCodes.SelectMany(x => AutoCodeItems.GetListForCode(x.AutoCodeNum)).ToList();
			practiceCodes.ListAutoCodeConds=practiceCodes.ListAutoCodeItems.SelectMany(x => AutoCodeConds.GetListForItem(x.AutoCodeItemNum)).ToList();
			foreach(ProcButton procButton in practiceCodes.ListProcButtons) {
				practiceCodes.ListProcButtonItems.AddRange(ProcButtonItems.GetCodeNumListForButton(procButton.ProcButtonNum)
					.Select(x => new ProcButtonItem { ProcButtonNum=procButton.ProcButtonNum,CodeNum=x }));
				practiceCodes.ListProcButtonItems.AddRange(ProcButtonItems.GetAutoListForButton(procButton.ProcButtonNum)
					.Select(x => new ProcButtonItem { ProcButtonNum=procButton.ProcButtonNum,AutoCodeNum=x }));
			}
			return practiceCodes;
		}

		public ProcedureCode? GetCode(long codeNum) {
			return codeNum==0 ? null : ListProcedureCodes.Find(x => x.CodeNum==codeNum);
		}

		public ProcedureCode? GetCode(string procCode) {
			return procCode=="" ? null : ListProcedureCodes.Find(x => string.Equals(x.ProcCode,procCode,StringComparison.OrdinalIgnoreCase));
		}

		///<summary>In the practice's list, and not in a hidden category: the codes that can be entered from the Chart.</summary>
		public bool CanEnter(long codeNum) {
			return GetCode(codeNum)!=null && !HashSetCodeNumsHidden.Contains(codeNum);
		}
	}

	///<summary>See the head of this file.</summary>
	public sealed partial class ConditionCodes {
		private readonly PracticeCodes _practiceCodes;
		private readonly string _findingCode;

		public WorkCodeChoices Choices { get; private set; }

		///<summary>The practice's code for findings, as it was read; "" for none.</summary>
		public string FindingCode {
			get {
				return _findingCode;
			}
		}

		public PracticeCodes PracticeCodes {
			get {
				return _practiceCodes;
			}
		}

		public ConditionCodes(PracticeCodes practiceCodes,WorkCodeChoices workCodeChoices,string findingCode="") {
			_practiceCodes=practiceCodes;
			_findingCode=findingCode;
			Choices=workCodeChoices;
		}

		///<summary>From the program's caches.</summary>
		public static ConditionCodes Load() {
			return new ConditionCodes(PracticeCodes.Load(),WorkCodeChoices.Load(),WorkCodeChoices.LoadFindingCode());
		}

		///<summary>Remember: this code for this kind of work from now on, on every computer. Throws as WorkCodeChoices.Save does; then it holds for nothing.</summary>
		public void Remember(WorkFacts workFacts,long codeNum) {
			ProcedureCode? procedureCode=_practiceCodes.GetCode(codeNum);
			if(procedureCode==null) {
				throw new ArgumentException("No such procedure code.",nameof(codeNum));
			}
			WorkCodeChoices workCodeChoices=Choices.With(WorkCodeChoice.Create(workFacts,procedureCode.ProcCode));
			WorkCodeChoices.Save(workCodeChoices);
			Choices=workCodeChoices;
		}

		///<summary>The code for a finding, 0 when the practice has none or it cannot be entered: the finding is then a line in the note only.</summary>
		public WorkCode GetForFinding() {
			ProcedureCode? procedureCode=_practiceCodes.GetCode(_findingCode);
			if(procedureCode==null || !_practiceCodes.CanEnter(procedureCode.CodeNum)) {
				return new WorkCode();
			}
			return new WorkCode { CodeNum=procedureCode.CodeNum,Source=WorkCodeSource.FindingCode };
		}

		///<summary>The code for existing work. surfaces are fitted to the tooth, as the database has them. willBeMissing: the tooth is missing, for a bridge's codes.</summary>
		public WorkCode GetForWork(string workKey,string toothNum,string arch,string surfaces,bool willBeMissing,int age) {
			WorkWord? workWord=WorkWords.Find(workKey);
			if(workWord==null) {
				return new WorkCode { Problem=WorkCodeProblem.NoCode };
			}
			if(workWord.Area==WorkArea.Surfaces && surfaces=="") {
				return new WorkCode { Problem=WorkCodeProblem.SurfacesNotSaid };
			}
			if(workWord.IsCodeAsked) {
				return new WorkCode { Problem=workWord.BridgeRole==BridgeRole.None ? WorkCodeProblem.NoCode : WorkCodeProblem.MaterialNotSaid };
			}
			string surfacesClaim=Tooth.IsValidDB(toothNum) ? Tooth.SurfTidyForClaims(surfaces,toothNum) : "";
			string procCode=Choices.Find(new WorkFacts(workKey,toothNum,arch,surfacesClaim.Length));
			ProcedureCode? procedureCode=_practiceCodes.GetCode(procCode);
			if(procedureCode!=null && _practiceCodes.CanEnter(procedureCode.CodeNum)) {
				return new WorkCode { CodeNum=procedureCode.CodeNum,Source=WorkCodeSource.SavedChoice };
			}
			return GetFromSetup(workWord,toothNum,arch,surfacesClaim,willBeMissing,age);
		}

		///<summary>What the practice's AutoCodes and buttons decide, without its saved choices. surfaces: as they are counted for a claim.</summary>
		internal WorkCode GetFromSetup(WorkWord workWord,string toothNum,string arch,string surfacesClaim,bool willBeMissing,int age) {
			if(workWord.BridgeRole!=BridgeRole.None) {
				willBeMissing=workWord.BridgeRole==BridgeRole.Pontic;//said, so not looked up
			}
			//For an arch the program's Auto Codes are asked with a tooth of it, as the Chart does.
			string toothNumAuto=arch=="" ? toothNum : (arch=="U" ? "1" : "32");
			HashSet<long> hashSetCodeNums=new HashSet<long>();
			foreach(AutoCode autoCode in _practiceCodes.ListAutoCodes) {
				if(IsNamedFor(autoCode.Description,workWord)) {
					hashSetCodeNums.UnionWith(GetMet(autoCode.AutoCodeNum,toothNumAuto,surfacesClaim,willBeMissing,age));
				}
			}
			foreach(ProcButton procButton in _practiceCodes.ListProcButtons) {
				List<ProcButtonItem> listItems=_practiceCodes.ListProcButtonItems.FindAll(x => x.ProcButtonNum==procButton.ProcButtonNum);
				if(listItems.Count!=1 || !IsNamedFor(procButton.Description,workWord)) {
					continue;//a button of several codes (a crown and its delivery) does not say which is the crown
				}
				if(listItems[0].AutoCodeNum==0) {
					hashSetCodeNums.Add(listItems[0].CodeNum);
				}
				else {
					hashSetCodeNums.UnionWith(GetMet(listItems[0].AutoCodeNum,toothNumAuto,surfacesClaim,willBeMissing,age));
				}
			}
			hashSetCodeNums.UnionWith(GetFromQuickButtons(workWord,toothNum,surfacesClaim));
			hashSetCodeNums.RemoveWhere(x => !_practiceCodes.CanEnter(x));
			if(hashSetCodeNums.Count!=1) {
				return new WorkCode { Problem=hashSetCodeNums.Count==0 ? WorkCodeProblem.NoCode : WorkCodeProblem.SeveralCodes };
			}
			return new WorkCode { CodeNum=hashSetCodeNums.First(),Source=WorkCodeSource.PracticeSetup };
		}

		///<summary>The code the practice's AutoCodes suggest in the place of this one, as the Chart asks after an entry (AutoCodeItems.VerifyCode); the same code when they
		///suggest none.</summary>
		public long GetRecommended(long codeNum,string toothNum,string arch,string surfaces,bool willBeMissing,int age) {
			AutoCodeItem? autoCodeItem=_practiceCodes.ListAutoCodeItems.FindLast(x => x.CodeNum==codeNum);
			AutoCode? autoCode=autoCodeItem==null ? null : _practiceCodes.ListAutoCodes.Find(x => x.AutoCodeNum==autoCodeItem.AutoCodeNum);
			ProcedureCode? procedureCode=_practiceCodes.GetCode(codeNum);
			if(autoCode==null || autoCode.LessIntrusive || procedureCode==null
				|| procedureCode.TreatArea==TreatmentArea.Mouth || procedureCode.TreatArea==TreatmentArea.None || procedureCode.TreatArea==TreatmentArea.Quad
				|| procedureCode.TreatArea==TreatmentArea.Sextant)
			{
				return codeNum;
			}
			string toothNumAuto=arch=="" ? toothNum : (arch=="U" ? "1" : "32");
			string surfacesClaim=Tooth.IsValidDB(toothNum) ? Tooth.SurfTidyForClaims(surfaces,toothNum) : "";
			List<long> listMet=GetMet(autoCode.AutoCodeNum,toothNumAuto,surfacesClaim,willBeMissing,age);
			return listMet.Count==0 || listMet.Contains(codeNum) ? codeNum : listMet[0];
		}

		///<summary>The codes of an AutoCode whose conditions are all met, in its order.</summary>
		private List<long> GetMet(long autoCodeNum,string toothNum,string surfaces,bool willBeMissing,int age) {
			return _practiceCodes.ListAutoCodeItems.FindAll(x => x.AutoCodeNum==autoCodeNum)
				.FindAll(x => _practiceCodes.ListAutoCodeConds.FindAll(y => y.AutoCodeItemNum==x.AutoCodeItemNum)
					.TrueForAll(y => AutoCodeConds.ConditionIsMet(y.Cond,toothNum,surfaces,isAdditional:false,willBeMissing,age)))
				.ConvertAll(x => x.CodeNum);
		}

		///<summary>The name is this kind of work's and nothing else; an AutoCode named for a bridge ("PFM Bridge") gives its pontics and retainers.</summary>
		private static bool IsNamedFor(string? name,WorkWord workWord) {
			WorkWord? workWordNamed=WorkWords.FindByName(name);
			return workWordNamed!=null && (workWordNamed==workWord
				|| (workWordNamed.Area==WorkArea.Bridge && workWord.BridgeRole!=BridgeRole.None && workWordNamed.Material==workWord.Material));
		}

		///<summary>A quick button named for the kind ("Sealant"), or one for just these surfaces ("MO") under a label that names it ("Amalgam", "Post. Composite").</summary>
		private IEnumerable<long> GetFromQuickButtons(WorkWord workWord,string toothNum,string surfaces) {
			string label="";
			foreach(ProcButtonQuick procButtonQuick in _practiceCodes.ListProcButtonQuicks.OrderBy(x => x.YPos).ThenBy(x => x.ItemOrder)) {
				if(procButtonQuick.IsLabel) {
					label=procButtonQuick.Description??"";
					continue;
				}
				string surfacesButton=OrderSurfaces(Tooth.IsValidDB(toothNum) ? Tooth.SurfTidyForClaims(procButtonQuick.Surf,toothNum) : procButtonQuick.Surf??"");
				bool isForSurfaces=surfacesButton==OrderSurfaces(surfaces);
				bool isNamed=IsNamedFor(procButtonQuick.Description,workWord) && (string.IsNullOrWhiteSpace(procButtonQuick.Surf) || isForSurfaces);
				bool isUnderLabel=WorkWords.FindByName(procButtonQuick.Description)==null && !string.IsNullOrWhiteSpace(procButtonQuick.Surf) && isForSurfaces
					&& IsLabelFor(label,workWord,toothNum);
				if(!isNamed && !isUnderLabel) {
					continue;
				}
				ProcedureCode? procedureCode=_practiceCodes.GetCode(procButtonQuick.CodeValue??"");
				if(procedureCode!=null) {
					yield return procedureCode.CodeNum;
				}
			}
		}

		private static bool IsLabelFor(string label,WorkWord workWord,string toothNum) {
			List<string> listWords=SpokenDental.Tokenize(label).ConvertAll(x => x.Text);
			if(listWords.Count>1) {
				bool isPosterior=listWords[0]=="post" || listWords[0]=="posterior";
				bool isAnterior=listWords[0]=="ant" || listWords[0]=="anterior";
				if((isPosterior && !Tooth.IsPosterior(toothNum)) || (isAnterior && !Tooth.IsAnterior(toothNum))) {
					return false;
				}
				if(isPosterior || isAnterior) {
					listWords.RemoveAt(0);
				}
			}
			return IsNamedFor(string.Join(" ",listWords),workWord);
		}

		private static string OrderSurfaces(string surfaces) {
			return new string(surfaces.ToUpperInvariant().Distinct().OrderBy(x => x).ToArray());
		}

		///<summary>True when the code's treatment area has all it needs in a procedure of this place, and nothing said is lost in it: a tooth code for a crown said of a tooth,
		///never a code of the whole mouth.</summary>
		public static bool IsAreaFit(TreatmentArea treatmentArea,string toothNum,string area,string surfaces,string toothRange) {
			bool isOfTooth=toothNum!="";
			if(!ChartModules.IsToothSelectionValidForTxArea(treatmentArea,toothNum,isOfTooth ? surfaces : area,toothRange)) {
				return false;
			}
			switch(treatmentArea) {
				case TreatmentArea.Surf:
				case TreatmentArea.Tooth:
					return isOfTooth;
				case TreatmentArea.Quad:
					return area.Length==2;
				case TreatmentArea.Arch:
				case TreatmentArea.ToothRange:
					return area.Length==1;
				case TreatmentArea.Sextant:
					return false;
				default:
					return !isOfTooth && area.Length<2;
			}
		}
	}
}

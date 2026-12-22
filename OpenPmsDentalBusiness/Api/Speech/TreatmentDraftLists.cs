// SCRIBE-4 (docs/specs/scribe-structured-entry.md, section 6; scribing.md, 7.1): the practice's lists a dictated treatment's draft chooses from. They are read from the
// program's caches and take no patient: every word is the practice's own. The same lists are the same text every time (each in an order of its own), so the language model
// provider's cache serves them. The API's bounds are kept: descriptions are shortened first, and then the codes least likely to be said are left out, which GetLeftOutText says.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Speech.Charting;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>Immutable. What was sent is kept with the request: the draft is checked against it.</summary>
	public sealed class TreatmentDraftLists {
		///<summary>The API's bounds (SpeechDraftContext).</summary>
		public const int MaxCodes=3000;
		public const int MaxDefinitions=200;
		public const int MaxCharacters=500000;
		private const int _maxProcCode=15;
		private const int _maxAbbreviation=50;
		private const int _maxDescription=255;
		private const int _maxName=255;
		///<summary>Tried in this order until the text fits.</summary>
		private static readonly int[] _arrayDescriptionLengths={ _maxDescription,120,80 };
		private readonly HashSet<long> _hashSetCodeNums;
		private readonly HashSet<long> _hashSetPriorities;
		private readonly HashSet<long> _hashSetPrognoses;

		public SpeechDraftContext Context { get; }
		public ToothNumberingNomenclature Numbering { get; }
		///<summary>Codes of the practice that are not hidden and were not sent.</summary>
		public int CountLeftOut { get; }
		///<summary>Characters in all, as the API counts them.</summary>
		public int CountCharacters { get; }

		private TreatmentDraftLists(SpeechDraftContext speechDraftContext,ToothNumberingNomenclature numbering,int countLeftOut,int countCharacters) {
			Context=speechDraftContext;
			Numbering=numbering;
			CountLeftOut=countLeftOut;
			CountCharacters=countCharacters;
			_hashSetCodeNums=speechDraftContext.ProcedureCodes!.Select(x => x.CodeNum!.Value).ToHashSet();
			_hashSetPriorities=speechDraftContext.Priorities!.Select(x => x.DefNum).ToHashSet();
			_hashSetPrognoses=speechDraftContext.Prognoses!.Select(x => x.DefNum).ToHashSet();
		}

		///<summary>From the program's caches, as they are now.</summary>
		public static TreatmentDraftLists Load() {
			return Create(PracticeCodes.Load(),Defs.GetDefsForCategory(DefCat.TxPriorities,true),Defs.GetDefsForCategory(DefCat.Prognosis,true),WorkCodeChoices.LoadFindingCode(),
				(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers));
		}

		///<summary>findingCode: the practice's code for a finding without treatment, or "".</summary>
		public static TreatmentDraftLists Create(PracticeCodes practiceCodes,IEnumerable<Def> listPriorities,IEnumerable<Def> listPrognoses,string findingCode,
			ToothNumberingNomenclature numbering)
		{
			ProcedureCode? procedureCodeFinding=practiceCodes.GetCode(findingCode);
			SpeechDraftContext speechDraftContext=new SpeechDraftContext { ToothNumbering=DictationDraftRequest.GetNumbering(numbering),
				Priorities=GetDefinitions(listPriorities),Prognoses=GetDefinitions(listPrognoses),
				ConditionCodeNum=procedureCodeFinding!=null && practiceCodes.CanEnter(procedureCodeFinding.CodeNum) ? procedureCodeFinding.CodeNum : (long?)null };
			int countOther=speechDraftContext.Priorities.Concat(speechDraftContext.Prognoses).Sum(x => x.ItemName.Length);
			List<ProcedureCode> listCodes=practiceCodes.ListProcedureCodes.Where(x => x.CodeNum>0 && CanBeSaid(x) && !practiceCodes.HashSetCodeNumsHidden.Contains(x.CodeNum))
				.OrderBy(x => x.CodeNum).ToList();
			int countAll=listCodes.Count;
			if(countAll>MaxCodes) {
				listCodes=OrderByUse(listCodes,practiceCodes).Take(MaxCodes).ToList();
			}
			List<SpeechDraftContextProcedureCodesItem> listItems=new List<SpeechDraftContextProcedureCodesItem>();
			foreach(int maxDescription in _arrayDescriptionLengths) {
				listItems=listCodes.ConvertAll(x => GetItem(x,maxDescription));
				if(countOther+listItems.Sum(x => CountOf(x))<=MaxCharacters) {
					break;
				}
			}
			if(countOther+listItems.Sum(x => CountOf(x))>MaxCharacters) {//not with the API's bound of 3000 codes; kept for a bound that changes
				listItems=OrderByUse(listCodes,practiceCodes).Select(x => GetItem(x,_arrayDescriptionLengths[^1])).ToList();
				while(countOther+listItems.Sum(x => CountOf(x))>MaxCharacters) {
					listItems.RemoveRange(listItems.Count-Math.Min(100,listItems.Count),Math.Min(100,listItems.Count));
				}
			}
			speechDraftContext.ProcedureCodes=listItems.OrderBy(x => x.CodeNum).ToList();
			return new TreatmentDraftLists(speechDraftContext,numbering,countAll-listItems.Count,countOther+listItems.Sum(x => CountOf(x)));
		}

		public bool HasCode(long codeNum) {
			return _hashSetCodeNums.Contains(codeNum);
		}

		public bool HasPriority(long defNum) {
			return _hashSetPriorities.Contains(defNum);
		}

		public bool HasPrognosis(long defNum) {
			return _hashSetPrognoses.Contains(defNum);
		}

		///<summary>For staff, when codes were left out; "" otherwise.</summary>
		public string GetLeftOutText() {
			return CountLeftOut==0 ? "" : CountLeftOut+" "+Lans.g("Dictation","of the practice's procedure codes could not be sent, because there are too many. Hide the categories of codes "
				+"that are not used, or pick such a code by hand.");
		}

		///<summary>Not the program's own (~GRP~ and the like), and not a Canadian lab fee, which is charted with its procedure.</summary>
		private static bool CanBeSaid(ProcedureCode procedureCode) {
			return !string.IsNullOrWhiteSpace(procedureCode.ProcCode) && procedureCode.ProcCode.Length<=_maxProcCode && procedureCode.ProcCode[0]!='~' && !procedureCode.IsCanadianLab;
		}

		///<summary>With more codes than the API takes: those the practice set up on buttons and in Auto Codes come first, then those that look like CDT codes, then the others (medical
		///codes, as a rule).</summary>
		private static IEnumerable<ProcedureCode> OrderByUse(IEnumerable<ProcedureCode> listCodes,PracticeCodes practiceCodes) {
			HashSet<long> hashSetCodeNums=practiceCodes.ListAutoCodeItems.Select(x => x.CodeNum).Concat(practiceCodes.ListProcButtonItems.Select(x => x.CodeNum)).ToHashSet();
			HashSet<string> hashSetProcCodes=practiceCodes.ListProcButtonQuicks.Select(x => x.CodeValue??"").ToHashSet(StringComparer.OrdinalIgnoreCase);
			return listCodes.OrderBy(x => hashSetCodeNums.Contains(x.CodeNum) || hashSetProcCodes.Contains(x.ProcCode) ? 0 : (Regex.IsMatch(x.ProcCode,"^D[0-9]{4}") ? 1 : 2))
				.ThenBy(x => x.ProcCode,StringComparer.Ordinal).ThenBy(x => x.CodeNum);
		}

		private static SpeechDraftContextProcedureCodesItem GetItem(ProcedureCode procedureCode,int maxDescription) {
			return new SpeechDraftContextProcedureCodesItem { CodeNum=procedureCode.CodeNum,ProcCode=procedureCode.ProcCode,AbbrDesc=GetText(procedureCode.AbbrDesc,_maxAbbreviation),
				Descript=GetText(procedureCode.Descript,maxDescription),TreatArea=procedureCode.TreatArea==TreatmentArea.None ? null : procedureCode.TreatArea.ToString() };
		}

		private static int CountOf(SpeechDraftContextProcedureCodesItem item) {
			return item.ProcCode.Length+(item.AbbrDesc?.Length??0)+(item.Descript?.Length??0)+(item.TreatArea?.Length??0);
		}

		///<summary>In the practice's order, which means something.</summary>
		private static List<SpeechDraftDefinition> GetDefinitions(IEnumerable<Def> listDefs) {
			return listDefs.Where(x => x.DefNum>0 && !x.IsHidden && GetText(x.ItemName,_maxName)!=null).OrderBy(x => x.ItemOrder).ThenBy(x => x.DefNum).Take(MaxDefinitions)
				.Select(x => new SpeechDraftDefinition { DefNum=x.DefNum,ItemName=GetText(x.ItemName,_maxName)! }).ToList();
		}

		private static string? GetText(string? text,int maxLength) {
			string line=DictationDraftRequest.Cut(DictationDraftRequest.CleanLine(text??""),maxLength);
			return line=="" ? null : line;
		}

		public override string ToString() {
			return nameof(TreatmentDraftLists)+" "+Context.ProcedureCodes!.Count.ToString(CultureInfo.InvariantCulture);
		}
	}
}

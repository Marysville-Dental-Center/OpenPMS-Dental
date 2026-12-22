// What the practice's AutoCodes say of the code of a dictated treatment (SCRIBE-4; docs/specs/scribing.md, 7.1): the program's own code wins where they decide it. Read strictly, as
// SCRIBE-2 does: an AutoCode none of whose items' conditions are all met decides nothing (AutoCodeItems.GetCodeNum gives its first code then, which is a guess).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	public enum AutoCodeAnswer {
		///<summary>The code is in no AutoCode, or in one the practice set not to ask (LessIntrusive), or its treatment area has none.</summary>
		NotDecided,
		Same,
		///<summary>Another code of its AutoCode is the one for this tooth and these surfaces.</summary>
		Other,
		///<summary>No code of its AutoCode is for this tooth and these surfaces.</summary>
		None,
	}

	public sealed partial class ConditionCodes {
		///<summary>As the Chart asks after an entry (AutoCodeItems.GetRecommendedCodeNum), for a code not entered yet. arch: U or L for a code of an arch or a tooth range.</summary>
		public AutoCodeAnswer Decide(long codeNum,string toothNum,string arch,string surfaces,bool willBeMissing,int age,out long codeNumDecided) {
			codeNumDecided=codeNum;
			ProcedureCode? procedureCode=_practiceCodes.GetCode(codeNum);
			//Of a code in several AutoCodes the program's cache keeps the last one.
			AutoCodeItem? autoCodeItem=_practiceCodes.ListAutoCodeItems.FindLast(x => x.CodeNum==codeNum);
			AutoCode? autoCode=autoCodeItem==null ? null : _practiceCodes.ListAutoCodes.Find(x => x.AutoCodeNum==autoCodeItem.AutoCodeNum);
			if(procedureCode==null || autoCode==null || autoCode.LessIntrusive || procedureCode.TreatArea==TreatmentArea.Mouth || procedureCode.TreatArea==TreatmentArea.None
				|| procedureCode.TreatArea==TreatmentArea.Quad || procedureCode.TreatArea==TreatmentArea.Sextant)
			{
				return AutoCodeAnswer.NotDecided;
			}
			string toothNumAuto=arch=="" ? toothNum : (arch=="U" ? "1" : "32");
			if(toothNumAuto=="") {
				return AutoCodeAnswer.NotDecided;
			}
			string surfacesClaim=arch=="" ? Tooth.SurfTidyForClaims(surfaces,toothNum) : "";
			List<long> listMet=GetMetOf(autoCode.AutoCodeNum,toothNumAuto,surfacesClaim,isAdditional:false,willBeMissing,age);
			//Whether it is the first of several or an additional one is not known here: the code for either is right.
			if(listMet.Contains(codeNum) || GetMetOf(autoCode.AutoCodeNum,toothNumAuto,surfacesClaim,isAdditional:true,willBeMissing,age).Contains(codeNum)) {
				return AutoCodeAnswer.Same;
			}
			listMet.RemoveAll(x => !_practiceCodes.CanEnter(x));
			if(listMet.Count==0) {
				return AutoCodeAnswer.None;
			}
			codeNumDecided=listMet[0];//the Chart's own choice among several
			return AutoCodeAnswer.Other;
		}

		private List<long> GetMetOf(long autoCodeNum,string toothNum,string surfaces,bool isAdditional,bool willBeMissing,int age) {
			return _practiceCodes.ListAutoCodeItems.FindAll(x => x.AutoCodeNum==autoCodeNum && GetConditions(x).TrueForAll(
				y => AutoCodeConds.ConditionIsMet(y,toothNum,surfaces,isAdditional,willBeMissing,age))).ConvertAll(x => x.CodeNum);
		}

		private List<AutoCondition> GetConditions(AutoCodeItem autoCodeItem) {
			return _practiceCodes.ListAutoCodeConds.FindAll(x => x.AutoCodeItemNum==autoCodeItem.AutoCodeItemNum).ConvertAll(x => x.Cond);
		}

		///<summary>Two codes of one kind of work, as the practice's AutoCodes group them: a filling of two and of three surfaces.</summary>
		public bool AreInOneAutoCode(long codeNum,long codeNumOther) {
			return _practiceCodes.ListAutoCodeItems.Where(x => x.CodeNum==codeNum).Select(x => x.AutoCodeNum)
				.Intersect(_practiceCodes.ListAutoCodeItems.Where(x => x.CodeNum==codeNumOther).Select(x => x.AutoCodeNum)).Any();
		}

		///<summary>Whether the code is of this kind of work, by how the tooth chart draws it, else by what its own texts name; null when neither says.</summary>
		public static bool? IsOfWork(ProcedureCode procedureCode,WorkWord workWord) {
			ToothPaintingType[] arrayPainted=WorkCodeMatcher.GetPainted(workWord);
			if(arrayPainted.Length>0 && procedureCode.PaintType!=ToothPaintingType.None) {
				return arrayPainted.Contains(procedureCode.PaintType);
			}
			List<WorkWord> listNamed=GetWorksNamed(procedureCode);
			return listNamed.Count==0 ? (bool?)null : listNamed.Exists(x => x.Key==workWord.Key || WorkCodeMatcher.GetPainted(x).Intersect(arrayPainted).Any());
		}

		private static List<WorkWord> GetWorksNamed(ProcedureCode procedureCode) {
			List<WorkWord> listNamed=new List<WorkWord>();
			foreach(string? text in new[] { procedureCode.Descript,procedureCode.AbbrDesc,procedureCode.LaymanTerm }) {
				List<SpokenToken> listTokens=SpokenDental.Tokenize(text);
				for(int i=0;i<listTokens.Count;i++) {
					listNamed.AddRange(WorkWords.Match(x => x<listTokens.Count ? listTokens[x].Text : null,i).Select(x => x.Word));
				}
			}
			return listNamed;
		}

		///<summary>An implant, or a pontic by the practice's AutoCodes: the tooth is missing.</summary>
		public bool IsForMissingTooth(ProcedureCode procedureCode) {
			return procedureCode.PaintType==ToothPaintingType.Implant
				|| _practiceCodes.ListAutoCodeItems.Exists(x => x.CodeNum==procedureCode.CodeNum && GetConditions(x).Contains(AutoCondition.Pontic));
		}
	}
}

// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 2): what the window of one prescription shows, from getRxPatEdit, or for a new one from getNewRxPatEdit, in one answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>The question for a prescription. Two are equal when they ask the same.</summary>
	public sealed class RxPatEditQuestion:IApiScreenAsked,IEquatable<RxPatEditQuestion> {
		///<summary>0 for a new one.</summary>
		public long RxNum { get; }
		public long PatNum { get; }

		public RxPatEditQuestion(long rxNum,long patNum) {
			RxNum=rxNum;
			PatNum=patNum;
		}

		public ApiOperation Operation => RxNum==0 ? ApiOperations.GetNewRxPatEdit : ApiOperations.GetRxPatEdit;

		public ApiCall MakeCall() {
			return RxNum==0 ? new ApiCall(Operation) { Query=new[] { KeyValuePair.Create(nameof(PatNum),PatNum.ToString(CultureInfo.InvariantCulture)) } }
				: new ApiCall(Operation) { PathValues=new Dictionary<string,long> { [nameof(RxNum)]=RxNum } };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum });
		}

		public bool Equals(RxPatEditQuestion? other) {
			return other!=null && RxNum==other.RxNum && PatNum==other.PatNum;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as RxPatEditQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(RxNum,PatNum);
		}
	}

	///<summary>An answer, made into the program's rows off the window's thread.</summary>
	public sealed class RxPatEditData {
		///<summary>Null for a new one.</summary>
		public RxPat? RxPat { get; }
		///<summary>That it was printed on; 0 for none.</summary>
		public long SheetNum { get; }
		///<summary>Those that it can be written for, in the window's order, with what the window shows of each.</summary>
		public List<Procedure> ListProcedures { get; }
		///<summary>Of these, those whose treatment is not finished.</summary>
		public HashSet<long> ProcNumsInProcess { get; }

		///<summary>Throws ApiException when a part is missing or cannot be read.</summary>
		public RxPatEditData(RxPatEditQuestion rxPatEditQuestion,JsonObject jsonObject) {
			string operationId=rxPatEditQuestion.Operation.OperationId;
			RxPatEditWindow rxPatEditWindow;
			try {
				rxPatEditWindow=jsonObject.Deserialize<RxPatEditWindow>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,"a part");//the reason could quote a value
			}
			if((rxPatEditWindow.RxPat==null)!=(rxPatEditQuestion.RxNum==0) || rxPatEditWindow.PatNum!=rxPatEditQuestion.PatNum) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,nameof(RxPatEditWindow.RxPat));
			}
			if(rxPatEditWindow.RxPat!=null) {
				RxPat=(RxPat)ApiRowValues.FromRead(ApiRowTables.Get<RxPat>(),jsonObject[nameof(RxPatEditWindow.RxPat)]!.AsObject(),operationId);
			}
			SheetNum=rxPatEditWindow.SheetNum??0;
			ListProcedures=rxPatEditWindow.Procedures.ConvertAll(x => new Procedure { ProcNum=x.ProcNum,PatNum=rxPatEditWindow.PatNum,CodeNum=x.CodeNum,ProcStatus=(ProcStat)ChartRow.ToNumber<ProcStat>(x.ProcStatus,"ProcStatus"),
				DateTP=ChartRow.ToDate(x.DateTP),DateComplete=ChartRow.ToDate(x.DateComplete),ToothNum=x.ToothNum,Surf=x.Surf });
			ProcNumsInProcess=rxPatEditWindow.Procedures.Where(x => x.IsInProcess).Select(x => x.ProcNum).ToHashSet();
		}

		///<summary>From the database, those that a prescription can be written for: those planned, those completed within a year before it, and the one that it names.</summary>
		public static List<Procedure> GetProceduresDirect(RxPat rxPat,DateTime dateRx) {
			return Procedures.Refresh(rxPat.PatNum)
				.FindAll(x => x.ProcNum==rxPat.ProcNum
					|| (x.ProcStatus==ProcStat.C && x.DateComplete <= dateRx && x.DateComplete >= dateRx.AddYears(-1))
					|| x.ProcStatus==ProcStat.TP)
				.OrderBy(x => x.ProcStatus.ToString())
				.ThenBy(x => (x.ProcStatus==ProcStat.C)?x.DateComplete:x.DateTP)
				.ToList();
		}
	}
}

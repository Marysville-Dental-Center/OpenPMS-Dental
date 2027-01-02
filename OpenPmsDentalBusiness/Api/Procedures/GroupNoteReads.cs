// READS-CHART (docs/port-notes/READS-CHART.md, section 3): everything the Group Note window shows of a stored group note from getProcedureGroupNote, in one answer, made into the rows that the window reads from the
// database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>The question for one group note. Two are equal when they ask the same.</summary>
	public sealed class GroupNoteQuestion:IApiScreenAsked,IEquatable<GroupNoteQuestion> {
		public long ProcNum { get; }
		public long PatNum { get; }

		public GroupNoteQuestion(long procNum,long patNum) {
			ProcNum=procNum;
			PatNum=patNum;
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetProcedureGroupNote) { PathValues=new Dictionary<string,long> { [nameof(ProcNum)]=ProcNum } };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:PatNum>0 ? new[] { PatNum } : null).WithRequest(Array.Empty<string>(),key:ProcNum);
		}

		public bool Equals(GroupNoteQuestion? other) {
			return other!=null && ProcNum==other.ProcNum;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as GroupNoteQuestion);
		}

		public override int GetHashCode() {
			return ProcNum.GetHashCode();
		}
	}

	public sealed class GroupNoteData {
		private static readonly string _operationId=ApiOperations.GetProcedureGroupNote.OperationId;
		///<summary>May be null, or left out.</summary>
		private static readonly string[] _arrayNullable=new[] { nameof(ProcedureGroupNoteWindow.AptNum),nameof(ProcedureGroupNoteWindow.ClinicNum),nameof(ProcedureGroupNoteWindow.DateEntryC),
			nameof(ProcedureGroupNoteWindow.EntryDateTime),nameof(ProcedureGroupNoteWindow.ProcDate),nameof(ProcedureGroupNoteWindow.ProcNoteNum),nameof(ProcedureGroupNoteWindow.ProvNum),
			nameof(ProcedureGroupNoteWindow.Signed),nameof(ProcedureGroupNoteWindow.Signed2),nameof(ProcedureGroupNoteWindow.UserNum),nameof(ProcedureGroupNoteWindow.UserNum2) };
		public GroupNoteQuestion Question { get; }
		///<summary>With its newest note and both signatures.</summary>
		public DbProcedure ProcedureGroup { get; }
		///<summary>Null when it has none.</summary>
		public ProcNote? NoteNewest { get; }
		///<summary>By the procedures' numbers: the text of a signature has the links' numbers in this order.</summary>
		public List<ProcGroupItem> ListProcGroupItems { get; }
		///<summary>What the window shows of them; no more.</summary>
		public List<DbProcedure> ListProcedures { get; }
		public IReadOnlyCollection<long> ProcNumsLingualClassV { get; }
		///<summary>Complete, and part of a treatment of several visits that is not.</summary>
		public IReadOnlyCollection<long> ProcNumsInProcess { get; }

		///<summary>Throws ApiException when a part is missing or cannot be read.</summary>
		public GroupNoteData(GroupNoteQuestion groupNoteQuestion,JsonObject jsonObject) {
			Question=groupNoteQuestion;
			foreach(PropertyInfo propertyInfo in typeof(ProcedureGroupNoteWindow).GetProperties(BindingFlags.Public|BindingFlags.Instance)) {//missing is not empty
				if(propertyInfo.IsDefined(typeof(JsonRequiredAttribute)) && !_arrayNullable.Contains(propertyInfo.Name) && jsonObject[propertyInfo.Name]==null) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,propertyInfo.Name);
				}
			}
			ProcedureGroupNoteWindow facts;
			try {
				facts=jsonObject.Deserialize<ProcedureGroupNoteWindow>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");//the reason could quote a value
			}
			if(facts.ProcGroupItemNums.Count!=facts.ProcNums.Count) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(facts.ProcGroupItemNums));
			}
			if((facts.IsSigned && facts.Signed==null) || (facts.IsSigned2==true && facts.Signed2==null)) {//else a signed note would look like one without a signature
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"Signed");
			}
			ProcedureGroup=new DbProcedure { ProcNum=facts.ProcNum,PatNum=facts.PatNum,AptNum=facts.AptNum??0,CodeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode),ProcDate=ChartRow.ToDate(facts.ProcDate),
				DateEntryC=ChartRow.ToDate(facts.DateEntryC),ProcStatus=ToStatus(facts.ProcStatus),ProvNum=facts.ProvNum??0,ClinicNum=facts.ClinicNum??0,IsLocked=facts.IsLocked==true,Note=facts.Note,UserNum=facts.UserNum??0,
				Signature=facts.Signed?.Signature??"",SigIsTopaz=facts.Signed?.SigIsTopaz==true,UserNum2=facts.UserNum2??0,Signature2=facts.Signed2?.Signature??"",SigIsTopaz2=facts.Signed2?.SigIsTopaz==true };
			if(facts.ProcNoteNum>0) {
				NoteNewest=new ProcNote { ProcNoteNum=facts.ProcNoteNum.Value,PatNum=facts.PatNum,ProcNum=facts.ProcNum,EntryDateTime=PracticeClock.FromApi(facts.EntryDateTime),UserNum=ProcedureGroup.UserNum,Note=facts.Note,
					Signature=ProcedureGroup.Signature,SigIsTopaz=ProcedureGroup.SigIsTopaz,UserNum2=ProcedureGroup.UserNum2,Signature2=ProcedureGroup.Signature2,SigIsTopaz2=ProcedureGroup.SigIsTopaz2 };
			}
			ListProcGroupItems=facts.ProcNums.Select((x,i) => new ProcGroupItem { ProcGroupItemNum=facts.ProcGroupItemNums[i],GroupNum=facts.ProcNum,ProcNum=x }).OrderBy(x => x.ProcNum).ThenBy(x => x.ProcGroupItemNum).ToList();
			//One for each link, as from the database: a procedure that is linked twice is there twice.
			ListProcedures=ListProcGroupItems.Select(x => facts.Procedures.Find(y => y.ProcNum==x.ProcNum)).OfType<ProcedureGroupNoteWindowProceduresItem>().Select(x => new DbProcedure { ProcNum=x.ProcNum,PatNum=facts.PatNum,ProcDate=ChartRow.ToDate(x.ProcDate),CodeNum=x.CodeNum,ProcStatus=ToStatus(x.ProcStatus),
				ToothNum=x.ToothNum,ToothRange=x.ToothRange,Surf=x.Surf,ProvNum=x.ProvNum??0,ProcFee=(double)x.ProcFee,UnitQty=x.UnitQty,BaseUnits=x.BaseUnits,IsLocked=x.IsLocked,Note="",Signature="",
				IsLingualClassV=x.IsLingualClassV }).ToList();
			ProcNumsLingualClassV=facts.Procedures.Where(x => x.IsLingualClassV).Select(x => x.ProcNum).ToHashSet();
			ProcNumsInProcess=facts.Procedures.Where(x => x.MultiVisit?.IsInProcess==true && ToStatus(x.ProcStatus)==ProcStat.C).Select(x => x.ProcNum).ToHashSet();
		}

		///<summary>As it is stored now, for a caller that waits: after somebody else's save, and before a signature is made. Null: it does not exist any more. Throws ApiException.</summary>
		public static GroupNoteData? ReadNow(long procNum,long patNum) {
			return Read(procNum,patNum,isReread:true);
		}

		///<summary>READS-TP: waits. Null when there is no group note of this number. patNum: whose it is, 0 when that is not known here. isReread: not a new opening of the record. Throws ApiException.</summary>
		public static GroupNoteData? Read(long procNumGroup,long patNum=0,bool isReread=false) {
			if(procNumGroup<=0) {
				return null;
			}
			GroupNoteQuestion groupNoteQuestion=new GroupNoteQuestion(procNumGroup,patNum);
			ApiCall apiCall=groupNoteQuestion.MakeCall();
			apiCall.IsReread=isReread;
			try {
				return new GroupNoteData(groupNoteQuestion,ProcedureCalls.GetSession().Send<JsonObject>(apiCall).Value!);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		private static ProcStat ToStatus(string status) {
			return (ProcStat)ChartRow.ToNumber<ProcStat>(status,nameof(ProcedureGroupNoteWindow.ProcStatus));
		}
	}
}

// READS-CHART (docs/specs/api-reads.md, section 15; docs/port-notes/READS-CHART.md, section 2): everything Edit Procedure shows of a stored procedure from getProcedureEditData, in one answer. The answer has facts;
// here they are made into the lists that the window makes from the database (ProcEdit.LoadData), so that it is filled the same either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using DbAdjustment=OpenPmsDentalBusiness.Adjustment;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>The question for one procedure. Two are equal when they ask the same.</summary>
	public sealed class ProcedureEditQuestion:IApiScreenAsked,IEquatable<ProcedureEditQuestion> {
		public long ProcNum { get; }
		public long PatNum { get; }

		public ProcedureEditQuestion(long procNum,long patNum) {
			ProcNum=procNum;
			PatNum=patNum;
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetProcedureEditData) { PathValues=new Dictionary<string,long> { [nameof(ProcNum)]=ProcNum } };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:PatNum>0 ? new[] { PatNum } : null).WithRequest(Array.Empty<string>(),key:ProcNum);
		}

		public bool Equals(ProcedureEditQuestion? other) {
			return other!=null && ProcNum==other.ProcNum;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as ProcedureEditQuestion);
		}

		public override int GetHashCode() {
			return ProcNum.GetHashCode();
		}
	}

	///<summary>An answer, made into the window's lists off its thread.</summary>
	public sealed class ProcedureEditData {
		private static readonly string _operationId=ApiOperations.GetProcedureEditData.OperationId;
		///<summary>Added to the answer later, and not asked for here: a service from before has them not.</summary>
		private static readonly string[] _arrayOptional=new[] { nameof(Api.ProcedureEditData.AptDateTime),nameof(Api.ProcedureEditData.IsAptGone) };
		private static readonly string[] _arrayNullable=new[] { nameof(Api.ProcedureEditData.Note),nameof(Api.ProcedureEditData.MultiVisit),nameof(Api.ProcedureEditData.BodySite),nameof(Api.ProcedureEditData.OrthoProcLink) };
		public ProcedureEditQuestion Question { get; }
		///<summary>As stored, with its newest note's text and user. The signature is not in the answer (IsNoteSigned): Signature is empty.</summary>
		public DbProcedure Procedure { get; }
		public string ETag { get; }
		public bool IsNoteSigned { get; }
		///<summary>Null when it has none. Without the signature.</summary>
		public ProcNote? NoteNewest { get; }
		public bool IsLingualClassV { get; }
		///<summary>Claims and adjustments are the procedure's own. A coverage that cannot be used is not in it. Never changed: a window works with its own (MakeLoadData).</summary>
		private ProcEdit.LoadData LoadData { get; }=new ProcEdit.LoadData();
		public List<SubstitutionLink> ListSubstitutionLinks { get; }
		///<summary>Number, code, fee and status; no more.</summary>
		public List<DbProcedure> ListProceduresLab { get; }
		public List<string> ListPrimaryTeeth { get; }
		///<summary>Null without a code, and for one that is not in the list.</summary>
		public Snomed? SnomedBodySite { get; }
		public int CountMaterials { get; }
		public IReadOnlyList<string> ListImplantLots { get; }
		///<summary>The subscriptions of the patient's coverage whose plan is gone; they are to be repaired.</summary>
		public IReadOnlyList<long> ListInsSubNumsToRepair { get; }

		///<summary>Throws ApiException when a part is missing or cannot be read.</summary>
		public ProcedureEditData(ProcedureEditQuestion procedureEditQuestion,JsonObject jsonObject) {
			Question=procedureEditQuestion;
			foreach(PropertyInfo propertyInfo in typeof(Api.ProcedureEditData).GetProperties(BindingFlags.Public|BindingFlags.Instance)) {//missing is not empty
				if(_arrayOptional.Contains(propertyInfo.Name)) {
					continue;
				}
				if(_arrayNullable.Contains(propertyInfo.Name) ? !jsonObject.ContainsKey(propertyInfo.Name) : jsonObject[propertyInfo.Name]==null) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,propertyInfo.Name);
				}
			}
			Api.ProcedureEditData facts;
			try {
				facts=jsonObject.Deserialize<Api.ProcedureEditData>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");//the reason could quote a value
			}
			Procedure=ReadRow<DbProcedure>(jsonObject[nameof(facts.Procedure)]);
			ETag=facts.Procedure.ETag;
			IsLingualClassV=facts.Procedure.IsLingualClassV==true;
			Procedure.Note=facts.Note?.Note??"";
			Procedure.UserNum=facts.Note?.UserNum??0;
			Procedure.Signature="";
			IsNoteSigned=facts.Note?.IsSigned==true;
			if(facts.Note!=null) {
				NoteNewest=new ProcNote { ProcNoteNum=facts.Note.ProcNoteNum,PatNum=facts.PatNum,ProcNum=facts.ProcNum,EntryDateTime=PracticeClock.FromApi(facts.Note.EntryDateTime),UserNum=facts.Note.UserNum??0,
					Note=facts.Note.Note??"",Signature="" };
			}
			HashSet<long> hashSetPatPlanNumsInvalid=facts.InvalidPatPlans.Select(x => x.PatPlanNum).ToHashSet();
			ListInsSubNumsToRepair=facts.InvalidPatPlans.Where(x => x.PatNum==facts.PatNum && !x.IsSubscriptionGone).Select(x => x.InsSubNum).Distinct().ToList();
			LoadData.ListPatPlans=ReadRows<PatPlan>(jsonObject[nameof(facts.PatPlans)]).FindAll(x => !hashSetPatPlanNumsInvalid.Contains(x.PatPlanNum));
			LoadData.ListInsSubs=ReadRows<InsSub>(jsonObject[nameof(facts.InsSubs)]);
			LoadData.ListInsPlans=ReadRows<InsPlan>(jsonObject[nameof(facts.InsPlans)]);
			LoadData.ListBenefits=ReadRows<Benefit>(jsonObject[nameof(facts.Benefits)]);
			LoadData.ListBenefits.Sort();//the program's own order, which the API does not know
			LoadData.ListClaims=ReadRows<DbClaim>(jsonObject[nameof(facts.Claims)]);
			LoadData.ListClaimProcsForProc=ReadRows<DbClaimProc>(jsonObject[nameof(facts.ClaimProcs)]);
			LoadData.ListRefAttaches=ReadRows<RefAttach>(jsonObject[nameof(facts.RefAttaches)]);
			LoadData.ListPaySplitsForProc=ReadRows<PaySplit>(jsonObject[nameof(facts.PaySplits)]);
			LoadData.ListPaymentsForProc=ReadRows<Payment>(jsonObject[nameof(facts.Payments)]);
			LoadData.ArrAdjustments=ReadRows<DbAdjustment>(jsonObject[nameof(facts.Adjustments)]).ToArray();
			LoadData.OrthoProcedureLink=facts.OrthoProcLink==null ? null : new OrthoProcLink { OrthoProcLinkNum=facts.OrthoProcLink.OrthoProcLinkNum??0,OrthoCaseNum=facts.OrthoProcLink.OrthoCaseNum??0,
				ProcNum=facts.OrthoProcLink.ProcNum??0,SecDateTEntry=PracticeClock.FromApi(facts.OrthoProcLink.SecDateTEntry),SecUserNumEntry=facts.OrthoProcLink.SecUserNumEntry??0,
				ProcLinkType=(OrthoProcType)ChartRow.ToNumber<OrthoProcType>(facts.OrthoProcLink.ProcLinkType,"ProcLinkType") };
			ListSubstitutionLinks=ReadRows<SubstitutionLink>(jsonObject[nameof(facts.SubstitutionLinks)]);
			ListProceduresLab=facts.LabProcedures.Select(x => new DbProcedure { ProcNum=x.ProcNum,PatNum=facts.PatNum,ProcNumLab=facts.ProcNum,CodeNum=x.CodeNum,ProcFee=(double)x.ProcFee,
				ProcStatus=(ProcStat)ChartRow.ToNumber<ProcStat>(x.ProcStatus,"ProcStatus") }).ToList();
			ListPrimaryTeeth=facts.PrimaryTeeth;
			SnomedBodySite=facts.BodySite==null ? null : new Snomed { SnomedCode=Procedure.SnomedBodySite,Description=facts.BodySite };
			CountMaterials=facts.Materials.Count;
			ListImplantLots=facts.Materials.ImplantLots;
		}

		private static T ReadRow<T>(JsonNode? jsonNode) where T:TableBase {
			return (T)ApiRowValues.FromRead(ApiRowTables.Get<T>(),(jsonNode as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"a row"),_operationId);
		}

		private static List<T> ReadRows<T>(JsonNode? jsonNode) where T:TableBase {
			return ((jsonNode as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"a list")).Select(x => ReadRow<T>(x)).ToList();
		}

		///<summary>As it is stored now, for a caller that waits. It is asked with the window's right, where the lists of claims' and payments' rows need others. Null: it does not exist any more. Throws ApiException.</summary>
		public static ProcedureEditData? ReadNow(long procNum,long patNum) {
			ProcedureEditQuestion procedureEditQuestion=new ProcedureEditQuestion(procNum,patNum);
			ApiCall apiCall=procedureEditQuestion.MakeCall();
			apiCall.IsReread=true;
			try {
				return new ProcedureEditData(procedureEditQuestion,ProcedureCalls.GetSession().Send<JsonObject>(apiCall).Value!);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>For a window to work with: its estimates and adjustments are changed there before they are saved.</summary>
		public ProcEdit.LoadData MakeLoadData() {
			return new ProcEdit.LoadData { ListPatPlans=LoadData.ListPatPlans.ToList(),ListInsSubs=LoadData.ListInsSubs.ToList(),ListInsPlans=LoadData.ListInsPlans.ToList(),ListBenefits=LoadData.ListBenefits.ToList(),
				ListClaims=LoadData.ListClaims.ToList(),ListClaimProcsForProc=LoadData.ListClaimProcsForProc.Select(x => x.Copy()).ToList(),ListRefAttaches=LoadData.ListRefAttaches.ToList(),
				ListPaySplitsForProc=LoadData.ListPaySplitsForProc.ToList(),ListPaymentsForProc=LoadData.ListPaymentsForProc.ToList(),ArrAdjustments=LoadData.ArrAdjustments.Select(x => x.Clone()).ToArray(),
				OrthoProcedureLink=LoadData.OrthoProcedureLink };
		}

		///<summary>Into the object that whoever opened the window gave it, which they look at when it is closed.</summary>
		public void CopyTo(DbProcedure procedure) {
			foreach(FieldInfo fieldInfo in typeof(DbProcedure).GetFields(BindingFlags.Public|BindingFlags.Instance)) {
				fieldInfo.SetValue(procedure,fieldInfo.GetValue(Procedure));
			}
		}
	}

	///<summary>Whether this build reads the windows of a procedure through the API, answered without the API.</summary>
	public static class ProcedureReads {
		///<summary>The newest note as it is now. The notes themselves are the Chart's: whoever may not see it, and has the procedure open from another module, gets the note as Edit Procedure has it,
		///without the signature. Throws ApiException.</summary>
		public static ProcNote? GetNoteNewest(long procNum,long patNum,out bool isSigned) {
			if(!IsOn() || Security.IsAuthorized(EnumPermType.ChartModule,suppressMessage:true)) {
				ProcNote? procNote=ProcNotes.GetNewestForProc(procNum);
				isSigned=!string.IsNullOrEmpty(procNote?.Signature);
				return procNote;
			}
			ProcedureEditQuestion procedureEditQuestion=new ProcedureEditQuestion(procNum,patNum);
			ProcedureEditData procedureEditData=new ProcedureEditData(procedureEditQuestion,ProcedureCalls.Send<JsonObject>(procedureEditQuestion.MakeCall()).Value!);
			isSigned=procedureEditData.IsNoteSigned;
			return procedureEditData.NoteNewest;
		}

		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Procedures);
		}

		///<summary>Whether one of them has an insurance payment that was received or belongs to a capitation claim, and whether one has a payment: then its provider stays. The lists of claims' and
		///payments' rows need rights that somebody who completes an appointment need not have; the list of procedures says it without giving more away.</summary>
		//NOT TO BE SWITCHED ON before listProcedures answers these two members: until then the answer is refused as incomplete (ListWithFlags), never read as "no".
		public static (bool hasReceivedClaimProc,bool hasPaySplits) GetWhatKeepsProvider(List<long> listProcNums) {
			List<(DbProcedure row,bool[] arrayIsOn)> listAnswers=ApiRows.ListWithFlags(new ProcedureFilter { ProcNums=listProcNums },"HasReceivedClaimProc","HasPaySplits");
			return (listAnswers.Exists(x => x.arrayIsOn[0]),listAnswers.Exists(x => x.arrayIsOn[1]));
		}
	}
}

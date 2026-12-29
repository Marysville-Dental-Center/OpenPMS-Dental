// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): everything that Edit Claim Procedure shows beside its row, in one answer: getClaimProcEditData for a stored row, getNewClaimProcEditData for one that a
// payment window made and has not saved. The row is the caller's: it may have been changed there already. What is typed is estimated by previewClaimEstimates.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbInsBlueBookLog=OpenPmsDentalBusiness.InsBlueBookLog;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPayPlan=OpenPmsDentalBusiness.PayPlan;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>The question for one row. Two are equal when they ask the same.</summary>
	public sealed class ClaimProcEditQuestion:IApiScreenAsked,IEquatable<ClaimProcEditQuestion> {
		///<summary>0: not stored yet; then the others say what it is for.</summary>
		public long ClaimProcNum { get; }
		public long PatNum { get; }
		private readonly KeyValuePair<string,string>[] _arrayQuery;

		public ClaimProcEditQuestion(DbClaimProc claimProc) {
			ClaimProcNum=claimProc.ClaimProcNum;
			PatNum=claimProc.PatNum;
			_arrayQuery=ClaimProcNum>0 ? new KeyValuePair<string,string>[0]
				: new[] { (nameof(PatNum),PatNum),(nameof(DbClaimProc.InsSubNum),claimProc.InsSubNum),(nameof(DbClaimProc.PlanNum),claimProc.PlanNum),(nameof(DbClaimProc.ProcNum),claimProc.ProcNum),
					(nameof(DbClaimProc.ClaimNum),claimProc.ClaimNum) }.Where(x => x.Item2>0).Select(x => KeyValuePair.Create(x.Item1,x.Item2.ToString(CultureInfo.InvariantCulture))).ToArray();
		}

		public ApiOperation Operation => ClaimProcNum>0 ? ApiOperations.GetClaimProcEditData : ApiOperations.GetNewClaimProcEditData;

		public ApiCall MakeCall() {
			ApiCall apiCall=new ApiCall(Operation);
			if(ClaimProcNum>0) {
				apiCall.PathValues=new Dictionary<string,long> { [nameof(ClaimProcNum)]=ClaimProcNum };
			}
			else {
				apiCall.Query=_arrayQuery;
			}
			return apiCall;
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum }).WithRequest(_arrayQuery.Select(x => x.Key),key:ClaimProcNum>0 ? ClaimProcNum : (long?)null);
		}

		public bool Equals(ClaimProcEditQuestion? other) {
			return other!=null && ClaimProcNum==other.ClaimProcNum && PatNum==other.PatNum && _arrayQuery.SequenceEqual(other._arrayQuery);
		}

		public override bool Equals(object? obj) {
			return Equals(obj as ClaimProcEditQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(ClaimProcNum,PatNum);
		}
	}

	///<summary>An answer, made into the program's rows.</summary>
	public sealed class ClaimProcEditData:ClaimAnswer {
		///<summary>Null: an estimate that is on no claim.</summary>
		public DbClaim? Claim { get; }
		///<summary>Null: a row by total.</summary>
		public DbProcedure? Procedure { get; }
		///<summary>The stored rows of the same claim but this one.</summary>
		public IReadOnlyList<DbClaimProc> ListOtherClaimProcsOfClaim { get; }
		///<summary>The patient first, then the subscribers. They have a number and a name, nothing else.</summary>
		public IReadOnlyList<DbPatient> ListPeople { get; }
		///<summary>Null: a row by total.</summary>
		public ClaimProcEditDataFees? Fees { get; }
		public IReadOnlyList<DbPayPlan> ListPayPlans { get; }
		public IReadOnlyList<DbInsBlueBookLog> ListInsBlueBookLogs { get; }
		///<summary>What the blue book would write of the row when it is saved. Null: nothing.</summary>
		public string? BlueBookText { get; }
		public bool IsOrthoLinked { get; }

		///<summary>Throws ApiException when something is missing or cannot be read: missing is not empty.</summary>
		public ClaimProcEditData(ClaimProcEditQuestion claimProcEditQuestion,JsonObject jsonObject):base(claimProcEditQuestion.Operation) {
			JsonObject? jsonObjectClaim=NeedOrNull(jsonObject,"Claim");
			Claim=jsonObjectClaim==null ? null : ReadRow<DbClaim>(jsonObjectClaim);
			JsonObject? jsonObjectProcedure=NeedOrNull(jsonObject,"Procedure");
			Procedure=jsonObjectProcedure==null ? null : ReadRow<DbProcedure>(jsonObjectProcedure);
			ListOtherClaimProcsOfClaim=ReadRows<DbClaimProc>(jsonObject,"OtherClaimProcsOfClaim").FindAll(x => x.ClaimProcNum!=claimProcEditQuestion.ClaimProcNum);
			ListPeople=ReadPeople(jsonObject);
			JsonObject? jsonObjectFees=NeedOrNull(jsonObject,"Fees");
			//The two answers have the same members here
			Fees=jsonObjectFees==null ? null : ReadFacts<ClaimProcEditDataFees>(jsonObjectFees,"Fees");
			ListPayPlans=ReadRows<DbPayPlan>(jsonObject,"PayPlans");
			IsOrthoLinked=ReadFacts<bool>(Need(jsonObject,"IsOrthoLinked"),"IsOrthoLinked");
			if((Procedure==null)!=(Fees==null)) {
				throw MakeInvalid("Fees");
			}
			if(claimProcEditQuestion.ClaimProcNum==0) {
				ListInsBlueBookLogs=new List<DbInsBlueBookLog>();
				BlueBookText=NeedValueOrNull(jsonObject,"BlueBookText")?.GetValue<string>();
				return;
			}
			ListInsBlueBookLogs=ReadRows<DbInsBlueBookLog>(jsonObject,"InsBlueBookLogs");
			JsonObject? jsonObjectLogNext=NeedOrNull(jsonObject,"NextInsBlueBookLog");
			BlueBookText=jsonObjectLogNext==null ? null : ReadFacts<ApiInsBlueBookLog>(jsonObjectLogNext,"NextInsBlueBookLog").Description??"";
		}

		///<summary>What was written off by the other received rows of the same procedure on the claim, as ClaimProcs.GetClaimWriteOffTotal reads it.</summary>
		public double GetWriteOffOfOthers(long procNum) {
			return (double)ListOtherClaimProcsOfClaim.Where(x => x.ProcNum==procNum && (x.Status==ClaimProcStatus.Received || x.Status==ClaimProcStatus.Supplemental)).Sum(x => (decimal)x.WriteOff);
		}
	}

	///<summary>The estimate of one row while somebody types: ClaimProcs.ComputeBaseEst, worked out by the API.</summary>
	public static class ClaimProcEstimate {
		///<summary>What ComputeBaseEst changes in the row.</summary>
		private static readonly string[] _arrayFields=new[] { nameof(DbClaimProc.Status),nameof(DbClaimProc.EstimateNote),nameof(DbClaimProc.BaseEst),nameof(DbClaimProc.InsEstTotal),nameof(DbClaimProc.AllowedOverride),
			nameof(DbClaimProc.CopayAmt),nameof(DbClaimProc.CopayOverride),nameof(DbClaimProc.WriteOffEst),nameof(DbClaimProc.WriteOff),nameof(DbClaimProc.DedApplied),nameof(DbClaimProc.DedEst),nameof(DbClaimProc.DedEstOverride),
			nameof(DbClaimProc.Percentage),nameof(DbClaimProc.PercentOverride),nameof(DbClaimProc.PaidOtherIns),nameof(DbClaimProc.NoBillIns) };

		///<summary>procedure: null for the one that is stored under claimProc.ProcNum, else as the caller holds it. isHistory: from Edit Procedure the benefits that were used count, from a claim or a payment they
		///do not.</summary>
		public static ApiCall MakeCall(DbClaimProc claimProc,DbProcedure? procedure,bool isHistory) {
			DbProcedure procedureAsked=procedure??new DbProcedure { ProcNum=claimProc.ProcNum };
			ClaimEstimatePreviewRequest claimEstimatePreviewRequest=ClaimEstimatesRouted.MakePreviewRequest(procedureAsked,claimProc.PatNum,new List<DbClaimProc> { claimProc },isInitialEntry:false,
				useProcDateOnProc:false,histList:null,loopList:null,out _);
			if(procedure==null) {
				claimEstimatePreviewRequest.Procedures[0].Procedure=new ProcedureUpdate();//the stored values
			}
			claimEstimatePreviewRequest.History=isHistory;
			JsonObject jsonObject=JsonSerializer.SerializeToNode(claimEstimatePreviewRequest,ApiJson.Options)!.AsObject();
			jsonObject["OnlyRow"]=true;//one procedure with its one row, its Status as typed; the generated request gets the member with the client's next version
			return new ApiCall(ApiOperations.PreviewClaimEstimates) { Body=jsonObject };
		}

		///<summary>Waits for the answer: not on a window's thread but where a save waits anyway. Throws ApiException.</summary>
		public static Api.ClaimProc Read(ApiCall apiCall) {
			ClaimEstimatePreview? claimEstimatePreview=SetupLists.SetupListCalls.Send<ClaimEstimatePreview>(apiCall).Value;
			List<Api.ClaimProc>? listClaimProcs=claimEstimatePreview?.Items.SelectMany(x => x.ClaimProcs).ToList();
			if(listClaimProcs==null || listClaimProcs.Count!=1) {
				throw Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.PreviewClaimEstimates.OperationId,"ClaimProcs");
			}
			return listClaimProcs[0];
		}

		///<summary>Only what is estimated: the rest of the row may have been changed since it was sent.</summary>
		public static void Apply(Api.ClaimProc claimProcAnswer,DbClaimProc claimProc) {
			DbClaimProc claimProcEstimated=claimProc.Copy();
			ClaimEstimatesRouted.CopyByName(claimProcAnswer,claimProcEstimated);
			foreach(string field in _arrayFields) {
				System.Reflection.FieldInfo fieldInfo=typeof(DbClaimProc).GetField(field)!;
				fieldInfo.SetValue(claimProc,fieldInfo.GetValue(claimProcEstimated));
			}
		}
	}
}

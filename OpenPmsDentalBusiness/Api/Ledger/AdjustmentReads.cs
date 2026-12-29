// READS-ACCOUNTPAY (docs/port-notes/READS-ACCOUNTPAY.md): Edit Adjustment's data from getAdjustmentEdit and getNewAdjustmentEdit: the adjustment, the figures of its procedure, and what keeps it there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Rows;
using DbAdjustment=OpenPmsDentalBusiness.Adjustment;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbPaySplit=OpenPmsDentalBusiness.PaySplit;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class AdjustmentReads {
		///<summary>Whether this build reads the adjustments through the API, answered without the API. They belong to the ledger.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Ledger);
		}

		///<summary>For a caller that waits for the answer. Null: the adjustment does not exist any more. Throws ApiException.</summary>
		public static DbAdjustment? Read(long adjNum) {
			try {
				return Read(AdjustmentQuestion.OfStored(adjNum)).Adjustment;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>For a window with a question of its own. Waits for the answer. Throws ApiException.</summary>
		public static AdjustmentData Read(AdjustmentQuestion adjustmentQuestion) {
			return new AdjustmentData(adjustmentQuestion,SetupLists.SetupListCalls.Send<JsonObject>(adjustmentQuestion.MakeCall()).Value!);
		}
	}

	///<summary>For Select Adjustment: a patient's adjustments that no payment split is on and that are on no payment plan. (The generated filter leaves Unattached out, whose meaning the specification
	///gives in words.)</summary>
	public sealed class AdjustmentUnattachedFilter:ApiRowFilter<DbAdjustment> {
		public long PatNum { get; }

		public AdjustmentUnattachedFilter(long patNum) {
			PatNum=patNum;
		}

		public override void Fill(ApiRowQuery apiRowQuery) {
			apiRowQuery.Add(nameof(PatNum),PatNum,minimum:1);
			apiRowQuery.Add("Unattached",true);
		}
	}

	///<summary>What Edit Adjustment shows of the procedure that an adjustment is on.</summary>
	public sealed class AdjustedProcedureFigures {
		///<summary>From the API only what the window shows of it; its fee is that of all its units.</summary>
		public DbProcedure Procedure { get; internal set; }=new DbProcedure();
		public double WriteOff { get; internal set; }
		public double InsPaid { get; internal set; }
		///<summary>Of the claims that were sent and not received.</summary>
		public double InsEst { get; internal set; }
		///<summary>The other adjustments on it, with their sign.</summary>
		public double Adjusted { get; internal set; }
		public double PatientPaid { get; internal set; }
		///<summary>ClaimProcs.GetPatPortion with the other adjustments: before what the patient paid.</summary>
		public decimal PatientPortion { get; internal set; }

		///<param name="adjNum">The adjustment that the window shows, which is not one of the others. 0 for a new one.</param>
		public static AdjustedProcedureFigures GetFromDatabase(long procNum,long adjNum) {
			DbProcedure procedure=Procedures.GetOneProc(procNum,false);
			if(procedure.ProcNum==0) {//gone: what belongs to no procedure is not its
				return new AdjustedProcedureFigures();
			}
			List<DbClaimProc> listClaimProcs=ClaimProcs.Refresh(procedure.PatNum);
			List<DbAdjustment> listAdjustments=Adjustments.Refresh(procedure.PatNum).Where(x => x.ProcNum==procedure.ProcNum && x.AdjNum!=adjNum).ToList();
			return new AdjustedProcedureFigures { Procedure=procedure,WriteOff=ClaimProcs.ProcWriteoff(listClaimProcs,procedure.ProcNum),InsPaid=ClaimProcs.ProcInsPay(listClaimProcs,procedure.ProcNum),
				InsEst=ClaimProcs.ProcEstNotReceived(listClaimProcs,procedure.ProcNum),Adjusted=listAdjustments.Sum(x => x.AdjAmt),PatientPaid=PaySplits.GetTotForProc(procedure),
				PatientPortion=ClaimProcs.GetPatPortion(procedure,listClaimProcs,listAdjustments) };
		}
	}

	///<summary>The question for a stored adjustment or a new one. Two are equal when they ask the same.</summary>
	public sealed class AdjustmentQuestion:IApiScreenAsked,IEquatable<AdjustmentQuestion> {
		///<summary>0: a new one.</summary>
		public long AdjNum { get; }
		///<summary>Of a new one.</summary>
		public long PatNum { get; }
		///<summary>With the figures of this procedure, in place of the one that the stored adjustment is on. 0: of that one, and none for a new adjustment.</summary>
		public long ProcNum { get; }

		private AdjustmentQuestion(long adjNum,long patNum,long procNum) {
			AdjNum=adjNum;
			PatNum=patNum;
			ProcNum=procNum;
		}

		public static AdjustmentQuestion OfStored(long adjNum,long procNum=0) {
			return new AdjustmentQuestion(adjNum,0,procNum);
		}

		public static AdjustmentQuestion OfNew(long patNum,long procNum) {
			return new AdjustmentQuestion(0,patNum,procNum);
		}

		private KeyValuePair<string,string>[] ToParameters() {
			return new[] { (nameof(PatNum),PatNum),(nameof(ProcNum),ProcNum) }.Where(x => x.Item2!=0).Select(x => KeyValuePair.Create(x.Item1,DepositReads.ToText(new[] { x.Item2 }))).ToArray();
		}

		public ApiCall MakeCall() {
			return AdjNum==0 ? new ApiCall(ApiOperations.GetNewAdjustmentEdit) { Query=ToParameters() }
				: new ApiCall(ApiOperations.GetAdjustmentEdit) { PathValues=new Dictionary<string,long> { [nameof(AdjNum)]=AdjNum },Query=ToParameters() };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		///<summary>Whose figures they are the answer says (Covers).</summary>
		public ApiScreenScope ToScope() {
			return InsurancePaymentReads.MakeScope(ToParameters(),AdjNum==0 ? (long?)null : AdjNum);
		}

		public bool Equals(AdjustmentQuestion? other) {
			return other!=null && AdjNum==other.AdjNum && PatNum==other.PatNum && ProcNum==other.ProcNum;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as AdjustmentQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(AdjNum,PatNum,ProcNum);
		}
	}

	///<summary>An answer, made off the window's thread.</summary>
	public sealed class AdjustmentData:ClaimAnswer {
		///<summary>Null for a new one. A copy of it is the window's to change.</summary>
		public DbAdjustment? Adjustment { get; }
		///<summary>Its version, for the save; "" for a new one.</summary>
		public string RowETag { get; }
		///<summary>Which procedure the figures are of; 0: none.</summary>
		public long ProcNum { get; }
		///<summary>Those of an empty procedure when there is none, or when it is gone.</summary>
		public AdjustedProcedureFigures Figures { get; }=new AdjustedProcedureFigures();
		///<summary>The payment splits on the adjustment: their numbers, providers, amounts and the days of their payments.</summary>
		public IReadOnlyList<DbPaySplit> ListPaySplits { get; }
		public bool IsOnPayPlan { get; }
		///<summary>The family is with the collection agency, and the practice sends accounts to it.</summary>
		public bool IsGuarantorInCollections { get; }
		///<summary>0: of none.</summary>
		public long ClinicNumGuarantor { get; }

		///<summary>Throws ApiException when something is missing or cannot be read: missing is not empty.</summary>
		public AdjustmentData(AdjustmentQuestion adjustmentQuestion,JsonObject jsonObject):base(adjustmentQuestion.MakeCall().Operation) {
			AdjustmentEditWindow adjustmentEditWindow=ReadFacts<AdjustmentEditWindow>(jsonObject,"the answer");
			JsonObject? jsonObjectAdjustment=NeedOrNull(jsonObject,"Adjustment");
			Adjustment=jsonObjectAdjustment==null ? null : ReadRow<DbAdjustment>(jsonObjectAdjustment);
			if((Adjustment?.AdjNum??0)!=adjustmentQuestion.AdjNum) {
				throw MakeInvalid("Adjustment");
			}
			RowETag=adjustmentEditWindow.RowETag??"";
			if(Adjustment!=null && RowETag=="") {
				throw MakeInvalid("RowETag");
			}
			ProcNum=adjustmentQuestion.ProcNum!=0 ? adjustmentQuestion.ProcNum : Adjustment?.ProcNum??0;
			AdjustedProcedure? procedure=adjustmentEditWindow.Procedure;
			if(procedure!=null) {
				if(procedure.ProcNum!=ProcNum) {
					throw MakeInvalid("Procedure");
				}
				Figures=new AdjustedProcedureFigures { Procedure=new DbProcedure { ProcNum=procedure.ProcNum,PatNum=adjustmentEditWindow.PatNum,ProcDate=ToDateTime(procedure.ProcDate),ProvNum=procedure.ProvNum??0,
					ClinicNum=procedure.ClinicNum??0,CodeNum=procedure.CodeNum,ToothNum=procedure.ToothNum,Surf=procedure.Surf,ProcFee=(double)procedure.Fee,UnitQty=1 },
					WriteOff=(double)procedure.WriteOff,InsPaid=(double)procedure.InsPaid,InsEst=(double)procedure.InsEst,Adjusted=(double)procedure.Adjusted,PatientPaid=(double)procedure.PatientPaid,
					PatientPortion=procedure.PatientPortion+procedure.PatientPaid };
			}
			ListPaySplits=adjustmentEditWindow.Splits.Select(x => new DbPaySplit { SplitNum=x.SplitNum,PayNum=x.PayNum,DatePay=ToDateTime(x.DatePay),ProvNum=x.ProvNum??0,SplitAmt=(double)x.Amount,
				AdjNum=adjustmentQuestion.AdjNum }).ToList();
			IsOnPayPlan=adjustmentEditWindow.PayPlanNums.Count>0;
			IsGuarantorInCollections=adjustmentEditWindow.IsGuarantorInCollections;
			long guarantor=(adjustmentEditWindow.Patients.Find(x => x.PatNum==adjustmentEditWindow.PatNum)??throw MakeInvalid("Patients")).Guarantor;
			ClinicNumGuarantor=adjustmentEditWindow.Patients.Find(x => x.PatNum==guarantor)?.ClinicNum??0;
		}
	}
}

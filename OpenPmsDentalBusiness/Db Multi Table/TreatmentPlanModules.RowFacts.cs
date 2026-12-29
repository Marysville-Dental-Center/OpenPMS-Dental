// READS-TP (docs/port-notes/READS-TP.md, 1.4): what a row of an active or inactive treatment plan is made of, from the database (TreatmentPlanModules.GetActiveTpPlanTpRows) or from the answer of the OpenPMS API
// (Api/TreatPlans/TreatPlanModuleReads.cs). TreatmentPlanModules.MakeCurrentRows makes the rows of either, so words, sums and columns have one source.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>One procedure of the plan. Null amounts are told where they mean something.</summary>
	public sealed class TpRowFacts {
		public Procedure Proc { get; }
		///<summary>On this plan, not the procedure's own.</summary>
		public long Priority { get; }
		public ApptStatus AptStatus { get; set; }
		///<summary>For a code whose area is the surface: as the grid shows it.</summary>
		public string SurfShown { get; set; }="";
		///<summary>The fee times the units.</summary>
		public decimal Fee { get; set; }
		public decimal CatPercUCR { get; set; }
		public decimal Tax { get; set; }
		public decimal ProcDiscount { get; set; }
		public decimal WriteOff { get; set; }
		///<summary>-1: not billed to the first coverage, and in no sum.</summary>
		public decimal Allowed { get; set; }
		///<summary>Null without a discount plan.</summary>
		public decimal? DiscountPlanAmt { get; set; }
		public bool IsOverFrequency { get; set; }
		public bool IsOverAnnualMax { get; set; }
		///<summary>Null when the patient has no such coverage.</summary>
		public TpCoverageFacts? CoveragePri { get; set; }
		public TpCoverageFacts? CoverageSec { get; set; }
		public string EstimateNotes { get; set; }="";
		///<summary>"Estimated as of (date)", or "".</summary>
		public string EstimateDateNote { get; set; }="";
		///<summary>Without a discount plan.</summary>
		public TpFrequencyReason FrequencyReason { get; set; }=TpFrequencyReason.None;
		///<summary>What the patient pays, with the maximum and deductible and without, when somebody else worked it out; else null.</summary>
		public decimal? PatAmt { get; set; }
		public decimal? PatAmtWithoutMax { get; set; }
		///<summary>Null when nobody told it.</summary>
		public bool? HasSubstCode { get; set; }

		public TpRowFacts(Procedure procedure,long priority) {
			Proc=procedure;
			Priority=priority;
		}
	}

	///<summary>What a coverage pays for a procedure, for either state of "Use Ins Max and Deduct".</summary>
	public sealed class TpCoverageFacts {
		public decimal WithMax { get; }
		public decimal WithoutMax { get; }
		///<summary>The deductible that is told of when the maximum and deductible are used; 0 for none.</summary>
		public double Deductible { get; }

		public TpCoverageFacts(decimal withMax,decimal withoutMax,double deductible) {
			WithMax=withMax;
			WithoutMax=withoutMax;
			Deductible=deductible;
		}

		///<summary>claimProc: the estimate, or null when there is none.</summary>
		public static TpCoverageFacts Of(ClaimProc? claimProc,bool isPrimary) {
			if(claimProc==null) {
				return new TpCoverageFacts(0,0,0);
			}
			if(isPrimary && (claimProc.EstimateNote??"").Contains(TpFrequencyReason.NoteProgram)) {
				decimal amount=claimProc.InsEstTotalOverride==-1 ? 0 : (decimal)claimProc.InsEstTotalOverride;
				return new TpCoverageFacts(amount,amount,0);
			}
			decimal withoutMax=(decimal)claimProc.BaseEst;
			if(TpFrequencyReason.IsTypedOverLimit(claimProc)) {
				withoutMax=(decimal)claimProc.InsEstTotalOverride;//as for the primary: the limit made BaseEst 0
			}
			else if(TpFrequencyReason.IsZeroForFrequency(claimProc)) {
				withoutMax=0;//the payer's frequency limit set the estimate to $0: $0 whether or not Ins Max and Deduct are used (owner, 2026-12-20)
			}
			return new TpCoverageFacts((decimal)ClaimProcs.GetInsEstTotal(claimProc),withoutMax,ClaimProcs.GetDeductibleDisplay(claimProc));
		}
	}
}

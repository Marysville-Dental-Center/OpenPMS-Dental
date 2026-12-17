// CLAIMS-MOVE-2 (docs/specs/claims-move-program.md, sections 4.1 and 7): the saving estimate paths with the claims area served by the OpenPMS
// API. Procedures.ComputeEstimates (saveToDb true) and ComputeEstimatesForAll call recomputeClaimEstimates with the arguments they pass today,
// then read the rows the API wrote back into the caller's list as the program's own code leaves it: the rows updated in place, the patient's rows
// read again when a row was added, the deleted rows taken out only when the caller asked for it (isClaimProcRemoveNeeded), and a treatment-
// planned procedure's sales tax estimate set from them. The computations that save nothing (saveToDb false) are not routed here: they wait for
// the API's estimate preview (design, section 7).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static class ClaimEstimatesRouted {
		///<summary>Tests only: reads a set of procedures' claimprocs instead of the database (ClaimProcs.RefreshForProcs).</summary>
		public static Func<List<long>,List<ClaimProc>>? FuncReadForProcsOverride { get; set; }
		///<summary>Tests only: reads a patient's claimprocs instead of the database (ClaimProcs.Refresh).</summary>
		public static Func<long,List<ClaimProc>>? FuncReadForPatientOverride { get; set; }
		private static readonly FieldInfo[] _arrayFieldInfos=typeof(ClaimProc).GetFields(BindingFlags.Public|BindingFlags.Instance);

		///<summary>Procedures.ComputeEstimates with saveToDb true: the API recomputes and writes the procedure's estimates; claimProcs is then what the
		///program's own code leaves the caller.</summary>
		public static void ComputeEstimates(Procedure proc,long patNum,ref List<ClaimProc> claimProcs,bool isInitialEntry,bool isClaimProcRemoveNeeded,
			bool useProcDateOnProc)
		{
			RecomputeClaimEstimatesResponse recomputeClaimEstimatesResponse=ApiClaims.RecomputeEstimates(
				ApiClaims.MakeRecomputeRequest(patNum,new[] { proc.ProcNum },isInitialEntry,isClaimProcRemoveNeeded,useProcDateOnProc));
			claimProcs=ReadBack(patNum,new List<long> { proc.ProcNum },claimProcs,recomputeClaimEstimatesResponse,isClaimProcRemoveNeeded);
			if(SetTaxAmtsFromResponse(new List<Procedure> { proc },recomputeClaimEstimatesResponse)) {
				return;
			}
			if(proc.ProcStatus==ProcStat.TP && !IsCopiedForHygieneFee(proc)) {
				//As the program's code ends: the sales tax estimate of a treatment-planned procedure, from its write-offs (a computation, no write).
				proc.TaxAmt=SalesTaxProcs.IsSalesTaxProc(proc) ? 0 : ClaimProcs.ComputeSalesTax(proc,claimProcs,true);
			}
		}

		///<summary>Procedures.ComputeEstimatesForAll: one call for the procedures the program's loop computes (labs left to their parents when
		///doSkipCanadaLabFees, as the loop skips them); the caller's list updated in place.</summary>
		public static void ComputeEstimatesForAll(long patNum,List<ClaimProc> claimProcs,List<Procedure> procs,bool isClaimProcRemoveNeeded,
			bool doSkipCanadaLabFees)
		{
			List<long> listProcNums=procs.Where(x => !(x.ProcNumLab!=0 && doSkipCanadaLabFees)).Select(x => x.ProcNum).ToList();
			if(listProcNums.Count==0) {
				return;//the program's loop computes nothing
			}
			RecomputeClaimEstimatesResponse recomputeClaimEstimatesResponse=ApiClaims.RecomputeEstimates(
				ApiClaims.MakeRecomputeRequest(patNum,listProcNums,false,isClaimProcRemoveNeeded,false));
			//The program's loop passes its own local copy of the list by ref: an added row replaces that copy, never the caller's list, so the
			//caller's list is only ever updated in place.
			ReadBack(patNum,listProcNums,claimProcs,recomputeClaimEstimatesResponse,isClaimProcRemoveNeeded);
			if(SetTaxAmtsFromResponse(procs,recomputeClaimEstimatesResponse)) {
				return;
			}
			for(int i=0;i<procs.Count;i++) {
				if(procs[i].ProcStatus==ProcStat.TP && listProcNums.Contains(procs[i].ProcNum) && !IsCopiedForHygieneFee(procs[i])) {
					procs[i].TaxAmt=SalesTaxProcs.IsSalesTaxProc(procs[i]) ? 0 : ClaimProcs.ComputeSalesTax(procs[i],claimProcs,true);
				}
			}
		}

		///<summary>G14 (OpenPMS-Dental-API 7897e7e): the API saves a treatment-planned procedure's sales tax estimate itself and answers it (TaxAmts);
		///the caller's procedures named there take it in memory, so a caller's own later save writes the same value (design section 7, deviation).
		///False when the API answered none (the program's computation in memory runs, as before).</summary>
		public static bool SetTaxAmtsFromResponse(List<Procedure> listProcedures,RecomputeClaimEstimatesResponse recomputeClaimEstimatesResponse) {
			if(recomputeClaimEstimatesResponse.TaxAmts==null) {
				return false;
			}
			for(int i=0;i<listProcedures.Count;i++) {
				RecomputeClaimEstimatesResponseTaxAmtsItem? taxAmtsItem=recomputeClaimEstimatesResponse.TaxAmts.FirstOrDefault(x => x.ProcNum==listProcedures[i].ProcNum);
				if(taxAmtsItem!=null) {
					listProcedures[i].TaxAmt=(double)taxAmtsItem.TaxAmt;
				}
			}
			return true;
		}

		///<summary>The caller's list after the API's write, as the program's code leaves it: a row of these procedures the list does not hold (an
		///estimate added) reads the patient's rows again (ComputeEstimates' ClaimProcs.Refresh); otherwise each row the list holds takes the
		///database's values in place, and the deleted rows leave the list only when isClaimProcRemoveNeeded. Returns the list the caller keeps.
		///</summary>
		public static List<ClaimProc> ReadBack(long patNum,List<long> listProcNums,List<ClaimProc> claimProcs,
			RecomputeClaimEstimatesResponse recomputeClaimEstimatesResponse,bool isClaimProcRemoveNeeded)
		{
			HashSet<long> hashSetHeld=new HashSet<long>(claimProcs.Where(x => x.ClaimProcNum!=0).Select(x => x.ClaimProcNum));
			bool isAdded=recomputeClaimEstimatesResponse.Changed.Any(x => x.ClaimProcNum!=null && !hashSetHeld.Contains(x.ClaimProcNum.Value));
			if(isAdded) {
				return FuncReadForPatientOverride!=null ? FuncReadForPatientOverride(patNum) : ClaimProcs.Refresh(patNum);
			}
			List<long> listProcNumsRead=listProcNums.Union(recomputeClaimEstimatesResponse.Changed.Where(x => x.ProcNum!=null).Select(x => x.ProcNum!.Value))
				.Distinct().ToList();
			List<ClaimProc> listClaimProcsDb=FuncReadForProcsOverride!=null ? FuncReadForProcsOverride(listProcNumsRead)
				: ClaimProcs.RefreshForProcs(listProcNumsRead);
			Dictionary<long,ClaimProc> dictDb=listClaimProcsDb.GroupBy(x => x.ClaimProcNum).ToDictionary(x => x.Key,x => x.First());
			for(int i=0;i<claimProcs.Count;i++) {
				if(claimProcs[i].ClaimProcNum!=0 && dictDb.TryGetValue(claimProcs[i].ClaimProcNum,out ClaimProc? claimProcDb)) {
					CopyInto(claimProcDb,claimProcs[i]);
				}
			}
			if(isClaimProcRemoveNeeded) {
				HashSet<long> hashSetDeleted=new HashSet<long>(recomputeClaimEstimatesResponse.Deleted);
				claimProcs.RemoveAll(x => hashSetDeleted.Contains(x.ClaimProcNum));
			}
			return claimProcs;
		}

		///<summary>Copies every column of claimProcFrom into claimProcTo, so the caller's references see the database's row.</summary>
		public static void CopyInto(ClaimProc claimProcFrom,ClaimProc claimProcTo) {
			foreach(FieldInfo fieldInfo in _arrayFieldInfos) {
				fieldInfo.SetValue(claimProcTo,fieldInfo.GetValue(claimProcFrom));
			}
		}

		///<summary>The program's ComputeEstimates works on a copy of a hygiene procedure when the preference EnterpriseHygProcUsePriProvFee is on, so
		///the caller's procedure keeps its tax amount then; read only for a treatment-planned procedure.</summary>
		private static bool IsCopiedForHygieneFee(Procedure proc) {
			return PrefC.GetBool(PrefName.EnterpriseHygProcUsePriProvFee) && ProcedureCodes.GetProcCode(proc.CodeNum).IsHygiene;
		}
	}
}

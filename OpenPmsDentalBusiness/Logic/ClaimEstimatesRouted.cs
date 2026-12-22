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
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static partial class ClaimEstimatesRouted {
		///<summary>Tests only: reads a set of procedures' claimprocs instead of the database (ClaimProcs.RefreshForProcs).</summary>
		public static Func<List<long>,List<ClaimProc>>? FuncReadForProcsOverride { get; set; }
		///<summary>Tests only: reads a patient's claimprocs instead of the database (ClaimProcs.Refresh).</summary>
		public static Func<long,List<ClaimProc>>? FuncReadForPatientOverride { get; set; }
		private static readonly FieldInfo[] _arrayFieldInfos=typeof(ClaimProc).GetFields(BindingFlags.Public|BindingFlags.Instance);

		///<summary>Procedures.ComputeEstimates with saveToDb true: the API recomputes and writes the procedure's estimates; claimProcs is then what the
		///program's own code leaves the caller. The caller's other arguments go as G13 gives them (CLAIMS-MOVE-8, MakeRecomputeRequestFor);
		///dateHistory is the date the history list was read as of (SetCompleteInApptInList's appointment), null for today. procedureOptions
		///(CLAIMS-MOVE-11): the steps the caller runs after this procedure's recompute, done by the API in the same call (ProcFeeOld: the secondary
		///claims' fee update, E5; ProvNum: Set Complete's provider on every row of the procedure, E6); null for none.</summary>
		public static void ComputeEstimates(Procedure proc,long patNum,ref List<ClaimProc> claimProcs,bool isInitialEntry,bool isClaimProcRemoveNeeded,
			bool useProcDateOnProc,List<PatPlan>? patPlans=null,List<InsSub>? subList=null,List<ClaimProcHist>? histList=null,
			List<ClaimProcHist>? loopList=null,bool isForOrtho=false,DateTime? dateHistory=null,
			RecomputeClaimEstimatesRequestProcedureOptionsItem? procedureOptions=null)
		{
			RecomputeClaimEstimatesRequest recomputeClaimEstimatesRequest=MakeRecomputeRequestFor(proc,patNum,claimProcs,isInitialEntry,
				isClaimProcRemoveNeeded,useProcDateOnProc,patPlans,subList,histList,loopList,isForOrtho,dateHistory);
			if(procedureOptions!=null) {
				procedureOptions.ProcNum=proc.ProcNum;
				recomputeClaimEstimatesRequest.ProcedureOptions=new List<RecomputeClaimEstimatesRequestProcedureOptionsItem> { procedureOptions };
			}
			RecomputeClaimEstimatesResponse recomputeClaimEstimatesResponse=ApiClaims.RecomputeEstimates(recomputeClaimEstimatesRequest);
			LogSecondaryClaims(recomputeClaimEstimatesResponse);
			claimProcs=ReadBack(patNum,recomputeClaimEstimatesRequest.ProcNums??new List<long> { proc.ProcNum },claimProcs,recomputeClaimEstimatesResponse,
				isClaimProcRemoveNeeded);
			if(SetTaxAmtsFromResponse(new List<Procedure> { proc },recomputeClaimEstimatesResponse)) {
				return;
			}
			if(proc.ProcStatus==ProcStat.TP && !IsCopiedForHygieneFee(proc)) {
				//As the program's code ends: the sales tax estimate of a treatment-planned procedure, from its write-offs (a computation, no write).
				proc.TaxAmt=SalesTaxProcs.IsSalesTaxProc(proc) ? 0 : ClaimProcs.ComputeSalesTax(proc,claimProcs,true);
			}
		}

		///<summary>CLAIMS-MOVE-8 (G13, OpenPMS-Dental-API bffdbba and 7897e7e): recomputeClaimEstimates' body for one program call, with what the
		///caller passed beside the procedure: PlanNums empty when it passed no coverage (HL7's interface procedures; nothing is estimated or removed),
		///the plans of its coverage for an ortho call (Ortho Auto Claims' one plan), else null (the patient's current plans, which every other caller
		///passes); IsForOrtho; History when it passed a history list, ExcludeOwnHistory when that list holds none of the procedures' own rows (Edit
		///Procedure's close takes them out; for a procedure with no history the two agree); Cumulative with the procedures of its loop list before
		///this one in ProcNums, in their order (each is recomputed as the program's loop just computed it, so this one counts their pending
		///benefits); HistoryDate; IgnoreExistingClaimProcs when the caller's list holds none of the procedure's rows (an empty list, as Edit
		///Procedure's code change, Appointments' recall and per-visit fills and Ortho Auto Claims pass: the program then looks at no existing row),
		///and only when the procedure is alone in the call: the API applies it to every procedure of the call, and those of the loop list have
		///estimates, so each of them would get a second one. The API finds none for a new procedure without being told.
		///</summary>
		public static RecomputeClaimEstimatesRequest MakeRecomputeRequestFor(Procedure proc,long patNum,List<ClaimProc> claimProcs,bool isInitialEntry,
			bool isClaimProcRemoveNeeded,bool useProcDateOnProc,List<PatPlan>? patPlans,List<InsSub>? subList,List<ClaimProcHist>? histList,
			List<ClaimProcHist>? loopList,bool isForOrtho,DateTime? dateHistory)
		{
			List<long> listProcNums=(loopList??new List<ClaimProcHist>()).Select(x => x.ProcNum).Where(x => x>0 && x!=proc.ProcNum).Distinct().ToList();
			listProcNums.Add(proc.ProcNum);
			RecomputeClaimEstimatesRequest recomputeClaimEstimatesRequest=ApiClaims.MakeRecomputeRequest(patNum,listProcNums,isInitialEntry,
				isClaimProcRemoveNeeded,useProcDateOnProc);
			if(patPlans!=null && patPlans.Count==0) {
				recomputeClaimEstimatesRequest.PlanNums=new List<long>();
			}
			else if(isForOrtho && patPlans!=null) {
				recomputeClaimEstimatesRequest.PlanNums=patPlans.Select(x => GetPlanNum(x,subList)).Where(x => x>0).Distinct().ToList();
			}
			recomputeClaimEstimatesRequest.IsForOrtho=isForOrtho ? (bool?)true : null;
			if(histList!=null) {
				recomputeClaimEstimatesRequest.History=true;
				HashSet<long> hashSetProcNums=new HashSet<long>(listProcNums);
				recomputeClaimEstimatesRequest.ExcludeOwnHistory=histList.Any(x => hashSetProcNums.Contains(x.ProcNum)) ? null : (bool?)true;
			}
			recomputeClaimEstimatesRequest.Cumulative=listProcNums.Count>1 ? (bool?)true : null;
			recomputeClaimEstimatesRequest.HistoryDate=dateHistory.HasValue && dateHistory.Value.Year>1880 ? DateOnly.FromDateTime(dateHistory.Value) : (DateOnly?)null;
			recomputeClaimEstimatesRequest.IgnoreExistingClaimProcs=listProcNums.Count==1 && !claimProcs.Any(x => x.ProcNum==proc.ProcNum) ? (bool?)true : null;
			return recomputeClaimEstimatesRequest;
		}

		#region Procedure options (CLAIMS-MOVE-11: G30, E5, E6)
		///<summary>E5: ProcFeeOld for a procedure whose fee a save changed (procFeeOld its fee before), as the program passes it to
		///ClaimFeeForSecondary.UpdateForProcFeeChange; null when the fee did not change (the program's update then does nothing).</summary>
		public static RecomputeClaimEstimatesRequestProcedureOptionsItem? MakeFeeChangeOptions(Procedure procedure,double procFeeOld) {
			if(procedure.ProcNum==0 || CompareDouble.IsEqual(procFeeOld,procedure.ProcFee)) {
				return null;
			}
			return new RecomputeClaimEstimatesRequestProcedureOptionsItem { ProcNum=procedure.ProcNum,ProcFeeOld=(decimal)Math.Round(procFeeOld,2) };
		}

		///<summary>The most procedures updateSecondaryClaimFees takes in one call (the specification's maxItems).</summary>
		private const int MaxSecondaryClaimFeeProcedures=1000;

		///<summary>E5 where the program calls ClaimFeeForSecondary.UpdateForProcFeeChange without a recompute just before it (the appointment's
		///provider and fee update, Edit All Procedures for a procedure whose date did not change): updateSecondaryClaimFees (G31) for the
		///procedures whose fee changed, with their ProcFeeOld, after their save. The API recalculates each unsent secondary claim of theirs as
		///CalculateAndUpdateSecondaries does, with the ClaimEdit log, under ClaimUpdateFeeForSecondary, and recomputes no estimates, as the program.
		///Nothing is sent when no fee changed; more than 1000 procedures go in calls of 1000. patNum names the patient in the log only. Returns the
		///secondary claims the API recalculated. Throws ApiException.</summary>
		public static List<long> UpdateSecondaryClaimsForFeeChange(long patNum,List<(Procedure procedure,double procFeeOld)> listProcedures) {
			List<UpdateSecondaryClaimFeesRequestProceduresItem> listItems=listProcedures
				.Select(x => MakeFeeChangeOptions(x.procedure,x.procFeeOld)).Where(x => x!=null).Select(x => x!)
				.GroupBy(x => x.ProcNum).Select(x => x.First())
				.Select(x => new UpdateSecondaryClaimFeesRequestProceduresItem { ProcNum=x.ProcNum,ProcFeeOld=x.ProcFeeOld??0 }).ToList();
			List<long> listClaimNums=new List<long>();
			for(int i=0;i<listItems.Count;i+=MaxSecondaryClaimFeeProcedures) {
				UpdateSecondaryClaimFeesRequest updateSecondaryClaimFeesRequest=new UpdateSecondaryClaimFeesRequest {
					Procedures=listItems.Skip(i).Take(MaxSecondaryClaimFeeProcedures).ToList()
				};
				UpdateSecondaryClaimFeesResponse updateSecondaryClaimFeesResponse=ApiClaims.UpdateSecondaryClaimFees(updateSecondaryClaimFeesRequest);
				listClaimNums.AddRange(updateSecondaryClaimFeesResponse.SecondaryClaimNums??new List<long>());
			}
			LogSecondaryClaims(patNum,listClaimNums);
			return listClaimNums;
		}

		///<summary>CLAIMS-MOVE-12 (F6): UpdateSecondaryClaimsForFeeChange where the program's own update could not fail (the appointment's provider
		///and fee change, after the procedures are saved): a failure is logged with the IDs and shown in the API's words, and the caller goes on;
		///the secondary claims keep their fees. Returns the secondary claims recalculated (none on a failure).</summary>
		public static List<long> UpdateSecondaryClaimsForFeeChangeShown(long patNum,List<(Procedure procedure,double procFeeOld)> listProcedures) {
			try {
				return UpdateSecondaryClaimsForFeeChange(patNum,listProcedures);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: updateSecondaryClaimFees for patient "+patNum.ToString(System.Globalization.CultureInfo.InvariantCulture)
					+" failed: "+ex.ToLogLine()+"; the secondary claims keep their fees.");
				ClaimsOutsideRouted.ShowFailure(ex);
				return new List<long>();
			}
		}

		///<summary>The secondary claims a recompute with ProcFeeOld recalculated, logged by number (the program's ClaimEdit log is the API's).</summary>
		private static void LogSecondaryClaims(RecomputeClaimEstimatesResponse recomputeClaimEstimatesResponse) {
			if((recomputeClaimEstimatesResponse.SecondaryClaimNums?.Count??0)==0) {
				return;
			}
			ApiLog.Write("CLAIMS-MOVE: recomputeClaimEstimates recalculated the secondary claims "
				+string.Join(",",recomputeClaimEstimatesResponse.SecondaryClaimNums!.Select(x => x.ToString(System.Globalization.CultureInfo.InvariantCulture)))
				+" for a fee change.");
		}

		///<summary>The secondary claims updateSecondaryClaimFees recalculated, logged by number (the program's ClaimEdit log is the API's).</summary>
		private static void LogSecondaryClaims(long patNum,List<long> listClaimNums) {
			if(listClaimNums.Count==0) {
				return;
			}
			ApiLog.Write("CLAIMS-MOVE: updateSecondaryClaimFees recalculated the secondary claims "
				+string.Join(",",listClaimNums.Select(x => x.ToString(System.Globalization.CultureInfo.InvariantCulture)))
				+" for a fee change (patient "+patNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+").");
		}

		///<summary>E6: Set Complete's ClaimProcs.SetProvForProc with the claims area served: the API set the provider on the procedure's rows in the
		///recompute (ProvNum); the caller's rows take it in memory as the program's code leaves them, nothing written here.</summary>
		public static void SetProvForProcInMemory(Procedure procedure,List<ClaimProc> listClaimProcs) {
			for(int i=0;i<listClaimProcs.Count;i++) {
				if(listClaimProcs[i].ProcNum==procedure.ProcNum && listClaimProcs[i].ProvNum!=procedure.ProvNum) {
					listClaimProcs[i].ProvNum=procedure.ProvNum;
				}
			}
		}
		#endregion Procedure options (CLAIMS-MOVE-11: G30, E5, E6)

		private static long GetPlanNum(PatPlan patPlan,List<InsSub>? subList) {
			InsSub? insSub=subList?.FirstOrDefault(x => x.InsSubNum==patPlan.InsSubNum);
			return insSub?.PlanNum??0;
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

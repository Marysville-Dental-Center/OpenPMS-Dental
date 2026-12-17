// CLAIMS-MOVE-10 (docs/specs/claims-move-program.md, sections 4.1 and 7; the close audit's E4): the Treatment Plan module's save of the active
// plan's estimates (TreatmentPlanModules.GetActiveTpPlanTpRows: ClaimProcs.Synch, on every showing of the active plan dated today and on a
// treatment plan sheet) with the claims area served by the OpenPMS API. The program's save is not a cache: it writes the estimates the plan's
// loop computed (each procedure counting the pending benefits of those before it, in the plan's order), which the Account, the Chart, Edit
// Procedure and the claims read afterwards. So the API recomputes and writes them with the same arguments (recomputeClaimEstimates: the plan's
// procedures in its order, Cumulative and History), and the module's list is left as Synch leaves it: the values it shows are the preview's, a
// new row takes the number the API gave it, a row marked DoDelete leaves the list.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static partial class ClaimEstimatesRouted {
		///<summary>recomputeClaimEstimates' body for the treatment plan's save: the plan's procedures in its order, the Canadian labs left to their
		///parents (the loop skips them), Cumulative (the loop list) when there is more than one, History (the module's history list); the module's
		///computation passes no isClaimProcRemoveNeeded (Synch then takes the deleted rows out). CLAIMS-MOVE-11 (G30): funcEstimateDate gives the date
		///a procedure is estimated as of when it is not today (TpEstimateDates: a procedure on a scheduled appointment, the appointment's date), sent
		///as its EstimateDate; the others are the API's default, today (the save runs only for a plan dated today).</summary>
		public static RecomputeClaimEstimatesRequest MakeTreatPlanRequest(long patNum,List<Procedure> listProceduresForTp,
			Func<Procedure,DateTime?>? funcEstimateDate=null)
		{
			List<Procedure> listProceduresComputed=listProceduresForTp.Where(x => x.ProcNumLab==0).ToList();
			List<long> listProcNums=listProceduresComputed.Select(x => x.ProcNum).ToList();
			RecomputeClaimEstimatesRequest recomputeClaimEstimatesRequest=ApiClaims.MakeRecomputeRequest(patNum,listProcNums,false,false,false);
			recomputeClaimEstimatesRequest.History=true;
			recomputeClaimEstimatesRequest.Cumulative=(recomputeClaimEstimatesRequest.ProcNums?.Count??0)>1 ? (bool?)true : null;
			if(funcEstimateDate!=null) {
				List<RecomputeClaimEstimatesRequestProcedureOptionsItem> listOptions=new List<RecomputeClaimEstimatesRequestProcedureOptionsItem>();
				foreach(Procedure procedure in listProceduresComputed) {
					DateTime? dateEstimate=funcEstimateDate(procedure);
					if(procedure.ProcNum>0 && dateEstimate.HasValue && dateEstimate.Value.Year>1880 && listOptions.All(x => x.ProcNum!=procedure.ProcNum)) {
						listOptions.Add(new RecomputeClaimEstimatesRequestProcedureOptionsItem { ProcNum=procedure.ProcNum,
							EstimateDate=DateOnly.FromDateTime(dateEstimate.Value) });
					}
				}
				recomputeClaimEstimatesRequest.ProcedureOptions=listOptions.Count==0 ? null : listOptions;
			}
			return recomputeClaimEstimatesRequest;
		}

		///<summary>ClaimProcs.Synch for the Treatment Plan module's active plan, with the claims area served: the API recomputes and writes the plan's
		///estimates (MakeTreatPlanRequest); then each row the preview added (ClaimProcNum 0) takes the number of the database's row of its procedure,
		///plan and subscription that the list does not hold yet, and the rows marked DoDelete leave the list, as Synch leaves it. The values in the
		///list stay the preview's (what the module shows). Nothing is sent when the plan has no procedure the loop computes. Throws ApiException.
		///</summary>
		public static void SaveTreatPlanEstimates(long patNum,List<ClaimProc> listClaimProcs,List<Procedure> listProceduresForTp,
			Func<Procedure,DateTime?>? funcEstimateDate=null)
		{
			RecomputeClaimEstimatesRequest recomputeClaimEstimatesRequest=MakeTreatPlanRequest(patNum,listProceduresForTp,funcEstimateDate);
			if(recomputeClaimEstimatesRequest.ProcNums!=null) {
				ApiClaims.RecomputeEstimates(recomputeClaimEstimatesRequest);
				List<ClaimProc> listClaimProcsNew=listClaimProcs.FindAll(x => x.ClaimProcNum==0 && !x.DoDelete);
				if(listClaimProcsNew.Count>0) {
					List<long> listProcNumsNew=listClaimProcsNew.Select(x => x.ProcNum).Distinct().ToList();
					List<ClaimProc> listClaimProcsDb=FuncReadForProcsOverride!=null ? FuncReadForProcsOverride(listProcNumsNew)
						: ClaimProcs.RefreshForProcs(listProcNumsNew);
					HashSet<long> hashSetTaken=new HashSet<long>(listClaimProcs.Where(x => x.ClaimProcNum!=0).Select(x => x.ClaimProcNum));
					foreach(ClaimProc claimProc in listClaimProcsNew) {
						ClaimProc? claimProcDb=listClaimProcsDb.FirstOrDefault(x => !hashSetTaken.Contains(x.ClaimProcNum) && x.ProcNum==claimProc.ProcNum
							&& x.PlanNum==claimProc.PlanNum && x.InsSubNum==claimProc.InsSubNum && x.Status==claimProc.Status);
						if(claimProcDb==null) {
							continue;//The API made no such row (it decided otherwise): the row stays the preview's, unsaved, as Synch would not leave it.
						}
						claimProc.ClaimProcNum=claimProcDb.ClaimProcNum;
						hashSetTaken.Add(claimProcDb.ClaimProcNum);
					}
				}
			}
			listClaimProcs.RemoveAll(x => x.DoDelete);
		}
	}
}

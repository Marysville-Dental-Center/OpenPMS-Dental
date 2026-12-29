// MA-ROUTE-PROC (docs/specs/api-procedures.md, 7.1): the Insurance History window's dates, and those an eligibility answer brings, through the OpenPMS API
// (saveProcedureInsuranceHistory): the existing-other procedures, their insurance history rows, the Audit Trail and the recalls are the API's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.Procs {
	public static class InsuranceHistoryApi {
		///<summary>InsHistDates.GetProcsForInsSub (READS-INS, piece 5): first the rows of the coverage, which are few, then their procedures. Throws ApiException.</summary>
		internal static List<DbProcedure> GetProcs(long patNum,long insSubNum,out List<DbClaimProc> listClaimProcs) {
			List<DbClaimProc> listClaimProcsAll=ApiRows.List(new ClaimProcFilter { PatNum=patNum,InsSubNum=insSubNum,Statuses=new[] { ClaimProcStatus.InsHist,ClaimProcStatus.Received } });
			List<DbProcedure> listProcedures=ApiRows.GetMany<DbProcedure>(listClaimProcsAll.Select(x => x.ProcNum).Where(x => x>0).Distinct().ToList())
				.FindAll(x => x.PatNum==patNum && (x.ProcStatus==ProcStat.EO || x.ProcStatus==ProcStat.C));
			HashSet<long> setProcNums=listProcedures.Select(x => x.ProcNum).ToHashSet();
			listClaimProcs=listClaimProcsAll.FindAll(x => setProcNums.Contains(x.ProcNum));
			return listProcedures;
		}

		///<summary>The window's changes, in one request; the user has said already that removed dates may go. Returns what was not saved and why, and the dates saved that the
		///window does not show. Throws ApiException when it is refused: nothing is saved then.</summary>
		public static List<string> Save(long patNum,long insSubNum,List<InsHistAction> listActions) {
			//Completed procedures are never changed here.
			List<InsHistAction> listSent=listActions.FindAll(x => x.ActionType==InsHistActionType.Insert || x.Procedure?.ProcStatus==ProcStat.EO);
			if(listSent.Count==0) {
				return new List<string>();
			}
			JsonObject body=MakeBody(patNum,insSubNum,listSent.Select(x => MakeItem(x.InsHistCategory,x.ActionType==InsHistActionType.Insert ? 0 : x.Procedure.ProcNum,
				x.ActionType==InsHistActionType.Remove ? DateTime.MinValue : x.DateNew)));
			if(listSent.Exists(x => x.ActionType==InsHistActionType.Remove)) {
				body["Answers"]=new JsonObject { ["dates_removed"]=ProcedureCalls.Yes };
			}
			return GetWarnings(Send(listActions,body));
		}

		///<summary>One date of a row: a new one, or with procNum the new date of that existing-other procedure. A failure throws ClaimsAreaFailedException, as it does without the
		///API, which the reader of an eligibility answer reports with the line. etransNum271: the stored answer the date comes from, 0 for none: the API reads it there, and then
		///moves the procedure whichever coverage it is history of, as the program does.</summary>
		public static InsHistSaveResult SaveOne(long patNum,long insSubNum,InsHistCategory insHistCategory,long procNum,DateTime date,long etransNum271=0) {
			JsonObject jsonObject;
			try {
				JsonObject body=MakeBody(patNum,insSubNum,new[] { MakeItem(insHistCategory,procNum,date) });
				if(etransNum271>0) {
					body[nameof(SaveProcedureInsuranceHistoryRequest.EtransNum)]=etransNum271;
				}
				jsonObject=Send(new object(),body);
			}
			catch(ApiException ex) {
				throw new ClaimsAreaFailedException(ProcedureCalls.GetPlainText(ex),ex);
			}
			if(jsonObject["ProcNumsCreated"] is JsonArray jsonArrayCreated && jsonArrayCreated.Count>0) {
				return InsHistSaveResult.Inserted;
			}
			if(jsonObject["ProcNumsUpdated"] is JsonArray jsonArrayUpdated && jsonArrayUpdated.Count>0) {
				return InsHistSaveResult.Updated;
			}
			throw new ClaimsAreaFailedException(string.Join(" ",GetWarnings(jsonObject)),null!);
		}

		private static JsonObject MakeBody(long patNum,long insSubNum,IEnumerable<JsonObject> enumerableItems) {
			return new JsonObject { ["PatNum"]=patNum,["InsSubNum"]=insSubNum,["Items"]=new JsonArray(enumerableItems.Select(x => (JsonNode?)x).ToArray()) };
		}

		///<summary>date MinValue: removed.</summary>
		private static JsonObject MakeItem(InsHistCategory insHistCategory,long procNum,DateTime date) {
			JsonObject jsonObject=new JsonObject { ["CodeGroupNum"]=insHistCategory.CodeGroupNum };
			if(insHistCategory.IsQuadrant) {
				jsonObject["Quadrant"]=insHistCategory.Quadrant;
			}
			if(procNum>0) {
				jsonObject["ProcNum"]=procNum;
			}
			jsonObject["ProcDate"]=date.Year>1880 ? ProcedureSaves.ToDate(date) : null;
			return jsonObject;
		}

		private static JsonObject Send(object saved,JsonObject body) {
			return ProcedureCalls.Save<JsonObject>(saved,ApiOperations.SaveProcedureInsuranceHistory,body).Value!;
		}

		private static List<string> GetWarnings(JsonObject jsonObject) {
			return (jsonObject["Warnings"] as JsonArray??new JsonArray()).Select(x => (string?)x??"").Where(x => x!="").ToList();
		}
	}
}

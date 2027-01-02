// MA-ROUTE-PROC (docs/specs/api-procedures.md, 7.1): the Insurance History window's dates, and those an eligibility answer brings, through the OpenPMS API
// (saveProcedureInsuranceHistory): the existing-other procedures, their insurance history rows, the Audit Trail and the recalls are the API's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.Procs {
	public static class InsuranceHistoryApi {
		///<summary>InsHistDates.GetShown (READS-INS, piece 5), in one call. Throws ApiException.</summary>
		internal static InsHistShown GetShown(long patNum,long insSubNum,List<InsHistCategory> listInsHistCategories) {
			string ToText(long key) => key.ToString(CultureInfo.InvariantCulture);
			ApiResponse<ProcedureInsuranceHistoryEdit> apiResponse=SetupLists.SetupListCalls.Send<ProcedureInsuranceHistoryEdit>(new ApiCall(ApiOperations.GetProcedureInsuranceHistoryEdit) {
				Query=new[] { KeyValuePair.Create("PatNum",ToText(patNum)),KeyValuePair.Create("InsSubNum",ToText(insSubNum)) } });
			ProcedureInsuranceHistoryEdit procedureInsuranceHistoryEdit=apiResponse.Value!;
			InsHistShown insHistShown=new InsHistShown { ETag=apiResponse.ETag };
			foreach(ProcedureInsuranceHistoryRow procedureInsuranceHistoryRow in procedureInsuranceHistoryEdit.Rows) {
				string key=new InsHistCategory { CodeGroupNum=procedureInsuranceHistoryRow.CodeGroupNum,Quadrant=procedureInsuranceHistoryRow.Quadrant }.Key;
				insHistShown.DictProceduresByRow[key]=procedureInsuranceHistoryRow.Dates.Take(InsHistDates.DATES_PER_CATEGORY).Select(x => ToProcedure(patNum,x)).ToList();
				if(!procedureInsuranceHistoryRow.HasValidHistProcCode) {
					insHistShown.HashSetRowsWithoutCode.Add(key);
				}
			}
			insHistShown.HasOtherRows=!insHistShown.DictProceduresByRow.Keys.ToHashSet().SetEquals(listInsHistCategories.Select(x => x.Key));
			return insHistShown;
		}

		private static DbProcedure ToProcedure(long patNum,ProcedureInsuranceHistoryDate procedureInsuranceHistoryDate) {
			//Only the two that are history. Another value must not make a date that can be changed.
			ProcStat procStat=procedureInsuranceHistoryDate.ProcStatus switch {
				nameof(ProcStat.EO) => ProcStat.EO,
				nameof(ProcStat.C) => ProcStat.C,
				_ => throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetProcedureInsuranceHistoryEdit.OperationId,nameof(ProcedureInsuranceHistoryDate.ProcStatus)),
			};
			return new DbProcedure { PatNum=patNum,ProcNum=procedureInsuranceHistoryDate.ProcNum,ProcStatus=procStat,CodeNum=procedureInsuranceHistoryDate.CodeNum,Surf=procedureInsuranceHistoryDate.Surf,
				ProcDate=procedureInsuranceHistoryDate.ProcDate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
				DateEntryC=procedureInsuranceHistoryDate.DateEntryC?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue };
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
			return ProcedureCalls.Save<JsonObject>(saved,ApiOperations.SaveProcedureInsuranceHistory,body,funcReadETag:() => Rows.ShownRecords.GetETag(ApiOperations.SaveProcedureInsuranceHistory)).Value!;
		}

		private static List<string> GetWarnings(JsonObject jsonObject) {
			return (jsonObject["Warnings"] as JsonArray??new JsonArray()).Select(x => (string?)x??"").Where(x => x!="").ToList();
		}
	}
}

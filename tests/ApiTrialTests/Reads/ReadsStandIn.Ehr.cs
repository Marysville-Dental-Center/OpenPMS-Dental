// READS-G10: the EHR's operations of the stand-in (ReadsStandIn) that are more than a table's rows: the lab orders, each with the number of its results, by the patient or by an order's number, and the results of a patient.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using EhrLab=OpenPmsDentalBusiness.EhrLab;
using EhrLabResult=OpenPmsDentalBusiness.EhrLabResult;

namespace ApiTrialTests.Reads {
	public sealed partial class ReadsStandIn {
		///<summary>Null: the operation is none of these.</summary>
		private static JsonObject? AnswerEhr(MySqlConnection mySqlConnection,ApiOperation apiOperation,Dictionary<string,string> dictQuery) {
			if(apiOperation.OperationId==ApiRowTables.Get<EhrLabResult>().List!.OperationId && dictQuery.TryGetValue("PatNum",out string? patNum)) {//no column of the table
				return new JsonObject { ["Items"]=new JsonArray(GetRows<EhrLabResult>(mySqlConnection,"SELECT ehrlabresult.* FROM ehrlabresult INNER JOIN ehrlab ON ehrlab.EhrLabNum=ehrlabresult.EhrLabNum WHERE ehrlab.PatNum="
					+long.Parse(patNum,CultureInfo.InvariantCulture)+" ORDER BY EhrLabResultNum").Select(x => (JsonNode?)ApiRowValues.ToJson(ApiRowTables.Get<EhrLabResult>(),x)).ToArray()),["Next"]=null,["ServerDateTime"]="2026-12-01T00:00:00Z" };
			}
			if(apiOperation.OperationId!=ApiOperations.ListEhrLabs.OperationId) {
				return null;
			}
			string? number=dictQuery.GetValueOrDefault("OrderNumber");
			string? root=dictQuery.GetValueOrDefault("OrderUniversalID");
			List<EhrLab> listEhrLabs=GetRows<EhrLab>(mySqlConnection,"SELECT * FROM ehrlab ORDER BY EhrLabNum").Where(x => (!dictQuery.ContainsKey("PatNum") || x.PatNum==long.Parse(dictQuery["PatNum"],CultureInfo.InvariantCulture))
				&& (number==null || (x.PlacerOrderNum==number && x.PlacerOrderUniversalID==root) || (x.FillerOrderNum==number && x.FillerOrderUniversalID==root))).ToList();
			ILookup<long,long> lookupResults=GetNums(mySqlConnection,"SELECT EhrLabNum FROM ehrlabresult").ToLookup(x => x);
			return new JsonObject { ["Items"]=new JsonArray(listEhrLabs.Select(x => {
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<EhrLab>(),x);
				jsonObject["ResultCount"]=lookupResults[x.EhrLabNum].Count();
				return (JsonNode?)jsonObject;
			}).ToArray()),["Next"]=null,["ServerDateTime"]="2026-12-01T00:00:00Z" };
		}
	}
}

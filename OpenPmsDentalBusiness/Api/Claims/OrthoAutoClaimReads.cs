// READS-ORTHO, part 3 (docs/port-notes/READS-ORTHO.md): the coverages whose next automatic ortho claim is due, from listOrthoAutoClaims, made into the rows that PatPlans.GetOutstandingOrtho reads from the
// database; and what an earlier try left of the rows that a claim is about to be made for, asked for all of them at once. By the switch of the area (ApiRouting.AreasReadInThisBuild).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>The answers throw ApiException (invalid_answer) when they cannot be used.</summary>
	public static class OrthoAutoClaimReads {
		///<summary>Whether this build reads the list through the API, answered without the API. It belongs to the claims.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Claims);
		}

		///<param name="clinicNum">0 for the rows without a clinic; null for all that the user may see.</param>
		public static ApiListQuestion Ask(long? clinicNum) {
			return new ApiListQuestion(ApiOperations.ListOrthoAutoClaims,new[] { ("ClinicNums",clinicNum?.ToString(CultureInfo.InvariantCulture)) });
		}

		///<summary>With the columns of PatPlans.GetOutstandingOrtho.</summary>
		public static DataTable MakeTable() {
			DataTable table=new DataTable();
			foreach(string name in new[] { "Patient","CarrierName" }) {
				table.Columns.Add(name,typeof(string));
			}
			foreach(string name in new[] { "OrthoAutoNextClaimDate","LastSent","DateBanding" }) {
				table.Columns.Add(name,typeof(DateTime));
			}
			foreach(string name in new[] { "PatNum","MonthsTreat","NumSent","AutoCodeNum","ProvNum","ClinicNum","PatPlanNum","InsSubNum","PlanNum" }) {
				table.Columns.Add(name,typeof(long));
			}
			return table;
		}

		///<summary>The list, in the order of the API.</summary>
		public static DataTable Read(JsonObject jsonObject) {
			DataTable table=MakeTable();
			foreach(OrthoAutoClaim item in ReadItems(jsonObject).DistinctBy(x => x.PatPlanNum)) {//one that moved between two pages meanwhile
				DataRow row=table.NewRow();
				row["Patient"]=item.LName+", "+item.FName;
				row["CarrierName"]=item.CarrierName;
				row["OrthoAutoNextClaimDate"]=item.OrthoAutoNextClaimDate.ToDateTime(TimeOnly.MinValue);
				row["LastSent"]=ToCell(item.DateLastSent);
				row["DateBanding"]=ToCell(item.DateBanding);
				row["PatNum"]=item.PatNum;
				row["MonthsTreat"]=item.MonthsTreat;
				row["NumSent"]=item.SentCount==0 ? DBNull.Value : (object)item.SentCount;//no claim yet: empty, as from the database
				row["AutoCodeNum"]=item.CodeNum??0;
				row["ProvNum"]=item.ProvNum??0;
				row["ClinicNum"]=item.ClinicNum??0;
				row["PatPlanNum"]=item.PatPlanNum;
				row["InsSubNum"]=item.InsSubNum;
				row["PlanNum"]=item.PlanNum;
				table.Rows.Add(row);
			}
			return table;
		}

		///<summary>What an earlier try left of each of these coverages, by PatPlanNum, as OrthoAutoClaims.GetEarlier says it of one: with one question for all of them, and one more for a procedure that was left.
		///A coverage that is not due any more, or due on another day than its row says, has no entry. It waits for the answer. Throws ApiException.</summary>
		public static Dictionary<long,OrthoAutoEarlier> GetEarlier(IReadOnlyDictionary<long,DateTime> dictDatesDue) {
			Dictionary<long,OrthoAutoEarlier> dictEarlier=new Dictionary<long,OrthoAutoEarlier>();
			foreach(long[] arrayPatPlanNums in dictDatesDue.Keys.Chunk(ApiTransport.ValuesPerCall)) {
				JsonObject jsonObject=SetupLists.SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.ListOrthoAutoClaims) { Query=new[] {
					KeyValuePair.Create("PatPlanNums",string.Join(",",arrayPatPlanNums.Select(x => x.ToString(CultureInfo.InvariantCulture)))),
					KeyValuePair.Create("Limit",arrayPatPlanNums.Length.ToString(CultureInfo.InvariantCulture)) } }).Value!;
				foreach(OrthoAutoClaim item in ReadItems(jsonObject)) {
					if(!dictDatesDue.TryGetValue(item.PatPlanNum,out DateTime dateDue) || DateOnly.FromDateTime(dateDue)!=item.OrthoAutoNextClaimDate) {
						continue;
					}
					DbProcedure? procedure=item.HasClaim || item.ProcNum==null ? null : ApiRows.Get<DbProcedure>(item.ProcNum.Value);
					dictEarlier[item.PatPlanNum]=new OrthoAutoEarlier(procedure,item.HasClaim);
				}
			}
			return dictEarlier;
		}

		private static List<OrthoAutoClaim> ReadItems(JsonObject jsonObject) {
			try {
				return (jsonObject.Deserialize<Api.OrthoAutoClaims>(ApiJson.Options)??throw new JsonException()).Items;
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListOrthoAutoClaims.OperationId,"Items");//the reason could quote a value
			}
		}

		private static object ToCell(DateOnly? date) => date==null ? DBNull.Value : (object)date.Value.ToDateTime(TimeOnly.MinValue);
	}
}

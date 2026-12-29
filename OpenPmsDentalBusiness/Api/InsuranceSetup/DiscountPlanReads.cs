// READS-SETUP (docs/port-notes/READS-SETUP.md, section 4): the discount plans with how many patients each has, and their names, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class DiscountPlanReads {
		///<summary>Every plan with the number of its patients, those who are deleted or deceased left out. Few: one answer has them.</summary>
		public static List<(DiscountPlan discountPlan,int count)> GetAll() {
			List<(DiscountPlan discountPlan,int count)> listPlans=new List<(DiscountPlan discountPlan,int count)>();
			ApiOperation apiOperation=ApiRowTables.Get<DiscountPlan>().List!;
			JsonObject jsonObject;
			List<JsonObject> listItems;
			do {
				jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(apiOperation) {
					Query=listPlans.Count==0 ? null : new[] { KeyValuePair.Create("Offset",listPlans.Count.ToString(CultureInfo.InvariantCulture)) } }).Value!;
				listItems=(jsonObject["Items"] as JsonArray??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Items")).Select(x => x!.AsObject()).ToList();
				listPlans.AddRange(listItems.Select(x => ((DiscountPlan)ApiRowValues.FromRead(ApiRowTables.Get<DiscountPlan>(),x,apiOperation.OperationId),
					ToCount(x,apiOperation.OperationId))));
			} while(jsonObject["Next"]!=null && listItems.Count>0);
			return listPlans;
		}

		public static int GetCount(long discountPlanNum) {
			ApiOperation apiOperation=ApiRowTables.Get<DiscountPlan>().Get!;
			return ToCount(SetupListCalls.SendOfRecord<JsonObject>(new ApiCall(apiOperation) { PathValues=SetupListCalls.Path("DiscountPlanNum",discountPlanNum) },"discount plan"),apiOperation.OperationId);
		}

		///<summary>By last name and first name, each patient once: at most 10,000.</summary>
		public static List<PatientNames> GetPatients(long discountPlanNum) {
			return SetupListCalls.SendOfRecord<DiscountPlanPatients>(new ApiCall(ApiOperations.ListDiscountPlanPatients) { PathValues=SetupListCalls.Path("DiscountPlanNum",discountPlanNum) },"discount plan").Items;
		}

		private static int ToCount(JsonObject jsonObject,string operationId) {
			return jsonObject["PatCount"] is JsonValue jsonValue && jsonValue.TryGetValue(out int count) ? count : throw ApiRowValues.MakeInvalidAnswer(operationId,"PatCount");
		}
	}
}

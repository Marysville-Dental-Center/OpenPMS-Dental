// READS-TP (docs/port-notes/READS-TP.md, 2.7): a patient's discount plan in one answer of the OpenPMS API (getDiscountPlanSub): the subscription, its plan and the patient's name.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public sealed class DiscountPlanSubWhole {
		public DiscountPlanSub DiscountPlanSub { get; }
		///<summary>Null when it is gone.</summary>
		public DiscountPlan? DiscountPlan { get; }
		///<summary>Last name, first name.</summary>
		public string PatientName { get; }

		///<summary>Throws ApiException for an answer that cannot be used.</summary>
		public DiscountPlanSubWhole(JsonObject jsonObject) {
			string operationId=ApiRowTables.Get<DiscountPlanSub>().Get!.OperationId;
			foreach(string part in new[] { nameof(ApiDiscountPlanSub.DiscountPlan),nameof(ApiDiscountPlanSub.PatientName) }) {
				if(!jsonObject.ContainsKey(part)) {
					throw ApiRowValues.MakeInvalidAnswer(operationId,part);//missing is not empty
				}
			}
			DiscountPlanSub=(DiscountPlanSub)ApiRowValues.FromRead(ApiRowTables.Get<DiscountPlanSub>(),jsonObject,operationId);
			DiscountPlan=jsonObject[nameof(ApiDiscountPlanSub.DiscountPlan)] is JsonObject jsonObjectPlan ? (DiscountPlan)ApiRowValues.FromRead(ApiRowTables.Get<DiscountPlan>(),jsonObjectPlan,operationId) : null;
			try {
				PatientName=TreatPlansArea.TreatPlanEditData.GetNameLF(jsonObject[nameof(ApiDiscountPlanSub.PatientName)].Deserialize<PatientNames>(ApiJson.Options));
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,nameof(ApiDiscountPlanSub.PatientName));//the reason could quote a value
			}
		}
	}

	public static class DiscountPlanSubReads {
		///<summary>Waits. Throws ApiException; its Status is 404 when it was dropped.</summary>
		public static DiscountPlanSubWhole Get(long discountSubNum) {
			return new DiscountPlanSubWhole(SetupListCalls.GetSession().Send<JsonObject>(new ApiCall(ApiRowTables.Get<DiscountPlanSub>().Get!) {
				PathValues=SetupListCalls.Path(nameof(DiscountPlanSub.DiscountSubNum),discountSubNum) }).Value!);
		}
	}
}

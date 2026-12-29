// READS-TP (docs/port-notes/READS-TP.md, 2.1): what Edit Treatment Plan of a saved plan opens with, in one answer of the OpenPMS API (getTreatPlan): the plan as it is stored now, since the patient may have signed it
// meanwhile, the name of the responsible person and the stored copy.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.TreatPlansArea {
	public sealed class TreatPlanEditData {
		///<summary>Whole, with its signatures.</summary>
		public TreatPlan TreatPlan { get; }
		///<summary>Last name, first name; "" without one, and when the person is gone.</summary>
		public string ResponsPartyName { get; }
		///<summary>Null without one, and when its document is gone.</summary>
		public ApiTreatPlanDocument? Document { get; }

		///<summary>Throws ApiException for an answer that cannot be used.</summary>
		public TreatPlanEditData(JsonObject jsonObject) {
			ApiOperation apiOperation=ApiOperations.GetTreatPlan;
			TreatPlan=(TreatPlan)ApiRowValues.FromRead(ApiRowTables.Get<TreatPlan>(),jsonObject,apiOperation.OperationId);
			foreach(string part in new[] { nameof(ApiTreatPlan.ResponsPartyName),nameof(ApiTreatPlan.Document) }) {
				if(!jsonObject.ContainsKey(part)) {
					throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,part);//missing is not empty
				}
			}
			try {
				ResponsPartyName=GetNameLF(jsonObject[nameof(ApiTreatPlan.ResponsPartyName)].Deserialize<PatientNames>(ApiJson.Options));
				Document=jsonObject[nameof(ApiTreatPlan.Document)].Deserialize<ApiTreatPlanDocument>(ApiJson.Options);
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"a part");//the reason could quote a value
			}
		}

		///<summary>Waits. Throws ApiException; its Status is 404 when the plan is gone.</summary>
		public static TreatPlanEditData Read(long treatPlanNum) {
			return new TreatPlanEditData(TreatPlanCalls.GetSession().Send<JsonObject>(new ApiCall(ApiOperations.GetTreatPlan) {
				PathValues=new Dictionary<string,long> { [nameof(TreatPlanAttach.TreatPlanNum)]=treatPlanNum } }).Value!);
		}

		internal static string GetNameLF(PatientNames? patientNames) {
			return patientNames==null ? "" : new OpenPmsDentalBusiness.Patient { LName=patientNames.LName,FName=patientNames.FName,MiddleI=patientNames.MiddleI,Preferred=patientNames.Preferred }.GetNameLF();
		}
	}
}

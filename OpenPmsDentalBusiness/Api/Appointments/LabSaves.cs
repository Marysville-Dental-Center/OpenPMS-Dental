// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.15): lab cases with their products, and laboratories with their turnaround times, each saved whole through the
// OpenPMS API. A new lab case is stored by its window's Save, or before a lab slip that needs its number.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	public static class LabSaves {
		#region Lab cases
		///<summary>Saves the lab case. labCaseOld: as the window loaded it, or last saved it; null for one that is not stored. listLabCaseProducts: null when the window does
		///not show the products, which then stay as they are. The number is put into labCase. Returns the products as stored.</summary>
		public static List<LabCaseProduct> SaveCase(LabCase labCase,LabCase? labCaseOld,List<LabCaseProduct>? listLabCaseProducts) {
			SetupListSave<JsonObject> setupListSave=new SetupListSave<JsonObject>(labCase,
				ToRow(AppointmentTables.LabCase,labCase,false).ToJsonString()+ToProducts(listLabCaseProducts??new List<LabCaseProduct>()).ToJsonString(),"lab case",
				ApiOperations.SaveLabCase,jsonObjectStored => {
					JsonObject body=ToRow(AppointmentTables.LabCase,labCase,labCaseOld==null);
					body["LabCaseNum"]=AppointmentCalls.ToKey(labCaseOld?.LabCaseNum??0);
					body["Products"]=listLabCaseProducts!=null ? ToProducts(listLabCaseProducts) : KeepRows(jsonObjectStored,"Products","LabCaseProductNum");
					return body;
				});
			if(labCaseOld!=null) {
				setupListSave.OperationRead=AppointmentOperations.GetLabCaseWhole;
				setupListSave.PathValues=AppointmentCalls.Path("LabCaseNum",labCaseOld.LabCaseNum);
				setupListSave.IsPathOfReadOnly=true;
				setupListSave.FuncIsAsLoaded=x => IsSame(AppointmentTables.LabCase,labCaseOld,x,setupListSave.OperationRead.OperationId);
			}
			ApiResponse<JsonObject> apiResponse=SetupListCalls.Save(setupListSave)!;//never null: it is always sent
			string operationId=ApiOperations.SaveLabCase.OperationId;
			labCase.LabCaseNum=GetKey(apiResponse.Value!,"LabCaseNum",operationId);
			List<LabCaseProduct> listStored=GetRows(apiResponse.Value!,"Products",operationId)
				.Select(x => (LabCaseProduct)ApiRowValues.FromJson(AppointmentTables.LabCaseProduct,x,operationId)).ToList();
			foreach(LabCaseProduct labCaseProduct in (listLabCaseProducts??new List<LabCaseProduct>()).Where(x => x.LabCaseProductNum>0)) {
				LabCaseProduct? labCaseProductStored=listStored.Find(x => x.LabCaseProductNum==labCaseProduct.LabCaseProductNum);
				if(labCaseProductStored!=null) {
					labCaseProductStored.GlidewellProduct=labCaseProduct.GlidewellProduct;//not in the answer, and not changed
				}
			}
			return listStored;
		}

		///<summary>Deletes the lab case with its products. Throws ApiInUseException while a lab slip is attached, or when it was sent electronically.</summary>
		public static void DeleteCase(long labCaseNum) {
			SetupListCalls.Delete(AppointmentOperations.GetLabCaseWhole,ApiOperations.DeleteLabCase,"LabCaseNum",labCaseNum);
		}

		///<summary>Attaches lab cases to an appointment, or to a planned one.</summary>
		public static void Attach(IReadOnlyCollection<long> listLabCaseNums,long aptNum,bool isPlanned) {
			List<long> listLabCaseNumsStored=listLabCaseNums.Where(x => x>0).Distinct().ToList();//0: a new one, deleted in its window
			if(listLabCaseNumsStored.Count==0) {
				return;
			}
			AppointmentCalls.Save<ApiEmpty>(new object(),ApiOperations.AttachLabCases,new JsonObject { ["LabCaseNums"]=AppointmentCalls.ToArray(listLabCaseNumsStored),
				[isPlanned ? "PlannedAptNum" : "AptNum"]=aptNum },what:"lab case");
		}

		private static JsonArray ToProducts(List<LabCaseProduct> listLabCaseProducts) {
			return new JsonArray(listLabCaseProducts.Select(x => {
				JsonObject jsonObject=new JsonObject { ["LabCaseProductNum"]=AppointmentCalls.ToKey(x.LabCaseProductNum) };
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in ToRow(AppointmentTables.LabCaseProduct,x,false)) {
					jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				return (JsonNode?)jsonObject;
			}).ToArray());
		}
		#endregion Lab cases

		#region Laboratories
		///<summary>Saves the laboratory with its turnaround times. laboratoryOld: as the window loaded it, null for a new one. The number is put into laboratory.</summary>
		public static void SaveLaboratory(Laboratory laboratory,Laboratory? laboratoryOld,List<LabTurnaround> listLabTurnarounds) {
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(Laboratory));
			JsonArray ToTurnarounds() {
				return new JsonArray(listLabTurnarounds.Select(x => {
					JsonObject jsonObject=ToRow(AppointmentTables.LabTurnaround,x,false);
					//One the window kept has its key; one added in it has none.
					jsonObject["LabTurnaroundNum"]=AppointmentCalls.ToKey(x.LabTurnaroundNum);
					return (JsonNode?)jsonObject;
				}).ToArray());
			}
			JsonObject body=ToRow(apiRowTable,laboratory,laboratoryOld==null);
			body["LaboratoryNum"]=AppointmentCalls.ToKey(laboratoryOld?.LaboratoryNum??0);
			body["Turnarounds"]=ToTurnarounds();
			SetupListSave<JsonObject> setupListSave=new SetupListSave<JsonObject>(laboratory,body.ToJsonString(),"laboratory",ApiOperations.SaveLaboratory,x => body);
			if(laboratoryOld!=null) {
				setupListSave.OperationRead=AppointmentOperations.GetLaboratoryWhole;
				setupListSave.PathValues=AppointmentCalls.Path("LaboratoryNum",laboratoryOld.LaboratoryNum);
				setupListSave.IsPathOfReadOnly=true;
				setupListSave.FuncIsAsLoaded=x => IsSame(apiRowTable,laboratoryOld,x,setupListSave.OperationRead.OperationId);
			}
			laboratory.LaboratoryNum=GetKey(SetupListCalls.Save(setupListSave)!.Value!,"LaboratoryNum",ApiOperations.SaveLaboratory.OperationId);
		}

		///<summary>Deletes the laboratory with its turnaround times. Throws ApiInUseException while a lab case uses it.</summary>
		public static void DeleteLaboratory(long laboratoryNum) {
			SetupListCalls.Delete(AppointmentOperations.GetLaboratoryWhole,ApiOperations.DeleteLaboratory,"LaboratoryNum",laboratoryNum);
		}
		#endregion Laboratories

		#region Rows
		///<summary>The columns a save takes; those of a create for a new row.</summary>
		private static JsonObject ToRow(ApiRowTable apiRowTable,TableBase row,bool isNew) {
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(isNew ? ApiRowUse.Create : ApiRowUse.Update))) {
				jsonObject[apiRowField.Column.Name]=ApiRowValues.ToSend(apiRowTable,apiRowField,row);
			}
			return jsonObject;
		}

		private static bool IsSame(ApiRowTable apiRowTable,TableBase row,JsonObject jsonObjectStored,string operationId) {
			return apiRowTable.Fields.Where(x => !x.IsStamp && x.Column.Uses.HasFlag(ApiRowUse.Update)).All(x => ApiRowValues.AreEqual(x,ApiRowValues.FromField(x,row),
				ApiRowValues.FromAnswer(x,jsonObjectStored,operationId)));
		}

		///<summary>The stored rows by their keys alone, which keeps each as it is.</summary>
		private static JsonArray KeepRows(JsonObject? jsonObjectStored,string name,string key) {
			return new JsonArray(jsonObjectStored==null ? Array.Empty<JsonNode?>()
				: GetRows(jsonObjectStored,name,AppointmentOperations.GetLabCaseWhole.OperationId).Select(x => (JsonNode?)new JsonObject { [key]=x[key]?.DeepClone() }).ToArray());
		}

		private static List<JsonObject> GetRows(JsonObject jsonObject,string name,string operationId) {
			return jsonObject[name] is JsonArray jsonArray ? jsonArray.Select(x => x as JsonObject??throw ApiRowValues.MakeInvalidAnswer(operationId,name)).ToList()
				: throw ApiRowValues.MakeInvalidAnswer(operationId,name);
		}

		private static long GetKey(JsonObject jsonObject,string key,string operationId) {
			long value=SetupListsApi.GetLong(jsonObject[key]);
			return value>0 ? value : throw ApiRowValues.MakeInvalidAnswer(operationId,key);
		}
		#endregion Rows
	}
}

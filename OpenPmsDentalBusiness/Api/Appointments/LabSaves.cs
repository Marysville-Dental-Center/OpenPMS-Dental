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
	///<summary>READS-APPT: a lab case with its products as the API has them, and their version: of the window's read, then of each of its saves.</summary>
	public sealed class LabCaseStored {
		public JsonObject? Whole { get; private set; }
		public string ETag { get; private set; }="";

		internal void Take(JsonObject whole,string eTag) {
			Whole=whole;
			ETag=eTag;
		}
	}

	public static class LabSaves {
		#region Lab cases
		///<summary>Saves the lab case. labCaseOld: as the window loaded it, or last saved it; null for one that is not stored. listLabCaseProducts: null when the window does
		///not show the products, which then stay as they are. labCaseStored: its version, as the window read or last saved it, for a save without a read before; it gets the new one.
		///listLabCaseProductsOld: the products as the window loaded them, or last saved them: changed here and by somebody else, the save is refused; changed by somebody else alone, theirs stay. Null for a
		///case that is not stored. The number is put into labCase. Returns the products as stored.</summary>
		public static List<LabCaseProduct> SaveCase(LabCase labCase,LabCase? labCaseOld,List<LabCaseProduct>? listLabCaseProducts,List<LabCaseProduct>? listLabCaseProductsOld,
			LabCaseStored? labCaseStored=null)
		{
			string signature=ToRow(ApiRowTables.Get<LabCase>(),labCase,false).ToJsonString()+ToProducts(listLabCaseProducts??new List<LabCaseProduct>()).ToJsonString();
			ApiResponse<JsonObject>? apiResponseKept=labCaseOld==null ? null : SetupListCalls.FinishKept<JsonObject>(labCase,signature,ApiOperations.SaveLabCase);
			if(apiResponseKept!=null) {//this window's own try before
				labCaseOld=(LabCase)ApiRowValues.FromJson(ApiRowTables.Get<LabCase>(),apiResponseKept.Value!,ApiOperations.SaveLabCase.OperationId);
				listLabCaseProductsOld=ToRows<LabCaseProduct>(apiResponseKept.Value!,"Products",ApiOperations.SaveLabCase);
				labCaseStored?.Take(apiResponseKept.Value!,apiResponseKept.ETag);
			}
			SetupListSave<JsonObject> setupListSave=new SetupListSave<JsonObject>(labCase,signature,"lab case",ApiOperations.SaveLabCase,jsonObjectStored => {
					JsonObject body=ToRow(ApiRowTables.Get<LabCase>(),labCase,labCaseOld==null);
					body["LabCaseNum"]=AppointmentCalls.ToKey(labCaseOld?.LabCaseNum??0);
					body["Products"]=listLabCaseProducts!=null && !IsOthersKept(listLabCaseProducts,listLabCaseProductsOld,jsonObjectStored,"Products",ApiOperations.GetLabCaseWhole) ? ToProducts(listLabCaseProducts)
						: KeepRows(jsonObjectStored,"Products","LabCaseProductNum");
					return body;
				});
			if(labCaseOld!=null) {
				setupListSave.OperationRead=ApiOperations.GetLabCaseWhole;
				setupListSave.PathValues=AppointmentCalls.Path("LabCaseNum",labCaseOld.LabCaseNum);
				setupListSave.IsPathOfReadOnly=true;
				setupListSave.FuncIsAsLoaded=x => IsSame(ApiRowTables.Get<LabCase>(),labCaseOld,x,setupListSave.OperationRead.OperationId)
					&& (listLabCaseProducts==null || !IsChangedByBoth(listLabCaseProducts,listLabCaseProductsOld,x,"Products",ApiOperations.GetLabCaseWhole));
				setupListSave.ETagShown=labCaseStored?.ETag??"";
				setupListSave.WholeShown=labCaseStored?.Whole;
			}
			ApiResponse<JsonObject> apiResponse=SetupListCalls.Save(setupListSave)!;//never null: it is always sent
			string operationId=ApiOperations.SaveLabCase.OperationId;
			labCase.LabCaseNum=GetKey(apiResponse.Value!,"LabCaseNum",operationId);
			labCaseStored?.Take(apiResponse.Value!,apiResponse.ETag);
			List<LabCaseProduct> listStored=GetRows(apiResponse.Value!,"Products",operationId)
				.Select(x => (LabCaseProduct)ApiRowValues.FromJson(ApiRowTables.Get<LabCaseProduct>(),x,operationId)).ToList();
			foreach(LabCaseProduct labCaseProduct in (listLabCaseProducts??new List<LabCaseProduct>()).Where(x => x.LabCaseProductNum>0)) {
				LabCaseProduct? labCaseProductStored=listStored.Find(x => x.LabCaseProductNum==labCaseProduct.LabCaseProductNum);
				if(labCaseProductStored!=null) {
					labCaseProductStored.GlidewellProduct=labCaseProduct.GlidewellProduct;//not in the answer, and not changed
				}
			}
			return listStored;
		}

		///<summary>Whether the stored products are those that the window showed when it saved: what was added in it has a number by now. False: somebody else's came with the save.</summary>
		public static bool IsAsShown(List<LabCaseProduct> listShown,List<LabCaseProduct> listStored) {
			ApiRowTable apiRowTable=ApiRowTables.Get<LabCaseProduct>();
			return listShown.Count==listStored.Count && listStored.All(x => listShown.Exists(y => (y.LabCaseProductNum==x.LabCaseProductNum || y.LabCaseProductNum==0) && IsSameRow(apiRowTable,x,y)));
		}

		///<summary>Deletes the lab case with its products. Throws ApiInUseException while a lab slip is attached, or when it was sent electronically. labCaseStored: as in SaveCase.</summary>
		public static void DeleteCase(long labCaseNum,LabCaseStored? labCaseStored=null) {
			SetupListCalls.Delete(ApiOperations.GetLabCaseWhole,ApiOperations.DeleteLabCase,"LabCaseNum",labCaseNum,eTagShown:labCaseStored?.ETag??"");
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
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in ToRow(ApiRowTables.Get<LabCaseProduct>(),x,false)) {
					jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				return (JsonNode?)jsonObject;
			}).ToArray());
		}
		#endregion Lab cases

		#region Laboratories
		///<summary>Saves the laboratory with its turnaround times. laboratoryOld and listLabTurnaroundsOld: as the window loaded them, null for a new one. Times changed here and by somebody else: refused;
		///by somebody else alone: theirs stay. The number is put into laboratory.</summary>
		public static void SaveLaboratory(Laboratory laboratory,Laboratory? laboratoryOld,List<LabTurnaround> listLabTurnarounds,List<LabTurnaround>? listLabTurnaroundsOld) {
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(Laboratory));
			JsonArray ToTurnarounds(List<LabTurnaround> listRows) {
				return new JsonArray(listRows.Select(x => {
					JsonObject jsonObject=ToRow(ApiRowTables.Get<LabTurnaround>(),x,false);
					//One the window kept has its key; one added in it has none.
					jsonObject["LabTurnaroundNum"]=AppointmentCalls.ToKey(x.LabTurnaroundNum);
					return (JsonNode?)jsonObject;
				}).ToArray());
			}
			JsonObject body=ToRow(apiRowTable,laboratory,laboratoryOld==null);
			body["LaboratoryNum"]=AppointmentCalls.ToKey(laboratoryOld?.LaboratoryNum??0);
			body["Turnarounds"]=ToTurnarounds(listLabTurnarounds);
			string signature=body.ToJsonString();
			ApiResponse<JsonObject>? apiResponseKept=laboratoryOld==null ? null : SetupListCalls.FinishKept<JsonObject>(laboratory,signature,ApiOperations.SaveLaboratory);
			if(apiResponseKept!=null) {//this window's own try before
				laboratoryOld=(Laboratory)ApiRowValues.FromJson(apiRowTable,apiResponseKept.Value!,ApiOperations.SaveLaboratory.OperationId);
				listLabTurnaroundsOld=ToRows<LabTurnaround>(apiResponseKept.Value!,"Turnarounds",ApiOperations.SaveLaboratory);
			}
			SetupListSave<JsonObject> setupListSave=new SetupListSave<JsonObject>(laboratory,signature,"laboratory",ApiOperations.SaveLaboratory,jsonObjectStored => {
				if(!IsOthersKept(listLabTurnarounds,listLabTurnaroundsOld,jsonObjectStored,"Turnarounds",ApiOperations.GetLaboratoryWhole)) {
					return body;
				}
				JsonObject bodyKeeping=body.DeepClone().AsObject();
				bodyKeeping["Turnarounds"]=ToTurnarounds(ToRows<LabTurnaround>(jsonObjectStored!,"Turnarounds",ApiOperations.GetLaboratoryWhole));
				return bodyKeeping;
			});
			if(laboratoryOld!=null) {
				setupListSave.OperationRead=ApiOperations.GetLaboratoryWhole;
				setupListSave.PathValues=AppointmentCalls.Path("LaboratoryNum",laboratoryOld.LaboratoryNum);
				setupListSave.IsPathOfReadOnly=true;
				setupListSave.FuncIsAsLoaded=x => IsSame(apiRowTable,laboratoryOld,x,setupListSave.OperationRead.OperationId)
					&& !IsChangedByBoth(listLabTurnarounds,listLabTurnaroundsOld,x,"Turnarounds",ApiOperations.GetLaboratoryWhole);
			}
			laboratory.LaboratoryNum=GetKey(SetupListCalls.Save(setupListSave)!.Value!,"LaboratoryNum",ApiOperations.SaveLaboratory.OperationId);
		}

		///<summary>Deletes the laboratory with its turnaround times. Throws ApiInUseException while a lab case uses it.</summary>
		public static void DeleteLaboratory(long laboratoryNum) {
			SetupListCalls.Delete(ApiOperations.GetLaboratoryWhole,ApiOperations.DeleteLaboratory,"LaboratoryNum",laboratoryNum);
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

		///<summary>The rows below a record are one field: whether this window changed them and somebody else changed them to something else since it read them (listOld; null: not known, and not compared).</summary>
		private static bool IsChangedByBoth<T>(List<T> listRows,List<T>? listOld,JsonObject jsonObjectStored,string name,ApiOperation apiOperation) where T:TableBase {
			if(listOld==null || IsSameRows(listRows,listOld)) {
				return false;
			}
			List<T> listStored=ToRows<T>(jsonObjectStored,name,apiOperation);
			return !IsSameRows(listStored,listOld) && !IsSameRows(listStored,listRows);
		}

		///<summary>Whether somebody else alone changed the rows: they stay as they are stored.</summary>
		private static bool IsOthersKept<T>(List<T> listRows,List<T>? listOld,JsonObject? jsonObjectStored,string name,ApiOperation apiOperation) where T:TableBase {
			return listOld!=null && jsonObjectStored!=null && IsSameRows(listRows,listOld) && !IsSameRows(ToRows<T>(jsonObjectStored,name,apiOperation),listOld);
		}

		private static List<T> ToRows<T>(JsonObject jsonObject,string name,ApiOperation apiOperation) where T:TableBase {
			return GetRows(jsonObject,name,apiOperation.OperationId).ConvertAll(x => (T)ApiRowValues.FromJson(ApiRowTables.Get<T>(),x,apiOperation.OperationId));
		}

		///<summary>The same rows by their keys, in any order. One without a key is new, so it is in no other list.</summary>
		private static bool IsSameRows<T>(List<T> listRows1,List<T> listRows2) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			long GetKeyOf(T row) {
				return (long)apiRowTable.FieldKey.GetValue(row)!;
			}
			return listRows1.Count==listRows2.Count && listRows1.All(x => GetKeyOf(x)!=0 && listRows2.Exists(y => GetKeyOf(y)==GetKeyOf(x) && IsSameRow(apiRowTable,x,y)));
		}

		private static bool IsSameRow(ApiRowTable apiRowTable,TableBase row1,TableBase row2) {
			return apiRowTable.Fields.Where(x => !x.IsStamp && x.Column.Name!=apiRowTable.Key && x.Column.Uses.HasFlag(ApiRowUse.Update))
				.All(x => ApiRowValues.AreEqual(x,ApiRowValues.FromField(x,row1),ApiRowValues.FromField(x,row2)));
		}

		///<summary>The stored rows by their keys alone, which keeps each as it is.</summary>
		private static JsonArray KeepRows(JsonObject? jsonObjectStored,string name,string key) {
			return new JsonArray(jsonObjectStored==null ? Array.Empty<JsonNode?>()
				: GetRows(jsonObjectStored,name,ApiOperations.GetLabCaseWhole.OperationId).Select(x => (JsonNode?)new JsonObject { [key]=x[key]?.DeepClone() }).ToArray());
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

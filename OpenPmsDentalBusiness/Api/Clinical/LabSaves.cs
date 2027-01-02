// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.10 and 4.11): lab orders (ehrlab and its eight tables) and medical labs through the OpenPMS API: an order saved with
// every row it has, its images, and what the medical lab window does to all orders of one specimen.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using OpenPmsDentalBusiness.Api.Rows;
using P=OpenPmsDentalBusiness;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class LabSaves {
		private const string WHAT="lab order";
		///<summary>The API does not replace an order by a message whose results are older.</summary>
		public const string CodeNewerResult="newer_result";
		///<summary>Another order has the number of the one to save.</summary>
		public const string CodeNumberTaken="order_number_taken";

		#region Lab orders
		///<summary>An order with every row it has, as it is stored now, for the window that edits it. eTag: what its save takes.</summary>
		public static P.EhrLab GetWhole(long ehrLabNum,out string eTag) {
			ApiResponse<JsonObject> apiResponse=ClinicalCalls.Read<JsonObject>(ApiOperations.GetEhrLabWhole,ClinicalCalls.Path("EhrLabNum",ehrLabNum));
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetEhrLabWhole.OperationId,"its ETag");
			}
			eTag=apiResponse.ETag;
			P.EhrLab ehrLab=new P.EhrLab();
			Fill(ehrLab,apiResponse.Value!);
			return ehrLab;
		}

		///<summary>Save of the Lab Orders window. eTag: of GetWhole, "" for a new order, which the user orders now: the API counts that. isAutoOrderNumber: the API gives it the next
		///number. ehrLab then is what is stored.</summary>
		public static void SaveWindow(P.EhrLab ehrLab,bool isNew,bool isAutoOrderNumber,string eTag) {
			JsonObject jsonObjectBody=MakeBody(ehrLab,"Window");
			jsonObjectBody["AutoOrderNumber"]=isAutoOrderNumber;
			jsonObjectBody["IsNewOrder"]=isNew;
			Save(ehrLab,jsonObjectBody,eTag);
		}

		///<summary>An order of an imported message, new or in place of the stored one with its numbers. isEvenIfOlder: also when the stored results are newer; else ApiException
		///with CodeNewerResult, and nothing is stored. ehrLab then is what is stored. patNumFrom: the patient whose chart had the order, 0 when it was not moved;
		///countImagesLeft: its images that stayed there.</summary>
		public static void SaveMessage(P.EhrLab ehrLab,bool isEvenIfOlder,out long patNumFrom,out int countImagesLeft) {
			P.EhrLabs.FitImported(ehrLab);
			JsonObject jsonObjectBody=MakeBody(ehrLab,"Message");
			jsonObjectBody["EvenIfOlder"]=isEvenIfOlder;
			jsonObjectBody["EhrLabNum"]=null;//found by its numbers, as SaveToDB does; one that was saved before the next one was refused has a key by now
			JsonObject jsonObjectAnswer=Save(ehrLab,jsonObjectBody,"");
			patNumFrom=jsonObjectAnswer["MovedFromPatNum"]?.Deserialize<long>()??0;
			countImagesLeft=jsonObjectAnswer["ImagesLeftCount"]?.Deserialize<int>()??0;
		}

		private static JsonObject Save(P.EhrLab ehrLab,JsonObject jsonObjectBody,string eTag) {
			JsonObject jsonObjectAnswer=ClinicalCalls.Save<JsonObject>(ehrLab,ApiOperations.SaveEhrLab,jsonObjectBody,funcReadETag:() => eTag,isCreating:eTag=="",what:WHAT).Value!;
			Fill(ehrLab,jsonObjectAnswer);
			return jsonObjectAnswer;
		}

		///<summary>The order with its rows; its images stay with the patient. eTag: of GetWhole.</summary>
		public static void Delete(long ehrLabNum,string eTag) {
			ClinicalCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteEhrLab,null,ClinicalCalls.Path("EhrLabNum",ehrLabNum),() => eTag,what:WHAT);
		}

		///<summary>The images attached to the order, as they are to be; or that it waits for them. What the window showed and what is stored now (funcReadStored) are merged with it.</summary>
		public static void SetImages(long ehrLabNum,bool isWaiting,List<long> listDocNums,bool isWaitingShown,List<long> listDocNumsShown,Func<(bool isWaiting,IEnumerable<long> docNums)> funcReadStored) {
			JsonObject ToBody(bool isWaitingNow,IEnumerable<long> enumerableDocNums) {
				return new JsonObject { [nameof(SetEhrLabImagesRequest.IsWaiting)]=isWaitingNow,
					[nameof(SetEhrLabImagesRequest.DocNums)]=new JsonArray(enumerableDocNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) };
			}
			ChangedWhole.Save(ApiOperations.SetEhrLabImages,"lab order",ToBody(isWaiting,listDocNums),ToBody(isWaitingShown,listDocNumsShown),() => {
				(bool isWaitingStored,IEnumerable<long> docNumsStored)=funcReadStored();
				return ToBody(isWaitingStored,docNumsStored);
			},body => {
				if(body[nameof(SetEhrLabImagesRequest.DocNums)]!.AsArray().Count>0) {
					body[nameof(SetEhrLabImagesRequest.IsWaiting)]=false;//somebody else attached one: it has not to wait any more
				}
				ClinicalCalls.Save<SetEhrLabImagesResponse>(new object(),ApiOperations.SetEhrLabImages,body,ClinicalCalls.Path("EhrLabNum",ehrLabNum));
			});
		}
		#endregion Lab orders

		#region Medical labs
		///<summary>The ordering provider of the order and of the patient's other orders with its specimen.</summary>
		public static void SetMedLabProvider(long medLabNum,long provNum) {
			ClinicalCalls.Save<SetMedLabProviderResponse>(new object(),ApiOperations.SetMedLabProvider,new SetMedLabProviderRequest { ProvNum=provNum },
				ClinicalCalls.Path("MedLabNum",medLabNum));
		}

		///<summary>The patient of the order and of the other orders with its specimen, with the files that came in their messages. Returns how many files could not be moved.</summary>
		public static int MoveMedLabs(long medLabNum,long patNum) {
			return ClinicalCalls.Save<MoveMedLabsToPatientResponse>(new object(),ApiOperations.MoveMedLabsToPatient,new MoveMedLabsToPatientRequest { PatNum=patNum },
				ClinicalCalls.Path("MedLabNum",medLabNum)).Value!.FilesNotMoved;
		}

		///<summary>The order and the patient's other orders with its specimen, with all their rows and files. Returns how many files could not be deleted.</summary>
		public static int DeleteMedLabReport(long medLabNum) {
			return ClinicalCalls.Save<DeleteMedLabReportResponse>(new object(),ApiOperations.DeleteMedLabReport,null,ClinicalCalls.Path("MedLabNum",medLabNum),
				() => Rows.ShownRecords.GetETag(ApiOperations.DeleteMedLabReport)).Value!.DocumentsLeft;
		}

		///<summary>The one-time reading of old messages again (MedLabs.ReconcileOld), which the API remembers itself: { failed, messages with another name or birth date than their chart's }.</summary>
		public static List<int> ReconcileMedLabs() {
			ReconcileMedLabsResponse reconcileMedLabsResponse=ClinicalCalls.Save<ReconcileMedLabsResponse>(new object(),ApiOperations.ReconcileMedLabs,null,timeout:TimeSpan.FromMinutes(10)).Value!;
			return new List<int> { reconcileMedLabsResponse.MessagesFailed+reconcileMedLabsResponse.FilesNotDeleted+reconcileMedLabsResponse.FilesNotStored,
				reconcileMedLabsResponse.MessagesDiffering };
		}
		#endregion Medical labs

		#region An order as the API has it
		private static JsonObject MakeBody(P.EhrLab ehrLab,string source) {
			JsonObject jsonObject=ToJson<EhrLabSave>(ehrLab);
			jsonObject["Source"]=source;
			jsonObject["Notes"]=ToArray<EhrLabNoteSave,P.EhrLabNote>(ehrLab.ListEhrLabNotes);
			jsonObject["Results"]=ToArray<EhrLabResultSave,P.EhrLabResult>(ehrLab.ListEhrLabResults,(row,jsonObjectRow) =>
				jsonObjectRow["Notes"]=ToArray<EhrLabNoteSave,P.EhrLabNote>(row.ListEhrLabResultNotes));
			jsonObject["CopyTos"]=ToArray<EhrLabResultsCopyToSave,P.EhrLabResultsCopyTo>(ehrLab.ListEhrLabResultsCopyTo);
			jsonObject["ClinicalInfos"]=ToArray<EhrLabClinicalInfoSave,P.EhrLabClinicalInfo>(ehrLab.ListRelevantClinicalInformations);
			jsonObject["Specimens"]=ToArray<EhrLabSpecimenSave,P.EhrLabSpecimen>(ehrLab.ListEhrLabSpecimens,(row,jsonObjectRow) => {
				jsonObjectRow["Conditions"]=ToArray<EhrLabSpecimenConditionSave,P.EhrLabSpecimenCondition>(row.ListEhrLabSpecimenCondition);
				jsonObjectRow["RejectReasons"]=ToArray<EhrLabSpecimenRejectReasonSave,P.EhrLabSpecimenRejectReason>(row.ListEhrLabSpecimenRejectReason);
			});
			return jsonObject;
		}

		private static void Fill(P.EhrLab ehrLab,JsonObject jsonObject) {
			FillRow(ehrLab,jsonObject);
			ehrLab.ListEhrLabNotes=ToRows<P.EhrLabNote>(jsonObject,"Notes");
			ehrLab.ListEhrLabResults=ToRows<P.EhrLabResult>(jsonObject,"Results",(row,jsonObjectRow) => row.ListEhrLabResultNotes=ToRows<P.EhrLabNote>(jsonObjectRow,"Notes"));
			ehrLab.ListEhrLabResultsCopyTo=ToRows<P.EhrLabResultsCopyTo>(jsonObject,"CopyTos");
			ehrLab.ListRelevantClinicalInformations=ToRows<P.EhrLabClinicalInfo>(jsonObject,"ClinicalInfos");
			ehrLab.ListEhrLabSpecimens=ToRows<P.EhrLabSpecimen>(jsonObject,"Specimens",(row,jsonObjectRow) => {
				row.ListEhrLabSpecimenCondition=ToRows<P.EhrLabSpecimenCondition>(jsonObjectRow,"Conditions");
				row.ListEhrLabSpecimenRejectReason=ToRows<P.EhrLabSpecimenRejectReason>(jsonObjectRow,"RejectReasons");
			});
		}

		private static JsonArray ToArray<TSave,T>(List<T> listRows,Action<T,JsonObject>? actionMore=null) where T:class {
			JsonArray jsonArray=new JsonArray();
			foreach(T row in listRows) {
				JsonObject jsonObject=ToJson<TSave>(row);
				actionMore?.Invoke(row,jsonObject);
				jsonArray.Add((JsonNode)jsonObject);
			}
			return jsonArray;
		}

		private static List<T> ToRows<T>(JsonObject jsonObject,string name,Action<T,JsonObject>? actionMore=null) where T:class,new() {
			List<T> listRows=new List<T>();
			foreach(JsonNode? jsonNode in jsonObject[name] as JsonArray??new JsonArray()) {
				JsonObject jsonObjectRow=jsonNode as JsonObject??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetEhrLabWhole.OperationId,name);
				T row=new T();
				FillRow(row,jsonObjectRow);
				actionMore?.Invoke(row,jsonObjectRow);
				listRows.Add(row);
			}
			return listRows;
		}

		///<summary>The columns TSave takes, each as the program's row has it, under the same name (one differs in its first letter's case). A code that is not chosen is null.</summary>
		private static JsonObject ToJson<TSave>(object row) {
			JsonObject jsonObject=new JsonObject();
			foreach(string name in typeof(TSave).GetProperties().Select(x => x.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name)) {
				FieldInfo? fieldInfo=row.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.IgnoreCase);
				if(fieldInfo!=null) {
					jsonObject[name]=ToNode(fieldInfo.GetValue(row),name.EndsWith("Num",StringComparison.Ordinal));
				}
			}
			return jsonObject;
		}

		private static JsonNode? ToNode(object? value,bool isKey) {
			switch(value) {
				case Enum enumValue:
					return Enum.IsDefined(enumValue.GetType(),enumValue) ? JsonValue.Create(enumValue.ToString()) : null;
				case long number:
					return isKey && number==0 ? null : JsonValue.Create(number);
				case double number:
					return JsonValue.Create((decimal)number);
				case bool isTrue:
					return JsonValue.Create(isTrue);
				case TimeSpan timeSpan:
					return JsonValue.Create((timeSpan<TimeSpan.Zero ? "-" : "")+((long)timeSpan.Duration().TotalHours).ToString("00",CultureInfo.InvariantCulture)
						+timeSpan.Duration().ToString(@"\:mm\:ss",CultureInfo.InvariantCulture));
				default:
					return JsonValue.Create((string?)value??"");
			}
		}

		private static void FillRow(object row,JsonObject jsonObject) {
			Dictionary<string,JsonNode?> dictNodes=jsonObject.ToDictionary(x => x.Key,x => x.Value,StringComparer.OrdinalIgnoreCase);
			foreach(FieldInfo fieldInfo in row.GetType().GetFields(BindingFlags.Instance|BindingFlags.Public)) {
				if(!dictNodes.TryGetValue(fieldInfo.Name,out JsonNode? jsonNode)) {
					continue;
				}
				try {
					fieldInfo.SetValue(row,FromNode(fieldInfo.FieldType,jsonNode));
				}
				catch(Exception ex) when(ex is FormatException || ex is InvalidOperationException || ex is ArgumentException || ex is OverflowException || ex is JsonException) {
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetEhrLabWhole.OperationId,fieldInfo.Name);
				}
			}
		}

		private static object? FromNode(Type type,JsonNode? jsonNode) {
			if(type.IsEnum) {//-1: not chosen, as the windows have it
				return jsonNode==null ? Enum.ToObject(type,-1) : Enum.Parse(type,jsonNode.GetValue<string>());
			}
			if(type==typeof(string)) {
				return jsonNode?.GetValue<string>()??"";
			}
			if(jsonNode==null) {
				return Activator.CreateInstance(type);
			}
			if(type==typeof(long)) {
				return jsonNode.Deserialize<long>();
			}
			if(type==typeof(double)) {
				return (double)jsonNode.Deserialize<decimal>();
			}
			if(type==typeof(bool)) {
				return jsonNode.GetValue<bool>();
			}
			if(type==typeof(TimeSpan)) {
				string[] arrayParts=jsonNode.GetValue<string>().TrimStart('-').Split(':');
				TimeSpan timeSpan=new TimeSpan(int.Parse(arrayParts[0],CultureInfo.InvariantCulture),int.Parse(arrayParts[1],CultureInfo.InvariantCulture),
					int.Parse(arrayParts.ElementAtOrDefault(2)??"0",CultureInfo.InvariantCulture));
				return jsonNode.GetValue<string>().StartsWith("-",StringComparison.Ordinal) ? timeSpan.Negate() : timeSpan;
			}
			return jsonNode.Deserialize(type);
		}
		#endregion An order as the API has it
	}
}

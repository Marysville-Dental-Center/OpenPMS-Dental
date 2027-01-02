// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, sections 3 to 5): what the saves of the setup lists that are more than a plain row share: whether the
// area is switched on, a record saved whole with the rows below it (saveAutoCode, saveRxDef, ...), its delete, and rows given new places in a
// list (reorderMountDefs, ...). Plain rows go through Api.Rows.ApiRows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using DataConnectionBase;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>A record the API saves whole: its read, save and delete, its key, and what the refusal of someone else's change calls it ("mount
	///layout"). Immutable.</summary>
	public sealed class ApiWhole {
		public ApiOperation Get { get; }
		public ApiOperation Save { get; }
		public ApiOperation Delete { get; }
		public string Key { get; }
		public string What { get; }
		///<summary>Whether the place of a row in its list is its order (a mount's slots, a pick list's items), so that a changed order is a change.
		///</summary>
		public bool IsInOrder { get; }
		///<summary>The class whose columns can be left out of the record as the API answers it (ApiLeftOut), null for none.</summary>
		public Type? TypeLeftOut { get; }

		public ApiWhole(ApiOperation get,ApiOperation save,ApiOperation delete,string key,string what,bool isInOrder=false,Type? typeLeftOut=null) {
			TypeLeftOut=typeLeftOut;
			Get=get;
			Save=save;
			Delete=delete;
			Key=key;
			What=what;
			IsInOrder=isInOrder;
		}
	}

	///<summary>The setup lists through the signed-in user's session, for the business classes that route (ApiArea.SetupLists). Throws
	///ApiException.</summary>
	public static class SetupListsApi {
		///<summary>Whether the setup lists are saved through the API in this build, without asking whether it answers now: a window asks it as it
		///opens, to know whether it keeps its rows until Save. A save asks ApiRouting.IsRouted, which refuses when the API cannot be used.</summary>
		public static bool IsOn() {
			return ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(ApiArea.SetupLists)
				: ApiRouting.AreasInThisBuild.Contains(ApiArea.SetupLists);
		}

		///<summary>For a writer of a row that the API saves only with its record: routed, it must not be called, and never writes the database.
		///</summary>
		public static void CheckNotRouted(string table) {
			if(IsOn()) {
				throw new InvalidOperationException(table+" is saved with the record it belongs to, through the OpenPMS API.");
			}
		}

		///<summary>The country's code set of this computer, which the resets to the default lists name.</summary>
		internal static string GetCodeSystem() {
			return CultureInfo.CurrentCulture.Name.EndsWith("CA",StringComparison.Ordinal) ? "CDA" : "CDT";//Canadian: en-CA or fr-CA
		}

		internal static ApiSession GetSession() {
			return (ApiRows.FuncGetSessionOverride??ApiConnection.GetSession)();
		}

		///<summary>The records a refused delete names, a line each, at most max: by the API's name for staff, else by kind and number.</summary>
		public static string GetNames(ApiInUseException apiInUseException,int max) {
			return string.Concat(apiInUseException.UsedBy.Take(max)
				.Select(x => (string.IsNullOrEmpty(x.Name) ? x.Kind+" "+x.Num.ToString(CultureInfo.InvariantCulture) : x.Name)+"\r\n"));
		}

		#region A record saved whole
		///<summary>Saves a record with its rows in one request and returns its key. saved: the object the window holds, with which the save's
		///Idempotency-Key is kept until an answer came. body: the record as it is to be, every field the window edits, its key null for a new one.
		///bodyOld: the same of what the window loaded, null for a new one: when the API's record is no longer that, nothing is sent and
		///ApiPreconditionFailedException is thrown, as for a 412. Nothing is sent either when the two are the same. isDeletedByIt: the save deletes the
		///record (a built-in HL7 definition disabled), so the answer has no key; 0 is returned. actionAnswer: gets the answer, when one was asked for.</summary>
		public static long SaveWhole(ApiWhole apiWhole,object saved,JsonObject body,JsonObject? bodyOld,bool isDeletedByIt=false,Action<JsonObject>? actionAnswer=null) {
			long key=(long?)body[apiWhole.Key]??0;
			bool isInOrder=apiWhole.IsInOrder;
			if(key!=0 && bodyOld!=null && Holds(body,bodyOld,isInOrder) && Holds(bodyOld,body,isInOrder)) {
				return key;
			}
			ApiSession apiSession=GetSession();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved);
			string signature=body.ToJsonString();
			if(key==0) {
				//The key of an earlier try that got no answer goes with the record, also when it was changed since: a new key could add it twice.
				apiKeptSave??=new ApiKeptSave("","",body);
			}
			else if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				ApiResponse<JsonObject> apiResponse=Read(apiSession,apiWhole,key);
				if(apiWhole.TypeLeftOut!=null) {
					body=body.DeepClone().AsObject();
					bodyOld=bodyOld?.DeepClone().AsObject();
					ApiLeftOut.TakeOut(apiWhole.TypeLeftOut,body,bodyOld,apiResponse.Value!);
				}
				if(Holds(body,apiResponse.Value!,isInOrder)) {
					return key;//Saved already: this save was sent before and its answer was lost.
				}
				if(bodyOld!=null && !Holds(bodyOld,apiResponse.Value!,isInOrder)) {
					throw ApiRowAdapter<TableBase>.MakeChangedElsewhere(apiWhole.Save,apiWhole.What);
				}
				apiKeptSave=new ApiKeptSave(signature,apiResponse.ETag,body);
			}
			//Else the same save again after a lost answer, word for word and with its key: the API replays its answer, or does it now.
			ApiCall apiCall=new ApiCall(apiWhole.Save) { Body=key==0 ? body : apiKeptSave.Body,IsCreatingWithoutIfMatch=key==0 };
			if(key!=0) {
				apiCall.IfMatch=apiKeptSave.ETag;
			}
			ApiResponse<JsonObject> apiResponseSaved;
			try {
				apiResponseSaved=ApiRowAdapter<TableBase>.SendKept(apiSession,saved,apiKeptSave,apiCall);
			}
			catch(ApiPreconditionFailedException ex) {
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,apiWhole.What);
			}
			long keySaved=GetLong(apiResponseSaved.Value![apiWhole.Key]);
			if(keySaved<=0 && !isDeletedByIt) {
				throw ApiRowValues.MakeInvalidAnswer(apiWhole.Save.OperationId,apiWhole.Key);
			}
			apiSession.KeptSaves.Forget(saved);
			actionAnswer?.Invoke(apiResponseSaved.Value);
			return keySaved;
		}

		///<summary>Deletes the record with the rows below it. Throws ApiInUseException when other records use it.</summary>
		public static void DeleteWhole(ApiWhole apiWhole,long key) {
			ApiSession apiSession=GetSession();
			ApiResponse<JsonObject> apiResponse=Read(apiSession,apiWhole,key);
			apiSession.Send<ApiEmpty>(new ApiCall(apiWhole.Delete) { PathValues=PathOf(apiWhole,key),IfMatch=apiResponse.ETag });
		}

		internal static ApiResponse<JsonObject> Read(ApiSession apiSession,ApiWhole apiWhole,long key) {
			ApiResponse<JsonObject> apiResponse=apiSession.Send<JsonObject>(new ApiCall(apiWhole.Get) { PathValues=PathOf(apiWhole,key) });
			return apiResponse.ETag!="" ? apiResponse : throw ApiRowValues.MakeInvalidAnswer(apiWhole.Get.OperationId,"its ETag");
		}

		internal static Dictionary<string,long> PathOf(ApiWhole apiWhole,long key) {
			return new Dictionary<string,long> { [apiWhole.Key]=key };
		}
		#endregion A record saved whole

		#region Values
		///<summary>A key as the API takes it: null for none, and for a row that a window holds and nothing has saved yet (a number below 0).</summary>
		public static JsonNode? Key(long key) {
			return key<=0 ? null : JsonValue.Create(key);
		}

		///<summary>A font size and the like: a float by its seven digits, as the database keeps it.</summary>
		public static JsonNode Number(float number) {
			return JsonValue.Create((decimal)number);
		}

		///<summary>The rows of a list as JSON, for a record's body.</summary>
		public static JsonArray Rows<T>(IEnumerable<T> enumerableRows,Func<T,JsonNode?> funcToJson) {
			return new JsonArray(enumerableRows.Select(funcToJson).ToArray());
		}

		///<summary>Text as the program's writers store it: "" for none, without what the database cannot keep.</summary>
		public static JsonNode Text(string? text) {
			return JsonValue.Create(SOut.StringParam(text));
		}

		///<summary>An enum by its member's name, which is the specification's. ArgumentException for a number without one.</summary>
		public static JsonNode Name<TEnum>(TEnum value) where TEnum:struct,Enum {
			return Enum.IsDefined(value) ? JsonValue.Create(value.ToString())
				: throw new ArgumentException(typeof(TEnum).Name+": a number without a name cannot be sent to the OpenPMS API.",nameof(value));
		}

		///<summary>Whether the answer holds what is wanted: every field named in it with the same value, whatever else the answer has. An absent field is
		///null; numbers are compared as numbers; rows in a list are matched by their key (the member every row starts with), or by place when the
		///order of the list is part of the record (isInOrder); a list of names (an auto code item's conditions) counts in any order.</summary>
		public static bool Holds(JsonNode? wanted,JsonNode? answer,bool isInOrder=false) {
			if(wanted is JsonObject jsonObjectWanted) {
				return answer is JsonObject jsonObjectAnswer && jsonObjectWanted.All(x => Holds(x.Value,GetServed(jsonObjectAnswer,x.Key,x.Value),isInOrder));
			}
			if(wanted is JsonArray jsonArrayWanted) {
				if(!(answer is JsonArray jsonArrayAnswer) || jsonArrayAnswer.Count!=jsonArrayWanted.Count) {
					return false;
				}
				List<JsonNode?> listWanted=Ordered(jsonArrayWanted,jsonArrayWanted,isInOrder);
				List<JsonNode?> listAnswer=Ordered(jsonArrayAnswer,jsonArrayWanted,isInOrder);
				return Enumerable.Range(0,listWanted.Count).All(x => Holds(listWanted[x],listAnswer[x],isInOrder));
			}
			if(wanted==null || answer==null) {
				return wanted==null && answer==null;
			}
			if(wanted.GetValueKind()==JsonValueKind.Number && answer.GetValueKind()==JsonValueKind.Number) {
				return decimal.Parse(wanted.ToJsonString(),NumberStyles.Float,CultureInfo.InvariantCulture)
					==decimal.Parse(answer.ToJsonString(),NumberStyles.Float,CultureInfo.InvariantCulture);
			}
			if(wanted.GetValueKind()==JsonValueKind.String && answer.GetValueKind()==JsonValueKind.String) {
				return SOut.StringParam(wanted.GetValue<string>())==SOut.StringParam(answer.GetValue<string>());
			}
			return wanted.GetValueKind()==answer.GetValueKind() && answer is JsonValue;
		}

		///<summary>A field of the answer to compare with wanted: a text column without a value (null) is "" to the program. A field the answer does not have
		///at all, like a password, stays null: clearing it is a change.</summary>
		internal static JsonNode? GetServed(JsonObject jsonObjectAnswer,string name,JsonNode? wanted) {
			if(jsonObjectAnswer.TryGetPropertyValue(name,out JsonNode? jsonNode) && jsonNode==null && wanted is JsonValue
				&& wanted.GetValueKind()==JsonValueKind.String)
			{
				return JsonValue.Create("");
			}
			return jsonNode;
		}

		private static List<JsonNode?> Ordered(JsonArray jsonArray,JsonArray jsonArrayWanted,bool isInOrder) {
			JsonNode? first=jsonArrayWanted.FirstOrDefault();
			if(!isInOrder && first is JsonObject jsonObject) {
				string key=jsonObject.First().Key;
				return jsonArray.OrderBy(x => GetLong((x as JsonObject)?[key])).ToList();
			}
			if(first is JsonValue && first.GetValueKind()==JsonValueKind.String) {
				return jsonArray.OrderBy(x => x?.ToJsonString()??"",StringComparer.Ordinal).ToList();
			}
			return jsonArray.ToList();
		}

		internal static long GetLong(JsonNode? jsonNode) {
			return jsonNode is JsonValue jsonValue && jsonValue.GetValueKind()==JsonValueKind.Number && jsonValue.TryGetValue(out long value) ? value : 0;
		}
		#endregion Values

		#region Places in a list
		///<summary>Numbers the rows by their order in the list, from placeFirst, in one request that names only the rows whose place changes; the places
		///are put into the rows once saved. Returns whether any changed.</summary>
		public static bool Reorder<T>(ApiOperation apiOperation,string key,string place,IReadOnlyList<T> listRows,Func<T,long> funcGetKey,Func<T,int> funcGetPlace,
			Action<T,int> actionSetPlace) where T:TableBase
		{
			List<(T row,int place)> listMoved=listRows.Select((x,i) => (row:x,place:i)).Where(x => funcGetPlace(x.row)!=x.place).ToList();
			SetPlaces(apiOperation,key,place,listMoved.Select(x => (funcGetKey(x.row),x.place)).ToList());
			listMoved.ForEach(x => actionSetPlace(x.row,x.place));
			return listMoved.Count>0;
		}

		///<summary>Gives rows their places in one request. Nothing is sent for none.</summary>
		public static void SetPlaces(ApiOperation apiOperation,string key,string place,IReadOnlyList<(long key,int place)> listPlaces) {
			if(listPlaces.Count==0) {
				return;
			}
			JsonArray jsonArray=new JsonArray(listPlaces.Select(x => (JsonNode?)new JsonObject { [key]=x.key,[place]=x.place }).ToArray());
			GetSession().Send<ApiEmpty>(new ApiCall(apiOperation) { Body=new JsonObject { ["Items"]=jsonArray } });
		}

		///<summary>The list with the row at index moved up (or down) by one. The list itself is not changed.</summary>
		public static List<T> Moved<T>(IReadOnlyList<T> listRows,int index,bool isUp) {
			List<T> listMoved=listRows.ToList();
			int indexOther=isUp ? index-1 : index+1;
			(listMoved[index],listMoved[indexOther])=(listMoved[indexOther],listMoved[index]);
			return listMoved;
		}
		#endregion Places in a list
	}
}

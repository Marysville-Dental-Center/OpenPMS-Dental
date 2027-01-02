// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md): the fake OpenPMS API's setup lists that are more than a plain row: records saved whole (an auto code, a
// procedure button, a prescription template, a mount layout, a patient field, an HL7 definition), rows given places, the resets, the capture settings of
// an imaging device and the scheduled processes. Every body is read by the operation's own generated type, and a field that type does not have is refused,
// so what the program sends is checked against the specification. In memory, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed class FakeSetupWholesApi {
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions(ApiJson.Options) {
			UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow };
		///<summary>The records this fake keeps, by collection, with the name of their key.</summary>
		private static readonly Dictionary<string,string> _dictWholes=new Dictionary<string,string>(StringComparer.Ordinal) {
			["autocodes"]="AutoCodeNum",["procbuttons"]="ProcButtonNum",["rxdefs"]="RxDefNum",["mountdefs"]="MountDefNum",["patfielddefs"]="PatFieldDefNum",
			["hl7defs"]="HL7DefNum",["scheduledprocesses"]="ScheduledProcessNum",
		};

		private sealed class Refusal:Exception {
			public int Status { get; }
			public JsonObject Problem { get; }

			public Refusal(int status,string code,string title) {
				Status=status;
				Problem=new JsonObject { ["type"]="https://api.example.com/problems/"+code,["title"]=title,["status"]=status,["code"]=code,["instance"]="req-setup-1" };
			}
		}

		private readonly object _lock=new object();
		private readonly Dictionary<string,SortedDictionary<long,JsonObject>> _dictRecords
			=_dictWholes.Keys.ToDictionary(x => x,x => new SortedDictionary<long,JsonObject>(),StringComparer.Ordinal);
		private readonly Dictionary<string,(int status,string body,string eTag)> _dictAnswers=new Dictionary<string,(int,string,string)>(StringComparer.Ordinal);
		private long _keyLast=500;

		///<summary>The next request that writes is refused with this problem, and nothing is stored.</summary>
		public JsonObject? NextRefusal { get; set; }
		///<summary>This many of the next writes are carried out and then their connection aborted, as answers lost on the wire.</summary>
		public int CountAnswersToLose { get; set; }
		///<summary>Another content for a key that it has is refused, as the API does; the other tests send none.</summary>
		public bool IsKeyOfOneContent { get; set; }
		private readonly Dictionary<string,string> _dictBodies=new Dictionary<string,string>(StringComparer.Ordinal);

		///<summary>As if nothing that was sent had arrived.</summary>
		public void ForgetKeys() {
			lock(_lock) {
				_dictAnswers.Clear();
				_dictBodies.Clear();
			}
		}
		///<summary>Writes carried out, not counting replays and refusals.</summary>
		public int CountWrites { get; private set; }
		///<summary>What a test answers to program links, the program's settings and eRx providers, by method and path: the status and the body, or null for
		///404.</summary>
		public Func<string,string,(int status,JsonObject? jsonObject)?>? FuncAnswerOther { get; set; }
		///<summary>The ETag of an imaging device's capture settings.</summary>
		public string ETagDeviceSettings { get; set; }="";

		public static JsonObject MakeProblem(int status,string code,string title) {
			return new Refusal(status,code,title).Problem;
		}

		///<summary>409 secret_needed_again, with the passwords it needs.</summary>
		public static JsonObject MakeSecretNeeded(params string[] arrayFields) {
			JsonObject jsonObject=MakeProblem(409,"secret_needed_again","The server was changed.");
			jsonObject["errors"]=new JsonArray(arrayFields.Select(x => (JsonNode)new JsonObject { ["field"]=x,["code"]="secret_needed_again",["message"]="Enter it again: the server was changed." }).ToArray());
			return jsonObject;
		}

		public bool IsPath(string path) {
			string[] arrayParts=path.Trim('/').Split('/');
			return _dictWholes.ContainsKey(arrayParts[0]) || path.EndsWith("/Reorder",StringComparison.Ordinal) || IsOther(arrayParts[0]) || IsHl7Action(arrayParts)
				|| (arrayParts[0]=="imagingdevices" && path.EndsWith("/Settings",StringComparison.Ordinal));
		}

		private static bool IsOther(string collection) {
			return collection=="programs" || collection=="preferences" || collection=="providererxs";
		}

		///<summary>A charge, or a message once more; the messages themselves are plain rows.</summary>
		private static bool IsHl7Action(string[] arrayParts) {
			return arrayParts[0]=="hl7msgs" && (arrayParts[^1]=="Charges" || arrayParts[^1]=="Retry");
		}

		///<summary>A record as the database would hold it. Returns its key.</summary>
		public long Add(string collection,JsonObject jsonObject) {
			lock(_lock) {
				JsonObject jsonObjectRecord=jsonObject.DeepClone().AsObject();
				long key=++_keyLast;
				jsonObjectRecord[_dictWholes[collection]]=key;
				_dictRecords[collection][key]=jsonObjectRecord;
				return key;
			}
		}

		public JsonObject? Get(string collection,long key) {
			lock(_lock) {
				return _dictRecords[collection].TryGetValue(key,out JsonObject? jsonObject) ? jsonObject.DeepClone().AsObject() : null;
			}
		}

		///<summary>Someone else's change of a field.</summary>
		public void ChangeElsewhere(string collection,long key,string field,JsonNode? value) {
			lock(_lock) {
				_dictRecords[collection][key][field]=value;
			}
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path) {
			lock(_lock) {
				string idempotencyKey=recordedRequest.GetHeader("Idempotency-Key");
				try {
					if(idempotencyKey!="" && _dictAnswers.TryGetValue(idempotencyKey,out (int status,string body,string eTag) answerKept)) {
						if(IsKeyOfOneContent && _dictBodies.GetValueOrDefault(idempotencyKey,recordedRequest.Body)!=recordedRequest.Body && CountAnswersToLose==0) {
							return (422,MakeProblem(422,"idempotency_mismatch","Another request had this key.").ToJsonString(),"","application/problem+json",false,false);
						}
						return LoseOrAnswer(method,answerKept.status,answerKept.body,answerKept.eTag,true);
					}
					if(method!="GET" && NextRefusal!=null) {
						JsonObject jsonObjectProblem=NextRefusal;
						NextRefusal=null;
						return ((int)jsonObjectProblem["status"]!,jsonObjectProblem.ToJsonString(),"","application/problem+json",false,false);
					}
					CheckBody(method,path,recordedRequest.Body);
					(int status,JsonObject? jsonObject)=Carry(method,path.Trim('/').Split('/'),recordedRequest);
					string body=jsonObject?.ToJsonString()??"";
					string eTag=jsonObject==null ? "" : ETagOf(jsonObject);
					if(idempotencyKey!="") {
						_dictAnswers[idempotencyKey]=(status,body,eTag);
						_dictBodies[idempotencyKey]=recordedRequest.Body;
					}
					if(method!="GET") {
						CountWrites++;
					}
					return LoseOrAnswer(method,status,body,eTag,false);
				}
				catch(Refusal ex) {
					return (ex.Status,ex.Problem.ToJsonString(),"","application/problem+json",false,false);
				}
			}
		}

		private (int,string,string,string,bool,bool) LoseOrAnswer(string method,int status,string body,string eTag,bool isReplayed) {
			if(method!="GET" && CountAnswersToLose>0) {
				CountAnswersToLose--;
				return (0,"","","",false,true);
			}
			return (status,body,eTag,"application/json",isReplayed,false);
		}

		///<summary>The body by the generated type of the operation at this path: a field it does not have, or a value of another kind, is refused.</summary>
		private static void CheckBody(string method,string path,string body) {
			if(body=="") {
				return;
			}
			string[] arrayParts=path.Trim('/').Split('/');
			ApiOperation apiOperation=ApiOperations.All.First(x => {
				string[] arrayTemplate=x.PathTemplate.Trim('/').Split('/');
				return x.Method==method && arrayTemplate.Length==arrayParts.Length
					&& Enumerable.Range(0,arrayParts.Length).All(y => arrayTemplate[y].StartsWith("{",StringComparison.Ordinal)
						? long.TryParse(arrayParts[y],out long _) : arrayTemplate[y]==arrayParts[y]);
			});
			if(apiOperation==ApiOperations.SaveProgramLink && apiOperation.TypeRequest!.GetProperty("Confirm")==null) {//the generated request gets it with the next specification
				JsonObject jsonObject=JsonNode.Parse(body)!.AsObject();
				jsonObject.Remove("Confirm");
				body=jsonObject.ToJsonString();
			}
			try {
				JsonSerializer.Deserialize(body,apiOperation.TypeRequest!,_jsonSerializerOptions);
			}
			catch(JsonException ex) {
				throw new Refusal(400,"validation_failed","The body is not a "+apiOperation.TypeRequest!.Name+": "+ex.Message);
			}
		}

		private (int,JsonObject?) Carry(string method,string[] arrayParts,RecordedRequest recordedRequest) {
			if(IsOther(arrayParts[0]) || IsHl7Action(arrayParts)) {
				return FuncAnswerOther?.Invoke(method,"/"+string.Join("/",arrayParts))??throw new Refusal(404,"not_found","No such item.");
			}
			if(arrayParts[0]=="imagingdevices" && arrayParts.Length==3) {
				if(recordedRequest.GetHeader("If-Match")!=ETagDeviceSettings) {
					throw new Refusal(412,"precondition_failed","It changed.");
				}
				return (200,new JsonObject { ["Items"]=new JsonArray() });
			}
			string action=arrayParts.Length>1 ? arrayParts[arrayParts.Length-1] : "";
			if(action=="Reorder" || action=="Reset") {
				return (204,null);
			}
			string keyName=_dictWholes[arrayParts[0]];
			SortedDictionary<long,JsonObject> dictRecords=_dictRecords[arrayParts[0]];
			JsonObject jsonObjectBody=recordedRequest.Body=="" ? new JsonObject() : JsonNode.Parse(recordedRequest.Body)!.AsObject();
			if(action=="Merge") {
				foreach(JsonNode? jsonNode in jsonObjectBody["RxDefNumsFrom"]!.AsArray()) {
					dictRecords.Remove(GetLong(jsonNode));
				}
				return (200,new JsonObject { [keyName]=GetLong(jsonObjectBody["RxDefNumInto"]) });
			}
			long key=action=="Save" ? GetLong(jsonObjectBody[keyName]) : arrayParts.Length>1 ? long.Parse(arrayParts[1],CultureInfo.InvariantCulture) : 0;
			bool isAdded=method=="POST" && key==0;
			if(!isAdded && !dictRecords.ContainsKey(key)) {
				throw new Refusal(404,"not_found","No such item.");
			}
			if(method=="GET") {
				return (200,dictRecords[key]);
			}
			if(!isAdded) {
				string ifMatch=recordedRequest.GetHeader("If-Match");
				if(ifMatch=="") {
					throw new Refusal(400,"validation_failed","If-Match is required.");
				}
				if(ifMatch!=ETagOf(dictRecords[key])) {
					throw new Refusal(412,"precondition_failed","It changed.");
				}
			}
			if(method=="DELETE") {
				dictRecords.Remove(key);
				return (204,null);
			}
			if(action=="MergePickItems") {
				JsonArray jsonArray=dictRecords[key]["PickItems"]!.AsArray();
				JsonNode jsonNodeInto=jsonArray.First(x => GetLong(x!["PatFieldPickItemNum"])==GetLong(jsonObjectBody["PatFieldPickItemNumInto"]))!;
				JsonNode jsonNodeFrom=jsonArray.First(x => GetLong(x!["PatFieldPickItemNum"])==GetLong(jsonObjectBody["PatFieldPickItemNumFrom"]))!;
				jsonNodeInto["Name"]=(string)jsonNodeInto["Name"]!+"/"+(string)jsonNodeFrom["Name"]!;
				jsonArray.Remove(jsonNodeFrom);
				return (200,dictRecords[key]);
			}
			if(arrayParts[0]=="hl7defs" && (bool?)jsonObjectBody["IsInternal"]==true && (bool?)jsonObjectBody["IsEnabled"]==false) {
				dictRecords.Remove(key);//a built-in definition disabled
				jsonObjectBody[keyName]=0;
				return (200,jsonObjectBody);
			}
			key=isAdded ? ++_keyLast : key;
			JsonObject jsonObjectRecord=isAdded ? new JsonObject { [keyName]=key } : dictRecords[key];
			jsonObjectBody.Remove("SftpPassword");//write only
			TakeFields(jsonObjectRecord,jsonObjectBody);
			jsonObjectRecord[keyName]=key;
			GiveKeys(jsonObjectRecord);
			dictRecords[key]=jsonObjectRecord;
			return (action=="Save" || method=="PUT" ? 200 : 201,jsonObjectRecord);
		}

		///<summary>A field left out keeps its value, in the record and in each row below it that has its key.</summary>
		private static void TakeFields(JsonObject jsonObjectRecord,JsonObject jsonObjectBody) {
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectBody.ToList()) {
				if(!(keyValuePair.Value is JsonArray jsonArray) || !(jsonArray.FirstOrDefault() is JsonObject jsonObjectFirst)) {
					jsonObjectRecord[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					continue;
				}
				string keyName=jsonObjectFirst.First().Key;
				JsonArray jsonArrayNew=new JsonArray();
				foreach(JsonNode? jsonNode in jsonArray) {
					JsonNode? jsonNodeOld=GetLong(jsonNode![keyName])==0 || keyName=="CodeNum" ? null
						: (jsonObjectRecord[keyValuePair.Key] as JsonArray)?.FirstOrDefault(x => GetLong(x![keyName])==GetLong(jsonNode[keyName]));
					JsonObject jsonObjectRow=jsonNodeOld?.DeepClone().AsObject()??new JsonObject();
					TakeFields(jsonObjectRow,jsonNode.AsObject());
					jsonArrayNew.Add((JsonNode)jsonObjectRow);
				}
				jsonObjectRecord[keyValuePair.Key]=jsonArrayNew;
			}
		}

		private void GiveKeys(JsonObject jsonObject) {
			foreach(JsonArray jsonArray in jsonObject.Select(x => x.Value).OfType<JsonArray>()) {
				foreach(JsonObject jsonObjectRow in jsonArray.OfType<JsonObject>()) {
					string keyName=jsonObjectRow.First().Key;
					if(GetLong(jsonObjectRow[keyName])==0) {
						jsonObjectRow[keyName]=++_keyLast;
					}
					GiveKeys(jsonObjectRow);
				}
			}
		}

		private static long GetLong(JsonNode? jsonNode) {
			return jsonNode is JsonValue jsonValue && jsonValue.GetValueKind()==JsonValueKind.Number ? jsonValue.GetValue<long>() : 0;
		}

		private static string ETagOf(JsonObject jsonObject) {
			return "\""+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(jsonObject.ToJsonString()))).Substring(0,16)+"\"";
		}
	}
}

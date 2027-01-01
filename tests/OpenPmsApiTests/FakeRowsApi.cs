// API-ROWS (docs/specs/api-rows.md, section 5): the fake OpenPMS API's plain resources: any table a description gives it (ApiRowTable), with the
// contract's rules as the service has them (OpenPMS-Dental-API-Service docs/core-writes.md, section 4): an ETag that is a hash of what is served,
// If-Match, unknown and read-only fields refused, a create's defaults, money in cents, in use, a list replaced whole by place, and Idempotency-Key
// replays. It checks the JSON by the description alone, without the program's mapping. In memory, synthetic data only.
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
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	public sealed class FakeRowsApi {
		private sealed class Refusal:Exception {
			public int Status { get; }
			public JsonObject Problem { get; }

			public Refusal(int status,string code,string title,string field="",string fieldCode="invalid") {
				Status=status;
				Problem=new JsonObject { ["type"]="https://api.example.com/problems/"+code,["title"]=title,["status"]=status,["code"]=code,["instance"]="req-rows-1",
					["detail"]="Synthetic detail that must never reach the log." };
				if(field!="") {
					Problem["errors"]=new JsonArray(new JsonObject { ["field"]=field,["code"]=fieldCode,["message"]=title });
				}
			}
		}

		private readonly object _lock=new object();
		private readonly Dictionary<string,ApiRowTable> _dictTables;
		private readonly Dictionary<string,SortedDictionary<long,JsonObject>> _dictRows=new Dictionary<string,SortedDictionary<long,JsonObject>>(StringComparer.Ordinal);
		private readonly Dictionary<string,(string request,int status,string body,string eTag)> _dictAnswers
			=new Dictionary<string,(string,int,string,string)>(StringComparer.Ordinal);
		private long _keyLast=100;

		///<summary>What each list's replace and whole read carry beside Items, by collection.</summary>
		public Dictionary<string,JsonObject> DictExtras { get; }=new Dictionary<string,JsonObject>(StringComparer.Ordinal);
		///<summary>A row in use: its delete, and a list without it, answer 409 in_use with these.</summary>
		public Dictionary<long,JsonArray> DictInUse { get; }=new Dictionary<long,JsonArray>();
		public int CountInUse { get; set; }=1;
		///<summary>The columns that no answer has. The ETag is the whole row's.</summary>
		public HashSet<string> ColumnsLeftOut { get; set; }=new HashSet<string>();

		///<summary>What a get with ForPrint=true answers instead of the row, whole. By the row's key; for any other it is answered as without the parameter, as by an older service.</summary>
		public Dictionary<long,JsonObject> DictForPrint { get; }=new Dictionary<long,JsonObject>();
		///<summary>This many of the next writes are carried out and then their connection aborted, as answers lost on the wire.</summary>
		public int CountAnswersToLose { get; set; }
		///<summary>The next replace adds its first new row and then fails, as a service stopped part-way.</summary>
		public bool IsNextReplaceStopped { get; set; }
		///<summary>Runs once before the next PUT or DELETE is carried out: a change made elsewhere between the program's read and its write.</summary>
		public Action? ActionBeforeWrite { get; set; }
		///<summary>Runs before each list by filters is answered, with the place that it is asked from: a change made elsewhere between two pages.</summary>
		public Action<int>? ActionBeforeList { get; set; }
		///<summary>The lists by filters are answered without Next, as the specification describes two of them.</summary>
		public bool IsNextLeftOut { get; set; }
		///<summary>The lists by filters have the newest row first.</summary>
		public bool IsNewestFirst { get; set; }
		///<summary>What every read answers in place of the rows, to see what the program makes of it.</summary>
		public JsonObject? ReadAnswerOverride { get; set; }
		///<summary>The tables whose lists have the filter Search.</summary>
		private static readonly HashSet<Type> HashSetSearched=new HashSet<Type> { typeof(OpenPmsDentalBusiness.Snomed),typeof(OpenPmsDentalBusiness.Loinc),typeof(OpenPmsDentalBusiness.RxNorm),
			typeof(OpenPmsDentalBusiness.Icd10),typeof(OpenPmsDentalBusiness.Cpt),typeof(OpenPmsDentalBusiness.Hcpcs) };
		///<summary>What a list takes beside its generated filter, which leaves out what no index serves: the program asks for these with a filter of its own.</summary>
		private static readonly Dictionary<Type,string[]> DictFiltersOfProgram=new Dictionary<Type,string[]> { [typeof(OpenPmsDentalBusiness.LabCase)]=new[] { "PatNum","PlannedAptNum" },
			[typeof(OpenPmsDentalBusiness.EhrMeasureEvent)]=new[] { "EventType","DateStart","DateEnd" } };
		///<summary>Writes carried out, not counting replays and refusals.</summary>
		public int CountWrites { get; private set; }

		public FakeRowsApi(params ApiRowTable[] arrayTables) {
			_dictTables=arrayTables.ToDictionary(x => x.Collection,StringComparer.Ordinal);
			foreach(ApiRowTable apiRowTable in arrayTables) {
				_dictRows[apiRowTable.Collection]=new SortedDictionary<long,JsonObject>();
			}
		}

		public bool IsPath(string path) {
			return _dictTables.ContainsKey("/"+path.Trim('/').Split('/')[0]);
		}

		///<summary>Whether a test gave this path's table any rows, or an answer of its own for every read.</summary>
		public bool HasRowsAt(string path) {
			lock(_lock) {
				return ReadAnswerOverride!=null || _dictRows.TryGetValue("/"+path.Trim('/').Split('/')[0],out SortedDictionary<long,JsonObject>? dictRows) && dictRows.Count>0;
			}
		}

		#region What the tests do on the server's side
		///<summary>Adds a row as the database would hold it: the given columns, the others empty. Returns its key.</summary>
		public long Add(ApiRowTable apiRowTable,JsonObject jsonObject) {
			lock(_lock) {
				JsonObject jsonObjectRow=MakeEmpty(apiRowTable);
				Set(jsonObjectRow,jsonObject);
				long key=++_keyLast;
				jsonObjectRow[apiRowTable.Key]=key;
				_dictRows[apiRowTable.Collection][key]=jsonObjectRow;
				return key;
			}
		}

		///<summary>Adds a row as it is served, under its own key.</summary>
		public void AddStored(ApiRowTable apiRowTable,JsonObject jsonObject) {
			lock(_lock) {
				_dictRows[apiRowTable.Collection][long.Parse(jsonObject[apiRowTable.Key]!.ToJsonString(),CultureInfo.InvariantCulture)]=jsonObject;
			}
		}

		public void ChangeElsewhere(ApiRowTable apiRowTable,long key,string column,JsonNode? value) {
			lock(_lock) {
				_dictRows[apiRowTable.Collection][key][column]=value;
			}
		}

		public void DeleteElsewhere(ApiRowTable apiRowTable,long key) {
			lock(_lock) {
				_dictRows[apiRowTable.Collection].Remove(key);
			}
		}

		///<summary>A copy of the row as it is stored, or null.</summary>
		public JsonObject? Get(ApiRowTable apiRowTable,long key) {
			lock(_lock) {
				return _dictRows[apiRowTable.Collection].TryGetValue(key,out JsonObject? jsonObject) ? jsonObject.DeepClone().AsObject() : null;
			}
		}

		public List<JsonObject> GetAll(ApiRowTable apiRowTable) {
			lock(_lock) {
				return Ordered(apiRowTable).Select(x => x.DeepClone().AsObject()).ToList();
			}
		}
		#endregion What the tests do on the server's side

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path) {
			lock(_lock) {
				string key=method=="POST" || method=="PUT" ? recordedRequest.GetHeader("Idempotency-Key") : "";
				string request=method+" "+path+"\n"+recordedRequest.Body;
				try {
					if(key!="" && _dictAnswers.TryGetValue(key,out (string request,int status,string body,string eTag) answerKept)) {
						if(answerKept.request!=request) {
							throw new Refusal(422,"idempotency_mismatch","This Idempotency-Key was used for another request");
						}
						return LoseOrAnswer(method,answerKept.status,answerKept.body,answerKept.eTag,true);
					}
					if(method=="PUT" || method=="DELETE") {
						Action? action=ActionBeforeWrite;
						ActionBeforeWrite=null;
						FakeApiServer.RunInTheProgram(action);
					}
					if(method=="GET" && recordedRequest.PathAndQuery.EndsWith("?ForPrint=true",StringComparison.Ordinal)
						&& DictForPrint.TryGetValue(long.Parse(path.Substring(path.LastIndexOf('/')+1),CultureInfo.InvariantCulture),out JsonObject? jsonObjectForPrint))
					{
						return LoseOrAnswer(method,200,jsonObjectForPrint.ToJsonString(),"",false);
					}
					(int status,JsonObject? jsonObject)=Carry(method,path,recordedRequest);
					string body=jsonObject==null ? "" : LeaveOut(jsonObject).ToJsonString();
					string eTag=jsonObject==null ? "" : ETagOf(jsonObject.ToJsonString());
					if(key!="") {
						_dictAnswers[key]=(request,status,body,eTag);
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

		private JsonObject LeaveOut(JsonObject jsonObject) {
			JsonObject jsonObjectServed=jsonObject.DeepClone().AsObject();
			List<JsonObject> listRows=(jsonObjectServed["Items"] as JsonArray)?.OfType<JsonObject>().ToList()??new List<JsonObject> { jsonObjectServed };
			foreach(string column in ColumnsLeftOut) {
				listRows.ForEach(x => x.Remove(column));
			}
			return jsonObjectServed;
		}

		private (int,string,string,string,bool,bool) LoseOrAnswer(string method,int status,string body,string eTag,bool isReplayed) {
			if(method!="GET" && CountAnswersToLose>0) {
				CountAnswersToLose--;
				return (0,"","","",false,true);
			}
			return (status,body,eTag,"application/json",isReplayed,false);
		}

		private (int,JsonObject?) Carry(string method,string path,RecordedRequest recordedRequest) {
			string[] arrayParts=path.Trim('/').Split('/');
			ApiRowTable apiRowTable=_dictTables["/"+arrayParts[0]];
			SortedDictionary<long,JsonObject> dictRows=_dictRows[apiRowTable.Collection];
			if(arrayParts.Length==2 && arrayParts[1]=="All" && method=="GET" && apiRowTable.GetAll!=null) {
				return (200,MakeWhole(apiRowTable));
			}
			if(method=="GET" && ReadAnswerOverride!=null) {
				return (200,ReadAnswerOverride);
			}
			if(arrayParts.Length==1 && method=="GET" && apiRowTable.List!=null) {
				return (200,MakePage(apiRowTable,recordedRequest));
			}
			if(arrayParts.Length==1 && method=="POST") {
				JsonObject jsonObjectBody=ParseBody(recordedRequest);
				CheckFields(apiRowTable,jsonObjectBody,ApiRowUse.Create,"",Array.Empty<string>());
				JsonObject jsonObjectNew=MakeEmpty(apiRowTable);
				Set(jsonObjectNew,jsonObjectBody);
				jsonObjectNew[apiRowTable.Key]=++_keyLast;
				dictRows[_keyLast]=jsonObjectNew;
				return (201,jsonObjectNew);
			}
			if(arrayParts.Length==1 && method=="PUT" && apiRowTable.ReplaceAll!=null) {
				return (200,Replace(apiRowTable,recordedRequest));
			}
			long key=arrayParts.Length==2 && long.TryParse(arrayParts[1],NumberStyles.None,CultureInfo.InvariantCulture,out long keyParsed) ? keyParsed : 0;
			if(!dictRows.TryGetValue(key,out JsonObject? jsonObjectRow)) {
				throw new Refusal(404,"not_found","No such item.");
			}
			if(method=="GET") {
				return (200,jsonObjectRow);
			}
			CheckIfMatch(recordedRequest,jsonObjectRow);
			if(method=="PUT") {
				JsonObject jsonObjectBody=ParseBody(recordedRequest);
				if(jsonObjectBody.Count==0) {
					throw new Refusal(422,"validation_failed","No field to change.");
				}
				CheckFields(apiRowTable,jsonObjectBody,ApiRowUse.Update,"",Array.Empty<string>());
				Set(jsonObjectRow,jsonObjectBody);
				return (200,jsonObjectRow);
			}
			if(method=="DELETE") {
				CheckInUse(key);
				dictRows.Remove(key);
				return (204,null);
			}
			throw new Refusal(405,"method_not_allowed","Not allowed.");
		}

		private JsonObject Replace(ApiRowTable apiRowTable,RecordedRequest recordedRequest) {
			SortedDictionary<long,JsonObject> dictRows=_dictRows[apiRowTable.Collection];
			CheckIfMatch(recordedRequest,MakeWhole(apiRowTable));
			JsonObject jsonObjectBody=ParseBody(recordedRequest);
			string? fieldUnknown=jsonObjectBody.Select(x => x.Key).FirstOrDefault(x => x!="Items" && !apiRowTable.ReplaceExtraFields.Contains(x));
			if(fieldUnknown!=null) {
				throw new Refusal(400,"validation_failed","Unknown field.",fieldUnknown);
			}
			List<JsonObject> listItems=jsonObjectBody["Items"]!.AsArray().Select(x => x!.AsObject()).ToList();
			for(int i=0;i<listItems.Count;i++) {//every check before the first write
				string place="Items["+i.ToString(CultureInfo.InvariantCulture)+"].";
				JsonObject jsonObjectFields=listItems[i].DeepClone().AsObject();
				long key=(long?)jsonObjectFields[apiRowTable.Key]??0;
				jsonObjectFields.Remove(apiRowTable.Key);
				if(key!=0 && !dictRows.ContainsKey(key)) {
					throw new Refusal(422,"validation_failed","The key is not in the list.",place+apiRowTable.Key,"invalid_key");
				}
				CheckFields(apiRowTable,jsonObjectFields,ApiRowUse.Replace,place,apiRowTable.ReplaceItemExtraFields);
				string? fieldMissing=apiRowTable.Columns.FirstOrDefault(x => x.Uses.HasFlag(ApiRowUse.Replace) && !jsonObjectFields.ContainsKey(x.Name) && !ColumnsLeftOut.Contains(x.Name))?.Name;
				if(fieldMissing!=null) {
					throw new Refusal(422,"validation_failed","Every field is named.",place+fieldMissing,"required");
				}
			}
			HashSet<long> hashSetKept=listItems.Select(x => (long?)x[apiRowTable.Key]??0).ToHashSet();
			List<long> listDeleted=dictRows.Keys.Where(x => !hashSetKept.Contains(x)).ToList();
			listDeleted.ForEach(CheckInUse);
			for(int i=0;i<listItems.Count;i++) {
				long key=(long?)listItems[i][apiRowTable.Key]??0;
				if(key==0) {
					key=++_keyLast;
					dictRows[key]=MakeEmpty(apiRowTable);
					dictRows[key][apiRowTable.Key]=key;
				}
				foreach(ApiRowColumn apiRowColumn in apiRowTable.Columns.Where(x => x.Uses.HasFlag(ApiRowUse.Replace) && (listItems[i].ContainsKey(x.Name) || !ColumnsLeftOut.Contains(x.Name)))) {
					dictRows[key][apiRowColumn.Name]=listItems[i][apiRowColumn.Name]?.DeepClone();
				}
				if(apiRowTable.PlaceColumn!="") {
					dictRows[key][apiRowTable.PlaceColumn]=i;
				}
				if(IsNextReplaceStopped && listItems[i][apiRowTable.Key]==null) {
					IsNextReplaceStopped=false;
					throw new Refusal(500,"internal","The service stopped.");
				}
			}
			listDeleted.ForEach(x => dictRows.Remove(x));
			foreach(string name in apiRowTable.ReplaceExtraFields.Where(x => jsonObjectBody.ContainsKey(x))) {
				GetExtras(apiRowTable)[name]=jsonObjectBody[name]?.DeepClone();
			}
			return MakeWhole(apiRowTable);
		}

		private JsonObject GetExtras(ApiRowTable apiRowTable) {
			if(!DictExtras.TryGetValue(apiRowTable.Collection,out JsonObject? jsonObject)) {
				jsonObject=new JsonObject(apiRowTable.ReplaceExtraFields.Select(x => new KeyValuePair<string,JsonNode?>(x,false)));
				DictExtras[apiRowTable.Collection]=jsonObject;
			}
			return jsonObject;
		}

		private JsonObject MakeWhole(ApiRowTable apiRowTable) {
			JsonObject jsonObject=new JsonObject { ["Items"]=new JsonArray(Ordered(apiRowTable).Select(x => (JsonNode?)x.DeepClone()).ToArray()) };
			Set(jsonObject,GetExtras(apiRowTable));
			return jsonObject;
		}

		///<summary>A page of the list, filtered as the service does it: a column by its value, a stamp from that moment on, many keys, all in the order of the keys. A parameter that the table's filter class
		///does not have is refused, and so is one that this stand-in does not know how to answer.</summary>
		private JsonObject MakePage(ApiRowTable apiRowTable,RecordedRequest recordedRequest) {
			Dictionary<string,string> dictQuery=recordedRequest.PathAndQuery.Split('?').Skip(1).SelectMany(x => x.Split('&')).Select(x => x.Split('='))
				.ToDictionary(x => Uri.UnescapeDataString(x[0]),x => Uri.UnescapeDataString(x[1]),StringComparer.Ordinal);
			int limit=dictQuery.Remove("Limit",out string? textLimit) ? int.Parse(textLimit,CultureInfo.InvariantCulture) : 100;
			int offset=dictQuery.Remove("Offset",out string? textOffset) ? int.Parse(textOffset,CultureInfo.InvariantCulture) : 0;
			if(limit<1 || limit>1000 || offset<0) {
				throw new Refusal(400,"validation_failed","Between 1 and 1000.","Limit");
			}
			ActionBeforeList?.Invoke(offset);
			Type typeFilter=typeof(ApiRows).Assembly.GetType("OpenPmsDentalBusiness.Api.Rows."+apiRowTable.TypeRow.Name+"Filter",throwOnError:true)!;
			IEnumerable<JsonObject> enumerableRows=IsNewestFirst ? _dictRows[apiRowTable.Collection].Values.Reverse() : _dictRows[apiRowTable.Collection].Values;
			if(apiRowTable.TypeRow==typeof(OpenPmsDentalBusiness.Patient) && !dictQuery.ContainsKey("PatStatus")) {//as the specification says of the patients' list
				enumerableRows=enumerableRows.Where(x => (string?)x["PatStatus"]!="Deleted");
			}
			foreach((string name,string value) in dictQuery.Select(x => (x.Key,x.Value))) {
				if(name=="Search" && HashSetSearched.Contains(apiRowTable.TypeRow)) {//one of the texts has it
					enumerableRows=enumerableRows.Where(x => apiRowTable.Columns.Any(y => x[y.Name]?.GetValueKind()==JsonValueKind.String && OpenPmsDentalBusiness.DatabaseText.Contains(x[y.Name]!.GetValue<string>(),value)));
					continue;
				}
				bool isOfProgram=DictFiltersOfProgram.TryGetValue(apiRowTable.TypeRow,out string[]? arrayOfProgram) && arrayOfProgram.Contains(name);
				if(typeFilter.GetProperty(name)==null && name!=apiRowTable.KeysFilter && !isOfProgram) {
					throw new Refusal(400,"validation_failed","Unknown parameter.",name,"unknown_field");
				}
				if(name==apiRowTable.KeysFilter) {
					HashSet<string> hashSetKeys=value.Split(',').ToHashSet(StringComparer.Ordinal);
					if(hashSetKeys.Count>1000) {
						throw new Refusal(400,"validation_failed","At most 1000.",name);
					}
					enumerableRows=enumerableRows.Where(x => hashSetKeys.Contains(x[apiRowTable.Key]!.ToJsonString()));
					continue;
				}
				if(typeFilter.GetProperty(name)?.PropertyType==typeof(IReadOnlyCollection<long>)) {//PatNums: PatNum is one of them
					HashSet<string> hashSetValues=value.Split(',').ToHashSet(StringComparer.Ordinal);
					if(hashSetValues.Count>1000) {
						throw new Refusal(400,"validation_failed","At most 1000.",name);
					}
					string[] arrayColumns=apiRowTable.TypeRow==typeof(OpenPmsDentalBusiness.Procedure) && name=="AptNums" ? new[] { "AptNum","PlannedAptNum" } : new[] { name.Substring(0,name.Length-1) };
					if(arrayColumns.Any(x => !apiRowTable.Columns.Any(y => y.Name==x))) {
						throw new Refusal(501,"not_implemented","The stand-in does not know this filter.",name);
					}
					enumerableRows=enumerableRows.Where(x => arrayColumns.Any(y => hashSetValues.Contains(x[y]?.ToJsonString()??"0")));
					continue;
				}
				if(typeFilter.GetProperty(name)?.PropertyType==typeof(IReadOnlyCollection<string>)) {//SnomedCodes: SnomedCode is one of them
					HashSet<string> hashSetTexts=value.Split(',').ToHashSet(StringComparer.OrdinalIgnoreCase);
					enumerableRows=enumerableRows.Where(x => hashSetTexts.Contains(x[name.Substring(0,name.Length-1)]?.GetValue<string>()??""));
					continue;
				}
				Type? typeProperty=typeFilter.GetProperty(name)?.PropertyType;
				if(typeProperty?.IsGenericType==true && typeProperty.GetGenericTypeDefinition()==typeof(IReadOnlyCollection<>) && typeProperty.GetGenericArguments()[0].IsEnum) {//Statuses: Status is one of them
					string column=apiRowTable.Columns.FirstOrDefault(x => x.Name+"es"==name || x.Name+"s"==name)?.Name??throw new Refusal(501,"not_implemented","The stand-in does not know this filter.",name);
					HashSet<string> hashSetValues=value.Split(',').ToHashSet(StringComparer.Ordinal);
					enumerableRows=enumerableRows.Where(x => hashSetValues.Contains(x[column]?.GetValue<string>()??""));
					continue;
				}
				if(apiRowTable.TypeRow==typeof(OpenPmsDentalBusiness.HL7Msg) && (name=="DateStart" || name=="DateEnd")) {//by the day of DateTStamp
					enumerableRows=enumerableRows.Where(x => string.CompareOrdinal(x["DateTStamp"]?.GetValue<string>().Substring(0,10)??"",value)*(name=="DateStart" ? 1 : -1)>=0);
					continue;
				}
				ApiRowColumn? apiRowColumnDay=FakeDatabaseRows.FindDayColumn(apiRowTable,name);
				if(apiRowColumnDay!=null) {
					enumerableRows=enumerableRows.Where(x => x[apiRowColumnDay.Name]!=null
						&& string.CompareOrdinal(x[apiRowColumnDay.Name]!.GetValue<string>().Substring(0,10),value.Substring(0,10))*(FakeDatabaseRows.IsFrom(name) ? 1 : -1)>=0);
					continue;
				}
				ApiRowColumn apiRowColumn=apiRowTable.Columns.FirstOrDefault(x => x.Name==name)??throw new Refusal(501,"not_implemented","The stand-in does not know this filter.",name);
				enumerableRows=enumerableRows.Where(x => apiRowColumn.Kind==ApiRowKind.DateTime
					? x[name]!=null && DateTimeOffset.Parse(x[name]!.GetValue<string>(),CultureInfo.InvariantCulture)>=DateTimeOffset.Parse(value,CultureInfo.InvariantCulture)
					: (x[name]==null ? "0" : x[name]!.GetValueKind()==JsonValueKind.String ? x[name]!.GetValue<string>() : x[name]!.ToJsonString())==value);
			}
			List<JsonObject> listRows=enumerableRows.Skip(offset).Take(limit+1).ToList();
			JsonObject jsonObjectPage=new JsonObject { ["Items"]=new JsonArray(listRows.Take(limit).Select(x => (JsonNode?)x.DeepClone()).ToArray()) };
			if(!IsNextLeftOut) {
				jsonObjectPage["Next"]=listRows.Count>limit ? "/api/v1"+apiRowTable.Collection+"?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture) : null;
				jsonObjectPage["ServerDateTime"]="2026-12-01T00:00:00Z";
			}
			return jsonObjectPage;
		}

		private IEnumerable<JsonObject> Ordered(ApiRowTable apiRowTable) {
			IEnumerable<JsonObject> enumerableRows=_dictRows[apiRowTable.Collection].Values;
			return apiRowTable.PlaceColumn=="" ? enumerableRows : enumerableRows.OrderBy(x => long.Parse(x[apiRowTable.PlaceColumn]!.ToJsonString(),CultureInfo.InvariantCulture));
		}

		private void CheckInUse(long key) {
			if(DictInUse.TryGetValue(key,out JsonArray? jsonArrayReferences)) {
				Refusal refusal=new Refusal(409,"in_use","Not allowed to delete an item that is in use.");
				refusal.Problem["count"]=CountInUse;
				refusal.Problem["references"]=jsonArrayReferences.DeepClone();
				throw refusal;
			}
		}

		private static void CheckIfMatch(RecordedRequest recordedRequest,JsonObject jsonObject) {
			string ifMatch=recordedRequest.GetHeader("If-Match");
			if(ifMatch=="") {
				throw new Refusal(400,"validation_failed","If-Match is required.");
			}
			if(ifMatch!=ETagOf(jsonObject.ToJsonString())) {
				throw new Refusal(412,"precondition_failed","It changed.");
			}
		}

		private static JsonObject ParseBody(RecordedRequest recordedRequest) {
			return JsonNode.Parse(recordedRequest.Body)!.AsObject();
		}

		private static void Set(JsonObject jsonObject,JsonObject jsonObjectFrom) {
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectFrom) {
				jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
			}
		}

		private static string ETagOf(string body) {
			return "\""+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).Substring(0,16)+"\"";
		}

		private static JsonObject MakeEmpty(ApiRowTable apiRowTable) {
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowColumn apiRowColumn in apiRowTable.Columns) {
				jsonObject[apiRowColumn.Name]=EmptyValue(apiRowColumn);
			}
			return jsonObject;
		}

		internal static JsonNode? EmptyValue(ApiRowColumn apiRowColumn) {
			switch(apiRowColumn.Kind) {
				case ApiRowKind.Key:
				case ApiRowKind.Date:
				case ApiRowKind.DateTime:
					return null;
				case ApiRowKind.Text:
					return "";
				case ApiRowKind.YesNo:
					return false;
				case ApiRowKind.Enum:
					return apiRowColumn.ApiRowEnum!.GetName(0);
				case ApiRowKind.Flags:
					return new JsonArray();
				case ApiRowKind.Time:
					return "00:00:00";
				case ApiRowKind.Interval:
					return new JsonObject { ["Years"]=0,["Months"]=0,["Weeks"]=0,["Days"]=0 };
				default:
					return 0;
			}
		}

		///<summary>Refuses a field the operation does not take and a value that is not of the column's kind, as the contract's table says; rounds money.
		///</summary>
		private static void CheckFields(ApiRowTable apiRowTable,JsonObject jsonObject,ApiRowUse apiRowUse,string place,IReadOnlyList<string> listExtra) {
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObject.ToList()) {
				if(listExtra.Contains(keyValuePair.Key)) {
					continue;
				}
				ApiRowColumn? apiRowColumn=apiRowTable.Columns.FirstOrDefault(x => x.Name==keyValuePair.Key);
				if(apiRowColumn==null || !apiRowColumn.Uses.HasFlag(apiRowUse)) {
					throw new Refusal(400,"validation_failed","This field is not written here.",place+keyValuePair.Key,"unknown_field");
				}
				if(!IsOfKind(apiRowColumn,keyValuePair.Value)) {
					throw new Refusal(422,"validation_failed","Not a value of this field.",place+keyValuePair.Key);
				}
				if(apiRowColumn.Kind==ApiRowKind.Money) {
					jsonObject[keyValuePair.Key]=Math.Round(keyValuePair.Value!.GetValue<double>()*100,MidpointRounding.AwayFromZero)/100;
				}
			}
		}

		private static bool IsOfKind(ApiRowColumn apiRowColumn,JsonNode? jsonNode) {
			if(jsonNode==null) {
				return apiRowColumn.Kind==ApiRowKind.Key || apiRowColumn.Kind==ApiRowKind.Date || apiRowColumn.Kind==ApiRowKind.DateTime;
			}
			JsonValueKind jsonValueKind=jsonNode.GetValueKind();
			string text=jsonValueKind==JsonValueKind.String ? jsonNode.GetValue<string>() : "";
			switch(apiRowColumn.Kind) {
				case ApiRowKind.Key:
					return jsonValueKind==JsonValueKind.Number && jsonNode.AsValue().TryGetValue(out long key) && key>=0;
				case ApiRowKind.Whole:
				case ApiRowKind.Colour:
					return jsonValueKind==JsonValueKind.Number && jsonNode.AsValue().TryGetValue(out long _);
				case ApiRowKind.Number:
				case ApiRowKind.Money:
					return jsonValueKind==JsonValueKind.Number;
				case ApiRowKind.YesNo:
					return jsonValueKind==JsonValueKind.True || jsonValueKind==JsonValueKind.False;
				case ApiRowKind.Text:
					return jsonValueKind==JsonValueKind.String;
				case ApiRowKind.Enum:
					return apiRowColumn.ApiRowEnum!.GetValue(text)!=null;
				case ApiRowKind.Flags:
					return jsonValueKind==JsonValueKind.Array && jsonNode.AsArray().All(x => apiRowColumn.ApiRowEnum!.GetValue(x!.GetValue<string>())!=null);
				case ApiRowKind.Date:
					return DateTime.TryParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime date) && date.Year>=1880;
				case ApiRowKind.DateTime:
					return Regex.IsMatch(text,@"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d([+-]\d\d:\d\d|Z)$");
				default:
					return Regex.IsMatch(text,@"^-?\d{1,3}:\d{2}:\d{2}$");
			}
		}
	}
}

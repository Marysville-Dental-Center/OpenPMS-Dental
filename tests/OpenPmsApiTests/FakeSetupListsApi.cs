// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, section 5): the fake OpenPMS API's setup lists that are more than plain rows: documents (a record with its
// rows, a whole list) read with an ETag, and the operations a test gives it. If-Match, Idempotency-Key replays, a lost answer and refusals work as the
// service's rules say. The body must be one the generated request type knows, field for field. In memory, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed class FakeSetupListsApi {
		public sealed class Refusal:Exception {
			public int Status { get; }
			public JsonObject Problem { get; }

			public Refusal(int status,string code,string title,Action<JsonObject>? action=null) {
				Status=status;
				Problem=new JsonObject { ["type"]="https://api.example.com/problems/"+code,["title"]=title,["status"]=status,["code"]=code,["instance"]="req-setup-1",
					["detail"]="Synthetic detail that must never reach the log." };
				action?.Invoke(Problem);
			}
		}

		///<summary>A write as its handler sees it: the values of the path's braces, the body and the query's Confirm.</summary>
		public sealed class Call {
			public string[] Values=Array.Empty<string>();
			public JsonObject Body=new JsonObject();
			public string[] Confirm=Array.Empty<string>();
			///<summary>What a GET asks with: the parameters by name. Empty for a write.</summary>
			public Dictionary<string,string> Query=new Dictionary<string,string>(StringComparer.Ordinal);
		}

		private sealed class Handler {
			public ApiOperation ApiOperation=null!;
			public Regex Regex=null!;
			public Func<Call,string>? FuncDocument;
			public Func<Call,JsonNode?> FuncCarry=null!;
		}

		private static readonly JsonSerializerOptions _jsonSerializerOptionsStrict=new JsonSerializerOptions(ApiJson.Options) {
			UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow };
		private readonly object _lock=new object();
		private readonly List<Handler> _listHandlers=new List<Handler>();
		private readonly Dictionary<string,(string request,int status,string body,string eTag)> _dictAnswers=new Dictionary<string,(string,int,string,string)>(StringComparer.Ordinal);
		private long _keyLast=900;

		///<summary>What a GET of the path answers, by path ("/lettermerges/5/Whole").</summary>
		public Dictionary<string,JsonObject> Documents { get; }=new Dictionary<string,JsonObject>(StringComparer.Ordinal);
		///<summary>Paths whose record somebody deleted: 404 also when the scratch database, which answers for what no test gave, still has the row.</summary>
		public HashSet<string> PathsGone { get; }=new HashSet<string>(StringComparer.Ordinal);
		///<summary>Each file that came with its record (multipart/form-data): the JSON part and the file.</summary>
		public List<(JsonObject body,byte[] file)> ListFiles { get; }=new List<(JsonObject,byte[])>();
		///<summary>This many of the next writes are carried out and then their connection aborted.</summary>
		public int CountAnswersToLose { get; set; }
		///<summary>The next write is refused with this, before anything is done.</summary>
		public Refusal? RefusalNext { get; set; }
		///<summary>Refuses the next save that comes with a key it had before, once, instead of the kept answer: the API can look for what that key has made.</summary>
		public Refusal? RefusalNextKept { get; set; }
		///<summary>As RefusalNextKept, with an answer: what is left now of what that key has made.</summary>
		public JsonObject? AnswerNextKept { get; set; }
		///<summary>As RefusalNext, for the next read.</summary>
		public Refusal? RefusalNextRead { get; set; }
		///<summary>As the service does for a save with a password's hash: the hash is no part of what a repeated request is compared by, so another one gets the first answer.</summary>
		public bool IsPasswordHashIgnored { get; set; }
		///<summary>Runs once before the next write: a change made elsewhere between the program's read and its write.</summary>
		public Action? ActionBeforeWrite { get; set; }

		public long NextKey() {
			return ++_keyLast;
		}

		///<summary>Serves an operation. funcDocument: the path of the document whose ETag its If-Match must be ("" for a new record, which has none); null for an
		///operation without, and a function that gives null for one whose If-Match is looked at by the test. funcCarry does it and returns the answer (null: 204).</summary>
		public void Serve(ApiOperation apiOperation,Func<Call,JsonNode?> funcCarry,Func<Call,string>? funcDocument=null) {
			_listHandlers.RemoveAll(x => x.ApiOperation==apiOperation);
			_listHandlers.Add(new Handler { ApiOperation=apiOperation,FuncCarry=funcCarry,FuncDocument=funcDocument,
				Regex=new Regex("^"+Regex.Replace(apiOperation.PathTemplate,@"\{\w+\}","([^/]+)")+"$") });
		}

		///<summary>The record is deleted: no document any more, and none of the scratch database in its place.</summary>
		public void Delete(string path) {
			Documents.Remove(path);
			PathsGone.Add(path);
		}

		public bool IsPath(string path) {
			return Documents.ContainsKey(path) || PathsGone.Contains(path) || _listHandlers.Any(x => x.Regex.IsMatch(path));
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path) {
			lock(_lock) {
				if(method=="GET") {
					if(RefusalNextRead!=null) {
						Refusal refusalRead=RefusalNextRead;
						RefusalNextRead=null;
						return Refuse(refusalRead);
					}
					Handler? handlerRead=_listHandlers.FirstOrDefault(x => x.ApiOperation.Method=="GET" && x.Regex.IsMatch(path));
					if(handlerRead!=null) {//a list by pages, which one document cannot be
						try {
							return (200,handlerRead.FuncCarry(new Call {
								Values=handlerRead.Regex.Match(path).Groups.Cast<Group>().Skip(1).Select(x => Uri.UnescapeDataString(x.Value)).ToArray(),
								Query=recordedRequest.PathAndQuery.Split('?').Skip(1).SelectMany(x => x.Split('&')).Select(x => x.Split('=',2)).ToDictionary(x => Uri.UnescapeDataString(x[0]),x => Uri.UnescapeDataString(x[1])),
							})!.ToJsonString(),"","application/json",false,false);
						}
						catch(Refusal ex) {
							return Refuse(ex);
						}
					}
					if(!Documents.TryGetValue(path,out JsonObject? document)) {
						return Refuse(new Refusal(404,"not_found","No such item."));
					}
					return (200,document.ToJsonString(),ETagOf(document),"application/json",false,false);
				}
				JsonObject? bodyOfFile=null;
				string bodyText=recordedRequest.Body;
				if(recordedRequest.GetHeader("Content-Type").StartsWith("multipart/form-data",StringComparison.OrdinalIgnoreCase)) {
					Dictionary<string,(string contentType,byte[] bytes)> dictParts=FakeCommApi.ParseMultipart(recordedRequest.GetHeader("Content-Type"),recordedRequest.BodyBytes);
					bodyText=Encoding.UTF8.GetString(dictParts.Single(x => x.Key!="File").Value.bytes);
					bodyOfFile=JsonNode.Parse(bodyText)!.AsObject();
					ListFiles.Add((bodyOfFile,dictParts["File"].bytes));
				}
				string request=method+" "+recordedRequest.PathAndQuery+"\n"+(IsPasswordHashIgnored ? Regex.Replace(bodyText,"\"PasswordHash\":\"[^\"]*\"","") : bodyText);
				string key=recordedRequest.GetHeader("Idempotency-Key");
				try {
					if(key!="" && _dictAnswers.TryGetValue(key,out (string request,int status,string body,string eTag) answerKept)) {
						if(answerKept.request!=request) {
							throw new Refusal(422,"idempotency_mismatch","This Idempotency-Key was used for another request");
						}
						if(RefusalNextKept!=null) {
							Refusal refusalKept=RefusalNextKept;
							RefusalNextKept=null;
							throw refusalKept;
						}
						if(AnswerNextKept!=null) {
							JsonObject jsonObjectNow=AnswerNextKept;
							AnswerNextKept=null;
							return LoseOrAnswer(200,jsonObjectNow.ToJsonString(),"",true);
						}
						return LoseOrAnswer(answerKept.status,answerKept.body,answerKept.eTag,true);
					}
					Action? action=ActionBeforeWrite;
					ActionBeforeWrite=null;
					FakeApiServer.RunInTheProgram(action);
					if(RefusalNext!=null) {
						Refusal refusal=RefusalNext;
						RefusalNext=null;
						throw refusal;
					}
					Handler handler=_listHandlers.FirstOrDefault(x => x.ApiOperation.Method==method && x.Regex.IsMatch(path))
						??throw new Refusal(404,"not_served",method+" "+path+" is not served.");
					Call call=new Call {
						Values=handler.Regex.Match(path).Groups.Cast<Group>().Skip(1).Select(x => Uri.UnescapeDataString(x.Value)).ToArray(),
						Body=bodyOfFile??ParseBody(handler.ApiOperation,recordedRequest.Body),
						Confirm=GetConfirm(recordedRequest.PathAndQuery),
					};
					string? pathDocumentGiven=handler.FuncDocument==null ? "" : handler.FuncDocument(call);
					string pathDocument=pathDocumentGiven??"";
					string ifMatch=recordedRequest.GetHeader("If-Match");
					if(pathDocumentGiven==null) {
						if(ifMatch=="") {
							throw new Refusal(422,"validation_failed","If-Match is wrong for this request.");
						}
					}
					else if(pathDocument=="" ? ifMatch!="" : ifMatch=="") {
						throw new Refusal(422,"validation_failed","If-Match is wrong for this request.");
					}
					if(pathDocument!="" && ifMatch!="*" && !Documents.ContainsKey(pathDocument)) {
						throw new Refusal(404,"not_found","No such item.");
					}
					if(pathDocument!="" && ifMatch!="*" && ifMatch!=ETagOf(Documents[pathDocument])) {
						throw new Refusal(412,"precondition_failed","It changed.");
					}
					JsonNode? jsonNodeAnswer=handler.FuncCarry(call);
					int status=jsonNodeAnswer==null ? 204 : 200;
					string body=jsonNodeAnswer?.ToJsonString()??"";
					string eTag=jsonNodeAnswer==null ? "" : ETagOf(jsonNodeAnswer);
					if(key!="") {
						_dictAnswers[key]=(request,status,body,eTag);
					}
					return LoseOrAnswer(status,body,eTag,false);
				}
				catch(Refusal ex) {
					return Refuse(ex);
				}
			}
		}

		private (int,string,string,string,bool,bool) LoseOrAnswer(int status,string body,string eTag,bool isReplayed) {
			if(CountAnswersToLose>0) {
				CountAnswersToLose--;
				return (0,"","","",false,true);
			}
			return (status,body,eTag,"application/json",isReplayed,false);
		}

		private static (int,string,string,string,bool,bool) Refuse(Refusal refusal) {
			return (refusal.Status,refusal.Problem.ToJsonString(),"","application/problem+json",false,false);
		}

		///<summary>A body of a field the specification does not have, or without a required one, is a mistake of the program: 400, as the service refuses it.
		///</summary>
		private static JsonObject ParseBody(ApiOperation apiOperation,string body) {
			if(apiOperation.TypeRequest==null) {
				return body=="" ? new JsonObject() : throw new Refusal(400,"validation_failed","This operation takes no body.");
			}
			if(body=="" && apiOperation.IsBodyOptional) {
				return new JsonObject();
			}
			try {
				if(apiOperation.TypeRequest!=typeof(JsonObject)) {
					JsonSerializer.Deserialize(body,apiOperation.TypeRequest,_jsonSerializerOptionsStrict);
				}
				return JsonNode.Parse(body)!.AsObject();
			}
			catch(JsonException ex) {
				throw new Refusal(400,"validation_failed",apiOperation.OperationId+": "+ex.Message);
			}
		}

		private static string[] GetConfirm(string pathAndQuery) {
			Match match=Regex.Match(pathAndQuery,@"[?&]Confirm=([^&]*)");
			return match.Success ? Uri.UnescapeDataString(match.Groups[1].Value).Split(',') : Array.Empty<string>();
		}

		public static string ETagOf(JsonNode jsonNode) {
			if(jsonNode["IsAutoImportDue"]!=null) {//of saveEForm's answer: says something of the save, not of the form
				jsonNode=jsonNode.DeepClone();
				jsonNode.AsObject().Remove("IsAutoImportDue");
			}
			return "\""+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(jsonNode.ToJsonString()))).Substring(0,16)+"\"";
		}
	}
}

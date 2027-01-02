// CLAIMS-MOVE (docs/specs/claims-move-program.md): the claims area of the fake OpenPMS API, for the routed writers' tests. Each request is matched
// to its operation by the generated operation table (method and path template), recorded with its body and If-Match, and answered with what the
// test set for that operation (a JSON value with an ETag, or a problem, a question among them); a GET of a row nobody set answers the row's key
// with the ETag "\"1\"". In memory; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed class FakeClaimsApi {
		///<summary>One request the fake answered.</summary>
		public sealed class Call {
			public string OperationId="";
			public string Path="";
			public string Body="";
			public string IfMatch="";
			public string IdempotencyKey="";
			///<summary>The query string with its "?", "" for none (CLAIMS-MOVE-11: the caller's case, Context).</summary>
			public string Query="";
			public JsonNode? BodyJson => Body=="" ? null : JsonNode.Parse(Body);
		}

		private readonly object _lock=new object();
		private readonly Dictionary<string,Queue<Func<Call,FakeAnswer>>> _dictAnswers=new Dictionary<string,Queue<Func<Call,FakeAnswer>>>(StringComparer.Ordinal);
		private readonly List<Call> _listCalls=new List<Call>();

		///<summary>The claims area's operations: the generated table from recomputeClaimEstimates on (the claims move's block).</summary>
		public static IReadOnlyList<ApiOperation> Operations { get; }=ApiOperations.All.SkipWhile(x => x.OperationId!="recomputeClaimEstimates").ToList();

		public List<Call> Calls {
			get {
				lock(_lock) {
					return _listCalls.ToList();
				}
			}
		}

		///<summary>The part the capabilities list: /claims with every operation of the area and, when isFeatureListed, ClaimsArea.</summary>
		public static SystemPart MakePart(bool isFeatureListed=true) {
			SystemPart systemPart=new SystemPart { Name="insurance",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=ApiClaims.ResourcePath,Since="1.0",
				Operations=Operations.Select(x => x.OperationId).ToList(),
				Features=isFeatureListed ? new List<string> { ApiClaims.FeatureClaimsArea } : null });
			return systemPart;
		}

		///<summary>The next request of operationId is answered by funcAnswer (in the order set; the last one set answers every later request).</summary>
		public void Answer(string operationId,Func<Call,FakeAnswer> funcAnswer) {
			lock(_lock) {
				if(!_dictAnswers.TryGetValue(operationId,out Queue<Func<Call,FakeAnswer>>? queue)) {
					queue=new Queue<Func<Call,FakeAnswer>>();
					_dictAnswers[operationId]=queue;
				}
				queue.Enqueue(funcAnswer);
			}
		}

		public void AnswerJson(string operationId,object value,string eTag="") {
			Answer(operationId,call => Json(200,value,eTag));
		}

		public void AnswerProblem(string operationId,int status,string code,string title,ProblemQuestion? problemQuestion=null,string? detail=null) {
			Answer(operationId,call => Problem(status,code,title,problemQuestion,detail));
		}

		///<summary>SEAT-DATE (OpenPMS-Dental-API 909310e): saveClaimEdit on a claim waiting for its seat, as the API answers it: a ClaimStatus other than
		///the stored one, whatever it is, refused with 409 claim_seat_held; the same status saved, answered with eTag.</summary>
		public void AnswerSaveClaimEditWaiting(long claimNum,string claimStatusStored,string eTag) {
			Answer("saveClaimEdit",call => {
				string? claimStatus=(string?)call.BodyJson?["Claim"]?["ClaimStatus"];
				if(claimStatus!=claimStatusStored) {
					return Problem(409,ApiClaims.CodeClaimSeatHeld,"This claim waits for its seat: its status stays as it is until it is released.",null,
						detail:"");
				}
				return Json(200,new Claim { ClaimNum=claimNum,ClaimStatus=claimStatusStored },eTag);
			});
		}

		///<summary>Whether the test set an answer to this request.</summary>
		public bool HasAnswerAt(string method,string path) {
			ApiOperation? apiOperation=IsPath(path) ? Operations.FirstOrDefault(x => x.Method==method && IsMatch(x.PathTemplate,path)) : null;
			lock(_lock) {
				return apiOperation!=null && _dictAnswers.TryGetValue(apiOperation.OperationId,out Queue<Func<Call,FakeAnswer>>? queue) && queue.Count>0;
			}
		}

		public void ForgetAnswers(string operationId) {
			lock(_lock) {
				_dictAnswers.Remove(operationId);
			}
		}

		public static bool IsPath(string path) {
			return path.StartsWith("/claim",StringComparison.Ordinal) || path.StartsWith("/etranss",StringComparison.Ordinal) || path.StartsWith("/etrans835attaches/",StringComparison.Ordinal);
		}

		public FakeAnswer Answer(string method,string path,string body,string ifMatch,string query="",string idempotencyKey="") {
			ApiOperation? apiOperation=Operations.FirstOrDefault(x => x.Method==method && IsMatch(x.PathTemplate,path));
			if(apiOperation==null) {
				return Problem(404,"not_found","No such operation in the fake claims area.",null);
			}
			Call call=new Call { OperationId=apiOperation.OperationId,Path=path,Body=body,IfMatch=ifMatch,Query=query,IdempotencyKey=idempotencyKey };
			Func<Call,FakeAnswer>? funcAnswer=null;
			lock(_lock) {
				_listCalls.Add(call);
				if(_dictAnswers.TryGetValue(apiOperation.OperationId,out Queue<Func<Call,FakeAnswer>>? queue) && queue.Count>0) {
					funcAnswer=queue.Count>1 ? queue.Dequeue() : queue.Peek();
				}
			}
			if(funcAnswer!=null) {
				return funcAnswer(call);
			}
			if(method=="GET") {
				string[] arrayTemplate=apiOperation.PathTemplate.Trim('/').Split('/');
				string[] arrayPath=path.Trim('/').Split('/');
				JsonObject jsonObject=new JsonObject();
				for(int i=0;i<arrayTemplate.Length;i++) {
					if(arrayTemplate[i].StartsWith("{",StringComparison.Ordinal)) {
						jsonObject[arrayTemplate[i].Trim('{','}')]=long.Parse(arrayPath[i],System.Globalization.CultureInfo.InvariantCulture);
					}
				}
				return new FakeAnswer { Status=200,Body=jsonObject.ToJsonString(),ETag="\"1\"" };
			}
			return Problem(501,"not_set","The test set no answer for "+apiOperation.OperationId+".",null);
		}

		private static bool IsMatch(string pathTemplate,string path) {
			string[] arrayTemplate=pathTemplate.Trim('/').Split('/');
			string[] arrayPath=path.Trim('/').Split('/');
			if(arrayTemplate.Length!=arrayPath.Length) {
				return false;
			}
			for(int i=0;i<arrayTemplate.Length;i++) {
				if(arrayTemplate[i].StartsWith("{",StringComparison.Ordinal)) {
					if(!long.TryParse(arrayPath[i],out _)) {
						return false;
					}
					continue;
				}
				if(!string.Equals(arrayTemplate[i],arrayPath[i],StringComparison.Ordinal)) {
					return false;
				}
			}
			return true;
		}

		public static FakeAnswer Json(int status,object value,string eTag="") {
			return new FakeAnswer { Status=status,Body=JsonSerializer.Serialize(value,value.GetType(),ApiJson.Options),ETag=eTag };
		}

		private static readonly JsonSerializerOptions _jsonSerializerOptionsNulls=new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.Never };

		///<summary>The detail of a problem whose test names none: a refusal shows it on the screen, no log ever holds it.</summary>
		public const string DetailUnnamed="Synthetic detail that must never reach the log.";

		public static FakeAnswer Problem(int status,string code,string title,ProblemQuestion? problemQuestion,string? detail=null,
			List<FieldError>? listFieldErrors=null)
		{
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-"+status,
				Detail=detail??DetailUnnamed,Question=problemQuestion,Errors=listFieldErrors };
			JsonNode jsonNode=JsonSerializer.SerializeToNode(problem,ApiJson.Options)!;
			if(problemQuestion?.Payment!=null) {//each of its members is always there, null too
				jsonNode["question"]!["payment"]=JsonSerializer.SerializeToNode(problemQuestion.Payment,_jsonSerializerOptionsNulls);
			}
			return new FakeAnswer { Status=status,Body=jsonNode.ToJsonString(ApiJson.Options),ContentType="application/problem+json" };
		}
	}
}

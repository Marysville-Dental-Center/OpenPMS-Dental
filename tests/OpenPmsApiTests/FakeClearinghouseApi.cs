// CH-API: the clearinghouse part of the fake OpenPMS API (docs/specs/clearinghouse-openpms-api.md), served by FakeApiServer when a test sets its
// Clearinghouse. In memory: the batches sent (one per idempotency key, replayed after), the reports waiting with their X12, the inquiries and how
// many times each still answers "pending". Synthetic X12 only: no patient, fictional sender.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsApi.Tests {
	public sealed partial class FakeClearinghouseApi {
		public const string MediaX12="application/edi-x12";
		private readonly object _lock=new object();
		private readonly Dictionary<string,string> _dictBatchesByKey=new Dictionary<string,string>(StringComparer.Ordinal);
		private long _inquiryNumLast;
		///<summary>Every batch body the program sent, in order (replays not counted).</summary>
		public List<string> ListBatches { get; }=new List<string>();
		///<summary>The acknowledgement the API answers a batch with.</summary>
		public string Ack { get; set; }=MakeInterchange("FA","999");
		///<summary>A batch is refused with this problem code (400), when set.</summary>
		public string BatchProblemCode { get; set; }="";
		///<summary>MAY-BE-WITH-PAYER: a batch is refused (409) unless SendAnyway names every one of these deliveries.</summary>
		public List<ProblemMayBeWithPayerItem> ListMayBeWithPayer { get; }=new List<ProblemMayBeWithPayerItem>();
		///<summary>So many batches are refused as busy (409) before one is taken.</summary>
		public int CountBatchBusy { get; set; }
		///<summary>So many batches are taken, but their answer is lost.</summary>
		public int CountBatchAnswersLost { get; set; }
		///<summary>The send whose batch it is was settled by somebody: 409 send_settled.</summary>
		public long LegacySendNumSettled { get; set; }
		///<summary>So many times a batch that was taken is answered with this 503 in place of its acknowledgement.</summary>
		public int CountBatchUnavailable { get; set; }
		public string BatchUnavailableCode { get; set; }="acknowledgement_unavailable";
		///<summary>What listClearinghouseBatches has, newest first.</summary>
		public List<ClearinghouseBatch> ListBatchesTaken { get; }=new List<ClearinghouseBatch>();
		///<summary>The connection breaks under so many batches after they arrived; whether the API then has the batch.</summary>
		public int CountBatchBroken { get; set; }
		public bool IsBrokenBatchTaken { get; set; }=true;
		///<summary>So many times the same batch asked for again is "in progress", as for two minutes after a try that broke.</summary>
		public int CountBatchInProgress { get; set; }
		///<summary>Batches are refused because another one has their numbers (409).</summary>
		public bool IsBatchNumberInUse { get; set; }
		///<summary>The next X12 answer is not X12 (a text the transport must refuse).</summary>
		public bool IsNextAnswerNotX12 { get; set; }
		///<summary>The reports, by number: their listing and their X12.</summary>
		public List<ClearinghouseReport> ListReports { get; }=new List<ClearinghouseReport>();
		public Dictionary<long,string> DictReportX12 { get; }=new Dictionary<long,string>();
		///<summary>Acknowledgements: (ReportNum, EtransNum or null), in order.</summary>
		public List<(long reportNum,long? etransNum)> ListAcks { get; }=new List<(long,long?)>();
		///<summary>Reports whose acknowledgement fails (500).</summary>
		public HashSet<long> HashSetAckFails { get; }=new HashSet<long>();
		///<summary>How many answers a new inquiry is pending for (202) before its 271 (int.MaxValue: never answered).</summary>
		public int CountPending { get; set; }
		///<summary>Retry-After of a pending answer, in seconds.</summary>
		public int RetryAfterSeconds { get; set; }=1;
		///<summary>The 270s by inquiry, and how many pending answers each has left.</summary>
		public Dictionary<long,string> DictInquiry270 { get; }=new Dictionary<long,string>();
		public Dictionary<long,int> DictInquiryPending { get; }=new Dictionary<long,int>();
		///<summary>A pending answer names its inquiry in Location only (no Openpms-Inquiry header).</summary>
		public bool IsInquiryHeaderLeftOut { get; set; }

		public static SystemPart MakePart() {
			SystemPart systemPart=new SystemPart { Name="clearinghouse",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/clearinghouse",Since="1.0",Operations=ClearinghouseApiClient.OperationIds.Append("listClearinghouseBatches").ToList() });
			return systemPart;
		}

		///<summary>A synthetic interchange with one functional group (GS01 functionalId, GS06 groupControlNumber) and one empty transaction set.</summary>
		public static string MakeInterchange(string functionalId,string transactionSetId,int groupControlNumber=42) {
			string control=groupControlNumber.ToString("D9",CultureInfo.InvariantCulture);
			string isa="ISA*00*"+new string(' ',10)+"*00*"+new string(' ',10)+"*ZZ*"+"EXAMPLESENDER".PadRight(15)+"*ZZ*"+"OPENPMSAPI".PadRight(15)
				+"*261206*1200*^*00501*"+control+"*0*T*:~";
			string gcn=groupControlNumber.ToString(CultureInfo.InvariantCulture);
			return isa+"GS*"+functionalId+"*EXAMPLESENDER*OPENPMSAPI*20261206*1200*"+gcn+"*X*005010~ST*"+transactionSetId+"*0001~SE*2*0001~GE*1*"+gcn
				+"~IEA*1*"+control+"~";
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path) {
			string query=recordedRequest.PathAndQuery.Contains('?') ? recordedRequest.PathAndQuery.Substring(recordedRequest.PathAndQuery.IndexOf('?')+1) : "";
			Dictionary<string,string> dictQuery=query.Split('&',StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=',2))
				.ToDictionary(x => x[0],x => x.Length>1 ? x[1] : "",StringComparer.Ordinal);
			string[] arrayParts=path.Split('/',StringSplitOptions.RemoveEmptyEntries);//clearinghouse, batches|reports|eligibility, {num}, x12|Acknowledge
			lock(_lock) {
				(int,string,string,string,bool,bool)? answerDeletedEras=AnswerDeletedEras(recordedRequest,method,path,dictQuery);//ERA-AGAIN
				if(answerDeletedEras!=null) {
					return answerDeletedEras.Value;
				}
				(int,string,string,string,bool,bool)? answerHeld=AnswerHeld(recordedRequest,method,path,dictQuery);
				if(answerHeld!=null) {
					return answerHeld.Value;
				}
				(int,string,string,string,bool,bool)? answerMail=AnswerMail(recordedRequest,method,path,dictQuery);//CH-MAIL
				if(answerMail!=null) {
					return answerMail.Value;
				}
				(int,string,string,string,bool,bool)? answerIntervention=AnswerIntervention(recordedRequest,method,path,dictQuery);//CH-INTERVENE
				if(answerIntervention!=null) {
					return answerIntervention.Value;
				}
				if(method=="GET" && path=="/clearinghouse/batches") {//LEGACY-SEND
					List<ClearinghouseBatch> listFound=ListBatchesTaken.FindAll(x => x.GroupControlNumber==dictQuery["GroupControlNumber"]
						&& x.DateTimeReceived>=DateTimeOffset.Parse(Uri.UnescapeDataString(dictQuery["From"]),CultureInfo.InvariantCulture));
					return (200,"{\"Items\":"+JsonSerializer.Serialize(listFound,ApiJson.Options)+",\"Next\":null,\"ServerDateTime\":\"2026-12-25T08:00:00Z\"}","","application/json; charset=utf-8",false,false);
				}
				if(method=="POST" && path=="/clearinghouse/batches") {
					return SubmitBatch(recordedRequest);
				}
				if(method=="GET" && path=="/clearinghouse/reports") {
					int offset=int.Parse(dictQuery.GetValueOrDefault("Offset","0"),CultureInfo.InvariantCulture);
					int limit=int.Parse(dictQuery.GetValueOrDefault("Limit","100"),CultureInfo.InvariantCulture);
					List<ClearinghouseReport> listWaiting=ListReports.Where(x => x.State=="Waiting").ToList();
					ClearinghouseReportList clearinghouseReportList=new ClearinghouseReportList { ServerDateTime=DateTimeOffset.UtcNow };
					clearinghouseReportList.Items.AddRange(listWaiting.Skip(offset).Take(limit));
					if(offset+limit<listWaiting.Count) {
						clearinghouseReportList.Next="/api/v1/clearinghouse/reports?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture);
					}
					//Next is required and null on the last page: written as the API writes it (the shared options leave nulls out).
					System.Text.Json.Nodes.JsonObject jsonObject=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(clearinghouseReportList,ApiJson.Options))!.AsObject();
					if(!jsonObject.ContainsKey("Next")) {
						jsonObject["Next"]=null;
					}
					return (200,jsonObject.ToJsonString(),"","application/json; charset=utf-8",false,false);
				}
				if(arrayParts.Length==4 && arrayParts[1]=="reports" && long.TryParse(arrayParts[2],out long reportNum)) {
					ClearinghouseReport? clearinghouseReport=ListReports.FirstOrDefault(x => x.ReportNum==reportNum);
					if(clearinghouseReport==null) {
						return FakeApiServer.Problem(404,"not_found","No such report.");
					}
					if(method=="GET" && arrayParts[3]=="x12") {
						return X12(DictReportX12[reportNum]);
					}
					if(method=="POST" && arrayParts[3]=="Acknowledge") {
						if(HashSetAckFails.Contains(reportNum)) {
							return FakeApiServer.Problem(500,"internal","The acknowledgement failed.");
						}
						AcknowledgeClearinghouseReportRequest? acknowledgeRequest=JsonSerializer.Deserialize<AcknowledgeClearinghouseReportRequest>(
							recordedRequest.Body,ApiJson.Options);
						ListAcks.Add((reportNum,acknowledgeRequest?.EtransNum));
						clearinghouseReport.State="Acknowledged";
						return FakeApiServer.Json(200,clearinghouseReport);
					}
				}
				if(method=="POST" && path=="/clearinghouse/eligibility") {
					if(recordedRequest.GetHeader("Content-Type").Split(';')[0].Trim()!=MediaX12) {
						return FakeApiServer.Problem(415,"unsupported_media_type","X12 only.");
					}
					_inquiryNumLast++;
					DictInquiry270[_inquiryNumLast]=recordedRequest.Body;
					DictInquiryPending[_inquiryNumLast]=CountPending;
					return AnswerInquiry(recordedRequest,_inquiryNumLast);
				}
				if(method=="GET" && arrayParts.Length==4 && arrayParts[1]=="eligibility" && arrayParts[3]=="x12" && long.TryParse(arrayParts[2],out long inquiryNum)) {
					if(!DictInquiry270.ContainsKey(inquiryNum)) {
						return FakeApiServer.Problem(404,"not_found","No such inquiry.");
					}
					if(dictQuery.GetValueOrDefault("Request","")=="true") {
						return X12(DictInquiry270[inquiryNum]);
					}
					if(DictInquiryPending[inquiryNum]!=int.MaxValue && DictInquiryPending[inquiryNum]>0) {
						DictInquiryPending[inquiryNum]--;
					}
					return AnswerInquiry(recordedRequest,inquiryNum);
				}
			}
			return FakeApiServer.Problem(404,"not_found","No such path.");
		}

		private (int,string,string,string,bool,bool) SubmitBatch(RecordedRequest recordedRequest) {
			if(recordedRequest.GetHeader("Content-Type").Split(';')[0].Trim()!=MediaX12) {
				return FakeApiServer.Problem(415,"unsupported_media_type","X12 only.");
			}
			if(BatchProblemCode!="") {
				return FakeApiServer.Problem(400,BatchProblemCode,"The batch is not valid X12.");
			}
			string query=Uri.UnescapeDataString(recordedRequest.PathAndQuery);
			string[] arraySendAnyway=query.Contains("SendAnyway=") ? query.Substring(query.IndexOf("SendAnyway=",StringComparison.Ordinal)+11).Split('&')[0].Split(',') : Array.Empty<string>();
			List<ProblemMayBeWithPayerItem> listItems=ListMayBeWithPayer.FindAll(x => !arraySendAnyway.Contains(x.DeliveryNum.ToString(CultureInfo.InvariantCulture)));
			if(listItems.Count>0) {
				Problem problem=new Problem { Type="https://api.example.com/problems/may_be_with_payer",Title="Claims of this batch may be with the payer.",Status=409,Code="may_be_with_payer",
					MayBeWithPayer=listItems };
				JsonNode jsonNode=JsonSerializer.SerializeToNode(problem,ApiJson.Options)!;
				foreach(JsonNode? jsonNodeItem in jsonNode["MayBeWithPayer"]!.AsArray()) {//required and null, as the API writes them; the options leave a null out
					foreach(string name in new[] { "ClaimNum","LookedForUntil" }) {
						if(jsonNodeItem![name]==null) {
							jsonNodeItem[name]=null;
						}
					}
				}
				return (409,jsonNode.ToJsonString(),"","application/problem+json",false,false);
			}
			if(CountBatchBroken>0) {
				CountBatchBroken--;
				if(IsBrokenBatchTaken) {
					ListBatches.Add(recordedRequest.Body);
					_dictBatchesByKey[recordedRequest.GetHeader("Idempotency-Key")]=Ack;
				}
				return (0,"","","",false,true);
			}
			if(LegacySendNumSettled!=0) {
				return (409,"{\"type\":\"about:blank\",\"title\":\"The send is settled\",\"status\":409,\"code\":\"send_settled\",\"LegacySendNum\":"+LegacySendNumSettled+"}","","application/problem+json",false,false);
			}
			if(CountBatchUnavailable>0) {
				CountBatchUnavailable--;
				_dictBatchesByKey[recordedRequest.GetHeader("Idempotency-Key")]=Ack;
				return FakeApiServer.Problem(503,BatchUnavailableCode,"The acknowledgement cannot be read now.");
			}
			if(CountBatchInProgress>0) {
				CountBatchInProgress--;
				return FakeApiServer.Problem(409,"idempotency_in_progress","The same request is still running.");
			}
			if(CountBatchBusy>0) {
				CountBatchBusy--;
				return FakeApiServer.Problem(409,"record_busy","Another batch with these numbers is being taken in.");
			}
			if(IsBatchNumberInUse) {
				return FakeApiServer.Problem(409,"batch_number_in_use","Another batch has these numbers.");
			}
			string idempotencyKey=recordedRequest.GetHeader("Idempotency-Key");
			if(CountBatchAnswersLost>0) {//LEGACY-SEND: the batch is taken, or was, and its answer does not come
				CountBatchAnswersLost--;
				if(!_dictBatchesByKey.ContainsKey(idempotencyKey)) {
					ListBatches.Add(recordedRequest.Body);
					_dictBatchesByKey[idempotencyKey]=Ack;
				}
				return FakeApiServer.Problem(504,"gateway_timeout","No answer from the server behind this one.");
			}
			if(idempotencyKey!="" && _dictBatchesByKey.TryGetValue(idempotencyKey,out string? ackReplayed)) {
				(int status,string body,string eTag,string contentType,bool isReplayed,bool isAbort) replay=X12(ackReplayed);
				return (replay.status,replay.body,replay.eTag,replay.contentType,true,false);
			}
			ListBatches.Add(recordedRequest.Body);
			_dictBatchesByKey[idempotencyKey]=Ack;
			return X12(Ack);
		}

		///<summary>An inquiry's answer: 202 (JSON, Location, Retry-After, Openpms-Inquiry) while pending, else 200 with the 271.</summary>
		private (int,string,string,string,bool,bool) AnswerInquiry(RecordedRequest recordedRequest,long inquiryNum) {
			string inquiryText=inquiryNum.ToString(CultureInfo.InvariantCulture);
			recordedRequest.DictHeadersAnswer["Location"]="/api/v1/clearinghouse/eligibility/"+inquiryText;
			if(!IsInquiryHeaderLeftOut) {
				recordedRequest.DictHeadersAnswer["Openpms-Inquiry"]=inquiryText;
			}
			if(DictInquiryPending[inquiryNum]>0) {
				recordedRequest.DictHeadersAnswer["Retry-After"]=RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
				return (202,"{\"InquiryNum\":"+inquiryText+",\"State\":\"Pending\"}","","application/json; charset=utf-8",false,false);
			}
			return X12(MakeInterchange("HB","271"));
		}

		private (int,string,string,string,bool,bool) X12(string x12) {
			if(IsNextAnswerNotX12) {
				IsNextAnswerNotX12=false;
				return (200,"This is not an interchange.","",MediaX12,false,false);
			}
			return (200,x12,"",MediaX12,false,false);
		}
	}
}

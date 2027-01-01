// SP-RECALL: the recalls area of the fake OpenPMS API (specification 192424f; OpenPMS-Dental-API-Service docs/recalls-area.md, section 5): the
// recall operations the program calls, with their ETags and If-Match, the RecallSync job's start and progress (a list of states the test sets),
// the recall types and triggers, and Database Maintenance's two repairs. It keeps no recall rule: a sync answers the patient's recalls as they are
// and records the request, which is what the program's routing needs. In memory, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed class FakeRecallsApi {
		private readonly object _lock=new object();
		private long _numLast=100;
		public Dictionary<long,Recall> DictRecalls { get; }=new Dictionary<long,Recall>();
		public Dictionary<long,int> DictRecallVersions { get; }=new Dictionary<long,int>();
		public Dictionary<long,RecallType> DictTypes { get; }=new Dictionary<long,RecallType>();
		public Dictionary<long,List<long>> DictTriggers { get; }=new Dictionary<long,List<long>>();
		///<summary>Every request: "METHOD path".</summary>
		public List<string> ListRequests { get; }=new List<string>();
		///<summary>Every body the program sent, by "METHOD path".</summary>
		public List<Tuple<string,string>> ListBodies { get; }=new List<Tuple<string,string>>();
		///<summary>What getRecallSynchProgress answers, one per read; the last one is kept.</summary>
		public Queue<RecallSynchProgress> QueueProgress { get; }=new Queue<RecallSynchProgress>();
		private RecallSynchProgress _recallSynchProgressLast=new RecallSynchProgress { State="None" };
		///<summary>synchAllRecalls answers 409 with this code ("run_in_progress", "job_disabled"); "" starts a run.</summary>
		public string CodeSynchAllRefused { get; set; }="";
		///<summary>Every request of the area answers this status and code, when set (a refusal the program must show).</summary>
		public int StatusRefuseAll { get; set; }
		public int RepairRecallsFound { get; set; }=3;
		public int RepairTypesMissing { get; set; }=2;
		public int RepairTriggersFound { get; set; }=4;

		public static SystemPart MakePart(bool isRecallsAreaListed=true) {
			SystemPart systemPart=new SystemPart { Name="schedule",Enabled=true };
			List<string> listOperations=ApiRouting.GetOperationIds(ApiArea.Recalls).Where(x => x!="getSettingValues" && x!="updateSettingValues").ToList();
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=ApiRecalls.ResourcePath,Since="1.0",
				Operations=listOperations.Where(x => !IsTypeOperation(x)).ToList(),
				Features=isRecallsAreaListed ? new List<string> { ApiRecalls.FeatureRecallsArea } : null });
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/recalltypes",Since="1.0",
				Operations=listOperations.Where(IsTypeOperation).ToList() });
			return systemPart;
		}

		private static bool IsTypeOperation(string operationId) {
			return (operationId.Contains("RecallType") && operationId!="switchRecallType") || operationId.StartsWith("repair",StringComparison.Ordinal);
		}

		public long NextNum() {
			lock(_lock) {
				return ++_numLast;
			}
		}

		public Recall AddRecall(long patNum,long recallTypeNum,DateOnly? dateDue=null) {
			lock(_lock) {
				Recall recall=new Recall { RecallNum=NextNum(),PatNum=patNum,RecallTypeNum=recallTypeNum,DateDue=dateDue,DateDueCalc=dateDue,
					RecallInterval=new RecallRecallInterval { Years=0,Months=6,Weeks=0,Days=0 },Note="",Priority="Normal",TimePatternOverride="",
					IsDisabled=false,DisableUntilBalance=0m,RecallStatus=null };
				DictRecalls[recall.RecallNum!.Value]=recall;
				DictRecallVersions[recall.RecallNum.Value]=1;
				return recall;
			}
		}

		public void ChangeElsewhere(long recallNum) {
			lock(_lock) {
				DictRecallVersions[recallNum]++;
			}
		}

		private static string ETag(int version) {
			return "\"r"+version.ToString(CultureInfo.InvariantCulture)+"\"";
		}

		public FakeAnswer Answer(string method,string path,string body,string ifMatch) {
			string[] arrayParts=path.Trim('/').Split('/');//recalls, 4, Status
			string resource=arrayParts[0];
			long num=arrayParts.Length>1 && long.TryParse(arrayParts[1],NumberStyles.None,CultureInfo.InvariantCulture,out long value) ? value : 0;
			string action=arrayParts.Length>1 && num==0 ? arrayParts[1] : (arrayParts.Length>2 ? arrayParts[2] : "");
			lock(_lock) {
				ListRequests.Add(method+" "+path);
				if(body!="") {
					ListBodies.Add(Tuple.Create(method+" "+path,body));
				}
				if(StatusRefuseAll!=0) {
					return Problem(StatusRefuseAll,"refused","The recall was refused.");
				}
				if(resource=="recalls") {
					return AnswerRecalls(method,num,action,body,ifMatch);
				}
				if(resource=="recalltypes") {
					return AnswerTypes(method,num,action,body,ifMatch);
				}
			}
			return Problem(404,"not_found","No such recalls path.");
		}

		private FakeAnswer AnswerRecalls(string method,long num,string action,string body,string ifMatch) {
			switch(action) {
				case "Synch":
					return Json(200,ListFor(JsonSerializer.Deserialize<SynchRecallsRequest>(body,ApiJson.Options)!.PatNum),"");
				case "SynchScheduled":
					return Json(200,ListFor(JsonSerializer.Deserialize<SynchRecallsScheduledRequest>(body,ApiJson.Options)!.PatNum),"");
				case "PatientStatus":
					return Json(200,ListFor(JsonSerializer.Deserialize<ApplyPatientStatusToRecallsRequest>(body,ApiJson.Options)!.PatNum),"");
				case "SynchAll":
					if(method=="GET") {
						if(QueueProgress.Count>0) {
							_recallSynchProgressLast=QueueProgress.Dequeue();
						}
						return Json(200,_recallSynchProgressLast,"");
					}
					if(CodeSynchAllRefused!="") {
						return Problem(409,CodeSynchAllRefused,CodeSynchAllRefused=="job_disabled" ? "The job is off." : "A run is in progress.");
					}
					_recallSynchProgressLast=new RecallSynchProgress { State="Queued",JobNum=9,RunNum=NextNum() };
					return Json(200,_recallSynchProgressLast,"");
				case "SetStatus":
					SetRecallStatusesRequest setRecallStatusesRequest=JsonSerializer.Deserialize<SetRecallStatusesRequest>(body,ApiJson.Options)!;
					RecallStatusResult recallStatusResult=new RecallStatusResult();
					foreach(long recallNum in setRecallStatusesRequest.RecallNums) {
						if(!DictRecalls.TryGetValue(recallNum,out Recall? recallSet)) {
							recallStatusResult.NotSet.Add(new RecallStatusResultNotSetItem { RecallNum=recallNum,Reason="not_found" });
							continue;
						}
						recallSet.RecallStatus=setRecallStatusesRequest.RecallStatus;
						DictRecallVersions[recallNum]++;
						recallStatusResult.Set.Add(recallNum);
					}
					return Json(200,recallStatusResult,"");
				case "Status":
				case "SwitchType":
					if(!DictRecalls.TryGetValue(num,out Recall? recallActed)) {
						return Problem(404,"not_found","No such recall.");
					}
					if(action=="Status") {
						recallActed.RecallStatus=JsonSerializer.Deserialize<SetRecallStatusRequest>(body,ApiJson.Options)!.RecallStatus;
					}
					else {
						recallActed.RecallTypeNum=JsonSerializer.Deserialize<SwitchRecallTypeRequest>(body,ApiJson.Options)!.RecallTypeNum;
					}
					DictRecallVersions[num]++;
					return Json(200,recallActed,ETag(DictRecallVersions[num]));
			}
			if(num==0 && method=="POST") {
				RecallCreate recallCreate=JsonSerializer.Deserialize<RecallCreate>(body,ApiJson.Options)!;
				Recall recall=JsonSerializer.Deserialize<Recall>(body,ApiJson.Options)!;
				recall.RecallNum=NextNum();
				recall.RecallInterval??=new RecallRecallInterval { Years=0,Months=6,Weeks=0,Days=0 };
				recall.PatNum=recallCreate.PatNum;
				DictRecalls[recall.RecallNum.Value]=recall;
				DictRecallVersions[recall.RecallNum.Value]=1;
				return Json(201,recall,ETag(1));
			}
			if(!DictRecalls.TryGetValue(num,out Recall? recallStored)) {
				return Problem(404,"not_found","No such recall.");
			}
			switch(method) {
				case "GET":
					return Json(200,recallStored,ETag(DictRecallVersions[num]));
				case "PUT":
					if(ifMatch!=ETag(DictRecallVersions[num])) {
						return Problem(412,"precondition_failed","The recall changed.");
					}
					System.Text.Json.Nodes.JsonObject jsonObjectNew=JsonSerializer.SerializeToNode(recallStored,ApiJson.Options)!.AsObject();//only the fields sent change
					foreach(KeyValuePair<string,System.Text.Json.Nodes.JsonNode?> keyValuePair in System.Text.Json.Nodes.JsonNode.Parse(body)!.AsObject()) {
						jsonObjectNew[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
					Recall recallNew=jsonObjectNew.Deserialize<Recall>(ApiJson.Options)!;
					recallNew.RecallNum=num;
					recallNew.PatNum=recallStored.PatNum;
					DictRecalls[num]=recallNew;
					DictRecallVersions[num]++;
					return Json(200,recallNew,ETag(DictRecallVersions[num]));
				case "DELETE":
					if(ifMatch!=ETag(DictRecallVersions[num])) {
						return Problem(412,"precondition_failed","The recall changed.");
					}
					DictRecalls.Remove(num);
					return new FakeAnswer { Status=204,Body="" };
			}
			return Problem(405,"method_not_allowed","Not allowed.");
		}

		private FakeAnswer AnswerTypes(string method,long num,string action,string body,string ifMatch) {
			switch(action) {
				case "RepairMissing": {
					bool isFix=JsonSerializer.Deserialize<RepairRecallsWithMissingTypeRequest>(body,ApiJson.Options)!.Mode=="Fix";
					return Json(200,new RepairRecallsWithMissingTypeResponse { RecallsFound=RepairRecallsFound,RecallTypesAdded=isFix ? RepairTypesMissing : 0 },"");
				}
				case "RepairTriggers": {
					bool isFix=JsonSerializer.Deserialize<RepairRecallTriggersWithBadCodeRequest>(body,ApiJson.Options)!.Mode=="Fix";
					return Json(200,new RepairRecallTriggersWithBadCodeResponse { TriggersFound=RepairTriggersFound,TriggersDeleted=isFix ? RepairTriggersFound : 0 },"");
				}
				case "Triggers": {
					List<long> listCodeNums=JsonSerializer.Deserialize<SetRecallTypeTriggersRequest>(body,ApiJson.Options)!.CodeNums.ToList();
					DictTriggers[num]=listCodeNums;
					RecallTriggerList recallTriggerList=new RecallTriggerList();
					foreach(long codeNum in listCodeNums) {
						recallTriggerList.Items.Add(new RecallTrigger { RecallTriggerNum=NextNum(),RecallTypeNum=num,CodeNum=codeNum });
					}
					return Json(200,recallTriggerList,"");
				}
				case "ApplyInterval":
					return Json(200,new ApplyRecallTypeIntervalResponse { RecallsChanged=DictRecalls.Values.Count(x => x.RecallTypeNum==num) },"");
				case "DeleteRecalls": {
					if(DictTriggers.TryGetValue(num,out List<long>? listTriggers) && listTriggers.Count>0) {
						return Problem(409,"recall_type_has_triggers","The recall type has triggers.");
					}
					List<long> listRecallNums=DictRecalls.Values.Where(x => x.RecallTypeNum==num).Select(x => x.RecallNum!.Value).ToList();
					listRecallNums.ForEach(x => DictRecalls.Remove(x));
					return Json(200,new DeleteRecallTypeRecallsResponse { RecallsDeleted=listRecallNums.Count },"");
				}
			}
			if(num==0 && method=="POST") {
				RecallType recallType=JsonSerializer.Deserialize<RecallType>(body,ApiJson.Options)!;
				recallType.RecallTypeNum=NextNum();
				DictTypes[recallType.RecallTypeNum.Value]=recallType;
				return Json(201,recallType,ETag(1));
			}
			if(!DictTypes.TryGetValue(num,out RecallType? recallTypeStored)) {
				return Problem(404,"not_found","No such recall type.");
			}
			if(method=="GET") {
				return Json(200,recallTypeStored,ETag(1));
			}
			if(method=="PUT") {
				if(ifMatch!=ETag(1)) {
					return Problem(412,"precondition_failed","The recall type changed.");
				}
				System.Text.Json.Nodes.JsonObject jsonObjectNew=JsonSerializer.SerializeToNode(recallTypeStored,ApiJson.Options)!.AsObject();//only the fields sent change
				foreach(KeyValuePair<string,System.Text.Json.Nodes.JsonNode?> keyValuePair in System.Text.Json.Nodes.JsonNode.Parse(body)!.AsObject()) {
					jsonObjectNew[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				RecallType recallTypeNew=jsonObjectNew.Deserialize<RecallType>(ApiJson.Options)!;
				recallTypeNew.RecallTypeNum=num;
				DictTypes[num]=recallTypeNew;
				return Json(200,recallTypeNew,ETag(1));
			}
			return Problem(405,"method_not_allowed","Not allowed.");
		}

		private RecallList ListFor(long patNum) {
			RecallList recallList=new RecallList();
			recallList.Items.AddRange(DictRecalls.Values.Where(x => x.PatNum==patNum).OrderBy(x => x.RecallNum));
			return recallList;
		}

		private static FakeAnswer Json(int status,object value,string eTag) {
			string body=JsonSerializer.Serialize(value,value.GetType(),ApiJson.Options);
			if(value is RecallList || value is RecallTriggerList) {//a list envelope: Next is required, null on the last page
				System.Text.Json.Nodes.JsonObject jsonObject=System.Text.Json.Nodes.JsonNode.Parse(body)!.AsObject();
				jsonObject["Next"]=null;
				body=jsonObject.ToJsonString();
			}
			return new FakeAnswer { Status=status,Body=body,ETag=eTag };
		}

		private static FakeAnswer Problem(int status,string code,string title) {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-recalls-"+status,
				Detail="Synthetic detail that must never reach the log." };
			return new FakeAnswer { Status=status,Body=JsonSerializer.Serialize(problem,ApiJson.Options),ContentType="application/problem+json" };
		}
	}
}

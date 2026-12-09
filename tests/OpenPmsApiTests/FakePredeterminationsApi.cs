// PREDET-2: the fake API's predeterminations (the specification's listWorkflowPredeterminations and decideWorkflowPredeterminations): the states
// a test sets per procedure, a decision turning a procedure Waiting (yes) or Declined (no), 409 for a procedure in a sent preauthorization, 422 for
// one a test marks as not treatment planned, 403 for users without PredeterminationDecide, and a replayed answer for a repeated idempotency key.
// Listed in the capabilities while IsServed. In memory, synthetic data only. Served by FakeApiServer for /workflow/predeterminations when a test
// gives the server one (FakeApiServer.Predeterminations).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	public sealed class FakePredeterminationsApi {
		private readonly object _lock=new object();
		private readonly Dictionary<string,string> _dictReplays=new Dictionary<string,string>(StringComparer.Ordinal);
		public List<WorkflowPredetermination> ListStates { get; }=new List<WorkflowPredetermination>();
		///<summary>Procedures that are not TP or TPi (a decision on them is refused, 422).</summary>
		public HashSet<long> ProcNumsNotPlanned { get; }=new HashSet<long>();
		public bool IsServed { get; set; }=true;
		///<summary>Users the API refuses a decision to (403): they lack PredeterminationDecide.</summary>
		public HashSet<long> UsersWithoutPermission { get; }=new HashSet<long>();
		///<summary>Every request's "METHOD pathAndQuery Idempotency-Key".</summary>
		public List<string> ListCalls { get; }=new List<string>();
		public List<string> ListBodies { get; }=new List<string>();
		///<summary>The API writes every required field, null ones too (the program's options leave nulls out).</summary>
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=JsonIgnoreCondition.Never };
		public DateTimeOffset DateTimeNow { get; set; }=new DateTimeOffset(2026,12,6,10,0,0,TimeSpan.FromHours(-8));

		public void AddToCapabilities(SystemCapabilities systemCapabilities) {
			if(!IsServed) {
				return;
			}
			SystemPart systemPart=new SystemPart { Name="predeterminations",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/workflow/predeterminations",Since="1.0",Operations=PredetClient.OperationIds.ToList() });
			systemCapabilities.Parts.Add(systemPart);
		}

		public WorkflowPredetermination Set(long patNum,long procNum,string state,Action<WorkflowPredetermination>? actionMore=null) {
			lock(_lock) {
				ListStates.RemoveAll(x => x.ProcNum==procNum);
				WorkflowPredetermination workflowPredetermination=new WorkflowPredetermination { PatNum=patNum,ProcNum=procNum,State=state };
				actionMore?.Invoke(workflowPredetermination);
				ListStates.Add(workflowPredetermination);
				return workflowPredetermination;
			}
		}

		private static (int,string,string,string,bool,bool) Json(WorkflowPredeterminationList workflowPredeterminationList) {
			return (200,JsonSerializer.Serialize(workflowPredeterminationList,_jsonSerializerOptions),"","application/json; charset=utf-8",false,false);
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path,long userNum) {
			string query=recordedRequest.PathAndQuery.Contains('?') ? recordedRequest.PathAndQuery.Substring(recordedRequest.PathAndQuery.IndexOf('?')+1) : "";
			Dictionary<string,string> dictQuery=query.Split('&',StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=',2))
				.ToDictionary(x => x[0],x => x.Length>1 ? Uri.UnescapeDataString(x[1]) : "",StringComparer.Ordinal);
			string idempotencyKey=recordedRequest.GetHeader("Idempotency-Key");
			lock(_lock) {
				ListCalls.Add(method+" "+recordedRequest.PathAndQuery+" "+idempotencyKey);
				if(!IsServed) {
					return FakeApiServer.Problem(404,"not_found","No such path.");
				}
				if(method=="GET" && path=="/workflow/predeterminations") {
					if(!dictQuery.TryGetValue("PatNum",out string? textPatNum)) {
						return FakeApiServer.Problem(400,"validation_failed","PatNum is required.");
					}
					long patNum=long.Parse(textPatNum,CultureInfo.InvariantCulture);
					WorkflowPredeterminationList workflowPredeterminationList=new WorkflowPredeterminationList { ServerDateTime=DateTimeNow };
					workflowPredeterminationList.Items.AddRange(ListStates.Where(x => x.PatNum==patNum).OrderBy(x => x.ProcNum));
					return Json(workflowPredeterminationList);
				}
				if(method=="POST" && path=="/workflow/predeterminations/Decide") {
					ListBodies.Add(recordedRequest.Body);
					if(UsersWithoutPermission.Contains(userNum)) {
						return FakeApiServer.Problem(403,"forbidden","Not authorized for PredeterminationDecide.");
					}
					if(idempotencyKey!="" && _dictReplays.TryGetValue(idempotencyKey,out string? replay)) {
						return (200,replay,"","application/json; charset=utf-8",false,false);
					}
					WorkflowPredeterminationDecide workflowPredeterminationDecide=JsonSerializer.Deserialize<WorkflowPredeterminationDecide>(recordedRequest.Body,
						ApiJson.Options)!;
					foreach(long procNum in workflowPredeterminationDecide.ProcNums) {
						WorkflowPredetermination? workflowPredeterminationHeld=ListStates.FirstOrDefault(x => x.ProcNum==procNum);
						if(workflowPredeterminationHeld!=null && workflowPredeterminationHeld.State==PredetLogic.STATE_SENT) {
							return FakeApiServer.Problem(409,"predetermination_sent","Procedure "+procNum.ToString(CultureInfo.InvariantCulture)
								+" is in a sent preauthorization.");
						}
						if(ProcNumsNotPlanned.Contains(procNum)) {
							return FakeApiServer.Problem(422,"not_treatment_planned","Procedure "+procNum.ToString(CultureInfo.InvariantCulture)
								+" is not treatment planned.");
						}
					}
					WorkflowPredeterminationList workflowPredeterminationList=new WorkflowPredeterminationList { ServerDateTime=DateTimeNow };
					foreach(long procNum in workflowPredeterminationDecide.ProcNums) {
						WorkflowPredetermination workflowPredetermination=new WorkflowPredetermination {
							PatNum=workflowPredeterminationDecide.PatNum,ProcNum=procNum,Decision=workflowPredeterminationDecide.Decision,DecidedByUserNum=userNum,
							DateTDecided=DateTimeNow,
							State=workflowPredeterminationDecide.Decision==PredetLogic.DECISION_YES ? PredetLogic.STATE_WAITING : PredetLogic.STATE_DECLINED };
						ListStates.RemoveAll(x => x.ProcNum==procNum);
						ListStates.Add(workflowPredetermination);
						workflowPredeterminationList.Items.Add(workflowPredetermination);
					}
					(int,string,string,string,bool,bool) answer=Json(workflowPredeterminationList);
					if(idempotencyKey!="") {
						_dictReplays[idempotencyKey]=answer.Item2;
					}
					return answer;
				}
			}
			return FakeApiServer.Problem(404,"not_found","No such path.");
		}
	}
}

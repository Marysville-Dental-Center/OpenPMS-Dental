// PREDET-2: the fake API's predeterminations (the specification's listWorkflowPredeterminations and decideWorkflowPredeterminations): the states
// a test sets per procedure, a decision turning a procedure Waiting (yes) or Declined (no), 409 for a procedure in a sent preauthorization, 422 for
// one a test marks as not treatment planned, 403 for users without PredeterminationDecide, and a replayed answer for a repeated idempotency key;
// PREDET-4: reportWorkflowPredeterminationNotSent (one alert per patient and plan, 404, 409, 422) while IsReportServed. F7 (specification 0c97d67):
// a procedure a test marks as held only by declined treatment options is decided as DeclinedOption, and its report is 409 declined_option.
// PREDET-CATCHUP (specification f29ce4c): listDueWorkflowPredeterminations while IsDueServed: the Waiting procedures still planned (not in
// ProcNumsNotPlanned) of patients whose every recorded decision is earlier than DecidedBefore (with an offset, else 400), by PatNum then ProcNum, paged by Offset and Limit, 403 for users in UsersWithoutListPermission. Listed in the capabilities while IsServed. In memory, synthetic data only. Served by FakeApiServer for /workflow/predeterminations when a test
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
		///<summary>PREDET-4: whether reportWorkflowPredeterminationNotSent is served (listed in the capabilities and answered).</summary>
		public bool IsReportServed { get; set; }=true;
		///<summary>PREDET-SERVER: the feature SentByServer: the server makes and sends what is ticked. A test changes it while a session is open.</summary>
		public bool IsSentByServer { get; set; }
		///<summary>What the lists say beside their items while IsSentByServer.</summary>
		public string ServerSending { get; set; }=PredetServerSending.On;
		///<summary>F7: procedures only treatment options the patient declined hold (DeclinedOption): a decision is kept and answered DeclinedOption; a
		///report naming one is 409 declined_option.</summary>
		public HashSet<long> ProcNumsDeclinedOnly { get; }=new HashSet<long>();
		///<summary>Procedures the API does not know (a report naming one is refused, 404).</summary>
		public HashSet<long> ProcNumsUnknown { get; }=new HashSet<long>();
		///<summary>The alerts the reports raised, in order.</summary>
		public List<WorkflowAlert> ListAlerts { get; }=new List<WorkflowAlert>();
		///<summary>Users the API refuses a decision to (403): they lack PredeterminationDecide.</summary>
		public HashSet<long> UsersWithoutPermission { get; }=new HashSet<long>();
		///<summary>PREDET-CATCHUP: whether listDueWorkflowPredeterminations is served (listed in the capabilities and answered).</summary>
		public bool IsDueServed { get; set; }=true;
		///<summary>PREDET-CATCHUP: users the API refuses the lists to (403): they lack TPModule and AppointmentsModule.</summary>
		public HashSet<long> UsersWithoutListPermission { get; }=new HashSet<long>();
		///<summary>Procedures whose preauthorization was reported as MayHaveBeenSent: the list of what is due leaves them out, their state stays Waiting.</summary>
		public HashSet<long> ProcNumsMayHaveBeenSent { get; }=new HashSet<long>();
		///<summary>Something that happens right after the list of what is due was made.</summary>
		public Action? ActionAfterDue { get; set; }
		///<summary>PREDET-CATCHUP: the DecidedBefore of each listDueWorkflowPredeterminations request, in order.</summary>
		public List<DateTimeOffset> ListDecidedBefore { get; }=new List<DateTimeOffset>();
		///<summary>The row of the catch-up's lease (forksetting, PredetCatchUpLease), which takeWorkflowPredeterminationCatchUp and its release write in the service's form;
		///null for no row. CatchUpNow: the database server's clock, UTC.</summary>
		public string? CatchUpRow { get; set; }
		public DateTimeOffset CatchUpNow { get; set; }=new DateTimeOffset(2026,12,13,18,0,0,TimeSpan.Zero);
		///<summary>Every request's "METHOD pathAndQuery Idempotency-Key".</summary>
		public List<string> ListCalls { get; }=new List<string>();
		public List<string> ListBodies { get; }=new List<string>();
		///<summary>False: a server from before specification 764aa6e, which answers 400 for MayHaveBeenSent.</summary>
		public bool IsMayHaveBeenSentKnown { get; set; }=true;
		///<summary>The API writes every required field, null ones too (the program's options leave nulls out).</summary>
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=JsonIgnoreCondition.Never };
		public DateTimeOffset DateTimeNow { get; set; }=new DateTimeOffset(2026,12,6,10,0,0,TimeSpan.FromHours(-8));

		public void AddToCapabilities(SystemCapabilities systemCapabilities) {
			if(!IsServed) {
				return;
			}
			SystemPart systemPart=new SystemPart { Name="predeterminations",Enabled=true };
			List<string> listOperationIds=PredetClient.OperationIds.ToList();
			if(IsReportServed) {
				listOperationIds.Add(ApiOperations.ReportWorkflowPredeterminationNotSent.OperationId);
			}
			if(IsDueServed) {
				listOperationIds.Add(ApiOperations.ListDueWorkflowPredeterminations.OperationId);
			}
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/workflow/predeterminations",Since="1.0",Operations=listOperationIds,
				Features=IsSentByServer ? new List<string> { "SentByServer" } : null });
			systemCapabilities.Parts.Add(systemPart);
		}

		///<summary>PREDET-4: the API's report of a predetermination not sent, as the specification says: 404 for a procedure the test marks unknown, 422
		///for one not treatment planned or a plan missing without NoInsurance, 409 for one not decided yes or already sent or answered; else one open
		///alert per patient and plan (code predetermination_not_sent.PatNum.PlanNum), a repeat counted on it, a repeated key answered once.</summary>
		private (int,string,string,string,bool,bool) AnswerReport(RecordedRequest recordedRequest,string idempotencyKey) {
			ListBodies.Add(recordedRequest.Body);
			if(idempotencyKey!="" && _dictReplays.TryGetValue(idempotencyKey,out string? replay)) {
				return (200,replay,"","application/json; charset=utf-8",false,false);
			}
			WorkflowPredeterminationNotSent workflowPredeterminationNotSent=JsonSerializer.Deserialize<WorkflowPredeterminationNotSent>(recordedRequest.Body,
				ApiJson.Options)!;
			if(!IsMayHaveBeenSentKnown && workflowPredeterminationNotSent.Reason==PredetReasons.MAY_HAVE_BEEN_SENT) {
				return FakeApiServer.Problem(400,"validation_failed","Reason is not one of the list.");
			}
			if(!PredetReasons.IsReportable(workflowPredeterminationNotSent.Reason)) {
				return FakeApiServer.Problem(422,"validation_failed","Reason is not one of the list.");
			}
			if(workflowPredeterminationNotSent.PlanNum==null && workflowPredeterminationNotSent.Reason!=PredetReasons.NO_INSURANCE) {
				return FakeApiServer.Problem(422,"plan_required","PlanNum is required with this reason.");
			}
			foreach(long procNum in workflowPredeterminationNotSent.ProcNums) {
				if(ProcNumsUnknown.Contains(procNum)) {
					return FakeApiServer.Problem(404,"not_found","No such procedure.");
				}
				if(ProcNumsNotPlanned.Contains(procNum)) {
					return FakeApiServer.Problem(422,"not_treatment_planned","Procedure "+procNum.ToString(CultureInfo.InvariantCulture)+" is not treatment planned.");
				}
				WorkflowPredetermination? workflowPredetermination=ListStates.FirstOrDefault(x => x.ProcNum==procNum);
				if(ProcNumsDeclinedOnly.Contains(procNum) && workflowPredetermination?.State!=PredetLogic.STATE_SENT
					&& workflowPredetermination?.State!=PredetLogic.STATE_ANSWERED && workflowPredetermination?.State!=PredetLogic.STATE_LAPSED)
				{
					return FakeApiServer.Problem(409,PredetClient.CODE_DECLINED_OPTION,"Procedure "+procNum.ToString(CultureInfo.InvariantCulture)
						+" is held only by treatment options the patient declined.");
				}
				if(workflowPredetermination==null || workflowPredetermination.Decision!=PredetLogic.DECISION_YES) {
					return FakeApiServer.Problem(409,"not_decided_yes","Procedure "+procNum.ToString(CultureInfo.InvariantCulture)+" is not decided yes.");
				}
				if(workflowPredetermination.State==PredetLogic.STATE_SENT || workflowPredetermination.State==PredetLogic.STATE_ANSWERED) {
					return FakeApiServer.Problem(409,"predetermination_sent","Procedure "+procNum.ToString(CultureInfo.InvariantCulture)+" was sent.");
				}
			}
			string code="predetermination_not_sent."+workflowPredeterminationNotSent.PatNum.ToString(CultureInfo.InvariantCulture)+"."
				+(workflowPredeterminationNotSent.PlanNum??0).ToString(CultureInfo.InvariantCulture);
			WorkflowAlert? workflowAlert=ListAlerts.FirstOrDefault(x => x.Code==code && x.State!="Resolved");
			if(workflowAlert==null) {
				workflowAlert=new WorkflowAlert { AlertNum=ListAlerts.Count+1,Kind="PredeterminationNotSent",Severity="Warning",State="Open",
					Title="A predetermination was not sent",Code=code,Occurrences=1,DateTimeRaised=DateTimeNow,DateTimeLastOccurred=DateTimeNow };
				ListAlerts.Add(workflowAlert);
			}
			else {
				workflowAlert.Occurrences++;
				workflowAlert.State="Open";
			}
			workflowAlert.Detail=workflowPredeterminationNotSent.Reason;
			(int,string,string,string,bool,bool) answer=(200,JsonSerializer.Serialize(workflowAlert,_jsonSerializerOptions),"","application/json; charset=utf-8",
				false,false);
			if(idempotencyKey!="") {
				_dictReplays[idempotencyKey]=answer.Item2;
			}
			return answer;
		}

		///<summary>PREDET-CATCHUP: listDueWorkflowPredeterminations as the specification says: a procedure Waiting (decided yes) of a patient whose every
		///decision (yes or no, any procedure) is earlier than DecidedBefore, by PatNum then ProcNum, a page of Limit (at most 1000) from Offset, Next set
		///while more follow; 400 without DecidedBefore, 403 for a user without the list permission.</summary>
		private (int,string,string,string,bool,bool) AnswerDue(Dictionary<string,string> dictQuery,long userNum) {
			if(UsersWithoutListPermission.Contains(userNum)) {
				return FakeApiServer.Problem(403,"forbidden","Not authorized for TPModule or AppointmentsModule.");
			}
			if(!dictQuery.TryGetValue("DecidedBefore",out string? textDecidedBefore)
				|| !DateTimeOffset.TryParse(textDecidedBefore,CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTimeOffset dateTimeDecidedBefore))
			{
				return FakeApiServer.Problem(400,"validation_failed","DecidedBefore is required.");
			}
			if(!textDecidedBefore.EndsWith("Z",StringComparison.Ordinal)) {
				return FakeApiServer.Problem(400,"validation_failed","DecidedBefore is sent in UTC.");
			}
			ListDecidedBefore.Add(dateTimeDecidedBefore);
			int offset=dictQuery.TryGetValue("Offset",out string? textOffset) ? int.Parse(textOffset,CultureInfo.InvariantCulture) : 0;
			int limit=dictQuery.TryGetValue("Limit",out string? textLimit) ? int.Parse(textLimit,CultureInfo.InvariantCulture) : 100;
			if(limit<1 || limit>1000 || offset<0) {
				return FakeApiServer.Problem(400,"validation_failed","Limit is 1 to 1000.");
			}
			HashSet<long> hashSetPatNumsChanged=ListStates.Where(x => x.Decision!=null && (x.DateTDecided==null || x.DateTDecided>=dateTimeDecidedBefore))
				.Select(x => x.PatNum).ToHashSet();
			List<WorkflowPredeterminationDue> listDue=ListStates
				.Where(x => x.State==PredetLogic.STATE_WAITING && x.Decision==PredetLogic.DECISION_YES && x.DateTDecided!=null
					&& !hashSetPatNumsChanged.Contains(x.PatNum) && !ProcNumsNotPlanned.Contains(x.ProcNum)
					&& !ProcNumsMayHaveBeenSent.Contains(x.ProcNum))
				.OrderBy(x => x.PatNum).ThenBy(x => x.ProcNum)
				.Select(x => new WorkflowPredeterminationDue { PatNum=x.PatNum,ProcNum=x.ProcNum,DateTDecided=x.DateTDecided!.Value }).ToList();
			ActionAfterDue?.Invoke();
			WorkflowPredeterminationDueList workflowPredeterminationDueList=new WorkflowPredeterminationDueList { ServerDateTime=DateTimeNow };
			workflowPredeterminationDueList.Items.AddRange(listDue.Skip(offset).Take(limit));
			if(offset+limit<listDue.Count) {
				workflowPredeterminationDueList.Next="/workflow/predeterminations/Due?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture);
			}
			return (200,JsonSerializer.Serialize(workflowPredeterminationDueList,_jsonSerializerOptions),"","application/json; charset=utf-8",false,false);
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

		private (int,string,string,string,bool,bool) Json(WorkflowPredeterminationList workflowPredeterminationList) {
			System.Text.Json.Nodes.JsonObject jsonObject=(System.Text.Json.Nodes.JsonObject)JsonSerializer.SerializeToNode(workflowPredeterminationList,_jsonSerializerOptions)!;
			if(IsSentByServer) {
				jsonObject["ServerSending"]=ServerSending;
			}
			return (200,jsonObject.ToJsonString(),"","application/json; charset=utf-8",false,false);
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
				if(method=="GET" && path=="/workflow/predeterminations/Due" && IsDueServed) {
					return AnswerDue(dictQuery,userNum);
				}
				if(method=="POST" && (path=="/workflow/predeterminations/TakeCatchUp" || path=="/workflow/predeterminations/ReleaseCatchUp")) {
					if(UsersWithoutListPermission.Contains(userNum)) {
						return FakeApiServer.Problem(403,"forbidden","Not authorized for TPModule or AppointmentsModule.");
					}
					string owner=JsonSerializer.Deserialize<WorkflowPredeterminationCatchUpOwner>(recordedRequest.Body,ApiJson.Options)!.Owner;
					string[] arrayRow=(CatchUpRow??"").Split('|');
					bool isRead=DateTimeOffset.TryParse(arrayRow.Last(),CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTimeOffset dateTimeExpires);
					if(path.EndsWith("ReleaseCatchUp",StringComparison.Ordinal)) {
						if(isRead && arrayRow[0]==owner) {
							CatchUpRow="";
						}
						return (204,"","","",false,false);
					}
					bool isTaken=!isRead || dateTimeExpires<=CatchUpNow || arrayRow[0]==owner;
					DateTimeOffset dateTimeUntil=CatchUpNow.AddMinutes(10);
					if(isTaken) {
						CatchUpRow=owner+"|"+dateTimeUntil.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'0Z'",CultureInfo.InvariantCulture);
					}
					return (200,JsonSerializer.Serialize(new WorkflowPredeterminationCatchUp { IsTaken=isTaken,DateTExpires=isTaken ? dateTimeUntil : (DateTimeOffset?)null },
						ApiJson.Options),"","application/json; charset=utf-8",false,false);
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
							State=ProcNumsDeclinedOnly.Contains(procNum) ? PredetLogic.STATE_DECLINED_OPTION
								: workflowPredeterminationDecide.Decision==PredetLogic.DECISION_YES ? PredetLogic.STATE_WAITING : PredetLogic.STATE_DECLINED };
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
				if(method=="POST" && path=="/workflow/predeterminations/ReportNotSent" && IsReportServed) {
					return AnswerReport(recordedRequest,idempotencyKey);
				}
			}
			return FakeApiServer.Problem(404,"not_found","No such path.");
		}
	}
}

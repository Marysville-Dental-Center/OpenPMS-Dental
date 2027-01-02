// PREDET-2 (docs/specs/predetermination-decision.md, sections 2 and 5): the predetermination operations of the OpenPMS API for one signed-in
// session: each procedure's state (listWorkflowPredeterminations) and the provider's decisions (decideWorkflowPredeterminations, permission
// PredeterminationDecide), and the PredeterminationFollowUp job's settings (WorkflowPredeterminationSettings, through listWorkflowJobs, getWorkflowJob
// and updateWorkflowJob with If-Match) for Setup > Family / Insurance > Predeterminations; PREDET-4: the report of a predetermination the program
// could not make or send (reportWorkflowPredeterminationNotSent); PREDET-CATCHUP: the procedures due across patients for the catch-up at sign-in
// (listDueWorkflowPredeterminations, docs/specs/catch-up-program.md, section 4). Synchronous: the windows call it on a background thread.
// The log gets operation names, numbers and status codes, never patient data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>A patient's states as read for the module, or why they are not shown.</summary>
	public sealed class PredetRead {
		public long PatNum { get; set; }
		public List<WorkflowPredetermination> Items { get; set; }=new List<WorkflowPredetermination>();
		///<summary>Why the states are not shown ("" when they are), in staff words.</summary>
		public string NotShownMessage { get; set; }="";
		///<summary>PREDET-SERVER: the practice's server makes and sends what is ticked, and the program does nothing of it (PredetClient.IsSentByServer), as the server said with the states.</summary>
		public bool IsSentByServer { get; set; }
		///<summary>How its sending is: one of PredetServerSending; null when it does not send.</summary>
		public string? ServerSending { get; set; }

		public bool IsShown {
			get {
				return NotShownMessage=="";
			}
		}

		///<summary>The patient's procedures that only treatment options it declined hold, with the latest of those declines (design section 8;
		///TreatPlanDeclines.GetDeclinedOnlyForPat, read from the database with the states). Empty when not read.</summary>
		public Dictionary<long,DateTime> DeclinedOnly { get; set; }=new Dictionary<long,DateTime>();

		///<summary>The procedure's state as the API keeps it (Items), with design section 8's rule applied (PredetLogic.ApplyDeclinedOnly): a
		///procedure only declined options hold is DeclinedOption unless its predetermination went out before. Null when there is neither.</summary>
		public WorkflowPredetermination? Find(long procNum) {
			return PredetLogic.ApplyDeclinedOnly(Items.FirstOrDefault(x => x.ProcNum==procNum),PatNum,procNum,DeclinedOnly.ContainsKey(procNum));
		}

		///<summary>The latest decline of the options that hold the procedure when only declined options hold it (design section 8), else null.</summary>
		public DateTime? GetDateDeclinedOnly(long procNum) {
			return DeclinedOnly.TryGetValue(procNum,out DateTime dateDeclined) ? dateDeclined : (DateTime?)null;
		}
	}

	///<summary>PREDET-SERVER: how the server's own sending of the ticked predeterminations is (ServerSending). Another value, of a later server, counts as On.</summary>
	public static class PredetServerSending {
		public const string On="On";
		///<summary>A person has paused the job: nobody sends.</summary>
		public const string Paused="Paused";
		///<summary>Its runs fail, or it has no user to act as. Staff have an alert; some may still go.</summary>
		public const string Failing="Failing";
	}

	///<summary>The PredeterminationFollowUp job's settings as the setup window edits them (WorkflowPredeterminationSettings), with the
	///specification's defaults for a value the job leaves out.</summary>
	public sealed class PredetFollowUpSettings {
		public const decimal TOLERANCE_DEFAULT=300;
		public const int DAYS_BEFORE_DEFAULT=2;
		public const int DAYS_TO_ANSWER_DEFAULT=7;
		public const int ANSWERS_MEASURED_DEFAULT=20;
		public const int ANSWERS_NEEDED_DEFAULT=5;
		public decimal PortionRiseTolerance { get; set; }=TOLERANCE_DEFAULT;
		public int DaysBeforeAppointment { get; set; }=DAYS_BEFORE_DEFAULT;
		public int DefaultDaysToAnswer { get; set; }=DAYS_TO_ANSWER_DEFAULT;
		public int AnswersMeasured { get; set; }=ANSWERS_MEASURED_DEFAULT;
		public int AnswersNeeded { get; set; }=ANSWERS_NEEDED_DEFAULT;
		///<summary>The task list the job files its tasks to; 0 for the front desk's (the patient settings' registration list).</summary>
		public long TaskListNum { get; set; }
		///<summary>The tasks' priority (a definition), or 0 for none; kept as read, the window does not edit it.</summary>
		public long PriorityDefNum { get; set; }

		///<summary>Reads the job's Settings object; a value missing or of the wrong type keeps the default.</summary>
		public static PredetFollowUpSettings FromJson(JsonElement jsonElement) {
			PredetFollowUpSettings settings=new PredetFollowUpSettings();
			if(jsonElement.ValueKind!=JsonValueKind.Object) {
				return settings;
			}
			if(jsonElement.TryGetProperty("PortionRiseTolerance",out JsonElement jsonTolerance) && jsonTolerance.ValueKind==JsonValueKind.Number
				&& jsonTolerance.TryGetDecimal(out decimal tolerance))
			{
				settings.PortionRiseTolerance=tolerance;
			}
			settings.DaysBeforeAppointment=GetInt(jsonElement,"DaysBeforeAppointment",DAYS_BEFORE_DEFAULT);
			settings.DefaultDaysToAnswer=GetInt(jsonElement,"DefaultDaysToAnswer",DAYS_TO_ANSWER_DEFAULT);
			settings.AnswersMeasured=GetInt(jsonElement,"AnswersMeasured",ANSWERS_MEASURED_DEFAULT);
			settings.AnswersNeeded=GetInt(jsonElement,"AnswersNeeded",ANSWERS_NEEDED_DEFAULT);
			if(jsonElement.TryGetProperty("Task",out JsonElement jsonTask) && jsonTask.ValueKind==JsonValueKind.Object) {
				if(jsonTask.TryGetProperty("TaskListNum",out JsonElement jsonList) && jsonList.ValueKind==JsonValueKind.Number) {
					settings.TaskListNum=jsonList.GetInt64();
				}
				if(jsonTask.TryGetProperty("PriorityDefNum",out JsonElement jsonPriority) && jsonPriority.ValueKind==JsonValueKind.Number) {
					settings.PriorityDefNum=jsonPriority.GetInt64();
				}
			}
			return settings;
		}

		private static int GetInt(JsonElement jsonElement,string name,int valueDefault) {
			if(jsonElement.TryGetProperty(name,out JsonElement jsonValue) && jsonValue.ValueKind==JsonValueKind.Number && jsonValue.TryGetInt32(out int value)) {
				return value;
			}
			return valueDefault;
		}

		///<summary>The job's Settings object with these values: the values read (jsonElementRead) kept, each of this window's replaced, so a setting
		///this version does not know is sent back as it was.</summary>
		public JsonObject ToJson(JsonElement jsonElementRead) {
			JsonObject jsonObject=jsonElementRead.ValueKind==JsonValueKind.Object ? JsonNode.Parse(jsonElementRead.GetRawText())!.AsObject() : new JsonObject();
			jsonObject["PortionRiseTolerance"]=PortionRiseTolerance;
			jsonObject["DaysBeforeAppointment"]=DaysBeforeAppointment;
			jsonObject["DefaultDaysToAnswer"]=DefaultDaysToAnswer;
			jsonObject["AnswersMeasured"]=AnswersMeasured;
			jsonObject["AnswersNeeded"]=AnswersNeeded;
			if(TaskListNum<=0) {
				jsonObject["Task"]=null;
			}
			else {
				JsonObject jsonObjectTask=new JsonObject { ["TaskListNum"]=TaskListNum };
				jsonObjectTask["PriorityDefNum"]=PriorityDefNum>0 ? JsonValue.Create(PriorityDefNum) : null;
				jsonObject["Task"]=jsonObjectTask;
			}
			return jsonObject;
		}

		///<summary>Each value against the specification's bounds, in the window's words; empty when all are in bounds.</summary>
		public List<string> Check() {
			List<string> listProblems=new List<string>();
			if(PortionRiseTolerance<0 || PortionRiseTolerance>1000000) {
				listProblems.Add("The tolerance is an amount of 0 or more.");
			}
			if(DaysBeforeAppointment<0 || DaysBeforeAppointment>30) {
				listProblems.Add("The working days before the appointment are 0 to 30.");
			}
			if(DefaultDaysToAnswer<1 || DefaultDaysToAnswer>90) {
				listProblems.Add("The days a payer takes until it has answered enough are 1 to 90.");
			}
			if(AnswersMeasured<1 || AnswersMeasured>200) {
				listProblems.Add("The answers measured are 1 to 200.");
			}
			if(AnswersNeeded<1 || AnswersNeeded>200) {
				listProblems.Add("The answers a payer needs are 1 to 200.");
			}
			return listProblems;
		}
	}

	///<summary>The follow-up job as read for the setup window, or why its settings are not shown.</summary>
	public sealed class PredetFollowUpRead {
		public long JobNum { get; set; }
		public string ETag { get; set; }="";
		public JsonElement SettingsRead { get; set; }
		public PredetFollowUpSettings Settings { get; set; }=new PredetFollowUpSettings();
		public string NotShownMessage { get; set; }="";

		public bool IsShown {
			get {
				return NotShownMessage=="";
			}
		}
	}

	public sealed class PredetClient {
		public const string JOB_TYPE="PredeterminationFollowUp";
		///<summary>PREDET-SERVER: the event of a procedure's predetermination that was decided, sent, answered or lapsed.</summary>
		public const string EventUpdated="workflow.predetermination.updated";
		private const string PATH="/workflow/predeterminations";
		private const string FEATURE_SENT_BY_SERVER="SentByServer";
		///<summary>The two operations the column needs: the server must list both for it to show states.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=Array.AsReadOnly(new[] { ApiOperations.ListWorkflowPredeterminations.OperationId,
			ApiOperations.DecideWorkflowPredeterminations.OperationId });
		private readonly Func<ApiSession> _funcSession;
		private readonly Func<SystemCapabilities?> _funcCapabilities;

		///<summary>funcSession: ApiConnection.GetSession in the program. funcCapabilities: what the server serves (ApiConnection.GetCapabilities, read
		///when the session opened), null when not known: then the operations are tried. address: the API's, for messages.</summary>
		public PredetClient(Func<ApiSession> funcSession,Func<SystemCapabilities?> funcCapabilities,string address) {
			_funcSession=funcSession;
			_funcCapabilities=funcCapabilities;
			Address=address;
		}

		public string Address { get; }

		#region Who makes and sends them
		///<summary>PREDET-SERVER (docs/specs/predetermination-decision.md, section 9): whether the server makes and sends what is ticked. Then the program makes, sends and reports nothing by itself. The feature
		///is not there on a server that can't, and where the program sends the claims (Legacy Open Dental claims): then the program does it. It stays while somebody has paused the server's job: then nobody sends. False for
		///capabilities that are not known.</summary>
		public static bool IsSentByServer(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,PATH,FEATURE_SENT_BY_SERVER);
		}

		///<summary>The same, asked of the server now: it can change while the program is open, which keeps what it read at its sign-in. Throws ApiException: nobody knows then, and nothing may be made.</summary>
		public bool AskIsSentByServer() {
			return IsSentByServer(_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value);
		}
		#endregion Who makes and sends them

		#region Messages
		public static string GetNotAnsweringMessage(string address) {
			return "The OpenPMS API at "+address+" is not answering, so the predeterminations cannot be shown or decided. The rest of the module works.";
		}

		public static string GetNotServedMessage(string address) {
			return "The OpenPMS API at "+address+" does not offer the predeterminations this version of Open PMS shows.";
		}

		///<summary>"" when the capabilities list both operations (or are not known), else why not.</summary>
		public static string GetNotServedMessage(SystemCapabilities? systemCapabilities,string address) {
			if(systemCapabilities==null) {
				return "";
			}
			if(!ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) || !ApiRouting.IsServed(systemCapabilities,OperationIds)) {
				return GetNotServedMessage(address);
			}
			return "";
		}

		///<summary>A failed read, in staff words: the API not answering, not set up on this computer, or its own message.</summary>
		public static string GetReadFailureMessage(ApiException ex,string address) {
			if(ex is ApiUnavailableException) {
				return ex.GetNoAnswerText(GetNotAnsweringMessage(address));
			}
			if(ex is ApiForbiddenException) {
				return "You may not see predeterminations: that needs the Treatment Plan module permission.";
			}
			if(ex.Status==404) {
				return GetNotServedMessage(address);
			}
			return "The predeterminations could not be read: "+ex.Message;
		}

		///<summary>A refused or failed decision, in staff words (403 the permission, 409 a predetermination already sent, 422 the API's words).</summary>
		public static string GetDecideFailureMessage(ApiException ex,string address) {
			if(ex is ApiUnavailableException) {
				return ex.GetNoAnswerText("The OpenPMS API at "+address+" is not answering, so the decision was not saved. Try again when it is back.");
			}
			if(ex is ApiForbiddenException) {
				return "The decision was not saved: deciding predeterminations needs the Predetermination Decision permission (Setup > Users and Security > Security).";
			}
			if(ex.IsMaybeSaved) {
				return ex.Message;
			}
			if(ex.Status==409 && !ex.IsRecordBusy) {
				return "The decision was not saved: a predetermination already sent is not changed here. Right-click it and choose Withdraw to have it "
					+"withdrawn with the payer.";
			}
			if(ex.Status==422) {
				return "The decision was not saved: "+ex.Message;
			}
			return "The decision was not saved: "+ex.Message;
		}
		#endregion Messages

		#region States and decisions
		///<summary>The module's read: the patient's states, or why they are not shown. Never throws for the API's failures.</summary>
		public PredetRead Read(long patNum) {
			PredetRead predetRead=new PredetRead { PatNum=patNum,IsSentByServer=IsSentByServer(_funcCapabilities()) };
			string message=GetNotServedMessage(_funcCapabilities(),Address);
			if(message!="") {
				predetRead.NotShownMessage=message;
				return predetRead;
			}
			try {
				WorkflowPredeterminationList workflowPredeterminationList=ListWithServer(patNum);
				predetRead.Items=workflowPredeterminationList.Items;
				predetRead.ServerSending=workflowPredeterminationList.ServerSending;
				predetRead.IsSentByServer=predetRead.ServerSending!=null;//what the sign-in knew may be hours old
			}
			catch(ApiException ex) {
				ApiLog.Write("PREDET: the predeterminations could not be read: "+ex.ToLogLine());
				predetRead.NotShownMessage=GetReadFailureMessage(ex,Address);
				return predetRead;
			}
			return predetRead;
		}

		///<summary>The patient's states (listWorkflowPredeterminations). Throws ApiException.</summary>
		public List<WorkflowPredetermination> List(long patNum) {
			return ListWithServer(patNum).Items;
		}

		///<summary>The same, with how the server's own sending is (ServerSending).</summary>
		public WorkflowPredeterminationList ListWithServer(long patNum) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
				new KeyValuePair<string,string>("PatNum",patNum.ToString(CultureInfo.InvariantCulture)),
			};
			WorkflowPredeterminationList workflowPredeterminationList=_funcSession().Send<WorkflowPredeterminationList>(
				new ApiCall(ApiOperations.ListWorkflowPredeterminations) { Query=listQuery }).Value!;
			workflowPredeterminationList.Items=workflowPredeterminationList.Items.Where(x => x!=null && x.PatNum==patNum).GroupBy(x => x.ProcNum).Select(x => x.First()).ToList();
			return workflowPredeterminationList;
		}

		///<summary>Records a decision for the procedures (decideWorkflowPredeterminations) and returns their new states. idempotencyKey: one per click,
		///so a retry replays the first answer. Throws ApiException (403, 409, 422, the API not answering).</summary>
		public List<WorkflowPredetermination> Decide(long patNum,List<long> listProcNums,string decision,string idempotencyKey) {
			return DecideWithServer(patNum,listProcNums,decision,idempotencyKey).Items;
		}

		///<summary>The same, with how the server's own sending is (ServerSending).</summary>
		public WorkflowPredeterminationList DecideWithServer(long patNum,List<long> listProcNums,string decision,string idempotencyKey) {
			WorkflowPredeterminationDecide workflowPredeterminationDecide=new WorkflowPredeterminationDecide {
				PatNum=patNum,ProcNums=listProcNums.Distinct().ToList(),Decision=decision };
			WorkflowPredeterminationList workflowPredeterminationList=_funcSession().Send<WorkflowPredeterminationList>(
				new ApiCall(ApiOperations.DecideWorkflowPredeterminations) { Body=workflowPredeterminationDecide,IdempotencyKey=idempotencyKey }).Value!;
			ApiLog.Write("PREDET: "+listProcNums.Count.ToString(CultureInfo.InvariantCulture)+" procedure(s) decided "+decision+".");
			workflowPredeterminationList.Items=workflowPredeterminationList.Items.Where(x => x!=null).ToList();
			return workflowPredeterminationList;
		}

		///<summary>A key for one decision: the patient, the decision, the procedures and the moment, so a retry of the same click replays.</summary>
		public static string MakeIdempotencyKey(long patNum,List<long> listProcNums,string decision,DateTimeOffset dateTimeClick) {
			string procNums=string.Join(".",listProcNums.Distinct().OrderBy(x => x).Select(x => x.ToString(CultureInfo.InvariantCulture)));
			byte[] arrayHash=System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(procNums));
			return "opms-predet-p"+patNum.ToString(CultureInfo.InvariantCulture)+"-"+decision.ToLowerInvariant()+"-"
				+Convert.ToHexString(arrayHash,0,8).ToLowerInvariant()+"-"+dateTimeClick.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
		}
		#endregion States and decisions

		#region Reports of predeterminations not sent
		///<summary>The 409's code when a procedure of the report is one only declined treatment options hold (DeclinedOption, specification
		///0c97d67).</summary>
		public const string CODE_DECLINED_OPTION="declined_option";
		///<summary>The 409's code when a procedure of the report is in a preauthorization that is sent.</summary>
		public const string CODE_PREDETERMINATION_SENT="predetermination_sent";

		///<summary>True when the capabilities list reportWorkflowPredeterminationNotSent, or are not known (then it is tried). PREDET-4: the column
		///does not need it, so a server that serves the column but not yet the report still shows the column.</summary>
		public static bool IsReportServed(SystemCapabilities? systemCapabilities) {
			if(systemCapabilities==null) {
				return true;
			}
			return ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.ReportWorkflowPredeterminationNotSent.OperationId });
		}

		///<summary>Reports a predetermination the program could not make or send (reportWorkflowPredeterminationNotSent, PREDET-4): the API raises its
		///workflow alert, or counts the open one again. Never throws for the API's failures: each outcome is logged with numbers only, and the program
		///reports again on its next attempt (PredetPreAuths.Report).</summary>
		public PredetReportOutcome ReportNotSent(PredetNotSent predetNotSent,string idempotencyKey) {
			string logText=predetNotSent.GetLogText();
			if(!IsReportServed(_funcCapabilities())) {
				ApiLog.Write("PREDET: not sent ("+logText+"); the API does not serve the report yet, so it is reported again on the next attempt.");
				return PredetReportOutcome.NotServed;
			}
			try {
				WorkflowAlert? workflowAlert=_funcSession().Send<WorkflowAlert>(new ApiCall(ApiOperations.ReportWorkflowPredeterminationNotSent) {
					Body=predetNotSent.ToBody(),IdempotencyKey=idempotencyKey }).Value;
				ApiLog.Write("PREDET: not sent ("+logText+"); reported, workflow alert "
					+(workflowAlert?.AlertNum.ToString(CultureInfo.InvariantCulture)??"-")+".");
				return PredetReportOutcome.Reported;
			}
			catch(ApiUnavailableException ex) {
				ApiLog.Write("PREDET: not sent ("+logText+"); the API is not answering, so it is reported again on the next attempt: "+ex.ToLogLine());
				return PredetReportOutcome.NotAnswering;
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==CODE_PREDETERMINATION_SENT) {
				//PREDET-SERVER: the server, or another computer, has sent it meanwhile: there is nothing to report.
				ApiLog.Write("PREDET: not sent ("+logText+"); not reported: another has sent it meanwhile ("+ex.ToLogLine()+").");
				return PredetReportOutcome.SentMeanwhile;
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==CODE_DECLINED_OPTION) {
				//Design section 8: only declined options hold a procedure of it, so there is nothing to report; expected, not a failure.
				ApiLog.Write("PREDET: not sent ("+logText+"); not reported: only treatment options the patient declined hold a procedure of it ("
					+ex.ToLogLine()+").");
				return PredetReportOutcome.DeclinedOption;
			}
			catch(ApiException ex) when(ex.Status==400 && predetNotSent.Reason==PredetReasons.MAY_HAVE_BEEN_SENT) {
				//A server from before the reason. It is told SendFailed, so that there is an alert at all; the Treatment Plan's column and Send Claims say that it is in doubt.
				ApiLog.Write("PREDET: not sent ("+logText+"); the API does not know the reason, so it is reported as "+PredetReasons.SEND_FAILED+".");
				return ReportNotSent(new PredetNotSent { PatNum=predetNotSent.PatNum,PlanNum=predetNotSent.PlanNum,ProcNums=predetNotSent.ProcNums,Reason=PredetReasons.SEND_FAILED,
					ClaimNum=predetNotSent.ClaimNum,ClearinghouseNum=predetNotSent.ClearinghouseNum },idempotencyKey+"-sf");
			}
			catch(ApiException ex) when(ex.Status==403 || ex.Status==404 || (ex.Status==409 && !ex.IsRecordBusy) || ex.Status==422) {
				ApiLog.Write("PREDET: not sent ("+logText+"); the API refused the report: "+ex.ToLogLine());
				return PredetReportOutcome.Refused;
			}
			catch(ApiException ex) {
				ApiLog.Write("PREDET: not sent ("+logText+"); the report failed, so it is reported again on the next attempt: "+ex.ToLogLine());
				return PredetReportOutcome.Failed;
			}
		}

		///<summary>A key for one report of one attempt: the patient, the plan, the reason, the procedures and the attempt's moment, so a retried request
		///is answered once and the next attempt counts again.</summary>
		public static string MakeReportKey(PredetNotSent predetNotSent,DateTimeOffset dateTimeAttempt) {
			string procNums=string.Join(".",predetNotSent.ProcNums.Distinct().OrderBy(x => x).Select(x => x.ToString(CultureInfo.InvariantCulture)));
			byte[] arrayHash=System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(procNums));
			return "opms-predet-ns-p"+predetNotSent.PatNum.ToString(CultureInfo.InvariantCulture)+"-"+predetNotSent.PlanNum.ToString(CultureInfo.InvariantCulture)
				+"-"+predetNotSent.Reason.ToLowerInvariant()+"-"+Convert.ToHexString(arrayHash,0,8).ToLowerInvariant()+"-"
				+dateTimeAttempt.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
		}
		#endregion Reports of predeterminations not sent

		#region The catch-up at sign-in
		///<summary>PREDET-CATCHUP: the probe's DecidedBefore, a moment before any decision, so its answer lists nothing and gives the API's time.</summary>
		private static readonly DateTimeOffset _dateTimeProbe=new DateTimeOffset(2000,1,1,0,0,0,TimeSpan.Zero);

		///<summary>PREDET-CATCHUP: true only when the capabilities list listDueWorkflowPredeterminations; unknown capabilities count as not served (the
		///catch-up asks nothing then, and the per-patient catch-up remains).</summary>
		public static bool IsDueServed(SystemCapabilities? systemCapabilities) {
			if(systemCapabilities==null) {
				return false;
			}
			return ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.ListDueWorkflowPredeterminations.OperationId });
		}

		///<summary>DecidedBefore as the query sends it: UTC with its Z ("2026-12-13T09:00:00Z"), whole seconds, invariant digits; the API answers 400
		///to a time without an offset. Cut to the second, so the moment sent is never later than the API's time less the quiet time.</summary>
		public static string FormatDecidedBefore(DateTimeOffset dateTimeOffset) {
			return dateTimeOffset.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture);
		}

		///<summary>PREDET-CATCHUP (docs/specs/catch-up-program.md, section 4): every procedure whose deferred predetermination is due, across patients
		///(listDueWorkflowPredeterminations). Asks nothing unless the capabilities list it. The API's time comes from a first answer (a probe that lists
		///nothing); DecidedBefore is that ServerDateTime less quietMinutes; then every page is read, by Offset, before the caller runs any. Never throws
		///for the API's failures: 403, the API not answering and any other failure are logged with status and code and give the outcome.</summary>
		public PredetDueRead ReadDue(int quietMinutes) {
			PredetDueRead predetDueRead=new PredetDueRead();
			if(!IsDueServed(_funcCapabilities())) {
				predetDueRead.Outcome=PredetDueOutcome.NotServed;
				ApiLog.Write("PREDET: the catch-up at sign-in is skipped: the API does not list "+ApiOperations.ListDueWorkflowPredeterminations.OperationId+".");
				return predetDueRead;
			}
			try {
				WorkflowPredeterminationDueList workflowPredeterminationDueListProbe=SendDue(_dateTimeProbe,0,1);
				DateTimeOffset dateTimeDecidedBefore=PredetCatchUp.GetDecidedBefore(workflowPredeterminationDueListProbe.ServerDateTime,quietMinutes);
				predetDueRead.DecidedBefore=dateTimeDecidedBefore;
				HashSet<long> hashSetProcNums=new HashSet<long>();
				int offset=0;
				for(int page=0;;page++) {
					if(page>=PredetCatchUp.PAGES_MAX) {
						throw new ApiException(ApiOperations.ListDueWorkflowPredeterminations.OperationId,200,"invalid_answer","",
							"The OpenPMS API's list of due predeterminations did not end after "+PredetCatchUp.PAGES_MAX.ToString(CultureInfo.InvariantCulture)+" pages.");
					}
					WorkflowPredeterminationDueList workflowPredeterminationDueList=SendDue(dateTimeDecidedBefore,offset,PredetCatchUp.PAGE_SIZE);
					List<WorkflowPredeterminationDue> listPage=workflowPredeterminationDueList.Items??new List<WorkflowPredeterminationDue>();
					offset+=listPage.Count;
					predetDueRead.Items.AddRange(listPage.Where(x => x!=null && hashSetProcNums.Add(x.ProcNum)));
					if(workflowPredeterminationDueList.Next==null || listPage.Count==0) {
						break;
					}
				}
				predetDueRead.Outcome=PredetDueOutcome.Read;
			}
			catch(ApiForbiddenException ex) {
				//The user lacks the Treatment Plan and Appointments module permissions: the next sign-in by someone who has one runs them.
				ApiLog.Write("PREDET: the catch-up at sign-in is skipped for this user (no permission): "+ex.ToLogLine());
				predetDueRead.Outcome=PredetDueOutcome.Forbidden;
				predetDueRead.Items.Clear();
			}
			catch(ApiUnavailableException ex) {
				ApiLog.Write("PREDET: the catch-up at sign-in is skipped: the API is not answering: "+ex.ToLogLine());
				predetDueRead.Outcome=PredetDueOutcome.NotAnswering;
				predetDueRead.Items.Clear();
			}
			catch(ApiException ex) {
				ApiLog.Write("PREDET: the catch-up at sign-in could not read the due predeterminations: "+ex.ToLogLine());
				predetDueRead.Outcome=PredetDueOutcome.Failed;
				predetDueRead.Items.Clear();
			}
			return predetDueRead;
		}

		///<summary>DecidedBefore for one patient's run: later than any decision, as the run is made at once also right after one.</summary>
		private static readonly DateTimeOffset _dateTimeAnyDecision=new DateTimeOffset(2099,1,1,0,0,0,TimeSpan.Zero);

		///<summary>The patient's procedures the API lists as due (listDueWorkflowPredeterminations, whenever they were decided). It leaves out those whose preauthorization may
		///have been sent. Null when the API doesn't offer the list. Throws ApiException when it can't be read: nothing is sent then.</summary>
		public HashSet<long>? ListDueProcNums(long patNum) {
			if(!IsDueServed(_funcCapabilities())) {
				return null;
			}
			HashSet<long> hashSetProcNums=new HashSet<long>();
			int offset=0;
			for(int page=0;page<PredetCatchUp.PAGES_MAX;page++) {
				WorkflowPredeterminationDueList workflowPredeterminationDueList=SendDue(_dateTimeAnyDecision,offset,PredetCatchUp.PAGE_SIZE);
				List<WorkflowPredeterminationDue> listPage=workflowPredeterminationDueList.Items??new List<WorkflowPredeterminationDue>();
				offset+=listPage.Count;
				hashSetProcNums.UnionWith(listPage.Where(x => x.PatNum==patNum).Select(x => x.ProcNum));
				if(workflowPredeterminationDueList.Next==null || listPage.Count==0 || listPage[listPage.Count-1].PatNum>patNum) {//in the order of the patients
					return hashSetProcNums;
				}
			}
			throw new ApiException(ApiOperations.ListDueWorkflowPredeterminations.OperationId,200,"invalid_answer","",
				"The OpenPMS API's list of due predeterminations did not end after "+PredetCatchUp.PAGES_MAX.ToString(CultureInfo.InvariantCulture)+" pages.");
		}

		///<summary>What a patient's run starts from: the states, and the procedures it leaves alone because their preauthorization may have been sent
		///(PredetLogic.GetMayHaveGone). Something decided or sent between the two reads looks the same, so both are read again before any is named. Throws ApiException.</summary>
		public (List<WorkflowPredetermination> listStates,List<long> listProcNumsMayHaveGone) ReadToRun(long patNum) {
			List<WorkflowPredetermination> listStates=List(patNum);
			if(!listStates.Any(PredetLogic.IsToSend)) {
				return (listStates,new List<long>());
			}
			List<long> listProcNumsFirst=PredetLogic.GetMayHaveGone(listStates,ListDueProcNums(patNum));
			if(listProcNumsFirst.Count==0) {
				return (listStates,listProcNumsFirst);
			}
			HashSet<long>? hashSetDue=ListDueProcNums(patNum);
			listStates=List(patNum);
			List<long> listProcNumsSecond=PredetLogic.GetMayHaveGone(listStates,hashSetDue);
			//Decided between the last two reads: not to send yet either, and not named; the next run has it.
			listStates=listStates.FindAll(x => listProcNumsFirst.Contains(x.ProcNum) || !listProcNumsSecond.Contains(x.ProcNum));
			return (listStates,listProcNumsSecond.Intersect(listProcNumsFirst).ToList());
		}

		private WorkflowPredeterminationDueList SendDue(DateTimeOffset dateTimeDecidedBefore,int offset,int limit) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
				new KeyValuePair<string,string>("DecidedBefore",FormatDecidedBefore(dateTimeDecidedBefore)),
				new KeyValuePair<string,string>("Limit",limit.ToString(CultureInfo.InvariantCulture)),
			};
			if(offset>0) {
				listQuery.Add(new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)));
			}
			return _funcSession().Send<WorkflowPredeterminationDueList>(new ApiCall(ApiOperations.ListDueWorkflowPredeterminations) { Query=listQuery }).Value
				??throw new ApiException(ApiOperations.ListDueWorkflowPredeterminations.OperationId,200,"invalid_answer","","The OpenPMS API's answer had no list.");
		}
		#endregion The catch-up at sign-in

		#region The follow-up job's settings
		///<summary>The PredeterminationFollowUp job and its settings, with its ETag; or why they are not shown (the API not answering, Workflow Setup
		///missing, no such job). Never throws for the API's failures.</summary>
		public PredetFollowUpRead ReadFollowUp() {
			PredetFollowUpRead predetFollowUpRead=new PredetFollowUpRead();
			try {
				List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("JobType",JOB_TYPE) };
				WorkflowJobList workflowJobList=_funcSession().Send<WorkflowJobList>(new ApiCall(ApiOperations.ListWorkflowJobs) { Query=listQuery }).Value!;
				WorkflowJob? workflowJob=workflowJobList.Items.Where(x => x!=null && x.JobType==JOB_TYPE).OrderBy(x => x.JobNum).FirstOrDefault();
				if(workflowJob==null) {
					predetFollowUpRead.NotShownMessage="The OpenPMS API at "+Address+" has no predetermination follow-up job yet. It makes one when it starts.";
					return predetFollowUpRead;
				}
				ApiResponse<WorkflowJob> apiResponse=_funcSession().Send<WorkflowJob>(new ApiCall(ApiOperations.GetWorkflowJob) {
					PathValues=new Dictionary<string,long> { { "JobNum",workflowJob.JobNum } } });
				predetFollowUpRead.JobNum=workflowJob.JobNum;
				predetFollowUpRead.ETag=apiResponse.ETag;
				predetFollowUpRead.SettingsRead=apiResponse.Value!.Settings.Clone();
				predetFollowUpRead.Settings=PredetFollowUpSettings.FromJson(apiResponse.Value!.Settings);
			}
			catch(ApiException ex) {
				ApiLog.Write("PREDET: the follow-up job could not be read: "+ex.ToLogLine());
				if(ex is ApiUnavailableException) {
					predetFollowUpRead.NotShownMessage=ex.GetNoAnswerText("The OpenPMS API at "+Address+" is not answering, so its predetermination settings cannot be shown.");
				}
				else if(ex is ApiForbiddenException) {
					predetFollowUpRead.NotShownMessage="The API's predetermination settings need the Workflow Setup permission.";
				}
				else {
					predetFollowUpRead.NotShownMessage="The API's predetermination settings could not be read: "+ex.Message;
				}
			}
			return predetFollowUpRead;
		}

		///<summary>Saves the job's settings (updateWorkflowJob, Settings only, with If-Match). Throws ApiException; a 412 says the job changed
		///elsewhere.</summary>
		public PredetFollowUpRead SaveFollowUp(PredetFollowUpRead predetFollowUpRead,PredetFollowUpSettings predetFollowUpSettings) {
			JsonObject jsonObjectBody=new JsonObject { ["Settings"]=predetFollowUpSettings.ToJson(predetFollowUpRead.SettingsRead) };
			ApiResponse<WorkflowJob> apiResponse;
			try {
				apiResponse=_funcSession().Send<WorkflowJob>(new ApiCall(ApiOperations.UpdateWorkflowJob) {
					PathValues=new Dictionary<string,long> { { "JobNum",predetFollowUpRead.JobNum } },
					IfMatch=predetFollowUpRead.ETag,
					Body=jsonObjectBody,
				});
			}
			catch(ApiPreconditionFailedException ex) {
				throw ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,
					"The predetermination settings were changed on another computer. Close this window and open it again to see the change.");
			}
			ApiLog.Write("PREDET: the follow-up job's settings were saved (job "+predetFollowUpRead.JobNum.ToString(CultureInfo.InvariantCulture)+").");
			return new PredetFollowUpRead { JobNum=predetFollowUpRead.JobNum,ETag=apiResponse.ETag,SettingsRead=apiResponse.Value!.Settings.Clone(),
				Settings=PredetFollowUpSettings.FromJson(apiResponse.Value!.Settings) };
		}
		#endregion The follow-up job's settings
	}
}

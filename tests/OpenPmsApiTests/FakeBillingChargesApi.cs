// OS-BILLING: the fake API's billing runs (the specification's runRepeatingCharges, listDueRecurringCharges, runRecurringCharges,
// resolveRecurringChargeInDoubt, runFamilyBalancer, getBillingChargeRun and cancelWorkflowRun for those runs), a dynamic payment plan's charges
// (issueDynamicPayPlanCharges) and the card processors' credentials (setSystemProgramLinkCredentials, testSystemProgramLink). The features listed on
// /workflow/jobs are the test's; a run starts Queued and the test moves it (Advance, Finish); 409 run_in_progress for a second run of the same job,
// 409 not_in_doubt, 409 not_open_dynamic, 403 for users the test names, a replayed answer for a repeated idempotency key. In memory, synthetic data
// only. Served by FakeApiServer when a test gives the server one (FakeApiServer.Billing).
// PAYPLAN-PROJ: a plan's charges to come (listProjectedPayPlanCharges, 404 for a plan the test gave none), issueDynamicPayPlanCharges' 409 plan_busy,
// and resolveRecurringChargeInDoubt's 409 no_payment_type and card_busy.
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
	public sealed class FakeBillingChargesApi {
		private const string ContentTypeJson="application/json; charset=utf-8";
		private readonly object _lock=new object();
		private readonly Dictionary<string,string> _dictReplays=new Dictionary<string,string>(StringComparer.Ordinal);
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=JsonIgnoreCondition.Never };
		private long _runNumLast=500;
		///<summary>The features listed on /workflow/jobs (all of them unless a test takes some out).</summary>
		public HashSet<string> Features { get; }=new HashSet<string>(StringComparer.Ordinal) {
			BillingChargesClient.FeatureRepeatingCharges,BillingChargesClient.FeaturePayPlanCharges,BillingChargesClient.FeatureRecurringCharges,
			BillingChargesClient.FeatureFamilyBalancer,BillingChargesClient.FeatureEraPosting };
		///<summary>The Family Balancer looks at the amounts before it deletes transfers, and says how many (PreviewOnly). False: as server 1.0.0.</summary>
		public bool IsTransfersChecked { get; set; }=true;
		///<summary>Whether the last capabilities that any of these fakes told had the feature.</summary>
		public static bool IsTransfersCheckedListed { get; private set; }
		///<summary>What a PreviewOnly answers, as JSON.</summary>
		public string PreviewAnswer { get; set; }="{\"TransfersToDelete\":214,\"PaymentsKept\":3}";
		///<summary>Whether /programlinks' credentials and test are listed.</summary>
		public bool IsProgramLinksServed { get; set; }=true;
		public Dictionary<long,WorkflowBillingChargeRun> Runs { get; }=new Dictionary<long,WorkflowBillingChargeRun>();
		///<summary>The cards due listDueRecurringCharges answers (filtered by the query).</summary>
		public List<WorkflowRecurringChargeDue> ListDue { get; }=new List<WorkflowRecurringChargeDue>();
		///<summary>When set, listDueRecurringCharges answers this many cards a page, with a Next link carrying a cursor.</summary>
		public int? DuePageSize { get; set; }
		///<summary>The open dynamic payment plans (issueDynamicPayPlanCharges answers 409 not_open_dynamic for any other).</summary>
		public HashSet<long> PayPlanNumsOpenDynamic { get; }=new HashSet<long>();
		///<summary>Users the API refuses (403).</summary>
		public HashSet<long> UsersWithoutPermission { get; }=new HashSet<long>();
		///<summary>The credentials sent: program, clinic and the Values object as JSON.</summary>
		public List<(long programNum,long clinicNum,string valuesJson)> ListCredentialsSet { get; }=new List<(long,long,string)>();
		///<summary>Programs whose test the API does not offer (409 test_not_offered).</summary>
		public HashSet<long> ProgramNumsTestNotOffered { get; }=new HashSet<long>();
		public bool IsTestPassed { get; set; }=true;
		///<summary>Every request's "METHOD pathAndQuery Idempotency-Key".</summary>
		public List<string> ListCalls { get; }=new List<string>();
		public List<string> ListBodies { get; }=new List<string>();
		public int Total { get; set; }=3;
		///<summary>PAYPLAN-PROJ: the charges to come of each plan listProjectedPayPlanCharges answers for (404 for any other).</summary>
		public Dictionary<long,List<ApiPayPlanCharge>> ProjectedCharges { get; }=new Dictionary<long,List<ApiPayPlanCharge>>();
		///<summary>PAYPLAN-PROJ: whether /payplancharges lists listProjectedPayPlanCharges.</summary>
		public bool IsProjectionListed { get; set; }=true;
		///<summary>PAYPLAN-PROJ: a Next link the projection answers with (the operation is not paged: the client refuses it).</summary>
		public string? ProjectedNext { get; set; }
		///<summary>PAYPLAN-PROJ: plans another writer holds (issueDynamicPayPlanCharges answers 409 plan_busy).</summary>
		public HashSet<long> PayPlanNumsBusy { get; }=new HashSet<long>();
		///<summary>PAYPLAN-PROJ: when set, resolveRecurringChargeInDoubt answers 409 with this code and ResolveConflictTitle.</summary>
		public string? ResolveConflictCode { get; set; }
		public string ResolveConflictTitle { get; set; }="";

		public void AddToCapabilities(SystemCapabilities systemCapabilities) {
			SystemPart systemPart=new SystemPart { Name="billing",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=BillingChargesClient.ResourcePath,Since="1.0",Features=Features.ToList(),
				Operations=new List<string> { ApiOperations.RunRepeatingCharges.OperationId,ApiOperations.ListDueRecurringCharges.OperationId,
					ApiOperations.RunRecurringCharges.OperationId,ApiOperations.ResolveRecurringChargeInDoubt.OperationId,
					ApiOperations.RunFamilyBalancer.OperationId,ApiOperations.GetBillingChargeRun.OperationId,ApiOperations.CancelWorkflowRun.OperationId } });
			IsTransfersCheckedListed=IsTransfersChecked;
			if(IsTransfersChecked) {
				systemPart.Resources.Add(new SystemPartResourcesItem { Path=FamilyBalancerRuns.PathTransfers,Since="1.0",Features=new List<string> { FamilyBalancerRuns.FeatureTransfersChecked },
					Operations=new List<string>() });
			}
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/payplans",Since="1.0",
				Operations=new List<string> { ApiOperations.IssueDynamicPayPlanCharges.OperationId } });
			if(IsProjectionListed) {
				systemPart.Resources.Add(new SystemPartResourcesItem { Path="/payplancharges",Since="1.0",
					Operations=new List<string> { ApiOperations.ListProjectedPayPlanCharges.OperationId } });
			}
			if(IsProgramLinksServed) {
				systemPart.Resources.Add(new SystemPartResourcesItem { Path="/programlinks",Since="1.0",
					Operations=new List<string> { ApiOperations.SetSystemProgramLinkCredentials.OperationId,ApiOperations.TestSystemProgramLink.OperationId } });
			}
			systemCapabilities.Parts.Add(systemPart);
		}

		///<summary>Whether FakeApiServer should send the request here.</summary>
		public bool IsMine(string path) {
			if(path.StartsWith("/workflow/billingcharges",StringComparison.Ordinal) || path.StartsWith("/workflow/billingchargeruns/",StringComparison.Ordinal)
				|| path.StartsWith("/payplans/",StringComparison.Ordinal) || path.StartsWith("/payplancharges/",StringComparison.Ordinal)
				|| path.StartsWith("/programlinks/",StringComparison.Ordinal))
			{
				return true;
			}
			//cancelWorkflowRun for a billing run.
			string[] arrayParts=path.Split('/');
			if(arrayParts.Length==5 && arrayParts[1]=="workflow" && arrayParts[2]=="runs" && arrayParts[4]=="Cancel"
				&& long.TryParse(arrayParts[3],NumberStyles.None,CultureInfo.InvariantCulture,out long runNum))
			{
				lock(_lock) {
					return Runs.ContainsKey(runNum);
				}
			}
			return false;
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path,long userNum) {
			string idempotencyKey=recordedRequest.GetHeader("Idempotency-Key");
			lock(_lock) {
				ListCalls.Add(method+" "+recordedRequest.PathAndQuery+" "+idempotencyKey);
				if(method=="POST") {
					ListBodies.Add(recordedRequest.Body);
				}
				if(UsersWithoutPermission.Contains(userNum)) {
					return FakeApiServer.Problem(403,"forbidden","You do not have the permission.");
				}
				if(method=="POST" && idempotencyKey!="" && _dictReplays.TryGetValue(idempotencyKey,out string? replay)) {
					return (202,replay,"",ContentTypeJson,false,false);
				}
				(int,string,string,string,bool,bool) answer=AnswerNew(recordedRequest,method,path);
				if(method=="POST" && idempotencyKey!="" && answer.Item1<300) {
					_dictReplays[idempotencyKey]=answer.Item2;
				}
				return answer;
			}
		}

		private (int,string,string,string,bool,bool) AnswerNew(RecordedRequest recordedRequest,string method,string path) {
			string query=recordedRequest.PathAndQuery.Contains('?') ? recordedRequest.PathAndQuery.Substring(recordedRequest.PathAndQuery.IndexOf('?')+1) : "";
			if(method=="POST" && path=="/workflow/billingcharges/RepeatingCharges") {
				return StartRun("RepeatingCharges",null);
			}
			if(method=="POST" && path=="/workflow/billingcharges/RecurringCharges") {
				RunRecurringChargesRequest runRecurringChargesRequest=JsonSerializer.Deserialize<RunRecurringChargesRequest>(recordedRequest.Body,ApiJson.Options)!;
				if(runRecurringChargesRequest.CreditCardNums.Count==0) {
					return FakeApiServer.Problem(422,"validation_failed","CreditCardNums is empty.");
				}
				return StartRun("RecurringCharges",null,runRecurringChargesRequest.CreditCardNums.Count);
			}
			if(method=="POST" && path=="/workflow/billingcharges/FamilyBalancer" && recordedRequest.Body.Contains("\"PreviewOnly\":true",StringComparison.Ordinal)) {
				return (200,PreviewAnswer,"",ContentTypeJson,false,false);
			}
			if(method=="POST" && path=="/workflow/billingcharges/FamilyBalancer") {
				WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest=JsonSerializer.Deserialize<WorkflowFamilyBalancerRequest>(recordedRequest.Body,
					ApiJson.Options)!;
				return StartRun("FamilyBalancer",workflowFamilyBalancerRequest.Tool);
			}
			if(method=="GET" && path=="/workflow/billingcharges/DueRecurringCharges") {
				Dictionary<string,string> dictQuery=ParseQuery(query);
				bool isIncludeInactive=dictQuery.TryGetValue("IncludeInactive",out string? include) && include=="true";
				HashSet<long>? hashSetClinicNums=dictQuery.TryGetValue("ClinicNums",out string? clinics)
					? new HashSet<long>(clinics.Split(',').Select(x => long.Parse(x,CultureInfo.InvariantCulture))) : null;
				WorkflowRecurringChargeDueList workflowRecurringChargeDueList=new WorkflowRecurringChargeDueList { ServerDateTime=DateTimeOffset.UtcNow };
				List<WorkflowRecurringChargeDue> listMatching=ListDue.Where(x => (isIncludeInactive || (x.IsRecurringActive??true))
					&& (hashSetClinicNums==null || hashSetClinicNums.Contains(x.ClinicNum))).ToList();
				if(DuePageSize==null) {
					workflowRecurringChargeDueList.Items.AddRange(listMatching);
					return Json(200,workflowRecurringChargeDueList);
				}
				//Paged: a cursor the client must carry back from the Next link (it is not told the page size).
				int offset=dictQuery.TryGetValue("Cursor",out string? cursor) ? int.Parse(cursor.Substring(1),CultureInfo.InvariantCulture) : 0;
				workflowRecurringChargeDueList.Items.AddRange(listMatching.Skip(offset).Take(DuePageSize.Value));
				if(offset+DuePageSize.Value<listMatching.Count) {
					string queryNext=string.Join("&",dictQuery.Where(x => x.Key!="Cursor").Select(x => x.Key+"="+Uri.EscapeDataString(x.Value)));
					workflowRecurringChargeDueList.Next="/api/v1/workflow/billingcharges/DueRecurringCharges?"+(queryNext=="" ? "" : queryNext+"&")
						+"Cursor=c"+(offset+DuePageSize.Value).ToString(CultureInfo.InvariantCulture);
				}
				return Json(200,workflowRecurringChargeDueList);
			}
			if(method=="POST" && path.StartsWith("/workflow/billingcharges/recurringcharges/",StringComparison.Ordinal) && path.EndsWith("/Resolve",StringComparison.Ordinal)) {
				long recurringChargeNum=long.Parse(path.Split('/')[4],CultureInfo.InvariantCulture);
				if(ResolveConflictCode!=null) {
					return FakeApiServer.Problem(409,ResolveConflictCode,ResolveConflictTitle);
				}
				WorkflowRecurringChargeDue? workflowRecurringChargeDue=ListDue.FirstOrDefault(x => x.InDoubtRecurringChargeNum==recurringChargeNum);
				if(workflowRecurringChargeDue==null) {
					return FakeApiServer.Problem(409,BillingChargesClient.CodeNotInDoubt,"This recurring charge is not in doubt.");
				}
				ResolveRecurringChargeInDoubtRequest resolveRequest=JsonSerializer.Deserialize<ResolveRecurringChargeInDoubtRequest>(recordedRequest.Body,
					ApiJson.Options)!;
				if(resolveRequest.Outcome==BillingChargesClient.OutcomeCharged && string.IsNullOrWhiteSpace(resolveRequest.TransactionId)) {
					return FakeApiServer.Problem(422,"validation_failed","TransactionId is required.");
				}
				workflowRecurringChargeDue.InDoubtRecurringChargeNum=null;
				if(resolveRequest.Outcome==BillingChargesClient.OutcomeCharged) {
					ListDue.Remove(workflowRecurringChargeDue);
				}
				return Json(200,new WorkflowRecurringChargeAttempt { RecurringChargeNum=recurringChargeNum,CreditCardNum=workflowRecurringChargeDue.CreditCardNum,
					PatNum=workflowRecurringChargeDue.PatNum,ChargeStatus=resolveRequest.Outcome=="Charged" ? "ChargeSuccessful" : "ChargeFailed",
					Reference="RC"+recurringChargeNum.ToString(CultureInfo.InvariantCulture)+"-1" });
			}
			if(method=="GET" && path.StartsWith("/workflow/billingchargeruns/",StringComparison.Ordinal)) {
				long runNum=long.Parse(path.Substring("/workflow/billingchargeruns/".Length),CultureInfo.InvariantCulture);
				if(!Runs.TryGetValue(runNum,out WorkflowBillingChargeRun? workflowBillingChargeRun)) {
					return FakeApiServer.Problem(404,"not_found","No such run.");
				}
				return Json(200,workflowBillingChargeRun);
			}
			if(method=="POST" && path.StartsWith("/workflow/runs/",StringComparison.Ordinal) && path.EndsWith("/Cancel",StringComparison.Ordinal)) {
				long runNum=long.Parse(path.Split('/')[3],CultureInfo.InvariantCulture);
				WorkflowBillingChargeRun workflowBillingChargeRun=Runs[runNum];
				if(!BillingChargeRuns.IsEnded(workflowBillingChargeRun)) {
					workflowBillingChargeRun.State=BillingChargeRuns.StateCancelled;
					workflowBillingChargeRun.DateTimeEnd=DateTimeOffset.UtcNow;
				}
				return Json(200,new WorkflowRun { RunNum=runNum,JobNum=workflowBillingChargeRun.JobNum,JobType=workflowBillingChargeRun.JobType,
					State=workflowBillingChargeRun.State,Trigger="Manual" });
			}
			if(method=="POST" && path.StartsWith("/payplans/",StringComparison.Ordinal) && path.EndsWith("/IssueCharges",StringComparison.Ordinal)) {
				long payPlanNum=long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture);
				if(PayPlanNumsBusy.Contains(payPlanNum)) {
					return FakeApiServer.Problem(409,BillingChargesClient.CodePlanBusy,"The payment plan is being charged; try again later.");
				}
				if(!PayPlanNumsOpenDynamic.Contains(payPlanNum)) {
					return FakeApiServer.Problem(409,BillingChargesClient.CodeNotOpenDynamic,"Not an open dynamic payment plan.");
				}
				return Json(200,new PayPlan { PayPlanNum=payPlanNum,IsDynamic=true,IsClosed=false });
			}
			if(method=="GET" && path=="/payplancharges/Projected") {
				Dictionary<string,string> dictQuery=ParseQuery(query);
				if(!dictQuery.TryGetValue("PayPlanNum",out string? payPlanNumText)
					|| !long.TryParse(payPlanNumText,NumberStyles.None,CultureInfo.InvariantCulture,out long payPlanNumProjected) || payPlanNumProjected<1)
				{
					return FakeApiServer.Problem(400,"validation_failed","PayPlanNum is missing or invalid.");
				}
				if(!ProjectedCharges.TryGetValue(payPlanNumProjected,out List<ApiPayPlanCharge>? listProjected)) {
					return FakeApiServer.Problem(404,"not_found","No such dynamic payment plan.");
				}
				PayPlanChargeList payPlanChargeList=new PayPlanChargeList { Next=ProjectedNext,ServerDateTime=DateTimeOffset.UtcNow };
				payPlanChargeList.Items.AddRange(listProjected);
				return Json(200,payPlanChargeList);
			}
			if(method=="POST" && path.StartsWith("/programlinks/",StringComparison.Ordinal) && path.EndsWith("/SetCredentials",StringComparison.Ordinal)) {
				long programNum=long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture);
				using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
				long clinicNum=jsonDocument.RootElement.GetProperty("ClinicNum").GetInt64();
				ListCredentialsSet.Add((programNum,clinicNum,jsonDocument.RootElement.GetProperty("Values").GetRawText()));
				return Json(200,new SystemProgramLink { ProgramNum=programNum,ProgName="PayConnect",Enabled=true,Usable=true });
			}
			if(method=="POST" && path.StartsWith("/programlinks/",StringComparison.Ordinal) && path.EndsWith("/Test",StringComparison.Ordinal)) {
				long programNum=long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture);
				if(ProgramNumsTestNotOffered.Contains(programNum)) {
					return FakeApiServer.Problem(409,BillingCredentials.CodeTestNotOffered,"The program has no test for this program link.");
				}
				using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
				return Json(200,new SystemProgramLinkTest { ProgramNum=programNum,ClinicNum=jsonDocument.RootElement.GetProperty("ClinicNum").GetInt64(),
					Passed=IsTestPassed,Message=IsTestPassed ? "Connected." : "The processor refused the key.",DateTimeTested=DateTimeOffset.UtcNow,
					UsedStoredCredentials=!jsonDocument.RootElement.TryGetProperty("Values",out _) });
			}
			return FakeApiServer.Problem(404,"not_found","No such path.");
		}

		private (int,string,string,string,bool,bool) StartRun(string jobType,string? tool,int? total=null) {
			if(Runs.Values.Any(x => x.JobType==jobType && !BillingChargeRuns.IsEnded(x))) {
				return FakeApiServer.Problem(409,BillingChargesClient.CodeRunInProgress,"A run of this job is already waiting or running.");
			}
			_runNumLast++;
			WorkflowBillingChargeRun workflowBillingChargeRun=new WorkflowBillingChargeRun { RunNum=_runNumLast,JobNum=10,JobType=jobType,
				State=BillingChargeRuns.StateQueued,Total=total??Total,Done=0,Tool=tool,Trigger="Manual",Waiting="Aging" };
			Runs[_runNumLast]=workflowBillingChargeRun;
			return Json(202,workflowBillingChargeRun);
		}

		///<summary>Moves a run on: Running with done of its units, actionMore setting the counts.</summary>
		public void Advance(long runNum,int done,Action<WorkflowBillingChargeRun>? actionMore=null) {
			lock(_lock) {
				WorkflowBillingChargeRun workflowBillingChargeRun=Runs[runNum];
				workflowBillingChargeRun.State=BillingChargeRuns.StateRunning;
				workflowBillingChargeRun.Waiting=null;
				workflowBillingChargeRun.Done=done;
				actionMore?.Invoke(workflowBillingChargeRun);
			}
		}

		///<summary>Ends a run in state (Succeeded by default), every unit done.</summary>
		public void Finish(long runNum,string state=BillingChargeRuns.StateSucceeded,Action<WorkflowBillingChargeRun>? actionMore=null) {
			lock(_lock) {
				WorkflowBillingChargeRun workflowBillingChargeRun=Runs[runNum];
				workflowBillingChargeRun.State=state;
				workflowBillingChargeRun.Waiting=null;
				workflowBillingChargeRun.Done=workflowBillingChargeRun.Total;
				workflowBillingChargeRun.DateTimeEnd=DateTimeOffset.UtcNow;
				actionMore?.Invoke(workflowBillingChargeRun);
			}
		}

		public int CountCalls(string methodAndPathStart) {
			lock(_lock) {
				return ListCalls.Count(x => x.StartsWith(methodAndPathStart,StringComparison.Ordinal));
			}
		}

		private static Dictionary<string,string> ParseQuery(string query) {
			Dictionary<string,string> dictQuery=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(string pair in query.Split('&',StringSplitOptions.RemoveEmptyEntries)) {
				int indexEquals=pair.IndexOf('=');
				string name=indexEquals<0 ? pair : pair.Substring(0,indexEquals);
				string value=indexEquals<0 ? "" : Uri.UnescapeDataString(pair.Substring(indexEquals+1));
				dictQuery[Uri.UnescapeDataString(name)]=value;
			}
			return dictQuery;
		}

		private static (int,string,string,string,bool,bool) Json(int status,object value) {
			return (status,JsonSerializer.Serialize(value,value.GetType(),_jsonSerializerOptions),"",ContentTypeJson,false,false);
		}
	}
}

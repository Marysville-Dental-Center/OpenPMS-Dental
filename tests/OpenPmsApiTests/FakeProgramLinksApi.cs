// OS-VENDOR: the fake API's program links (the specification's /programlinks, /carecredit, /paysimple and /transworld operations, b14c88d): each
// link's credential states (write-only: a value sent is recorded, never answered back), a connection test the test passes or fails, CareCredit's
// pages and responses, PaySimple's ACH checks (a run in FakeWorkflowApi) and webhooks, and Transworld's placements and status updates. The
// features listed on /programlinks are the ones in Features; a refusal a test sets is answered as the API's problem. In memory, synthetic data
// only. Served by FakeApiServer when a test gives the server one (FakeApiServer.ProgramLinks).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ProgramLinks;

namespace OpenPmsApi.Tests {
	public sealed class FakeProgramLinksApi {
		private readonly object _lock=new object();
		private long _careCreditWebResponseNumLast=500;
		private long _runNumLast=900;
		///<summary>The features listed on /programlinks (all five the program uses unless a test removes one).</summary>
		public HashSet<string> Features { get; }=new HashSet<string>(StringComparer.Ordinal) { "Podium","CareCredit","PaySimple","PaySimpleAchStatus",
			"Transworld","TransworldSync" };
		///<summary>The features listed on /carecredit/pages: none, as an API before them.</summary>
		public HashSet<string> FeaturesCareCreditPages { get; }=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The links, by ProgramNum.</summary>
		public Dictionary<long,SystemProgramLink> DictLinks { get; }=new Dictionary<long,SystemProgramLink>();
		///<summary>Every credential value sent: (ProgramNum, ClinicNum, Name, Value or null to clear). The API keeps them; it never answers them back.
		///</summary>
		public List<Tuple<long,long,string,string?>> ListCredentialsSent { get; }=new List<Tuple<long,long,string,string?>>();
		///<summary>The connection test's answer; its message when it fails.</summary>
		public bool IsTestPassed { get; set; }=true;
		public string TestMessage { get; set; }="";
		///<summary>A failed test's FailureCode (spec bb690c5): null answers none, as a service that does not know it.</summary>
		public string? TestFailureCode { get; set; }
		///<summary>Each test's request: (ProgramNum, ClinicNum, the names of the values it was given to test instead of the stored ones).</summary>
		public List<Tuple<long,long,List<string>>> ListTests { get; }=new List<Tuple<long,long,List<string>>>();
		///<summary>When set, every CareCredit, PaySimple and Transworld action answers this problem (status, code, title).</summary>
		public Tuple<int,string,string>? Refusal { get; set; }
		public List<SystemCareCreditPageRequest> ListPageRequests { get; }=new List<SystemCareCreditPageRequest>();
		public Dictionary<long,SystemCareCreditResponse> DictResponses { get; }=new Dictionary<long,SystemCareCreditResponse>();
		///<summary>Each pullback: (CareCreditWebResponseNum, ApplyResults).</summary>
		public List<Tuple<long,bool?>> ListPullbacks { get; }=new List<Tuple<long,bool?>>();
		///<summary>The status a pullback finds (Completed by default), with this payment note and merchant fee for a purchase.</summary>
		public string PullbackStatus { get; set; }="Completed";
		public List<SystemPaySimpleWebhook> ListWebhooks { get; }=new List<SystemPaySimpleWebhook>();
		public List<Tuple<long,string>> ListWebhooksDeleted { get; }=new List<Tuple<long,string>>();
		///<summary>A payment's ACH check answer, by PayNum.</summary>
		public Dictionary<long,SystemPaySimpleAchCheck> DictAchChecks { get; }=new Dictionary<long,SystemPaySimpleAchCheck>();
		///<summary>Where checkPaySimpleAchPayments puts its run (the server's workflow part), and the summary the run ends with.</summary>
		public FakeWorkflowApi? Workflow { get; set; }
		public string AchSummary { get; set; }="Checked 3 ACH payments: 1 settled, 1 returned, 1 unchanged.";
		public List<SystemTransworldPlacementRequest> ListPlacements { get; }=new List<SystemTransworldPlacementRequest>();
		///<summary>The accounts whose latest message is a placement of today or of a file nobody knows the end of: the send asks about them.</summary>
		public List<ProblemAccountsItem> ListSentBefore { get; }=new List<ProblemAccountsItem>();
		///<summary>What still follows of a message that was sent, by PatNum.</summary>
		public Dictionary<long,string> DictNotes { get; }=new Dictionary<long,string>();
		public List<SystemTransworldStatusRequest> ListStatusUpdates { get; }=new List<SystemTransworldStatusRequest>();
		///<summary>The guarantors Transworld does not take, with the reason.</summary>
		public Dictionary<long,string> DictPatNumsRefused { get; }=new Dictionary<long,string>();
		///<summary>Every request's "METHOD path".</summary>
		public List<string> ListCalls { get; }=new List<string>();

		public void AddToCapabilities(SystemCapabilities systemCapabilities) {
			SystemPart systemPart=new SystemPart { Name="programlinks",Enabled=true };
			List<string> listOperationIds=new List<ProgramLinkPart> { ProgramLinksClient.PartPodium,ProgramLinksClient.PartCareCredit,
				ProgramLinksClient.PartPaySimple,ProgramLinksClient.PartPaySimpleAchStatus,ProgramLinksClient.PartTransworld }
				.SelectMany(x => x.OperationIds).Distinct().ToList();
			listOperationIds.Add(ApiOperations.ListSystemProgramLinks.OperationId);
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=ProgramLinksClient.ResourcePath,Since="1.0",Operations=listOperationIds,
				Features=Features.ToList() });
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=CareCreditPageSource.ResourcePath,Since="1.0",
				Features=FeaturesCareCreditPages.ToList() });
			systemCapabilities.Parts.Add(systemPart);
		}

		///<summary>A link as the API reads it: its credentials not set, usable.</summary>
		public SystemProgramLink AddLink(long programNum,string progName,params string[] arrayCredentialNames) {
			SystemProgramLink systemProgramLink=new SystemProgramLink { ProgramNum=programNum,ProgName=progName,Enabled=true,Usable=true };
			foreach(string name in arrayCredentialNames) {
				systemProgramLink.CredentialNames.Add(new SystemProgramLinkCredentialNamesItem { Name=name,Scope="Practice" });
			}
			DictLinks[programNum]=systemProgramLink;
			return systemProgramLink;
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path) {
			lock(_lock) {
				ListCalls.Add(method+" "+path);
				string[] arraySegments=path.Trim('/').Split('/');
				if(arraySegments[0]=="programlinks") {
					return AnswerLink(recordedRequest,method,arraySegments);
				}
				if(Refusal!=null) {
					return FakeApiServer.Problem(Refusal.Item1,Refusal.Item2,Refusal.Item3);
				}
				switch(arraySegments[0]) {
					case "carecredit":
						return AnswerCareCredit(recordedRequest,method,arraySegments);
					case "paysimple":
						return AnswerPaySimple(recordedRequest,method,arraySegments);
					case "transworld":
						return AnswerTransworld(recordedRequest,arraySegments);
				}
				return FakeApiServer.Problem(404,"not_found","No such path.");
			}
		}

		private (int,string,string,string,bool,bool) AnswerLink(RecordedRequest recordedRequest,string method,string[] arraySegments) {
			if(arraySegments.Length<2) {
				return FakeApiServer.Json(200,new SystemProgramLinkList { Items=DictLinks.Values.ToList() });
			}
			long programNum=long.Parse(arraySegments[1],CultureInfo.InvariantCulture);
			if(!DictLinks.TryGetValue(programNum,out SystemProgramLink? systemProgramLink)) {
				return FakeApiServer.Problem(404,"not_found","No such program link.");
			}
			if(arraySegments.Length==2) {
				return FakeApiServer.Json(200,systemProgramLink);
			}
			if(arraySegments[2]=="SetCredentials") {
				SystemProgramLinkCredentialsSet systemProgramLinkCredentialsSet=JsonSerializer.Deserialize<SystemProgramLinkCredentialsSet>(recordedRequest.Body,
					ApiJson.Options)!;
				foreach(JsonProperty jsonProperty in systemProgramLinkCredentialsSet.Values.EnumerateObject()) {
					if(!systemProgramLink.CredentialNames.Any(x => x.Name==jsonProperty.Name)) {
						return FakeApiServer.Problem(422,"validation_failed","Not one of the link's credentials: "+jsonProperty.Name);
					}
					string? value=jsonProperty.Value.ValueKind==JsonValueKind.Null ? null : jsonProperty.Value.GetString();
					ListCredentialsSent.Add(Tuple.Create(programNum,systemProgramLinkCredentialsSet.ClinicNum,jsonProperty.Name,value));
					systemProgramLink.Credentials.RemoveAll(x => x.Name==jsonProperty.Name && x.ClinicNum==systemProgramLinkCredentialsSet.ClinicNum);
					systemProgramLink.Credentials.Add(new SystemProgramLinkCredential { Name=jsonProperty.Name,ClinicNum=systemProgramLinkCredentialsSet.ClinicNum,
						IsSet=value!=null,DateTimeSet=value==null ? (DateTimeOffset?)null : new DateTimeOffset(2026,12,12,9,0,0,TimeSpan.Zero) });
				}
				return FakeApiServer.Json(200,systemProgramLink);
			}
			if(arraySegments[2]=="Test") {
				SystemProgramLinkTestRequest systemProgramLinkTestRequest=JsonSerializer.Deserialize<SystemProgramLinkTestRequest>(recordedRequest.Body,
					ApiJson.Options)!;
				List<string> listNames=systemProgramLinkTestRequest.Values==null ? new List<string>()
					: systemProgramLinkTestRequest.Values.Value.EnumerateObject().Select(x => x.Name).ToList();
				ListTests.Add(Tuple.Create(programNum,systemProgramLinkTestRequest.ClinicNum,listNames));
				return FakeApiServer.Json(200,new SystemProgramLinkTest { ProgramNum=programNum,ClinicNum=systemProgramLinkTestRequest.ClinicNum,Passed=IsTestPassed,
					Message=TestMessage=="" ? null : TestMessage,FailureCode=IsTestPassed ? null : TestFailureCode,DateTimeTested=new DateTimeOffset(2026,12,12,9,5,0,TimeSpan.Zero),
					UsedStoredCredentials=listNames.Count==0 });
			}
			return FakeApiServer.Problem(404,"not_found","No such path.");
		}

		private (int,string,string,string,bool,bool) AnswerCareCredit(RecordedRequest recordedRequest,string method,string[] arraySegments) {
			if(arraySegments.Length==2 && arraySegments[1]=="pages") {
				SystemCareCreditPageRequest systemCareCreditPageRequest=JsonSerializer.Deserialize<SystemCareCreditPageRequest>(recordedRequest.Body,ApiJson.Options)!;
				ListPageRequests.Add(systemCareCreditPageRequest);
				long num=++_careCreditWebResponseNumLast;
				DictResponses[num]=new SystemCareCreditResponse { CareCreditWebResponseNum=num,PatNum=systemCareCreditPageRequest.PatNum??0,
					ClinicNum=systemCareCreditPageRequest.ClinicNum,PayNum=systemCareCreditPageRequest.PayNum??0,ProcessingStatus="Pending",ServiceType="Prefill",
					TransType=systemCareCreditPageRequest.LandingPage=="PR" ? "Purchase" : "Prefill" };
				return FakeApiServer.Json(201,new SystemCareCreditPage { CareCreditWebResponseNum=num,
					PageUrl="https://pages.carecredit-sandbox.test/apply?sid=S-"+num.ToString(CultureInfo.InvariantCulture),RefNumber="REF-"+num.ToString(CultureInfo.InvariantCulture) });
			}
			if(arraySegments.Length==3 && (arraySegments[2]=="Acknowledge" || arraySegments[2]=="Reprocess")) {
				SystemCareCreditResponseNums systemCareCreditResponseNums=JsonSerializer.Deserialize<SystemCareCreditResponseNums>(recordedRequest.Body,ApiJson.Options)!;
				int countKnown=systemCareCreditResponseNums.CareCreditWebResponseNums.Count(x => DictResponses.ContainsKey(x));
				return FakeApiServer.Json(200,new SystemCareCreditResponseChanges { Changed=countKnown,
					Unchanged=systemCareCreditResponseNums.CareCreditWebResponseNums.Count-countKnown,SkippedMerchantClosed=arraySegments[2]=="Reprocess" ? 1 : (int?)null });
			}
			long careCreditWebResponseNum=long.Parse(arraySegments[2],CultureInfo.InvariantCulture);
			if(!DictResponses.TryGetValue(careCreditWebResponseNum,out SystemCareCreditResponse? systemCareCreditResponse)) {
				return FakeApiServer.Problem(404,"not_found","No such response.");
			}
			if(arraySegments.Length==3) {
				return FakeApiServer.Json(200,systemCareCreditResponse);
			}
			if(arraySegments[3]=="Pullback") {
				PullbackCareCreditResponseRequest? pullbackCareCreditResponseRequest=recordedRequest.Body=="" ? null
					: JsonSerializer.Deserialize<PullbackCareCreditResponseRequest>(recordedRequest.Body,ApiJson.Options);
				ListPullbacks.Add(Tuple.Create(careCreditWebResponseNum,pullbackCareCreditResponseRequest?.ApplyResults));
				systemCareCreditResponse.ProcessingStatus=PullbackStatus;
				systemCareCreditResponse.PulledBack=true;
				if(PullbackStatus=="Completed" && systemCareCreditResponse.TransType=="Purchase") {
					systemCareCreditResponse.Amount=80m;
					systemCareCreditResponse.MerchantFee=4.4m;
					systemCareCreditResponse.PaymentNote="CareCredit purchase REF-"+careCreditWebResponseNum.ToString(CultureInfo.InvariantCulture);
				}
				return FakeApiServer.Json(200,systemCareCreditResponse);
			}
			if(arraySegments[3]=="ClearPayment") {
				systemCareCreditResponse.PayNum=0;
				return FakeApiServer.Json(200,systemCareCreditResponse);
			}
			return FakeApiServer.Problem(404,"not_found","No such path.");
		}

		private (int,string,string,string,bool,bool) AnswerPaySimple(RecordedRequest recordedRequest,string method,string[] arraySegments) {
			if(arraySegments[1]=="webhooks") {
				if(method=="GET") {
					return FakeApiServer.Json(200,new SystemPaySimpleWebhookList { Items=ListWebhooks.ToList() });
				}
				SystemPaySimpleWebhookDelete systemPaySimpleWebhookDelete=JsonSerializer.Deserialize<SystemPaySimpleWebhookDelete>(recordedRequest.Body,ApiJson.Options)!;
				ListWebhooksDeleted.Add(Tuple.Create(systemPaySimpleWebhookDelete.ClinicNum,systemPaySimpleWebhookDelete.Id));
				ListWebhooks.RemoveAll(x => x.Id==systemPaySimpleWebhookDelete.Id);
				return (204,"","","",false,false);
			}
			if(arraySegments.Length==3 && arraySegments[2]=="Check") {
				long runNum=++_runNumLast;
				if(Workflow!=null) {
					Workflow.ListRuns.Insert(0,new WorkflowRun { RunNum=runNum,JobNum=77,JobType="PaySimpleAchStatus",State="Succeeded",Trigger="Manual",
						DateTimeQueued=new DateTimeOffset(2026,12,12,9,0,0,TimeSpan.Zero) });
					Workflow.ListItems.Add(new WorkflowRunItem { RunItemNum=runNum*10,RunNum=runNum,JobNum=77,Step="Summary",Outcome="Sent",Reason="None",
						ReasonDetail=AchSummary,DateTimeOccurred=new DateTimeOffset(2026,12,12,9,1,0,TimeSpan.Zero) });
					Workflow.ListItems.Add(new WorkflowRunItem { RunItemNum=runNum*10+1,RunNum=runNum,JobNum=77,Step="Payment",Outcome="Failed",Reason="ProviderRejected",
						ReasonDetail="Clinic 2: PaySimple refused the credentials.",DateTimeOccurred=new DateTimeOffset(2026,12,12,9,1,0,TimeSpan.Zero) });
				}
				return FakeApiServer.Json(202,new SystemProgramLinkRunStarted { JobNum=77,RunNum=runNum });
			}
			long payNum=long.Parse(arraySegments[2],CultureInfo.InvariantCulture);
			if(!DictAchChecks.TryGetValue(payNum,out SystemPaySimpleAchCheck? systemPaySimpleAchCheck)) {
				return FakeApiServer.Problem(404,"not_found","No such payment.");
			}
			return FakeApiServer.Json(200,systemPaySimpleAchCheck);
		}

		private (int,string,string,string,bool,bool) AnswerTransworld(RecordedRequest recordedRequest,string[] arraySegments) {
			List<long> listPatNums;
			if(arraySegments[1]=="placements") {
				SystemTransworldPlacementRequest systemTransworldPlacementRequest=JsonSerializer.Deserialize<SystemTransworldPlacementRequest>(recordedRequest.Body,
					ApiJson.Options)!;
				ListPlacements.Add(systemTransworldPlacementRequest);
				listPatNums=systemTransworldPlacementRequest.PatNums;
				List<ProblemAccountsItem> listSentBefore=ListSentBefore.Where(x => listPatNums.Contains(x.PatNum)).ToList();
				if(listSentBefore.Count>0 && systemTransworldPlacementRequest.Confirm?.Contains("sent_before")!=true) {
					Problem problem=new Problem { Type="https://api.example.com/problems/confirm_required",Title="Accounts were sent before.",Status=409,Code="confirm_required",Reason="sent_before",
						Accounts=listSentBefore };
					return (409,JsonSerializer.Serialize(problem,ApiJson.Options),"","application/problem+json",false,false);
				}
			}
			else {
				SystemTransworldStatusRequest systemTransworldStatusRequest=JsonSerializer.Deserialize<SystemTransworldStatusRequest>(recordedRequest.Body,ApiJson.Options)!;
				ListStatusUpdates.Add(systemTransworldStatusRequest);
				listPatNums=systemTransworldStatusRequest.PatNums;
			}
			SystemTransworldSendResult systemTransworldSendResult=new SystemTransworldSendResult();
			foreach(long patNum in listPatNums) {
				bool isRefused=DictPatNumsRefused.TryGetValue(patNum,out string? reason);
				systemTransworldSendResult.Items.Add(new SystemTransworldSendOutcome { PatNum=patNum,Sent=!isRefused,Reason=isRefused ? reason : null,
					Note=!isRefused && DictNotes.TryGetValue(patNum,out string? note) ? note : null });
			}
			return FakeApiServer.Json(200,systemTransworldSendResult);
		}
	}
}

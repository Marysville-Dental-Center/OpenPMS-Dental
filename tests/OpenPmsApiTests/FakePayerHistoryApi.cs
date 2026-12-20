// PAYER-FREQ: the fake API's payer history (the specification's listWorkflowFrequencyChecks and readWorkflowFrequencyCheck, OpenPMS-Dental-API
// c292bee and 29015f8): the checks a test sets per appointment, listed by AptNum (an appointment with none is not listed); a read again turning
// the check Waiting (202), 409 payer_history_off while a test turns it off, 422 nothing_to_read for an appointment a test marks so, 403 for users
// without InsuranceVerification (the list's TPModule or AppointmentsModule for UsersWithoutListPermission), and a replayed answer for a repeated
// idempotency key. Listed in the capabilities (the feature PayerHistory on /workflow/jobs and both operations) while IsServed; IsFeatureListed
// and IsReadListed take one part away. In memory, synthetic data only. Served by FakeApiServer for /workflow/frequencychecks when a test gives
// the server one (FakeApiServer.PayerHistory).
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
	public sealed class FakePayerHistoryApi {
		public const string DetailOff="The payer's history is turned off in Workflow Setup (Payer history and frequency limits).";
		public const string DetailNothing="This appointment holds no procedure whose history is read, or no plan of the patient is one the check reaches.";
		private readonly object _lock=new object();
		private readonly Dictionary<string,string> _dictReplays=new Dictionary<string,string>(StringComparer.Ordinal);
		public List<WorkflowFrequencyCheck> ListChecks { get; }=new List<WorkflowFrequencyCheck>();
		public bool IsServed { get; set; }=true;
		///<summary>Whether the capabilities list the feature PayerHistory on /workflow/jobs (an API with the operations but not the feature yet).</summary>
		public bool IsFeatureListed { get; set; }=true;
		///<summary>Whether the capabilities list readWorkflowFrequencyCheck.</summary>
		public bool IsReadListed { get; set; }=true;
		///<summary>The feature or Workflow.PayerHistory.Enabled off: a read again is 409 payer_history_off.</summary>
		public bool IsOff { get; set; }
		///<summary>Appointments with nothing to read (not scheduled, no procedure of Codes, no plan reached): 422 nothing_to_read.</summary>
		public HashSet<long> AptNumsNothingToRead { get; }=new HashSet<long>();
		///<summary>Users the API refuses the read again to (403): they lack InsuranceVerification.</summary>
		public HashSet<long> UsersWithoutPermission { get; }=new HashSet<long>();
		///<summary>Users the API refuses the list to (403): they lack TPModule and AppointmentsModule.</summary>
		public HashSet<long> UsersWithoutListPermission { get; }=new HashSet<long>();
		///<summary>Every request's "METHOD pathAndQuery Idempotency-Key".</summary>
		public List<string> ListCalls { get; }=new List<string>();
		public List<string> ListBodies { get; }=new List<string>();
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=JsonIgnoreCondition.Never };
		///<summary>The most items a page holds, whatever Limit asks (a test makes it small to see the pages).</summary>
		public int PageLimitMax { get; set; }=200;
		public DateTimeOffset DateTimeNow { get; set; }=new DateTimeOffset(2026,12,19,10,0,0,TimeSpan.FromHours(-8));

		public void AddToCapabilities(SystemCapabilities systemCapabilities) {
			if(!IsServed) {
				return;
			}
			SystemPart systemPart=new SystemPart { Name="workflow-payer-history",Enabled=true };
			List<string> listOperationIds=new List<string> { ApiOperations.ListWorkflowFrequencyChecks.OperationId };
			if(IsReadListed) {
				listOperationIds.Add(ApiOperations.ReadWorkflowFrequencyCheck.OperationId);
			}
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/workflow/frequencychecks",Since="1.0",Operations=listOperationIds });
			if(IsFeatureListed) {
				systemPart.Resources.Add(new SystemPartResourcesItem { Path=PayerHistoryClient.ResourcePath,Since="1.0",Operations=new List<string>(),
					Features=new List<string> { PayerHistoryClient.Feature } });
			}
			systemCapabilities.Parts.Add(systemPart);
		}

		public WorkflowFrequencyCheck Set(long aptNum,long patNum,string state,Action<WorkflowFrequencyCheck>? actionMore=null) {
			lock(_lock) {
				ListChecks.RemoveAll(x => x.AptNum==aptNum);
				WorkflowFrequencyCheck workflowFrequencyCheck=new WorkflowFrequencyCheck { AptNum=aptNum,PatNum=patNum,State=state,
					AptDateTime=new DateTimeOffset(2026,12,21,9,0,0,TimeSpan.FromHours(-8)) };
				actionMore?.Invoke(workflowFrequencyCheck);
				ListChecks.Add(workflowFrequencyCheck);
				return workflowFrequencyCheck;
			}
		}

		///<summary>A problem with the API's words in its detail (the codes whose detail staff see).</summary>
		private static (int,string,string,string,bool,bool) ProblemWithDetail(int status,string code,string title,string detail) {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-"+status,Detail=detail };
			return (status,JsonSerializer.Serialize(problem,ApiJson.Options),"","application/problem+json",false,false);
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
				if(method=="GET" && path=="/workflow/frequencychecks") {
					if(UsersWithoutListPermission.Contains(userNum)) {
						return FakeApiServer.Problem(403,"forbidden","Not authorized for TPModule or AppointmentsModule.");
					}
					WorkflowFrequencyCheckList workflowFrequencyCheckList=new WorkflowFrequencyCheckList { ServerDateTime=DateTimeNow };
					IEnumerable<WorkflowFrequencyCheck> listChecks=ListChecks;
					if(dictQuery.TryGetValue("AptNum",out string? textAptNum)) {
						long aptNum=long.Parse(textAptNum,CultureInfo.InvariantCulture);
						listChecks=listChecks.Where(x => x.AptNum==aptNum);
					}
					else if(dictQuery.TryGetValue("PatNum",out string? textPatNum)) {
						long patNum=long.Parse(textPatNum,CultureInfo.InvariantCulture);
						listChecks=listChecks.Where(x => x.PatNum==patNum);
					}
					else if(dictQuery.TryGetValue("DateFrom",out string? textDateFrom) && dictQuery.TryGetValue("DateTo",out string? textDateTo)) {
						DateTime dateFrom=DateTime.ParseExact(textDateFrom,"yyyy-MM-dd",CultureInfo.InvariantCulture);
						DateTime dateTo=DateTime.ParseExact(textDateTo,"yyyy-MM-dd",CultureInfo.InvariantCulture);
						if(dateTo<dateFrom || (dateTo-dateFrom).TotalDays>31) {
							return FakeApiServer.Problem(400,"validation_failed","DateTo is at most 31 days after DateFrom.");
						}
						listChecks=listChecks.Where(x => x.AptDateTime.Date>=dateFrom && x.AptDateTime.Date<=dateTo);
					}
					else {
						return FakeApiServer.Problem(400,"validation_failed","Give PatNum, AptNum, or DateFrom and DateTo.");
					}
					List<WorkflowFrequencyCheck> listOrdered=listChecks.OrderBy(x => x.AptDateTime).ThenBy(x => x.AptNum).ToList();
					int offset=dictQuery.TryGetValue("Offset",out string? textOffset) ? int.Parse(textOffset,CultureInfo.InvariantCulture) : 0;
					int limit=dictQuery.TryGetValue("Limit",out string? textLimit) ? Math.Min(int.Parse(textLimit,CultureInfo.InvariantCulture),PageLimitMax) : PageLimitMax;
					workflowFrequencyCheckList.Items.AddRange(listOrdered.Skip(offset).Take(limit));
					if(offset+limit<listOrdered.Count) {
						workflowFrequencyCheckList.Next="/api/v1/workflow/frequencychecks?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture);
					}
					return (200,JsonSerializer.Serialize(workflowFrequencyCheckList,_jsonSerializerOptions),"","application/json; charset=utf-8",false,false);
				}
				string prefix="/workflow/frequencychecks/";
				if(method=="POST" && path.StartsWith(prefix,StringComparison.Ordinal) && path.EndsWith("/Read",StringComparison.Ordinal)) {
					ListBodies.Add(recordedRequest.Body);
					long aptNum=long.Parse(path.Substring(prefix.Length,path.Length-prefix.Length-"/Read".Length),CultureInfo.InvariantCulture);
					if(UsersWithoutPermission.Contains(userNum)) {
						return FakeApiServer.Problem(403,"forbidden","Not authorized for InsuranceVerification.");
					}
					if(idempotencyKey!="" && _dictReplays.TryGetValue(idempotencyKey,out string? replay)) {
						return (202,replay,"","application/json; charset=utf-8",false,false);
					}
					if(IsOff) {
						return ProblemWithDetail(409,PayerHistoryClient.CodePayerHistoryOff,"The payer's history is off.",DetailOff);
					}
					if(AptNumsNothingToRead.Contains(aptNum)) {
						return ProblemWithDetail(422,PayerHistoryClient.CodeNothingToRead,"Nothing to read.",DetailNothing);
					}
					WorkflowFrequencyCheck workflowFrequencyCheck=ListChecks.FirstOrDefault(x => x.AptNum==aptNum)
						?? new WorkflowFrequencyCheck { AptNum=aptNum,PatNum=0,AptDateTime=DateTimeNow };
					workflowFrequencyCheck.State=PayerHistoryClient.StateWaiting;
					workflowFrequencyCheck.DateTimeAsked=DateTimeNow;
					if(!ListChecks.Contains(workflowFrequencyCheck)) {
						ListChecks.Add(workflowFrequencyCheck);
					}
					string answer=JsonSerializer.Serialize(workflowFrequencyCheck,_jsonSerializerOptions);
					if(idempotencyKey!="") {
						_dictReplays[idempotencyKey]=answer;
					}
					return (202,answer,"","application/json; charset=utf-8",false,false);
				}
			}
			return FakeApiServer.Problem(404,"not_found","No such path.");
		}
	}
}

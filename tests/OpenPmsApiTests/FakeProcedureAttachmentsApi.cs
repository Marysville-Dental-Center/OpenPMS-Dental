// CH-AUTO-3: the fake API's procedure attachments (the specification's getProcedureAttachments, putProcedureAttachments and
// completeProcedureAttachments, OpenPMS-Dental-API adece29): the entries a test sets per procedure, ETags and If-Match (412), a draft that keeps
// the images and the narrative (Draft, or Needed when nothing is chosen), Missing worked out from the report types a test gives each picture, and
// completion only by the user linked to the procedure's provider (403 not_procedure_provider), 409 attachments_missing and not_needed, a repeated
// idempotency key answered once. Listed in the capabilities (the feature ProcedureAttachments on /procedurelogs) while IsServed. In memory,
// synthetic data only. Served by FakeApiServer for /procedurelogs/ when a test gives the server one (FakeApiServer.ProcedureAttachments).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsApi.Tests {
	public sealed class FakeProcedureAttachmentsApi {
		private readonly object _lock=new object();
		private readonly Dictionary<long,int> _dictVersions=new Dictionary<long,int>();
		private readonly Dictionary<string,string> _dictReplays=new Dictionary<string,string>(StringComparer.Ordinal);
		public Dictionary<long,ProcedureAttachments> DictItems { get; }=new Dictionary<long,ProcedureAttachments>();
		///<summary>The report type (PWK01) each picture shows, by DocNum, for Missing.</summary>
		public Dictionary<long,string> DictDocTypes { get; }=new Dictionary<long,string>();
		///<summary>The provider each user is linked to (userod.ProvNum).</summary>
		public Dictionary<long,long> DictUserProvNums { get; }=new Dictionary<long,long>();
		public bool IsServed { get; set; }=true;
		///<summary>Every request's "METHOD path If-Match Idempotency-Key", and the bodies.</summary>
		public List<string> ListCalls { get; }=new List<string>();
		public List<string> ListBodies { get; }=new List<string>();

		public void AddToCapabilities(SystemCapabilities systemCapabilities) {
			if(!IsServed) {
				return;
			}
			SystemPart systemPart=new SystemPart { Name="procedures",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=ProcedureAttachmentsClient.ResourcePath,Since="1.0",
				Operations=ProcedureAttachmentsClient.OperationIds.ToList(),Features=new List<string> { ProcedureAttachmentsClient.Feature } });
			systemCapabilities.Parts.Add(systemPart);
		}

		///<summary>A procedure whose payers need requiredTypes (none: NotNeeded), with the API's suggestions.</summary>
		public ProcedureAttachments Add(long procNum,long provNum,IEnumerable<string> requiredTypes,IEnumerable<long>? suggestedDocNums=null) {
			ProcedureAttachments procedureAttachments=new ProcedureAttachments { ProcNum=procNum,PatNum=1,ProvNum=provNum,ProcCode="D2740" };
			List<string> listRequired=requiredTypes.ToList();
			if(listRequired.Count>0) {
				procedureAttachments.Requirements.Add(new ProcedureAttachmentsRequirementsItem { Ordinal=1,PayerNum=11,Required=listRequired });
			}
			procedureAttachments.SuggestedDocNums=(suggestedDocNums??Array.Empty<long>()).ToList();
			Recompute(procedureAttachments);
			lock(_lock) {
				DictItems[procNum]=procedureAttachments;
				_dictVersions[procNum]=1;
			}
			return procedureAttachments;
		}

		private void Recompute(ProcedureAttachments procedureAttachments) {
			List<string> listRequired=procedureAttachments.Requirements.SelectMany(x => x.Required).Distinct().ToList();
			HashSet<string> hashSetShown=new HashSet<string>(procedureAttachments.DocNums.Where(x => DictDocTypes.ContainsKey(x)).Select(x => DictDocTypes[x]));
			if(!string.IsNullOrWhiteSpace(procedureAttachments.Narrative)) {
				hashSetShown.Add(ProcedureAttachmentsClient.ReportTypeNarrative);
			}
			procedureAttachments.Missing=listRequired.Where(x => !hashSetShown.Contains(x)).ToList();
			if(listRequired.Count==0) {
				procedureAttachments.State=ProcedureAttachmentsClient.StateNotNeeded;
			}
			else if(procedureAttachments.State!=ProcedureAttachmentsClient.StateCompleted) {
				bool isChosen=procedureAttachments.DocNums.Count>0 || !string.IsNullOrWhiteSpace(procedureAttachments.Narrative);
				procedureAttachments.State=isChosen ? ProcedureAttachmentsClient.StateDraft : ProcedureAttachmentsClient.StateNeeded;
			}
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path,long userNum) {
			Match match=Regex.Match(path,@"^/procedurelogs/(\d+)/Attachments(/Complete)?$");
			if(!match.Success || !IsServed) {
				return FakeApiServer.Problem(404,"not_found","No such path.");
			}
			long procNum=long.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
			bool isComplete=match.Groups[2].Success;
			string ifMatch=recordedRequest.GetHeader("If-Match");
			string idempotencyKey=recordedRequest.GetHeader("Idempotency-Key");
			lock(_lock) {
				ListCalls.Add(method+" "+path+" "+ifMatch+" "+idempotencyKey);
				ListBodies.Add(recordedRequest.Body);
				if(!DictItems.TryGetValue(procNum,out ProcedureAttachments? procedureAttachments)) {
					return FakeApiServer.Problem(404,"not_found","No such procedure.");
				}
				string eTag="\"pa"+_dictVersions[procNum].ToString(CultureInfo.InvariantCulture)+"\"";
				if(method=="GET" && !isComplete) {
					return Answer(procedureAttachments,eTag);
				}
				if(isComplete && idempotencyKey!="" && _dictReplays.TryGetValue(idempotencyKey,out string? replay)) {
					return (200,replay,eTag,"application/json; charset=utf-8",false,false);
				}
				if(ifMatch!=eTag) {
					return FakeApiServer.Problem(412,"precondition_failed","The attachments changed since they were read.");
				}
				if(method=="PUT" && !isComplete) {
					PutProcedureAttachmentsRequest request=JsonSerializer.Deserialize<PutProcedureAttachmentsRequest>(recordedRequest.Body,ApiJson.Options)!;
					procedureAttachments.DocNums=request.DocNums.ToList();
					procedureAttachments.Narrative=request.Narrative;
					if(procedureAttachments.State==ProcedureAttachmentsClient.StateCompleted) {
						procedureAttachments.State=ProcedureAttachmentsClient.StateDraft;//saving after a completion reopens it
						procedureAttachments.DateTimeReopened=DateTimeOffset.UtcNow;
					}
					Recompute(procedureAttachments);
					return Answer(procedureAttachments,Bump(procNum));
				}
				if(method=="POST" && isComplete) {
					long provNum=DictUserProvNums.TryGetValue(userNum,out long provNumUser) ? provNumUser : 0;
					if(provNum!=procedureAttachments.ProvNum) {
						return FakeApiServer.Problem(403,ProcedureAttachmentsClient.CodeNotProcedureProvider,
							"Only the procedure's provider can complete its attachments.");
					}
					if(procedureAttachments.State==ProcedureAttachmentsClient.StateNotNeeded) {
						return FakeApiServer.Problem(409,ProcedureAttachmentsClient.CodeNotNeeded,"The procedure's code needs no attachments.");
					}
					if(procedureAttachments.Missing.Count>0) {
						return FakeApiServer.Problem(409,ProcedureAttachmentsClient.CodeAttachmentsMissing,"Something the payers require is missing.");
					}
					procedureAttachments.State=ProcedureAttachmentsClient.StateCompleted;
					procedureAttachments.CompletedByUserNum=userNum;
					procedureAttachments.DateTimeCompleted=DateTimeOffset.UtcNow;
					(int,string,string,string,bool,bool) answer=Answer(procedureAttachments,Bump(procNum));
					if(idempotencyKey!="") {
						_dictReplays[idempotencyKey]=answer.Item2;
					}
					return answer;
				}
				return FakeApiServer.Problem(405,"method_not_allowed","Not allowed.");
			}
		}

		private string Bump(long procNum) {
			_dictVersions[procNum]++;
			return "\"pa"+_dictVersions[procNum].ToString(CultureInfo.InvariantCulture)+"\"";
		}

		private static (int,string,string,string,bool,bool) Answer(ProcedureAttachments procedureAttachments,string eTag) {
			return (200,JsonSerializer.Serialize(procedureAttachments,ApiJson.Options),eTag,"application/json; charset=utf-8",false,false);
		}
	}
}

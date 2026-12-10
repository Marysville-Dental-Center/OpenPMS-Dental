// CH-INTERVENE: the interventions of the fake OpenPMS API (docs/specs/clearinghouse-followups.md, section 6). An intervention is read by its number;
// Respond takes exactly one of Response, Done and Dismiss, replays an earlier answer to the same Idempotency-Key, refuses one that is no longer open
// (409 not_waiting) and, when the site worker is down, answers 503 and leaves it open. The fake keeps the kind of each answer, never the code.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsApi.Tests {
	public sealed partial class FakeClearinghouseApi {
		private readonly Dictionary<string,string> _dictInterventionAnswersByKey=new Dictionary<string,string>(StringComparer.Ordinal);

		///<summary>False: the capabilities leave out the intervention operations.</summary>
		public bool IsInterventionsServed { get; set; }=true;
		///<summary>True: every intervention route answers 403 not_granted.</summary>
		public bool IsInterventionsForbidden { get; set; }
		///<summary>True: the intervention routes drop the connection.</summary>
		public bool IsInterventionsDropped { get; set; }
		///<summary>True: Respond answers 503 (the site worker cannot be reached) and the intervention stays open.</summary>
		public bool IsSiteWorkerDown { get; set; }
		public List<ClearinghouseIntervention> ListInterventions { get; }=new List<ClearinghouseIntervention>();
		///<summary>Each answer the fake carried out (not the replays): the intervention, its kind (Response, Done, Dismiss) and the key. No code.</summary>
		public List<(long interventionNum,string kind,string key)> ListInterventionAnswers { get; }=new List<(long,string,string)>();

		///<summary>A fictional open intervention for payer 3 that, with isCode, asks for a one-time code.</summary>
		public static ClearinghouseIntervention MakeIntervention(long interventionNum,bool isCode=true,string state="Open") {
			return new ClearinghouseIntervention { InterventionNum=interventionNum,Kind=isCode ? "OneTimeCode" : "AcceptTerms",State=state,PayerNum=3,
				Prompt=isCode ? "Enter the code sent to the practice's registered phone." : "Accept the payer's new terms of use on its site.",
				ExpectsResponse=isCode,AlertNum=40+interventionNum,WaitingItems=2,DateTimeRaised=DateTimeOffset.UtcNow.AddMinutes(-5),
				DateTimeExpires=DateTimeOffset.UtcNow.AddMinutes(25) };
		}

		///<summary>The intervention routes; null when the request is not for one. Called under _lock.</summary>
		private (int,string,string,string,bool,bool)? AnswerIntervention(RecordedRequest recordedRequest,string method,string path,
			Dictionary<string,string> dictQuery)
		{
			if(!path.StartsWith("/clearinghouse/interventions",StringComparison.Ordinal)) {
				return null;
			}
			if(IsInterventionsDropped) {
				return (0,"","","",false,true);
			}
			if(IsInterventionsForbidden) {
				return FakeApiServer.Problem(403,"not_granted","Not permitted.");
			}
			if(method=="GET" && path=="/clearinghouse/interventions") {
				string state=dictQuery.GetValueOrDefault("State","");
				return Page(ListInterventions.Where(x => state=="" || x.State==state).OrderBy(x => x.State=="Open" ? 0 : 1).ToList(),dictQuery,
					"/api/v1/clearinghouse/interventions?State="+state,
					(listItems,next) => new ClearinghouseInterventionList { Items=listItems,Next=next,ServerDateTime=DateTimeOffset.UtcNow });
			}
			string[] arrayParts=path.Split('/',StringSplitOptions.RemoveEmptyEntries);//clearinghouse, interventions, {num}, Respond
			if(arrayParts.Length<3 || !long.TryParse(arrayParts[2],out long interventionNum)) {
				return FakeApiServer.Problem(404,"not_found","No such path.");
			}
			string key=recordedRequest.GetHeader("Idempotency-Key");
			if(method=="POST" && key!="" && _dictInterventionAnswersByKey.TryGetValue(key,out string? bodyReplayed)) {
				return (200,bodyReplayed,"","application/json; charset=utf-8",true,false);
			}
			ClearinghouseIntervention? clearinghouseIntervention=ListInterventions.FirstOrDefault(x => x.InterventionNum==interventionNum);
			if(clearinghouseIntervention==null) {
				return FakeApiServer.Problem(404,"not_found","No such intervention.");
			}
			if(method=="GET" && arrayParts.Length==3) {
				return FakeApiServer.Json(200,clearinghouseIntervention);
			}
			if(method!="POST" || arrayParts.Length!=4 || arrayParts[3]!="Respond") {
				return FakeApiServer.Problem(404,"not_found","No such path.");
			}
			JsonElement jsonElement;
			try {
				jsonElement=JsonDocument.Parse(recordedRequest.Body).RootElement.Clone();
			}
			catch(JsonException) {
				return FakeApiServer.Problem(400,"invalid","The body is not JSON.");
			}
			bool hasResponse=jsonElement.TryGetProperty("Response",out JsonElement jsonResponse) && jsonResponse.ValueKind==JsonValueKind.String;
			bool isDone=jsonElement.TryGetProperty("Done",out JsonElement jsonDone) && jsonDone.ValueKind==JsonValueKind.True;
			bool isDismiss=jsonElement.TryGetProperty("Dismiss",out JsonElement jsonDismiss) && jsonDismiss.ValueKind==JsonValueKind.True;
			if((hasResponse ? 1 : 0)+(isDone ? 1 : 0)+(isDismiss ? 1 : 0)!=1) {
				return FakeApiServer.Problem(422,"invalid","Give exactly one of Response, Done and Dismiss.");
			}
			if(clearinghouseIntervention.State!="Open") {
				return FakeApiServer.Problem(409,"not_waiting","This request is no longer waiting: it was "+clearinghouseIntervention.State.ToLowerInvariant()+".");
			}
			if(IsSiteWorkerDown) {
				return FakeApiServer.Problem(503,"worker_unavailable","The payer's site cannot be reached now; the request stays open.");
			}
			string kind=hasResponse ? "Response" : isDone ? "Done" : "Dismiss";
			clearinghouseIntervention.State=hasResponse ? "Answered" : isDone ? "Done" : "Dismissed";
			clearinghouseIntervention.AnsweredByUserNum=7;
			clearinghouseIntervention.DateTimeAnswered=DateTimeOffset.UtcNow;
			ListInterventionAnswers.Add((interventionNum,kind,key));
			string body=JsonSerializer.Serialize(clearinghouseIntervention,ApiJson.Options);
			if(key!="") {
				_dictInterventionAnswersByKey[key]=body;
			}
			return (200,body,"","application/json; charset=utf-8",false,false);
		}
	}
}

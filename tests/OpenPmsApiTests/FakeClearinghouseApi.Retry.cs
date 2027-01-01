// CH-RETRY: one delivery read part by part and the retry of its failed parts, in the fake OpenPMS API (docs/specs/clearinghouse-followups.md,
// section 10; specification 36a5866). The retry replays an earlier answer to the same Idempotency-Key, refuses a delivery with no failed part
// (409 not_failed) or a channel the payer cannot take (422 channel_unavailable; Fax unless the payer's Fax channel is Ok with Claims837, as Send);
// otherwise each failed part goes again, on its own channel or the one asked, a new attempt, its reason and MayBeWithPayer cleared. Numbers only:
// no patient data.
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
		private readonly Dictionary<string,string> _dictRetriesByKey=new Dictionary<string,string>(StringComparer.Ordinal);

		///<summary>False: the capabilities leave out getClearinghouseDelivery and retryClearinghouseDelivery (an API before CH-RETRY's service).
		///</summary>
		public bool IsRetryServed { get; set; }=true;
		///<summary>Each retry the fake carried out (not the replays): the delivery, the channel asked for ("" for none) and the key.</summary>
		public List<(long deliveryNum,string channel,string key)> ListRetries { get; }=new List<(long,string,string)>();

		///<summary>A fictional failed delivery: one part per channel (Electronic when none), the first one Failed with reason, attempts and
		///mayBeWithPayer (null: not given), the others Held; the delivery's MayBeWithPayer as the API works it out (null when not given).</summary>
		public static ClearinghouseDelivery MakeFailedDelivery(long deliveryNum,string reason,bool? mayBeWithPayer,int attempts,params string[] arrayChannels) {
			ClearinghouseDelivery clearinghouseDelivery=MakeDelivery(deliveryNum,"Held","",arrayChannels);
			clearinghouseDelivery.State="Failed";
			ClearinghouseDeliveryPart clearinghouseDeliveryPart=clearinghouseDelivery.Parts[0];
			clearinghouseDeliveryPart.State="Failed";
			clearinghouseDeliveryPart.FailReason=reason;
			clearinghouseDeliveryPart.Attempts=attempts;
			clearinghouseDeliveryPart.MayBeWithPayer=mayBeWithPayer;
			clearinghouseDelivery.MayBeWithPayer=mayBeWithPayer;
			return clearinghouseDelivery;
		}

		private (int,string,string,string,bool,bool) GetDelivery(long deliveryNum) {
			ClearinghouseDelivery? clearinghouseDelivery=ListDeliveries.FirstOrDefault(x => x.DeliveryNum==deliveryNum);
			if(clearinghouseDelivery==null) {
				return FakeApiServer.Problem(404,"not_found","No such delivery.");
			}
			return FakeApiServer.Json(200,clearinghouseDelivery);
		}

		private (int,string,string,string,bool,bool) RetryDelivery(RecordedRequest recordedRequest,long deliveryNum) {
			string key=recordedRequest.GetHeader("Idempotency-Key");
			if(key!="" && _dictRetriesByKey.TryGetValue(key,out string? bodyReplayed)) {
				return (200,bodyReplayed,"","application/json; charset=utf-8",true,false);
			}
			ClearinghouseDelivery? clearinghouseDelivery=ListDeliveries.FirstOrDefault(x => x.DeliveryNum==deliveryNum);
			if(clearinghouseDelivery==null) {
				return FakeApiServer.Problem(404,"not_found","No such delivery.");
			}
			string channel="";
			if(recordedRequest.Body.Trim()!="") {
				channel=JsonSerializer.Deserialize<RetryClearinghouseDeliveryRequest>(recordedRequest.Body,ApiJson.Options)?.Channel??"";
			}
			List<ClearinghouseDeliveryPart> listPartsFailed=clearinghouseDelivery.Parts.Where(x => x.State=="Failed").ToList();
			if(HashSetDeliveryNumsIncomplete.Contains(deliveryNum)) {
				return FakeApiServer.ProblemWithDetail(409,"attachments_incomplete",TITLE_INCOMPLETE,DETAIL_INCOMPLETE);
			}
			if(listPartsFailed.Count==0) {
				return FakeApiServer.Problem(409,"not_failed","This delivery has no failed part to retry.");
			}
			if(channel!="" && (HashSetChannelsUnavailable.Contains(channel) || (channel=="Fax" && !IsFaxOk(clearinghouseDelivery.PayerNum??0)))) {
				return FakeApiServer.Problem(422,"channel_unavailable","The payer cannot take this claim that way.");
			}
			foreach(ClearinghouseDeliveryPart clearinghouseDeliveryPart in listPartsFailed) {
				if(channel!="") {
					clearinghouseDeliveryPart.Channel=channel;
				}
				clearinghouseDeliveryPart.State=clearinghouseDeliveryPart.Channel=="Mail" ? "AwaitingMail" : clearinghouseDeliveryPart.Channel=="Fax" ? "Sent" : "Pending";
				clearinghouseDeliveryPart.Attempts=(clearinghouseDeliveryPart.Attempts??0)+1;
				clearinghouseDeliveryPart.FailReason=null;
				clearinghouseDeliveryPart.MayBeWithPayer=null;
			}
			clearinghouseDelivery.State=listPartsFailed[0].State;
			clearinghouseDelivery.MayBeWithPayer=null;
			ListRetries.Add((deliveryNum,channel,key));
			string body=JsonSerializer.Serialize(clearinghouseDelivery,ApiJson.Options);
			if(key!="") {
				_dictRetriesByKey[key]=body;
			}
			return (200,body,"","application/json; charset=utf-8",false,false);
		}
	}
}

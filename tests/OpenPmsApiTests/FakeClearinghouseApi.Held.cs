// HELD-CLAIMS: the held deliveries and the payers of the fake OpenPMS API (docs/specs/held-claims.md). Deliveries listed by overall state, page by
// page; Send releases the held parts (Mail: to AwaitingMail), replays an earlier answer to the same Idempotency-Key and refuses a delivery that is
// no longer held (409 not_held) or a channel the payer cannot take (422 channel_unavailable; Fax unless the delivery's payer has a Fax channel
// Ok with Claims837, as the API's claim faxing, HELD-FAX). Payers with an ETag per version; an update needs
// If-Match (412 when it no longer matches). Numbers only: no patient data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsApi.Tests {
	public sealed partial class FakeClearinghouseApi {
		private readonly Dictionary<string,string> _dictSendsByKey=new Dictionary<string,string>(StringComparer.Ordinal);
		private readonly Dictionary<long,int> _dictPayerVersions=new Dictionary<long,int>();

		///<summary>False: the capabilities leave out the held-claims and payer operations (an API older than them).</summary>
		public bool IsHeldServed { get; set; }=true;
		///<summary>Newest first, as the API lists them (the tests add them in that order).</summary>
		public List<ClearinghouseDelivery> ListDeliveries { get; }=new List<ClearinghouseDelivery>();
		///<summary>CH-DELIVERY: True: the delivery list answers 403 not_granted (a user with neither Claim Send nor Claim View at the API).</summary>
		public bool IsDeliveriesForbidden { get; set; }
		///<summary>CH-DELIVERY: True: the delivery list drops the connection (an API that is not answering).</summary>
		public bool IsDeliveriesDropped { get; set; }
		///<summary>Each send the fake carried out (not the replays): the delivery, the channel asked for ("" for none) and the key.</summary>
		public List<(long deliveryNum,string channel,string key)> ListSends { get; }=new List<(long,string,string)>();
		///<summary>The channels Send refuses with 422 channel_unavailable (Fax: also unless the payer's Fax channel is Ok with Claims837).</summary>
		public HashSet<string> HashSetChannelsUnavailable { get; }=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The deliveries that wait for their procedures' attachments: Send and Retry refuse them, whatever the channel (409 attachments_incomplete).</summary>
		public HashSet<long> HashSetDeliveryNumsIncomplete { get; }=new HashSet<long>();
		public const string TITLE_INCOMPLETE="The claim waits for its providers' attachments";
		public const string DETAIL_INCOMPLETE="The attachments or narrative the payers require are not completed by the provider for procedure 5001.";
		public List<ClearinghousePayer> ListPayers { get; }=new List<ClearinghousePayer>();
		///<summary>A payer someone else changes right after the next time it is read (its ETag moves on): the 412 case. 0 for none.</summary>
		public long PayerNumChangedAfterRead { get; set; }
		///<summary>CH-ATTACH: False leaves getClearinghousePayerAttachmentRequirements out of the capabilities. The requirements by payer and code
		///(upper case): the report types required; a code with none gets empty lists, as the API's service answers.</summary>
		public bool IsAttachmentRequirementsServed { get; set; }=true;
		public Dictionary<(long payerNum,string procCode),List<string>> DictRequired { get; }=new Dictionary<(long,string),List<string>>();

		///<summary>The clearinghouse part of the capabilities, with the held-claims and payer operations unless IsHeldServed is false.</summary>
		public SystemPart MakeServedPart() {
			SystemPart systemPart=MakePart();
			if(IsHeldServed) {
				systemPart.Resources[0].Operations.AddRange(ClearinghouseApiClient.OperationIdsDeliveries);
				systemPart.Resources[0].Operations.AddRange(ClearinghouseApiClient.OperationIdsPayers);
				//CH-PAYERCARRIER: the feature CarrierValues on /clearinghouse/payers, as the service of spec 0f4313d lists it; F2b: and
				//CarrierValuesInUse, as the service of spec 9b81d96 does.
				List<string> listFeatures=new List<string> { FeatureCarrierValues };
				if(IsCarrierValuesInUseServed) {
					listFeatures.Add(FeatureCarrierValuesInUse);
				}
				systemPart.Resources.Add(new SystemPartResourcesItem { Path="/clearinghouse/payers",Since="1.0",Operations=new List<string>(),
					Features=listFeatures });
			}
			if(IsHeldServed && IsPayerCreateServed) {
				systemPart.Resources[0].Operations.AddRange(ClearinghouseApiClient.OperationIdsPayerCreate);//CH-PAYERS
			}
			if(IsInterventionsServed) {
				systemPart.Resources[0].Operations.AddRange(ClearinghouseApiClient.OperationIdsInterventions);//CH-INTERVENE
				systemPart.Resources[0].Operations.AddRange(ClearinghouseApiClient.OperationIdsInterventionsList);
			}
			if(IsMailServed) {
				systemPart.Resources[0].Operations.AddRange(ClearinghouseApiClient.OperationIdsMailings);//CH-MAIL
			}
			if(IsHeldServed && IsAttachmentRequirementsServed) {
				systemPart.Resources[0].Operations.AddRange(ClearinghouseApiClient.OperationIdsAttachmentRequirements);//CH-ATTACH
			}
			if(IsHeldServed && IsRetryServed) {
				systemPart.Resources[0].Operations.AddRange(ClearinghouseApiClient.OperationIdsRetry);//CH-RETRY
			}
			AddImportAgain(systemPart);//ERA-AGAIN
			return systemPart;
		}

		///<summary>CH-ATTACH: the answer of getClearinghousePayerAttachmentRequirements as the API's service gives it: 404 for an unknown payer, 400
		///for missing or blank codes; one item per code, deduplicated ignoring case, in the order asked.</summary>
		private (int,string,string,string,bool,bool) AnswerAttachmentRequirements(long payerNum,Dictionary<string,string> dictQuery) {
			if(!ListPayers.Any(x => x.PayerNum==payerNum)) {
				return FakeApiServer.Problem(404,"not_found","No such payer.");
			}
			string[] arrayCodes=Uri.UnescapeDataString(dictQuery.GetValueOrDefault("ProcCodes","")).Split(',');
			if(arrayCodes.Length==0 || arrayCodes.Any(x => x.Trim()=="")) {
				return FakeApiServer.Problem(400,"invalid","ProcCodes must name at least one code, none blank.");
			}
			GetClearinghousePayerAttachmentRequirementsResponse response=new GetClearinghousePayerAttachmentRequirementsResponse();
			foreach(string code in arrayCodes.Distinct(StringComparer.OrdinalIgnoreCase)) {
				response.Items.Add(new GetClearinghousePayerAttachmentRequirementsResponseItemsItem { ProcCode=code,
					Required=DictRequired.GetValueOrDefault((payerNum,code.ToUpperInvariant()),new List<string>()).ToList(),Recommended=new List<string>() });
			}
			return FakeApiServer.Json(200,response);
		}

		///<summary>A fictional delivery: one part per channel, each in partState (a Failed part gets failReason).</summary>
		public static ClearinghouseDelivery MakeDelivery(long deliveryNum,string partState,string failReason="",params string[] arrayChannels) {
			ClearinghouseDelivery clearinghouseDelivery=new ClearinghouseDelivery { DeliveryNum=deliveryNum,BatchNum=1,ClaimIdentifier="EX"+deliveryNum,
				ClaimNum=1000+deliveryNum,PatNum=2000+deliveryNum,PayerNum=3,State=partState,DateTimeCreated=DateTimeOffset.UtcNow.AddMinutes(-deliveryNum) };
			string[] arrayChannelsPart=arrayChannels.Length==0 ? new[] { ClearinghouseApiClient.ChannelElectronic } : arrayChannels;
			for(int i=0;i<arrayChannelsPart.Length;i++) {
				clearinghouseDelivery.Parts.Add(new ClearinghouseDeliveryPart { PartNum=i+1,Channel=arrayChannelsPart[i],State=partState,
					Contents=new List<string> { "Claim" },FailReason=partState=="Failed" ? failReason : null });
			}
			return clearinghouseDelivery;
		}

		private int GetPayerVersion(long payerNum) {
			return _dictPayerVersions.TryGetValue(payerNum,out int version) ? version : 1;
		}

		private string GetPayerETag(long payerNum) {
			return "\"p"+payerNum.ToString(CultureInfo.InvariantCulture)+"-"+GetPayerVersion(payerNum).ToString(CultureInfo.InvariantCulture)+"\"";
		}

		///<summary>The held-claims and payer routes; null when the request is for neither. Called under _lock.</summary>
		///<summary>How long the list of deliveries takes: a window that waits for it handles messages meanwhile.</summary>
		public int DeliveriesDelayMs { get; set; }

		private (int,string,string,string,bool,bool)? AnswerHeld(RecordedRequest recordedRequest,string method,string path,Dictionary<string,string> dictQuery) {
			string[] arrayParts=path.Split('/',StringSplitOptions.RemoveEmptyEntries);
			if(method=="GET" && path=="/clearinghouse/deliveries") {
				if(DeliveriesDelayMs>0) {
					System.Threading.Thread.Sleep(DeliveriesDelayMs);
				}
				if(IsDeliveriesDropped) {
					return (0,"","","",false,true);
				}
				if(IsDeliveriesForbidden) {
					return FakeApiServer.Problem(403,"not_granted","Not permitted.");
				}
				string state=dictQuery.GetValueOrDefault("State","");
				string claimNum=dictQuery.GetValueOrDefault("ClaimNum","");//CH-DELIVERY: one claim's deliveries, newest first
				return Page(ListDeliveries.Where(x => state=="" || x.State==state)
					.Where(x => claimNum=="" || x.ClaimNum?.ToString(CultureInfo.InvariantCulture)==claimNum).ToList(),dictQuery,
					"/api/v1/clearinghouse/deliveries?State="+state+"&ClaimNum="+claimNum,
					(listItems,next) => new ClearinghouseDeliveryList { Items=listItems,Next=next,ServerDateTime=DateTimeOffset.UtcNow });
			}
			if(method=="POST" && arrayParts.Length==4 && arrayParts[1]=="deliveries" && arrayParts[3]=="Send" && long.TryParse(arrayParts[2],out long deliveryNum)) {
				return SendDelivery(recordedRequest,deliveryNum);
			}
			if(method=="GET" && arrayParts.Length==3 && arrayParts[1]=="deliveries" && long.TryParse(arrayParts[2],out long deliveryNumGet)) {
				return GetDelivery(deliveryNumGet);//CH-RETRY
			}
			if(method=="POST" && arrayParts.Length==4 && arrayParts[1]=="deliveries" && arrayParts[3]=="Retry" && long.TryParse(arrayParts[2],out long deliveryNumRetry)) {
				return RetryDelivery(recordedRequest,deliveryNumRetry);//CH-RETRY
			}
			if(path.StartsWith("/clearinghouse/payers",StringComparison.Ordinal) && IsPayersDropped) {
				return (0,"","","",false,true);//CH-PAYERS: an API that does not answer
			}
			if(path.StartsWith("/clearinghouse/payers",StringComparison.Ordinal) && IsPayersForbidden) {
				return FakeApiServer.Problem(403,"not_granted","Not permitted.");
			}
			if(method=="POST" && path=="/clearinghouse/payers") {
				return CreatePayer(recordedRequest);//CH-PAYERS
			}
			if(method=="GET" && path=="/clearinghouse/payers") {
				//PAYERS-ONE: Q (part of the name) and PayerId (a payer ID the payer holds), as the specification filters them.
				string q=Uri.UnescapeDataString(dictQuery.GetValueOrDefault("Q","").Replace('+',' '));
				string payerIdQuery=Uri.UnescapeDataString(dictQuery.GetValueOrDefault("PayerId",""));
				//CH-PAYERCARRIER: CarrierNum, the payer that serves a carrier.
				long.TryParse(dictQuery.GetValueOrDefault("CarrierNum",""),out long carrierNumQuery);
				List<ClearinghousePayer> listPayersFound=ListPayers.Where(x => (q=="" || x.Name.Contains(q,StringComparison.OrdinalIgnoreCase))
					&& (payerIdQuery=="" || x.PayerIds.Any(y => string.Equals(y,payerIdQuery,StringComparison.OrdinalIgnoreCase)))
					&& (carrierNumQuery==0 || (x.CarrierNums??new List<long>()).Contains(carrierNumQuery))).ToList();
				listPayersFound.ForEach(FillCarrierValues);
				return Page(listPayersFound,dictQuery,"/api/v1/clearinghouse/payers?",
					(listItems,next) => new ClearinghousePayerList { Items=listItems,Next=next,ServerDateTime=DateTimeOffset.UtcNow });
			}
			if(method=="GET" && arrayParts.Length==4 && arrayParts[1]=="payers" && arrayParts[3]=="AttachmentRequirements"
				&& long.TryParse(arrayParts[2],out long payerNumRequirements))
			{
				return AnswerAttachmentRequirements(payerNumRequirements,dictQuery);//CH-ATTACH
			}
			if(arrayParts.Length==3 && arrayParts[1]=="payers" && long.TryParse(arrayParts[2],out long payerNum)) {
				ClearinghousePayer? clearinghousePayer=ListPayers.FirstOrDefault(x => x.PayerNum==payerNum);
				if(clearinghousePayer==null) {
					return FakeApiServer.Problem(404,"not_found","No such payer.");
				}
				if(method=="GET") {
					FillCarrierValues(clearinghousePayer);
					(int status,string body,string eTag,string contentType,bool isReplayed,bool isAbort) answer=FakeApiServer.Json(200,clearinghousePayer);
					string eTag=GetPayerETag(payerNum);
					if(PayerNumChangedAfterRead==payerNum) {
						PayerNumChangedAfterRead=0;
						_dictPayerVersions[payerNum]=GetPayerVersion(payerNum)+1;
					}
					return (answer.status,answer.body,eTag,answer.contentType,false,false);
				}
				if(method=="PUT") {
					string ifMatch=recordedRequest.GetHeader("If-Match");
					if(ifMatch=="") {
						return FakeApiServer.Problem(428,"precondition_required","If-Match is required.");
					}
					if(ifMatch!=GetPayerETag(payerNum)) {
						return FakeApiServer.Problem(412,"precondition_failed","The payer changed.");
					}
					//CH-PAYERS: every field of the update, a null clearing one, as the API's service takes them
					(int,string,string,string,bool,bool)? problem=ApplyPayerUpdate(clearinghousePayer,JsonNode.Parse(recordedRequest.Body)!.AsObject());
					if(problem!=null) {
						return problem.Value;
					}
					ListPayerUpdates.Add((payerNum,recordedRequest.Body));
					_dictPayerVersions[payerNum]=GetPayerVersion(payerNum)+1;
					(int status,string body,string eTag,string contentType,bool isReplayed,bool isAbort) answer=FakeApiServer.Json(200,clearinghousePayer);
					return (answer.status,answer.body,GetPayerETag(payerNum),answer.contentType,false,false);
				}
			}
			return null;
		}

		private (int,string,string,string,bool,bool) SendDelivery(RecordedRequest recordedRequest,long deliveryNum) {
			string key=recordedRequest.GetHeader("Idempotency-Key");
			if(key!="" && _dictSendsByKey.TryGetValue(key,out string? bodyReplayed)) {
				return (200,bodyReplayed,"","application/json; charset=utf-8",true,false);
			}
			ClearinghouseDelivery? clearinghouseDelivery=ListDeliveries.FirstOrDefault(x => x.DeliveryNum==deliveryNum);
			if(clearinghouseDelivery==null) {
				return FakeApiServer.Problem(404,"not_found","No such delivery.");
			}
			string channel="";
			if(recordedRequest.Body.Trim()!="") {
				channel=JsonSerializer.Deserialize<SendClearinghouseDeliveryRequest>(recordedRequest.Body,ApiJson.Options)?.Channel??"";
			}
			if(HashSetDeliveryNumsIncomplete.Contains(deliveryNum)) {
				return FakeApiServer.ProblemWithDetail(409,"attachments_incomplete",TITLE_INCOMPLETE,DETAIL_INCOMPLETE);
			}
			if(!clearinghouseDelivery.Parts.Any(x => x.State=="Held")) {
				return FakeApiServer.Problem(409,"not_held","This delivery is not held.");
			}
			if(channel!="" && (HashSetChannelsUnavailable.Contains(channel) || (channel=="Fax" && !IsFaxOk(clearinghouseDelivery.PayerNum??0)))) {
				return FakeApiServer.Problem(422,"channel_unavailable","The payer cannot take this claim that way.");
			}
			foreach(ClearinghouseDeliveryPart clearinghouseDeliveryPart in clearinghouseDelivery.Parts.Where(x => x.State=="Held")) {
				if(channel=="Mail") {
					clearinghouseDeliveryPart.Channel="Mail";
					clearinghouseDeliveryPart.State="AwaitingMail";
				}
				else if(channel=="Fax") {
					clearinghouseDeliveryPart.Channel="Fax";
					clearinghouseDeliveryPart.State="Sent";
					clearinghouseDeliveryPart.FaxNum=9000+deliveryNum;
				}
				else {
					clearinghouseDeliveryPart.State="Pending";
				}
			}
			clearinghouseDelivery.State=channel=="Mail" ? "AwaitingMail" : channel=="Fax" ? "Sent" : "Pending";
			ListSends.Add((deliveryNum,channel,key));
			string body=JsonSerializer.Serialize(clearinghouseDelivery,ApiJson.Options);
			if(key!="") {
				_dictSendsByKey[key]=body;
			}
			return (200,body,"","application/json; charset=utf-8",false,false);
		}

		private bool IsFaxOk(long payerNum) {
			ClearinghousePayerChannel? channelFax=ListPayers.FirstOrDefault(x => x.PayerNum==payerNum)?.Channels.FirstOrDefault(x => x.Channel=="Fax");
			return channelFax!=null && channelFax.State=="Ok" && channelFax.Transactions.Contains("Claims837");
		}

		///<summary>One page of a list, with Next written as the API writes it (null on the last page; the shared options leave nulls out).</summary>
		private static (int,string,string,string,bool,bool) Page<TItem,TList>(List<TItem> listAll,Dictionary<string,string> dictQuery,string pathNext,
			Func<List<TItem>,string?,TList> funcList) where TList:class
		{
			int offset=int.Parse(dictQuery.GetValueOrDefault("Offset","0"),CultureInfo.InvariantCulture);
			int limit=int.Parse(dictQuery.GetValueOrDefault("Limit","100"),CultureInfo.InvariantCulture);
			string? next=offset+limit<listAll.Count ? pathNext+"&Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture) : null;
			TList list=funcList(listAll.Skip(offset).Take(limit).ToList(),next);
			JsonObject jsonObject=JsonNode.Parse(JsonSerializer.Serialize(list,ApiJson.Options))!.AsObject();
			if(!jsonObject.ContainsKey("Next")) {
				jsonObject["Next"]=null;
			}
			return (200,jsonObject.ToJsonString(),"","application/json; charset=utf-8",false,false);
		}
	}
}

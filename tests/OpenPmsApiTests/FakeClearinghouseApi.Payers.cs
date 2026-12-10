// CH-PAYERS: the payers' settings and the payers the practice adds, in the fake OpenPMS API (docs/specs/clearinghouse-followups.md, section 5),
// as the API's service takes them: an update with If-Match carries only the fields it changes (null clears one; payer IDs only for a payer the
// practice added, else 422 payer_ids_fixed); a create replays the answer to the same Idempotency-Key and refuses a payer ID another payer has
// (409 payer_id_taken). The fax number lives on the Fax channel and the address on the Mail channel, as the API shows them. Numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsApi.Tests {
	public sealed partial class FakeClearinghouseApi {
		private readonly Dictionary<string,string> _dictCreatesByKey=new Dictionary<string,string>(StringComparer.Ordinal);

		///<summary>True: every payer route answers 403 not_granted. IsPayersDropped: they drop the connection (an API that does not answer).</summary>
		public bool IsPayersForbidden { get; set; }
		public bool IsPayersDropped { get; set; }
		///<summary>False: the capabilities leave out createClearinghousePayer (an API without Add).</summary>
		public bool IsPayerCreateServed { get; set; }=true;
		///<summary>Each update the fake carried out: the payer and the body as sent.</summary>
		public List<(long payerNum,string body)> ListPayerUpdates { get; }=new List<(long,string)>();
		///<summary>Each create the fake carried out (not the replays): the key and the body as sent.</summary>
		public List<(string key,string body)> ListPayerCreates { get; }=new List<(string,string)>();

		///<summary>Applies an update's fields to the payer, as the API's service; null when it took them, else the problem.</summary>
		private (int,string,string,string,bool,bool)? ApplyPayerUpdate(ClearinghousePayer clearinghousePayer,JsonObject jsonObject) {
			if(jsonObject.Count==0) {
				return FakeApiServer.Problem(400,"required","At least one field to change.");
			}
			if(jsonObject.ContainsKey("PayerIds")) {
				if(clearinghousePayer.IsPracticeAdded!=true) {
					return FakeApiServer.Problem(422,"payer_ids_fixed","Only a payer the practice added has its payer IDs set by hand");
				}
				List<string> listIds=jsonObject["PayerIds"]!.AsArray().Select(x => x!.GetValue<string>()).ToList();
				string? taken=listIds.FirstOrDefault(x => ListPayers.Any(y => y.PayerNum!=clearinghousePayer.PayerNum && y.PayerIds.Contains(x)));
				if(taken!=null) {
					return FakeApiServer.Problem(409,"payer_id_taken","A payer ID belongs to another payer");
				}
				clearinghousePayer.PayerIds=listIds;
			}
			if(jsonObject.ContainsKey("CarrierNums")) {
				clearinghousePayer.CarrierNums=jsonObject["CarrierNums"]!.AsArray().Select(x => x!.GetValue<long>()).ToList();
			}
			if(jsonObject.ContainsKey("FaxNumber")) {
				SetFaxChannel(clearinghousePayer,jsonObject["FaxNumber"]?.GetValue<string>());
			}
			if(jsonObject.ContainsKey("Address")) {
				ClearinghouseAddress? address=jsonObject["Address"]==null ? null : jsonObject["Address"]!.Deserialize<ClearinghouseAddress>(ApiJson.Options);
				SetMailChannel(clearinghousePayer,address??AddressCarrier);
			}
			if(jsonObject.ContainsKey("ChannelOrder")) {
				clearinghousePayer.ChannelOrder=jsonObject["ChannelOrder"]!.AsArray().Select(x => x!.GetValue<string>()).ToList();
			}
			if(jsonObject.ContainsKey("TaxId")) {
				clearinghousePayer.TaxId=jsonObject["TaxId"]?.GetValue<string>();
			}
			if(jsonObject.ContainsKey("Notes")) {
				clearinghousePayer.Notes=jsonObject["Notes"]?.GetValue<string>();
			}
			if(jsonObject.ContainsKey("ElectronicClaims")) {
				clearinghousePayer.ElectronicClaims=jsonObject["ElectronicClaims"]!.GetValue<string>();
			}
			return null;
		}

		///<summary>The address the fake's carriers give a payer whose own address is cleared (null: none).</summary>
		public ClearinghouseAddress? AddressCarrier { get; set; }

		private static void SetFaxChannel(ClearinghousePayer clearinghousePayer,string? faxNumber) {
			clearinghousePayer.Channels.RemoveAll(x => x.Channel=="Fax");
			if(!string.IsNullOrEmpty(faxNumber)) {
				clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Fax",State="Ok",FaxNumber=faxNumber,
					Transactions=new List<string> { "Claims837","Attachments" } });
			}
		}

		private static void SetMailChannel(ClearinghousePayer clearinghousePayer,ClearinghouseAddress? address) {
			clearinghousePayer.Channels.RemoveAll(x => x.Channel=="Mail");
			if(address!=null) {
				clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Mail",State="Ok",Address=address,
					Transactions=new List<string> { "Claims837" } });
			}
		}

		///<summary>createClearinghousePayer: replays a key's first answer; a payer ID another payer has is a 409.</summary>
		private (int,string,string,string,bool,bool) CreatePayer(RecordedRequest recordedRequest) {
			string key=recordedRequest.GetHeader("Idempotency-Key");
			if(key!="" && _dictCreatesByKey.TryGetValue(key,out string? bodyReplayed)) {
				return (201,bodyReplayed,"","application/json; charset=utf-8",true,false);
			}
			ClearinghousePayerCreate? clearinghousePayerCreate=JsonSerializer.Deserialize<ClearinghousePayerCreate>(recordedRequest.Body,ApiJson.Options);
			if(clearinghousePayerCreate==null || string.IsNullOrWhiteSpace(clearinghousePayerCreate.Name)) {
				return FakeApiServer.Problem(422,"invalid","The payer's name is required.");
			}
			List<string> listIds=clearinghousePayerCreate.PayerIds??new List<string>();
			if(listIds.Any(x => ListPayers.Any(y => y.PayerIds.Contains(x)))) {
				return FakeApiServer.Problem(409,"payer_id_taken","A payer ID belongs to another payer");
			}
			ClearinghousePayer clearinghousePayer=new ClearinghousePayer { PayerNum=(ListPayers.Count==0 ? 0 : ListPayers.Max(x => x.PayerNum))+1,
				Name=clearinghousePayerCreate.Name.Trim(),PayerIds=listIds,CarrierNums=clearinghousePayerCreate.CarrierNums??new List<long>(),
				TaxId=clearinghousePayerCreate.TaxId,Notes=clearinghousePayerCreate.Notes,IsPracticeAdded=true,ElectronicClaims="Held" };
			SetFaxChannel(clearinghousePayer,clearinghousePayerCreate.FaxNumber);
			SetMailChannel(clearinghousePayer,clearinghousePayerCreate.Address??AddressCarrier);
			ListPayers.Add(clearinghousePayer);
			ListPayerCreates.Add((key,recordedRequest.Body));
			string body=JsonSerializer.Serialize(clearinghousePayer,ApiJson.Options);
			if(key!="") {
				_dictCreatesByKey[key]=body;
			}
			return (201,body,GetPayerETag(clearinghousePayer.PayerNum),"application/json; charset=utf-8",false,false);
		}
	}
}

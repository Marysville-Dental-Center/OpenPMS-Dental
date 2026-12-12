// CH-PAYERS: the payers' settings and the payers the practice adds, in the fake OpenPMS API (docs/specs/clearinghouse-followups.md, section 5),
// as the API's service takes them: an update with If-Match carries only the fields it changes (null clears one; payer IDs only for a payer the
// practice added, else 422 payer_ids_fixed); a create replays the answer to the same Idempotency-Key and refuses a payer ID another payer has
// (409 payer_id_taken). The fax number lives on the Fax channel and the address on the Mail channel, as the API shows them. CH-PAYERCARRIER
// (docs/specs/consistency-fixes.md, section 2), as the service of spec 0f4313d: a payer with carriers takes its address and tax ID from them
// (422 from_carrier for a value sent, null always taken); its own values are cleared when it gains carriers, with the NeedsPerson alert
// payer_values_from_carrier.<PayerNum> when they differed from the carriers'; its Mail channel is Down when no carrier has a complete address.
// Numbers only.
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
			//CH-PAYERCARRIER (feature CarrierValues): a payer with carriers once the request is applied takes its address and tax ID from them;
			//a value sent for one is 422 from_carrier, null is always taken. A payer gaining carriers loses its own values.
			List<long> listCarrierNumsAfter=jsonObject.ContainsKey("CarrierNums")
				? jsonObject["CarrierNums"]!.AsArray().Select(x => x!.GetValue<long>()).ToList()
				: clearinghousePayer.CarrierNums??new List<long>();
			if(listCarrierNumsAfter.Count>0 && ((jsonObject.ContainsKey("Address") && jsonObject["Address"]!=null)
				|| (jsonObject.ContainsKey("TaxId") && jsonObject["TaxId"]!=null)))
			{
				return FakeApiServer.Problem(422,"from_carrier","A payer with carriers takes its claims address and tax ID from its carriers.");
			}
			bool isGainingCarriers=(clearinghousePayer.CarrierNums??new List<long>()).Count==0 && listCarrierNumsAfter.Count>0;
			//The own values before the request (its null Address and TaxId clear them too), for the alert.
			ClearinghouseAddress? addressOwn=clearinghousePayer.Channels.Find(x => x.Channel=="Mail")?.Address;
			string? taxIdOwn=clearinghousePayer.TaxId;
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
				SetMailChannel(clearinghousePayer,address);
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
			if(isGainingCarriers) {
				bool isDiffering=(addressOwn!=null && !IsSameAddress(addressOwn,AddressCarrier)) || (taxIdOwn!=null && taxIdOwn!=TaxIdCarrier);
				CountValuesCleared++;
				if(isDiffering) {
					ListAlertCodes.Add("payer_values_from_carrier."+clearinghousePayer.PayerNum);
				}
				clearinghousePayer.TaxId=null;
			}
			if(listCarrierNumsAfter.Count>0) {
				SetMailChannelFromCarriers(clearinghousePayer);
			}
			FillCarrierValues(clearinghousePayer);
			return null;
		}

		///<summary>CH-PAYERCARRIER: how many times a payer gaining carriers had its own address and tax ID cleared.</summary>
		public int CountValuesCleared { get; private set; }

		///<summary>The address the fake's carriers give a payer whose own address is cleared (null: none has a complete one).</summary>
		public ClearinghouseAddress? AddressCarrier { get; set; }
		///<summary>The tax ID the fake's carriers give a payer with carriers (null: none has nine digits).</summary>
		public string? TaxIdCarrier { get; set; }
		///<summary>The NeedsPerson alert codes the fake raised (payer_values_from_carrier.<PayerNum>).</summary>
		public List<string> ListAlertCodes { get; }=new List<string>();

		private static bool IsSameAddress(ClearinghouseAddress address,ClearinghouseAddress? addressOther) {
			return addressOther!=null && address.Address==addressOther.Address && (address.Address2??"")==(addressOther.Address2??"")
				&& address.City==addressOther.City && address.State==addressOther.State && address.Zip==addressOther.Zip;
		}

		public const string FeatureCarrierValues="CarrierValues";

		///<summary>The read-only AddressFrom, TaxIdFrom and TaxIdInUse as the service fills them: from the carriers for a payer with carriers (None
		///when none has the value), from the payer's own for one without (None when it has none).</summary>
		private void FillCarrierValues(ClearinghousePayer clearinghousePayer) {
			bool hasCarriers=(clearinghousePayer.CarrierNums??new List<long>()).Count>0;
			if(hasCarriers) {
				clearinghousePayer.AddressFrom=AddressCarrier==null ? "None" : "Carrier";
				clearinghousePayer.TaxIdFrom=TaxIdCarrier==null ? "None" : "Carrier";
				clearinghousePayer.TaxIdInUse=TaxIdCarrier;
				return;
			}
			bool hasAddressOwn=clearinghousePayer.Channels.Any(x => x.Channel=="Mail" && x.Address!=null);
			clearinghousePayer.AddressFrom=hasAddressOwn ? "Payer" : "None";
			clearinghousePayer.TaxIdFrom=clearinghousePayer.TaxId==null ? "None" : "Payer";
			clearinghousePayer.TaxIdInUse=clearinghousePayer.TaxId;
		}

		///<summary>A payer with carriers: mailed to the carriers' address, or its Mail channel Down when none has a complete one.</summary>
		private void SetMailChannelFromCarriers(ClearinghousePayer clearinghousePayer) {
			if(AddressCarrier!=null) {
				SetMailChannel(clearinghousePayer,AddressCarrier);
				return;
			}
			clearinghousePayer.Channels.RemoveAll(x => x.Channel=="Mail");
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Mail",State="Down",
				StateDetail="No carrier of this payer has a complete address; set it in Edit Carrier.",Transactions=new List<string> { "Claims837" } });
		}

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
			if((clearinghousePayerCreate.CarrierNums??new List<long>()).Count>0 && (clearinghousePayerCreate.Address!=null || clearinghousePayerCreate.TaxId!=null)) {
				return FakeApiServer.Problem(422,"from_carrier","A payer with carriers takes its claims address and tax ID from its carriers.");//CH-PAYERCARRIER
			}
			if(listIds.Any(x => ListPayers.Any(y => y.PayerIds.Contains(x)))) {
				return FakeApiServer.Problem(409,"payer_id_taken","A payer ID belongs to another payer");
			}
			ClearinghousePayer clearinghousePayer=new ClearinghousePayer { PayerNum=(ListPayers.Count==0 ? 0 : ListPayers.Max(x => x.PayerNum))+1,
				Name=clearinghousePayerCreate.Name.Trim(),PayerIds=listIds,CarrierNums=clearinghousePayerCreate.CarrierNums??new List<long>(),
				TaxId=clearinghousePayerCreate.TaxId,Notes=clearinghousePayerCreate.Notes,IsPracticeAdded=true,ElectronicClaims="Held" };
			SetFaxChannel(clearinghousePayer,clearinghousePayerCreate.FaxNumber);
			if(clearinghousePayer.CarrierNums.Count>0) {
				SetMailChannelFromCarriers(clearinghousePayer);
			}
			else {
				SetMailChannel(clearinghousePayer,clearinghousePayerCreate.Address);
			}
			FillCarrierValues(clearinghousePayer);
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

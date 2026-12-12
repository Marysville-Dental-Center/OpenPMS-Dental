// CH-PAYERS: the payers' settings and the payers the practice adds, in the fake OpenPMS API (docs/specs/clearinghouse-followups.md, section 5),
// as the API's service takes them: an update with If-Match carries only the fields it changes (null clears one; payer IDs only for a payer the
// practice added, else 422 payer_ids_fixed); a create replays the answer to the same Idempotency-Key and refuses a payer ID another payer has
// (409 payer_id_taken). The fax number lives on the Fax channel and the address on the Mail channel, as the API shows them. CH-PAYERCARRIER
// (docs/specs/consistency-fixes.md, section 2), as the service of spec 0f4313d: a payer with carriers takes its address and tax ID from them
// (422 from_carrier for a value sent, null always taken); its own values are cleared when it gains carriers, with the NeedsPerson alert
// payer_values_from_carrier.<PayerNum> when they differed from the carriers'; its Mail channel is Down when no carrier has a complete address.
// F2b (docs/port-notes/CH-PAYERCARRIER.md), as the service 503604e of spec 9b81d96 (its Payers::in_use): the values in use from the fake's
// carriers (ListCarriers) by the service's rule, the carrier each comes from and whether the carriers differ. Numbers only.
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
				ClearinghouseAddress? addressCarrier=GetCarrierAddressInUse(listCarrierNumsAfter,out _);
				string? taxIdCarrier=GetCarrierTaxIdInUse(listCarrierNumsAfter,out _);
				bool isDiffering=(addressOwn!=null && !IsSameAddress(addressOwn,addressCarrier)) || (taxIdOwn!=null && taxIdOwn!=taxIdCarrier);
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

		///<summary>F2b: the carriers of the practice database as the fake's service reads them (the carrier's name, claims address and TIN), by
		///CarrierNum. A payer's carrier that is not here has no address and no tax ID.</summary>
		public List<OpenPmsDentalBusiness.Carrier> ListCarriers { get; }=new List<OpenPmsDentalBusiness.Carrier>();
		///<summary>F2b: false answers as the service of spec 0f4313d (cf674f6), before 9b81d96 (503604e): no AddressInUse, AddressCarrierNum,
		///TaxIdCarrierNum, AddressesDiffer or TaxIdsDiffer, and no feature CarrierValuesInUse.</summary>
		public bool IsCarrierValuesInUseServed { get; set; }=true;
		///<summary>The NeedsPerson alert codes the fake raised (payer_values_from_carrier.<PayerNum>).</summary>
		public List<string> ListAlertCodes { get; }=new List<string>();

		private static bool IsSameAddress(ClearinghouseAddress address,ClearinghouseAddress? addressOther) {
			return addressOther!=null && address.Address==addressOther.Address && (address.Address2??"")==(addressOther.Address2??"")
				&& address.City==addressOther.City && address.State==addressOther.State && address.Zip==addressOther.Zip;
		}

		public const string FeatureCarrierValues="CarrierValues";
		public const string FeatureCarrierValuesInUse="CarrierValuesInUse";

		///<summary>The payer's carriers the fake knows, by CarrierNum.</summary>
		private List<OpenPmsDentalBusiness.Carrier> GetPayerCarriers(List<long> listCarrierNums) {
			return ListCarriers.Where(x => listCarrierNums.Contains(x.CarrierNum)).OrderBy(x => x.CarrierNum).ToList();
		}

		///<summary>The service's complete claims address (service 503604e, Payers::in_use): a name, a street line, a city, a two-letter state and a
		///ZIP of 5 or 9 digits (00000-0000 or 000000000).</summary>
		private static bool IsAddressComplete(OpenPmsDentalBusiness.Carrier carrier) {
			string zip=(carrier.Zip??"").Trim();
			if(zip.Length==10 && zip[5]=='-') {
				zip=zip.Remove(5,1);
			}
			bool isZip=(zip.Length==5 || zip.Length==9) && zip.All(char.IsAsciiDigit);
			return (carrier.CarrierName??"").Trim()!="" && (carrier.Address??"").Trim()!="" && (carrier.City??"").Trim()!=""
				&& (carrier.State??"").Trim().Length==2 && isZip;
		}

		///<summary>The service's rule: the first of the carriers by CarrierNum with a complete address, named after the carrier; null when none is.
		///</summary>
		private ClearinghouseAddress? GetCarrierAddressInUse(List<long> listCarrierNums,out long carrierNum) {
			OpenPmsDentalBusiness.Carrier? carrier=GetPayerCarriers(listCarrierNums).FirstOrDefault(IsAddressComplete);
			carrierNum=carrier?.CarrierNum??0;
			if(carrier==null) {
				return null;
			}
			return new ClearinghouseAddress { Name=carrier.CarrierName.Trim(),Address=carrier.Address.Trim(),
				Address2=string.IsNullOrWhiteSpace(carrier.Address2) ? null : carrier.Address2.Trim(),City=carrier.City.Trim(),State=carrier.State.Trim(),
				Zip=carrier.Zip.Trim() };
		}

		///<summary>The service's rule: the first of the carriers by CarrierNum with a nine-digit tax ID; null when none has one.</summary>
		private string? GetCarrierTaxIdInUse(List<long> listCarrierNums,out long carrierNum) {
			OpenPmsDentalBusiness.Carrier? carrier=GetPayerCarriers(listCarrierNums).FirstOrDefault(x => GetTaxIdKey(x).Length==9 && GetTaxIdKey(x).All(char.IsAsciiDigit));
			carrierNum=carrier?.CarrierNum??0;
			return carrier==null ? null : GetTaxIdKey(carrier);
		}

		///<summary>A tax ID compared as the specification compares it: hyphens and spaces dropped.</summary>
		private static string GetTaxIdKey(OpenPmsDentalBusiness.Carrier carrier) {
			return (carrier.TIN??"").Replace("-","").Replace(" ","");
		}

		///<summary>An address compared as the specification compares it: the street lines, city, state and ZIP, ignoring case, spaces at either end
		///and repeated spaces.</summary>
		private static string GetAddressKey(OpenPmsDentalBusiness.Carrier carrier) {
			static string Clean(string? text) {
				return string.Join(" ",(text??"").Split(' ',StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
			}
			return string.Join("\n",Clean(carrier.Address),Clean(carrier.Address2),Clean(carrier.City),Clean(carrier.State),Clean(carrier.Zip));
		}

		///<summary>The read-only AddressFrom, TaxIdFrom and TaxIdInUse as the service fills them: from the carriers for a payer with carriers (None
		///when none has the value), from the payer's own for one without (None when it has none). F2b, as the service of spec 9b81d96:
		///AddressInUse, AddressCarrierNum and TaxIdCarrierNum (null when the value is the payer's own or there is none), AddressesDiffer and
		///TaxIdsDiffer; left out while IsCarrierValuesInUseServed is false.</summary>
		private void FillCarrierValues(ClearinghousePayer clearinghousePayer) {
			List<long> listCarrierNums=clearinghousePayer.CarrierNums??new List<long>();
			bool hasCarriers=listCarrierNums.Count>0;
			ClearinghouseAddress? addressInUse;
			long addressCarrierNum=0;
			long taxIdCarrierNum=0;
			if(hasCarriers) {
				addressInUse=GetCarrierAddressInUse(listCarrierNums,out addressCarrierNum);
				clearinghousePayer.AddressFrom=addressInUse==null ? "None" : "Carrier";
				clearinghousePayer.TaxIdInUse=GetCarrierTaxIdInUse(listCarrierNums,out taxIdCarrierNum);
				clearinghousePayer.TaxIdFrom=clearinghousePayer.TaxIdInUse==null ? "None" : "Carrier";
			}
			else {
				addressInUse=clearinghousePayer.Channels.FirstOrDefault(x => x.Channel=="Mail" && x.Address!=null)?.Address;
				clearinghousePayer.AddressFrom=addressInUse!=null ? "Payer" : "None";
				clearinghousePayer.TaxIdFrom=clearinghousePayer.TaxId==null ? "None" : "Payer";
				clearinghousePayer.TaxIdInUse=clearinghousePayer.TaxId;
			}
			if(!IsCarrierValuesInUseServed) {
				clearinghousePayer.AddressInUse=null;
				clearinghousePayer.AddressCarrierNum=null;
				clearinghousePayer.TaxIdCarrierNum=null;
				clearinghousePayer.AddressesDiffer=null;
				clearinghousePayer.TaxIdsDiffer=null;
				return;
			}
			List<OpenPmsDentalBusiness.Carrier> listCarriers=GetPayerCarriers(listCarrierNums);
			clearinghousePayer.AddressInUse=addressInUse;
			clearinghousePayer.AddressCarrierNum=addressCarrierNum==0 ? (long?)null : addressCarrierNum;
			clearinghousePayer.TaxIdCarrierNum=taxIdCarrierNum==0 ? (long?)null : taxIdCarrierNum;
			clearinghousePayer.AddressesDiffer=listCarriers.Where(IsAddressComplete).Select(GetAddressKey).Distinct(StringComparer.Ordinal).Count()>1;
			clearinghousePayer.TaxIdsDiffer=listCarriers.Select(GetTaxIdKey).Where(x => x!="").Distinct(StringComparer.Ordinal).Count()>1;
		}

		///<summary>A payer with carriers: mailed to the carriers' address in use, or its Mail channel Down when none has a complete one.</summary>
		private void SetMailChannelFromCarriers(ClearinghousePayer clearinghousePayer) {
			ClearinghouseAddress? addressCarrier=GetCarrierAddressInUse(clearinghousePayer.CarrierNums??new List<long>(),out _);
			if(addressCarrier!=null) {
				SetMailChannel(clearinghousePayer,addressCarrier);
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

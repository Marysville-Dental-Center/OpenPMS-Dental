// CH-PAYERS (docs/specs/clearinghouse-followups.md, section 5): a clearinghouse payer's settings as Edit Payer shows them, and the payers the
// practice adds. The payer as staff edit it (PayerEdit), read from the API's payer and checked whole before anything is sent; an update carries
// only the fields that changed (with If-Match; a 412 says someone changed the payer meanwhile), a new payer one Idempotency-Key per window.
// Kept out of the window so it is testable without one. What the API returns is shown as text and bounded as the schema bounds it.
// CH-PAYERCARRIER (docs/specs/consistency-fixes.md, section 2): the carriers in Edit Carrier are the one record of a payer's claims address and tax
// ID. For a payer with carriers both are shown as the API uses them and never sent; they are typed only for a payer with no carrier. Adding
// carriers to a payer with typed ones asks first and sends both as null. F2b (docs/port-notes/CH-PAYERCARRIER.md): the values in use are the
// API's (ClearinghousePayer's AddressInUse, TaxIdInUse, the carrier each comes from, whether the carriers differ; spec 9b81d96), only worded
// here: the program keeps no copy of the rule.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>F2b: a payer's claims address and tax ID in use as the OpenPMS API gave them on its payer (spec 9b81d96), copied, nothing worked
	///out: AddressInUse, AddressCarrierNum, AddressesDiffer, TaxIdInUse, TaxIdCarrierNum, TaxIdsDiffer; and the carriers they describe.</summary>
	public sealed class PayerInUse {
		///<summary>The payer's carriers as the API saved them (CarrierNums), in its order.</summary>
		public List<long> ListCarrierNums=new List<long>();
		///<summary>AddressInUse; null when there is none (or the API does not give it, IsAddressNotServed).</summary>
		public ClearinghouseAddress? Address;
		///<summary>AddressCarrierNum: the carrier the address comes from; 0 when the API names none.</summary>
		public long AddressCarrierNum;
		///<summary>AddressesDiffer (false when the API leaves it out).</summary>
		public bool IsAddressesDiffer;
		///<summary>TaxIdInUse; "" when there is none.</summary>
		public string TaxId="";
		///<summary>TaxIdCarrierNum: the carrier the tax ID comes from; 0 when the API names none.</summary>
		public long TaxIdCarrierNum;
		///<summary>TaxIdsDiffer (false when the API leaves it out).</summary>
		public bool IsTaxIdsDiffer;
		///<summary>A payer with carriers and an API older than spec 9b81d96 (its capabilities do not list CarrierValuesInUse): no address in use or
		///carrier is given, and none is worked out.</summary>
		public bool IsAddressNotServed;
		///<summary>As IsAddressNotServed, for the carrier the tax ID comes from (TaxIdInUse is given since spec 0f4313d).</summary>
		public bool IsTaxIdCarrierNotServed;
	}

	///<summary>A payer as Edit Payer edits it. The fax number is its 10 digits ("" for none). The address and tax ID typed are the payer's own, only
	///for a payer with no carrier; a payer with carriers takes both from them (the API's values in use, PayerInUse, shown read only).</summary>
	public sealed class PayerEdit {
		public long PayerNum;
		public string Name="";
		public List<string> ListPayerIds=new List<string>();
		public List<long> ListCarrierNums=new List<long>();
		public string FaxDigits="";
		public string Address="";
		public string Address2="";
		public string City="";
		public string State="";
		public string Zip="";
		///<summary>The channels the API offers for the payer, in the practice's order.</summary>
		public List<string> ListChannelOrder=new List<string>();
		public string TaxId="";
		public string Notes="";
		public bool IsAutomatic;
		public bool IsPracticeAdded;
		///<summary>Each channel as the API wrote it ("Fax: Disabled - why"), read only.</summary>
		public List<string> ListChannelLines=new List<string>();

		///<summary>CH-PAYERCARRIER: the payer has carriers, which give its address and tax ID.</summary>
		public bool HasCarriers() {
			return ListCarrierNums.Count>0;
		}

		public PayerEdit Copy() {
			PayerEdit payerEdit=(PayerEdit)MemberwiseClone();
			payerEdit.ListPayerIds=new List<string>(ListPayerIds);
			payerEdit.ListCarrierNums=new List<long>(ListCarrierNums);
			payerEdit.ListChannelOrder=new List<string>(ListChannelOrder);
			payerEdit.ListChannelLines=new List<string>(ListChannelLines);
			return payerEdit;
		}
	}

	public static class OpenPmsApiPayers {
		public const int MaxNameLength=100;
		public const int MaxPayerIdLength=20;
		public const int MaxAddressLineLength=100;
		public const int MaxNotesLength=1000;
		public const string MessagePayerChanged="Someone changed this payer meanwhile. It was reloaded; make your changes again.";
		public const string MessageNameRequired="Please enter the payer's name (at most 100 characters).";
		public const string MessagePayerIdsInvalid="Payer IDs are letters and digits, at most 20 each, separated by commas, none twice.";
		public const string MessageFaxInvalid="The claims fax number is a 10-digit phone number.";
		public const string MessageAddressInvalid="The claims mailing address needs a street address and a city (at most 100 characters each), a two-letter "
			+"state and a ZIP code of 5 or 9 digits.";
		public const string MessageTaxIdInvalid="The tax ID is nine digits (00-0000000).";
		public const string MessageNotesTooLong="The notes are at most 1000 characters.";
		public const string MessageTextInvalid="A field holds a character that cannot be sent (a tab or other control character).";
		public const string MessageCreateNeedsRoute="A payer the practice adds needs a claims fax number or a claims mailing address, and payer IDs or "
			+"carriers, so its claims can be routed.";
		//CH-PAYERCARRIER: the address and tax ID from the carriers.
		public const string MessageFromCarrier="A payer with carriers takes its claims address and tax ID from its carriers: change them in Edit Carrier.";
		public const string MessageCarriersAdded="This payer's address and tax ID will come from its carriers in Edit Carrier. Copy anything you still "
			+"need into Edit Carrier.";
		public const string MessageNoCarrierAddress="No carrier of this payer has a complete address: set it in Edit Carrier.";
		public const string MessageNoCarrierTaxId="No carrier of this payer has a tax ID: set it in Edit Carrier.";
		public const string MessageMailedToOwnCarrier="A claim is mailed to its own carrier's address.";
		public const string MessageAddressTypedHere="This payer has no carriers: type its claims address below.";
		public const string MessageAddressFromCarriers="A payer with carriers takes its address from them.";
		public const string MessageTaxIdTypedHere="A payer with carriers takes its tax ID from them.";
		public const string MessageClaimsFollowElectId="Claims follow the electronic ID on each claim.";
		public const string MessageNoCarriers="No carriers: the claims address and tax ID are typed here.";
		//F2b: the carriers chosen are not saved yet, or the API does not give the values in use yet; never worked out by the program.
		public const string MessageAddressAfterSave="The address in use with these carriers is shown after Save.";
		public const string MessageTaxIdAfterSave="The tax ID in use with these carriers is shown after Save.";
		public const string MessageAddressNotServed="The address in use is shown once the OpenPMS API is updated.";
		public const string MessageTaxIdCarrierNotServed="Its carrier is shown once the OpenPMS API is updated.";
		public const string MessageTaxIdNotServed="The tax ID in use is shown once the OpenPMS API is updated.";
		///<summary>A carrier's name as a line names it, at most this many characters.</summary>
		public const int MaxCarrierNameShown=40;

		///<summary>The key of one Add Payer window (opms-payer-{guid}): made when the window opens, so OK pressed again after a dropped connection
		///replays the first answer instead of adding the payer twice.</summary>
		public static string MakeCreateKey() {
			return "opms-payer-"+Guid.NewGuid().ToString("N");
		}

		///<summary>The payer as Edit Payer edits it. A payer with no carrier shows its own mail address and tax ID, typed; one with carriers none of
		///its own (an own value the API still holds is neither shown nor sent: the API clears it; the values in use are GetInUse's).</summary>
		public static PayerEdit FromPayer(ClearinghousePayer clearinghousePayer) {
			PayerEdit payerEdit=new PayerEdit();
			payerEdit.PayerNum=clearinghousePayer.PayerNum;
			payerEdit.Name=clearinghousePayer.Name;
			payerEdit.ListPayerIds=new List<string>(clearinghousePayer.PayerIds);
			payerEdit.ListCarrierNums=new List<long>(clearinghousePayer.CarrierNums??new List<long>());
			ClearinghousePayerChannel? channelFax=clearinghousePayer.Channels.FirstOrDefault(x => x.Channel==ClearinghouseApiClient.ChannelFax);
			payerEdit.FaxDigits=GetFaxDigits(channelFax?.FaxNumber);
			ClearinghouseAddress? addressMail=clearinghousePayer.Channels.FirstOrDefault(x => x.Channel==ClearinghouseApiClient.ChannelMail)?.Address;
			if(!payerEdit.HasCarriers() && addressMail!=null) {
				payerEdit.Address=addressMail.Address;
				payerEdit.Address2=addressMail.Address2??"";
				payerEdit.City=addressMail.City;
				payerEdit.State=addressMail.State;
				payerEdit.Zip=addressMail.Zip;
			}
			payerEdit.ListChannelOrder=GetChannelOrder(clearinghousePayer);
			payerEdit.TaxId=payerEdit.HasCarriers() ? "" : clearinghousePayer.TaxId??"";
			payerEdit.Notes=clearinghousePayer.Notes??"";
			payerEdit.IsAutomatic=clearinghousePayer.ElectronicClaims==ClearinghouseApiClient.ElectronicClaimsAutomatic;
			payerEdit.IsPracticeAdded=clearinghousePayer.IsPracticeAdded==true;
			payerEdit.ListChannelLines=clearinghousePayer.Channels.Select(GetChannelLine).ToList();
			return payerEdit;
		}

		///<summary>A new payer the practice adds: no channels until the API has its fax number or address.</summary>
		public static PayerEdit MakeNew() {
			return new PayerEdit { IsPracticeAdded=true };
		}

		///<summary>"Fax: Disabled - why", as the API wrote it, bounded.</summary>
		public static string GetChannelLine(ClearinghousePayerChannel clearinghousePayerChannel) {
			string line=Bound(clearinghousePayerChannel.Channel,20)+": "+Bound(clearinghousePayerChannel.State,20);
			if(!string.IsNullOrWhiteSpace(clearinghousePayerChannel.StateDetail)) {
				line+=" - "+Bound(clearinghousePayerChannel.StateDetail!,300);
			}
			return line;
		}

		///<summary>Text from the API, shown as text: control characters dropped and cut at max characters.</summary>
		private static string Bound(string text,int max) {
			string clean=new string(text.Where(x => !char.IsControl(x)).ToArray()).Trim();
			return clean.Length<=max ? clean : clean.Substring(0,max);
		}

		///<summary>The channels the API offers for the payer, in the practice's order (ChannelOrder; default electronic, fax, mail); an offered
		///channel the order leaves out comes last.</summary>
		public static List<string> GetChannelOrder(ClearinghousePayer clearinghousePayer) {
			List<string> listOffered=clearinghousePayer.Channels.Select(x => x.Channel).Distinct().ToList();
			List<string> listOrder=clearinghousePayer.ChannelOrder==null || clearinghousePayer.ChannelOrder.Count==0
				? new List<string> { ClearinghouseApiClient.ChannelElectronic,ClearinghouseApiClient.ChannelFax,ClearinghouseApiClient.ChannelMail }
				: clearinghousePayer.ChannelOrder;
			List<string> listResult=listOrder.Where(listOffered.Contains).Distinct().ToList();
			listResult.AddRange(listOffered.Where(x => !listResult.Contains(x)));
			return listResult;
		}

		///<summary>The order sent: the offered channels as staff ordered them, then the others of the payer's order as they were.</summary>
		public static List<string> GetChannelOrderToSend(List<string> listOrderEdited,List<string>? listOrderApi) {
			List<string> listAll=listOrderApi==null || listOrderApi.Count==0
				? new List<string> { ClearinghouseApiClient.ChannelElectronic,ClearinghouseApiClient.ChannelFax,ClearinghouseApiClient.ChannelMail }
				: listOrderApi;
			List<string> listResult=new List<string>(listOrderEdited);
			listResult.AddRange(listAll.Where(x => !listResult.Contains(x)));
			return listResult;
		}

		///<summary>Moves a channel up (-1) or down (+1) in the order; nothing at either end.</summary>
		public static void MoveChannel(List<string> listOrder,int index,int step) {
			int indexNew=index+step;
			if(index<0 || index>=listOrder.Count || indexNew<0 || indexNew>=listOrder.Count) {
				return;
			}
			(listOrder[index],listOrder[indexNew])=(listOrder[indexNew],listOrder[index]);
		}

		///<summary>The 10 digits of an E.164 number in the North American plan (+1 and ten digits); "" for none or any other.</summary>
		public static string GetFaxDigits(string? e164) {
			if(string.IsNullOrEmpty(e164)) {
				return "";
			}
			string digits=new string(e164.Where(char.IsDigit).ToArray());
			if(e164.StartsWith("+1",StringComparison.Ordinal) && digits.Length==11) {
				return digits.Substring(1);
			}
			return digits.Length==10 ? digits : "";
		}

		///<summary>A fax number typed as 10 digits (spaces, dashes, dots and brackets allowed, and a leading 1), as E.164 (+1 and the digits); ""
		///typed is no number (null). False when it is not one.</summary>
		public static bool TryParseFax(string typed,out string? e164) {
			e164=null;
			string text=typed.Trim();
			if(text=="") {
				return true;
			}
			if(text.Any(x => !char.IsDigit(x) && " -.()+".IndexOf(x)<0)) {
				return false;
			}
			string digits=new string(text.Where(char.IsDigit).ToArray());
			if(digits.Length==11 && digits[0]=='1') {
				digits=digits.Substring(1);
			}
			if(digits.Length!=10 || digits[0]=='0' || digits[0]=='1') {
				return false;
			}
			e164="+1"+digits;
			return true;
		}

		///<summary>Payer IDs typed with commas: each letters and digits, at most 20, none twice. False when one is not.</summary>
		public static bool TryParsePayerIds(string typed,out List<string> listPayerIds) {
			listPayerIds=new List<string>();
			foreach(string part in typed.Split(',')) {
				string id=part.Trim().ToUpperInvariant();
				if(id=="") {
					continue;
				}
				if(id.Length>MaxPayerIdLength || !id.All(x => (x>='A' && x<='Z') || (x>='0' && x<='9')) || listPayerIds.Contains(id)) {
					listPayerIds=new List<string>();
					return false;
				}
				listPayerIds.Add(id);
			}
			return true;
		}

		///<summary>The tax ID as nine digits ("" for none; a hyphen after the second digit dropped). False when it is not one.</summary>
		public static bool TryParseTaxId(string typed,out string taxId) {
			taxId="";
			string text=typed.Trim();
			if(text=="") {
				return true;
			}
			if(text.Length==10 && text[2]=='-') {
				text=text.Remove(2,1);
			}
			if(text.Length!=9 || !text.All(x => x>='0' && x<='9')) {
				return false;
			}
			taxId=text;
			return true;
		}

		///<summary>A ZIP code of 5 or 9 digits (12345 or 12345-6789).</summary>
		public static bool IsZipValid(string zip) {
			string text=zip.Trim();
			if(text.Length==10 && text[5]=='-') {
				text=text.Remove(5,1);
			}
			return (text.Length==5 || text.Length==9) && text.All(x => x>='0' && x<='9');
		}

		///<summary>What is wrong with the payer as typed, refused whole ("" when nothing): the lengths and forms of the schema.</summary>
		public static string Validate(PayerEdit payerEdit,bool isCreate) {
			string[] arrayTexts={ payerEdit.Name,payerEdit.FaxDigits,payerEdit.Address,payerEdit.Address2,payerEdit.City,payerEdit.State,payerEdit.Zip,
				payerEdit.TaxId };
			if(arrayTexts.Any(x => x.Any(char.IsControl)) || payerEdit.Notes.Any(x => char.IsControl(x) && x!='\r' && x!='\n')) {
				return MessageTextInvalid;
			}
			if(isCreate && (payerEdit.Name.Trim()=="" || payerEdit.Name.Trim().Length>MaxNameLength)) {
				return MessageNameRequired;
			}
			if(!TryParseFax(payerEdit.FaxDigits,out string? e164)) {
				return MessageFaxInvalid;
			}
			if(payerEdit.HasCarriers() && (IsAddressTyped(payerEdit) || payerEdit.TaxId.Trim()!="")) {
				return MessageFromCarrier;//CH-PAYERCARRIER: the carriers give both
			}
			if(IsAddressTyped(payerEdit)) {
				if(payerEdit.Address.Trim()=="" || payerEdit.City.Trim()=="" || payerEdit.Address.Trim().Length>MaxAddressLineLength
					|| payerEdit.Address2.Trim().Length>MaxAddressLineLength || payerEdit.City.Trim().Length>MaxAddressLineLength
					|| payerEdit.State.Trim().Length!=2 || !payerEdit.State.Trim().All(char.IsLetter) || !IsZipValid(payerEdit.Zip))
				{
					return MessageAddressInvalid;
				}
			}
			if(!TryParseTaxId(payerEdit.TaxId,out _)) {
				return MessageTaxIdInvalid;
			}
			if(payerEdit.Notes.Trim().Length>MaxNotesLength) {
				return MessageNotesTooLong;
			}
			//A payer with carriers is mailed at their address; one without needs a fax number or its own address.
			if(isCreate && ((e164==null && !payerEdit.HasCarriers() && !IsAddressTyped(payerEdit))
				|| (payerEdit.ListPayerIds.Count==0 && !payerEdit.HasCarriers())))
			{
				return MessageCreateNeedsRoute;
			}
			return "";
		}

		///<summary>Any field of the payer's own address typed.</summary>
		private static bool IsAddressTyped(PayerEdit payerEdit) {
			return payerEdit.Address.Trim()!="" || payerEdit.Address2.Trim()!="" || payerEdit.City.Trim()!="" || payerEdit.State.Trim()!=""
				|| payerEdit.Zip.Trim()!="";
		}

		///<summary>The payer's own address as typed (Validate first); null for a payer with carriers (theirs is used) or none typed.
		///name: the payer's name, the address's first line.</summary>
		public static ClearinghouseAddress? GetAddress(PayerEdit payerEdit) {
			if(payerEdit.HasCarriers() || !IsAddressTyped(payerEdit)) {
				return null;
			}
			string zip=payerEdit.Zip.Trim();
			return new ClearinghouseAddress {
				Name=payerEdit.Name.Trim().Length>MaxAddressLineLength ? payerEdit.Name.Trim().Substring(0,MaxAddressLineLength) : payerEdit.Name.Trim(),
				Address=payerEdit.Address.Trim(),
				Address2=payerEdit.Address2.Trim()=="" ? null : payerEdit.Address2.Trim(),
				City=payerEdit.City.Trim(),
				State=payerEdit.State.Trim().ToUpperInvariant(),
				Zip=zip.Length==9 ? zip.Substring(0,5)+"-"+zip.Substring(5) : zip,
			};
		}

		private static bool IsSameAddress(ClearinghouseAddress address1,ClearinghouseAddress address2) {
			return string.Equals(address1.Address.Trim(),address2.Address.Trim(),StringComparison.OrdinalIgnoreCase)
				&& string.Equals((address1.Address2??"").Trim(),(address2.Address2??"").Trim(),StringComparison.OrdinalIgnoreCase)
				&& string.Equals(address1.City.Trim(),address2.City.Trim(),StringComparison.OrdinalIgnoreCase)
				&& string.Equals(address1.State.Trim(),address2.State.Trim(),StringComparison.OrdinalIgnoreCase)
				&& string.Equals(address1.Zip.Trim(),address2.Zip.Trim(),StringComparison.OrdinalIgnoreCase);
		}

		///<summary>The payer's own tax ID as sent: nine digits, "" for none or for a payer with carriers (theirs is used).</summary>
		private static string GetTaxIdToSend(PayerEdit payerEdit) {
			if(payerEdit.HasCarriers()) {
				return "";
			}
			TryParseTaxId(payerEdit.TaxId,out string taxId);
			return taxId;
		}

		///<summary>F2b: the payer's address and tax ID in use as the API gave them, copied (bounded as text), never worked out from the carriers.
		///isInUseServed: the capabilities list CarrierValuesInUse (IsInUseServed); without it a payer with carriers shows that the values come once
		///the API is updated, whatever its fields hold.</summary>
		public static PayerInUse GetInUse(ClearinghousePayer clearinghousePayer,bool isInUseServed) {
			PayerInUse payerInUse=new PayerInUse();
			payerInUse.ListCarrierNums=new List<long>(clearinghousePayer.CarrierNums??new List<long>());
			bool hasCarriers=payerInUse.ListCarrierNums.Count>0;
			payerInUse.TaxId=Bound(clearinghousePayer.TaxIdInUse??"",20);//since spec 0f4313d (feature CarrierValues)
			if(!isInUseServed) {
				payerInUse.IsAddressNotServed=hasCarriers;
				payerInUse.IsTaxIdCarrierNotServed=hasCarriers;
				return payerInUse;
			}
			payerInUse.Address=clearinghousePayer.AddressInUse;
			payerInUse.AddressCarrierNum=clearinghousePayer.AddressCarrierNum??0;
			payerInUse.IsAddressesDiffer=clearinghousePayer.AddressesDiffer==true;
			payerInUse.TaxIdCarrierNum=clearinghousePayer.TaxIdCarrierNum??0;
			payerInUse.IsTaxIdsDiffer=clearinghousePayer.TaxIdsDiffer==true;
			return payerInUse;
		}

		///<summary>F2b: whether the API's payers carry the values in use (the feature CarrierValuesInUse); false when the capabilities cannot be read
		///(the values are then said to come once the API is updated, never worked out).</summary>
		public static bool IsInUseServed(ClearinghouseApiClient clearinghouseApiClient) {
			try {
				return clearinghouseApiClient.IsCarrierValuesInUseServed();
			}
			catch(ApiException ex) {
				ApiLog.Write("CH-PAYERS: the capabilities were not read for the values in use ("+ex.Status.ToString(CultureInfo.InvariantCulture)+").");
				return false;
			}
		}

		///<summary>F2b: the API's values in use while the window's carriers are the ones the API saved (in any order); null when they differ (chosen,
		///not saved yet): the API's values describe other carriers then.</summary>
		public static PayerInUse? GetInUseShown(PayerInUse payerInUse,List<long> listCarrierNums) {
			bool isSame=payerInUse.ListCarrierNums.Distinct().OrderBy(x => x).SequenceEqual(listCarrierNums.Distinct().OrderBy(x => x));
			return isSame ? payerInUse : null;
		}

		///<summary>F2b: the carrier Edit Carrier... opens: the one the API names, else the payer's first carrier as listed (a way in to set the value,
		///not a value worked out); 0 for none.</summary>
		public static long GetCarrierToEdit(long carrierNumInUse,List<long> listCarrierNums) {
			if(carrierNumInUse!=0) {
				return carrierNumInUse;
			}
			return listCarrierNums.Count==0 ? 0 : listCarrierNums[0];
		}

		///<summary>F2b: nothing Edit Payer edits changed on the payer since original was read (no update would be sent), so a read again after Edit
		///Carrier may take the new ETag: only the values in use changed.</summary>
		public static bool IsUnchanged(PayerEdit original,ClearinghousePayer clearinghousePayer,List<string>? listOrderApi) {
			return MakeUpdate(original,FromPayer(clearinghousePayer),listOrderApi,out List<string> listNullFields)==null && listNullFields.Count==0;
		}

		private static bool IsNineDigits(string? text) {
			string trimmed=(text??"").Trim();
			return trimmed.Length==9 && trimmed.All(x => x>='0' && x<='9');
		}

		///<summary>Nine digits as a tax ID is written (00-0000000); anything else as it is.</summary>
		public static string FormatTaxId(string taxId) {
			return IsNineDigits(taxId) ? taxId.Trim().Substring(0,2)+"-"+taxId.Trim().Substring(2) : taxId;
		}

		///<summary>The name of the carrier the API named, from the practice database; nameFallback (the API's address name) when it has none.</summary>
		private static string GetCarrierNameShown(long carrierNum,Func<long,string> funcCarrierName,string? nameFallback) {
			string name=carrierNum==0 ? "" : funcCarrierName(carrierNum)??"";
			return name.Trim()!="" ? name : nameFallback??"";
		}

		///<summary>A carrier's name as a line names it: cleaned and at most MaxCarrierNameShown characters.</summary>
		private static string NameShown(string? name) {
			string clean=Bound(name??"",1000);
			return clean.Length<=MaxCarrierNameShown ? clean : clean.Substring(0,MaxCarrierNameShown-3)+"...";
		}

		///<summary>Edit Payer's line over the address boxes, which show the API's address in use read only (as the tax ID): the carrier the API says it
		///comes from (its name by funcCarrierName), and that the carriers' addresses differ (AddressesDiffer: each claim mailed to its own carrier's),
		///or that none is complete (the API's Mail channel is Down then); for a payer with no carrier, that carriers would give it. payerInUse null:
		///the carriers chosen are not saved yet.</summary>
		public static string GetAddressText(PayerInUse? payerInUse,bool hasCarriers,Func<long,string> funcCarrierName,Func<string,string> funcTranslate) {
			if(!hasCarriers) {
				return funcTranslate(MessageAddressFromCarriers);
			}
			if(payerInUse==null) {
				return funcTranslate(MessageAddressAfterSave);
			}
			if(payerInUse.IsAddressNotServed) {
				return funcTranslate(MessageAddressNotServed);
			}
			if(payerInUse.Address==null) {
				return funcTranslate(MessageNoCarrierAddress);
			}
			string text=funcTranslate("From")+" "+NameShown(GetCarrierNameShown(payerInUse.AddressCarrierNum,funcCarrierName,payerInUse.Address.Name));
			if(payerInUse.IsAddressesDiffer) {
				return text+"; "+funcTranslate("the carriers' addresses differ: each claim is mailed to its own carrier's.");
			}
			return text+".";
		}

		///<summary>The group's first line: a claim goes to its own carrier's address; for a payer with no carrier, that its address is typed.</summary>
		public static string GetAddressNote(bool hasCarriers,Func<string,string> funcTranslate) {
			return funcTranslate(hasCarriers ? MessageMailedToOwnCarrier : MessageAddressTypedHere);
		}

		///<summary>Edit Payer's line under the tax ID: the carrier the API says it comes from, and that the carriers differ (TaxIdsDiffer, naming the one
		///used); for a payer with no carrier, that carriers would give it. payerInUse null: the carriers chosen are not saved yet.</summary>
		public static string GetTaxIdText(PayerInUse? payerInUse,bool hasCarriers,Func<long,string> funcCarrierName,Func<string,string> funcTranslate) {
			if(!hasCarriers) {
				return funcTranslate(MessageTaxIdTypedHere);
			}
			if(payerInUse==null) {
				return funcTranslate(MessageTaxIdAfterSave);
			}
			if(payerInUse.IsTaxIdCarrierNotServed) {
				return funcTranslate(payerInUse.TaxId=="" ? MessageTaxIdNotServed : MessageTaxIdCarrierNotServed);
			}
			if(payerInUse.TaxId=="") {
				return funcTranslate(MessageNoCarrierTaxId);
			}
			string text=funcTranslate("From")+" "+NameShown(GetCarrierNameShown(payerInUse.TaxIdCarrierNum,funcCarrierName,""));
			if(payerInUse.IsTaxIdsDiffer) {
				return text+"; "+funcTranslate("the carriers' tax IDs differ: this one, the first carrier's, is used.");
			}
			return text+".";
		}

		///<summary>The carriers that do not send all of their claims electronically (Edit Carrier's Send Electronically), by CarrierNum.</summary>
		public static List<Carrier> GetNotSentElectronically(IEnumerable<Carrier> listCarriers) {
			return listCarriers.Where(x => x!=null && x.NoSendElect!=NoSendElectType.SendElect).OrderBy(x => x.CarrierNum).ToList();
		}

		///<summary>Edit Payer's lines under Carriers: claims follow the electronic ID (a carrier whose electronic ID is not one of the payer's goes to the
		///payer that holds it); each carrier whose claims are printed in the office (Send Electronically, linked, not merged). For a payer with no carrier,
		///that the address and tax ID are typed.</summary>
		public static List<string> GetCarrierNotes(List<Carrier> listCarriers,List<string> listPayerIds,Func<string,string> funcTranslate) {
			List<Carrier> listSorted=listCarriers.Where(x => x!=null).OrderBy(x => x.CarrierNum).ToList();
			if(listSorted.Count==0) {
				return new List<string> { funcTranslate(MessageNoCarriers) };
			}
			List<string> listNotes=new List<string> { funcTranslate(MessageClaimsFollowElectId) };
			foreach(Carrier carrier in listSorted) {
				string electId=Bound(carrier.ElectID??"",MaxPayerIdLength);
				if(electId!="" && !listPayerIds.Any(x => string.Equals(x,electId,StringComparison.OrdinalIgnoreCase))) {
					listNotes.Add(NameShown(carrier.CarrierName)+": "+funcTranslate("its claims go by its electronic ID")+" "+electId+" "
						+funcTranslate("to the payer that holds it."));
				}
			}
			foreach(Carrier carrier in GetNotSentElectronically(listSorted)) {
				bool isSecondary=carrier.NoSendElect==NoSendElectType.NoSendSecondaryElect;
				listNotes.Add(NameShown(carrier.CarrierName)+": "+funcTranslate(isSecondary ? "secondary claims printed in the office" : "claims printed in the office")
					+" ("+funcTranslate("Edit Carrier:")+" "+funcTranslate(isSecondary ? "Don't Send Secondary Claims Electronically" : "Don't Send Claims Electronically")
					+")");
			}
			return listNotes;
		}

		///<summary>The question before carriers are added to a payer with its own typed address or tax ID, showing them; "" when nothing would be
		///dropped (no question). original: the window's payer before the carriers were chosen; edited: with them.</summary>
		public static string GetCarriersAddedQuestion(PayerEdit original,PayerEdit edited,Func<string,string> funcTranslate) {
			if(original.HasCarriers() || !edited.HasCarriers()) {
				return "";
			}
			List<string> listLines=new List<string>();
			if(IsAddressTyped(original)) {
				string address=string.Join(", ",new[] { original.Address,original.Address2,original.City,(original.State.Trim()+" "+original.Zip.Trim()).Trim() }
					.Select(x => Bound(x,MaxAddressLineLength)).Where(x => x!=""));
				listLines.Add(funcTranslate("Address:")+" "+address);
			}
			if(original.TaxId.Trim()!="") {
				string taxId=TryParseTaxId(original.TaxId,out string taxIdParsed) && taxIdParsed!="" ? FormatTaxId(taxIdParsed) : Bound(original.TaxId,20);
				listLines.Add(funcTranslate("Tax ID:")+" "+taxId);
			}
			if(listLines.Count==0) {
				return "";
			}
			return funcTranslate(MessageCarriersAdded)+"\r\n\r\n"+string.Join("\r\n",listLines);
		}

		///<summary>Clears the payer's own address and tax ID (after the question, once carriers are added).</summary>
		public static void ClearTypedValues(PayerEdit payerEdit) {
			payerEdit.Address="";
			payerEdit.Address2="";
			payerEdit.City="";
			payerEdit.State="";
			payerEdit.Zip="";
			payerEdit.TaxId="";
		}

		///<summary>The fields that changed from original to edited (Validate first), and listNullFields the ones cleared (sent as null). Null when
		///nothing changed. listOrderApi: the payer's ChannelOrder as the API sent it.</summary>
		public static ClearinghousePayerUpdate? MakeUpdate(PayerEdit original,PayerEdit edited,List<string>? listOrderApi,out List<string> listNullFields) {
			listNullFields=new List<string>();
			ClearinghousePayerUpdate clearinghousePayerUpdate=new ClearinghousePayerUpdate();
			bool isChanged=false;
			if(edited.IsPracticeAdded && !edited.ListPayerIds.SequenceEqual(original.ListPayerIds)) {
				clearinghousePayerUpdate.PayerIds=new List<string>(edited.ListPayerIds);
				isChanged=true;
			}
			if(!edited.ListCarrierNums.OrderBy(x => x).SequenceEqual(original.ListCarrierNums.OrderBy(x => x))) {
				clearinghousePayerUpdate.CarrierNums=new List<long>(edited.ListCarrierNums);
				isChanged=true;
			}
			TryParseFax(edited.FaxDigits,out string? faxEdited);
			TryParseFax(original.FaxDigits,out string? faxOriginal);
			if(faxEdited!=faxOriginal) {
				if(faxEdited==null) {
					listNullFields.Add("FaxNumber");
				}
				else {
					clearinghousePayerUpdate.FaxNumber=faxEdited;
				}
				isChanged=true;
			}
			//CH-PAYERCARRIER: a payer with carriers never sends an address or tax ID; carriers added to one with its own send both as null.
			ClearinghouseAddress? addressEdited=GetAddress(edited);
			ClearinghouseAddress? addressOriginal=GetAddress(original);
			bool isAddressSame=addressEdited==null ? addressOriginal==null : addressOriginal!=null && IsSameAddress(addressEdited,addressOriginal);
			if(!isAddressSame) {
				if(addressEdited==null) {
					listNullFields.Add("Address");//none, or the carriers' from now on
				}
				else {
					clearinghousePayerUpdate.Address=addressEdited;
				}
				isChanged=true;
			}
			if(!edited.ListChannelOrder.SequenceEqual(original.ListChannelOrder)) {
				clearinghousePayerUpdate.ChannelOrder=GetChannelOrderToSend(edited.ListChannelOrder,listOrderApi);
				isChanged=true;
			}
			string taxEdited=GetTaxIdToSend(edited);
			string taxOriginal=GetTaxIdToSend(original);
			if(taxEdited!=taxOriginal) {
				if(taxEdited=="") {
					listNullFields.Add("TaxId");
				}
				else {
					clearinghousePayerUpdate.TaxId=taxEdited;
				}
				isChanged=true;
			}
			if(edited.Notes.Trim()!=original.Notes.Trim()) {
				if(edited.Notes.Trim()=="") {
					listNullFields.Add("Notes");
				}
				else {
					clearinghousePayerUpdate.Notes=edited.Notes.Trim();
				}
				isChanged=true;
			}
			if(edited.IsAutomatic!=original.IsAutomatic) {
				clearinghousePayerUpdate.ElectronicClaims=edited.IsAutomatic ? ClearinghouseApiClient.ElectronicClaimsAutomatic
					: ClearinghouseApiClient.ElectronicClaimsHeld;
				isChanged=true;
			}
			return isChanged ? clearinghousePayerUpdate : null;
		}

		///<summary>A new payer to create (Validate first); empty fields are left out.</summary>
		public static ClearinghousePayerCreate MakeCreate(PayerEdit edited) {
			ClearinghousePayerCreate clearinghousePayerCreate=new ClearinghousePayerCreate();
			clearinghousePayerCreate.Name=edited.Name.Trim();
			clearinghousePayerCreate.PayerIds=edited.ListPayerIds.Count==0 ? null : new List<string>(edited.ListPayerIds);
			clearinghousePayerCreate.CarrierNums=edited.ListCarrierNums.Count==0 ? null : new List<long>(edited.ListCarrierNums);
			TryParseFax(edited.FaxDigits,out string? e164);
			clearinghousePayerCreate.FaxNumber=e164;
			clearinghousePayerCreate.Address=GetAddress(edited);
			string taxId=GetTaxIdToSend(edited);
			clearinghousePayerCreate.TaxId=taxId=="" ? null : taxId;
			clearinghousePayerCreate.Notes=edited.Notes.Trim()=="" ? null : edited.Notes.Trim();
			return clearinghousePayerCreate;
		}

		///<summary>Reads one payer for Edit Payer: true with it and its ETag; otherwise false with what to tell staff.</summary>
		public static bool Load(ClearinghouseApiClient clearinghouseApiClient,long payerNum,out ClearinghousePayer? clearinghousePayer,out string eTag,
			out string message)
		{
			clearinghousePayer=null;
			eTag="";
			message="";
			try {
				ApiResponse<ClearinghousePayer> apiResponse=clearinghouseApiClient.GetPayer(payerNum);
				clearinghousePayer=apiResponse.Value;
				eTag=apiResponse.ETag;
				return clearinghousePayer!=null;
			}
			catch(ApiException ex) {
				message=ex.Message;
			}
			catch(ClearinghouseApiNotServedException ex) {
				message=ex.Message;
			}
			return false;
		}

		///<summary>Saves the changes of an edited payer (updateClearinghousePayer with If-Match, only the changed fields). True with the payer as
		///saved, or when nothing changed (payer null); false with what to tell staff (412: someone changed it meanwhile; isReloadNeeded).</summary>
		public static bool Save(ClearinghouseApiClient clearinghouseApiClient,long payerNum,string eTag,PayerEdit original,PayerEdit edited,
			List<string>? listOrderApi,out ClearinghousePayer? clearinghousePayer,out bool isReloadNeeded,out string message)
		{
			clearinghousePayer=null;
			isReloadNeeded=false;
			message="";
			ClearinghousePayerUpdate? clearinghousePayerUpdate=MakeUpdate(original,edited,listOrderApi,out List<string> listNullFields);
			if(clearinghousePayerUpdate==null && listNullFields.Count==0) {
				return true;
			}
			try {
				clearinghousePayer=clearinghouseApiClient.UpdatePayer(payerNum,eTag,clearinghousePayerUpdate??new ClearinghousePayerUpdate(),listNullFields);
				ApiLog.Write("CH-PAYERS: payer "+payerNum.ToString(CultureInfo.InvariantCulture)+" saved.");
				return true;
			}
			catch(ApiException ex) when(ex.Status==412) {
				message=MessagePayerChanged;
				isReloadNeeded=true;
			}
			catch(ApiException ex) {
				message=ex.Message;//409 (a payer ID or carrier belongs to another payer), 422 and the rest: the API's words
			}
			catch(ClearinghouseApiNotServedException ex) {
				message=ex.Message;
			}
			ApiLog.Write("CH-PAYERS: payer "+payerNum.ToString(CultureInfo.InvariantCulture)+" not saved.");
			return false;
		}

		///<summary>Adds the payer (createClearinghousePayer with the window's key). True with the payer as added; false with what to tell staff.
		///</summary>
		public static bool Create(ClearinghouseApiClient clearinghouseApiClient,PayerEdit edited,string idempotencyKey,out ClearinghousePayer? clearinghousePayer,
			out string message)
		{
			clearinghousePayer=null;
			message="";
			try {
				clearinghousePayer=clearinghouseApiClient.CreatePayer(MakeCreate(edited),idempotencyKey);
				ApiLog.Write("CH-PAYERS: payer "+clearinghousePayer.PayerNum.ToString(CultureInfo.InvariantCulture)+" added.");
				return true;
			}
			catch(ApiException ex) {
				message=ex.Message;//409, 422: the API's words
			}
			catch(ClearinghouseApiNotServedException ex) {
				message=ex.Message;
			}
			ApiLog.Write("CH-PAYERS: a payer was not added.");
			return false;
		}
	}
}

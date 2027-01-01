// Held claims, each sent by a person until a payer's automation is trusted, and each payer's "Send claims automatically": package HELD-CLAIMS
// (docs/specs/held-claims.md); CH-MAIL (docs/specs/clearinghouse-followups.md, section 4) renamed the window Claims to Send and this class
// (OpenPmsApiHeldClaims before) and added the mailings to print (OpenPmsApiClaimsToSend.Mail.cs). What the Claims to Send and Clearinghouse Payers
// windows show and do, kept out of the windows so it is testable without one; Send by Fax: HELD-FAX (section 7). The API sends numbers only (ClaimNum, PatNum, PayerNum, CarrierNums); names come from the practice database through the functions
// the windows pass. The log gets delivery and payer numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>A row of Held Claims: one delivery.</summary>
	public sealed class HeldClaimRow {
		public long DeliveryNum;
		public long ClaimNum;
		public long PatNum;
		public DateTime DateCreated;
		public string PatientName="";
		public string CarrierName="";
		public string ClaimIdentifier="";
		///<summary>The parts' channels, in order, each once ("Electronic, Mail").</summary>
		public string How="";
		public string State="";
		///<summary>The first failed part's reason, as the API wrote it; "" when no part failed.</summary>
		public string Reason="";
		///<summary>CH-AUTO-5: that part's FailureClass and WaitingFor as the API wrote them (a held part waiting for its attachments gives its
		///WaitingFor); null when it gave none. The window shows them in its words before Reason (GetReasonText).</summary>
		public string? FailureClass;
		public string? WaitingFor;
		///<summary>The delivery's parts, for what the Reason says of a claim that may be with the payer (GetMayBeWithPayerMessage).</summary>
		public List<ClearinghouseDeliveryPart> ListParts=new List<ClearinghouseDeliveryPart>();
		///<summary>True when the delivery has a held part: Send and Send by Mail apply.</summary>
		public bool IsHeld;
		public long PayerNum;
		///<summary>HELD-FAX: true when the delivery's payer has a Fax channel (a payer has at most one): Send by Fax is enabled.</summary>
		public bool HasFax;
		///<summary>HELD-FAX: true when that channel is Ok and carries claims (Claims837), the API's own test: Send by Fax sends.</summary>
		public bool IsFaxOk;
		///<summary>HELD-FAX: why the fax channel cannot take the claim now (its StateDetail as the API wrote it); "" when IsFaxOk.</summary>
		public string FaxDetail="";
	}

	///<summary>A row of Clearinghouse Payers: one payer.</summary>
	public sealed class ClearinghousePayerRow {
		public long PayerNum;
		public string Name="";
		public string PayerIds="";
		///<summary>PAYERS-ONE: the payer IDs one by one (PayerIds joins them).</summary>
		public List<string> ListPayerIds=new List<string>();
		///<summary>PAYERS-ONE: true when the 837 marks one of the payer IDs Medicaid (the program's electid rows; OpenPmsApiPayerList.SetMedicaid).
		///</summary>
		public bool IsMedicaid;
		public string Carriers="";
		///<summary>Each channel with its state ("Electronic (Ok), Mail (Ok)").</summary>
		public string Channels="";
		public bool IsAutomatic;
		///<summary>True when the payer's electronic channel carries claims (Claims837): only then does the setting change anything.</summary>
		public bool IsSettingUsed;
	}

	public static partial class OpenPmsApiClaimsToSend {
		public const string MessageAlreadySent="This claim was already sent.";
		///<summary>No part of the delivery waits to be sent any more. Every other 409 is another reason.</summary>
		private const string CODE_NOT_HELD="not_held";
		public const string MessagePayerChanged="Someone changed this payer meanwhile. It was reloaded; set it again if you still want to.";
		///<summary>Failed's line over the grid; CH-RETRY added Retry to it.</summary>
		public const string MessageFailedInfo="Retry sends a failed claim again as it was sent, or by mail or fax; it first shows why it failed and warns when "
			+"the payer may already have it. A claim changed since: open it (double-click) and press Send Now, or Send Later to send it from Insurance "
			+"Claims. Sent again: the claim was sent again since.";
		public const string MessageSettingLine="Send claims automatically: otherwise each claim to the payer waits in Claims to Send until someone sends it. "
			+"Click a payer's cell to change it. The setting applies only to payers whose claims are entered on their website.";
		public const string MessageHeldInfo="Each claim here waits for someone to send it. Send sends it the way the payer takes it; Send by Mail prints it "
			+"with the day's mailings instead; Send by Fax faxes it, for a payer that takes claims by fax.";
		public const string MessageSentByMail="The claim will be printed with the day's mailings.";
		public const string MessageSentByFax="The claim is being faxed to the payer.";
		public const string MessageFaxNotReady="The payer's fax channel cannot take claims now.";
		public const string MessageNoFax="This payer has no fax channel for claims.";
		public const string MessageSettingNotUsed="This payer's claims are not entered on its website, so the setting changes nothing for it.";
		public const string MessageConfirmAutomatic="Send this payer's claims automatically, without staff sending each one from Claims to Send?";
		public const string TransactionClaims837="Claims837";

		///<summary>The client on this computer's API connection, for the signed-in user.</summary>
		public static ClearinghouseApiClient CreateClient() {
			return new ClearinghouseApiClient(ApiConnection.GetSession);
		}

		///<summary>The key of a send (the clearinghouse work, 2026-12-06): a delivery leaves Held once, so its number and the channel are enough; a retry
		///after a dropped connection replays the first answer, and any later send is refused as already sent.</summary>
		public static string MakeSendKey(long deliveryNum,string? channel) {
			return "opms-dlv"+deliveryNum.ToString(CultureInfo.InvariantCulture)+"-"+(channel??ClearinghouseApiClient.ChannelElectronic);
		}

		///<summary>HELD-FAX: marks each row with its payer's fax channel (listPayers null when the payers could not be read: no row offers fax).
		///</summary>
		public static void SetFax(List<HeldClaimRow> listRows,List<ClearinghousePayer>? listPayers) {
			Dictionary<long,ClearinghousePayer> dictPayers=new Dictionary<long,ClearinghousePayer>();
			foreach(ClearinghousePayer clearinghousePayer in listPayers??new List<ClearinghousePayer>()) {
				dictPayers[clearinghousePayer.PayerNum]=clearinghousePayer;
			}
			foreach(HeldClaimRow heldClaimRow in listRows) {
				heldClaimRow.HasFax=false;
				heldClaimRow.IsFaxOk=false;
				heldClaimRow.FaxDetail="";
				if(!dictPayers.TryGetValue(heldClaimRow.PayerNum,out ClearinghousePayer? clearinghousePayer)) {
					continue;
				}
				ClearinghousePayerChannel? channelFax=clearinghousePayer.Channels.FirstOrDefault(x => x.Channel==ClearinghouseApiClient.ChannelFax);
				if(channelFax==null) {
					continue;
				}
				heldClaimRow.HasFax=true;
				heldClaimRow.IsFaxOk=channelFax.State==ClearinghouseApiClient.ChannelStateOk && channelFax.Transactions.Contains(TransactionClaims837);
				if(!heldClaimRow.IsFaxOk) {
					heldClaimRow.FaxDetail=string.IsNullOrWhiteSpace(channelFax.StateDetail) ? MessageFaxNotReady : channelFax.StateDetail;
				}
			}
		}

		///<summary>HELD-FAX: what Send by Fax tells staff instead of sending; "" when the claim may be faxed.</summary>
		public static string GetFaxRefusal(HeldClaimRow heldClaimRow) {
			if(!heldClaimRow.HasFax) {
				return MessageNoFax;
			}
			return heldClaimRow.IsFaxOk ? "" : heldClaimRow.FaxDetail;
		}

		///<summary>The rows of the deliveries, in the API's order (newest first). funcPatientNames: PatNums to names; funcCarrierNames: ClaimNums to the
		///claim's carrier name (the practice database in the program).</summary>
		public static List<HeldClaimRow> GetRows(List<ClearinghouseDelivery> listDeliveries,Func<List<long>,Dictionary<long,string>> funcPatientNames,
			Func<List<long>,Dictionary<long,string>> funcCarrierNames)
		{
			List<long> listPatNums=listDeliveries.Where(x => x.PatNum>0).Select(x => x.PatNum!.Value).Distinct().ToList();
			List<long> listClaimNums=listDeliveries.Where(x => x.ClaimNum>0).Select(x => x.ClaimNum!.Value).Distinct().ToList();
			Dictionary<long,string> dictPatientNames=listPatNums.Count==0 ? new Dictionary<long,string>() : funcPatientNames(listPatNums);
			Dictionary<long,string> dictCarrierNames=listClaimNums.Count==0 ? new Dictionary<long,string>() : funcCarrierNames(listClaimNums);
			List<HeldClaimRow> listRows=new List<HeldClaimRow>();
			foreach(ClearinghouseDelivery clearinghouseDelivery in listDeliveries) {
				HeldClaimRow heldClaimRow=new HeldClaimRow();
				heldClaimRow.DeliveryNum=clearinghouseDelivery.DeliveryNum;
				heldClaimRow.ClaimNum=clearinghouseDelivery.ClaimNum??0;
				heldClaimRow.PatNum=clearinghouseDelivery.PatNum??0;
				heldClaimRow.PayerNum=clearinghouseDelivery.PayerNum??0;
				heldClaimRow.DateCreated=Api.PracticeClock.FromApi(clearinghouseDelivery.DateTimeCreated);
				heldClaimRow.PatientName=dictPatientNames.TryGetValue(heldClaimRow.PatNum,out string? patientName) ? patientName : "";
				heldClaimRow.CarrierName=dictCarrierNames.TryGetValue(heldClaimRow.ClaimNum,out string? carrierName) ? carrierName : "";
				heldClaimRow.ClaimIdentifier=clearinghouseDelivery.ClaimIdentifier;
				heldClaimRow.How=string.Join(", ",clearinghouseDelivery.Parts.Select(x => x.Channel).Distinct());
				heldClaimRow.State=clearinghouseDelivery.State;
				heldClaimRow.Reason=clearinghouseDelivery.Parts.FirstOrDefault(x => x.State==ClearinghouseApiClient.StateFailed)?.FailReason??"";
				ClearinghouseDeliveryPart? partReason=GetReasonPart(clearinghouseDelivery);
				heldClaimRow.FailureClass=partReason?.FailureClass;
				heldClaimRow.WaitingFor=partReason?.WaitingFor;
				heldClaimRow.ListParts=clearinghouseDelivery.Parts;
				heldClaimRow.IsHeld=clearinghouseDelivery.Parts.Any(x => x.State==ClearinghouseApiClient.StateHeld);
				listRows.Add(heldClaimRow);
			}
			return listRows;
		}

		///<summary>Sends a held claim (channel null: electronically; ChannelMail: printed with the day's mailings; ChannelFax: faxed). True when the API took it; otherwise
		///false with what to tell staff, translated (already sent, what the claim waits for, the payer cannot take it that way, or the API's own message).</summary>
		public static bool Send(ClearinghouseApiClient clearinghouseApiClient,long deliveryNum,string? channel,out string message) {
			message="";
			try {
				clearinghouseApiClient.SendDelivery(deliveryNum,channel,MakeSendKey(deliveryNum,channel));
				ApiLog.Write("HELD-CLAIMS: delivery "+deliveryNum.ToString(CultureInfo.InvariantCulture)+" sent ("+(channel??ClearinghouseApiClient.ChannelElectronic)+").");
				return true;
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==CODE_NOT_HELD) {
				message=Lans.g("FormClaimsHeld",MessageAlreadySent);
			}
			catch(ApiException ex) {
				message=GetRefusalText(ex);
			}
			catch(ClearinghouseApiNotServedException ex) {
				message=Lans.g("FormClaimsHeld",ex.Message);
			}
			ApiLog.Write("HELD-CLAIMS: delivery "+deliveryNum.ToString(CultureInfo.InvariantCulture)+" not sent.");
			return false;
		}

		///<summary>The API's words of a refused send or retry, ready to be shown. Its detail only for a claim that waits for its procedures' attachments, as it says for which. Never logged: it may name records.</summary>
		private static string GetRefusalText(ApiException apiException) {
			return apiException.Code==ApiClaims.CodeAttachmentsIncomplete ? ClaimsAreaRouted.GetUserText(apiException) : apiException.Message;
		}

		///<summary>The payers' rows, by name. funcCarrierName: a CarrierNum to the carrier's name (the practice database in the program).</summary>
		public static List<ClearinghousePayerRow> GetPayerRows(List<ClearinghousePayer> listPayers,Func<long,string> funcCarrierName) {
			List<ClearinghousePayerRow> listRows=new List<ClearinghousePayerRow>();
			foreach(ClearinghousePayer clearinghousePayer in listPayers.OrderBy(x => x.Name,StringComparer.CurrentCultureIgnoreCase)) {
				listRows.Add(GetPayerRow(clearinghousePayer,funcCarrierName));
			}
			return listRows;
		}

		public static ClearinghousePayerRow GetPayerRow(ClearinghousePayer clearinghousePayer,Func<long,string> funcCarrierName) {
			ClearinghousePayerRow clearinghousePayerRow=new ClearinghousePayerRow();
			clearinghousePayerRow.PayerNum=clearinghousePayer.PayerNum;
			clearinghousePayerRow.Name=clearinghousePayer.Name;
			clearinghousePayerRow.PayerIds=string.Join(", ",clearinghousePayer.PayerIds);
			clearinghousePayerRow.ListPayerIds=new List<string>(clearinghousePayer.PayerIds);
			clearinghousePayerRow.Carriers=string.Join(", ",(clearinghousePayer.CarrierNums??new List<long>()).Select(funcCarrierName).Where(x => x!=""));
			clearinghousePayerRow.Channels=string.Join(", ",clearinghousePayer.Channels.Select(x => x.Channel+" ("+x.State+")"));
			clearinghousePayerRow.IsAutomatic=clearinghousePayer.ElectronicClaims==ClearinghouseApiClient.ElectronicClaimsAutomatic;
			clearinghousePayerRow.IsSettingUsed=clearinghousePayer.Channels.Any(x => x.Channel==ClearinghouseApiClient.ChannelElectronic
				&& x.Transactions.Contains(TransactionClaims837));
			return clearinghousePayerRow;
		}

		///<summary>Sets a payer's ElectronicClaims: reads it for its ETag, then updates with If-Match. True with the payer as saved; false with what to
		///tell staff and the payer as it is now when it could be read (someone changed it meanwhile: 412).</summary>
		public static bool SetAutomatic(ClearinghouseApiClient clearinghouseApiClient,long payerNum,bool isAutomatic,out ClearinghousePayer? clearinghousePayer,
			out string message)
		{
			clearinghousePayer=null;
			message="";
			try {
				ApiResponse<ClearinghousePayer> apiResponse=clearinghouseApiClient.GetPayer(payerNum);
				clearinghousePayer=apiResponse.Value;
				clearinghousePayer=clearinghouseApiClient.UpdatePayer(payerNum,apiResponse.ETag,new ClearinghousePayerUpdate {
					ElectronicClaims=isAutomatic ? ClearinghouseApiClient.ElectronicClaimsAutomatic : ClearinghouseApiClient.ElectronicClaimsHeld },null);
				ApiLog.Write("HELD-CLAIMS: payer "+payerNum.ToString(CultureInfo.InvariantCulture)+" set to "
					+(isAutomatic ? ClearinghouseApiClient.ElectronicClaimsAutomatic : ClearinghouseApiClient.ElectronicClaimsHeld)+".");
				return true;
			}
			catch(ApiException ex) when(ex.Status==412) {
				message=MessagePayerChanged;
				try {
					clearinghousePayer=clearinghouseApiClient.GetPayer(payerNum).Value;
				}
				catch(ApiException) {
					//The row keeps what it showed; the message says to set it again.
				}
			}
			catch(ApiException ex) {
				message=ex.Message;
			}
			catch(ClearinghouseApiNotServedException ex) {
				message=ex.Message;
			}
			return false;
		}

		///<summary>The patients' names (last, first) from the practice database.</summary>
		public static Dictionary<long,string> GetPatientNamesFromDb(List<long> listPatNums) {
			return Patients.GetLimForPats(listPatNums).ToDictionary(x => x.PatNum,x => x.GetNameLF());
		}

		///<summary>Each claim's clinic and carrier name from the practice database; a claim that is no longer there has no entry.</summary>
		public static Dictionary<long,ClaimToSendInfo> GetClaimsFromDb(List<long> listClaimNums) {
			List<Claim> listClaims=Claims.GetClaimsFromClaimNums(listClaimNums);
			List<InsPlan> listInsPlans=InsPlans.GetPlans(listClaims.Select(x => x.PlanNum).Distinct().ToList());
			Dictionary<long,ClaimToSendInfo> dictClaims=new Dictionary<long,ClaimToSendInfo>();
			foreach(Claim claim in listClaims) {
				InsPlan? insPlan=listInsPlans.FirstOrDefault(x => x.PlanNum==claim.PlanNum);
				dictClaims[claim.ClaimNum]=new ClaimToSendInfo { ClinicNum=claim.ClinicNum,CarrierName=insPlan==null ? "" : Carriers.GetName(insPlan.CarrierNum) };
			}
			return dictClaims;
		}
	}
}

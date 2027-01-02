// HL7 messages that the OpenPMS API exchanges with other programs (docs/specs/api-hl7.md, sections 5.1 and 6): whether it does, the charges that staff send, a failed message once more, and what it says of a
// definition's connection. The messages about patients and appointments it writes with their saves; nothing calls it for them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Hl7 {
	///<summary>Where staff send a charge from; the names are sendHl7Charges' own.</summary>
	public enum Hl7ChargeSource {
		///<summary>Finish and Send of Edit Appointment: its procedures, and the notes as a PDF.</summary>
		AppointmentFinish,
		///<summary>Notes PDF of Edit Appointment: the PDF alone; the appointment does not count as sent.</summary>
		AppointmentNotes,
		///<summary>A treatment plan's save: its PDF alone.</summary>
		TreatmentPlan,
		///<summary>The Chart's button: procedures, without a PDF.</summary>
		Chart,
	}

	///<summary>What became of a charge. Immutable.</summary>
	public sealed class Hl7ChargeSent {
		///<summary>What was asked for now has been sent. False: the charges were sent before (IsEarlierSent, IsSentBefore), and nothing more was.</summary>
		public bool IsSent { get; }
		///<summary>An earlier try, which got no answer and had other notes than now, had been sent.</summary>
		public bool IsEarlierSent { get; }

		///<summary>The API said that they were sent before, perhaps from another computer, and nothing was sent now. Staff have read its words. After Finish and Send nothing of them is left.</summary>
		public bool IsSentBefore { get; }

		///<summary>With IsSent: the appointment's procedures that had gone before, with another appointment or from the Chart. The message was sent without them.</summary>
		public IReadOnlyList<long> ListProcNumsSentBefore { get; }

		public Hl7ChargeSent(bool isSent,bool isEarlierSent,bool isSentBefore=false,IReadOnlyList<long>? listProcNumsSentBefore=null) {
			IsSent=isSent;
			IsEarlierSent=isEarlierSent;
			IsSentBefore=isSentBefore;
			ListProcNumsSentBefore=listProcNumsSentBefore??Array.Empty<long>();
		}
	}

	public static class Hl7Calls {
		///<summary>The question of sendHl7Charges that the Chart asks itself, before it sends.</summary>
		public const string CodeWithoutAppointment="procedures_without_appointment";
		///<summary>The charges were sent before, perhaps from another computer; a procedure is charged once. Of an appointment the API says it only when nothing is left to send, of the Chart's procedures as soon as one of them was
		///sent: then it names it and sends none.</summary>
		public const string CodeAlreadySent="already_sent";
		///<summary>Staff were asked about an earlier try that is too old to find out about, and said No.</summary>
		public const string CodeEarlierTryUnknown="earlier_try_unknown";
		private const string CodeOtherContent="idempotency_mismatch";

		///<summary>Tests only: decides IsExchanged instead of the capabilities.</summary>
		public static Func<Hl7Exchange,bool>? FuncIsExchangedOverride { get; set; }

		#region Whether the API exchanges them
		///<summary>Whether the API exchanges these messages, by the capabilities read at the sign-in. Sends nothing and does not throw: false while they are not known.</summary>
		public static bool IsExchanged(Hl7Exchange hl7Exchange) {
			return FuncIsExchangedOverride?.Invoke(hl7Exchange)??(ApiConnection.GetCapabilities() is SystemCapabilities systemCapabilities
				&& ApiRouting.IsFeatureServed(systemCapabilities,Hl7InterfaceGuard.ResourcePath,Hl7InterfaceGuard.GetFeature(hl7Exchange)));
		}

		///<summary>Whether the API exchanges the messages that this practice's charges go with: those of its definition, or eClinicalWorks' older ones without a definition.</summary>
		public static bool IsExchangedHere() {
			return IsExchanged(HL7Defs.IsExistingHL7Enabled() ? Hl7Exchange.Definition : Hl7Exchange.EcwOlder);
		}

		///<summary>Before a charge: as IsExchangedHere, and a program that can't write the message itself asks the API once more. The server may have begun to exchange messages after this sign-in read what it can.
		///Does not throw.</summary>
		public static bool IsChargeByApi() {
			if(IsExchangedHere()) {
				return true;
			}
			if(FuncIsExchangedOverride!=null || HL7Msgs.HasDatabaseAccess()) {
				return false;
			}
			try {
				SystemCapabilities systemCapabilities=SetupLists.SetupListCalls.GetSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
				return ApiRouting.IsFeatureServed(systemCapabilities,Hl7InterfaceGuard.ResourcePath,Hl7InterfaceGuard.GetFeature(HL7Defs.IsExistingHL7Enabled() ? Hl7Exchange.Definition : Hl7Exchange.EcwOlder));
			}
			catch(ApiException ex) {
				ApiLog.Write("HL7: it is not known whether the API exchanges messages by now: "+ex.ToLogLine());
				return false;
			}
		}
		#endregion Whether the API exchanges them

		#region Charges
		///<summary>One charge message from what is saved, which then waits for the other program. aptNum: 0 for none. listProcNums: for the Chart alone; pdfBase64: for the others alone, and contentOfPdf: what it was made
		///of, since the same PDF made once more has other bytes. isWithoutAppointmentConfirmed: the user has already said that procedures without an appointment are sent too.
		///A try without an answer is remembered by what it is about, whatever window is open and whoever else is sent in between, until the API has said what became of it: the same goes again word for word, and the other
		///program gets it once. When something else is meant now, the earlier try is settled first. treatPlanNum: for a treatment plan, whose tries are each plan's own. funcAskTooOld: asked with the question when a try is so old
		///that the API can't say any more what became of it. Throws ApiException when nothing was sent, or nobody knows (GetTextNotSent), and ApiConfirmDeclinedException for No.</summary>
		public static Hl7ChargeSent SendCharges(Hl7ChargeSource hl7ChargeSource,long patNum,long aptNum,List<long>? listProcNums=null,string? pdfBase64=null,string contentOfPdf="",
			bool isWithoutAppointmentConfirmed=false,long treatPlanNum=0,Func<string,bool>? funcAskTooOld=null)
		{
			JsonObject body=new JsonObject { [nameof(SendHl7ChargesRequest.Source)]=hl7ChargeSource.ToString(),[nameof(SendHl7ChargesRequest.PatNum)]=patNum };
			if(aptNum!=0) {
				body[nameof(SendHl7ChargesRequest.AptNum)]=aptNum;
			}
			string about=ApiOperations.SendHl7Charges.OperationId+" "+hl7ChargeSource+" PatNum="+patNum+" AptNum="+aptNum+(treatPlanNum==0 ? "" : " TreatPlanNum="+treatPlanNum)+" #";
			string signature;
			if(hl7ChargeSource==Hl7ChargeSource.Chart) {
				body[nameof(SendHl7ChargesRequest.ProcNums)]=AppointmentCalls.ToArray(listProcNums??new List<long>());
				signature=about+string.Join(",",(listProcNums??new List<long>()).Distinct().OrderBy(x => x));
			}
			else {
				body[nameof(SendHl7ChargesRequest.PdfBase64)]=pdfBase64??"";
				signature=about+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(contentOfPdf)));
			}
			Func<ApiQuestion,string?> funcAsk=x => x.Code==CodeWithoutAppointment && isWithoutAppointmentConfirmed ? AppointmentAnswer.Yes : null;
			ApiKeptSaves apiKeptSaves=SetupLists.SetupListCalls.GetSession().KeptSaves;
			AskTooOld(apiKeptSaves.GetUnsettledOf(about,isTooOld:true).FindAll(x => hl7ChargeSource!=Hl7ChargeSource.Chart || x.apiKeptSave.Signature==signature),funcAskTooOld);
			//Word for word when it is the same as in an earlier try. Other procedures are something of their own; the API charges no procedure twice.
			ApiKeptSave? apiKeptSaveSame=apiKeptSaves.GetUnsettled(signature);
			List<ApiKeptSave> listEarlier=hl7ChargeSource==Hl7ChargeSource.Chart ? new List<ApiKeptSave>()
				: apiKeptSaves.GetUnsettledOf(about).Select(x => x.apiKeptSave).Where(x => x.Signature!=signature).ToList();
			if(apiKeptSaveSame!=null && listEarlier.Count==0) {
				return new Hl7ChargeSent(isSent:true,isEarlierSent:false,listProcNumsSentBefore:SendOne(apiKeptSaveSame,funcAsk));
			}
			if(listEarlier.Count>0) {
				//The PDF of now, with the key of the earlier try: when that one never arrived, this is the one message. When it did, the API refuses another content for its key.
				try {
					IReadOnlyList<long> listSentBefore=SendOne(apiKeptSaveSame??new ApiKeptSave(signature,"",body,listEarlier[0].IdempotencyKey),funcAsk,isMaybeDoneBefore:true);
					listEarlier.ForEach(x => apiKeptSaves.NoteMoney(x,isSettled:true));
					return new Hl7ChargeSent(isSent:true,isEarlierSent:false,listProcNumsSentBefore:listSentBefore);
				}
				catch(ApiException ex) when(ex.Code==CodeOtherContent) {
					ApiLog.Write("HL7: an earlier try of a charge had arrived; it is asked what became of it.");
				}
				bool isEarlierSent=listEarlier.Any(x => IsEarlierSent(x,funcAsk));
				listEarlier.ForEach(x => apiKeptSaves.NoteMoney(x,isSettled:true));
				if(isEarlierSent && hl7ChargeSource==Hl7ChargeSource.AppointmentFinish) {//an appointment's charges go once
					return new Hl7ChargeSent(isSent:false,isEarlierSent:true);
				}
				return new Hl7ChargeSent(isSent:true,isEarlierSent:isEarlierSent,listProcNumsSentBefore:SendOne(new ApiKeptSave(signature,"",body),funcAsk));
			}
			return new Hl7ChargeSent(isSent:true,isEarlierSent:false,listProcNumsSentBefore:SendOne(new ApiKeptSave(signature,"",body),funcAsk));
		}

		private static void AskTooOld(List<(ApiKeptSave apiKeptSave,DateTimeOffset dateTime)> listTooOld,Func<string,bool>? funcAskTooOld) {
			if(listTooOld.Count==0) {
				return;
			}
			DateTime dateTime=PracticeClock.FromApi(listTooOld[0].dateTime);
			string question="An earlier try, of "+dateTime.ToShortDateString()+" "+dateTime.ToShortTimeString()+", got no answer, and it is too long ago to find out whether it was sent. If it was, the other program then has it twice. Send now?";
			if(funcAskTooOld?.Invoke(question)!=true) {
				throw new SetupLists.ApiConfirmDeclinedException(new ApiException(ApiOperations.SendHl7Charges.OperationId,0,CodeEarlierTryUnknown,"","It is not known whether an earlier try was sent."));
			}
			listTooOld.ForEach(x => SetupLists.SetupListCalls.GetSession().KeptSaves.NoteMoney(x.apiKeptSave,isSettled:true));
		}

		///<summary>An earlier try once more, word for word, which says what became of it: true when it was sent, then or now. Throws when there is no answer again.</summary>
		private static bool IsEarlierSent(ApiKeptSave apiKeptSave,Func<ApiQuestion,string?> funcAsk) {
			try {
				SendOne(apiKeptSave,funcAsk);
				return true;
			}
			catch(ApiException ex) when(!ex.IsMaybeDone) {//refused, or another content than the one that arrived
				return ex.Code==CodeAlreadySent;
			}
		}

		///<summary>isMaybeDoneBefore: a try with its key has gone before, with another content. Returns the procedures that had gone before and are not in this message.</summary>
		private static IReadOnlyList<long> SendOne(ApiKeptSave apiKeptSave,Func<ApiQuestion,string?> funcAsk,bool isMaybeDoneBefore=false) {
			ApiKeptSaves apiKeptSaves=SetupLists.SetupListCalls.GetSession().KeptSaves;
			SendHl7ChargesRequest saved=new SendHl7ChargesRequest();//only the key of this one try
			if(isMaybeDoneBefore || apiKeptSaves.GetUnsettled(apiKeptSave.Signature)!=null) {
				apiKeptSaves.Keep(saved,apiKeptSave);
			}
			try {
				JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(saved,ApiOperations.SendHl7Charges,apiKeptSave.Body,funcAsk,what:"charge",apiKeptSaveAgain:apiKeptSave).Value!;
				apiKeptSaves.NoteMoney(apiKeptSave,isSettled:true);
				return (jsonObject["ProcNumsSentBefore"] as JsonArray??new JsonArray()).Select(x => SetupLists.SetupListsApi.GetLong(x)).Where(x => x>0).ToList();
			}
			catch(ApiException ex) {
				//With the answer to a question it went with a key of its own.
				apiKeptSaves.NoteMoney(ex.IsMaybeDone ? apiKeptSaves.Get(saved)??apiKeptSave : apiKeptSave,isSettled:!ex.IsMaybeDone);
				throw;
			}
		}

		///<summary>A refusal of these says only in its detail why: its title is "The message cannot be sent" for all of them.</summary>
		public static bool IsDetailForUser(string operationId) {
			return operationId==ApiOperations.SendHl7Charges.OperationId || operationId==ApiOperations.RetryHL7Msg.OperationId;
		}

		///<summary>What staff read of a charge that failed. Without an answer it may have been sent, so they aren't told that it was not.</summary>
		public static string GetTextNotSent(ApiException apiException,string textNotSent,string textMaybeSent) {
			return apiException.IsMaybeDone ? textMaybeSent : textNotSent;
		}
		#endregion Charges

		#region A failed message once more
		///<summary>What staff are asked before a message is read or sent once more; "" for one that failed, as the other program has nothing of it.</summary>
		public static string GetQuestionBeforeRetry(OpenPmsDentalBusiness.HL7Msg hL7Msg) {
			if(hL7Msg.HL7Status!=HL7MessageStatus.OutSent) {
				return "";
			}
			return "This message was sent on "+hL7Msg.DateTStamp.ToShortDateString()+". Send it once more? The other program may then have it twice."
				+(!HasControlNumber(hL7Msg.MsgText??"") ? " The other program can't tell the two apart." : "");//eClinicalWorks' older format has no number of its own for a message
		}

		///<summary>Whether the message has a number of its own, the tenth field of its first segment (MSH-10).</summary>
		private static bool HasControlNumber(string msgText) {
			if(msgText.Length<4 || !msgText.StartsWith("MSH",StringComparison.Ordinal)) {
				return false;
			}
			string[] arrayFields=msgText.Split(new[] { '\r','\n' },2)[0].Split(msgText[3]);
			return arrayFields.Length>9 && arrayFields[9].Trim()!="";
		}

		///<summary>Whether a message of this state can be read or sent once more, by an API that exchanges messages.</summary>
		public static bool IsRetryOffered(HL7MessageStatus hL7MessageStatus) {
			if(!IsExchanged(Hl7Exchange.Definition) && !IsExchanged(Hl7Exchange.EcwOlder)) {
				return false;
			}
			return hL7MessageStatus==HL7MessageStatus.InFailed || hL7MessageStatus==HL7MessageStatus.OutFailed || (hL7MessageStatus==HL7MessageStatus.OutSent && IsSendAgainKnown());
		}

		///<summary>Tests only: decides IsSendAgainKnown.</summary>
		public static bool? IsSendAgainKnownOverride { get; set; }
		private const string SEND_AGAIN="SendAgain";

		///<summary>Whether the specification that this program is made from has the member that sends a message which was sent once more. The servers that exchange messages have it since their first version.</summary>
		private static bool IsSendAgainKnown() {
			return IsSendAgainKnownOverride??ApiOperations.RetryHL7Msg.TypeRequest?.GetProperty(SEND_AGAIN)!=null;
		}

		///<summary>Reads a message that came in once more, or lets one to the other program wait again. One that was sent goes as a new message, whose note names the old one. Returns the message as it is now, or the new one; listLeftOut: what of a message that was taken the practice has no entry
		///for, as "segment number". Throws ApiException when it is in another state by now, or its text is gone.</summary>
		public static OpenPmsDentalBusiness.HL7Msg Retry(OpenPmsDentalBusiness.HL7Msg hL7Msg,out List<string> listLeftOut) {
			JsonObject? body=ApiOperations.RetryHL7Msg.TypeRequest==null ? null : new JsonObject();//a specification without SendAgain has no request here
			if(hL7Msg.HL7Status==HL7MessageStatus.OutSent) {
				body=new JsonObject { [SEND_AGAIN]=true };
			}
			ApiResponse<JsonObject> apiResponse=AppointmentCalls.Save<JsonObject>(hL7Msg,ApiOperations.RetryHL7Msg,body,pathValues:AppointmentCalls.Path(nameof(hL7Msg.HL7MsgNum),hL7Msg.HL7MsgNum),what:"message");
			JsonObject jsonObject=apiResponse.Value!;
			if(!(jsonObject[nameof(RetryHL7MsgResponse.HL7Msg)] is JsonObject jsonObjectMsg)) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.RetryHL7Msg.OperationId,nameof(RetryHL7MsgResponse.HL7Msg));
			}
			listLeftOut=(jsonObject[nameof(RetryHL7MsgResponse.LeftOut)] as JsonArray??new JsonArray()).OfType<JsonObject>()
				.Select(x => (string?)x[nameof(RetryHL7MsgResponseLeftOutItem.Segment)]+" "+x[nameof(RetryHL7MsgResponseLeftOutItem.Sequence)]).ToList();
			return Ledger.LedgerCalls.ToRow<OpenPmsDentalBusiness.HL7Msg>(jsonObjectMsg,ApiOperations.RetryHL7Msg);
		}
		#endregion A failed message once more

		#region A definition's connection
		///<summary>What the API says of a definition's connection, for staff; "" when it exchanges nothing for it.</summary>
		public static string GetTextOfExchange(HL7DefWholeExchange? exchange,Func<DateTimeOffset,DateTime> funcToLocal) {
			if(exchange==null) {
				return "";
			}
			string text=exchange.IsRunning ? "Running." : "Not running.";
			if(exchange.DateTLastContact!=null) {
				DateTime dateTime=funcToLocal(exchange.DateTLastContact.Value);
				text+=" Last contact: "+dateTime.ToShortDateString()+" "+dateTime.ToShortTimeString()+".";
			}
			return text+GetTextOfProblem(exchange," ");
		}

		///<summary>What is wrong with the connection, in the API's words; "" when nothing is.</summary>
		public static string GetTextOfProblem(HL7DefWholeExchange? exchange,string before="") {
			if(exchange==null || string.IsNullOrEmpty(exchange.Problem)) {
				return "";
			}
			return before+(string.IsNullOrWhiteSpace(exchange.ProblemText) ? exchange.Problem : exchange.ProblemText);
		}

		///<summary>The addresses that may connect, as they are typed: separated by commas, semicolons, blanks or line ends. Returns "", or what is wrong with them for staff.</summary>
		public static string ReadAddresses(string text,out List<string> listAddresses) {
			listAddresses=new List<string>();
			string[] arrayTyped=text.Split(new[] { ',',';',' ','\t','\r','\n' },StringSplitOptions.RemoveEmptyEntries);
			if(arrayTyped.Length>AddressesMax) {
				return "At most "+AddressesMax+" addresses may connect.";
			}
			foreach(string typed in arrayTyped) {
				//"1.2" and "5" are addresses to .NET too; nobody means them.
				if(!System.Net.IPAddress.TryParse(typed,out System.Net.IPAddress? iPAddress)
					|| (iPAddress.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork && iPAddress.ToString()!=typed))
				{
					return "This is not an IP address: "+typed;
				}
				if(IsOfNoComputer(iPAddress)) {
					return "This is not the address of one computer: "+typed;
				}
				if(!listAddresses.Contains(iPAddress.ToString())) {
					listAddresses.Add(iPAddress.ToString());
				}
			}
			return "";
		}

		///<summary>"Any address", everybody at once, or a group: named as the one that may connect, it could let everybody in.</summary>
		private static bool IsOfNoComputer(System.Net.IPAddress iPAddress) {
			if(iPAddress.IsIPv4MappedToIPv6) {
				return IsOfNoComputer(iPAddress.MapToIPv4());
			}
			if(iPAddress.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork) {
				byte[] arrayBytes=iPAddress.GetAddressBytes();
				return arrayBytes[0]==0 || arrayBytes[0]>=224;//224 to 239 groups, 240 to 255 reserved with the broadcast
			}
			return iPAddress.Equals(System.Net.IPAddress.IPv6Any) || iPAddress.IsIPv6Multicast;
		}

		///<summary>As saveHL7Def takes them.</summary>
		public const int AddressesMax=20;

		///<summary>Whether a folder is on a share (\\server\share...), the only place that the API's server can read from and write to. Returns "", or what is wrong with it for staff.</summary>
		public static string GetProblemOfFolder(string folder) {
			string[] arrayParts=folder.Trim().Split('\\');
			if(arrayParts.Length<4 || arrayParts[0]!="" || arrayParts[1]!="" || arrayParts[2]=="" || arrayParts[2]=="." || arrayParts[2]=="?" || arrayParts[3]=="") {
				return "The folder must be on a share that the OpenPMS API's server can reach, for example \\\\server\\share\\folder: "+folder.Trim();
			}
			string server=arrayParts[2];
			string share=arrayParts[3];
			bool isOwnComputer=server.Equals("localhost",StringComparison.OrdinalIgnoreCase) || server.EndsWith(".localhost",StringComparison.OrdinalIgnoreCase)
				|| server.Equals("--1.ipv6-literal.net",StringComparison.OrdinalIgnoreCase) || (System.Net.IPAddress.TryParse(server,out System.Net.IPAddress? iPAddress) && System.Net.IPAddress.IsLoopback(iPAddress));
			if(isOwnComputer) {
				return "This names whatever computer reads it, and for the OpenPMS API that is its own server. Type the name of the computer that has the share: "+folder.Trim();
			}
			if(share.Equals("ADMIN$",StringComparison.OrdinalIgnoreCase) || (share.Length==2 && share[1]=='$' && char.IsAsciiLetter(share[0]))) {
				return "This is a computer's whole disk, not a shared folder. Share a folder for the messages and type its name: "+folder.Trim();
			}
			return "";
		}
		#endregion A definition's connection
	}
}

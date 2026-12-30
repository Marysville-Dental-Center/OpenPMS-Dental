// CH-DELIVERY (docs/specs/consistency-fixes.md, section 1; docs/port-notes/CH-DELIVERY.md): where a claim sent through the OpenPMS API is, as Edit
// Claim's Delivery row and the Outstanding Insurance Claims' Delivery field show it: the claim's newest delivery at the API (Held, Failed with its
// reason, To mail, Sending, Delivered, Cancelled), Send Later and Send Now on a failed claim (CH-SENDNOW; back to Waiting to Send, the program's own write; Send Now then sends it), and the question
// asked before a claim that is held, waiting to be mailed or being sent is sent or set to send again. The claim row stays the program's; the API's
// delivery is read only. Kept out of the windows so it is testable without one. The API sends numbers only; the log gets claim and delivery
// numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>What a claim's newest delivery at the OpenPMS API says, as Edit Claim's Delivery row shows it.</summary>
	public enum ClaimDeliveryKind {
		///<summary>The claim's newest history entry is not a send through the OpenPMS API: no row.</summary>
		NotSentThroughApi,
		///<summary>The API has no delivery for the claim.</summary>
		NotKnown,
		Held,
		Failed,
		ToMail,
		Mailed,
		Sending,
		Delivered,
		Cancelled,
		///<summary>A state this build does not know: shown as the API wrote it.</summary>
		Other,
		///<summary>The API did not answer, or does not offer the deliveries.</summary>
		Unknown,
		///<summary>The user has neither Claim Send nor Claim View.</summary>
		NoPermission,
	}

	///<summary>The view of Claims to Send that holds a claim (its Show box, in order).</summary>
	public enum ClaimsToSendView {
		Held=0,
		ToMail=1,
		Failed=2,
		///<summary>SEAT-DATE-2 (docs/specs/seat-date-claims.md, section 3): the claims the OpenPMS API keeps until their procedures' seat; in the
		///Show box only when the API serves the feature ClaimSeatDate.</summary>
		WaitingForSeat=3,
	}

	///<summary>A claim's delivery state: the kind, the row's text and what the buttons act on.</summary>
	public sealed class ClaimDeliveryState {
		public ClaimDeliveryKind Kind;
		///<summary>The Delivery row's text, untranslated (OpenPmsApiClaimDelivery.GetText gives it translated).</summary>
		public string Text="";
		public long DeliveryNum;
		///<summary>To mail: the mailing waiting to be printed and mailed (0: none named).</summary>
		public long MailingNum;
		///<summary>The API's words: Failed, the first failed part's reason, bounded; Unknown, the message; Delivered, the payer's reference; Other, the
		///state as the API wrote it.</summary>
		public string Reason="";
		///<summary>Failed: the API tries this delivery again by itself (a failed part waits for the payer's site, a fix or its worker). Never a claim that may be with the payer: no
		///software sends that one again.</summary>
		public bool IsRetriedByApi;
		///<summary>Failed: the claim may be with the payer and is being looked for on its site, over some days. It is not sent again meanwhile.</summary>
		public bool IsLookedFor;
		///<summary>Failed: the payer may already hold the claim, or it is not known (OpenPmsApiClaimsToSend.IsMayBeWithPayer), so a person checks with the
		///payer before it is sent again.</summary>
		public bool IsMayBeWithPayer;
		///<summary>Of a failed delivery, for what is said of a claim that may be with the payer (OpenPmsApiClaimsToSend.GetMayBeWithPayerMessage).</summary>
		public List<ClearinghouseDeliveryPart> ListParts=new List<ClearinghouseDeliveryPart>();

		///<summary>Send Later and Send Now (Send Again before CH-SENDNOW) are shown on a failed claim only.</summary>
		public bool IsSendAgainShown => Kind==ClaimDeliveryKind.Failed;

		///<summary>Claims to Send (the in-context shortcut) is shown for the claims waiting there: Held, To mail and Failed.</summary>
		public bool IsClaimsToSendShown => Kind==ClaimDeliveryKind.Held || Kind==ClaimDeliveryKind.ToMail || Kind==ClaimDeliveryKind.Failed;

		///<summary>The view of Claims to Send that holds the claim.</summary>
		public ClaimsToSendView View => Kind==ClaimDeliveryKind.ToMail ? ClaimsToSendView.ToMail
			: Kind==ClaimDeliveryKind.Failed ? ClaimsToSendView.Failed : ClaimsToSendView.Held;
	}

	///<summary>A choice of the question asked before a held, mailed or sending claim is sent again.</summary>
	public enum ClaimResendChoice {
		OpenClaimsToSend,
		ChangeAnyway,
		CancelMailingAndContinue,
		Cancel,
	}

	///<summary>The question asked before a claim is sent or set to send again, and its choices (Cancel last).</summary>
	public sealed class ClaimResendQuestion {
		///<summary>The question (one of the Question constants, translated by the window).</summary>
		public string Text="";
		///<summary>Unknown: why the delivery could not be checked (the API's words, not translated). A warning: what is known of the claim (translated). "" otherwise.</summary>
		public string Detail="";
		public List<ClaimResendChoice> ListChoices=new List<ClaimResendChoice>();
		///<summary>The claim may be with the payer: the question warns, and its default answer is No.</summary>
		public bool IsWarning;
	}

	///<summary>A cell of the Outstanding Insurance Claims' Delivery field.</summary>
	public sealed class OutstandingDeliveryCell {
		public string Text="";
		///<summary>Unknown: why (the API's message). Failed: that the claim may be with the payer. "" otherwise.</summary>
		public string ToolTip="";
	}

	public static class OpenPmsApiClaimDelivery {
		///<summary>The most characters of a failed part's reason and of a message the row shows (the design: 300).</summary>
		public const int MaxReasonLength=300;
		///<summary>The most per-claim reads of a fill (Outstanding Insurance Claims, Claims to Send's Failed); beyond them a failed claim shows Failed.
		///</summary>
		public const int MaxClaimReads=200;
		public const string StateAwaitingMail="AwaitingMail";
		public const string StateMailed="Mailed";
		public const string StatePending="Pending";
		public const string StateSent="Sent";
		public const string StateConfirmed="Confirmed";
		public const string StateCancelled="Cancelled";
		///<summary>Claims to Send's State for a failed delivery whose claim was sent again since (its newest delivery is another one).</summary>
		public const string StateSentAgain="Sent again";
		public const string TextHeld="Held: waiting in Claims to Send";
		public const string TextFailed="Failed";
		public const string TextToMail="To mail: waiting in Claims to Send";
		public const string TextMailed="Mailed";
		public const string TextSending="Sending";
		public const string TextDelivered="Delivered";
		public const string TextCancelled="Cancelled";
		///<summary>CLAIM-ONCE (OpenPMS-Dental-API-Service d614bb3: a claim is never sent twice by itself): a claim at Waiting to Send whose earlier
		///delivery is under way, or was cancelled for the new one.</summary>
		public const string TextWaitingEarlier="Waiting: its earlier delivery is still being worked on. It goes out once.";
		public const string TextCancelledForNew="Cancelled: the claim goes out new with the next claims sent.";
		///<summary>What a failed part waits for when the API tries it again by itself (the specification's WaitingFor).</summary>
		private static readonly HashSet<string> _hashSetWaitingRetried=new HashSet<string>(StringComparer.Ordinal) { "Site","WorkflowFix","WorkerRestart" };
		public const string TextNotKnown="Not known to the OpenPMS API";
		public const string TextUnknown="Unknown";
		public const string TextNoPermission="Not shown: needs the Claim Send or Claim View permission";
		///<summary>The Outstanding Insurance Claims' cells.</summary>
		public const string CellHeld="Held";
		public const string CellFailed="Failed";
		public const string CellToMail="To mail";
		public const string CellUnknown="Unknown";
		///<summary>The display field's internal name (category OutstandingInsReport).</summary>
		public const string FieldDelivery="Delivery";
		public const string QuestionHeld="This claim waits in Claims to Send. Send it from there: sending it again here gives the payer two copies when the held "
			+"one is sent.";
		public const string QuestionToMail="This claim waits to be printed and mailed by the OpenPMS API.";
		public const string QuestionSending="The OpenPMS API is sending this claim now.";
		public const string QuestionUnknown="The delivery could not be checked:";
		public const string ChoicesHeld="Yes opens Claims to Send, No changes it anyway, Cancel goes back.";
		public const string ChoiceCancelMailing="Cancel the mailing and continue?";
		public const string ChoiceChangeAnyway="Change it anyway?";
		///<summary>Send Later's question (CH-SENDNOW, owner 2026-12-21: Send Again renamed for what it does).</summary>
		public const string QuestionSendAgain="If the claim is on the payer's site already, do not send it again: the payer would get it twice. Put the claim back "
			+"to Waiting to Send? Nothing is sent now: the claim, as you save it, goes with the next claims sent from Insurance Claims.";
		///<summary>CH-SENDNOW: Send Now's question.</summary>
		public const string QuestionSendNow="If the claim is on the payer's site already, do not send it again: the payer would get it twice. Save your changes "
			+"and send the claim now?";
		///<summary>The same two for a claim that may be with the payer, whose warning stands before them: that it is not on the site proves nothing.</summary>
		public const string QuestionSendAgainWarned="Put the claim back to Waiting to Send anyway? Nothing is sent now: the claim, as you save it, goes with the next claims sent from Insurance Claims.";
		public const string QuestionSendNowWarned="Sent again, it could reach the payer twice. Save your changes and send the claim now anyway?";
		public const string MessageNoReason="The OpenPMS API could not deliver this claim.";
		///<summary>What a Delivered claim's number is called (owner, 2026-12-22). Only an electronic part has one: the payer's own claim number.</summary>
		public const string TextPayerReference="payer's claim number";
		public const string MessageNeedsClaimSend="Send Later and Send Now need the Claim Send permission.";
		///<summary>The reason a mailing is cancelled with when the claim is sent again from Edit Claim.</summary>
		public const string ReasonCancelMailing="Sent again from Edit Claim";

		///<summary>True when the claim's newest history entry (listHistory: Etranss.GetHistoryOneClaim's sends and prints) is a send by a clearinghouse
		///whose connection is the OpenPMS API (funcCommBridge: an HQ ClearinghouseNum to its CommBridge, null when there is none). A claim printed or
		///sent another way since is not.</summary>
		public static bool IsSentThroughApi(List<Etrans> listHistory,Func<long,EclaimsCommBridge?> funcCommBridge) {
			Etrans? etransNewest=listHistory.OrderByDescending(x => x.DateTimeTrans).ThenByDescending(x => x.EtransNum).FirstOrDefault();
			if(etransNewest==null || etransNewest.Etype!=EtransType.ClaimSent || etransNewest.ClearingHouseNum==0) {
				return false;
			}
			return funcCommBridge(etransNewest.ClearingHouseNum)==EclaimsCommBridge.OpenPmsApi;
		}

		///<summary>The claims of listHistory (the sends and prints of many claims) whose newest entry is a send through the OpenPMS API.</summary>
		public static HashSet<long> GetClaimNumsSentThroughApi(List<Etrans> listHistory,Func<long,EclaimsCommBridge?> funcCommBridge) {
			HashSet<long> hashSetClaimNums=new HashSet<long>();
			foreach(IGrouping<long,Etrans> grouping in listHistory.Where(x => x.ClaimNum>0).GroupBy(x => x.ClaimNum)) {
				if(IsSentThroughApi(grouping.ToList(),funcCommBridge)) {
					hashSetClaimNums.Add(grouping.Key);
				}
			}
			return hashSetClaimNums;
		}

		///<summary>An HQ clearinghouse's connection from the cache; null when there is none.</summary>
		public static EclaimsCommBridge? GetCommBridgeFromCache(long clearinghouseNum) {
			return Clearinghouses.GetClearinghouse(clearinghouseNum)?.CommBridge;
		}

		///<summary>What sends or prints a claim: the entry types of Etranss.GetHistoryOneClaim.</summary>
		public static readonly IReadOnlyList<EtransType> SentTypes=new[] { EtransType.Claim_CA,EtransType.ClaimCOB_CA,EtransType.Predeterm_CA,EtransType.ClaimReversal_CA,EtransType.ClaimSent,EtransType.Claim_Ramq,
			EtransType.ClaimPrinted };

		///<summary>The sends and prints of the claims (SentTypes), a thousand claims a query. Through the OpenPMS API when the claims are read there: throws ApiException when any part of them has no answer,
		///since callers decide by it whether a claim may already be with the payer.</summary>
		public static List<Etrans> GetHistoryForClaims(List<long> listClaimNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Etrans>>(MethodBase.GetCurrentMethod(),listClaimNums);
			}
			List<Etrans> listEtrans=new List<Etrans>();
			List<long> listDistinct=listClaimNums.Where(x => x>0).Distinct().ToList();
			if(ApiRouting.IsReadRouted(ApiArea.Claims)) {//API-READS
				return listDistinct.Count==0 ? listEtrans : Api.Rows.ApiRows.List(new Api.Rows.EtransFilter { ClaimNums=listDistinct }).FindAll(x => SentTypes.Contains(x.Etype));
			}
			for(int i=0;i<listDistinct.Count;i+=1000) {
				string command="SELECT * FROM etrans WHERE ClaimNum IN("+string.Join(",",listDistinct.Skip(i).Take(1000).Select(x => POut.Long(x)))+") "
					+"AND Etype IN("+string.Join(",",SentTypes.Select(x => POut.Int((int)x)))+")";
				listEtrans.AddRange(Crud.EtransCrud.SelectMany(command));
			}
			return listEtrans;
		}

		///<summary>The state the claim's newest delivery (null: none) shows.</summary>
		public static ClaimDeliveryState GetState(ClearinghouseDelivery? clearinghouseDelivery) {
			ClaimDeliveryState claimDeliveryState=new ClaimDeliveryState();
			if(clearinghouseDelivery==null) {
				claimDeliveryState.Kind=ClaimDeliveryKind.NotKnown;
				claimDeliveryState.Text=TextNotKnown;
				return claimDeliveryState;
			}
			claimDeliveryState.DeliveryNum=clearinghouseDelivery.DeliveryNum;
			switch(clearinghouseDelivery.State) {
				case ClearinghouseApiClient.StateHeld:
					claimDeliveryState.Kind=ClaimDeliveryKind.Held;
					claimDeliveryState.Text=TextHeld;
					break;
				case ClearinghouseApiClient.StateFailed:
					claimDeliveryState.Kind=ClaimDeliveryKind.Failed;
					claimDeliveryState.Reason=CleanText(clearinghouseDelivery.Parts.FirstOrDefault(x => x.State==ClearinghouseApiClient.StateFailed)?.FailReason,
						MaxReasonLength);
					claimDeliveryState.ListParts=clearinghouseDelivery.Parts;
					claimDeliveryState.IsMayBeWithPayer=OpenPmsApiClaimsToSend.IsMayBeWithPayer(clearinghouseDelivery);
					claimDeliveryState.IsLookedFor=clearinghouseDelivery.Parts.Any(x => OpenPmsApiClaimsToSend.IsLookedFor(x));
					claimDeliveryState.IsRetriedByApi=!claimDeliveryState.IsLookedFor && clearinghouseDelivery.MayBeWithPayer!=true
						&& clearinghouseDelivery.Parts.Any(x => x.State==ClearinghouseApiClient.StateFailed && x.MayBeWithPayer!=true && _hashSetWaitingRetried.Contains(x.WaitingFor??""));
					break;
				case StateAwaitingMail:
					claimDeliveryState.Kind=ClaimDeliveryKind.ToMail;
					claimDeliveryState.Text=TextToMail;
					ClearinghouseDeliveryPart? partMail=clearinghouseDelivery.Parts.FirstOrDefault(x => x.MailingNum>0 && x.State==StateAwaitingMail)
						??clearinghouseDelivery.Parts.FirstOrDefault(x => x.MailingNum>0);
					claimDeliveryState.MailingNum=partMail?.MailingNum??0;
					break;
				case StateMailed:
					claimDeliveryState.Kind=ClaimDeliveryKind.Mailed;
					claimDeliveryState.Text=TextMailed;
					break;
				case StatePending:
				case StateSent:
					claimDeliveryState.Kind=ClaimDeliveryKind.Sending;
					claimDeliveryState.Text=TextSending;
					break;
				case StateConfirmed:
					claimDeliveryState.Kind=ClaimDeliveryKind.Delivered;
					claimDeliveryState.Reason=CleanText(clearinghouseDelivery.Parts.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.ConfirmationNumber))
						?.ConfirmationNumber,50);
					claimDeliveryState.Text=TextDelivered;
					break;
				case StateCancelled:
					claimDeliveryState.Kind=ClaimDeliveryKind.Cancelled;
					claimDeliveryState.Text=TextCancelled;
					break;
				default:
					claimDeliveryState.Kind=ClaimDeliveryKind.Other;
					claimDeliveryState.Reason=CleanText(clearinghouseDelivery.State,50);
					break;
			}
			claimDeliveryState.Text=GetText(claimDeliveryState,x => x);
			return claimDeliveryState;
		}

		///<summary>The state when the API did not answer: Unknown and its message.</summary>
		public static ClaimDeliveryState GetStateUnknown(string message) {
			ClaimDeliveryState claimDeliveryState=new ClaimDeliveryState { Kind=ClaimDeliveryKind.Unknown,Reason=CleanText(message,MaxReasonLength) };
			claimDeliveryState.Text=GetText(claimDeliveryState,x => x);
			return claimDeliveryState;
		}

		public static ClaimDeliveryState GetStateNoPermission() {
			return new ClaimDeliveryState { Kind=ClaimDeliveryKind.NoPermission,Text=TextNoPermission };
		}

		///<summary>Reads the claim's newest delivery (off the UI thread) and gives its state: NoPermission when hasPermission is false (neither Claim
		///Send nor Claim View, nothing asked) or the API refuses (403); Unknown with the message when the API does not answer or offer it.</summary>
		public static ClaimDeliveryState ReadState(ClearinghouseApiClient clearinghouseApiClient,long claimNum,bool hasPermission) {
			if(!hasPermission) {
				return GetStateNoPermission();
			}
			try {
				return GetState(clearinghouseApiClient.GetNewestDelivery(claimNum));
			}
			catch(ApiException ex) when(ex.Status==403) {
				return GetStateNoPermission();
			}
			catch(ApiException ex) {
				ApiLog.Write("CH-DELIVERY: claim "+claimNum.ToString(CultureInfo.InvariantCulture)+"'s delivery not read: "+ex.GetType().Name);
				return GetStateUnknown(ex.Message);
			}
			catch(ClearinghouseApiNotServedException ex) {
				return GetStateUnknown(ex.Message);
			}
		}

		///<summary>Edit Claim's read (off the UI thread): the claim's sends and prints from the practice database, then, when its newest one is a send
		///through the OpenPMS API, its newest delivery (ReadState); NotSentThroughApi otherwise, and nothing is asked of the API.</summary>
		public static ClaimDeliveryState ReadStateFromDb(ClearinghouseApiClient clearinghouseApiClient,long claimNum,bool hasPermission) {
			if(!IsSentThroughApi(Etranss.GetHistoryOneClaim(claimNum),GetCommBridgeFromCache)) {
				return new ClaimDeliveryState { Kind=ClaimDeliveryKind.NotSentThroughApi };
			}
			return ReadState(clearinghouseApiClient,claimNum,hasPermission);
		}

		///<summary>READS-RD6: the state from getClaimEdit's answer.</summary>
		public static ClaimDeliveryState GetStateOfEdit(Api.ClaimsArea.ClaimEditDeliveryState claimEditDeliveryState,ClearinghouseDelivery? clearinghouseDelivery,bool hasPermission) {
			if(claimEditDeliveryState==Api.ClaimsArea.ClaimEditDeliveryState.NotThroughApi) {
				return new ClaimDeliveryState { Kind=ClaimDeliveryKind.NotSentThroughApi };
			}
			if(!hasPermission) {
				return GetStateNoPermission();
			}
			if(claimEditDeliveryState==Api.ClaimsArea.ClaimEditDeliveryState.NotFound) {
				return GetState(null);
			}
			return claimEditDeliveryState==Api.ClaimsArea.ClaimEditDeliveryState.Known && clearinghouseDelivery!=null ? GetState(clearinghouseDelivery) : GetStateUnknown("");
		}

		///<summary>READS-RD6: as ReadStateFromDb, the claim asked for now.</summary>
		public static ClaimDeliveryState ReadStateOfEdit(long claimNum,bool hasPermission) {
			try {
				Api.ClaimsArea.ClaimEditData? claimEditData=Api.ClaimsArea.ClaimReads.Read(claimNum);
				return claimEditData==null ? new ClaimDeliveryState { Kind=ClaimDeliveryKind.NotSentThroughApi } : GetStateOfEdit(claimEditData.DeliveryState,claimEditData.Delivery,hasPermission);
			}
			catch(ApiException ex) {
				ApiLog.Write("CH-DELIVERY: claim "+claimNum.ToString(CultureInfo.InvariantCulture)+"'s delivery not read: "+ex.GetType().Name);
				return ex.Status==403 ? GetStateNoPermission() : GetStateUnknown(ex.Message);
			}
		}

		///<summary>The question asked before a claim is sent or set to send again (Claim Status to Waiting to Send, Resend, Send); null when the state
		///needs none (failed and not with the payer, delivered, mailed, cancelled, not known, or not sent through the API).</summary>
		public static ClaimResendQuestion? GetResendQuestion(ClaimDeliveryState claimDeliveryState,Func<string,string>? funcTranslate=null) {
			ClaimResendQuestion claimResendQuestion=new ClaimResendQuestion();
			switch(claimDeliveryState.Kind) {
				case ClaimDeliveryKind.Held:
					claimResendQuestion.Text=QuestionHeld;
					claimResendQuestion.ListChoices.AddRange(new[] { ClaimResendChoice.OpenClaimsToSend,ClaimResendChoice.ChangeAnyway,ClaimResendChoice.Cancel });
					return claimResendQuestion;
				case ClaimDeliveryKind.ToMail:
					claimResendQuestion.Text=QuestionToMail;
					claimResendQuestion.ListChoices.AddRange(new[] { ClaimResendChoice.CancelMailingAndContinue,ClaimResendChoice.Cancel });
					return claimResendQuestion;
				case ClaimDeliveryKind.Sending:
					claimResendQuestion.Text=QuestionSending;
					claimResendQuestion.ListChoices.AddRange(new[] { ClaimResendChoice.ChangeAnyway,ClaimResendChoice.Cancel });
					return claimResendQuestion;
				case ClaimDeliveryKind.Unknown:
				case ClaimDeliveryKind.NoPermission:
					string reason=claimDeliveryState.Kind==ClaimDeliveryKind.NoPermission ? TextNoPermission : claimDeliveryState.Reason;
					claimResendQuestion.Text=QuestionUnknown;
					claimResendQuestion.Detail=(reason=="" ? TextUnknown : reason).TrimEnd('.')+".";
					claimResendQuestion.ListChoices.AddRange(new[] { ClaimResendChoice.ChangeAnyway,ClaimResendChoice.Cancel });
					return claimResendQuestion;
				case ClaimDeliveryKind.Failed when IsWarned(claimDeliveryState):
					claimResendQuestion.Text=QuestionWarned;
					claimResendQuestion.Detail=GetWarning(claimDeliveryState,funcTranslate??(x => x));
					claimResendQuestion.IsWarning=true;
					claimResendQuestion.ListChoices.AddRange(new[] { ClaimResendChoice.ChangeAnyway,ClaimResendChoice.Cancel });
					return claimResendQuestion;
				default:
					return null;
			}
		}

		///<summary>Whether a person is warned before this claim goes out again, on any way: it may be with the payer. Not while the API tries it again by itself: it goes out once.
		///</summary>
		public static bool IsWarned(ClaimDeliveryState claimDeliveryState) {
			return claimDeliveryState.Kind==ClaimDeliveryKind.Failed && claimDeliveryState.IsMayBeWithPayer && !claimDeliveryState.IsRetriedByApi;
		}

		///<summary>What the Delivery row and the questions say of such a claim; "" for any other.</summary>
		public static string GetWarning(ClaimDeliveryState claimDeliveryState,Func<string,string> funcTranslate) {
			if(!IsWarned(claimDeliveryState)) {
				return "";
			}
			string message=OpenPmsApiClaimsToSend.GetMayBeWithPayerMessage(claimDeliveryState.ListParts,funcTranslate);
			return message!="" ? message : funcTranslate(OpenPmsApiClaimsToSend.MessageMayBeWithPayer)+" "+funcTranslate(OpenPmsApiClaimsToSend.MessageAskThePayer);
		}

		///<summary>The question's text as the message box asks it: the question, then what the buttons do (Yes, No and Cancel for three choices; Yes
		///and No for two, Yes taking the first). funcTranslate: the window's translation of the constant parts (Lan.g); the API's words are not.
		///</summary>
		public static string GetQuestionText(ClaimResendQuestion claimResendQuestion,Func<string,string> funcTranslate) {
			if(claimResendQuestion.IsWarning) {
				return claimResendQuestion.Detail+"\r\n\r\n"+funcTranslate(claimResendQuestion.Text);
			}
			string text=funcTranslate(claimResendQuestion.Text)+(claimResendQuestion.Detail=="" ? "" : " "+claimResendQuestion.Detail);
			if(claimResendQuestion.ListChoices.Contains(ClaimResendChoice.OpenClaimsToSend)) {
				return text+"\r\n\r\n"+funcTranslate(ChoicesHeld);
			}
			if(claimResendQuestion.ListChoices.Contains(ClaimResendChoice.CancelMailingAndContinue)) {
				return text+"\r\n\r\n"+funcTranslate(ChoiceCancelMailing);
			}
			return text+"\r\n\r\n"+funcTranslate(ChoiceChangeAnyway);
		}

		///<summary>Send Later's question (Send Again before CH-SENDNOW), quoting the failed part's reason (the API's words, not translated).</summary>
		public static string GetSendAgainQuestion(ClaimDeliveryState claimDeliveryState,Func<string,string> funcTranslate) {
			return GetFailedReason(claimDeliveryState,funcTranslate)+"\r\n\r\n"+funcTranslate(IsWarned(claimDeliveryState) ? QuestionSendAgainWarned : QuestionSendAgain);
		}

		///<summary>CH-SENDNOW: Send Now's question, quoting the failed part's reason as Send Later's does.</summary>
		public static string GetSendNowQuestion(ClaimDeliveryState claimDeliveryState,Func<string,string> funcTranslate) {
			return GetFailedReason(claimDeliveryState,funcTranslate)+"\r\n\r\n"+funcTranslate(IsWarned(claimDeliveryState) ? QuestionSendNowWarned : QuestionSendNow);
		}

		private static string GetFailedReason(ClaimDeliveryState claimDeliveryState,Func<string,string> funcTranslate) {
			string warning=GetWarning(claimDeliveryState,funcTranslate);
			return (warning=="" ? "" : warning+"\r\n\r\n")+(claimDeliveryState.Reason=="" ? funcTranslate(MessageNoReason) : claimDeliveryState.Reason.TrimEnd('.')+".");
		}

		///<summary>The Delivery row's text: the state's constant (translated by funcTranslate) and the API's words after it (a failed part's reason,
		///the payer's reference, the message when the API did not answer).</summary>
		public static string GetText(ClaimDeliveryState claimDeliveryState,Func<string,string> funcTranslate) {
			return GetText(claimDeliveryState,isClaimWaiting:false,funcTranslate);
		}

		///<summary>CLAIM-ONCE: isClaimWaiting: the saved claim is at Waiting to Send. Then its earlier delivery under way, or tried again by the API, and one
		///cancelled for the new one say what becomes of the claim.</summary>
		public static string GetText(ClaimDeliveryState claimDeliveryState,bool isClaimWaiting,Func<string,string> funcTranslate) {
			if(isClaimWaiting && (claimDeliveryState.Kind==ClaimDeliveryKind.Sending
				|| (claimDeliveryState.Kind==ClaimDeliveryKind.Failed && claimDeliveryState.IsRetriedByApi)))
			{
				return funcTranslate(TextWaitingEarlier);
			}
			if(isClaimWaiting && claimDeliveryState.Kind==ClaimDeliveryKind.Cancelled) {
				return funcTranslate(TextCancelledForNew);
			}
			switch(claimDeliveryState.Kind) {
				case ClaimDeliveryKind.NotSentThroughApi:
					return "";
				case ClaimDeliveryKind.Failed when IsWarned(claimDeliveryState)://first what must not be missed: the row has one line, and its tip the rest
					return (claimDeliveryState.IsLookedFor ? "" : funcTranslate(TextFailed)+": ")+OpenPmsApiClaimsToSend.GetMayBeWithPayerLine(claimDeliveryState.ListParts,funcTranslate)
						+(claimDeliveryState.Reason=="" ? "" : " "+claimDeliveryState.Reason);
				case ClaimDeliveryKind.Failed:
					return claimDeliveryState.Reason=="" ? funcTranslate(TextFailed) : funcTranslate(TextFailed)+": "+claimDeliveryState.Reason;
				case ClaimDeliveryKind.Unknown:
					return claimDeliveryState.Reason=="" ? funcTranslate(TextUnknown) : funcTranslate(TextUnknown)+": "+claimDeliveryState.Reason;
				case ClaimDeliveryKind.Delivered:
					return claimDeliveryState.Reason=="" ? funcTranslate(TextDelivered)
						: funcTranslate(TextDelivered)+" ("+funcTranslate(TextPayerReference)+" "+claimDeliveryState.Reason+")";
				case ClaimDeliveryKind.Other:
					return claimDeliveryState.Reason;
				default:
					return funcTranslate(claimDeliveryState.Text);
			}
		}

		///<summary>The security log line of a claim set to Waiting to Send by Send Later or Send Now.</summary>
		public static string MakeSendAgainLogText(long deliveryNum) {
			return RecordReferenceText.Capitalize(RecordReferenceText.Of(RecordKind.Delivery,deliveryNum))+" failed at the OpenPMS API; set to Waiting to Send to send again.";
		}

		///<summary>Send Later's and Send Now's security log line for the claim that the program saved. While the OpenPMS API keeps the claims, it wrote the line with the save.</summary>
		public static void LogSendAgain(EnumPermType enumPermType,Claim claim,long deliveryNum,DateTime dateTimeClaimPrevious) {
			if(OpenPmsApiClearinghouse.IsClaimsAreaTheApis()) {
				return;
			}
			Api.SecurityArea.AuditTrailLines.EnterOwn(() => SecurityLogs.MakeLogEntry(enumPermType,claim.PatNum,MakeSendAgainLogText(deliveryNum),claim.ClaimNum,dateTimeClaimPrevious));
		}

		///<summary>Cancels the mailing of a claim sent again from Edit Claim, as Claims to Send's Cancel Mailing does (its key, the reason "Sent again
		///from Edit Claim"). True when the API took it; otherwise false with the API's words.</summary>
		public static bool CancelMailingForResend(ClearinghouseApiClient clearinghouseApiClient,long mailingNum,out string message) {
			if(mailingNum<=0) {
				message="The OpenPMS API named no mailing for this claim. Cancel it in Claims to Send, To mail.";
				return false;
			}
			return OpenPmsApiClaimsToSend.Cancel(clearinghouseApiClient,mailingNum,ReasonCancelMailing,out message);
		}

		///<summary>The Delivery cells of the Outstanding Insurance Claims (ClaimNum to its cell) from the held and failed deliveries and the mailings
		///waiting, for the claims sent through the API (hashSetClaimNumsApi). dictNewest: each failed claim's newest delivery as read (null: none);
		///a failed claim whose newest delivery is another one was sent again since and is not shown Failed. Held before To mail before Failed.</summary>
		public static Dictionary<long,OutstandingDeliveryCell> GetOutstandingCells(List<ClearinghouseDelivery> listHeld,List<ClearinghouseDelivery> listFailed,
			List<ClearinghouseMailing> listMailings,Dictionary<long,ClearinghouseDelivery?> dictNewest,HashSet<long> hashSetClaimNumsApi)
		{
			Dictionary<long,OutstandingDeliveryCell> dictCells=new Dictionary<long,OutstandingDeliveryCell>();
			foreach(ClearinghouseDelivery clearinghouseDelivery in listFailed) {
				long claimNum=clearinghouseDelivery.ClaimNum??0;
				if(!hashSetClaimNumsApi.Contains(claimNum)) {
					continue;
				}
				if(dictNewest.TryGetValue(claimNum,out ClearinghouseDelivery? deliveryNewest) && deliveryNewest!=null
					&& deliveryNewest.DeliveryNum!=clearinghouseDelivery.DeliveryNum)
				{
					continue;//sent again since
				}
				dictCells[claimNum]=new OutstandingDeliveryCell { Text=CellFailed,ToolTip=GetWarning(GetState(clearinghouseDelivery),x => Lans.g("FormRpOutstandingIns",x)) };
			}
			foreach(ClearinghouseMailing clearinghouseMailing in listMailings) {
				long claimNum=clearinghouseMailing.ClaimNum??0;
				if(hashSetClaimNumsApi.Contains(claimNum) && (clearinghouseMailing.State==OpenPmsApiClaimsToSend.StateMailingWaiting
					|| clearinghouseMailing.State==OpenPmsApiClaimsToSend.StateMailingPrinted))
				{
					dictCells[claimNum]=new OutstandingDeliveryCell { Text=CellToMail };
				}
			}
			foreach(ClearinghouseDelivery clearinghouseDelivery in listHeld) {
				long claimNum=clearinghouseDelivery.ClaimNum??0;
				if(hashSetClaimNumsApi.Contains(claimNum)) {
					dictCells[claimNum]=new OutstandingDeliveryCell { Text=CellHeld };
				}
			}
			return dictCells;
		}

		///<summary>Reads the Outstanding Insurance Claims' Delivery cells for the claims sent through the API (off the UI thread): the held and failed
		///deliveries and the mailings once each, page by page, then each failed claim's newest delivery (at most MaxClaimReads). No claim: nothing is
		///asked. When the API does not answer, every one of the claims is Unknown with the message as its tool tip.</summary>
		public static Dictionary<long,OutstandingDeliveryCell> ReadOutstandingCells(ClearinghouseApiClient clearinghouseApiClient,
			HashSet<long> hashSetClaimNumsApi)
		{
			Dictionary<long,OutstandingDeliveryCell> dictCells=new Dictionary<long,OutstandingDeliveryCell>();
			if(hashSetClaimNumsApi.Count==0) {
				return dictCells;
			}
			List<ClearinghouseDelivery> listHeld;
			List<ClearinghouseDelivery> listFailed;
			List<ClearinghouseMailing> listMailings;
			try {
				listHeld=clearinghouseApiClient.ListDeliveries(ClearinghouseApiClient.StateHeld);
				listFailed=clearinghouseApiClient.ListDeliveries(ClearinghouseApiClient.StateFailed);
				listMailings=clearinghouseApiClient.ListMailings(null);
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("CH-DELIVERY: the outstanding claims' deliveries not read: "+ex.GetType().Name);
				string toolTip=CleanText(ex.Message,MaxReasonLength);
				foreach(long claimNum in hashSetClaimNumsApi) {
					dictCells[claimNum]=new OutstandingDeliveryCell { Text=CellUnknown,ToolTip=toolTip };
				}
				return dictCells;
			}
			List<long> listClaimNumsFailed=listFailed.Select(x => x.ClaimNum??0).Where(x => hashSetClaimNumsApi.Contains(x)).Distinct().ToList();
			Dictionary<long,ClearinghouseDelivery?> dictNewest=ReadNewest(clearinghouseApiClient,listClaimNumsFailed);
			return GetOutstandingCells(listHeld,listFailed,listMailings,dictNewest,hashSetClaimNumsApi);
		}

		///<summary>The Outstanding Insurance Claims' fill (off the UI thread): which of the claims were sent through the OpenPMS API, from their sends
		///and prints in the practice database, then their cells (ReadOutstandingCells). Nothing is read when this computer has no OpenPMS API address.
		///</summary>
		public static Dictionary<long,OutstandingDeliveryCell> ReadOutstandingCellsFromDb(Func<ClearinghouseApiClient> funcClient,List<long> listClaimNums) {
			if(listClaimNums.Count==0 || !OpenPmsApiClaimsToSend.IsShown()) {
				return new Dictionary<long,OutstandingDeliveryCell>();
			}
			HashSet<long> hashSetClaimNumsApi;
			try {
				hashSetClaimNumsApi=GetClaimNumsSentThroughApi(GetHistoryForClaims(listClaimNums),GetCommBridgeFromCache);
			}
			catch(ApiException ex) {//the claims are listed all the same; how each was sent isn't known
				ApiLog.Write("CH-DELIVERY: the outstanding claims' sends not read: "+ex.GetType().Name);
				return listClaimNums.Distinct().ToDictionary(x => x,x => new OutstandingDeliveryCell { Text=CellUnknown,ToolTip=CleanText(ex.Message,MaxReasonLength) });
			}
			if(hashSetClaimNumsApi.Count==0) {
				return new Dictionary<long,OutstandingDeliveryCell>();
			}
			return ReadOutstandingCells(funcClient(),hashSetClaimNumsApi);
		}

		#region Before a claim goes out again
		///<summary>Those of the claims that may be with the payer, by their newest delivery at the API, whatever way they are to go now (electronically by any clearinghouse, printed,
		///by mail or fax); message: why it could not be checked ("" when it was). Off the UI thread. listHistory: the claims' sends and prints (GetHistoryForClaims); a claim whose
		///newest one is not a send through the API is not asked about.</summary>
		public static List<(long claimNum,ClaimDeliveryState claimDeliveryState)> ReadWarned(ClearinghouseApiClient clearinghouseApiClient,List<Etrans> listHistory,
			Func<long,EclaimsCommBridge?> funcCommBridge,out string message)
		{
			message="";
			List<(long,ClaimDeliveryState)> listWarned=new List<(long,ClaimDeliveryState)>();
			List<long> listClaimNums=GetClaimNumsSentThroughApi(listHistory,funcCommBridge).ToList();
			if(listClaimNums.Count==0) {
				return listWarned;
			}
			try {
				if(listClaimNums.Count>CLAIMS_READ_ONE_BY_ONE) {//a batch: only the claims with a failed delivery are read one by one
					HashSet<long> hashSetFailed=new HashSet<long>(clearinghouseApiClient.ListDeliveries(ClearinghouseApiClient.StateFailed).Select(x => x.ClaimNum??0));
					listClaimNums.RemoveAll(x => !hashSetFailed.Contains(x));
				}
				foreach(long claimNum in listClaimNums) {
					ClaimDeliveryState claimDeliveryState=GetState(clearinghouseApiClient.GetNewestDelivery(claimNum));
					if(IsWarned(claimDeliveryState)) {
						listWarned.Add((claimNum,claimDeliveryState));
					}
				}
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("MAY-BE-WITH-PAYER: the deliveries of "+listClaimNums.Count.ToString(CultureInfo.InvariantCulture)+" claims not read: "+ex.GetType().Name);
				message=CleanText(ex.Message,MaxReasonLength);
			}
			return listWarned;
		}

		private const int CLAIMS_READ_ONE_BY_ONE=5;
		public const string QuestionWarned="Sent again, it could reach the payer twice. Go on anyway?";
		public const string QuestionWarnedClaims="The payer may already have these claims. Sent again, they could reach the payer twice:";
		public const string QuestionWarnedAsk="Ask the payer first. Send or print them anyway?";
		public const string MessageOthersStay="No sends nothing now and takes these claims out of the selection: the next click sends the others.";
		public const string QuestionNotChecked="It could not be checked whether the payer already has these claims:";
		public const string QuestionNotCheckedAsk="Send or print them anyway?";

		///<summary>What a person is asked before such claims go out, with No as the default; "" when there is nothing to ask. funcClaimText names a claim as staff know it. isOthersStay:
		///there are other claims, which stay selected after a No.</summary>
		public static string GetWarnedQuestion(List<(long claimNum,ClaimDeliveryState claimDeliveryState)> listWarned,string message,Func<long,string> funcClaimText,
			Func<string,string> funcTranslate,bool isOthersStay=false)
		{
			if(listWarned.Count>0) {
				return funcTranslate(QuestionWarnedClaims)+"\r\n\r\n"+string.Join("\r\n",listWarned.Select(x => funcClaimText(x.claimNum)+": "
					+GetWarning(x.claimDeliveryState,funcTranslate)))+"\r\n\r\n"+funcTranslate(QuestionWarnedAsk)
					+(isOthersStay ? " "+funcTranslate(MessageOthersStay) : "");
			}
			return message=="" ? "" : funcTranslate(QuestionNotChecked)+"\r\n"+message+"\r\n\r\n"+funcTranslate(QuestionNotCheckedAsk);
		}
		#endregion Before a claim goes out again

		///<summary>Each claim's newest delivery (null: none), at most MaxClaimReads claims; a claim whose read fails is left out (it keeps what its list
		///said).</summary>
		public static Dictionary<long,ClearinghouseDelivery?> ReadNewest(ClearinghouseApiClient clearinghouseApiClient,List<long> listClaimNums) {
			Dictionary<long,ClearinghouseDelivery?> dictNewest=new Dictionary<long,ClearinghouseDelivery?>();
			foreach(long claimNum in listClaimNums.Where(x => x>0).Distinct().Take(MaxClaimReads)) {
				try {
					dictNewest[claimNum]=clearinghouseApiClient.GetNewestDelivery(claimNum);
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					ApiLog.Write("CH-DELIVERY: claim "+claimNum.ToString(CultureInfo.InvariantCulture)+"'s newest delivery not read: "+ex.GetType().Name);
				}
			}
			return dictNewest;
		}

		///<summary>Claims to Send's Failed: marks each failed row whose claim's newest delivery is another one (dictNewest) Sent again.</summary>
		public static void ApplySentAgain(List<HeldClaimRow> listRows,Dictionary<long,ClearinghouseDelivery?> dictNewest) {
			foreach(HeldClaimRow heldClaimRow in listRows) {
				if(heldClaimRow.State!=ClearinghouseApiClient.StateFailed || heldClaimRow.ClaimNum<=0) {
					continue;
				}
				if(dictNewest.TryGetValue(heldClaimRow.ClaimNum,out ClearinghouseDelivery? deliveryNewest) && deliveryNewest!=null
					&& deliveryNewest.DeliveryNum!=heldClaimRow.DeliveryNum)
				{
					heldClaimRow.State=StateSentAgain;
				}
			}
		}

		///<summary>Claims to Send's Failed: reads each failed claim's newest delivery and marks the rows sent again since (ApplySentAgain).</summary>
		public static void ReadSentAgain(ClearinghouseApiClient clearinghouseApiClient,List<HeldClaimRow> listRows) {
			List<long> listClaimNums=listRows.Where(x => x.State==ClearinghouseApiClient.StateFailed).Select(x => x.ClaimNum).ToList();
			if(listClaimNums.Count==0) {
				return;
			}
			ApplySentAgain(listRows,ReadNewest(clearinghouseApiClient,listClaimNums));
		}

		///<summary>Text from the API shown as text: control characters as spaces, runs of white space as one, trimmed, at most maxLength characters.
		///</summary>
		public static string CleanText(string? text,int maxLength) {
			if(string.IsNullOrWhiteSpace(text)) {
				return "";
			}
			StringBuilder stringBuilder=new StringBuilder(Math.Min(text!.Length,maxLength+1));
			bool isSpace=false;
			foreach(char c in text) {
				if(char.IsControl(c) || char.IsWhiteSpace(c)) {
					isSpace=true;
					continue;
				}
				if(isSpace && stringBuilder.Length>0) {
					stringBuilder.Append(' ');
				}
				isSpace=false;
				stringBuilder.Append(c);
				if(stringBuilder.Length>=maxLength) {
					break;
				}
			}
			return stringBuilder.ToString(0,Math.Min(stringBuilder.Length,maxLength));
		}
	}
}

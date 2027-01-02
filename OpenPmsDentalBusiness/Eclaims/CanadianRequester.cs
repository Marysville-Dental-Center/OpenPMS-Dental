// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md, C6): the messages to Canada's claim networks that are no claim's send, at a practice whose claims the OpenPMS API keeps: reversals,
// attachments, eligibility, the items of a carrier's mailbox, and the two reconciliations. The API gives each its numbers (beginLegacyRequest) and records what came of it (finishLegacyRequest). An item leaves
// the mailbox as it is fetched and may be a payment, and a reversal may have been done although no answer came; so each message is noted on this computer as a claim's send is (LegacySendJournal), its answer
// stays there until the API has it, and the next item is fetched only then.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>What became of one message.</summary>
	public sealed class CanadianRequestResult {
		///<summary>Answered, and the API has recorded it.</summary>
		public bool IsRecorded { get; internal set; }
		public ClaimSendOutcome Outcome { get; internal set; }
		///<summary>For staff: why it did not go, that nobody knows, or that the API is told later. "" for nothing.</summary>
		public string Error { get; internal set; }="";
		///<summary>The carrier's answer, whole. "" for none.</summary>
		public string ResponseText { get; internal set; }="";
		///<summary>Null when the answer could not be read, or is that of an empty mailbox.</summary>
		public CanadianAnswer? Answer { get; internal set; }
		///<summary>As the API recorded it. Null while it has not.</summary>
		public LegacyRequest? Request { get; internal set; }
		public bool IsMailboxWaiting { get; internal set; }
		public string AckCode => Answer?.Message.AckCode??"";
	}

	///<summary>The carrier answered that it gives nothing from its mailbox. The others' can be asked.</summary>
	public sealed class CanadianCarrierRefusedException:ApplicationException {
		public CanadianCarrierRefusedException(string message):base(message) {
		}
	}

	///<summary>The carrier reversed the claim, and the OpenPMS API does not know it yet: it is no failure, and there is nothing to do again.</summary>
	public sealed class CanadianReversedException:ApplicationException {
		public CanadianReversedException(string message):base(message) {
		}
	}

	public static class CanadianRequester {
		public const string KindReversal="ClaimReversal";
		public const string KindAttachments="CanadianAttachments";
		public const string KindEligibility="EligibilityCanada";
		public const string KindOutstanding="OutstandingTransactions";
		public const string KindPayment="PaymentReconciliation";
		public const string KindSummary="SummaryReconciliation";
		public const string ResultAnswered="Answered";
		public const string ResultFailed="Failed";
		public const string ResultUnknown="Unknown";
		public const string TextWait="Waiting for the carrier's answer. It can take up to 2 minutes...";
		public const string TextToldLater="The carrier answered. Open PMS will record it when the OpenPMS API is back.";
		public const string TextNotRecorded="The carrier answered, but the OpenPMS API did not record it. Open PMS keeps the answer and tries again. Tell your administrator.";
		public const string TextNoAnswer="No answer came, so it is not known whether the carrier has the message. If the answer still comes, Open PMS records it by itself.";
		///<summary>More than any mailbox holds: a service that gives the same item again and again is not asked for ever.</summary>
		private const int ITEMS_MAX=1000;

		///<summary>Whether these messages go through here: the API keeps the claims.</summary>
		public static bool IsUsed() {
			return ClaimsLegacySetting.IsKeptByApi();
		}

		///<summary>Reads what a message, or its form, needs, off the screen's thread where somebody waits. Throws ApplicationException, in words for staff, when the API refuses or does not answer.</summary>
		public static T Read<T>(ClaimRunWaiting? funcRunWaiting,Func<T> funcRead) {
			try {
				if(funcRunWaiting==null) {
					return funcRead();
				}
				T answer=default!;
				funcRunWaiting(Lans.g("Canadian","Reading..."),false,null,() => answer=funcRead());
				return answer;
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: what a Canadian message needs was not read: "+ex.ToLogLine());
				throw new ApplicationException(LegacyRequests.GetPlainRefusal(ex));
			}
		}

		///<summary>Sends one message and has its answer recorded. funcMakeText: its text, of the numbers that the API gives. Throws ApplicationException, in words for staff, when nothing was begun; afterwards never:
		///the result says it. funcRunWaiting: shows that it is waited for; null where nobody is.</summary>
		public static CanadianRequestResult Ask(Clearinghouse clearinghouseClin,CanadianNetwork? canadianNetwork,BeginLegacyRequestRequest beginLegacyRequestRequest,Func<LegacyRequest,string> funcMakeText,
			ClaimRunWaiting? funcRunWaiting=null)
		{
			string refusal=ClaimsLegacySetting.GetCanadaSendRefusal(clearinghouseClin);
			if(refusal!="") {
				throw new ApplicationException(refusal);
			}
			string folder=Canadian.GetServiceFolder(clearinghouseClin,canadianNetwork,out string errorFolder);
			if(errorFolder!="") {
				throw new ApplicationException(errorFolder);
			}
			CanadianRequestResult? canadianRequestResult=null;
			void Run() {
				canadianRequestResult=AskNow(clearinghouseClin,folder,beginLegacyRequestRequest,funcMakeText,isBackground:funcRunWaiting==null);
			}
			if(funcRunWaiting==null) {
				Run();
			}
			else {
				funcRunWaiting(Lans.g("Canadian",TextWait),false,null,Run);
			}
			return canadianRequestResult!;
		}

		private static CanadianRequestResult AskNow(Clearinghouse clearinghouseClin,string folder,BeginLegacyRequestRequest beginLegacyRequestRequest,Func<LegacyRequest,string> funcMakeText,bool isBackground) {
			ILegacySendApi legacySendApi=LegacySender.MakeApi(isBackground);
			LegacySendJournal legacySendJournal=LegacySender.MakeJournal();
			if(!LegacyFinish.IsServedOrNotKnown(legacySendApi)) {
				throw new ApplicationException(ApiAreaUnavailableException.MakeClaimsNeedNewerApi().Message);
			}
			LegacySendRecovery.RunLeft(legacySendApi,legacySendJournal);//an answer that is not told yet comes first
			beginLegacyRequestRequest.ClearinghouseNum=clearinghouseClin.HqClearinghouseNum!=0 ? clearinghouseClin.HqClearinghouseNum : clearinghouseClin.ClearinghouseNum;
			beginLegacyRequestRequest.ComputerName=ODEnvironment.MachineName;
			LegacyRequest legacyRequest;
			try {
				legacyRequest=LegacyFinish.WhileBusy(() => legacySendApi.BeginRequest(beginLegacyRequestRequest));
			}
			catch(ApiException ex) {//nothing has gone: one that was begun all the same is closed by the API
				ApiLog.Write("LEGACY-SEND: beginLegacyRequest ("+beginLegacyRequestRequest.Kind+") failed: "+ex.ToLogLine());
				throw new ApplicationException(LegacyRequests.GetPlainRefusal(ex));
			}
			using LegacySendNote legacySendNote=legacySendJournal.Open();
			bool isNoted=legacySendJournal.AddRequest(legacySendNote,Security.CurUser.UserNum,ODEnvironment.MachineName,clearinghouseClin,legacyRequest);
			CanadianRequestResult canadianRequestResult;
			FinishLegacyRequestRequest finishLegacyRequestRequest;
			string text="";
			string error="";
			CdaExchange? cdaExchange=null;
			if(!isNoted || legacyRequest.OfficeSequenceNumber==null || legacyRequest.CarrierTransCounter==null) {
				error=Lans.g("Canadian",isNoted ? "The OpenPMS API gave the message no numbers, so it was not sent. Tell your administrator."
					: "The message could not be noted on this computer, so it was not sent. Is the disk full?");
			}
			else if(!CdaMessage.AreNumbersWhole(legacyRequest.OfficeSequenceNumber.Value,legacyRequest.CarrierTransCounter.Value)) {
				error=Lans.g("Canadian",CanadianClaimBatch.TextNumbersTooLong);
			}
			else {
				try {
					text=funcMakeText(legacyRequest);//a birth date that is hidden from this user is answered only now, for a message that is begun
				}
				catch(ApplicationException ex) {
					error=ex.Message;
				}
			}
			if(error!="") {
				canadianRequestResult=new CanadianRequestResult { Outcome=ClaimSendOutcome.NotSent,Error=error };
				finishLegacyRequestRequest=new FinishLegacyRequestRequest { Result=ResultFailed,Reason=LegacyFinish.GetReason(error) };
			}
			else {
				cdaExchange=new CdaExchange(folder,legacySendNote,Canadian.TimeSpanWaitForAnswer,x => Canadian.ReadAnswer(x,clearinghouseClin),Canadian.GetTextNoAnswer(clearinghouseClin));
				CdaAnswer cdaAnswer=cdaExchange.Run(text);
				finishLegacyRequestRequest=MakeFinish(cdaAnswer,text);
				canadianRequestResult=new CanadianRequestResult { Outcome=cdaAnswer.Outcome,Error=cdaAnswer.Error,ResponseText=cdaAnswer.Text,Answer=finishLegacyRequestRequest.CanadianAnswer,
					IsMailboxWaiting=cdaAnswer.IsMailboxWaiting };
			}
			Tell(legacySendApi,legacySendNote,finishLegacyRequestRequest,canadianRequestResult);
			if(canadianRequestResult.IsRecorded) {
				cdaExchange?.Stored();
			}
			return canadianRequestResult;
		}

		///<summary>What became of a message, as the API takes it. text: what went out; null when it is not known any more.</summary>
		internal static FinishLegacyRequestRequest MakeFinish(CdaAnswer cdaAnswer,string? text) {
			FinishLegacyRequestRequest finishLegacyRequestRequest=new FinishLegacyRequestRequest { MessageText=LegacyFinish.GetText(text) };
			if(cdaAnswer.Outcome==ClaimSendOutcome.NotSent || cdaAnswer.Text=="") {
				finishLegacyRequestRequest.Result=cdaAnswer.Outcome==ClaimSendOutcome.NotSent ? ResultFailed : ResultUnknown;
				finishLegacyRequestRequest.Reason=LegacyFinish.GetReason(cdaAnswer.Error);
				return finishLegacyRequestRequest;
			}
			finishLegacyRequestRequest.Result=ResultAnswered;
			finishLegacyRequestRequest.ResponseText=cdaAnswer.Text;
			if(!CanadianAnswerReader.IsMailboxEmpty(cdaAnswer.Text)) {
				try {
					finishLegacyRequestRequest.CanadianAnswer=CanadianAnswerReader.Read(cdaAnswer.Text);
				}
				catch(ApplicationException) {
					finishLegacyRequestRequest.CanadianAnswer=null;//the API keeps its text, and a person reads it
				}
			}
			return finishLegacyRequestRequest;
		}

		///<summary>Tells the API. The note goes once it has the result; it stays for an answer that it did not take, and for one that may still come.</summary>
		private static void Tell(ILegacySendApi legacySendApi,LegacySendNote legacySendNote,FinishLegacyRequestRequest finishLegacyRequestRequest,CanadianRequestResult canadianRequestResult) {
			LegacyFinishOutcome legacyFinishOutcome=Tell(legacySendApi,legacySendNote,finishLegacyRequestRequest,out LegacyRequest? legacyRequest);
			bool isAnswered=finishLegacyRequestRequest.Result==ResultAnswered;
			canadianRequestResult.Answer=finishLegacyRequestRequest.CanadianAnswer;//null by now when the API did not take its fields: it made nothing of the answer then
			if(legacyFinishOutcome==LegacyFinishOutcome.Recorded) {
				canadianRequestResult.IsRecorded=isAnswered;
				canadianRequestResult.Request=legacyRequest;
				if(finishLegacyRequestRequest.Result==ResultUnknown) {
					canadianRequestResult.Error+="\r\n\r\n"+Lans.g("Canadian",TextNoAnswer);
				}
				return;
			}
			if(isAnswered) {
				canadianRequestResult.Error=Lans.g("Canadian",legacyFinishOutcome==LegacyFinishOutcome.Later ? TextToldLater : TextNotRecorded);
			}
		}

		///<summary>For LegacySendRecovery too: tells the API, and leaves the note as the result wants it.</summary>
		internal static LegacyFinishOutcome Tell(ILegacySendApi legacySendApi,LegacySendNote legacySendNote,FinishLegacyRequestRequest finishLegacyRequestRequest,out LegacyRequest? legacyRequest) {
			return Tell(legacySendApi,legacySendNote,finishLegacyRequestRequest,out legacyRequest,out bool _);
		}

		///<summary>The API takes a result from the user who began, but for the mailbox's (403). The note stays for them: the carrier's answer may still come.</summary>
		internal static bool IsOfOtherUser(ApiException apiException) {
			return apiException.Status==403;
		}

		private static LegacyFinishOutcome Tell(ILegacySendApi legacySendApi,LegacySendNote legacySendNote,FinishLegacyRequestRequest finishLegacyRequestRequest,out LegacyRequest? legacyRequest,
			out bool isOfOtherUser)
		{
			legacyRequest=null;
			isOfOtherUser=false;
			LegacySendEntry legacySendEntry=legacySendNote.Entry;
			string name="the result ("+finishLegacyRequestRequest.Result+") of request "+legacySendEntry.LegacyRequestNum.ToString(CultureInfo.InvariantCulture);
			try {
				try {
					legacyRequest=LegacyFinish.WhileBusy(() => legacySendApi.FinishRequest(legacySendEntry.LegacyRequestNum,finishLegacyRequestRequest));
				}
				catch(ApiException ex) when(finishLegacyRequestRequest.CanadianAnswer!=null && !LegacyFinish.IsLater(ex) && !IsOfOtherUser(ex)) {
					ApiLog.Write("LEGACY-SEND: "+name+" is told again with its text alone: "+ex.ToLogLine());
					finishLegacyRequestRequest.CanadianAnswer=null;
					legacyRequest=legacySendApi.FinishRequest(legacySendEntry.LegacyRequestNum,finishLegacyRequestRequest);
				}
				ApiLog.Write("LEGACY-SEND: "+name+" is recorded.");
				if(finishLegacyRequestRequest.Result==ResultUnknown) {
					if(legacySendEntry.Step!=LegacySendStep.AckAwaited) {
						legacySendNote.Add(LegacySendStep.AckAwaited);
					}
				}
				else {
					legacySendNote.Delete();
				}
				return LegacyFinishOutcome.Recorded;
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: "+name+" is not recorded: "+ex.ToLogLine());
				if(LegacyFinish.IsLater(ex)) {
					return LegacyFinishOutcome.Later;
				}
				isOfOtherUser=IsOfOtherUser(ex);
				if(legacySendEntry.Answer==null && !IsOfOtherUser(ex)) {//nothing of a carrier's is lost with it
					legacySendNote.Delete();
				}
				return LegacyFinishOutcome.Refused;
			}
		}

		///<summary>After a stop, and with each heartbeat while an answer may still come. True: the API has the result. False: the note stays. Null: the API does not answer.</summary>
		internal static bool? TellLeft(ILegacySendApi legacySendApi,LegacySendNote legacySendNote,Func<byte[],CdaAnswer> funcReadCda) {
			LegacySendEntry legacySendEntry=legacySendNote.Entry;
			FinishLegacyRequestRequest finishLegacyRequestRequest;
			Action? actionStored=null;
			bool isNotSent=legacySendEntry.Step==LegacySendStep.Known && legacySendEntry.Result==LegacyFinish.StateNotSent;
			if(!CdaLateAnswer.IsOfCda(legacySendEntry) || isNotSent) {
				finishLegacyRequestRequest=new FinishLegacyRequestRequest { Result=ResultFailed,Reason=LegacySendRecovery.ReasonMessageNotHandedOver };
			}
			else {
				CdaFound cdaFound=CdaLateAnswer.Look(legacySendNote,funcReadCda);
				actionStored=cdaFound.ActionStored;
				if(cdaFound.Answer!=null) {
					finishLegacyRequestRequest=MakeFinish(cdaFound.Answer,legacySendEntry.Message);
				}
				else if(legacySendEntry.Step==LegacySendStep.AckAwaited) {
					return false;//the API knows that no answer came; looked for again until the note is old
				}
				else {
					finishLegacyRequestRequest=new FinishLegacyRequestRequest { Result=cdaFound.IsNotHandedOver ? ResultFailed : ResultUnknown,MessageText=LegacyFinish.GetText(legacySendEntry.Message),
						Reason=cdaFound.IsNotHandedOver ? LegacySendRecovery.ReasonMessageNotHandedOver : LegacySendRecovery.ReasonNoAnswer };
				}
			}
			LegacyFinishOutcome legacyFinishOutcome=Tell(legacySendApi,legacySendNote,finishLegacyRequestRequest,out LegacyRequest? _,out bool isOfOtherUser);
			if(legacyFinishOutcome==LegacyFinishOutcome.Recorded) {
				actionStored?.Invoke();
			}
			return legacyFinishOutcome==LegacyFinishOutcome.Later ? (bool?)null : legacyFinishOutcome==LegacyFinishOutcome.Recorded || (legacySendEntry.Answer==null && !isOfOtherUser);
		}

		#region The messages
		public static CanadianRequestResult Reverse(Clearinghouse clearinghouseClin,CanadianRequestData canadianRequestData,ClaimRunWaiting? funcRunWaiting) {
			return Ask(clearinghouseClin,canadianRequestData.Network,new BeginLegacyRequestRequest { Kind=KindReversal,ClaimNum=canadianRequestData.Claim_.ClaimNum },x => {
				canadianRequestData.SequenceNumberOriginal=x.OfficeSequenceNumber!.Value;//the API's word on which message is reversed
				return CanadianOutput.MakeReversalMessage(canadianRequestData,x.CarrierTransCounter!.Value);
			},funcRunWaiting);
		}

		///<summary>One message with these files of the claim. numberFirst: the number of the first one among all of them.</summary>
		public static CanadianRequestResult SendAttachments(Clearinghouse clearinghouseClin,CanadianRequestData canadianRequestData,List<System.IO.FileInfo> listFileInfos,int numberFirst,
			ClaimRunWaiting? funcRunWaiting)
		{
			return Ask(clearinghouseClin,canadianRequestData.Network,new BeginLegacyRequestRequest { Kind=KindAttachments,ClaimNum=canadianRequestData.Claim_.ClaimNum },
				x => {
					CanadianBirthdates.Complete(canadianRequestData);
					return CanadianOutput.MakeAttachmentMessage(canadianRequestData,listFileInfos,numberFirst,x.OfficeSequenceNumber!.Value,x.CarrierTransCounter!.Value);
				},funcRunWaiting);
		}

		public static CanadianRequestResult AskEligibility(Clearinghouse clearinghouseClin,CanadianRequestData canadianRequestData,ClaimRunWaiting? funcRunWaiting) {
			return Ask(clearinghouseClin,canadianRequestData.Network,new BeginLegacyRequestRequest { Kind=KindEligibility,PatNum=canadianRequestData.Patient_.PatNum,PlanNum=canadianRequestData.Plan.PlanNum,
				InsSubNum=canadianRequestData.Sub.InsSubNum,ClinicNum=clearinghouseClin.ClinicNum },
				x => {
					CanadianBirthdates.Complete(canadianRequestData);
					return CanadianOutput.MakeEligibilityMessage(canadianRequestData,x.OfficeSequenceNumber!.Value,x.CarrierTransCounter!.Value);
				},funcRunWaiting);
		}

		public static CanadianRequestResult AskPaymentReconciliation(Clearinghouse clearinghouseClin,CanadianRequestData canadianRequestData,int pageNumber,ClaimRunWaiting? funcRunWaiting) {
			return Ask(clearinghouseClin,canadianRequestData.Network,MakeBegin(KindPayment,clearinghouseClin,canadianRequestData),
				x => CanadianOutput.MakePaymentReconciliationMessage(canadianRequestData,pageNumber,x.OfficeSequenceNumber!.Value,x.CarrierTransCounter!.Value),funcRunWaiting);
		}

		public static CanadianRequestResult AskSummaryReconciliation(Clearinghouse clearinghouseClin,CanadianRequestData canadianRequestData,ClaimRunWaiting? funcRunWaiting) {
			return Ask(clearinghouseClin,canadianRequestData.Network,MakeBegin(KindSummary,clearinghouseClin,canadianRequestData),
				x => CanadianOutput.MakeSummaryReconciliationMessage(canadianRequestData,x.OfficeSequenceNumber!.Value,x.CarrierTransCounter!.Value),funcRunWaiting);
		}

		///<summary>Every item of one mailbox, each recorded before the next is fetched. actionItem: for a window, each item as it was recorded; null where nobody is. Throws ApplicationException, in words for
		///staff, when it cannot go on: what was fetched until then is recorded, or kept on this computer until it is.</summary>
		public static void FetchOutstanding(Clearinghouse clearinghouseClin,CanadianRequestData canadianRequestData,Action<CanadianRequestResult>? actionItem,ClaimRunWaiting? funcRunWaiting) {
			for(int i=0;i<ITEMS_MAX;i++) {
				CanadianRequestResult canadianRequestResult=Ask(clearinghouseClin,canadianRequestData.Network,MakeBegin(KindOutstanding,clearinghouseClin,canadianRequestData),
					x => CanadianOutput.MakeOutstandingMessage(canadianRequestData,x.OfficeSequenceNumber!.Value,x.CarrierTransCounter!.Value),funcRunWaiting);
				if(!canadianRequestResult.IsRecorded) {
					throw new ApplicationException(canadianRequestResult.Error);
				}
				bool isLast=canadianRequestResult.Request?.Canada?.IsLastItem??true;//one that the API cannot tell of: not for ever
				if(!isLast) {
					actionItem?.Invoke(canadianRequestResult);
					continue;
				}
				string problem=GetProblemOfMailbox(canadianRequestResult);
				if(problem!="") {
					throw new CanadianCarrierRefusedException(problem);
				}
				return;
			}
		}

		public const string TextMailboxNotRead="The carrier's mailbox gave an answer that Open PMS cannot use, so nothing more was fetched from it. The answer is kept, and there is an alert about it. Ask the carrier whether payments are "
			+"waiting there.";

		///<summary>Of the mailbox's last answer: why the carrier gave nothing; "" when the mailbox is only empty.</summary>
		private static string GetProblemOfMailbox(CanadianRequestResult canadianRequestResult) {
			CanadianAnswer? canadianAnswer=canadianRequestResult.Answer;
			if(canadianAnswer==null) {
				return CanadianAnswerReader.IsMailboxEmpty(canadianRequestResult.ResponseText) ? "" : Lans.g("Canadian",TextMailboxNotRead);
			}
			if(canadianAnswer.Message.AckCode!="R") {
				return canadianAnswer.Message.MessageType=="14" ? "" : Lans.g("Canadian",TextMailboxNotRead);//14: nothing is waiting
			}
			List<int> listCodes=(canadianAnswer.Message.ErrorCodes??new List<string>()).Select(x => PIn.Int(x,false)).Where(x => x!=4 && x!=49).ToList();//those two say in version 02 that it is empty
			return listCodes.Count==0 && canadianAnswer.Message.FormatVersion=="02" ? "" : Lans.g("Canadian","Failed to receive outstanding transactions. Messages from CDANet")+":\r\n"
				+string.Join("\r\n",listCodes.Select(x => CCDerror.message(x,Canadian.IsDentalOfficeFrench())));
		}

		private static BeginLegacyRequestRequest MakeBegin(string kind,Clearinghouse clearinghouseClin,CanadianRequestData canadianRequestData) {
			long carrierNum=canadianRequestData.Carrier_?.CarrierNum??0;//0 also for every carrier of a network (CanadianOutput.MakeCarrierOfAll)
			return new BeginLegacyRequestRequest { Kind=kind,CarrierNum=carrierNum==0 ? (long?)null : carrierNum,ClinicNum=clearinghouseClin.ClinicNum };
		}
		#endregion The messages
	}
}

// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md, C5): a claim to Canada's claim networks at a practice whose claims the OpenPMS API keeps. It is sent as every claim of the program's own
// connections is (LegacySender: asked first, noted before each step, told afterwards). What is Canada's own: one claim at a time, its message made with the numbers that the API gives it, and an answer that
// comes at once and may carry a payment. The API records and posts it, and makes the second plan's claim; the program prints what came, and sends that claim next.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>What became of a message, as the API takes it: for a send and, after a stop, for LegacySendRecovery.</summary>
	public static class CanadianFinish {
		public const string TextNotReadable="The carrier answered, but the answer could not be read. Look at its text in the claim's history, and ask the carrier.";

		///<summary>messageText: what went out; null when it is not known any more.</summary>
		public static FinishLegacyClaimSendRequest Make(CdaAnswer cdaAnswer,string? messageText) {
			FinishLegacyClaimSendRequest finishLegacyClaimSendRequest=new FinishLegacyClaimSendRequest { Result=LegacyFinish.GetName(cdaAnswer.Outcome),Reason=LegacyFinish.GetReason(cdaAnswer.Error),
				MessageText=LegacyFinish.GetText(messageText) };
			if(cdaAnswer.Outcome!=ClaimSendOutcome.NotSent && cdaAnswer.Text!="") {
				finishLegacyClaimSendRequest.ResponseText=cdaAnswer.Text;
			}
			if(cdaAnswer.Outcome!=ClaimSendOutcome.Sent) {
				return finishLegacyClaimSendRequest;
			}
			try {
				finishLegacyClaimSendRequest.CanadianAnswer=CanadianAnswerReader.Read(cdaAnswer.Text);
				finishLegacyClaimSendRequest.HandedOver=nameof(ClaimHandedOver.Answered);
			}
			catch(ApplicationException) {//its text goes along, and a person reads it
				finishLegacyClaimSendRequest.Result=LegacyFinish.StateUnknown;
				finishLegacyClaimSendRequest.Reason=LegacyFinish.GetReason(Lans.g("Canadian",TextNotReadable));
			}
			return finishLegacyClaimSendRequest;
		}

		///<summary>LegacyFinish.Tell for a send with an answer: one whose fields the API does not take is told with its text alone, for the text may be a payment that is nowhere else. Never throws ApiException.
		///isTextAlone: so it was. At the API nobody knows then what became of the claim, until a person has read the text.</summary>
		public static LegacyFinishResult Tell(ILegacySendApi legacySendApi,long legacySendNum,FinishLegacyClaimSendRequest finishLegacyClaimSendRequest,out bool isTextAlone) {
			isTextAlone=false;
			LegacyFinishResult legacyFinishResult=LegacyFinish.Tell(legacySendApi,legacySendNum,finishLegacyClaimSendRequest);
			if(legacyFinishResult.Outcome!=LegacyFinishOutcome.Refused || finishLegacyClaimSendRequest.CanadianAnswer==null) {
				return legacyFinishResult;
			}
			isTextAlone=true;
			ApiLog.Write("LEGACY-SEND: the answer of send "+legacySendNum.ToString(CultureInfo.InvariantCulture)+" is told again with its text alone.");
			return LegacyFinish.Tell(legacySendApi,legacySendNum,new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateUnknown,Reason=LegacyFinish.GetReason(Lans.g("Canadian",TextNotReadable)),
				MessageText=finishLegacyClaimSendRequest.MessageText,ResponseText=finishLegacyClaimSendRequest.ResponseText });
		}
	}

	///<summary>One claim for LegacySender. The file is written with the hand-over, for it is the hand-over.</summary>
	public sealed class CanadianClaimBatch:ILegacyBatch {
		public const string TextNoNumbers="The OpenPMS API gave the message no numbers, so the claim was not sent. Tell your administrator.";
		public const string TextNumbersTooLong="The OpenPMS API gave the message a number that is too long for it, so it was not sent. Tell your administrator.";
		public const string TextWaitAnswer="Waiting for the carrier's answer. It can take up to 2 minutes...";
		private Clearinghouse _clearinghouseClin;
		private readonly CanadianClaimData _canadianClaimData;
		private LegacyClaimSendClaimsItem? _legacyClaimSendClaimsItem;
		private LegacySendNote? _legacySendNote;
		private CdaExchange? _cdaExchange;
		///<summary>Null until the message was handed over, or could not be.</summary>
		public CdaAnswer? Answer { get; private set; }
		public bool IsFileWrittenInHandOver => true;

		public CanadianClaimBatch(Clearinghouse clearinghouseClin,CanadianClaimData canadianClaimData) {
			_clearinghouseClin=clearinghouseClin;
			_canadianClaimData=canadianClaimData;
		}

		public void SignIn(Clearinghouse clearinghouseSignedIn) {
			_clearinghouseClin=clearinghouseSignedIn;
		}

		public void SetBegun(LegacyClaimSend legacyClaimSend,LegacySendNote legacySendNote) {
			_legacyClaimSendClaimsItem=legacyClaimSend.Claims.FirstOrDefault(x => x.ClaimNum==_canadianClaimData.Claim_.ClaimNum);
			_legacySendNote=legacySendNote;
		}

		public string MakeFile(int batchNum,List<LegacyClaimFile>? listLegacyClaimFiles,ClaimLaunchReport claimLaunchReport,Action<string> actionMessage,out string error) {
			error="";
			if(_legacyClaimSendClaimsItem?.OfficeSequenceNumber==null || _legacyClaimSendClaimsItem.CarrierTransCounter==null) {
				error=Lans.g("Canadian",TextNoNumbers);
				return "";
			}
			if(!CdaMessage.AreNumbersWhole(_legacyClaimSendClaimsItem.OfficeSequenceNumber.Value,_legacyClaimSendClaimsItem.CarrierTransCounter.Value,_legacyClaimSendClaimsItem.CarrierTransCounter2??0)) {
				error=Lans.g("Canadian",TextNumbersTooLong);
				return "";
			}
			try {
				claimLaunchReport.RunWaiting(Lans.g("Canadian","Reading..."),false,null,() => CanadianBirthdates.Complete(_canadianClaimData));
			}
			catch(ApplicationException ex) {
				error=ex.Message;
				return "";
			}
			return Canadian.MakeClaimMessage(_canadianClaimData,_legacyClaimSendClaimsItem.OfficeSequenceNumber.Value,_legacyClaimSendClaimsItem.CarrierTransCounter.Value,
				_legacyClaimSendClaimsItem.CarrierTransCounter2??0);
		}

		///<summary>An answer that the note could not take is still in the folder.</summary>
		public void Stored() {
			_cdaExchange?.Stored();
		}

		public ClaimLaunchResult HandOver(int batchNum,string messageText,ClaimLaunchReport claimLaunchReport,Action<string> actionMessage) {
			string folder=Canadian.GetServiceFolder(_clearinghouseClin,_canadianClaimData.Network,out string error);
			if(error!="") {
				return ClaimLaunchResult.NotSent(error);
			}
			CdaExchange cdaExchange=new CdaExchange(folder,_legacySendNote,Canadian.TimeSpanWaitForAnswer,x => Canadian.ReadAnswer(x,_clearinghouseClin),Canadian.GetTextNoAnswer(_clearinghouseClin),
				claimLaunchReport.FuncBeforeFile);
			_cdaExchange=cdaExchange;
			CdaAnswer? cdaAnswer=cdaExchange.Begin(messageText);//here, for the last look at the send may show its own window
			if(cdaAnswer==null) {
				claimLaunchReport.RunWaiting(Lans.g("Canadian",TextWaitAnswer),false,null,() => cdaAnswer=cdaExchange.Finish());
			}
			Answer=cdaAnswer!;
			switch(Answer.Outcome) {
				case ClaimSendOutcome.Sent:
					return CanadianFinish.Make(Answer,null).CanadianAnswer!=null ? ClaimLaunchResult.Sent(ClaimHandedOver.Answered) : ClaimLaunchResult.NotKnown(Lans.g("Canadian",CanadianFinish.TextNotReadable));
				case ClaimSendOutcome.NotKnown:
					return ClaimLaunchResult.NotKnown(Answer.Error);
				default:
					return ClaimLaunchResult.NotSent(Answer.Error);
			}
		}
	}

	///<summary>What a send came to, for the window: what to print, and what comes next.</summary>
	public sealed class CanadianSendResult {
		public bool IsSent { get; internal set; }
		///<summary>The claim's message, with its answer. Null unless the API recorded both.</summary>
		public Etrans? Etrans_ { get; internal set; }
		///<summary>The carrier's answer, whole. "" for none.</summary>
		public string ResponseText { get; internal set; }="";
		///<summary>What the API made of it. Null when it does not answer now: it is told later, and nothing is printed or sent next.</summary>
		public CanadianOutcome? Outcome { get; internal set; }
		///<summary>G05, for example M: the carrier wants the claim on paper.</summary>
		public string AckCode { get; internal set; }="";
		public bool IsMailboxWaiting { get; internal set; }
	}

	public static class CanadianSender {
		///<summary>Sends the claim. Shows with actionShow whatever staff have to know, but not what was printed. Throws ApplicationException, ODException or ApiException from what is read and checked before the
		///API is asked: then nothing went and nothing was recorded.</summary>
		public static CanadianSendResult Send(Clearinghouse clearinghouseClin,ClaimSendQueueItem claimSendQueueItem,ClaimLaunchReport claimLaunchReport,Action<string> actionShow) {
			CanadianSendResult canadianSendResult=new CanadianSendResult();
			string refusal=ClaimsLegacySetting.GetCanadaSendRefusal(clearinghouseClin);
			if(refusal!="") {
				actionShow(refusal);
				return canadianSendResult;
			}
			Canadian.ValidateExportPath(clearinghouseClin);
			CanadianClaimData canadianClaimData=null!;
			claimLaunchReport.RunWaiting(Lans.g("Canadian","Checking the claim..."),false,null,() => canadianClaimData=Canadian.LoadClaimData(claimSendQueueItem,clearinghouseClin));
			CanadianClaimBatch canadianClaimBatch=new CanadianClaimBatch(clearinghouseClin,canadianClaimData);
			List<ClaimSendQueueItem> listClaimSendQueueItems=new List<ClaimSendQueueItem> { claimSendQueueItem };
			if(!LegacySender.PrepareAndMake(clearinghouseClin,listClaimSendQueueItems,canadianClaimBatch,actionShow,isAutomatic:false,claimLaunchReport,isWithFiles:false,out LegacySender? legacySender)) {
				return canadianSendResult;
			}
			canadianSendResult.IsSent=legacySender!.Run();
			canadianSendResult.IsMailboxWaiting=canadianClaimBatch.Answer?.IsMailboxWaiting??false;
			if(!canadianSendResult.IsSent || canadianClaimBatch.Answer==null) {
				return canadianSendResult;
			}
			canadianSendResult.ResponseText=canadianClaimBatch.Answer.Text;
			canadianSendResult.AckCode=CanadianFinish.Make(canadianClaimBatch.Answer,null).CanadianAnswer?.Message.AckCode??"";
			canadianSendResult.Outcome=legacySender.SendRecorded?.Canada;
			LegacyClaimSendClaimsItem? legacyClaimSendClaimsItem=legacySender.SendRecorded?.Claims.FirstOrDefault(x => x.ClaimNum==claimSendQueueItem.ClaimNum);
			if(legacyClaimSendClaimsItem!=null) {
				canadianSendResult.Etrans_=MakeEtrans(legacyClaimSendClaimsItem.EtransNum??0,legacyClaimSendClaimsItem.AckEtransNum??0,canadianClaimData);
			}
			return canadianSendResult;
		}

		///<summary>The transaction as the form of the answer needs it (CcdPrintData.Read).</summary>
		private static Etrans MakeEtrans(long etransNum,long ackEtransNum,CanadianClaimData canadianClaimData) {
			return new Etrans { EtransNum=etransNum,AckEtransNum=ackEtransNum,Etype=canadianClaimData.Etype,ClaimNum=canadianClaimData.Claim_.ClaimNum,PatNum=canadianClaimData.Claim_.PatNum,
				PlanNum=canadianClaimData.Claim_.PlanNum,InsSubNum=canadianClaimData.Claim_.InsSubNum };
		}
	}
}

// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, sections 6.2 and 6.3): what a send or a request needs of the OpenPMS API, apart, so that every stop between two of its answers is tested; and what
// a refused or unanswered result means, for a send and for LegacySendRecovery alike.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>Each throws ApiException.</summary>
	public interface ILegacySendApi {
		///<summary>Whether the API has these operations at all: asked before them, for an unknown path answers as a send that is not there.</summary>
		bool IsServed();
		LegacyClaimSend Begin(BeginLegacyClaimSendRequest beginLegacyClaimSendRequest,string idempotencyKey);
		LegacyClaimSend Finish(long legacySendNum,FinishLegacyClaimSendRequest finishLegacyClaimSendRequest);
		LegacyClaimSend Get(long legacySendNum);
		///<summary>Those of the claim that are still open.</summary>
		List<LegacyClaimSend> ListOpen(long claimNum);
		///<summary>A person's word on these claims of the send: whether they went. Null when a question was cancelled.</summary>
		LegacyClaimSend? Settle(long legacySendNum,bool isSent,string computerName,Func<ApiQuestion,string?> funcAsk,List<long> listClaimNums);
		LegacyRequest BeginRequest(BeginLegacyRequestRequest beginLegacyRequestRequest);
		LegacyRequest FinishRequest(long legacyRequestNum,FinishLegacyRequestRequest finishLegacyRequestRequest);
		ImportLegacyReportResponse ImportReport(ImportLegacyReportRequest importLegacyReportRequest,string idempotencyKey);
	}

	///<summary>The OpenPMS API of this computer, for the signed-in user. isBackground: the program asks by itself.</summary>
	public sealed class LegacySendApi:ILegacySendApi {
		private readonly bool _isBackground;

		public LegacySendApi(bool isBackground) {
			_isBackground=isBackground;
		}

		public bool IsServed() {
			return ApiClaims.IsLegacySendingServed(_isBackground);
		}

		public LegacyClaimSend Begin(BeginLegacyClaimSendRequest beginLegacyClaimSendRequest,string idempotencyKey) {
			return ApiClaims.BeginLegacyClaimSend(beginLegacyClaimSendRequest,idempotencyKey,_isBackground);
		}

		public LegacyClaimSend Finish(long legacySendNum,FinishLegacyClaimSendRequest finishLegacyClaimSendRequest) {
			return ApiClaims.FinishLegacyClaimSend(legacySendNum,finishLegacyClaimSendRequest,_isBackground);
		}

		public LegacyClaimSend Get(long legacySendNum) {
			return ApiClaims.GetLegacyClaimSend(legacySendNum,_isBackground);
		}

		public List<LegacyClaimSend> ListOpen(long claimNum) {
			return ApiClaims.ListLegacyClaimSendsOpen(claimNum,_isBackground);
		}

		public LegacyClaimSend? Settle(long legacySendNum,bool isSent,string computerName,Func<ApiQuestion,string?> funcAsk,List<long> listClaimNums) {
			return ApiClaims.SettleLegacyClaimSend(legacySendNum,isSent,computerName,funcAsk,listClaimNums);
		}

		public LegacyRequest BeginRequest(BeginLegacyRequestRequest beginLegacyRequestRequest) {
			return ApiClaims.BeginLegacyRequest(beginLegacyRequestRequest);
		}

		public LegacyRequest FinishRequest(long legacyRequestNum,FinishLegacyRequestRequest finishLegacyRequestRequest) {
			return ApiClaims.FinishLegacyRequest(legacyRequestNum,finishLegacyRequestRequest);
		}

		public ImportLegacyReportResponse ImportReport(ImportLegacyReportRequest importLegacyReportRequest,string idempotencyKey) {
			return ApiClaims.ImportLegacyReport(importLegacyReportRequest,idempotencyKey,_isBackground);
		}
	}

	///<summary>What became of telling the API a result.</summary>
	public enum LegacyFinishOutcome {
		///<summary>The API has it.</summary>
		Recorded,
		///<summary>What became of the send is settled another way: a person, an answer of the insurance, or the API itself.</summary>
		SettledOtherwise,
		///<summary>The API does not know the send, or cannot take this result ever.</summary>
		Refused,
		///<summary>No answer, or none about the send: it is told again later.</summary>
		Later,
	}

	///<summary>LegacyFinish.Tell's answer. Send: as the API has it now, null when it was not read.</summary>
	public sealed class LegacyFinishResult {
		public LegacyFinishOutcome Outcome { get; }
		public LegacyClaimSend? Send { get; }
		public ApiException? ApiException { get; }
		///<summary>Settled another way than told, and the claims went: the insurance answered, or the API's own clearinghouse has the batch.</summary>
		public bool IsSettledAsSent => Outcome==LegacyFinishOutcome.SettledOtherwise && Send?.State==LegacyFinish.StateSent;

		internal LegacyFinishResult(LegacyFinishOutcome legacyFinishOutcome,LegacyClaimSend? legacyClaimSend,ApiException? apiException=null) {
			Outcome=legacyFinishOutcome;
			Send=legacyClaimSend;
			ApiException=apiException;
		}
	}

	public static class LegacyFinish {
		public const string StateSending="Sending";
		public const string StateUnknown="Unknown";
		public const string StateSent="Sent";
		public const string StateNotSent="NotSent";
		private const int REASON_MAX=255;
		public const string CodeIdempotencyMismatch="idempotency_mismatch";
		///<summary>409, after about 10 seconds: another request holds what this one needs. Nothing was written.</summary>
		public const string CodeBusy=Api.Ledger.LedgerCalls.CodeRecordBusy;
		///<summary>How often a busy API is asked at once; it waits by itself each time.</summary>
		public const int BusyTries=4;

		public static bool IsBusy(ApiException apiException) {
			return apiException.Status==409 && apiException.Code==CodeBusy;
		}
		///<summary>What an acknowledgment says of the batch as a whole.</summary>
		public const string AckRejected="Rejected";
		public const string AckAccepted="Accepted";
		public const string AckPartly="Partly";

		///<summary>AckRejected, AckPartly or AckAccepted of a 999, 997 or TA1; null when there is none or it cannot be read. No patient data.</summary>
		public static string? GetAckCode(string? acknowledgment) {
			if(string.IsNullOrEmpty(acknowledgment)) {
				return null;
			}
			try {
				X12object? x12object=X12object.ToX12object(acknowledgment);
				if(x12object==null) {
					return null;
				}
				string code=x12object.IsAckInterchange() ? x12object.GetNextSegmentById(0,"TA1")?.Get(4)??""
					: x12object.Is999() ? new X999(acknowledgment).GetBatchAckCode() : x12object.Is997() ? new X997(acknowledgment).GetBatchAckCode() : "";
				return code=="R" ? AckRejected : code=="P" ? AckPartly : code=="A" || code=="E" ? AckAccepted : null;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the readers index into what they expect
				ApiLog.Write("LEGACY-SEND: an acknowledgment could not be read: "+ex.GetType().Name);
				return null;
			}
		}

		///<summary>False only when the API answered that it has no such operations. No answer: the operation itself says so.</summary>
		public static bool IsServedOrNotKnown(ILegacySendApi legacySendApi) {
			try {
				return legacySendApi.IsServed();
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: what the API serves was not read: "+ex.ToLogLine());
				return true;
			}
		}

		///<summary>The specification's name of the outcome.</summary>
		public static string GetName(ClaimSendOutcome claimSendOutcome) {
			return claimSendOutcome==ClaimSendOutcome.Sent ? StateSent : claimSendOutcome==ClaimSendOutcome.NotKnown ? StateUnknown : StateNotSent;
		}

		///<summary>The connection's words as the API keeps them: in one line, at most 255 characters. Null for none.</summary>
		public static string? GetReason(string? reason) {
			string text=string.Join(" ",(reason??"").Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
			if(text.Length>REASON_MAX) {
				text=text.Substring(0,char.IsHighSurrogate(text[REASON_MAX-1]) ? REASON_MAX-1 : REASON_MAX);
			}
			return text=="" ? null : text;
		}

		///<summary>What went out, or null when it is larger than the API keeps: a result never fails over its text.</summary>
		public static string? GetText(string? text) {
			return string.IsNullOrEmpty(text) || Encoding.UTF8.GetByteCount(text)>ApiClaims.LegacyTextBytesMax ? null : text;
		}

		///<summary>Tells the API what became of the send. Never throws ApiException. One that refuses a text is told the same without it.</summary>
		public static LegacyFinishResult Tell(ILegacySendApi legacySendApi,long legacySendNum,FinishLegacyClaimSendRequest finishLegacyClaimSendRequest) {
			string name="the result ("+finishLegacyClaimSendRequest.Result+") of send "+legacySendNum.ToString(System.Globalization.CultureInfo.InvariantCulture);
			try {
				LegacyClaimSend legacyClaimSend;
				try {
					legacyClaimSend=WhileBusy(() => legacySendApi.Finish(legacySendNum,finishLegacyClaimSendRequest));
				}
				catch(ApiException ex) when(ex.Status==413 || ex.Status==422 && ex.Code==ApiClaims.CodeMessageTooLarge) {
					ApiLog.Write("LEGACY-SEND: "+name+" is recorded without the text: "+ex.ToLogLine());
					finishLegacyClaimSendRequest.MessageText=null;
					finishLegacyClaimSendRequest.Acknowledgment=null;
					legacyClaimSend=legacySendApi.Finish(legacySendNum,finishLegacyClaimSendRequest);
				}
				ApiLog.Write("LEGACY-SEND: "+name+" is recorded.");
				return new LegacyFinishResult(LegacyFinishOutcome.Recorded,legacyClaimSend);
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: "+name+" is not recorded: "+ex.ToLogLine());
				if(ex.Status==409 && ex.Code==ApiClaims.CodeSendSettled) {
					return new LegacyFinishResult(LegacyFinishOutcome.SettledOtherwise,TryGet(legacySendApi,legacySendNum),ex);
				}
				return new LegacyFinishResult(IsLater(ex) ? LegacyFinishOutcome.Later : LegacyFinishOutcome.Refused,null,ex);
			}
		}

		///<summary>Asks again at once when the API is busy. Throws ApiException, the last one.</summary>
		public static T WhileBusy<T>(Func<T> func) {
			for(int i=1;;i++) {
				try {
					return func();
				}
				catch(ApiException ex) when(IsBusy(ex) && i<BusyTries && !CodeBase.ODCancellation.IsCancellationRequested) {
					ApiLog.Write("LEGACY-SEND: the API is busy; asked again: "+ex.ToLogLine());
				}
			}
		}

		private static LegacyClaimSend? TryGet(ILegacySendApi legacySendApi,long legacySendNum) {
			try {
				return legacySendApi.Get(legacySendNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: the send was not read: "+ex.ToLogLine());
				return null;
			}
		}

		///<summary>A refusal without a problem code is not the API's: something before it answered, a proxy for example, and what the API has or did is not known from it.</summary>
		public static bool IsNotTheApis(ApiException apiException) {
			return apiException.Status>=400 && apiException.Status<500 && apiException.Code=="";
		}

		///<summary>Whether another time may help: no answer, an answer that is not about the request, or one that depends on who is signed in or on other computers.</summary>
		public static bool IsLater(ApiException apiException) {
			return IsNotTheApis(apiException) || apiException.Status==0 || apiException.Status==401 || apiException.Status==403 || apiException.Status==408 || apiException.Status==429 || apiException.Status>=500
				|| (apiException.Status>=200 && apiException.Status<300) || (apiException.Status==409 && apiException.Code!=ApiClaims.CodeSendSettled);
		}

		///<summary>Whether a begin that failed may have begun the send all the same: it went out and no answer came, the API or what is before it failed, or the answer cannot be read.</summary>
		public static bool MayHaveBegun(ApiException apiException) {
			if(apiException.IsEarlierTryLost && IsNotAsked(apiException)) {
				return true;//the first try's answer was lost, and this one is no answer about the begin
			}
			if(apiException.OperationId!=ApiOperations.BeginLegacyClaimSend.OperationId) {
				return false;//the session: the begin itself was not asked
			}
			return apiException is ApiUnavailableException apiUnavailableException ? apiUnavailableException.MayHaveReachedApi
				: apiException.Status>=500 || (apiException.Status>=200 && apiException.Status<300) || apiException.IsSaveInDoubt;
		}

		///<summary>Whether the API did not look at the begin: no answer, or one of the session or the server. Any other refusal says that its key began nothing, for the API looks for the key
		///first.</summary>
		public static bool IsNotAsked(ApiException apiException) {
			return IsNotTheApis(apiException) || IsBusy(apiException) || apiException.Status==0 || apiException.Status==401 || apiException.Status==403 || apiException.Status==408 || apiException.Status==429
				|| apiException.Status>=500 || (apiException.Status>=200 && apiException.Status<300);
		}
	}
}

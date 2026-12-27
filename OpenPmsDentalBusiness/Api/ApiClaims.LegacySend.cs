// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, section 6): the operations round the program's own sends, for a practice whose claims area is the OpenPMS API's while the
// program sends (Legacy Open Dental claims on). beginLegacyClaimSend before anything leaves the computer, finishLegacyClaimSend after it, settleLegacyClaimSend for a person's word, the
// reads, the two calls round a request that is no claim's send, and the import of a report that one of the connections fetched.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		///<summary>409: a claim is being sent, or nobody knows whether it went (its detail names the claims, since when, by whom and where).</summary>
		public const string CodeClaimBeingSent="claim_being_sent";
		///<summary>409: what became of the send is settled already, another way.</summary>
		public const string CodeSendSettled="send_settled";
		///<summary>422: a text of more than 15 MiB; the same without it is taken.</summary>
		public const string CodeMessageTooLarge="message_too_large";
		///<summary>409: a computer still runs a version of Open PMS that writes claims itself (its detail names the computers).</summary>
		public const string CodeOlderProgramRunning="older_program_running";
		///<summary>409: the setting was changed: the API sends now, or the program does.</summary>
		public const string CodeClaimsSentByApi="claims_sent_by_api";
		public const string CodeClaimsSentByProgram="claims_sent_by_program";
		///<summary>The most UTF-8 bytes of a text (the specification's limit).</summary>
		public const int LegacyTextBytesMax=15*1024*1024;
		///<summary>A batch may have a thousand claims, each checked and written before the answer; a text goes with the result.</summary>
		private static readonly TimeSpan _timeoutLegacySend=TimeSpan.FromSeconds(100);

		///<summary>The operations of the feature ClaimsLegacySending: the server must list them all, for the area to be served while the program sends. Those of LS-5 are among them, so that no
		///release sends through an API that takes no reports.</summary>
		public static string[] OperationIdsLegacySending { get; }=new[] { "beginLegacyClaimSend","finishLegacyClaimSend","listLegacyClaimSends","getLegacyClaimSend","settleLegacyClaimSend",
			"beginLegacyRequest","finishLegacyRequest","importLegacyReport" };

		///<summary>Whether a refusal's detail says more than its title and is written for staff: every refusal of these operations, and the codes that others answer because of them.</summary>
		internal static bool IsLegacyDetailForUser(string operationId,string code) {
			return OperationIdsLegacySending.Contains(operationId) || code==CodeClaimBeingSent || code==CodeOlderProgramRunning || code==CodeClaimsSentByApi || code==CodeClaimsSentByProgram;
		}

		///<summary>Whether the API serves the program's sends now, read from it: it may have been put back to an older version since this sign-in. Throws ApiException.</summary>
		public static bool IsLegacySendingServed(bool isBackground=false) {
			SystemCapabilities? systemCapabilities=Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities) { IsBackground=isBackground }).Value;
			return systemCapabilities!=null && IsProgramSendsServed(systemCapabilities);
		}

		#region The program's sends
		///<summary>beginLegacyClaimSend: the checks, the batch number, the transactions, the claims marked as being sent. The same key gives the send it began, as it is now.
		///isBackground: the program asks by itself. Throws ApiException.</summary>
		public static LegacyClaimSend BeginLegacyClaimSend(BeginLegacyClaimSendRequest beginLegacyClaimSendRequest,string idempotencyKey,bool isBackground=false) {
			return Send<LegacyClaimSend>(new ApiCall(ApiOperations.BeginLegacyClaimSend) { Body=beginLegacyClaimSendRequest,IdempotencyKey=idempotencyKey,Timeout=_timeoutLegacySend,
				IsBackground=isBackground }).Value!;
		}

		///<summary>finishLegacyClaimSend: what became of the send. Repeated, it writes nothing twice. Throws ApiException.</summary>
		public static LegacyClaimSend FinishLegacyClaimSend(long legacySendNum,FinishLegacyClaimSendRequest finishLegacyClaimSendRequest,bool isBackground=false) {
			return Send<LegacyClaimSend>(new ApiCall(ApiOperations.FinishLegacyClaimSend) { PathValues=PathLegacySend(legacySendNum),Body=finishLegacyClaimSendRequest,
				Timeout=_timeoutLegacySend,IsBackground=isBackground }).Value!;
		}

		///<summary>getLegacyClaimSend. Throws ApiException.</summary>
		public static LegacyClaimSend GetLegacyClaimSend(long legacySendNum,bool isBackground=false) {
			return Send<LegacyClaimSend>(new ApiCall(ApiOperations.GetLegacyClaimSend) { PathValues=PathLegacySend(legacySendNum),IsBackground=isBackground }).Value!;
		}

		///<summary>listLegacyClaimSends: those still open (being sent, or not known), the newest first; claimNum: only of that claim, 0 for every claim. Throws ApiException.</summary>
		public static List<LegacyClaimSend> ListLegacyClaimSendsOpen(long claimNum=0,bool isBackground=false) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("State","Open") };
			if(claimNum>0) {
				listQuery.Add(new KeyValuePair<string,string>("ClaimNum",claimNum.ToString(CultureInfo.InvariantCulture)));
			}
			return Send<LegacyClaimSendList>(new ApiCall(ApiOperations.ListLegacyClaimSends) { Query=listQuery,IsBackground=isBackground }).Value?.Items??new List<LegacyClaimSend>();
		}

		///<summary>The most sends that listLegacyClaimSends gives.</summary>
		private const int SENDS_MAX=1000;

		///<summary>listLegacyClaimSends: whether the program sent claims since then through a clearinghouse of which isCounted says so. The API gives the newest SENDS_MAX: true as
		///well when these are all of that time and none counts, for then an older one may. Throws ApiException.</summary>
		public static bool HasLegacyClaimSendsSince(DateTimeOffset dateTimeSince,Func<long,bool> isCounted) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("State","Sent") };
			List<LegacyClaimSend> listLegacyClaimSends=Send<LegacyClaimSendList>(new ApiCall(ApiOperations.ListLegacyClaimSends) { Query=listQuery }).Value?.Items??new List<LegacyClaimSend>();
			return listLegacyClaimSends.Any(x => x.DateTimeBegun>=dateTimeSince && isCounted(x.ClearinghouseNum))
				|| (listLegacyClaimSends.Count>=SENDS_MAX && listLegacyClaimSends.TrueForAll(x => x.DateTimeBegun>=dateTimeSince));
		}

		///<summary>settleLegacyClaimSend: a person's word on a send nobody knows the result of: whether it went. listClaimNums: only these of its claims; null for all still open. The next
		///insurance's question, when the claims now sent are received as no payment, is asked through funcAsk. Null when it was cancelled: nothing is settled. Called by
		///Insurance Claims and Edit Claim (LegacySettler). Throws ApiException.</summary>
		public static LegacyClaimSend? SettleLegacyClaimSend(long legacySendNum,bool isSent,string computerName,Func<ApiQuestion,string?> funcAsk,List<long>? listClaimNums=null) {
			SettleLegacyClaimSendRequest settleLegacyClaimSendRequest=new SettleLegacyClaimSendRequest { Outcome=isSent ? "Sent" : "NotSent",ComputerName=computerName,
				ClaimNums=listClaimNums==null ? null : Distinct(listClaimNums) };
			return SendAnswering(dictAnswers => {
				settleLegacyClaimSendRequest.Answers=dictAnswers;
				return Send<LegacyClaimSend>(new ApiCall(ApiOperations.SettleLegacyClaimSend) { PathValues=PathLegacySend(legacySendNum),Body=settleLegacyClaimSendRequest,
					Timeout=_timeoutLegacySend }).Value!;
			},funcAsk);
		}

		private static Dictionary<string,long> PathLegacySend(long legacySendNum) {
			return new Dictionary<string,long> { { "LegacySendNum",legacySendNum } };
		}
		#endregion The program's sends

		#region The program's requests
		///<summary>beginLegacyRequest: before a claim's validation or a 270 goes through one of the program's own connections; answers with the batch number. Throws ApiException.</summary>
		public static LegacyRequest BeginLegacyRequest(BeginLegacyRequestRequest beginLegacyRequestRequest) {
			return Send<LegacyRequest>(new ApiCall(ApiOperations.BeginLegacyRequest) { Body=beginLegacyRequestRequest }).Value!;
		}

		///<summary>finishLegacyRequest: the answer, or that none came. Throws ApiException.</summary>
		public static LegacyRequest FinishLegacyRequest(long legacyRequestNum,FinishLegacyRequestRequest finishLegacyRequestRequest) {
			return Send<LegacyRequest>(new ApiCall(ApiOperations.FinishLegacyRequest) { PathValues=new Dictionary<string,long> { { "LegacyRequestNum",legacyRequestNum } },
				Body=finishLegacyRequestRequest,Timeout=_timeoutLegacySend }).Value!;
		}

		///<summary>importLegacyReport: a report that one of the program's own connections fetched, read whole before anything is written. Throws ApiException (422 report_unreadable: nothing was
		///written).</summary>
		public static ImportLegacyReportResponse ImportLegacyReport(ImportLegacyReportRequest importLegacyReportRequest,string idempotencyKey,bool isBackground=false) {
			return Send<ImportLegacyReportResponse>(new ApiCall(ApiOperations.ImportLegacyReport) { Body=importLegacyReportRequest,IdempotencyKey=idempotencyKey,Timeout=_timeoutLegacySend,
				IsBackground=isBackground }).Value!;
		}
		#endregion The program's requests
	}
}

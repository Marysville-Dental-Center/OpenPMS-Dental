// The clearinghouse connection to the OpenPMS API: Send Claims, Get Reports and eligibility through the API, in the places every clearinghouse
// connection plugs into. Package CH-API (docs/specs/clearinghouse-openpms-api.md, sections 3 to 5). Kept out of the windows so it is testable
// without one; each place passes the client (ClearinghouseApiClient on ApiConnection.GetSession in the program). The X12 is patient data: the log
// gets report numbers, types, batch and inquiry numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class OpenPmsApiClearinghouse {
		///<summary>Choosing the connection sets the receiver fields to these (ISA07, ISA08 and GS03; design section 6), over any values there: the
		///API takes any, and these are what it expects. Step 2026121401 gives its clearinghouse the same.</summary>
		public const string ReceiverQualifier="ZZ";
		public const string ReceiverId="OPENPMSAPI";
		///<summary>ISA05, the sender's qualifier, when none is set: mutually defined.</summary>
		public const string SenderQualifierDefault="ZZ";
		///<summary>ISA15 for the API's clearinghouse: production.</summary>
		public const string UsageIndicator="P";
		///<summary>The clearinghouse's name when step 2026121401 adds it.</summary>
		public const string Description="OpenPMS API";

		///<summary>The claim format choosing the connection leaves (design section 6): the medical 5010 when it is chosen, else the dental 5010.
		///</summary>
		public static ElectronicClaimFormat GetFormat(ElectronicClaimFormat electronicClaimFormat) {
			return electronicClaimFormat==ElectronicClaimFormat.x837_5010_med_inst ? electronicClaimFormat : ElectronicClaimFormat.x837D_5010_dental;
		}

		///<summary>The values choosing the connection sets on a clearinghouse (design section 6): the receiver, ISA15 and the format; the sender
		///qualifier ISA05 ZZ when it is blank (a sender value, kept once set); the practice as the sender when no sender is set (SenderTIN blank:
		///its name and telephone go too). Other values stay.</summary>
		public static void ApplySetup(Clearinghouse clearinghouse) {
			if(string.IsNullOrWhiteSpace(clearinghouse.ISA05)) {
				clearinghouse.ISA05=SenderQualifierDefault;
			}
			clearinghouse.ISA07=ReceiverQualifier;
			clearinghouse.ISA08=ReceiverId;
			clearinghouse.GS03=ReceiverId;
			clearinghouse.ISA15=UsageIndicator;
			clearinghouse.Eformat=GetFormat(clearinghouse.Eformat);
			if(string.IsNullOrWhiteSpace(clearinghouse.SenderTIN)) {
				clearinghouse.SenderTIN="";
				clearinghouse.SenderName="";
				clearinghouse.SenderTelephone="";
			}
		}

		///<summary>The Comm Bridge list's order (design section 6): OpenPMS API first, then the others in their stored order.</summary>
		public static List<EclaimsCommBridge> GetCommBridgeOrder() {
			List<EclaimsCommBridge> listCommBridges=new List<EclaimsCommBridge> { EclaimsCommBridge.OpenPmsApi };
			foreach(EclaimsCommBridge eclaimsCommBridge in Enum.GetValues(typeof(EclaimsCommBridge))) {
				if(eclaimsCommBridge!=EclaimsCommBridge.OpenPmsApi) {
					listCommBridges.Add(eclaimsCommBridge);
				}
			}
			return listCommBridges;
		}
		///<summary>At most 255 characters: it is also the request's note (etrans.Note). A slow payer's site can keep a check waiting for hours
		///(OpenPMS-Dental-API-Service, 2026-12-22: up to 12 by default).</summary>
		public const string MessagePending="The payer has not answered yet; it can take some hours. There is no need to ask again: the answer comes with "
			+"Get Reports and is kept with this request in the plan's eligibility history.";
		public const string ReportTypeEligibility271="Eligibility271";
		///<summary>OS-BILLING: the ERA's type. With EraPosting listed the API imports and posts these itself; Get Reports leaves them.</summary>
		public const string ReportTypeRemittance835="Remittance835";
		///<summary>The wait between two asks for a slow payer's answer when the API names none, and its bounds (Retry-After).</summary>
		public const int PollSecondsDefault=5;
		public const int PollSecondsMin=1;
		public const int PollSecondsMax=60;

		///<summary>The setup window's line for the connection (design section 6): this computer's API address, or that it has none.</summary>
		public static string GetConnectionText(string address) {
			if(string.IsNullOrWhiteSpace(address)) {
				return "This computer has no OpenPMS API connection: set its address in the connection settings tool (OpenPmsDentalDbSettings.exe).";
			}
			return "Claims, reports and eligibility go through this computer's OpenPMS API connection ("+address+").";
		}

		///<summary>The API takes 5010 837s only (design section 6).</summary>
		public static bool IsFormatAllowed(ElectronicClaimFormat electronicClaimFormat) {
			return electronicClaimFormat==ElectronicClaimFormat.x837D_5010_dental || electronicClaimFormat==ElectronicClaimFormat.x837_5010_med_inst;
		}

		///<summary>CH-AUTO: Edit Clearinghouse's line for a clinic's edit of the connection, read-only.</summary>
		public const string MessageOneConnectionForClinics="One OpenPMS API connection serves every clinic.";
		///<summary>CH-AUTO: what Get Reports says for the OpenPMS API connection when the API imports every report itself.</summary>
		public const string MessageReportsImportedByApi="The OpenPMS API imports this clearinghouse's reports itself.";
		///<summary>CH-AUTO: the line under the report computer's settings in Clearinghouses when the API imports every report of its clearinghouse.
		///</summary>
		public const string MessageReportSettingsForOthers="The OpenPMS API imports its own reports; these settings are for the other clearinghouses.";

		///<summary>CLAIMS-MOVE-10 (E11; design section 4.6): with the claims area served, every clearinghouse report is the API's (its report import
		///and ERA posting, CH-AUTO), so the program imports none: no retrieval, no report folder, on any clearinghouse row. Also true when the API
		///served the area in this sign-in's session and does not answer now (the area is never written directly then). Tests decide it through
		///ApiRouting.FuncIsRoutedOverride (ApiArea.Claims). The 270 window's Print asks it too (E10).</summary>
		public static bool IsClaimsAreaTheApis() {
			try {
				return ApiClaims.IsClaimsAreaServed();
			}
			catch(ApiAreaUnavailableException) {
				return true;
			}
		}

		///<summary>LEGACY-SEND, slice LS-4: whether the OpenPMS API sends this practice's claims, and not the program through its own connections. Also true when the API owns the area and does
		///not answer now: nothing is sent then. With it false the area may be the API's all the same (ApiClaims.GetSender).</summary>
		public static bool IsSendingTheApis() {
			try {
				return ApiClaims.IsSendingTheApis();
			}
			catch(ApiAreaUnavailableException) {
				return true;
			}
		}

		///<summary>CH-AUTO: IsEveryReportImportedByApi, false when the API cannot be asked (logged by type only). Off the UI thread.</summary>
		public static bool IsEveryReportImportedByApiOrFalse(ClearinghouseApiClient clearinghouseApiClient) {
			try {
				return clearinghouseApiClient.IsEveryReportImportedByApi();
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("CH-AUTO: could not ask the API whether it imports its reports: "+ex.GetType().Name);
				return false;
			}
		}
		public const string MessageFormat="The OpenPMS API takes 5010 claims only: choose the format x837D_5010_dental or x837_5010_med_inst.";

		///<summary>The client on this computer's API connection, for the signed-in user.</summary>
		public static ClearinghouseApiClient CreateClient() {
			return new ClearinghouseApiClient(FuncGetSessionForTests??ApiConnection.GetSession);
		}

		///<summary>Tests only: the session in place of this computer's. Null in the program.</summary>
		internal static Func<ApiSession>? FuncGetSessionForTests;

		///<summary>The message for a failure of the connection, for staff: the API's own wording, or the configuration's.</summary>
		public static string GetFailureMessage(Exception ex) {
			if(ex is ClearinghouseApiNotServedException || ex is ApiException) {
				return ex.Message;
			}
			return "The OpenPMS API could not be reached: "+ex.Message;
		}

		#region Send Claims
		///<summary>One key per batch (design section 3): the clearinghouse, the batch number and the batch's own hash, so a retry of the same batch
		///replays the first answer and another batch never shares it.</summary>
		public static string MakeBatchIdempotencyKey(long hqClearinghouseNum,int batchNum,string x837) {
			byte[] arrayHash=SHA256.HashData(Encoding.UTF8.GetBytes(x837));
			return "opms-ch"+hqClearinghouseNum.ToString(CultureInfo.InvariantCulture)+"-b"+batchNum.ToString(CultureInfo.InvariantCulture)+"-"
				+Convert.ToHexString(arrayHash,0,8).ToLowerInvariant();
		}

		///<summary>The batch with deliveries to send anyway is another request than the one that was refused, so it has a key of its own.</summary>
		private static string GetKeySendAnyway(string key,List<long> listSendAnyway) {
			if(listSendAnyway.Count==0) {
				return key;
			}
			byte[] arrayHash=SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(",",listSendAnyway.OrderBy(x => x).Select(x => x.ToString(CultureInfo.InvariantCulture)))));
			return key+"-a"+Convert.ToHexString(arrayHash,0,8).ToLowerInvariant();
		}

		///<summary>Whether a batch refused because claims of it may be with the payer goes all the same: true without asking when staff have just confirmed each of them
		///(claimLaunchReport.ListClaimNumsConfirmed), else as claimLaunchReport.FuncAskWarning answers; null when there is nobody to ask. The claims not sent are kept in the report.
		///</summary>
		public static bool? IsSentAnyway(IReadOnlyList<ProblemMayBeWithPayerItem> listItems,List<ClaimSendQueueItem> listClaimSendQueueItems,ClaimLaunchReport claimLaunchReport,
			Func<string,string> funcTranslate)
		{
			if(listItems.All(x => x.ClaimNum!=null && claimLaunchReport.ListClaimNumsConfirmed.Contains(x.ClaimNum.Value))) {
				return true;
			}
			if(claimLaunchReport.FuncAskWarning==null) {
				claimLaunchReport.IsSentBefore=true;
				return null;
			}
			if(claimLaunchReport.FuncAskWarning(GetSendAnywayQuestion(listItems,listClaimSendQueueItems,claimLaunchReport.TextOthers,funcTranslate))) {
				return true;
			}
			claimLaunchReport.ListClaimNumsNotConfirmed.AddRange(listItems.Where(x => x.ClaimNum!=null).Select(x => x.ClaimNum!.Value));
			return false;
		}

		///<summary>The most claims a question names; the rest are counted.</summary>
		private const int CLAIMS_NAMED_MAX=10;
		public const string MessageLookedForUntil="being looked for on the payer's site until";
		public const string MessageAndMore="and more:";

		///<summary>The claims by patient, date and carrier (else by the number they were sent with), each with until when it is looked for.</summary>
		private static string GetSendAnywayQuestion(IReadOnlyList<ProblemMayBeWithPayerItem> listItems,List<ClaimSendQueueItem> listClaimSendQueueItems,string textOthers,
			Func<string,string> funcTranslate)
		{
			StringBuilder stringBuilder=new StringBuilder(funcTranslate(OpenPmsApiClaimDelivery.QuestionWarnedClaims)+"\r\n");
			foreach(ProblemMayBeWithPayerItem item in listItems.Take(CLAIMS_NAMED_MAX)) {
				ClaimSendQueueItem? claimSendQueueItem=listClaimSendQueueItems.FirstOrDefault(x => x.ClaimNum==item.ClaimNum);
				stringBuilder.Append("\r\n").Append(claimSendQueueItem==null ? item.ClaimIdentifier : claimSendQueueItem.PatName+", "+claimSendQueueItem.DateService.ToShortDateString()
					+(string.IsNullOrWhiteSpace(claimSendQueueItem.Carrier) ? "" : ", "+claimSendQueueItem.Carrier));
				if(item.LookedForUntil!=null) {
					stringBuilder.Append(" (").Append(funcTranslate(MessageLookedForUntil)).Append(' ').Append(Api.PracticeClock.FromApi(item.LookedForUntil).ToString("g",CultureInfo.CurrentCulture)).Append(')');
				}
			}
			if(listItems.Count>CLAIMS_NAMED_MAX) {
				stringBuilder.Append("\r\n").Append(funcTranslate(MessageAndMore)).Append(' ').Append((listItems.Count-CLAIMS_NAMED_MAX).ToString(CultureInfo.CurrentCulture));
			}
			bool isOthers=textOthers!="" && listItems.Count<listClaimSendQueueItems.Count;
			return stringBuilder.Append("\r\n\r\n").Append(funcTranslate(OpenPmsApiClaimDelivery.QuestionWarnedAsk)).Append(isOthers ? " "+textOthers : "").ToString();
		}

		///<summary>Another batch under the same numbers is being taken in: the same one again, or another computer's. Asked again, the API can say which.</summary>
		private const string CODE_BUSY=ApiException.CodeRecordBusy;
		///<summary>Another batch with these numbers was taken in within the last 14 days. Nothing of this one was kept or sent.</summary>
		private const string CODE_NUMBER_IN_USE="batch_number_in_use";
		///<summary>The same batch, asked for before, is still being taken in.</summary>
		private const string CODE_IN_PROGRESS="idempotency_in_progress";
		///<summary>How the codes begin that say of a first try that the API could not keep the batch, so nothing went. After a try whose answer was lost they say nothing: a batch that was taken, and
		///whose acknowledgement cannot be given back, has the same code.</summary>
		private const string CODE_EVIDENCE="evidence_";
		///<summary>The API took the batch, now or before, and only cannot give its acknowledgement back at this moment. (batch_unreadable, whether it took it cannot be read, is as any other
		///failure of the server: nobody knows.)</summary>
		private const string CODE_TAKEN="acknowledgement_unavailable";
		///<summary>How long a batch without a sure answer is asked for again, from the start of its first try. The API keeps the key of that try for two minutes and says "in progress" until then; the
		///same batch then runs anew, after the API has looked whether it has it: its answer is sure.</summary>
		public static readonly TimeSpan TimeSpanAskedAgain=TimeSpan.FromSeconds(130);
		///<summary>The waits before each time it is asked for again; the last one is repeated.</summary>
		private static readonly int[] _arraySecondsWait={ 2,3,5,10,15 };
		public const string TextWaitSending="Handing the claims over to the OpenPMS API...";
		public const string TextWaitAskingAgain="The connection broke. Asking again whether the OpenPMS API has the claims. This takes a few minutes.";
		public const string QuestionStopAsking="The claims may have gone out. If you stop waiting, nobody knows whether they did, and they must not be sent again until it is known. Stop waiting?";
		public const string MessageNoAnswer="The OpenPMS API did not say whether it has the claims.";
		public const string MessageNumberInUse="Another batch with the same number was sent in the last 14 days, so these claims were not sent. Send them again: they get the next batch number.";

		///<summary>Sends the batch's 837 to the API. True with its acknowledgement (a 999 or TA1) in ack ("" when the API has the batch but cannot give it back); false with the reason in error, and then the
		///claims stay unsent. An acknowledgement is always this batch's own: the API refuses another one with the same numbers. funcSendAnyway: asked when the batch is refused because claims of it
		///may be with the payer from an earlier send: true, they go all the same; false, staff do not send it (error is ""); null, nobody was asked (the API's reason). None: the API's reason.
		///LEGACY-SEND: without a sure answer (the connection broke, the API is busy or failed), the very same batch is asked for again under the same key for TimeSpanAskedAgain: it is never taken
		///twice. actionLost: called when nobody knows in the end whether it was taken; false is returned then too. actionSettled: somebody said meanwhile what became of the batch's send, so nothing was taken in, nor will be. claimRunWaiting: runs the waits away from the window's thread, with their
		///progress window; staff may stop only the asking again. isWaitShown: also for the first try. actionWait and timeProvider: the tests'.</summary>
		public static bool SendBatch(ClearinghouseApiClient clearinghouseApiClient,Clearinghouse clearinghouseClin,int batchNum,string x837,out string ack,
			out string error,Action<TimeSpan>? actionWait=null,Func<IReadOnlyList<ProblemMayBeWithPayerItem>,bool?>? funcSendAnyway=null,Action? actionLost=null,
			ClaimRunWaiting? claimRunWaiting=null,bool isWaitShown=false,TimeProvider? timeProvider=null,Action<long>? actionSettled=null)
		{
			ack="";
			error="";
			string textBatch="CH-API: batch "+batchNum.ToString(CultureInfo.InvariantCulture);
			string key=MakeBatchIdempotencyKey(clearinghouseClin.HqClearinghouseNum,batchNum,x837);
			List<long> listSendAnyway=new List<long>();
			string Submit() => clearinghouseApiClient.SubmitBatch(x837,GetKeySendAnyway(key,listSendAnyway),listSendAnyway);
			while(true) {
				string? answer=null;
				try {
					TimeProvider timeProviderUsed=timeProvider??TimeProvider.System;
					long timestampFirst=timeProviderUsed.GetTimestamp();
					try {
						if(claimRunWaiting!=null && isWaitShown) {
							claimRunWaiting(Lans.g("Eclaims",TextWaitSending),false,null,() => answer=Submit());
						}
						else {
							answer=Submit();
						}
					}
					catch(ApiException ex) when(MayHaveBeenTaken(ex)) {
						ApiLog.Write(textBatch+": no sure answer ("+ex.GetType().Name+", status "+ex.Status.ToString(CultureInfo.InvariantCulture)+" "+ex.Code+"); asked for again.");
						string? answerAgain=null;
						bool isWaitedFor=true;
						bool isTaken=ex.Code==CODE_TAKEN;
						void Ask() => answerAgain=AskAgain(Submit,() => timeProviderUsed.GetElapsedTime(timestampFirst),actionWait,() => isTaken=true);
						if(claimRunWaiting!=null) {
							isWaitedFor=claimRunWaiting(Lans.g("Eclaims",TextWaitAskingAgain),true,Lans.g("Eclaims",QuestionStopAsking),Ask);
						}
						else {
							Ask();
						}
						answer=isWaitedFor ? answerAgain : null;
						if(answer==null && isTaken) {
							ApiLog.Write(textBatch+" sent; its acknowledgement could not be read.");
							return true;//the API keeps the acknowledgement among its reports
						}
						if(answer==null) {
							ApiLog.Write(textBatch+": nobody knows whether it was taken"+(isWaitedFor ? "." : "; staff stopped waiting."));
							error=Lans.g("Eclaims",MessageNoAnswer);
							actionLost?.Invoke();
							return false;
						}
					}
					ack=answer!;
					ApiLog.Write(textBatch+" sent; acknowledgement received.");
					return true;
				}
				//Asked about once for each delivery: one the API refuses though it was named is a refusal like any other. A refusal says that nothing of the batch was taken, by no try.
				catch(ApiException ex) when(ex.Status==409 && ex.Code==ApiClaims.CodeMayBeWithPayer && funcSendAnyway!=null
					&& ex.MayBeWithPayer.Any(x => !listSendAnyway.Contains(x.DeliveryNum)) && listSendAnyway.Count<ApiTransport.MAY_BE_WITH_PAYER_MAX)
				{
					bool? isSendAnyway=funcSendAnyway(ex.MayBeWithPayer);
					if(isSendAnyway!=true) {
						ApiLog.Write(textBatch+" not sent: claims may be with the payer"+(isSendAnyway==false ? ", and staff did not send them." : "."));
						error=isSendAnyway==false ? "" : GetFailureMessage(ex);
						return false;
					}
					listSendAnyway=listSendAnyway.Union(ex.MayBeWithPayer.Select(x => x.DeliveryNum)).ToList();
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					error=ex is ApiException apiException && apiException.Code==CODE_NUMBER_IN_USE ? MessageNumberInUse : GetFailureMessage(ex);
					ApiLog.Write(textBatch+" not sent: "+ex.GetType().Name);
					if(ex is ApiException apiExceptionSettled && apiExceptionSettled.Status==409 && apiExceptionSettled.Code==ApiClaims.CodeSendSettled) {
						actionSettled?.Invoke(apiExceptionSettled.LegacySendNum);
					}
					return false;
				}
			}
		}

		///<summary>The acknowledgement, once the API gives a sure answer; null when it does not in time, or staff stopped waiting (ODCancellation). Throws ApiException for a refusal: no try was
		///taken.</summary>
		private static string? AskAgain(Func<string> funcSubmit,Func<TimeSpan> funcElapsed,Action<TimeSpan>? actionWait,Action actionTaken) {
			CancellationToken cancellationToken=ODCancellation.Current;
			for(int i=0;;i++) {
				TimeSpan timeSpanLeft=TimeSpanAskedAgain-funcElapsed();
				TimeSpan timeSpanWait=TimeSpan.FromSeconds(_arraySecondsWait[Math.Min(i,_arraySecondsWait.Length-1)]);
				if(timeSpanLeft>TimeSpan.Zero) {
					timeSpanWait=timeSpanWait<timeSpanLeft ? timeSpanWait : timeSpanLeft;
					if(actionWait!=null) {
						actionWait(timeSpanWait);
					}
					else {
						cancellationToken.WaitHandle.WaitOne(timeSpanWait);
					}
				}
				if(cancellationToken.IsCancellationRequested) {
					return null;
				}
				bool isLast=funcElapsed()>=TimeSpanAskedAgain;//the first try's key is free by now
				try {
					return funcSubmit();
				}
				catch(ApiException ex) when(!IsRefusal(ex)) {
					if(ex.Code==CODE_TAKEN) {
						actionTaken();
					}
					if(isLast) {
						return null;
					}
				}
				catch(ClearinghouseApiNotServedException) {
					return null;//it was served when the batch went
				}
			}
		}

		///<summary>Hands a batch to the OpenPMS API as the other connections hand theirs over. isWaitShown (LEGACY-SEND, slice LS-4): with a progress window from the start; else only while a batch
		///without a sure answer is asked for again.</summary>
		public static ClaimLaunchResult Launch(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> listClaimSendQueueItems,int batchNum,string x837,ClaimLaunchReport claimLaunchReport,
			bool isWaitShown,ClearinghouseApiClient? clearinghouseApiClient=null,Action<TimeSpan>? actionWait=null,TimeProvider? timeProvider=null)
		{
			bool isLost=false;
			long legacySendNumSettled=0;
			if(SendBatch(clearinghouseApiClient??CreateClient(),clearinghouseClin,batchNum,x837,out string ack,out string error,actionWait,
				x => IsSentAnyway(x,listClaimSendQueueItems,claimLaunchReport,y => Lans.g("Eclaims",y)),() => isLost=true,claimLaunchReport.FuncRunWaiting,isWaitShown,timeProvider,x => legacySendNumSettled=x))
			{
				return ClaimLaunchResult.Sent(ClaimHandedOver.Answered,acknowledgment:ack);
			}
			return legacySendNumSettled!=0 ? ClaimLaunchResult.Settled(legacySendNumSettled,error) : isLost ? ClaimLaunchResult.NotKnown(error) : ClaimLaunchResult.NotSent(error,isCancelled:error=="");
		}

		///<summary>LEGACY-SEND: whether the API may have taken the batch although the first call gave no acknowledgement: this try, or one before it whose answer was lost on the way
		///(ApiTransport tries once more by itself, and the answer may be about that try: "in progress"). What came before the batch (the session, the capabilities) sent nothing.</summary>
		private static bool MayHaveBeenTaken(ApiException apiException) {
			if(IsRefusal(apiException)) {
				return false;
			}
			if(apiException.IsEarlierTryLost || apiException.IsSaveInDoubt) {
				return true;
			}
			if(apiException.OperationId!=ApiOperations.SubmitClearinghouseBatch.OperationId || apiException.Code.StartsWith(CODE_EVIDENCE,StringComparison.Ordinal)) {
				return false;
			}
			return apiException is ApiUnavailableException apiUnavailableException ? apiUnavailableException.MayHaveReachedApi
				: apiException.Status>=500 || (apiException.Status>=200 && apiException.Status<300) || apiException.Code==CODE_BUSY || apiException.Code==CODE_IN_PROGRESS;
		}

		///<summary>The API answered about the batch itself: it did not take it, now nor under the same key before.</summary>
		private static bool IsRefusal(ApiException apiException) {
			return apiException.OperationId==ApiOperations.SubmitClearinghouseBatch.OperationId && apiException.Status>=400 && apiException.Status<500
				&& apiException.Status!=401 && apiException.Status!=403 && apiException.Status!=408 && apiException.Status!=429
				&& apiException.Code!=CODE_BUSY && apiException.Code!=CODE_IN_PROGRESS && !apiException.IsSaveInDoubt && !LegacyFinish.IsNotTheApis(apiException);
		}

		///<summary>Imports a batch's acknowledgement as any clearinghouse's report (after the claims are marked sent, so it matches their batch).</summary>
		public static void ImportAck(Clearinghouse clearinghouseClin,string ack,long userNum) {
			Etranss.ProcessIncomingReport(DateTime.Now,clearinghouseClin.HqClearinghouseNum,ack,userNum);
		}
		#endregion Send Claims

		#region Get Reports
		///<summary>Picks up the reports the API has waiting (design section 4): each is fetched, imported as any clearinghouse's report (a late 271 is
		///attached to its 270) and then acknowledged. A report that fails is left waiting for the next time. Returns "" or what failed, for staff.
		///</summary>
		public static string RetrieveReports(ClearinghouseApiClient clearinghouseApiClient,Clearinghouse clearinghouseClin,long userNum,
			IODProgressExtended? odProgressExtended=null)
		{
			if(IsClaimsAreaTheApis()) {//CLAIMS-MOVE-10 (E11): the API imports them all.
				return "";
			}
			return RetrieveReports(clearinghouseApiClient,odProgressExtended,(clearinghouseReport,x12) => {
				if(clearinghouseReport.Type==ReportTypeEligibility271) {
					AttachLate271(clearinghouseApiClient,clearinghouseClin,clearinghouseReport,x12,userNum);
				}
				else {
					Etranss.ProcessIncomingReport(DateTime.Now,clearinghouseClin.HqClearinghouseNum,x12,userNum);
				}
			});
		}

		///<summary>RetrieveReports with the import given (the tests'): each report is imported with actionImport, then acknowledged; one that throws is
		///left waiting.</summary>
		public static string RetrieveReports(ClearinghouseApiClient clearinghouseApiClient,IODProgressExtended? odProgressExtended,
			Action<ClearinghouseReport,string> actionImport)
		{
			List<ClearinghouseReport> listReports;
			try {
				listReports=clearinghouseApiClient.ListReports();
				//OS-BILLING (docs/specs/od-service-jobs-api.md, section 7): with EraPosting listed the API imports, posts and acknowledges the ERAs; the
				//program picks up only the other types.
				if(listReports.Any(x => x.Type==ReportTypeRemittance835) && clearinghouseApiClient.IsEraPostingServed()) {
					int countEras=listReports.Count(x => x.Type==ReportTypeRemittance835);
					listReports=listReports.FindAll(x => x.Type!=ReportTypeRemittance835);
					ApiLog.Write("CH-API: "+countEras.ToString(CultureInfo.InvariantCulture)+" ERA report(s) left to the API's ERA posting.");
				}
				//CH-AUTO (docs/specs/clearinghouse-automation-program.md, part A): with ReportImport listed the API imports the other types itself. Asked
				//only when such a report waits, so an empty list costs no more calls.
				if(listReports.Any(x => x.Type!=ReportTypeRemittance835) && clearinghouseApiClient.IsReportImportServed()) {
					int countLeft=listReports.Count(x => x.Type!=ReportTypeRemittance835);
					listReports=listReports.FindAll(x => x.Type==ReportTypeRemittance835);
					ApiLog.Write("CH-AUTO: "+countLeft.ToString(CultureInfo.InvariantCulture)+" report(s) left to the API's report import.");
				}
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("CH-API: the reports could not be listed: "+ex.GetType().Name);
				return GetFailureMessage(ex);
			}
			int countFailed=0;
			for(int i=0;i<listReports.Count;i++) {
				if(odProgressExtended!=null && odProgressExtended.IsPauseOrCancel()) {
					break;
				}
				odProgressExtended?.UpdateProgress("Report "+(i+1).ToString(CultureInfo.InvariantCulture)+" of "+listReports.Count.ToString(CultureInfo.InvariantCulture));
				ClearinghouseReport clearinghouseReport=listReports[i];
				string reportText=clearinghouseReport.ReportNum.ToString(CultureInfo.InvariantCulture)+" ("+clearinghouseReport.Type+")";
				try {
					string x12=clearinghouseApiClient.GetReportX12(clearinghouseReport.ReportNum);
					actionImport(clearinghouseReport,x12);
				}
				catch(Exception ex) {
					//Any failure of one report (the API, the import): it stays waiting and is tried again next time; the others go on.
					countFailed++;
					ApiLog.Write("CH-API: report "+reportText+" was not imported: "+ex.GetType().Name);
					continue;
				}
				try {
					clearinghouseApiClient.AcknowledgeReport(clearinghouseReport.ReportNum,0);
				}
				catch(ApiException ex) {
					//Imported but still listed: the next Get Reports imports it again, as the import of a file left in the folder would.
					countFailed++;
					ApiLog.Write("CH-API: report "+reportText+" was imported but not acknowledged: "+ex.GetType().Name);
				}
			}
			if(countFailed>0) {
				return countFailed.ToString(CultureInfo.InvariantCulture)+" of "+listReports.Count.ToString(CultureInfo.InvariantCulture)
					+" reports from the OpenPMS API could not be picked up; they are tried again at the next Get Reports (the OpenPmsApi log has their numbers).";
			}
			return "";
		}

		///<summary>A late 271 (design section 4): found by the 270 as the API stored it (its GS06, the batch number this program set on its 270), then
		///handled as an answer that came at once (x270Controller.ProcessResponse). A 271 with no 270 here is saved on its own.</summary>
		public static void AttachLate271(ClearinghouseApiClient clearinghouseApiClient,Clearinghouse clearinghouseClin,ClearinghouseReport clearinghouseReport,
			string x271,long userNum)
		{
			Etrans? etrans270=null;
			if(clearinghouseReport.InquiryNum!=null) {
				ApiX12Answer apiX12AnswerRequest=clearinghouseApiClient.GetEligibilityX12(clearinghouseReport.InquiryNum.Value,isRequest:true);
				int? groupControlNumber=apiX12AnswerRequest.X12==null ? null : GetGroupControlNumber(apiX12AnswerRequest.X12);
				if(groupControlNumber!=null) {
					etrans270=GetWaiting270(clearinghouseClin.HqClearinghouseNum,groupControlNumber.Value);
				}
			}
			if(etrans270==null) {
				ApiLog.Write("CH-API: report "+clearinghouseReport.ReportNum.ToString(CultureInfo.InvariantCulture)+": no 270 here waits for this 271; saved on its own.");
				Etranss.ProcessIncomingReport(DateTime.Now,clearinghouseClin.HqClearinghouseNum,x271,userNum);
				return;
			}
			x270Controller.ProcessResponse(etrans270,clearinghouseClin,x271,null,out string _);
		}

		///<summary>This program's 270 with that batch number on the clearinghouse that has no answer yet, or null.</summary>
		public static Etrans? GetWaiting270(long hqClearinghouseNum,int batchNumber) {
			string command="SELECT * FROM etrans WHERE ClearingHouseNum="+POut.Long(hqClearinghouseNum)
				+" AND Etype="+POut.Int((int)EtransType.BenefitInquiry270)
				+" AND BatchNumber="+POut.Int(batchNumber)
				+" AND AckEtransNum=0 ORDER BY EtransNum DESC LIMIT 1";
			return Crud.EtransCrud.SelectOne(command);
		}

		///<summary>The functional group's control number (GS06) of an interchange, or null.</summary>
		public static int? GetGroupControlNumber(string x12) {
			if(!X12object.IsX12(x12)) {
				return null;
			}
			X12object x12object=new X12object(x12);
			X12Segment? segmentGs=x12object.GetNextSegmentById(0,"GS");
			if(segmentGs==null || !int.TryParse(segmentGs.Get(6),NumberStyles.None,CultureInfo.InvariantCulture,out int groupControlNumber)
				|| groupControlNumber<=0)
			{
				return null;
			}
			return groupControlNumber;
		}
		#endregion Get Reports

		#region Eligibility
		///<summary>Sends the 270 and returns the 271 (or a 999 or TA1), asking again at each Retry-After while the payer is slow (design section 5). Null
		///when cancellationToken was cancelled first: the answer then comes with Get Reports. actionPending runs once, when the API first says the payer
		///is slow, before any wait. Throws ApiException, ClearinghouseApiNotServedException.</summary>
		public static string? Benefits270(ClearinghouseApiClient clearinghouseApiClient,string x270,CancellationToken cancellationToken,
			Action? actionPending,out long? inquiryNum)
		{
			ApiX12Answer apiX12Answer=clearinghouseApiClient.RequestEligibility(x270);
			inquiryNum=ClearinghouseApiClient.GetInquiryNum(apiX12Answer);
			if(apiX12Answer.X12==null) {
				actionPending?.Invoke();
			}
			while(apiX12Answer.X12==null) {
				ApiLog.Write("CH-API: eligibility inquiry "+(inquiryNum?.ToString(CultureInfo.InvariantCulture)??"?")+" is waiting for the payer.");
				if(cancellationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(GetPollSeconds(apiX12Answer.RetryAfterSeconds)))) {
					return null;
				}
				apiX12Answer=clearinghouseApiClient.GetEligibilityX12(inquiryNum!.Value);
			}
			return apiX12Answer.X12;
		}

		///<summary>The wait before asking again: the API's Retry-After within PollSecondsMin and PollSecondsMax, else PollSecondsDefault.</summary>
		public static int GetPollSeconds(int? retryAfterSeconds) {
			return Math.Max(PollSecondsMin,Math.Min(PollSecondsMax,retryAfterSeconds??PollSecondsDefault));
		}
		#endregion Eligibility
	}
}

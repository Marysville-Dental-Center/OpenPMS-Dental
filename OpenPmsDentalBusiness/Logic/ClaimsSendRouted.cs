// CLAIMS-MOVE-5 (docs/specs/claims-move-program.md, sections 4.4 and 6): the sending writers with the claims area served by the OpenPMS API.
// Each is routed where the program's own code writes (Eclaims.SendBatch, Etranss.SetClaimSentOrPrinted for a print, Etranss.Undo, Claims to
// Send's retry), so every window that sends, prints or undoes goes through it; the callers' lists are left as the program's code leaves them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDentalBusiness {
	public static class ClaimsSendRouted {
		///<summary>Tests only: reads a claim's newest transaction instead of the database.</summary>
		public static Func<long,Etrans?>? FuncReadNewestEtransOverride { get; set; }

		private static Etrans? ReadNewestEtrans(long claimNum) {
			if(FuncReadNewestEtransOverride!=null) {
				return FuncReadNewestEtransOverride(claimNum);
			}
			return Etranss.GetAllForOneClaim(claimNum).OrderByDescending(x => x.DateTimeTrans).ThenByDescending(x => x.EtransNum).FirstOrDefault();
		}

		///<summary>Etranss.SetClaimSentOrPrinted for a printed claim: markClaimsPrinted records it (the transaction and the status as the program sets
		///them), receives it as no payment when needed and, unless askNextInsurance is false (a claim printed from that question), asks the next
		///insurance question as the program's callers ask it after their print (G15); the transaction is read back as the program's code returns it
		///(null when none is found, or a question was cancelled and nothing was marked).</summary>
		public static Etrans? MarkPrinted(long claimNum,bool askNextInsurance=true,Func<ApiQuestion,string?>? funcAsk=null) {
			bool isMarked=ClaimsNextInsurance.SendAsking(funcAskUsed => ApiClaims.MarkClaimsPrinted(new List<long> { claimNum },askNextInsurance,funcAskUsed)
				? new ApiEmpty() : null,funcAsk)!=null;
			if(!isMarked) {
				ApiLog.Write("CLAIMS-MOVE: markClaimsPrinted for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" not sent: its question was cancelled.");
				return null;
			}
			return ReadNewestEtrans(claimNum);
		}

		///<summary>CLAIMS-MOVE-12 (F11): Send Claims' Undo with the claims area served: every selected transaction in one undoClaimSends call (it takes a
		///list), as the program's loop undoes each. False with errorText in the API's words when refused (nothing undone), logged with the IDs.</summary>
		public static bool Undo(List<long> listEtransNums,out string errorText) {
			errorText="";
			try {
				ApiClaims.UndoClaimSends(listEtransNums);
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: undoClaimSends for etrans "+string.Join(",",listEtransNums.Select(x => x.ToString(CultureInfo.InvariantCulture)))
					+" refused: "+ex.ToLogLine());
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return false;
			}
		}

		///<summary>Eclaims.SendBatch: sendClaims sends the batch (the 837, its number, transactions and the claims marked sent), receives the sent claims
		///as no payment when needed and asks the next insurance question before anything is written (G15); the queue items are then marked sent in
		///memory as the program's code marks them. A refusal goes to actionShow in the API's words and nothing is sent. True when sent. LEGACY-SEND: a
		///lost answer is looked into (IsTakenAnyway); false with claimLaunchReport.IsUnconfirmed when nobody knows.</summary>
		public static bool SendBatch(List<ClaimSendQueueItem> listClaimSendQueueItems,Action<string> actionShow,Func<ApiQuestion,string?>? funcAsk=null,
			ClaimLaunchReport? claimLaunchReport=null)
		{
			List<long> listClaimNums=listClaimSendQueueItems.Select(x => x.ClaimNum).ToList();
			Stopwatch stopwatch=Stopwatch.StartNew();
			try {
				ClaimSendResult? claimSendResult=ClaimsNextInsurance.SendAsking(funcAskUsed => ApiClaims.SendClaims(listClaimNums,x => {
					string? answer=Ask(x,funcAskUsed,claimLaunchReport,listClaimNums.Count);
					stopwatch.Restart();//nothing was written before the answer
					return answer;
				},GetContext(claimLaunchReport)),funcAsk);
				if(claimSendResult==null) {
					ApiLog.Write("CLAIMS-MOVE: sendClaims for "+listClaimSendQueueItems.Count.ToString(CultureInfo.InvariantCulture)
						+" claims not sent: its question was cancelled.");
					return false;
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: sendClaims for "+listClaimSendQueueItems.Count.ToString(CultureInfo.InvariantCulture)+" claims failed: "+ex.ToLogLine());
				if(!IsTakenAnyway(ex,listClaimNums,stopwatch.Elapsed,actionShow,claimLaunchReport)) {
					return false;
				}
			}
			for(int i=0;i<listClaimSendQueueItems.Count;i++) {
				listClaimSendQueueItems[i].ClaimStatus="S";
			}
			return true;
		}

		///<summary>The Context of sendClaims, which knows two of LegacySendContext's: null, its default, for the rest.</summary>
		private static string? GetContext(ClaimLaunchReport? claimLaunchReport) {
			return claimLaunchReport?.Context==LegacySendContext.EditClaim ? nameof(LegacySendContext.EditClaim) : claimLaunchReport?.Context==LegacySendContext.SendClaims
				? nameof(LegacySendContext.SendClaims) : null;
		}

		///<summary>After a refused send: the claims that the OpenPMS API names as received, sent, printed or held meanwhile are kept in the report, for the window to take them out of its list. What is
		///said besides the API's words: the claims that it names by their number only, and, when more than one was to go, that nothing went and that the others are still selected; else "".</summary>
		internal static string NoteNotWaiting(ApiException apiException,List<long> listClaimNumsSent,ClaimLaunchReport? claimLaunchReport) {
			//Of a send by the program itself (LegacySender) the code says as well that nobody knows whether an earlier one went out: that is for staff.
			if(claimLaunchReport!=null && apiException.Status==409 && apiException.Code==ApiClaims.CodeClaimBeingSent && apiException.OperationId==ApiOperations.SendClaims.OperationId) {
				claimLaunchReport.IsBeingSent=true;
				claimLaunchReport.IsSentBefore=true;
			}
			if(claimLaunchReport!=null && apiException.Status==409 && apiException.Code==ApiClaims.CodeSentMeanwhile) {
				claimLaunchReport.IsAlreadySent=true;
				claimLaunchReport.IsSentBefore=true;
			}
			if(apiException.Status!=409 || (apiException.Code!=ApiClaims.CodeClaimReceived && apiException.Code!=ApiClaims.CodeAlreadySent && apiException.Code!=ApiClaims.CodeClaimNotWaiting)) {
				return "";
			}
			List<long> listClaimNumsNamed=apiException.References.Where(x => x.Kind==RecordKind.Claim).Select(x => x.Num).ToList();
			List<long> listClaimNumsByNumber=FindClaimNums(ClaimsAreaRouted.GetPlainText(apiException)).Intersect(listClaimNumsSent).Except(listClaimNumsNamed).ToList();
			List<long> listClaimNums=listClaimNumsSent.Intersect(listClaimNumsNamed.Concat(listClaimNumsByNumber)).ToList();
			if(claimLaunchReport!=null) {
				claimLaunchReport.IsSentBefore|=apiException.Code!=ApiClaims.CodeClaimNotWaiting;
				claimLaunchReport.IsAlreadySent|=apiException.Code==ApiClaims.CodeAlreadySent;
				claimLaunchReport.ListClaimNumsNotWaiting.AddRange(listClaimNums);
			}
			if(claimLaunchReport?.IsNobodyAsked==true) {
				return "";
			}
			string names=listClaimNumsByNumber.Count==0 ? "" : "\r\n"+LegacySender.GetClaimNames(listClaimNumsByNumber);
			if(listClaimNumsSent.Count<2) {
				return names;
			}
			return names+"\r\n\r\n"+(listClaimNums.Count>0 && listClaimNums.Count<listClaimNumsSent.Count ? Lans.g("Eclaims","Nothing was sent. The other claims are still selected: click Send E-Claims to send them.") : Lans.g("Eclaims","Nothing was sent."));
		}

		private static readonly Regex _regexClaimNums=new Regex(@"(?<!\w)claims? #?(?<num>[1-9][0-9]{0,18})(?:(?:, | and )#?(?<num>[1-9][0-9]{0,18}))*(?![\w/])",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));

		///<summary>The claims in the API's words: "claim 82", "claim #82", "claims 82, 83 and 84".</summary>
		private static List<long> FindClaimNums(string text) {
			try {
				return _regexClaimNums.Matches(text).SelectMany(x => x.Groups["num"].Captures).Select(x => long.TryParse(x.Value,NumberStyles.None,CultureInfo.InvariantCulture,out long num) ? num : 0)
					.Where(x => x>0).Distinct().ToList();
			}
			catch(RegexMatchTimeoutException) {
				return new List<long>();//The words are shown as written.
			}
		}

		///<summary>Edit Claim's Resend: resendClaim, its question asked, a refusal to actionShow in the API's words. True when it was sent. LEGACY-SEND: it
		///used to say nothing about a refusal, so the window logged and closed as after a send; a lost answer as for SendBatch.</summary>
		public static bool Resend(long claimNum,bool isReplacement,Action<string> actionShow,Func<ApiQuestion,string?>? funcAsk=null,
			ClaimLaunchReport? claimLaunchReport=null)
		{
			Stopwatch stopwatch=Stopwatch.StartNew();
			bool isEarlier=false;
			try {
				isEarlier=ApiClaims.IsResendUnsettled(claimNum,isReplacement);
				return ClaimsNextInsurance.SendAsking(funcAskUsed => ApiClaims.ResendClaim(claimNum,isReplacement,x => {
					string? answer=Ask(x,funcAskUsed,claimLaunchReport,1);
					stopwatch.Restart();
					return answer;
				},() => actionShow(Lans.g("Eclaims","This was the same Resend as the one that got no answer before: the claim was sent again once, not twice.")+"\r\n"
					+Lans.g("Eclaims","If you changed something on the claim since then, press Resend once more."))),funcAsk)!=null;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: resendClaim for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" failed: "+ex.ToLogLine());
				claimLaunchReport??=new ClaimLaunchReport();
				bool isTaken=IsTakenAnyway(ex,new List<long> { claimNum },stopwatch.Elapsed,actionShow,claimLaunchReport,isResend:true);
				if(isTaken || (ex.Status>=500 && !isEarlier && !claimLaunchReport.IsUnconfirmed)) {//looked into: it went, or this first try left nothing. What is refused, ResendClaim has settled itself
					ApiClaims.SettleResend(claimNum,isReplacement);
				}
				return isTaken;
			}
		}

		///<summary>A send's question. MAY-BE-WITH-PAYER: the one about claims that may be with the payer is answered with Yes when staff have just confirmed every claim it names; asked,
		///it says besides what happens to the others, and the claims staff do not send are kept in the report.</summary>
		private static string? Ask(ApiQuestion apiQuestion,Func<ApiQuestion,string?> funcAsk,ClaimLaunchReport? claimLaunchReport,int countClaims) {
			if(apiQuestion.Code!=ApiClaims.CodeMayBeWithPayer || claimLaunchReport==null) {
				return funcAsk(apiQuestion);
			}
			if(apiQuestion.ClaimNums.Count>0 && apiQuestion.ClaimNums.Count<ApiQuestion.ClaimNumsMax
				&& apiQuestion.ClaimNums.All(x => claimLaunchReport.ListClaimNumsConfirmed.Contains(x)) && apiQuestion.Choices.Any(x => x.value==ApiClaims.ChoiceYes))
			{
				return ApiClaims.ChoiceYes;
			}
			if(claimLaunchReport.IsNobodyAsked) {
				claimLaunchReport.ListClaimNumsNotConfirmed.AddRange(apiQuestion.ClaimNums);
				claimLaunchReport.IsSentBefore=true;
				return null;
			}
			bool isOthers=claimLaunchReport.TextOthers!="" && apiQuestion.ClaimNums.Count>0 && apiQuestion.ClaimNums.Count<countClaims;
			string? answer=funcAsk(isOthers ? new ApiQuestion(apiQuestion.Code,apiQuestion.Text+"\r\n\r\n"+claimLaunchReport.TextOthers,apiQuestion.Choices,apiQuestion.ClaimNums) : apiQuestion);
			if(answer!=ApiClaims.ChoiceYes) {
				claimLaunchReport.ListClaimNumsNotConfirmed.AddRange(apiQuestion.ClaimNums);
			}
			return answer;
		}

		#region A send whose answer is missing
		///<summary>Tests only: the claims with a sent transaction of the last seconds, instead of the database (Etranss.GetClaimNumsSentWithin).</summary>
		public static Func<List<long>,int,List<long>>? FuncReadSentWithinOverride { get; set; }
		///<summary>Tests only: reads a claim's newest delivery instead of asking the API of this computer.</summary>
		public static Func<long,ClearinghouseDelivery?>? FuncReadDeliveryOverride { get; set; }
		///<summary>How far this computer's clock and the API server's may be apart.</summary>
		private static readonly TimeSpan _timeSpanClocks=TimeSpan.FromMinutes(5);

		///<summary>Whether a failed send may have been done all the same: it went out and no answer came, the API failed while it worked (it hands the
		///batch over before it marks the claims), or its answer cannot be read. A refusal, and a call that never went out, are not.</summary>
		private static bool MayHaveBeenTaken(ApiException apiException) {
			if(apiException.OperationId!=ApiOperations.SendClaims.OperationId && apiException.OperationId!=ApiOperations.ResendClaim.OperationId) {
				return false;//getClaim before a Resend, the session: the send itself was not made
			}
			return apiException is ApiUnavailableException apiUnavailableException ? apiUnavailableException.MayHaveReachedApi
				: apiException.Status>=500 || (apiException.Status>=200 && apiException.Status<300) || apiException.IsSaveInDoubt;
		}

		///<summary>After a failed send of the claims, timeSpan ago: true when they went all the same (the send is all or nothing). A refusal is shown and
		///false. When it cannot be known, that is shown, and claimLaunchReport says so.</summary>
		private static bool IsTakenAnyway(ApiException apiException,List<long> listClaimNums,TimeSpan timeSpan,Action<string> actionShow,
			ClaimLaunchReport? claimLaunchReport,bool isResend=false)
		{
			if(!MayHaveBeenTaken(apiException)) {
				if(claimLaunchReport!=null && apiException.Status==409 && apiException.Code==ApiClaims.CodeMayBeWithPayer) {
					claimLaunchReport.IsSentBefore=true;
				}
				actionShow(GetRefusalText(apiException)+NoteNotWaiting(apiException,listClaimNums,claimLaunchReport));
				return false;
			}
			int seconds=(int)Math.Ceiling(timeSpan.TotalSeconds)+1;
			List<long> listClaimNumsSent=FuncReadSentWithinOverride!=null ? FuncReadSentWithinOverride(listClaimNums,seconds)
				: Etranss.GetClaimNumsSentWithin(listClaimNums,seconds);
			if(listClaimNumsSent.Count>0) {
				ApiLog.Write("CLAIMS-MOVE: the send was done: its transaction is there.");
				return true;
			}
			bool isDeliveryRead=true;
			try {
				ClearinghouseDelivery? clearinghouseDelivery=FuncReadDeliveryOverride!=null ? FuncReadDeliveryOverride(listClaimNums[0])
					: OpenPmsApiClaimsToSend.CreateClient().GetNewestDelivery(listClaimNums[0]);
				if(clearinghouseDelivery!=null && clearinghouseDelivery.State!=OpenPmsApiClaimDelivery.StateCancelled
					&& clearinghouseDelivery.DateTimeCreated>=DateTimeOffset.UtcNow-timeSpan-_timeSpanClocks)
				{
					ApiLog.Write("CLAIMS-MOVE: the send was taken: delivery "+clearinghouseDelivery.DeliveryNum.ToString(CultureInfo.InvariantCulture)+" is there.");
					actionShow(Lans.g("Eclaims","The OpenPMS API has the claims and is sending them, although its answer did not come. Do not send them again."));
					return true;
				}
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("CLAIMS-MOVE: the delivery after a lost answer was not read: "+ex.GetType().Name);
				isDeliveryRead=false;
			}
			if(apiException.Status>=500 && apiException.Status!=502 && apiException.Status!=504 && isDeliveryRead) {
				actionShow(GetRefusalText(apiException));//The API itself answered, so it is not still at work, and nothing went.
				return false;
			}
			if(claimLaunchReport!=null) {
				claimLaunchReport.IsUnconfirmed=true;
			}
			if(isResend) {//it was Sent before, so Claim Status tells nothing
				actionShow(Lans.g("Eclaims","It is not known whether this claim was sent.")+"\r\n"+ClaimsAreaRouted.GetUserText(apiException)+"\r\n\r\n"
					+Lans.g("Eclaims","It may have been sent again. Look at the claim's history before you press Resend."));
				return false;
			}
			actionShow((listClaimNums.Count==1 ? Lans.g("Eclaims","It is not known whether this claim was sent.")
				: Lans.g("Eclaims","It is not known whether these claims were sent."))+"\r\n"+ClaimsAreaRouted.GetUserText(apiException)+"\r\n\r\n"
				+Lans.g("Eclaims","Do not send again yet. Wait a few minutes, then look at Claim Status: it is Sent when the OpenPMS API took the claim.")+"\r\n"
				+Lans.g("Eclaims","If it is still Waiting to Send then, send it again."));
			return false;
		}
		#endregion A send whose answer is missing

		///<summary>Tests only: reads a claim and its rows instead of the database (Claims.GetClaim, ClaimProcs.RefreshForClaims).</summary>
		public static Func<long,(Claim? claim,List<ClaimProc> listClaimProcs)>? FuncReadClaimWithProcsOverride { get; set; }

		///<summary>Claims.ReceiveAsNoPaymentIfNeeded with the claims area served (G15): the API's send or print already received the claim as the
		///program would; true when the claim is received as that receive leaves it (received today, not a preauthorization, nothing paid, every row
		///but a capitation or overpayment row received), so the callers refresh what they show as after the program's receive. The question the
		///program asks afterwards was the API's (ClaimL.PromptForPrimaryOrSecondaryClaim writes nothing then).</summary>
		public static bool IsReceivedAsNoPayment(long claimNum,DateTime dateToday) {
			(Claim? claim,List<ClaimProc> listClaimProcs)=FuncReadClaimWithProcsOverride!=null ? FuncReadClaimWithProcsOverride(claimNum)
				: (Claims.GetClaim(claimNum),ClaimProcs.RefreshForClaims(new List<long> { claimNum }));
			if(claim==null || claim.ClaimType=="PreAuth" || claim.ClaimStatus!="R" || claim.DateReceived.Date!=dateToday.Date || claim.InsPayAmt!=0) {
				return false;
			}
			return listClaimProcs.All(x => x.InsPayAmt==0
				&& (x.Status==ClaimProcStatus.CapClaim || x.IsOverpay || (x.Status==ClaimProcStatus.Received && x.DateCP.Date==dateToday.Date)));
		}

		///<summary>A refusal of a send in staff's words: the API's message, and each claim's reason the problem's field errors give.</summary>
		public static string GetRefusalText(ApiException apiException) {
			string text=ClaimsAreaRouted.GetUserTextFieldErrorsApart(apiException);//FB-4h: each reason once, in the claim's own words below
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				if(!string.IsNullOrWhiteSpace(apiFieldError.Message)) {
					text+="\r\n"+apiFieldError.Message;
				}
			}
			return text;
		}

		///<summary>Send Claims' validation: validateClaims' findings put on the queue items as the program's own checks put theirs: the missing data and
		///warnings in the program's words, valid when the API can send the claim. A claim held only for its procedures' attachments says so.</summary>
		public static void ApplyValidations(List<ClaimSendQueueItem> listClaimSendQueueItems,List<ClaimValidation> listClaimValidations) {
			for(int i=0;i<listClaimSendQueueItems.Count;i++) {
				ClaimValidation? claimValidation=listClaimValidations.FirstOrDefault(x => x.ClaimNum==listClaimSendQueueItems[i].ClaimNum);
				if(claimValidation==null) {
					continue;
				}
				string missingData=string.Join(", ",claimValidation.MissingData.Where(x => !string.IsNullOrWhiteSpace(x)));
				int countAttachmentsIncomplete=claimValidation.AttachmentsIncompleteProcNums?.Count??0;
				if(!claimValidation.CanSend && missingData=="" && countAttachmentsIncomplete>0) {
					missingData=Lans.g("FormClaimsSend","Attachments not completed by the provider")+": "
						+countAttachmentsIncomplete.ToString(CultureInfo.CurrentCulture)+" "+Lans.g("FormClaimsSend","procedures");
				}
				if(!claimValidation.CanSend && missingData=="") {
					missingData=Lans.g("FormClaimsSend","The OpenPMS API cannot send this claim.");
				}
				listClaimSendQueueItems[i].MissingData=missingData;
				listClaimSendQueueItems[i].Warnings=string.Join(", ",claimValidation.Warnings.Where(x => !string.IsNullOrWhiteSpace(x)));
				listClaimSendQueueItems[i].IsValid=claimValidation.CanSend;
				listClaimSendQueueItems[i].ListFindings=GetFindings(claimValidation);
			}
		}

		///<summary>What was found, each with its kind. An API that does not say the kinds yet: every text is of the kind Other.</summary>
		private static List<ClaimFinding> GetFindings(ClaimValidation claimValidation) {
			return claimValidation.Findings??claimValidation.MissingData.Select(x => new ClaimFinding { Kind=KindOther,Text=x })
				.Concat(claimValidation.Warnings.Select(x => new ClaimFinding { Kind=KindOther,IsWarning=true,Text=x })).ToList();
		}

		///<summary>ClaimFinding.Kind: a provider's term ended before the claim's date of service.</summary>
		private const string KIND_TERM_DATE="TermDate";
		///<summary>ClaimFinding.Kind: a rule of the connection that the claim goes through (EDS's), beside those of its format.</summary>
		public const string KindConnection="Connection";
		///<summary>ClaimFinding.Kind: anything else, and every kind that this program does not know.</summary>
		public const string KindOther="Other";
		///<summary>What validateClaims says of a provider's term date. Only Insurance Claims holds a claim for it: a claim that is sent again may have a provider who has left since.</summary>
		private static readonly string[] _arrayTextsTermDate=new[] { "Billing Provider invalid Term Date","Treating Provider invalid Term Date","Ordering Provider Override invalid Term Date" };
		///<summary>Nothing of such a claim can be saved (ClaimSendQueueItem.ErrorsPreventingSave).</summary>
		private const string TEXT_PLAN_GONE="Claim insurance plan record missing.  Please recreate claim.";
		public const string TextNotChecked="The claim could not be checked.";

		///<summary>Eclaims.GetMissingData for one claim, in every window but Insurance Claims' list: validateClaims' findings, without those that only that list holds a claim for (a provider's term
		///date, a procedure's attachments that its provider has not completed; the API looks at both again when the claim is sent).
		///False: the program checks the claim itself (ApiClaims.IsCheckingTheClaims).</summary>
		public static bool CheckOne(ClaimSendQueueItem claimSendQueueItem) {
			if(claimSendQueueItem.ClaimValidationOfRow!=null) {//CLICKS: it came with the save
				ClaimValidation claimValidation=claimSendQueueItem.ClaimValidationOfRow;
				claimSendQueueItem.ClaimValidationOfRow=null;
				TakeOver(claimSendQueueItem,claimValidation);
				return true;
			}
			return Check(new List<ClaimSendQueueItem> { claimSendQueueItem });
		}

		///<summary>CheckOne for claims that are checked together, in one question.</summary>
		public static bool CheckAll(List<ClaimSendQueueItem> listClaimSendQueueItems) {
			return listClaimSendQueueItems.Count>0 && Check(listClaimSendQueueItems);
		}

		private static bool Check(List<ClaimSendQueueItem> listClaimSendQueueItems) {
			List<ClaimValidation> listClaimValidations;
			try {
				if(!ApiClaims.IsCheckingTheClaims()) {
					return false;
				}
				listClaimValidations=ApiClaims.ValidateClaims(listClaimSendQueueItems.Select(x => x.ClaimNum).ToList());
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: validateClaims for claim "+string.Join(", ",listClaimSendQueueItems.Select(x => x.ClaimNum.ToString(CultureInfo.InvariantCulture)))+" refused: "+ex.ToLogLine());
				foreach(ClaimSendQueueItem claimSendQueueItem in listClaimSendQueueItems) {
					SetNotChecked(claimSendQueueItem,Lans.g("Eclaims",TextNotChecked)+" "+ClaimsAreaRouted.GetUserText(ex));
				}
				return true;
			}
			foreach(ClaimSendQueueItem claimSendQueueItem in listClaimSendQueueItems) {
				TakeOver(claimSendQueueItem,listClaimValidations.Find(x => x.ClaimNum==claimSendQueueItem.ClaimNum));
			}
			return true;
		}

		private static void SetNotChecked(ClaimSendQueueItem claimSendQueueItem,string text) {
			claimSendQueueItem.MissingData=text;
			claimSendQueueItem.ListFindings=new List<ClaimFinding> { new ClaimFinding { Kind=KindOther,Text=text } };
		}

		private static void TakeOver(ClaimSendQueueItem claimSendQueueItem,ClaimValidation? claimValidation) {
			if(claimValidation==null) {
				SetNotChecked(claimSendQueueItem,Lans.g("Eclaims",TextNotChecked));
				return;
			}
			claimSendQueueItem.ListFindings=GetFindings(claimValidation).FindAll(x => x.Kind!=KIND_TERM_DATE && (x.IsWarning || !_arrayTextsTermDate.Contains(x.Text)));
			claimSendQueueItem.MissingData=string.Join(", ",claimValidation.MissingData.Where(x => !string.IsNullOrWhiteSpace(x) && !_arrayTextsTermDate.Contains(x)));
			claimSendQueueItem.Warnings=string.Join(", ",claimValidation.Warnings.Where(x => !string.IsNullOrWhiteSpace(x)));
			claimSendQueueItem.ErrorsPreventingSave=claimValidation.MissingData.Contains(TEXT_PLAN_GONE) ? TEXT_PLAN_GONE : "";
		}

		///<summary>Claims to Send's retry: retryClaim sends the failed parts again and marks the claim sent as the send marks it, with its security log.
		///False with the API's words when it did not take it.</summary>
		public static bool Retry(long claimNum,string? channel,out string message,string? idempotencyKey=null,long deliveryNum=0) {
			message="";
			try {
				//CLAIMS-MOVE-13 (S15, F26): the delivery the window showed (DeliveryNum); the API logs the program's two texts by channel.
				ApiClaims.RetryClaim(claimNum,channel,idempotencyKey,deliveryNum);
				ApiLog.Write("CLAIMS-MOVE: claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" retried ("+(channel??"its channel")+").");
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: retryClaim for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				message=ClaimsAreaRouted.GetUserText(ex);
				return false;
			}
		}
	}
}

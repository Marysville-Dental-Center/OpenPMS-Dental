// READS-L1 (docs/specs/api-quickbooks-online.md): QuickBooks Online through the OpenPMS API, which makes every call to Intuit: connecting a company, its accounts and classes, and sending a
// deposit. This computer opens Intuit's page and hands on what came back; it gets no token and no client secret. While the server's switch for it is off (409 not_by_server) the program asks
// Intuit itself, as without the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.Qbo;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class QuickBooksOnlineCalls {
		private const string LAN="QuickBooksOnline";
		public const string CodeNotByServer="not_by_server";
		public const string CodeNotConnected="quickbooks_not_connected";
		public const string CodeReconnectNeeded="quickbooks_reconnect_needed";
		public const string CodeSendInProgress="send_in_progress";
		public const string CodeSendInDoubt="quickbooks_send_in_doubt";
		public const string CodeUnreachable="link_unreachable";
		public const string CodeBusy="quickbooks_busy";
		public const string ReasonDifferentCompany="different_company";
		public const string ReasonAlreadySent="already_sent";
		public const string ReasonSendInDoubt="send_in_doubt";
		public const string StateConnected="Connected";
		public const string StateNeedsReconnect="NeedsReconnect";

		public static IReadOnlyList<ApiOperation> Operations { get; }=new[] { ApiOperations.GetQuickBooksOnline,ApiOperations.StartQuickBooksOnlineSignIn,ApiOperations.CompleteQuickBooksOnlineSignIn,
			ApiOperations.CancelQuickBooksOnlineSignIn,ApiOperations.DisconnectQuickBooksOnline,ApiOperations.GetQuickBooksOnlineLists,ApiOperations.GetDepositQuickBooksOnlineSend,
			ApiOperations.SendDepositToQuickBooksOnline,ApiOperations.ResolveDepositQuickBooksOnlineSend };

		///<summary>Whether the server is asked first. Sends nothing.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.ReferenceData) && LedgerCalls.IsOn();
		}

		#region The connection
		///<summary>The state of the connection; null when the server doesn't make these calls, so that the program asks Intuit itself. Throws ApiException.</summary>
		public static QuickBooksOnlineConnection? GetConnection() {
			try {
				return LedgerCalls.Read<QuickBooksOnlineConnection>(ApiOperations.GetQuickBooksOnline).Value!;
			}
			catch(ApiException ex) when(ex.Code==CodeNotByServer) {
				return null;
			}
		}

		///<summary>The accounts and classes of the connected company, asked of Intuit each time. Throws ApiException.</summary>
		public static QuickBooksOnlineLists GetLists() {
			return LedgerCalls.GetSession().Send<QuickBooksOnlineLists>(new ApiCall(ApiOperations.GetQuickBooksOnlineLists) { Timeout=QuickBooksOnlineSends.Timeout }).Value!;
		}

		///<summary>Begins connecting, with the settings that are saved. Throws ApiException, also when the page to open is not Intuit's.</summary>
		public static QboAuthRequest StartSignIn(QboEnvironment environment,string clientId) {
			QuickBooksOnlineSignIn quickBooksOnlineSignIn=LedgerCalls.Save<QuickBooksOnlineSignIn>(new object(),ApiOperations.StartQuickBooksOnlineSignIn,null).Value!;
			bool isIntuit=Uri.TryCreate(quickBooksOnlineSignIn.AuthorizeUrl,UriKind.Absolute,out Uri? uri) && uri!.Scheme==Uri.UriSchemeHttps
				&& string.Equals(uri.Host,QboOAuth.AuthorizeEndpoint.Host,StringComparison.OrdinalIgnoreCase);
			if(!isIntuit || quickBooksOnlineSignIn.State=="" || !Uri.TryCreate(quickBooksOnlineSignIn.RedirectUri,UriKind.Absolute,out Uri? _)) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.StartQuickBooksOnlineSignIn.OperationId,"the page to open");
			}
			return QboAuthRequest.FromServer(quickBooksOnlineSignIn.AuthorizeUrl,quickBooksOnlineSignIn.State,quickBooksOnlineSignIn.RedirectUri,quickBooksOnlineSignIn.RelayPort??0,environment,clientId);
		}

		///<summary>Finishes connecting with what the browser brought back, which was checked against the request (QboAuthorizationResult.Validate). isOtherCompany: the user has said that another company
		///is to be connected. Null when that is still to be asked: otherCompany is its name then, and the same call goes again, or CancelSignIn. Throws ApiException.</summary>
		public static QuickBooksOnlineConnection? CompleteSignIn(QboAuthRequest qboAuthRequest,QboAuthorizationResult qboAuthorizationResult,bool isOtherCompany,out string otherCompany) {
			otherCompany="";
			JsonObject body=new JsonObject { ["State"]=qboAuthRequest.State,["Code"]=qboAuthorizationResult.Code,["RealmID"]=qboAuthorizationResult.RealmId };
			if(isOtherCompany) {
				body["Confirm"]=new JsonArray(ReasonDifferentCompany);
			}
			try {
				return LedgerCalls.Save<QuickBooksOnlineConnection>(qboAuthRequest,ApiOperations.CompleteQuickBooksOnlineSignIn,body,timeout:QuickBooksOnlineSends.Timeout).Value!;
			}
			catch(ApiException ex) when(ex.Code==SetupListCalls.CodeConfirmRequired && ex.ConfirmReason==ReasonDifferentCompany && !isOtherCompany) {
				otherCompany=ex.CompanyName;
				return null;
			}
		}

		///<summary>Gives up a sign-in that is not finished. A failure is only logged: it ends by itself.</summary>
		public static void CancelSignIn(QboAuthRequest qboAuthRequest) {
			try {
				LedgerCalls.Save<ApiEmpty>(new object(),ApiOperations.CancelQuickBooksOnlineSignIn,new JsonObject { ["State"]=qboAuthRequest.State });
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-L1: the sign-in at QuickBooks Online was not given back; it ends by itself: "+ex.ToLogLine());
			}
		}

		///<summary>False when Intuit did not confirm it: the connection is removed here all the same. Throws ApiException.</summary>
		public static bool Disconnect() {
			return LedgerCalls.Save<QuickBooksOnlineDisconnected>(new object(),ApiOperations.DisconnectQuickBooksOnline,null,timeout:QuickBooksOnlineSends.Timeout).Value!.IsRevoked;
		}

		public static List<QuickBooksOnlineAccount> ToAccounts(IEnumerable<QuickBooksOnlineItem> items) {
			return items.Select(x => new QuickBooksOnlineAccount(x.Name,x.ID)).ToList();
		}

		public static List<QuickBooksOnlineClassRef> ToClassRefs(IEnumerable<QuickBooksOnlineItem> items) {
			return items.Select(x => new QuickBooksOnlineClassRef(x.Name,x.ID)).ToList();
		}
		#endregion The connection

		#region Words
		///<summary>A refusal in words for staff; "" for one that the user stopped.</summary>
		public static string GetText(ApiException apiException) {
			switch(apiException.Code) {
				case CodeNotConnected:
					return G(QboAuthException.MessageNotConnected);
				case CodeReconnectNeeded:
					return G(QboAuthException.MessageReconnect);
				case "credentials_refused":
				case "not_configured":
					return G(QboAuthException.MessageInvalidClient);
				case CodeUnreachable:
					return G(QboApiException.MessageUnreachable);
				case CodeBusy:
					return G(QboApiException.MessageThrottled);
				case "sign_in_refused":
					return G("QuickBooks Online did not approve the connection. Click Connect again.");
				case "sign_in_not_pending":
				case "settings_changed":
					return G("This connection attempt has ended. Click Connect again.");
				case "redirect_not_allowed":
					return G(QboRedirectRules.MessageProductionHttps);
				case "account_not_offered":
					return G("The account or class chosen is no longer offered for deposits. Look in Accounting > Setup > QuickBooks Online.");
				case "amount_not_positive":
					return G("Only deposits greater than zero can be sent to QuickBooks Online.");
				case "not_the_deposit_software":
					return G("QuickBooks Online is no longer the Deposit Software. Close this window and open the deposit again.");
				case CodeSendInProgress:
					return G("Open PMS is still sending this deposit to QuickBooks Online. Don't enter it there by hand.");
				case CodeSendInDoubt:
					return G("It isn't known whether QuickBooks Online has this deposit.");
			}
			return LedgerCalls.GetUserText(apiException);
		}

		internal static string G(string text) {
			return Lans.g(LAN,text);
		}
		#endregion Words
	}

	public enum QuickBooksOnlineOutcome {
		///<summary>QuickBooks Online has it.</summary>
		Sent,
		///<summary>It does not have it: Intuit said no, or nothing was sent.</summary>
		NotSent,
		///<summary>The server is still at it.</summary>
		Sending,
		///<summary>A person looks (QuickBooksOnlineQuestion).</summary>
		InDoubt,
		///<summary>The server gave no answer: the same request sent again finds out.</summary>
		NoAnswer,
		///<summary>The server knows it as sent: the user is asked, and with IsAgain it goes again.</summary>
		AskAgain,
		///<summary>The server doesn't make these calls: the program sends it itself.</summary>
		NotByServer,
	}

	///<summary>One deposit to send, kept by the window until its outcome is known: the same one sent again is the same request, so there are never two.</summary>
	public sealed class QuickBooksOnlineDeposit {
		public string DepositAccountID { get; set; }="";
		public string IncomeAccountID { get; set; }="";
		///<summary>"" for none.</summary>
		public string ClassID { get; set; }="";
		public DateTime DateDeposit { get; set; }
		public string Memo { get; set; }="";
		///<summary>The user has said that it is to be sent again.</summary>
		public bool IsAgain { get; set; }
		public QuickBooksOnlineOutcome Outcome { get; private set; }
		///<summary>What staff read; "" for nothing to say.</summary>
		public string Message { get; private set; }="";
		///<summary>Intuit left the class out.</summary>
		public bool IsClassMissing { get; private set; }

		///<summary>Sends the deposit as it is stored (depositOld), with this date and memo, and sets the outcome. It shows nothing, so it is for a thread beside the window's.</summary>
		public void Send(Deposit depositOld) {
			IsClassMissing=false;
			JsonObject body=new JsonObject { ["DepositAccountID"]=DepositAccountID,["IncomeAccountID"]=IncomeAccountID,["DateDeposit"]=PaymentSaves.ToDate(DateDeposit),
				["Memo"]=VendorDirect.CardNote.WithoutCardNumbers(Memo,null) };
			if(ClassID!="") {
				body["ClassID"]=ClassID;
			}
			if(IsAgain) {
				body["Confirm"]=new JsonArray(QuickBooksOnlineCalls.ReasonAlreadySent);
			}
			try {
				Set(LedgerCalls.Save<DepositQuickBooksOnlineSend>(this,ApiOperations.SendDepositToQuickBooksOnline,body,null,LedgerCalls.Path("DepositNum",depositOld.DepositNum),
					() => DepositSaves.GetETag(ApiOperations.SendDepositToQuickBooksOnline,depositOld),what:DepositSaves.What,timeout:QuickBooksOnlineSends.Timeout).Value!);
			}
			catch(ApiException ex) {
				Set(ex);
			}
		}

		private void Set(ApiException apiException) {
			switch(apiException.Code) {
				case QuickBooksOnlineCalls.CodeNotByServer:
					Set(QuickBooksOnlineOutcome.NotByServer,"");
					return;
				case QuickBooksOnlineCalls.CodeSendInProgress:
					Set(QuickBooksOnlineOutcome.Sending,QuickBooksOnlineCalls.GetText(apiException));
					return;
				case QuickBooksOnlineCalls.CodeSendInDoubt:
					Set(QuickBooksOnlineOutcome.InDoubt,QuickBooksOnlineCalls.GetText(apiException));
					return;
				case QuickBooksOnlineCalls.CodeUnreachable://nothing was sent, though the status is one of the server's
				case QuickBooksOnlineCalls.CodeBusy:
					Set(QuickBooksOnlineOutcome.NotSent,QuickBooksOnlineCalls.GetText(apiException));
					return;
				case SetupListCalls.CodeConfirmRequired when apiException.ConfirmReason==QuickBooksOnlineCalls.ReasonAlreadySent && !IsAgain:
					Set(QuickBooksOnlineOutcome.AskAgain,"");
					return;
			}
			if(apiException.IsMaybeDone) {
				Set(QuickBooksOnlineOutcome.NoAnswer,apiException.Message+"\r\n\r\n"+QuickBooksOnlineCalls.G("It isn't known whether QuickBooks Online has this deposit. Don't enter it there by hand. "
					+"Press the same button again: it is never sent twice."));
				return;
			}
			Set(QuickBooksOnlineOutcome.NotSent,QuickBooksOnlineCalls.GetText(apiException));
		}

		private void Set(DepositQuickBooksOnlineSend depositQuickBooksOnlineSend) {
			IsClassMissing=depositQuickBooksOnlineSend.IsClassMissing;
			QuickBooksOnlineOutcome quickBooksOnlineOutcome=QuickBooksOnlineSends.GetOutcome(depositQuickBooksOnlineSend.State);
			Set(quickBooksOnlineOutcome,quickBooksOnlineOutcome==QuickBooksOnlineOutcome.NotSent ? depositQuickBooksOnlineSend.Message??"" : QuickBooksOnlineSends.GetText(quickBooksOnlineOutcome));
		}

		private void Set(QuickBooksOnlineOutcome quickBooksOnlineOutcome,string message) {
			Outcome=quickBooksOnlineOutcome;
			Message=message;
		}
	}

	public static class QuickBooksOnlineSends {
		///<summary>The server tries for a minute before it says that it is still sending.</summary>
		internal static readonly TimeSpan Timeout=TimeSpan.FromSeconds(90);

		///<summary>What a state means; one that is not known is treated as in doubt, never as not sent.</summary>
		public static QuickBooksOnlineOutcome GetOutcome(string state) {
			switch(state) {
				case "Sent":
					return QuickBooksOnlineOutcome.Sent;
				case "Refused":
					return QuickBooksOnlineOutcome.NotSent;
				case "Sending":
					return QuickBooksOnlineOutcome.Sending;
				default:
					return QuickBooksOnlineOutcome.InDoubt;
			}
		}

		internal static string GetText(QuickBooksOnlineOutcome quickBooksOnlineOutcome) {
			switch(quickBooksOnlineOutcome) {
				case QuickBooksOnlineOutcome.Sending:
					return QuickBooksOnlineCalls.G("Open PMS is still sending this deposit to QuickBooks Online. Don't enter it there by hand.");
				case QuickBooksOnlineOutcome.InDoubt:
					return QuickBooksOnlineCalls.G("It isn't known whether QuickBooks Online has this deposit.");
				default:
					return "";
			}
		}

		///<summary>What became of the deposit's last send; null when the server sent none, or doesn't make these calls. isLooking: the deposits of that day and amount in QuickBooks Online, too. Throws ApiException.</summary>
		public static DepositQuickBooksOnlineSend? Get(long depositNum,bool isLooking=false) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetDepositQuickBooksOnlineSend) { PathValues=LedgerCalls.Path("DepositNum",depositNum) };
			if(isLooking) {
				apiCall.Query=new[] { new KeyValuePair<string,string>("Look","true") };
				apiCall.Timeout=Timeout;
			}
			try {
				return LedgerCalls.GetSession().Send<DepositQuickBooksOnlineSend>(apiCall).Value!;
			}
			catch(ApiException ex) when(ex.Status==404 || ex.Code==QuickBooksOnlineCalls.CodeNotByServer) {
				return null;
			}
		}
	}

	///<summary>"Does QuickBooks Online have this deposit?" A person looks there and says; the server then marks the deposit, or lets it be sent again.</summary>
	public sealed class QuickBooksOnlineQuestion:LedgerQuestion {
		private readonly long _depositNum;
		private readonly DateTime _dateDeposit;
		private readonly double _amount;
		private readonly DepositQuickBooksOnlineSend _depositQuickBooksOnlineSend;
		private readonly bool _isLookedUp;
		///<summary>What was answered; null until then.</summary>
		public bool? IsThere { get; private set; }

		///<summary>depositQuickBooksOnlineSend: with Found, when QuickBooks Online could be asked.</summary>
		public QuickBooksOnlineQuestion(Deposit deposit,DepositQuickBooksOnlineSend depositQuickBooksOnlineSend) {
			_depositNum=deposit.DepositNum;
			_dateDeposit=deposit.DateDeposit;
			_amount=deposit.Amount;
			_depositQuickBooksOnlineSend=depositQuickBooksOnlineSend;
			_isLookedUp=depositQuickBooksOnlineSend.Found!=null;
		}

		///<summary>Reads the send, with what QuickBooks Online has of that day and amount, or without when it can't be asked. Null when it is no longer in doubt. Throws ApiException.</summary>
		public static QuickBooksOnlineQuestion? Read(Deposit deposit) {
			DepositQuickBooksOnlineSend? depositQuickBooksOnlineSend=QuickBooksOnlineSends.Get(deposit.DepositNum);
			if(depositQuickBooksOnlineSend==null || QuickBooksOnlineSends.GetOutcome(depositQuickBooksOnlineSend.State)!=QuickBooksOnlineOutcome.InDoubt) {
				return null;
			}
			try {
				depositQuickBooksOnlineSend=QuickBooksOnlineSends.Get(deposit.DepositNum,isLooking:true)??depositQuickBooksOnlineSend;
			}
			catch(ApiException ex) {//the person looks in QuickBooks Online without it
				ApiLog.Write("READS-L1: QuickBooks Online could not be asked for the deposits like "+deposit.DepositNum+": "+ex.ToLogLine());
			}
			return new QuickBooksOnlineQuestion(deposit,depositQuickBooksOnlineSend);
		}

		private static string G(string text) {
			return QuickBooksOnlineCalls.G(text);
		}

		public override string GetTitle() {
			return G("Deposit in QuickBooks Online");
		}

		public override string GetQuestion() {
			return G("Does QuickBooks Online have this deposit?");
		}

		public override List<(string label,string text)> GetFacts() {
			List<(string label,string text)> listFacts=new List<(string label,string text)> {
				(G("Deposit"),_dateDeposit.ToShortDateString()+", "+_amount.ToStringNetFx("c")),
				(G("Sent"),ToText(_depositQuickBooksOnlineSend.StartedAt)+". "+G("No clear answer came.")),
			};
			if(!_isLookedUp) {
				listFacts.Add((G("Found there"),G("QuickBooks Online could not be asked. Look there yourself.")));
				return listFacts;
			}
			List<DepositQuickBooksOnlineSendFoundItem> listFound=_depositQuickBooksOnlineSend.Found!;
			if(listFound.Count==0) {
				listFacts.Add((G("Found there"),G("No deposit of this day and amount.")));
				return listFacts;
			}
			for(int i=0;i<listFound.Count;i++) {
				listFacts.Add((i==0 ? G("Found there") : "",Describe(listFound[i])));
			}
			return listFacts;
		}

		private static string Describe(DepositQuickBooksOnlineSendFoundItem found) {
			List<string> listParts=new List<string> { found.CreatedAt==null ? "" : G("Made")+" "+ToText(found.CreatedAt.Value),found.AccountName??"",found.Memo??"" };
			return string.Join(", ",listParts.Where(x => x!=""))+(found.IsSinceSend ? "" : " ("+G("made before this one was sent: another deposit")+")");
		}

		private static string ToText(DateTimeOffset dateTimeOffset) {
			return PracticeClock.FromApi(dateTimeOffset).ToString("g",CultureInfo.CurrentCulture);
		}

		public override CardSettleAnswer GetAnswer1() {
			return new CardSettleAnswer(G("It is there."),G("The deposit is marked as sent."));
		}

		public override CardSettleAnswer? GetAnswer2() {
			return new CardSettleAnswer(G("It isn't there."),G("It can be sent again."));
		}

		public override bool IsWindowFitted => true;

		public override string GetNotSure() {
			return G("Not sure yet? Close this window: nothing changes. Somebody may have entered a similar one by hand.");
		}

		///<summary>The number of the one that was found, when it can only be that one.</summary>
		private string? GetFoundID() {
			List<DepositQuickBooksOnlineSendFoundItem> listFound=(_depositQuickBooksOnlineSend.Found??new List<DepositQuickBooksOnlineSendFoundItem>()).Where(x => x.IsSinceSend).ToList();
			return listFound.Count==1 ? listFound[0].ID : null;
		}

		public override void SendAnswer1(string transactionID,decimal? amount,long payNum,Func<ApiQuestion,string?>? funcAsk) {
			Resolve(true,GetFoundID());
		}

		public override void SendAnswer2() {
			Resolve(false,null);
		}

		private void Resolve(bool isThere,string? quickBooksID) {
			JsonObject body=new JsonObject { ["Outcome"]=isThere ? "Created" : "NotCreated" };
			if(quickBooksID!=null) {
				body["QuickBooksID"]=quickBooksID;
			}
			LedgerCalls.Save<DepositQuickBooksOnlineSend>(this,ApiOperations.ResolveDepositQuickBooksOnlineSend,body,null,LedgerCalls.Path("DepositNum",_depositNum));
			IsThere=isThere;
		}
	}
}

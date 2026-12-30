// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.2): a card transaction at the desk through the OpenPMS API, in three calls: Start checks everything that could refuse the payment, asks its questions
// and gives the reference; Send comes just before the card company is asked; Record brings its answer, and an approval is then the payment, with its splits, its accounting transaction and the
// saved card, written by the API. The program talks to the card company, as before. An approval is never lost: its result is kept on this computer until the API has it (CardResultsKept).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>CardTransactionKind of the specification.</summary>
	public static class CardKinds {
		public const string Sale="Sale";
		///<summary>Holds an amount: no money moves, and there is no payment until one is saved.</summary>
		public const string Authorize="Authorize";
		public const string Force="Force";
		public const string DebitSale="DebitSale";
		public const string Refund="Refund";
		public const string Void="Void";
		public const string SaveCard="SaveCard";
		///<summary>X-Charge's adjustment: the amount of a charge that a stored payment has, corrected on that payment.</summary>
		public const string Adjust="Adjust";
	}

	///<summary>What a card transaction is started with.</summary>
	public sealed class CardStart {
		public string Kind { get; }
		public CreditCardSource Source { get; }
		public long ClinicNum { get; }
		///<summary>Positive, for a refund and a void too; null for SaveCard, and where it is entered at the terminal or in PayConnect's form: it comes with the result.</summary>
		public decimal? Amount { get; }
		///<summary>0 for an insurer's card.</summary>
		public long PatNum { get; set; }
		public string TerminalID { get; set; }="";
		///<summary>The saved card that is charged, 0 for none.</summary>
		public long CreditCardNum { get; set; }
		///<summary>The payment as it would be saved; its splits are the ones an approval is written with. Null for a void, for a card that is only saved, and for an insurer's card.</summary>
		public PaymentToSave? Payment { get; set; }
		///<summary>What a void or a refund undoes: its card transaction, else the payment, 0 for none.</summary>
		public long OriginalTransactionNum { get; set; }
		public long OriginalPayNum { get; set; }
		///<summary>A void of a charge that is not here: the card company's number of it, as staff typed it; "" when they typed none.</summary>
		public string OriginalTransactionID { get; set; }="";
		///<summary>The window can leave it to the server to ask the card company (CardServerCalls). Said to the API only where it does that.</summary>
		public bool CanRun { get; set; }
		///<summary>With CanRun: the window waits for one at a terminal or on the card company's page (CardWait). Said to the API only where it runs these.</summary>
		public bool CanWait { get; set; }
		///<summary>With CanRun, for a sale or an authorization: "Save card" is ticked. The server saves the card, or what the answer says of a saved one, with the approval.</summary>
		public bool SaveCardChosen { get; set; }
		///<summary>With CanRun: the card company's number of what a void or refund undoes, which the server compares with its own; "" for none.</summary>
		public string NumberForServer { get; set; }="";
		///<summary>A void, asked over the company's web service, of what was charged at the terminal (Global Payments V1). When the company refuses it, staff can still void it there.</summary>
		public bool IsChargeOfTerminal { get; set; }
		///<summary>With CanRun: what staff typed for the note of a void or refund that has no Payment here.</summary>
		public string PayNote { get; set; }="";
		///<summary>A refund of work not performed: the adjustments that take it off, written with the approval. Their notes come again with the result (CardOutcome.AdjustmentNotes).</summary>
		public List<Adjustment> ListAdjustments { get; set; }=new List<Adjustment>();
		///<summary>The questions about those adjustments that were answered with Yes.</summary>
		public List<string> ListAnsweredAdjustments { get; set; }=new List<string>();
		///<summary>For a company that makes the order's number itself (PayConnect's payment form): asks it for one, once the transaction may be started; null for every other, which gets our Reference.
		///It throws when the company can't be asked: nothing was sent then.</summary>
		public Func<string>? FuncGetProcessorReference { get; set; }
		///<summary>The card company's numbers of what a void or a refund undoes, as the window knows them: what it asked the company with. Some companies answer with that number again; it is not the
		///void's own.</summary>
		public List<string> ListNumbersOriginal { get; }=new List<string>();
		///<summary>An insurer's card: who pays, and the day of the insurance payment.</summary>
		public string ClaimPaymentCarrier { get; set; }="";
		public DateTime PayDate { get; set; }

		public CardStart(string kind,CreditCardSource creditCardSource,long clinicNum,decimal? amount) {
			Kind=kind;
			Source=creditCardSource;
			ClinicNum=clinicNum;
			Amount=amount;
		}
	}

	///<summary>The answer of the card company.</summary>
	public sealed class CardOutcome {
		public const string Approved="Approved";
		public const string Declined="Declined";
		///<summary>The card company was not asked.</summary>
		public const string NotSent="NotSent";
		///<summary>It was asked, and nobody knows what became of it.</summary>
		public const string Unknown="Unknown";

		public string Result { get; }
		///<summary>The card company's number, for an approval.</summary>
		public string TransactionID { get; set; }="";
		///<summary>What was approved.</summary>
		public decimal? Amount { get; set; }
		public decimal MerchantFee { get; set; }
		///<summary>The payment's note with what staff typed.</summary>
		public string PayNote { get; set; }="";
		public string Receipt { get; set; }="";
		///<summary>What the card run has written into the note, for the numbers that stay in it (CardNote.WithoutCardNumbers); neither sent nor kept.</summary>
		public string ProcessorNote { get; set; }="";
		///<summary>The notes of the adjustments a refund was started with, in their order: the API does not keep them from the start.</summary>
		public List<string> AdjustmentNotes { get; set; }=new List<string>();
		///<summary>The xwebresponse row of X-Web or of Global Payments V1's page, 0 for none.</summary>
		public long XWebResponseNum { get; set; }
		public PaymentStatus PaymentStatus { get; set; }
		///<summary>The card, when it is to be saved with the patient, or its token was renewed. Its token is in this request only.</summary>
		public CreditCard? CardToSave { get; set; }

		public CardOutcome(string result) {
			Result=result;
		}
	}

	///<summary>A card transaction that was started, until its answer is recorded.</summary>
	public sealed class CardRun {
		public CardStart Start { get; }
		public long CardTransactionNum { get; }
		///<summary>For the card company, as the order, invoice or reference number; never used twice.</summary>
		public string Reference { get; }
		///<summary>The card company's number of what a void or refund undoes, "" when it is not known.</summary>
		public string OriginalTransactionID { get; }
		///<summary>As the start answered it: whose account is asked, and whether it is a test.</summary>
		public CardTransaction? Started { get; internal set; }
		///<summary>The saved card's token for the company, when the program sends the transaction; null for none. Only here and only for this run: never stored or logged.</summary>
		public CardTransactionStartedCard? Card { get; internal set; }
		///<summary>The card company's login for this transaction alone (CardLogins); null when the settings have it. As Card, gone with the result.</summary>
		public ProgramLinkCredentials? Login { get; set; }
		///<summary>The server asks the card company, and the program must not.</summary>
		public bool IsByServer => Started?.RunBy==CardServerCalls.RunByServer;
		///<summary>Whether the program reports the result. For one of the server's only a card that was stored on PayConnect's page, whose token the page tells nobody else.</summary>
		public bool IsRecordedHere(CardOutcome cardOutcome) {
			return !IsByServer || (Start.Kind==CardKinds.SaveCard && Start.Source==CreditCardSource.PayConnect && cardOutcome.Result==CardOutcome.Approved);
		}
		///<summary>What came of it, once that is recorded, or is kept to be.</summary>
		public CardOutcome? Outcome { get; internal set; }
		///<summary>As the API has it since the answer was recorded; null while it was not.</summary>
		public CardTransaction? Recorded { get; internal set; }
		///<summary>The API refused the approval for good, with the last try; else null.</summary>
		public KeptResultRefused? Refused { get; internal set; }

		public CardRun(CardStart cardStart,long cardTransactionNum,string reference,string originalTransactionID) {
			Start=cardStart;
			CardTransactionNum=cardTransactionNum;
			Reference=reference;
			OriginalTransactionID=originalTransactionID;
		}
	}

	public static class CardTransactionCalls {
		public const string What="card transaction";
		public const string CodeSameAmountToday="same_amount_today";
		///<summary>Another of the same amount waits for its answer, or nobody knows it: the refusal names it.</summary>
		public const string CodeOpen="card_transaction_open";
		///<summary>No account of the practice at the card company is known for the saved card. Nothing was started.</summary>
		public const string CodeAccountMissing="card_account_missing";
		public const string AccountStateNeedsPerson="NeedsPerson";
		///<summary>Approved, and being written; or that write stopped.</summary>
		public const string AccountStateUnfinished="Unfinished";
		///<summary>Settle: it does not take that answer (any more).</summary>
		public const string CodeState="card_transaction_state";

		///<summary>Asks whether the card may be run, and says that it is now being sent. Throws ApiException, ApiConfirmDeclinedException for a No: the card company was not asked then, and must not be.
		///</summary>
		public static CardRun Start(CardStart cardStart,Func<ApiQuestion,string?>? funcAsk) {
			bool canWait=cardStart.CanWait && CardWait.IsOffered();
			bool canRun=canWait || (cardStart.CanRun && CardServerCalls.IsOffered());
			JsonObject body=new JsonObject { ["Kind"]=cardStart.Kind,["Source"]=cardStart.Source.ToString(),["ClinicNum"]=LedgerCalls.ToClinic(cardStart.ClinicNum),
				["PatNum"]=PaymentSaves.ToKey(cardStart.PatNum),["ComputerName"]=ODEnvironment.MachineName };
			if(cardStart.Amount!=null) {
				body["Amount"]=Math.Abs(cardStart.Amount.Value);
			}
			if(cardStart.TerminalID!="") {
				body["TerminalID"]=cardStart.TerminalID;
			}
			if(cardStart.CreditCardNum!=0) {
				body["CreditCardNum"]=cardStart.CreditCardNum;
			}
			if(cardStart.Payment!=null) {
				body["Payment"]=PaymentSaves.ToDraft(cardStart.Payment);
			}
			if(cardStart.OriginalTransactionNum!=0) {
				body["OriginalTransactionNum"]=cardStart.OriginalTransactionNum;
			}
			else if(cardStart.OriginalPayNum!=0) {
				body["OriginalPayNum"]=cardStart.OriginalPayNum;
			}
			else if(cardStart.OriginalTransactionID!="") {
				body["OriginalTransactionID"]=cardStart.OriginalTransactionID;
			}
			if(canRun) {
				body["CanRun"]=true;
				if(cardStart.NumberForServer!="") {
					body["OriginalTransactionID"]=cardStart.NumberForServer;
				}
				if(cardStart.PayNote!="") {
					body["PayNote"]=cardStart.PayNote;
				}
				if(canWait) {
					body["CanWait"]=true;
				}
				if(cardStart.SaveCardChosen && (cardStart.Kind==CardKinds.Sale || cardStart.Kind==CardKinds.Authorize)) {
					body["SaveCardChosen"]=true;
				}
			}
			if(cardStart.ListAdjustments.Count>0) {
				body["Adjustments"]=new JsonArray(cardStart.ListAdjustments.Select(x => (JsonNode?)AdjustmentSaves.ToCreate(x)).ToArray());
			}
			if(cardStart.ClaimPaymentCarrier!="") {
				body["ClaimPaymentCarrier"]=cardStart.ClaimPaymentCarrier;
			}
			if(cardStart.PayDate.Year>1880) {
				body["PayDate"]=PaymentSaves.ToDate(cardStart.PayDate);
			}
			foreach(string code in (cardStart.Payment?.ListAnswered??new List<string>()).Concat(cardStart.ListAnsweredAdjustments)) {
				LedgerCalls.SetAnswer(body,code,LedgerCalls.Yes);
			}
			CardTransactionStarted cardTransactionStarted=LedgerCalls.Save<CardTransactionStarted>(cardStart,ApiOperations.StartCardTransaction,body,funcAsk,isCreating:true,what:What).Value!;
			CardRun cardRun=new CardRun(cardStart,cardTransactionStarted.CardTransaction.CardTransactionNum,cardTransactionStarted.CardTransaction.Reference,
				cardTransactionStarted.OriginalTransactionID??"") { Started=cardTransactionStarted.CardTransaction,Card=cardTransactionStarted.Card };
			if(!string.IsNullOrEmpty(cardRun.Started.RunBy) && cardRun.Started.RunBy!=CardServerCalls.RunByWorkstation) {
				return cardRun;//the server's, which ends it by itself; or a word of a newer API: then nobody here sends it (CardRunL.Start)
			}
			bool isSent=false;
			try {
				//Another of the same amount may have been sent since the start (409 card_transaction_open): then the card is not run either.
				LedgerCalls.Save<CardTransaction>(cardRun,ApiOperations.SendCardTransaction,GetSendBody(cardStart.FuncGetProcessorReference),null,
					LedgerCalls.Path("CardTransactionNum",cardRun.CardTransactionNum),what:What);
				isSent=true;
			}
			finally {
				if(!isSent) {//The card company is not asked. The API may think it was: it is told, now or later.
					CardResultsKept.Keep(cardRun,new CardOutcome(CardOutcome.NotSent));
					CardResultsKept.SendOne(cardRun.CardTransactionNum);
				}
			}
			return cardRun;
		}

		///<summary>How often the company is asked for another order number when the one it made could be a card's.</summary>
		private const int ORDERS_MAX=5;

		///<summary>The number that the company knows the order by, where it is not our Reference: staff find it there by it. Empty for none.</summary>
		private static JsonObject GetSendBody(Func<string>? funcGetProcessorReference) {
			if(funcGetProcessorReference==null) {
				return new JsonObject();
			}
			for(int i=0;i<ORDERS_MAX;i++) {
				string number=funcGetProcessorReference();
				if(number!="" && !CardNumberMask.HasCardLikeNumber(number)) {//the API refuses one that could be a card's number (422 card_number)
					return new JsonObject { ["ProcessorReference"]=number };
				}
				if(number=="") {
					break;
				}
			}
			return new JsonObject();//the last one is used all the same: only the list doesn't have it
		}

		///<summary>Records what the card company answered. The result is kept on this computer first, without card data, and is sent until the API has it: also by the next payment window, and after a
		///start. False when the API does not have it yet; exception is then why. cardRun.Outcome is set in every case. The note and the receipt lose their card data before the first try: every later
		///one sends the same values.</summary>
		public static bool TryRecord(CardRun cardRun,CardOutcome cardOutcome,out ApiException? exception) {
			cardRun.Card=null;
			cardRun.Login=null;
			if(!cardRun.IsRecordedHere(cardOutcome)) {//the server has its answer from the card company
				exception=null;
				return true;
			}
			cardOutcome.TransactionID=GetOwnNumber(cardRun,cardOutcome.TransactionID);
			string?[] arrayNumbers=cardRun.Start.ListNumbersOriginal.Append(cardRun.OriginalTransactionID).Append(cardRun.Reference).Append(cardOutcome.TransactionID).ToArray();
			cardOutcome.PayNote=WithoutCardData(cardOutcome.PayNote,cardOutcome.ProcessorNote+"\n"+cardRun.Start.Payment?.PaymentOld?.PayNote,arrayNumbers);
			cardOutcome.Receipt=WithoutCardData(cardOutcome.Receipt,cardOutcome.Receipt,arrayNumbers);//a processor's text
			cardOutcome.AdjustmentNotes=cardOutcome.AdjustmentNotes.ConvertAll(x => WithoutCardData(x,null,arrayNumbers));
			cardRun.Outcome=cardOutcome;
			CardResultsKept.Keep(cardRun,cardOutcome);
			return TryRecordAgain(cardRun,out exception);
		}

		///<summary>An approval that the server has from the card company, for the window: as after TryRecord.</summary>
		public static void TakeRunByServer(CardRun cardRun,CardTransaction cardTransaction) {
			cardRun.Recorded=cardTransaction;
			cardRun.Outcome=new CardOutcome(CardOutcome.Approved) { TransactionID=GetOwnNumber(cardRun,cardTransaction.TransactionID??""),Amount=cardTransaction.AmountApproved??cardTransaction.Amount,
				MerchantFee=cardTransaction.MerchantFee??0,PayNote=cardTransaction.NoteText??"",ProcessorNote=cardTransaction.NoteText??"",Receipt=cardTransaction.ReceiptText??"" };
		}

		///<summary>CardNote.WithoutCardData; "" for a text that can't be read to its end: the result itself is recorded in every case.</summary>
		private static string WithoutCardData(string? text,string? textKnown,string?[] arrayNumbers) {
			try {
				return CardNote.WithoutCardData(text,textKnown,arrayNumbers);
			}
			catch(CardNumberCheckException) {
				ApiLog.Write("MA-ROUTE-LEDGER: a text of a card transaction's result was left out: it could not be checked for card numbers.");
				return "";
			}
		}

		///<summary>The card company's number of this transaction itself, "" when it gave none: our reference is sent then. A void or a refund whose answer has the number of the charge it undoes has none
		///of its own; PaySimple's 0 is none either.</summary>
		private static string GetOwnNumber(CardRun cardRun,string transactionID) {
			string number=(transactionID??"").Trim();
			if(number=="0") {
				return "";
			}
			bool isUndoing=cardRun.Start.Kind==CardKinds.Void || cardRun.Start.Kind==CardKinds.Refund;
			return isUndoing && cardRun.Start.ListNumbersOriginal.Append(cardRun.OriginalTransactionID).Any(x => (x??"").Trim()==number) ? "" : number;
		}

		///<summary>The same result once more, after a try that did not reach the API.</summary>
		public static bool TryRecordAgain(CardRun cardRun,out ApiException? exception) {
			exception=null;
			cardRun.Refused=null;
			if(cardRun.Recorded!=null) {
				return true;
			}
			try {
				cardRun.Recorded=SendResult(cardRun,cardRun.CardTransactionNum,cardRun.Reference,cardRun.Outcome!);
				CardResultsKept.Forget(cardRun.CardTransactionNum);
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-LEDGER: the result of card transaction "+cardRun.CardTransactionNum+" is not recorded yet: "+ex.ToLogLine());
				exception=ex;
				if(CardResultsKept.IsRefusedForGood(ex)) {
					cardRun.Refused=CardResultsKept.MarkRefused(cardRun.CardTransactionNum,LedgerCalls.GetUserText(ex));
				}
				return false;
			}
		}

		///<summary>A result from CardResultsKept: true when the API has it, or has another end of this transaction already, which its alert names. exception: why not.</summary>
		internal static bool TrySendKept(long cardTransactionNum,string reference,CardOutcome cardOutcome,out CardTransaction? recorded,out ApiException? exception) {
			recorded=null;
			exception=null;
			try {
				recorded=SendResult(new object(),cardTransactionNum,reference,cardOutcome);
				return true;
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==CodeState) {
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-LEDGER: the kept result of card transaction "+cardTransactionNum+" is not recorded yet: "+ex.ToLogLine());
				exception=ex;
				return false;
			}
		}

		///<summary>The API knows a result by its transaction and Reference, not by the request's Idempotency-Key. When it no longer recognizes the request of an earlier try (it renews what it recognizes
		///them by), nothing is wrong with the result: it is sent again at once, with a new key.</summary>
		private static CardTransaction SendResult(object saved,long cardTransactionNum,string reference,CardOutcome cardOutcome) {
			CardTransaction send() => LedgerCalls.Save<CardTransaction>(saved,ApiOperations.RecordCardTransactionResult,ToBody(reference,cardOutcome),null,
				LedgerCalls.Path("CardTransactionNum",cardTransactionNum),what:What).Value!;
			try {
				return send();
			}
			catch(ApiException ex) when(ex.Code==LedgerCalls.CodeIdempotencyMismatch) {
				ApiLog.Write("MA-ROUTE-LEDGER: the result of card transaction "+cardTransactionNum+" is sent again with a new key: "+ex.ToLogLine());
			}
			try {
				return send();
			}
			catch(ApiException ex) when(ex.Code==LedgerCalls.CodeIdempotencyMismatch && ex.InnerException is ApiException) {
				throw (ApiException)ex.InnerException;//the API's own words
			}
		}

		private static JsonObject ToBody(string reference,CardOutcome cardOutcome) {
			JsonObject body=new JsonObject { ["Reference"]=reference,["Result"]=cardOutcome.Result };
			if(cardOutcome.TransactionID!="") {
				body["TransactionID"]=cardOutcome.TransactionID;
			}
			else if(cardOutcome.Result==CardOutcome.Approved) {
				body["TransactionID"]=reference;//the card company gave no number of its own
			}
			if(cardOutcome.Amount!=null) {
				body["Amount"]=Math.Abs(cardOutcome.Amount.Value);
			}
			if(cardOutcome.MerchantFee!=0) {
				body["MerchantFee"]=cardOutcome.MerchantFee;
			}
			if(cardOutcome.PayNote!="") {
				body["PayNote"]=cardOutcome.PayNote;
			}
			if(cardOutcome.Receipt!="") {
				body["Receipt"]=cardOutcome.Receipt;
			}
			if(cardOutcome.AdjustmentNotes.Count>0) {
				body["AdjustmentNotes"]=new JsonArray(cardOutcome.AdjustmentNotes.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
			}
			if(cardOutcome.XWebResponseNum!=0) {
				body["XWebResponseNum"]=cardOutcome.XWebResponseNum;
			}
			if(cardOutcome.PaymentStatus!=PaymentStatus.None) {
				body["PaymentStatus"]=cardOutcome.PaymentStatus.ToString();
			}
			CreditCard? creditCard=cardOutcome.CardToSave;
			string token=creditCard==null ? "" : CardTokens.GetForResult(creditCard);
			//With a decline only Global Payments V1's terminal gives a token that is good; the API takes no other's.
			if(creditCard!=null && token!="" && (cardOutcome.Result==CardOutcome.Approved || cardOutcome.Result==CardOutcome.Declined)) {
				body["SavedCard"]=new JsonObject { ["Token"]=token,["TokenExpiration"]=ToDateOrNull(creditCard.PayConnectTokenExp),
					["MaskedNumber"]=CardNumberMask.Mask(creditCard.CCNumberMasked??""),["Expiration"]=ToDateOrNull(creditCard.CCExpiration),["Zip"]=creditCard.Zip??"",
					["CardHolderName"]=creditCard.CardHolderName??"" };
			}
			return body;
		}

		private static JsonNode? ToDateOrNull(DateTime date) {
			return date.Year<1880 ? null : PaymentSaves.ToDate(date);
		}

		///<summary>The card transaction that a void of this stored payment undoes, 0 when it has none: it is from before there were card transactions, or was not made by card. number: the company's number
		///of the charge that is to be voided, where the caller knows it. False when the payment has two different ones and the number names neither: nobody may guess (number 78).</summary>
		public static bool TryGetNumToVoid(long payNum,string? number,out long cardTransactionNum) {
			List<CardTransaction> listCardTransactions=GetListToVoid(payNum);
			CardTransaction? cardTransaction=listCardTransactions.Count==1 ? listCardTransactions[0]
				: listCardTransactions.FirstOrDefault(x => !string.IsNullOrWhiteSpace(number) && x.TransactionID==number!.Trim());
			cardTransactionNum=cardTransaction?.CardTransactionNum??0;
			return cardTransaction!=null || listCardTransactions.Count==0;
		}

		///<summary>The card company's number of the charge that a void of this stored payment undoes: its card transaction's; "" when it has none, or the company gave none (it is our Reference then).
		///False when the payment has two different ones.</summary>
		public static bool TryGetNumberToVoid(long payNum,out string number) {
			List<CardTransaction> listCardTransactions=GetListToVoid(payNum);
			number=listCardTransactions.Count!=1 || listCardTransactions[0].TransactionID==listCardTransactions[0].Reference ? "" : listCardTransactions[0].TransactionID??"";
			return listCardTransactions.Count<2;
		}

		///<summary>The approved charges and refunds of a stored payment that nothing has voided. The same number of the same company is the same charge.</summary>
		private static List<CardTransaction> GetListToVoid(long payNum) {
			PaymentWhole paymentWhole=LedgerCalls.Read<PaymentWhole>(ApiOperations.GetPaymentWhole,LedgerCalls.Path("PayNum",payNum)).Value!;
			return (paymentWhole.CardTransactionNums??new List<long>())
				.Select(x => LedgerCalls.Read<CardTransaction>(ApiOperations.GetCardTransaction,LedgerCalls.Path("CardTransactionNum",x)).Value!)
				.Where(x => x.State==CardOutcome.Approved && x.PayNum==payNum && x.VoidedByTransactionNum==null
					&& x.Kind!=CardKinds.Void && x.Kind!=CardKinds.Authorize && x.Kind!=CardKinds.SaveCard && x.Kind!=CardKinds.Adjust)
				.GroupBy(x => (x.Source,string.IsNullOrEmpty(x.TransactionID) ? x.Reference : x.TransactionID)).Select(x => x.First()).ToList();
		}

		///<summary>The patient's approvals of the last 30 days (CardApproval.DAYS_OFFERED) that are on no payment, oldest first, whatever clinic they are of: what is asked about before another card is
		///run. Throws ApiException when the API can't say, so that nobody takes no answer for none. A charge that was voided since is not one.</summary>
		public static List<CardTransaction> GetOpenApprovals(long patNum) {
			if(patNum==0) {
				return new List<CardTransaction>();
			}
			return LedgerCalls.Read<OpenCardApprovals>(ApiOperations.ListOpenCardApprovals,null,("PatNum",patNum.ToString(CultureInfo.InvariantCulture))).Value!.Items
				.Where(x => x.VoidedByTransactionNum==null || x.Kind==CardKinds.Void).OrderBy(x => x.DateTimeResult??x.DateTimeStarted).ThenBy(x => x.CardTransactionNum).ToList();
		}

		#region Settle
		public const string SettleCharged="Charged";
		public const string SettleNotCharged="NotCharged";
		public const string SettleLink="Link";
		public const string SettleWrite="Write";
		///<summary>An approval that is taken care of in another way: nothing is written, and nobody is asked about it again.</summary>
		public const string SettleNoPayment="NoPayment";
		public const string SettleClose=LedgerCalls.SettleClose;

		///<summary>What a person found at the card company about a transaction whose answer is not known, or decides about an approval that needs one. saved: the window's row. transactionID and
		///amount: with Charged. payNum: the payment that is this transaction's, with Link or Charged; 0 for none.</summary>
		public static CardTransaction Settle(object saved,long cardTransactionNum,string action,string transactionID,decimal? amount,long payNum,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=new JsonObject { ["Action"]=action };
			if(transactionID!="") {
				body["TransactionID"]=transactionID;
			}
			if(amount!=null) {
				body["Amount"]=amount.Value;
			}
			if(payNum!=0) {
				body["PayNum"]=payNum;
			}
			return LedgerCalls.Save<CardTransaction>(saved,ApiOperations.SettleCardTransaction,body,funcAsk,LedgerCalls.Path("CardTransactionNum",cardTransactionNum),what:What).Value!;
		}

		///<summary>What a person found at the card company about a recurring charge that nobody knows. transactionID: the company's number, for one that was charged. saved: the window's row.</summary>
		public static WorkflowRecurringChargeAttempt SettleRecurring(object saved,long recurringChargeNum,bool isCharged,string transactionID) {
			JsonObject body=new JsonObject { ["Outcome"]=isCharged ? SettleCharged : SettleNotCharged };
			if(isCharged) {
				body["TransactionId"]=transactionID;
			}
			return LedgerCalls.Save<WorkflowRecurringChargeAttempt>(saved,ApiOperations.ResolveRecurringChargeInDoubt,body,null,LedgerCalls.Path("RecurringChargeNum",recurringChargeNum),
				what:"recurring charge").Value!;
		}

		///<summary>Ends a save that wrote an account in part and can't go on: a person has put the account right by hand. Nothing is written to the ledger.</summary>
		public static void CloseLedgerSave(object saved,long ledgerSaveNum) {
			LedgerCalls.Save<LedgerSave>(saved,ApiOperations.SettleLedgerSave,new JsonObject { ["Action"]=SettleClose },null,LedgerCalls.Path("LedgerSaveNum",ledgerSaveNum),what:What);
		}
		#endregion Settle

		#region CareCredit
		///<summary>CareCredit's page for a purchase: the payment goes with it as a draft and is written once CareCredit says that the purchase was made, also days later. No payment is there
		///before.</summary>
		public static SystemCareCreditPage OpenCareCreditPage(PaymentToSave paymentToSave,SystemCareCreditPageRequest systemCareCreditPageRequest,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=ProcedureCalls.ToBody(systemCareCreditPageRequest);
			body.Remove("PayNum");
			body["Payment"]=PaymentSaves.ToDraft(paymentToSave);
			foreach(string code in paymentToSave.ListAnswered) {
				LedgerCalls.SetAnswer(body,code,LedgerCalls.Yes);
			}
			return LedgerCalls.Save<SystemCareCreditPage>(new object(),ApiOperations.OpenCareCreditPage,body,funcAsk,what:What).Value!;
		}
		#endregion CareCredit
	}
}

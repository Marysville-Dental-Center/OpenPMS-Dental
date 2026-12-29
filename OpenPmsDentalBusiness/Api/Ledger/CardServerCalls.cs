// READS-PAYMENTS, piece P7 (docs/port-notes/READS-PAYMENTS.md): a card transaction that the OpenPMS API sends to the card company itself. The program starts it as any other (CardTransactionCalls.Start)
// and goes by RunBy of the answer alone; for one of the server's it asks for no token, sends nothing, and waits for what became of it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public enum CardServerResult {
		///<summary>Approved. The payment is written, or is being written.</summary>
		Approved,
		///<summary>Nothing was charged, voided or given back.</summary>
		NotDone,
		///<summary>Nobody knows yet, or at all.</summary>
		Unknown,
	}

	///<summary>What became of a card transaction that the server sent.</summary>
	public sealed class CardServerEnd {
		public CardServerResult Result { get; }
		///<summary>For staff; "" for an approval that is written.</summary>
		public string Text { get; }
		///<summary>As the API has it, null when it gave no answer.</summary>
		public CardTransaction? CardTransactionCur { get; }

		public CardServerEnd(CardServerResult cardServerResult,string text,CardTransaction? cardTransaction) {
			Result=cardServerResult;
			Text=text;
			CardTransactionCur=cardTransaction;
		}
	}

	public static class CardServerCalls {
		public const string ResourcePath="/cardtransactions";
		public const string Feature="CardCallsByServer";
		public const string RunByServer="Server";
		public const string RunByWorkstation="Workstation";
		public const string CodeOriginalUnclear="original_unclear";
		private const string STATE_PREPARED="Prepared";
		private const string STATE_SENT="Sent";
		private const string STATE_IN_DOUBT="InDoubt";
		///<summary>After it was sent. The server ends it within three minutes; writing the payment has no latest time.</summary>
		private static readonly TimeSpan _timeSpanWait=TimeSpan.FromMinutes(4);
		private static readonly TimeSpan _timeSpanBetween=TimeSpan.FromSeconds(1.5);
		private static readonly string[] _arrayOperationIds=new[] { ApiOperations.RunCardTransaction.OperationId,ApiOperations.GetCardTransaction.OperationId };
		///<summary>Tests only: decides IsOffered instead of the capabilities.</summary>
		public static Func<bool>? FuncIsOfferedOverride { get; set; }

		///<summary>Whether the server may send card transactions itself. Which ones it does send is in RunBy of each start.</summary>
		public static bool IsOffered() {
			if(FuncIsOfferedOverride!=null) {
				return FuncIsOfferedOverride();
			}
			if(!LedgerCalls.IsOn()) {
				return false;
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilities();
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,Feature) && ApiRouting.IsServed(systemCapabilities,_arrayOperationIds);
		}

		///<summary>Has it sent and waits for the end; blocks, so it runs behind the progress. listAdjustmentNotes: of a refund's adjustments, in their order. actionWait: waits for so long, or until
		///isStopped, which staff who don't want to wait set: the transaction goes on. Never throws ApiException.</summary>
		public static CardServerEnd Run(CardRun cardRun,IReadOnlyList<string>? listAdjustmentNotes,Func<bool> isStopped,Action<TimeSpan> actionWait,TimeProvider timeProvider) {
			JsonObject body=new JsonObject();
			if(listAdjustmentNotes!=null && listAdjustmentNotes.Count>0) {
				body["AdjustmentNotes"]=new JsonArray(listAdjustmentNotes.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
			}
			Dictionary<string,long> dictPath=LedgerCalls.Path("CardTransactionNum",cardRun.CardTransactionNum);
			DateTimeOffset dateTimeLast=timeProvider.GetUtcNow()+_timeSpanWait;
			CardTransaction? cardTransaction=null;
			while(true) {
				try {
					//Called again it answers what is on record and sends nothing, whatever key the request has: an answer that didn't come is asked for again.
					cardTransaction=cardTransaction==null ? LedgerCalls.Save<CardTransaction>(new object(),ApiOperations.RunCardTransaction,body,null,dictPath,what:CardTransactionCalls.What).Value!
						: LedgerCalls.GetSession().Send<CardTransaction>(new ApiCall(ApiOperations.GetCardTransaction) { PathValues=dictPath,IsBackground=true }).Value!;
				}
				catch(ApiException ex) {
					ApiLog.Write("READS-PAYMENTS: card transaction "+cardRun.CardTransactionNum+", run by the server: "+ex.ToLogLine());
					if(cardTransaction==null && !ex.IsMaybeDone && !ex.IsRecordBusy && !(ex is ApiUnavailableException)) {
						return new CardServerEnd(CardServerResult.NotDone,GetRefusedText(cardRun,ex),null);
					}
				}
				if(cardTransaction!=null && IsAtEnd(cardTransaction)) {
					return MakeEnd(cardRun,cardTransaction);
				}
				DateTimeOffset dateTimeNow=timeProvider.GetUtcNow();
				if(isStopped() || dateTimeNow>=dateTimeLast) {
					return MakeEnd(cardRun,cardTransaction);
				}
				actionWait(_timeSpanBetween);
			}
		}

		public static bool IsAtEnd(CardTransaction cardTransaction) {
			return cardTransaction.State!=STATE_PREPARED && cardTransaction.State!=STATE_SENT
				&& !(cardTransaction.State==CardOutcome.Approved && cardTransaction.AccountState==CardTransactionCalls.AccountStateUnfinished);
		}

		///<summary>cardTransaction: as it was last seen, null for never.</summary>
		public static CardServerEnd MakeEnd(CardRun cardRun,CardTransaction? cardTransaction) {
			string kind=cardRun.Start.Kind;
			string number="\r\n\r\n"+G("Card transaction")+" "+cardRun.Reference;
			if(cardTransaction==null || cardTransaction.State==STATE_SENT || cardTransaction.State==STATE_PREPARED) {
				return new CardServerEnd(CardServerResult.Unknown,G("The server is still waiting for the card company, or could not be reached. Do not run the card again. Look in Tools, Card Transactions: it says what became of it.")+number,
					cardTransaction);
			}
			if(cardTransaction.State==CardOutcome.Approved) {
				return new CardServerEnd(CardServerResult.Approved,IsAtEnd(cardTransaction) ? ""
					: CardListText.GetApproved(kind)+" "+G("The payment is still being written. Do not run the card again. Look in Tools, Card Transactions: it says when it is done.")+number,cardTransaction);
			}
			string code=cardTransaction.ResultCode??"";
			string company=CardListText.GetCompanyName(cardTransaction.Source);
			string words=string.IsNullOrWhiteSpace(cardTransaction.ResultText) ? "" : "\r\n\r\n"+company+": "+cardTransaction.ResultText!.Trim();
			if(cardTransaction.State==STATE_IN_DOUBT) {
				return new CardServerEnd(CardServerResult.Unknown,CardListText.GetNotKnown(kind)+" "+G("Check with the card company before you run the card again. An alert says so.")+words+number,cardTransaction);
			}
			return new CardServerEnd(CardServerResult.NotDone,GetNotDoneText(cardTransaction.State,code,company)+words,cardTransaction);
		}

		private static string GetNotDoneText(string state,string code,string company) {
			switch(code) {
				case "Declined":
					return company+" "+G("refused it. Nothing was done.");
				case "KeyRefused":
					return company+" "+G("did not accept the practice's key. Nothing was done. The key is in Setup, Program Links.");
				case "NothingSent":
					return G("Nothing was sent to the card company. You can start it again.");
				case "OriginalUnknown":
					return company+" "+G("does not know this number in the practice's account. Nothing was done.");
				case "VoidTooLate":
					return G("It is too late to void it. Give the money back with a refund.");
				case "Duplicate":
					return company+" "+G("refused it: there was one of the same amount on this card a short time ago. Look there before you run it again.");
				case "":
					return state==CardOutcome.NotSent ? G("It waited too long and was not sent. You can start it again.") : company+" "+G("refused it. Nothing was done.");
				default:
					return company+" "+G("did not do it:")+" "+code+".";
			}
		}

		///<summary>The server didn't take it: nothing was sent.</summary>
		private static string GetRefusedText(CardRun cardRun,ApiException apiException) {
			string text;
			if(apiException.Code!=CodeOriginalUnclear) {
				text=LedgerCalls.GetUserText(apiException);
			}
			else if(cardRun.Start.Source==CreditCardSource.PaySimple || cardRun.Start.Source==CreditCardSource.PaySimpleACH) {
				text=G("The number of the payment at PaySimple is not known here, or there is more than one. Look it up at PaySimple and start again with it in Ref Number.");
			}
			else {
				text=G("The card company's number of the charge is not known here, or there is more than one. Void it at the card company.");
			}
			return text+"\r\n\r\n"+Lans.g("CardRunL","The card was not run.");
		}

		private static string G(string text) {
			return Lans.g("CardServerCalls",text);
		}
	}
}

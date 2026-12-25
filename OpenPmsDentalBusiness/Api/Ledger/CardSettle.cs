// MA-ROUTE-LEDGER (docs/specs/card-transactions-window.md, "Settle"): the question that a row of Card Transactions puts to a person, its two answers in words, and what each sends to the OpenPMS API.
// Without a window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public enum CardSettleKind {
		///<summary>There is nothing to settle.</summary>
		None,
		///<summary>Nobody knows whether it went through. One person's word is enough (owner, 2026-12-24).</summary>
		NotKnown,
		///<summary>A card that nobody knows to be stored: its token is gone either way, so there is one answer.</summary>
		CardNotKnown,
		///<summary>Approved, and not on the account.</summary>
		NotOnAccount,
		///<summary>On the account in part, and the server can't go on.</summary>
		InPart,
		///<summary>On the account; somebody has to look at something.</summary>
		ToCheck,
		///<summary>An answer kept on this computer that the API doesn't take.</summary>
		Refused,
	}

	///<summary>An answer to choose.</summary>
	public sealed class CardSettleAnswer {
		///<summary>In bold.</summary>
		public string First { get; }
		public string Text { get; }

		public CardSettleAnswer(string first,string text) {
			First=first;
			Text=text;
		}
	}

	public sealed class CardSettle {
		private const string LAN="FormCardTransactionSettle";
		///<summary>The API asks it with Charged when the account has a payment that may be this one.</summary>
		public const string CodePaymentExists="payment_exists";
		public CardRow Row { get; }
		public CardSettleKind Kind { get; }
		private readonly CardListNames _cardListNames;

		public CardSettle(CardRow cardRow,CardListNames cardListNames) {
			Row=cardRow;
			_cardListNames=cardListNames;
			Kind=GetKind(cardRow);
		}

		private static string G(string text) {
			return Lans.g(LAN,text);
		}

		private static CardSettleKind GetKind(CardRow cardRow) {
			if(!cardRow.IsToSettle) {
				return CardSettleKind.None;
			}
			if(cardRow.Kept!=null) {
				return CardSettleKind.Refused;
			}
			if(cardRow.Kind==CardRowKind.Recurring) {
				return CardSettleKind.NotKnown;
			}
			CardTransaction cardTransaction=cardRow.Transaction!;
			if(cardTransaction.State==CardListReader.StateInDoubt) {
				return cardTransaction.Kind==CardKinds.SaveCard ? CardSettleKind.CardNotKnown : CardSettleKind.NotKnown;
			}
			if(cardTransaction.AccountState==CardTransactionCalls.AccountStateNeedsPerson) {
				return CardSettleKind.NotOnAccount;
			}
			return cardRow.HasReason(CardListText.ReasonUnfinished) ? CardSettleKind.InPart : CardSettleKind.ToCheck;
		}

		#region Words
		public string GetQuestion() {
			string company=CardListText.GetCompanyName(Row);
			switch(Kind) {
				case CardSettleKind.NotKnown:
					string lookUp=" "+G("Look it up first at")+" "+company+".";
					switch(Row.TransactionKind) {
						case CardKinds.Refund:
							return G("Was the money given back?")+lookUp;
						case CardKinds.Void:
							return G("Was the charge voided?")+lookUp;
						case CardKinds.Authorize:
							return G("Is the amount held on the card?")+lookUp;
						case CardKinds.Adjust:
							return G("Was the amount of the charge changed?")+lookUp;
						default:
							return G("Was this card charged?")+lookUp;
					}
				case CardSettleKind.CardNotKnown:
					return G("The card company was asked to store a card, and its answer did not arrive.");
				case CardSettleKind.NotOnAccount:
					return CardListText.GetApproved(Row.TransactionKind)+" "+(Row.TransactionKind==CardKinds.Refund ? G("Is the refund on the account already?")
						: Row.TransactionKind==CardKinds.Void ? G("Is the void on the account already?") : G("Is the payment on the account already?"));
				case CardSettleKind.InPart:
					return G("Is the account right now?");
				case CardSettleKind.ToCheck:
					return G("Is this done?");
				case CardSettleKind.Refused:
					return CardListText.GetApproved(Row.TransactionKind)+" "+G("The server doesn't take that answer.");
				default:
					return "";
			}
		}

		///<summary>The lines between the question and the answers: a label and its text.</summary>
		public List<(string label,string text)> GetFacts() {
			List<(string label,string text)> listFacts=new List<(string label,string text)>();
			void add(string label,string text) {
				if(text!="") {
					listFacts.Add((label,text));
				}
			}
			add(G("Patient"),CardListText.GetPatient(Row,_cardListNames));
			string amount=CardListText.GetAmountText(Row);
			add(G("Amount"),amount+(amount=="" ? "" : ", ")+CardListText.GetTypeName(Row));
			string who=CardListText.GetWho(Row,_cardListNames);
			string computer=CardListText.GetComputer(Row,_cardListNames);
			add(G("When"),CardListText.GetWhen(Row)+(who=="" ? "" : ", "+who)+(computer=="" ? "" : ", "+computer));
			add(CardListText.GetCompanyName(Row),Row.Kept!=null ? G("number")+" "+Row.Kept.Number : GetNumbers());
			if(Kind==CardSettleKind.Refused) {
				add(G("The server says"),Row.Kept!.Reason);
			}
			else if(Kind==CardSettleKind.ToCheck || Kind==CardSettleKind.InPart || Kind==CardSettleKind.NotOnAccount) {
				List<string> listToDo=CardListText.GetToDo(Row,_cardListNames);
				add(Kind==CardSettleKind.NotOnAccount ? G("Note") : G("To do"),string.Join("\r\n",Kind==CardSettleKind.NotOnAccount ? listToDo.Skip(1) : Kind==CardSettleKind.InPart ? listToDo.Take(1) : listToDo));
			}
			return listFacts;
		}

		private string GetNumbers() {
			List<string> listParts=new List<string>();
			void add(string label,string? text) {
				if(!string.IsNullOrEmpty(text)) {
					listParts.Add(label+" "+text);
				}
			}
			add(G("number"),Row.Transaction?.TransactionID);
			add(G("order number"),string.IsNullOrEmpty(Row.Transaction?.ProcessorReference) ? Row.Transaction?.Reference??Row.Recurring?.Reference : Row.Transaction!.ProcessorReference);
			add(G("terminal"),Row.Transaction?.TerminalID);
			add(G("card ending"),Row.Transaction?.CardLast4);
			return string.Join(", ",listParts);
		}

		///<summary>The first answer.</summary>
		public CardSettleAnswer GetAnswer1() {
			switch(Kind) {
				case CardSettleKind.NotKnown:
					switch(Row.TransactionKind) {
						case CardKinds.Refund:
							return new CardSettleAnswer(G("It was given back."),G("The refund goes on the account now."));
						case CardKinds.Void:
							return new CardSettleAnswer(G("It was voided."),G("The void goes on the account now."));
						case CardKinds.Authorize:
							return new CardSettleAnswer(G("It is held."),G("Nothing goes on the account."));
						case CardKinds.Adjust:
							return new CardSettleAnswer(G("It was changed."),G("The payment gets the new amount now."));
						default:
							return new CardSettleAnswer(G("It was charged."),IsInsurer() ? G("The insurance payment itself is entered in its own window.") : G("The payment goes on the account now."));
					}
				case CardSettleKind.CardNotKnown:
					return new CardSettleAnswer(G("Done."),G("The card is not saved with the patient. If it is wanted, add it again in Credit Card Manage."));
				case CardSettleKind.NotOnAccount:
					return new CardSettleAnswer(G("Yes, it is this one."),G("Nothing new is entered."));
				case CardSettleKind.InPart:
					return new CardSettleAnswer(G("Yes."),G("The account was put right by hand, and the server leaves it as it is."));
				case CardSettleKind.ToCheck:
					return new CardSettleAnswer(G("Yes, it is done."),G("The row leaves To settle."));
				default:
					return new CardSettleAnswer(G("Send it again."),G("For example after the server was restored or updated."));
			}
		}

		///<summary>The second one; null where there is only one.</summary>
		public CardSettleAnswer? GetAnswer2() {
			switch(Kind) {
				case CardSettleKind.NotKnown:
					switch(Row.TransactionKind) {
						case CardKinds.Refund:
							return new CardSettleAnswer(G("It was not given back."),G("Nothing goes on the account, and the refund can be run again."));
						case CardKinds.Void:
							return new CardSettleAnswer(G("It was not voided."),G("The charge stays on the account."));
						case CardKinds.Authorize:
							return new CardSettleAnswer(G("It is not held."),G("The card can be run again."));
						case CardKinds.Adjust:
							return new CardSettleAnswer(G("It was not changed."),G("The payment stays as it is."));
						default:
							return new CardSettleAnswer(G("It was not charged."),Row.Kind==CardRowKind.Recurring ? G("Nothing goes on the account, and the card is due again.")
								: G("Nothing goes on the account, and the card can be run again."));
					}
				case CardSettleKind.NotOnAccount:
					string amount=CardListText.GetAmountText(Row);
					switch(Row.TransactionKind) {
						case CardKinds.Refund:
							return new CardSettleAnswer(G("No."),G("Put this refund on the account now:")+" "+amount);
						case CardKinds.Void:
							return new CardSettleAnswer(G("No."),G("Put this void on the account now:")+" "+amount);
						default:
							return new CardSettleAnswer(G("No."),G("Put this payment on the account now:")+" "+amount);
					}
				case CardSettleKind.Refused:
					return new CardSettleAnswer(G("Take it off this computer."),G("It is on the account: somebody has entered it by hand."));
				default:
					return null;
			}
		}

		///<summary>Asked once more before the second answer is sent; "" for none.</summary>
		public string GetAskAgain() {
			if(Kind==CardSettleKind.Refused) {
				return G("Is it on the account? This computer has the only record of the card company's answer, and it is gone then.")+"\r\n\r\n"+CardListText.GetKeptNumbers(Row);
			}
			if(Kind!=CardSettleKind.NotKnown) {
				return "";
			}
			string shown=CardListText.GetCompanyName(Row)+": "+CardListText.GetAmountText(Row)+", "+CardListText.GetWhen(Row)+"\r\n\r\n";
			switch(Row.TransactionKind) {
				case CardKinds.Void:
					return shown+G("The card company shows no void of this charge?");
				case CardKinds.Refund:
					return shown+G("The card company shows no refund? It can then be run again.");
				default:
					return shown+G("The card company shows no such charge? The card can then be run again.");
			}
		}

		private bool IsInsurer() {
			return !string.IsNullOrEmpty(Row.Transaction?.ClaimPaymentCarrier);
		}

		///<summary>The answer It was charged needs the company's number and the amount.</summary>
		public bool HasNumber => Kind==CardSettleKind.NotKnown;
		///<summary>A recurring charge has its amount.</summary>
		public bool HasAmount => Kind==CardSettleKind.NotKnown && Row.Kind!=CardRowKind.Recurring;
		public bool HasPayments => Kind==CardSettleKind.NotOnAccount;
		#endregion Words

		#region Payments
		///<summary>The patient's payments that this transaction may be: of its amount and of no other card transaction. The API's own guess first, then the nearest in time.</summary>
		public List<Payment> GetPayments() {
			if(Row.PatNum==0 || Row.Amount==null) {
				return new List<Payment>();
			}
			HashSet<long> hashSetPayNums=new HashSet<long>(CardListReader.Read(new CardListFilter { PatNum=Row.PatNum }).ListRows.Where(x => x.Transaction!=null).Select(x => x.PayNum));
			return ChoosePayments(Payments.Refresh(Row.PatNum),hashSetPayNums);
		}

		///<summary>GetPayments without the database. hashSetPayNums: those that have a card transaction.</summary>
		public List<Payment> ChoosePayments(IEnumerable<Payment> enumerablePayments,HashSet<long> hashSetPayNums) {
			decimal amount=Math.Abs(Row.Amount??0);
			bool isEitherSign=Row.TransactionKind==CardKinds.Void;//that of a refund is positive
			bool isNegative=Row.TransactionKind==CardKinds.Refund;
			long possiblePayNum=Row.Transaction?.PossiblePayNum??0;
			return enumerablePayments.Where(x => x.PayNum==possiblePayNum || (!hashSetPayNums.Contains(x.PayNum) && Math.Round((decimal)Math.Abs(x.PayAmt),2)==amount
					&& (isEitherSign || x.PayAmt<0==isNegative)))
				.OrderByDescending(x => x.PayNum==possiblePayNum).ThenBy(x => Math.Abs((x.PayDate.Date-Row.DateTimeStarted.Date).TotalDays)).ThenByDescending(x => x.PayNum).ToList();
		}
		#endregion Payments

		#region Send
		///<summary>What happened, for the message after it; "" for nothing to say.</summary>
		public string Said { get; private set; }="";

		///<summary>The first answer. transactionID and amount: of HasNumber. payNum: the payment of the account that it is, 0 for none. Throws ApiException.</summary>
		public void SendAnswer1(string transactionID,decimal? amount,long payNum,Func<ApiQuestion,string?>? funcAsk) {
			Said="";
			switch(Kind) {
				case CardSettleKind.NotKnown:
					if(Row.Kind==CardRowKind.Recurring) {
						CardTransactionCalls.SettleRecurring(Row,Row.Recurring!.RecurringChargeNum,isCharged:true,transactionID);
						return;
					}
					Settle(CardTransactionCalls.SettleCharged,transactionID,amount,payNum,funcAsk);
					return;
				case CardSettleKind.CardNotKnown:
					Settle(CardTransactionCalls.SettleNotCharged);
					return;
				case CardSettleKind.NotOnAccount:
					Settle(CardTransactionCalls.SettleLink,payNum:payNum);
					return;
				case CardSettleKind.InPart:
					CardTransactionCalls.CloseLedgerSave(Row,Row.Transaction!.LedgerSaveNum??0);
					return;
				case CardSettleKind.ToCheck:
					Settle(CardTransactionCalls.SettleClose);
					return;
				case CardSettleKind.Refused:
					KeptCardResult? keptCardResult=CardResultsKept.SendAgain(Row.Kept!.CardTransactionNum);
					Said=keptCardResult==null ? G("The server has the answer now.") : keptCardResult.IsRefused ? G("The server doesn't take it:")+" "+keptCardResult.Reason
						: G("The server can't be reached. The answer is sent again by itself.");
					return;
			}
		}

		public void SendAnswer2() {
			Said="";
			switch(Kind) {
				case CardSettleKind.NotKnown:
					if(Row.Kind==CardRowKind.Recurring) {
						Said=GetNextDue(CardTransactionCalls.SettleRecurring(Row,Row.Recurring!.RecurringChargeNum,isCharged:false,"").DateNextDue);
						return;
					}
					Settle(CardTransactionCalls.SettleNotCharged);
					return;
				case CardSettleKind.NotOnAccount:
					Settle(CardTransactionCalls.SettleWrite);
					return;
				case CardSettleKind.Refused:
					CardResultsKept.Remove(Row.Kept!.CardTransactionNum);
					return;
			}
		}

		private void Settle(string action,string transactionID="",decimal? amount=null,long payNum=0,Func<ApiQuestion,string?>? funcAsk=null) {
			CardTransactionCalls.Settle(Row,Row.Transaction!.CardTransactionNum,action,transactionID,amount,payNum,funcAsk);
		}

		///<summary>When a recurring charge that was not made is due again.</summary>
		public static string GetNextDue(DateOnly? dateNextDue) {
			if(dateNextDue==null) {
				return G("The card is not due again: the recurring charge has stopped, or nothing is owed.");
			}
			DateTime date=dateNextDue.Value.ToDateTime(TimeOnly.MinValue);
			return date<=DateTime.Today ? G("The card is due today: the next run of the recurring charges charges it.") : G("The card is due again on")+" "+date.ToShortDateString()+".";
		}
		#endregion Send
	}
}

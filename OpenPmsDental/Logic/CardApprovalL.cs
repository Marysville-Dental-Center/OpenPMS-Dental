// An approved card transaction whose payment is not stored yet (SILENT-READS; docs/port-notes/SILENT-READS.md; docs/specs/api-ledger.md, 4.2), for every window that runs a card: staff are told in
// the words of CardRunL, with the card company's number to copy, and it is stored again, never run again. With the ledger saved through the OpenPMS API, the API keeps the approvals.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDental {
	public static class CardApprovalL {
		private const string LAN="CardApprovalL";
		///<summary>Tests put another in their place.</summary>
		public static Action<IWin32Window?,long> FuncShowCardTransactions=ShowCardTransactions;
		public static Action<IWin32Window?,CardTransaction> FuncSettle=ShowSettle;
		public static Func<CardTransaction,string> FuncGetPossible=GetPossible;

		///<summary>The payment on the account that may be the approval, with both amounts when they differ. When the API doesn't give the payment, the question is asked without its day and amount.</summary>
		public static string GetPossible(CardTransaction cardTransaction) {
			if(!LedgerL.IsReadThroughApi) {
				return CardListText.GetPossiblePayment(cardTransaction,FormCardTransactions.ReadNames(cardTransaction));
			}
			CardListNames cardListNames=new CardListNames();
			try {
				foreach(OpenPmsDentalBusiness.Payment payment in ApiRows.GetMany<OpenPmsDentalBusiness.Payment>(new[] { cardTransaction.PossiblePayNum??0 })) {
					cardListNames.DictPayments[payment.PayNum]=(payment.PayDate,payment.PayAmt);
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-PAYMENTS: the payment beside card transaction "+cardTransaction.CardTransactionNum+" was not read: "+ex.ToLogLine());
			}
			return CardListText.GetPossiblePayment(cardTransaction,cardListNames);
		}

		public static void ShowCardTransactions(IWin32Window? owner,long cardTransactionNum) {
			using FormCardTransactions formCardTransactions=new FormCardTransactions { CardTransactionNumShown=cardTransactionNum };
			formCardTransactions.ShowDialog(owner);
		}

		public static void ShowSettle(IWin32Window? owner,CardTransaction cardTransaction) {
			CardListNames? cardListNames=null;
			if(!LedgerL.TrySave(owner,() => cardListNames=FormCardTransactions.ReadNames(cardTransaction))) {
				return;//told already
			}
			using FormCardTransactionSettle formCardTransactionSettle=new FormCardTransactionSettle(new CardSettle(new CardRow(cardTransaction),cardListNames!));
			formCardTransactionSettle.ShowDialog(owner);
		}

		private static string GetKind(CardApproval cardApproval) {
			return cardApproval.Kind==CardApproval.KindVoid ? CardKinds.Void : cardApproval.Kind==CardApproval.KindRefund ? CardKinds.Refund : CardKinds.Sale;
		}

		///<summary>What happened, and which one it is.</summary>
		public static string GetText(CardApproval cardApproval) {
			return CardRunL.GetNotRecordedText(GetKind(cardApproval))+"\r\n\r\n"+cardApproval.GetUserText();
		}

		///<summary>Stores an approved transaction, and asks to try again while that fails. False when the user stopped: the number was shown, to copy. actionStore can be called again after it failed.
		///</summary>
		public static bool Store(IWin32Window? owner,CardApproval cardApproval,Action actionStore) {
			while(true) {
				cardApproval.Write();
				try {
					actionStore();
					return true;
				}
				catch(Exception ex) {//whatever it was: the money has moved
					CardApproval.WriteToLogFile("Not stored ("+(ex.InnerException??ex).GetType().Name+"), patient "+cardApproval.PatNum+": "+cardApproval.GetLogText());
				}
				if(MessageBox.Show(owner,GetText(cardApproval)+"\r\n\r\n"+Lan.g(LAN,"Try to record it again now?"),"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					ShowNumber(owner,cardApproval);
					return false;
				}
			}
		}

		///<summary>With a Copy button.</summary>
		public static void ShowNumber(IWin32Window? owner,CardApproval cardApproval) {
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(GetText(cardApproval)+"\r\n\r\n"
				+Lan.g(LAN,"Keep this number until the payment is saved. The program asks about it when a card of this patient is run within")+" "+CardApproval.DAYS_OFFERED+" "+Lan.g(LAN,"days."));
			msgBoxCopyPaste.ShowDialog(owner);
		}

		///<summary>The question about one approval, the same with the ledger saved through the OpenPMS API or not. textPossible: the payment that may be it already, which only the API names.</summary>
		private static DialogResult AskOne(IWin32Window? owner,CardApproval cardApproval,string textPossible="") {
			if(textPossible!="") {
				return CardRunL.Show(owner,GetText(cardApproval)+"\r\n\r\n"+textPossible+"\r\n\r\n"
					+Lan.g(LAN,"Yes asks whether it is this one, and no card is run. No if it is taken care of in another way: the program doesn't ask about it again. Cancel runs no card."),MessageBoxButtons.YesNoCancel);
			}
			return CardRunL.Show(owner,GetText(cardApproval)+"\r\n\r\n"+Lan.g(LAN,"No payment of this patient has this number. Save it now?")+"\r\n\r\n"
				+Lan.g(LAN,"Yes saves it, and no card is run. No if it is taken care of in another way: the program doesn't ask about it again. Cancel runs no card."),MessageBoxButtons.YesNoCancel);
		}

		///<summary>AskOpen with the ledger saved through the OpenPMS API, which keeps the approvals and writes the payment itself. What this computer still keeps for the API goes first. actionSaved gets the
		///payment that was written. False: nothing may be run now.</summary>
		public static bool AskOpenRouted(IWin32Window? owner,long patNum,Action<long>? actionSaved=null) {
			HashSet<long> hashSetNumsReadAgain=new HashSet<long>();
			bool? isAllowed;
			do {
				isAllowed=AskOpenOnce(owner,patNum,actionSaved,hashSetNumsReadAgain);
			} while(isAllowed==null);
			return isAllowed.Value;
		}

		///<summary>Null: somebody else has answered one of them meanwhile, so the list has to be read and asked about again; once for each at most.</summary>
		private static bool? AskOpenOnce(IWin32Window? owner,long patNum,Action<long>? actionSaved,HashSet<long> hashSetNumsReadAgain) {
			List<CardTransaction> listCardTransactions;
			try {
				Cursor.Current=Cursors.WaitCursor;
				CardRunL.SendKept(owner);
				listCardTransactions=CardTransactionCalls.GetOpenApprovals(patNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-LEDGER: the open approvals of patient "+patNum+" were not read: "+ex.ToLogLine());
				CardRunL.Show(owner,Lan.g(LAN,"The card was not run: the OpenPMS API could not be asked whether an approved card transaction of this patient still has no payment. Try again.")
					+"\r\n\r\n"+LedgerCalls.GetUserText(ex));
				return false;
			}
			finally {
				Cursor.Current=Cursors.Default;
			}
			foreach(CardTransaction cardTransaction in listCardTransactions) {
				CardApproval cardApproval=CardApproval.FromCardTransaction(cardTransaction);
				if(cardTransaction.AccountState==CardTransactionCalls.AccountStateUnfinished) {
					OfferCardTransactions(owner,cardTransaction,GetText(cardApproval)+"\r\n\r\n"+Lan.g(LAN,"The server is putting it on the account. No card is run now: try again in a minute."));
					return false;
				}
				DialogResult dialogResult=AskOne(owner,cardApproval,cardTransaction.PossiblePayNum>0 ? FuncGetPossible(cardTransaction) : "");
				if(dialogResult==DialogResult.Yes && cardTransaction.PossiblePayNum>0) {
					FuncSettle(owner,cardTransaction);//the payment beside it, to be linked, or to have one written after all
					return false;
				}
				if(dialogResult!=DialogResult.Yes && dialogResult!=DialogResult.No) {
					return false;
				}
				bool? isSettled=TrySettle(owner,cardTransaction,cardApproval,dialogResult==DialogResult.Yes ? CardTransactionCalls.SettleWrite : CardTransactionCalls.SettleNoPayment,
					hashSetNumsReadAgain,out CardTransaction? cardTransactionSettled);
				if(isSettled!=true) {
					return isSettled;
				}
				if(dialogResult==DialogResult.Yes) {
					string unallocated=CardListText.GetUnallocated(cardTransactionSettled!,CardRunL.GetName);
					CardRunL.Show(owner,Lan.g(LAN,"It is on the account now, as a payment of its own. No card was run.")+(unallocated=="" ? "" : "\r\n\r\n"+unallocated));
					actionSaved?.Invoke(cardTransactionSettled!.PayNum??0);
					return false;
				}
			}
			return true;
		}

		///<summary>Null: it was answered otherwise meanwhile, and that is said.</summary>
		private static bool? TrySettle(IWin32Window? owner,CardTransaction cardTransaction,CardApproval cardApproval,string action,HashSet<long> hashSetNumsReadAgain,
			out CardTransaction? cardTransactionSettled)
		{
			cardTransactionSettled=null;
			try {
				Cursor.Current=Cursors.WaitCursor;
				cardTransactionSettled=CardTransactionCalls.Settle(cardTransaction,cardTransaction.CardTransactionNum,action,"",null,0,CardRunL.Ask);
				return true;
			}
			catch(ApiException ex) {
				Cursor.Current=Cursors.Default;
				if(ex.Code==CardTransactionCalls.CodeState && hashSetNumsReadAgain.Add(cardTransaction.CardTransactionNum)) {
					CardRunL.Show(owner,GetText(cardApproval)+"\r\n\r\n"+LedgerCalls.GetUserText(ex)+"\r\n\r\n"+Lan.g(LAN,"What is still open is read again now."));
					return null;
				}
				if(!(ex is ApiConfirmDeclinedException)) {
					OfferCardTransactions(owner,cardTransaction,GetText(cardApproval)+"\r\n\r\n"+LedgerCalls.GetUserText(ex)+"\r\n\r\n"+Lan.g(LAN,"No card was run."));
				}
				return false;
			}
			finally {
				Cursor.Current=Cursors.Default;
			}
		}

		private static void OfferCardTransactions(IWin32Window? owner,CardTransaction cardTransaction,string text) {
			if(CardRunL.Show(owner,text+" "+Lan.g(LAN,"Open Card Transactions to look at it?"),MessageBoxButtons.YesNo)==DialogResult.Yes) {
				FuncShowCardTransactions(owner,cardTransaction.CardTransactionNum);
			}
		}

		///<summary>Before a patient's card is run, voided or refunded: the approvals of the last 30 days (CardApproval.DAYS_OFFERED) that no payment has. False: nothing may be run now, because one was stored instead, the user stopped,
		///or the database can't say. funcStore stores one and returns whether it could.</summary>
		public static bool AskOpen(IWin32Window? owner,long patNum,Func<CardApproval,bool> funcStore) {
			List<CardApproval> listCardApprovals;
			try {
				listCardApprovals=CardApproval.GetOpen(patNum);
			}
			catch(Exception ex) {
				CardApproval.WriteToLogFile("Approvals not read ("+ex.GetType().Name+"), patient "+patNum);
				CardRunL.Show(owner,Lan.g(LAN,"The card was not run: the database could not be asked whether an approved card transaction of this patient still has no payment. Try again."));
				return false;
			}
			return Ask(owner,patNum,listCardApprovals,funcStore);
		}

		///<summary>AskOpen for these.</summary>
		public static bool Ask(IWin32Window? owner,long patNum,List<CardApproval> listCardApprovals,Func<CardApproval,bool> funcStore) {
			foreach(CardApproval cardApproval in listCardApprovals) {
				DialogResult dialogResult=AskOne(owner,cardApproval);
				if(dialogResult==DialogResult.Yes) {
					funcStore(cardApproval);
					return false;
				}
				if(dialogResult!=DialogResult.No) {
					return false;
				}
				CardApproval.TryWriteTerminalLine(patNum,cardApproval.GetSettledText(),cardApproval.PayNum);
			}
			return true;
		}

		///<summary>AskOpen for the windows that void or refund a stored payment, which can store only that.</summary>
		public static bool AskOpenGivenBack(Form owner,long patNum) {
			if(LedgerCalls.IsOn()) {
				return AskOpenRouted(owner,patNum);
			}
			return AskOpen(owner,patNum,cardApproval => {
				Payment? payment=cardApproval.IsOfPayment ? Payments.GetPayment(cardApproval.PayNum) : null;
				if(payment==null) {
					MessageBox.Show(owner,Lan.g(LAN,"Open a new payment of this patient and press the card company's button: the program offers there to save it."));
					return false;
				}
				return Store(owner,cardApproval,() => StoreGivenBack(owner,cardApproval,payment));
			});
		}

		///<summary>The void or refund of a stored payment, as another payment. What an earlier try has stored of it is completed, not stored twice.</summary>
		public static void StoreGivenBack(IWin32Window owner,CardApproval cardApproval,Payment payment) {
			List<PaySplit> listPaySplits=PaySplits.GetForPayment(payment.PayNum);
			List<PrepaymentReturn> listReturns=new List<PrepaymentReturn>();
			long payNumStored=cardApproval.GetPayNumStored(payment);
			Payment paymentVoid=payNumStored!=0 ? Payments.FinishVoidPayment(payment,listPaySplits,payNumStored,listReturns)
				: Payments.InsertVoidPayment(payment,listPaySplits,cardApproval.Receipt,cardApproval.Answer,cardApproval.Source,payAmt:(double)cardApproval.Amount,listReturns:listReturns);
			LogStored(cardApproval,paymentVoid.PayNum);
			if(cardApproval.Kind==CardApproval.KindVoid) {
				CardVoidL.MakeAccountingTransaction(payment.PayNum,paymentVoid);
			}
			SecurityLogs.MakeLogEntry(EnumPermType.PaymentCreate,paymentVoid.PatNum,RecordReferenceText.Of(RecordKind.Patient,paymentVoid.PatNum)+", "+paymentVoid.PayAmt.ToStringNetFx("c"));
			FormPayment.ShowReturned(owner,listReturns);
		}

		///<summary>What a card company's window does after the answer (the signature, the receipt, the saved card): whatever fails there, the approval still reaches the payment, and staff are told.
		///False when it failed.</summary>
		public static bool TryAfterApproval(string textFailed,Action action) {
			try {
				action();
				return true;
			}
			catch(Exception ex) {
				CardApproval.WriteToLogFile("Failed after an approval ("+ex.GetType().Name+", "+ex.TargetSite?.Name+")");
				FriendlyException.Show(textFailed,ex);
				return false;
			}
		}

		///<summary>The line that closes the approval.</summary>
		public static void LogStored(CardApproval cardApproval,long payNum) {
			CardApproval.TryWriteTerminalLine(cardApproval.PatNum,cardApproval.GetStoredText(payNum),cardApproval.PayNum);
		}
	}
}

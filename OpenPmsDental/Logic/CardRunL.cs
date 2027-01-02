// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.2): a card transaction of any window with the ledger saved through the OpenPMS API: started before the card company is asked, and recorded with its
// answer. An approval that the API does not have yet stays with the window and on this computer, staff are told, and it is sent again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;

namespace OpenPmsDental {
	public static partial class CardRunL {
		private const string LAN="CardRunL";
		///<summary>Tests only: the user's answer to a message, in place of the message.</summary>
		public static Func<string,MessageBoxButtons,DialogResult>? FuncShowOverride;
		///<summary>Tests only: in place of the window Card Transactions.</summary>
		public static Action<long>? ActionOpenOverride;
		///<summary>Tests only: a patient's name without a database.</summary>
		public static Func<long,string>? FuncGetNameOverride;

		internal static DialogResult Show(IWin32Window? owner,string text,MessageBoxButtons messageBoxButtons=MessageBoxButtons.OK,
			MessageBoxDefaultButton messageBoxDefaultButton=MessageBoxDefaultButton.Button1)
		{
			return FuncShowOverride!=null ? FuncShowOverride(text,messageBoxButtons) : MessageBox.Show(owner,text,"",messageBoxButtons,MessageBoxIcon.None,messageBoxDefaultButton);
		}

		///<summary>Null when the card must not be run: refused by the API, not reached, or a question answered with No. The reason is shown. The results of this computer that the API does not have yet go
		///first.</summary>
		public static CardRun? Start(IWin32Window? owner,CardStart cardStart) {
			try {
				Cursor.Current=Cursors.WaitCursor;
				SendKept(owner);
				CardRun cardRun=CardTransactionCalls.Start(cardStart,Ask);
				return IsRunAllowed(owner,cardRun) && TryAskLogin(owner,cardRun) ? cardRun : null;
			}
			catch(ApiException ex) {
				if(ex is ApiConfirmDeclinedException) {
					return null;
				}
				string text=LedgerCalls.GetUserText(ex)+CardWaitL.GetAgainText(ex,TimeProvider.System)+"\r\n\r\n"+Lan.g(LAN,"The card was not run.");
				if(ex.Code!=CardTransactionCalls.CodeOpen || ex.CardTransactionNum==0) {
					Show(owner,text);
					return null;
				}
				if(Show(owner,text+" "+Lan.g(LAN,"Open Card Transactions to settle the other one?"),MessageBoxButtons.YesNo)==DialogResult.Yes) {
					OpenCardTransactions(owner,ex.CardTransactionNum);
				}
				return null;
			}
			finally {
				Cursor.Current=Cursors.Default;
			}
		}

		///<summary>READS-PAYMENTS P11: the card company's login, when this computer sends the transaction and the settings don't have it. False: nothing was sent, which the API knows and the user was told.</summary>
		private static bool TryAskLogin(IWin32Window? owner,CardRun cardRun) {
			if(CardLogins.IsWithoutSender(cardRun)) {
				Record(owner,cardRun,new CardOutcome(CardOutcome.NotSent));
				Show(owner,Lan.g(LAN,"Card payments through this company are not switched over to the OpenPMS API yet:")+" "+CardListText.GetCompanyName(cardRun.Start.Source.ToString())+". "
					+Lan.g(LAN,"Ask the administrator to switch them over in its settings.")+"\r\n\r\n"+Lan.g(LAN,"The card was not run."));
				return false;
			}
			Program? program=CardLogins.GetLinkToAsk(cardRun);
			if(program==null) {
				return true;
			}
			cardRun.Login=ProgramLinkCredentialsL.ShowForRun(program,cardRun.Start.ClinicNum,cardRun.CardTransactionNum);
			if(cardRun.Login!=null) {
				return true;
			}
			Record(owner,cardRun,new CardOutcome(CardOutcome.NotSent));
			return false;
		}

		///<summary>cardTransactionNum: the one to show, 0 for none.</summary>
		private static void OpenCardTransactions(IWin32Window? owner,long cardTransactionNum) {
			if(ActionOpenOverride!=null) {
				ActionOpenOverride(cardTransactionNum);
				return;
			}
			using FormCardTransactions formCardTransactions=new FormCardTransactions { CardTransactionNumShown=cardTransactionNum };
			formCardTransactions.ShowDialog(owner);
		}

		///<summary>Sends the results of this computer that the API does not have yet. Staff are told once when a card was to be saved with one, whose token is never kept, and when the API refused one for
		///good.</summary>
		public static void SendKept(IWin32Window? owner) {
			List<KeptResultSent> listToTell=new List<KeptResultSent>();
			List<KeptResultRefused> listRefused=new List<KeptResultRefused>();
			using(new WaitCursor()) {
				CardResultsKept.SendAll(listToTell,listRefused);
			}
			Tell(owner,listToTell,listRefused);
		}

		///<summary>What staff have to know of the answers that were sent.</summary>
		public static void Tell(IWin32Window? owner,List<KeptResultSent> listToTell,List<KeptResultRefused> listRefused) {
			foreach(KeptResultRefused keptResultRefused in listRefused) {
				Show(owner,GetRefusedText(keptResultRefused));
			}
			foreach(KeptResultSent keptResultSent in listToTell) {
				Show(owner,GetSentText(keptResultSent));
			}
		}

		///<summary>For a message that is told only once: when the name can't be read, for the server went away in between, the patient's number, by which staff find them. Never throws.</summary>
		internal static string GetName(long patNum) {
			if(patNum==0) {
				return "";
			}
			try {
				return FuncGetNameOverride!=null ? FuncGetNameOverride(patNum) : Patients.GetLim(patNum).GetNameFL();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Card answers: the name of patient "+patNum+" could not be read: "+ex.GetType().Name);
				return Lan.g(LAN,"patient number")+" "+patNum;
			}
		}

		///<summary>What staff do with an approval that the API will never take: everything they need to enter it by hand.</summary>
		private static string GetRefusedText(KeptResultRefused keptResultRefused) {
			string what;
			string action=Lan.g(LAN,"Enter it by hand in the patient's account, without running the card, and put the card company's number into the note.");
			switch(keptResultRefused.Kind) {
				case CardKinds.Void:
					what=Lan.g(LAN,"The card transaction was voided, and the void is not on the account.");
					break;
				case CardKinds.Refund:
					what=Lan.g(LAN,"The money was given back to the card, and the refund is not on the account.");
					break;
				case CardKinds.Authorize:
					what=Lan.g(LAN,"The amount is held on the card, and that is not recorded.");
					action=Lan.g(LAN,"Look it up at the card company, and void or charge it there.");
					break;
				case CardKinds.SaveCard:
					what=Lan.g(LAN,"The card company has stored the card, and it is not saved with the patient.");
					action=Lan.g(LAN,"Add it again in Credit Card Manage.");
					break;
				default:
					what=Lan.g(LAN,"The card was charged, and the payment is not on the account.");
					break;
			}
			string text=what+" "+Lan.g(LAN,"The OpenPMS API does not take it:")+" "+keptResultRefused.Reason+"\r\n\r\n";
			string name=GetName(keptResultRefused.PatNum);
			if(name!="") {
				text+=name+"\r\n";
			}
			if(keptResultRefused.Amount!=null) {
				text+=keptResultRefused.Amount.Value.ToString("c")+", ";
			}
			text+=CardListText.GetCompanyName(keptResultRefused.Source)+", "+Lan.g(LAN,"number")+" "+keptResultRefused.Number;
			if(keptResultRefused.DateTimeAnswered.Year>1880) {
				text+=", "+keptResultRefused.DateTimeAnswered.ToShortDateString()+" "+keptResultRefused.DateTimeAnswered.ToShortTimeString();
			}
			return text+"\r\n\r\n"+Lan.g(LAN,"Do not run the card again.")+" "+action+" "+Lan.g(LAN,"It stays under To settle in Tools, Card Transactions, on this computer.");
		}

		///<summary>An answer that was recorded later, and what staff have to know of it.</summary>
		private static string GetSentText(KeptResultSent keptResultSent) {
			CardTransaction cardTransaction=keptResultSent.Recorded;
			long patNum=cardTransaction.PatNum??0;
			string name=GetName(patNum);
			string amount=(cardTransaction.AmountApproved??cardTransaction.Amount??0).ToString("c");
			string text;
			if(cardTransaction.Kind==CardKinds.SaveCard) {
				return Lan.g(LAN,"The card company stored a card for")+" "+name+", "+Lan.g(LAN,"but it could not be saved with the patient. Add it again in Credit Card Manage.");
			}
			if(cardTransaction.AccountState==CardTransactionCalls.AccountStateNeedsPerson) {
				text=Lan.g(LAN,"A card transaction of")+" "+amount+" "+Lan.g(LAN,"for")+" "+name+" "+Lan.g(LAN,"was approved earlier. It is not on the account: someone has to check it first. An alert says so.");
			}
			else {
				text=Lan.g(LAN,"A card transaction of")+" "+amount+" "+Lan.g(LAN,"for")+" "+name+" "+Lan.g(LAN,"was approved earlier and could not be recorded then. It is recorded now.");
			}
			if(!keptResultSent.HasTexts) {
				text+=" "+Lan.g(LAN,"The card company's note and the receipt are not on it.");
			}
			string unallocated=CardListText.GetUnallocated(cardTransaction,GetName);
			if(unallocated!="") {
				text+="\r\n\r\n"+unallocated;
			}
			return keptResultSent.IsCardMissing ? text+"\r\n\r\n"+Lan.g(LAN,"The card was not saved with the patient. Add it again in Credit Card Manage.") : text;
		}

		///<summary>The API's question about the same amount in the program's own words; any other as the ledger's windows ask it.</summary>
		public static string? Ask(ApiQuestion apiQuestion) {
			if(apiQuestion.Code==CardWait.CodePageMayBePaid) {
				return Show(null,CardWaitL.GetPageMayBePaidText(),MessageBoxButtons.YesNo,MessageBoxDefaultButton.Button2)==DialogResult.Yes ? LedgerCalls.Yes : null;
			}
			if(apiQuestion.Code!=CardTransactionCalls.CodeSameAmountToday) {
				return LedgerL.Ask(apiQuestion);
			}
			return Show(null,CardSameAmountL.GetText(),MessageBoxButtons.YesNo,MessageBoxDefaultButton.Button2)==DialogResult.Yes ? LedgerCalls.Yes : null;
		}

		///<summary>Records the card company's answer. False when the API does not have it yet: for an approval the user was asked to try again and stopped; the window keeps cardRun and tries again
		///(RecordAgain), and this computer keeps the answer in any case.</summary>
		public static bool Record(IWin32Window? owner,CardRun cardRun,CardOutcome cardOutcome) {
			if(!cardRun.IsRecordedHere(cardOutcome)) {//recorded there; what became of it was shown (RunByServer)
				return cardRun.Recorded==null || TellRecorded(owner,cardRun);
			}
			ApiException? exception;
			bool isRecorded;
			using(new WaitCursor()) {
				isRecorded=CardTransactionCalls.TryRecord(cardRun,cardOutcome,out exception);
			}
			return isRecorded ? TellRecorded(owner,cardRun) : AskUntilRecorded(owner,cardRun,exception);
		}

		public static bool RecordAgain(IWin32Window? owner,CardRun cardRun) {
			ApiException? exception;
			bool isRecorded;
			using(new WaitCursor()) {
				isRecorded=CardTransactionCalls.TryRecordAgain(cardRun,out exception);
			}
			return isRecorded ? TellRecorded(owner,cardRun) : AskUntilRecorded(owner,cardRun,exception);
		}

		private static bool AskUntilRecorded(IWin32Window? owner,CardRun cardRun,ApiException? exception) {
			if(cardRun.Outcome!.Result!=CardOutcome.Approved) {
				return false;//no money moved, or nobody knows: the window has told staff what to do, and the answer goes with the next card
			}
			if(cardRun.Refused!=null) {
				Show(owner,GetRefusedText(cardRun.Refused));
				return false;
			}
			while(Show(owner,GetNotRecordedText(cardRun)+"\r\n\r\n"+(exception==null ? "" : LedgerCalls.GetUserText(exception)+"\r\n\r\n")+Lan.g(LAN,"Try to record it again now?"),
				MessageBoxButtons.YesNo)==DialogResult.Yes)
			{
				bool isRecorded;
				using(new WaitCursor()) {
					isRecorded=CardTransactionCalls.TryRecordAgain(cardRun,out exception);
				}
				if(isRecorded) {
					return TellRecorded(owner,cardRun);
				}
				if(cardRun.Refused!=null) {
					Show(owner,GetRefusedText(cardRun.Refused));
					return false;
				}
			}
			return false;
		}

		public static string GetNotRecordedText(CardRun cardRun) {
			return GetNotRecordedText(cardRun.Start.Kind);
		}

		///<summary>kind: as in CardKinds. The same words with the ledger saved by the program (CardApprovalL).</summary>
		public static string GetNotRecordedText(string kind) {
			switch(kind) {
				case CardKinds.Void:
					return Lan.g(LAN,"The card transaction was voided. The void is not recorded yet. Do not void it again.");
				case CardKinds.Refund:
					return Lan.g(LAN,"The money was given back to the card. The refund is not recorded yet. Do not run the card again.");
				case CardKinds.Authorize:
					return Lan.g(LAN,"The amount is held on the card. That is not recorded yet. Do not run the card again.");
				case CardKinds.SaveCard:
					return Lan.g(LAN,"The card company has stored the card. It is not saved with the patient yet.");
				default:
					return Lan.g(LAN,"The card was charged. The payment is not recorded yet. Do not run the card again.");
			}
		}

		///<summary>What staff have to know of a recorded answer. Always true.</summary>
		private static bool TellRecorded(IWin32Window? owner,CardRun cardRun) {
			CardTransaction cardTransaction=cardRun.Recorded!;
			if(cardTransaction.AccountState==CardTransactionCalls.AccountStateNeedsPerson) {
				Show(owner,Lan.g(LAN,"The card company approved this transaction, but it is not on the account: someone has to check it first. An alert says so. Do not run the card again.")
					+"\r\n\r\n"+Lan.g(LAN,"Card transaction")+" "+cardRun.Reference);
				return true;
			}
			string unallocated=CardListText.GetUnallocated(cardTransaction,GetName);
			if(unallocated!="") {
				Show(owner,unallocated);
			}
			if((cardRun.Outcome!.CardToSave!=null || (cardRun.IsByServer && cardRun.Start.CreditCardNum==0 && (cardRun.Start.SaveCardChosen || cardRun.Start.Kind==CardKinds.SaveCard))) && cardTransaction.IsCardSaved!=true) {
				Show(owner,Lan.g(LAN,"The card could not be saved with the patient. Add it again in Credit Card Manage."));
			}
			if(cardTransaction.AccountingTransactionSkipped==true) {
				Show(owner,cardRun.Start.Kind==CardKinds.Void
					? Lan.g("CardVoidL","The void has gone through, so it is saved, but its accounting transaction could not be made. Do that by hand in Accounting.")
					: Lan.g("FormPayment","The card transaction has gone through, so the payment is saved, but its accounting transaction could not be made or changed. Do that by hand in "
						+"Accounting."));
			}
			return true;
		}

		///<summary>When a window closes, or at the end of a run, a transaction that was sent and has no result yet: nobody knows it.</summary>
		public static void RecordUnknown(IWin32Window? owner,CardRun cardRun,bool isShown) {
			if(cardRun.IsByServer) {
				return;
			}
			Record(owner,cardRun,new CardOutcome(CardOutcome.Unknown));
			if(isShown) {
				Show(owner,Lan.g(LAN,"Nobody knows whether this card transaction went through. Check with the card company before you run the card again. An alert says so.")+"\r\n\r\n"
					+Lan.g(LAN,"Card transaction")+" "+cardRun.Reference);
			}
		}

		#region X-Web
		///<summary>A void or a return through X-Web. funcRun asks X-Web; its own row stays the program's, the payment is the API's. Null when it was not done, which is shown. creditCard: the card of a
		///return, whose renewed expiration or number is saved with it. isPositive: the void of a refund.</summary>
		public static XWebResponse? RunXWeb(IWin32Window? owner,CardStart cardStart,Func<XWebResponse>? funcRun,bool isPositive=false,CreditCard? creditCard=null) {
			CardRun? cardRun=Start(owner,cardStart);
			if(cardRun==null) {
				return null;
			}
			if(cardRun.IsByServer) {//X-Web's row, the card and the payment are the server's
				if(RunByServer(owner,cardRun).Result!=CardServerResult.Approved) {
					return null;
				}
				Record(owner,cardRun,cardRun.Outcome!);
				return new XWebResponse { PatNum=cardStart.PatNum,PaymentNum=cardRun.Recorded!.PayNum??0,TransactionID=cardRun.Recorded.TransactionID??"",Amount=(double)(cardRun.Recorded.AmountApproved??0) };
			}
			XWebResponse xWebResponse;
			try {
				xWebResponse=funcRun!();//null: Start refused what the server doesn't send
			}
			catch(Exception ex) {
				string result=GetResult(ex);
				Record(owner,cardRun,new CardOutcome(result));
				Show(owner,ex.Message);
				if(result==CardOutcome.Unknown) {
					Show(owner,Lan.g(LAN,"Nobody knows whether this card transaction went through. Check with the card company before you run the card again. An alert says so."));
				}
				return null;
			}
			CreditCard? creditCardChanged=creditCard?.Copy();
			CardOutcome cardOutcome=new CardOutcome(CardOutcome.Approved) { TransactionID=xWebResponse.TransactionID??"",Amount=(decimal)Math.Abs(xWebResponse.Amount),
				PayNote=xWebResponse.GetFormattedNote(isPositive),ProcessorNote=xWebResponse.GetFormattedNote(isPositive),XWebResponseNum=xWebResponse.XWebResponseNum,
				CardToSave=creditCardChanged!=null && XWebs.ApplyDeclineMinimizer(creditCardChanged,xWebResponse) ? creditCardChanged : null };
			Record(owner,cardRun,cardOutcome);
			return xWebResponse;
		}

		///<summary>A void or a return that X-Web did not answer with a yes, with the ledger saved by the program. A clear no and a call that was never sent say so; anything else may have gone through:
		///that is said too, and written into the Audit Trail for the person who checks it.</summary>
		public static void ShowXWebNotDone(IWin32Window? owner,long patNum,string transaction,double amount,string reference,Exception exception,long payNum=0,string? transactionId=null) {
			if(CardAnswer.OfException(exception)!=CardAnswerKind.Unknown) {
				Show(owner,exception.Message);
				return;
			}
			CardChargeDoubt cardChargeDoubt=new CardChargeDoubt("X-Web",transaction,(decimal)Math.Abs(amount),"",reference,"");
			OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.Enter(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="CardOutcomeUnknown",PatNum=patNum,Transaction=transaction=="refund" ? "Refund" : "Void",Amount=(decimal)Math.Abs(amount),
				PayNum=payNum==0 ? (long?)null : payNum,Reference=payNum==0 ? OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.ToReference(transactionId) : null },
				() => SecurityLogs.MakeLogEntry(EnumPermType.CreditCardTerminal,patNum,cardChargeDoubt.GetLogText()));
			Show(owner,(exception is CardAnswerUnknownException ? exception.Message : cardChargeDoubt.GetLogText())
				+"\r\n\r\n"+Lan.g(LAN,"Check with the card company before you run the card again."));
		}

		///<summary>What an X-Web call that failed leaves: refused by X-Web, not sent, or not known.</summary>
		public static string GetResult(Exception exception) {
			CardAnswerKind? cardAnswerKind=CardAnswer.OfException(exception);
			if(cardAnswerKind==CardAnswerKind.NotSent) {
				return CardOutcome.NotSent;
			}
			if(cardAnswerKind==CardAnswerKind.Refused) {
				return CardOutcome.Declined;
			}
			if(!(exception is ODException oDException)) {
				return CardOutcome.Unknown;
			}
			switch((ODException.ErrorCodes)oDException.ErrorCode) {
				case ODException.ErrorCodes.XWebDTGFailed:
					return CardOutcome.Declined;
				case ODException.ErrorCodes.OtkArgsInvalid:
				case ODException.ErrorCodes.XWebProgramProperties:
				case ODException.ErrorCodes.MaxRequestDataExceeded:
					return CardOutcome.NotSent;
				default:
					return CardOutcome.Unknown;
			}
		}
		#endregion X-Web

		private sealed class WaitCursor:IDisposable {
			public WaitCursor() {
				Cursor.Current=Cursors.WaitCursor;
			}

			public void Dispose() {
				Cursor.Current=Cursors.Default;
			}
		}
	}
}

// The card windows (docs/specs/api-card-windows.md): what staff see while the server runs a charge at a terminal, and the words of the questions around it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public static class CardWaitL {
		private const string LAN="CardWaitL";
		///<summary>Tests only: waits in place of the window.</summary>
		public static Action<CardWait>? ActionWaitOverride;

		///<summary>Has the server run it and waits, with a window that staff may close: then the server goes on by itself (CardServerEnd.IsLeft).</summary>
		public static CardServerEnd Run(IWin32Window? owner,CardRun cardRun) {
			using CardWait cardWait=new CardWait(cardRun,TimeProvider.System);
			Cursor.Current=Cursors.WaitCursor;
			try {
				if(!cardWait.TryStart(CardRunL.Ask,"",CardLeave.StoppedWaiting,out CardServerEnd? cardServerEnd)) {
					return cardServerEnd!;
				}
			}
			finally {
				Cursor.Current=Cursors.Default;
			}
			if(!cardWait.IsAtEnd()) {
				if(ActionWaitOverride!=null) {
					ActionWaitOverride(cardWait);
				}
				else {
					using FormCardWait formCardWait=new FormCardWait(cardWait);
					formCardWait.ShowDialog(owner);
				}
			}
			return cardWait.GetEnd();
		}

		///<summary>Before a page is closed that can still be paid on. False: it stays open. isVoid: what becomes of a payment that is made on it all the same.</summary>
		public static bool AskClosePage(IWin32Window? owner,CardWait cardWait,out bool isVoid) {
			isVoid=false;
			if(!cardWait.CanChooseVoid) {
				return true;
			}
			CardStart cardStart=cardWait.Run.Start;
			bool isOnlyTold=cardStart.ClaimPaymentCarrier!="" || cardStart.Kind==CardKinds.Authorize;
			DialogResult dialogResult=CardRunL.Show(owner,Lan.g(LAN,"The payment form closes. What if it was paid just now?")+"\r\n\r\n"
				+(isOnlyTold ? Lan.g(LAN,"Yes: it stays, and an alert says so.") : Lan.g(LAN,"Yes: the payment is entered, and an alert says so."))+"\r\n"
				+Lan.g(LAN,"No: it is voided, and an alert says so.")+"\r\n"+Lan.g(LAN,"Cancel: the form stays open."),MessageBoxButtons.YesNoCancel);
			isVoid=dialogResult==DialogResult.No;
			return dialogResult!=DialogResult.Cancel;
		}

		///<summary>Leaves it, with a second try when no answer comes; then the server goes on by itself.</summary>
		public static void Leave(CardWait cardWait,CardLeave cardLeave,bool isVoid) {
			Cursor.Current=Cursors.WaitCursor;
			if(!cardWait.TryLeave(cardLeave,isVoid,out _) && !cardWait.TryLeave(cardLeave,isVoid,out _)) {
				cardWait.Abandon();
			}
			Cursor.Current=Cursors.Default;
		}

		///<summary>How far it is. A word of a newer API shows the last text: null.</summary>
		public static string? GetStatus(CardTransaction? cardTransaction) {
			if(cardTransaction?.State==CardOutcome.Approved) {
				return Lan.g(LAN,"Approved. The payment is being written...");
			}
			switch(cardTransaction?.Progress) {
				case null:
				case "":
				case "Sending":
					return Lan.g(LAN,"The server asks the card company...");
				case "AtTerminal":
					return Lan.g(LAN,"Waiting for the customer at the terminal...");
				case "LookingUp":
					return Lan.g(LAN,"Asking the card company what became of it...");
				default:
					return null;
			}
		}

		///<summary>After a refusal because the same charge is still open: when it can be tried again; "" when only a person can end the other one.</summary>
		public static string GetAgainText(ApiException apiException,TimeProvider timeProvider) {
			if(apiException.Code!=CardTransactionCalls.CodeOpen || !(apiException.RetryAfterSeconds>0)) {
				return "";
			}
			DateTime dateTime=timeProvider.GetLocalNow().DateTime.AddSeconds(apiException.RetryAfterSeconds.Value+59);//the next whole minute: never too early
			return " "+Lan.g(LAN,"It can be tried again at")+" "+dateTime.ToShortTimeString()+".";
		}

		public static string GetPageMayBePaidText() {
			return Lan.g(LAN,"A card form for the same amount was closed a short time ago, and it can still be paid. If it is, the card is charged twice, and both payments are entered.")+"\r\n\r\n"
				+Lan.g(LAN,"Charge the card again all the same?");
		}
	}
}

// The card windows (docs/specs/api-card-windows.md): Global Payments V1's own page for a transaction that the OpenPMS API runs: a charge, an authorization, a card to save. The server knows the end by
// itself: what the page's return brings is not read here, and the program asks the card company nothing.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase.Controls;
using CodeBase.VendorDirect;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public static class CardPageL {
		///<summary>Tests only: shows the page in place of the window, and answers how it ended.</summary>
		public static Func<CardWait,EdgeExpressPayPageEnd>? FuncShowOverride;

		///<summary>What became of it; an approval is recorded in cardRun, and staff have read what they have to know. clinicNum: whose return settings count.</summary>
		public static CardServerEnd Run(IWin32Window? owner,CardRun cardRun,long clinicNum) {
			using CardWait cardWait=new CardWait(cardRun,TimeProvider.System);
			using EdgeExpressPayPageSession payPageSession=FuncShowOverride!=null ? new EdgeExpressPayPageSession { ReturnUrl="" } : EdgeExpressL.BeginPayPage(clinicNum);
			if(!TryStart(cardWait,payPageSession.ReturnUrl,out CardServerEnd? cardServerEnd)) {
				return CardRunL.Finish(owner,cardRun,cardServerEnd!);
			}
			if(!cardWait.IsAtEnd()) {
				Show(owner,cardWait,payPageSession);
			}
			return CardRunL.Finish(owner,cardRun,cardWait.GetEnd());
		}

		///<summary>Before a page is shown: true, and it is there (CardWait.Page) or at its end already. False: nothing was run.</summary>
		internal static bool TryStart(CardWait cardWait,string returnUrl,out CardServerEnd? cardServerEnd) {
			Cursor.Current=Cursors.WaitCursor;
			try {
				bool isStarted=cardWait.TryStart(CardRunL.Ask,returnUrl,CardLeave.NotShown,out cardServerEnd);
				if(isStarted && cardWait.Page==null && !cardWait.IsAtEnd()) {//the answer was lost: the same call answers the page once more
					isStarted=cardWait.TryStart(CardRunL.Ask,returnUrl,CardLeave.NotShown,out cardServerEnd);
				}
				return isStarted;
			}
			finally {
				Cursor.Current=Cursors.Default;
			}
		}

		private static void Show(IWin32Window? owner,CardWait cardWait,EdgeExpressPayPageSession payPageSession) {
			VendorUrlProblem vendorUrlProblem=VendorUrlPolicy.Check(cardWait.Page?.Url);
			if(vendorUrlProblem!=VendorUrlProblem.None) {
				CardWaitL.Leave(cardWait,CardLeave.NotShown,isVoid:false);
				CardRunL.Show(owner,Lan.g("CardPageL","The payment form could not be opened. Nothing was charged."));
				return;
			}
			TaskCompletionSource taskCompletionSource=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			_=cardWait.Watch(null,() => taskCompletionSource.TrySetResult());
			while(true) {
				bool isInBrowser=false;
				EdgeExpressPayPageEnd payPageEnd=FuncShowOverride!=null ? FuncShowOverride(cardWait) : ShowWindow(owner,cardWait,payPageSession,taskCompletionSource.Task,out isInBrowser);
				if(cardWait.IsAtEnd()) {
					return;
				}
				CardLeave cardLeave=isInBrowser ? CardLeave.InBrowser : CardLeave.Closed;
				switch(payPageEnd) {
					case EdgeExpressPayPageEnd.Failed:
						CardWaitL.Leave(cardWait,CardLeave.NotShown,isVoid:false);
						return;
					case EdgeExpressPayPageEnd.Closed:
						if(!CardWaitL.AskClosePage(owner,cardWait,out bool isVoid)) {
							continue;//the same page once more
						}
						CardWaitL.Leave(cardWait,cardLeave,isVoid);
						return;
					default://the customer has finished, or the page's time is over: the server asks the card company
						if(CardWaitL.ActionWaitOverride!=null) {
							CardWaitL.ActionWaitOverride(cardWait);
							return;
						}
						using(FormCardWait formCardWait=new FormCardWait(cardWait,cardLeave)) {
							formCardWait.ShowDialog(owner);
						}
						return;
				}
			}
		}

		///<summary>In the program's own window; in the computer's browser where that cannot start. taskEnd: the server knows the end, and the window closes.</summary>
		private static EdgeExpressPayPageEnd ShowWindow(IWin32Window? owner,CardWait cardWait,EdgeExpressPayPageSession payPageSession,Task taskEnd,out bool isInBrowser) {
			CardTransactionPage cardTransactionPage=cardWait.Page!;
			string returnUrl=string.IsNullOrEmpty(cardTransactionPage.ReturnUrl) ? payPageSession.ReturnUrl : cardTransactionPage.ReturnUrl!;
			isInBrowser=false;
			while(true) {
				TimeSpan timeSpanLeft=cardTransactionPage.DateTimeEnds-DateTimeOffset.UtcNow;
				if(timeSpanLeft<TimeSpan.FromSeconds(1)) {
					return EdgeExpressPayPageEnd.TimedOut;
				}
				isInBrowser=isInBrowser || !ODWebView2.IsRuntimeAvailable();
				using FormEdgeExpressPayPage formEdgeExpressPayPage=new FormEdgeExpressPayPage(cardTransactionPage.Url,returnUrl,cardTransactionPage.IsTestGateway,timeSpanLeft,
					WaitForReturn(payPageSession.TaskLoopbackReturn,taskEnd),isSystemBrowser:isInBrowser);
				formEdgeExpressPayPage.ShowDialog(owner);
				if(formEdgeExpressPayPage.PayPageEnd!=EdgeExpressPayPageEnd.Failed || isInBrowser) {
					return formEdgeExpressPayPage.PayPageEnd;
				}
				isInBrowser=true;//the program's own browser is installed and could not start
			}
		}

		///<summary>Completes when the page has sent the browser back, or the server knows the end.</summary>
		private static async Task WaitForReturn(Task? taskReturn,Task taskEnd) {
			if(taskReturn!=null) {
				Task taskFirst=await Task.WhenAny(taskReturn,taskEnd).ConfigureAwait(false);
				if(taskFirst==taskReturn && taskReturn.IsCompletedSuccessfully) {
					return;
				}
			}
			await taskEnd.ConfigureAwait(false);
		}
	}
}

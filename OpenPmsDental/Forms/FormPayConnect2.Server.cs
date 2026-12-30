// The card windows (docs/specs/api-card-windows.md): PayConnect's window while the OpenPMS API asks PayConnect: at a terminal, with a saved card, and for a void or a refund.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using CodeBase.Controls;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.PayConnectService;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDental {
	public partial class FormPayConnect2 {
		///<summary>Set by the payment window, beside FuncStartCard: what came of the transaction that was just started when the server asks PayConnect, null when this window has to. What staff have to know
		///of any end but an approval has been shown.</summary>
		public Func<CardServerEnd?>? FuncRunByServer;
		///<summary>The user has read what ChargeDoubtOut says.</summary>
		public bool IsDoubtShown { get; private set; }
		///<summary>The last ProcessTransaction ended in FinishByServer.</summary>
		private bool _isFinishedByServer;

		///<summary>Whether the payment window may leave the transaction to the server. Not one that somebody signs for on this computer's pad, while the server can't pass a signature on.</summary>
		public bool CanServerRun => !IsSigned() || CardServerCalls.CanSign();

		///<summary>Ticked, and possible for what is run: the server saves the card with the approval.</summary>
		public bool IsCardToSave => checkSaveToken.Checked && checkSaveToken.Enabled && checkSaveToken.Visible;

		///<summary>Just after FuncStartCard. True: the server had it, and the window is finished with it.</summary>
		private bool IsRunByServer(string kind,int amountInCents) {
			CardServerEnd? cardServerEnd=FuncRunByServer?.Invoke();
			if(cardServerEnd==null) {
				return false;
			}
			_isFinishedByServer=true;
			FinishByServer(cardServerEnd,kind,amountInCents);
			return true;
		}

		///<summary>An approval, a doubt and one that goes on without this window close it; after any other end the card can be run again.</summary>
		private void FinishByServer(CardServerEnd cardServerEnd,string kind,int amountInCents) {
			CardTransaction? cardTransaction=cardServerEnd.CardTransactionCur;
			TransType=kind==CardKinds.Void ? transType.VOID : kind==CardKinds.Refund ? transType.RETURN : kind==CardKinds.Authorize ? transType.AUTH : transType.SALE;
			if(cardServerEnd.IsLeft) {//the payment window closes too
				ActionLeftToServer?.Invoke();
				WasPaymentAttempted=false;
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(cardServerEnd.Result==CardServerResult.Unknown) {
				SetChargeDoubt("card transaction "+(FuncGetReference?.Invoke()??""),cardServerEnd.Text);
				IsDoubtShown=true;
				DialogResult=DialogResult.OK;//the payment window goes on with it
				return;
			}
			if(cardServerEnd.Result!=CardServerResult.Approved || cardTransaction==null) {
				WasPaymentAttempted=_wasPaymentAttemptedBefore;
				ActionEndCard?.Invoke(CardOutcome.Declined);
				return;
			}
			if(kind!=CardKinds.Void && IsSigned()) {
				CardApprovalL.TryAfterApproval(Lan.g("CardApprovalL","PayConnect has answered, and the payment window goes on with it. The signature could not be sent to it."),() => {
					CardTransaction? cardTransactionSigned=CardServerCalls.Sign(cardTransaction.CardTransactionNum,GetSignatureJpeg(),out string text);
					if(cardTransactionSigned==null) {
						MsgBox.Show(text);
						return;
					}
					cardTransaction=cardTransactionSigned;
				});
			}
			_response=new PayConnectResponse { IsByServer=true,NoteOfServer=cardTransaction.NoteText??"",StatusCode="0",Description="Approved",RefNumber=cardTransaction.TransactionID??cardTransaction.Reference,
				AuthCode=cardTransaction.AuthCode??"",CardType=cardTransaction.CardBrand??"",CardNumber=cardTransaction.CardLast4??"",Amount=Math.Abs(cardTransaction.AmountApproved??cardTransaction.Amount??amountInCents/100m),
				AmountSurcharged=Math.Abs(cardTransaction.MerchantFee??0),TransType=kind==CardKinds.Void ? PayConnectResponse.TransactionType.Void : kind==CardKinds.Refund ? PayConnectResponse.TransactionType.Refund
					: kind==CardKinds.Authorize ? PayConnectResponse.TransactionType.Authorize : PayConnectResponse.TransactionType.Sale };
			ReceiptStr=cardTransaction.ReceiptText??"";
			if(ReceiptStr!="") {
				CardApprovalL.TryAfterApproval(Lan.g("CardApprovalL","PayConnect has answered, and the payment window goes on with it. Its receipt could not be made or printed."),
					() => PayConnectL.PrintReceipt(ReceiptStr,_patient));
			}
			DialogResult=DialogResult.OK;
		}

		#region PayConnect's page
		///<summary>Set by the payment window: watches the transaction that was just started when the server runs it, null when this window does.</summary>
		public Func<CardWait?>? FuncGetCardWait;
		///<summary>Set by the payment window: the server goes on with a transaction without this window.</summary>
		public Action? ActionLeftToServer;
		///<summary>Where the server may run the page: kind, amount and "Save card" are chosen first, and the page opens with a button. Each page is a transaction of its own, and somebody could pay on one
		///that a changed box had left behind.</summary>
		private bool _isPageByButton => FuncGetCardWait!=null && !_isAddingCard && CardWait.IsOffered();
		private bool _isOpeningPage;
		///<summary>The page that the server had made and that is open, else null.</summary>
		private CardWait? _cardWaitPage;
		private int _amountInCentsPage;

		///<summary>False: the page opens with its button, which is shown now.</summary>
		private bool CanOpenPage() {
			if(!_isPageByButton) {
				return true;
			}
			if(_isOpeningPage) {
				_isOpeningPage=false;
				return true;
			}
			SetFormSizeToNormal();//the room for the page comes with it
			LockForPage(isOpen:false);
			return false;
		}

		private void OpenOrClosePage() {
			if(_cardWaitPage!=null) {
				if(CardWaitL.AskClosePage(this,_cardWaitPage,out bool isVoid)) {
					LeavePage(CardLeave.Closed,isVoid,isTold:true);
				}
				return;
			}
			if(iframeOpen && _isHostedFormStarted) {//a page of this window's own, in a practice whose server doesn't run them
				if(LeaveHostedForm()) {
					ClosePageShown();
				}
				else {
					CloseInDoubt();
				}
				return;
			}
			if(!textAmount.IsValid()) {
				MsgBox.Show(this,"Please enter a valid amount or clear the amount field.");
				return;
			}
			_isOpeningPage=true;
			SetUpIframe(GetAmountFieldAsCents());
			_isOpeningPage=false;
		}

		///<summary>In place of Refresh, at the left of Save's row, where it can be seen without the page too. After each change of the window's size.</summary>
		private void PlacePageButton(bool isOpen) {
			if(!_isPageByButton) {
				return;
			}
			label1.Visible=false;
			LayoutManager.Move(butRefresh,new Rectangle(LayoutManager.Scale(8),butSave.Top,LayoutManager.Scale(140),butSave.Height));
			butRefresh.Text=isOpen ? Lan.g(this,"Close payment form") : Lan.g(this,"Open payment form");
		}

		///<summary>What was chosen for the page stays while it is open.</summary>
		private void LockForPage(bool isOpen) {
			if(!_isPageByButton) {
				return;
			}
			PlacePageButton(isOpen);
			butRefresh.Enabled=true;
			textAmount.ReadOnly=isOpen;
			radioSale.Enabled=!isOpen;
			radioAuthorization.Enabled=!isOpen && GetPatNumForLog()!=0;
			radioVoid.Enabled=!isOpen;
			radioRefund.Enabled=!isOpen;
			groupProcessMethod.Enabled=!isOpen;
			checkSaveToken.Enabled=!isOpen;
			butSave.Enabled=!isOpen || _cardWaitPage==null;//with the server's page the window goes on by itself
		}

		private async System.Threading.Tasks.Task ShowPageOfServer(CardWait cardWait,int amountInCents) {
			_cardWaitPage=cardWait;
			_amountInCentsPage=amountInCents;
			if(!CardPageL.TryStart(cardWait,"",out CardServerEnd? cardServerEnd)) {
				TakePage(cardServerEnd!,isTold:true);
				return;
			}
			if(cardWait.IsAtEnd()) {
				TakePage(cardWait.GetEnd(),isTold:true);
				return;
			}
			_=cardWait.Watch(null,() => RunHere(() => EndPage(cardWait)));
			string url=cardWait.Page?.Url??"";
			if(!PayConnect2.IsAllowedHostedFormUrl(url)) {
				LeavePage(CardLeave.NotShown,isVoid:false,isTold:false);
				MsgBox.Show(this,"The payment form could not be opened. Nothing was charged.");
				return;
			}
			Size=new Size(LayoutManager.Scale(959),LayoutManager.Scale(516));
			LockForPage(isOpen:true);
			webViewMain.Visible=true;
			if(!_isWebViewReady) {
				//One message when the browser cannot start: Init's own for the WebView2 Runtime, this one for anything else.
				_isWebViewReady=await WebView2L.TryInit(webViewMain,"Error initializing window.",() => {
					webViewMain.CoreWebView2.NavigationStarting+=WebViewMain_NavigationStarting;
					return System.Threading.Tasks.Task.CompletedTask;
				});
			}
			if(IsDisposed || _cardWaitPage!=cardWait) {
				return;
			}
			if(!_isWebViewReady) {
				LeavePage(CardLeave.NotShown,isVoid:false,isTold:false);
				return;
			}
			webViewMain.CoreWebView2.Navigate(url);
		}
		private bool _isWebViewReady;

		///<summary>From the thread that watches. Nothing when the window is gone.</summary>
		private void RunHere(Action action) {
			try {
				BeginInvoke(action);
			}
			catch(InvalidOperationException) {
				//The window closed meanwhile, and has left the page.
			}
		}

		///<summary>The page is at its end, or its time is over.</summary>
		private void EndPage(CardWait cardWait) {
			if(_cardWaitPage!=cardWait) {
				return;
			}
			if(cardWait.IsAtEnd()) {
				TakePage(cardWait.GetEnd(),isTold:true);
				return;
			}
			LeavePage(CardLeave.Closed,isVoid:false,isTold:true);
		}

		///<summary>False: the window stays.</summary>
		private bool LeavePageOnClosing() {
			if(_cardWaitPage==null) {
				return true;
			}
			if(!CardWaitL.AskClosePage(this,_cardWaitPage,out bool isVoid)) {
				return false;
			}
			LeavePage(CardLeave.Closed,isVoid,isTold:false);
			return true;
		}

		///<summary>isTold: staff read also that nothing was paid.</summary>
		private void LeavePage(CardLeave cardLeave,bool isVoid,bool isTold) {
			CardWait cardWait=_cardWaitPage!;
			CardWaitL.Leave(cardWait,cardLeave,isVoid);
			TakePage(cardWait.GetEnd(),isTold);
		}

		private void TakePage(CardServerEnd cardServerEnd,bool isTold) {
			CardWait cardWait=_cardWaitPage!;
			_cardWaitPage=null;
			cardWait.Dispose();
			ClosePageShown();
			if(isTold || cardServerEnd.Result!=CardServerResult.NotDone) {
				cardServerEnd=CardRunL.Finish(this,cardWait.Run,cardServerEnd);
			}
			_wasPaymentAttemptedBefore=WasPaymentAttempted;
			WasPaymentAttempted=true;
			FinishByServer(cardServerEnd,CardKinds.Sale,_amountInCentsPage);
		}

		private void ClosePageShown() {
			if(webViewMain.CoreWebView2!=null) {
				webViewMain.CoreWebView2.Navigate("about:blank");
			}
			webViewMain.Visible=false;
			iframeOpen=false;
			SetFormSizeToNormal();
			LockForPage(isOpen:false);
		}
		#endregion PayConnect's page
	}
}

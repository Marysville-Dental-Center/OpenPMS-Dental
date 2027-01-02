// An approved card transaction of Edit Payment until its payment is stored (SILENT-READS; docs/port-notes/SILENT-READS.md; docs/specs/api-ledger.md, 4.2). Each run says what the card company
// approved (TakeApproval) before it does anything else with the answer: it goes into the Audit Trail on its own, and whatever fails afterwards, the payment is stored from it. While it isn't, no
// other card is run from this window: a card button, Save and closing the window offer to store it. With the ledger saved through the OpenPMS API the approval goes to the API the same way, which
// writes the lines; an approval that the API does not have yet is FormPayment.CardRouted.cs's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDental {
	public partial class FormPayment {
		private sealed class OpenApproval {
			public CardApproval Approval=null!;
			///<summary>The void of a refund: the money is charged again, so the void is positive.</summary>
			public bool IsPositiveVoid;
			public double MerchantFee;
			///<summary>For a void or refund of a stored payment, once they are known.</summary>
			public Payment? PaymentToVoid;
			public List<PaySplit> ListPaySplits=new List<PaySplit>();
			public double VoidPayAmt;
			public bool IsTriedBefore;
			///<summary>It could not be stored, and staff know: it stays open when the run ends.</summary>
			public bool IsTold;
			///<summary>For a charge that gets a payment of its own.</summary>
			public Payment? PaymentOwn;
			public ApprovedPaymentState? State;
		}

		///<summary>The approved transaction whose payment isn't stored yet, null for none.</summary>
		private OpenApproval? _openApproval;
		///<summary>Of an insurer's card that was run here, for the insurance payment's window: its number and amount. Null when the card company approved nothing.</summary>
		public CardApproval? ApprovalOfInsurer { get; private set; }
		///<summary>A card is being run, or an approval stored: a save that belongs to that asks nothing about it.</summary>
		private bool _isCardRunning;

		///<summary>The card company approved it (never an authorization, which moves no money). Called before anything else is done with the answer. answer: as it goes into the note, null until it is made
		///(SetApprovalAnswer). isWritten: the company's window has written the Audit Trail's line.</summary>
		private void TakeApproval(CreditCardSource creditCardSource,string kind,double amount,string? number,string? answer=null,string? receipt=null,string? numberOriginal=null,bool isPositiveVoid=false,
			double merchantFee=0,bool isWritten=false)
		{
			bool isOfPayment=kind==CardApproval.KindVoid && !IsInsurersCard() && !(IsNew && !_wasCreditCardSuccessful);
			CardApproval cardApproval=new CardApproval(creditCardSource,kind,(decimal)amount,number,IsInsurersCard() ? 0 : _payment.PatNum,_payment.PayNum,isOfPayment,numberOriginal,IsInsurersCard(),
				isWritten || LedgerCalls.IsOn());
			_openApproval=new OpenApproval { Approval=cardApproval,IsPositiveVoid=isPositiveVoid,MerchantFee=merchantFee };
			if(cardApproval.IsInsurers) {
				ApprovalOfInsurer=cardApproval;
			}
			SetApprovalAnswer(answer,receipt);
			cardApproval.Write();
		}

		private void SetApprovalAnswer(string? answer,string? receipt,double? amount=null) {
			if(_openApproval==null) {
				return;
			}
			if(!string.IsNullOrEmpty(answer)) {
				_openApproval.Approval.Answer=answer;
			}
			if(receipt!=null) {
				_openApproval.Approval.Receipt=receipt;
			}
			if(amount!=null) {
				_openApproval.Approval.Amount=(decimal)Math.Abs(amount.Value);
			}
		}

		///<summary>Runs what a card button does. When something fails after the card company approved, the payment is stored from the approval, and staff are told what could not be done.</summary>
		private string? RunCardGuarded(Func<string?> funcRun) {
			try {
				string? answer=funcRun();
				if(_openApproval!=null && !_openApproval.IsTold) {//the run came to its end: nothing is left to store
					_openApproval=null;
				}
				return answer;
			}
			catch(Exception ex) when(_openApproval!=null) {
				return StoreAfterFailure(ex);
			}
		}

		private string StoreAfterFailure(Exception exception) {
			OpenApproval openApproval=_openApproval!;
			Cursor=Cursors.Default;
			CardApproval.WriteToLogFile("Failed after an approval ("+exception.GetType().Name+", "+exception.TargetSite?.Name+"), patient "+openApproval.Approval.PatNum+": "+openApproval.Approval.GetLogText());
			if(openApproval.Approval.IsInsurers) {//its payment is the insurance payment's window's, which gets the answer
				RecordInsurersCard(openApproval.Approval.Answer);
			}
			else if(!StoreOpenApproval()) {
				return openApproval.Approval.Answer;
			}
			FriendlyException.Show(Lan.g(this,"The card company approved the transaction, and it is saved. Something after that failed. Look whether the receipt was printed and the card was saved."),exception);
			return openApproval.Approval.Answer;
		}

		///<summary>False while it isn't stored: the user stopped, and has its number.</summary>
		private bool StoreOpenApproval() {
			OpenApproval? openApproval=_openApproval;
			if(openApproval==null) {
				return true;
			}
			bool isCardRunningWas=_isCardRunning;
			_isCardRunning=true;
			Exception? exceptionAfter=null;
			try {
				if(!CardApprovalL.Store(this,openApproval.Approval,() => {
					try {
						StoreApproval(openApproval);
					}
					catch(Exception ex) when(_openApproval==null) {//stored; what comes after it failed
						exceptionAfter=ex;
					}
				})) {
					openApproval.IsTold=true;
					return false;
				}
				_openApproval=null;
			}
			finally {
				_isCardRunning=isCardRunningWas;
			}
			if(exceptionAfter!=null) {
				FriendlyException.Show(Lan.g(this,"The payment is saved, but not everything that goes with it was done."),exceptionAfter);
			}
			return true;
		}

		///<summary>Stores the approval as its run would have; can be called again after it failed.</summary>
		private void StoreApproval(OpenApproval openApproval) {
			CardApproval cardApproval=openApproval.Approval;
			if(cardApproval.IsOfPayment) {
				StoreGivenBack(openApproval);
				return;
			}
			if(!LedgerCalls.IsOn() && openApproval.PaymentOwn!=null) {//through the API the server stores it
				StoreOwnPayment(openApproval);
				return;
			}
			ShowApprovalInWindow(openApproval);
			if(cardApproval.Kind!=CardApproval.KindVoid) {
				RecordCardCharge();
				PrintReceiptOfApproval(cardApproval);
				return;
			}
			RecordVoid(cardApproval.Answer,cardApproval.Source);
			PrintReceiptOfApproval(cardApproval);
			if(SavePaymentToDb()) {
				MsgBox.Show(this,"Void successful.");
				DialogResult=DialogResult.OK;//Close FormPayment window now so the user will not have the option to hit Cancel
			}
		}

		private void PrintReceiptOfApproval(CardApproval cardApproval) {
			if(cardApproval.Receipt=="") {
				return;
			}
			butPrintReceipt.Visible=true;
			if(PrefC.GetBool(PrefName.AllowEmailCCReceipt)) {
				butEmailReceipt.Visible=true;
			}
			if(_doPrintReceipt) {//X-Charge and Global Payments V1; the other companies' windows print it themselves
				PrintReceipt(cardApproval.Receipt,cardApproval.Source==CreditCardSource.XServer ? PrintedKind.XChargeReceipt : PrintedKind.GlobalPaymentsV1Receipt);
			}
		}

		///<summary>What the run would have put into the window. Nothing is added twice.</summary>
		private void ShowApprovalInWindow(OpenApproval openApproval) {
			CardApproval cardApproval=openApproval.Approval;
			bool isNegative=cardApproval.Kind==CardApproval.KindRefund || (cardApproval.Kind==CardApproval.KindVoid && !openApproval.IsPositiveVoid);
			if(cardApproval.Kind==CardApproval.KindVoid) {
				SetDateToday();
			}
			textAmount.Text=(isNegative ? "-" : "")+cardApproval.Amount.ToString("F");
			if(!HasInNote(cardApproval)) {
				textNote.Text+=(textNote.Text=="" ? "" : Environment.NewLine)+cardApproval.Answer;
				AddProcessorNote(cardApproval.Answer);
			}
			if(_cardAnswer!=cardApproval.Answer) {
				_cardAnswer=cardApproval.Answer;
			}
			_payment.PayNote=textNote.Text;
			_payment.PaymentSource=cardApproval.Source;
			_payment.ProcessStatus=ProcessStat.OfficeProcessed;
			_payment.IsCcCompleted=true;
			_payment.Receipt=cardApproval.Receipt;
			_payment.MerchantFee=openApproval.MerchantFee;
			if(cardApproval.Source==CreditCardSource.PaySimpleACH) {
				_payment.PaymentStatus=PaymentStatus.PaySimpleAchPosted;
				_payment.ExternalId=cardApproval.Number;
			}
			else if(cardApproval.Source==CreditCardSource.MeetInTheCloudTerminal) {
				_payment.ExternalId=cardApproval.Number;
			}
			_isCCDeclined=false;
			_wasCreditCardSuccessful=cardApproval.Kind!=CardApproval.KindVoid;//voided when the user cancels this window
			if(!PrefC.GetBool(PrefName.PaymentsPromptForPayType)) {
				int indexPayType=_listDefsPaymentType.FindIndex(x => x.DefNum==GetPayTypeOfSetup(cardApproval.Source));
				if(indexPayType>=0) {
					listPayType.SelectedIndex=indexPayType;
				}
			}
			DisablePaymentControls();
		}

		private bool HasInNote(CardApproval cardApproval) {
			string withoutReturns(string text) => text.Replace("\r","");
			return cardApproval.Number!="" ? textNote.Text.Contains(cardApproval.Number,StringComparison.Ordinal)
				: withoutReturns(textNote.Text).Contains(withoutReturns(cardApproval.Answer),StringComparison.Ordinal);
		}

		///<summary>The void of a stored payment is another payment.</summary>
		private void StoreGivenBack(OpenApproval openApproval) {
			CardApproval cardApproval=openApproval.Approval;
			if(openApproval.PaymentToVoid==null) {
				if(IsNew && !SaveBeforeVoid()) {//nothing was charged: the void of an authorization
					_openApproval=null;
					return;
				}
				if(_listPaySplits.Count==0) {
					AddOneSplit();
					Reinitialize();
				}
				_payment.IsSplit=_listPaySplits.Count>1;
				openApproval.PaymentToVoid=GetPaymentToVoid();
				openApproval.ListPaySplits=_listPaySplits;
				openApproval.VoidPayAmt=(double)cardApproval.Amount;
			}
			LogVoidPayment(InsertVoidPayment(openApproval.PaymentToVoid,openApproval.ListPaySplits,cardApproval.Receipt,cardApproval.Answer,cardApproval.Source,openApproval.VoidPayAmt));
			PrintReceiptOfApproval(cardApproval);
			string error=Ledgers.ComputeAgingForPaysplitsAllocatedToDiffPats(_patient.PatNum,openApproval.ListPaySplits);
			if(!string.IsNullOrEmpty(error)) {
				MessageBox.Show(error);
			}
			MsgBox.Show(this,"Void successful.");
			DialogResult=DialogResult.OK;//Close FormPayment window now so the user will not have the option to hit Cancel
		}

		///<summary>Before a card is run from this window. False: none may be run now.</summary>
		private bool IsCardRunAllowed() {
			if(IsInsurersCard()) {
				return true;
			}
			if(!textAmount.IsValid()) {//else it counts as 0.00 for the card, and Save refuses it only after the card was charged
				MsgBox.Show(this,"Please enter a valid amount.");
				textAmount.Focus();
				return false;
			}
			if(LedgerCalls.IsOn()) {//an approval of this window that the API does not have yet: StartCard
				return CardApprovalL.AskOpenRouted(this,_payment.PatNum,TakeSaved);
			}
			if(_openApproval!=null) {
				if(MessageBox.Show(this,CardApprovalL.GetText(_openApproval.Approval)+"\r\n\r\n"+Lan.g(this,"No card is run now. Save this one?"),"",MessageBoxButtons.YesNo)==DialogResult.Yes) {
					StoreOpenApproval();
				}
				return false;
			}
			return CardApprovalL.AskOpen(this,_payment.PatNum,StoreFromAuditTrail);
		}

		///<summary>An approval that another window left behind, or this program before it ended: this window's payment gets it, as the card run would have; a payment of its own when this one has an
		///approved charge already, or when it gives another payment back.</summary>
		private bool StoreFromAuditTrail(CardApproval cardApproval) {
			if(cardApproval.IsOfPayment && cardApproval.PayNum!=_payment.PayNum) {
				Payment? payment=Payments.GetPayment(cardApproval.PayNum);
				if(payment!=null) {
					return CardApprovalL.Store(this,cardApproval,() => CardApprovalL.StoreGivenBack(this,cardApproval,payment));
				}
			}
			_openApproval=new OpenApproval { Approval=cardApproval };
			if(cardApproval.IsOfPayment || !HasApprovedCharge()) {
				return StoreOpenApproval();
			}
			_isCardRunning=true;
			try {
				RunOneCardTransaction(0,() => {
					StoreOpenApproval();
					return null;
				});
			}
			finally {
				_isCardRunning=false;
			}
			return _openApproval==null;
		}

		///<summary>Closing the window with an approval that isn't stored: true when it may close, null when there is none (any more).</summary>
		private bool? IsCloseAllowedUnstored() {
			if(_openApproval==null || LedgerCalls.IsOn()) {
				return null;
			}
			if(StoreOpenApproval()) {
				return DialogResult==DialogResult.OK ? true : (bool?)null;
			}
			return MessageBox.Show(this,CardApprovalL.GetText(_openApproval.Approval)+"\r\n\r\n"+Lan.g(this,"Close this window without saving it?"),"",MessageBoxButtons.YesNo)==DialogResult.Yes;
		}

		///<summary>The void of a closing window, stored whatever fails after the card company made it.</summary>
		private void VoidOnClosingGuarded() {
			_isCardRunning=true;
			try {
				RunCardGuarded(() => {
					VoidOnClosing();
					return null;
				});
			}
			finally {
				_isCardRunning=false;
			}
		}
	}
}

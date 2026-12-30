// Global Payments V2 (Open Dental 25.4, package V-GP): the payment window's Global Payments V2 button. A partial of FormPayment, called through three
// one-line hooks in FormPayment.cs (CheckUIState, DisablePaymentControls, FormPayment_FormClosing).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using CodeBase.VendorDirect;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;
using CardApproval=OpenPmsDentalBusiness.VendorDirect.CardApproval;
using CardTransactionToVoid=OpenPmsDentalBusiness.VendorDirect.CardTransactionToVoid;

namespace OpenPmsDental {
	public partial class FormPayment {
		///<summary>Created the first time it is needed, in the place of the Global Payments V1 (EdgeExpress) button: only one of X-Charge, V1 and V2 can be
		///enabled, so they never show together.</summary>
		private OpenPmsDental.UI.Button _butGlobalPaymentsV2;

		///<summary>Hook in CheckUIState: shows the button only when Global Payments V2 is enabled and set up for the payment's clinic, and the payment has a
		///payment type (ground rule 7: nothing shows before the office enables it).</summary>
		private void FillGlobalPaymentsV2Button() {
			bool isVisible=!checkPayTypeNone.Checked && GlobalPaymentsV2.ShowButton(_payment.ClinicNum,GetDefsPaymentTypeShown());
			if(!isVisible) {
				if(_butGlobalPaymentsV2!=null) {
					_butGlobalPaymentsV2.Visible=false;
				}
				return;
			}
			if(_butGlobalPaymentsV2==null) {
				_butGlobalPaymentsV2=new OpenPmsDental.UI.Button();
				_butGlobalPaymentsV2.Name="butGlobalPaymentsV2";
				//Location and size are already scaled: they are the V1 button's.
				_butGlobalPaymentsV2.Location=panelEdgeExpress.Location;
				_butGlobalPaymentsV2.Size=panelEdgeExpress.Size;
				_butGlobalPaymentsV2.Text=Lan.g(this,"Global Payments V2");
				_butGlobalPaymentsV2.Click+=butGlobalPaymentsV2_Click;
				LayoutManager.Add(_butGlobalPaymentsV2,this);
			}
			_butGlobalPaymentsV2.Visible=true;
			_butGlobalPaymentsV2.BringToFront();
		}

		///<summary>Hook in DisablePaymentControls.</summary>
		private void DisableGlobalPaymentsV2Button() {
			if(_butGlobalPaymentsV2!=null) {
				_butGlobalPaymentsV2.Enabled=false;
			}
		}

		private void butGlobalPaymentsV2_Click(object sender,EventArgs e) {
			using IDisposable held=_apiDialog?.Holds();
			RunCardTransaction(0,() => {
				RunGlobalPaymentsV2();
				return null;
			});
		}

		private void RunGlobalPaymentsV2() {
			Reads_TakeCards();
			if(!GlobalPaymentsV2.IsConfigured(_payment.ClinicNum)) {
				MsgBox.Show(this,"Global Payments V2 is not set up for this clinic. Enter the App ID and App Key in Setup > Program Links > Global Payments V2.");
				return;
			}
			GlobalPaymentsV2Config config=GlobalPaymentsV2.GetConfig(_payment.ClinicNum);
			CreditCard creditCardSelected=comboCreditCards.GetSelected<CreditCard>();
			CreditCard creditCardV2=GlobalPaymentsV2.IsGlobalPaymentsV2Card(creditCardSelected) ? creditCardSelected.Copy() : null;//a copy: the token of a run stays out of the list (CardTokens)
			//An existing Global Payments V2 payment can be voided from here.
			string transactionIdVoid="";
			if(!IsNew && _payment.PaymentSource==CreditCardSource.MeetInTheCloudTerminal && _paymentOld.PayAmt>0) {
				if(!TryGetGlobalPaymentsV2Id(out transactionIdVoid)) {
					return;
				}
			}
			if(!IsTransactionAllowed(isVoid:transactionIdVoid!="",CreditCardSource.MeetInTheCloudTerminal)) {
				return;
			}
			//"Prevent saving new cards": no transactions on new cards; saved cards and voids still work.
			bool canUseNewCard=!config.PreventSavingNewCards;
			if(creditCardV2==null && !canUseNewCard && transactionIdVoid=="") {
				MsgBox.Show(this,"Cannot add a new credit card.");
				return;
			}
			if(transactionIdVoid=="" && !ShowOverridePrompt()) {
				return;
			}
			if(!AskCardAgain()) {
				return;
			}
			if(transactionIdVoid=="" && _listPaySplits.Count>0 && PIn.Double(textAmount.Text)!=PIn.Double(textSplitTotal.Text)) {
				MsgBox.Show(this,"Split totals must equal payment amount before running a credit card transaction.");
				return;
			}
			decimal amount=Math.Abs(PIn.Decimal(textAmount.Text));
			using FormGlobalPaymentsV2 formGlobalPaymentsV2=new FormGlobalPaymentsV2(_patient,_payment.ClinicNum,amount,creditCardV2,canUseNewCard,
				transactionIdVoid,(decimal)_paymentOld.PayAmt) { PayNumFrom=_payment.PayNum };
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER
				formGlobalPaymentsV2.FuncStartCard=(kind,amountRun,terminalID,creditCardRun) => StartCard(kind,CreditCardSource.MeetInTheCloudTerminal,amountRun,terminalID,creditCardRun,
					numberForServer:kind==CardKinds.Void ? transactionIdVoid : terminalID=="" ? "" : null,canWait:terminalID!="",isCardToSave:formGlobalPaymentsV2.IsCardToSave) ? _cardRun.Reference : null;
				formGlobalPaymentsV2.FuncRunByServer=() => RunCardByServer(formGlobalPaymentsV2);
				formGlobalPaymentsV2.ActionEndCard=EndCard;
			}
			if(formGlobalPaymentsV2.ShowDialog()!=DialogResult.OK || formGlobalPaymentsV2.ResultOut==null || !formGlobalPaymentsV2.ResultOut.IsApproved) {
				if(formGlobalPaymentsV2.ChargeDoubtOut!=null) {//the window has told the user and written the Audit Trail
					TakeCardChargeDoubt(formGlobalPaymentsV2.ChargeDoubtOut,isShown:true,isLogged:true);
				}
				return;
			}
			AddNumberOriginal(transactionIdVoid);
			ApplyGlobalPaymentsV2Result(formGlobalPaymentsV2.ResultOut,formGlobalPaymentsV2.ReceiptOut,formGlobalPaymentsV2.DoSaveCard,config,formGlobalPaymentsV2.IsLogged);
		}

		///<summary>Puts an approved transaction on this payment: amount (negative for a refund), note, receipt, source, the transaction ID (ExternalId, used
		///to void it). A void instead adds the negative payment and closes the window. Cancelling the window after a sale or refund voids it
		///(VoidGlobalPaymentsV2OnClosing), as for the other card processors.</summary>
		private void ApplyGlobalPaymentsV2Result(GlobalPaymentsV2Result result,string receipt,bool doSaveCard,GlobalPaymentsV2Config config,bool isLogged=false) {
			RunCardTransaction(0,() => {
				TakeGlobalPaymentsV2Result(result,receipt,doSaveCard,config,isLogged);
				return null;
			});
		}

		///<summary>isLogged: its window has written the Audit Trail's line.</summary>
		private void TakeGlobalPaymentsV2Result(GlobalPaymentsV2Result result,string receipt,bool doSaveCard,GlobalPaymentsV2Config config,bool isLogged) {
			string note=result.IsByServer ? result.NoteOfServer : GlobalPaymentsV2.BuildPayNote(result);
			TakeApproval(CreditCardSource.MeetInTheCloudTerminal,result.TransType==GpV2TransType.Void ? CardApproval.KindVoid : result.TransType==GpV2TransType.Refund ? CardApproval.KindRefund
				: CardApproval.KindSale,(double)result.Amount,result.TransactionId,note,receipt??"",isWritten:isLogged);
			if(result.TransType==GpV2TransType.Void) {
				if(_listPaySplits.Count==0) {
					AddOneSplit();
					Reinitialize();
				}
				_payment.IsSplit=_listPaySplits.Count>1;
				Payment paymentVoid=InsertVoidPayment(GetPaymentToVoid(),_listPaySplits,receipt,note,CreditCardSource.MeetInTheCloudTerminal);
				if(!LedgerCalls.IsOn()) {
					SecurityLogs.MakeLogEntry(EnumPermType.PaymentCreate,paymentVoid.PatNum,RecordReferenceText.Of(RecordKind.Patient,paymentVoid.PatNum)+", "
						+paymentVoid.PayAmt.ToStringNetFx("c")+", "+GlobalPaymentsV2.DisplayName+" "+Lan.g(this,"void"));
				}
				if(config.PrintReceipt && receipt!="") {
					PrintReceipt(receipt,PrintedKind.GlobalPaymentsV2Receipt);
				}
				string strErrorMsg=Ledgers.ComputeAgingForPaysplitsAllocatedToDiffPats(_patient.PatNum,_listPaySplits);
				if(!string.IsNullOrEmpty(strErrorMsg)) {
					MessageBox.Show(strErrorMsg);
				}
				MsgBox.Show(this,"Void successful.");
				DialogResult=DialogResult.OK;//Close now, so the user can't cancel this window and void again.
				return;
			}
			decimal amountSigned=(result.TransType==GpV2TransType.Refund) ? -result.Amount : result.Amount;
			textAmount.Text=amountSigned.ToString("F2");
			textNote.Text+=((textNote.Text=="") ? "" : Environment.NewLine)+note;
			AddProcessorNote(note);
			textNote.SelectionStart=textNote.TextLength;
			textNote.ScrollToCaret();
			_payment.PayNote=textNote.Text;
			_payment.PaymentSource=CreditCardSource.MeetInTheCloudTerminal;
			_payment.ExternalId=result.TransactionId;
			_payment.Receipt=receipt;
			_payment.IsCcCompleted=true;
			_payment.ProcessStatus=ProcessStat.OfficeProcessed;
			_wasCreditCardSuccessful=true;//Voided if the user cancels this window.
			_isCCDeclined=false;
			if(config.PaymentTypeDefNum!=0 && !PrefC.GetBool(PrefName.PaymentsPromptForPayType)) {
				int indexPayType=Defs.GetOrder(DefCat.PaymentTypes,config.PaymentTypeDefNum);
				if(indexPayType>=0) {
					listPayType.SelectedIndex=indexPayType;
				}
				SetComboDepositAccounts();
			}
			if(LedgerCalls.IsOn() && doSaveCard && result.TransType==GpV2TransType.Sale && !CardLogins.AreLeftOut()) {//else the server ran it, and saves the card with it
				_creditCardToSave=GlobalPaymentsV2.MakeCard(_patient.PatNum,_payment.ClinicNum,result);
			}
			RecordCardCharge();
			if(!string.IsNullOrEmpty(receipt)) {
				butPrintReceipt.Visible=true;
				if(PrefC.GetBool(PrefName.AllowEmailCCReceipt)) {
					butEmailReceipt.Visible=true;
				}
				if(config.PrintReceipt) {
					PrintReceipt(receipt,PrintedKind.GlobalPaymentsV2Receipt);
				}
			}
			if(doSaveCard && result.TransType==GpV2TransType.Sale) {
				SaveGlobalPaymentsV2Card(result);
			}
			DisablePaymentControls();
		}

		///<summary>Saves the card of an approved sale when Global Payments returned a reusable card reference.</summary>
		private void SaveGlobalPaymentsV2Card(GlobalPaymentsV2Result result) {
			if(string.IsNullOrWhiteSpace(result.PaymentMethodId)) {
				MsgBox.Show(this,"Global Payments didn't return a card reference, so the card couldn't be saved.");
				return;
			}
			if(!LedgerCalls.IsOn() && GlobalPaymentsV2.SaveCard(_patient.PatNum,_payment.ClinicNum,result)==null) {
				return;
			}
			ShowCardsAfterRun(x => x.XChargeToken==result.PaymentMethodId);
		}

		///<summary>The number of the payment's transaction: the payment's own, else the one its note names, "" for none. With the ledger through the API its card transaction and the web pages' rows come
		///first. False, and staff are told, when there is more than one (number 78).</summary>
		private bool TryGetGlobalPaymentsV2Id(out string transactionId) {
			CardTransactionToVoid cardTransactionToVoid;
			if(!LedgerCalls.IsOn()) {
				transactionId=_payment.ExternalId??"";
			}
			else if(!TryGetNumberToVoid(out transactionId,out cardTransactionToVoid)) {
				return false;
			}
			if(!string.IsNullOrWhiteSpace(transactionId)) {
				return true;
			}
			cardTransactionToVoid=CardTransactionToVoid.ParseNote(_payment.PayNote);
			transactionId=cardTransactionToVoid.GlobalPaymentsV2Id;
			if(cardTransactionToVoid.IsUnclear) {
				ShowVoidUnclear();
			}
			return !cardTransactionToVoid.IsUnclear;
		}

		///<summary>Hook in FormPayment_FormClosing, after the payment was saved, when the user cancels a payment that holds a completed card transaction:
		///voids it if it is a Global Payments V2 transaction and adds the void payment. Returns true if it handled the payment (whatever the outcome), false
		///if the payment isn't a Global Payments V2 one.</summary>
		private bool VoidGlobalPaymentsV2OnClosing() {
			if(_payment.PaymentSource!=CreditCardSource.MeetInTheCloudTerminal) {
				return false;
			}
			if(!TryGetGlobalPaymentsV2Id(out string transactionId)) {
				return true;
			}
			if(transactionId=="") {
				return false;
			}
			if(!StartCard(CardKinds.Void,CreditCardSource.MeetInTheCloudTerminal,(decimal)_payment.PayAmt,numberForServer:transactionId)) {
				return true;
			}
			AddNumberOriginal(transactionId);
			GlobalPaymentsV2Config config=GlobalPaymentsV2.GetConfig(_payment.ClinicNum);
			if(TryVoidByServer(CreditCardSource.MeetInTheCloudTerminal,out string receiptOfServer)) {
				if(config.PrintReceipt && receiptOfServer!="") {
					PrintReceipt(receiptOfServer,PrintedKind.GlobalPaymentsV2Receipt);
				}
				return true;
			}
			GlobalPaymentsV2Result result=null;
			UI.ProgressWin progressWin=new UI.ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Voiding the Global Payments V2 transaction...");
			progressWin.ShowCancelButton=false;
			progressWin.ActionMain=() => {
				GpV2Transactions gpV2Transactions=new GpV2Transactions(GlobalPaymentsV2.GetClient());
				result=VendorHttp.RunSync(() => gpV2Transactions.RunVoidAsync(config,transactionId,(decimal)Math.Abs(_payment.PayAmt),CancellationToken.None));
			};
			try {
				progressWin.ShowDialog();
			}
			catch(Exception ex) {
				result=null;
				ex.DoNothing();
			}
			if(result==null) {
				result=new GlobalPaymentsV2Result();
				result.TransType=GpV2TransType.Void;
				result.TransactionId=transactionId;
				result.Amount=(decimal)Math.Abs(_payment.PayAmt);
				result.Outcome=GpV2Outcome.Unknown;
			}
			if(!LedgerCalls.IsOn()) {
				CardApproval.TryWriteTerminalLine(_payment.PatNum,GlobalPaymentsV2.BuildLogText(result),_payment.PayNum);
			}
			if(!result.IsApproved) {
				EndCard(FormGlobalPaymentsV2.GetCardResult(result));
				MessageBox.Show(Lan.g(this,"The Global Payments V2 transaction could not be voided, so the payment was kept.")+" "+result.Message+"\r\n"
					+Lan.g(this,"Void or refund it from this payment, or in the Global Payments merchant portal."));
				return true;
			}
			string receipt=GlobalPaymentsV2.BuildReceipt(result,CreditCardUtils.AddClinicToReceipt(_payment.ClinicNum),_patient.GetNameFLnoPref(),DateTime.Now);
			Payment paymentVoid=InsertVoidPayment(_payment,_listPaySplits,receipt,GlobalPaymentsV2.BuildPayNote(result),
				CreditCardSource.MeetInTheCloudTerminal);
			LogVoidPayment(paymentVoid);
			if(config.PrintReceipt) {
				PrintReceipt(receipt,PrintedKind.GlobalPaymentsV2Receipt);
			}
			return true;
		}
	}
}

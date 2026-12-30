// The card windows (docs/specs/api-card-windows.md): Edit Payment with a transaction of Global Payments V1 on the web that the OpenPMS API runs. The server writes the payment, the card company's row and
// a card to save; the window shows them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDental {
	public partial class FormPayment {
		///<summary>Just after StartCard. False: this window has to ask the card company. payNote: the note, null when there is nothing to go on with, as MakeEdgeExpressTransactionCNP answers it.</summary>
		private bool TryRunEdgeExpressByServer(EdgeExpressTransType edgeExpressTransType,double amt,double prepaidAmount,string transactionId,long clinicNumSession,out string? payNote) {
			payNote=null;
			CardRun? cardRun=_cardRun;
			if(cardRun==null || !cardRun.IsByServer) {
				return false;
			}
			bool isPage=edgeExpressTransType==EdgeExpressTransType.CreditSale || edgeExpressTransType==EdgeExpressTransType.CreditAuth;
			CardServerEnd cardServerEnd;
			if(isPage) {
				cardServerEnd=CardPageL.Run(this,cardRun,clinicNumSession);
				if(cardServerEnd.IsLeft) {
					CloseLeftToServer();
				}
			}
			else {
				cardServerEnd=RunCardByServer(this)!;
			}
			if(cardServerEnd.IsLeft) {
				return true;
			}
			CardTransaction? cardTransaction=cardServerEnd.CardTransactionCur;
			string name=GetEdgeExpressTransactionName(edgeExpressTransType);
			string reference="card transaction "+cardRun.Reference;
			if(cardServerEnd.Result==CardServerResult.Unknown) {
				payNote=TakeCardChargeDoubt(new CardChargeDoubt("Global Payments V1",name,(decimal)amt,"",reference,cardServerEnd.Text),isShown:true);
				return true;
			}
			if(cardServerEnd.Result!=CardServerResult.Approved || cardTransaction==null) {
				if(cardTransaction?.State==CardOutcome.Declined) {
					TakeCardDecline("Global Payments V1",name,(decimal)amt,reference);
				}
				else {
					EndCard(CardOutcome.NotSent);
				}
				return true;
			}
			payNote=cardTransaction.NoteText??"";
			string receipt=cardTransaction.ReceiptText??"";
			double amountApproved=(double)Math.Abs(cardTransaction.AmountApproved??cardTransaction.Amount??(decimal)amt);
			if(prepaidAmount!=0) {//an insurer's card
				_payment.IsCcCompleted=true;
				RecordInsurersCard(payNote);
				return true;
			}
			_payment.PaymentSource=CreditCardSource.EdgeExpressCNP;
			if(edgeExpressTransType==EdgeExpressTransType.CreditVoid) {
				bool isVoidingRefund=PIn.Double(textAmount.Text)>0;
				TakeApproval(CreditCardSource.EdgeExpressCNP,name,amountApproved,cardTransaction.TransactionID,payNote,receipt,transactionId,isVoidingRefund);
				HandleVoidPayment(payNote,amountApproved,receipt,CreditCardSource.EdgeExpressCNP,isVoidingRefund);
				return true;
			}
			_payment.Receipt=receipt;
			_isCCDeclined=false;
			if(edgeExpressTransType==EdgeExpressTransType.CreditAuth) {
				_isAuthorizedOnly=!_payment.IsCcCompleted;
				_payment.IsCcCompleted=true;
				AddNoteOfCard(payNote);
				RecordAuthorization(payNote);
			}
			else {
				TakeApproval(CreditCardSource.EdgeExpressCNP,name,amountApproved,cardTransaction.TransactionID,payNote,receipt,transactionId);
				_payment.IsCcCompleted=true;
				_wasCreditCardSuccessful=true;//voided if the user cancels this window
				_cardAnswer=payNote;
				textAmount.Text=(edgeExpressTransType==EdgeExpressTransType.CreditReturn ? "-" : "")+amountApproved.ToStringNetFx("F");
				AddNoteOfCard(payNote);
				RecordCardCharge();
			}
			if(_doPrintReceipt && receipt!="") {
				PrintReceipt(receipt,PrintedKind.GlobalPaymentsV1Receipt);
			}
			if(cardTransaction.IsCardSaved==true) {
				AddCreditCardsToCombo(CreditCards.Refresh(_patient.PatNum),x => x.CreditCardNum==cardTransaction.CreditCardNum);
			}
			return true;
		}

		private void AddNoteOfCard(string payNote) {
			textNote.Text+=(textNote.Text=="" ? "" : Environment.NewLine)+payNote;
			AddProcessorNote(payNote);
		}
	}
}

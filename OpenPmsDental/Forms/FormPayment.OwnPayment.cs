// A card run on a payment that has an approved charge already (BUGS-LEDGER-2, bug 46; docs/port-notes/BUGS-LEDGER-2.md): every approved charge has a payment of its own. The new charge or refund is
// stored as another payment, dated today, and the payment in this window is shown again as it was charged. Used by every card button of the payment window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;

namespace OpenPmsDental {
	public partial class FormPayment {
		///<summary>What the window had when another card was run on a payment with an approved charge. Null otherwise.</summary>
		private ApprovedPaymentState? _approvedPaymentState;

		private enum CardRunResult { None,Declined,Doubt,OwnPayment }

		private sealed class ApprovedPaymentState {
			public Payment PaymentCopy=null!;
			public string Note="";
			public string Surcharge="";
			public int IndexPayType;
			public bool IsDepositAccountShown;
			public string CardAnswer="";
			public XWebResponse? XWebResponseCur;
			public PaySimple.ApiResponse? ApiResponsePaySimple;
			public bool WasCreditCardSuccessful;
			public DateTime DatePayRecorded;
			public CardRunResult Result;
			///<summary>As they were stored before the run, for when they can't be read after it.</summary>
			public Payment? PaymentStored;
			public List<PaySplit> ListPaySplitsStored=new List<PaySplit>();
			///<summary>The payment the new charge was stored as, for the message.</summary>
			public Payment? PaymentOwn;
		}

		///<summary>True when the payment in this window has an approved charge, refund or void: money that has moved. An authorization alone moves none, and is completed on the same payment.</summary>
		private bool HasApprovedCharge() {
			return _payment.PayNum>0 && _payment.IsCcCompleted && !CardNote.IsAuthorizationOnly(textNote.Text) && !_isAuthorizedOnly;
		}

		///<summary>An authorization on Global Payments V1's web page, whose answer doesn't say what it is.</summary>
		private bool _isAuthorizedOnly;

		///<summary>Runs a card transaction from this window. When the payment has an approved charge already, that payment is shown afterwards as it was charged, whatever became of the new
		///transaction. prepaidAmt: an insurer's card, which has no payment here.</summary>
		private string? RunCardTransaction(double prepaidAmt,Func<string?> funcRun) {
			_isInsurersCard=prepaidAmt!=0;
			if(_isCardRunning) {//Global Payments V2: its answer is taken within the run
				return RunOneCardTransaction(prepaidAmt,funcRun);
			}
			if(!IsCardRunAllowed()) {
				return null;
			}
			_isCardRunning=true;
			try {
				return RunOneCardTransaction(prepaidAmt,funcRun);
			}
			finally {
				_isCardRunning=false;
				EndCardUnknown(isShown:true);//MA-ROUTE-LEDGER: nothing is left when the run came to an end of its own
			}
		}

		private string? RunOneCardTransaction(double prepaidAmt,Func<string?> funcRun) {
			if(prepaidAmt!=0 || _approvedPaymentState!=null || !HasApprovedCharge()) {
				return _approvedPaymentState!=null ? funcRun() : RunCardGuarded(funcRun);
			}
			ApprovedPaymentState state=new ApprovedPaymentState {
				PaymentCopy=_payment.Clone(),Note=textNote.Text,Surcharge=textSurcharge.Text,IndexPayType=listPayType.SelectedIndex,IsDepositAccountShown=comboDepositAccount.Visible,CardAnswer=_cardAnswer,
				XWebResponseCur=_xWebResponse,ApiResponsePaySimple=_apiResponsePaySimple,WasCreditCardSuccessful=_wasCreditCardSuccessful,DatePayRecorded=_datePayRecorded,
				PaymentStored=Payments.GetPayment(_payment.PayNum),ListPaySplitsStored=PaySplits.GetForPayment(_payment.PayNum)
			};
			_approvedPaymentState=state;
			try {
				return RunCardGuarded(funcRun);//here, so that what fails is stored before the window shows the other payment again
			}
			finally {
				bool isSamePayment=_approvedPaymentState==null;//an adjustment or a capture, which are about this payment
				_approvedPaymentState=null;
				if(!isSamePayment && DialogResult==System.Windows.Forms.DialogResult.None && !IsDisposed) {
					ShowApprovedPayment(state);
				}
			}
		}

		///<summary>The transaction is about the payment in this window itself, not another one.</summary>
		private void SetSamePayment() {
			_approvedPaymentState=null;
		}

		///<summary>Global Payments V1: the capture of an authorization that this payment's note has.</summary>
		private bool IsCaptureOfThisPayment(EdgeExpressTransType edgeExpressTransType,string? transactionId) {
			return edgeExpressTransType==EdgeExpressTransType.CreditOnlineCapture && !string.IsNullOrWhiteSpace(transactionId) && textNote.Text.Contains(transactionId,StringComparison.Ordinal);
		}

		private void ShowApprovedPayment(ApprovedPaymentState state) {
			bool isAuthorized=state.Result==CardRunResult.None && (_cardAnswer!=state.CardAnswer || _payment.Receipt!=state.PaymentCopy.Receipt);
			//A transaction nobody knows the result of, or an authorization, stays in the note; a declined one is in the Audit Trail, one that was approved is in its own payment.
			string note=state.Result==CardRunResult.Doubt || isAuthorized ? textNote.Text : state.Note;
			_payment.PaymentSource=state.PaymentCopy.PaymentSource;
			_payment.ProcessStatus=state.PaymentCopy.ProcessStatus;
			_payment.PaymentStatus=state.PaymentCopy.PaymentStatus;
			_payment.ExternalId=state.PaymentCopy.ExternalId;
			_payment.Receipt=state.PaymentCopy.Receipt;
			_payment.MerchantFee=state.PaymentCopy.MerchantFee;
			_payment.IsCcCompleted=state.PaymentCopy.IsCcCompleted;
			_payment.PayNote=state.PaymentCopy.PayNote;
			_payment.PayType=state.PaymentCopy.PayType;
			_payment.PayAmt=state.PaymentCopy.PayAmt;
			_payment.PayDate=state.PaymentCopy.PayDate;
			_payment.IsSplit=state.PaymentCopy.IsSplit;
			_cardAnswer=state.CardAnswer;
			_xWebResponse=state.XWebResponseCur;
			_apiResponsePaySimple=state.ApiResponsePaySimple;
			_wasCreditCardSuccessful=state.WasCreditCardSuccessful;
			_datePayRecorded=state.DatePayRecorded;
			_isCCDeclined=false;
			textNote.Text=note;
			textSurcharge.Text=state.Surcharge;
			listPayType.SelectedIndex=state.IndexPayType;
			SetComboDepositAccounts();
			labelDepositAccount.Visible=state.IsDepositAccountShown;
			comboDepositAccount.Visible=state.IsDepositAccountShown;
			if(state.Result!=CardRunResult.None || isAuthorized) {//a transaction was run: the amount and the splits typed for it are not this payment's
				ShowStoredAmounts(state);
			}
			if(state.PaymentOwn!=null) {
				string text=Lan.g(this,"This payment already had an approved card transaction, so the new one was saved as a payment of its own")+": "+state.PaymentOwn.PayAmt.ToStringNetFx("c")+", "
					+state.PaymentOwn.PayDate.ToShortDateString()+".\r\n"+Lan.g(this,"The payment in this window stays as it was. To void the new one, open it from the account.");
				MessageBox.Show(this,text);
			}
		}

		///<summary>The payment's amount, date, type and splits as they are stored, which is as the card was charged.</summary>
		private void ShowStoredAmounts(ApprovedPaymentState? state=null) {
			Payment? payment;
			List<PaySplit> listPaySplits;
			try {
				payment=Payments.GetPayment(_payment.PayNum);
				listPaySplits=PaySplits.GetForPayment(_payment.PayNum);
			}
			catch(Exception ex) when(state!=null) {//the run has not changed them
				CardApproval.WriteToLogFile("Payment "+_payment.PayNum+" not read after a card run ("+ex.GetType().Name+"): shown as it was before it.");
				payment=state.PaymentStored;
				listPaySplits=state.ListPaySplitsStored;
			}
			if(payment==null) {
				return;
			}
			textAmount.Text=payment.PayAmt.ToStringNetFx("F");
			textDate.Text=payment.PayDate.ToShortDateString();
			int indexPayType=_listDefsPaymentType.FindIndex(x => x.DefNum==payment.PayType);
			if(indexPayType>=0) {
				listPayType.SelectedIndex=indexPayType;
			}
			_listPaySplits=listPaySplits;
			_listPaySplitsForSecLog.RemoveAll(x => _listPaySplits.Exists(y => y.SplitNum==x.SplitNum));
			Reinitialize();
			textSplitTotal.Text=_listPaySplits.Sum(x => x.SplitAmt).ToStringNetFx("f");
		}

		///<summary>The processor approved another charge or refund: a payment of its own, with the same patient and clinic, the window's splits (which have their providers), and today's date.</summary>
		private void RecordOwnPayment(ApprovedPaymentState state) {
			state.Result=CardRunResult.OwnPayment;
			bool isAch=_payment.PaymentSource==CreditCardSource.PaySimpleACH;
			bool hasSurcharge=_payment.PaymentSource==CreditCardSource.PayConnect && PayConnect2.GetIntegrationType(_payment.ClinicNum)==1;
			Payment payment=new Payment {
				PatNum=_payment.PatNum,ClinicNum=_payment.ClinicNum,PayDate=DateTime.Today,DateEntry=DateTime.Today,PayAmt=PIn.Double(textAmount.Text),PayType=GetPayTypeForCharge(),
				PayNote=(textNote.Text.StartsWith(state.Note,StringComparison.Ordinal) ? textNote.Text.Substring(state.Note.Length) : textNote.Text).Trim(),
				ProcessorNote=_payment.ProcessorNote,CheckNum="",BankBranch="",Receipt=_payment.Receipt??"",PaymentSource=_payment.PaymentSource,ProcessStatus=ProcessStat.OfficeProcessed,IsCcCompleted=true,
				ExternalId=isAch || _payment.PaymentSource==CreditCardSource.MeetInTheCloudTerminal ? _payment.ExternalId??"" : "",PaymentStatus=isAch ? PaymentStatus.PaySimpleAchPosted : PaymentStatus.None,
				MerchantFee=hasSurcharge ? _payment.MerchantFee : 0
			};
			List<PaySplit> listPaySplits=_listPaySplits.FindAll(x => !CompareDouble.IsZero(x.SplitAmt));
			if(listPaySplits.Count==0) {
				listPaySplits.Add(MakeOneSplit());
			}
			listPaySplits=Payments.GetSplitsForAmount(listPaySplits,payment.PayAmt);
			for(int i=0;i<listPaySplits.Count;i++) {
				listPaySplits[i].SplitNum=0;
				listPaySplits[i].DatePay=payment.PayDate;
			}
			payment.IsSplit=listPaySplits.Count>1;
			OpenApproval openApproval=_openApproval??new OpenApproval();
			openApproval.PaymentOwn=payment;
			openApproval.ListPaySplits=listPaySplits;
			openApproval.State=state;
			StoreOwnPayment(openApproval);
		}

		///<summary>Stores the payment that RecordOwnPayment made. After a failure it can be called again, also when the window shows the other payment again: nothing is stored twice.</summary>
		private void StoreOwnPayment(OpenApproval openApproval) {
			Payment payment=openApproval.PaymentOwn!;
			List<PaySplit> listPaySplits=openApproval.ListPaySplits;
			ApprovedPaymentState state=openApproval.State!;
			if(payment.PayNum==0) {
				Payments.Insert(payment,listPaySplits);
			}
			else if(PaySplits.GetForPayment(payment.PayNum).Count==0) {//an earlier try has stored the payment alone
				PaySplits.InsertMany(payment.PayNum,listPaySplits);
			}
			_openApproval=null;
			state.PaymentOwn=payment;
			if(_xWebResponse!=null && _xWebResponse!=state.XWebResponseCur) {//Global Payments V1's web page: its answer belongs to the new payment, for X-Web Transactions
				_xWebResponse.PaymentNum=payment.PayNum;
				XWebResponses.Update(_xWebResponse);
			}
			if(openApproval.Approval!=null) {
				CardApprovalL.LogStored(openApproval.Approval,payment.PayNum);
			}
			else {
				LogCardCharge(payment.PayNum,payment.PayAmt);
			}
			SecurityLogs.MakeLogEntry(EnumPermType.PaymentCreate,payment.PatNum,Payments.GetSecuritylogEntryText(payment,payment,true,_listDefsPaymentType));
			ShowReturned(this,PrepaymentsGivenBack.Write(PrepaymentsGivenBack.ForNew(listPaySplits,DateTime.MinValue),payment.PayDate,
				RecordReferenceText.Of(RecordKind.Payment,payment.PayNum)+", a refund"));
			LinkOwnPayment(payment);
			string error=Ledgers.ComputeAgingForPaysplitsAllocatedToDiffPats(_patient.PatNum,listPaySplits);
			if(!string.IsNullOrEmpty(error)) {
				MessageBox.Show(error);
			}
			Signalods.SetInvalid(InvalidType.BillingList);
		}

		///<summary>The accounting transaction Save would make for a new payment of this type. Never refuses the payment: the money has moved.</summary>
		private void LinkOwnPayment(Payment payment) {
			long accountNum=GetAccountNumOfAutoPay(payment.PayType);
			if(accountNum<=0 || !Accounts.PaymentsLinked()) {
				return;
			}
			try {
				Transactions.ValidateAccountingLock(payment.PayDate);
			}
			catch(ApplicationException ex) {
				TellAccountingByHand(ex.Message,payment.PayNum);
				return;
			}
			Payments.AlterLinkedEntries(0,payment.PayAmt,true,payment.PayNum,accountNum,payment.PayDate,GetFamilyOrSuperFamily().GetNameInFamFL(payment.PatNum));
		}

		///<summary>Before another card is run on a payment with an approved charge: whether a payment of today could be saved. The payment in this window doesn't change, so its own date isn't asked.</summary>
		private bool IsOwnPaymentAllowed(CreditCardSource creditCardSource) {
			if(!Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today)) {
				return false;
			}
			if(Accounts.PaymentsLinked() && GetAccountNumOfAutoPay(GetPayTypeForRun(creditCardSource))>0 && Transactions.IsDateLocked(DateTime.Today)) {
				MsgBox.Show("Security","Locked by Administrator.");
				return false;
			}
			return true;
		}

		///<summary>Before a void: the payment charged in this window is stored with what was typed since. When Save refuses that, it stays as it was charged, and the void is recorded all the same: the
		///processor has made it. False when nothing was charged, so there is nothing to void.</summary>
		private bool SaveBeforeVoid() {
			if(LedgerCalls.IsOn()) {
				return true;//saved before the void was sent (SetOriginal)
			}
			if(SavePaymentToDb()) {
				return true;
			}
			if(_datePayRecorded.Year<1880) {
				return false;
			}
			ShowStoredAmounts();
			SecurityLogs.MakeLogEntry(EnumPermType.PaymentCreate,_payment.PatNum,Payments.GetSecuritylogEntryText(Payments.GetPayment(_payment.PayNum),_paymentOld,true,_listDefsPaymentType));
			return true;
		}
	}
}

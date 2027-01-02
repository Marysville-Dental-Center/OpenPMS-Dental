// The card payments of the payment window that every processor shares (BUGS-LEDGER, ANS-LEDGER; docs/specs/api-ledger.md, 4.2): a transaction whose result is not known, an approved
// one recorded at once, a declined one that leaves no payment, the void of a payment in locked time, the transaction a closing window voids, a CareCredit purchase still open, and the
// Audit Trail line of a void.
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
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;

namespace OpenPmsDental {
	public partial class FormPayment {
		///<summary>The last card transaction run from this window whose result is not known. Null when there is none.</summary>
		private CardChargeDoubt? _cardChargeDoubt;
		///<summary>What the processor answered to the transaction charged in this window, as it goes into the note; the note itself can be edited.</summary>
		private string _cardAnswer {
			get => _cardAnswerLast;
			set {
				_cardAnswerLast=value;
				AddProcessorNote(value);
			}
		}
		private string _cardAnswerLast="";
		///<summary>The CareCredit page opened for this payment while its result is not known (carecreditwebresponse), else 0.</summary>
		private long _careCreditWebResponseNumOpen;

		public const string TextVoidOnly="This payment's date is locked. Only a void is possible; it is recorded with today's date.";
		///<summary>The payment's date is in locked time for this user: the payment stays as it is, and only a void is possible, which is a payment of its own with today's date.</summary>
		private bool _isVoidOnly;
		///<summary>The payment type selected when the processor did not approve the card: another one selected afterwards is another way to pay. -2: no try was declined.</summary>
		private int _indexPayTypeDeclined=-2;

		///<summary>On load, for a payment that can't be edited because of its date: its card buttons work for a void when the user may create a payment today.</summary>
		private void SetVoidOnly() {
			_isVoidOnly=true;
			bool canVoid=_payment.IsCcCompleted && !CompareDouble.IsZero(_paymentOld.PayAmt) && Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today,true);
			panelXcharge.Enabled=canVoid;
			panelEdgeExpress.Enabled=canVoid;
			butPayConnect.Enabled=canVoid;
			butPaySimple.Enabled=canVoid;
		}

		///<summary>Before a card is run: false, with the message Save would show, when the payment could not be saved afterwards for its date or its account. A card is never charged first
		///and refused afterwards. A void is always recorded, with today's date, so only a payment in locked time asks for the right to create one.</summary>
		private bool IsTransactionAllowed(bool isVoid,CreditCardSource creditCardSource,bool isSamePayment=false) {
			if(_isVoidOnly && !(isVoid && Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today,true))) {
				MsgBox.Show(this,TextVoidOnly);
				return false;
			}
			if(isVoid || IsInsurersCard()) {//an insurer's card has no payment here: the insurance payment's window checks its own date
				return true;
			}
			if(!isSamePayment && HasApprovedCharge()) {
				return IsOwnPaymentAllowed(creditCardSource);
			}
			if(!textDate.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return false;
			}
			DateTime datePay=PIn.Date(textDate.Text);
			if(datePay.Date>DateTime.Today && !PrefC.GetBool(PrefName.FutureTransDatesAllowed) && !PrefC.GetBool(PrefName.AccountAllowFutureDebits)) {
				MsgBox.Show(this,"Payment date cannot be in the future.");
				return false;
			}
			if(!IsDateAuthorized(datePay)) {
				return false;
			}
			if(Reads_IsCheckedByApi()) {//startCardTransaction refuses a locked accounting transaction and one that can't be changed before the card is run
				return true;
			}
			//The type the payment will have: staff's, or the one of the processor's setup, which is selected with the charge. Its account is the one Save would use.
			long accountNum=GetAccountNumForPayType(GetPayTypeForRun(creditCardSource));
			double amount=PIn.Double(textAmount.Text);
			try {
				Payments.ValidateAccountingLock(_paymentOld.PayAmt,amount,_payment.PayNum,accountNum,datePay);
				Payments.ValidateLinkedEntries(_paymentOld.PayAmt,amount,IsNew,_payment.PayNum,accountNum);
			}
			catch(ApplicationException ex) {
				MessageBox.Show(this,ex.Message);
				return false;
			}
			return true;
		}

		///<summary>Before a sale: false when the patient's card was charged this amount today already and the user says No. An insurer's card (PayNum 0) isn't asked about. With the ledger saved through
		///the OpenPMS API the API asks it, when the transaction is started.</summary>
		private bool AskSameAmount(decimal amount) {
			return LedgerCalls.IsOn() || _payment.PayNum==0 || CardSameAmountL.Confirm(this,_payment.PatNum,amount,_payment.PayNum);
		}

		private long GetPayTypeForRun(CreditCardSource creditCardSource) {
			return PrefC.GetBool(PrefName.PaymentsPromptForPayType) && listPayType.SelectedIndex>=0 ? _listDefsPaymentType[listPayType.SelectedIndex].DefNum : GetPayTypeOfSetup(creditCardSource);
		}

		///<summary>Whether this user may save the payment with this date (the global lock date, the date limit of the permission); says so when not.</summary>
		private bool IsDateAuthorized(DateTime datePay) {
			if(IsNew) {//prevents backdating of initial payment
				return Security.IsAuthorized(EnumPermType.PaymentCreate,datePay);
			}
			//Editing an old entry will already be blocked if the date was too old, and user will not be able to click OK button
			//This catches it if user changed the date to be older. If user has SplitCreatePastLockDate permission and has not changed the date, then
			//it is okay to save the payment.
			return (Security.IsAuthorized(EnumPermType.SplitCreatePastLockDate,true) && _paymentOld.PayDate==datePay)
				|| Security.IsAuthorized(EnumPermType.PaymentEdit,datePay);
		}

		///<summary>The account Save links a payment of this type to; -1 leaves the transaction there is as it is, 0 makes none.</summary>
		private long GetAccountNumForPayType(long payType) {
			return textDepositAccount.Visible ? -1 : GetAccountNumOfAutoPay(payType);
		}

		///<summary>The account a new payment of this type is linked to, 0 for none.</summary>
		private long GetAccountNumOfAutoPay(long payType) {
			if(comboDepositAccount.Visible && comboDepositAccount.SelectedIndex>=0 && listPayType.SelectedIndex>=0 && _listDefsPaymentType[listPayType.SelectedIndex].DefNum==payType) {
				return _acctNumArrayDeposits[comboDepositAccount.SelectedIndex];
			}
			AccountingAutoPay accountingAutoPay=AccountingAutoPays.GetForPayType(payType);
			return accountingAutoPay==null ? 0 : AccountingAutoPays.GetPickListAccounts(accountingAutoPay).FirstOrDefault();
		}

		///<summary>The day a card transaction of this window was recorded with, once it was approved (a void: today). Nothing about that day or its accounting refuses the payment any more.</summary>
		private DateTime _datePayRecorded=DateTime.MinValue;
		///<summary>True once a void typed as a payment of its own was recorded: closing the window keeps it.</summary>
		private bool _isVoidRecorded;

		///<summary>True when the money has moved and the payment still has the day it was recorded with.</summary>
		private bool IsCardSettled() {
			return _datePayRecorded.Year>1880 && _datePayRecorded.Date==PIn.Date(textDate.Text).Date;
		}

		///<summary>An approved charge whose accounting transaction can no longer be made or changed: the payment is stored without it, and staff are told.</summary>
		private void TellAccountingByHand(string reason,long payNum=0) {
			SecurityLogs.MakeLogEntry(EnumPermType.CreditCardTerminal,_patient.PatNum,RecordReferenceText.Of(RecordKind.Payment,payNum==0 ? _payment.PayNum : payNum)
				+" was saved without its accounting transaction: its date or its transaction is locked.");
			MessageBox.Show(this,reason+"\r\n\r\n"+Lan.g(this,"The card transaction has gone through, so the payment is saved, but its accounting transaction could not be made or changed. Do that by hand in "
				+"Accounting."));
		}

		///<summary>Every void this window makes of a stored payment: the void payment and, where the payment has an accounting transaction, the opposite one.</summary>
		private Payment InsertVoidPayment(Payment payment,List<PaySplit> listPaySplits,string receipt,string payNote,CreditCardSource creditCardSource,double payAmt=0) {
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER
				return RecordVoidRouted(payment,receipt,payNote,payAmt);
			}
			if(_openApproval==null) {
				CardTransactionToVoid cardTransaction=CardTransactionToVoid.Parse(payNote);
				TakeApproval(creditCardSource,CardApproval.KindVoid,payAmt!=0 ? payAmt : payment.PayAmt,cardTransaction.Number,payNote,receipt);
			}
			OpenApproval openApproval=_openApproval!;
			openApproval.PaymentToVoid=payment;
			openApproval.ListPaySplits=listPaySplits;
			openApproval.VoidPayAmt=payAmt;
			List<PrepaymentReturn> listReturns=new List<PrepaymentReturn>();
			long payNumStored=openApproval.IsTriedBefore ? openApproval.Approval.GetPayNumStored(payment,payAmt) : 0;
			openApproval.IsTriedBefore=true;
			Payment paymentVoid=payNumStored!=0 ? Payments.FinishVoidPayment(payment,listPaySplits,payNumStored,listReturns)
				: Payments.InsertVoidPayment(payment,listPaySplits,receipt,payNote,creditCardSource,payAmt:payAmt,listReturns:listReturns);
			_openApproval=null;
			CardApprovalL.LogStored(openApproval.Approval,paymentVoid.PayNum);
			CardVoidL.MakeAccountingTransaction(payment.PayNum,paymentVoid);
			if(!_isReturnTold) {//made in the card company's own window, which asks nothing about it
				ShowReturned(this,listReturns);
			}
			return paymentVoid;
		}

		///<summary>A card run has written this into the note: the processor's numbers in it stay when the payment is saved (CardNote.WithoutCardNumbers).</summary>
		private void AddProcessorNote(string? text) {
			if(!string.IsNullOrEmpty(text)) {
				_payment.ProcessorNote+=text+"\n";
			}
		}

		///<summary>The new payment is a void: its date is the day of the void (owner, 2026-12-23), whatever was typed.</summary>
		private void SetDateToday() {
			textDate.Text=DateTime.Today.ToShortDateString();
			_payment.PayDate=DateTime.Today;
		}

		///<summary>The new payment is a void the processor made: recorded now, as an approved charge is, so that nothing Save may still ask or refuse loses it.</summary>
		private void RecordVoid(string answer,CreditCardSource creditCardSource) {
			_cardAnswer=answer;
			_payment.PaymentSource=creditCardSource;
			_payment.IsCcCompleted=true;
			RecordCardCharge("void");
			_isVoidRecorded=_payment.PayNum>0;
		}

		private static string GetReference(string label,string? number) {
			return string.IsNullOrEmpty(number) ? "" : label+" "+number;
		}

		private static string GetPayConnectTransactionName(OpenPmsDentalBusiness.PayConnectService.transType transType) {
			switch(transType) {
				case OpenPmsDentalBusiness.PayConnectService.transType.VOID:
					return "void";
				case OpenPmsDentalBusiness.PayConnectService.transType.RETURN:
					return "refund";
				case OpenPmsDentalBusiness.PayConnectService.transType.AUTH:
					return "authorization";
				default:
					return "sale";
			}
		}

		///<summary>The processor approved the transaction: the payment is stored with its amount, type, note and splits now, not when staff click Save (owner, 2026-12-23: "Yes, record it at
		///once"), so it is on the account whatever happens to this window. Save writes it again with what staff changed; Cancel voids it, which is a payment of its own.</summary>
		private void RecordCardCharge(string transaction="") {
			_isCCDeclined=false;
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER
				RecordCardRouted();
				return;
			}
			if(_payment.PayNum==0) {
				return;//an insurer's card: the insurance payment's window stores it
			}
			if(_approvedPaymentState!=null) {
				RecordOwnPayment(_approvedPaymentState);
				return;
			}
			_payment.PayNote=textNote.Text;
			//A stored payment on a deposit or with an accounting entry keeps its amount until Save, which checks both.
			bool isAmountStored=IsNew || (_loadData.Transaction==null && _payment.DepositNum==0);
			List<PaySplit> listPaySplits=new List<PaySplit>();
			if(isAmountStored) {
				_payment.PayAmt=PIn.Double(textAmount.Text);
				DateTime datePay=PIn.Date(textDate.Text);
				if(datePay.Year>1880) {
					_payment.PayDate=datePay;
				}
				_payment.PayType=GetPayTypeForCharge();
				//Copies: the window's own splits stay as they are, for staff to change until Save, which then replaces these.
				listPaySplits=_listPaySplits.FindAll(x => !CompareDouble.IsZero(x.SplitAmt));
				if(listPaySplits.Count==0) {
					listPaySplits.Add(MakeOneSplit());
				}
				listPaySplits=Payments.GetSplitsForAmount(listPaySplits,_payment.PayAmt);
				_payment.IsSplit=listPaySplits.Count>1;
			}
			else {
				_payment.PayAmt=_paymentOld.PayAmt;
			}
			try {
				Payments.Update(_payment,true);
			}
			catch(ApplicationException ex) {//a date in the future; Save asks for another
				ex.DoNothing();
				_payment.PayDate=DateTime.Today;
				Payments.Update(_payment,true);
			}
			if(isAmountStored) {
				listPaySplits.ForEach(x => x.DatePay=_payment.PayDate);
				PaySplits.Sync(listPaySplits,_payment.PayNum);
			}
			CardApproval? cardApproval=_openApproval?.Approval;
			_openApproval=null;//stored
			_datePayRecorded=_payment.PayDate;
			if(cardApproval!=null) {
				CardApprovalL.LogStored(cardApproval,_payment.PayNum);
				return;
			}
			LogCardCharge(_payment.PayNum,PIn.Double(textAmount.Text),transaction);
		}

		///<summary>The Audit Trail's line of an approved transaction, from the processor's last answer.</summary>
		private void LogCardCharge(long payNum,double amount,string transaction="") {
			CardTransactionToVoid cardTransaction=CardTransactionToVoid.Parse(_cardAnswer);
			string reference=GetReference("reference number",cardTransaction.RefNum)+GetReference("transaction",cardTransaction.TransactionId)
				+GetReference("payment",cardTransaction.PaySimplePaymentId)+GetReference("transaction",cardTransaction.GlobalPaymentsV2Id);
			CardApproval.TryWriteTerminalLine(_patient.PatNum,CardTransactionLog.GetApproved(GetProcessorName(),
				transaction!="" ? transaction : amount<0 ? "refund" : "sale",(decimal)Math.Abs(amount),reference,RecordReferenceText.Of(RecordKind.Payment,payNum)));
		}

		private string GetProcessorName() {
			return CardApproval.GetProcessor(_payment.PaymentSource);
		}

		///<summary>The type staff selected, else the one the processor's setup has, else the first: a payment without a type would be an income transfer. Save asks for one that is
		///missing.</summary>
		private long GetPayTypeForCharge() {
			if(!checkPayTypeNone.Checked && listPayType.SelectedIndex>=0 && listPayType.SelectedIndex<_listDefsPaymentType.Count) {
				return _listDefsPaymentType[listPayType.SelectedIndex].DefNum;
			}
			return GetPayTypeOfSetup(_payment.PaymentSource);
		}

		private long GetPayTypeOfSetup(CreditCardSource creditCardSource) {
			ProgramName programName=ProgramName.EdgeExpress;
			string property=ProgramProperties.PropertyDescs.EdgeExpress.PaymentType;
			switch(creditCardSource) {
				case CreditCardSource.PayConnect:
					programName=ProgramName.PayConnect;
					property="PaymentType";
					break;
				case CreditCardSource.PaySimple:
					programName=ProgramName.PaySimple;
					property=PaySimple.PropertyDescs.PaySimplePayTypeCC;
					break;
				case CreditCardSource.PaySimpleACH:
					programName=ProgramName.PaySimple;
					property=PaySimple.PropertyDescs.PaySimplePayTypeACH;
					break;
				case CreditCardSource.XServer:
					programName=ProgramName.Xcharge;
					property="PaymentType";
					break;
				case CreditCardSource.MeetInTheCloudTerminal:
					long payTypeV2=GlobalPaymentsV2.GetConfig(_payment.ClinicNum).PaymentTypeDefNum;
					return payTypeV2>0 ? payTypeV2 : GetFirstPayType();
			}
			long payType=PIn.Long(ProgramProperties.GetPropValForClinicOrDefault(Programs.GetProgramNum(programName),property,_payment.ClinicNum),hasExceptions:false);
			return _listDefsPaymentType.Any(x => x.DefNum==payType) ? payType : GetFirstPayType();
		}

		private long GetFirstPayType() {
			return _listDefsPaymentType.FirstOrDefault()?.DefNum??0;
		}

		///<summary>The processor did not approve the transaction. The try is in the Audit Trail; the payment gets nothing of it, and an earlier approved charge on it stays.</summary>
		private void TakeCardDecline(string processor,string transaction,decimal amount,string reference) {
			EndCard(CardOutcome.Declined);
			if(!LedgerCalls.IsOn()) {
				SecurityLogs.MakeLogEntry(EnumPermType.CreditCardTerminal,_patient.PatNum,CardTransactionLog.GetNotApproved(processor,transaction,amount,reference));
			}
			if(_approvedPaymentState!=null) {
				_approvedPaymentState.Result=CardRunResult.Declined;
			}
			if(_payment.IsCcCompleted) {
				return;
			}
			_isCCDeclined=true;
			_indexPayTypeDeclined=listPayType.SelectedIndex;
		}

		///<summary>False when the last card try was declined and there is nothing to save: a declined card leaves no payment of $0 (owner, 2026-12-23: "Only in the card list"). Another payment
		///type selected after it is another way to pay, saved with its amount when the user says so. Never touches a payment that may have been charged.</summary>
		private bool IsSaveAllowedAfterDecline() {
			if(!_isCCDeclined) {
				return true;
			}
			if(_cardChargeDoubt!=null || checkPayTypeNone.Checked) {//an earlier transaction that may have gone through; or a transfer
				_isCCDeclined=false;
				return true;
			}
			if(listPayType.SelectedIndex>=0 && listPayType.SelectedIndex!=_indexPayTypeDeclined && _indexPayTypeDeclined!=-2) {
				string text=Lan.g(this,"The card was declined. Save this as a payment of")+" "+PIn.Double(textAmount.Text).ToStringNetFx("c")+", "
					+_listDefsPaymentType[listPayType.SelectedIndex].ItemName+"?";
				if(MessageBox.Show(this,text,"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					return false;
				}
				_isCCDeclined=false;
				return true;
			}
			if(!IsNew) {
				MsgBox.Show(this,"The card was declined, so there is nothing to save. The payment stays as it was. If the patient pays another way, select another payment type.");
				return false;
			}
			if(MsgBox.Show(this,MsgBoxButtons.YesNo,"The card was declined, so no payment is saved. The try is in the Audit Trail. Close this window? If the patient pays another way, click No "
				+"and select another payment type."))
			{
				DialogResult=DialogResult.Cancel;
				Close();//which takes the new payment's empty row away
			}
			return false;
		}

		///<summary>False when an earlier transaction of this window has no known result and the user does not want to run another.</summary>
		private bool AskCardAgain() {
			return _cardChargeDoubt==null || MessageBox.Show(this,_cardChargeDoubt.GetAskAgainText(),"",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		///<summary>A transaction without a known result: not a decline, so the amount stays; the Audit Trail and the payment's note say it, and staff are told what to do. isShown and
		///isLogged: the processor's window has done that already. Returns the text for a note that is not this window's (the insurance payment's).</summary>
		private string TakeCardChargeDoubt(CardChargeDoubt cardChargeDoubt,bool isShown=false,bool isLogged=false) {
			_cardChargeDoubt=cardChargeDoubt;
			if(_approvedPaymentState!=null) {
				_approvedPaymentState.Result=CardRunResult.Doubt;
			}
			_isCCDeclined=false;
			_indexPayTypeDeclined=-2;
			string text=cardChargeDoubt.GetLogText();
			EndCard(CardOutcome.Unknown);
			if(!isLogged && !LedgerCalls.IsOn()) {
				SecurityLogs.MakeLogEntry(EnumPermType.CreditCardTerminal,_patient.PatNum,text);
			}
			textNote.Text+=(textNote.Text=="" ? "" : Environment.NewLine)+text;
			AddProcessorNote(text);
			if(_payment.PayNum>0 && !LedgerCalls.IsOn()) {//through the API it is in the list of card transactions, with an alert
				//Now, so that it is there if the program ends before Save; the note alone, because the window keeps in _payment what it works with (PayAmt is what its splits leave over).
				Payment paymentWithNote=_paymentOld.Clone();
				paymentWithNote.PayNote=textNote.Text;
				paymentWithNote.ProcessorNote=_payment.ProcessorNote;
				Payments.Update(paymentWithNote,_paymentOld);
			}
			if(!isShown) {
				MessageBox.Show(this,cardChargeDoubt.GetUserText());
			}
			return text;
		}

		///<summary>The payment with its whole amount, to make its void of. In _payment, PayAmt is what the splits leave over (PaymentEdit.Init), 0 for a stored payment.</summary>
		private Payment GetPaymentToVoid() {
			Payment payment=_payment.Clone();
			payment.PayAmt=IsNew ? PIn.Double(textAmount.Text) : _paymentOld.PayAmt;
			return payment;
		}

		private static void LogVoidPayment(Payment paymentVoid) {
			if(LedgerCalls.IsOn()) {
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.PaymentCreate,paymentVoid.PatNum,RecordReferenceText.Of(RecordKind.Patient,paymentVoid.PatNum)+", "
				+paymentVoid.PayAmt.ToStringNetFx("c"));
		}

		///<summary>A void the processor refused or did not answer: the payment stays as it is. isRefused: it answered.</summary>
		private void LogVoidNotDone(string processor,string reference,bool isRefused=false) {
			EndCard(isRefused ? CardOutcome.Declined : CardOutcome.Unknown);
			if(LedgerCalls.IsOn()) {
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.CreditCardTerminal,_patient.PatNum,processor+" did not confirm the void of "+reference+", "+_payment.PayAmt.ToStringNetFx("c")
				+". The payment was kept.");
		}

		///<summary>True when the window closes on a payment whose CareCredit purchase is still open: the payment, saved before the page opened, stays, because the purchase may have
		///been made. Says so.</summary>
		private bool IsKeptForCareCredit() {
			if(_careCreditWebResponseNumOpen==0) {
				return false;
			}
			MsgBox.Show(this,"CareCredit's answer for this payment is not known, so the payment stays on the account. Check the purchase in CareCredit. If it was not made, delete the payment.");
			return true;
		}
	}
}

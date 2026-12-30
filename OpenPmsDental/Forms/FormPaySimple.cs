using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using System.Text.RegularExpressions;
using System.Linq;
using System.IO;
using CodeBase;
using MigraDoc.DocumentObjectModel;
using OpenPmsDentalBusiness.VendorDirect;
using CardTransaction=OpenPmsDentalBusiness.Api.CardTransaction;

namespace OpenPmsDental {
	public partial class FormPaySimple:FormODBase {

		///<summary>Only to be used outside of the form.  
		///Set on OK_Click to discourage using it in the form.
		///Contains the important details of what happened with PaySimple</summary>
		public PaySimple.ApiResponse ApiResponseOut;
		///<summary>Opening the PayConnect or PaySimple window from FormPayment, and then closing them, can set isCcDeclined to True.
		///This is because FormPayment didn't know if a transaction was attempted or not, and was assuming it was.
		///This can cause the payment amount to be reset to $0. So, this bool indicates if we have actually attempted a transaction.</summary>
		public bool WasPaymentAttempted=false;
		///<summary>True once PaySimple was asked, whatever it answered. False when the user stopped before that: that is no try the payment window has to tell of.</summary>
		private bool _wasSent;
		///<summary>ANS-LEDGER: the payment this window is opened from is in locked time: a void is all it may get.</summary>
		public bool IsVoidOnly;
		///<summary>The patient's payments, to know how much a void or a return gives back. Read in the background when one of the two is chosen; null until then, and for an insurer's card.</summary>
		private List<Payment> _listPayments;
		///<summary>Set by the payment window: whether the payment could be saved after a transaction (is it a void, is it ACH), with a message when not. Asked before anything is charged.</summary>
		public Func<bool,bool,bool> FuncIsTransactionAllowed;
		///<summary>Set by the payment window: asks before a sale of an amount that the patient's card was charged today already. False: don't charge.</summary>
		public Func<decimal,bool> FuncAskSameAmount;
		///<summary>What was asked of PaySimple, as staff call it.</summary>
		public string TransactionName {
			get {
				if(tabControl.SelectedTab!=tabCredit) {
					return "ACH sale";
				}
				return _transType==PaySimple.TransType.RETURN ? "refund" : _transType==PaySimple.TransType.VOID ? "void" : _transType==PaySimple.TransType.AUTH ? "authorization" : "sale";
			}
		}
		///<summary>BUGS-LEDGER: the transaction of this window whose result is not known, or null.</summary>
		public CardChargeDoubt ChargeDoubtOut;
		///<summary>MA-ROUTE-LEDGER, set by the opener while the ledger is saved through the OpenPMS API: called just before PaySimple is asked, with the kind, the amount and whether it is a bank account.
		///False: it must not be asked. The opener ends the transaction when this window is closed.</summary>
		public Func<string,decimal,bool,bool> FuncStartCard;
		///<summary>With FuncStartCard: our Reference of the transaction that was started, which PaySimple gets as the order's number.</summary>
		public Func<string> FuncGetReference;
		///<summary>With FuncStartCard: the card or bank account to save with the transaction's result, null for none.</summary>
		public CreditCard CreditCardToSave;
		///<summary>MA-ROUTE-LEDGER: the number of the charge that a void or refund was asked for, as staff typed it.</summary>
		public string NumberOriginal => textRefNumber.Text;
		///<summary>With FuncStartCard, called after it: what came of it when the server asked PaySimple, null when this window asks. What staff have to know of it has been shown.</summary>
		public Func<CardServerEnd> FuncRunByServer;
		///<summary>With FuncStartCard, called after it, for a call that this window makes itself: PaySimple's login of this transaction, until it is disposed. Null when the settings have it.</summary>
		public Func<IDisposable> FuncUseLogin;
		///<summary>What is about to be started needs nothing that was typed here but the payment's number: a void, a return, or a sale on a card or account that PaySimple holds. The server can ask then.</summary>
		public bool CanServerRun {
			get {
				bool isCredit=tabControl.SelectedTab==tabCredit;
				if(_isAddingCard || (isCredit && _transType==PaySimple.TransType.AUTH)) {
					return false;
				}
				if(isCredit && IsGivingBack) {
					return true;
				}
				return !(isCredit ? checkOneTimePayment : checkOneTimePaymentACH).Checked && !string.IsNullOrWhiteSpace(_creditCard?.PaySimpleToken) && _creditCard.IsPaySimpleACH()!=isCredit;
			}
		}
		///<summary>The server sent it and nobody knows yet, or at all, what came of it: staff were told.</summary>
		public bool IsDoubtShown;
		private bool _isStarted;

		///<summary>Once for each window: a second request, for a customer that PaySimple no longer has, is the same transaction.</summary>
		private bool StartCard(string kind,bool isAch) {
			if(FuncStartCard==null || _isStarted) {
				return true;
			}
			_isStarted=FuncStartCard(kind,PIn.Decimal(isAch ? textAmountACH.Text : textAmount.Text),isAch);
			return _isStarted;
		}

		///<summary>After StartCard. True: the server asked PaySimple, and apiResponse is its approval, null for none. False: this window has to ask.</summary>
		private bool TryRunByServer(PaySimple.TransType transType,out PaySimple.ApiResponse apiResponse) {
			apiResponse=null;
			CardServerEnd cardServerEnd=FuncRunByServer?.Invoke();
			if(cardServerEnd==null) {
				return false;
			}
			CardTransaction cardTransaction=cardServerEnd.CardTransactionCur;
			_wasSent=cardServerEnd.Result!=CardServerResult.NotDone || cardTransaction?.State==CardOutcome.Declined;
			if(cardServerEnd.Result==CardServerResult.Approved) {
				bool isAch=cardTransaction.Source==nameof(CreditCardSource.PaySimpleACH);
				apiResponse=new PaySimple.ApiResponse { TransType=transType,IsByServer=true,NoteOfServer=cardTransaction.NoteText??"",TransactionReceipt=cardTransaction.ReceiptText??"",
					RefNumber=cardTransaction.TransactionID??"",Amount=cardTransaction.AmountApproved??cardTransaction.Amount??0,PaySimpleToken=_creditCard?.PaySimpleToken??"",
					CCSource=isAch ? CreditCardSource.PaySimpleACH : CreditCardSource.PaySimple };
			}
			else if(cardServerEnd.Result==CardServerResult.Unknown) {
				IsDoubtShown=true;
				ChargeDoubtOut=MakeDoubt("order number "+(FuncGetReference?.Invoke()??""),cardServerEnd.Text);
			}
			return true;
		}

		private void PrintReceiptOfServer(PaySimple.ApiResponse apiResponse) {
			CardApprovalL.TryAfterApproval(Lan.g("CardApprovalL","The card company approved the transaction. Its receipt could not be made or printed."),() => PrintReceipt(apiResponse.TransactionReceipt));
		}

		///<summary>With the server's way the settings of the payment's clinic are looked at only here, when this window has to ask PaySimple itself.</summary>
		private bool IsSetupForOwnRun() {
			return !CardServerCalls.IsOffered() || PaySimple.HasCredentials(_clinicNum) || TellNoCredentials();
		}

		private bool TellNoCredentials() {
			MsgBox.Show(this,"The PaySimple username and/or key has not been set.");
			return false;
		}

		private Patient _patient;
		private MagstripCardParser _magstripCardParser=null;
		private PaySimple.TransType _transType=PaySimple.TransType.SALE;
		private CreditCard _creditCard;
		private bool _isAddingCard;
		private long _clinicNum;
		private Program _program;
		///<summary>Some card readers have CR/Enter track separators, 
		///which would cause our parsing logic to happen before the magstripe reader finished outputting the data.
		///We add a timer delay to attempt to compensate for this functionality.</summary>
		private bool _hasSwipedCard;
		private string _carrierName;

		public FormPaySimple(long clinicNum,Patient patient,decimal amount,CreditCard creditCard,bool isAddingCard=false,string carrierName="") {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			textAmount.Text=POut.Decimal(amount);
			textAmountACH.Text=POut.Decimal(amount);
			_clinicNum=clinicNum;
			_patient=patient;
			_creditCard=creditCard;
			_isAddingCard=isAddingCard;
			_carrierName=carrierName;
		}

		private void FormPaySimple_Load(object sender,EventArgs e) {
			_program=Programs.GetCur(ProgramName.PaySimple);
			if(_program==null) {
				MsgBox.Show(this,"PaySimple does not exist in the database.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(_patient==null || _patient.PatNum==0) {//Prepaid card
				radioAuthorization.Enabled=false;
				checkOneTimePayment.Checked=true;
				checkOneTimePayment.Enabled=false;
				tabControl.TabPages.Remove(tabACH);
			}
			else {
				checkOneTimePayment.Checked=!PrefC.GetBool(PrefName.StoreCCtokens);
				checkOneTimePaymentACH.Checked=!PrefC.GetBool(PrefName.StoreCCtokens);
				textZipCode.Text=_patient.Zip;
				textNameOnCard.Text=_patient.GetNameFL();
				if(_creditCard!=null) {
					FillFieldsFromCard();
				}
			}
			if(PIn.Bool(ProgramProperties.GetPropVal(_program.ProgramNum,PaySimple.PropertyDescs.PaySimplePrintReceipt,_clinicNum))) {
				checkPrintReceipt.Checked=true;
				checkPrintReceiptACH.Checked=true;
			}
			if(_isAddingCard) {
				radioAuthorization.Checked=true;
				_transType=PaySimple.TransType.AUTH;
				groupTransType.Enabled=false;
				labelAmount.Visible=false;
				textAmount.Visible=false;
				labelAmountACH.Visible=false;
				textAmountACH.Visible=false;
				checkOneTimePayment.Checked=false;
				checkOneTimePayment.Enabled=false;
				checkOneTimePaymentACH.Checked=false;
				checkOneTimePaymentACH.Enabled=false;
				checkPrintReceipt.Checked=false;
				checkPrintReceipt.Enabled=false;
				checkPrintReceiptACH.Checked=false;
				checkPrintReceiptACH.Enabled=false;
			}
			if(PIn.Bool(ProgramProperties.GetPropVal(_program.ProgramNum,PaySimple.PropertyDescs.PaySimplePreventSavingNewCC,_clinicNum))) {
				textCardNumber.ReadOnly=true;
				textRoutingNumber.ReadOnly=true;
				textCheckSaveNumber.ReadOnly=true;
				textBankName.ReadOnly=true;
			}
			if(IsVoidOnly) {
				radioVoid_Click(this,new EventArgs());
				groupTransType.Enabled=false;
			}
			if(IsVoidOnly || _creditCard==null || !_creditCard.IsPaySimpleACH()) {
				textCardNumber.Select();
				return;
			}
			tabControl.SelectedTab=tabACH;
			textRoutingNumber.Select();
		}

		private void FillFieldsFromCard() {
			//User selected a credit card from drop down.
			if(_creditCard.CCNumberMasked!="") {
				if(_creditCard.IsPaySimpleACH()) {
					textCheckSaveNumber.Text=CardNumberMask.Mask(_creditCard.CCNumberMasked);
				}
				else {
					textCardNumber.Text=CardNumberMask.Mask(_creditCard.CCNumberMasked);
				}
			}
			if(_creditCard.CCExpiration!=null && _creditCard.CCExpiration.Year>2005) {
				textExpDate.Text=_creditCard.CCExpiration.ToString("MMyy");
			}
			if(_creditCard.Zip!="") {
				textZipCode.Text=_creditCard.Zip;
			}
			if(!string.IsNullOrWhiteSpace(_creditCard.PaySimpleToken)) {
				checkOneTimePayment.Checked=false;
				checkOneTimePayment.Enabled=false;
				textSecurityCode.ReadOnly=true;
				textZipCode.ReadOnly=true;
				textNameOnCard.ReadOnly=true;
				textCardNumber.ReadOnly=true;
				textExpDate.ReadOnly=true;
				radioAuthorization.Enabled=false;
				textCheckSaveNumber.ReadOnly=true;
				textRoutingNumber.ReadOnly=true;
				textBankName.ReadOnly=true;
				checkOneTimePaymentACH.Checked=false;
				checkOneTimePaymentACH.Enabled=false;
				//We don't store whether it's a checkings or savings account.
				radioCheckings.Checked=false;
				radioSavings.Checked=false;
				groupBankAccountType.Enabled=false;
			}
			else if(!string.IsNullOrEmpty(_creditCard.XChargeToken) || !string.IsNullOrEmpty(_creditCard.PayConnectToken)) {
				//No token for this cc. Have the user enter the cc info.
				textCardNumber.Text="";
			}
		}

		private void radioSale_Click(object sender,EventArgs e) {
			radioSale.Checked=true;
			radioAuthorization.Checked=false;
			radioVoid.Checked=false;
			radioReturn.Checked=false;
			textRefNumber.Visible=false;
			labelRefNumber.Visible=false;
			textAmount.Visible=true;
			_transType=PaySimple.TransType.SALE;
			if(!checkPrintReceipt.Enabled) {
				checkPrintReceipt.Enabled=true;
				checkPrintReceipt.Checked=PIn.Bool(ProgramProperties.GetPropVal(_program.ProgramNum,PaySimple.PropertyDescs.PaySimplePrintReceipt,_clinicNum));
			}
			textCardNumber.Focus();//Usually transaction type is chosen before card number is entered, but textCardNumber box must be selected in order for card swipe to work.
		}

		private void radioAuthorization_Click(object sender,EventArgs e) {
			radioSale.Checked=false;
			radioAuthorization.Checked=true;
			radioVoid.Checked=false;
			radioReturn.Checked=false;
			textRefNumber.Visible=false;
			labelRefNumber.Visible=false;
			textAmount.Visible=false;
			_transType=PaySimple.TransType.AUTH;
			checkPrintReceipt.Checked=false;
			checkPrintReceipt.Enabled=false;
			textCardNumber.Focus();//Usually transaction type is chosen before card number is entered, but textCardNumber box must be selected in order for card swipe to work.
		}

		///<summary>Without them the question before a void or a return doesn't name the amount.</summary>
		private async void ReadPayments() {
			if(_listPayments!=null || _patient==null || _patient.PatNum==0) {
				return;
			}
			long patNum=_patient.PatNum;
			try {
				_listPayments=await System.Threading.Tasks.Task.Run(() => Payments.Refresh(patNum));
			}
			catch(Exception ex) {
				Logger.WriteLine("The payments of PatNum "+patNum+" could not be read: "+ex.GetType().Name,"PaySimple");
			}
		}

		private void radioVoid_Click(object sender,EventArgs e) {
			radioSale.Checked=false;
			radioAuthorization.Checked=false;
			radioVoid.Checked=true;
			radioReturn.Checked=false;
			textRefNumber.Visible=true;
			labelRefNumber.Visible=true;
			labelRefNumber.Text=Lan.g(this,"Ref Number");
			textAmount.Visible=false;
			_transType=PaySimple.TransType.VOID;
			ReadPayments();
			if(!checkPrintReceipt.Enabled) {
				checkPrintReceipt.Enabled=true;
				checkPrintReceipt.Checked=PIn.Bool(ProgramProperties.GetPropVal(_program.ProgramNum,PaySimple.PropertyDescs.PaySimplePrintReceipt,_clinicNum));
			}
			textCardNumber.Focus();//Usually transaction type is chosen before card number is entered, but textCardNumber box must be selected in order for card swipe to work.
		}

		private void radioReturn_Click(object sender,EventArgs e) {
			radioSale.Checked=false;
			radioAuthorization.Checked=false;
			radioVoid.Checked=false;
			radioReturn.Checked=true;
			textRefNumber.Visible=true;
			labelRefNumber.Visible=true;
			labelRefNumber.Text=Lan.g(this,"Ref Number");
			textAmount.Visible=false;
			_transType=PaySimple.TransType.RETURN;
			ReadPayments();
			if(!checkPrintReceipt.Enabled) {
				checkPrintReceipt.Enabled=true;
				checkPrintReceipt.Checked=PIn.Bool(ProgramProperties.GetPropVal(_program.ProgramNum,PaySimple.PropertyDescs.PaySimplePrintReceipt,_clinicNum));
			}
			textCardNumber.Focus();//Usually transaction type is chosen before card number is entered, but textCardNumber box must be selected in order for card swipe to work.
		}

		private void textCardNumber_KeyPress(object sender,KeyPressEventArgs e) {
			if(String.IsNullOrEmpty(textCardNumber.Text)) {
				return;
			}
			if(textCardNumber.Text.StartsWith("%") && e.KeyChar == 13) {
				e.Handled=true;
				_hasSwipedCard=true;
			}
			//Restart the timer if data is still coming in after enter was pressed
			if(_hasSwipedCard) {
				timerParseCardSwipe.Stop();
				timerParseCardSwipe.Start();
			}
		}

		private void timerParseCardSwipe_Tick(object sender,EventArgs e) {
			timerParseCardSwipe.Stop();
			ParseSwipedCard(textCardNumber.Text);
			_hasSwipedCard=false;
		}

		private void ParseSwipedCard(string data) {
			Clear();
			try {
				_magstripCardParser=new MagstripCardParser(data);
			}
			catch(MagstripCardParseException) {
				MessageBox.Show(this,"Could not read card, please try again.","Card Error",MessageBoxButtons.OK,MessageBoxIcon.Error);
			}
			if(_magstripCardParser!=null) {
				textCardNumber.Text=_magstripCardParser.AccountNumber;
				textExpDate.Text=_magstripCardParser.ExpirationMonth.ToString().PadLeft(2,'0')+(_magstripCardParser.ExpirationYear%100).ToString().PadLeft(2,'0');
				textNameOnCard.Text=_magstripCardParser.FirstName+" "+_magstripCardParser.LastName;
				GetNextControl(textNameOnCard,true).Focus();//Move forward to the next control in the tab order.
			}
		}

		private void Clear() {
			textCardNumber.Text="";
			textExpDate.Text="";
			textNameOnCard.Text="";
			textSecurityCode.Text="";
			textZipCode.Text="";
		}

		///<summary>Processes a PaySimple payment via the PaySimple API.</summary>
		private PaySimple.ApiResponse ProcessPayment(int expYear,int expMonth) {
			PaySimple.ApiResponse apiResponseRetVal=null;
			string refNumber="";
			if(_transType==PaySimple.TransType.VOID || _transType==PaySimple.TransType.RETURN) {
				refNumber=textRefNumber.Text;
			}
			string magData=null;
			if(_magstripCardParser!=null) {
				magData=_magstripCardParser.Track2;
			}
			string cardNumber=textCardNumber.Text;
			//if using a stored CC and there is an X-Charge token saved for the CC and the user enters the whole card number to get a PaySimple token
			//and the number entered doesn't have the same last 4 digits and exp date, then assume it's not the same card and clear out the X-Charge token.
			if(!IsGivingBack
				&& _creditCard!=null //using a saved CC
				&& !string.IsNullOrEmpty(_creditCard.XChargeToken) //there is an X-Charge token saved
				&& (StringTools.TruncateBeginning(cardNumber,4)!=StringTools.TruncateBeginning(_creditCard.CCNumberMasked,4) //the card number entered doesn't have the same last 4 digits
					|| expYear!=_creditCard.CCExpiration.Year //the card exp date entered doesn't have the same year
					|| expMonth!=_creditCard.CCExpiration.Month)) //the card exp date entered doesn't have the same month
			{
				if(MsgBox.Show(this,MsgBoxButtons.YesNo,"The card number or expiration date entered does not match the X-Charge card on file.  Do you wish "
					+"to replace the X-Charge card with this one?"))
				{
					_creditCard.XChargeToken="";
				}
				else {
					Cursor=Cursors.Default;
					return null;
				}
			}
			//if the user has chosen to store CC tokens and the stored CC has a token and the token is not expired,
			//then use it instead of the CC number and CC expiration.
			if(!checkOneTimePayment.Checked
				&& _creditCard!=null //if the user selected a saved CC
				&& !string.IsNullOrWhiteSpace(_creditCard.PaySimpleToken)) //there is a stored token for this card
			{
				if(_creditCard.CCExpiration.Year>1880) {//a bank account has none
					expYear=_creditCard.CCExpiration.Year;
					expMonth=_creditCard.CCExpiration.Month;
				}
			}
			else if(!IsGivingBack && PIn.Bool(ProgramProperties.GetPropVal(_program.ProgramNum,PaySimple.PropertyDescs.PaySimplePreventSavingNewCC,_clinicNum))) {
				MsgBox.Show(this,"Cannot add a new credit card.");
				return null;
			}
			try {
				apiResponseRetVal=ProcessPaymentHelper(expYear, expMonth);
			}
			catch(PaySimpleException ex) {
				//Only handling PaySimpleException all other exceptions handled in ProcessPaymentHelperMethod
				if(ex.ErrorType==PaySimpleError.CustomerDoesNotExist) {
					PatientLinks.DeletePatNumTos(ex.CustomerId,PatientLinkType.PaySimple);
					apiResponseRetVal=ProcessPaymentHelper(expYear, expMonth, true);
				}
			}
			if(apiResponseRetVal==null) { 
				return null;
			}
			if(_transType.In(PaySimple.TransType.SALE,PaySimple.TransType.RETURN,PaySimple.TransType.VOID)) {//Only print a receipt if transaction is an approved SALE, RETURN, or VOID			
				//The isSwiped boolean could be incorrectly set if the user swipes a card and then changes the data that was entered to a different card.
				bool isVoidingRefund=PIn.Double(textAmount.Text)>0 && _transType==PaySimple.TransType.VOID;
				CardApprovalL.TryAfterApproval(Lan.g("CardApprovalL","The card company approved the transaction. Its receipt could not be made or printed."),() => {
					apiResponseRetVal.BuildReceiptString(cardNumber,expMonth,expYear,textNameOnCard.Text,_clinicNum,_magstripCardParser!=null,
						isVoidingRefund:isVoidingRefund);
					if(checkPrintReceipt.Checked) {
						PrintReceipt(apiResponseRetVal.TransactionReceipt);
					}
				});
			}
			if(apiResponseRetVal.IsByServer || checkOneTimePayment.Checked || _transType.In(PaySimple.TransType.RETURN,PaySimple.TransType.VOID)) {//not storing the card token
				return apiResponseRetVal;//a void or refund answers with the card of the payment it undoes, which is not always the card selected here
			}
			CardApprovalL.TryAfterApproval(Lan.g("CardApprovalL","The card company approved the transaction. The card or account could not be saved."),() =>
				UpsertCreditCard(apiResponseRetVal,StringTools.TruncateBeginning(textCardNumber.Text,4).PadLeft(textCardNumber.Text.Length,'X'),CreditCardSource.PaySimple,
					new DateTime(expYear,expMonth,DateTime.DaysInMonth(expYear,expMonth))));
			return apiResponseRetVal;
		}

		///<summary>Processes a PaySimple ACH payment via the PaySimple API.</summary>
		private PaySimple.ApiResponse ProcessPaymentACH() {
			PaySimple.ApiResponse apiResponseRetVal=null;
			string accountNumber=textCheckSaveNumber.Text;
			//if the user has chosen to store CC tokens and the stored CC has a token and the token is not expired,
			//then use it instead of the CC number and CC expiration.
			bool isSavedAccount=!checkOneTimePaymentACH.Checked
				&& _creditCard!=null //if the user selected a saved CC
				&& !string.IsNullOrWhiteSpace(_creditCard.PaySimpleToken) //there is a stored token for this card
				&& _creditCard.IsPaySimpleACH();
			if(!isSavedAccount && PIn.Bool(ProgramProperties.GetPropVal(_program.ProgramNum,PaySimple.PropertyDescs.PaySimplePreventSavingNewCC,_clinicNum))) {
				MsgBox.Show(this,"Cannot add a new ACH payment.");
				return null;
			}
			if(!StartCard(_isAddingCard ? CardKinds.SaveCard : CardKinds.Sale,isAch:true)) {
				return null;
			}
			if(TryRunByServer(PaySimple.TransType.SALE,out apiResponseRetVal)) {
				if(apiResponseRetVal!=null && checkPrintReceiptACH.Checked) {
					PrintReceiptOfServer(apiResponseRetVal);
				}
				return apiResponseRetVal;
			}
			if(!IsSetupForOwnRun()) {
				return null;
			}
			_wasSent=true;
			try {
				using IDisposable login=FuncUseLogin?.Invoke();
				if(_isAddingCard) {
					apiResponseRetVal=PaySimple.AddACHAccount(_patient,textRoutingNumber.Text,textCheckSaveNumber.Text,textBankName.Text,radioCheckings.Checked,_clinicNum);
				}
				else {
					apiResponseRetVal=PaySimple.MakePaymentACH(_patient,_creditCard,PIn.Decimal(textAmountACH.Text),textRoutingNumber.Text,textCheckSaveNumber.Text,
						textBankName.Text,radioCheckings.Checked,checkOneTimePaymentACH.Checked,_clinicNum,FuncGetReference?.Invoke()??"");
				}
			}
			catch(PaySimpleException ex) {
				MessageBox.Show(ex.Message);
				if(ex.ErrorType==PaySimpleError.CustomerDoesNotExist && MsgBox.Show(this,MsgBoxButtons.OKCancel,
					"Delete the link to the customer id for this patient?")) 
				{
					PatientLinks.DeletePatNumTos(ex.CustomerId,PatientLinkType.PaySimple);
				}
				return null;
			}
			catch(PaySimpleResultUnknownException ex) {
				ShowResultUnknown(ex);
				return null;
			}
			catch(ODException ex) {
				MessageBox.Show(ex.Message);//This should have already been Lans.g if applicable.
				return null;
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"Error:")+" "+ex.Message,ex);
				return null;
			}
			//The payment's settlement is tracked locally: FormPayment stores the PaySimple payment ID in payment.ExternalId with PaymentStatus
			//PaySimpleAchPosted, and PaySimpleAchStatusSync asks PaySimple for its status. Nothing is registered anywhere else.
			if(!_isAddingCard) {
				CardApprovalL.TryAfterApproval(Lan.g("CardApprovalL","The card company approved the transaction. Its receipt could not be made or printed."),() => {
					apiResponseRetVal.BuildReceiptString(accountNumber,-1,-1,_patient?.GetNameFL(),_clinicNum,wasSwiped: false,isACH:true);
					if(checkPrintReceiptACH.Checked) {
						PrintReceipt(apiResponseRetVal.TransactionReceipt);
					}
				});
			}
			if(checkOneTimePaymentACH.Checked) {//not storing the account token
				return apiResponseRetVal;
			}
			CreditCardSource source=_creditCard!=null && _creditCard.IsPaySimpleACH() ? _creditCard.CCSource : CreditCardSource.PaySimpleACH;//also on a saved card that had no number of PaySimple's
			string numberMasked=StringTools.TruncateBeginning(textCheckSaveNumber.Text,4).PadLeft(textCheckSaveNumber.Text.Length,'*');
			if(_isAddingCard) {
				UpsertCreditCard(apiResponseRetVal,numberMasked,source,DateTime.MinValue);//no money moved
				return apiResponseRetVal;
			}
			CardApprovalL.TryAfterApproval(Lan.g("CardApprovalL","The card company approved the transaction. The card or account could not be saved."),() => UpsertCreditCard(apiResponseRetVal,numberMasked,source,DateTime.MinValue));
			return apiResponseRetVal;
		}

		private void UpsertCreditCard(PaySimple.ApiResponse apiResponse,string creditCardNumberMasked,CreditCardSource creditCardSource,DateTime dateCCExp) {
			if(_creditCard==null) {//new account
				_creditCard=new CreditCard();
				_creditCard.IsNew=true;
				_creditCard.PatNum=_patient.PatNum;
				_creditCard.ItemOrder=CreditCards.GetItemOrderOfNew(_patient.PatNum);
			}
			if(dateCCExp.Year > 1880) {
				_creditCard.CCExpiration=dateCCExp;
			}
			_creditCard.CCNumberMasked=creditCardNumberMasked;
			_creditCard.Zip=textZipCode.Text;
			PaySimple.SetToken(_creditCard,apiResponse.PaySimpleToken,_clinicNum);
			_creditCard.CCSource=creditCardSource;
			if(FuncStartCard!=null) {//MA-ROUTE-LEDGER: with the transaction's result
				CreditCardToSave=_creditCard;
				return;
			}
			if(_creditCard.IsNew) {
				_creditCard.ClinicNum=_clinicNum;
				_creditCard.Procedures=PrefC.GetString(PrefName.DefaultCCProcs);
				CreditCards.Insert(_creditCard);
				SecurityLogs.MakeLogEntry(EnumPermType.CreditCardEdit,_patient.PatNum,"Credit Card Added");
			}
			else {
				CreditCards.Update(_creditCard);
			}
		}

		private void PrintReceipt(string receiptStr) {
			string[] stringArrayReceiptLines=receiptStr.Split(new string[] { Environment.NewLine },StringSplitOptions.None);
			MigraDoc.DocumentObjectModel.Document document=MigraDocHelper.CreateDocument();
			MigraDoc.DocumentObjectModel.PageSetup pageSetup=MigraDocHelper.GetPageSetup(document);
			pageSetup.PageWidth=Unit.FromInch(3.0);
			pageSetup.PageHeight=Unit.FromInch(0.181*stringArrayReceiptLines.Length+0.56);//enough to print receipt text plus 9/16 inch (0.56) extra space at bottom.
			pageSetup.TopMargin=Unit.FromInch(0.25);
			pageSetup.LeftMargin=Unit.FromInch(0.25);
			pageSetup.RightMargin=Unit.FromInch(0.25);
			MigraDoc.DocumentObjectModel.Font fontXBody=MigraDocHelper.CreateFont(8,false);
			fontXBody.Name=FontFamily.GenericMonospace.Name;
			MigraDoc.DocumentObjectModel.Section section=MigraDocHelper.AddSection(document);
			Paragraph paragraph=section.AddParagraph();
			ParagraphFormat paragraphFormat=new ParagraphFormat();
			paragraphFormat.Alignment=ParagraphAlignment.Left;
			paragraphFormat.Font=fontXBody;
			paragraph.Format=paragraphFormat;
			paragraph.AddFormattedText(receiptStr,fontXBody);
			MigraDocPrintDocument migraDocPrintDocument=new MigraDocPrintDocument();
			MigraDoc.Rendering.DocumentRenderer documentRenderer=new MigraDoc.Rendering.DocumentRenderer(document);
			documentRenderer.PrepareDocument();
			migraDocPrintDocument.Renderer=documentRenderer;
			//TODO: Implement ODprintout pattern - MigraDoc
			if(ODBuild.IsDebug()) {
				using FormRpPrintPreview formRpPrintPreview=new FormRpPrintPreview(migraDocPrintDocument);
				formRpPrintPreview.ShowDialog();
				return;
			}
			if(PrinterL.SetPrinter(pd2,PrintSituation.Receipt,PrintedItem.OfPatient(PrintedKind.PaySimpleReceipt,_patient.PatNum))) {
				migraDocPrintDocument.PrinterSettings=pd2.PrinterSettings;
				try {
					migraDocPrintDocument.Print();
				}
				catch(Exception ex) {
					MessageBox.Show(Lan.g(this,"Printer not available.")+"\r\n"+Lan.g(this,"Original error")+": "+ex.Message);
				}
			}
		}

		///<summary>A void or a return, which asks for the number of the payment and needs no card.</summary>
		private bool IsGivingBack => _transType.In(PaySimple.TransType.VOID,PaySimple.TransType.RETURN);

		private bool VerifyData(out int expYear,out int expMonth) {
			expYear=0;
			expMonth=0;
			if(_transType==PaySimple.TransType.SALE && !Regex.IsMatch(textAmount.Text,"^[0-9]+$") && !Regex.IsMatch(textAmount.Text,"^[0-9]*\\.[0-9]+$")) {
				MsgBox.Show(this,"Invalid amount.");
				return false;
			}
			if((_transType==PaySimple.TransType.VOID || _transType==PaySimple.TransType.RETURN)//The reference number is optional for terminal returns. 
				&& textRefNumber.Text=="") 
			{
				MsgBox.Show(this,"Ref Number required.");
				return false;
			}
			string paytype=ProgramProperties.GetPropValForClinicOrDefault(_program.ProgramNum,PaySimple.PropertyDescs.PaySimplePayTypeCC,_clinicNum);
			if(!Defs.GetDefsForCategory(DefCat.PaymentTypes,true).Any(x => x.DefNum.ToString()==paytype)) { //paytype is not a valid DefNum
				MsgBox.Show(this,"The PaySimple payment type has not been set.");
				return false;
			}
			if(IsGivingBack) {//PaySimple goes by the payment's number alone. A saved bank account has no card number to show here, and a card would have to be typed for nothing.
				expYear=-1;
				expMonth=-1;
				return IsPaySimpleSetup();
			}
			//Processing through Web Service
			// Consider adding more advanced verification methods using PaySimple validation requests.
			if(textCardNumber.Text.Trim().Length<5) {
				MsgBox.Show(this,"Invalid Card Number.");
				return false;
			}
			if(Regex.IsMatch(textExpDate.Text,@"^\d\d[/\- ]\d\d$")) {//08/07 or 08-07 or 08 07
				try {//PIn.Int will throw an exception if not a valid format
					expYear=PIn.Int("20"+textExpDate.Text.Substring(3,2));
					expMonth=PIn.Int(textExpDate.Text.Substring(0,2));
				}
				catch(Exception) {
					MsgBox.Show(this,"Expiration format invalid.");
					return false;
				}
			}
			else if(Regex.IsMatch(textExpDate.Text,@"^\d{4}$")) {//0807
				try {//PIn.Int will throw an exception if not a valid format
					expYear=PIn.Int("20"+textExpDate.Text.Substring(2,2));
					expMonth=PIn.Int(textExpDate.Text.Substring(0,2));
				}
				catch(Exception) {
					MsgBox.Show(this,"Expiration format invalid.");
					return false;
				}
			}
			else {
				MsgBox.Show(this,"Expiration format invalid.");
				return false;
			}
			if(_creditCard==null) {//if the user selected a new CC, verify through PaySimple
				//using a new CC and the card number entered contains something other than digits
				if(textCardNumber.Text.Any(x => !char.IsDigit(x))) {
					MsgBox.Show(this,"Invalid card number.");
					return false;
				}
			}
			else if(_creditCard.PaySimpleToken=="" && Regex.IsMatch(textCardNumber.Text,@"X+[0-9]{4}")) {//using a stored CC
				MsgBox.Show(this,"There is no saved PaySimple token for this credit card.  The card number and expiration must be re-entered.");
				return false;
			}
			if(textNameOnCard.Text.Trim()=="" && _patient!=null && _patient.PatNum>0) {//Name required for patient credit cards, not prepaid cards.
				MsgBox.Show(this,"Name On Card required.");
				return false;
			}
			return IsPaySimpleSetup();
		}

		private bool VerifyDataACH() {
			// If Credit Card is not null, contains a token, and is currently set as a credit card of some sort in CCsource...
			// AKA: If this thing is not an ACH account (but is/was a valid CreditCard)...
			// Then validate the user input fields because apparently we are trying to convert the CC entry into an ACH.
			if(string.IsNullOrEmpty(_creditCard?.PaySimpleToken) || !_creditCard.IsPaySimpleACH()) {
				if(!Regex.IsMatch(textRoutingNumber.Text,"^[0-9]+$")) {
					MsgBox.Show(this,"Invalid Routing Number.");
					return false;
				}
				if(!Regex.IsMatch(textCheckSaveNumber.Text,"^[0-9]+$") && !Regex.IsMatch(textCheckSaveNumber.Text,"^[0-9]*\\.[0-9]+$")) {
					MsgBox.Show(this,"Invalid Account Number.");
					return false;
				}
				if(string.IsNullOrWhiteSpace(textBankName.Text)) {
					MsgBox.Show(this,"Bank Name required.");
					return false;
				}
			}
			return IsPaySimpleSetup();
		}

		private bool IsPaySimpleSetup() {
			//verify the selected clinic has a username and a readable API key entered
			if(CanServerRun && CardServerCalls.IsOffered()) {
				return true;//it finds the account by the payment or the card
			}
			return PaySimple.HasCredentials(_clinicNum) || TellNoCredentials();
		}

		///<summary>A charge timed out and PaySimple didn't show it when asked by its order ID. It may still have gone through, so the user must check
		///PaySimple's web portal before charging again. The message is copyable so the order ID can be searched for.</summary>
		private void ShowResultUnknown(PaySimpleResultUnknownException ex) {
			if(!_isAddingCard) {//The payment window tells the user, keeps the amount and writes the Audit Trail.
				ChargeDoubtOut=MakeDoubt(string.IsNullOrEmpty(ex.OrderId) ? (textRefNumber.Text=="" ? "" : "reference number "+textRefNumber.Text) : "order number "+ex.OrderId,ex.Message);
				return;
			}
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(ex.Message);
			msgBoxCopyPaste.ShowDialog();
		}

		private CardChargeDoubt MakeDoubt(string reference,string message) {
			return new CardChargeDoubt("PaySimple",TransactionName,PIn.Decimal(tabControl.SelectedTab!=tabCredit ? textAmountACH.Text : textAmount.Text),"",reference,message);
		}

		///<summary>The question before a void or a return. PaySimple takes no amount for either: it says so, unless the payment is known here and has the amount that was entered.</summary>
		private bool IsGivingBackConfirmed(string text) {
			decimal? amountWhole=PaySimpleOriginal.GetAmount(_listPayments,textRefNumber.Text);
			string question=Lan.g(this,text)+"  ";
			if(amountWhole==null) {
				question+=Lan.g(this,"PaySimple always gives back the whole payment, whatever amount was entered.")+"  ";
			}
			else if(amountWhole.Value!=Math.Abs(PIn.Decimal(textAmount.Text))) {
				question+=Lan.g(this,"PaySimple always gives back the whole payment,")+" "+amountWhole.Value.ToString("c")+".  ";
			}
			return MsgBox.Show(MsgBoxButtons.OKCancel,question+Lan.g(this,"Continue?"));
		}

		private PaySimple.ApiResponse ProcessPaymentHelper(int expYear,int expMonth,bool isRetry=false) {
			PaySimple.ApiResponse apiResponseRetVal=null;
			try {
				switch(_transType) {
					case PaySimple.TransType.SALE:
						if(!StartCard(CardKinds.Sale,isAch:false)) {
							return null;
						}
						if(TryRunByServer(_transType,out apiResponseRetVal)) {
							return apiResponseRetVal;
						}
						if(!IsSetupForOwnRun()) {
							return null;
						}
						_wasSent=true;
						//If _patCur is null or the PatNum is 0, we will make a one time payment for an UNKNOWN patient.  
						//This is currently only intended for prepaid insurance cards.
						using(FuncUseLogin?.Invoke()) {
							apiResponseRetVal=PaySimple.MakePayment((_patient==null ? 0 : _patient.PatNum),_creditCard,PIn.Decimal(textAmount.Text),textCardNumber.Text
								,new DateTime(expYear,expMonth,1),checkOneTimePayment.Checked,textZipCode.Text,textSecurityCode.Text,_clinicNum,_carrierName,FuncGetReference?.Invoke()??"");
						}
						break;
					case PaySimple.TransType.AUTH:
						if(!StartCard(_isAddingCard ? CardKinds.SaveCard : CardKinds.Authorize,isAch:false)) {
							return null;
						}
						_wasSent=true;
						//Will retreive a new customer id from PaySimple if the patient doesn't exist already.
						//An insurance payment has no patient: a new customer id every time.
						using(FuncUseLogin?.Invoke()) {
							long paySimpleCustomerId=PaySimple.GetCustomerIdForPat(_patient?.PatNum??0,_patient?.FName??"",_patient?.LName??"",_clinicNum);
							if(paySimpleCustomerId==0) {
								throw new ODException(Lan.g(this,"Invalid PaySimple Customer Id found."));
							}
							try {
								apiResponseRetVal=PaySimple.AddCreditCard(paySimpleCustomerId,textCardNumber.Text,new DateTime(expYear,expMonth,1),textZipCode.Text,_clinicNum);
							}
							catch(PaySimpleException ex) {
								PaySimple.HandlePaySimpleException(ex,paySimpleCustomerId);
							}
						}
						break;
					case PaySimple.TransType.RETURN:
						if(string.IsNullOrWhiteSpace(textRefNumber.Text)) {
							throw new ODException(Lan.g(this,"Invalid PaySimple Payment ID."));
						}
						if(!IsGivingBackConfirmed("You are about to return a payment.  This action is irreversible.")) {
							throw new ODException(Lan.g(this,"Payment return was cancelled by user."));
						}
						if(!StartCard(CardKinds.Refund,isAch:false)) {
							return null;
						}
						if(TryRunByServer(_transType,out apiResponseRetVal)) {
							return apiResponseRetVal;
						}
						if(!IsSetupForOwnRun()) {
							return null;
						}
						_wasSent=true;
						apiResponseRetVal=PaySimple.ReversePayment(textRefNumber.Text,_clinicNum);
						break;
					case PaySimple.TransType.VOID:
						if(string.IsNullOrWhiteSpace(textRefNumber.Text)) {
							throw new ODException(Lan.g(this,"Invalid PaySimple Payment ID."));
						}
						if(!IsGivingBackConfirmed("You are about to void a payment.  This action is irreversible.")) {
							throw new ODException(Lan.g(this,"Payment void was cancelled by user."));
						}
						if(!StartCard(CardKinds.Void,isAch:false)) {
							return null;
						}
						if(TryRunByServer(_transType,out apiResponseRetVal)) {
							return apiResponseRetVal;
						}
						if(!IsSetupForOwnRun()) {
							return null;
						}
						_wasSent=true;
						apiResponseRetVal=PaySimple.VoidPayment(textRefNumber.Text,_clinicNum);
						break;
					default:
						throw new Exception("Invalid transmission type: "+_transType.ToString());
				}
			}
			catch(PaySimpleException ex) {
				if(ex.ErrorType==PaySimpleError.CustomerDoesNotExist && !isRetry) {
					throw ex;
				}
				MessageBox.Show(ex.Message);
				return null;
			}
			catch(PaySimpleResultUnknownException ex) {
				ShowResultUnknown(ex);
				return null;
			}
			catch(ODException wex) {
				MessageBox.Show(wex.Message);//This should have already been Lans.g if applicable.
				return null;
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Error:")+" "+ex.Message);
				return null;
			}
			return apiResponseRetVal;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(FuncIsTransactionAllowed!=null && !FuncIsTransactionAllowed(TransactionName=="void",tabControl.SelectedTab!=tabCredit)) {
				return;
			}
			if(FuncAskSameAmount!=null && TransactionName.EndsWith("sale",StringComparison.Ordinal)
				&& !FuncAskSameAmount(PIn.Decimal(tabControl.SelectedTab!=tabCredit ? textAmountACH.Text : textAmount.Text)))
			{
				return;
			}
			Cursor=Cursors.WaitCursor;
			if(tabControl.SelectedTab==tabCredit) {
				int expYear;
				int expMonth;
				if(!VerifyData(out expYear,out expMonth)) {
					Cursor=Cursors.Default;
					return;
				}
				ApiResponseOut=ProcessPayment(expYear,expMonth);
			}
			else {
				if(!VerifyDataACH()) {
					Cursor=Cursors.Default;
					return;
				}
				ApiResponseOut=ProcessPaymentACH();
			}
			WasPaymentAttempted=_wasSent;
			bool isSuccess=(ApiResponseOut!=null);
			Cursor=Cursors.Default;
			if(isSuccess) {
				DialogResult=DialogResult.OK;
			}
			else if(!_isAddingCard) {//If adding the card, leave the window open so the user can try again.
				DialogResult=DialogResult.Cancel;
			}
		}
	}
}
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;

namespace OpenPmsDental {
	public partial class FormXWeb:FormODBase {
		///<summary>The patient who is making this transaction.</summary>
		private long _patNum;
		///<summary>The credit card being used for this transaction.</summary>
		private CreditCard _creditCard;
		///<summary>The currently select transaction type.</summary>
		private XWebTransactionType _xWebTransactionType;
		///<summary>Set to true to not allow the user to change the credit card information.</summary>
		public bool LockCardInfo;
		///<summary>True if a payment should be created from the transaction.</summary>
		private bool _createPayment;
		///<summary>The original payment amount.</summary>
		private double _payAmtOriginal;
		///<summary>The XWebResponse from the transaction. Will be null if the transaction was not successful.</summary>
		public XWebResponse XWebResponse_;
		///<summary>MA-ROUTE-LEDGER: what the return is started with, for its amount. The payment is then made by the OpenPMS API with X-Web's answer.</summary>
		public Func<decimal,CardStart> FuncMakeCardStart;
		///<summary>The payment that is given back, 0 when it is not known.</summary>
		public long PayNumOriginal;
		///<summary>The server finds the card by the payment that is given back: what is shown of it is not checked.</summary>
		public bool IsCardFoundByServer;

		public FormXWeb(long patNum,CreditCard creditCard,XWebTransactionType xWebTransactionType,bool createPayment,double payAmtOriginal=0) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_patNum=patNum;
			_creditCard=creditCard;
			_xWebTransactionType=xWebTransactionType;
			_createPayment=createPayment;
			_payAmtOriginal=payAmtOriginal;
		}

		private void FormXWeb_Load(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today)) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(_xWebTransactionType==XWebTransactionType.CreditReturnTransaction) {
				radioReturn.Checked=true;
			}
			if(_creditCard!=null) {
				textCardNumber.Text=CardNumberMask.Mask(_creditCard.CCNumberMasked);
				textExpDate.Text=_creditCard.CCExpiration.ToString("MMy");
				textZipCode.Text=_creditCard.Zip;
			}
			if(!CompareDouble.IsZero(_payAmtOriginal)) {
				textAmount.Text=_payAmtOriginal.ToStringNetFx();
			}
			if(LockCardInfo) {
				textCardNumber.ReadOnly=true;
				textCardNumber.BackColor=SystemColors.Control;
				textExpDate.ReadOnly=true;
				textExpDate.BackColor=SystemColors.Control;
				textNameOnCard.ReadOnly=true;
				textNameOnCard.BackColor=SystemColors.Control;
				textSecurityCode.ReadOnly=true;
				textSecurityCode.BackColor=SystemColors.Control;
				textZipCode.ReadOnly=true;
				textZipCode.BackColor=SystemColors.Control;
				textAmount.Focus();
			}
		}

		///<summary>Returns true if all data is entered correctly, false otherwise.</summary>
		private bool VerifyData() {
			return (IsCardFoundByServer || VerifyCard()) && VerifyAmountAndNote();
		}

		private bool VerifyCard() {
			int expYear=0;
			int expMonth=0;
			if(textCardNumber.Text.Trim().Length<5) {
				MsgBox.Show(this,"Invalid Card Number.");
				return false;
			}
			try {//PIn.Int will throw an exception if not a valid format
				if(Regex.IsMatch(textExpDate.Text,@"^\d\d[/\- ]\d\d$")) {//08/07 or 08-07 or 08 07
					expYear=PIn.Int("20"+textExpDate.Text.Substring(3,2));
					expMonth=PIn.Int(textExpDate.Text.Substring(0,2));
				}
				else if(Regex.IsMatch(textExpDate.Text,@"^\d{4}$")) {//0807
					expYear=PIn.Int("20"+textExpDate.Text.Substring(2,2));
					expMonth=PIn.Int(textExpDate.Text.Substring(0,2));
				}
				else {
					MsgBox.Show(this,"Expiration format invalid.");
					return false;
				}
			}
			catch(Exception) {
				MsgBox.Show(this,"Expiration format invalid.");
				return false;
			}
			if(_creditCard==null) {
				//using a new CC and the card number entered contains something other than digits
				if(textCardNumber.Text.Any(x => !char.IsDigit(x))) {
					MsgBox.Show(this,"Invalid card number.");
					return false;
				}
			}
			else if(_creditCard.XChargeToken=="" && Regex.IsMatch(textCardNumber.Text,@"X+[0-9]{4}")) {//using a stored CC
				MsgBox.Show(this,"There is no saved XWeb token for this credit card.  The card number and expiration must be re-entered.");
				return false;
			}
			return true;
		}

		private bool VerifyAmountAndNote() {
			if(!Regex.IsMatch(textAmount.Text,"^[0-9]+$") && !Regex.IsMatch(textAmount.Text,"^[0-9]*\\.[0-9]+$")) {
				MsgBox.Show(this,"Invalid amount.");
				return false;
			}
			if(_xWebTransactionType==XWebTransactionType.CreditVoidTransaction && textRefNumber.Text=="") {
				MsgBox.Show(this,"Ref Number required.");
				return false;
			}
			if(textPayNote.Text=="") {
				MsgBox.Show(this,"Payment note required.");
				return false;
			}
			if(_payAmtOriginal!=0 && CompareDouble.IsGreaterThan(Math.Abs(PIn.Double(textAmount.Text)),Math.Abs(_payAmtOriginal))) {
				MsgBox.Show(this,"Amount cannot be greater than the original payment amount.");
				return false;
			}
			return true;
		}

		///<summary>Processes the selected XWeb transaction. Returns true if the payment was successful, false otherwise.</summary>
		private bool ProcessSelectedTransaction() {			
			double amount=PIn.Double(textAmount.Text);
			if(LedgerCalls.IsOn() && _xWebTransactionType==XWebTransactionType.CreditReturnTransaction) {
				CardStart cardStart=FuncMakeCardStart((decimal)amount);
				cardStart.PayNote=textPayNote.Text;
				XWebResponse_=CardRunL.RunXWeb(this,cardStart,CardLogins.AreLeftOut() ? (Func<XWebResponse>)null : () => XWebs.ReturnPayment(_creditCard.PatNum,textPayNote.Text,amount,_creditCard.CreditCardNum,_createPayment,PayNumOriginal),
					creditCard:_creditCard);
				return XWebResponse_!=null;
			}
			Cursor=Cursors.WaitCursor;
			if(_xWebTransactionType==XWebTransactionType.CreditReturnTransaction) {
				try {
					XWebResponse_=XWebs.ReturnPayment(_creditCard.PatNum,textPayNote.Text,amount,_creditCard.CreditCardNum,_createPayment,PayNumOriginal);
				}
				catch(CardNotStoredException ex) {//the money was given back: the caller makes its payment, with or without X-Web's own row
					XWebResponse_=ex.XWebResponseCur;
				}
				catch(Exception ex) when(ex is ODException || CardAnswer.OfException(ex)!=null) {
					Cursor=Cursors.Default;
					CardRunL.ShowXWebNotDone(this,_creditCard.PatNum,"refund",amount,PayNumOriginal==0 ? "" : "payment "+PayNumOriginal,ex,payNum:PayNumOriginal);
					return false;
				}
			}
			Cursor=Cursors.Default;
			return true;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(radioReturn.Checked) {
				_xWebTransactionType=XWebTransactionType.CreditReturnTransaction;
			}
			else {
				_xWebTransactionType=XWebTransactionType.Undefined;
			}
			if(!VerifyData()) {
				return;
			}
			if(ProcessSelectedTransaction()) {
				DialogResult=DialogResult.OK;
			}
		}

	}
}
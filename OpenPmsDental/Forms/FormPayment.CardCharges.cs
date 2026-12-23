// The card payments of the payment window that every processor shares (BUGS-LEDGER; docs/specs/api-ledger.md, 4.2): a transaction whose result is not known, the transaction a closing
// window voids, a CareCredit purchase still open, and the Audit Trail line of a void.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDental {
	public partial class FormPayment {
		///<summary>The last card transaction run from this window whose result is not known. Null when there is none.</summary>
		private CardChargeDoubt? _cardChargeDoubt;
		///<summary>What the processor answered to the transaction charged in this window, as it goes into the note; the note itself can be edited.</summary>
		private string _cardAnswer="";
		///<summary>The CareCredit page opened for this payment while its result is not known (carecreditwebresponse), else 0.</summary>
		private long _careCreditWebResponseNumOpen;

		///<summary>False when an earlier transaction of this window has no known result and the user does not want to run another.</summary>
		private bool AskCardAgain() {
			return _cardChargeDoubt==null || MessageBox.Show(this,_cardChargeDoubt.GetAskAgainText(),"",MessageBoxButtons.YesNo)==DialogResult.Yes;
		}

		///<summary>A transaction without a known result: not a decline, so the amount stays; the Audit Trail and the payment's note say it, and staff are told what to do. isShown and
		///isLogged: the processor's window has done that already. Returns the text for a note that is not this window's (the insurance payment's).</summary>
		private string TakeCardChargeDoubt(CardChargeDoubt cardChargeDoubt,bool isShown=false,bool isLogged=false) {
			_cardChargeDoubt=cardChargeDoubt;
			_isCCDeclined=false;
			string text=cardChargeDoubt.GetLogText();
			if(!isLogged) {
				SecurityLogs.MakeLogEntry(EnumPermType.CreditCardTerminal,_patient.PatNum,text);
			}
			textNote.Text+=(textNote.Text=="" ? "" : Environment.NewLine)+text;
			if(_payment.PayNum>0) {
				_payment.PayNote=textNote.Text;
				try {
					Payments.Update(_payment,true);//now, so that it is there if the program ends before Save
				}
				catch(ApplicationException ex) {//a date that cannot be saved; Save says so
					ex.DoNothing();
				}
			}
			if(!isShown) {
				MessageBox.Show(this,cardChargeDoubt.GetUserText());
			}
			return text;
		}

		private static void LogVoidPayment(Payment paymentVoid) {
			SecurityLogs.MakeLogEntry(EnumPermType.PaymentCreate,paymentVoid.PatNum,RecordReferenceText.Of(RecordKind.Patient,paymentVoid.PatNum)+", "
				+paymentVoid.PayAmt.ToStringNetFx("c"));
		}

		///<summary>A void the processor refused or did not answer: the payment stays as it is.</summary>
		private void LogVoidNotDone(string processor,string reference) {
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

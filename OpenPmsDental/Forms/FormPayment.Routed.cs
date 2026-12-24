// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.1, 4.3, 4.4 and 4.6): Edit Payment through the OpenPMS API: there is no payment before it is saved; Save sends the payment with all its splits,
// a refund its adjustments with it; Delete is one request. The window's checks and questions are the ones of the direct save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormPayment {
		#region Set by the caller; for the area on
		///<summary>The payment that this new one gives back, 0 for none.</summary>
		public long PayNumRefunded;
		///<summary>The splits a new refund starts with.</summary>
		public List<PaySplit>? ListPaySplitsRefund;
		///<summary>The adjustments of a refund for work that was not performed, saved with it, and the questions about them that were answered with Yes.</summary>
		public List<Adjustment> ListAdjustmentsRefund=new List<Adjustment>();
		public List<string> ListAnsweredRefund=new List<string>();
		///<summary>The payment came through the collection agency, which is not told about it again.</summary>
		public bool IsFromCollections;
		#endregion Set by the caller; for the area on
		///<summary>The payment and its splits as they are stored, for the save and the delete; null while it is not stored.</summary>
		private Payment? _paymentStored;
		private List<PaySplit> _listPaySplitsStored=new List<PaySplit>();
		///<summary>The questions this Save has asked and that were answered with Yes, sent with it.</summary>
		private readonly List<string> _listAnswered=new List<string>();
		///<summary>What becomes of a plan's overpayment: principal, a prepayment, or null when nothing is overpaid.</summary>
		private bool? _isOverpaymentOnPrincipal;
		private readonly HashSet<PaySplitHelper> _hashSetEditAnyway=new HashSet<PaySplitHelper>();

		private void SetStoredAtLoad() {
			_paymentStored=_payment.PayNum==0 ? null : _paymentOld;
			_listPaySplitsStored=_payment.PayNum==0 ? new List<PaySplit>() : _listPaySplitsOld;
			if(LedgerCalls.IsOn()) {
				CardResultsKept.SendAll();//what a card company answered and the API does not have yet
			}
		}

		private void RememberEditAnyway(PaySplit paySplit,bool isEditAnyway) {
			if(isEditAnyway) {
				_hashSetEditAnyway.Add(new PaySplitHelper(paySplit));
			}
		}

		private bool IsAnsweredYes(string code,string question) {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,question)) {
				return false;
			}
			_listAnswered.Add(code);
			return true;
		}

		///<summary>What Save sends, once every check has passed. accountNum: as Payments.AlterLinkedEntries takes it.</summary>
		private PaymentToSave MakePaymentToSave(long accountNum) {
			PaymentToSave paymentToSave=new PaymentToSave(_payment,_paymentStored,_listPaySplits,_listPaySplitsStored) {
				FuncIsEditAnyway=x => _hashSetEditAnyway.Contains(new PaySplitHelper(x)),
				AccountNumDeposit=accountNum,
				IsFromCollections=IsFromCollections,
				IsOverpaymentOnPrincipal=_isOverpaymentOnPrincipal,
				CardTransactionNum=_cardTransactionNumToSave
			};
			if(IsNew && checkRecurring.Checked) {
				paymentToSave.CreditCardNum=comboCreditCards.GetSelected<CreditCard>()?.CreditCardNum??0;
			}
			if(_payment.ProcessStatus!=ProcessStat.OfficeProcessed) {
				paymentToSave.IsProcessed=checkProcessed.Checked;
			}
			paymentToSave.ListAnswered.AddRange(_listAnswered);
			return paymentToSave;
		}

		private bool SaveRouted(long accountNum) {
			if(_payment.PayDate.Year<1880) {
				MessageBox.Show(Lan.g("Payments","Invalid Payment Date"));
				return false;
			}
			if(PayNumRefunded!=0 && _paymentStored==null && !SaveRefundRouted(accountNum)) {
				return false;
			}
			if(!SaveRefundAdjustments()) {
				return false;
			}
			PaymentStored? paymentStored=null;
			bool isRefundStored=PayNumRefunded!=0;
			if(isRefundStored && !IsRefundToFinish()) {
				return true;
			}
			if(!LedgerL.TrySave(this,() => paymentStored=PaymentSaves.Save(MakePaymentToSave(accountNum),LedgerL.Ask)) || paymentStored==null) {
				if(isRefundStored) {
					MsgBox.Show(this,"The refund itself is saved. What you typed besides, for example the check number, is not yet: press Save again.");
				}
				return false;
			}
			TakeStored(paymentStored);
			_cardTransactionNumToSave=0;
			if(paymentStored.IsAccountingSkipped) {
				TellAccountingSkipped();
			}
			return true;
		}

		private void TakeStored(PaymentStored paymentStored) {
			_paymentStored=paymentStored.PaymentCur;
			_listPaySplitsStored=paymentStored.ListPaySplits;
			_listPaySplits=paymentStored.ListPaySplits.Select(x => x.Copy()).ToList();
			_hashSetEditAnyway.Clear();
		}

		private void TellAccountingSkipped() {
			MessageBox.Show(this,Lan.g(this,"The card transaction has gone through, so the payment is saved, but its accounting transaction could not be made or changed. Do that by hand in "
				+"Accounting."));
		}

		private bool DeleteRouted() {
			return _paymentStored!=null && LedgerL.TrySave(this,() => PaymentSaves.Delete(_payment,_paymentStored,_listPaySplitsStored,LedgerL.Ask));
		}

		#region Refund
		///<summary>The refund as staff typed it, for what refundPayment does not take: a check's number and bank, and a surcharge. They follow in a second save.</summary>
		private Payment? _paymentRefundTyped;

		///<summary>A refund to the card was recorded with the card company's answer: the adjustments that go with it are saved with the first Save after it, once. Not before the void of a closing
		///window: work that is not refunded after all keeps its price.</summary>
		private bool SaveRefundAdjustments() {
			if(PayNumRefunded==0 || _paymentStored==null || _paymentRefundTyped!=null || ListAdjustmentsRefund.Count==0 || _isVoidingOnClose) {
				return true;
			}
			if(!LedgerL.TrySave(this,() => AdjustmentSaves.CreateMany(ListAdjustmentsRefund,_payment.PatNum,ListAdjustmentsRefund,false,ListAnsweredRefund,LedgerL.Ask))) {
				MsgBox.Show(this,"The refund to the card is saved. The adjustments that go with it are not yet: press Save again.");
				return false;
			}
			ListAdjustmentsRefund=new List<Adjustment>();
			return true;
		}

		private bool SaveRefundRouted(long accountNum) {
			string problem=PaymentSaves.GetRefundProblem(_payment);
			if(problem!="") {
				MessageBox.Show(this,problem);
				return false;
			}
			Payment paymentTyped=_payment.Clone();
			PaymentToSave paymentToSave=MakePaymentToSave(accountNum);
			paymentToSave.ListAnswered.AddRange(ListAnsweredRefund);
			PaymentStored? paymentStored=null;
			if(!LedgerL.TrySave(this,() => paymentStored=PaymentSaves.Refund(PayNumRefunded,paymentToSave,ListAdjustmentsRefund,LedgerL.Ask)) || paymentStored==null) {
				return false;
			}
			TakeStored(paymentStored);
			_paymentRefundTyped=paymentTyped;
			ListAdjustmentsRefund=new List<Adjustment>();//saved with it
			return true;
		}

		///<summary>Whether something of the stored refund is still to be saved; puts it into the payment.</summary>
		private bool IsRefundToFinish() {
			if(_paymentRefundTyped==null || _paymentStored==null) {//Save pressed again: what the window has now
				return true;
			}
			_payment.CheckNum=_paymentRefundTyped.CheckNum;
			_payment.BankBranch=_paymentRefundTyped.BankBranch;
			_payment.MerchantFee=_paymentRefundTyped.MerchantFee;
			_paymentRefundTyped=null;
			return _payment.CheckNum!=_paymentStored.CheckNum || _payment.BankBranch!=_paymentStored.BankBranch || !CompareDouble.IsEqual(_payment.MerchantFee,_paymentStored.MerchantFee);
		}
		#endregion Refund
	}
}

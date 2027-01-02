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
		///<summary>The splits staff said OK to in their window though their procedure has less left, with the procedure and the amount they said it to.</summary>
		private readonly Dictionary<PaySplitHelper,(long procNum,double amount)> _dictOverpaidConfirmed=new Dictionary<PaySplitHelper,(long,double)>();

		private void SetStoredAtLoad() {
			_paymentStored=_payment.PayNum==0 ? null : _paymentOld;
			_listPaySplitsStored=_payment.PayNum==0 ? new List<PaySplit>() : _listPaySplitsOld;
			if(LedgerCalls.IsOn()) {
				CardRunL.SendKept(this);//what a card company answered and the API does not have yet
			}
		}

		///<summary>What staff said in the split's own window, for the save.</summary>
		private void RememberAnswers(PaySplit paySplit,FormPaySplitEdit formPaySplitEdit) {
			Reads_RememberProcedure(formPaySplitEdit);
			if(formPaySplitEdit.IsEditAnyway) {
				_hashSetEditAnyway.Add(new PaySplitHelper(paySplit));
			}
			_dictOverpaidConfirmed.Remove(new PaySplitHelper(paySplit));
			if(formPaySplitEdit.PaySplitCur!=null && formPaySplitEdit.IsOverpaidConfirmed) {
				_dictOverpaidConfirmed[new PaySplitHelper(paySplit)]=(paySplit.ProcNum,paySplit.SplitAmt);
			}
		}

		///<summary>Whether a split that is saved takes more than its procedure has left, and staff said OK to that when they typed it: the API is told, and doesn't ask the same again. Not for more than
		///they said it to.</summary>
		private bool IsOverpaidConfirmed(List<PaySplit> listPaySplits) {
			return listPaySplits.Exists(x => _dictOverpaidConfirmed.TryGetValue(new PaySplitHelper(x),out (long procNum,double amount) confirmed) && confirmed.procNum==x.ProcNum
				&& !CompareDouble.IsGreaterThan(x.SplitAmt,confirmed.amount));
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
				DictPlanOverpayments=_dictPlanOverpayments,
				CardTransactionNum=_cardTransactionNumToSave,
				ETagShown=Reads_GetETagShown()
			};
			if(checkRecurring.Checked) {
				paymentToSave.CreditCardNum=_creditCardRecurring?.CreditCardNum??0;
			}
			if(_payment.ProcessStatus!=ProcessStat.OfficeProcessed) {
				paymentToSave.IsProcessed=checkProcessed.Checked;
			}
			paymentToSave.ListAnswered.AddRange(_listAnswered);
			if(IsOverpaidConfirmed(_listPaySplits)) {
				paymentToSave.ListAnswered.Add(AdjustmentSaves.CodeOverpaidProcedure);
			}
			return paymentToSave;
		}

		private bool SaveRouted(long accountNum) {
			if(_payment.PayDate.Year<1880) {
				MessageBox.Show(Lan.g("Payments","Invalid Payment Date"));
				return false;
			}
			if(PayNumRefunded!=0 && _paymentStored==null) {
				return SaveRefundRouted(accountNum);
			}
			PaymentStored? paymentStored=null;
			_apiExceptionNotSaved=null;
			if(!LedgerL.TrySave(this,() => paymentStored=PaymentSaves.Save(MakePaymentToSave(accountNum),LedgerL.Ask),ShowSame,NoteNotSaved) || paymentStored==null) {
				return false;
			}
			TakeStored(paymentStored);
			_cardTransactionNumToSave=0;
			if(paymentStored.IsAccountingSkipped) {
				TellAccountingSkipped();
			}
			return true;
		}

		///<summary>The payment that was entered since is the same one: this window closes, and that payment is shown.</summary>
		private void ShowSame(EnteredSince enteredSince) {
			PaymentStored? paymentStored=null;
			if(LedgerL.TrySave(this,() => paymentStored=PaymentSaves.Read(enteredSince.Num).paymentStored) && paymentStored!=null) {
				LedgerCalls.TakeStored(_payment,paymentStored.PaymentCur);//for whoever opened this window
			}
			LedgerL.OpenEntered(this,enteredSince);
			DialogResult=DialogResult.OK;
		}

		///<param name="eTag">Its version, where it was read; the next save takes it and reads nothing before.</param>
		private void TakeStored(PaymentStored paymentStored,string eTag="") {
			_eTagStored=eTag;
			_paymentStored=paymentStored.PaymentCur;
			_listPaySplitsStored=paymentStored.ListPaySplits;
			_listPaySplits=paymentStored.ListPaySplits.Select(x => x.Copy()).ToList();
			_hashSetEditAnyway.Clear();
			_dictOverpaidConfirmed.Clear();
		}

		private void TellAccountingSkipped() {
			MessageBox.Show(this,Lan.g(this,"The card transaction has gone through, so the payment is saved, but its accounting transaction could not be made or changed. Do that by hand in "
				+"Accounting."));
		}

		private bool DeleteRouted() {
			return _paymentStored!=null && LedgerL.TrySave(this,() => PaymentSaves.Delete(_payment,_paymentStored,_listPaySplitsStored,LedgerL.Ask,Reads_GetETagShown()));
		}

		#region Refund
		///<summary>Add Refund, given back without a card: the refund, and the adjustments that go with it, in one save. A refund to the card is recorded with the card company's answer, its adjustments
		///too.</summary>
		private bool SaveRefundRouted(long accountNum) {
			PaymentToSave paymentToSave=MakePaymentToSave(accountNum);
			paymentToSave.ListAnswered.AddRange(ListAnsweredRefund);
			PaymentStored? paymentStored=null;
			if(!LedgerL.TrySave(this,() => paymentStored=PaymentSaves.Refund(PayNumRefunded,paymentToSave,ListAdjustmentsRefund,LedgerL.Ask),ShowSame) || paymentStored==null) {
				return false;
			}
			TakeStored(paymentStored);
			ListAdjustmentsRefund=new List<Adjustment>();//saved with it
			return true;
		}
		#endregion Refund
	}
}

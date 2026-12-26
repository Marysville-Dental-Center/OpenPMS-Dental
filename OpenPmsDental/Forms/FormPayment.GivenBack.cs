// BUGS-LEDGER-2 (docs/specs/api-ledger.md, section 9, number 89): what Edit Payment says and does when it gives back money that was paid ahead for work that is completed by now: the work is owed
// again. The rules are in PrepaymentsGivenBack; a void of a stored payment and a delete are in Payments.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormPayment {
		///<summary>Set by Add Refund: the day of the payment that is given back.</summary>
		public DateTime DatePayRefunded=DateTime.MinValue;
		///<summary>The splits as this window saved them last. Null: not saved yet.</summary>
		private List<PaySplit>? _listPaySplitsSaved;
		///<summary>The question before the void that is being made said which work will be owed again.</summary>
		private bool _isReturnTold;

		///<summary>What Save changes in money paid ahead. An income transfer gives nothing back.</summary>
		private List<PrepaymentChange> GetPrepaymentChanges() {
			if(_payment.PayType==0 && CompareDouble.IsZero(_payment.PayAmt)) {
				return new List<PrepaymentChange>();
			}
			if(IsNew && _listPaySplitsSaved==null) {
				return PrepaymentsGivenBack.ForNew(_listPaySplits,DatePayRefunded);
			}
			return PrepaymentsGivenBack.ForEdit(_listPaySplitsSaved??_listPaySplitsOld,_listPaySplits,_paymentOld.PayDate,PaySplits.GetHiddenUnearnedDefNums());
		}

		private List<PaySplit> GetSplitsInDatabase() {
			return _payment.PayNum==0 ? new List<PaySplit>() : PaySplits.GetForPayment(_payment.PayNum);
		}

		///<summary>Before Save writes anything: says which work will be owed again. False when staff don't want that, or when the transfer would be on a locked day. A card that has been charged or
		///refunded is saved in any case: then it is said and not asked.</summary>
		private bool IsPrepaymentReturnAllowed() {
			List<PrepaymentChange> listChanges=GetPrepaymentChanges();
			if(listChanges.Count==0) {
				return true;
			}
			List<PrepaymentReturn> listReturns=PrepaymentsGivenBack.GetPlanned(listChanges,PrepaymentsGivenBack.GetDifference(GetSplitsInDatabase(),_listPaySplits));
			if(listReturns.Count==0) {
				return true;
			}
			if(!IsNew && !IsCardSettled() && Security.IsGlobalDateLock(EnumPermType.PaymentCreate,DateTime.Today)) {//a new payment's own day was asked already
				return false;
			}
			string sentence=PrepaymentsGivenBack.GetSentence(listReturns);
			if(sentence=="") {
				return true;
			}
			if(IsCardSettled()) {
				MessageBox.Show(this,sentence);
				return true;
			}
			return MsgBox.Show(MsgBoxButtons.OKCancel,sentence);
		}

		///<summary>After Save has written the splits.</summary>
		private void SavePrepaymentReturns() {
			bool isRefund=IsNew && _listPaySplitsSaved==null;
			PrepaymentsGivenBack.Write(GetPrepaymentChanges(),isRefund ? _payment.PayDate : DateTime.Today,
				RecordReferenceText.Of(RecordKind.Payment,_payment.PayNum)+(isRefund ? ", a refund" : " changed"));
			_listPaySplitsSaved=_listPaySplits.Select(x => x.Copy()).ToList();
		}

		///<summary>After a void or a refund that could not be asked about, because the card company had made it: which work is owed again.</summary>
		public static void ShowReturned(IWin32Window owner,List<PrepaymentReturn> listReturns) {
			string sentence=PrepaymentsGivenBack.GetSentence(listReturns,isDone:true);
			if(sentence!="") {
				MessageBox.Show(owner,sentence);
			}
		}

		///<summary>What a delete of this payment, or a void of all of it, takes off completed work.</summary>
		private List<PrepaymentReturn> GetReturnsOfWholePayment() {
			if(checkPayTypeNone.Checked) {
				return new List<PrepaymentReturn>();
			}
			List<PaySplit> listPaySplits=GetSplitsInDatabase();
			return PrepaymentsGivenBack.GetPlanned(PrepaymentsGivenBack.ForDelete(listPaySplits,_payment.PayDate),PrepaymentsGivenBack.GetDifference(listPaySplits,new List<PaySplit>()));
		}

		///<summary>The question with the sentence about the work that will be owed again, when there is any.</summary>
		private string AddReturnSentence(string question,List<PrepaymentReturn> listReturns) {
			string sentence=PrepaymentsGivenBack.GetSentence(listReturns);
			return sentence=="" ? question : question+"\r\n\r\n"+sentence;
		}
	}
}

// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.25): Edit Deposit Slip through the OpenPMS API: one save with the payments on it, a draft for a slip that is printed before it is saved, and
// QuickBooks after the save, so that no deposit is there and not here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormDepositEdit {
		///<summary>A new deposit as this window has stored it, a draft or finished; null until then.</summary>
		private Deposit? _depositStored;
		///<summary>A new deposit was saved for good: closing the window keeps it.</summary>
		private bool _isFinishedRouted;
		///<summary>QuickBooks has the deposit ("Desktop" or "Online"), and that could not be saved here yet: the next Save saves it, and does not send the deposit again. "" for none.</summary>
		private string _quickBooksUnmarked="";

		///<summary>Saves the deposit. isDraft: it is printed before it is saved.</summary>
		private bool SaveRouted(List<Payment> listPayments,List<ClaimPayment> listClaimPayments,List<string> listAnswered,bool isDraft) {
			if(_quickBooksUnmarked!="") {
				return MarkSentRouted(_quickBooksUnmarked);
			}
			if(!_isFinishedRouted) {
				DepositToSave depositToSave=new DepositToSave(_depositCur,IsNew ? _depositStored : _depositOld) { IsDraft=IsNew && isDraft };
				if(IsNew) {
					depositToSave.ListPayments=listPayments;
					depositToSave.ListClaimPayments=listClaimPayments;
					depositToSave.AccountNum=IsTransactionNeeded() ? _listDepositAccounts[comboDepositAccount.SelectedIndex] : 0;
				}
				depositToSave.ListAnswered.AddRange(listAnswered);
				if(!LedgerL.TrySave(this,() => DepositSaves.Save(depositToSave,LedgerL.Ask))) {
					return false;
				}
				_depositOld=_depositCur.Copy();
				_depositStored=_depositCur.Copy();
				_hasBeenSavedToDB=true;
				if(!IsNew || isDraft) {
					return true;
				}
				_isFinishedRouted=true;
			}
			if(!Accounts.DepositsLinked() || !(IsQuickBooks() || IsQuickBooksOnline()) || CreateDepositQbOrQbo(true)) {
				return _quickBooksUnmarked=="";
			}
			//QuickBooks doesn't have it, and the user does not want it here either.
			if(LedgerL.TrySave(this,() => DepositSaves.Delete(_depositCur,_depositOld))) {
				_depositCur.DepositNum=0;
				_depositStored=null;
				_hasBeenSavedToDB=false;
				_isFinishedRouted=false;
			}
			return false;
		}

		///<summary>QuickBooks has just taken the deposit: the log line, and the mark for QuickBooks Online. False when that could not be saved; it is said, and the next Save tries it again.</summary>
		private bool MarkSentRouted(string sentToQuickBooks) {
			_quickBooksUnmarked=sentToQuickBooks;
			Deposit deposit=_depositOld.Copy();//what is stored: nothing else that was typed is saved with it
			if(!LedgerL.TrySave(this,() => DepositSaves.Save(new DepositToSave(deposit,_depositOld) { SentToQuickBooks=sentToQuickBooks },null))) {
				return false;
			}
			_quickBooksUnmarked="";
			_depositOld=deposit;
			_depositCur.IsSentToQuickBooksOnline=deposit.IsSentToQuickBooksOnline;
			return true;
		}

		///<summary>The window closes: a draft goes, a deposit saved for good stays.</summary>
		private void CloseRouted(CancelEventArgs e) {
			if(DialogResult!=DialogResult.Cancel) {
				return;
			}
			if(!LedgerL.IsCloseConfirmed(this,_depositCur)) {
				e.Cancel=true;
				return;
			}
			if(_isFinishedRouted) {
				DialogResult=DialogResult.OK;
			}
			else if(IsNew && _depositStored!=null) {
				LedgerL.TrySave(this,() => DepositSaves.Delete(_depositStored,_depositStored));//refused: it is said, and the API's alert asks for it to be finished or deleted
			}
		}
	}
}

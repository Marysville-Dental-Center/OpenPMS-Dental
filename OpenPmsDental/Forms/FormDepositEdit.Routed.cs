// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.25): Edit Deposit Slip through the OpenPMS API: one save with the payments on it, a draft for a slip that is printed before it is saved, and
// QuickBooks after the save, so that no deposit is there and not here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using ClaimPayment=OpenPmsDentalBusiness.ClaimPayment;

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
				MarkRefused(gridPat,x => false);
				MarkRefused(gridIns,x => false);
				if(!LedgerL.TrySave(this,() => DepositSaves.Save(depositToSave,LedgerL.Ask),funcGetText:ShowRefusedPayments)) {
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

		///<summary>Refused because somebody else has some of the payments, or changed them: marks those in the lists. Returns the message, which names them as the lists do; "" when the refusal names none of them.</summary>
		private string ShowRefusedPayments(ApiException apiException) {
			const int COUNT_NAMED_MAX=10;
			List<string> listNames=MarkRefused(gridPat,x => apiException.PayNums.Contains(_listPaymentsPat[x].PayNum));
			listNames.AddRange(MarkRefused(gridIns,x => apiException.ClaimPaymentNums.Contains(_listClaimPayments[x].ClaimPaymentNum)));
			if(listNames.Count==0) {
				return "";
			}
			string text=apiException.Code==DepositSaves.CodeAlreadyDeposited ? Lan.g(this,"The deposit was not saved. These payments are on another deposit already:")
				: Lan.g(this,"The deposit was not saved. These payments were changed or deleted meanwhile:");
			text+="\r\n"+string.Join("\r\n",listNames.Take(COUNT_NAMED_MAX));
			if(listNames.Count>COUNT_NAMED_MAX) {
				text+="\r\n"+string.Format(Lan.g(this,"and {0} more"),listNames.Count-COUNT_NAMED_MAX);
			}
			return text+"\r\n\r\n"+Lan.g(this,"They have another color in the list. Click Refresh, then Save.");
		}

		///<summary>Gives the rows that are refused another color, and the others the usual one. Returns the date, name and amount of the refused ones.</summary>
		private static List<string> MarkRefused(GridOD gridOD,Func<int,bool> funcIsRefused) {
			List<string> listNames=new List<string>();
			for(int i=0;i<gridOD.ListGridRows.Count;i++) {
				GridRow gridRow=gridOD.ListGridRows[i];
				bool isRefused=funcIsRefused(i);
				gridRow.ColorBackG=isRefused ? UiTheme.WarningSubtle : Color.White;
				if(!isRefused) {
					continue;
				}
				if(listNames.Count==0) {
					gridOD.ScrollToIndex(i);
				}
				listNames.Add(string.Join(", ",new[] { gridRow.Cells[0].Text,gridRow.Cells[1].Text,gridRow.Cells[5].Text }.Where(x => x!="")));
			}
			gridOD.Invalidate();
			return listNames;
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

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
using OpenPmsDentalBusiness.Qbo;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ApiLog=OpenPmsDentalBusiness.Api.ApiLog;
using ClaimPayment=OpenPmsDentalBusiness.ClaimPayment;
using DepositQuickBooksOnlineSend=OpenPmsDentalBusiness.Api.DepositQuickBooksOnlineSend;
using QuickBooksOnlineConnection=OpenPmsDentalBusiness.Api.QuickBooksOnlineConnection;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormDepositEdit {
		///<summary>A new deposit as this window has stored it, a draft or finished; null until then.</summary>
		private Deposit? _depositStored;
		///<summary>A new deposit was saved for good: closing the window keeps it.</summary>
		private bool _isFinishedRouted;
		///<summary>QuickBooks has the deposit ("Desktop" or "Online"), and that could not be saved here yet: the next Save saves it, and does not send the deposit again. "" for none.</summary>
		private string _quickBooksUnmarked="";
		///<summary>What the bank account was filled with, when the window opened or by its Refresh.</summary>
		private string _bankAccountInfoGiven="";

		///<summary>Saves the deposit. isDraft: it is printed before it is saved.</summary>
		private bool SaveRouted(List<Payment> listPayments,List<ClaimPayment> listClaimPayments,List<string> listAnswered,bool isDraft) {
			if(_quickBooksUnmarked!="") {
				return MarkSentRouted(_quickBooksUnmarked);
			}
			if(!_isFinishedRouted) {
				if(IsNew && _depositStored==null && !LedgerL.TrySave(this,() => _depositStored=DepositSaves.SettleDraft(_depositCur))) {
					return false;
				}
				if(IsNew && _depositStored!=null) {
					_depositCur.DepositNum=_depositStored.DepositNum;//what was typed since stays
					_hasBeenSavedToDB=true;
				}
				DepositToSave depositToSave=new DepositToSave(_depositCur,IsNew ? _depositStored : _depositOld) { IsDraft=IsNew && isDraft };
				if(IsNew) {
					depositToSave.BankAccountInfoGiven=_bankAccountInfoGiven;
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
			if(_quickBooksOnlineDeposit!=null) {
				return false;//no answer yet: the deposit stays, and the next Save finds out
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

		#region QuickBooks Online by the server (READS-L1, docs/specs/api-quickbooks-online.md)
		///<summary>Sent, and no answer came: the next Send is the same request, whatever is on the screen by then. Null otherwise.</summary>
		private QuickBooksOnlineDeposit? _quickBooksOnlineDeposit;
		///<summary>It isn't known whether QuickBooks Online has the deposit: Send QBO is Check QBO.</summary>
		private bool _isQuickBooksOnlineInDoubt;

		///<summary>Sends the deposit by the server. True: QuickBooks Online has it, or may have it, or the user keeps the deposit here without it. Null: the server doesn't make these calls.</summary>
		private bool? CreateDepositQboByServer(bool allowContinue) {
			if(!QuickBooksOnlineCalls.IsOn()) {
				return null;
			}
			if(_quickBooksOnlineDeposit==null) {
				QuickBooksOnlineConnection? quickBooksOnlineConnection=null;
				ApiException? apiException=QuickBooksOnlineL.Run(Lan.g(this,"Asking for the connection to QuickBooks Online..."),() => quickBooksOnlineConnection=QuickBooksOnlineCalls.GetConnection());
				if(apiException!=null) {
					QuickBooksOnlineL.ShowRefusal(this,apiException);
					return false;
				}
				if(quickBooksOnlineConnection==null) {
					return null;
				}
				if(quickBooksOnlineConnection.State!=QuickBooksOnlineCalls.StateConnected) {
					MessageBox.Show(this,Lan.g(this,quickBooksOnlineConnection.State==QuickBooksOnlineCalls.StateNeedsReconnect ? QboAuthException.MessageReconnect : QboAuthException.MessageNotConnected));
					return false;
				}
				using FormQBAccountSelect formQBAccountSelect=new FormQBAccountSelect(true);
				if(formQBAccountSelect.ShowDialog()!=DialogResult.OK) {
					return false;
				}
				_quickBooksOnlineDeposit=new QuickBooksOnlineDeposit { DepositAccountID=formQBAccountSelect.DepositAccountIdSelected,IncomeAccountID=formQBAccountSelect.IncomeAccountIdSelected,
					ClassID=comboClassRefs.SelectedIndex>-1 ? comboClassRefs.GetSelected<QuickBooksOnlineClassRef>()?.Id??"" : "",DateDeposit=_depositCur.DateDeposit,Memo=textMemo.Text,
					IsAgain=_depositCur.IsSentToQuickBooksOnline };//Send QBO has asked
			}
			QuickBooksOnlineDeposit quickBooksOnlineDeposit=_quickBooksOnlineDeposit;
			SendToQuickBooksOnline(quickBooksOnlineDeposit);
			if(quickBooksOnlineDeposit.Outcome==QuickBooksOnlineOutcome.AskAgain) {//sent on another computer since this window opened
				if(!MsgBox.ShowDefaultNo(this,MsgBoxButtons.YesNo,"This deposit has already been sent to QuickBooks Online and should only be sent again if it is missing from your account. Continue?")) {
					_quickBooksOnlineDeposit=null;
					return true;
				}
				quickBooksOnlineDeposit.IsAgain=true;
				SendToQuickBooksOnline(quickBooksOnlineDeposit);
			}
			if(quickBooksOnlineDeposit.Outcome==QuickBooksOnlineOutcome.NoAnswer) {
				MessageBox.Show(this,quickBooksOnlineDeposit.Message,Lan.g(this,"QuickBooks Online"));
				return false;
			}
			_quickBooksOnlineDeposit=null;
			switch(quickBooksOnlineDeposit.Outcome) {
				case QuickBooksOnlineOutcome.Sent:
					SetSentToQuickBooksOnline();
					MsgBox.Show(this,quickBooksOnlineDeposit.IsClassMissing
						? "Deposit sent successfully, but QuickBooks Online did not use the Class Ref selected. Make sure that Class Tracking is turned on in QuickBooks Online."
						: "Deposit successfully sent to QuickBooks Online.");
					return true;
				case QuickBooksOnlineOutcome.Sending:
					butSendQB.Enabled=false;
					MessageBox.Show(this,quickBooksOnlineDeposit.Message,Lan.g(this,"QuickBooks Online"));
					return true;
				case QuickBooksOnlineOutcome.InDoubt:
					SetInDoubt(true);
					SettleQuickBooksOnline();
					return true;
			}
			string message=quickBooksOnlineDeposit.Message;
			if(!allowContinue) {
				MessageBox.Show(this,message,Lan.g(this,"QuickBooks Online Deposit Create Failed"));
				return false;
			}
			return MessageBox.Show(this,message+"\r\n\r\n"+Lan.g(this,"The deposit has not been created in QuickBooks Online. Would you like to create the deposit locally anyway?"),
				Lan.g(this,"QuickBooks Online Deposit Create Failed"),MessageBoxButtons.YesNo)==DialogResult.Yes;
		}

		private void SendToQuickBooksOnline(QuickBooksOnlineDeposit quickBooksOnlineDeposit) {
			QuickBooksOnlineL.Run(Lan.g(this,"Sending to QuickBooks Online..."),() => quickBooksOnlineDeposit.Send(_depositOld));
		}

		///<summary>The server has marked the deposit, and written the line.</summary>
		private void SetSentToQuickBooksOnline() {
			SetInDoubt(false);
			_depositCur.IsSentToQuickBooksOnline=true;
			_depositOld.IsSentToQuickBooksOnline=true;
			butSendQB.Enabled=false;//Don't let user send same deposit more than once.
		}

		private void SetInDoubt(bool isInDoubt) {
			_isQuickBooksOnlineInDoubt=isInDoubt;
			butSendQB.Text=isInDoubt ? Lan.g(this,"&Check QBO") : Lan.g(this,"&Send QBO");
		}

		///<summary>A person says whether QuickBooks Online has it.</summary>
		private void SettleQuickBooksOnline() {
			bool? isThere=QuickBooksOnlineL.Settle(this,_depositOld);
			if(isThere==true) {
				SetSentToQuickBooksOnline();
			}
			else if(isThere==false) {
				SetInDoubt(false);
			}
		}

		///<summary>A stored deposit whose last send is not settled: the button says so. Asked beside the window; without an answer the button stays, and the server refuses what must not be.</summary>
		private async void ShowQuickBooksOnlineState() {
			if(!QuickBooksOnlineCalls.IsOn()) {
				return;
			}
			try {
				long depositNum=_depositCur.DepositNum;
				DepositQuickBooksOnlineSend? depositQuickBooksOnlineSend=await Task.Run(() => QuickBooksOnlineSends.Get(depositNum));
				if(IsDisposed || depositQuickBooksOnlineSend==null) {
					return;
				}
				QuickBooksOnlineOutcome quickBooksOnlineOutcome=QuickBooksOnlineSends.GetOutcome(depositQuickBooksOnlineSend.State);
				if(quickBooksOnlineOutcome==QuickBooksOnlineOutcome.InDoubt) {
					SetInDoubt(true);
				}
				else if(quickBooksOnlineOutcome==QuickBooksOnlineOutcome.Sending) {
					butSendQB.Enabled=false;
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-L1: the last send of deposit "+_depositCur.DepositNum+" to QuickBooks Online is not known: "+ex.ToLogLine());
			}
		}

		private bool AskDeleteInDoubt() {
			return MsgBox.Show(this,MsgBoxButtons.YesNo,"It isn't known whether QuickBooks Online has this deposit. If it is there, somebody has to delete it there, too. Delete it here all the same?");
		}
		#endregion QuickBooks Online by the server

		///<summary>The window closes: a draft goes, a deposit saved for good stays.</summary>
		private void CloseRouted(CancelEventArgs e) {
			if(DialogResult!=DialogResult.Cancel) {
				return;
			}
			bool isUnfinished=LedgerCalls.IsUnfinished(_depositCur);
			if(!LedgerL.IsCloseConfirmed(this,isUnfinished)) {
				e.Cancel=true;
				return;
			}
			if(isUnfinished && PatientNoteL.IsLogOffForced) {
				return;//nobody was asked: what may be there stays, and its user is told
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

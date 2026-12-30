// READS-PAYMENTS, piece P7 (docs/port-notes/READS-PAYMENTS.md): the one place where a window goes by RunBy: what staff see before the OpenPMS API sends a card transaction, and while it does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using CardTransaction=OpenPmsDentalBusiness.Api.CardTransaction;

namespace OpenPmsDental {
	public static partial class CardRunL {
		///<summary>Tests only: runs what waits for the server, in place of the progress window; its argument is told when staff stop waiting.</summary>
		public static Func<Func<Func<bool>,CardServerEnd>,CardServerEnd>? FuncWaitOverride;

		///<summary>Before the card company is asked, by the server: a test, and the account of another clinic, which staff agree to. False: nobody asks it, and nothing has to be taken back; the reason was
		///shown, or staff said No.</summary>
		private static bool IsRunAllowed(IWin32Window? owner,CardRun cardRun) {
			CardTransaction cardTransaction=cardRun.Started!;
			if(string.IsNullOrEmpty(cardTransaction.RunBy) || cardTransaction.RunBy==CardServerCalls.RunByWorkstation) {
				return true;
			}
			if(!cardRun.IsByServer) {
				Show(owner,Lan.g(LAN,"The OpenPMS API asks for something that this version of the program doesn't know. Update the program.")+"\r\n\r\n"+Lan.g(LAN,"The card was not run."));
				return false;
			}
			string text="";
			if(cardTransaction.IsTest==true) {
				text=Lan.g(LAN,"This goes to the card company's test system. No money moves.");
			}
			if(cardTransaction.AccountClinicNum!=null) {
				text+=(text=="" ? "" : "\r\n\r\n")+Lan.g(LAN,"This goes through the account of another clinic:")+" "+GetClinicName(cardTransaction.AccountClinicNum.Value)+".";
			}
			return text=="" || Show(owner,text+"\r\n\r\n"+Lan.g(LAN,"Continue?"),MessageBoxButtons.YesNo)==DialogResult.Yes;
		}

		///<summary>Also of a hidden clinic, and while clinics are switched off.</summary>
		private static string GetClinicName(long clinicNum) {
			return clinicNum==0 ? Lan.g(LAN,"the practice") : Clinics.GetDesc(clinicNum);
		}

		///<summary>Has the server send it and waits, with a progress window that staff may close: the transaction goes on. An approval is recorded then, and cardRun has it as after Record. Shows what
		///staff have to know of any other end.</summary>
		public static CardServerEnd RunByServer(IWin32Window? owner,CardRun cardRun) {
			if(cardRun.Start.CanWait) {
				return Finish(owner,cardRun,CardWaitL.Run(owner,cardRun));
			}
			List<string> listNotes=cardRun.Start.ListAdjustments.ConvertAll(x => x.AdjNote??"");
			CardServerEnd run(Func<bool> isStopped) => CardServerCalls.Run(cardRun,listNotes,isStopped,x => WaitFor(x,isStopped),TimeProvider.System);
			return Finish(owner,cardRun,FuncWaitOverride!=null ? FuncWaitOverride(run) : RunWithProgress(cardRun,run));
		}

		///<summary>An approval is recorded in cardRun; what staff have to know is shown.</summary>
		internal static CardServerEnd Finish(IWin32Window? owner,CardRun cardRun,CardServerEnd cardServerEnd) {
			CardTransaction? cardTransaction=cardServerEnd.CardTransactionCur;
			if(cardServerEnd.Result==CardServerResult.Approved && cardTransaction!=null) {
				CardTransactionCalls.TakeRunByServer(cardRun,cardTransaction);
			}
			if(cardTransaction?.State==CardOutcome.Declined && cardTransaction.ResultCode==CardStates.CodeDuplicate) {//never "try again": the earlier one is offered
				if(Show(owner,cardServerEnd.Text+"\r\n\r\n"+Lan.g(LAN,"Open Card Transactions to look for it?"),MessageBoxButtons.YesNo)==DialogResult.Yes) {
					OpenCardTransactions(owner,0);
				}
			}
			else if(cardServerEnd.Text!="") {
				Show(owner,cardServerEnd.Text);
			}
			return cardServerEnd;
		}

		private static void WaitFor(TimeSpan timeSpan,Func<bool> isStopped) {
			for(int i=0;i<10 && !isStopped();i++) {
				Thread.Sleep(timeSpan/10);
			}
		}

		private static CardServerEnd RunWithProgress(CardRun cardRun,Func<Func<bool>,CardServerEnd> funcRun) {
			CardServerEnd? cardServerEnd=null;
			int isStopped=0;
			UI.ProgressWin progressWin=new UI.ProgressWin {
				StartingMessage=Lan.g(LAN,"The server asks the card company..."),
				MessageCancel=Lan.g(LAN,"The transaction goes on when you stop waiting. Tools, Card Transactions, says what became of it. Stop waiting?"),
				ActionCancel=() => Interlocked.Exchange(ref isStopped,1)
			};
			progressWin.ActionMain=() => cardServerEnd=funcRun(() => Volatile.Read(ref isStopped)!=0);
			progressWin.ShowDialog();
			return cardServerEnd??CardServerCalls.MakeEnd(cardRun,null);
		}
	}
}

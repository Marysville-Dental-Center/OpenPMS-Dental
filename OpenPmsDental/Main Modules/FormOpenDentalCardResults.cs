// MA-ROUTE-LEDGER (docs/specs/card-transactions-window.md): the window Card Transactions, and the card companies' answers that this computer keeps because the OpenPMS API didn't get them: they are sent
// when somebody signs in, and every five minutes while there are any, on a thread of its own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		private static readonly TimeSpan _intervalCardResults=TimeSpan.FromMinutes(5);

		///<summary>Opens the window, or brings it to the front; on the row of a transaction, of a recurring charge or of an unfinished save of the ledger, 0 for none.</summary>
		private void OpenCardTransactions(long cardTransactionNum,long recurringChargeNum,long ledgerSaveNum=0) {
			FormCardTransactions.ShowFor(cardTransactionNum,recurringChargeNum,ledgerSaveNum);
		}

		///<summary>Only at once for somebody who has just signed in; the thread's first run is that.</summary>
		private void BeginCardResultsKeptThread() {
			if(!LedgerCalls.IsOn() || IsThreadAlreadyRunning(FormODThreadNames.CardResultsKept)) {
				return;
			}
			ODThread odThread=new ODThread((int)_intervalCardResults.TotalMilliseconds,o => {
				if(Security.CurUser==null || CardResultsKept.GetCount()==0) {
					return;
				}
				List<KeptResultSent> listToTell=new List<KeptResultSent>();
				List<KeptResultRefused> listRefused=new List<KeptResultRefused>();
				CardResultsKept.SendWaiting(listToTell,listRefused,DateTime.Now);
				if(listToTell.Count>0 || listRefused.Count>0) {
					BeginInvoke(() => CardRunL.Tell(this,listToTell,listRefused));//staff are told at once, whoever is signed in
				}
			});
			odThread.AddExceptionHandler(ex => Logger.WriteError("The card results kept on this computer were not sent: "+ex.GetType().Name,"Payment"));
			odThread.GroupName=FormODThreadNames.CardResultsKept.GetDescription();
			odThread.Name=FormODThreadNames.CardResultsKept.GetDescription();
			odThread.Start();
		}
	}
}

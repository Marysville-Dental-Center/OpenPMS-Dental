// SP-STMT (docs/specs/scheduled-processes-api.md, section 4): the aging of all families from a window (A/R Manager, Billing, Finance Charges,
// Late Charges) is a run of the OpenPMS API's Aging job (runAging), followed with getAgingRunProgress in a progress window. The API keeps one aging
// at a time itself, writes the aging's security log entries and DateLastAging; the program keeps no lock (the old AgingBeginDateTime preference).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class AgingRunL {
		///<summary>How often the progress window asks the API how far the aging is.</summary>
		private static readonly TimeSpan _pollInterval=TimeSpan.FromSeconds(1);

		///<summary>Runs (or follows) the aging of all families through the OpenPMS API, with a progress window over owner. Returns true when the
		///figures are current: the run succeeded, or aging already finished today and nothing was to be done. Shows the reason and returns false when
		///the API cannot be used, the run failed, or the user stopped waiting (the run goes on in the API).</summary>
		public static bool RunAging(Form owner,AgingRunWhen agingRunWhen) {
			AccountModuleAgingRun? accountModuleAgingRun;
			try {
				accountModuleAgingRun=ApiStatements.StartAging(agingRunWhen,dateLastAging => AskRunAnyway(owner,dateLastAging));
			}
			catch(ApiException ex) {
				MessageBox.Show(owner,ex.Message);
				return false;
			}
			if(accountModuleAgingRun==null) {
				return true;
			}
			AccountModuleAgingRun accountModuleAgingRunEnd=accountModuleAgingRun;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g("AgingRun","Calculating aging for all patients...");
			progressWin.ActionMain=() => {
				accountModuleAgingRunEnd=ApiStatements.WaitForAgingRun(accountModuleAgingRun,
					x => ODEvent.Fire(ODEventType.ProgressBar,GetProgressText(x)),_pollInterval,progressWin.CancellationToken);
			};
			try {
				progressWin.ShowDialog();
			}
			catch(ApiException ex) {
				MessageBox.Show(owner,ex.Message);
				return false;
			}
			if(progressWin.IsCancelled) {
				MessageBox.Show(owner,Lan.g("AgingRun","Aging goes on in the OpenPMS API. The balances update when it finishes."));
				return false;
			}
			Prefs.RefreshCache();//DateLastAging, which the API sets.
			string failure=ApiStatements.GetAgingRunFailureText(accountModuleAgingRunEnd);
			if(failure!="") {
				MessageBox.Show(owner,Lan.g("AgingRun","There was a problem calculating aging.")+"\r\n"+failure);
				return false;
			}
			return true;
		}

		///<summary>The progress window's line: families done of the total.</summary>
		public static string GetProgressText(AccountModuleAgingRun accountModuleAgingRun) {
			if(accountModuleAgingRun.State=="Queued" && !string.IsNullOrWhiteSpace(accountModuleAgingRun.Waiting)) {
				return Lan.g("AgingRun","Aging waits for the run of")+" "+accountModuleAgingRun.Waiting+"...";
			}
			if(accountModuleAgingRun.FamiliesTotal<=0) {
				return Lan.g("AgingRun","Calculating aging for all patients...");
			}
			return Lan.g("AgingRun","Calculating aging:")+" "+accountModuleAgingRun.FamiliesDone.ToString("N0",CultureInfo.CurrentCulture)+" "
				+Lan.g("AgingRun","of")+" "+accountModuleAgingRun.FamiliesTotal.ToString("N0",CultureInfo.CurrentCulture)+" "+Lan.g("AgingRun","families");
		}

		private static bool AskRunAnyway(Form owner,DateOnly? dateLastAging) {
			string date=(dateLastAging??DateOnly.FromDateTime(DateTime.Today)).ToDateTime(TimeOnly.MinValue).ToShortDateString();
			string text=Lan.g("AgingRun","Aging has already been calculated for")+" "+date+" "
				+Lan.g("AgingRun","and does not normally need to run more than once per day.")+"\r\n\r\n"+Lan.g("AgingRun","Run anyway?");
			return MessageBox.Show(owner,text,"",MessageBoxButtons.YesNo)==DialogResult.Yes;
		}
	}
}

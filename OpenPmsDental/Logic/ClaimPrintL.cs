// What staff see of printed claims that could not be marked as sent (ClaimPrintJob): one message for a print, with Retry, also when its window is closed meanwhile.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public static class ClaimPrintL {
		private const int ClaimsNamedMax=15;
		///<summary>Tests only: the claims by their numbers, in place of the database.</summary>
		public static Func<List<long>,List<ClaimSendQueueItem>>? FuncGetClaimsOverride { get; set; }

		///<summary>After a print's last claim: waits in the background for those that are still being marked, then says which are not. Ends when nothing is open any more. Never fails.</summary>
		public static async Task FollowAsync(ClaimPrintJob claimPrintJob,Form? formOwner=null) {
			FormOpenDental? formOpenDental=Application.OpenForms.OfType<FormOpenDental>().FirstOrDefault();
			bool isLate=claimPrintJob.IsTrying;
			if(!isLate && claimPrintJob.ListFailed.Count==0) {
				return;
			}
			formOpenDental?.ClaimPrints_Add(claimPrintJob);
			try {
				await ReadNamesAsync(claimPrintJob);
				while(true) {
					await claimPrintJob.WhenTried();
					if(claimPrintJob.ListFailed.Count==0) {
						break;
					}
					while(formOpenDental!=null && !formOpenDental.IsDisposed && !Security.IsUserLoggedIn) {
						await Task.Delay(1000);//no patient's name over the log on window
					}
					Form? formOver=formOwner==null || formOwner.IsDisposed || !formOwner.Visible ? null : formOwner;
					if(MessageBox.Show(formOver,GetText(claimPrintJob),"",MessageBoxButtons.RetryCancel,MessageBoxIcon.Warning)!=DialogResult.Retry) {
						break;
					}
					isLate=true;
					claimPrintJob.TryAgain();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				FailureLog.Write("Printed claims that are not marked as sent could not be shown",ex);
			}
			finally {
				formOpenDental?.ClaimPrints_Remove(claimPrintJob);
			}
			if(isLate) {
				foreach(FormClaimsSend formClaimsSend in Application.OpenForms.OfType<FormClaimsSend>().ToList()) {
					formClaimsSend.RefreshAfterPrint();
				}
			}
		}

		public static string GetText(ClaimPrintJob claimPrintJob) {
			IReadOnlyList<ClaimPrintMark> listFailed=claimPrintJob.ListFailed;
			List<ClaimPrintMark> listNamed=listFailed.Take(ClaimsNamedMax).ToList();
			string text=(listFailed.Count==1 ? Lan.g("ClaimL","This claim was printed, but it is not marked as sent:") : Lan.g("ClaimL","These claims were printed, but they are not marked as sent:"))+"\r\n";
			foreach(ClaimPrintMark claimPrintMark in listNamed) {
				text+="\r\n"+claimPrintMark.Name+"\r\n    "+claimPrintMark.Reason.Trim().Replace("\r\n","\r\n    ")+"\r\n";
			}
			if(listFailed.Count>listNamed.Count) {
				text+="\r\n"+Lan.g("ClaimL","and more claims:")+" "+(listFailed.Count-listNamed.Count)+"\r\n";
			}
			return text+"\r\n"+(listFailed.Count==1 ? Lan.g("ClaimL","Do not send it electronically as well. Retry marks it as sent; nothing is printed again.")
				: Lan.g("ClaimL","Do not send them electronically as well. Retry marks them as sent; nothing is printed again."));
		}

		///<summary>For the claims that are left when the program has to end. No patient's name when nobody is logged on.</summary>
		public static string GetTextLeft(IReadOnlyList<ClaimPrintMark> listLeft) {
			return Lan.g("ClaimL","These claims were printed, but they may not be marked as sent:")+"\r\n\r\n"
				+string.Join("\r\n",listLeft.Take(ClaimsNamedMax).Select(x => Security.IsUserLoggedIn ? x.Name : ClaimPrintMark.GetNameless(x.ClaimNum)))
				+(listLeft.Count>ClaimsNamedMax ? "\r\n"+Lan.g("ClaimL","and more claims:")+" "+(listLeft.Count-ClaimsNamedMax) : "")+"\r\n\r\n"
				+Lan.g("ClaimL","Look at them in Insurance Claims before anyone sends them electronically.");
		}

		///<summary>Before claims are sent or printed. False: one of them was just printed on this computer and is still being marked, which was said.</summary>
		public static bool CanSendOrPrint(List<long> listClaimNums) {
			FormOpenDental? formOpenDental=Application.OpenForms.OfType<FormOpenDental>().FirstOrDefault();
			List<ClaimPrintMark> listTrying=formOpenDental==null ? new List<ClaimPrintMark>() : formOpenDental.ClaimPrints_GetTrying().FindAll(x => listClaimNums.Contains(x.ClaimNum));
			if(listTrying.Count==0) {
				return true;
			}
			MessageBox.Show(string.Join("\r\n",listTrying.Select(x => x.Name))+"\r\n\r\n"
				+(listTrying.Count==1 ? Lan.g("ClaimL","It was printed and is being marked as sent. Please wait a moment.") : Lan.g("ClaimL","They were printed and are being marked as sent. Please wait a moment.")));
			return false;
		}

		private static async Task ReadNamesAsync(ClaimPrintJob claimPrintJob) {
			List<ClaimPrintMark> listMarks=claimPrintJob.ListTrying.Concat(claimPrintJob.ListFailed).ToList();
			List<long> listClaimNums=listMarks.Select(x => x.ClaimNum).ToList();
			try {
				List<ClaimSendQueueItem> listClaimSendQueueItems=FuncGetClaimsOverride!=null ? FuncGetClaimsOverride(listClaimNums) : await Task.Run(() => Claims.GetQueueList(listClaimNums,0,0).ToList());
				foreach(ClaimPrintMark claimPrintMark in listMarks) {
					ClaimSendQueueItem? claimSendQueueItem=listClaimSendQueueItems.Find(x => x.ClaimNum==claimPrintMark.ClaimNum);
					if(claimSendQueueItem!=null) {
						claimPrintMark.Name=claimSendQueueItem.PatName+", "+claimSendQueueItem.DateService.ToShortDateString()
							+(string.IsNullOrWhiteSpace(claimSendQueueItem.Carrier) ? "" : ", "+claimSendQueueItem.Carrier);
					}
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the message comes all the same, with the claims' numbers
				FailureLog.Write("The names of printed claims could not be read",ex);
			}
		}
	}
}

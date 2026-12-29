// The prints whose claims are still being marked as sent (ClaimPrintJob): the program does not end, and nobody logs off, before that is over and said, a few minutes at most.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>Until its message was answered, or none was needed.</summary>
		private readonly List<ClaimPrintJob> _listClaimPrintJobs=new List<ClaimPrintJob>();

		internal void ClaimPrints_Add(ClaimPrintJob claimPrintJob) {
			_listClaimPrintJobs.Add(claimPrintJob);
		}

		internal void ClaimPrints_Remove(ClaimPrintJob claimPrintJob) {
			_listClaimPrintJobs.Remove(claimPrintJob);
		}

		internal List<ClaimPrintMark> ClaimPrints_GetTrying() => _listClaimPrintJobs.SelectMany(x => x.ListTrying).ToList();

		///<summary>A print's message comes over the waiting window. What is left after it, as nobody is logged on or the time is over, is said here.</summary>
		private void ClaimPrints_WaitForAll() {
			if(_listClaimPrintJobs.Exists(x => x.IsTrying)) {
				int isOver=0;
				Stopwatch stopwatch=Stopwatch.StartNew();
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=100 };//on this thread, which alone knows the list
				timer.Tick+=(sender,e) => {
					bool isNoMessageDue=_listClaimPrintJobs.Count==0 || (!Security.IsUserLoggedIn && !_listClaimPrintJobs.Exists(x => x.IsTrying));
					if(isNoMessageDue || stopwatch.Elapsed>=ClaimPrintJob.TimeSpanInProgressMax) {
						Volatile.Write(ref isOver,1);
					}
				};
				timer.Start();
				ClaimL.RunWaiting(Lan.g("ClaimL","Printed claims are still being marked as sent. This ends by itself."),false,null,() => {
					while(Volatile.Read(ref isOver)==0) {
						Thread.Sleep(100);
					}
				});
			}
			List<ClaimPrintMark> listLeft=_listClaimPrintJobs.SelectMany(x => x.ListTrying.Concat(x.ListFailed)).ToList();
			if(listLeft.Count>0) {
				MessageBox.Show(this,ClaimPrintL.GetTextLeft(listLeft));
			}
		}
	}
}

// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, 4.2): sends the punches that wait on this computer because the OpenPMS API did not answer, at each sign-in and
// every 30 seconds, on a thread of its own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TimeClock;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		private void BeginPunchesThread() {
			if(!TimeClockCalls.IsOn() || IsThreadAlreadyRunning(FormODThreadNames.PunchesWaiting)) {
				return;
			}
			ODThread odThread=new ODThread((int)TimeSpan.FromSeconds(30).TotalMilliseconds,o => {
				if(Security.CurUser==null || Punches.ForThisComputer().GetWaiting().Count==0) {
					return;
				}
				Punches.ForThisComputer().SendWaiting();
			});
			odThread.AddExceptionHandler(ex => Logger.WriteError("The punches kept on this computer were not sent: "+ex.GetType().Name,"TimeClock"));
			odThread.GroupName=FormODThreadNames.PunchesWaiting.GetDescription();
			odThread.Name=FormODThreadNames.PunchesWaiting.GetDescription();
			odThread.Start();
		}
	}
}

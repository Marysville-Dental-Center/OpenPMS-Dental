// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, 4.1 and 4.2): a punch at the time clock's buttons, through the OpenPMS API or waiting on this computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TimeClock;

namespace OpenPmsDental {
	public static class PunchL {
		///<summary>The button's status as a punch.</summary>
		public static PunchKind ToKind(TimeClockStatus timeClockStatus) {
			return (PunchKind)Enum.Parse(typeof(PunchKind),timeClockStatus.ToString());
		}

		///<summary>Clocks the employee in or out and says why not; null then. actionBefore: runs first, off the screen's thread, and stops the punch by throwing. A punch that waits
		///for the OpenPMS API is said too.</summary>
		public static PunchResult? Make(long employeeNum,PunchKind punchKind,Action? actionBefore=null) {
			Punch? punchLast=Punches.ForThisComputer().GetWaiting(employeeNum).LastOrDefault();
			if(punchLast!=null && !IsFitting(punchLast.Kind,punchKind)) {
				string question=Lans.g("ContrStaff","The last known status is")+" "+GetStatus(punchLast.Kind)+". "
					+(punchKind==PunchKind.In ? Lans.g("ContrStaff","Clock in anyway?") : Lans.g("ContrStaff","Clock out anyway?"));
				if(!MsgBox.Show(MsgBoxButtons.YesNo,question)) {
					return null;
				}
			}
			PunchResult? punchResult=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.ShowCancelButton=false;//seconds at most
			progressWin.ActionMain=() => {
				actionBefore?.Invoke();
				punchResult=Punches.ForThisComputer().Make(employeeNum,punchKind,isWorkingHome:false,Clinics.ClinicNum);
			};
			progressWin.StartingMessage=Lans.g("ContrStaff","Processing clock event...");
			try {
				progressWin.ShowDialog();
			}
			catch(Exception ex) {
				MsgBox.Show(ex.Message);
				return null;
			}
			if(punchResult!=null && punchResult.IsWaiting) {
				MsgBox.Show((punchKind==PunchKind.In ? Lans.g("ContrStaff","Clocked in at") : Lans.g("ContrStaff","Clocked out at"))+" "+punchResult.DateTimeMade.ToShortTimeString()+". "
					+Lans.g("ContrStaff","It is recorded when the connection is back."));
			}
			return punchResult;
		}

		///<summary>Whether a punch can follow the one that waits.</summary>
		public static bool IsFitting(PunchKind punchKindLast,PunchKind punchKind) {
			return (punchKindLast==PunchKind.In)!=(punchKind==PunchKind.In);
		}

		///<summary>The status a waiting punch makes, as the employee's row shows it.</summary>
		public static string GetStatus(PunchKind punchKind) {
			return punchKind==PunchKind.In ? Lans.g("ContrStaff","Working") : Lans.g("enumTimeClockStatus",punchKind.ToString());
		}
	}
}

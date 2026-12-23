// ANS-TIME (docs/specs/api-accounting-time-supplies.md, 3.3.3; owner, 2026-12-23): who may change the rows of a time card, and so its pay period's note.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness {
	///<summary>The right to change a time card.</summary>
	public static class TimeCardAccess {
		///<summary>Why the signed in user may not change this employee's time card of a pay period, or blank when they may. Their own: unless the Security window's
		///time card settings forbid it. Anyone else's: with Edit All Time Cards.</summary>
		public static string GetRefusal(long employeeNum,bool isCurrentPayPeriod) {
			Meth.NoCheckMiddleTierRole();
			if(Security.CurUser!=null && Security.CurUser.EmployeeNum==employeeNum) {
				if(!PrefC.GetBool(PrefName.TimecardSecurityEnabled)) {
					return "";
				}
				if(PrefC.GetBool(PrefName.TimecardUsersDontEditOwnCard)) {
					return Lans.g("FormTimeCard","You do not have permission to modify your time card.");
				}
				if(PrefC.GetBool(PrefName.TimecardUsersCantEditPastPayPeriods) && !isCurrentPayPeriod) {
					return Lans.g("FormTimeCard","You do not have permission to modify your past pay periods.");
				}
				return "";
			}
			string refusal="";
			Security.IsAuthorized(EnumPermType.TimecardsEditAll,DateTime.MinValue,actionNotAuthorized:x => refusal=x);
			return refusal;
		}
	}
}

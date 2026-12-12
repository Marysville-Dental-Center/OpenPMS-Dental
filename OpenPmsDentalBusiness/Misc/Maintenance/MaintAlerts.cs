// Routine maintenance (docs/specs/routine-maintenance.md, "Alerts"): what the board's reminders are reckoned from. Since OS-ALERTS
// (docs/specs/od-service-jobs-api.md, section 3) the reminders are the OpenPMS API's workflow alerts (its MaintenanceReminders check); the program
// no longer raises them, and the alert types it raised (AlertType 126 and 127) are only read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>The day and the due dates the maintenance board and its windows reckon with. The reminders themselves are the OpenPMS API's
	///(MaintenanceReminders, the same rule on the API's side: the server's date, the work-day calendar); the program's sync, its wanted alerts and
	///recipients went with OS-ALERTS, and their tests were ported to the service.</summary>
	public static class MaintAlerts {
		///<summary>The due date of each item, from its completions, on a work day of the calendar (MAINT-2; null: as the schedule gives it).</summary>
		public static Dictionary<long,DateTime> GetDueDates(List<MaintItem> listMaintItems,List<MaintRecord> listMaintRecords,
			MaintWorkCalendar maintWorkCalendar=null)
		{
			Meth.NoCheckMiddleTierRole();
			Dictionary<long,DateTime> dictDueDates=new Dictionary<long,DateTime>();
			foreach(MaintItem maintItem in listMaintItems) {
				dictDueDates[maintItem.MaintItemNum]=MaintSchedules.GetDueDate(maintItem,listMaintRecords.FindAll(x => x.MaintItemNum==maintItem.MaintItemNum),
					maintWorkCalendar);
			}
			return dictDueDates;
		}

		///<summary>Today on the database server, so every workstation agrees on what is due.</summary>
		public static DateTime GetToday() {
			Meth.NoCheckMiddleTierRole();
			return MiscData.GetNowDateTime().Date;
		}
	}
}

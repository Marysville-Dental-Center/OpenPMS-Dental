// READS-APPT (docs/port-notes/READS-APPT.md, J): one block of the calendar of the Schedule window, from the database or from the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness {
	///<summary>READS-APPT: hours, a note or a holiday in the calendar of the Schedule window. Not a table.</summary>
	public class SchedulePeriodRow {
		public DateTime SchedDate;
		public ScheduleType SchedType;
		public SchedStatus Status;
		///<summary>0 for an employee's, the practice's or a clinic's.</summary>
		public long ProvNum;
		public string ProvAbbr="";
		public long EmployeeNum;
		public string EmployeeFName="";
		public long ClinicNum;
		///<summary>Both zero for a note or a holiday.</summary>
		public TimeSpan TimeStart;
		public TimeSpan TimeStop;
		public string Note="";
	}
}

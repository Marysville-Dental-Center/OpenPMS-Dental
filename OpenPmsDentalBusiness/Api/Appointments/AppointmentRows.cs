// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the appointments of patients as the plain readers of Appointments read them from the database, here through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbAppointment=OpenPmsDentalBusiness.Appointment;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>By their times. Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class AppointmentRows {
		public static List<DbAppointment> GetOfPatients(IEnumerable<long> enumerablePatNums,ApptStatus? apptStatus=null) {
			return List(new AppointmentFilter { PatNums=ToKeys(enumerablePatNums),AptStatus=apptStatus });
		}

		///<summary>All of one patient's, but for one that is on the pinboard and never had a time: it has the status of the unscheduled ones and no date.</summary>
		public static List<DbAppointment> GetOfPatient(long patNum) {
			return patNum<=0 ? new List<DbAppointment>() : List(new AppointmentFilter { PatNum=patNum }).FindAll(x => x.AptDateTime.Year>=1880 || x.AptStatus!=ApptStatus.UnschedList);
		}

		///<summary>Of one day, but for unscheduled and broken ones.</summary>
		public static List<DbAppointment> GetOfDay(long patNum,DateTime date) {
			return patNum<=0 ? new List<DbAppointment>() : List(new AppointmentFilter { PatNum=patNum,DateStart=date.Date,DateEnd=date.Date })
				.FindAll(x => x.AptDateTime.Date==date.Date && x.AptStatus!=ApptStatus.UnschedList && x.AptStatus!=ApptStatus.Broken);
		}

		///<summary>The scheduled ones after this moment. enumerablePatNums null: everybody's.</summary>
		public static List<DbAppointment> GetFuture(IEnumerable<long>? enumerablePatNums) {
			DateTime dateTimeNow=MiscData.GetNowDateTime();
			return List(new AppointmentFilter { PatNums=enumerablePatNums==null ? null : ToKeys(enumerablePatNums),AptStatus=ApptStatus.Scheduled,DateStart=dateTimeNow.Date }).FindAll(x => x.AptDateTime>dateTimeNow);
		}

		///<summary>Those with these numbers, each once.</summary>
		public static List<DbAppointment> GetMany(IEnumerable<long> enumerableAptNums) {
			return Sort(ApiRows.GetMany<DbAppointment>(ToKeys(enumerableAptNums)));
		}

		///<summary>Whether one is broken, unscheduled, scheduled from today on, or planned and not scheduled yet.</summary>
		public static bool HasOutstanding(long patNum,bool doExcludePlanned) {
			List<DbAppointment> listAppointments=patNum<=0 ? new List<DbAppointment>() : List(new AppointmentFilter { PatNum=patNum });
			DateTime dateToday=MiscData.GetNowDateTime().Date;
			HashSet<long> hashSetPlannedScheduled=listAppointments.Select(x => x.NextAptNum).ToHashSet();
			return listAppointments.Exists(x => x.AptStatus==ApptStatus.Broken || x.AptStatus==ApptStatus.UnschedList || (x.AptStatus==ApptStatus.Scheduled && x.AptDateTime>dateToday)
				|| (!doExcludePlanned && x.AptStatus==ApptStatus.Planned && !hashSetPlannedScheduled.Contains(x.AptNum)));
		}

		private static List<DbAppointment> List(AppointmentFilter appointmentFilter) {
			return Sort(ApiRows.List(appointmentFilter));
		}

		private static List<DbAppointment> Sort(List<DbAppointment> listAppointments) {
			return listAppointments.OrderBy(x => x.AptDateTime).ThenBy(x => x.AptNum).ToList();
		}

		private static List<long> ToKeys(IEnumerable<long> enumerableNums) {
			return enumerableNums.Where(x => x>0).Distinct().ToList();
		}
	}
}

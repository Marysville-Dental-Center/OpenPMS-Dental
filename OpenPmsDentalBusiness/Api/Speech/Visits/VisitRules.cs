// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3; scribing.md, section 9): what must be so before a visit is recorded, and which change of
// its appointment ends the recording. No database, API or window: the caller reads, this decides.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>What the recording needs to know of its appointment, as read from the database a moment ago. Immutable.</summary>
	public sealed class VisitAppointment {
		public long AptNum { get; }
		public long PatNum { get; }
		public long AppointmentTypeNum { get; }
		public DateTime AptDateTime { get; }
		public ApptStatus AptStatus { get; }

		public VisitAppointment(long aptNum,long patNum,long appointmentTypeNum,DateTime aptDateTime,ApptStatus apptStatus) {
			AptNum=aptNum;
			PatNum=patNum;
			AppointmentTypeNum=appointmentTypeNum;
			AptDateTime=aptDateTime;
			AptStatus=apptStatus;
		}

		///<summary>Null for an appointment that is not there.</summary>
		public static VisitAppointment? From(Appointment? appointment) {
			return appointment==null ? null
				: new VisitAppointment(appointment.AptNum,appointment.PatNum,appointment.AppointmentTypeNum,appointment.AptDateTime,appointment.AptStatus);
		}
	}

	public static class VisitRules {
		///<summary>A computer with less than 1 GB free starts no recording (an hour is about 115 MB).</summary>
		public const long MinBytesFree=1L<<30;

		///<summary>Whether Record Visit is offered for this appointment: visits are recorded at its type, and it is the patient's, of today and not over.
		///</summary>
		public static bool IsOffered(VisitSettings visitSettings,VisitAppointment? visitAppointment,long patNum,DateTime dateToday) {
			return visitAppointment!=null && visitSettings.IsOffered(visitAppointment.AppointmentTypeNum) && GetAppointmentProblem(visitAppointment,patNum,dateToday)=="";
		}

		///<summary>Why this appointment's visit cannot be recorded now, "" when it can.</summary>
		public static string GetAppointmentProblem(VisitAppointment? visitAppointment,long patNum,DateTime dateToday) {
			if(visitAppointment==null || visitAppointment.PatNum!=patNum) {
				return VisitTexts.AppointmentGone;
			}
			if(visitAppointment.AptStatus==ApptStatus.Complete) {
				return VisitTexts.AppointmentComplete;
			}
			if(visitAppointment.AptStatus!=ApptStatus.Scheduled || visitAppointment.AptDateTime.Date!=dateToday.Date) {
				return VisitTexts.AppointmentNotToday;
			}
			return "";
		}

		///<summary>Why the practice's settings let no visit of this type be recorded, "" when they do.</summary>
		public static string GetSettingsProblem(VisitSettings visitSettings,long appointmentTypeNum) {
			if(!visitSettings.IsServed) {
				return VisitTexts.NotServed;
			}
			if(!visitSettings.IsOn) {
				return VisitTexts.TurnedOff;
			}
			if(visitSettings.ConsentText=="" || visitSettings.ConsentVersion<=0) {
				return VisitTexts.NoConsentText;
			}
			if(visitSettings.Announcement=="") {
				return VisitTexts.NoAnnouncement;
			}
			if(!visitSettings.AreDraftsOn) {
				return VisitTexts.DraftsOff;
			}
			return visitSettings.IsOffered(appointmentTypeNum) ? "" : VisitTexts.TypeNotOffered;
		}

		///<summary>What the appointment, read again while the visit is recorded, ends it with: None when it is as it was. Another time today changes nothing.
		///</summary>
		public static VisitStopReason GetStop(VisitAppointment? visitAppointment,long patNum,DateTime dateToday) {
			if(visitAppointment!=null && visitAppointment.PatNum==patNum && visitAppointment.AptStatus==ApptStatus.Complete) {
				return VisitStopReason.AppointmentCompleted;
			}
			return GetAppointmentProblem(visitAppointment,patNum,dateToday)=="" ? VisitStopReason.None : VisitStopReason.AppointmentMoved;
		}

		///<summary>How long a recording may be: the practice's limit, less 2 seconds, since the API refuses a longer one.</summary>
		public static TimeSpan GetLimit(int maxMinutes) {
			return TimeSpan.FromMinutes(maxMinutes)-TimeSpan.FromSeconds(2);
		}

		///<summary>From when on the end is announced: 5 minutes before it, or half way through a limit shorter than 10 minutes.</summary>
		public static TimeSpan GetLimitWarning(int maxMinutes) {
			return new TimeSpan(0,0,maxMinutes*60-Math.Min(5*60,maxMinutes*30));
		}
	}
}

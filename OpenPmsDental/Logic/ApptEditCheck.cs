// FB-2d-3 (docs/specs/fb2d-windows-beside-the-program.md, sections 3 and 8): Edit Appointment's save-time check. While the window is open
// beside the program the appointment can still be dragged on the schedule, broken or moved on another computer. The window keeps the time,
// operatory and status the appointment had in the database when it opened (and after each of its own saves); on Save, an appointment whose
// time, operatory or status is no longer that was changed elsewhere meanwhile, and the save is refused with the reason, the window offering to
// open it again with its current values.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>Where an appointment is: its time, operatory and status.</summary>
	public readonly struct ApptPlace:IEquatable<ApptPlace> {
		public readonly DateTime AptDateTime;
		public readonly long Op;
		public readonly ApptStatus AptStatus;

		public ApptPlace(DateTime aptDateTime,long op,ApptStatus aptStatus) {
			AptDateTime=aptDateTime;
			Op=op;
			AptStatus=aptStatus;
		}

		public static ApptPlace Of(Appointment appointment) {
			return new ApptPlace(appointment.AptDateTime,appointment.Op,appointment.AptStatus);
		}

		public bool Equals(ApptPlace other) {
			return AptDateTime==other.AptDateTime && Op==other.Op && AptStatus==other.AptStatus;
		}

		public override bool Equals(object? obj) {
			return obj is ApptPlace apptPlace && Equals(apptPlace);
		}

		public override int GetHashCode() {
			return HashCode.Combine(AptDateTime,Op,AptStatus);
		}
	}

	public static class ApptEditCheck {
		public const string TEXT_CHANGED="This appointment was moved, or its status changed, on the schedule or on another computer after this window "
			+"opened, so it was not saved.";
		public const string TEXT_REOPEN="Open it again with its current time, operatory and status? The changes in this window are not kept.";
		public const string TEXT_CLOSE="Close this window and open the appointment again, then make your changes again.";

		///<summary>Null when the appointment may be saved: it is where the window last knew it, or it no longer exists (the window's own checks
		///handle that), or the window kept no place (a new appointment). Else the reason the save is refused.</summary>
		public static string? GetRefusal(long aptNum,ApptPlace? apptPlaceKept,Func<string,string> funcTranslate,Func<long,Appointment?>? funcGetAppointment=null) {
			if(aptNum==0 || apptPlaceKept==null) {
				return null;
			}
			Appointment? appointment=funcGetAppointment==null ? Appointments.GetOneApt(aptNum) : funcGetAppointment(aptNum);
			if(appointment==null || ApptPlace.Of(appointment).Equals(apptPlaceKept.Value)) {
				return null;
			}
			return funcTranslate(TEXT_CHANGED);
		}
	}
}

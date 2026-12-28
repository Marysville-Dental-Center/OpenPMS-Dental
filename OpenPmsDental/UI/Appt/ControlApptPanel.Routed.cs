// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.9): an appointment resized on the schedule, saved through the OpenPMS API. The schedule shows the length that was
// stored, which the API cuts at the next appointment or blockout as this control does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Data;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.UI {
	public partial class ControlApptPanel {
		///<summary>appointment: as it is stored. dataRowShown: as the schedule drew it. Refused, or changed elsewhere since it was drawn, the schedule is read again, so
		///it shows the length the appointment has.</summary>
		private void Routed_Resize(Appointment appointment,DataRow dataRowShown,string pattern) {
			using System.IDisposable savesOfPeriod=FuncBeginSaves?.Invoke();//READS-S2
			if(AppointmentL.IsWhereShown(this,appointment,dataRowShown)) {
				AppointmentL.TrySave(this,() => Appointments.SetPattern(appointment,pattern));
			}
			OnApptResized(appointment);
		}
	}
}

// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.2): Patient Appointments after a double click on the schedule, with appointments saved through the OpenPMS API: a
// recall's appointment and one of the Unscheduled List are put at that place whatever is there, and fitted into it, as the schedule did after this window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.HL7;

namespace OpenPmsDental {
	public partial class FormApptsOther {
		///<summary>The recall's appointment at the place that was double clicked, in one save. Refused, nothing is stored, and the window stays open.</summary>
		private void Routed_MakeRecallAtPlace() {
			AppointmentPlacedResult appointmentPlacedResult;
			try {
				appointmentPlacedResult=AppointmentL.CreateRecallRouted(_patient,0,DateTimeClicked,OpNumClicked);
			}
			catch(ApplicationException ex) {
				AppointmentL.ShowRecallRefusal(ex);
				return;
			}
			Appointment appointment=appointmentPlacedResult.Appointment;
			TextPlacement=AppointmentL.GetPlacementText(appointmentPlacedResult);
			if(_patient.AskToArriveEarly>0) {
				ShowAskToArrive(appointment);
			}
			AppointmentL.SendSiu(_patient,EventTypeHL7.S12,appointment);
			ListAptNumsSelected.Add(appointment.AptNum);
			_otherResult=OtherResult.CreateNew;
			DialogResult=DialogResult.OK;
		}

		///<summary>An appointment of the Unscheduled List, just edited, goes to the place that was double clicked, with the providers of the place. False when it was
		///refused, as for a patient who may not be scheduled: it stays on the list, and goes to the pinboard.</summary>
		private bool Routed_PlaceUnscheduled(Appointment appointment) {
			Appointment appointmentOld=appointment.Copy();
			appointment.AptDateTime=DateTimeClicked;
			appointment.Op=OpNumClicked;
			appointment.DateTimeAskedToArrive=_patient.AskToArriveEarly>0 ? appointment.AptDateTime.AddMinutes(-_patient.AskToArriveEarly) : DateTime.MinValue;
			appointment=Appointments.AssignFieldsForOperatory(appointment);
			AppointmentPlacedResult appointmentPlacedResult=null;
			if(!AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				appointmentPlacedResult=AppointmentSaves.Place(appointment,appointmentOld,AppointmentL.Ask);
			})) {
				return false;
			}
			AppointmentL.ShowWarnings(this,appointmentPlacedResult);
			TextPlacement=AppointmentL.GetPlacementText(appointmentPlacedResult);
			return true;
		}

		private void ShowAskToArrive(Appointment appointment) {
			MessageBox.Show(Lan.g(this,"Ask patient to arrive")+" "+_patient.AskToArriveEarly
				+" "+Lan.g(this,"minutes early at")+" "+appointment.DateTimeAskedToArrive.ToShortTimeString()+".");
		}
	}
}

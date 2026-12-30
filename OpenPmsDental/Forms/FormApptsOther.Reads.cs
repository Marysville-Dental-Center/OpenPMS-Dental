// READS-APPT (docs/port-notes/READS-APPT.md, part 7 d): Other Appointments read through the OpenPMS API: the patient, the family and all appointments in one answer, so that no button asks first. What
// was changed since, the saves refuse.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsDental {
	///<summary>What the windows and buttons for a patient's appointments share.</summary>
	internal static class PatientAppointmentsL {
		public static bool IsReadThroughApi => ApiListWindow.IsReadThroughApi && AppointmentCalls.IsOn();

		///<summary>Under the progress window. Null, having said why, when there is no answer or no such patient.</summary>
		public static AppointmentsOfPatient? Read(Form? owner,long patNum,bool isWithOpenTasks=false) {
			AppointmentsOfPatient? patientAppointments=null;
			if(!ApiListWindow.TryRead(owner,() => patientAppointments=AppointmentsOfPatient.Read(patNum,isWithOpenTasks))) {
				return null;
			}
			if(patientAppointments==null) {
				MsgBox.Show("FormApptsOther","Selected patient has been deleted by another workstation.");
			}
			return patientAppointments;
		}
	}

	public partial class FormApptsOther {
		private readonly long _patNumOpened;
		///<summary>Null while the window reads the database.</summary>
		private AppointmentsOfPatient? _patientAppointments;
		///<summary>Not drawn yet: RefreshData takes it as it is.</summary>
		private bool _isAnswerNew;
		///<summary>For the key of a family's recalls: a press after an answer that never came must not make a second appointment for anybody.</summary>
		private readonly object _familyRecalls=new object();

		private static bool IsReadThroughApi => PatientAppointmentsL.IsReadThroughApi;

		#region The answer
		///<summary>What the caller has read already; before the window is used.</summary>
		public void SetPatientAppointments(AppointmentsOfPatient? patientAppointments) {
			if(patientAppointments!=null) {
				Reads_Take(patientAppointments);
			}
		}

		///<summary>False, having said why, when there is nothing to work with.</summary>
		private bool Reads_Ensure() {
			return _patient!=null || (IsReadThroughApi && Reads_Read(_patNumOpened));
		}

		private bool Reads_Read(long patNum) {
			AppointmentsOfPatient? patientAppointments=PatientAppointmentsL.Read(this,patNum,isWithOpenTasks:IsForTask && !PrefC.GetBool(PrefName.TasksForApptAllowMultiple));
			if(patientAppointments==null) {
				return false;
			}
			Reads_Take(patientAppointments);
			return true;
		}

		private bool Reads_RefreshAnswer() {
			if(!_isAnswerNew && !Reads_Read(_patient.PatNum)) {
				return false;
			}
			_isAnswerNew=false;
			return true;
		}

		private void Reads_Take(AppointmentsOfPatient patientAppointments) {
			Patient patientBefore=_patient;
			_patientAppointments=patientAppointments;
			_isAnswerNew=true;
			_patient=patientAppointments.Patient;
			_family=new Family(patientAppointments.ListFamily);
			if(patientBefore?.PatNum!=_patient.PatNum) {
				return;
			}
			if(textApptModNote.Text==patientBefore.ApptModNote) {
				textApptModNote.Text=_patient.ApptModNote;
			}
			else {//typed and not saved yet: it is compared with what was shown, so a change made elsewhere is not overwritten
				_patient.ApptModNote=patientBefore.ApptModNote;
			}
		}
		#endregion The answer

		#region Before an appointment is made
		private bool IsRestricted() {
			return _patientAppointments==null ? PatRestrictionL.IsRestricted(_patient.PatNum,PatRestrict.ApptSchedule) : PatRestrictionL.Tell(_patientAppointments.IsScheduleRestricted,PatRestrict.ApptSchedule);
		}

		///<summary>The patient into whom this one was merged, when the user wants to go on with them.</summary>
		private Patient? GetPatientMergePrompt() {
			if(_patientAppointments==null) {
				return AppointmentL.GetPatientMergePrompt(_patient.PatNum);
			}
			Patient? patient=AppointmentL.GetPatientMergePrompt(_patientAppointments.ListMergedInto);
			return patient!=null && Reads_Read(patient.PatNum) ? _patient : null;
		}

		///<summary>With every column, for the main window.</summary>
		private Patient GetPatientWhole() {
			return _patientAppointments==null ? _patient : Patients.GetPat(_patient.PatNum)??_patient;
		}

		///<summary>The day to which the schedule goes: when the recall is due, or today.</summary>
		private static string GetDateJumpTo(DateTime dateDue) {
			return (dateDue<DateTime.Today ? DateTime.Today : dateDue).ToShortDateString();
		}

		///<summary>As MakeRecallAppointment. Whether a recall is due, and the specialty, the save itself looks at.</summary>
		private void Reads_MakeRecallAppointment() {
			if(IsInitialDoubleClick) {
				Routed_MakeRecallAtPlace();
				return;
			}
			Appointment? appointment;
			try {
				appointment=AppointmentL.CreateRecallRouted(_patient,0,DateTime.MinValue,0).Appointment;
			}
			catch(ApplicationException ex) {
				AppointmentL.ShowRecallRefusal(ex);
				return;
			}
			ListAptNumsSelected.Add(appointment!.AptNum);
			_otherResult=OtherResult.PinboardAndSearch;
			StringDateJumpTo=GetDateJumpTo(_patientAppointments!.ListRecalls.Find(x => x.PatNum==_patient.PatNum)?.DateDue??DateTime.MinValue);
			DialogResult=DialogResult.OK;
		}

		///<summary>As MakeRecallFamily, in one save.</summary>
		private void Reads_MakeRecallFamily() {
			FamilyRecallAppointments? familyRecallAppointments=null;
			if(!AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				familyRecallAppointments=AppointmentSaves.CreateFamilyRecalls(_patient.PatNum,_familyRecalls);
			})) {
				return;
			}
			foreach(FamilyRecallAppointmentsItemsItem item in familyRecallAppointments!.Items) {
				ListAptNumsSelected.Add(item.Appointment.AptNum??0);
				_otherResult=OtherResult.PinboardAndSearch;
				StringDateJumpTo=GetDateJumpTo(item.DateDue?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue);
			}
			int Count(string reason) => familyRecallAppointments.Skipped.Count(x => x.Reason==reason);
			List<string> listUserMsgs=new List<string>();
			void AddCount(string text,int count) {
				if(count>0) {
					listUserMsgs.Add(text+": "+count+".");
				}
			}
			AddCount(Lan.g(this,"Family members skipped due to patient restriction")+" "+PatRestrictions.GetPatRestrictDesc(PatRestrict.ApptSchedule),Count("patient_restricted"));
			AddCount(Lan.g(this,"Family members skipped because recall disabled"),Count("no_recall_due"));
			AddCount(Lan.g(this,"Family members skipped because already scheduled"),Count("recall_scheduled"));
			AddCount(Lan.g(this,"Family members skipped because status is archived or deceased"),Count("patient_status"));
			AddCount(Lan.g(this,"Family members whose appointment could not be made; try again for them"),
				familyRecallAppointments.Skipped.Count(x => !new[] { "patient_restricted","no_recall_due","recall_scheduled","patient_status" }.Contains(x.Reason)));
			if(ListAptNumsSelected.Count==0) {
				listUserMsgs.Add(Lan.g(this,"There are no recall appointments to schedule."));
			}
			if(listUserMsgs.Count>0) {
				MessageBox.Show(string.Join("\r\n",listUserMsgs));
			}
			if(ListAptNumsSelected.Count>0) {
				DialogResult=DialogResult.OK;
			}
		}
		#endregion Before an appointment is made
	}
}

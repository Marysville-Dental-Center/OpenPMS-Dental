// READS-TASKS, piece B1 (docs/port-notes/READS-TASKS.md, part 6): what a row of tasks says before the task's own text: when it was done, whom or which appointment it is about, who wrote it. The Tasks
// area and the reminders beside the schedule take it from here, whether the task came from the database or from the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness {
	public static class TaskAboutText {
		///<summary>"Done:9/1/2026 - Sample, Jane - Alex - ". patientName: for a task about a patient, "" when the patient is gone, null when nobody read the name
		///(nothing is then said of it). textAppointment: GetAppointment, for one about an appointment, null or "" when it is gone.
		///userName: whoever wrote the task.</summary>
		public static string GetBefore(Task task,string? patientName,string? textAppointment,string userName) {
			string text="";
			if(task.TaskStatus==TaskStatusEnum.Done) {
				text=Lans.g("UserControlTasks","Done:")+(task.DateTimeFinished.Year>1880 ? task.DateTimeFinished.ToShortDateString() : "")+" - ";
			}
			if(task.KeyNum!=0 && task.ObjectType==TaskObjectType.Patient) {
				text+=patientName==null ? "" : (patientName=="" ? Lans.g("Tasks","(patient deleted)") : patientName)+" - ";
			}
			else if(task.KeyNum!=0 && task.ObjectType==TaskObjectType.Appointment) {
				text+=(string.IsNullOrEmpty(textAppointment) ? Lans.g("Tasks","(appointment deleted)") : textAppointment)+" - ";
			}
			if(!task.Descript.StartsWith("==",StringComparison.Ordinal) && task.UserNum!=0) {
				text+=userName+" - ";
			}
			return text;
		}

		///<summary>"Sample, Jane 9/1/2026 10:00:00 AM PerEx, Ex note". patientName: "" for a patient who is gone.</summary>
		public static string GetAppointment(string patientName,DateTime dateTimeAppt,ApptStatus apptStatus,string procDescript,string note) {
			return (patientName=="" ? Lans.g("Tasks","(patient deleted)") : patientName)+" "
				+(apptStatus==ApptStatus.UnschedList ? Lans.g("Tasks","Unscheduled") : dateTimeAppt.ToString())+" "+procDescript+" "+note;
		}
	}
}

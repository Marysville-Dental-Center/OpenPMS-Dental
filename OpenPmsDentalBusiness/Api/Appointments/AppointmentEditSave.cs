// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.1): Edit Appointment's save, whole, in one request (saveAppointmentEdit), and its Cancel of a new appointment
// something needed the key of (cancelNewAppointment), or of one that was never stored (cancelUnsavedAppointment).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>What Edit Appointment saves.</summary>
	public sealed class AppointmentEditSave {
		///<summary>As the window has it; AptNum 0 for a new one. Its columns are set to what is stored.</summary>
		public Appointment Appointment { get; }
		///<summary>As the window loaded it, or last saved it; null for a new one of which nothing is stored. Only what differs is sent.</summary>
		public Appointment? AppointmentStored { get; }
		///<summary>All the procedures it is to have.</summary>
		public List<long> ProcNums { get; set; }=new List<long>();
		public AppointmentBroken? Broken { get; set; }
		///<summary>Where one set to Broken goes: "Stay", "Unscheduled" or "Pinboard"; "" for one that is not.</summary>
		public string Then { get; set; }="";
		///<summary>It is fitted into its place: shorter where it is too long; off the schedule where it starts on a blockout it may not sit on or, a new one, under another
		///appointment. One that was there and starts under another keeps its place and its length.</summary>
		public bool IsPlaceFitted { get; set; }
		///<summary>With IsPlaceFitted, for a window of the Chart or of the patient's appointments: only made shorter.</summary>
		public bool IsFromChart { get; set; }
		///<summary>The window stays open: something needs the appointment's key. Its entry in the Audit Trail is not made yet.</summary>
		public bool IsDraft { get; set; }
		///<summary>The window's Pin button: checked and saved as at its OK, without an entry in the Audit Trail; that is made when it is put on the schedule.</summary>
		public bool IsPinned { get; set; }
		///<summary>False for one that was there when the window opened: its save is entered as a change, whoever made it.</summary>
		public bool IsNew { get; set; }
		///<summary>Lab cases to attach with this save; those attached already stay.</summary>
		public List<long> LabCaseNums { get; set; }=new List<long>();
		///<summary>The answers to the questions the window asked itself, by the question's code: nobody is asked twice.</summary>
		public Dictionary<string,string> Answers { get; }=new Dictionary<string,string>(StringComparer.Ordinal);

		public AppointmentEditSave(Appointment appointment,Appointment? appointmentStored) {
			Appointment=appointment;
			AppointmentStored=appointmentStored;
		}
	}

	public static class AppointmentEdits {
		///<summary>An existing appointment keeps these: its patient, its place (a move changes that), and the planned one it came from, which follows from the
		///procedures.</summary>
		private static readonly string[] _arrayColumnsKept=new[] { nameof(Appointment.PatNum),nameof(Appointment.AptDateTime),nameof(Appointment.Op),
			nameof(Appointment.NextAptNum) };

		///<summary>Saves it. funcAsk puts a question of the API to the user. Throws ApiPreconditionFailedException when someone else moved the appointment or changed
		///what this save changes, ApiConfirmDeclinedException when the user stopped it: nothing is saved then, and the window's appointment is not changed.</summary>
		public static AppointmentPlacedResult Save(AppointmentEditSave appointmentEditSave,Func<ApiQuestion,string?>? funcAsk) {
			Appointment appointment=appointmentEditSave.Appointment;
			Appointment? appointmentStored=appointmentEditSave.AppointmentStored;
			appointment.Note=TypedNotes.OfAppointment(appointment.Note,() => appointmentStored?.Note,appointment.PatNum);
			JsonObject jsonObjectAppointment=appointmentStored==null ? MakeNew(appointment) : GetChanges(appointment,appointmentStored);
			JsonObject body=new JsonObject { ["Appointment"]=jsonObjectAppointment,["ProcNums"]=AppointmentCalls.ToArray(appointmentEditSave.ProcNums) };
			if(appointmentStored!=null) {
				body["AptNum"]=appointmentStored.AptNum;
				if(!appointmentEditSave.IsNew) {
					body["IsNew"]=false;
				}
				if(appointment.InsPlan1!=appointmentStored.InsPlan1) {
					body["InsPlan1"]=appointment.InsPlan1;//0 for none
				}
				if(appointment.InsPlan2!=appointmentStored.InsPlan2) {
					body["InsPlan2"]=appointment.InsPlan2;
				}
			}
			if(appointmentEditSave.Broken!=null) {
				body["Broken"]=AppointmentCalls.ToBody(appointmentEditSave.Broken);
			}
			if(appointmentEditSave.Then!="") {
				body["Then"]=appointmentEditSave.Then;
			}
			if(appointmentEditSave.IsPlaceFitted) {
				body["FitPlace"]=true;
				if(appointmentEditSave.IsFromChart) {
					body["FitFrom"]="Chart";
				}
			}
			if(appointmentEditSave.IsDraft) {
				body["IsDraft"]=true;
			}
			if(appointmentEditSave.IsPinned) {
				body["IsPinned"]=true;
			}
			if(appointmentEditSave.LabCaseNums.Count>0) {
				body["LabCaseNums"]=AppointmentCalls.ToArray(appointmentEditSave.LabCaseNums);
			}
			if(appointmentEditSave.Answers.Count>0) {
				body["Answers"]=AppointmentCalls.ToAnswers(appointmentEditSave.Answers);
			}
			ApiOperation apiOperation=ApiOperations.SaveAppointmentEdit;
			Func<string>? funcReadETag=null;
			if(appointmentStored!=null) {
				List<string> listColumns=jsonObjectAppointment.Select(x => x.Key)
					.Concat(new[] { nameof(Appointment.AptStatus),nameof(Appointment.AptDateTime),nameof(Appointment.Op) }).ToList();
				funcReadETag=() => AppointmentSaves.ReadETag(appointmentStored,listColumns,apiOperation,appointment);
			}
			return AppointmentSaves.SavePlaced(appointment,apiOperation,body,funcAsk,null,funcReadETag,appointment,isCreating:appointmentStored==null,eTagShown:appointmentStored?.ETagShown??"");
		}

		///<summary>Stores a new appointment as its window opens, as the program does, so that its time is taken from then on: a draft, without an entry in the Audit Trail. Cancel
		///takes it back (CancelNew), Save enters it. funcAsk: the questions of a new appointment there, the patient's prospective status. False when the API does not take it as it
		///is, for a specialty among others: the window's own Save checks those, and stores it then. Procedures are not asked for before the second save. Throws when the API cannot be used, or the user may
		///not make appointments.</summary>
		public static bool StoreDraft(Appointment appointment,Func<ApiQuestion,string?>? funcAsk) {
			AppointmentEditSave appointmentEditSave=new AppointmentEditSave(appointment,null) { IsDraft=true,IsNew=true };
			appointmentEditSave.Answers[AppointmentAnswer.Specialty]=AppointmentAnswer.Yes;//the window asks it, at its Save
			try {
				Save(appointmentEditSave,funcAsk);
				return true;
			}
			catch(ApiException ex) when((ex.Status==409 || ex.Status==422) && !ex.IsSaveInDoubt && !(ex is SetupLists.ApiConfirmDeclinedException)) {
				ApiLog.Write("MA-ROUTE-APPT: a new appointment does not hold its time while its window is open: "+ex.ToLogLine());
				return false;
			}
		}

		///<summary>Takes back a new appointment that a draft save stored.</summary>
		public static void CancelNew(long aptNum) {
			AppointmentCalls.Save<ApiEmpty>(new object(),ApiOperations.CancelNewAppointment,null,null,AppointmentCalls.Path("AptNum",aptNum));
		}

		///<summary>The Cancel of a new appointment that nothing stored: only its entry in the Audit Trail.</summary>
		public static void CancelUnsaved(long patNum,DateTime dateTimeAppt) {
			JsonObject body=new JsonObject { ["PatNum"]=patNum };
			JsonNode? jsonNode=AppointmentCalls.ToDateTime(dateTimeAppt);
			if(jsonNode!=null) {
				body["AptDateTime"]=jsonNode;//none for one of the pinboard
			}
			AppointmentCalls.Save<ApiEmpty>(new object(),ApiOperations.CancelUnsavedAppointment,body);
		}

		private static JsonObject MakeNew(Appointment appointment) {
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in ApiRowTables.Get<Appointment>().Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create))) {
				if(apiRowField.Column.Name==nameof(Appointment.NextAptNum)) {
					continue;
				}
				JsonNode? jsonNode=ApiRowValues.ToSend(ApiRowTables.Get<Appointment>(),apiRowField,appointment);
				//No status, no time and no operatory are the API's to fill in, as an insert of the program's fills them in.
				if(jsonNode!=null || !apiRowField.Column.Name.In(nameof(Appointment.Confirmed),nameof(Appointment.AptDateTime),nameof(Appointment.Op))) {
					jsonObject[apiRowField.Column.Name]=jsonNode;
				}
			}
			return jsonObject;
		}

		///<summary>What differs from the row the window loaded. Throws InvalidOperationException for a change this save cannot carry: it must not be dropped in
		///silence.</summary>
		private static JsonObject GetChanges(Appointment appointment,Appointment appointmentStored) {
			if(appointment.PatNum!=appointmentStored.PatNum || appointment.AptDateTime!=appointmentStored.AptDateTime
				|| (appointment.Op!=appointmentStored.Op && appointment.Op!=0))//to the unscheduled list it leaves its operatory
			{
				throw new InvalidOperationException("Appointment: the OpenPMS API's saveAppointmentEdit does not take a changed patient, time or operatory.");
			}
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in ApiRowTables.Get<Appointment>().Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Update)
				&& !_arrayColumnsKept.Contains(x.Column.Name)))
			{
				if(!ApiRowValues.AreEqual(apiRowField,ApiRowValues.FromField(apiRowField,appointment),ApiRowValues.FromField(apiRowField,appointmentStored))) {
					jsonObject[apiRowField.Column.Name]=ApiRowValues.ToSend(ApiRowTables.Get<Appointment>(),apiRowField,appointment);
				}
			}
			return jsonObject;
		}
	}
}

// READS-TASKS, piece B1 (docs/port-notes/READS-TASKS.md, part 6): what the answers to getTaskView, getTaskEdit and searchTasks have in common: their members one by one, a wrong or missing one refused by
// its name, and what a task is about.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	///<summary>The members of an answer's object. Each throws ApiException (invalid_answer) that names the member and never what stood in it.</summary>
	internal sealed class TaskAnswerObject {
		private readonly ApiOperation _apiOperation;
		public JsonObject Json { get; }

		public TaskAnswerObject(ApiOperation apiOperation,JsonObject jsonObject) {
			_apiOperation=apiOperation;
			Json=jsonObject;
		}

		public bool Has(string name) => Json[name]!=null;

		///<summary>For a member that the specification requires and does not allow to be null.</summary>
		public T Get<T>(string name) {
			return Json[name] is JsonValue jsonValue && jsonValue.TryGetValue(out T value) && value!=null ? value : throw MakeInvalid(name);
		}

		///<summary>Of a key that may be null: 0. The member has to be there.</summary>
		public long GetKey(string name) {
			if(!Json.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
				throw MakeInvalid(name);
			}
			return jsonNode==null ? 0 : Get<long>(name);
		}

		///<summary>MinValue for null.</summary>
		public DateTime GetDateTime(string name) => PracticeClock.FromApi(GetValue<DateTimeOffset>(name));

		public DateTime GetDate(string name) => GetValue<DateOnly>(name)?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;

		///<summary>This object itself as a row.</summary>
		public T ToRow<T>() where T:TableBase => TaskCalls.ToRow<T>(Json,_apiOperation);

		public T GetRow<T>(string name) where T:TableBase {
			return TaskCalls.ToRow<T>(Json[name] as JsonObject??throw MakeInvalid(name),_apiOperation);
		}

		public List<T> GetRows<T>(string name) where T:TableBase => TaskCalls.ToRows<T>(Json[name],_apiOperation,name);

		public List<TaskAnswerObject> GetObjects(string name) {
			if(!(Json[name] is JsonArray jsonArray) || jsonArray.Any(x => !(x is JsonObject))) {
				throw MakeInvalid(name);
			}
			return jsonArray.Select(x => new TaskAnswerObject(_apiOperation,x!.AsObject())).ToList();
		}

		public List<string> GetTexts(string name) {
			if(!(Json[name] is JsonArray jsonArray)) {
				throw MakeInvalid(name);
			}
			return jsonArray.Select(x => x is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) && text!=null ? text : throw MakeInvalid(name)).ToList();
		}

		///<summary>Null for null, or for a member that is not there when it is not required.</summary>
		public T? GetPart<T>(string name,bool isRequired=true) where T:class {
			JsonNode? jsonNode=GetNode(name,isRequired);
			return jsonNode==null ? null : Deserialize<T>(name,jsonNode);
		}

		private T? GetValue<T>(string name) where T:struct {
			JsonNode? jsonNode=GetNode(name,isRequired:true);
			return jsonNode==null ? (T?)null : Deserialize<T>(name,jsonNode);
		}

		private JsonNode? GetNode(string name,bool isRequired) {
			return Json.TryGetPropertyValue(name,out JsonNode? jsonNode) || !isRequired ? jsonNode : throw MakeInvalid(name);
		}

		private T Deserialize<T>(string name,JsonNode jsonNode) {
			try {
				return jsonNode.Deserialize<T>(ApiJson.Options)??throw MakeInvalid(name);
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw MakeInvalid(name);//the reason could quote the value
			}
		}

		public ApiException MakeInvalid(string name) => ApiRowValues.MakeInvalidAnswer(_apiOperation.OperationId,name);
	}

	///<summary>What a task is about. Immutable.</summary>
	public sealed class TaskAboutInfo {
		public bool IsGone { get; }
		///<summary>The patient, or the appointment's; 0 when gone.</summary>
		public long PatNum { get; }
		///<summary>"" when the patient is gone.</summary>
		public string PatientName { get; }
		///<summary>The words for the appointment (TaskAboutText.GetAppointment); "" when it is gone or the task is about a patient.</summary>
		public string AppointmentText { get; }
		///<summary>For an appointment without a time, or none: MinValue.</summary>
		public DateTime AptDateTime { get; }

		private TaskAboutInfo(bool isGone,long patNum,string patientName,string appointmentText,DateTime aptDateTime) {
			IsGone=isGone;
			PatNum=patNum;
			PatientName=patientName;
			AppointmentText=appointmentText;
			AptDateTime=aptDateTime;
		}

		///<summary>Null for a task about nothing.</summary>
		public static TaskAboutInfo? From(TaskAbout? taskAbout) {
			if(taskAbout==null) {
				return null;
			}
			string patientName=taskAbout.PatNum==null ? "" : Patients.GetNameLF(taskAbout.LName??"",taskAbout.FName??"",taskAbout.Preferred??"",taskAbout.MiddleI??"");
			TaskAboutAppointment? taskAboutAppointment=taskAbout.Appointment;
			if(taskAboutAppointment==null) {
				return new TaskAboutInfo(taskAbout.IsGone,taskAbout.PatNum??0,patientName,"",DateTime.MinValue);
			}
			DateTime dateTimeAppt=PracticeClock.FromApi(taskAboutAppointment.AptDateTime);
			//A status that this program does not know is a scheduled one here: only the unscheduled list has other words.
			ApptStatus apptStatus=taskAboutAppointment.AptStatus==nameof(ApptStatus.UnschedList) ? ApptStatus.UnschedList : ApptStatus.Scheduled;
			return new TaskAboutInfo(taskAbout.IsGone,taskAbout.PatNum??0,patientName,
				TaskAboutText.GetAppointment(patientName,dateTimeAppt,apptStatus,taskAboutAppointment.ProcDescript,taskAboutAppointment.Note),dateTimeAppt);
		}
	}
}

// READS-APPT (docs/port-notes/READS-APPT.md, part 7 d): every appointment of a patient with what Other Appointments shows of the patient and the family, in one answer of the OpenPMS API. The
// grid of appointments on the dashboard shows the same.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbRecall=OpenPmsDentalBusiness.Recall;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>getPatientAppointments' answer, in the objects that the window and the grid work with. Those of a patient, an appointment and a procedure have the columns alone that the answer has.</summary>
	public sealed class AppointmentsOfPatient {
		///<summary>PatNum, the names, PatStatus, ApptModNote, PlannedIsDone, AskToArriveEarly, PriProv, SecProv, ClinicNum and DateFirstVisit.</summary>
		public Patient Patient { get; }
		///<summary>The guarantor first, without those who were merged into another: PatNum, the names, Position, Gender and Age. The first one has the family's FamFinUrgNote.</summary>
		public List<Patient> ListFamily { get; }=new List<Patient>();
		///<summary>Of each of them the recall for prophylaxis or perio, for those who have one.</summary>
		public List<DbRecall> ListRecalls { get; }=new List<DbRecall>();
		///<summary>By time.</summary>
		public List<ApptOther> ListApptOthers { get; }=new List<ApptOther>();
		///<summary>Those of the unscheduled list, also the ones that never had a date, which the window does not list: first these, then by time.</summary>
		public List<Appointment> ListUnscheduled { get; }=new List<Appointment>();
		///<summary>The planned ones among them.</summary>
		public List<Appointment> ListPlanned { get; }=new List<Appointment>();
		///<summary>The procedures of the planned ones: ProcNum, ProcStatus, PlannedAptNum.</summary>
		public List<Procedure> ListProceduresPlanned { get; }=new List<Procedure>();
		///<summary>Only when it was asked for.</summary>
		public List<long> ListAptNumsWithOpenTask { get; }=new List<long>();
		public bool HasCompletedProcedures { get; }
		public bool IsScheduleRestricted { get; }
		///<summary>Whom the patient was merged into: PatNum, the names, PatStatus.</summary>
		public List<Patient> ListMergedInto { get; }

		internal AppointmentsOfPatient(JsonObject jsonObject,string operationId) {
			Reader reader=new Reader(operationId);
			JsonObject jsonObjectPatient=reader.Object(jsonObject,"Patient");
			Patient=reader.ToPatient(jsonObjectPatient);
			Patient.PatStatus=reader.ToEnum<PatientStatus>(jsonObjectPatient,"PatStatus");
			Patient.ApptModNote=Reader.Text(jsonObjectPatient,"ApptModNote");
			Patient.PlannedIsDone=reader.Bool(jsonObjectPatient,"PlannedIsDone");
			Patient.AskToArriveEarly=checked((int)Reader.Num(jsonObjectPatient,"AskToArriveEarly"));
			Patient.PriProv=Reader.Num(jsonObjectPatient,"PriProv");
			Patient.SecProv=Reader.Num(jsonObjectPatient,"SecProv");
			Patient.ClinicNum=Reader.Num(jsonObjectPatient,"ClinicNum");
			Patient.DateFirstVisit=reader.Date(jsonObjectPatient,"DateFirstVisit");
			HasCompletedProcedures=reader.Bool(jsonObjectPatient,"HasCompletedProcedures");
			IsScheduleRestricted=reader.Bool(jsonObjectPatient,"IsScheduleRestricted");
			ListMergedInto=reader.List(jsonObjectPatient,"MergedInto").Select(x => {
				Patient patient=reader.ToPatient(x);
				patient.PatStatus=reader.ToEnum<PatientStatus>(x,"PatStatus");
				return patient;
			}).ToList();
			foreach(JsonObject jsonObjectMember in reader.List(jsonObject,"Family")) {
				Patient patient=reader.ToPatient(jsonObjectMember);
				patient.Position=reader.ToEnum<PatientPosition>(jsonObjectMember,"Position");
				patient.Gender=reader.ToEnum<PatientGender>(jsonObjectMember,"Gender");
				patient.AgeTold=checked((int)Reader.Num(jsonObjectMember,"AgeYears"));//the birth date is not in the answer
				ListFamily.Add(patient);
				if(jsonObjectMember["Recall"] is JsonObject jsonObjectRecall) {
					ListRecalls.Add(new DbRecall { RecallNum=Reader.Num(jsonObjectRecall,"RecallNum"),PatNum=patient.PatNum,DateDue=reader.Date(jsonObjectRecall,"DateDue"),
						DateScheduled=reader.Date(jsonObjectRecall,"DateScheduled"),IsDisabled=reader.Bool(jsonObjectRecall,"IsDisabled") });
				}
			}
			if(ListFamily.Count>0) {
				ListFamily[0].FamFinUrgNote=Reader.Text(jsonObject,"FamFinUrgNote");
			}
			if(jsonObject["Undated"]!=null) {//required with the tenth client, and then without this question
				ListUnscheduled.AddRange(reader.List(jsonObject,"Undated").Select(x => ToAppointment(reader,Patient.PatNum,x)));
			}
			foreach(JsonObject jsonObjectAppointment in reader.List(jsonObject,"Items")) {
				Appointment appointment=ToAppointment(reader,Patient.PatNum,jsonObjectAppointment);
				ApptOther apptOther=new ApptOther(appointment);
				ListApptOthers.Add(apptOther);
				if(apptOther.AptStatus==ApptStatus.UnschedList) {
					ListUnscheduled.Add(appointment);
				}
				if(jsonObjectAppointment["HasOpenTask"]!=null && reader.Bool(jsonObjectAppointment,"HasOpenTask")) {
					ListAptNumsWithOpenTask.Add(apptOther.AptNum);
				}
				if(apptOther.AptStatus!=ApptStatus.Planned) {
					continue;
				}
				ListPlanned.Add(appointment);
				if(jsonObjectAppointment["Procedures"]==null) {
					continue;
				}
				ListProceduresPlanned.AddRange(reader.List(jsonObjectAppointment,"Procedures").Select(x => new Procedure { ProcNum=Reader.Num(x,"ProcNum"),ProcStatus=reader.ToEnum<ProcStat>(x,"ProcStatus"),
					PlannedAptNum=apptOther.AptNum }));
			}
		}

		///<summary>The same rows as Items of getPatientAppointments, in another answer (the patient dashboard's).</summary>
		public static List<Appointment> ReadItems(long patNum,JsonArray jsonArray,string operationId) {
			Reader reader=new Reader(operationId);
			return jsonArray.Select(x => ToAppointment(reader,patNum,x as JsonObject??throw ApiRowValues.MakeInvalidAnswer(operationId,"Items"))).ToList();
		}

		///<summary>The columns that the answer has.</summary>
		private static Appointment ToAppointment(Reader reader,long patNum,JsonObject jsonObjectAppointment) {
			return new Appointment {
				AptNum=reader.Key(jsonObjectAppointment,"AptNum"),
				PatNum=patNum,
				AptStatus=reader.ToEnum<ApptStatus>(jsonObjectAppointment,"AptStatus"),
				NextAptNum=Reader.Num(jsonObjectAppointment,"NextAptNum"),
				ProvNum=Reader.Num(jsonObjectAppointment,"ProvNum"),
				ProvHyg=Reader.Num(jsonObjectAppointment,"ProvHyg"),
				IsHygiene=reader.Bool(jsonObjectAppointment,"IsHygiene"),
				ClinicNum=Reader.Num(jsonObjectAppointment,"ClinicNum"),
				AptDateTime=reader.Time(jsonObjectAppointment,"AptDateTime"),
				Pattern=Reader.Text(jsonObjectAppointment,"Pattern"),
				ProcDescript=Reader.Text(jsonObjectAppointment,"ProcDescript"),
				Note=Reader.Text(jsonObjectAppointment,"Note"),
				Op=Reader.Num(jsonObjectAppointment,"Op"),
				ItemOrderPlanned=checked((int)Reader.Num(jsonObjectAppointment,"ItemOrderPlanned")),
				UnschedStatus=Reader.Num(jsonObjectAppointment,"UnschedStatus"),
			};
		}

		///<summary>Nobody's.</summary>
		private AppointmentsOfPatient() {
			Patient=new Patient();
			ListMergedInto=new List<Patient>();
		}

		public static AppointmentsOfPatient MakeEmpty() {
			return new AppointmentsOfPatient();
		}

		///<summary>For a list that is asked for in the background.</summary>
		public static ApiListQuestion Ask(long patNum) {
			return new ApiListQuestion(_apiOperation,new (string,string?)[0],path:("PatNum",patNum));
		}

		public static AppointmentsOfPatient FromAnswer(JsonObject jsonObject) {
			return new AppointmentsOfPatient(jsonObject,_apiOperation.OperationId);
		}

		///<summary>As Appointments.HasOutstandingAppts: broken, unscheduled, scheduled after today, or planned and not made into an appointment yet.</summary>
		public bool HasOutstanding(DateTime dateToday,bool isWithoutPlanned=false) {
			return ListUnscheduled.Count>0 || ListApptOthers.Exists(x => x.AptStatus==ApptStatus.Broken || (x.AptStatus==ApptStatus.Scheduled && x.AptDateTime>dateToday.Date)
				|| (!isWithoutPlanned && x.AptStatus==ApptStatus.Planned && !ListApptOthers.Exists(y => y.NextAptNum==x.AptNum)));
		}

		private static readonly ApiOperation _apiOperation=ApiOperations.GetPatientAppointments;

		///<summary>Null when there is no such patient. isWithOpenTasks: also which of them have a task that is not done.</summary>
		public static AppointmentsOfPatient? Read(long patNum,bool isWithOpenTasks=false) {
			ApiCall apiCall=new ApiCall(_apiOperation) { PathValues=AppointmentCalls.Path("PatNum",patNum) };
			if(isWithOpenTasks) {
				apiCall.Query=new[] { new KeyValuePair<string,string>("WithOpenTasks","true") };
			}
			try {
				return new AppointmentsOfPatient(AppointmentCalls.Send<JsonObject>(apiCall).Value!,_apiOperation.OperationId);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>The members of the answer; one that is not as the specification has it is refused.</summary>
		private sealed class Reader {
			private readonly string _operationId;

			public Reader(string operationId) {
				_operationId=operationId;
			}

			private ApiException Invalid(string name) {
				return ApiRowValues.MakeInvalidAnswer(_operationId,name);
			}

			public static string Text(JsonObject jsonObject,string name) {
				return jsonObject[name]?.GetValue<string>()??"";
			}

			public static long Num(JsonObject jsonObject,string name) {
				return SetupListsApi.GetLong(jsonObject[name]);
			}

			public long Key(JsonObject jsonObject,string name) {
				long num=Num(jsonObject,name);
				return num>0 ? num : throw Invalid(name);
			}

			public bool Bool(JsonObject jsonObject,string name) {
				JsonValueKind? jsonValueKind=jsonObject[name]?.GetValueKind();
				return jsonValueKind==JsonValueKind.True || jsonValueKind==JsonValueKind.False ? jsonValueKind==JsonValueKind.True : throw Invalid(name);
			}

			public T ToEnum<T>(JsonObject jsonObject,string name) where T:struct,Enum {
				return SetupListCalls.ToEnum<T>(jsonObject[name]?.GetValue<string>(),_operationId,name);
			}

			public DateTime Date(JsonObject jsonObject,string name) {
				string text=Text(jsonObject,name);
				if(text=="") {
					return DateTime.MinValue;
				}
				return DateTime.TryParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime date) ? date : throw Invalid(name);
			}

			public DateTime Time(JsonObject jsonObject,string name) {
				if(jsonObject[name]==null) {
					return DateTime.MinValue;
				}
				return jsonObject[name] is JsonValue jsonValue && jsonValue.TryGetValue(out DateTimeOffset dateTimeOffset) ? PracticeClock.FromApi(dateTimeOffset) : throw Invalid(name);
			}

			public JsonObject Object(JsonObject jsonObject,string name) {
				return jsonObject[name] as JsonObject??throw Invalid(name);
			}

			public List<JsonObject> List(JsonObject jsonObject,string name) {
				return jsonObject[name] is JsonArray jsonArray ? jsonArray.Select(x => x as JsonObject??throw Invalid(name)).ToList() : throw Invalid(name);
			}

			public Patient ToPatient(JsonObject jsonObject) {
				return new Patient { PatNum=Key(jsonObject,"PatNum"),LName=Text(jsonObject,"LName"),FName=Text(jsonObject,"FName"),MiddleI=Text(jsonObject,"MiddleI"),Preferred=Text(jsonObject,"Preferred"),
					ApptModNote="",FamFinUrgNote="" };
			}
		}
	}
}

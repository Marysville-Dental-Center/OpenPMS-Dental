// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.2 to 4.9): the saves of appointments outside Edit Appointment, each one request: a move, a drop from the
// pinboard, a planned one scheduled, a recall's, broken, unscheduled, deleted, confirmed, resized. The API makes every check and asks every question before its
// first write, and writes what goes with it: the procedures, the patient's status and first visit, the history, the log, the signals, the recalls. The HL7
// message, the automations and what this computer shows stay the caller's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>Where an appointment is deleted, which says its permission and its line in the Audit Trail.</summary>
	public enum AppointmentDeletePlace {
		Schedule,
		Edit,
		UnscheduledList,
		///<summary>The Chart's planned appointments.</summary>
		Chart,
		///<summary>Left on the pinboard when the program closes, one of the unscheduled list that never had a date.</summary>
		Pinboard,
		///<summary>The pinboard's Clear button: one without a date, a patient note too; a planned one, or one that has a date by now, is left alone.</summary>
		PinboardClear,
		PatientDeceased,
	}

	///<summary>Where a confirmation status is set, for the words of the Audit Trail (the specification's ConfirmationSource).</summary>
	public enum AppointmentConfirmPlace {
		Schedule,
		ScheduleMessage,
		ConfirmationList,
		ConfirmationListMessage,
	}

	///<summary>Where an appointment is made ASAP or normal.</summary>
	public enum AppointmentPriorityPlace {
		Schedule,
		AsapList,
		Automation,
	}

	///<summary>What an operation did with an appointment (AppointmentPlaced).</summary>
	public sealed class AppointmentPlacedResult {
		public const string PlacementKept="Kept";
		public const string PlacementShortened="Shortened";
		public const string PlacementUnscheduled="Unscheduled";
		public const string PlacementDeleted="Deleted";
		public const string ReasonBlockout="Blockout";
		public const string ReasonStartTaken="StartTaken";
		public const string ReasonTooLong="TooLong";
		///<summary>As stored; null when it was deleted instead.</summary>
		public Appointment? Appointment { get; internal set; }
		public string Placement { get; internal set; }=PlacementKept;
		///<summary>Why fitting it into its place changed it: ReasonBlockout, ReasonStartTaken or ReasonTooLong; "" when it did not.</summary>
		public string PlacementReason { get; internal set; }="";
		public List<long> DeletedAptNums { get; internal set; }=new List<long>();
		public List<long> ProcNumsCompleted { get; internal set; }=new List<long>();
		public List<long> ProcNumsScheduled { get; internal set; }=new List<long>();
		///<summary>Procedures of a planned appointment left on the other appointment that has them.</summary>
		public List<long> ProcNumsElsewhere { get; internal set; }=new List<long>();
		///<summary>What was left undone and why, for the user.</summary>
		public List<string> Warnings { get; internal set; }=new List<string>();
	}

	///<summary>What deleteAppointments did.</summary>
	public sealed class AppointmentsDeleted {
		public List<long> AptNums { get; }=new List<long>();
		///<summary>The procedures charted for those that were broken first.</summary>
		public List<long> ProcNumsCompleted { get; }=new List<long>();
	}

	public static class AppointmentSaves {
		///<summary>The most appointments one request takes.</summary>
		private const int APPOINTMENTS_MAX=1000;
		private const string CODE_BROKEN_TYPE_REQUIRED="broken_type_required";
		///<summary>Tests only: instead of reading the settings again.</summary>
		public static Action? ActionReadSettingsOverride { get; set; }
		public const string TextMovedElsewhere="This appointment was moved or changed on another computer, so nothing was done. The schedule now shows where it is.";
		private static readonly FieldInfo[] _arrayFields=ApiRowTable.GetDbFields(typeof(Appointment)).Where(x => x.Name!=nameof(Appointment.SecurityHash)).ToArray();
		///<summary>Where an appointment is, and who sees the patient there: what a move, a resize or a break goes by.</summary>
		internal static readonly string[] ColumnsOfPlace=new[] { nameof(Appointment.AptStatus),nameof(Appointment.AptDateTime),nameof(Appointment.Op),
			nameof(Appointment.ProvNum),nameof(Appointment.ProvHyg),nameof(Appointment.Pattern) };
		private static readonly Dictionary<string,string> _dictColumnWords=new Dictionary<string,string>(StringComparer.Ordinal) {
			[nameof(Appointment.AptStatus)]="status",[nameof(Appointment.AptDateTime)]="date and time",[nameof(Appointment.Op)]="operatory",
			[nameof(Appointment.ProvNum)]="provider",[nameof(Appointment.ProvHyg)]="hygienist",[nameof(Appointment.Pattern)]="length",
			[nameof(Appointment.Confirmed)]="confirmation",[nameof(Appointment.ClinicNum)]="clinic",[nameof(Appointment.AppointmentTypeNum)]="type",
			[nameof(Appointment.DateTimeArrived)]="time arrived",[nameof(Appointment.DateTimeSeated)]="time seated",
			[nameof(Appointment.DateTimeDismissed)]="time dismissed",[nameof(Appointment.DateTimeAskedToArrive)]="time asked to arrive",
			[nameof(Appointment.ProvBarText)]="bar text",[nameof(Appointment.PatternSecondary)]="secondary time",[nameof(Appointment.UnschedStatus)]="unscheduled status",
			[nameof(Appointment.ColorOverride)]="color",[nameof(Appointment.IsMirrored)]="mirror",[nameof(Appointment.IsNewPatient)]="new patient",
			[nameof(Appointment.IsHygiene)]="hygiene",[nameof(Appointment.TimeLocked)]="time locked",
		};

		#region Someone else's change
		///<summary>Whether the appointment is where a screen drew it: its row there says the same time, operatory and status. When not, someone moved it since,
		///and what the user did with it was meant for another place.</summary>
		public static bool IsWhereShown(Appointment appointment,DataRow? dataRowShown,bool isStatusCompared=true) {
			if(dataRowShown==null) {
				return true;//nothing to compare with
			}
			return PIn.DateT(dataRowShown["AptDateTime"].ToString())==appointment.AptDateTime && PIn.Long(dataRowShown["Op"].ToString())==appointment.Op
				&& (!isStatusCompared || PIn.Int(dataRowShown["AptStatus"].ToString())==(int)appointment.AptStatus);
		}

		///<summary>The appointment's ETag. Throws ApiPreconditionFailedException when one of the columns is no longer what the program loaded, nor what it is to
		///be: someone else changed it, and nothing is sent. procDescriptRead: the description of its procedures as the program last read it, when the save says which procedures it is to have; null: not looked
		///at. Another one means that somebody changed them since.</summary>
		internal static string ReadETag(Appointment appointmentLoaded,IEnumerable<string> enumerableColumns,ApiOperation apiOperationSave,Appointment? appointmentWanted=null,string? procDescriptRead=null) {
			ApiResponse<JsonObject> apiResponse=AppointmentCalls.Read(ApiRowTables.Get<Appointment>().Get!,AppointmentCalls.Path("AptNum",appointmentLoaded.AptNum));
			HashSet<string> hashSetColumns=new HashSet<string>(enumerableColumns,StringComparer.Ordinal);
			List<string> listElsewhere=new List<string>();
			foreach(ApiRowField apiRowField in ApiRowTables.Get<Appointment>().Fields.Where(x => hashSetColumns.Contains(x.Column.Name))) {
				object? valueStored=ApiRowValues.FromAnswer(apiRowField,apiResponse.Value!,ApiRowTables.Get<Appointment>().Get!.OperationId);
				if(ApiRowValues.AreEqual(apiRowField,valueStored,ApiRowValues.FromField(apiRowField,appointmentLoaded))
					|| (appointmentWanted!=null && ApiRowValues.AreEqual(apiRowField,valueStored,ApiRowValues.FromField(apiRowField,appointmentWanted))))
				{
					continue;
				}
				listElsewhere.Add(_dictColumnWords.TryGetValue(apiRowField.Column.Name,out string? words) ? words : apiRowField.Column.Name.ToLowerInvariant());
			}
			if(procDescriptRead!=null) {
				ApiRowField apiRowFieldProcs=ApiRowTables.Get<Appointment>().Fields.Single(x => x.Column.Name==nameof(Appointment.ProcDescript));
				if(!ApiRowValues.AreEqual(apiRowFieldProcs,ApiRowValues.FromAnswer(apiRowFieldProcs,apiResponse.Value!,ApiRowTables.Get<Appointment>().Get!.OperationId),
					ApiRowValues.FromField(apiRowFieldProcs,new Appointment { ProcDescript=procDescriptRead })))
				{
					listElsewhere.Add("procedures");
				}
			}
			if(listElsewhere.Count==0) {
				return apiResponse.ETag;
			}
			ApiPreconditionFailedException apiPreconditionFailedException=ApiPreconditionFailedException.WithMessage(apiOperationSave.OperationId,"changed_elsewhere","",
				"This appointment was changed on another computer ("+string.Join(", ",listElsewhere)+"), so it was not changed here. Look at it again first.");
			ApiLog.Write(apiPreconditionFailedException.ToLogLine());
			throw apiPreconditionFailedException;
		}
		#endregion Someone else's change

		#region A place on the schedule
		///<summary>Moves the appointment to where appointment says, from where appointmentOld says; appointment then has the columns as stored. The providers, the length
		///and the time asked to arrive are sent as the program worked them out and the user chose. appointmentBroken: how it is broken first, when the practice wants
		///that. saved: what the request is kept with after a lost answer (the pinboard's row); null for the appointment.</summary>
		public static AppointmentPlacedResult Move(Appointment appointment,Appointment appointmentOld,bool isFromPinboard,AppointmentBroken? appointmentBroken,
			Func<ApiQuestion,string?>? funcAsk,object? saved=null)
		{
			JsonObject body=MakePlaceBody(appointment,appointmentOld);
			body["Source"]=isFromPinboard ? "Pinboard" : "Schedule";
			if(appointmentBroken!=null) {
				body["Broken"]=AppointmentCalls.ToBody(appointmentBroken);
			}
			ApiOperation apiOperation=ApiOperations.MoveAppointment;
			return SavePlaced(saved??appointment,apiOperation,body,funcAsk,AppointmentCalls.Path("AptNum",appointment.AptNum),
				() => ReadETag(appointmentOld,ColumnsOfPlace.Append(nameof(Appointment.Confirmed)),apiOperation),appointment,eTagShown:appointmentOld.ETagShown);
		}

		///<summary>Puts an appointment of the Unscheduled List where the schedule was double clicked, whatever is there: it is made shorter to fit, or goes back to the list when its
		///start is taken or on a blockout it may not sit on (PlacementReason).</summary>
		public static AppointmentPlacedResult Place(Appointment appointment,Appointment appointmentOld,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=MakePlaceBody(appointment,appointmentOld);
			body["FitPlace"]=true;
			ApiOperation apiOperation=ApiOperations.MoveAppointment;
			return SavePlaced(appointment,apiOperation,body,funcAsk,AppointmentCalls.Path("AptNum",appointment.AptNum),
				() => ReadETag(appointmentOld,ColumnsOfPlace.Append(nameof(Appointment.Confirmed)),apiOperation),appointment);
		}

		///<summary>Schedules the planned appointment: a copy of it at the place appointment says, with its custom fields, its lab cases and those of its procedures that
		///are on no other appointment. appointment, which was the planned one with its new place, becomes the new one.</summary>
		public static AppointmentPlacedResult SchedulePlanned(Appointment appointment,Appointment appointmentPlanned,Func<ApiQuestion,string?>? funcAsk,object saved) {
			return SavePlaced(saved,ApiOperations.SchedulePlannedAppointment,MakePlaceBody(appointment,appointmentPlanned),funcAsk,
				AppointmentCalls.Path("AptNum",appointmentPlanned.AptNum),null,appointment,isCreating:true);
		}

		private static JsonObject MakePlaceBody(Appointment appointment,Appointment appointmentOld) {
			JsonObject body=new JsonObject { ["AptDateTime"]=AppointmentCalls.ToDateTime(appointment.AptDateTime),["Op"]=appointment.Op };
			if(appointment.ProvNum!=appointmentOld.ProvNum) {
				body["ProvNum"]=appointment.ProvNum;
			}
			if(appointment.ProvHyg!=appointmentOld.ProvHyg) {
				body["ProvHyg"]=appointment.ProvHyg;//0 takes the hygienist off; null would leave them
			}
			if(appointment.Pattern!=appointmentOld.Pattern) {
				body["Pattern"]=appointment.Pattern;
			}
			if(!appointment.AptStatus.In(ApptStatus.PtNote,ApptStatus.PtNoteCompleted)) {
				body["DateTimeAskedToArrive"]=AppointmentCalls.ToDateTime(appointment.DateTimeAskedToArrive);
			}
			return body;
		}

		///<summary>A recall's appointment, with the recall's length and procedures: on the unscheduled list (for the pinboard), or at a place, where it is fitted as Place does. recallNum: 0 for the
		///prophy or perio recall that is due.</summary>
		public static AppointmentPlacedResult CreateRecall(long patNum,long recallNum,DateTime dateTimeAppt=default(DateTime),long opNum=0,
			Func<ApiQuestion,string?>? funcAsk=null)
		{
			JsonObject body=new JsonObject { ["PatNum"]=patNum };
			if(recallNum>0) {
				body["RecallNum"]=recallNum;
			}
			if(dateTimeAppt.Year>1880) {
				body["AptDateTime"]=AppointmentCalls.ToDateTime(dateTimeAppt);
				body["Op"]=opNum;
				body["FitPlace"]=true;
			}
			return SavePlaced(new object(),ApiOperations.CreateRecallAppointment,body,funcAsk,null,null,null,isCreating:true);
		}

		///<summary>The recalls' appointments of a whole family, on the unscheduled list. saved: what the window holds for it, so that the same save after a lost answer is known.</summary>
		public static FamilyRecallAppointments CreateFamilyRecalls(long patNum,object saved) {
			return AppointmentCalls.Save<FamilyRecallAppointments>(saved,ApiOperations.CreateFamilyRecallAppointments,new JsonObject { ["PatNum"]=patNum },isCreating:true).Value!;
		}
		#endregion A place on the schedule

		#region Off the schedule
		///<summary>For a break without the window of the broken procedure: nothing is charted, and nobody is charged, that the user was not shown. Without it the API goes by the practice's setting, which can
		///have been changed on another computer and not be known here yet.</summary>
		internal static AppointmentBroken MakeUncharted() {
			return new AppointmentBroken { IsProcedureCharted=false };
		}

		///<summary>Breaks the appointment. then: "Stay", "Unscheduled" or "Pinboard". appointmentBroken: null when the practice charts no broken appointments and the user was asked nothing more.</summary>
		public static AppointmentPlacedResult Break(Appointment appointment,AppointmentBroken? appointmentBroken,string then,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=new JsonObject { ["Then"]=then,["Broken"]=AppointmentCalls.ToBody(appointmentBroken??MakeUncharted()) };
			ApiOperation apiOperation=ApiOperations.BreakAppointment;
			return SavePlaced(appointment,apiOperation,body,funcAsk,AppointmentCalls.Path("AptNum",appointment.AptNum),
				() => ReadETag(appointment,ColumnsOfPlace,apiOperation),appointment,eTagShown:appointment.ETagShown);
		}

		///<summary>Sends the appointment to the Unscheduled List. The API may delete it instead, when it is a recall's and the user says so.</summary>
		public static AppointmentPlacedResult Unschedule(Appointment appointment,AppointmentBroken? appointmentBroken,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=new JsonObject();
			if(appointmentBroken!=null) {
				body["Broken"]=AppointmentCalls.ToBody(appointmentBroken);
			}
			ApiOperation apiOperation=ApiOperations.UnscheduleAppointment;
			return SavePlaced(appointment,apiOperation,body,funcAsk,AppointmentCalls.Path("AptNum",appointment.AptNum),
				() => ReadETag(appointment,ColumnsOfPlace,apiOperation),appointment,eTagShown:appointment.ETagShown);
		}

		///<summary>Deletes appointments: their procedures and lab cases are detached. All are checked before the first goes. One already gone is passed over.</summary>
		public static AppointmentsDeleted Delete(IReadOnlyCollection<long> listAptNums,AppointmentDeletePlace appointmentDeletePlace,bool isNoteKept=false,
			AppointmentBroken? appointmentBroken=null)
		{
			AppointmentsDeleted appointmentsDeleted=new AppointmentsDeleted();
			foreach(long[] arrayAptNums in listAptNums.Where(x => x>0).Distinct().Chunk(APPOINTMENTS_MAX)) {
				JsonObject body=new JsonObject { ["AptNums"]=AppointmentCalls.ToArray(arrayAptNums),["Source"]=appointmentDeletePlace.ToString() };
				if(isNoteKept) {
					body["SaveNotesInCommlog"]=true;
				}
				if(appointmentBroken!=null) {
					body["Broken"]=AppointmentCalls.ToBody(appointmentBroken);
				}
				ApiOperation apiOperation=ApiOperations.DeleteAppointments;
				JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(new object(),apiOperation,body).Value!;
				appointmentsDeleted.AptNums.AddRange(AppointmentCalls.GetNums(jsonObject,"AptNums",apiOperation.OperationId));
				appointmentsDeleted.ProcNumsCompleted.AddRange(AppointmentCalls.GetNums(jsonObject,"ProcNumsCompleted",apiOperation.OperationId));
			}
			AfterCompleted(appointmentsDeleted.ProcNumsCompleted);
			return appointmentsDeleted;
		}
		#endregion Off the schedule

		#region Small saves
		///<summary>Sets the confirmation status, with the time and the group note that go with it. appointment then has the columns as stored.</summary>
		public static void Confirm(Appointment appointment,long defNumConfirmed,AppointmentConfirmPlace appointmentConfirmPlace) {
			ApiOperation apiOperation=ApiOperations.ConfirmAppointment;
			JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(appointment,apiOperation,
				new JsonObject { ["Confirmed"]=defNumConfirmed,["Source"]=appointmentConfirmPlace.ToString() },null,AppointmentCalls.Path("AptNum",appointment.AptNum)).Value!;
			TakeStored(appointment,jsonObject,apiOperation.OperationId);
		}

		///<summary>The same status for several appointments. Those deleted since are passed over, and returned.</summary>
		public static List<long> ConfirmMany(IReadOnlyCollection<long> listAptNums,long defNumConfirmed,AppointmentConfirmPlace appointmentConfirmPlace) {
			List<long> listGone=new List<long>();
			foreach(long[] arrayAptNums in listAptNums.Where(x => x>0).Distinct().Chunk(APPOINTMENTS_MAX)) {
				ApiOperation apiOperation=ApiOperations.ConfirmAppointments;
				JsonObject body=new JsonObject { ["AptNums"]=AppointmentCalls.ToArray(arrayAptNums),["Confirmed"]=defNumConfirmed,["Source"]=appointmentConfirmPlace.ToString() };
				listGone.AddRange(AppointmentCalls.GetNums(AppointmentCalls.Save<JsonObject>(new object(),apiOperation,body).Value!,"AptNumsGone",apiOperation.OperationId));
			}
			return listGone;
		}

		///<summary>Another length. appointment then has the pattern that was saved, which is shorter when it would have met another appointment or a blockout.</summary>
		public static void Resize(Appointment appointment,string pattern) {
			ApiOperation apiOperation=ApiOperations.ResizeAppointment;
			JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(appointment,apiOperation,new JsonObject { ["Pattern"]=pattern },null,
				AppointmentCalls.Path("AptNum",appointment.AptNum),() => ReadETag(appointment,ColumnsOfPlace,apiOperation),eTagShown:appointment.ETagShown).Value!;
			TakeStored(appointment,jsonObject,apiOperation.OperationId);
		}

		///<summary>The pinboard's Change Provider: the hygienist of a hygiene appointment, else its provider, with the length for them.</summary>
		public static void ChangeProvider(Appointment appointment,Appointment appointmentOld,Func<ApiQuestion,string?>? funcAsk) {
			ApiOperation apiOperation=ApiOperations.ChangeAppointmentProvider;
			JsonObject body=new JsonObject { ["ProvNum"]=appointment.IsHygiene ? appointment.ProvHyg : appointment.ProvNum };
			if(appointment.Pattern!=appointmentOld.Pattern) {
				body["Pattern"]=appointment.Pattern;
			}
			JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(appointment,apiOperation,body,funcAsk,AppointmentCalls.Path("AptNum",appointment.AptNum),
				() => ReadETag(appointmentOld,ColumnsOfPlace,apiOperation),eTagShown:appointmentOld.ETagShown).Value!;
			TakeStored(appointment,jsonObject,apiOperation.OperationId);
		}

		///<summary>automationNum: the automation that does it, 0 for a person. For what an automation does to the appointment its user just made no permission is asked.</summary>
		public static void SetPriority(IReadOnlyCollection<long> listAptNums,ApptPriority apptPriority,AppointmentPriorityPlace appointmentPriorityPlace,long automationNum=0) {
			foreach(long[] arrayAptNums in listAptNums.Where(x => x>0).Distinct().Chunk(APPOINTMENTS_MAX)) {
				JsonObject body=new JsonObject { ["AptNums"]=AppointmentCalls.ToArray(arrayAptNums),["Priority"]=apptPriority.ToString(),["Source"]=appointmentPriorityPlace.ToString() };
				if(automationNum>0) {
					body["AutomationNum"]=automationNum;
				}
				AppointmentCalls.Save<JsonObject>(new object(),ApiOperations.SetAppointmentsPriority,body);
			}
		}

		///<summary>An automation's appointment type: its color, its length, and those of its procedures the appointment does not have.</summary>
		public static void SetType(Appointment appointment,long appointmentTypeNum,long automationNum) {
			ApiOperation apiOperation=ApiOperations.SetAppointmentType;
			JsonObject body=new JsonObject { ["AppointmentTypeNum"]=appointmentTypeNum,["AutomationNum"]=automationNum };
			JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(appointment,apiOperation,body,null,AppointmentCalls.Path("AptNum",appointment.AptNum)).Value!;
			TakeStored(appointment,jsonObject,apiOperation.OperationId);
		}

		///<summary>What the appointment has in this custom field now, "" for nothing. By the read of Edit Appointment, which needs no other right than that window and leaves no clinic out; of what may be left out it
		///asks for the least. Of two values of one field the first one, as the window shows it.</summary>
		public static string ReadField(long aptNum,string fieldName) {
			JsonObject jsonObject=AppointmentCalls.Send<JsonObject>(new ApiCall(ApiOperations.GetAppointmentEdit) { PathValues=AppointmentCalls.Path("AptNum",aptNum),
				Query=new[] { KeyValuePair.Create("Parts","Prepaid") } }).Value!;
			JsonArray jsonArray=jsonObject[nameof(AppointmentEditWindow.ApptFields)] as JsonArray
				??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAppointmentEdit.OperationId,nameof(AppointmentEditWindow.ApptFields));
			return (string?)jsonArray.FirstOrDefault(x => (string?)x![nameof(AppointmentEditWindowApptFieldsItem.FieldName)]==fieldName)?[nameof(AppointmentEditWindowApptFieldsItem.FieldValue)]??"";
		}

		///<summary>One custom field; "" deletes it. apptFieldOld: as the window showed it; ApiFieldsChangedException when it is stored as neither of the two by now (funcReadStored), and after "Yes" apptFieldOld has
		///what is stored.</summary>
		public static void SetField(ApptField apptField,ApptField apptFieldOld,Func<string?> funcReadStored) {
			JsonObject ToBody(string? fieldValue) => new JsonObject { [nameof(SetAppointmentFieldRequest.FieldName)]=apptField.FieldName,[nameof(SetAppointmentFieldRequest.FieldValue)]=fieldValue??"" };
			ChangedWhole.Save(ApiOperations.SetAppointmentField,"appointment field",ToBody(apptField.FieldValue),ToBody(apptFieldOld.FieldValue),() => ToBody(funcReadStored()),
				x => AppointmentCalls.Save<ApiEmpty>(new object(),ApiOperations.SetAppointmentField,x,null,AppointmentCalls.Path("AptNum",apptField.AptNum)),
				(name,value) => apptFieldOld.FieldValue=(string?)value??"");
		}

		public static void LockAllTimes() {
			AppointmentCalls.Save<JsonObject>(new object(),ApiOperations.LockAllAppointmentTimes,null);
		}

		///<summary>The Chart's Done: all planned appointments are deleted, then the patient is marked; unticked, only the mark goes.</summary>
		public static void SetPlannedDone(long patNum,bool isDone) {
			AppointmentCalls.Save<JsonObject>(new object(),ApiOperations.SetPlannedAppointmentsDone,new JsonObject { ["PatNum"]=patNum,["IsDone"]=isDone });
		}

		///<summary>The patient's planned appointments, all, first to last.</summary>
		public static void ReorderPlanned(long patNum,IReadOnlyCollection<long> listAptNums) {
			AppointmentCalls.Save<ApiEmpty>(new object(),ApiOperations.ReorderPlannedAppointments,new JsonObject { ["PatNum"]=patNum,
				["AptNums"]=AppointmentCalls.ToArray(listAptNums) });
		}

		///<summary>The appointments ahead of these patients take the plans the patients have now.</summary>
		public static void SyncInsPlans(IReadOnlyCollection<long> listPatNums) {
			foreach(long[] arrayPatNums in listPatNums.Where(x => x>0).Distinct().Chunk(APPOINTMENTS_MAX)) {
				AppointmentCalls.Save<JsonObject>(new object(),ApiOperations.SyncAppointmentInsPlans,new JsonObject { ["PatNums"]=AppointmentCalls.ToArray(arrayPatNums) });
			}
		}

		public static void RefreshDescriptions(IReadOnlyCollection<long> listAptNums) {
			foreach(long[] arrayAptNums in listAptNums.Where(x => x>0).Distinct().Chunk(APPOINTMENTS_MAX)) {
				AppointmentCalls.Save<JsonObject>(new object(),ApiOperations.RefreshAppointmentDescriptions,new JsonObject { ["AptNums"]=AppointmentCalls.ToArray(arrayAptNums) });
			}
		}

		///<summary>All from that day on (Database Maintenance's Appt Procs). It answers when it is done.</summary>
		public static void RefreshDescriptionsFrom(DateTime dateStart) {
			AppointmentCalls.Send<JsonObject>(new ApiCall(ApiOperations.RefreshAppointmentDescriptions) {
				Body=new JsonObject { ["DateStart"]=AppointmentCalls.ToDate(dateStart) },IdempotencyKey=Guid.NewGuid().ToString("N"),Timeout=TimeSpan.FromMinutes(30) });
		}
		#endregion Small saves

		#region The answer
		///<summary>A save answered with AppointmentPlaced; appointment, when given, gets the columns as stored.</summary>
		internal static AppointmentPlacedResult SavePlaced(object saved,ApiOperation apiOperation,JsonObject body,Func<ApiQuestion,string?>? funcAsk,
			IReadOnlyDictionary<string,long>? pathValues,Func<string>? funcReadETag,Appointment? appointment,bool isCreating=false,string eTagShown="",ApiKeptSave? apiKeptSaveAgain=null)
		{
			string operationId=apiOperation.OperationId;
			JsonObject jsonObject;
			try {
				jsonObject=AppointmentCalls.Save<JsonObject>(saved,apiOperation,body,funcAsk,pathValues,funcReadETag,isCreating,eTagShown:eTagShown,apiKeptSaveAgain:apiKeptSaveAgain).Value!;
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==CODE_BROKEN_TYPE_REQUIRED && body["Broken"]?["BreakType"]==null) {
				throw MakeBreakSettingChanged(ex);
			}
			AppointmentPlacedResult appointmentPlacedResult=new AppointmentPlacedResult {
				Placement=jsonObject["Placement"] is JsonValue jsonValue && jsonValue.TryGetValue(out string? placement) && !string.IsNullOrEmpty(placement) ? placement
					: throw ApiRowValues.MakeInvalidAnswer(operationId,"Placement"),
				PlacementReason=jsonObject["PlacementReason"] is JsonValue jsonValueReason && jsonValueReason.TryGetValue(out string? reason) ? reason??"" : "",
				DeletedAptNums=AppointmentCalls.GetNums(jsonObject,"DeletedAptNums",operationId),
				ProcNumsCompleted=AppointmentCalls.GetNums(jsonObject,"ProcNumsCompleted",operationId),
				ProcNumsScheduled=AppointmentCalls.GetNums(jsonObject,"ProcNumsScheduled",operationId),
				ProcNumsElsewhere=AppointmentCalls.GetNums(jsonObject,"ProcNumsElsewhere",operationId),
				Warnings=(jsonObject["Warnings"] as JsonArray??new JsonArray()).Select(x => x is JsonValue jsonValueText && jsonValueText.TryGetValue(out string? text) ? text??"" : "")
					.Where(x => x!="").ToList(),
			};
			if(jsonObject["Appointment"] is JsonObject jsonObjectAppointment) {
				appointmentPlacedResult.Appointment=appointment??new Appointment();
				TakeStored(appointmentPlacedResult.Appointment,jsonObjectAppointment,operationId);
			}
			AfterCompleted(appointmentPlacedResult.ProcNumsCompleted);
			return appointmentPlacedResult;
		}

		///<summary>The practice charts both missed and cancelled appointments, and this computer did not know it: nobody was asked which one it was. The API's words name a choice that the user did not see. The
		///settings are read again, so that the same way asks now.</summary>
		private static ApiException MakeBreakSettingChanged(ApiException apiException) {
			ApiLog.Write("The setting of broken appointments was changed elsewhere: "+apiException.ToLogLine());
			try {
				ReadSettingsAgain();
			}
			catch(ApiException ex) {//the signals bring them later
				ApiLog.Write("The settings could not be read again: "+ex.ToLogLine());
			}
			return new ApiException(apiException.OperationId,apiException.Status,apiException.Code,apiException.RequestId,
				Lans.g("Appointments","The setting for broken appointments was changed on another computer, so nothing was saved.")+" "
				+(apiException.OperationId==ApiOperations.SaveAppointmentEdit.OperationId ? Lans.g("Appointments","Choose the status Broken once more, then missed or cancelled, and save again.")
					: Lans.g("Appointments","Break the appointment once more, and choose missed or cancelled.")),null,apiException);
		}

		private static void ReadSettingsAgain() {
			if(ActionReadSettingsOverride!=null) {
				ActionReadSettingsOverride();
				return;
			}
			if(ApiLists.GetIfOn()!=null) {//with a database the signals bring them
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		///<summary>What this computer does once procedures are complete: the cache of the multi-visit groups, the Materials used panel and the attachments prompt.</summary>
		private static void AfterCompleted(List<long> listProcNums) {
			if(listProcNums.Count==0) {
				return;
			}
			ProcedureSaves.RefreshMultiVisits();
			listProcNums.ForEach(InventoryTracking.NotifyProcSetComplete);
		}

		///<summary>Puts the stored row into the appointment's columns.</summary>
		internal static void TakeStored(Appointment appointment,JsonObject jsonObject,string operationId) {
			CopyInto(appointment,(Appointment)ApiRowValues.FromJson(ApiRowTables.Get<Appointment>(),jsonObject,operationId));
		}

		///<summary>Gives the appointment the columns of another: a window's own object put back as it was, or as it is stored.</summary>
		public static void CopyInto(Appointment appointment,Appointment appointmentFrom) {
			foreach(FieldInfo fieldInfo in _arrayFields) {
				fieldInfo.SetValue(appointment,fieldInfo.GetValue(appointmentFrom));
			}
			appointment.ETagShown=appointmentFrom.ETagShown;
		}
		#endregion The answer
	}
}

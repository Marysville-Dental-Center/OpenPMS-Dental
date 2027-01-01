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
		///<summary>As the window loaded it, or last saved it; null for a new one of which nothing is stored. Only what differs is sent. Save changes it when it finishes an earlier save that got no answer.</summary>
		public Appointment? AppointmentStored { get; internal set; }
		///<summary>The description of the procedures as the window last read it; null: not compared. Another one at the save means that somebody changed them since.</summary>
		public string? ProcDescriptRead { get; set; }
		///<summary>Just before this save it was read that the earlier one, which got no answer, is not stored (AppointmentEdits.IsNotStored). When something else is wanted now, it does not go again.</summary>
		public bool IsUnansweredNotStored { get; set; }
		///<summary>Set by Save, also when it then throws: the earlier save that got no answer is given up.</summary>
		public bool IsUnansweredGivenUp { get; internal set; }
		///<summary>Set by Save, also when it then throws: an earlier save that got no answer is stored, with these procedures, and AppointmentStored is what it left. Null: there was none.</summary>
		public List<long>? ProcNumsStored { get; internal set; }
		///<summary>Set by Save, also when it then throws: the earlier save broke the appointment, and this is the status that was chosen for it. It is not broken again, whatever is chosen now: that would charge the
		///patient twice. Null: it did not.</summary>
		public ApptStatus? StatusOfStoredBreak { get; internal set; }
		///<summary>"Missed" or "Cancelled": how an earlier save that got no answer broke the appointment. Set by Save with StatusOfStoredBreak, and by a window that knows it from a save before. Taken from another status
		///to Broken again, it is then broken without a procedure: left to itself the API may chart one, and charge the patient a second time. Null for none.</summary>
		public string? BreakTypeStored { get; set; }
		///<summary>With BreakTypeStored, set likewise: the broken procedure was charted. Taken from another status to one that is no break, Save says so, for the procedure and its fee stay.</summary>
		public bool IsBreakCharted { get; set; }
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
		///what this save changes, ApiConfirmDeclinedException when the user stopped it: nothing is saved then, and the window's appointment is not changed.
		///<para>An earlier save of the same window that got no answer goes first, word for word, when something was changed since: it may be stored, and what it did would look like somebody else's change. This one
		///then has only what was changed after it. Not so one that was read not to be stored (IsUnansweredNotStored): it would be done only now, and complete, and charge, a visit that is to stay scheduled. It is given
		///up, and this one goes alone. Should the first still arrive after it, the API refuses it, as the appointment has another version by then.</para></summary>
		public static AppointmentPlacedResult Save(AppointmentEditSave appointmentEditSave,Func<ApiQuestion,string?>? funcAsk) {
			Appointment appointment=appointmentEditSave.Appointment;
			JsonObject body=MakeBody(appointmentEditSave);
			AppointmentPlacedResult? appointmentPlacedResultFirst=null;
			if(appointmentEditSave.AppointmentStored!=null && IsUnanswered(appointment) && SetupLists.SetupListCalls.GetSession().KeptSaves.Get(appointment) is ApiKeptSave apiKeptSave
				&& apiKeptSave.Signature.StartsWith(ApiOperations.SaveAppointmentEdit.OperationId+" ",StringComparison.Ordinal)
				&& apiKeptSave.Signature!=AppointmentCalls.GetSignature(ApiOperations.SaveAppointmentEdit,body))
			{
				if(appointmentEditSave.IsUnansweredNotStored) {
					SetupLists.SetupListCalls.GetSession().KeptSaves.Forget(appointment);
					appointmentEditSave.IsUnansweredGivenUp=true;
				}
				else {
					appointmentPlacedResultFirst=FinishUnanswered(appointmentEditSave,apiKeptSave,funcAsk);
				}
				if(appointmentPlacedResultFirst!=null) {
					if(appointmentPlacedResultFirst.Appointment==null) {
						return appointmentPlacedResultFirst;//deleted, as the user chose
					}
					body=MakeBody(appointmentEditSave);
					if(IsNothingLeft(body,apiKeptSave.Body)) {
						AppointmentSaves.CopyInto(appointment,appointmentPlacedResultFirst.Appointment);
						appointmentPlacedResultFirst.Appointment=appointment;
						return appointmentPlacedResultFirst;
					}
				}
			}
			bool isBreakToTell=appointmentEditSave.IsBreakCharted && !appointment.AptStatus.In(ApptStatus.Broken,ApptStatus.UnschedList);//as it is to be: the answer sets the row
			ApiOperation apiOperation=ApiOperations.SaveAppointmentEdit;
			Appointment? appointmentStored=appointmentEditSave.AppointmentStored;
			Func<string>? funcReadETag=null;
			if(appointmentStored!=null) {
				List<string> listColumns=body["Appointment"]!.AsObject().Select(x => x.Key)
					.Concat(new[] { nameof(Appointment.AptStatus),nameof(Appointment.AptDateTime),nameof(Appointment.Op) }).ToList();
				funcReadETag=() => AppointmentSaves.ReadETag(appointmentStored,listColumns,apiOperation,appointment,appointmentEditSave.ProcDescriptRead);
			}
			AppointmentPlacedResult appointmentPlacedResult;
			try {
				appointmentPlacedResult=AppointmentSaves.SavePlaced(appointment,apiOperation,body,funcAsk,null,funcReadETag,appointment,isCreating:appointmentStored==null,
					eTagShown:appointmentStored?.ETagShown??"");
			}
			catch(ApiException ex) when(IsProcedureGone(ex)) {//after the window read them: its next Save reads them again, and names the one that is gone
				ApiPreconditionFailedException apiPreconditionFailedException=ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,
					"A procedure of this appointment was deleted on another computer, so nothing was saved. Save again to take it off this appointment.");
				ApiLog.Write(apiPreconditionFailedException.ToLogLine());
				throw apiPreconditionFailedException;
			}
			if(appointmentPlacedResultFirst!=null) {
				appointmentPlacedResult.DeletedAptNums=appointmentPlacedResultFirst.DeletedAptNums.Union(appointmentPlacedResult.DeletedAptNums).ToList();
				appointmentPlacedResult.ProcNumsCompleted=appointmentPlacedResultFirst.ProcNumsCompleted.Union(appointmentPlacedResult.ProcNumsCompleted).ToList();
				appointmentPlacedResult.ProcNumsScheduled=appointmentPlacedResultFirst.ProcNumsScheduled.Union(appointmentPlacedResult.ProcNumsScheduled).ToList();
				appointmentPlacedResult.Warnings=appointmentPlacedResultFirst.Warnings.Union(appointmentPlacedResult.Warnings).ToList();
			}
			if(isBreakToTell) {//the status is taken back, and what was charted for the break, with its fee, is not
				appointmentPlacedResult.Warnings.Add(GetTextOfStoredBreak());
			}
			return appointmentPlacedResult;
		}

		///<summary>For a break that the user may not know of: the answer to its save was lost.</summary>
		public static string GetTextOfStoredBreak() {
			return Lans.g("FormApptEdit","Your first Save broke this appointment. Look at the broken procedure in the Chart.");
		}

		///<summary>One of the procedures of the request is deleted. The API refuses the request as a whole, with the field and not as a change elsewhere (412).</summary>
		private static bool IsProcedureGone(ApiException apiException) {
			return apiException.Status==400 && apiException.FieldErrors.Any(x => x.Code=="not_found" && (x.Field=="ProcNums" || x.Field.StartsWith("ProcNums[",StringComparison.Ordinal)));
		}

		#region A save that got no answer
		///<summary>Whether a save of this object got no answer and its request is still kept: the next Save sends it first. False while nobody is signed in to the API: nothing can be saved then.</summary>
		public static bool IsUnanswered(Appointment appointment) {
			try {
				return SetupLists.SetupListCalls.GetSession().KeptSaves.IsUnanswered(appointment);
			}
			catch(ApiException) {
				return false;
			}
		}

		///<summary>Whether the kept request of this object is surely not stored: the appointment, as it was read just now, still has the version that the request was made for, and its old status. appointmentStored: as it was
		///before that request; for one that keeps the status it can't be said. A save that is stored changes the version.</summary>
		public static bool IsNotStored(Appointment appointment,Appointment appointmentStored,Appointment appointmentInDoubt,Appointment appointmentNow) {
			return IsUnanswered(appointment) && appointmentInDoubt.AptStatus!=appointmentStored.AptStatus && appointmentNow.AptStatus==appointmentStored.AptStatus && !string.IsNullOrEmpty(appointmentNow.ETagShown)
				&& IsSameRowVersion(SetupLists.SetupListCalls.GetSession().KeptSaves.Get(appointment)?.ETag??"",appointmentNow.ETagShown);
		}

		///<summary>The API gives a row's version alone inside a window's answer ("row"), and with that of the answer when the row is read by itself ("row.answer"). A save compares the row's.</summary>
		private static bool IsSameRowVersion(string eTag1,string eTag2) {
			static string GetRowPart(string eTag) => eTag.Trim('"').Split('.')[0];
			return GetRowPart(eTag1)!="" && GetRowPart(eTag1)==GetRowPart(eTag2);
		}

		///<summary>Sends the kept request once more: the API answers with what it did, or does it now. Afterwards appointmentEditSave has only what was changed since. Null when it is not stored, and is not to be:
		///the appointment was changed elsewhere first, or the API does not take it.</summary>
		private static AppointmentPlacedResult? FinishUnanswered(AppointmentEditSave appointmentEditSave,ApiKeptSave apiKeptSave,Func<ApiQuestion,string?>? funcAsk) {
			ApiOperation apiOperation=ApiOperations.SaveAppointmentEdit;
			Appointment appointment=appointmentEditSave.Appointment;
			AppointmentPlacedResult appointmentPlacedResult;
			try {
				appointmentPlacedResult=AppointmentSaves.SavePlaced(appointment,apiOperation,apiKeptSave.Body,funcAsk,null,null,appointmentEditSave.AppointmentStored!.Copy(),apiKeptSaveAgain:apiKeptSave);
			}
			catch(ApiException ex) when((ex.Status==412 || ex.Status==422 || ex.Status==409 || IsProcedureGone(ex)) && ex.Question==null && !(ex is SetupLists.ApiConfirmDeclinedException) && !ex.IsMaybeDone && !ex.IsRecordBusy
				&& ex.Code!="idempotency_mismatch" && !IsUnanswered(appointment))
			{
				ApiLog.Write("Edit Appointment: the save that got no answer was not stored: "+ex.ToLogLine());
				return null;
			}
			Appointment? appointmentFirst=appointmentPlacedResult.Appointment;
			if(appointmentFirst==null) {
				return appointmentPlacedResult;
			}
			JsonObject jsonObjectFirst=apiKeptSave.Body["Appointment"] as JsonObject??new JsonObject();
			JsonNode? jsonNodeBroken=apiKeptSave.Body["Broken"];
			bool isToBeUnscheduled=false;
			if(jsonNodeBroken!=null) {//whichever of Broken and Unscheduled is chosen now
				isToBeUnscheduled=appointmentEditSave.Then=="Unscheduled";
				if(appointmentEditSave.Broken!=null && (ApiTexts.Clean(AppointmentCalls.ToBody(appointmentEditSave.Broken)).ToJsonString()!=jsonNodeBroken.ToJsonString()
					|| (appointmentEditSave.Then=="Stay" && (string?)apiKeptSave.Body["Then"]=="Unscheduled")))
				{
					appointmentPlacedResult.Warnings.Add(Lans.g("FormApptEdit","The appointment was broken at your first Save, as you had entered it then. What you changed after that in the broken procedure, or in where the appointment goes, is not stored."));
				}
				appointmentEditSave.Broken=null;
				appointmentEditSave.Then="";
				appointmentEditSave.BreakTypeStored=(string?)jsonNodeBroken["BreakType"]??"";
				appointmentEditSave.IsBreakCharted=appointmentEditSave.BreakTypeStored!="" && (bool?)jsonNodeBroken["IsProcedureCharted"]!=false;//without a type the API charts none
				appointmentEditSave.StatusOfStoredBreak=jsonObjectFirst["AptStatus"] is JsonNode jsonNodeStatus && Enum.TryParse((string?)jsonNodeStatus,out ApptStatus apptStatusFirst) ? apptStatusFirst : ApptStatus.Broken;
			}
			foreach(ApiRowField apiRowField in ApiRowTables.Get<Appointment>().Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Update) || _arrayColumnsKept.Contains(x.Column.Name))) {
				if(_arrayColumnsKept.Contains(apiRowField.Column.Name) || IsAsFirst(apiRowField,appointmentEditSave,jsonObjectFirst)) {
					apiRowField.FieldInfo.SetValue(appointment,apiRowField.FieldInfo.GetValue(appointmentFirst));//what the API itself made of it stays, too
				}
			}
			if(isToBeUnscheduled) {
				appointment.AptStatus=ApptStatus.UnschedList;//from Broken an ordinary change of the status
			}
			appointment.InsPlan1=appointment.InsPlan1==appointmentEditSave.AppointmentStored!.InsPlan1 ? appointmentFirst.InsPlan1 : appointment.InsPlan1;
			appointment.InsPlan2=appointment.InsPlan2==appointmentEditSave.AppointmentStored.InsPlan2 ? appointmentFirst.InsPlan2 : appointment.InsPlan2;
			appointmentEditSave.LabCaseNums=appointmentEditSave.LabCaseNums.Except(GetNums(apiKeptSave.Body,"LabCaseNums")).ToList();
			appointmentEditSave.ProcNumsStored=GetNums(apiKeptSave.Body,"ProcNums");
			appointmentEditSave.AppointmentStored=appointmentFirst.Copy();
			appointmentEditSave.AppointmentStored.ETagShown=appointmentFirst.ETagShown;
			if(appointmentEditSave.ProcDescriptRead!=null) {
				appointmentEditSave.ProcDescriptRead=appointmentFirst.ProcDescript;
			}
			return appointmentPlacedResult;
		}

		///<summary>Whether the column is still as the first request had it: as sent, or as it was stored before when it was not in it.</summary>
		private static bool IsAsFirst(ApiRowField apiRowField,AppointmentEditSave appointmentEditSave,JsonObject jsonObjectFirst) {
			if(jsonObjectFirst.TryGetPropertyValue(apiRowField.Column.Name,out JsonNode? jsonNodeFirst)) {
				return (ApiRowValues.ToSend(ApiRowTables.Get<Appointment>(),apiRowField,appointmentEditSave.Appointment)?.ToJsonString()??"")==(jsonNodeFirst?.ToJsonString()??"");
			}
			return ApiRowValues.AreEqual(apiRowField,ApiRowValues.FromField(apiRowField,appointmentEditSave.Appointment),ApiRowValues.FromField(apiRowField,appointmentEditSave.AppointmentStored!));
		}

		private static bool IsNothingLeft(JsonObject body,JsonObject bodyFirst) {
			return body["Appointment"]!.AsObject().Count==0 && !new[] { "InsPlan1","InsPlan2","Broken","Then","LabCaseNums" }.Any(body.ContainsKey)
				&& new[] { "FitPlace","IsDraft","IsPinned" }.All(x => body.ContainsKey(x)==bodyFirst.ContainsKey(x)) && GetNums(body,"ProcNums").ToHashSet().SetEquals(GetNums(bodyFirst,"ProcNums"));
		}

		private static List<long> GetNums(JsonObject body,string name) {
			return (body[name] as JsonArray??new JsonArray()).Select(x => (long)x!).ToList();
		}
		#endregion A save that got no answer

		private static JsonObject MakeBody(AppointmentEditSave appointmentEditSave) {
			Appointment appointment=appointmentEditSave.Appointment;
			Appointment? appointmentStored=appointmentEditSave.AppointmentStored;
			appointment.Note=TypedNotes.OfAppointment(appointment.Note,() => appointmentStored?.Note,appointment.PatNum);
			JsonObject jsonObjectAppointment=appointmentStored==null ? MakeNew(appointment) : GetChanges(appointment,appointmentStored);
			//ProcedureETags goes in here, the versions of the procedures as the window read them (AppointmentEditData.DictProcedureETags), once the API says that it takes them (LOST-CHANGES.md, "Left").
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
			AppointmentBroken? appointmentBroken=appointmentEditSave.Broken;
			if(appointmentBroken==null && appointmentEditSave.BreakTypeStored!=null && appointment.AptStatus==ApptStatus.Broken && appointmentStored!=null && appointmentStored.AptStatus!=ApptStatus.Broken) {
				appointmentBroken=new AppointmentBroken { BreakType=appointmentEditSave.BreakTypeStored=="" ? null : appointmentEditSave.BreakTypeStored,IsProcedureCharted=false };
			}
			if(appointmentBroken==null && appointment.AptStatus==ApptStatus.Broken && appointmentStored?.AptStatus!=ApptStatus.Broken) {
				appointmentBroken=AppointmentSaves.MakeUncharted();
			}
			if(appointmentBroken!=null) {
				body["Broken"]=AppointmentCalls.ToBody(appointmentBroken);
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
			return body;
		}

		///<summary>Stores a new appointment as its window opens, as the program does, so that its time is taken from then on: a draft, without an entry in the Audit Trail. Cancel
		///takes it back (CancelNew), Save enters it. funcAsk: the questions of a new appointment there, the patient's prospective status. False when the API does not take it as it
		///is, for a specialty among others: the window's own Save checks those, and stores it then. Procedures are not asked for before the second save. Throws when the API cannot be used, or the user may
		///not make appointments.</summary>
		public static bool StoreDraft(Appointment appointment,Func<ApiQuestion,string?>? funcAsk) {
			AppointmentEditSave appointmentEditSave=new AppointmentEditSave(appointment,null) { IsDraft=true,IsNew=true };
			appointmentEditSave.Answers[AppointmentAnswer.Specialty]=AppointmentAnswer.Yes;//the window asks it, at its Save
			try {
				//Each click makes its appointment anew: the same one, as the next save after no answer came, is that one, and not a second one beside it.
				ApiKeptSaves apiKeptSaves=SetupLists.SetupListCalls.GetSession().KeptSaves;
				if(apiKeptSaves.Get(appointment)==null
					&& apiKeptSaves.Get(new object(),AppointmentCalls.GetSignature(ApiOperations.SaveAppointmentEdit,MakeBody(appointmentEditSave))) is ApiKeptSave apiKeptSave)
				{
					apiKeptSaves.Keep(appointment,apiKeptSave);
				}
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

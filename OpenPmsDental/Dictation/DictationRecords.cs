// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 4 and 7): what dictation reads of the practice's database: the names staff know a patient and a
// note by, who speaks when no device says so, how a note opens again, and the visit's note for the worn microphone's Note button. Behind an interface,
// so the host's rules are tested without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public interface IDictationRecords {
		string GetPatientName(long patNum);
		///<summary>"Group note, 12/21/2026", "12/21" when isShort; "" when the record is gone or another patient's.</summary>
		string GetWhere(DictationTarget dictationTarget,bool isShort);
		///<summary>Who speaks when no device says so: the appointment's provider, else the patient's primary provider.</summary>
		long GetProvNum(DictationTarget dictationTarget);
		///<summary>The providers who can be chosen as speaking.</summary>
		List<KeyValuePair<long,string>> GetSpeakers();
		string GetProviderName(long provNum);
		///<summary>What opens the note again for its text.</summary>
		DictationOpenAs GetOpenAs(DictationTarget dictationTarget);
		///<summary>Today's note of the patient that takes text (DictationVisitNote.Choose), null when there is none or more than one.</summary>
		DictationTarget? GetVisitNote(long patNum);
		///<summary>The same of another day's visit.</summary>
		DictationTarget? GetVisitNoteOf(long patNum,DateTime date) {
			return date.Date==DateTime.Today ? GetVisitNote(patNum) : null;
		}
		///<summary>The group note a dictation from Edit Procedure goes into (DictationVisitNote.ChooseForProcedure): the one the saved procedure belongs to,
		///else the one of its date, else one to be made; or why there is none. aptNum: a recorded visit's, whose note is not that of another appointment of
		///that day; 0 for any.</summary>
		DictationNoteChoice GetNoteOfProcedure(long patNum,long procNum,long aptNum=0);
		///<summary>The same for a procedure of a day that is read already.</summary>
		DictationNoteChoice GetNoteOfProcedure(VisitChart visitChart,long procNum,long aptNum) {
			return GetNoteOfProcedure(visitChart.PatNum,procNum,aptNum);
		}
		///<summary>What opens a group note of that day again.</summary>
		DictationOpenAs GetOpenAs(VisitChart visitChart,DictationTarget dictationTarget) {
			return GetOpenAs(dictationTarget);
		}
	}

	public sealed class DictationRecords:IDictationRecords {
		public string GetPatientName(long patNum) {
			return patNum<=0 ? "" : Patients.GetNameFL(patNum)??"";
		}

		public string GetWhere(DictationTarget dictationTarget,bool isShort) {
			if(dictationTarget.Kind==DictationPlaceKind.Unknown || dictationTarget.ProcNum==0) {
				return DictationTexts.GetWhere(dictationTarget.Kind,"","",DateTime.MinValue,CultureInfo.CurrentCulture,isShort);
			}
			Procedure? procedure=GetProcedure(dictationTarget);
			if(procedure==null) {
				return "";
			}
			string procCode=ProcNoteEditing.IsGroupNote(procedure) ? "" : ProcedureCodes.GetStringProcCode(procedure.CodeNum,doThrowIfMissing:false);
			return DictationTexts.GetWhere(dictationTarget.Kind,Tooth.Display(procedure.ToothNum),procCode,procedure.ProcDate,CultureInfo.CurrentCulture,isShort);
		}

		///<summary>The procedure of a place, null when it is deleted or not this patient's (a job's keys are not taken on trust).</summary>
		private static Procedure? GetProcedure(DictationTarget dictationTarget) {
			Procedure? procedure=dictationTarget.ProcNum<=0 ? null : ProcNoteEditing.LoadProcedure(dictationTarget.ProcNum);
			return procedure==null || procedure.ProcStatus==ProcStat.D || procedure.PatNum!=dictationTarget.PatNum ? null : procedure;
		}

		public long GetProvNum(DictationTarget dictationTarget) {
			List<Appointment> listAppointments=Appointments.GetTodaysApptsForPat(dictationTarget.PatNum);
			Appointment? appointment=listAppointments.FirstOrDefault(x => x.AptNum==dictationTarget.AptNum)
				??listAppointments.OrderBy(x => Math.Abs((x.AptDateTime-DateTime.Now).TotalMinutes)).FirstOrDefault();
			if(appointment!=null) {
				return appointment.IsHygiene && appointment.ProvHyg>0 ? appointment.ProvHyg : appointment.ProvNum;
			}
			Patient patient=Patients.GetPat(dictationTarget.PatNum);
			return patient==null ? 0 : Patients.GetProvNum(patient);
		}

		public List<KeyValuePair<long,string>> GetSpeakers() {
			return Providers.GetProvsForClinic(Clinics.ClinicNum).Where(x => !x.IsNotPerson)
				.Select(x => new KeyValuePair<long,string>(x.ProvNum,GetProviderName(x.ProvNum)))
				.OrderBy(x => x.Value,StringComparer.CurrentCultureIgnoreCase).ToList();
		}

		public string GetProviderName(long provNum) {
			string name=Providers.GetFormalName(provNum).Trim();
			return name=="" ? Providers.GetAbbr(provNum) : name;
		}

		public DictationOpenAs GetOpenAs(DictationTarget dictationTarget) {
			if(DictationListKinds.IsForList(dictationTarget.Kind)) {
				return DictationOpenAs.ExamList;
			}
			if(GroupNoteRights.IsOn() && dictationTarget.ProcNum>0) {//READS-CLINICAL: a procedure's own note, a deleted one and another patient's are not among them
				GroupNoteRight? groupNoteRight=GroupNoteRights.Read(dictationTarget.PatNum).Find(x => x.ProcNum==dictationTarget.ProcNum);
				return dictationTarget.GetOpenAs(isRecordThere:groupNoteRight?.TakesText==true,isNoteLocked:groupNoteRight?.MayChange==false);
			}
			return GetOpenAs(dictationTarget,GetProcedure(dictationTarget),listProcStatsGroup:null);
		}

		public DictationOpenAs GetOpenAs(VisitChart visitChart,DictationTarget dictationTarget) {
			return GetOpenAs(dictationTarget,visitChart.Get(dictationTarget.ProcNum),visitChart.GetAttached(dictationTarget.ProcNum).ConvertAll(x => x.ProcStatus));
		}

		///<summary>procedure: null when it is gone. listProcStatsGroup: null, they are read.</summary>
		private static DictationOpenAs GetOpenAs(DictationTarget dictationTarget,Procedure? procedure,List<ProcStat>? listProcStatsGroup) {
			//A procedure's own note is read-only (FB-3a: notes are typed in group notes), so its text can only be copied.
			if(procedure==null || !ProcNoteEditing.IsGroupNote(procedure)) {
				return dictationTarget.GetOpenAs(isRecordThere:false,isNoteLocked:false);
			}
			ProcNoteEditCheck procNoteEditCheck=ProcNoteEditing.CanEdit(procedure,isAuditMode:false,listProcStatsGroup);
			//Append Note for a locked note alone. A signed one opens in its own window, which asks before a signature is cleared, merges and alerts. Another
			//user's signed note, without the permission to edit it, takes nothing: its text can be copied.
			bool isLocked=procNoteEditCheck.State==ProcNoteEditState.Locked;
			return dictationTarget.GetOpenAs(isRecordThere:procNoteEditCheck.CanEdit || (isLocked && procNoteEditCheck.CanAppend),isNoteLocked:isLocked);
		}

		public DictationNoteChoice GetNoteOfProcedure(long patNum,long procNum,long aptNum=0) {
			VisitChart? visitChart=VisitChart.ReadOf(patNum,procNum);
			return visitChart==null ? DictationNoteChoice.Refused(DictationVisitNote.TextProcedureGone) : GetNoteOfProcedure(visitChart,procNum,aptNum);
		}

		public DictationNoteChoice GetNoteOfProcedure(VisitChart visitChart,long procNum,long aptNum) {
			Procedure? procedure=visitChart.Get(procNum);
			if(procedure==null) {
				return DictationNoteChoice.Refused(DictationVisitNote.TextProcedureGone);
			}
			return DictationVisitNote.ChooseForProcedure(GetNotes(visitChart,visitChart.GetGroupNums(procNum)),
				() => GetNotes(visitChart,visitChart.ListProcedures.Select(x => x.ProcNum).Where(x => !visitChart.IsOthersNote(x,aptNum))),
				() => GetProblemToMake(visitChart,procedure,aptNum));
		}

		///<summary>Those of listProcNums that are group notes, each with why it takes no text, "" when it does.</summary>
		private List<KeyValuePair<DictationTarget,string>> GetNotes(VisitChart visitChart,IEnumerable<long> listProcNums) {
			List<KeyValuePair<DictationTarget,string>> listNotes=new List<KeyValuePair<DictationTarget,string>>();
			foreach(long procNum in listProcNums) {
				Procedure? procedure=visitChart.Get(procNum);
				if(procedure==null || !ProcNoteEditing.IsGroupNote(procedure)) {
					continue;
				}
				DictationTarget dictationTarget=new DictationTarget(DictationPlaceKind.GroupNote,visitChart.PatNum,procNum);
				string problem="";
				if(GetOpenAs(visitChart,dictationTarget)==DictationOpenAs.ChartAndCopyText) {
					problem="The visit's group note takes no text now. "
						+ProcNoteEditing.CanEdit(procedure,isAuditMode:false,visitChart.GetAttached(procNum).ConvertAll(x => x.ProcStatus)).Reason;
				}
				listNotes.Add(new KeyValuePair<DictationTarget,string>(dictationTarget,problem));
			}
			return listNotes;
		}

		///<summary>Why no group note can be made for the procedure's visit, "" when one can: the Chart's rules for what is attached, and the permission its
		///note then needs, so that no note is made only to be refused.</summary>
		private static string GetProblemToMake(VisitChart visitChart,Procedure procedure,long aptNum) {
			string? reason=GroupNotes.GetAttachBlockReason(procedure);
			if(reason!=null) {
				return reason;
			}
			List<ProcStat> listProcStats=GroupNoteL.GetVisitProcedures(visitChart,procedure,aptNum).Select(x => x.ProcStatus).ToList();
			return Security.IsAuthorized(GroupNotes.GetNotePermission(listProcStats),
				GroupNotes.GetPermissionDate(procedure.ProcDate,DateTime.Now,listProcStats),true) ? "" : DictationVisitNote.TextNoPermission;
		}

		public DictationTarget? GetVisitNote(long patNum) {
			return GetVisitNoteOf(patNum,DateTime.Today);
		}

		public DictationTarget? GetVisitNoteOf(long patNum,DateTime date) {
			if(GroupNoteRights.IsOn()) {//READS-CLINICAL: one question
				return DictationVisitNote.Choose(null,GroupNoteRights.Read(patNum,date).Where(x => x.TakesText)
					.Select(x => new DictationTarget(DictationPlaceKind.GroupNote,patNum,x.ProcNum)).ToList(),Array.Empty<DictationTarget>());
			}
			VisitChart visitChart=VisitChart.Read(patNum,date);
			List<DictationTarget> listGroupNotes=visitChart.ListProcedures.Where(ProcNoteEditing.IsGroupNote)
				.Select(x => new DictationTarget(DictationPlaceKind.GroupNote,patNum,x.ProcNum))
				.Where(x => GetOpenAs(visitChart,x)!=DictationOpenAs.ChartAndCopyText).ToList();
			//No procedures: their own notes take no text (above).
			return DictationVisitNote.Choose(null,listGroupNotes,Array.Empty<DictationTarget>());
		}
	}
}

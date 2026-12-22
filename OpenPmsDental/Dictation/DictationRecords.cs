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
			Procedure? procedure=GetProcedure(dictationTarget);
			//A procedure's own note is read-only (FB-3a: notes are typed in group notes), so its text can only be copied.
			if(procedure==null || !ProcNoteEditing.IsGroupNote(procedure)) {
				return dictationTarget.GetOpenAs(isRecordThere:false,isNoteClosed:false);
			}
			ProcNoteEditCheck procNoteEditCheck=ProcNoteEditing.CanEdit(procedure,isAuditMode:false);
			bool isSigned=!string.IsNullOrEmpty(procedure.Signature) || !string.IsNullOrEmpty(procedure.Signature2);
			//Append Note for a note signed since by this user, or locked, with the note's permissions. Another user's signed note is not appended to: that
			//would clear their signature without the permission to.
			return dictationTarget.GetOpenAs(isRecordThere:procNoteEditCheck.CanEdit || procNoteEditCheck.CanAppend,
				isNoteClosed:!procNoteEditCheck.CanEdit || isSigned);
		}

		public DictationTarget? GetVisitNote(long patNum) {
			List<DictationTarget> listGroupNotes=Procedures.GetProcsForPatByDate(patNum,DateTime.Today)
				.Where(x => x.ProcDate.Date==DateTime.Today && ProcNoteEditing.IsGroupNote(x))
				.Select(x => new DictationTarget(DictationPlaceKind.GroupNote,patNum,x.ProcNum))
				.Where(x => GetOpenAs(x)!=DictationOpenAs.ChartAndCopyText).ToList();
			//No procedures: their own notes take no text (above).
			return DictationVisitNote.Choose(null,listGroupNotes,Array.Empty<DictationTarget>());
		}
	}
}

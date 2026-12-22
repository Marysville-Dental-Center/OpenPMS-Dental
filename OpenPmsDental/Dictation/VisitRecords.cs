// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): what recorded visits read of the practice's database: the
// appointment as it is now, its words for staff, and the group note its reviewed text goes into. The note is found by the rules a dictation from a
// procedure has (DictationRecords.GetNoteOfProcedure): the one of the visit, never a guess between two, and a new one where none is there yet.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public static class VisitRecords {
		///<summary>Read now, past no cache.</summary>
		public static VisitAppointment? ReadAppointment(long aptNum) {
			return VisitAppointment.From(Appointments.GetOneApt(aptNum));
		}

		///<summary>"Consultation, 12/21/2026 9:00 AM"; "" for an appointment that is gone.</summary>
		public static string GetWhere(long aptNum) {
			Appointment? appointment=Appointments.GetOneApt(aptNum);
			if(appointment==null) {
				return "";
			}
			string type=appointment.AppointmentTypeNum==0 ? "" : AppointmentTypes.GetName(appointment.AppointmentTypeNum);
			return (type=="" ? "Appointment" : type)+", "+appointment.AptDateTime.ToString("g",CultureInfo.CurrentCulture);
		}

		///<summary>The group note of patNum's visit of dateVisit: that of what was charted for its appointment, else for the day.</summary>
		public static VisitNotePlace GetNote(IDictationRecords dictationRecords,long patNum,long aptNum,DateTime dateVisit) {
			List<Procedure> listProcedures=Procedures.GetProcsForPatByDate(patNum,dateVisit).Where(x => x.ProcDate.Date==dateVisit.Date && x.ProcStatus!=ProcStat.D).ToList();
			Procedure? procedure=listProcedures.Where(x => !ProcNoteEditing.IsGroupNote(x)).OrderByDescending(x => GroupNotes.GetAttachBlockReason(x)==null)
				.ThenByDescending(x => x.AptNum==aptNum).ThenBy(x => x.ProcNum).FirstOrDefault();
			if(procedure!=null) {
				DictationNoteChoice dictationNoteChoice=dictationRecords.GetNoteOfProcedure(patNum,procedure.ProcNum);
				return new VisitNotePlace(dictationNoteChoice,dictationNoteChoice.IsToMake ? new DictationProcedure(patNum,procedure.ProcNum,isNew:false) : null);
			}
			List<DictationTarget> listNotes=listProcedures.Where(ProcNoteEditing.IsGroupNote).Select(x => new DictationTarget(DictationPlaceKind.GroupNote,patNum,x.ProcNum))
				.Where(x => dictationRecords.GetOpenAs(x)!=DictationOpenAs.ChartAndCopyText).ToList();
			return new VisitNotePlace(listNotes.Count==1 ? DictationNoteChoice.Of(listNotes[0])
				: DictationNoteChoice.Refused(listNotes.Count>1 ? DictationVisitNote.TextMoreThanOne : VisitTexts.NoVisitNote+VisitTexts.NoVisitNoteTodo));
		}
	}
}

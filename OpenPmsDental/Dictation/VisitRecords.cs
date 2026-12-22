// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): what recorded visits read of the practice's database: the
// appointment as it is now, its words for staff, and the group note its reviewed text goes into. The note is found by the rules a dictation from a
// procedure has (DictationRecords.GetNoteOfProcedure): the one of the visit, never a guess between two, and a new one where none is there yet; and never
// that of another appointment the patient had on that day (VisitOthers).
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

		///<summary>The group note of patNum's visit recorded on dateVisit: that of what was charted for its appointment, else of what was charted on that day for no
		///other appointment of the day, else one with nothing attached. With only the other appointment's, staff are told and nothing is taken.</summary>
		public static VisitNotePlace GetNote(IDictationRecords dictationRecords,long patNum,long aptNum,DateTime dateVisit) {
			List<Procedure> listCharted=Procedures.GetProcsForPatByDate(patNum,dateVisit).Where(x => x.ProcDate.Date==dateVisit.Date && x.ProcStatus!=ProcStat.D).ToList();
			VisitOthers visitOthers=new VisitOthers(aptNum,dateVisit);
			List<Procedure> listProcedures=listCharted.Where(x => !ProcNoteEditing.IsGroupNote(x) && !visitOthers.Has(x)).ToList();
			bool isOwn=aptNum!=0 && listProcedures.Any(x => x.AptNum==aptNum);
			if(isOwn) {
				listProcedures.RemoveAll(x => x.AptNum!=aptNum);
			}
			if(listProcedures.Count>0) {
				return GetNoteOf(dictationRecords,patNum,aptNum,listProcedures,isOwn ? null : visitOthers);
			}
			List<DictationTarget> listNotes=listCharted.Where(x => ProcNoteEditing.IsGroupNote(x) && !visitOthers.HasNote(x.ProcNum))
				.Select(x => new DictationTarget(DictationPlaceKind.GroupNote,patNum,x.ProcNum)).Where(x => dictationRecords.GetOpenAs(x)!=DictationOpenAs.ChartAndCopyText).ToList();
			if(listNotes.Count==1) {
				return new VisitNotePlace(DictationNoteChoice.Of(listNotes[0]));
			}
			return new VisitNotePlace(DictationNoteChoice.Refused(listNotes.Count>1 ? DictationVisitNote.TextMoreThanOne : listCharted.Any(visitOthers.Has) ? VisitTexts.OtherVisitsNote
				: VisitTexts.NoVisitNote+VisitTexts.NoVisitNoteTodo));
		}

		///<summary>The note the visit's procedures belong to; with none, one for the first of them that a note can be made for, a completed one before a planned
		///one. visitOthers: not null for procedures of no appointment, whose note can be the other appointment's.</summary>
		private static VisitNotePlace GetNoteOf(IDictationRecords dictationRecords,long patNum,long aptNum,List<Procedure> listProcedures,VisitOthers? visitOthers) {
			HashSet<long> hashSetProcNums=ProcGroupItems.Refresh(patNum).Select(x => x.ProcNum).ToHashSet();
			List<DictationNoteChoice> listChoices=listProcedures.Where(x => hashSetProcNums.Contains(x.ProcNum)).OrderBy(x => x.ProcNum)
				.Select(x => dictationRecords.GetNoteOfProcedure(patNum,x.ProcNum,aptNum)).ToList();
			List<DictationNoteChoice> listFound=listChoices.Where(x => x.Target!=null).DistinctBy(x => x.Target!.ProcNum).ToList();
			if(listFound.Count>1) {
				return new VisitNotePlace(DictationNoteChoice.Refused(DictationVisitNote.TextMoreThanOne));
			}
			if(listFound.Count==1) {
				bool isOthers=visitOthers!=null && visitOthers.HasNote(listFound[0].Target!.ProcNum);
				return new VisitNotePlace(isOthers ? DictationNoteChoice.Refused(VisitTexts.OtherVisitsNote) : listFound[0]);
			}
			DictationNoteChoice? dictationNoteChoiceRefused=listChoices.FirstOrDefault(x => x.Problem!="");
			if(dictationNoteChoiceRefused!=null) {
				return new VisitNotePlace(dictationNoteChoiceRefused);//its note is locked or signed: another is not made beside it
			}
			Procedure procedure=listProcedures.OrderByDescending(x => GroupNotes.GetAttachBlockReason(x)==null).ThenBy(x => GetRank(x.ProcStatus)).ThenBy(x => x.ProcNum).First();
			DictationNoteChoice dictationNoteChoice=dictationRecords.GetNoteOfProcedure(patNum,procedure.ProcNum,aptNum);
			return new VisitNotePlace(dictationNoteChoice,dictationNoteChoice.IsToMake ? new DictationProcedure(patNum,procedure.ProcNum,isNew:false,aptNum) : null);
		}

		private static int GetRank(ProcStat procStat) {
			return procStat==ProcStat.C ? 0 : procStat==ProcStat.TP || procStat==ProcStat.TPi ? 2 : 1;
		}
	}
}

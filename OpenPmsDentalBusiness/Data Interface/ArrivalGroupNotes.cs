// The visit's group note made on arrival (docs/specs/autonote-on-arrival.md; package AUTONOTE-ARRIVE; owner, 2026-12-21: "Yes, build it"). When
// a patient is marked arrived, the visit's group note gets the auto notes whose procedure code lists (AutoNoteProcCodes) take the appointment's
// procedures, each auto note once, and the appointment's procedures are attached to it. Their prompts wait in the note for Edit Auto Note; the
// Completed Procedures prompt fills when the procedures are set complete (AUTONOTE-PROCS).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>An auto note with the ranges of its procedure code list, for GetAutoNoteNums.</summary>
	public class AutoNoteCodes {
		public long AutoNoteNum;
		public string AutoNoteName="";
		public ProcCodeRanges ProcCodeRanges=ProcCodeRanges.Get("");
	}

	public static class ArrivalGroupNotes {
		#region Rules (no database)
		///<summary>True when the appointment has an arrival time (Open Dental keeps the appointment's date with no time of day when there is none).</summary>
		public static bool HasArrivalTime(Appointment appointment) {
			return appointment.DateTimeArrived.Year>1880 && appointment.DateTimeArrived.TimeOfDay!=TimeSpan.Zero;
		}

		///<summary>True when the save marks the patient arrived: the appointment has an arrival time now and had none before (or is new).</summary>
		public static bool IsArrival(Appointment? appointmentOld,Appointment appointment) {
			return HasArrivalTime(appointment) && (appointmentOld==null || !HasArrivalTime(appointmentOld));
		}

		///<summary>An appointment that is a visit: scheduled, or complete (marked arrived and complete in one save). Not broken, planned, on the
		///unscheduled list or a patient note.</summary>
		public static bool IsVisit(ApptStatus apptStatus) {
			return apptStatus==ApptStatus.Scheduled || apptStatus==ApptStatus.Complete;
		}

		///<summary>The auto notes of the procedures, the codes in the order the appointment lists them: every auto note whose list takes a code, the
		///first time it comes up and never again; two auto notes that take one code in the order of their names.</summary>
		public static List<long> GetAutoNoteNums(IEnumerable<string> listProcCodesInOrder,IEnumerable<AutoNoteCodes> listAutoNoteCodes) {
			List<AutoNoteCodes> listByName=listAutoNoteCodes
				.OrderBy(x => x.AutoNoteName,StringComparer.OrdinalIgnoreCase)
				.ThenBy(x => x.AutoNoteNum)
				.ToList();
			List<long> listAutoNoteNums=new List<long>();
			foreach(string procCode in listProcCodesInOrder) {
				foreach(AutoNoteCodes autoNoteCodes in listByName) {
					if(!listAutoNoteNums.Contains(autoNoteCodes.AutoNoteNum) && autoNoteCodes.ProcCodeRanges.Contains(procCode)) {
						listAutoNoteNums.Add(autoNoteCodes.AutoNoteNum);
					}
				}
			}
			return listAutoNoteNums;
		}

		///<summary>The auto notes' texts, each on its own lines, in order.</summary>
		public static string GetText(IEnumerable<string> listMainTexts) {
			return string.Join("\r\n",listMainTexts.Select(x => (x??"").TrimEnd('\r','\n')).Where(x => x!=""));
		}
		#endregion Rules (no database)

		///<summary>Makes the visit's group note when the save marks the patient arrived (IsArrival). Called after the appointment is saved.</summary>
		public static void MakeIfArrived(Appointment? appointmentOld,Appointment appointment,long userNum) {
			Meth.NoCheckMiddleTierRole();
			if(appointment==null || appointment.AptNum==0 || !IsArrival(appointmentOld,appointment)) {
				return;
			}
			MakeForArrived(appointment.AptNum,userNum);
		}

		///<summary>The appointment's patient has arrived: the visit's group note gets the auto notes of its procedures, each once, and the procedures
		///are attached to it. The note is the visit's unsigned, unlocked group note of the appointment's date and clinic (PickGroupNote), else a new
		///one written by userNum. Nothing changes when the appointment is not a visit, no auto note's list takes its procedures, or its procedures
		///are already attached to a group note (the patient was marked arrived before, or staff made the note).</summary>
		public static void MakeForArrived(long aptNum,long userNum) {
			Meth.NoCheckMiddleTierRole();
			Appointment? appointment=Appointments.GetOneApt(aptNum);
			if(appointment==null || !IsVisit(appointment.AptStatus)) {
				return;
			}
			List<AutoNoteProcCode> listAutoNoteProcCodes=AutoNoteProcCodes.GetAll();
			if(listAutoNoteProcCodes.Count==0) {
				return;
			}
			List<Procedure> listProcedures=Procedures.GetProcsForSingle(aptNum,false).FindAll(x => x.ProcStatus!=ProcStat.D);
			if(listProcedures.Count==0) {
				return;
			}
			ProcedureLogic.SortProcedures(listProcedures);
			List<AutoNote> listAutoNotes=AutoNotes.GetDeepCopy();
			List<AutoNoteCodes> listAutoNoteCodes=new List<AutoNoteCodes>();
			foreach(AutoNoteProcCode autoNoteProcCode in listAutoNoteProcCodes) {
				AutoNote? autoNote=listAutoNotes.FirstOrDefault(x => x.AutoNoteNum==autoNoteProcCode.AutoNoteNum);
				if(autoNote==null) {
					continue;//an auto note deleted elsewhere: skipped
				}
				listAutoNoteCodes.Add(new AutoNoteCodes { AutoNoteNum=autoNote.AutoNoteNum,AutoNoteName=autoNote.AutoNoteName??"",
					ProcCodeRanges=ProcCodeRanges.Get(autoNoteProcCode.ProcCodes) });
			}
			List<long> listAutoNoteNums=GetAutoNoteNums(
				listProcedures.Select(x => ProcedureCodes.GetStringProcCode(x.CodeNum,doThrowIfMissing:false)),listAutoNoteCodes);
			if(listAutoNoteNums.Count==0) {
				return;
			}
			List<long> listProcNums=listProcedures.Select(x => x.ProcNum).ToList();
			List<ProcGroupItem> listProcGroupItems=ProcGroupItems.Refresh(appointment.PatNum);
			if(listProcGroupItems.Any(x => listProcNums.Contains(x.ProcNum))) {
				return;//once per visit
			}
			string text=GetText(listAutoNoteNums.Select(x => listAutoNotes.First(y => y.AutoNoteNum==x).MainText));
			DateTime dateVisit=appointment.AptDateTime.Date;
			long codeNumGroup=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
			List<long> listProcNumsGroup=Procedures.RefreshForProcCodeNums(appointment.PatNum,new List<long> { codeNumGroup })
				.Where(x => x.ProcDate.Date==dateVisit && x.ClinicNum==appointment.ClinicNum && x.ProcStatus==ProcStat.EC && !x.IsLocked)
				.Select(x => x.ProcNum).ToList();
			Procedure? procedureGroup=GroupNoteDefaultNotes.PickGroupNote(Procedures.GetManyProc(listProcNumsGroup,includeNote:true),dateVisit,
				appointment.ClinicNum,new List<long>());
			if(procedureGroup==null) {
				long provNum=appointment.ProvNum;
				if(provNum==0) {
					provNum=GroupNotes.GetDefaultProvNum(listProcedures,Userods.GetUser(userNum)?.ProvNum??0,PrefC.GetLong(PrefName.PracticeDefaultProv));
				}
				procedureGroup=GroupNoteDefaultNotes.NewGroupNote(appointment.PatNum,dateVisit,appointment.ClinicNum,provNum,userNum,codeNumGroup);
				procedureGroup.Note=GroupNoteDefaultNotes.Append(procedureGroup.Note,text);
				Procedures.Insert(procedureGroup);
			}
			else {
				ProcNotes.Insert(new ProcNote {
					PatNum=appointment.PatNum,
					ProcNum=procedureGroup.ProcNum,
					UserNum=userNum,
					Note=GroupNoteDefaultNotes.Append(procedureGroup.Note,text),
				});
			}
			foreach(Procedure procedure in listProcedures.Where(x => GroupNotes.GetAttachBlockReason(x)==null)) {
				ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procedure.ProcNum,GroupNum=procedureGroup.ProcNum });
			}
		}
	}
}

// PLAIN-READS (docs/port-notes/PLAIN-READS.md): procedures, with their newest note where it is asked for, and claim procedures, as the plain readers of Procedures and ClaimProcs read them from the database,
// here through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbProcNote=OpenPmsDentalBusiness.ProcNote;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class ProcedureRows {
		///<summary>Whether the plain readers of procedures ask the API.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadRouted(ApiArea.Procedures);
		}

		///<summary>Null when there is none.</summary>
		public static DbProcedure? Get(long procNum,bool hasNote) {
			DbProcedure? procedure=ApiRows.Get<DbProcedure>(procNum);
			if(procedure==null || !hasNote || !GetNewestNotes(new[] { procNum }).TryGetValue(procNum,out DbProcNote? procNote)) {
				return procedure;
			}
			//The second signature is not brought along, as from the database: whoever shows it reads the note itself.
			procedure.UserNum=procNote.UserNum;
			procedure.Note=procNote.Note;
			procedure.SigIsTopaz=procNote.SigIsTopaz;
			procedure.Signature=procNote.Signature;
			return procedure;
		}

		///<summary>In the order of their numbers, each once. The API's list has no deleted procedures; whoever is missing in it is asked for by its number, for an old row can still name one.</summary>
		public static List<DbProcedure> GetMany(IEnumerable<long> enumerableProcNums,bool hasNote) {
			List<long> listProcNums=enumerableProcNums.Where(x => x>0).Distinct().ToList();
			List<DbProcedure> listProcedures=ApiRows.GetMany<DbProcedure>(listProcNums);
			if(listProcedures.Count<listProcNums.Count) {
				HashSet<long> hashSetFound=listProcedures.Select(x => x.ProcNum).ToHashSet();
				listProcedures.AddRange(listProcNums.Where(x => !hashSetFound.Contains(x)).Select(ApiRows.Get<DbProcedure>).OfType<DbProcedure>());
				listProcedures=listProcedures.OrderBy(x => x.ProcNum).ToList();
			}
			if(!hasNote) {
				return listProcedures;
			}
			Dictionary<long,DbProcNote> dictProcNotes=GetNewestNotes(listProcedures.Select(x => x.ProcNum));
			foreach(DbProcedure procedure in listProcedures) {
				if(!dictProcNotes.TryGetValue(procedure.ProcNum,out DbProcNote? procNote) || procNote.Note=="") {
					continue;
				}
				procedure.UserNum=procNote.UserNum;
				procedure.Note=procNote.Note;
				procedure.SigIsTopaz=procNote.SigIsTopaz;
				procedure.Signature=procNote.Signature;
				procedure.UserNum2=procNote.UserNum2;
				procedure.SigIsTopaz2=procNote.SigIsTopaz2;
				procedure.Signature2=procNote.Signature2;
			}
			return listProcedures;
		}

		///<summary>By ProcNum. Notes saved in the same second are told apart by their numbers.</summary>
		private static Dictionary<long,DbProcNote> GetNewestNotes(IEnumerable<long> enumerableProcNums) {
			return ApiRows.List(new ProcNoteFilter { ProcNums=enumerableProcNums.ToList() }).GroupBy(x => x.ProcNum)
				.ToDictionary(x => x.Key,x => x.OrderByDescending(y => y.EntryDateTime).ThenByDescending(y => y.ProcNoteNum).First());
		}

		///<summary>Without deleted ones and without notes, by date.</summary>
		public static List<DbProcedure> GetOfPatient(long patNum) {
			return patNum<=0 ? new List<DbProcedure>() : ApiRows.List(new ProcedureFilter { PatNum=patNum }).FindAll(x => x.ProcStatus!=ProcStat.D).OrderBy(x => x.ProcDate).ThenBy(x => x.ProcNum).ToList();
		}

		///<summary>In the order in which they were entered. A deleted procedure is on no appointment.</summary>
		public static List<DbProcedure> GetOfAppointment(long aptNum,bool isPlanned) {
			if(aptNum<=0) {
				return new List<DbProcedure>();
			}
			return ApiRows.List(isPlanned ? new ProcedureFilter { PlannedAptNum=aptNum } : new ProcedureFilter { AptNum=aptNum }).OrderBy(x => x.ProcNum).ToList();
		}
	}
}

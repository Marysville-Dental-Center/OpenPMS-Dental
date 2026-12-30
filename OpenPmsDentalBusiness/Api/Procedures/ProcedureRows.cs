// PLAIN-READS (docs/port-notes/PLAIN-READS.md): procedures, with their newest note where it is asked for, and claim procedures, as the plain readers of Procedures and ClaimProcs read them from the database,
// here through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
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

		///<summary>The patient's group notes that are not deleted, each with the numbers of what is attached to it.</summary>
		public static List<ProcedureGroupNoteListItemsItem> GetGroupNotes(long patNum) {
			return patNum<=0 ? new List<ProcedureGroupNoteListItemsItem>() : ProcedureCalls.Send<ProcedureGroupNoteList>(new ApiCall(ApiOperations.ListProcedureGroupNotes) {
				Query=new[] { KeyValuePair.Create("PatNum",ProcedureCalls.ToText(patNum)) } }).Value!.Items;
		}

		///<summary>What is attached to them. The rows have no number of their own: the answer names the procedures only.</summary>
		public static List<ProcGroupItem> GetGroupItems(long patNum) {
			return ToGroupItems(GetGroupNotes(patNum));
		}

		public static List<ProcGroupItem> ToGroupItems(IEnumerable<ProcedureGroupNoteListItemsItem> enumerableGroupNotes) {
			return enumerableGroupNotes.SelectMany(x => x.ProcNums.Select(y => new ProcGroupItem { GroupNum=x.ProcNum,ProcNum=y })).ToList();
		}

		///<summary>Whether something of the patient's was completed, a broken or canceled visit aside.</summary>
		public static bool HasCompleted(long patNum) {
			List<long> listCodeNumsBroken=new[] { "D9986","D9987" }.Select(x => ProcedureCodes.GetCodeNum(x)).Where(x => x!=0).ToList();
			return patNum>0 && ApiRows.List(new ProcedureFilter { PatNum=patNum }).Exists(x => x.ProcStatus==ProcStat.C && x.CodeNum!=0 && !listCodeNumsBroken.Contains(x.CodeNum));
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
			if(hasNote) {
				PutNotes(listProcedures);
			}
			return listProcedures;
		}

		///<summary>Those of them whose lingual surface is a Class V. Throws ApiException when the answer does not say it of one that has a lingual surface.</summary>
		public static List<long> GetLingualClassV(IEnumerable<long> enumerableProcNums) {
			List<DbProcedure> listProcedures=GetMany(enumerableProcNums,hasNote:false);
			if(listProcedures.Exists(x => x.IsLingualClassV==null && x.Surf.Contains("L"))) {
				throw ApiRowValues.MakeInvalidAnswer(ApiRowTables.Get<DbProcedure>().List!.OperationId,nameof(DbProcedure.IsLingualClassV));//missing is not no
			}
			return listProcedures.FindAll(x => x.IsLingualClassV==true).ConvertAll(x => x.ProcNum);
		}

		///<summary>The completed ones of these days, without notes unless hasNote; hasGroupNotes: with the status of a group note (EC) too. No patients: of everybody. In the order of their numbers.</summary>
		public static List<DbProcedure> GetCompleted(DateTime dateStart,DateTime dateStop,IReadOnlyCollection<long>? listCodeNums,IReadOnlyCollection<long>? listPatNums,bool hasNote,bool hasGroupNotes) {
			if(dateStop.Year<1880 || dateStop.Date<dateStart.Date) {
				return new List<DbProcedure>();
			}
			ProcedureFilter MakeFilter(long? patNum) => new ProcedureFilter { PatNum=patNum,CodeNum=listCodeNums?.Count==1 ? listCodeNums.First() : (long?)null,
				ProcDateFrom=dateStart.Year<1880 ? (DateTime?)null : dateStart.Date,ProcDateTo=dateStop.Year>=9999 ? (DateTime?)null : dateStop.Date };
			//The list is asked for one patient or for all. The callers have one.
			List<DbProcedure> listProcedures=(listPatNums==null || listPatNums.Count==0 ? new[] { MakeFilter(null) } : listPatNums.Where(x => x>0).Distinct().Select(x => MakeFilter(x)))
				.SelectMany(x => ApiRows.List(x)).Where(x => (x.ProcStatus==ProcStat.C || (hasGroupNotes && x.ProcStatus==ProcStat.EC))
					&& (listCodeNums==null || listCodeNums.Count==0 || listCodeNums.Contains(x.CodeNum))).OrderBy(x => x.ProcNum).ToList();
			if(hasNote && listProcedures.Count>0) {
				PutNotes(listProcedures);
			}
			return listProcedures;
		}

		///<summary>The newest note of each, with both signatures; an empty one leaves the procedure as it is.</summary>
		private static void PutNotes(List<DbProcedure> listProcedures) {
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
		}

		///<summary>Whole, with its signatures. Null when there is none.</summary>
		public static DbProcNote? GetNewestNote(long procNum) {
			return procNum<=0 ? null : GetNewestNotes(new[] { procNum }).GetValueOrDefault(procNum);
		}

		///<summary>The newest that was saved from one moment up to the other, both included, for a procedure that is not deleted. Null when there is none.</summary>
		public static DbProcNote? GetNewestNoteOfPatient(long patNum,DateTime dateTimeStart,DateTime dateTimeEnd) {
			List<DbProcNote> listProcNotes=patNum<=0 ? new List<DbProcNote>() : ApiRows.List(new ProcNoteFilter { PatNum=patNum }).FindAll(x => x.EntryDateTime>=dateTimeStart && x.EntryDateTime<=dateTimeEnd);
			if(listProcNotes.Count==0) {
				return null;
			}
			HashSet<long> hashSetProcNums=GetOfPatient(patNum).Select(x => x.ProcNum).ToHashSet();
			return listProcNotes.Where(x => hashSetProcNums.Contains(x.ProcNum)).OrderByDescending(x => x.EntryDateTime).ThenByDescending(x => x.ProcNoteNum).FirstOrDefault();
		}

		///<summary>In the order in which they were saved.</summary>
		public static List<DbProcNote> GetNotes(long procNum) {
			return procNum<=0 ? new List<DbProcNote>() : ApiRows.List(new ProcNoteFilter { ProcNum=procNum }).OrderBy(x => x.ProcNoteNum).ToList();
		}

		///<summary>By ProcNum. Notes saved in the same second are told apart by their numbers.</summary>
		public static Dictionary<long,DbProcNote> GetNewestNotes(IEnumerable<long> enumerableProcNums) {
			return ApiRows.List(new ProcNoteFilter { ProcNums=enumerableProcNums.ToList() }).GroupBy(x => x.ProcNum)
				.ToDictionary(x => x.Key,x => x.OrderByDescending(y => y.EntryDateTime).ThenByDescending(y => y.ProcNoteNum).First());
		}

		///<summary>Without deleted ones and without notes, by date.</summary>
		public static List<DbProcedure> GetOfPatient(long patNum) {
			return patNum<=0 ? new List<DbProcedure>() : ApiRows.List(new ProcedureFilter { PatNum=patNum }).FindAll(x => x.ProcStatus!=ProcStat.D).OrderBy(x => x.ProcDate).ThenBy(x => x.ProcNum).ToList();
		}

		///<summary>On any of these appointments, planned ones too (AptNum or PlannedAptNum), in the order in which they were entered.</summary>
		public static List<DbProcedure> GetOfAppointments(IEnumerable<long> enumerableAptNums) {
			List<long> listAptNums=enumerableAptNums.Where(x => x>0).Distinct().ToList();
			return listAptNums.Count==0 ? new List<DbProcedure>() : ApiRows.List(new ProcedureFilter { AptNums=listAptNums }).OrderBy(x => x.ProcNum).ToList();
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

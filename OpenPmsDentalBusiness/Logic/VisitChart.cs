// SCRIBE-8 (docs/port-notes/SCRIBE-8.md, "Which day, and which note") and READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 8): what was charted for a patient on a day, with the group notes that belong to it, read
// together once. A patient can have two appointments in a day. What is charted for the other one is not the recorded visit's. What was planned at the visit for an appointment of another day is.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness {
	///<summary>For one question of the user's: nothing in it is read again.</summary>
	public sealed class VisitChart {
		private readonly Dictionary<long,Procedure> _dictProcedures;
		private readonly List<ProcGroupItem> _listProcGroupItems;
		private readonly Dictionary<long,DateTime> _dictAptDates;
		public long PatNum { get; }
		public DateTime Date { get; }
		///<summary>What was charted on the day, the group notes too, and nothing deleted.</summary>
		public IReadOnlyList<Procedure> ListProcedures { get; }

		///<summary>listProcedures: those of the day, the patient's group notes that one of them belongs to, and what is attached to all these, each with its newest note. listProcGroupItems: the patient's.
		///dictAptDates: when the appointments of the procedures are.</summary>
		public VisitChart(long patNum,DateTime date,IEnumerable<Procedure> listProcedures,List<ProcGroupItem> listProcGroupItems,Dictionary<long,DateTime> dictAptDates) {
			PatNum=patNum;
			Date=date.Date;
			_dictProcedures=listProcedures.Where(x => x.ProcStatus!=ProcStat.D).GroupBy(x => x.ProcNum).ToDictionary(x => x.Key,x => x.First());
			_listProcGroupItems=listProcGroupItems;
			_dictAptDates=dictAptDates;
			ListProcedures=_dictProcedures.Values.Where(x => x.PatNum==patNum && x.ProcDate.Date==Date && x.ProcStatus!=ProcStat.D).OrderBy(x => x.ProcNum).ToList();
		}

		///<summary>Five questions, however much was charted, from the database as through the API.</summary>
		public static VisitChart Read(long patNum,DateTime date) {
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Procedures)) {//READS-CLINICAL
				return ReadApi(patNum,date);
			}
			List<ProcGroupItem> listProcGroupItems=ProcGroupItems.Refresh(patNum);
			HashSet<long> hashSetProcNums=Procedures.GetProcsForPatByDate(patNum,date).Where(x => x.ProcDate.Date==date.Date).Select(x => x.ProcNum).ToHashSet();
			HashSet<long> hashSetGroupNums=listProcGroupItems.Where(x => hashSetProcNums.Contains(x.ProcNum) || hashSetProcNums.Contains(x.GroupNum)).Select(x => x.GroupNum).ToHashSet();
			List<Procedure> listProcedures=Procedures.GetManyProc(hashSetProcNums.Concat(hashSetGroupNums)
				.Concat(listProcGroupItems.Where(x => hashSetGroupNums.Contains(x.GroupNum)).Select(x => x.ProcNum)).Distinct().ToList(),includeNote:true);
			return new VisitChart(patNum,date,listProcedures,listProcGroupItems,Appointments.GetMultApts(listProcedures.Select(x => x.AptNum).Where(x => x!=0).Distinct().ToList())
				.ToDictionary(x => x.AptNum,x => x.AptDateTime));
		}

		private static VisitChart ReadApi(long patNum,DateTime date) {
			ApiCall apiCall=new ApiCall(ApiOperations.ListProcedureGroupNotes) { Query=new[] { KeyValuePair.Create("PatNum",patNum.ToString(System.Globalization.CultureInfo.InvariantCulture)) } };
			List<ProcedureGroupNoteListItemsItem> listGroupNotes=Api.Procs.ProcedureCalls.Send<ProcedureGroupNoteList>(apiCall).Value!.Items;
			List<ProcGroupItem> listProcGroupItems=listGroupNotes.SelectMany(x => x.ProcNums.Select(y => new ProcGroupItem { GroupNum=x.ProcNum,ProcNum=y })).ToList();
			List<Procedure> listProcedures=ApiRows.List(new ProcedureFilter { PatNum=patNum,ProcDate=date.Date });
			HashSet<long> hashSetProcNums=listProcedures.Select(x => x.ProcNum).ToHashSet();
			HashSet<long> hashSetGroupNums=listGroupNotes.Where(x => hashSetProcNums.Contains(x.ProcNum) || x.ProcNums.Exists(hashSetProcNums.Contains)).Select(x => x.ProcNum).ToHashSet();
			List<long> listProcNumsMore=hashSetGroupNums.Concat(listProcGroupItems.Where(x => hashSetGroupNums.Contains(x.GroupNum)).Select(x => x.ProcNum)).Distinct().Where(x => !hashSetProcNums.Contains(x)).ToList();
			if(listProcNumsMore.Count>0) {
				listProcedures.AddRange(ApiRows.GetMany<Procedure>(listProcNumsMore));
			}
			Procedures.FillNewestNotesApi(listProcedures);
			List<long> listAptNums=listProcedures.Select(x => x.AptNum).Where(x => x!=0).Distinct().ToList();
			return new VisitChart(patNum,date,listProcedures,listProcGroupItems,(listAptNums.Count==0 ? new List<Appointment>() : ApiRows.List(new AppointmentFilter { AptNums=listAptNums }))
				.ToDictionary(x => x.AptNum,x => x.AptDateTime));
		}

		///<summary>That of a procedure's day. Null when it is gone, deleted or not this patient's.</summary>
		public static VisitChart? ReadOf(long patNum,long procNum) {
			Procedure? procedure=procNum<=0 ? null : Procedures.GetManyProc(new List<long> { procNum },includeNote:false).FirstOrDefault();
			return procedure==null || procedure.ProcStatus==ProcStat.D || procedure.PatNum!=patNum ? null : Read(patNum,procedure.ProcDate);
		}

		///<summary>One of the day, or a group note or what is attached to it. Null when it is none of these, deleted or not the patient's.</summary>
		public Procedure? Get(long procNum) {
			return _dictProcedures.TryGetValue(procNum,out Procedure? procedure) && procedure.ProcStatus!=ProcStat.D && procedure.PatNum==PatNum ? procedure : null;
		}

		public bool IsInGroup(long procNum) {
			return _listProcGroupItems.Exists(x => x.ProcNum==procNum);
		}

		///<summary>The group notes that the procedure belongs to.</summary>
		public List<long> GetGroupNums(long procNum) {
			return _listProcGroupItems.Where(x => x.ProcNum==procNum).Select(x => x.GroupNum).Distinct().ToList();
		}

		///<summary>What is attached to a group note.</summary>
		public List<Procedure> GetAttached(long groupNum) {
			return _listProcGroupItems.Where(x => x.GroupNum==groupNum).Select(x => _dictProcedures.GetValueOrDefault(x.ProcNum)).Where(x => x!=null).Select(x => x!).ToList();
		}

		///<summary>Whether it was charted for another appointment of the day. aptNum: the visit's own, 0 when nothing is another's.</summary>
		public bool IsOthers(Procedure procedure,long aptNum) {
			return aptNum!=0 && procedure.AptNum!=0 && procedure.AptNum!=aptNum && _dictAptDates.TryGetValue(procedure.AptNum,out DateTime dateTimeApt) && dateTimeApt.Date==Date;
		}

		///<summary>A group note with something of the other appointment attached to it, and nothing of the visit's own.</summary>
		public bool IsOthersNote(long groupNum,long aptNum) {
			if(aptNum==0) {
				return false;
			}
			List<Procedure> listAttached=GetAttached(groupNum);
			return listAttached.Any(x => IsOthers(x,aptNum)) && !listAttached.Any(x => x.AptNum==aptNum);
		}
	}
}

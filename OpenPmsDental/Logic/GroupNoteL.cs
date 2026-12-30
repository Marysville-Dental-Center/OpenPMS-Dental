// Making a group note: the one way of the Chart's Group Note menu item and of Dictate in Edit Procedure (docs/specs/scribe-1-dictation.md, section 4).
// Insert and Kept are Open Dental's code, moved here from ControlChart.cs, and keep its license, the GNU General Public License, version 2 or later
// (NOTICE); the rest is licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDental {
	///<summary>Making a group note, the program's one way: the Chart's Group Note menu item, and Dictate in Edit Procedure (SCRIBE-1). The note is inserted
	///as new and shown in the Group Note window, which deletes it again when it is cancelled.</summary>
	public static class GroupNoteL {
		///<summary>The procedures of the visit of procedure, for its group note: the patient's completed ones of its date and clinic that can be attached
		///(GroupNoteDefaultNotes' visit), and procedure itself whatever its status, each with its newest note. aptNum: a recorded visit's, without what
		///belongs to another appointment of that day; 0 for all.</summary>
		public static List<Procedure> GetVisitProcedures(Procedure procedure,long aptNum=0) {
			return GetVisitProcedures(VisitChart.Read(procedure.PatNum,procedure.ProcDate),procedure,aptNum);
		}

		///<summary>The same of a day that is read already.</summary>
		public static List<Procedure> GetVisitProcedures(VisitChart visitChart,Procedure procedure,long aptNum) {
			return visitChart.ListProcedures.Where(x => x.ProcNum!=procedure.ProcNum && x.ClinicNum==procedure.ClinicNum && x.ProcStatus==ProcStat.C && GroupNotes.GetAttachBlockReason(x)==null
				&& !visitChart.IsOthers(x,aptNum)).Prepend(visitChart.Get(procedure.ProcNum)??Procedures.GetOneProc(procedure.ProcNum,true)).Where(x => x!=null && x.ProcNum!=0).ToList();
		}

		///<summary>Inserts a new group note with listProcedures attached. The caller has checked that each can be (GroupNotes.GetAttachBlockReason) and
		///shows it in the Group Note window.</summary>
		public static Procedure Insert(long patNum,List<Procedure> listProcedures,out List<ProcGroupItem> listProcGroupItems) {
			//25.1: the procedures can have any status, date, provider or clinic, and there may be none. The group note gets its own defaults.
			DateTime dateProc=GroupNotes.GetDefaultProcDate(listProcedures,DateTime.Today);
			long clinicNum=GroupNotes.GetDefaultClinicNum(listProcedures,Clinics.ClinicNum,PrefC.HasClinicsEnabled);
			long provNum=GroupNotes.GetDefaultProvNum(listProcedures,Security.CurUser.ProvNum,PrefC.GetLong(PrefName.PracticeDefaultProv));
			Procedure procedureGroup=new Procedure();
			procedureGroup.PatNum=patNum;
			procedureGroup.ProcStatus=ProcStat.EC;
			procedureGroup.DateEntryC=DateTime.Now;
			procedureGroup.ProcDate=dateProc;
			procedureGroup.ProvNum=provNum;
			procedureGroup.ClinicNum=clinicNum;//Will be 0 above if clinics disabled.
			procedureGroup.CodeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
			if(PrefC.GetBool(PrefName.ProcGroupNoteDoesAggregate)) {
				List<string> listProcNotes=new List<string>();
				for(int i=0;i<listProcedures.Count;i++) {
					Procedure procedure=listProcedures[i];
					if(!string.IsNullOrWhiteSpace(procedure.Note)) {
						listProcNotes.Add(procedure.Note);
					}
				}
				procedureGroup.Note=string.Join("\r\n",listProcNotes);
			}
			else {
				//group notes are special; they have a status of EC but still get their procedure notes populated.
				procedureGroup.Note=ProcCodeNotes.GetNote(procedureGroup.ProvNum,procedureGroup.CodeNum,procedureGroup.ProcStatus,true);
				if(!PrefC.GetBool(PrefName.ProcPromptForAutoNote)) {
					//Users do not want to be prompted for auto notes, so remove them all from the procedure note.
					procedureGroup.Note=Regex.Replace(procedureGroup.Note,@"\[\[.+?\]\]","");
				}
			}
			procedureGroup.IsNew=true;
			listProcGroupItems=new List<ProcGroupItem>();
			if(ProceduresArea.IsOn()) {//MA-ROUTE-PROC: stored by the window's Save, with its links
				ChartEntry.MakeUnsaved(procedureGroup);
				return procedureGroup;
			}
			Procedures.Insert(procedureGroup);
			ProcGroupItem procGroupItem;
			for(int i=0;i<listProcedures.Count;i++){
				procGroupItem=new ProcGroupItem();
				procGroupItem.ProcNum=listProcedures[i].ProcNum;
				procGroupItem.GroupNum=procedureGroup.ProcNum;
				ProcGroupItems.Insert(procGroupItem);
				listProcGroupItems.Add(procGroupItem);
			}
			return procedureGroup;
		}

		///<summary>The Group Note window was closed with OK: with ProcGroupNoteDoesAggregate on, the notes copied into the new group note leave their
		///procedures (unsigned notes only, of the procedures still attached).</summary>
		public static void Kept(Procedure procedureGroup,List<Procedure> listProcedures) {
			if(ProceduresArea.IsOn() || !PrefC.GetBool(PrefName.ProcGroupNoteDoesAggregate)) {//MA-ROUTE-PROC: the API empties them as it stores the group note
				return;
			}
			List<long> listProcNumsAttached=ProcGroupItems.GetForGroup(procedureGroup.ProcNum).Select(x => x.ProcNum).ToList();
			List<Procedure> listProceduresToUpdate=listProcedures.Where(x => !string.IsNullOrWhiteSpace(x.Note) && string.IsNullOrWhiteSpace(x.Signature)
				&& listProcNumsAttached.Contains(x.ProcNum)).ToList();
			for(int i=0;i<listProceduresToUpdate.Count;i++) {
				Procedure procedureOld=listProceduresToUpdate[i].Copy();
				Procedure procedureChanged=listProceduresToUpdate[i].Copy();
				procedureChanged.Note="";
				Procedures.Update(procedureChanged,procedureOld);
			}
		}
	}
}

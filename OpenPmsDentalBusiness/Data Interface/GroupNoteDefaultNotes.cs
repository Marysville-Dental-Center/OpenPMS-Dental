// FB-3g (docs/specs/fb3g-default-notes.md): a procedure code's default notes go into the visit's group note, never into the procedure. Every path
// that sets procedures complete calls AddForCompleted; no path writes a default note into a procedure any more.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public static class GroupNoteDefaultNotes {
		#region Rules (no database)
		///<summary>The text a procedure brings to its visit's group note when it is set complete: its treatment-planned default note, then its
		///completed default note, each on its own line. Auto Note prompts ([[...]]) are removed when the practice is not prompted for them. Empty when
		///the code has neither.</summary>
		public static string GetText(string noteTp,string noteCompleted,bool isPromptForAutoNote) {
			string text=Append(noteTp??"",noteCompleted??"");
			if(!isPromptForAutoNote) {
				text=Regex.Replace(text,@"\[\[.+?\]\]","");
			}
			return text.Trim('\r','\n');
		}

		///<summary>The note with the text added at its end on a new line; either may be empty.</summary>
		public static string Append(string note,string text) {
			if(string.IsNullOrEmpty(text)) {
				return note??"";
			}
			if(string.IsNullOrEmpty(note)) {
				return text;
			}
			return note+"\r\n"+text;
		}

		///<summary>True when the group note can take the texts: a group note (EC) that is not locked and signed by nobody. The program never
		///changes a signed note.</summary>
		public static bool CanTakeText(Procedure procedureGroup) {
			return procedureGroup.ProcStatus==ProcStat.EC && !procedureGroup.IsLocked
				&& string.IsNullOrEmpty(procedureGroup.Signature) && string.IsNullOrEmpty(procedureGroup.Signature2);
		}

		///<summary>The visit's group note that takes the texts, from the patient's group notes (with their newest notes): of the visit's date and
		///clinic, able to take text; one the procedures are already attached to first, else the newest. Null when there is none: one is made.</summary>
		public static Procedure? PickGroupNote(List<Procedure> listProceduresGroup,DateTime dateVisit,long clinicNum,List<long> listGroupNumsAttached) {
			List<Procedure> listCandidates=listProceduresGroup
				.Where(x => x.ProcDate.Date==dateVisit.Date && x.ClinicNum==clinicNum && CanTakeText(x))
				.OrderByDescending(x => listGroupNumsAttached.Contains(x.ProcNum))
				.ThenByDescending(x => x.ProcNum)
				.ToList();
			return listCandidates.FirstOrDefault();
		}

		///<summary>The procedures the visit's group note takes (AUTONOTE-PROCS, owner 2026-12-21): those that brought a text, and every other
		///procedure completed at the visit (the patient's, of its date and clinic) that is in no group note yet, so the note's Completed Procedures
		///prompt lists the whole visit. Those already attached to it are left out. In the order entered.</summary>
		public static List<long> GetProcNumsToAttach(List<Procedure> listProceduresPatient,DateTime dateVisit,long clinicNum,List<long> listProcNumsText,
			List<ProcGroupItem> listProcGroupItems,long groupNum,long codeNumGroup)
		{
			List<long> listProcNumsInGroups=listProcGroupItems.Select(x => x.ProcNum).ToList();
			List<long> listProcNumsVisit=listProceduresPatient
				.Where(x => x.ProcStatus==ProcStat.C && x.ProcDate.Date==dateVisit.Date && x.ClinicNum==clinicNum && x.CodeNum!=codeNumGroup
					&& !listProcNumsInGroups.Contains(x.ProcNum))
				.Select(x => x.ProcNum).ToList();
			List<long> listProcNumsAttached=listProcGroupItems.Where(x => x.GroupNum==groupNum).Select(x => x.ProcNum).ToList();
			return listProcNumsText.Union(listProcNumsVisit)
				.Where(x => !listProcNumsAttached.Contains(x))
				.Distinct().OrderBy(x => x).ToList();
		}
		#endregion Rules (no database)

		///<summary>The text the procedure brings to its visit's group note (GetText), its provider's own default notes first.</summary>
		public static string GetText(Procedure procedure) {
			Meth.NoCheckMiddleTierRole();
			return GetText(ProcCodeNotes.GetNote(procedure.ProvNum,procedure.CodeNum,ProcStat.TP),
				ProcCodeNotes.GetNote(procedure.ProvNum,procedure.CodeNum,ProcStat.C),PrefC.GetBool(PrefName.ProcPromptForAutoNote));
		}

		///<summary>Puts the default notes of procedures just set complete into their visits' group notes. A visit is a patient's procedures of one
		///date and clinic. Its group note is taken by PickGroupNote, or made as the Chart's Group Note menu item makes one; the procedure is attached
		///to it and its text added at the end, and the visit's other completed procedures in no group note are attached too (GetProcNumsToAttach).
		///A visit whose codes have no default note gets no group note. Called after the procedures are saved complete.</summary>
		public static void AddForCompleted(List<Procedure> listProcedures,long userNum) {
			Meth.NoCheckMiddleTierRole();
			AddDefaultNotes(listProcedures,userNum);
			//AUTONOTE-PROCS: the Completed Procedures prompt waiting in the group notes these procedures are attached to (a default note may just
			//have brought it, and attached them) is filled now.
			AutoNoteProcedures.FillForCompleted(listProcedures.FindAll(x => x.ProcStatus==ProcStat.C),userNum);
		}

		private static void AddDefaultNotes(List<Procedure> listProcedures,long userNum) {
			List<(Procedure procedure,string text)> listTexts=listProcedures
				.Where(x => x.ProcStatus==ProcStat.C)
				.Select(x => (procedure:x,text:GetText(x)))
				.Where(x => x.text!="")
				.ToList();
			if(listTexts.Count==0) {
				return;
			}
			long codeNumGroup=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
			foreach(IGrouping<(long patNum,DateTime date,long clinicNum),(Procedure procedure,string text)> grouping
				in listTexts.GroupBy(x => (x.procedure.PatNum,x.procedure.ProcDate.Date,x.procedure.ClinicNum)))
			{
				AddForVisit(grouping.Key.patNum,grouping.Key.date,grouping.Key.clinicNum,grouping.ToList(),codeNumGroup,userNum);
			}
		}

		///<summary>A new group note of the visit, not yet inserted, as the Group Note menu item starts one: the group note code's own default note
		///in it (its Auto Note prompts removed when the practice is not prompted for them). Also used for the note made on arrival
		///(ArrivalGroupNotes).</summary>
		public static Procedure NewGroupNote(long patNum,DateTime dateVisit,long clinicNum,long provNum,long userNum,long codeNumGroup) {
			Meth.NoCheckMiddleTierRole();
			Procedure procedureGroup=new Procedure {
				PatNum=patNum,
				ProcStatus=ProcStat.EC,
				DateEntryC=DateTime.Now,
				ProcDate=dateVisit,
				ProvNum=provNum,
				ClinicNum=clinicNum,
				CodeNum=codeNumGroup,
				UserNum=userNum,
			};
			string noteGroupCode=ProcCodeNotes.GetNote(procedureGroup.ProvNum,codeNumGroup,ProcStat.EC,true);
			if(!PrefC.GetBool(PrefName.ProcPromptForAutoNote)) {
				noteGroupCode=Regex.Replace(noteGroupCode,@"\[\[.+?\]\]","");
			}
			procedureGroup.Note=noteGroupCode;
			return procedureGroup;
		}

		private static void AddForVisit(long patNum,DateTime dateVisit,long clinicNum,List<(Procedure procedure,string text)> listTexts,
			long codeNumGroup,long userNum)
		{
			List<long> listProcNumsGroup=Procedures.RefreshForProcCodeNums(patNum,new List<long> { codeNumGroup })
				.Where(x => x.ProcDate.Date==dateVisit && x.ClinicNum==clinicNum && x.ProcStatus==ProcStat.EC && !x.IsLocked)
				.Select(x => x.ProcNum).ToList();
			List<Procedure> listProceduresGroup=Procedures.GetManyProc(listProcNumsGroup,includeNote:true);
			List<long> listProcNumsDone=listTexts.Select(x => x.procedure.ProcNum).ToList();
			List<ProcGroupItem> listProcGroupItems=ProcGroupItems.Refresh(patNum);
			List<long> listGroupNumsAttached=listProcGroupItems.Where(x => listProcNumsDone.Contains(x.ProcNum)).Select(x => x.GroupNum).Distinct().ToList();
			Procedure? procedureGroup=PickGroupNote(listProceduresGroup,dateVisit,clinicNum,listGroupNumsAttached);
			string text=string.Join("\r\n",listTexts.Select(x => x.text));
			if(procedureGroup==null) {
				List<Procedure> listProceduresVisit=listTexts.Select(x => x.procedure).ToList();
				procedureGroup=NewGroupNote(patNum,dateVisit,clinicNum,
					GroupNotes.GetDefaultProvNum(listProceduresVisit,Userods.GetUser(userNum)?.ProvNum??0,PrefC.GetLong(PrefName.PracticeDefaultProv)),userNum,codeNumGroup);
				procedureGroup.Note=Append(procedureGroup.Note,text);
				Procedures.Insert(procedureGroup);
			}
			else {
				ProcNotes.Insert(new ProcNote {
					PatNum=patNum,
					ProcNum=procedureGroup.ProcNum,
					UserNum=userNum,
					Note=Append(procedureGroup.Note,text),
				});
			}
			List<long> listProcNumsToAttach=GetProcNumsToAttach(Procedures.Refresh(patNum),dateVisit,clinicNum,listProcNumsDone,listProcGroupItems,
				procedureGroup.ProcNum,codeNumGroup);
			foreach(long procNum in listProcNumsToAttach) {
				ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procNum,GroupNum=procedureGroup.ProcNum });
			}
		}
	}
}

// AUTONOTE-PROCS (docs/specs/autonote-completed-procedures.md): the built-in Completed Procedures auto note prompt. It is not an autonotecontrol
// row; the program knows it by its name. It is filled with one line per completed procedure attached to the note, as an appointment's procedure
// text writes each ("#4-MO-CompP2"): when the auto note is composed, when the note is saved, and when the procedures are set complete.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDentalBusiness {
	public static class AutoNoteProcedures {
		///<summary>The prompt's name, as Available Prompts lists it and the auto note's text names it.</summary>
		public const string PROMPT_NAME="Completed Procedures";

		#region Rules (no database)
		///<summary>The prompt as Insert puts it into an auto note's text: [Prompt:"Completed Procedures"].</summary>
		public static string GetPromptText() {
			return "[Prompt:\""+PROMPT_NAME+"\"]";
		}

		///<summary>True when the note holds the prompt.</summary>
		public static bool HasPrompt(string? note) {
			return !string.IsNullOrEmpty(note) && note.Contains(GetPromptText(),StringComparison.Ordinal);
		}

		///<summary>The note with each prompt replaced by the lines, one per line; the text around it is kept. Unchanged when there are no lines
		///(the prompt waits for a completed procedure).</summary>
		public static string Fill(string note,List<string> listLines) {
			if(!HasPrompt(note) || listLines.Count==0) {
				return note??"";
			}
			return note.Replace(GetPromptText(),string.Join("\r\n",listLines),StringComparison.Ordinal);
		}

		///<summary>The note without the prompt: a note that is not a procedure's has no procedures to list.</summary>
		public static string Remove(string note) {
			if(!HasPrompt(note)) {
				return note??"";
			}
			return note.Replace(GetPromptText(),"",StringComparison.Ordinal);
		}

		///<summary>The lines of the procedures: the completed ones (status C), in the order they were entered, each as getLine writes it.</summary>
		public static List<string> GetLines(List<Procedure> listProcedures,Func<Procedure,string> getLine) {
			return listProcedures
				.Where(x => x.ProcStatus==ProcStat.C)
				.GroupBy(x => x.ProcNum).Select(x => x.First())
				.OrderBy(x => x.ProcNum)
				.Select(getLine)
				.Where(x => !string.IsNullOrEmpty(x))
				.ToList();
		}

		///<summary>The note's prompt filled from its procedures: removed when listProcedures is null (not a procedure's note), filled with the
		///completed ones, else left. isBuiltIn false (the practice has its own prompt of this name) leaves the note to that prompt.</summary>
		public static string Fill(string note,List<Procedure>? listProcedures,bool isBuiltIn,Func<Procedure,string> getLine) {
			if(!isBuiltIn || !HasPrompt(note)) {
				return note??"";
			}
			if(listProcedures==null) {
				return Remove(note);
			}
			return Fill(note,GetLines(listProcedures,getLine));
		}
		#endregion Rules (no database)

		///<summary>True when the prompt is the built-in one: the practice has no prompt of its own with this name.</summary>
		public static bool IsBuiltIn() {
			Meth.NoCheckMiddleTierRole();
			return AutoNoteControls.GetByDescript(PROMPT_NAME)==null;
		}

		///<summary>One procedure as an appointment's procedure text shows it ("#4-MO-CompP2").</summary>
		public static string GetLine(Procedure procedure) {
			Meth.NoCheckMiddleTierRole();
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
			return Appointments.GetProcDescriptOne(procedure,procedureCode);
		}

		///<summary>The note's prompt filled from its procedures (null: not a procedure's note, the prompt removed).</summary>
		public static string FillForProcedures(string note,List<Procedure>? listProcedures) {
			Meth.NoCheckMiddleTierRole();
			if(!HasPrompt(note)) {
				return note??"";
			}
			return Fill(note,listProcedures,IsBuiltIn(),GetLine);
		}

		///<summary>The procedures attached to the note of procNumNote: a group note's procedures, else the procedure itself, as saved.</summary>
		public static List<Procedure> GetProceduresForNote(long procNumNote) {
			Meth.NoCheckMiddleTierRole();
			Procedure? procedure=Procedures.GetManyProc(new List<long> { procNumNote },includeNote:false).FirstOrDefault();
			if(procedure==null) {
				return new List<Procedure>();
			}
			if(procedure.CodeNum!=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode)) {
				return new List<Procedure> { procedure };
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Procedures)) {//READS-CLINICAL: the answer for the group note has what is attached to it
				GroupNoteQuestion groupNoteQuestion=new GroupNoteQuestion(procNumNote,procedure.PatNum);
				return new GroupNoteData(groupNoteQuestion,ProcedureCalls.GetSession().Send<JsonObject>(groupNoteQuestion.MakeCall()).Value!).ListProcedures;
			}
			List<long> listProcNums=ProcGroupItems.GetForGroup(procNumNote).Select(x => x.ProcNum).ToList();
			if(listProcNums.Count==0) {
				return new List<Procedure>();
			}
			return Procedures.GetManyProc(listProcNums,includeNote:false);
		}

		///<summary>The prompt waiting in the group notes the procedures just set complete are attached to is filled, written as a new note revision
		///by userNum. A signed or locked note is never changed (GroupNoteDefaultNotes.CanTakeText). Called after the procedures are saved complete.</summary>
		public static void FillForCompleted(List<Procedure> listProceduresCompleted,long userNum) {
			Meth.NoCheckMiddleTierRole();
			if(listProceduresCompleted.Count==0 || !IsBuiltIn()) {
				return;
			}
			foreach(long patNum in listProceduresCompleted.Select(x => x.PatNum).Distinct()) {
				List<long> listProcNumsDone=listProceduresCompleted.Where(x => x.PatNum==patNum).Select(x => x.ProcNum).ToList();
				List<ProcGroupItem> listProcGroupItems=ProcGroupItems.Refresh(patNum);
				List<long> listGroupNums=listProcGroupItems.Where(x => listProcNumsDone.Contains(x.ProcNum)).Select(x => x.GroupNum).Distinct().ToList();
				if(listGroupNums.Count==0) {
					continue;
				}
				List<Procedure> listProceduresGroup=Procedures.GetManyProc(listGroupNums,includeNote:true);
				for(int i=0;i<listProceduresGroup.Count;i++) {
					Procedure procedureGroup=listProceduresGroup[i];
					if(!HasPrompt(procedureGroup.Note) || !GroupNoteDefaultNotes.CanTakeText(procedureGroup)) {
						continue;
					}
					List<long> listProcNumsAttached=listProcGroupItems.Where(x => x.GroupNum==procedureGroup.ProcNum).Select(x => x.ProcNum).ToList();
					List<Procedure> listProceduresAttached=Procedures.GetManyProc(listProcNumsAttached,includeNote:false);
					string note=Fill(procedureGroup.Note,GetLines(listProceduresAttached,GetLine));
					if(note==procedureGroup.Note) {
						continue;
					}
					ProcNotes.Insert(new ProcNote {
						PatNum=procedureGroup.PatNum,
						ProcNum=procedureGroup.ProcNum,
						UserNum=userNum,
						Note=note,
					});
				}
			}
		}
	}
}

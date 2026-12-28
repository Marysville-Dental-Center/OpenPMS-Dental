// READS-TASKS, piece B5 (docs/port-notes/READS-TASKS.md, section 3): a found task as the windows show it: Task Search and the tasks of an appointment, whether the tasks came from the database or from the
// OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;

namespace OpenPmsDentalBusiness {
	public sealed class TaskSearchTable {
		private readonly Lazy<(int text,int textDone)> _lazyColors=new Lazy<(int,int)>(() => {
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ProgNoteColors,true);
			return (Defs.GetColor(DefCat.ProgNoteColors,listDefs[18].DefNum).ToArgb(),//18="Patient Note Text"
				Defs.GetColor(DefCat.ProgNoteColors,listDefs[20].DefNum).ToArgb());//20="Completed Pt Note Text"
		});
		public DataTable Table { get; }=new DataTable();

		public TaskSearchTable() {
			foreach(string name in new[] { "description","note","PatNum","procTime","dateCreate","dateComplete","TaskNum","color" }) {
				Table.Columns.Add(new DataColumn(name));
			}
		}

		///<summary>taskListPath: "Office/Front desk". listTaskNotes: those of this task that are shown, the oldest first.</summary>
		public void Add(Task task,string taskListPath,IEnumerable<TaskNote> listTaskNotes) {
			DataRow row=Table.NewRow();
			string text="";
			if(task.TaskStatus==TaskStatusEnum.Done) {
				row["color"]=_lazyColors.Value.textDone;
				text+=Lans.g("TaskSearch","Completed")+" ";
			}
			else {
				row["color"]=_lazyColors.Value.text;
			}
			row["description"]=text+(task.TaskListNum==0 ? Lans.g("TaskSearch","Not in list") : Lans.g("TaskSearch","In List")+": "+taskListPath);
			text="";
			if(!task.Descript.StartsWith("==",StringComparison.Ordinal) && task.UserNum!=0) {
				text+=Userods.GetName(task.UserNum)+" - ";
			}
			text+=task.Descript;
			foreach(TaskNote taskNote in listTaskNotes) {
				text+="\r\n"//even on the first loop
					+"=="+Userods.GetName(taskNote.UserNum)+" - "
					+taskNote.DateTimeNote.ToShortDateString()+" "
					+taskNote.DateTimeNote.ToShortTimeString()
					+" - "+taskNote.Note;
			}
			row["note"]=text;
			if(task.ObjectType==TaskObjectType.Patient) {
				row["PatNum"]=task.KeyNum;
			}
			if(task.DateTask.Year>1880) {//check if due date set for task or note
				row["dateCreate"]=task.DateTask.ToString(Lans.GetShortDateTimeFormat());
			}
			else if(task.DateTimeOriginal.Year>1880) {
				row["dateCreate"]=task.DateTimeOriginal.ToShortDateString();
			}
			if(task.DateTask.TimeOfDay!=TimeSpan.Zero) {
				row["procTime"]=task.DateTask.ToString("h:mm")+task.DateTask.ToString("%t").ToLower();
			}
			else if(task.DateTimeEntry.TimeOfDay!=TimeSpan.Zero) {
				row["procTime"]=task.DateTimeEntry.ToString("h:mm")+task.DateTimeEntry.ToString("%t").ToLower();
			}
			if(task.DateTimeFinished.Year>1880) {
				row["dateComplete"]=task.DateTimeFinished.ToString(Lans.GetShortDateTimeFormat());
			}
			row["TaskNum"]=task.TaskNum;
			Table.Rows.Add(row);
		}
	}
}

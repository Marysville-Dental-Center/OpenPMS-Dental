// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, 3.3 and 4.3): a task's note saved through the OpenPMS API, or given back to the window of a new task, which saves it with
// the task.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class FormTaskNoteEdit {
		///<summary>The notes of a new task that is not stored yet; null for a stored one.</summary>
		public List<TaskNote>? ListTaskNotesPending { get; set; }
		///<summary>The task was done when its window opened: the note leaves it so, and that window opens it again as it closes.</summary>
		public bool IsTaskDone { get; set; }
		///<summary>Started by Send to Me and Go To, which the security log says.</summary>
		public bool IsReturnedCall { get; set; }
		///<summary>What the API answered; null for a note that waits with its new task.</summary>
		public TaskAnswer? AnswerSaved { get; private set; }

		private void Routed_Close(DialogResult dialogResult) {
			DialogResult=dialogResult;
			Close();//Needed because the window is called as a non-modal window.
		}

		///<summary>dateTimeNoteOld: the note's time as it was loaded.</summary>
		private void Routed_Save(DateTime dateTimeNoteOld) {
			TaskNote taskNoteOld=TaskNoteCur.Copy();
			taskNoteOld.DateTimeNote=dateTimeNoteOld;
			string note=GetNoteStored();
			if(!TaskNoteCur.IsNew && note==taskNoteOld.Note && TaskNoteCur.DateTimeNote==dateTimeNoteOld) {
				Routed_Close(DialogResult.Cancel);
				return;
			}
			TaskNoteCur.Note=note;
			if(ListTaskNotesPending!=null) {
				if(TaskNoteCur.IsNew) {
					TaskNoteCur.IsNew=false;
					ListTaskNotesPending.Add(TaskNoteCur);
				}
				Routed_Close(DialogResult.OK);
				return;
			}
			if(!SetupListsL.TrySave(() => AnswerSaved=TaskNoteCur.IsNew ? TaskSaves.AddNote(TaskNoteCur,IsReturnedCall,IsTaskDone) : TaskSaves.UpdateNote(TaskNoteCur,taskNoteOld,IsTaskDone),
				TaskNoteCur,taskNoteOld))
			{
				return;
			}
			Routed_Close(DialogResult.OK);
		}

		private void Routed_Delete() {
			if(ListTaskNotesPending!=null) {
				ListTaskNotesPending.Remove(TaskNoteCur);
			}
			else if(!SetupListsL.TrySave(() => AnswerSaved=TaskSaves.DeleteNote(TaskNoteCur,IsTaskDone))) {
				return;
			}
			Routed_Close(DialogResult.OK);
		}
	}
}

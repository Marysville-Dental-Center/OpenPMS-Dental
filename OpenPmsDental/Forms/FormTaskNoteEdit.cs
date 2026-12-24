using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class FormTaskNoteEdit:FormODBase {
		public TaskNote TaskNoteCur;
		///<summary>NAMES-2 (record-names-2.md, section 5.5, choice A): the note box shows the records it names by name and saves their references.</summary>
		private StoredTextBoxBinding _storedTextBoxBindingNote;

		public FormTaskNoteEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormTaskNoteEdit_Load(object sender,EventArgs e) {
			textDateTime.Text=TaskNoteCur.DateTimeNote.ToString();
			textUser.Text=Userods.GetName(TaskNoteCur.UserNum);
			//NAMES-2 (record-names-2.md, section 5.5, choice A): the note shows the records it names by name and saves their references.
			_storedTextBoxBindingNote??=new StoredTextBoxBinding(textNote);
			StoredTextNamer storedTextNamer=new StoredTextNamer();
			storedTextNamer.IsShowingPaymentNums=StoredTextNamer.GetIsShowingPaymentNums();
			_storedTextBoxBindingNote.SetStored(TaskNoteCur.Note,storedTextNamer);
			textNote.Select(textNote.TextLength,0);
			this.Top+=150;
			if(TaskNoteCur.IsNew) {
				textDateTime.ReadOnly=true;
				butSave.Enabled=true;
			}
			else if(!Security.IsAuthorized(EnumPermType.TaskNoteEdit)) {//Tasknotes are not editable unless user has TaskNoteEdit permission.
				butSave.Enabled=false;
			}
			if(!Security.IsAuthorized(EnumPermType.TaskDelete,true)) {//Tasknotes are not deletable unless user has TaskDelete  permission.
				butDelete.Enabled=false;
			}
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")) {
				return;
			}
			if(TaskNoteCur.IsNew) {
				DialogResult=DialogResult.Cancel;
				Close();//Needed because the window is called as a non-modal window.
				return;
			}
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS
				Routed_Delete();
				return;
			}
			TaskNotes.Delete(TaskNoteCur.TaskNoteNum);
			DialogResult=DialogResult.OK;
			Tasks.TaskEditCreateLog(EnumPermType.TaskDelete,Lan.g(this,"Deleted note from task"),Tasks.GetOne(TaskNoteCur.TaskNum));
			Close();//Needed because the window is called as a non-modal window.
		}

		private void butAutoNote_Click(object sender,EventArgs e) {
			FrmAutoNoteCompose frmAutoNoteCompose=new FrmAutoNoteCompose();
			frmAutoNoteCompose.ShowDialog();
			if(frmAutoNoteCompose.IsDialogOK){
				StoredTextNamer storedTextNamer=new StoredTextNamer();
				storedTextNamer.IsShowingPaymentNums=StoredTextNamer.GetIsShowingPaymentNums();
				_storedTextBoxBindingNote.SetStored(GetNoteStored()+frmAutoNoteCompose.StrCompletedNote,storedTextNamer);
			}
		}

		///<summary>NAMES-2: the note as it is saved, each name the box shows back as its record's reference.</summary>
		private string GetNoteStored() {
			return _storedTextBoxBindingNote==null ? textNote.Text : _storedTextBoxBindingNote.GetStored();
		}


		private void butSave_Click(object sender,EventArgs e) {
			if(GetNoteStored()=="") {
				MsgBox.Show(this,"Please enter a note, or delete this entry.");
				return;
			}
			if(ListTaskNotesPending==null && Tasks.IsTaskDeleted(TaskNoteCur.TaskNum)) { //If this is for a new task we do have a valid TaskNum because of pre-insert
				MsgBox.Show(this,"The task for this note was deleted.");
				return;//Don't allow user to create orphaned notes, or try to edit a tasknote that was probably deleted too.
			}
			//We need the old datetime to check if the user made any changes.  We overrite TaskNoteCur's date time below so need to get it here.
			DateTime dateTimeNoteOld=TaskNoteCur.DateTimeNote;
			try {
				TaskNoteCur.DateTimeNote=DateTime.Parse(textDateTime.Text);
			}
			catch{
				MsgBox.Show(this,"Please fix date.");
				return;
			}
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS
				Routed_Save(dateTimeNoteOld);
				return;
			}
			if(TaskNoteCur.IsNew) {
				TaskNoteCur.Note=GetNoteStored();
				TaskNotes.Insert(TaskNoteCur);
				Tasks.TaskEditCreateLog(EnumPermType.TaskNoteEdit,Lan.g(this,"Added task note"),Tasks.GetOne(TaskNoteCur.TaskNum));
				DialogResult=DialogResult.OK;
				Close();//Needed because the window is called as a non-modal window.
				return;
			}
			if(TaskNoteCur.Note!=GetNoteStored() || dateTimeNoteOld!=TaskNoteCur.DateTimeNote) {
				TaskNoteCur.Note=GetNoteStored();
				TaskNotes.Update(TaskNoteCur);
				Tasks.TaskEditCreateLog(EnumPermType.TaskNoteEdit,Lan.g(this,"Task note changed"),Tasks.GetOne(TaskNoteCur.TaskNum));
				DialogResult=DialogResult.OK;
				Close();//Needed because the window is called as a non-modal window.
				return;
			}
			//Intentionally blank, user opened an existing task note and did not change the note but clicked OK.
			//This is effectively equivilent to a Cancel click
			DialogResult=DialogResult.Cancel;
			Close();//Needed because the window is called as a non-modal window.
		}

	}
}
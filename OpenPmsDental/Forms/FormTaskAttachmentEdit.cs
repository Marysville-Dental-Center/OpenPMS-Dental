using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class FormTaskAttachmentEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>Stores the task that the attachment belongs to or will belong to.</summary>
		private Task _task;
		///<summary>Stores the document if one current is linked to the attachment or one is imported to the attachment.</summary>
		private Document _document;
		///<summary>The attachment as the window loaded it.</summary>
		private TaskAttachment _taskAttachmentOld;
		///<summary>This attachment object must be set before the constructor is called. If adding a new attachment, set IsNew flag to true. If editing existing attachments, just 
		///set this field to the attachment that will be edited.</summary>
		public TaskAttachment TaskAttachmentCur;
		///<summary>MA-ROUTE-TASKS: a new task that is not stored yet keeps its attachments; null for a stored one.</summary>
		public TaskPending Pending;
		///<summary>READS-TASKS B4: the task as it is read through the OpenPMS API; null when the database is read, or the task is new.</summary>
		public TaskEditScreen TaskEditScreenCur;
		/// <summary>If set true, editing the attachment will be disabled. </summary>
		public bool IsReadOnly=false;

		public FormTaskAttachmentEdit(Task task) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<TaskAttachment>(textDescription,nameof(TaskAttachment.Description));
			_textLimits.Set<TaskAttachment>(textValue,nameof(TaskAttachment.TextValue));
			Lan.F(this);
			_task=task;
		}

		private void FormTaskAttachmentEdit_Load(object sender,EventArgs e) {
			//Half filled, Save would store the empty text over the one that is there.
			if(!TaskSideWindows.TryRead(this,FillWindow)) {
				DialogResult=DialogResult.Cancel;
				if(!Modal) {
					OpeningWindow.CloseLater(this);//still loading
				}
			}
		}

		private void FillWindow() {
			_taskAttachmentOld=TaskAttachmentCur.Copy();
			if(!CanEditAttachments()) {
				DisableAllExcept(textValue);
				textValue.ReadOnly=true;
			}
			if(TaskAttachmentCur.DocNum==0) {
				butViewDoc.Enabled=false;
			}
			else {
				butViewDoc.Enabled=true;
			}
			FillFields();
		}

		///<summary>NAMES-2 (record-names-2.md, section 6.1): the image by its date (its description is in the Description box), not its number.</summary>
		private static string GetImageText(Document document) {
			return document==null ? "" : document.DateCreated.ToShortDateString();
		}

		///<summary>READS-IMAGES: the image is chosen for this task, whose patient KeyNum is.</summary>
		private ImageAccess GetAccess() {
			return new ImageAccess(ImageChosenFor.Task,_task.KeyNum,Pending==null ? _task.TaskNum : 0);
		}

		private Document ReadDocument(long docNum) {
			using IDisposable access=ImageAccess.Use(GetAccess());
			return ImageRecords.GetDocument(docNum,_task.KeyNum);
		}

		///<summary>READS-IMAGES: the date comes with the answer.</summary>
		private async void FillDocumentRouted() {
			long docNum=TaskAttachmentCur.DocNum;
			(Document document,string textFailed)=await ImageSaveL.TryReadAsync(() => ReadDocument(docNum));
			if(IsDisposed || TaskAttachmentCur.DocNum!=docNum || _document!=null) {//closed, or another one was chosen meanwhile
				return;
			}
			_document=document;
			if(textFailed!="") {
				textDocNum.Text=Lan.g(this,"Cannot be shown now.");
				return;
			}
			textDocNum.Text=GetImageText(document);
			if(document==null) {
				MsgBox.Show(this,"Document could not be found.");
			}
		}

		private void FillFields() {
			if(!TaskAttachmentCur.IsNew) {
				if(TaskAttachmentCur.DocNum>0 && ImageFiles.IsOn) {
					FillDocumentRouted();
				}
				else if(TaskAttachmentCur.DocNum>0) {
					_document=Documents.GetByNum(TaskAttachmentCur.DocNum);
					if(_document!=null) { 
						textDocNum.Text=GetImageText(_document);
					}
					else {
						MsgBox.Show(this,"Document could not be found.");
					}
				}
			}
			textTaskNum.Text=Pending==null ? _task.TaskNum.ToString() : "";
			textDescription.Text=TaskAttachmentCur.Description;
			textValue.Text=TaskAttachmentCur.TextValue;
			if(IsReadOnly) {
				SetReadOnly();
			}
		}

		/// <summary>Disables all UI elements that alter the task.</summary>
		private void SetReadOnly() {
			butDelete.Enabled=false;
			butImport.Enabled=false;
			butAttach.Enabled=false;
			butSave.Enabled=false;
			textDescription.Enabled=false;
			textValue.Enabled=false;
		}

		private void butAttach_Click(object sender,EventArgs e) {
			using FormImagePickerPatient formImagePickerPatient=new FormImagePickerPatient();
			formImagePickerPatient.DoBlockMountSelection=true;
			//KeyNum must be the PatNum due to validation in FormTaskAttachments
			formImagePickerPatient.PatientCur=Patients.GetPat(_task.KeyNum);
			formImagePickerPatient.Access=GetAccess();
			if(formImagePickerPatient.ShowDialog()!=DialogResult.OK) {
				return;
			}
			Document document=null;
			if(!ImageSaveL.TryRead(() => document=ReadDocument(formImagePickerPatient.DocNumSelected))) {
				return;
			}
			if(document==null) {
				MsgBox.Show(this,"Document could not be found.");
				return;
			}
			_document=document;
			TaskAttachmentCur.DocNum=_document.DocNum;
			textDocNum.Text=GetImageText(_document);
			textDescription.Text=_document.Description;
			butViewDoc.Enabled=true;
		}

		private void butImport_Click(object sender,EventArgs e) {
			string importFilePath;
			using OpenFileDialog openFileDialog=new OpenFileDialog();
			openFileDialog.Multiselect=false;
			if(!TaskAttachmentCur.IsNew && TaskAttachmentCur.DocNum>0 && _document!=null && !ImageFiles.IsOn) {//null: the document was deleted
				openFileDialog.FileName=Documents.GetPath(_document.DocNum);
			}
			if(openFileDialog.ShowDialog()==DialogResult.Cancel){
				return;
			}
			importFilePath=openFileDialog.FileName;
			if(!TryImportDoc(importFilePath)) {
				return;
			}
			textDocNum.Text=GetImageText(_document);
			butViewDoc.Enabled=true;
			MsgBox.Show(this,"Done");
		}

		private bool TryImportDoc(string filePath) {
			long imageCategory=PrefC.GetLong(PrefName.TaskAttachmentCategory);
			if(imageCategory==0) {
				MsgBox.Show(this,"No image category to store attachments has been set in Setup > Manage > Tasks.");
				return false;
			}
			try {
				_document=ImageStore.Import(filePath,imageCategory,Patients.GetPat(_task.KeyNum),
					documentOrigin:DocumentOrigin.TaskAttachment,
					taskNum:OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.IsOn() && Tasks.IsStoredForPatient(_task.TaskNum,_task.KeyNum) ? _task.TaskNum : 0);
			}
			catch(Exception ex) {
				FriendlyException.Show(Lans.g("FormTaskAttachmentEdit","An error occurred while importing the document."),ex);
				return false;
			}
			TaskAttachmentCur.DocNum=_document.DocNum;
			return true;
		}

		private void butViewDoc_Click(object sender,EventArgs e) {
			if(TaskAttachmentCur.DocNum==0) {
				MsgBox.Show(this,"Document could not be found.");
				return;
			}
			if(ImageFiles.IsOn) {//READS-IMAGES
				Document document=null;
				if(!ImageSaveL.TryRead(() => document=ReadDocument(TaskAttachmentCur.DocNum))) {
					return;
				}
				if(document==null) {
					MsgBox.Show(this,"Document could not be found.");
					return;
				}
				using IDisposable access=ImageAccess.Use(GetAccess());
				ImageSaveL.OpenCopy(document);
				return;
			}
			if(!Documents.DocExists(TaskAttachmentCur.DocNum)) {
				MsgBox.Show(this,"Document could not be found.");
				return;
			}
			string errMsg=Documents.OpenDoc(TaskAttachmentCur.DocNum);
			if(errMsg!="") {
				MsgBox.Show(errMsg);
			}
		}

		private bool IsTaskDeleted() {
			return Pending==null && (TaskEditScreenCur==null ? Tasks.IsTaskDeleted(_task.TaskNum) : TaskEditScreenCur.IsGone);
		}

		private bool CanEditAttachments() {
			if(IsTaskDeleted()) {
				return false;
			}
			if(!_task.IsNew && !TaskAttachmentCur.IsNew) {
				if(!Security.IsAuthorized(EnumPermType.TaskEdit,suppressMessage:true)) {
					return false;
				}
			}
			if(PrefC.GetLong(PrefName.TaskAttachmentCategory)==0) {
				return false;
			}
			if(_task.ObjectType!=TaskObjectType.Patient) {
				return false;
			}
			if(_task.ObjectType==TaskObjectType.Patient &&_task.KeyNum==0) {
				return false;
			}
			return true;
		}

		///<summary>26.1: this window is non-modal, so the task can be deleted (by anyone) while it is open. Tells the user and discards the window.
		///Returns true if the task was deleted.</summary>
		private bool IsTaskDeletedDiscard() {
			if(!IsTaskDeleted()) {
				return false;
			}
			MsgBox.Show(this,"The task for this attachment was deleted.");
			DialogResult=DialogResult.Cancel;
			Close();//Needed because the window is called as a non-modal window.
			return true;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsTaskDeletedDiscard()) {
				return;
			}
			if(TaskAttachmentCur==null) {
				MsgBox.Show(this,"Could not delete attachment.");
				return;
			}
			if(TaskAttachmentCur.IsNew) {
				DialogResult=DialogResult.Cancel;
				Close();//Needed because the window is called as a non-modal window.
				return;
			}
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.AppendLine("Are you sure you would like to delete this attachment?");
			if(TaskAttachmentCur.DocNum>0) {
				stringBuilder.AppendLine("If yes, the document linked to this attachment will need to be deleted via the imaging module, if desired.");
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,stringBuilder.ToString())) {
				return;//User decided they did not want to delete the attachment
			}
			if(Pending!=null) {
				Pending.ListTaskAttachments.Remove(TaskAttachmentCur);
			}
			else if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS
				using ApiSaveScope apiSaveScope=TaskEditScreenCur?.BeginSave();//READS-TASKS B4
				if(!SetupListsL.TrySave(() => TaskSaves.DeleteAttachment(TaskAttachmentCur.TaskAttachmentNum))) {
					return;
				}
			}
			else {
				TaskAttachments.Delete(TaskAttachmentCur.TaskAttachmentNum);
			}
			DialogResult=DialogResult.OK;
			Close();//Needed because the window is called as a non-modal window.
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(IsTaskDeletedDiscard()) {
				return;
			}
			if(string.IsNullOrWhiteSpace(textDescription.Text)) {
				MsgBox.Show(this,"Description field cannot be empty.");
				return;
			}
			if(TaskAttachmentCur.DocNum==0 && string.IsNullOrWhiteSpace(textValue.Text)) {
				MsgBox.Show(this,"Text field cannot be empty if no document is linked.");
				return;
			}
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS: with the document's description
				Routed_Save();
				return;
			}
			string description=TypedNotes.OfTask(textDescription.Text,() => TaskAttachmentCur.Description,_task);//the document gets the same one
			if(TaskAttachmentCur.DocNum>0) { 
				TaskAttachments.UpdateDocumentDescription(_document,description);
			}
			TaskAttachmentCur.Description=description;
			TaskAttachmentCur.TextValue=textValue.Text;
			if(!TaskAttachmentCur.IsNew) {
				TaskAttachments.Update(TaskAttachmentCur);
				DialogResult=DialogResult.OK;
				Close();//Needed because the window is called as a non-modal window.
				return;
			}
			TaskAttachmentCur.TaskNum=_task.TaskNum;
			TaskAttachments.Insert(TaskAttachmentCur);
			DialogResult=DialogResult.OK;
			Close();//Needed because the window is called as a non-modal window.
		}

		///<summary>MA-ROUTE-TASKS: through the OpenPMS API, or kept with a new task until that is saved. Refused, the window stays open.</summary>
		private void Routed_Save() {
			TaskAttachment taskAttachment=TaskAttachmentCur.Copy();
			taskAttachment.Description=textDescription.Text;
			taskAttachment.TextValue=textValue.Text;
			taskAttachment.TaskNum=_task.TaskNum;
			using ApiSaveScope apiSaveScope=TaskEditScreenCur?.BeginSave();//READS-TASKS B4
			if(Pending==null && !SetupListsL.TrySave(() => {
				if(TaskAttachmentCur.IsNew) {
					TaskSaves.AddAttachment(TaskAttachmentCur,taskAttachment);
				}
				else {
					TaskSaves.UpdateAttachment(taskAttachment,_taskAttachmentOld);
				}
			}))
			{
				return;
			}
			if(Pending!=null && TaskAttachmentCur.IsNew) {
				Pending.ListTaskAttachments.Add(TaskAttachmentCur);
			}
			TaskAttachmentCur.Description=taskAttachment.Description;
			TaskAttachmentCur.TextValue=taskAttachment.TextValue;
			TaskAttachmentCur.TaskAttachmentNum=taskAttachment.TaskAttachmentNum;
			TaskAttachmentCur.IsNew=false;
			DialogResult=DialogResult.OK;
			Close();//Needed because the window is called as a non-modal window.
		}

	}
}
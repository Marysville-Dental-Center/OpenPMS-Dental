using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormSheetFieldEditPatImage:FormODBase {
		///<summary>This is the object we are editing.</summary>
		public SheetField SheetFieldCur;
		public Sheet SheetCur;
		///<summary>The Y value to limit placement of PatImage to, should be set by caller.</summary>
		public int BottomYLimit;

		public FormSheetFieldEditPatImage() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormSheetFieldPatImage_Load(object sender,EventArgs e) {
			if(BottomYLimit==0) {
				BottomYLimit=SheetCur.Height;
			}
			FillFields();
			textXPos.Text=SheetFieldCur.XPos.ToString();
			textYPos.Text=SheetFieldCur.YPos.ToString();
			textWidth.Text=SheetFieldCur.Width.ToString();
			textHeight.Text=SheetFieldCur.Height.ToString();
		}

		///<summary>READS-IMAGES: the picture is chosen for this form.</summary>
		private ImageAccess GetAccess() {
			return new ImageAccess(ImageChosenFor.Sheet,SheetCur.PatNum,SheetCur.SheetNum);
		}

		///<summary>READS-IMAGES: the text comes with the answer; until then the box is empty.</summary>
		private async void FillFieldsRouted() {
			string fieldValue=SheetFieldCur.FieldValue;
			bool isMount=fieldValue.StartsWith("MountNum:");
			long key=PIn.Long(isMount ? fieldValue.Substring(9) : fieldValue);
			ImageAccess imageAccess=GetAccess();
			(string text,string textFailed)=await ImageSaveL.TryReadAsync(() => {
				using IDisposable access=ImageAccess.Use(imageAccess);
				if(isMount) {
					Mount mount=ImageRecords.GetMount(key,imageAccess.PatNum);
					return mount==null ? Lan.g(this,"Mount was previously deleted.") : mount.DateCreated.ToShortDateString()+" "+mount.Description;
				}
				Document document=ImageRecords.GetDocument(key,imageAccess.PatNum);
				return document==null ? Lan.g(this,"Document was previously deleted.") : document.DateCreated.ToShortDateString()+" "+document.Description;
			});
			if(IsDisposed || SheetFieldCur==null || SheetFieldCur.FieldValue!=fieldValue) {
				return;
			}
			(isMount ? textFieldValueMount : textFieldValueDoc).Text=text??Lan.g(this,"Cannot be shown now.")+" "+textFailed;
		}

		private void FillFields(){
			textFieldValueDoc.Text="";
			textFieldValueMount.Text="";
			if(ImageFiles.IsOn){
				if(SheetFieldCur.FieldValue!=""){
					FillFieldsRouted();
				}
				return;
			}
			if(SheetFieldCur.FieldValue.StartsWith("MountNum:")){
				long mountNum=PIn.Long(SheetFieldCur.FieldValue.Substring(9));
				Mount mount=Mounts.GetByNum(mountNum);
				textFieldValueMount.Text=mount.MountNum==0 ? Lan.g(this,"Mount was previously deleted.") : mount.DateCreated.ToShortDateString()+" "+mount.Description;
			}
			else if(SheetFieldCur.FieldValue!=""){
				long docNum=PIn.Long(SheetFieldCur.FieldValue);
				Document document=Documents.GetByNum(docNum);
				textFieldValueDoc.Text=document.DocNum==0 ? Lan.g(this,"Document was previously deleted.") : document.DateCreated.ToShortDateString()+" "+document.Description;
			}
		}

		private void butChange_Click(object sender, EventArgs e){
			//MsgBox.Show(sheetField.FieldValue);
			using FormImagePickerPatient formImagePickerPatient=new FormImagePickerPatient();
			Patient patient=Patients.GetPat(SheetCur.PatNum);
			formImagePickerPatient.PatientCur=patient;
			formImagePickerPatient.Access=GetAccess();
			if(SheetFieldCur.FieldValue.StartsWith("MountNum:")){
				long mountNum=PIn.Long(SheetFieldCur.FieldValue.Substring(9));
				formImagePickerPatient.MountNumSelected=mountNum;
			}
			else if(SheetFieldCur.FieldValue!=""){
				long docNum=PIn.Long(SheetFieldCur.FieldValue);
				formImagePickerPatient.DocNumSelected=docNum;
			}
			formImagePickerPatient.ShowDialog();
			if(formImagePickerPatient.DialogResult!=DialogResult.OK){
				return;
			}
			if(formImagePickerPatient.DocNumSelected>0){
				long docNumSelected=formImagePickerPatient.DocNumSelected;
				long docCategory=0;
				if(!TryReadChosen(() => docCategory=ImageRecords.GetDocument(docNumSelected,SheetCur.PatNum)?.DocCategory??0)){
					return;
				}
				SheetFieldCur.FieldValue=docNumSelected.ToString();
				SheetFieldCur.FieldName=docCategory.ToString();
			}
			if(formImagePickerPatient.MountNumSelected>0){
				long mountNumSelected=formImagePickerPatient.MountNumSelected;
				long docCategory=0;
				if(!TryReadChosen(() => docCategory=ImageRecords.GetMount(mountNumSelected,SheetCur.PatNum)?.DocCategory??0)){
					return;
				}
				SheetFieldCur.FieldValue="MountNum:"+mountNumSelected.ToString();
				SheetFieldCur.FieldName=docCategory.ToString();
			}
			FillFields();
		}

		///<summary>READS-IMAGES: with the right to choose for this form.</summary>
		private bool TryReadChosen(Action actionRead) {
			using IDisposable access=ImageAccess.Use(GetAccess());
			return ImageSaveL.TryRead(actionRead);
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")){
				return;
			}
			SheetFieldCur=null;
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			//The maximum y-value of the sheet field must be within the sheet vertically.
			textYPos.MaxVal=BottomYLimit-PIn.Int(textHeight.Text);
			if(!textXPos.IsValid()
				|| !textYPos.IsValid()
				|| !textWidth.IsValid()
				|| !textHeight.IsValid())
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			SheetFieldCur.XPos=PIn.Int(textXPos.Text);
			SheetFieldCur.YPos=PIn.Int(textYPos.Text);
			SheetFieldCur.Width=PIn.Int(textWidth.Text);
			SheetFieldCur.Height=PIn.Int(textHeight.Text);
			//don't save to database here.
			SheetFieldCur.IsNew=false;
			DialogResult=DialogResult.OK;
		}

	}
}
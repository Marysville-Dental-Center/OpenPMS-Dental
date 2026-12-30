using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDental.UI;
using System.IO;
using CodeBase;

namespace OpenPmsDental {
	///<summary>This image picker shows all images and mounts for a patient and lets you pick one. The code in this form was basically just copied in chunks from ControlImagesJ.</summary>
	public partial class FormImagePickerPatient:FormODBase {
		public Patient PatientCur;
		///<summary>Used to prevent the selection of mounts when picking an image.</summary>
		public bool DoBlockMountSelection;
		///<summary>Handles both incoming and outgoing selections</summary>
		public long DocNumSelected;
		private WpfControls.UI.ImageSelector imageSelector;
		///<summary>Handles both incoming and outgoing selections</summary>
		public long MountNumSelected;
		private string _patFolder;

		///<summary>Check that the imageFolder exists and is accessible before calling this form.</summary>
		public FormImagePickerPatient() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			imageSelector=new WpfControls.UI.ImageSelector();
			elementHostImageSelector.Child=imageSelector;
			imageSelector.IsContextVisible=false;
			imageSelector.ItemDoubleClick+=imageSelector_ItemDoubleClick;
			imageSelector.SelectionChangeCommitted+=imageSelector_SelectionChangeCommitted;
			float scaleZoom=LayoutManager.ScaleMyFont();
			imageSelector.LayoutTransform=new System.Windows.Media.ScaleTransform(scaleZoom,scaleZoom);
		}

		private void FormImagePickerPatient_Load(object sender,EventArgs e) {
			if(ImageFiles.IsOn) {//READS-IMAGES
				LoadRouted();
				return;
			}
			FillTree();
			if(DocNumSelected!=0){
				imageSelector.SetSelected(EnumImageNodeType.Document,DocNumSelected);
			}
			if(MountNumSelected!=0){
				imageSelector.SetSelected(EnumImageNodeType.Mount,MountNumSelected);
			}
			FillImage();
		}

		///<summary>Refreshes list from db, then fills the treeview.  Set keepSelection to true in order to keep the current selection active.</summary>
		public void FillTree() {
			List<Def> listDefsImageCats=Defs.GetDefsForCategory(DefCat.ImageCats,true);
			imageSelector.SetCategories(listDefsImageCats);
			DataSet dataSet=Documents.RefreshForPatient(PatientCur.PatNum);
			_patFolder=ImageStore.GetPatientFolder(PatientCur,ImageStore.GetPreferredAtoZpath());
			imageSelector.SetData(PatientCur,dataSet.Tables["DocumentList"],keepSelection:false,_patFolder);
			imageSelector.LoadExpandedPrefs();
		}

		private void imageSelector_SelectionChangeCommitted(object sender,EventArgs e) {
			if(ImageFiles.IsOn) {//READS-IMAGES
				SelectionChangedRouted();
				return;
			}
			FillImage();
		}

		private void FillImage(){
			EnumImageNodeType nodeType=imageSelector.GetSelectedType();
			long priKey=imageSelector.GetSelectedKey();
			if(nodeType==EnumImageNodeType.Document){
				long docNum=priKey;
				Bitmap bitmap=ImageHelper.GetBitmapOfDocumentFromDb(docNum,isForScreen:true);
				pictureBox.Image?.Dispose();
				pictureBox.Image=bitmap;
				if(bitmap==null){//its file cannot be shown, or another computer deleted it: then the list no longer has it
					FillTree();
					imageSelector.SetSelected(nodeType,docNum);
					if(imageSelector.GetSelectedType()!=nodeType){
						MsgBox.Show(this,"Document was previously deleted.");
					}
				}
			}
			if(nodeType==EnumImageNodeType.Mount){
				long mountNum=priKey;
				Bitmap bitmap=MountHelper.GetBitmapOfMountFromDb(mountNum,null,isForScreen:true);
				pictureBox.Image?.Dispose();
				pictureBox.Image=bitmap;
				if(bitmap==null){
					MsgBox.Show(this,"Mount was previously deleted.");
					FillTree();
				}
			}
		}

		private void imageSelector_ItemDoubleClick(object sender,EventArgs e) {
			EnumImageNodeType nodeType=imageSelector.GetSelectedType();
			if(DoBlockMountSelection && nodeType==EnumImageNodeType.Mount) {
				MsgBox.Show(this,"Mounts are not allowed to be selected is this view.");
				return;
			}
			long priKey=imageSelector.GetSelectedKey();
			if(nodeType==EnumImageNodeType.Document){
				DocNumSelected=priKey;
				MountNumSelected=0;
			}
			else if(nodeType==EnumImageNodeType.Mount){
				MountNumSelected=priKey;
				DocNumSelected=0;
			}
			else{
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butOK_Click(object sender,EventArgs e) {
			EnumImageNodeType nodeType=imageSelector.GetSelectedType();
			if(DoBlockMountSelection && nodeType==EnumImageNodeType.Mount) {
				MsgBox.Show(this,"Mounts are not allowed to be selected is this view.");
				return;
			}
			long priKey=imageSelector.GetSelectedKey();
			if(nodeType==EnumImageNodeType.Document){
				DocNumSelected=priKey;
				MountNumSelected=0;
			}
			else if(nodeType==EnumImageNodeType.Mount){
				MountNumSelected=priKey;
				DocNumSelected=0;
			}
			else{
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}
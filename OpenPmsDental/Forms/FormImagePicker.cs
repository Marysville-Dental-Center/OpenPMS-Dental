using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using System.IO;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	///<summary>This image picker shows the pictures of the wiki or of the e-mails and lets you pick one.</summary>
	public partial class FormImagePicker:FormODBase {
		///<summary>With their path in the program's own folder; the names alone while the OpenPMS API serves them.</summary>
		private List<string> _listImageNames;
		public string ImageNameSelected;
		private PracticeFolder _practiceFolder;
		private Func<string> _funcImageFolder;
		///<summary>Null while the OpenPMS API serves the pictures: the folder isn't opened then.</summary>
		private string _imageFolder;

		///<summary>funcImageFolder: the program's own folder, asked for only when the OpenPMS API doesn't serve the pictures. What it throws is shown, and the window closes.</summary>
		public FormImagePicker(PracticeFolder practiceFolder,Func<string> funcImageFolder) {
			InitializeComponent();
			InitializeLayoutManager();
			_practiceFolder=practiceFolder;
			_funcImageFolder=funcImageFolder;
			Lan.F(this);
		}

		private void FormImagePicker_Load(object sender,EventArgs e) {
			FillGrid();
		}

		/// <summary></summary>
		private void FillGrid(string fileNameToSelect=null) {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g(this,"Image Name"),79);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			List<string> listFileNames=null;
			try {
				listFileNames=PracticeFiles.GetNames(_practiceFolder);
				if(listFileNames==null) {
					_imageFolder=_funcImageFolder();
					listFileNames=FileAtoZ.GetFilesInDirectory(_imageFolder);//All files from the wiki file path, including images and other files.
				}
				else {
					_imageFolder=null;
				}
			}
			catch(Exception ex) {
				MessageBox.Show(this,ex.Message);
				DialogResult=DialogResult.Cancel;
				return;
			}
			_listImageNames=new List<string>();
			for(int i=0;i<listFileNames.Count;i++) {
				//If the user has entered a search keyword, then only show file names which contain the keyword.
				if(textSearch.Text!="" && !Path.GetFileName(listFileNames[i]).ToLower().Contains(textSearch.Text.ToLower())) {
					continue;
				}
				//Only add image files to the ImageNamesList, not other files such at text files.
				if(ImageHelper.HasImageExtension(listFileNames[i])) {
					_listImageNames.Add(listFileNames[i]);
				}
			}
			int index=-1;
			for(int i=0;i<_listImageNames.Count;i++) {
				GridRow row=new GridRow();
				string fileName=Path.GetFileName(_listImageNames[i]);
				row.Cells.Add(fileName);
				if(fileNameToSelect!=null && fileName==fileNameToSelect) {
					index=i;
				}
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			labelImageSize.Text=Lan.g(this,"Image Size")+":";
			picturePreview.Image=null;
			picturePreview.Invalidate();
			if(index>-1) {//if importing exactly one image, select it upon returning.
				gridMain.SetSelected(index);
				paintPreviewPicture();
			}
		}

		private void gridMain_CellClick(object sender,ODGridClickEventArgs e) {
			paintPreviewPicture();
		}

		private void paintPreviewPicture() {
			if(gridMain.GetSelectedIndex()==-1) {
				return;
			}
			string imagePath=_listImageNames[gridMain.GetSelectedIndex()];
			Image imageTmp=_imageFolder==null ? GetServedImage(imagePath) : FileAtoZ.GetImage(imagePath);//Could throw an exception if someone deletes the image right after this window loads.
			if(imageTmp==null) {
				picturePreview.Image?.Dispose();
				picturePreview.Image=null;
				labelImageSize.Text=Lan.g(this,"Image Size")+":";
				return;
			}
			ODImaging.ImageApplyOrientation(imageTmp);
			picturePreview.Image?.Dispose();
			picturePreview.Image=ODImaging.ImageScaleMaxHeightAndWidth(imageTmp,picturePreview.Height,picturePreview.Width);
			labelImageSize.Text=Lan.g(this,"Image Size")+": "+(int)imageTmp.PhysicalDimension.Width+" x "+(int)imageTmp.PhysicalDimension.Height;
			picturePreview.Invalidate();
			imageTmp?.Dispose();
		}

		///<summary>Null, after a message when the server refused it or didn't answer, when there is no picture to show.</summary>
		private Image GetServedImage(string name) {
			try {
				return PracticeFiles.Get(_practiceFolder,name)?.OpenImage();
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return null;
			}
		}

		///<summary>Puts a file into the folder. False: another file has that name.</summary>
		private bool TryStore(string pathLocal,string name) {
			if(_imageFolder==null) {
				return PracticeFilesL.TryUpload(_practiceFolder,name,pathLocal);
			}
			string destinationPath=FileAtoZ.CombinePaths(_imageFolder,name);
			if(FileAtoZ.Exists(destinationPath)) {
				return false;
			}
			FileAtoZ.Copy(pathLocal,destinationPath,FileAtoZSourceDestination.LocalToAtoZ);
			return true;
		}

		private void FormWikiImages_ResizeEnd(object sender,EventArgs e) {
			paintPreviewPicture();
		}

		private void butImport_Click(object sender,EventArgs e) {
			string[] stringArrayFileNames;
			using OpenFileDialog openFileDialog=new OpenFileDialog();
			openFileDialog.Multiselect=true;
			if(openFileDialog.ShowDialog()!=DialogResult.OK) {
				return;
			}
			stringArrayFileNames=openFileDialog.FileNames;
			Invalidate();
			for(int i=0;i<stringArrayFileNames.Length;i++) {
				string name=Path.GetFileName(stringArrayFileNames[i]);
				try {
					bool isAskedAgain=false;
					while(name!=null && (!PathInside.IsFileName(name) || !TryStore(stringArrayFileNames[i],name))) {
						if(isAskedAgain) {
							MsgBox.Show(this,"File name cannot be blank or in use.");
						}
						isAskedAgain=true;
						InputBoxParam inputBoxParam=new InputBoxParam();
						inputBoxParam.InputBoxType_=InputBoxType.TextBox;
						inputBoxParam.LabelText=Lan.g(this,"New file name.");
						inputBoxParam.Text=Path.GetFileName(stringArrayFileNames[i]);
						InputBox inputBox=new InputBox(inputBoxParam);
						inputBox.ShowDialog();
						name=inputBox.IsDialogCancel ? null : inputBox.StringResult;
					}
				}
				catch(ApiException ex) {//refused: the next one may be taken
					MessageBox.Show(this,Path.GetFileName(stringArrayFileNames[i])+": "+ex.Message);
					continue;
				}
				if(name!=null) {
					stringArrayFileNames[i]=name;
				}
			}
			string fileName=null;
			if(stringArrayFileNames.Length==1) {//if importing exactly one image, select it upon returning.
				fileName=Path.GetFileName(stringArrayFileNames[0]);
			}
			FillGrid(fileNameToSelect:fileName);
		}

		private void textSearch_TextChanged(object sender,EventArgs e) {
			FillGrid();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(gridMain.GetSelectedIndex()==-1) {
				return;
			}
			ImageNameSelected=Path.GetFileName(_listImageNames[gridMain.GetSelectedIndex()]);
			DialogResult=DialogResult.OK;
		}

		private void butOK_Click(object sender,EventArgs e) {
			if(gridMain.GetSelectedIndex()==-1) {
				return;
			}
			ImageNameSelected=Path.GetFileName(_listImageNames[gridMain.GetSelectedIndex()]);
			DialogResult=DialogResult.OK;
		}

	}
}
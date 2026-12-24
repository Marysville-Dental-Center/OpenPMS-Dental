using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using ImagingCapture.Photo;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlImagingGeneral:UserControl,IPrefsPage {

		#region Fields - Private
		///<summary>Helps store and set the default Image Category to import to in the Image Module.</summary>
		private long _imageCategoryDefault;
		private long _videoImageCategoryDefault;
		///<summary>IMG-CAMBUTTON: the Camera button's setting as the page read it, and the photo mount layouts its second list shows.</summary>
		private CameraButtonChoice _cameraButtonChoiceOld=CameraButtonChoice.Default;
		private List<MountDef> _listPhotoMountDefs=new List<MountDef>();
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		#endregion Fields - Public

		#region Constructors
		public UserControlImagingGeneral() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		private void butBrowseImportFolder_Click(object sender,EventArgs e) {
			using FolderBrowserDialog folderBrowserDialog=new FolderBrowserDialog();
			folderBrowserDialog.SelectedPath=textDefaultImageImportFolder.Text;
			if(folderBrowserDialog.ShowDialog()==DialogResult.Cancel){
				return;
			}
			textDefaultImageImportFolder.Text=ODFileUtils.CombinePaths(folderBrowserDialog.SelectedPath,"");//Add trail slash.
		}

		private void butBrowseAutoImportFolder_Click(object sender,EventArgs e) {
			using FolderBrowserDialog folderBrowserDialog=new FolderBrowserDialog();
			folderBrowserDialog.SelectedPath=textAutoImportFolder.Text;
			if(folderBrowserDialog.ShowDialog()==DialogResult.Cancel){
				return;
			}
			textAutoImportFolder.Text=ODFileUtils.CombinePaths(folderBrowserDialog.SelectedPath,"");//Add trail slash.
		}

		private void butBrowseImageCategoryDefault_Click(object sender,EventArgs e) {
			List<Def> listDefs=Defs.GetDefs(DefCat.ImageCats,new List<long>(){ _imageCategoryDefault });
			using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.ImageCats,listDefs);
			formDefinitionPicker.IsMultiSelectionMode=false;
			if(formDefinitionPicker.ShowDialog()==DialogResult.Cancel){
				return;
			}
			if(formDefinitionPicker.ListDefsSelected.Count==0) {
				_imageCategoryDefault=0;
				textImageCategoryDefault.Text="";
				return;
			}
			Def defSelected=formDefinitionPicker.ListDefsSelected.First();//Guaranteed user selected a Def.
			_imageCategoryDefault=defSelected.DefNum;
			textImageCategoryDefault.Text=defSelected.ItemName;
		}

		private void butVideoImageCategoryDefault_Click(object sender,EventArgs e) {
			List<Def> listDefs=Defs.GetDefs(DefCat.ImageCats,new List<long>(){ _videoImageCategoryDefault });
			using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.ImageCats,listDefs);
			formDefinitionPicker.IsMultiSelectionMode=false;
			if(formDefinitionPicker.ShowDialog()==DialogResult.Cancel){
				return;
			}
			if(formDefinitionPicker.ListDefsSelected.Count==0) {
				_videoImageCategoryDefault=0;
				textVideoImageCategoryDefault.Text="";
				return;
			}
			Def defSelected=formDefinitionPicker.ListDefsSelected.First();//Guaranteed user selected a Def.
			_videoImageCategoryDefault=defSelected.DefNum;
			textVideoImageCategoryDefault.Text=defSelected.ItemName;
		}
		///<summary>IMG-CAMBUTTON: the photo mount layout list is used only for "A particular photo mount".</summary>
		private void comboCameraButtonOpens_SelectedIndexChanged(object sender,EventArgs e) {
			comboCameraButtonMountDef.Enabled=comboCameraButtonOpens.SelectedIndex==(int)CameraButtonOpens.PhotoMount;
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		///<summary>IMG-CAMBUTTON (docs/specs/imaging-camera-button.md): fills "Camera button opens" (the choices in CameraButtonOpens' order) and
		///the photo mount layouts, and selects the stored choice. A stored layout that is not a photo layout now is shown as no layout picked.</summary>
		private void FillCameraButton() {
			_cameraButtonChoiceOld=CameraButtonSetting.Get();
			_listPhotoMountDefs=new OdPhotoStore().GetPhotoMountDefs();
			comboCameraButtonOpens.Items.Clear();
			comboCameraButtonOpens.Items.Add(Lan.g(this,"Quick photos"));
			comboCameraButtonOpens.Items.Add(Lan.g(this,"The last session used"));
			comboCameraButtonOpens.Items.Add(Lan.g(this,"A particular photo mount"));
			comboCameraButtonMountDef.Items.Clear();
			foreach(MountDef mountDef in _listPhotoMountDefs) {
				comboCameraButtonMountDef.Items.Add(mountDef.Description,mountDef);
			}
			comboCameraButtonMountDef.SelectedIndex=_listPhotoMountDefs.FindIndex(x => x.MountDefNum==_cameraButtonChoiceOld.MountDefNum
				&& _cameraButtonChoiceOld.Opens==CameraButtonOpens.PhotoMount);
			comboCameraButtonOpens.SelectedIndex=(int)_cameraButtonChoiceOld.Opens;
			comboCameraButtonMountDef.Enabled=_cameraButtonChoiceOld.Opens==CameraButtonOpens.PhotoMount;
		}

		///<summary>IMG-CAMBUTTON: the choice on the page, or null (with a message) when "A particular photo mount" has no layout picked.</summary>
		private CameraButtonChoice GetCameraButtonChoice() {
			CameraButtonOpens cameraButtonOpens=(CameraButtonOpens)Math.Max(0,comboCameraButtonOpens.SelectedIndex);
			if(cameraButtonOpens!=CameraButtonOpens.PhotoMount) {
				return new CameraButtonChoice(cameraButtonOpens);
			}
			int index=comboCameraButtonMountDef.SelectedIndex;
			if(index<0 || index>=_listPhotoMountDefs.Count) {
				return null;
			}
			return new CameraButtonChoice(CameraButtonOpens.PhotoMount,_listPhotoMountDefs[index].MountDefNum);
		}

		///<summary>A photo mount layout's name for the security log, or null.</summary>
		private string GetPhotoMountDefName(long mountDefNum) {
			return _listPhotoMountDefs.FirstOrDefault(x => x.MountDefNum==mountDefNum)?.Description;
		}
		#endregion Methods - Private

		#region Methods - Public
		public void FillImagingGeneral() {
			textDefaultImageImportFolder.Text=PrefC.GetString(PrefName.DefaultImageImportFolder);
			textAutoImportFolder.Text=PrefC.GetString(PrefName.AutoImportFolder);
			checkPDFLaunchWindow.Checked=PrefC.GetBool(PrefName.PdfLaunchWindow);
			_imageCategoryDefault=PrefC.GetLong(PrefName.ImageCategoryDefault);
			textImageCategoryDefault.Text=Defs.GetName(DefCat.ImageCats,_imageCategoryDefault);
			_videoImageCategoryDefault=PrefC.GetLong(PrefName.VideoImageCategoryDefault);
			textVideoImageCategoryDefault.Text=Defs.GetName(DefCat.ImageCats,_videoImageCategoryDefault);
			textUnits.Text=MountDefs.GetScaleUnits(PrefC.GetString(PrefName.ImagingDefaultScaleValue));
			textScale.Value=MountDefs.GetScale(PrefC.GetString(PrefName.ImagingDefaultScaleValue));
			textDecimals.Value=MountDefs.GetDecimals(PrefC.GetString(PrefName.ImagingDefaultScaleValue));
			checkImagingOrderDescending.Checked=PrefC.GetBool(PrefName.ImagingOrderDescending);
			checkImagingAllowPdfJavascript.Checked=PrefC.GetBool(PrefName.ImagingAllowPdfJavascript);
			FillCameraButton();
		}

		public bool SaveImagingGeneral() {
			if(!textScale.IsValid() || !textDecimals.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return false;
			}
			if(GetCameraButtonChoice()==null) {
				MsgBox.Show(this,"Pick the photo mount layout the Camera button opens.");
				return false;
			}
			try {
				WritePrefs();
			}
			catch(ApplicationException ex) {//ForkSettings.Save refused; the page's other settings are written
				MessageBox.Show(Lan.g(this,"The Camera button setting was not saved:")+" "+ex.Message);
				return false;
			}
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateString(PrefName.DefaultImageImportFolder,textDefaultImageImportFolder.Text,label61.Text);
			Changed|=EditedPrefs.UpdateString(PrefName.AutoImportFolder,textAutoImportFolder.Text,label15.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.PdfLaunchWindow,checkPDFLaunchWindow.Checked,checkPDFLaunchWindow.Text);
			Changed|=EditedPrefs.UpdateLong(PrefName.ImageCategoryDefault,_imageCategoryDefault,labelDefaultImageCategory.Text);
			Changed|=EditedPrefs.UpdateLong(PrefName.VideoImageCategoryDefault,_videoImageCategoryDefault,label41.Text);
			string scaleValue=MountDefs.SetScale((float)textScale.Value,textDecimals.Value,textUnits.Text);
			Changed|=EditedPrefs.UpdateString(PrefName.ImagingDefaultScaleValue,scaleValue,label34.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ImagingOrderDescending,checkImagingOrderDescending.Checked,checkImagingOrderDescending.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ImagingAllowPdfJavascript,checkImagingAllowPdfJavascript.Checked,checkImagingAllowPdfJavascript.Text);
			//IMG-CAMBUTTON: ForkSettings.Save (Setup) writes the security-log entry and the preference signal; throws when it refuses.
			CameraButtonChoice cameraButtonChoice=GetCameraButtonChoice();
			if(cameraButtonChoice==null) {
				return;//Save has asked for it
			}
			EditedPrefs.Save(CameraButtonSetting.KEY_NAME,CameraButtonSetting.Format(cameraButtonChoice),() => CameraButtonSetting.Format(CameraButtonSetting.Get()),
				() => CameraButtonSetting.Save(CameraButtonSetting.Get(),cameraButtonChoice,GetPhotoMountDefName),labelCameraButtonOpens.Text);
		}
		#endregion Methods - Public
	}
}

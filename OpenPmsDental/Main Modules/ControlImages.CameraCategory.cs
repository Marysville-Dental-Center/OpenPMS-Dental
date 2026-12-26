// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using ImagingCapture.Photo;
using ImagingCapture.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	public partial class ControlImages{
		///<summary>The camera photo category a user without the Setup permission chose at a Camera click, used until the program closes (they
		///cannot keep it in the preference). 0: none chosen.</summary>
		private long _defNumCameraCategoryChosen;

		///<summary>The category every camera photo goes to (docs/specs/imaging-camera-photo-category.md): the camera photo category preference
		///when it is usable, else one this user chose earlier in this run. 0 when neither is: GetCameraCategoryOrAsk then asks.</summary>
		private long GetCameraCategory(){
			ImageCategoryRule imageCategoryRule=new ImageCategoryRule();
			long defNum=PhotoSaver.GetCameraCategory(VideoCategoryPref.Get(),imageCategoryRule);
			if(defNum!=0){
				return defNum;
			}
			return PhotoSaver.GetCameraCategory(_defNumCameraCategoryChosen,imageCategoryRule);
		}

		///<summary>GetCameraCategory, or, when the category is not set, the picker "Choose the category for camera photos": a user with Setup keeps
		///the choice for every computer (logged), anyone else uses it until the program closes. A patient picture category is refused. Returns 0
		///when the user cancels or the choice is refused: then no camera opens.</summary>
		private long GetCameraCategoryOrAsk(){
			long defNum=GetCameraCategory();
			if(defNum!=0){
				return defNum;
			}
			using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.ImageCats);
			formDefinitionPicker.IsMultiSelectionMode=false;
			formDefinitionPicker.Text=Lan.g(this,"Choose the category for camera photos");
			if(formDefinitionPicker.ShowDialog()!=DialogResult.OK || formDefinitionPicker.ListDefsSelected.Count==0){
				return 0;
			}
			Def def=formDefinitionPicker.ListDefsSelected[0];
			ImageCategoryRule imageCategoryRule=new ImageCategoryRule();
			string warning=imageCategoryRule.GetWarning(def.DefNum);
			if(warning!=""){
				MessageBox.Show(warning);
				return 0;
			}
			if(!VideoCategoryPref.CanEdit()){
				_defNumCameraCategoryChosen=def.DefNum;
				MessageBox.Show(Lan.g(this,"Camera photos go to this category until the program closes. An administrator can keep it in Setup > Preferences > Imaging - General.")
					+"\r\n"+def.ItemName);
				return def.DefNum;
			}
			if(!VideoCategoryPref.Save(VideoCategoryPref.Get(),def.DefNum,imageCategoryRule,"at the first Camera click",out string error)){
				MessageBox.Show(error);
				return 0;
			}
			return def.DefNum;
		}
	}
}

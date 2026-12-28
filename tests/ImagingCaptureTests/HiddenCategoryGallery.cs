// The pictures of images whose category was hidden later (docs/port-notes/READS-IMAGES.md, section 13.2, B3): the list of Images and Item Info of one of them, at 100% and 150%, drawn off
// screen as ImgDispGallery draws its windows. Opt-in: OPMS_HIDDENCAT_GALLERY names the folder; the program is drawn as it is, so the "before" pictures come from a run without the change.
// Synthetic pictures and rows on the scratch database only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ImagingCapture.Tests.Db;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace ImagingCapture.Tests {
	[TestClass]
	public class HiddenCategoryGallery {
		public const string VARIABLE_FOLDER="OPMS_HIDDENCAT_GALLERY";

		[TestMethod]
		public void Gallery_HiddenCategory_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			Directory.CreateDirectory(folder);
			ImgDispGallery.RunSta(() => {
				ImgDispGallery.AssertRendersWpf();
				CaptureDb.Begin();
				List<Def> listDefs=new List<Def> { MakeCategory("X-Rays",1,isHidden:false),MakeCategory("Photos",2,isHidden:false),MakeCategory("Old scans",3,isHidden:true),
					MakeCategory("Letters",4,isHidden:false) };
				Patient patient=CaptureDb.CreatePatient("hidden category",CaptureDb.CreateProvider("hidden category"));
				Patient patientOld=patient.Copy();
				patient.FName="Jane";
				patient.LName="Sample";
				Patients.Update(patient,patientOld);
				MakeImage(patient,"Bitewing left",listDefs[0],ImageType.Radiograph,2);
				MakeImage(patient,"Bitewing right",listDefs[0],ImageType.Radiograph,2);
				MakeImage(patient,"Smile",listDefs[1],ImageType.Photo,3);
				Document document=MakeImage(patient,"Health history",listDefs[2],ImageType.Document,1);
				MakeImage(patient,"Consent form",listDefs[2],ImageType.Document,1);
				MakeImage(patient,"Welcome letter",listDefs[3],ImageType.Document,4);
				foreach(float scale in new[] { 1f,1.5f }) {
					string suffix="-"+((int)Math.Round(scale*100)).ToString(System.Globalization.CultureInfo.InvariantCulture)+".png";
					ImgDispGallery.Render(ImageList(patient,listDefs,document),Path.Combine(folder,"1-list-of-images"+suffix),scale,() => { });
					ImgDispGallery.Render(ItemInfo(patient,document,listDefs),Path.Combine(folder,"2-item-info"+suffix),scale,() => { });
				}
			});
			Assert.AreEqual(4,Directory.GetFiles(folder,"*.png").Length);
		}

		private static Def MakeCategory(string name,int order,bool isHidden) {
			Def def=CaptureDb.CreateImageCategory("hidden gallery "+order,isHidden);
			def.ItemName=name;
			def.ItemOrder=5000+order;
			Defs.Update(def);
			Defs.RefreshCache();
			return def;
		}

		private static Document MakeImage(Patient patient,string description,Def def,ImageType imageType,int day) {
			Document document=new Document { PatNum=patient.PatNum,FileName=".jpg",Description=description,Note="",Signature="",DocCategory=def.DefNum,DateCreated=new DateTime(2026,11,day,9,30,0),
				ImgType=imageType,RawBase64="",ToothNumbers="" };
			document.DocNum=Documents.Insert(document,patient);
			return Documents.GetByNum(document.DocNum);
		}

		///<summary>As the Images module fills its list; one image of the hidden category is selected.</summary>
		private static ImageSelector ImageList(Patient patient,List<Def> listDefs,Document document) {
			ImageSelector imageSelector=new ImageSelector { Width=260,Height=260 };
			imageSelector.SetCategories(listDefs.Where(x => !x.IsHidden).ToList());
			imageSelector.LoadExpandedPrefs();
			imageSelector.SetData(patient,Documents.RefreshForPatient(patient.PatNum,false).Tables["DocumentList"],false,"");
			imageSelector.SetExpandedCategories(listDefs.Select(x => x.DefNum).ToList());
			imageSelector.SetSelected(EnumImageNodeType.Document,document.DocNum);
			return imageSelector;
		}

		///<summary>The categories of the gallery only, not the other tests' rows of the shared scratch database.</summary>
		private static FrmDocInfo ItemInfo(Patient patient,Document document,List<Def> listDefs) {
			FrmDocInfo frmDocInfo=new FrmDocInfo(patient,Documents.GetByNum(document.DocNum));
			frmDocInfo.FrmDocInfo_Load(null,EventArgs.Empty);
			((WpfControls.UI.Label)frmDocInfo.FindName("labelDocNum")).Visible=false;//shown only in a Debug build
			((WpfControls.UI.TextBox)frmDocInfo.FindName("textFileName")).Text=@"C:\OpenPmsImages\S\SampleJane1\"+document.FileName;
			WpfControls.UI.ListBox listCategory=(WpfControls.UI.ListBox)frmDocInfo.FindName("listCategory");
			string textSelected=listCategory.SelectedIndex==-1 ? "" : listCategory.Items.GetTextShowingAt(listCategory.SelectedIndex);
			List<Def> listDefsShown=Defs.GetDefsForCategory(DefCat.ImageCats,isShort:true);//a row after these is the hidden category
			for(int i=listCategory.Items.Count-1;i>=0;i--) {
				if(i<listDefsShown.Count && !listDefs.Any(x => x.DefNum==listDefsShown[i].DefNum)) {
					listCategory.Items.RemoveAt(i);
				}
			}
			listCategory.ClearSelected();
			for(int i=0;i<listCategory.Items.Count;i++) {
				if(textSelected!="" && listCategory.Items.GetTextShowingAt(i)==textSelected) {
					listCategory.SetSelected(i);
				}
			}
			return frmDocInfo;
		}
	}
}

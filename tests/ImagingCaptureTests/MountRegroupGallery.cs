// The gallery of FB-2b-2 (docs/specs/fb2-blockouts-and-mounts.md, section 7): Group into Mount as a simple grid and as a four-bitewing
// layout filled by teeth with the overflow and drawings notes, the image list with three items selected (Ctrl+click), and the unmounted bar
// with Single Image, at 100% and 150%, drawn off screen as ImgDispGallery draws its windows. OPMS_FB2B2_GALLERY names the folder;
// OPMS_FB2B2_GALLERY_BEFORE=1 draws the image list and the bar as they were (one item selected; no Single Image). Group into Mount is new and
// has no before. Synthetic pictures and rows on the scratch database only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ImagingCapture.Templates;
using ImagingCapture.Tests.Db;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace ImagingCapture.Tests {
	[TestClass]
	public class MountRegroupGallery {
		private const BindingFlags FlagsMember=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		///<summary>The gallery's four-bitewing layout, made once per run.</summary>
		private static MountDef _mountDef;

		[TestMethod]
		public void Gallery_MountRegroup_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_FB2B2_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_FB2B2_GALLERY names the folder for the FB-2b-2 pictures.");
			}
			bool isBefore=Environment.GetEnvironmentVariable("OPMS_FB2B2_GALLERY_BEFORE")=="1";
			string state=isBefore ? "before" : "after";
			Directory.CreateDirectory(folder);
			ImgDispGallery.RunSta(() => {
				ImgDispGallery.AssertRendersWpf();
				CaptureDb.Begin();
				Def category=CaptureDb.CreateImageCategory("regroup gallery");
				category.ItemName="X-Rays";
				Defs.Update(category);
				Defs.RefreshCache();
				_mountDef=CaptureDb.CreateMountDefFromTemplate(StandardTemplateKind.FourBitewingsHorizontal,category.DefNum,"regroup gallery");
				_mountDef.Description="Bitewings";
				MountDefs.Update(_mountDef);
				Cache.Refresh(InvalidType.ToolButsAndMounts);
				foreach(float scale in new[] { 1f,1.5f }) {
					string suffix="-"+state+"-"+(int)Math.Round(scale*100)+".png";
					ImgDispGallery.Render(ImageList(category,isBefore),Path.Combine(folder,"fb2b-img-list-selected"+suffix),scale,() => { });
					ImgDispGallery.Render(Bar(isBefore),Path.Combine(folder,"fb2b-img-unmounted-bar"+suffix),scale,() => { });
					if(!isBefore) {
						ImgDispGallery.Render(GroupWindow(category,isFmx:false),Path.Combine(folder,"fb2b-img-group-grid"+suffix),scale,() => { },isLoadRaised:true);
						FrmMountGroup frmMountGroup=GroupWindow(category,isFmx:true);
						ImgDispGallery.Render(frmMountGroup,Path.Combine(folder,"fb2b-img-group-bitewings"+suffix),scale,() => {
							WpfControls.UI.ListBox listLayouts=(WpfControls.UI.ListBox)frmMountGroup.FindName("listLayouts");
							if(listLayouts.SelectedIndex!=listLayouts.Items.Count-1) {
								listLayouts.SelectedIndex=listLayouts.Items.Count-1;
								typeof(FrmMountGroup).GetMethod("LayoutChanged",FlagsMember).Invoke(frmMountGroup,null);
							}
						},isLoadRaised:true);
					}
				}
			});
		}

		///<summary>A synthetic X-ray: two bright teeth on a dark ground, a little different per seed.</summary>
		private static System.Drawing.Bitmap Picture(int seed,int width=120,int height=90) {
			System.Drawing.Bitmap bitmap=new System.Drawing.Bitmap(width,height);
			using(System.Drawing.Graphics graphics=System.Drawing.Graphics.FromImage(bitmap))
			using(System.Drawing.SolidBrush brushBack=new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(40+seed*4,40+seed*4,40+seed*4)))
			using(System.Drawing.SolidBrush brushTooth=new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(205,205,205))) {
				graphics.FillRectangle(brushBack,0,0,width,height);
				for(int t=0;t<2;t++) {
					graphics.FillEllipse(brushTooth,width/6+t*width/3+seed*2,height/8,width/4,height/3);
					graphics.FillRectangle(brushTooth,width/6+t*width/3+seed*2+width/12,height/3,width/12,height/2);
				}
			}
			return bitmap;
		}

		private static Document Doc(long docNum,string description,string teeth,int day,long category) {
			return new Document { DocNum=docNum,Description=description,FileName="synthetic.jpg",ImgType=ImageType.Radiograph,ToothNumbers=teeth,
				DateCreated=new DateTime(2026,11,day,9,30,0),DocCategory=category,Note="" };
		}

		///<summary>Group into Mount for six single X-rays as a grid, or five bitewings (two with teeth) into a four-bitewing layout.</summary>
		private static FrmMountGroup GroupWindow(Def category,bool isFmx) {
			List<Document> listDocuments;
			if(isFmx) {
				listDocuments=new List<Document> {
					Doc(900001,"BW left","12,13",2,category.DefNum),Doc(900002,"BW right","2,3",2,category.DefNum),Doc(900003,"Bitewing",
					"",3,category.DefNum),Doc(900004,"Bitewing","",3,category.DefNum),Doc(900005,"Bitewing retake","",4,category.DefNum),
				};
			}
			else {
				listDocuments=Enumerable.Range(1,6).Select(x => Doc(900010+x,"PA "+x,"",x,category.DefNum)).ToList();
			}
			return new FrmMountGroup(1,listDocuments,x => Picture((int)(x.DocNum%10)),x => new System.Drawing.Size(1200,900),hasDrawings:isFmx);
		}

		///<summary>The image list of a fictional patient: four X-rays and a mount in one category; three X-rays selected after the package.</summary>
		private static ImageSelector ImageList(Def category,bool isBefore) {
			long provNum=CaptureDb.CreateProvider("regroup");
			Patient patient=CaptureDb.CreatePatient("regroup",provNum);
			string[] arrayNames={ "PA #3","PA #8","PA #14","PA #19" };
			for(int i=0;i<arrayNames.Length;i++) {
				Document document=new Document { PatNum=patient.PatNum,FileName=".jpg",Description=arrayNames[i],Note="",Signature="",
					DocCategory=category.DefNum,DateCreated=new DateTime(2026,11,20,9,i,0),ImgType=ImageType.Radiograph,RawBase64="",ToothNumbers="" };
				Documents.Insert(document,patient);
			}
			Mount mount=CaptureDb.CreateMountFromDef(_mountDef,patient,category.DefNum);
			mount.Description="Bitewings";
			Mounts.Update(mount);
			ImageSelector imageSelector=new ImageSelector();
			imageSelector.Width=260;
			imageSelector.Height=200;
			imageSelector.SetCategories(new List<Def> { category });
			imageSelector.LoadExpandedPrefs();
			imageSelector.SetData(patient,Documents.RefreshForPatient(patient.PatNum,false).Tables["DocumentList"],false,"");
			List<Document> listDocuments=Documents.GetAllWithPat(patient.PatNum).ToList();
			imageSelector.SetSelected(EnumImageNodeType.Document,listDocuments.Single(x => x.Description=="PA #3").DocNum);
			if(!isBefore) {
				System.Collections.IList listNodeObjTags=(System.Collections.IList)typeof(ImageSelector).GetField("_listNodeObjTags",FlagsMember).GetValue(imageSelector);
				MethodInfo methodSelect=typeof(ImageSelector).GetMethod("SelectWithModifier",FlagsMember);
				foreach(string name in new[] { "PA #8","PA #14" }) {
					long docNum=listDocuments.Single(x => x.Description==name).DocNum;
					for(int i=0;i<listNodeObjTags.Count;i++) {
						object nodeObjTag=listNodeObjTags[i];
						if((long)nodeObjTag.GetType().GetField("DocNum").GetValue(nodeObjTag)==docNum
							&& (EnumImageNodeType)nodeObjTag.GetType().GetField("NodeType").GetValue(nodeObjTag)==EnumImageNodeType.Document)
						{
							methodSelect.Invoke(imageSelector,new object[] { i,false });
						}
					}
				}
				Assert.AreEqual(3,imageSelector.GetSelectedMulti().Count);
			}
			return imageSelector;
		}

		///<summary>The unmounted bar under a mount, with two unmounted X-rays, the first selected.</summary>
		private static UnmountedBar Bar(bool isBefore) {
			UnmountedBar unmountedBar=new UnmountedBar();
			unmountedBar.Width=640;
			unmountedBar.Height=200;
			List<UnmountedObj> listUnmountedObjs=new List<UnmountedObj>();
			for(int i=0;i<2;i++) {
				UnmountedObj unmountedObj=new UnmountedObj();
				unmountedObj.MountItem_=new MountItem { ItemOrder=-1 };
				unmountedObj.Document_=new Document { DocNum=900100+i };
				using(System.Drawing.Bitmap bitmap=Picture(i,240,180)) {
					unmountedObj.SetBitmap(bitmap);
				}
				listUnmountedObjs.Add(unmountedObj);
			}
			unmountedBar.SetObjects(listUnmountedObjs);
			if(isBefore) {
				System.Windows.Controls.Grid grid=(System.Windows.Controls.Grid)unmountedBar.FindName("grid");
				foreach(WpfControls.UI.Button button in grid.Children.OfType<WpfControls.UI.Button>().Where(x => x.Text=="Single Image")) {
					button.Visibility=System.Windows.Visibility.Collapsed;//as it was before the package
				}
			}
			return unmountedBar;
		}
	}
}

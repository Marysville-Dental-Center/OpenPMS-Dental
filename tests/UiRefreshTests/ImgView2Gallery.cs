// The gallery of IMG-VIEW2 (docs/specs/imaging-viewer-enhance-and-mount-drop.md): the image viewer with its side bar (zoom and the Enhance
// controls), the Enhance window (the same controls, moved into ControlImageEnhance: it should look as it did), and a mount with the slot
// outlined under a dragged image, at 100% and 150%. Members are found by name and skipped when missing, so the same test draws the before
// pictures from the previous build. Opt-in: OPMS_IMGVIEW2_GALLERY names the folder. Synthetic pictures; no program, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ImgView2Gallery {
		private const string VARIABLE_FOLDER="OPMS_IMGVIEW2_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		public void Gallery_ImgView2_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the IMG-VIEW2 pictures.");
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				foreach(float scale in new[] { 1f,1.5f }) {
					string suffix="-"+(scale==1f ? "100" : "150");
					FB3Gallery.Save(folder,"imgview2-viewer"+suffix,listSaved,listFailed,() => DrawViewer(scale));
					FB3Gallery.Save(folder,"imgview2-enhance-window"+suffix,listSaved,listFailed,() => DrawEnhanceWindow(scale));
					FB3Gallery.Save(folder,"imgview2-mount-drop"+suffix,listSaved,listFailed,() => DrawMountDrop(scale));
				}
			});
			File.WriteAllLines(Path.Combine(folder,"imgview2-gallery-failed.txt"),listFailed);
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		///<summary>The viewer on the third image of a four-film mount, at normal size so the picture is not the whole screen, its bar on that
		///image with filters.</summary>
		private static Bitmap DrawViewer(float scale) {
			using FormImageViewer formImageViewer=new FormImageViewer();
			formImageViewer.Text="Test, Sensor - 11/22/2026: BWX";
			SetField(formImageViewer,"_bitmap",MakeXray(1300,1800));
			SetField(formImageViewer,"_listIdxs",new List<int> { 0,1,2,3 });
			SetField(formImageViewer,"_idxShowing",2);
			((Label)GetField(formImageViewer,"labelInfo")).Text="Image 3 of 4   |   Taken 11/22/2026, Teeth: 12-14   |   Left/Right: previous/next image   |   "
				+"Wheel: zoom, Home: fit   |   T: teeth   |   Double-click or Esc: close";
			((Control)GetField(formImageViewer,"canvas")).BackColor=Color.Black;
			object controlImageEnhance=GetField(formImageViewer,"controlImageEnhance");
			if(controlImageEnhance!=null) {
				FillEnhance(controlImageEnhance);
			}
			return FB3Gallery.DrawDialogAt(formImageViewer,scale,form => {
				formImageViewer.GetType().GetMethod("FillZoom",FLAGS)?.Invoke(formImageViewer,null);
				DocScreenshots.Settle();
			});
		}

		///<summary>The Enhance window on an image with filters.</summary>
		private static Bitmap DrawEnhanceWindow(float scale) {
			using FormImageEnhance formImageEnhance=new FormImageEnhance();
			FillEnhance(GetField(formImageEnhance,"controlImageEnhance")??formImageEnhance);
			return FB3Gallery.DrawDialogAt(formImageEnhance,scale);
		}

		///<summary>The Enhance controls (the window's own before IMG-VIEW2, ControlImageEnhance after) on an image with filters, as ImageViewerGallery
		///fills them.</summary>
		private static void FillEnhance(object target) {
			Document document=new Document { DateCreated=new DateTime(2026,11,22),Description="BW L",FileName="bw.jpg",WindowingMin=25,WindowingMax=230 };
			ImageAdjustSettings settings=new ImageAdjustSettings { Gamma=1.1,Sharpen=30,IsAutoContrast=true };
			SetField(target,"_document",document);
			SetField(target,"_documentOld",document.Copy());
			SetField(target,"_settings",settings);
			SetField(target,"_settingsOld",settings.Copy());
			SetField(target,"_isEditable",true);
			((Label)GetField(target,"labelTarget")).Text="11/22/2026: BW L, teeth 12-14";
			((Label)GetField(target,"labelNote")).Text="";
			int[] arrayHistogram=new int[256];
			for(int v=0;v<256;v++) {
				arrayHistogram[v]=(int)(1000*Math.Exp(-Math.Pow((v-90)/30.0,2))+400*Math.Exp(-Math.Pow((v-190)/20.0,2)));
			}
			SetField(target,"_arrayHistogram",arrayHistogram);
			target.GetType().GetMethod("FillControls",FLAGS).Invoke(target,null);
			target.GetType().GetMethod("EnableControls",FLAGS).Invoke(target,null);
		}

		///<summary>A four-film bitewing mount, slots 1, 2 and 4 filled, a single image dragged over slot 3 (outlined after IMG-VIEW2).</summary>
		private static Bitmap DrawMountDrop(float scale) {
			using Form form=new Form { FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-4000,-4000) };
			ControlImageDisplay controlImageDisplay=new ControlImageDisplay();
			controlImageDisplay.Size=new Size((int)Math.Round(640*scale),(int)Math.Round(240*scale));
			form.ClientSize=controlImageDisplay.Size;
			form.Controls.Add(controlImageDisplay);
			Mount mount=new Mount { MountNum=7,Width=1640,Height=440,ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black,Description="BWX" };
			List<MountItem> listMountItems=new List<MountItem>();
			for(int i=0;i<4;i++) {
				listMountItems.Add(new MountItem { MountItemNum=70+i,MountNum=7,ItemOrder=i+1,Xpos=20+i*405,Ypos=20,Width=395,Height=400,ToothNumbers="",TextShowing="" });
			}
			Document[] arrayDocuments=new Document[4];
			Bitmap[] arrayBitmaps=new Bitmap[4];
			foreach(int i in new[] { 0,1,3 }) {
				arrayDocuments[i]=new Document { DocNum=900+i,MountItemNum=70+i,FileName="bw"+i+".jpg",DateCreated=new DateTime(2026,11,22) };
				arrayBitmaps[i]=MakeXray(1300,1300);
			}
			Type typeKey=typeof(ControlImageDisplay).GetNestedType("NodeTypeKeyCat",FLAGS);
			object nodeTypeKeyCat=Activator.CreateInstance(typeKey,nonPublic:true);
			FieldInfo fieldInfoType=typeKey.GetField("ImageNodeType");
			fieldInfoType.SetValue(nodeTypeKeyCat,Enum.Parse(fieldInfoType.FieldType,"Mount"));
			typeKey.GetField("PriKey").SetValue(nodeTypeKeyCat,7L);
			SetField(controlImageDisplay,"_nodeTypeKeyCatSelected",nodeTypeKeyCat);
			SetField(controlImageDisplay,"_mountShowing",mount);
			SetField(controlImageDisplay,"_listMountItems",listMountItems);
			SetField(controlImageDisplay,"_documentArrayShowing",arrayDocuments);
			SetField(controlImageDisplay,"_bitmapArrayShowing",arrayBitmaps);
			SetField(controlImageDisplay,"_listImageDraws",new List<ImageDraw>());
			controlImageDisplay.ZoomSliderValue=(int)Math.Round(100*Math.Min(controlImageDisplay.Width*0.95/mount.Width,controlImageDisplay.Height*0.95/mount.Height));
			if(typeof(ControlImageDisplay).GetField("_idxDropHighlight",FLAGS)!=null) {
				controlImageDisplay.GetType().GetMethod("SetDropHighlight").Invoke(controlImageDisplay,new object[] { 2 });
			}
			form.Show();
			DocScreenshots.Settle();
			Bitmap bitmap=new Bitmap(controlImageDisplay.Width,controlImageDisplay.Height);
			controlImageDisplay.DrawToBitmap(bitmap,new Rectangle(Point.Empty,controlImageDisplay.Size));
			form.Hide();
			foreach(Bitmap bitmapX in arrayBitmaps.Where(x => x!=null)) {
				bitmapX.Dispose();
			}
			return bitmap;
		}

		private static object GetField(object target,string name) {
			return target.GetType().GetField(name,FLAGS)?.GetValue(target);
		}

		private static void SetField(object target,string name,object value) {
			FieldInfo fieldInfo=target.GetType().GetField(name,FLAGS);
			if(fieldInfo==null) {
				throw new InvalidOperationException(target.GetType().Name+" has no field "+name+".");
			}
			fieldInfo.SetValue(target,value);
		}

		///<summary>A synthetic bitewing-like picture (as ImageViewerGallery's): dark film, three bright crowns with roots. Not a real radiograph.</summary>
		private static Bitmap MakeXray(int width,int height) {
			return (Bitmap)typeof(ImageViewerGallery).GetMethod("MakeXray",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[] { width,height });
		}
	}
}

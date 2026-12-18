// Pictures of the image viewer window (imaging design P1, owner 2026-11-22) for the owner's gallery. Opt-in: OPMS_IMAGE_VIEWER_GALLERY names
// the folder. The window is filled with synthetic images through its private fields, as FitGallery fills windows with sample content: no
// program, no database. Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ImageViewerGallery {
		private const string VARIABLE_FOLDER="OPMS_IMAGE_VIEWER_GALLERY";

		[TestMethod]
		public void Gallery_ImageViewerWindow() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the image viewer pictures.");
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				DesignSheetWindows.IsPrintingWithoutChildren=true;//each control drawn once, as FitGallery draws
				Save(folder,"viewer-mount-item",listFailed,MakeXray(1300,1800),Color.Black,new List<int> { 0,1,2,3 },2,1f,PointF.Empty,
					"Test, Sensor - 11/22/2026: BWX",
					"Image 3 of 4   |   Taken 11/22/2026, Teeth: 12-14   |   Left/Right: previous/next image   |   Wheel: zoom, Home: fit   |   T: teeth   |   Double-click or Esc: close");
				Save(folder,"viewer-mount-item-zoomed",listFailed,MakeXray(1300,1800),Color.Black,new List<int> { 0,1,2,3 },2,2.5f,new PointF(60,-40),
					"Test, Sensor - 11/22/2026: BWX",
					"Image 3 of 4   |   Taken 11/22/2026, Teeth: 12-14   |   Left/Right: previous/next image   |   Wheel: zoom, Home: fit   |   T: teeth   |   Double-click or Esc: close");
				Save(folder,"viewer-single-image",listFailed,MakeXray(1800,1300),Color.White,new List<int> { 0 },0,1f,PointF.Empty,
					"Test, Sensor - 11/22/2026: PA",
					"Tooth: 8   |   Wheel: zoom, Home: fit   |   T: teeth   |   Double-click or Esc: close");
				Save(folder,"viewer-not-loaded",listFailed,null,Color.Black,new List<int> { 0 },0,1f,PointF.Empty,
					"Test, Sensor - 11/22/2026: BWX",
					"Wheel: zoom, Home: fit   |   T: teeth   |   Double-click or Esc: close");
				//The tooth picker (IMG-P2): a mount item with its slot's teeth, a single image, mixed dentition, and FDI numbering.
				SavePicker(folder,"teeth-mount-item",listFailed,"13,14,15","12,13,14",ToothNumberingNomenclature.Universal);
				SavePicker(folder,"teeth-single-image",listFailed,"8",null,ToothNumberingNomenclature.Universal);
				SavePicker(folder,"teeth-mixed-dentition",listFailed,"3,14,19,30,A,B,J,K,S,T",null,ToothNumberingNomenclature.Universal);
				SavePicker(folder,"teeth-fdi",listFailed,"13,14,15","12,13,14",ToothNumberingNomenclature.FDI);
				//The Enhance window (IMG-P3b): no image selected, an image with filters, and an image the user may not change.
				SaveEnhance(folder,"enhance-no-image",listFailed,null,null,isEditable:false,note:null);
				SaveEnhance(folder,"enhance-filtered",listFailed,new Document { DateCreated=new DateTime(2026,11,22),Description="BW L",FileName="bw.jpg",
					WindowingMin=25,WindowingMax=230 },new ImageAdjustSettings { Gamma=1.1,Sharpen=30,IsAutoContrast=true },isEditable:true,note:"");
				SaveEnhance(folder,"enhance-no-permission",listFailed,new Document { DateCreated=new DateTime(2026,11,22),Description="PA",FileName="pa.jpg" },
					new ImageAdjustSettings(),isEditable:false,note:"Changing this image needs the Image Edit permission (and Signed Image Edit for a signed image).");
			});
			DesignSheetWindows.IsPrintingWithoutChildren=false;
			File.WriteAllLines(Path.Combine(folder,"gallery-failed.txt"),listFailed);
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		private static void Save(string folder,string name,List<string> listFailed,Bitmap bitmap,Color colorBack,List<int> listIdxs,int idxShowing,
			float zoom,PointF pointFPan,string title,string info)
		{
			try {
				using FormImageViewer formImageViewer=new FormImageViewer();
				formImageViewer.Size=new Size(900,700);
				SetField(formImageViewer,"_bitmap",bitmap);
				SetField(formImageViewer,"_listIdxs",listIdxs);
				SetField(formImageViewer,"_idxShowing",idxShowing);
				SetField(formImageViewer,"_zoom",zoom);
				SetField(formImageViewer,"_pointFPan",pointFPan);
				formImageViewer.Text=title;
				((Label)GetField(formImageViewer,"labelInfo")).Text=info;
				((Control)GetField(formImageViewer,"canvas")).BackColor=colorBack;
				using Bitmap bitmapPicture=DesignSheetWindows.Capture(formImageViewer,Rectangle.Empty);
				bitmapPicture.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
			}
			catch(Exception exception) {
				listFailed.Add(name+": "+exception.Message);
			}
		}

		private static void SavePicker(string folder,string name,List<string> listFailed,string toothNumbers,string toothNumbersSlot,
			ToothNumberingNomenclature toothNumberingNomenclature)
		{
			try {
				using FormToothPicker formToothPicker=new FormToothPicker(toothNumbers,toothNumbersSlot,toothNumberingNomenclature);
				//The client area, as FitGallery draws a FormODBase. Load (which never runs here) moves the controls into PanelClient under the
				//title bar; the same call does it here.
				object layoutManager=typeof(FormODBase).GetField("LayoutManager",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(formToothPicker);
				layoutManager.GetType().GetMethod("SetPanelClient").Invoke(layoutManager,new object[] { formToothPicker });
				Control root=formToothPicker.PanelClient ?? (Control)formToothPicker;
				using Bitmap bitmapPicture=DesignSheetWindows.Capture(root,Rectangle.Empty);
				bitmapPicture.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
			}
			catch(Exception exception) {
				listFailed.Add(name+": "+exception.Message);
			}
		}

		private static void SaveEnhance(string folder,string name,List<string> listFailed,Document document,ImageAdjustSettings settings,bool isEditable,
			string note)
		{
			try {
				using FormImageEnhance formImageEnhance=new FormImageEnhance();
				object controls=GetField(formImageEnhance,"controlImageEnhance");//IMG-VIEW2: the Enhance controls are ControlImageEnhance
				if(document!=null) {
					SetField(controls,"_document",document);
					SetField(controls,"_documentOld",document.Copy());
					SetField(controls,"_settings",settings);
					SetField(controls,"_settingsOld",settings.Copy());
					SetField(controls,"_isEditable",isEditable);
					((Label)GetField(controls,"labelTarget")).Text=document.DateCreated.ToShortDateString()+": "+document.Description+", teeth 12-14";
					((Label)GetField(controls,"labelNote")).Text=note;
					int[] arrayHistogram=new int[256];
					for(int v=0;v<256;v++) {
						arrayHistogram[v]=(int)(1000*Math.Exp(-Math.Pow((v-90)/30.0,2))+400*Math.Exp(-Math.Pow((v-190)/20.0,2)));
					}
					SetField(controls,"_arrayHistogram",arrayHistogram);
					controls.GetType().GetMethod("FillControls",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controls,null);
					controls.GetType().GetMethod("EnableControls",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controls,null);
				}
				object layoutManager=typeof(FormODBase).GetField("LayoutManager",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(formImageEnhance);
				layoutManager.GetType().GetMethod("SetPanelClient").Invoke(layoutManager,new object[] { formImageEnhance });
				Control root=formImageEnhance.PanelClient ?? (Control)formImageEnhance;
				using Bitmap bitmapPicture=DesignSheetWindows.Capture(root,Rectangle.Empty);
				bitmapPicture.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
			}
			catch(Exception exception) {
				listFailed.Add(name+": "+(exception.InnerException??exception).Message);
			}
		}

		private static object GetField(object target,string name) {
			return target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
		}

		private static void SetField(object target,string name,object value) {
			target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);
		}

		///<summary>A synthetic bitewing-like picture: dark film, three bright crowns with roots and a darker bone line. Not a real radiograph.</summary>
		private static Bitmap MakeXray(int width,int height) {
			Bitmap bitmap=new Bitmap(width,height);
			using Graphics g=Graphics.FromImage(bitmap);
			g.SmoothingMode=SmoothingMode.AntiAlias;
			using(LinearGradientBrush brushFilm=new LinearGradientBrush(new Rectangle(0,0,width,height),Color.FromArgb(40,42,46),Color.FromArgb(78,82,88),90f)) {
				g.FillRectangle(brushFilm,0,0,width,height);
			}
			bool isWide=width>height;
			int count=3;
			for(int i=0;i<count;i++) {
				float xCentre=width*(i+1f)/(count+1);
				float widthTooth=width/(count+1.6f);
				float yCrown=isWide ? height*0.18f : height*0.22f;
				float heightCrown=height*0.30f;
				using GraphicsPath pathCrown=new GraphicsPath();
				pathCrown.AddEllipse(xCentre-widthTooth/2,yCrown,widthTooth,heightCrown);
				using PathGradientBrush brushCrown=new PathGradientBrush(pathCrown) { CenterColor=Color.FromArgb(238,240,242),SurroundColors=new[] { Color.FromArgb(150,155,160) } };
				g.FillPath(brushCrown,pathCrown);
				using SolidBrush brushRoot=new SolidBrush(Color.FromArgb(170,174,178));
				g.FillPolygon(brushRoot,new[] {
					new PointF(xCentre-widthTooth*0.32f,yCrown+heightCrown*0.8f),new PointF(xCentre+widthTooth*0.32f,yCrown+heightCrown*0.8f),
					new PointF(xCentre+widthTooth*0.08f,height*0.92f),new PointF(xCentre-widthTooth*0.08f,height*0.92f) });
			}
			using SolidBrush brushBone=new SolidBrush(Color.FromArgb(70,120,124,128));
			g.FillRectangle(brushBone,0,height*0.62f,width,height*0.38f);
			return bitmap;
		}
	}
}

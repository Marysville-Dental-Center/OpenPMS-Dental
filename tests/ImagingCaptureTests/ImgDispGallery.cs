// The before/after gallery of package IMG-DISP-2 (docs/specs/xray-display-rendering.md 6.4; docs/port-notes/IMG-DISP-2.md): Test capture with a
// display picture and its results line, the capture session's status line paired and after a refused display image, Image Info of a working
// image and of its 16-bit original, the new-category prompt and the delete question naming both images, drawn off screen (a hidden HwndSource,
// RenderTargetBitmap) at 100% and 150%, as CaptureSettingsGallery draws Capture settings. The delete question is the system's message box: it is
// shown and printed (PrintWindow) at the screen's own scale only. Opt-in: OPMS_IMGDISP_GALLERY names the folder; OPMS_UI_DOC_SCREENSHOTS names the
// folder of the how-to pictures (docs/screenshots/README.md). Both fail loudly where WPF draws nothing (a disconnected desktop). The same file,
// with IMGDISP_BEFORE defined at its top, draws the windows of the program before the package in the same states, for the "before" pictures
// (tools/Draw-ImgDispGallery.ps1). Synthetic patients, devices and categories only; the scratch database (CaptureDb) for the windows that read
// the database.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using ImagingCapture.Save;
using ImagingCapture.Session;
using ImagingCapture.Settings;
using ImagingCapture.Templates;
using ImagingCapture.Tests.Db;
using ImagingCapture.UI;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Config;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests {
	[TestClass]
	public class ImgDispGallery {
		private const BindingFlags FlagsMember=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly float[] _arrayScales={ 1f,1.5f };

		[TestMethod]
		public void Gallery_ImgDisp_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_IMGDISP_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_IMGDISP_GALLERY names the folder for the IMG-DISP-2 pictures.");
			}
			Directory.CreateDirectory(folder);
			RunSta(() => {
				AssertRendersWpf();
				foreach(float scale in _arrayScales) {
					string suffix="-"+(int)Math.Round(scale*100)+".png";
					Render(TestCaptureWindow(),Path.Combine(folder,"test-capture-16-bit"+suffix),scale,() => { });
					DrawSession(Path.Combine(folder,"capture-session-saved"+suffix),scale,isRefused:false);
					DrawSession(Path.Combine(folder,"capture-session-display-refused"+suffix),scale,isRefused:true);
					CaptureDb.Begin();
					Render(ImageInfoWindow(isOriginal:false),Path.Combine(folder,"image-info-working-image"+suffix),scale,() => { });
#if !IMGDISP_BEFORE
					Render(ImageInfoWindow(isOriginal:true),Path.Combine(folder,"image-info-16-bit-original"+suffix),scale,() => { });
					Render(new InputBox(Lang.g("FrmCaptureSettings","Name of the new image category for 16-bit originals"),
						CaptureSettingsModel.TextNewCategoryDefault),Path.Combine(folder,"new-category-prompt"+suffix),scale,() => { });
#endif
				}
			});
			//The system's message box: shown and printed at the screen's scale (its 150% is the screen's own setting).
#if IMGDISP_BEFORE
			PrintMessageBox("Delete image?",Path.Combine(folder,"delete-question-screen-scale.png"));
#else
			PrintMessageBox("Delete this X-ray and its 16-bit original?",Path.Combine(folder,"delete-question-screen-scale.png"));
			PrintMessageBox("Delete this 16-bit original and its display image, the X-ray staff work with?",
				Path.Combine(folder,"delete-question-original-screen-scale.png"));
#endif
		}

#if !IMGDISP_BEFORE
		///<summary>The how-to pictures (docs/how-to/take-x-rays.md): Capture settings with the display image on, and Image Info of a working image, at
		///100%. Opt-in: OPMS_UI_DOC_SCREENSHOTS.</summary>
		[TestMethod]
		public void HowToScreenshots_ImgDisp() {
			string folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder);
			RunSta(() => {
				AssertRendersWpf();
				string tempDir=Path.Combine(Path.GetTempPath(),"ImgDispHowTo_"+Guid.NewGuid().ToString("N"));
				try {
					Render(CaptureSettingsGallery.CreateWindow("device-display-image",tempDir),Path.Combine(folder,"howto-capture-settings-display-image.png"),1f,
						() => { });
				}
				finally {
					try {
						Directory.Delete(tempDir,true);
					}
					catch(Exception) {
						//Only a temp folder.
					}
				}
				CaptureDb.Begin();
				Render(ImageInfoWindow(isOriginal:false),Path.Combine(folder,"howto-image-info-16-bit-original.png"),1f,() => { });
			});
		}
#endif

		#region Windows
		///<summary>Test capture after one 16-bit test image (with the source's display image after the package), the model set as the window's Load
		///would set it, from a synthetic capture.ini.</summary>
		private static FrmTestCapture TestCaptureWindow() {
			LocalCaptureConfig config=LocalCaptureConfig.Load((string)null);
			config.Set("Session","Enabled","1");
			config.Set("Device.12","Bits","16");
			config.Set("Device.12","DisplayItem","0x8001");
			config.Set("Device.12","RawCategory","31");
			TestCaptureDevice device=new TestCaptureDevice { ImagingDeviceNum=12,Description="Intraoral sensor",TwainName="Example Sensor DS",ComputerName="" };
			List<ImageCategoryItem> listCategories=new List<ImageCategoryItem> { new ImageCategoryItem(20,"X-Rays","X",false),
				new ImageCategoryItem(31,"X-ray originals","",false) };
			TestCaptureModel model=new TestCaptureModel(device,config,"EXAMPLE-OP1",new ImageCategoryRule(() => listCategories),
				new List<MountTemplateCategory> { new MountTemplateCategory { Description="FMX",DefaultCat=20 } },null,
				CaptureSettingsTestKit.Verified(config,12,"EXAMPLE-OP1"));
			AcquiredImage image=TestImages.Image16(300,400,(x,y) => (ushort)(800+((x/12+y/12)%2)*1600+y*4),TestImages.Json16Bit12);
#if !IMGDISP_BEFORE
			image.DisplayDib=TestImages.Dib8Gray(300,400,(x,y) => (byte)(40+((x/12+y/12)%2)*120+y/4));
			image.DisplayRenderingStatus=DisplayRenderingStatus.Received;
			image.DisplayRendering="vendor8-hd";
			image.DisplayAdjustments="sharpen=2";
#endif
			model.OnImage(image);
			FrmTestCapture frm=new FrmTestCapture(new ImagingDevice { ImagingDeviceNum=12,Description="Intraoral sensor",TwainName="Example Sensor DS" });
			LayOut(frm);
			typeof(FrmTestCapture).GetField("_testCaptureModel",FlagsMember).SetValue(frm,model);
			typeof(FrmTestCapture).GetMethod("FillComboCategory",FlagsMember).Invoke(frm,null);
			((WpfControls.UI.TextBox)frm.FindName("textSettings")).Text=model.GetSettingsText();
			typeof(FrmTestCapture).GetMethod("RefreshView",FlagsMember).Invoke(frm,null);
			return frm;
		}

		///<summary>The capture session with two of four slots taken, its status line as the save of slot 2 left it: paired after the package, or after a
		///refused display image (its notice); before it, the plain save.</summary>
		private static void DrawSession(string path,float scale,bool isRefused) {
			CaptureControllerHarness harness=new CaptureControllerHarness(countSlots:4);
			harness.Setup.Patient=new Patient { PatNum=CaptureControllerHarness.PatNum,FName="Ava",LName="Example",PriProv=3,
				Birthdate=new DateTime(1984,3,14),Gender=PatientGender.Female };
			Providers.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ProviderCrud.ListToTable(new List<Provider> {
				new Provider { ProvNum=3,Abbr="DOC",FName="Robin",LName="Sample",ItemOrder=0 } }));
			harness.Setup.ProvNumDefault=3;
			harness.Started();
			harness.Status(TwainCaptureState.WaitingForImage);
			CaptureSessionController controller=harness.Controller;
			string text="Saved to slot 2";
#if !IMGDISP_BEFORE
			if(isRefused) {
				typeof(CaptureSessionController).GetProperty("NoticeText",FlagsMember).SetValue(controller,
					CaptureSessionText.GetDisplayRefusedNotice("biBitCount 24, not 8"));
			}
			else {
				text+=CaptureSessionText.SavedOriginalKept;
			}
#endif
			typeof(CaptureSessionController).GetMethod("SetIndicator",FlagsMember).Invoke(controller,new object[] { CaptureIndicatorState.Saved,text });
			Render(new FrmCaptureSession(controller),path,scale,() => harness.Dispatcher.RunPending());
		}

		///<summary>Image Info on the scratch database: after the package, a pair stored through the capture saver (the source rotated and mirrored its
		///display image), and the window of its working image or its original; before it, a 16-bit X-ray stored as today.</summary>
		private static FrmDocInfo ImageInfoWindow(bool isOriginal) {
			long provNum=CaptureDb.CreateProvider("gallery");
			Patient patient=CaptureDb.CreatePatient("Gallery",provNum);
			Def category=CaptureDb.CreateImageCategory("X-rays gallery");
			Def categoryRaw=CaptureDb.CreateImageCategory("X-ray originals gallery");
			MountDef mountDef=CaptureDb.CreateMountDefFromTemplate(StandardTemplateKind.FourBitewingsHorizontal,category.DefNum,"gallery");
			Mount mount=CaptureDb.CreateMountFromDef(mountDef,patient,category.DefNum);
			MountItem slot=MountItems.GetItemsForMount(mount.MountNum).First(x => MountPlacement.IsSlot(x));
			AcquiredImage image=TestImages.Image16(40,30,(x,y) => (ushort)(100+x*90+y*10),TestImages.Json16Bit12);
			RadiographSaveRequest request=new RadiographSaveRequest {
				Image=image,Patient=patient,DocCategory=category.DefNum,ProvNum=provNum,Target=new RadiographTarget { Mount=mount,MountItem=slot },
				Is16BitAllowed=true,SessionGuid=Guid.NewGuid(),DeviceDescription="Example sensor",ImagingDeviceNum=12,
			};
#if !IMGDISP_BEFORE
			image.DisplayDib=TestImages.Dib8Gray(30,40,(x,y) => (byte)(x*5+y));
			image.DisplayRenderingStatus=DisplayRenderingStatus.Received;
			image.DisplayRendering="vendor8-hd";
			image.DisplayRotate=90;
			image.DisplayFlip="h";
			image.DisplayAdjustments="rotate=90;flip=h;sharpen=2";
			request.RawCategory=categoryRaw.DefNum;
#endif
			RadiographSaveResult result=new RadiographImport(new OdRadiographStore(),() => new DateTime(2026,12,2,10,0,0)).Save(request);
			Assert.IsTrue(result.IsSaved,result.Error);
			Document document=result.Document;
#if !IMGDISP_BEFORE
			if(isOriginal) {
				document=result.DocumentOriginal;
			}
#endif
			FrmDocInfo frm=new FrmDocInfo(patient,Documents.GetByNum(document.DocNum));
			frm.IsMountItem=!isOriginal;
#if !IMGDISP_BEFORE
			frm.ActionOpenDocument=x => { };
#endif
			LayOut(frm);
			RaiseLoad(frm);
			//The file line shows a fictional path, not this run's scratch folder.
			((WpfControls.UI.TextBox)frm.FindName("textFileName")).Text=@"C:\OpenPmsImages\E\ExampleGallery\"+Path.GetFileName(document.FileName);
			return frm;
		}
		#endregion Windows

		#region Drawing
		///<summary>Fails loudly when WPF draws nothing in this session (a disconnected or locked desktop): a filled square must show.</summary>
		private static void AssertRendersWpf() {
			if(Environment.GetEnvironmentVariable("OPMS_IMGDISP_GALLERY_DRYRUN")=="1") {
				return;//the windows are built and drawn, blank where WPF draws nothing: for checking the harness itself
			}
			System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
			using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
				drawingContext.DrawRectangle(System.Windows.Media.Brushes.Black,null,new System.Windows.Rect(2,2,12,12));
			}
			System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(16,16,96,96,
				System.Windows.Media.PixelFormats.Pbgra32);
			renderTargetBitmap.Render(drawingVisual);
			byte[] arrayPixels=new byte[16*16*4];
			renderTargetBitmap.CopyPixels(arrayPixels,16*4,0);
			if(arrayPixels[(8*16+8)*4+3]<128) {
				Assert.Fail("WPF DRAWS NOTHING in this session (a disconnected or locked desktop): no picture was made. Connect to the desktop and run again.");
			}
		}

		private static void RunSta(Action action) {
			Exception exception=null;
			Thread thread=new Thread(() => {
				try {
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			if(exception is AssertFailedException || exception is AssertInconclusiveException) {
				throw exception;
			}
			if(exception!=null) {
				throw new AssertFailedException("The gallery was not made: "+exception,exception);
			}
		}

		private static void LayOut(System.Windows.FrameworkElement frm) {
			for(int i=0;i<3;i++) {
				frm.Measure(new System.Windows.Size(frm.Width,frm.Height));
				frm.Arrange(new System.Windows.Rect(0,0,frm.Width,frm.Height));
				frm.UpdateLayout();
			}
		}

		private static void RaiseLoad(System.Windows.FrameworkElement frm) {
			for(Type type=frm.GetType();type!=null;type=type.BaseType) {
				FieldInfo fieldInfo=type.GetField("Load",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
				if(fieldInfo!=null) {
					((EventHandler)fieldInfo.GetValue(frm))?.Invoke(frm,EventArgs.Empty);
					return;
				}
			}
		}

		///<summary>Draws a laid-out Frm without showing a window (a hidden HwndSource, RenderTargetBitmap at 96 DPI times scale). pump runs what a
		///session posted, between layout passes.</summary>
		private static void Render(System.Windows.FrameworkElement frm,string path,float scale,Action pump) {
			double width=frm.Width;
			double height=frm.Height;
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("GalleryFrm",
				(int)Math.Ceiling(width),(int)Math.Ceiling(height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			try {
				hwndSource.RootVisual=frm;
				for(int i=0;i<3;i++) {
					pump();
					LayOut(frm);
					System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),System.Windows.Threading.DispatcherPriority.ContextIdle);
				}
				System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(
					(int)Math.Ceiling(width*scale),(int)Math.Ceiling(height*scale),96*scale,96*scale,System.Windows.Media.PixelFormats.Pbgra32);
				System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
				using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
					drawingContext.DrawRectangle(System.Windows.Media.Brushes.White,null,new System.Windows.Rect(0,0,width,height));
				}
				renderTargetBitmap.Render(drawingVisual);
				renderTargetBitmap.Render(frm);
				System.Windows.Media.Imaging.PngBitmapEncoder pngBitmapEncoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
				pngBitmapEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(renderTargetBitmap));
				using(FileStream fileStream=File.Create(path)) {
					pngBitmapEncoder.Save(fileStream);
				}
			}
			finally {
				hwndSource.RootVisual=null;
				hwndSource.Dispose();
			}
		}

		///<summary>Shows the system message box with question (OK and Cancel, as MsgBox.Show asks), prints it into path with PrintWindow once it is
		///up, and closes it. Fails when it cannot be found.</summary>
		private static void PrintMessageBox(string question,string path) {
			string title="Open PMS - Dental gallery "+Guid.NewGuid().ToString("N").Substring(0,6);
			Exception exception=null;
			Thread thread=new Thread(() => {
				IntPtr hwnd=IntPtr.Zero;
				for(int i=0;i<100 && hwnd==IntPtr.Zero;i++) {
					Thread.Sleep(50);
					hwnd=FindWindow("#32770",title);
				}
				if(hwnd==IntPtr.Zero) {
					exception=new AssertFailedException("The message box did not show.");
					return;
				}
				Thread.Sleep(300);
				try {
					RECT rect;
					GetWindowRect(hwnd,out rect);
					using(System.Drawing.Bitmap bitmap=new System.Drawing.Bitmap(rect.Right-rect.Left,rect.Bottom-rect.Top))
					using(System.Drawing.Graphics graphics=System.Drawing.Graphics.FromImage(bitmap)) {
						IntPtr hdc=graphics.GetHdc();
						try {
							PrintWindow(hwnd,hdc,2);//PW_RENDERFULLCONTENT
						}
						finally {
							graphics.ReleaseHdc(hdc);
						}
						bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);
					}
				}
				catch(Exception ex) {
					exception=ex;
				}
				finally {
					PostMessage(hwnd,0x0010,IntPtr.Zero,IntPtr.Zero);//WM_CLOSE
				}
			});
			thread.Start();
			System.Windows.Forms.MessageBox.Show(question,title,System.Windows.Forms.MessageBoxButtons.OKCancel);
			thread.Join();
			if(exception!=null) {
				throw new AssertFailedException("The message box was not printed: "+exception.Message,exception);
			}
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct RECT {
			public int Left;
			public int Top;
			public int Right;
			public int Bottom;
		}

		[DllImport("user32.dll",CharSet=CharSet.Unicode)]
		private static extern IntPtr FindWindow(string lpClassName,string lpWindowName);
		[DllImport("user32.dll")]
		private static extern bool GetWindowRect(IntPtr hWnd,out RECT lpRect);
		[DllImport("user32.dll")]
		private static extern bool PrintWindow(IntPtr hWnd,IntPtr hdcBlt,uint nFlags);
		[DllImport("user32.dll")]
		private static extern bool PostMessage(IntPtr hWnd,uint msg,IntPtr wParam,IntPtr lParam);
		#endregion Drawing
	}
}

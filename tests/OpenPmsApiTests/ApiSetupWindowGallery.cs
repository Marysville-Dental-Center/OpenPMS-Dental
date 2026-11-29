// API-0: the gallery of Setup > OpenPMS API (docs/specs/openpms-api-mode.md, 3.9; docs/port-notes/API-0.md): the real window with fictional values,
// drawn off screen (a hidden HwndSource, RenderTargetBitmap) at 100% and 150% (144 DPI) in each state. Opt-in: OPMS_API0_GALLERY names the folder;
// inconclusive where WPF draws nothing (a disconnected desktop). The layout audit runs everywhere: it lays the window out in each state without
// drawing it and checks that every control is inside the window, that no two overlap, and that no label's or button's text is cut. As DEVSET's
// CaptureSettingsGallery. No database, no network; fictional names only.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiSetupWindowGallery {
		///<summary>The states drawn: no address yet; tested and working; tested and refused (the certificate missing too).</summary>
		private static readonly string[] _arrayStates={ "empty","tested-ok","tested-failed" };

		[TestMethod]
		public void Gallery_OpenPmsApiSetup_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_API0_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_API0_GALLERY names the folder for the Setup > OpenPMS API pictures.");
			}
			Directory.CreateDirectory(folder!);
			RunSta(() => {
				if(!RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run the gallery on a "
						+"connected desktop.");
				}
				foreach(string state in _arrayStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						Render(CreateWindow(state),Path.Combine(folder!,"openpms-api-setup-"+state+"-"+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}

		///<summary>The how-to picture docs/screenshots/howto-openpms-api-setup.png (docs/how-to/set-up-the-openpms-api.md): tested and working, at 100%.
		///Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder, as for the other how-to pictures (docs/screenshots/README.md).</summary>
		[TestMethod]
		public void HowToScreenshot_OpenPmsApiSetup() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder!);
			RunSta(() => {
				if(!RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run it on a connected desktop.");
				}
				Render(CreateWindow("tested-ok"),Path.Combine(folder!,"howto-openpms-api-setup.png"),1f);
			});
		}

		[TestMethod]
		public void LayoutAudit_EveryState_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			RunSta(() => {
				foreach(string state in _arrayStates) {
					FrmOpenPmsApiSetup frm=CreateWindow(state);
					listProblems.AddRange(Audit(frm).Select(x => state+": "+x));
				}
			});
			File.WriteAllLines(Path.Combine(Path.GetTempPath(),"OpenPmsApiSetupLayoutAudit.txt"),listProblems);
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" layout problem(s): "+string.Join(" | ",listProblems));
			}
		}

		[TestMethod]
		public void Window_ShowsTheCertificateFingerprintInGroups() {
			Assert.AreEqual("01234567 89abcdef 01",FrmOpenPmsApiSetup.GroupHex("0123456789abcdef01"));
		}

		private static void RunSta(Action action) {
			Exception? exception=null;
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
			if(exception is AssertInconclusiveException || exception is AssertFailedException) {
				throw exception;
			}
			if(exception!=null) {
				throw new AssertFailedException("The window could not be laid out: "+exception,exception);
			}
		}

		///<summary>The window in a state, laid out (its Load raised), with fictional values.</summary>
		private static FrmOpenPmsApiSetup CreateWindow(string state) {
			ApiSetupWindowData apiSetupWindowData=new ApiSetupWindowData();
			if(state!="empty") {
				apiSetupWindowData.Address="pms.example.com:8443";
			}
			if(state=="tested-failed") {
				apiSetupWindowData.CertificateProblem="The client certificate 0123456789ABCDEF0123456789ABCDEF01234567 is not in this computer's certificate store "
					+"(Local Computer, Personal) with its private key.";
			}
			else {
				apiSetupWindowData.CertificateSha256="3f6a1c0e9b2d4f8a7c5e1b3d9f0a2c4e6b8d0f1a3c5e7b9d1f3a5c7e9b0d2f4a";
			}
			FrmOpenPmsApiSetup frm=new FrmOpenPmsApiSetup(apiSetupWindowData);
			RaiseLoad(frm);
			ApiSetupTestResult apiSetupTestResult=new ApiSetupTestResult();
			if(state=="tested-ok") {
				apiSetupTestResult.IsOk=true;
				apiSetupTestResult.ListLines.Add("Connected to pms.example.com:8443 (TLS 1.3; this computer's certificate and the server's were accepted).");
				apiSetupTestResult.ListLines.Add("Server: Example API 0.1, specification version 1.0.");
				apiSetupTestResult.ListLines.Add("Practice time zone: America/Los_Angeles.");
				apiSetupTestResult.ListLines.Add(ApiSetupTester.LineNoAreas);
				frm.ShowResult(apiSetupTestResult);
			}
			if(state=="tested-failed") {
				apiSetupTestResult.ListLines.Add("The OpenPMS API server's certificate was refused: The server's certificate is not issued by the office CA.");
				frm.ShowResult(apiSetupTestResult);
			}
			return frm;
		}

		///<summary>Raises the Frm's Load as FrmODBase's frame raises it when the window opens.</summary>
		private static void RaiseLoad(System.Windows.FrameworkElement frm) {
			for(Type? type=frm.GetType();type!=null;type=type.BaseType) {
				FieldInfo? fieldInfo=type.GetField("Load",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
				if(fieldInfo!=null) {
					((EventHandler?)fieldInfo.GetValue(frm))?.Invoke(frm,EventArgs.Empty);
					return;
				}
			}
			throw new AssertFailedException("No Load event on the Frm.");
		}

		private static void LayOut(System.Windows.FrameworkElement frm) {
			for(int i=0;i<3;i++) {
				frm.Measure(new System.Windows.Size(frm.Width,frm.Height));
				frm.Arrange(new System.Windows.Rect(0,0,frm.Width,frm.Height));
				frm.UpdateLayout();
			}
		}

		private static List<string> Audit(FrmOpenPmsApiSetup frm) {
			LayOut(frm);
			List<string> listProblems=new List<string>();
			System.Windows.Controls.Panel panel=(System.Windows.Controls.Panel)frm.Content;
			List<System.Windows.FrameworkElement> listElements=panel.Children.OfType<System.Windows.FrameworkElement>()
				.Where(x => x.Visibility==System.Windows.Visibility.Visible && x.Name!="").ToList();
			Assert.IsTrue(listElements.Count>=12,"The window's controls: "+listElements.Count);
			Dictionary<string,System.Windows.Rect> dictRects=new Dictionary<string,System.Windows.Rect>();
			foreach(System.Windows.FrameworkElement element in listElements) {
				System.Windows.Point point=element.TranslatePoint(new System.Windows.Point(0,0),panel);
				System.Windows.Rect rect=new System.Windows.Rect(point,new System.Windows.Size(element.ActualWidth,element.ActualHeight));
				dictRects[element.Name]=rect;
				if(rect.Left<0 || rect.Top<0 || rect.Right>frm.Width+0.5 || rect.Bottom>frm.Height+0.5) {
					listProblems.Add(element.Name+" is outside the window ("+rect+").");
				}
			}
			List<string> listNames=dictRects.Keys.ToList();
			for(int i=0;i<listNames.Count;i++) {
				for(int j=i+1;j<listNames.Count;j++) {
					System.Windows.Rect rectIntersect=System.Windows.Rect.Intersect(dictRects[listNames[i]],dictRects[listNames[j]]);
					if(!rectIntersect.IsEmpty && rectIntersect.Width>0.5 && rectIntersect.Height>0.5) {
						listProblems.Add(listNames[i]+" overlaps "+listNames[j]+".");
					}
				}
			}
			foreach(System.Windows.FrameworkElement element in listElements.Where(x => x is WpfControls.UI.Label || x is WpfControls.UI.Button)) {
				foreach(System.Windows.Controls.TextBlock textBlock in Descendants(element).OfType<System.Windows.Controls.TextBlock>()) {
					if(string.IsNullOrEmpty(textBlock.Text)) {
						continue;
					}
					double widthAvailable=Math.Max(1,element.ActualWidth-textBlock.Margin.Left-textBlock.Margin.Right-textBlock.Padding.Left
						-textBlock.Padding.Right);
					System.Windows.Controls.TextBlock textBlockMeasured=new System.Windows.Controls.TextBlock {
						Text=textBlock.Text,
						FontFamily=textBlock.FontFamily,
						FontSize=textBlock.FontSize,
						FontWeight=textBlock.FontWeight,
						TextWrapping=textBlock.TextWrapping,
					};
					textBlockMeasured.Measure(new System.Windows.Size(textBlock.TextWrapping==System.Windows.TextWrapping.NoWrap ? double.PositiveInfinity
						: widthAvailable,double.PositiveInfinity));
					System.Windows.Size sizeNeeded=textBlockMeasured.DesiredSize;
					if(sizeNeeded.Height>element.ActualHeight+0.5 || (textBlock.TextWrapping==System.Windows.TextWrapping.NoWrap
						&& sizeNeeded.Width>widthAvailable+0.5))
					{
						listProblems.Add(element.Name+" cuts its text ("+Math.Ceiling(sizeNeeded.Width)+" x "+Math.Ceiling(sizeNeeded.Height)+" needed, "
							+element.ActualWidth+" x "+element.ActualHeight+" there): "+textBlock.Text);
					}
				}
			}
			return listProblems;
		}

		private static IEnumerable<System.Windows.DependencyObject> Descendants(System.Windows.DependencyObject parent) {
			int count=System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
			for(int i=0;i<count;i++) {
				System.Windows.DependencyObject child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
				yield return child;
				foreach(System.Windows.DependencyObject descendant in Descendants(child)) {
					yield return descendant;
				}
			}
		}

		private static bool RendersWpf() {
			System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
			using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
				drawingContext.DrawRectangle(System.Windows.Media.Brushes.Black,null,new System.Windows.Rect(2,2,12,12));
			}
			System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(16,16,96,96,
				System.Windows.Media.PixelFormats.Pbgra32);
			renderTargetBitmap.Render(drawingVisual);
			byte[] arrayPixels=new byte[16*16*4];
			renderTargetBitmap.CopyPixels(arrayPixels,16*4,0);
			return arrayPixels[(8*16+8)*4+3]>=128;
		}

		private static void Render(System.Windows.FrameworkElement frm,string path,float scale) {
			double width=frm.Width;
			double height=frm.Height;
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("GalleryFrm",
				(int)Math.Ceiling(width),(int)Math.Ceiling(height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			try {
				hwndSource.RootVisual=frm;
				LayOut(frm);
				System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),System.Windows.Threading.DispatcherPriority.ContextIdle);
				System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(width*scale),
					(int)Math.Ceiling(height*scale),96*scale,96*scale,System.Windows.Media.PixelFormats.Pbgra32);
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
	}
}

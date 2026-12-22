// PERF-FIX (docs/specs/performance-fixes.md, 2.3): the gallery of the one picture that changes. Batch insurance payment, Edit ERA and the broken
// appointment's charge run the families' aging in the progress window (StatementRunL.UpdateAging) instead of on the UI thread with no window.
// The window's content (FrmProgressAuto, its client area of 540 x 148 without history, as its Load lays it out) is drawn with the message the
// program gives it, at 100% and 150%, without showing it. Before: no window (the program did not answer until the aging was done).
// Opt-in: OPMS_PERFFIX_GALLERY names the folder; files progress-aging-<100|150>.png. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class PerfFixGallery {
		public const string VARIABLE_FOLDER="OPMS_PERFFIX_GALLERY";

		[TestMethod]
		public void Gallery_AgingProgressWindow() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the aging progress window's pictures.");
			}
			Directory.CreateDirectory(folder);
			StaRunner.Run(() => {
				foreach(float scale in new[] { 1f,1.5f }) {
					WpfControls.UI.FrmProgressAuto frmProgressAuto=new WpfControls.UI.FrmProgressAuto();
					//What FrmProgressAuto_Load does for StatementRunL.UpdateAging's window (no history, Cancel shown, the bar running).
					frmProgressAuto.Width=540;
					frmProgressAuto.Height=148;
					SetVisible(frmProgressAuto,"labelError",false);
					SetVisible(frmProgressAuto,"textHistoryMsg",false);
					SetVisible(frmProgressAuto,"butCopy",false);
					WpfControls.UI.Label labelMsg=(WpfControls.UI.Label)frmProgressAuto.FindName("labelMsg");
					labelMsg.Text="Updating the families' aging...";
					string path=Path.Combine(folder,"progress-aging-"+(int)Math.Round(scale*100)+".png");
					RenderWpf(frmProgressAuto,scale,path);
					Assert.IsTrue(File.Exists(path),"WPF drew nothing in this session (disconnected or locked): "+path);
				}
			});
		}

		private static void SetVisible(System.Windows.FrameworkElement frameworkElementRoot,string name,bool isVisible) {
			object element=frameworkElementRoot.FindName(name);
			Assert.IsNotNull(element,name);
			element.GetType().GetProperty("Visible").SetValue(element,isVisible);
		}

		///<summary>Draws a WPF element without showing it (a hidden HwndSource, Measure, Arrange, RenderTargetBitmap) at scale; deletes a blank picture.</summary>
		internal static void RenderWpf(System.Windows.FrameworkElement frameworkElement,float scale,string path) {
			System.Windows.Size size=new System.Windows.Size(frameworkElement.Width,frameworkElement.Height);
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("PerfFixGallery",
				(int)Math.Ceiling(size.Width),(int)Math.Ceiling(size.Height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			try {
				hwndSource.RootVisual=frameworkElement;
				frameworkElement.Measure(size);
				frameworkElement.Arrange(new System.Windows.Rect(0,0,size.Width,size.Height));
				frameworkElement.UpdateLayout();
				System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),System.Windows.Threading.DispatcherPriority.ContextIdle);
				frameworkElement.UpdateLayout();
				double dpi=96*scale;
				System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(
					(int)Math.Ceiling(size.Width*scale),(int)Math.Ceiling(size.Height*scale),dpi,dpi,System.Windows.Media.PixelFormats.Pbgra32);
				System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
				using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
					drawingContext.DrawRectangle(System.Windows.Media.Brushes.White,null,new System.Windows.Rect(0,0,size.Width,size.Height));
				}
				renderTargetBitmap.Render(drawingVisual);
				renderTargetBitmap.Render(frameworkElement);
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
			int countDark=0;
			using(Bitmap bitmap=new Bitmap(path)) {
				for(int x=0;x<bitmap.Width;x+=2) {
					for(int y=0;y<bitmap.Height;y+=2) {
						Color color=bitmap.GetPixel(x,y);
						if(color.A>200 && color.GetBrightness()<0.5f) {
							countDark++;
						}
					}
				}
			}
			if(countDark<20) {
				File.Delete(path);
			}
		}
	}
}

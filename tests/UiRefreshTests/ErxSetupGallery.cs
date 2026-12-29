// eRx Setup's choice who asks DoseSpot (docs/specs/api-chart-clinical.md, 4.18): the window built from its designer with no database (WindowBuilder) at 100% and 150%.
// - before: as it is, and as it stays while the clinical area is not the OpenPMS API's.
// - after: with the box, which the window shows once the area is the API's.
// Opt-in: OPMS_ERXSETUP_GALLERY names the folder. Files <before|after>/erx-setup-<100|150>.png. Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ErxSetupGallery {
		public const string VARIABLE_FOLDER="OPMS_ERXSETUP_GALLERY";

		[TestMethod]
		public void Gallery_ErxSetup_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
				ScanType scanType=WindowBuilder.GetScanTypes().First(x => x.WindowKey=="OpenPmsDental.FormErxSetup");
				foreach(bool isAfter in new[] { false,true }) {
					Directory.CreateDirectory(Path.Combine(folder,isAfter ? "after" : "before"));
					foreach(float scale in new[] { 1f,1.5f }) {
						Draw(scanType,scale,isAfter,Path.Combine(folder,isAfter ? "after" : "before","erx-setup-"+(int)Math.Round(scale*100)+".png"));
					}
				}
			},TimeSpan.FromMinutes(10));
			Assert.AreEqual(4,Directory.GetFiles(folder,"erx-setup-*.png",SearchOption.AllDirectories).Length);
		}

		private static void Draw(ScanType scanType,float scale,bool isAfter,string path) {
			using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
			Control root=builtWindow.Root;
			ClickToCallGallery.FindByName(root,"checkDoseSpotByServer").Visible=isAfter;
			if(scale!=1f) {
				builtWindow.LayOutAt(scale);
			}
			FitGallery.SettleAfterHandles(builtWindow);
			if(scale!=1f) {
				GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
			}
			DesignSheetWindows.CreateHandles(root);
			DocScreenshots.Settle();
			using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
			bitmap.Save(path,ImageFormat.Png);
		}
	}
}

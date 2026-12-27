// API-READS, piece L5 (docs/specs/api-reads.md, sections 4.4 and 15.2): the proposal for where the program says that changes of other computers do not show by themselves now: Alerts (n?) and
// the line in its window, where it says today that the OpenPMS API could not be read. Drawn with no database at 100% and 150%; before: the same menu and window as today.
// Opt-in: OPMS_STREAMLINE_GALLERY names the folder. Files <before|after>/<menubar|alerts-window>-<100|150>.png. Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class StreamLineGallery {
		[TestMethod]
		public void Gallery_StreamLine_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_STREAMLINE_GALLERY")??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: OPMS_STREAMLINE_GALLERY names the folder.");
			}
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
				ScanType scanType=WindowBuilder.GetScanTypes().First(x => x.WindowKey=="OpenPmsDental.FormAlerts");
				foreach(bool isAfter in new[] { false,true }) {
					string line=isAfter ? ApiStreamWatch.GetLineLost(new DateTimeOffset(2026,12,11,10,42,0,TimeSpan.Zero)) : "";
					string folderSide=Path.Combine(folder,isAfter ? "after" : "before");
					Directory.CreateDirectory(folderSide);
					foreach(float scale in new[] { 1f,1.5f }) {
						string suffix="-"+(int)Math.Round(scale*100)+".png";
						AlertMenuText alertMenuText=AlertList.GetMenuText(1,new WorkflowAlertStatus(WorkflowAlertMonitorState.Counted,2,false,""),line);
						using(Bitmap bitmap=AlertsOneGallery.DrawMenuBar(scale,alertMenuText.Suffix)) {
							bitmap.Save(Path.Combine(folderSide,"menubar"+suffix),ImageFormat.Png);
						}
						AlertsOneGallery.DrawAlerts(scanType,scale,isAfter:true,2,Path.Combine(folderSide,"alerts-window"+suffix),alertMenuText.WindowLine);
					}
				}
			},TimeSpan.FromMinutes(10));
			Assert.HasCount(8,Directory.GetFiles(folder,"*.png",SearchOption.AllDirectories));
		}
	}
}

// TP-DECLINE (docs/specs/declined-treatment-plans.md): the gallery the owner reviews. The Treatment Plan module (ControlTreat) is built as the other
// galleries build windows (WindowBuilder: the designer's controls, no database), its plan list filled as FillPlans fills it for a fictional patient
// who was offered three options and signed one, then changed their mind: the Active plan, the plan signed first and later declined, an option
// declined, and the option signed last. The before pictures show the list as the program showed it (no decline line); the after pictures add the
// line TreatPlanDeclines.GetLabel makes, as the module does. Drawn at 100% and 150%, the whole module and its plan list cropped.
// Opt-in: OPMS_TPDECLINE_GALLERY names the folder. Files tpdecline-<module|plans>-<before|after>-<100|150>.png. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class TreatPlanDeclineGallery {
		public const string VARIABLE_FOLDER="OPMS_TPDECLINE_GALLERY";
		private const string WINDOW="OpenPmsDental.ControlTreat";

		[TestMethod]
		public void Gallery_TreatPlanDecline_BeforeAndAfter() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the declined treatment plan gallery.");
			}
			Directory.CreateDirectory(folder);
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				ScanType scanType=WindowBuilder.GetScanTypes().First(x => x.WindowKey==WINDOW);
				foreach(string state in new[] { "before","after" }) {
					foreach(float scale in new[] { 1f,1.5f }) {
						countPictures+=Draw(scanType,state,scale,folder);
					}
				}
			},TimeSpan.FromMinutes(10));
			Assert.AreEqual(8,countPictures);
		}

		private static int Draw(ScanType scanType,string state,float scale,string folder) {
			string suffix="-"+state+"-"+(int)Math.Round(scale*100);
			using(BuiltWindow builtWindow=WindowBuilder.Build(scanType)) {
				Control root=builtWindow.Root;
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				FitGallery.SettleAfterHandles(builtWindow);
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
				}
				DesignSheetWindows.CreateHandles(root);
				GridOD gridPlans=(GridOD)ClickToCallGallery.FindByName(root,"gridPlans");
				FillPlans(gridPlans,state=="after");
				using(Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty)) {
					bitmap.Save(Path.Combine(folder,"tpdecline-module"+suffix+".png"),ImageFormat.Png);
				}
				Point point=Point.Empty;//the grid's place in root, from the offsets of its parents (the window is never shown, so not through the screen)
				for(Control control=gridPlans;control!=null && control!=root;control=control.Parent) {
					point.Offset(control.Location);
				}
				Rectangle rectangle=new Rectangle(point,gridPlans.Size);
				rectangle.Inflate((int)Math.Round(4*scale),(int)Math.Round(4*scale));
				rectangle.Intersect(new Rectangle(Point.Empty,root.Size));
				using(Bitmap bitmap=DesignSheetWindows.Capture(root,rectangle)) {
					bitmap.Save(Path.Combine(folder,"tpdecline-plans"+suffix+".png"),ImageFormat.Png);
				}
			}
			return 2;
		}

		///<summary>The plan list as ControlTreat.FillPlans fills it (its columns, its order: Active, Inactive, then saved by date), for the
		///fictional plans; isAfter adds each declined plan's line.</summary>
		private static void FillPlans(GridOD gridPlans,bool isAfter) {
			DateTime dateSaved=new DateTime(2026,12,1);
			List<TreatPlan> listPlans=new List<TreatPlan> {
				new TreatPlan { TreatPlanNum=1,Heading="Active Treatment Plan",TPStatus=TreatPlanStatus.Active,Signature="" },
				new TreatPlan { TreatPlanNum=2,Heading="Option A: crown #19",TPStatus=TreatPlanStatus.Saved,DateTP=dateSaved,Signature="sig",
					DateTSigned=new DateTime(2026,12,2,10,0,0) },
				new TreatPlan { TreatPlanNum=3,Heading="Option B: implant #19",TPStatus=TreatPlanStatus.Saved,DateTP=dateSaved,Signature="" },
				new TreatPlan { TreatPlanNum=4,Heading="Option C: bridge #18-20",TPStatus=TreatPlanStatus.Saved,DateTP=new DateTime(2026,12,8),Signature="sig",
					DateTSigned=new DateTime(2026,12,10,14,5,0) },
			};
			Dictionary<long,TreatPlanDecline> dictDeclines=new Dictionary<long,TreatPlanDecline> {
				{ 2,new TreatPlanDecline { TreatPlanNum=2,TreatPlanNumChosen=4,DateTDeclined=new DateTime(2026,12,10,14,5,0) } },
				{ 3,new TreatPlanDecline { TreatPlanNum=3,TreatPlanNumChosen=4,DateTDeclined=new DateTime(2026,12,10,14,5,0) } },
			};
			gridPlans.BeginUpdate();
			gridPlans.Columns.Clear();
			gridPlans.Columns.Add(new GridColumn("Date",70));
			gridPlans.Columns.Add(new GridColumn("Status",50));
			gridPlans.Columns.Add(new GridColumn("Heading",165));
			gridPlans.Columns.Add(new GridColumn("Signed",50,HorizontalAlignment.Center));
			gridPlans.ListGridRows.Clear();
			foreach(TreatPlan treatPlan in listPlans) {
				GridRow row=new GridRow();
				row.Cells.Add(treatPlan.TPStatus==TreatPlanStatus.Saved ? treatPlan.DateTP.ToShortDateString() : "");
				row.Cells.Add(treatPlan.TPStatus.ToString());
				string heading=treatPlan.Heading;
				if(isAfter && dictDeclines.TryGetValue(treatPlan.TreatPlanNum,out TreatPlanDecline treatPlanDecline)) {
					heading+="\r\n"+TreatPlanDeclines.GetLabel(treatPlan,treatPlanDecline,listPlans);
				}
				row.Cells.Add(heading);
				row.Cells.Add(string.IsNullOrEmpty(treatPlan.Signature) ? "" : "X");
				gridPlans.ListGridRows.Add(row);
			}
			gridPlans.EndUpdate();
			gridPlans.SetSelected(0,true);
		}
	}
}

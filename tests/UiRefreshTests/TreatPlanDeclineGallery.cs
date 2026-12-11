// TP-DECLINE (docs/specs/declined-treatment-plans.md): the gallery the owner reviews. The Treatment Plan module (ControlTreat) is built as the other
// galleries build windows (WindowBuilder: the designer's controls, no database), its plan list filled for a fictional patient who was offered
// three options, signed one, then changed their mind, and whose plans name a responsible party: the Active plan, the plan signed first and later
// declined, an option declined, and the option signed last. The before pictures show Open Dental's list (426 px wide, the responsible party
// under the heading, no decline); the after pictures fill it as the module now does (owner, 2026-12-11: the list 626 px wide, each kind of data
// in its own column by TreatPlanListGrid, scrolling sideways when the columns need it), drawn scrolled to the start and to the end. At 100%
// and 150%, the whole module and the list.
// Opt-in: OPMS_TPDECLINE_GALLERY names the folder. Files tpdecline-<module|plans|plans-end>-<before|after>-<100|150>.png. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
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
		///<summary>What the plan list gained (owner, 2026-12-11: "You can make the section wider too"), in pixels at 100%.</summary>
		private const int WIDTH_ADDED=200;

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
			Assert.AreEqual(10,countPictures);
		}

		private static int Draw(ScanType scanType,string state,float scale,string folder) {
			string suffix="-"+state+"-"+(int)Math.Round(scale*100);
			using(BuiltWindow builtWindow=WindowBuilder.Build(scanType)) {
				Control root=builtWindow.Root;
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				FitGallery.SettleAfterHandles(builtWindow);
				GridOD gridPlans=(GridOD)ClickToCallGallery.FindByName(root,"gridPlans");
				if(state=="before") {//before the fonts are scaled: a move lays the moved controls out again
					RestoreOpenDentalLayout(builtWindow,root,gridPlans,scale);
				}
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
				}
				DesignSheetWindows.CreateHandles(root);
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
				if(!gridPlans.HScrollVisible) {
					return 2;
				}
				//Scrolled to the far end, as a person drags the scrollbar: the grid offers no setter, so its own scrollbar is moved.
				HScrollBar hScrollBar=(HScrollBar)typeof(GridOD).GetField("hScroll",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(gridPlans);
				hScrollBar.Value=Math.Max(hScrollBar.Minimum,hScrollBar.Maximum-hScrollBar.LargeChange+1);
				gridPlans.Invalidate();
				using(Bitmap bitmap=DesignSheetWindows.Capture(root,rectangle)) {
					bitmap.Save(Path.Combine(folder,"tpdecline-plans-end"+suffix+".png"),ImageFormat.Png);
				}
			}
			return 3;
		}

		///<summary>Open Dental's top band, for the before pictures: the plan list 200 px narrower (at 100%) and the buttons, the Show/Sort/Printing
		///tabs and Pre Authorizations 200 px further left, where they were before the plan list was widened (owner, 2026-12-11).</summary>
		private static void RestoreOpenDentalLayout(BuiltWindow builtWindow,Control root,GridOD gridPlans,float scale) {
			int shift=(int)Math.Round(WIDTH_ADDED*scale);
			//Through the window's LayoutManager when it has one, as the program moves a control, so a later layout pass keeps the move.
			Action<Control,Rectangle> actionMove=(control,rectangle) => {
				if(builtWindow.LayoutManager==null) {
					control.Bounds=rectangle;
				}
				else {
					builtWindow.LayoutManager.Move(control,rectangle);
				}
			};
			actionMove(gridPlans,new Rectangle(gridPlans.Left,gridPlans.Top,gridPlans.Width-shift,gridPlans.Height));
			foreach(string name in new[] { "butNewTP","butSaveTP","butRefresh","butPlannedAppt","tabControlShowSort","gridPreAuth" }) {
				Control control=ClickToCallGallery.FindByName(root,name);
				actionMove(control,new Rectangle(control.Left-shift,control.Top,control.Width,control.Height));
			}
		}

		///<summary>The plan list for the fictional plans: before as Open Dental filled it (its four columns, the responsible party under the heading),
		///after as ControlTreat.FillPlans fills it now (TreatPlanListGrid).</summary>
		private static void FillPlans(GridOD gridPlans,bool isAfter) {
			DateTime dateSaved=new DateTime(2026,12,1);
			List<TreatPlan> listPlans=new List<TreatPlan> {
				new TreatPlan { TreatPlanNum=1,Heading="Active Treatment Plan",TPStatus=TreatPlanStatus.Active,Signature="" },
				new TreatPlan { TreatPlanNum=2,Heading="Option A: crown #19",TPStatus=TreatPlanStatus.Saved,DateTP=dateSaved,Signature="sig",
					DateTSigned=new DateTime(2026,12,2,10,0,0),ResponsParty=7 },
				new TreatPlan { TreatPlanNum=3,Heading="Option B: implant #19",TPStatus=TreatPlanStatus.Saved,DateTP=dateSaved,Signature="",ResponsParty=7 },
				new TreatPlan { TreatPlanNum=4,Heading="Option C: bridge #18-20",TPStatus=TreatPlanStatus.Saved,DateTP=new DateTime(2026,12,8),Signature="sig",
					DateTSigned=new DateTime(2026,12,10,14,5,0),ResponsParty=7 },
			};
			Dictionary<long,TreatPlanDecline> dictDeclines=new Dictionary<long,TreatPlanDecline> {
				{ 2,new TreatPlanDecline { TreatPlanNum=2,TreatPlanNumChosen=4,DateTDeclined=new DateTime(2026,12,10,14,5,0) } },
				{ 3,new TreatPlanDecline { TreatPlanNum=3,TreatPlanNumChosen=4,DateTDeclined=new DateTime(2026,12,10,14,5,0) } },
			};
			const string NAME_RESPONS_PARTY="Example, Jordan";
			gridPlans.BeginUpdate();
			gridPlans.Columns.Clear();
			gridPlans.ListGridRows.Clear();
			if(isAfter) {
				List<GridColumn> listGridColumns=TreatPlanListGrid.GetColumns(listPlans,dictDeclines);
				foreach(GridColumn gridColumn in listGridColumns) {
					gridPlans.Columns.Add(gridColumn);
				}
				gridPlans.HScrollVisible=TreatPlanListGrid.NeedsHorizontalScroll(listGridColumns);
				foreach(TreatPlan treatPlan in listPlans) {
					gridPlans.ListGridRows.Add(new GridRow(TreatPlanListGrid.GetCells(treatPlan,listPlans,dictDeclines,x => NAME_RESPONS_PARTY).ToArray()));
				}
			}
			else {
				gridPlans.Columns.Add(new GridColumn("Date",70));
				gridPlans.Columns.Add(new GridColumn("Status",50));
				gridPlans.Columns.Add(new GridColumn("Heading",165));
				gridPlans.Columns.Add(new GridColumn("Signed",50,HorizontalAlignment.Center));
				foreach(TreatPlan treatPlan in listPlans) {
					GridRow row=new GridRow();
					row.Cells.Add(treatPlan.TPStatus==TreatPlanStatus.Saved ? treatPlan.DateTP.ToShortDateString() : "");
					row.Cells.Add(treatPlan.TPStatus.ToString());
					row.Cells.Add(treatPlan.Heading+(treatPlan.ResponsParty==0 ? "" : "\r\nResponsible Party: "+NAME_RESPONS_PARTY));
					row.Cells.Add(string.IsNullOrEmpty(treatPlan.Signature) ? "" : "X");
					gridPlans.ListGridRows.Add(row);
				}
			}
			gridPlans.EndUpdate();
			gridPlans.SetSelected(0,true);
		}
	}
}

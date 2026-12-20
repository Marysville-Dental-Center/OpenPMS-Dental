// The gallery of the FB-4 follow-up FB-4e (docs/specs/fb4-revisions.md, section 8), drawn at 100% and 150% on DocScreenshots' fictional practice in
// a scratch database (DocScreenshotDb), with FB3Gallery's helpers: the tooth chart at its largest; the right-click menu of a group note's row
// (Open Group Note...); a group note opened for typing with its own right-click menu (Insert Auto Note..., Open Group Note...).
// FB-4f (section 9): the tooth chart's grip held while dragged to 1.6 times the usual size: before, the module laid out at that size at each step;
// after, a frame shows the size and the module is laid out when the grip is let go.
// Opt-in: OPMS_FB4E_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class FB4eGallery {
		public const string VARIABLE_FOLDER="OPMS_FB4E_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		public void Gallery_FB4e_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the FB-4e pictures.");
			}
			string skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					long patNum=docSampleData.PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					List<Procedure> listProcedures=Procedures.Refresh(patNum);
					long procNumGroup=FB2aScreenshots.InsertGroupNote(listProcedures.FindAll(x => x.ProcStatus==ProcStat.C && x.ProcDate==new DateTime(2025,12,9)));
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							FB3Gallery.Save(folder,"fb4e-tooth-chart-largest"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawChart(patNum,scale,controlChart => FB3Gallery.SetToothChartSize(controlChart,3,false)));
							FB3Gallery.Save(folder,"fb4e-row-menu-group-note"+suffix,listSaved,listFailed,() => FB3Gallery.DrawChartWithMenu(patNum,scale,procNumGroup));
							FB3Gallery.Save(folder,"fb4e-note-menu"+suffix,listSaved,listFailed,() => DrawNoteMenu(patNum,scale,procNumGroup));
							FB3Gallery.Save(folder,"fb4f-dragging-before"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawChart(patNum,scale,controlChart => FB3Gallery.SetToothChartSize(controlChart,RATIO_DRAGGED,false)));
							FB3Gallery.Save(folder,"fb4f-dragging"+suffix,listSaved,listFailed,() => FB3Gallery.DrawChart(patNum,scale,DragGrip));
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(20));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception) {
					//A failed drop leaves it on the local server: drop docs_screens_* by hand.
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			File.WriteAllLines(Path.Combine(folder,"fb4e-gallery-failed.txt"),listFailed);
			Assert.IsTrue(listSaved.Count>0,"No picture made: "+string.Join("; ",listFailed));
		}

		///<summary>The Chart with the group note opened for typing and the typing box's right-click menu drawn where a right-click in the note opens it.
		///</summary>
		private static Bitmap DrawNoteMenu(long patNum,float scale,long procNumGroup) {
			Bitmap bitmapMenu=null;
			Point pointMenu=Point.Empty;
			Bitmap bitmapModule=FB3Gallery.DrawChart(patNum,scale,controlChart => {
				GridOld gridProg=FB3Gallery.GetGridProg(controlChart);
				int rowIndex=(int)typeof(ControlChart).GetMethod("NoteRow_FindRowIndex",FLAGS).Invoke(controlChart,new object[] { procNumGroup });
				Rectangle rectangleNote=gridProg.GetRowNoteBounds(rowIndex,gridProg.NoteSpanStart);
				Point pointClick=new Point(rectangleNote.Left+rectangleNote.Width/3,rectangleNote.Top+rectangleNote.Height/2);
				typeof(ControlChart).GetMethod("NoteRow_Open",FLAGS).Invoke(controlChart,new object[] { rowIndex,pointClick });
				DocScreenshots.Settle();
				Control textNote=(Control)typeof(ControlChart).GetField("_textNoteRow",FLAGS).GetValue(controlChart);
				ContextMenuStrip contextMenuStrip=textNote.ContextMenuStrip;
				Point pointInBox=new Point(textNote.Width/3,Math.Min(textNote.Height/2,LayoutManagerScale(scale,8)));
				contextMenuStrip.Show(textNote,pointInBox);
				Application.DoEvents();
				try {
					bitmapMenu=new Bitmap(contextMenuStrip.Width,contextMenuStrip.Height,PixelFormat.Format24bppRgb);
					contextMenuStrip.DrawToBitmap(bitmapMenu,new Rectangle(Point.Empty,bitmapMenu.Size));
				}
				finally {
					contextMenuStrip.Close();
				}
				Point pointBox=DesignSheetWindows.GetBoundsIn(textNote,controlChart.Parent).Location;
				pointMenu=new Point(pointBox.X+pointInBox.X,pointBox.Y+pointInBox.Y);
			});
			if(bitmapMenu==null) {
				return bitmapModule;
			}
			using(bitmapMenu)
			using(Graphics g=Graphics.FromImage(bitmapModule)) {
				g.DrawImage(bitmapMenu,pointMenu.X,pointMenu.Y,bitmapMenu.Width,bitmapMenu.Height);
			}
			return bitmapModule;
		}

		///<summary>FB-4f: how far the gallery drags the grip: 1.6 times the tooth chart's usual size.</summary>
		private const double RATIO_DRAGGED=1.6;

		///<summary>FB-4f: the grip pressed and moved to the corner of the tooth chart at RATIO_DRAGGED, as the mouse does, and held there.</summary>
		private static void DragGrip(ControlChart controlChart) {
			FB3Gallery.SetToothChartSize(controlChart,1,false);
			Control grip=(Control)typeof(ControlChart).GetField("_panelToothChartGrip",FLAGS).GetValue(controlChart);
			typeof(ControlChart).GetMethod("panelToothChartGrip_MouseDown",FLAGS).Invoke(controlChart,new object[] { grip,new MouseEventArgs(MouseButtons.Left,1,4,4,0) });
			Rectangle rectangleLayout=(Rectangle)typeof(ControlChart).GetField("_rectangleToothChartLayout",FLAGS).GetValue(controlChart);
			Size sizeDragged=ToothChartResize.GetChartSize(rectangleLayout.Size,RATIO_DRAGGED);
			Point pointModule=new Point(rectangleLayout.Left+sizeDragged.Width,rectangleLayout.Top+sizeDragged.Height);
			Point pointGrip=grip.PointToClient(controlChart.PointToScreen(pointModule));
			typeof(ControlChart).GetMethod("panelToothChartGrip_MouseMove",FLAGS).Invoke(controlChart,new object[] { grip,new MouseEventArgs(MouseButtons.Left,0,pointGrip.X,pointGrip.Y,0) });
			DocScreenshots.Settle();
		}

		private static int LayoutManagerScale(float scale,int value) {
			return (int)Math.Round(value*scale);
		}
	}
}

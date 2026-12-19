// The mocks of RPT-PERIOD (docs/specs/report-periods.md) for the owner's review before the build: Reports > Standard, the Payments day
// sheet (two month calendars) and Production and Income (More Options), each as it is and with the period row put in by this test (the
// windows themselves are not changed yet), the new parts outlined in orange and explained in a band marked "MOCK: NOT BUILT". At 100%, on
// DocScreenshots' fictional practice in a scratch database. Opt-in: OPMS_RPTPERIOD_MOCKS names the folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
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
	public class RptPeriodMocks {
		private const string VARIABLE_FOLDER="OPMS_RPTPERIOD_MOCKS";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly Color _colorCallout=Color.FromArgb(232,112,0);

		[TestMethod]
		public void Mocks_RptPeriod_At100() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the RPT-PERIOD mocks.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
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
					DocSampleData.Insert();
					FB3Gallery.Save(folder,"rptperiod-reports-before",listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormReportsMore(),1f));
					FB3Gallery.Save(folder,"rptperiod-reports-mock",listSaved,listFailed,() => DrawMock(new FormReportsMore(),MockReports,new[] {
						"1  A period row above the lists, starting at Today. Every report opened from this window opens with this period.",
						"2  [<] [>] step it by its own length: a day, a week, a month, a quarter, a year (here: Today, back one day is Yesterday).",
						"   Production and Income's rows (Today, Yesterday, This Month, ...) still run at once for their own dates." }));
					FB3Gallery.Save(folder,"rptperiod-payments-before",listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormRpPaySheet(),1f));
					FB3Gallery.Save(folder,"rptperiod-payments-mock",listSaved,listFailed,() => DrawMock(new FormRpPaySheet(),MockPayments,new[] {
						"1  The period row above the two calendars (From and To). This week chosen: the calendars show Sunday to Saturday.",
						"   Picking a day on a calendar makes the period Custom (or the period it is). The window grows by the row; nothing else changes." }));
					FB3Gallery.Save(folder,"rptperiod-prodinc-before",listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormRpProdInc(),1f));
					FB3Gallery.Save(folder,"rptperiod-prodinc-mock",listSaved,listFailed,() => DrawMock(new FormRpProdInc(),MockProdInc,new[] {
						"1  The This button (a month at a time) becomes the Period box between the same arrows: Today ... Last year, Custom.",
						"   From and To stay. Daily / Monthly / Annual still choose how the report groups its rows." }));
				},TimeSpan.FromMinutes(10));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception ex) {
					listFailed.Add("The scratch database "+dbName+" was not dropped ("+ex.GetType().Name+"): drop docs_screens_* by hand.");
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			File.WriteAllLines(Path.Combine(folder,"rptperiod-mocks-failed.txt"),listFailed);
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		///<summary>The window drawn at 100% after mock changed it; the rectangles mock returns outlined and numbered; the band under it.</summary>
		private static Bitmap DrawMock(FormODBase form,Func<FormODBase,List<Rectangle>> funcMock,string[] arrayLines) {
			List<Rectangle> listRectangles=new List<Rectangle>();
			using Bitmap bitmapWindow=FB3Gallery.DrawDialogAt(form,1f,formShown => listRectangles=funcMock(formShown));
			using Font fontBand=new Font("Segoe UI",9.5f);
			using Font fontTitle=new Font("Segoe UI",10f,FontStyle.Bold);
			int heightLine=19;
			int heightBand=8+22+arrayLines.Length*heightLine+8;
			Bitmap bitmap=new Bitmap(Math.Max(bitmapWindow.Width,760),bitmapWindow.Height+heightBand);
			using Graphics g=Graphics.FromImage(bitmap);
			g.Clear(Color.White);
			g.DrawImage(bitmapWindow,0,0,bitmapWindow.Width,bitmapWindow.Height);
			g.SmoothingMode=SmoothingMode.AntiAlias;
			using Pen pen=new Pen(_colorCallout,2.5f);
			using SolidBrush brush=new SolidBrush(_colorCallout);
			using Font fontNumber=new Font("Segoe UI",9f,FontStyle.Bold);
			for(int i=0;i<listRectangles.Count;i++) {
				Rectangle rectangle=Rectangle.Inflate(listRectangles[i],3,3);
				g.DrawRectangle(pen,rectangle);
				Rectangle rectangleNumber=new Rectangle(rectangle.Right-9,rectangle.Top-9,18,18);
				g.FillEllipse(brush,rectangleNumber);
				TextRenderer.DrawText(g,(i+1).ToString(CultureInfo.InvariantCulture),fontNumber,rectangleNumber,Color.White,
					TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
			}
			g.SmoothingMode=SmoothingMode.None;
			int yBand=bitmapWindow.Height;
			using SolidBrush brushBand=new SolidBrush(Color.FromArgb(255,244,229));
			g.FillRectangle(brushBand,0,yBand,bitmap.Width,heightBand);
			g.FillRectangle(brush,0,yBand,bitmap.Width,3);
			TextRenderer.DrawText(g,"MOCK: NOT BUILT",fontTitle,new Point(8,yBand+8),_colorCallout);
			for(int i=0;i<arrayLines.Length;i++) {
				TextRenderer.DrawText(g,arrayLines[i],fontBand,new Point(8,yBand+8+22+i*heightLine),Color.FromArgb(40,40,40));
			}
			return bitmap;
		}

		///<summary>Reports > Standard: a group "Every report opens with this period" with the period row and From and To, everything under the
		///menu moved down by it.</summary>
		private static List<Rectangle> MockReports(FormODBase form) {
			Control root=form.PanelClient??(Control)form;
			LayoutManagerForms layoutManager=form.GetLayoutManager();
			int yTop=28;
			int heightGroup=58;
			int dy=heightGroup+UiGrid.PAD;
			MoveDown(form,root,yTop,dy);
			OpenPmsDental.UI.GroupBox groupBox=new OpenPmsDental.UI.GroupBox { Location=new Point(UiGrid.PAD,yTop+4),Size=new Size(root.Width-2*UiGrid.PAD,heightGroup),
				Text="Every report opens with this period",Name="groupPeriod" };
			layoutManager.Add(groupBox,root);
			ControlReportPeriod controlReportPeriod=new ControlReportPeriod { Location=new Point(UiGrid.PAD,24),Name="controlReportPeriod" };
			layoutManager.Add(controlReportPeriod,groupBox);
			int x=controlReportPeriod.Right+UiGrid.SIBLING_GAP*2;
			Label labelFrom=new Label { Location=new Point(x,24),Size=new Size(40,UiGrid.FIELD_HEIGHT),Text="From",TextAlign=ContentAlignment.MiddleRight };
			layoutManager.Add(labelFrom,groupBox);
			ValidDate textFrom=new ValidDate { Location=new Point(labelFrom.Right+UiGrid.LABEL_GAP,24),Size=new Size(100,UiGrid.FIELD_HEIGHT) };
			layoutManager.Add(textFrom,groupBox);
			Label labelTo=new Label { Location=new Point(textFrom.Right+UiGrid.ITEM_GAP,24),Size=new Size(26,UiGrid.FIELD_HEIGHT),Text="To",TextAlign=ContentAlignment.MiddleRight };
			layoutManager.Add(labelTo,groupBox);
			ValidDate textTo=new ValidDate { Location=new Point(labelTo.Right+UiGrid.LABEL_GAP,24),Size=new Size(100,UiGrid.FIELD_HEIGHT) };
			layoutManager.Add(textTo,groupBox);
			controlReportPeriod.Bind(() => (PIn.Date(textFrom.Text),PIn.Date(textTo.Text)),(dateFrom,dateTo) => {
				textFrom.Text=dateFrom.ToShortDateString();
				textTo.Text=dateTo.ToShortDateString();
			});
			controlReportPeriod.SetPeriod(EnumReportPeriod.Today);
			DocScreenshots.Settle();
			Rectangle rectangleRow=ToRoot(root,controlReportPeriod);
			return new List<Rectangle> { Rectangle.Union(rectangleRow,ToRoot(root,textTo)),
				new Rectangle(rectangleRow.X,rectangleRow.Y,ControlReportPeriod.WIDTH_ARROW,rectangleRow.Height) };
		}

		///<summary>The Payments day sheet: the period row above its two calendars, which move down with everything under them.</summary>
		private static List<Rectangle> MockPayments(FormODBase form) {
			Control root=form.PanelClient??(Control)form;
			LayoutManagerForms layoutManager=form.GetLayoutManager();
			MonthCalendarOD date1=(MonthCalendarOD)form.GetType().GetField("date1",FLAGS)!.GetValue(form)!;
			MonthCalendarOD date2=(MonthCalendarOD)form.GetType().GetField("date2",FLAGS)!.GetValue(form)!;
			int dy=UiGrid.FIELD_HEIGHT+1+UiGrid.SIBLING_GAP;
			MoveDown(form,root,date1.Top,dy,x => x.Left<date2.Right);
			ControlReportPeriod controlReportPeriod=new ControlReportPeriod { Location=new Point(date1.Left,UiGrid.PAD),Name="controlReportPeriod" };
			layoutManager.Add(controlReportPeriod,root);
			controlReportPeriod.Bind(() => (date1.GetDateSelected(),date2.GetDateSelected()),(dateFrom,dateTo) => {
				date1.SetDateSelected(dateFrom);
				date2.SetDateSelected(dateTo);
			});
			controlReportPeriod.SetPeriod(EnumReportPeriod.ThisWeek);
			DocScreenshots.Settle();
			return new List<Rectangle> { Rectangle.Union(ToRoot(root,controlReportPeriod),Rectangle.Union(ToRoot(root,date1),ToRoot(root,date2))) };
		}

		///<summary>Production and Income: the period row in place of the arrows and This in its Date Range box.</summary>
		private static List<Rectangle> MockProdInc(FormODBase form) {
			Control root=form.PanelClient??(Control)form;
			LayoutManagerForms layoutManager=form.GetLayoutManager();
			Control butLeft=(Control)form.GetType().GetField("butLeft",FLAGS)!.GetValue(form)!;
			Control butThis=(Control)form.GetType().GetField("butThis",FLAGS)!.GetValue(form)!;
			Control butRight=(Control)form.GetType().GetField("butRight",FLAGS)!.GetValue(form)!;
			ValidDate textFrom=(ValidDate)form.GetType().GetField("textDateFrom",FLAGS)!.GetValue(form)!;
			ValidDate textTo=(ValidDate)form.GetType().GetField("textDateTo",FLAGS)!.GetValue(form)!;
			butLeft.Visible=false;
			butThis.Visible=false;
			butRight.Visible=false;
			ControlReportPeriod controlReportPeriod=new ControlReportPeriod { Location=new Point(textFrom.Left,butLeft.Top),Name="controlReportPeriod" };
			layoutManager.Add(controlReportPeriod,butLeft.Parent!);
			controlReportPeriod.Bind(() => (PIn.Date(textFrom.Text),PIn.Date(textTo.Text)),(dateFrom,dateTo) => {
				textFrom.Text=dateFrom.ToShortDateString();
				textTo.Text=dateTo.ToShortDateString();
			});
			controlReportPeriod.SetPeriod(EnumReportPeriod.ThisMonth);
			DocScreenshots.Settle();
			return new List<Rectangle> { ToRoot(root,controlReportPeriod) };
		}

		///<summary>Grows the window by dy and moves every control of root at or under yTop (that funcWhich takes) down by dy, keeping its size,
		///through the layout manager so the move holds.</summary>
		private static void MoveDown(FormODBase form,Control root,int yTop,int dy,Func<Control,bool>? funcWhich=null) {
			LayoutManagerForms layoutManager=form.GetLayoutManager();
			List<(Control Control,Rectangle Bounds)> listMoves=root.Controls.Cast<Control>()
				.Where(x => x.Top>=yTop && (funcWhich==null || funcWhich(x) || x.Top>yTop+150))
				.Select(x => (x,x.Bounds)).ToList();
			form.Height+=dy;
			if(form.PanelClient!=null) {
				form.PanelClient.Height+=dy;
			}
			DocScreenshots.Settle();
			foreach((Control control,Rectangle bounds) in listMoves) {
				layoutManager.Move(control,new Rectangle(bounds.X,bounds.Y+dy,bounds.Width,bounds.Height));
			}
		}

		private static Rectangle ToRoot(Control root,Control control) {
			return root.RectangleToClient(control.Parent!.RectangleToScreen(control.Bounds));
		}
	}
}

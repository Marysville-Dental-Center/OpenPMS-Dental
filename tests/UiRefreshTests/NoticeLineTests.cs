// API-READS, piece L5 (docs/specs/api-reads.md, sections 4.4 and 15.2; owner, 2026-12-27: "Somewhere more visible"): the line across the main window that says that changes made on other
// computers may not show by themselves. The window is a stand-in with the main window's docked parts, laid out by its layout manager; no database. The pictures, with a synthetic
// day on a scratch database, are opt-in: OPMS_NOTICELINE_GALLERY names the folder; files <before|after|as-of|not-read>-<100|150>.png: nothing to say, the line of L5, and with the time of the module (READS-ASOF).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class NoticeLineTests {
		private static readonly DateTimeOffset _dateTimeRight=new DateTimeOffset(2026,12,11,10,42,0,TimeSpan.Zero);
		private static string Notice => ApiStreamWatch.GetNoticeLost(_dateTimeRight);
		///<summary>READS-ASOF: the longest that the line says, with a day.</summary>
		private static string NoticeLongest => ApiStreamWatch.GetNoticeLostAsOf(_dateTimeRight,_dateTimeRight.AddDays(1));

		private class Rig:IDisposable {
			public readonly HostFormOD Host;
			public readonly NoticeLine Line=new NoticeLine { Dock=DockStyle.Top };
			public readonly ToolBarOD ToolBar=new ToolBarOD { Dock=DockStyle.Top,Bounds=new Rectangle(51,0,100,25) };
			public readonly ModuleBar Bar=new ModuleBar { Dock=DockStyle.Left,Bounds=new Rectangle(0,0,51,600) };
			public readonly MenuOD Menu=new MenuOD { Dock=DockStyle.Top,Bounds=new Rectangle(0,0,100,24) };

			///<summary>Added in the main window's order: the last is docked first.</summary>
			public Rig(int width,float scale) {
				Host=new HostFormOD(new Size(width,600));
				LayoutManagerForms layoutManager=Host.GetLayoutManager();
				if(Host.PanelClient==null || Host.PanelBorders==null) {
					layoutManager.SetPanelClient(Host);
				}
				foreach(Control control in new Control[] { ToolBar,Bar,Line,Menu }) {
					layoutManager.Add(control,Host.PanelClient);
				}
				layoutManager.SetScaleMS(scale);
				Host.PanelClient!.Size=new Size((int)(width*scale),(int)(600*scale));
				LayOut();
			}

			public void LayOut() {
				Host.GetLayoutManager().LayoutControlBoundsAndFonts(Host.PanelClient);
				Line.LayOut(Host.GetLayoutManager());
			}

			public Rectangle[] GetBounds() {
				return new[] { Menu.Bounds,Line.Bounds,Bar.Bounds,ToolBar.Bounds };
			}

			public void Dispose() {
				Host.Dispose();
			}
		}

		private static void Run(Action action) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
				action();
			},TimeSpan.FromMinutes(2));
		}

		[TestMethod]
		public void TheText_SaysSinceWhenAndThatItReconnects() {
			Run(() => Assert.AreEqual("Since 10:42 AM, changes made on other computers may not show by themselves. Open PMS is reconnecting.",
				ApiStreamWatch.GetNoticeLost(new DateTimeOffset(2026,12,11,10,42,0,TimeSpan.Zero)).Replace('\u202F',' ')));
		}

		///<summary>Without a notice the window is as it was before there was a line; with one, all that is under the menu bar is lower by its height; gone again, all is back.</summary>
		[TestMethod]
		public void TheLine_TakesItsRowUnderTheMenuBar_AndGivesItBack() {
			Run(() => {
				foreach(float scale in new[] { 1f,1.5f }) {
					using Rig rig=new Rig(1200,scale);
					LayoutManagerForms layoutManager=rig.Host.GetLayoutManager();
					Rectangle[] arrayBefore=rig.GetBounds();
					Assert.AreEqual(rig.Menu.Bottom,rig.Bar.Top,"No line, no room for one.");
					Assert.AreEqual(rig.Menu.Bottom,rig.ToolBar.Top);
					Assert.IsFalse(rig.Line.SetNotice("",false,layoutManager));
					Assert.IsTrue(rig.Line.SetNotice(Notice,true,layoutManager));
					rig.LayOut();
					Assert.AreEqual(rig.Menu.Bottom,rig.Line.Top);
					Assert.AreEqual(layoutManager.Scale(NoticeLine.HEIGHT_SHOWN),rig.Line.Height);
					Assert.AreEqual(rig.Host.PanelClient!.Width,rig.Line.Width,"the whole width");
					Assert.AreEqual(rig.Line.Bottom,rig.Bar.Top,"The module bar is under the line, not behind it.");
					Assert.AreEqual(rig.Line.Bottom,rig.ToolBar.Top);
					Assert.IsFalse(rig.Line.SetNotice("Another text.",true,layoutManager),"Another text moves nothing.");
					Assert.IsTrue(rig.Line.SetNotice("",false,layoutManager));
					rig.LayOut();
					CollectionAssert.AreEqual(arrayBefore,rig.GetBounds());
				}
			});
		}

		[TestMethod]
		public void TextAndRefresh_AreWhole_AndInANarrowWindowRefreshStays() {
			Run(() => {
				foreach(float scale in new[] { 1f,1.5f }) {
					foreach(int width in new[] { 1920,1024,400 }) {
						using Rig rig=new Rig(width,scale);
						rig.Line.SetNotice(NoticeLongest,true,rig.Host.GetLayoutManager());
						rig.LayOut();
						System.Windows.Forms.Label label=rig.Line.Controls.OfType<System.Windows.Forms.Label>().Single();
						OpenPmsDental.UI.Button button=rig.Line.Controls.OfType<OpenPmsDental.UI.Button>().Single();
						string where=width+" at "+scale;
						Assert.IsTrue(button.Right<=rig.Line.Width && button.Bottom<rig.Line.Height && button.Left>=label.Right,where+": "+button.Bounds);
						if(width>=1024) {
							Assert.IsTrue(TextRenderer.MeasureText(label.Text,label.Font).Width<=label.Width,where+": the text is cut.");
						}
						Assert.IsTrue(TextRenderer.MeasureText(label.Text,label.Font).Height<=label.Height,where);
					}
				}
			});
		}

		///<summary>Refresh asks for the module that is shown; a session that has ended has none, as nothing could be read.</summary>
		[TestMethod]
		public void Refresh_IsTheOnlyButton_AndIsLeftOutWhenTheSessionHasEnded() {
			Run(() => {
				using Rig rig=new Rig(1200,1f);
				int count=0;
				rig.Line.RefreshClick+=(sender,e) => count++;
				using Form formShown=ProgressRingTests.ShowWindowOffScreen();
				rig.Host.PanelClient!.Parent=formShown;
				rig.Line.SetNotice(Notice,true,rig.Host.GetLayoutManager());
				OpenPmsDental.UI.Button button=rig.Line.Controls.OfType<OpenPmsDental.UI.Button>().Single();
				Assert.IsTrue(button.Visible);
				button.PerformClick();
				Assert.AreEqual(1,count);
				rig.Line.SetNotice(ApiSession.MessageEnded,false,rig.Host.GetLayoutManager());
				Assert.IsFalse(button.Visible);
				Assert.IsTrue(rig.Line.Visible);
			});
		}

		///<summary>The main window's own code: the line is added before the menu bar is put behind it, and is laid out with the rest.</summary>
		[TestMethod]
		public void TheMainWindow_HasTheLineInItsLayout() {
			string source=File.ReadAllText(Path.Combine(RepoPaths.Root(),"OpenPmsDental","Main Modules","FormOpenDental.cs"));
			int indexBar=source.IndexOf("LayoutManager.Add(moduleBar,this);",StringComparison.Ordinal);
			int indexLine=source.IndexOf("InitializeNoticeLine();",StringComparison.Ordinal);
			int indexMenu=source.IndexOf("menuMain.SendToBack();",StringComparison.Ordinal);
			Assert.IsTrue(indexBar>0 && indexBar<indexLine && indexLine<indexMenu);
			int indexLayout=source.IndexOf("private void LayoutControls(){",StringComparison.Ordinal);
			StringAssert.Contains(source.Substring(indexLayout,2000),"_noticeLine?.LayOut(LayoutManager);");
		}

		[TestMethod]
		public void Gallery_NoticeLine_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_NOTICELINE_GALLERY")??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: OPMS_NOTICELINE_GALLERY names the folder.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listSaved=new List<string>();
			List<string> listFailed=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture!;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					FormOpenDental.PatNumCur=docSampleData.PatNumSelected;
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							foreach(string state in new[] { "before","after","as-of","not-read" }) {
								string notice=state switch {
									"after" => Notice,
									"as-of" => ApiStreamWatch.GetNoticeLostAsOf(_dateTimeRight,_dateTimeRight),
									"not-read" => ApiStreamWatch.GetNoticeUnanswered(_dateTimeRight,_dateTimeRight),
									_ => "",
								};
								DocScreenshots.Save(folder,state+"-"+(int)Math.Round(scale*100),listSaved,listFailed,() => Draw(docSampleData,scale,notice));
							}
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(10));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception ex) {
					Console.WriteLine("The scratch database "+dbName+" was not dropped: "+ex.GetType().Name);
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.HasCount(8,listSaved);
		}

		private static Bitmap Draw(DocSampleData docSampleData,float scale,string notice) {
			using MenuOD menuOD=new MenuOD();
			AlertsOneGallery.FillMenuBar(menuOD,AlertList.GetMenuText(1,new WorkflowAlertStatus(WorkflowAlertMonitorState.Counted,2,false,""),notice).Suffix);
			using NoticeLine noticeLine=new NoticeLine();
			return DocScreenshots.DrawModule(EnumModuleType.Appointments,new ControlAppt(),control => {
				ControlAppt controlAppt=(ControlAppt)control;
				controlAppt.InitializeOnStartup();
				controlAppt.ModuleSelected(docSampleData.PatNumSelected);
				controlAppt.ModuleSelected(docSampleData.DateAppointments);
			},scale,menuMain:menuOD,noticeLine:noticeLine,notice:notice);
		}
	}
}

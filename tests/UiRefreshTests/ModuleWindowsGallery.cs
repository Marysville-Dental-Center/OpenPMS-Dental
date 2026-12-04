// The gallery of FB-2c-1 (docs/specs/fb2-modules-side-by-side.md, 7.3): the module bar with its window menu and the look of a module in its own
// window ("before": the bar as it was), and the Family and Account modules moved into FormModuleWindow (LayoutManagerForms.TransferTo, as the
// main window moves them) at the window's first size and at its minimum, at 100% and 150%. The modules show the fictional practice of
// DocSampleData on a scratch database, as DocScreenshots does.
// Opt-in: OPMS_FB2C_GALLERY names the folder; OPMS_FB2C_GALLERY_BEFORE=1 draws the bar as it was. Nothing is shown.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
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
	public class ModuleWindowsGallery {
		public const string VARIABLE_FOLDER="OPMS_FB2C_GALLERY";

		[TestMethod]
		public void Gallery_ModuleWindows_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the FB-2c pictures.");
			}
			bool isBefore=Environment.GetEnvironmentVariable("OPMS_FB2C_GALLERY_BEFORE")=="1";
			Directory.CreateDirectory(folder);
			if(isBefore) {
				StaRunnerHelpers.RunSta(() => {
					NoDatabaseGuard.Install();
					foreach(float scale in new[] { 1f,1.5f }) {
						using Bitmap bitmap=DrawBar(isAfter:false,scale);
						bitmap.Save(Path.Combine(folder,"fb2c-modulebar-before-"+Percent(scale)+".png"),ImageFormat.Png);
					}
				});
				return;
			}
			string skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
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
							string suffix="-after-"+Percent(scale);
							DocScreenshots.Save(folder,"fb2c-modulebar"+suffix,listSaved,listFailed,() => DrawBar(isAfter:true,scale));
							foreach(bool isMinimum in new[] { false,true }) {
								Size sizeClient96=new Size(1180,720);//the first size on a 1920 x 1080 monitor beside the main window
								string size=isMinimum ? "-minimum" : "";
								DocScreenshots.Save(folder,"fb2c-window-family"+size+suffix,listSaved,listFailed,() => DrawWindow(EnumModuleType.Family,new ControlFamily(),
									control => {
										((ControlFamily)control).InitializeOnStartup();
										((ControlFamily)control).ModuleSelected(docSampleData.PatNumSelected);
									},isMinimum ? new Size(940,600) : sizeClient96,scale));
								DocScreenshots.Save(folder,"fb2c-window-account"+size+suffix,listSaved,listFailed,() => DrawWindow(EnumModuleType.Account,new ControlAccount(),
									control => {
										((ControlAccount)control).InitializeOnStartup();
										((ControlAccount)control).ModuleSelected(docSampleData.PatNumSelected);
										((ControlAccount)control).LayoutPanelsAndRefreshMainGrids();
										((GridOD)GridColumnFitTests.GetField(control,"gridAccount")).ScrollToTop();
									},isMinimum ? new Size(990,600) : sizeClient96,scale));
							}
							//FB-2c-2 to FB-2c-4: the other modules in their window at their minimum (ModuleWindowRules.GetMinimumSize96), where nothing may be cut.
							DocScreenshots.Save(folder,"fb2c-window-appointments-minimum"+suffix,listSaved,listFailed,() => DrawWindow(EnumModuleType.Appointments,new ControlAppt(),
								control => {
									ControlAppt controlAppt=(ControlAppt)control;
									controlAppt.InitializeOnStartup();
									controlAppt.ModuleSelected(docSampleData.PatNumSelected);
									controlAppt.ModuleSelected(docSampleData.DateAppointments);
								},ModuleWindowRules.GetMinimumSize96(EnumModuleType.Appointments),scale));
							DocScreenshots.Save(folder,"fb2c-window-treatplan-minimum"+suffix,listSaved,listFailed,() => DrawWindow(EnumModuleType.TreatPlan,new ControlTreat(),
								control => {
									((ControlTreat)control).InitializeOnStartup();
									((ControlTreat)control).ModuleSelected(docSampleData.PatNumSelected);
								},ModuleWindowRules.GetMinimumSize96(EnumModuleType.TreatPlan),scale));
							DocScreenshots.Save(folder,"fb2c-window-manage-minimum"+suffix,listSaved,listFailed,() => DrawWindow(EnumModuleType.Manage,new ControlManage(),
								control => {
									((ControlManage)control).InitializeOnStartup();
									((ControlManage)control).ModuleSelected(docSampleData.PatNumSelected);
								},ModuleWindowRules.GetMinimumSize96(EnumModuleType.Manage),scale));
							try {
								DocScreenshots.Save(folder,"fb2c-window-chart-minimum"+suffix,listSaved,listFailed,() => DrawWindow(EnumModuleType.Chart,new ControlChart(),
									control => {
										ControlChart controlChart=(ControlChart)control;
										controlChart.Pd=new PatientData();//the main window gives the module its patient data
										FB2aScreenshots.SetMainWindowStandIn();
										controlChart.InitializeOnStartup();
										object gridProg=GridColumnFitTests.GetField(controlChart,"gridProg");
										System.Reflection.EventInfo eventInfoPage=gridProg.GetType().GetEvent("PageChanged");
										if(eventInfoPage!=null) {
											eventInfoPage.AddEventHandler(gridProg,Delegate.CreateDelegate(eventInfoPage.EventHandlerType,
												typeof(FB2aScreenshots).GetMethod(nameof(FB2aScreenshots.OnPageChanged),System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)));
										}
										controlChart.ModuleSelected(docSampleData.PatNumSelected);
									},ModuleWindowRules.GetMinimumSize96(EnumModuleType.Chart),scale));
							}
							finally {
								FB2aScreenshots.ClearMainWindowStandIn();
							}
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(15));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				FormOpenDental.PatNumCur=0;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception) {
					//A failed drop leaves it on the local server: drop docs_screens_* by hand.
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			File.WriteAllLines(Path.Combine(folder,"fb2c-failed.txt"),listFailed);
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		private static string Percent(float scale) {
			return ((int)Math.Round(scale*100)).ToString(CultureInfo.InvariantCulture);
		}

		///<summary>The module bar with Appointments shown; after: Family in its own window (the outline look and the window mark) and the menu of a
		///right-click on Account beside it.</summary>
		private static Bitmap DrawBar(bool isAfter,float scale) {
			Size sizeClient=new Size((int)Math.Round(330*scale),(int)Math.Round(500*scale));
			using HostFormOD hostFormOD=new HostFormOD(sizeClient);
			LayoutManagerForms layoutManager=hostFormOD.GetLayoutManager();
			layoutManager.SetScaleMS(scale);
			if(hostFormOD.PanelClient==null) {
				layoutManager.SetPanelClient(hostFormOD);
			}
			ModuleBar moduleBar=new ModuleBar();
			moduleBar.Bounds=new Rectangle(0,0,51,500);
			moduleBar.Dock=DockStyle.Left;
			layoutManager.Add(moduleBar,hostFormOD.PanelClient);
			layoutManager.LayoutControlBoundsAndFonts(hostFormOD.PanelClient);
			DesignSheetWindows.CreateHandles(hostFormOD);
			moduleBar.SelectedModule=EnumModuleType.Appointments;
			if(isAfter) {
				moduleBar.SetPlace(EnumModuleType.Family,EnumModulePlace.OwnWindow);
			}
			DocScreenshots.Settle();
			Bitmap bitmap=DesignSheetWindows.Capture(hostFormOD.PanelClient,Rectangle.Empty);
			if(!isAfter) {
				return bitmap;
			}
			//The menu of a right-click on Account, drawn where it opens (at the mouse, over the Account button).
			using ContextMenuStrip contextMenuStrip=new ContextMenuStrip();
			contextMenuStrip.Font=new Font(contextMenuStrip.Font.FontFamily,contextMenuStrip.Font.Size*scale);
			contextMenuStrip.Items.Add(new ToolStripMenuItem("Open in its own window") { ShortcutKeyDisplayString="Shift+Click" });
			contextMenuStrip.CreateControl();
			contextMenuStrip.PerformLayout();
			Size sizeMenu=contextMenuStrip.GetPreferredSize(Size.Empty);
			contextMenuStrip.Size=sizeMenu;
			using Bitmap bitmapMenu=new Bitmap(sizeMenu.Width,sizeMenu.Height);
			contextMenuStrip.DrawToBitmap(bitmapMenu,new Rectangle(Point.Empty,sizeMenu));
			int idxAccount=moduleBar.IndexOf(EnumModuleType.Account);
			int y=layoutManager.Scale(57)*idxAccount+layoutManager.Scale(20);//the buttons are 57 px high at 96 dpi
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.DrawImage(bitmapMenu,layoutManager.Scale(36),y);
			}
			return bitmap;
		}

		///<summary>The module filled in a main window, then moved into its own window as FormOpenDental moves it, and drawn there.</summary>
		private static Bitmap DrawWindow(EnumModuleType moduleType,UserControl controlModule,Action<UserControl> actionSelect,Size sizeClient96,float scale) {
			using HostFormOD hostFormOD=new HostFormOD(DocScreenshots.SizeMain);
			LayoutManagerForms layoutManagerMain=hostFormOD.GetLayoutManager();
			if(hostFormOD.PanelClient==null) {
				layoutManagerMain.SetPanelClient(hostFormOD);
			}
			Size sizeMain=hostFormOD.PanelClient.ClientSize;
			controlModule.Bounds=new Rectangle(51,25,sizeMain.Width-51,sizeMain.Height-25);
			layoutManagerMain.Add(controlModule,hostFormOD.PanelClient);
			layoutManagerMain.LayoutControlBoundsAndFonts(hostFormOD.PanelClient);
			DesignSheetWindows.CreateHandles(hostFormOD);
			using FormModuleWindow formModuleWindow=new FormModuleWindow(moduleType,moduleType.ToString(),sizeClient96);
			LayoutManagerForms layoutManagerWindow=formModuleWindow.GetLayoutManager();
			formModuleWindow.ClientSize=sizeClient96;
			if(formModuleWindow.PanelClient==null) {
				layoutManagerWindow.SetPanelClient(formModuleWindow);
			}
			Size sizeScaled=new Size((int)Math.Round(sizeClient96.Width*scale),(int)Math.Round(sizeClient96.Height*scale));
			if(scale!=1f) {
				layoutManagerWindow.SetScaleMS(scale);
				formModuleWindow.ClientSize=sizeScaled;
			}
			formModuleWindow.PanelClient.Size=sizeScaled;
			layoutManagerMain.TransferTo(layoutManagerWindow,controlModule,formModuleWindow);
			DesignSheetWindows.CreateHandles(formModuleWindow);
			if(formModuleWindow.PanelClient.Size!=sizeScaled) {
				formModuleWindow.PanelClient.Size=sizeScaled;
			}
			layoutManagerWindow.LayoutControlBoundsAndFonts(formModuleWindow.PanelClient);
			Assert.AreSame(formModuleWindow.PanelClient,controlModule.Parent);
			Assert.AreEqual(sizeScaled,controlModule.Size,"the module fills its window");
			actionSelect(controlModule);
			DocScreenshots.Settle();
			return DesignSheetWindows.Capture(formModuleWindow.PanelClient,Rectangle.Empty);
		}
	}
}

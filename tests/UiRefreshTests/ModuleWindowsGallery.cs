// The gallery of FB-2c-1 (docs/specs/fb2-modules-side-by-side.md, 7.3): the module bar with its window menu and the look of a module in its own
// window ("before": the bar as it was), and the Family and Account modules moved into FormModuleWindow (LayoutManagerForms.TransferTo, as the
// main window moves them) at the window's first size and at its minimum, at 100% and 150%. The modules show the fictional practice of
// DocSampleData on a scratch database, as DocScreenshots does.
// Opt-in: OPMS_FB2C_GALLERY names the folder; OPMS_FB2C_GALLERY_BEFORE=1 draws the bar as it was. Nothing is shown.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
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
							DocScreenshots.Save(folder,"fb2c-modulebar-right"+suffix,listSaved,listFailed,() => DrawBar(isAfter:true,scale,isRight:true));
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
						//5.11: the right side of the main window. The module area of a 1920 px screen at 100% (less the module bar), of a 2880 px one at 150%,
						//and of a 2560 px one at 100% for Appointments and the Chart; then a 1920 px screen at 150%, where the two do not fit.
						Action<UserControl> actionFamily=control => {
							((ControlFamily)control).InitializeOnStartup();
							((ControlFamily)control).ModuleSelected(docSampleData.PatNumSelected);
						};
						Action<UserControl> actionAccount=control => {
							((ControlAccount)control).InitializeOnStartup();
							((ControlAccount)control).ModuleSelected(docSampleData.PatNumSelected);
							((ControlAccount)control).LayoutPanelsAndRefreshMainGrids();
							((GridOD)GridColumnFitTests.GetField(control,"gridAccount")).ScrollToTop();
						};
						DocScreenshots.Save(folder,"fb2c-right-family-account-after-100",listSaved,listFailed,() => DrawRightSide(EnumModuleType.Family,new ControlFamily(),
							actionFamily,EnumModuleType.Account,new ControlAccount(),actionAccount,new Size(1869,990),1f));
						DocScreenshots.Save(folder,"fb2c-right-family-account-after-150",listSaved,listFailed,() => DrawRightSide(EnumModuleType.Family,new ControlFamily(),
							actionFamily,EnumModuleType.Account,new ControlAccount(),actionAccount,new Size(2829,1490),1.5f));
						try {
							DocScreenshots.Save(folder,"fb2c-right-appointments-chart-after-100",listSaved,listFailed,() => DrawRightSide(EnumModuleType.Appointments,new ControlAppt(),
								control => {
									ControlAppt controlAppt=(ControlAppt)control;
									controlAppt.InitializeOnStartup();
									controlAppt.ModuleSelected(docSampleData.PatNumSelected);
									controlAppt.ModuleSelected(docSampleData.DateAppointments);
								},EnumModuleType.Chart,new ControlChart(),
								control => {
									ControlChart controlChart=(ControlChart)control;
									controlChart.Pd=new PatientData();
									FB2aScreenshots.SetMainWindowStandIn();
									controlChart.InitializeOnStartup();
									object gridProg=GridColumnFitTests.GetField(controlChart,"gridProg");
									System.Reflection.EventInfo eventInfoPage=gridProg.GetType().GetEvent("PageChanged");
									if(eventInfoPage!=null) {//the main window's page handler, as in the window gallery above
										eventInfoPage.AddEventHandler(gridProg,Delegate.CreateDelegate(eventInfoPage.EventHandlerType,
											typeof(FB2aScreenshots).GetMethod(nameof(FB2aScreenshots.OnPageChanged),System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)));
									}
									controlChart.ModuleSelected(docSampleData.PatNumSelected);
								},new Size(2509,990),1f));
						}
						finally {
							FB2aScreenshots.ClearMainWindowStandIn();
						}
						DocScreenshots.Save(folder,"fb2c-right-narrow-after-150",listSaved,listFailed,() => DrawNarrow(new ControlFamily(),actionFamily,new Size(1869,990),1.5f));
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
		private static Bitmap DrawBar(bool isAfter,float scale,bool isRight=false) {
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
			moduleBar.SelectedModule=isRight ? EnumModuleType.Family : EnumModuleType.Appointments;
			if(isRight) {//5.11: Family shown, Account on the right side
				moduleBar.SetPlace(EnumModuleType.Account,EnumModulePlace.RightSide);
			}
			else if(isAfter) {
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
			contextMenuStrip.Items.Add(new ToolStripMenuItem(isRight ? "Remove from the right side" : "Show on the right side"));
			contextMenuStrip.CreateControl();
			contextMenuStrip.PerformLayout();
			Size sizeMenu=contextMenuStrip.GetPreferredSize(Size.Empty);
			contextMenuStrip.Size=sizeMenu;
			using Bitmap bitmapMenu=new Bitmap(sizeMenu.Width,sizeMenu.Height);
			contextMenuStrip.DrawToBitmap(bitmapMenu,new Rectangle(Point.Empty,sizeMenu));
			int idxAccount=moduleBar.IndexOf(EnumModuleType.Account);
			int y=layoutManager.Scale(57)*idxAccount+layoutManager.Scale(20);//the buttons are 57 px high at 96 dpi
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.DrawImage(bitmapMenu,layoutManager.Scale(isRight ? 54 : 36),y);//beside the bar when the button's mark is the subject
			}
			return bitmap;
		}

		///<summary>The main window's module area sizeArea (pixels at the scale): the left module filling it, then the right one moved beside it by
		///ModuleSideHost as FormOpenDental moves it, at the widths ModuleWindowRules gives, with the chooser; both drawn.</summary>
		internal static Bitmap DrawRightSide(EnumModuleType moduleLeft,UserControl controlLeft,Action<UserControl> actionLeft,
			EnumModuleType moduleRight,UserControl controlRight,Action<UserControl> actionRight,Size sizeArea,float scale)
		{
			using HostFormOD hostFormOD=new HostFormOD(sizeArea);
			LayoutManagerForms layoutManager=hostFormOD.GetLayoutManager();
			if(hostFormOD.PanelClient==null) {
				layoutManager.SetPanelClient(hostFormOD);
			}
			hostFormOD.ClientSize=sizeArea;
			hostFormOD.PanelClient.Size=sizeArea;
			//Not docked: a test window is clamped to this computer's screen, so the module area is a panel of its own size, drawn as it is.
			//Added at 96 dpi, as the program adds its modules; the layout manager scales them.
			Size sizeArea96=new Size((int)Math.Round(sizeArea.Width/scale),(int)Math.Round(sizeArea.Height/scale));
			Panel panelArea=new Panel { Name="panelArea",Bounds=new Rectangle(Point.Empty,sizeArea96) };
			layoutManager.Add(panelArea,hostFormOD.PanelClient);
			foreach(UserControl control in new[] { controlLeft,controlRight }) {
				control.Bounds=new Rectangle(Point.Empty,sizeArea96);
				control.Dock=DockStyle.Fill;
				layoutManager.Add(control,panelArea);
			}
			controlRight.Visible=false;
			layoutManager.SetScaleMS(scale);//after the modules are added, as the main window's scale is applied after its modules are added
			layoutManager.LayoutControlBoundsAndFonts(hostFormOD.PanelClient);
			DesignSheetWindows.CreateHandles(hostFormOD);
			layoutManager.Move(panelArea,new Rectangle(Point.Empty,sizeArea));
			int widthArea96=layoutManager.Unscale(panelArea.ClientSize.Width);
			Assert.IsTrue(ModuleWindowRules.TryGetSideWidths(widthArea96,moduleLeft,moduleRight,0,out int widthLeft96,out int widthRight96),"the two fit in "+widthArea96);
			ModuleSideHost moduleSideHost=new ModuleSideHost(layoutManager,panelArea);
			moduleSideHost.Show(controlRight,widthRight96);
			List<KeyValuePair<string,object>> listItems=new List<KeyValuePair<string,object>>();
			listItems.Add(new KeyValuePair<string,object>("None ("+ModuleWindowRules.GetModuleName(moduleLeft)+" alone)",EnumModuleType.None));
			foreach(EnumModuleType moduleType in ModuleWindowRules.GetRightChoices(moduleLeft)) {
				listItems.Add(new KeyValuePair<string,object>(ModuleWindowRules.GetModuleName(moduleType),moduleType));
			}
			listItems.Add(new KeyValuePair<string,object>("Open "+ModuleWindowRules.GetModuleName(moduleRight)+" in its own window","window"));
			moduleSideHost.SetChooser("Beside "+ModuleWindowRules.GetModuleName(moduleLeft)+":",listItems,listItems.FindIndex(x => Equals(x.Value,moduleRight)));
			DesignSheetWindows.CreateHandles(hostFormOD);
			moduleSideHost.LayOut();
			Assert.AreSame(moduleSideHost.PanelRight,controlRight.Parent);
			Assert.IsTrue(Math.Abs(controlLeft.Width-layoutManager.Scale(widthLeft96))<=2,"the left module's width: "+controlLeft.Width);
			Assert.IsTrue(controlRight.Width>=layoutManager.Scale(ModuleWindowRules.GetSideMinimumWidth96(moduleRight))-2,"the right module's width: "+controlRight.Width);
			actionLeft(controlLeft);
			actionRight(controlRight);
			moduleSideHost.LayOut();
			DocScreenshots.Settle();
			return DesignSheetWindows.Capture(panelArea,Rectangle.Empty);
		}

		///<summary>A module area too narrow for two at 150%: Family alone, with the module bar's right-click on Account drawn over it, where Show on the
		///right side is off and says why.</summary>
		private static Bitmap DrawNarrow(UserControl controlLeft,Action<UserControl> actionLeft,Size sizeArea,float scale) {
			using HostFormOD hostFormOD=new HostFormOD(sizeArea);
			LayoutManagerForms layoutManager=hostFormOD.GetLayoutManager();
			layoutManager.SetScaleMS(scale);
			if(hostFormOD.PanelClient==null) {
				layoutManager.SetPanelClient(hostFormOD);
			}
			hostFormOD.ClientSize=sizeArea;
			hostFormOD.PanelClient.Size=sizeArea;
			controlLeft.Bounds=new Rectangle(0,0,(int)Math.Round(sizeArea.Width/scale),(int)Math.Round(sizeArea.Height/scale));//at 96 dpi
			controlLeft.Dock=DockStyle.Fill;
			layoutManager.Add(controlLeft,hostFormOD.PanelClient);
			layoutManager.LayoutControlBoundsAndFonts(hostFormOD.PanelClient);
			DesignSheetWindows.CreateHandles(hostFormOD);
			int widthArea96=layoutManager.Unscale(hostFormOD.PanelClient.ClientSize.Width);
			Assert.IsFalse(ModuleWindowRules.TryGetSideWidths(widthArea96,EnumModuleType.Family,EnumModuleType.Account,0,out _,out _),"too narrow: "+widthArea96);
			actionLeft(controlLeft);
			DocScreenshots.Settle();
			Bitmap bitmap=DesignSheetWindows.Capture(hostFormOD.PanelClient,Rectangle.Empty);
			using ContextMenuStrip contextMenuStrip=new ContextMenuStrip();
			contextMenuStrip.Font=new Font(contextMenuStrip.Font.FontFamily,contextMenuStrip.Font.Size*scale);
			contextMenuStrip.Items.Add(new ToolStripMenuItem("Open in its own window") { ShortcutKeyDisplayString="Shift+Click" });
			contextMenuStrip.Items.Add(new ToolStripMenuItem("Show on the right side") { Enabled=false });
			contextMenuStrip.Items.Add(new ToolStripMenuItem("Not enough room beside Family: open it in its own window instead.") { Enabled=false });
			contextMenuStrip.CreateControl();
			contextMenuStrip.PerformLayout();
			Size sizeMenu=contextMenuStrip.GetPreferredSize(Size.Empty);
			contextMenuStrip.Size=sizeMenu;
			using Bitmap bitmapMenu=new Bitmap(sizeMenu.Width,sizeMenu.Height);
			contextMenuStrip.DrawToBitmap(bitmapMenu,new Rectangle(Point.Empty,sizeMenu));
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.DrawImage(bitmapMenu,layoutManager.Scale(8),layoutManager.Scale(140));//where it opens beside the Account button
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

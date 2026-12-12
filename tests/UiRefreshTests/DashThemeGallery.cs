// DASH-THEME (docs/specs/dash-theme.md): the gallery of the dashboard's windows with their content (docs/port-notes/DASH-THEME.md). Each
// window is built as the other galleries build windows (WindowBuilder: the designer's controls, no database), its graphs filled with synthetic
// points (twelve months of production in round numbers, three providers), laid out at 100% and 150%, settled as a shown window is, and drawn
// whole with its title bar (PlainLookCopy.CaptureWindow). Opt-in: OPMS_DASH_THEME_GALLERY names the folder; the pictures are
// <name>-<100|150>.png, the same names from main and from the change, for tools/New-UiGallery.ps1.
// Synthetic data only; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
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
using System.Windows.Forms.DataVisualization.Charting;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalGraph;
using UiRefreshTests.Scan;
using UiRefreshTests.TextFit;

namespace UiRefreshTests {
	[TestClass]
	public class DashThemeGallery {
		public const string VARIABLE_FOLDER="OPMS_DASH_THEME_GALLERY";

		[TestMethod]
		public void Gallery_DashTheme() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the DASH-THEME gallery.");
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				bool isBuildingBefore=WindowBuilder.IsBuildingByConstructor;
				WindowBuilder.IsBuildingByConstructor=true;
				ToolStripRenderer toolStripRendererBefore=ToolStripManager.Renderer;
				ToolStripManager.Renderer=new UiToolStripRenderer();
				//The cells' options read preferences in their constructors (the broken appointment procedure, clinics on or off): a synthetic cache with
				//every preference "0" (off, none), emptied after the pictures.
				List<OpenPmsDentalBusiness.Pref> listPrefs=new List<OpenPmsDentalBusiness.Pref>();
				foreach(OpenPmsDentalBusiness.PrefName prefName in Enum.GetValues(typeof(OpenPmsDentalBusiness.PrefName))) {
					listPrefs.Add(new OpenPmsDentalBusiness.Pref { PrefNum=listPrefs.Count+1,PrefName=prefName.ToString(),ValueString="0" });
				}
				OpenPmsDentalBusiness.Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(listPrefs));
				OpenPmsDentalBusiness.Clinics.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ClinicCrud.ListToTable(new List<OpenPmsDentalBusiness.Clinic>()));
				OpenPmsDentalBusiness.Providers.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ProviderCrud.ListToTable(new List<OpenPmsDentalBusiness.Provider>()));
				OpenPmsDentalBusiness.Defs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.DefCrud.ListToTable(new List<OpenPmsDentalBusiness.Def>()));
				//A cell placed in the dashboard starts its data threads (DashboardCache): they find no database here and end; the pictures take
				//their points from FillFilter.
				ODThread.RegisterForUnhandledExceptions(null,(exception,text) => { });
				try {
					foreach(string name in new[] { "editcell","dashboard","nameprompt","printsettings","printimage",
						"sample-clinicedit","sample-clearinghouseedit","sample-labresultedit","capturenotice","acquirestatus" })
					{
						foreach(float scale in new[] { 1f,1.5f }) {
							FitGallery.SetGalleryFont("program");
							PlainLookCopy.SetFrameScaleForTest(typeof(GraphQuantityOverTime).Assembly,scale);
							try {
								using(Bitmap bitmap=Draw(listScanTypes,name,scale)) {
									bitmap.Save(Path.Combine(folder,name+"-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
								}
								countPictures++;
							}
							catch(Exception exception) {
								listFailed.Add(name+"-"+scale+": "+exception);
							}
							finally {
								PlainLookCopy.SetFrameScaleForTest(typeof(GraphQuantityOverTime).Assembly,0);
								UiTheme.SetFontForTest(null);
								DefaultFontOverride.Set(TextFitFontOption.Today,1f);
							}
						}
					}
				}
				finally {
					ODThread.RegisterForUnhandledExceptions(null,null);
					OpenPmsDentalBusiness.Prefs.ClearCache();
					OpenPmsDentalBusiness.Clinics.ClearCache();
					OpenPmsDentalBusiness.Providers.ClearCache();
					OpenPmsDentalBusiness.Defs.ClearCache();
					ToolStripManager.Renderer=toolStripRendererBefore;
					WindowBuilder.IsBuildingByConstructor=isBuildingBefore;
				}
			},TimeSpan.FromMinutes(10));
			File.WriteAllLines(Path.Combine(folder,"gallery-failed.txt"),listFailed);
			Assert.AreEqual(0,listFailed.Count,string.Join(Environment.NewLine,listFailed));
			Assert.AreEqual(20,countPictures);
		}

		private static Bitmap Draw(List<ScanType> listScanTypes,string name,float scale) {
			if(name=="capturenotice" || name=="acquirestatus") {
				return DrawCaptureWindow(name,scale);
			}
			if(name.StartsWith("sample-")) {
				return DrawProgramWindow(listScanTypes,name switch {
					"sample-clinicedit" => "OpenPmsDental.FormClinicEdit",
					"sample-clearinghouseedit" => "OpenPmsDental.FormClearinghouseEdit",
					_ => "OpenPmsDental.FormEhrLabResultEdit2014",
				},scale);
			}
			string window=name switch {
				"editcell" => "OpenPmsDentalGraph.FormDashboardEditCell",
				"dashboard" => "OpenPmsDentalGraph.FormDashboardEditTab",
				"nameprompt" => "OpenPmsDentalGraph.FormDashboardNamePrompt",
				"printsettings" => "OpenPmsDentalGraph.FormPrintSettings",
				_ => "OpenPmsDentalGraph.FormPrintImage",
			};
			ScanType scanType=listScanTypes.First(x => x.WindowKey==window);
			using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
			Form form=builtWindow.Form;
			List<GraphQuantityOverTimeFilter> listFilters=new List<GraphQuantityOverTimeFilter>();
			if(name=="editcell") {
				GraphQuantityOverTimeFilter filter=NewFilter(DashboardCellType.ProductionGraph,"Production - Last 12 Months");
				filter.Dock=DockStyle.Fill;
				((SplitContainer)GetField(form,"splitContainer")).Panel1.Controls.Add(filter);
				form.Text="Edit Cell - ProductionGraph";
				listFilters.Add(filter);
			}
			if(name=="dashboard") {
				form.Text="Graphic Reports - Default";
				Control dashboardTabCtrl=(Control)GetField(form,"dashboardTabControl");
				DashboardPanelCtrl dashboardPanelCtrl=NewPanel(2,3,new[] { DashboardCellType.ProductionGraph,DashboardCellType.IncomeGraph,
					DashboardCellType.BrokenApptGraph,DashboardCellType.AccountsReceivableGraph,DashboardCellType.NewPatientsGraph,DashboardCellType.ProductionGraph });
				listFilters.AddRange(GetFilters(dashboardPanelCtrl));
				Call(dashboardTabCtrl,"AddTabPage","Practice Defaults",dashboardPanelCtrl);
			}
			if(name=="printsettings") {
				//The window GraphQuantityOverTime.PrintPreview opens: a copy of the cell's chart and legend, its page drawn at Load.
				GraphQuantityOverTimeFilter filter=NewFilter(DashboardCellType.ProductionGraph,"Production - Last 12 Months");
				FillFilter(filter);
				form.Dispose();
				Form formPrint=new FormPrintSettings(filter.Graph.GetChartForPrinting(),(OpenPmsDentalGraph.Legend)GetField(filter.Graph,"chartLegend1"));
				return DrawShown(builtWindow,formPrint,scale,new List<GraphQuantityOverTimeFilter>(),"FormPrintSettings_Load");
			}
			if(name=="printimage") {
				//Print Page: the tab's charts on one page, drawn at Load.
				DashboardPanelCtrl dashboardPanelCtrl=NewPanel(1,2,new[] { DashboardCellType.ProductionGraph,DashboardCellType.IncomeGraph });
				foreach(GraphQuantityOverTimeFilter filter in GetFilters(dashboardPanelCtrl)) {
					FillFilter(filter);
				}
				form.Dispose();
				Form formPrint=new FormPrintImage(dashboardPanelCtrl);
				return DrawShown(builtWindow,formPrint,scale,new List<GraphQuantityOverTimeFilter>(),"FormPrintSettings_Load");
			}
			if(scale!=1f) {
				builtWindow.LayOutAt(scale);
			}
			FitGallery.SettleAfterHandles(builtWindow);
			if(scale!=1f) {
				GridStyleGallery.ScaleFontsAsWindowsDoes(form,scale);
			}
			DesignSheetWindows.CreateHandles(form);
			FitGallery.HideDatePickerCalendars(form);
			foreach(GraphQuantityOverTimeFilter filter in listFilters) {
				FillFilter(filter);
			}
			return PlainLookCopy.CaptureWindow(form);
		}

		///<summary>A print window, made after its graphs are filled (its constructor copies the chart), scaled as the other windows and loaded as
		///on screen (its Load handler draws its page).</summary>
		private static Bitmap DrawShown(BuiltWindow builtWindow,Form form,float scale,List<GraphQuantityOverTimeFilter> listFilters,string nameLoad) {
			try {
				if(scale!=1f) {
					form.Scale(new SizeF(scale,scale));
					GridStyleGallery.ScaleFontsAsWindowsDoes(form,scale);
				}
				DesignSheetWindows.CreateHandles(form);
				MethodInfo? methodInfo=form.GetType().GetMethod(nameLoad,BindingFlags.Instance|BindingFlags.NonPublic);
				methodInfo?.Invoke(form,new object[] { form,EventArgs.Empty });
				Application.DoEvents();
				//The preview's pages are made when it first paints on screen: made here (its private ComputePreview) before the window is drawn.
				foreach(PrintPreviewControl printPreviewControl in FindAll<PrintPreviewControl>(form)) {
					typeof(PrintPreviewControl).GetMethod("ComputePreview",BindingFlags.Instance|BindingFlags.NonPublic)?.Invoke(printPreviewControl,null);
					printPreviewControl.Invalidate();
				}
				Application.DoEvents();
				return PlainLookCopy.CaptureWindow(form);
			}
			finally {
				form.Dispose();
			}
		}

		///<summary>A dashboard tab's panel with its cells as the dashboard makes them (DashboardPanelCtrl.SetCellLayout), row by row.</summary>
		private static DashboardPanelCtrl NewPanel(int rows,int columns,DashboardCellType[] arrayTypes) {
			List<DashboardCell> listCells=new List<DashboardCell>();
			for(int i=0;i<arrayTypes.Length;i++) {
				listCells.Add(new DashboardCell { CellRow=i/columns,CellColumn=i%columns,CellType=arrayTypes[i] });
			}
			DashboardLayout dashboardLayout=new DashboardLayout { DashboardTabName="Practice Defaults",DashboardRows=rows,DashboardColumns=columns,Cells=listCells };
			DashboardPanelCtrl dashboardPanelCtrl=new DashboardPanelCtrl(dashboardLayout);
			dashboardPanelCtrl.SetCellLayout(rows,columns,listCells,null,null);
			return dashboardPanelCtrl;
		}

		///<summary>The imaging device library's two small windows (internal: made by reflection, as the window checks make them), with synthetic
		///texts, after the program's start-up hooks (LayoutManagerForms.SetLooksScale: CaptureWindowLook.ActionAttach), loaded as on screen.</summary>
		private static Bitmap DrawCaptureWindow(string name,float scale) {
			OpenPmsDental.LayoutManagerForms.SetLooksScale();
			Assembly assembly=Assembly.Load("ImagingDeviceManager");
			BindingFlags bindingFlags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
			Form form;
			if(name=="capturenotice") {
				form=(Form)Activator.CreateInstance(assembly.GetType("ImagingDeviceManager.UI.CaptureNoticeWindow",true)!,bindingFlags,null,
					new object[] { "The scanner ended without an image. Nothing was saved; scan again." },null)!;
			}
			else {
				object controller=Activator.CreateInstance(assembly.GetType("ImagingDeviceManager.UI.AcquireStatusController",true)!,bindingFlags,null,
					new object?[] { null,false,null,"2 images received earlier are waiting to be assigned." },null)!;
				form=(Form)Activator.CreateInstance(assembly.GetType("ImagingDeviceManager.UI.AcquireStatusWindow",true)!,bindingFlags,null,
					new object[] { controller },null)!;
			}
			Font? fontScaled=null;
			try {
				if(scale!=1f) {
					//Both size themselves from their font (AutoScaleMode None), which Windows gives at the monitor's dpi: the notice was laid out
					//in its constructor (scaled here as a whole), the status window lays itself out again at Load (only its font is scaled).
					if(name=="capturenotice") {
						form.Scale(new SizeF(scale,scale));
						GridStyleGallery.ScaleFontsAsWindowsDoes(form,scale);
					}
					else {
						fontScaled=new Font(form.Font.FontFamily,form.Font.Size*scale,form.Font.Style);//its controls inherit it
						form.Font=fontScaled;
					}
				}
				DesignSheetWindows.CreateHandles(form);
				typeof(Form).GetMethod("OnLoad",bindingFlags)!.Invoke(form,new object[] { EventArgs.Empty });
				Application.DoEvents();
				return PlainLookCopy.CaptureWindow(form);
			}
			finally {
				form.Dispose();
				fontScaled?.Dispose();
			}
		}

		///<summary>The inventory's evidence (docs/port-notes/DASH-THEME.md): a program window (FormODBase) whose designer makes plain Windows Forms
		///controls, drawn as UiEdgeGallery draws windows (its client area), to show that the program's looks take its stock controls.</summary>
		private static Bitmap DrawProgramWindow(List<ScanType> listScanTypes,string window,float scale) {
			ScanType scanType=listScanTypes.First(x => x.WindowKey==window);
			using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
			Control root=builtWindow.Root;
			if(root is OpenPmsDental.FormODBase formODBase && formODBase.PanelClient!=null) {
				root=formODBase.PanelClient;
			}
			if(scale!=1f) {
				builtWindow.LayOutAt(scale);
			}
			FitGallery.SettleAfterHandles(builtWindow);
			if(scale!=1f) {
				GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
			}
			DesignSheetWindows.CreateHandles(root);
			FitGallery.HideDatePickerCalendars(root);
			return DesignSheetWindows.Capture(root,new Rectangle(Point.Empty,root.Size));
		}

		///<summary>Every control of the type in the control's tree.</summary>
		private static List<T> FindAll<T>(Control control) where T:Control {
			List<T> listFound=new List<T>();
			foreach(Control child in control.Controls) {
				if(child is T found) {
					listFound.Add(found);
				}
				listFound.AddRange(FindAll<T>(child));
			}
			return listFound;
		}

		///<summary>The panel's graph cells, row by row.</summary>
		private static List<GraphQuantityOverTimeFilter> GetFilters(Control control) {
			List<GraphQuantityOverTimeFilter> listFilters=new List<GraphQuantityOverTimeFilter>();
			foreach(Control child in control.Controls) {
				if(child is GraphQuantityOverTimeFilter filter) {
					listFilters.Add(filter);
					continue;
				}
				listFilters.AddRange(GetFilters(child));
			}
			return listFilters;
		}

		///<summary>A graph cell as the dashboard makes it, its data about to come from FillFilter (the database is never read).</summary>
		private static GraphQuantityOverTimeFilter NewFilter(DashboardCellType dashboardCellType,string title) {
			GraphQuantityOverTimeFilter filter=new GraphQuantityOverTimeFilter(dashboardCellType);
			filter.Graph.GraphTitle=title;
			return filter;
		}

		///<summary>Twelve months of synthetic points for three providers, drawn into the cell's chart.</summary>
		private static void FillFilter(GraphQuantityOverTimeFilter filter) {
			GraphQuantityOverTime graph=filter.Graph;
			graph.GetRawData=() => {
				List<GraphQuantityOverTime.GraphPointBase> listPoints=new List<GraphQuantityOverTime.GraphPointBase>();
				DateTime dateFirst=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).AddMonths(-12);//the twelve whole months before this one
				string[] arrayProviders={ "Provider A","Provider B","Provider C" };
				for(int month=0;month<12;month++) {
					for(int p=0;p<arrayProviders.Length;p++) {
						listPoints.Add(new GraphQuantityOverTime.GraphPointBase {
							SeriesName=arrayProviders[p],
							DateStamp=dateFirst.AddMonths(month).AddDays(3),
							Val=1000*(p+2)+250*((month*(p+1))%5),
							Count=10+month+p,
						});
					}
				}
				return listPoints;
			};
			graph.IsLoading=false;
			graph.TriggerGetData(filter);
		}

		private static object GetField(object instance,string name) {
			for(Type? type=instance.GetType();type!=null;type=type.BaseType) {
				FieldInfo? fieldInfo=type.GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
				if(fieldInfo!=null) {
					return fieldInfo.GetValue(instance)!;
				}
			}
			throw new InvalidOperationException(instance.GetType().Name+" has no field "+name);
		}

		private static object? Call(object instance,string name,params object[] arrayArgs) {
			MethodInfo methodInfo=instance.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)
				?? throw new InvalidOperationException(instance.GetType().Name+" has no method "+name);
			return methodInfo.Invoke(instance,arrayArgs);
		}
	}
}

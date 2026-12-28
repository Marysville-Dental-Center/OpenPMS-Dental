// ALERTS-ONE (docs/specs/consistency-fixes.md, section 4; owner, 2026-12-11, "one alert list, in the Alerts menu"): the gallery the owner reviews,
// drawn with no database at 100% and 150%:
// - menubar: the main menu bar's Alerts (n). Before: the program's 1 unread alert; after: the program's 1 and the OpenPMS API's 2 open ones, 3.
// - main-toolbar: the main toolbar as the code builds it (read from the source, UiEntryPointTests.ReadMainToolBar, with "Example Link" for the
//   program links and "Inbox" for the CRM's count). Before: with Workflow alerts (2) at the end; after: without it.
// - alerts-window-program and alerts-window-workflow: the Alerts window (FormAlerts, from its designer: WindowBuilder) with fictional alerts.
//   Before: the program's two alerts only (the same picture under both names); after: with the three workflow alerts (one acknowledged, so Read
//   says Ack), a program alert selected, then the failed delivery selected (Open to Claims to Send, Acknowledge and Resolve, Delete disabled, the
//   detail under the grid), then (alerts-window-acknowledged, after only) the acknowledged payer site's alert (Open, Resolve).
// The Workflow window without its Alerts tab is drawn by tests/OpenPmsApiTests/WorkflowWindowGallery.cs (state runs; before, state alerts).
// The same file runs on main's tree for the before pictures (with AlertList.cs beside it; FormAlerts' new members are reached by reflection).
// Opt-in: OPMS_ALERTSONE_GALLERY names the folder, OPMS_ALERTSONE_SIDE is before or after (default after). Files <side>/<name>-<100|150>.png.
// Fictional values only.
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
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using UiRefreshTests.Scan;
using UiRefreshTests.Toolbars;
using UiRefreshTests.UiEntryPoints;

namespace UiRefreshTests {
	[TestClass]
	public class AlertsOneGallery {
		public const string VARIABLE_FOLDER="OPMS_ALERTSONE_GALLERY";
		public const string VARIABLE_SIDE="OPMS_ALERTSONE_SIDE";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly DateTimeOffset _dateTimeNow=new DateTimeOffset(2026,12,11,16,15,0,TimeSpan.Zero);

		[TestMethod]
		public void Gallery_AlertsOne_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder, "+VARIABLE_SIDE+" before or after.");
			}
			bool isAfter=Environment.GetEnvironmentVariable(VARIABLE_SIDE)!="before";
			string folderSide=Path.Combine(folder,isAfter ? "after" : "before");
			Directory.CreateDirectory(folderSide);
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
				List<string> listToolBar=UiEntryPointTests.ReadMainToolBar(RepoPaths.Root());
				ScanType scanType=WindowBuilder.GetScanTypes().First(x => x.WindowKey=="OpenPmsDental.FormAlerts");
				foreach(float scale in new[] { 1f,1.5f }) {
					string suffix="-"+(int)Math.Round(scale*100)+".png";
					using(Bitmap bitmap=DrawMenuBar(scale,isAfter)) {
						bitmap.Save(Path.Combine(folderSide,"menubar"+suffix),ImageFormat.Png);
					}
					using(Bitmap bitmap=DrawToolBar(listToolBar,scale)) {
						bitmap.Save(Path.Combine(folderSide,"main-toolbar"+suffix),ImageFormat.Png);
					}
					DrawAlerts(scanType,scale,isAfter,1,Path.Combine(folderSide,"alerts-window-program"+suffix));
					DrawAlerts(scanType,scale,isAfter,isAfter ? 2 : 1,Path.Combine(folderSide,"alerts-window-workflow"+suffix));
					countPictures+=4;
					if(isAfter) {
						DrawAlerts(scanType,scale,isAfter,4,Path.Combine(folderSide,"alerts-window-acknowledged"+suffix));
					}
				}
			},TimeSpan.FromMinutes(10));
			Assert.AreEqual(8,countPictures);
		}

		///<summary>The how-to's picture (docs/how-to/use-the-workflow-window.md): the Alerts window with both kinds, the failed delivery selected, at
		///100%. Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder; file howto-alerts-window.png.</summary>
		[TestMethod]
		public void HowToScreenshot_AlertsWindow() {
			string folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder);
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
				ScanType scanType=WindowBuilder.GetScanTypes().First(x => x.WindowKey=="OpenPmsDental.FormAlerts");
				DrawAlerts(scanType,1f,isAfter:true,2,Path.Combine(folder,"howto-alerts-window.png"));
			},TimeSpan.FromMinutes(5));
		}

		#region Menu bar
		///<summary>The menu bar's top items with Alerts (n) as the program sets it: before the program's count alone, after with the API's open alerts.
		///</summary>
		private static Bitmap DrawMenuBar(float scale,bool isAfter) {
			return DrawMenuBar(scale,isAfter ? AlertList.GetMenuText(1,new WorkflowAlertStatus(WorkflowAlertMonitorState.Counted,2,false,"")).Suffix : " (1)");
		}

		internal static Bitmap DrawMenuBar(float scale,string suffix) {
			using MenuOD menuOD=new MenuOD();
			menuOD.LayoutManager=new LayoutManagerForms();
			menuOD.LayoutManager.SetScaleMS(scale);
			menuOD.Font=new Font(UiTheme.FONT_FAMILY_TODAY,8.25f*scale);
			menuOD.Size=new Size((int)(760*scale),(int)(24*scale));
			FillMenuBar(menuOD,suffix);
			using Form form=new Form();
			form.Controls.Add(menuOD);
			menuOD.CreateControl();
			return DesignSheetWindows.Capture(menuOD,Rectangle.Empty);
		}

		internal static void FillMenuBar(MenuOD menuOD,string suffix) {
			menuOD.BeginUpdate();
			foreach(string text in new[] { "Log &Off","&File","&Setup","&Lists","&Reports","&Tools" }) {
				menuOD.Add(new MenuItemOD(text));
			}
			MenuItemOD menuItemAlerts=new MenuItemOD("Alerts"+suffix);
			menuItemAlerts.ForeColor=Color.Red;//red while n is above 0, as the program sets it
			menuOD.Add(menuItemAlerts);
			menuOD.Add(new MenuItemOD("&Help"));
			menuOD.EndUpdate();
		}
		#endregion Menu bar

		#region Main toolbar
		///<summary>The main toolbar for a window 1366 wide, as UiOrgGallery draws it: Open Dental's buttons as the code makes them, "Example Link" for the
		///program links' buttons and the program's counts where the code adds them ("Inbox (3)", "Workflow alerts (2)" while it is there).
		///</summary>
		private static Bitmap DrawToolBar(List<string> listToolBar,float scale) {
			ToolBarSource toolBarSource=ToolBarSources.ReadAll().First(x => x.Id=="main");
			List<ToolBarButtonSource> listOd=toolBarSource.ListButtons.ToList();
			ToolBarSource toolBarSourceDrawn=new ToolBarSource { Id="main",Title=toolBarSource.Title,File=toolBarSource.File,Method=toolBarSource.Method,
				Field=toolBarSource.Field,TypeImageList=toolBarSource.TypeImageList,FieldImageList=toolBarSource.FieldImageList,FuncWidth=toolBarSource.FuncWidth };
			foreach(string item in listToolBar) {
				string text=item.Substring("Main toolbar > ".Length);
				switch(text) {
					case "(program links)":
						toolBarSourceDrawn.ListButtons.Add(new ToolBarButtonSource { Text="Example Link" });
						break;
					case "call:AddCrmInboxButton":
						toolBarSourceDrawn.ListButtons.Add(new ToolBarButtonSource { Text=FormOpenDental.MakeCrmInboxButton("3","").Text });
						break;
					case "call:AddWorkflowToolBarButton":
						toolBarSourceDrawn.ListButtons.Add(new ToolBarButtonSource { Text="Workflow alerts (2)" });
						break;
					default:
						ToolBarButtonSource toolBarButtonSource=listOd.FirstOrDefault(x => x.Text==text);
						if(toolBarButtonSource!=null) {
							toolBarSourceDrawn.ListButtons.Add(toolBarButtonSource);
						}
						break;
				}
			}
			ImageList imageList=ToolBarModel.GetImageList(toolBarSource);
			Font font=ToolBarFitTests.GetFonts().First().Item2??new Font(UiTheme.FONT_FAMILY_TODAY,8.25f);
			using Font fontScaled=new Font(font.FontFamily,font.Size*scale);
			int width=UiTheme.ScaleI(ToolBarSources.GetModuleWidth(1366),scale);
			int height=UiTheme.ScaleI(ToolBarModel.HEIGHT_TOOLBAR,scale);
			using ToolBarOD toolBarOD=ToolBarModel.BuildToolBarOD(toolBarSourceDrawn,imageList,width,fontScaled);
			toolBarOD.LayoutManager.SetScaleMS(scale);
			toolBarOD.Size=new Size(width,height);
			foreach(ODToolBarButton odToolBarButton in toolBarOD.Buttons) {

				if(odToolBarButton.Text=="Workflow alerts (2)") {
					odToolBarButton.IsRed=true;
				}
			}
			return ToolBarPictureTests.Draw(toolBarOD);
		}
		#endregion Main toolbar

		#region Alerts window
		///<summary>The Alerts window with the fictional alerts and the row selected: 1 the second program alert; after, 2 the failed delivery and 4 the
		///acknowledged payer site's alert.</summary>
		internal static void DrawAlerts(ScanType scanType,float scale,bool isAfter,int row,string path,string line="") {
			using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
			Control root=builtWindow.Root;
			if(scale!=1f) {
				builtWindow.LayOutAt(scale);
			}
			FitGallery.SettleAfterHandles(builtWindow);
			if(scale!=1f) {
				GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
			}
			DesignSheetWindows.CreateHandles(root);
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException("FormAlerts has no form.");
			Fill(form,isAfter);
			form.GetType().GetMethod("SetWorkflowLine",FLAGS)!.Invoke(form,new object[] { line });
			GridOD gridMain=(GridOD)Get(form,"gridMain");
			gridMain.SetSelected(row,true);
			MethodInfo methodInfo=form.GetType().GetMethod("gridAlerts_CellClick",FLAGS) ?? throw new MissingMethodException("FormAlerts","gridAlerts_CellClick");
			methodInfo.Invoke(form,new object[] { gridMain,new ODGridClickEventArgs(3,row,MouseButtons.Left) });
			DocScreenshots.Settle();
			using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
			bitmap.Save(path,ImageFormat.Png);
		}

		///<summary>Two program alerts (the first read by this user) and, after, three workflow alerts handed to the window as its read would.</summary>
		private static void Fill(Form form,bool isAfter) {
			List<AlertItem> listAlertItems=new List<AlertItem> {
				new AlertItem { AlertItemNum=41,Type=AlertType.Generic,Description="Maintenance due 12/18/2026: Sterilizer spore test",
					Actions=ActionType.MarkAsRead|ActionType.OpenForm,FormToOpen=FormType.FormMaintenanceBoard },
				new AlertItem { AlertItemNum=42,Type=AlertType.Generic,Description="Low stock: Prophy paste, mint (2 left, reorder at 5)",
					Actions=ActionType.MarkAsRead|ActionType.OpenForm|ActionType.Delete,FormToOpen=FormType.FormSupplyInventory },
			};
			Set(form,"ListAlertItems",listAlertItems);
			Set(form,"ListAlertReads",new List<AlertRead> { new AlertRead(41,7) });
			Set(form,"_gridNum",0);
			if(isAfter) {
				Set(form,"AlertListWorkflow",new AlertListWorkflow {
					Access=new WorkflowAccess(new HashSet<string>(ApiOperations.All.Select(x => x.OperationId)),x => true),
					Time=WorkflowTime.FromZoneName("America/Los_Angeles"),
					FuncUserName=x => x==7 ? "Sam Rivera" : "Jordan Lee",
				});
				Set(form,"_listWorkflowAlerts",GetWorkflowAlerts());
			}
			form.GetType().GetMethod("FillGrid",FLAGS)!.Invoke(form,null);
		}

		///<summary>The API's alerts: a failed delivery (open, an error three times), a failed run (open), and a payer's site that needs a person
		///(acknowledged with a note).</summary>
		public static List<WorkflowAlert> GetWorkflowAlerts() {
			return new List<WorkflowAlert> {
				new WorkflowAlert { AlertNum=7,Kind="DeliveryFailed",Severity="Error",State="Open",Title="Claim delivery failed",
					Detail="The payer's site refused the subscriber ID.",Source="clearinghouse",Resource="/clearinghouse/deliveries/31",Occurrences=3,
					DateTimeRaised=_dateTimeNow.AddHours(-3),DateTimeLastOccurred=_dateTimeNow.AddMinutes(-20) },
				new WorkflowAlert { AlertNum=8,Kind="JobFailed",Severity="Warning",State="Open",Title="The morning staff list failed",
					Detail="The task list it posts to was deleted.",Source="workflow",Resource="/workflow/runs/12",JobNum=3,RunNum=12,Occurrences=1,
					DateTimeRaised=_dateTimeNow.AddHours(-1) },
				new WorkflowAlert { AlertNum=9,Kind="NeedsPerson",Severity="Warning",State="Acknowledged",Title="A payer's site needs a person",
					Detail="Enter the code sent to the practice's registered phone.",Source="clearinghouse",Resource="/clearinghouse/interventions/5",
					Occurrences=1,DateTimeRaised=_dateTimeNow.AddMinutes(-50),DateTimeAcknowledged=_dateTimeNow.AddMinutes(-45),AcknowledgedByUserNum=7,
					AcknowledgeNote="Called the payer; waiting for the code." },
			};
		}

		private static object Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) ?? throw new InvalidOperationException(name+" is null.");
		}

		private static void Set(Form form,string name,object value) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			fieldInfo.SetValue(form,value);
		}
		#endregion Alerts window
	}
}

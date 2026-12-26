// UI-ORG-1 (docs/specs/ui-organization.md, 4.9): the before/after gallery of the WinForms places that change, at 100% and 150%: the Setup menu and its
// Manage, Imaging and OpenPMS API submenus drawn open (from the menu code, read as UiEntryPointTests reads it, with what is shown for a user with Setup
// on a computer with an OpenPMS API address before the CRM check has answered), the main toolbar (Open Dental's buttons, a fictional program link
// and the program's counts where the code adds them), the Manage module's Daily group, Inventory Setup and the standard reports window's lists (the
// default database's reports). "before" reads the source of main (OPMS_UIORG1_SOURCE names its root) and leaves out what UI-ORG-1 added to a window;
// "after" is this tree. Opt-in: OPMS_UIORG1_GALLERY names the folder, OPMS_UIORG1_SIDE is before or after. Nothing is shown; no database.
// Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using UiRefreshTests.Scan;
using UiRefreshTests.Toolbars;

namespace UiRefreshTests.UiEntryPoints {
	[TestClass]
	public class UiOrgGallery {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly float[] _arrayScales={ 1f,1.5f };

		[TestMethod]
		public void Gallery_UiOrg1_WinFormsPlaces() {
			string folder=Environment.GetEnvironmentVariable("OPMS_UIORG1_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UIORG1_GALLERY names the folder, OPMS_UIORG1_SIDE before or after, OPMS_UIORG1_SOURCE the source root.");
			}
			bool isAfter=Environment.GetEnvironmentVariable("OPMS_UIORG1_SIDE")!="before";
			string root=Environment.GetEnvironmentVariable("OPMS_UIORG1_SOURCE");
			if(string.IsNullOrEmpty(root)) {
				root=RepoPaths.Root();
			}
			Directory.CreateDirectory(folder);
			StaRunnerHelpers.RunSta(() => {
				NoDatabaseGuard.Install();
				List<string> listMenu=ReadMenuWithSeparators(root);
				List<string> listToolBar=UiEntryPointTests.ReadMainToolBar(root);
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				foreach(float scale in _arrayScales) {
					string suffix="-"+(int)Math.Round(scale*100)+".png";
					foreach(string menu in new[] { "Setup","Setup > Manage","Setup > Imaging","Setup > OpenPMS API" }) {
						using Bitmap bitmap=DrawMenu(listMenu,menu,isAfter,scale);
						if(bitmap!=null) {
							bitmap.Save(Path.Combine(folder,"menu-"+menu.Replace(" > ","-").Replace(" ","").ToLowerInvariant()+suffix),ImageFormat.Png);
						}
					}
					using(Bitmap bitmap=DrawToolBar(listToolBar,scale)) {
						bitmap.Save(Path.Combine(folder,"main-toolbar"+suffix),ImageFormat.Png);
					}
					DrawWindow(listScanTypes,"OpenPmsDental.ControlManage",scale,isAfter,Path.Combine(folder,"manage-daily"+suffix));
					DrawWindow(listScanTypes,"OpenPmsDental.FormInventorySetup",scale,isAfter,Path.Combine(folder,"inventory-setup"+suffix));
					DrawWindow(listScanTypes,"OpenPmsDental.FormReportsMore",scale,isAfter,Path.Combine(folder,"reports-standard"+suffix));
				}
			});
		}

		#region Menus
		///<summary>The menu tree as ReadMenuTree reads it, with each separator as "<menu> > ---" in its place.</summary>
		private static List<string> ReadMenuWithSeparators(string root) {
			string text=ToolBarSources.RemoveComments(File.ReadAllText(Path.Combine(root,@"OpenPmsDental\Main Modules\FormOpenDentalMenus.cs")));
			//A separator becomes an item the reader sees ("---"), so it keeps its place.
			text=Regex.Replace(text,@"(\w+)\.AddSeparator\(\);","$1.Add(\"---\",null);");
			string pathTemp=Path.Combine(Path.GetTempPath(),"uiorg1-menus-"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(Path.Combine(pathTemp,"OpenPmsDental","Main Modules"));
			try {
				File.WriteAllText(Path.Combine(pathTemp,@"OpenPmsDental\Main Modules\FormOpenDentalMenus.cs"),text);
				return UiEntryPointTests.ReadMenuTree(pathTemp);
			}
			finally {
				Directory.Delete(pathTemp,true);
			}
		}

		///<summary>What a user with Setup but not Security Admin sees on a computer with an OpenPMS API address, before the CRM check has answered: before
		///UI-ORG-1, Setup > CRM waited for the check and Front Desk Devices for Security Admin; after, both are shown.</summary>
		private static bool IsShown(string path,bool isAfter) {
			if(isAfter) {
				//Owner, 2026-12-02 ("Hide until API-SET"): Setup > OpenPMS API is hidden while Practice settings, its only item, has no section.
				return path!="Setup > OpenPMS API" && !path.StartsWith("Setup > OpenPMS API > ",StringComparison.Ordinal);
			}
			return path!="Setup > CRM" && path!="Setup > Users and Security > Front Desk Devices";
		}

		///<summary>A menu drawn open: its items (and separators) with the menus' renderer and font, the submenus marked; null when it has no item.</summary>
		private static Bitmap DrawMenu(List<string> listMenu,string menu,bool isAfter,float scale) {
			List<string> listChildren=listMenu.Where(x => x.StartsWith(menu+" > ",StringComparison.Ordinal) && x.Substring(menu.Length+3).IndexOf(" > ",StringComparison.Ordinal)<0)
				.ToList();
			if(listChildren.Count==0 || !IsShown(menu,isAfter)) {
				return null;
			}
			using Font font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale);
			using ContextMenuStrip contextMenuStrip=new ContextMenuStrip();
			contextMenuStrip.Renderer=new UiToolStripRenderer();
			contextMenuStrip.Font=font;
			foreach(string path in listChildren) {
				string text=path.Substring(menu.Length+3);
				if(text=="---") {
					contextMenuStrip.Items.Add(new ToolStripSeparator());
					continue;
				}
				if(!IsShown(path,isAfter)) {
					continue;
				}
				ToolStripMenuItem toolStripMenuItem=new ToolStripMenuItem(text);
				if(listMenu.Any(x => x.StartsWith(path+" > ",StringComparison.Ordinal))) {
					toolStripMenuItem.DropDownItems.Add("-");//shows the submenu's arrow
				}
				contextMenuStrip.Items.Add(toolStripMenuItem);
			}
			contextMenuStrip.PerformLayout();
			Size size=contextMenuStrip.GetPreferredSize(Size.Empty);
			contextMenuStrip.Size=size;
			contextMenuStrip.CreateControl();
			Bitmap bitmap=new Bitmap(size.Width,size.Height,PixelFormat.Format24bppRgb);
			contextMenuStrip.DrawToBitmap(bitmap,new Rectangle(0,0,size.Width,size.Height));
			return bitmap;
		}
		#endregion Menus

		#region Main toolbar
		///<summary>The main toolbar for a window 1366 wide: Open Dental's buttons as the code makes them, "Example Link" for the program links' buttons,
		///and the program's counts where the code adds them ("Inbox (3)", "Workflow alerts (2)"). isInboxCountInText false: the Inbox as it was before
		///its count was put in its text, in NotificationText, which the toolbar draws for drop-downs alone.</summary>
		internal static Bitmap DrawToolBar(List<string> listToolBar,float scale,bool isInboxCountInText=true) {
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
						toolBarSourceDrawn.ListButtons.Add(new ToolBarButtonSource { Text=isInboxCountInText ? FormOpenDental.MakeCrmInboxButton("3","").Text : "Inbox" });
						break;
					case "call:AddDictationsButton"://SCRIBE-1c
						toolBarSourceDrawn.ListButtons.Add(new ToolBarButtonSource { Text="Dictations (2)" });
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
				if(odToolBarButton.Text=="Inbox") {
					odToolBarButton.NotificationText="3";
				}
				if(odToolBarButton.Text=="Workflow alerts (2)") {
					odToolBarButton.IsRed=true;
				}
			}
			return ToolBarPictureTests.Draw(toolBarOD);
		}
		#endregion Main toolbar

		#region Windows
		///<summary>A window or module built from its designer, at the scale; before: what UI-ORG-1 added left out (the Workflow button, Default
		///Materials, Supply Usage).</summary>
		private static void DrawWindow(List<ScanType> listScanTypes,string window,float scale,bool isAfter,string path) {
			ScanType scanType=listScanTypes.First(x => x.WindowKey==window);
			using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
			Control root=builtWindow.Root;
			if(root is FormODBase formODBase && formODBase.PanelClient!=null) {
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
			Rectangle rectangleCut=Rectangle.Empty;
			switch(window) {
				case "OpenPmsDental.ControlManage": {
					Control butWorkflow=Find(root,"butWorkflow");
					if(butWorkflow!=null) {
						butWorkflow.Visible=isAfter;//an API address is set
					}
					Control groupBox3=Find(root,"groupBox3");
					rectangleCut=new Rectangle(GetLocationIn(groupBox3,root),groupBox3.Size);
					rectangleCut.Inflate(UiTheme.ScaleI(8,scale),UiTheme.ScaleI(8,scale));
					rectangleCut.Intersect(new Rectangle(Point.Empty,root.Size));
					break;
				}
				case "OpenPmsDental.FormInventorySetup": {
					Control butDefaultMaterials=Find(root,"butDefaultMaterials");
					if(butDefaultMaterials!=null) {
						butDefaultMaterials.Visible=isAfter;
					}
					break;
				}
				case "OpenPmsDental.FormReportsMore":
					FillReports(root,isAfter);
					break;
			}
			DocScreenshots.Settle();
			using Bitmap bitmap=DesignSheetWindows.Capture(root,rectangleCut);
			bitmap.Save(path,ImageFormat.Png);
		}

		///<summary>The standard reports window's lists filled with the default database's reports (db/init/new-database.sql), shown ones in their order;
		///after: Supply Usage in Lists at its alphabetical place (ForkStandardReports).</summary>
		private static void FillReports(Control root,bool isAfter) {
			string sql=File.ReadAllText(Path.Combine(RepoPaths.Root(),@"db\init\new-database.sql"));
			int start=sql.IndexOf("INSERT INTO `displayreport`",StringComparison.Ordinal);
			string block=sql.Substring(start,sql.IndexOf(";",start,StringComparison.Ordinal)-start);
			var listRows=Regex.Matches(block,@"\((?<num>\d+),'(?<internal>[^']*)',(?<order>\d+),'(?<descript>(?:[^']|'')*)',(?<cat>\d+),(?<hidden>\d+),(?<sub>\d+)\)")
				.Cast<Match>().Where(x => x.Groups["hidden"].Value=="0")
				.Select(x => new { Cat=int.Parse(x.Groups["cat"].Value),Order=int.Parse(x.Groups["order"].Value),Text=x.Groups["descript"].Value.Replace("''","'") })
				.ToList();
			string[] arrayLists={ "listProdInc","listDaily","listMonthly","listLists","listPublicHealth" };
			for(int cat=0;cat<arrayLists.Length;cat++) {
				OpenPmsDental.UI.ListBox listBox=(OpenPmsDental.UI.ListBox)Find(root,arrayLists[cat]);
				List<string> listTexts=listRows.Where(x => x.Cat==cat).OrderBy(x => x.Order).Select(x => x.Text).ToList();
				if(isAfter && arrayLists[cat]=="listLists") {
					listTexts.Insert(OpenPmsDentalBusiness.ForkStandardReports.GetIndex(listTexts,OpenPmsDentalBusiness.ForkStandardReports.SupplyUsage),
						OpenPmsDentalBusiness.ForkStandardReports.SupplyUsage);
				}
				listBox.Items.Clear();
				foreach(string text in listTexts) {
					listBox.Items.Add(text);
				}
			}
		}

		private static Control Find(Control control,string name) {
			if(control.Name==name) {
				return control;
			}
			foreach(Control child in control.Controls) {
				Control found=Find(child,name);
				if(found!=null) {
					return found;
				}
			}
			return null;
		}

		private static Point GetLocationIn(Control control,Control root) {
			Point point=Point.Empty;
			for(Control c=control;c!=null && c!=root;c=c.Parent) {
				point.Offset(c.Left,c.Top);
			}
			return point;
		}
		#endregion Windows
	}
}

// The main menu bar (MenuOD) as the program shows it, for the owner's review of the Phone item's width (2026-12-05): the top items of
// FormOpenDental.LayoutMenu in their order, with what a database without custom reports or clinics hides hidden (Custom Reports, Clinics), and
// the softphone's Phone item as RefreshMenuPhone sets it: shown as "Phone (not registered)", then "Phone" once the softphone registers.
// - before: the width the bar kept for "Phone (not registered)" (an item's changed text was not measured again);
// - after: MenuItemOD measures a changed text again, so "Phone" is as wide as its text.
// Drawn at 100% and 150%. Opt-in: OPMS_MENU_BAR_GALLERY names the folder. Files menubar-<before|after>-<100|150>.png.
// Gallery_MenuDropDowns draws the program's own drop-downs, for the review of their width (owner, 2026-12-05: "the box is wider than the text").
// Gallery_SetupAppointments_OnlineScheduling draws Setup > Appointments with API-SET-3's Online Scheduling (OPMS_APISET3_GALLERY).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;

namespace UiRefreshTests {
	[TestClass]
	public class MenuBarGallery {
		public const string VARIABLE_FOLDER="OPMS_MENU_BAR_GALLERY";

		[TestMethod]
		public void Gallery_MenuBar_PhoneWidth() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the menu bar gallery.");
			}
			Directory.CreateDirectory(folder!);
			foreach(float scale in new[] { 1f,1.5f }) {
				string suffix=scale==1f ? "100" : "150";
				foreach(bool isBefore in new[] { true,false }) {
					using Bitmap bitmap=Draw(scale,isBefore);
					bitmap.Save(Path.Combine(folder!,"menubar-"+(isBefore ? "before" : "after")+"-"+suffix+".png"),ImageFormat.Png);
				}
			}
		}

		///<summary>The bar with its items laid out at the scale. isBefore: the Phone item keeps the width of "Phone (not registered)".</summary>
		private static Bitmap Draw(float scale,bool isBefore) {
			using MenuOD menuOD=new MenuOD();
			menuOD.LayoutManager=new OpenPmsDental.LayoutManagerForms();//the setter hands the same manager to the bar inside, as the window's layout manager does
			menuOD.LayoutManager.SetScaleMS(scale);
			menuOD.Font=new Font(UiTheme.FONT_FAMILY_TODAY,8.25f*scale);
			menuOD.Size=new Size((int)(900*scale),(int)(24*scale));
			menuOD.BeginUpdate();
			foreach(string text in new[] { "Log &Off","&File","&Setup","&Lists","&Reports" }) {
				menuOD.Add(WithItem(text));
			}
			MenuItemOD menuItemCustomReports=WithItem("Custom Reports");
			menuOD.Add(menuItemCustomReports);
			menuOD.Add(WithItem("&Tools"));
			MenuItemOD menuItemClinics=WithItem("&Clinics");
			menuOD.Add(menuItemClinics);
			menuOD.Add(new MenuItemOD("Alerts (0)"));
			MenuItemOD menuItemPhone=new MenuItemOD("Phone") { Available=false };
			menuOD.Add(menuItemPhone);
			menuOD.Add(WithItem("&Help"));
			menuOD.EndUpdate();
			using Form form=new Form();
			form.Controls.Add(menuOD);
			menuOD.CreateControl();
			menuItemCustomReports.Available=false;//no custom reports
			menuItemClinics.Available=false;//no clinics
			//RefreshMenuPhone: shown, not yet registered; then registered.
			menuItemPhone.Available=true;
			menuItemPhone.Text="Phone (not registered)";
			Rectangle rectangleLong=menuItemPhone.Bounds;
			menuItemPhone.Text="Phone";
			if(isBefore) {
				//What the bar showed before: the text changed, the width did not.
				menuItemPhone.SetRectBounds(rectangleLong);
				ToolStripItem toolStripItemHelp=((ToolStrip)menuOD.Controls[0]).Items.Cast<ToolStripItem>().Last();
				((MenuItemOD)toolStripItemHelp).SetRectBounds(new Rectangle(rectangleLong.Right,0,toolStripItemHelp.Width,toolStripItemHelp.Height));
			}
			return DesignSheetWindows.Capture(menuOD,Rectangle.Empty);
		}

		///<summary>The drop-downs of File, Setup, Lists, Reports, Tools and Help as the program builds them (its own LayoutMenu* methods, on a
		///FormOpenDental that is not initialized: an item whose setup needs the database is left as the method left it), laid out by MenuOD at 100%
		///and 150%. Files dropdown-<name>-<100|150>.png; the caller names the state by the folder.</summary>
		[TestMethod]
		public void Gallery_MenuDropDowns() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the menu bar gallery.");
			}
			Directory.CreateDirectory(folder!);
			foreach(float scale in new[] { 1f,1.5f }) {
				string suffix=scale==1f ? "100" : "150";
				object formOpenDental=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(OpenPmsDental.FormOpenDental));
				using MenuOD menuOD=new MenuOD();
				menuOD.LayoutManager=new OpenPmsDental.LayoutManagerForms();
				menuOD.LayoutManager.SetScaleMS(scale);
				menuOD.Font=new Font(UiTheme.FONT_FAMILY_TODAY,8.25f*scale);
				menuOD.Size=new Size((int)(900*scale),(int)(24*scale));
				using Form form=new Form();
				form.Controls.Add(menuOD);
				menuOD.CreateControl();
				foreach(string name in new[] { "File","Setup","Lists","Reports","Tools","Help" }) {
					MenuItemOD menuItemOD=new MenuItemOD(name);
					menuOD.Add(menuItemOD);
					try {
						typeof(OpenPmsDental.FormOpenDental).GetMethod("LayoutMenu"+name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
							.Invoke(formOpenDental,new object[] { menuItemOD });
					}
					catch(System.Reflection.TargetInvocationException ex) {
						File.AppendAllText(Path.Combine(folder!,"dropdown-notes.txt"),name+" "+suffix+": stopped at "+ex.InnerException?.GetType().Name+" after "
							+menuItemOD.DropDownItems.Count+" items"+Environment.NewLine);
					}
					menuOD.EndUpdate();
					menuOD.LayoutDropDown(menuItemOD);//laid out as its opening lays it out (PERF-FIX)
					ToolStripDropDown dropDown=menuItemOD.DropDown;
					dropDown.CreateControl();
					using Bitmap bitmap=new Bitmap(Math.Max(1,dropDown.Width),Math.Min((int)(400*scale),Math.Max(1,dropDown.Height)),PixelFormat.Format24bppRgb);
					dropDown.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
					bitmap.Save(Path.Combine(folder!,"dropdown-"+name+"-"+suffix+".png"),ImageFormat.Png);
				}
			}
		}

		///<summary>API-SET-3: Setup > Appointments as the program builds it (LayoutSubMenuAppts) on a computer with an OpenPMS API address, Online
		///Scheduling after Appointment Types, at 100% and 150%. Opt-in: OPMS_APISET3_GALLERY names the folder; files menu-setup-appointments-<100|150>.png.
		///</summary>
		[TestMethod]
		public void Gallery_SetupAppointments_OnlineScheduling() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_APISET3_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_APISET3_GALLERY names the folder for Online Scheduling's pictures.");
			}
			Directory.CreateDirectory(folder!);
			foreach(float scale in new[] { 1f,1.5f }) {
				object formOpenDental=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(OpenPmsDental.FormOpenDental));
				using MenuOD menuOD=new MenuOD();
				menuOD.LayoutManager=new OpenPmsDental.LayoutManagerForms();
				menuOD.LayoutManager.SetScaleMS(scale);
				menuOD.Font=new Font(UiTheme.FONT_FAMILY_TODAY,8.25f*scale);
				menuOD.Size=new Size((int)(900*scale),(int)(24*scale));
				using Form form=new Form();
				form.Controls.Add(menuOD);
				menuOD.CreateControl();
				MenuItemOD menuItemAppts=new MenuItemOD("Appointments");
				menuOD.Add(menuItemAppts);
				typeof(OpenPmsDental.FormOpenDental).GetMethod("LayoutSubMenuAppts",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(formOpenDental,new object[] { menuItemAppts });
				//RefreshMenuFrontDesk on a computer with an OpenPMS API address.
				MenuItemOD menuItemOnlineScheduling=(MenuItemOD)typeof(OpenPmsDental.FormOpenDental).GetField("_menuItemOnlineScheduling",
					System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(formOpenDental)!;
				menuItemOnlineScheduling.Available=true;
				menuOD.EndUpdate();
				menuOD.LayoutDropDown(menuItemAppts);//laid out as its opening lays it out (PERF-FIX)
				ToolStripDropDown dropDown=menuItemAppts.DropDown;
				dropDown.CreateControl();
				using Bitmap bitmap=new Bitmap(Math.Max(1,dropDown.Width),Math.Max(1,dropDown.Height),PixelFormat.Format24bppRgb);
				dropDown.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
				bitmap.Save(Path.Combine(folder!,"menu-setup-appointments-"+(scale==1f ? "100" : "150")+".png"),ImageFormat.Png);
			}
		}

		///<summary>SETUP-MENU (docs/specs/setup-menu.md): the Setup menu and each of its submenus as the program builds them, every entry shown (also those
		///a practice may have turned off), at 100% and 150%. Opt-in: OPMS_SETUPMENU_GALLERY names the folder; files setup-menu-<100|150>.png, the menu on
		///the left and its submenus beside it, each under its name.</summary>
		[TestMethod]
		public void Gallery_SetupMenu() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_SETUPMENU_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_SETUPMENU_GALLERY names the folder for the Setup menu's pictures.");
			}
			Directory.CreateDirectory(folder!);
			foreach(float scale in new[] { 1f,1.5f }) {
				object formOpenDental=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(OpenPmsDental.FormOpenDental));
				using MenuOD menuOD=new MenuOD();
				menuOD.LayoutManager=new OpenPmsDental.LayoutManagerForms();
				menuOD.LayoutManager.SetScaleMS(scale);
				using Font font=new Font(UiTheme.FONT_FAMILY_TODAY,8.25f*scale);
				menuOD.Font=font;
				menuOD.Size=new Size((int)(900*scale),(int)(24*scale));
				using Form form=new Form();
				form.Controls.Add(menuOD);
				menuOD.CreateControl();
				MenuItemOD menuItemSetup=new MenuItemOD("Setup");
				menuOD.Add(menuItemSetup);
				typeof(OpenPmsDental.FormOpenDental).GetMethod("LayoutMenuSetup",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(formOpenDental,new object[] { menuItemSetup });
				System.Collections.Generic.List<MenuItemOD> listMenus=new System.Collections.Generic.List<MenuItemOD> { menuItemSetup };
				foreach(MenuItemOD menuItem in menuItemSetup.DropDownItems.OfType<MenuItemOD>()) {
					menuItem.Available=true;
					if(menuItem.DropDownItems.Count>0) {
						listMenus.Add(menuItem);
						foreach(MenuItemOD menuItemSub in menuItem.DropDownItems.OfType<MenuItemOD>()) {
							menuItemSub.Available=true;
						}
					}
				}
				menuOD.EndUpdate();
				System.Collections.Generic.List<Bitmap> listBitmaps=new System.Collections.Generic.List<Bitmap>();
				foreach(MenuItemOD menuItem in listMenus) {
					menuOD.LayoutDropDown(menuItem);
					menuItem.DropDown.CreateControl();
					Bitmap bitmapMenu=new Bitmap(Math.Max(1,menuItem.DropDown.Width),Math.Max(1,menuItem.DropDown.Height),PixelFormat.Format24bppRgb);
					menuItem.DropDown.DrawToBitmap(bitmapMenu,new Rectangle(Point.Empty,bitmapMenu.Size));
					listBitmaps.Add(bitmapMenu);
				}
				int gap=(int)(12*scale);
				int heightTitle=(int)(22*scale);
				int countRow=(listMenus.Count+1)/2;//the menu and its submenus in two rows
				int widthAll=Math.Max(listBitmaps.Take(countRow).Sum(x => x.Width+gap),listBitmaps.Skip(countRow).Sum(x => x.Width+gap))+gap;
				int heightTop=listBitmaps.Take(countRow).Max(x => x.Height)+heightTitle+gap;
				int heightBottom=listBitmaps.Skip(countRow).Select(x => x.Height).DefaultIfEmpty(0).Max()+heightTitle+gap;
				using Bitmap bitmap=new Bitmap(widthAll,heightTop+heightBottom+gap,PixelFormat.Format24bppRgb);
				using(Graphics g=Graphics.FromImage(bitmap)) {
					g.Clear(Color.White);
					int x=gap;
					int y=gap;
					for(int i=0;i<listBitmaps.Count;i++) {
						if(i==countRow) {
							x=gap;
							y+=heightTop;
						}
						TextRenderer.DrawText(g,i==0 ? "Setup" : "Setup > "+listMenus[i].Text,font,new Point(x,y),Color.Black);
						g.DrawImageUnscaled(listBitmaps[i],x,y+heightTitle);
						x+=listBitmaps[i].Width+gap;
					}
				}
				bitmap.Save(Path.Combine(folder!,"setup-menu-"+(scale==1f ? "100" : "150")+".png"),ImageFormat.Png);
				listBitmaps.ForEach(x => x.Dispose());
			}
		}

		///<summary>A top item with one entry under it, as the program's have.</summary>
		private static MenuItemOD WithItem(string text) {
			MenuItemOD menuItemOD=new MenuItemOD(text);
			menuItemOD.Add(new MenuItemOD("Item"));
			return menuItemOD;
		}
	}
}

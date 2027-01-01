// PERF-FIX (docs/specs/performance-fixes.md, 3): a faster start-up. The CRM module's WPF part built when the module is first shown, with what was
// set before it; the warm-up thread's parts, one failing without stopping the others; the main menu's drop-downs laid out when they open, as the
// whole menu was laid out before. Real controls, never shown; no database, no input.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;

namespace BSHELLTests {
	[TestClass]
	public class StartupLazyTests {
		///<summary>Runs the action on a new STA thread, as WinForms and WPF controls need, and throws what it threw on the test thread.</summary>
		private static void RunSta(Action action) {
			ExceptionDispatchInfo exceptionDispatchInfo=null;
			Thread thread=new Thread(() => {
				try {
					action();
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.IsBackground=true;
			thread.Start();
			thread.Join();
			exceptionDispatchInfo?.Throw();
		}

		#region CRM module
		[TestMethod]
		public void ControlCrm_NotBuiltUntilShown_ThenGetsWhatWasSetBefore() {
			RunSta(() => {
				using ControlCrm controlCrm=new ControlCrm() { Visible=false };
				Assert.IsNull(controlCrm.CtrlCrmIfBuilt,"Not built with the main window.");
				Assert.AreEqual(0,controlCrm.Controls.Count);
				int countRecheck=0;
				controlCrm.ActionRecheck=() => countRecheck++;
				controlCrm.SetInboxCount("3");
				controlCrm.ShowBanner("The CRM is behind.",isSyncProblem:true);
				controlCrm.ShowLoadState(ScreenLoadState.Failed,"The OpenPMS API is not answering.");
				controlCrm.SetWriteEnabled();
				controlCrm.RefreshFromTimer();
				Assert.IsFalse(controlCrm.IsInboxShown);
				Assert.IsNull(controlCrm.CtrlCrmIfBuilt,"Nothing set builds it.");
				CtrlCrm ctrlCrm=controlCrm.EnsureBuilt();
				Assert.AreSame(ctrlCrm,controlCrm.CtrlCrmIfBuilt);
				Assert.AreSame(ctrlCrm,controlCrm.EnsureBuilt(),"Built once.");
				Assert.AreEqual(1,controlCrm.Controls.Count);
				Assert.AreEqual(ScreenLoadNoticeKind.Failed,ctrlCrm.NoticeKind,"What was said before it was built.");
				ctrlCrm.ActionRecheck();
				Assert.AreEqual(1,countRecheck,"Refresh's action set before it was built.");
				controlCrm.ShowLoadState(ScreenLoadState.Shown);
				Assert.AreEqual(ScreenLoadNoticeKind.None,ctrlCrm.NoticeKind,"Once built, the calls go to it.");
			});
		}
		#endregion CRM module

		#region Warm-up
		[TestMethod]
		public void StartupWarmUp_AFailingPartIsLogged_TheOthersStillRun() {
			List<string> listRan=new List<string>();
			List<string> listLog=new List<string>();
			StartupWarmUp.Run(new List<(string Name,Action Action)> {
				("first",() => listRan.Add("first")),
				("broken",() => throw new System.IO.IOException("synthetic")),
				("third",() => listRan.Add("third")),
			},listLog.Add);
			CollectionAssert.AreEqual(new List<string> { "first","third" },listRan);
			Assert.AreEqual(1,listLog.Count);
			StringAssert.Contains(listLog[0],"broken");
			StringAssert.Contains(listLog[0],"IOException");
		}

		[TestMethod]
		public void StartupWarmUp_TheProgramsParts_RunOnABackgroundThread() {
			List<string> listNames=StartupWarmUp.GetParts().Select(x => x.Name).ToList();
			CollectionAssert.AreEqual(new List<string> { "the release identity","the fork migration steps","the fork migration runner","the fork tables" },listNames);
			List<string> listLog=new List<string>();
			Thread thread=StartupWarmUp.Start(x => { lock(listLog) { listLog.Add(x); } });
			Assert.IsTrue(thread.IsBackground,"Never keeps the program open.");
			Assert.AreNotEqual(Environment.CurrentManagedThreadId,thread.ManagedThreadId);
			Assert.IsTrue(thread.Join(TimeSpan.FromMinutes(2)));
			lock(listLog) {
				Assert.AreEqual(0,listLog.Count,"Every part computed: "+string.Join(" / ",listLog));
			}
		}
		#endregion Warm-up

		#region Menu
		///<summary>A menu as the main window builds one: a bar item with items, one with a submenu, between BeginUpdate and EndUpdate.</summary>
		private static (MenuOD MenuOD,Form Form,MenuItemOD MenuItemTop,MenuItemOD MenuItemSub) MakeMenu(float scale) {
			MenuOD menuOD=new MenuOD();
			menuOD.LayoutManager=new LayoutManagerForms();
			menuOD.LayoutManager.SetScaleMS(scale);
			menuOD.Font=new Font(UiTheme.FONT_FAMILY_TODAY,8.25f*scale);
			menuOD.Size=new Size((int)(900*scale),(int)(24*scale));
			Form form=new Form();
			form.Controls.Add(menuOD);
			menuOD.CreateControl();
			menuOD.BeginUpdate();
			MenuItemOD menuItemTop=new MenuItemOD("Setup");
			menuOD.Add(menuItemTop);
			menuItemTop.Add("Appointments",null);
			menuItemTop.AddSeparator();
			MenuItemOD menuItemSub=new MenuItemOD("Family / Insurance");
			menuItemTop.Add(menuItemSub);
			menuItemSub.Add("Insurance Categories with a longer name",null);
			menuItemSub.Add(new MenuItemOD("Hidden") { Available=false });
			menuOD.Add("Help",null);
			menuOD.EndUpdate();
			return (menuOD,form,menuItemTop,menuItemSub);
		}

		private static void RaiseDropDownOpening(ToolStripDropDownItem toolStripDropDownItem) {
			//What ShowDropDown does first, before Windows shows the drop-down (no window is shown here).
			MethodInfo methodInfo=typeof(ToolStripDropDownItem).GetMethod("OnDropDownShow",BindingFlags.Instance|BindingFlags.NonPublic);
			Assert.IsNotNull(methodInfo);
			methodInfo.Invoke(toolStripDropDownItem,new object[] { EventArgs.Empty });
		}

		[TestMethod]
		public void Menu_ADropDownIsLaidOutWhenItOpens_AsTheWholeMenuWasBefore() {
			RunSta(() => {
				foreach(float scale in new[] { 1f,1.5f }) {
					var menu=MakeMenu(scale);
					var menuExpected=MakeMenu(scale);
					try {
						Assert.IsTrue(menu.MenuItemTop.DropDown.AutoSize,"Not laid out before it opens.");
						Assert.IsTrue(menu.MenuItemTop.Width>0,"The bar is laid out.");
						RaiseDropDownOpening(menu.MenuItemTop);
						Assert.IsFalse(menu.MenuItemTop.DropDown.AutoSize);
						Assert.IsTrue(menu.MenuItemSub.DropDown.AutoSize,"A submenu waits for its own opening.");
						RaiseDropDownOpening(menu.MenuItemSub);
						//The same sizes as a layout now (the formula of the whole-menu layout, unchanged).
						menuExpected.MenuOD.LayoutDropDown(menuExpected.MenuItemTop);
						menuExpected.MenuOD.LayoutDropDown(menuExpected.MenuItemSub);
						Assert.AreEqual(menuExpected.MenuItemTop.DropDown.Size,menu.MenuItemTop.DropDown.Size,"scale "+scale);
						Assert.AreEqual(menuExpected.MenuItemSub.DropDown.Size,menu.MenuItemSub.DropDown.Size,"scale "+scale);
						Assert.IsTrue(menu.MenuItemTop.DropDown.Height>(int)(40*scale));
						Assert.AreEqual(menu.MenuItemTop.DropDown.Width-2,menu.MenuItemTop.DropDownItems[0].Width,"Every item the drop-down's width.");
						//A changed item is laid out again at its next opening.
						int widthBefore=menu.MenuItemSub.DropDown.Width;
						menu.MenuItemSub.DropDownItems[1].Available=true;
						menu.MenuItemSub.DropDownItems[1].Text="A much longer hidden item that is now shown";
						RaiseDropDownOpening(menu.MenuItemSub);
						Assert.IsTrue(menu.MenuItemSub.DropDown.Width>widthBefore);
					}
					finally {
						menu.MenuOD.Dispose();
						menu.Form.Dispose();
						menuExpected.MenuOD.Dispose();
						menuExpected.Form.Dispose();
					}
				}
			});
		}
		#endregion Menu
	}
}

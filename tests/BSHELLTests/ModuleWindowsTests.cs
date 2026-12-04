// FB-2c-1 (docs/specs/fb2-modules-side-by-side.md, 7.4): modules in their own windows. The rules without a window or a database (which module
// may be opened, the main window's fallback, the first place, the layout file, the refresh guard), and the wiring read from the source (the
// window is ordinary and not owned; the main window skips modules in windows; notes are saved on leaving; log off and exit put them back).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BSHELLTests {
	[TestClass]
	public class ModuleWindowsTests {
		private static bool MayAll(EnumModuleType moduleType) => true;

		[TestMethod]
		public void Refusal_OfferedModulesOnly_HiddenEcwPermissionAndLastModule() {
			Assert.AreEqual("",ModuleWindowRules.GetOpenRefusal(EnumModuleType.Account,false,false,true,true));
			Assert.AreEqual("",ModuleWindowRules.GetOpenRefusal(EnumModuleType.Family,false,false,true,true));
			foreach(EnumModuleType moduleType in new[] { EnumModuleType.Appointments,EnumModuleType.TreatPlan,EnumModuleType.Chart,EnumModuleType.Imaging,EnumModuleType.Manage }) {
				Assert.AreEqual("",ModuleWindowRules.GetOpenRefusal(moduleType,false,false,true,true),moduleType.ToString());
			}
			StringAssert.Contains(ModuleWindowRules.GetOpenRefusal(EnumModuleType.Crm,false,false,true,true),"cannot be opened");
			StringAssert.Contains(ModuleWindowRules.GetOpenRefusal(EnumModuleType.Account,true,false,true,true),"hidden");
			StringAssert.Contains(ModuleWindowRules.GetOpenRefusal(EnumModuleType.Family,false,true,true,true),"eClinicalWorks");
			Assert.AreEqual("",ModuleWindowRules.GetOpenRefusal(EnumModuleType.Account,false,true,true,true),"eCW changes only Family");
			StringAssert.Contains(ModuleWindowRules.GetOpenRefusal(EnumModuleType.Account,false,false,false,true),"permission");
			StringAssert.Contains(ModuleWindowRules.GetOpenRefusal(EnumModuleType.Account,false,false,true,false),"must keep one module");
		}

		[TestMethod]
		public void Fallback_PreviousModule_ElseFirstMayOpen_NeverInAWindow() {
			Assert.AreEqual(EnumModuleType.Chart,ModuleWindowRules.GetFallback(EnumModuleType.Account,EnumModuleType.Chart,new List<EnumModuleType>(),MayAll));
			Assert.AreEqual(EnumModuleType.Appointments,ModuleWindowRules.GetFallback(EnumModuleType.Account,EnumModuleType.None,new List<EnumModuleType>(),MayAll));
			Assert.AreEqual(EnumModuleType.Family,ModuleWindowRules.GetFallback(EnumModuleType.Account,EnumModuleType.None,new List<EnumModuleType>(),
				x => x!=EnumModuleType.Appointments),"the first module the user may open");
			Assert.AreEqual(EnumModuleType.TreatPlan,ModuleWindowRules.GetFallback(EnumModuleType.Account,EnumModuleType.Family,
				new List<EnumModuleType> { EnumModuleType.Family },x => x!=EnumModuleType.Appointments),"never a module in a window");
			Assert.AreEqual(EnumModuleType.None,ModuleWindowRules.GetFallback(EnumModuleType.Account,EnumModuleType.None,new List<EnumModuleType>(),
				x => x==EnumModuleType.Account));
			Assert.IsFalse(ModuleWindowRules.IsAnotherLeftInMain(EnumModuleType.Account,new List<EnumModuleType> { EnumModuleType.Family },
				x => x==EnumModuleType.Account || x==EnumModuleType.Family));
		}

		[TestMethod]
		public void FirstBounds_OtherMonitorMaximised_ElseRightHalf() {
			Rectangle rectangleMain=new Rectangle(0,0,1920,1040);
			Rectangle rectangleOther=new Rectangle(1920,0,2560,1400);
			Rectangle rectangle=ModuleWindowRules.GetFirstBounds(rectangleMain,new[] { rectangleMain,rectangleOther },out bool isMaximized);
			Assert.IsTrue(isMaximized);
			Assert.IsTrue(rectangleOther.Contains(rectangle));
			rectangle=ModuleWindowRules.GetFirstBounds(rectangleMain,new[] { rectangleMain },out isMaximized);
			Assert.IsFalse(isMaximized);
			Assert.AreEqual(new Rectangle(960,0,960,1040),rectangle);
			Assert.IsTrue(ModuleWindowRules.IsOnAScreen(new Rectangle(100,100,800,600),new[] { rectangleMain }));
			Assert.IsFalse(ModuleWindowRules.IsOnAScreen(new Rectangle(5000,100,800,600),new[] { rectangleMain }),"a monitor that is gone");
		}

		[TestMethod]
		public void LayoutFile_RoundTrip_Invariant_BadLinesSkipped_OtherUsersKept() {
			List<ModuleWindowLine> listLines=new List<ModuleWindowLine> {
				new ModuleWindowLine { UserNum=7,ModuleType=EnumModuleType.Account,Bounds=new Rectangle(-1900,20,1200,800),IsMaximized=true,IsOpen=true },
				new ModuleWindowLine { UserNum=9,ModuleType=EnumModuleType.Family,Bounds=new Rectangle(10,20,1000,700),IsMaximized=false,IsOpen=false },
			};
			string text=ModuleWindowsFile.Format(listLines);
			Assert.AreEqual("7,Account,-1900,20,1200,800,1,1\r\n9,Family,10,20,1000,700,0,0\r\n",text);
			List<string> listProblems=new List<string>();
			List<ModuleWindowLine> listRead=ModuleWindowsFile.Parse(text+"x,Account,1,2,300,300,1,1\r\n7,Chartz,1,2,300,300,1,1\r\n7,Family,1,2,50,300,0,1\r\n7,Family,1,2,300,300,2,1\r\n",
				listProblems);
			Assert.AreEqual(2,listRead.Count);
			Assert.AreEqual(4,listProblems.Count);
			Assert.IsTrue(listProblems.All(x => !x.Contains("Chartz")),"a problem names the line, not its text");
			Assert.AreEqual(text,ModuleWindowsFile.Format(listRead));
			List<ModuleWindowLine> listPut=ModuleWindowsFile.Put(listRead,new ModuleWindowLine { UserNum=7,ModuleType=EnumModuleType.Account,
				Bounds=new Rectangle(0,0,900,600),IsOpen=false });
			Assert.AreEqual(2,listPut.Count);
			Assert.IsFalse(listPut.Single(x => x.UserNum==7).IsOpen);
			Assert.IsTrue(listPut.Any(x => x.UserNum==9),"other users' lines are kept");
			Assert.AreEqual(0,ModuleWindowsFile.Parse("",listProblems=new List<string>()).Count);
		}

		[TestMethod]
		public void RefreshGuard_OncePerOtherLiveModule_NoneAloneOrInMain_NotPassedOn() {
			ModuleRefreshGuard moduleRefreshGuard=new ModuleRefreshGuard();
			List<EnumModuleType> listLive=new List<EnumModuleType> { EnumModuleType.Chart,EnumModuleType.Family,EnumModuleType.Account };
			CollectionAssert.AreEquivalent(new[] { EnumModuleType.Chart,EnumModuleType.Account },moduleRefreshGuard.GetTargets(EnumModuleType.Family,listLive));
			Assert.AreEqual(0,moduleRefreshGuard.GetTargets(EnumModuleType.Family,new[] { EnumModuleType.Family }).Count,"one live module: as today");
			Assert.AreEqual(0,moduleRefreshGuard.GetTargets(EnumModuleType.Imaging,listLive).Count,"a module not live");
			using(moduleRefreshGuard.EnterMain()) {
				Assert.AreEqual(0,moduleRefreshGuard.GetTargets(EnumModuleType.Family,listLive).Count,"the main window's own refresh");
			}
			Assert.IsFalse(moduleRefreshGuard.IsInMain);
			int countPassed=0;
			moduleRefreshGuard.Pass(() => countPassed=moduleRefreshGuard.GetTargets(EnumModuleType.Account,listLive).Count);
			Assert.AreEqual(0,countPassed,"a refresh the guard caused is not passed on");
			Assert.AreEqual(2,moduleRefreshGuard.GetTargets(EnumModuleType.Account,listLive).Count);
		}

		[TestMethod]
		public void Window_IsOrdinary_InTaskbar_NotOwned_PutsBackOnClose() {
			using FormModuleWindow formModuleWindow=new FormModuleWindow(EnumModuleType.Account,"Account",new Size(990,600));
			Assert.AreEqual(System.Windows.Forms.FormBorderStyle.Sizable,formModuleWindow.FormBorderStyle);
			Assert.IsTrue(formModuleWindow.MinimizeBox && formModuleWindow.MaximizeBox && formModuleWindow.ShowInTaskbar);
			Assert.IsNull(formModuleWindow.Owner);
			string source=TestPaths.ReadRepoFile("OpenPmsDental","Main Modules","FormOpenDentalModuleWindows.cs");
			string open=TestPaths.GetMethodBody(source,"private void ModuleWindows_Open(");
			StringAssert.Contains(open,"formModuleWindow.Show();");
			Assert.IsFalse(open.Contains("Show(this)"),"not owned by the main window (5.2)");
			StringAssert.Contains(open,"LayoutManager.TransferTo(");
			string sourceWindow=TestPaths.ReadRepoFile("OpenPmsDental","Forms","FormModuleWindow.cs");
			StringAssert.Contains(sourceWindow,"e.Cancel=true;//the module goes back");
		}

		[TestMethod]
		public void MainWindow_SkipsModulesInWindows_SavesNotes_PutsBackOnLogOffAndExit() {
			string source=TestPaths.ReadRepoFile("OpenPmsDental","Main Modules","FormOpenDental.cs");
			string allNeutral=TestPaths.GetMethodBody(source,"private void AllNeutral(");
			foreach(string control in new[] { "controlAppt","controlFamily","controlAccount","controlTreat","controlChart","controlImages","controlManage" }) {
				StringAssert.Contains(allNeutral,"ModuleWindows_HideInMain("+control+");",control);
				Assert.IsFalse(allNeutral.Contains(control+".Visible=false"),control+" is hidden only when in the main window");
				foreach(string signature in new[] { "private void UnselectActive(","protected override void OnResizeEnd(" }) {
					string body=TestPaths.GetMethodBody(source,signature);
					if(body.Contains(control+".")) {
						Assert.IsFalse(body.Contains("if("+control+".Visible)"),signature+" "+control);
					}
				}
			}
			string deactivate=TestPaths.GetMethodBody(source,"private void FormOpenDental_Deactivate(");
			foreach(EnumModuleType moduleType in new[] { EnumModuleType.Account,EnumModuleType.Chart,EnumModuleType.TreatPlan }) {
				StringAssert.Contains(deactivate,"ModuleWindows_IsInWindow(EnumModuleType."+moduleType+")");
			}
			string logOff=TestPaths.GetMethodBody(source,"private void FinishLogOff(");
			Assert.IsTrue(logOff.IndexOf("ModuleWindows_PutBackAll();",StringComparison.Ordinal)<logOff.IndexOf("UnselectActive(true);",StringComparison.Ordinal),
				"log off puts the modules back first");
			StringAssert.Contains(TestPaths.GetMethodBody(source,"private void FormOpenDentalClosing("),"ModuleWindows_PutBackAll");
			StringAssert.Contains(TestPaths.GetMethodBody(source,"private List<Form> GetOpenForms("),"formOpen is FormModuleWindow");
			StringAssert.Contains(TestPaths.GetMethodBody(source,"private void moduleBar_ButtonClicked("),"ModuleWindows_TryShowInsteadOfSwitch");
			StringAssert.Contains(TestPaths.GetMethodBody(source,"private void RefreshCurrentModule("),"_moduleRefreshGuard.EnterMain()");
			string sourceWindows=TestPaths.ReadRepoFile("OpenPmsDental","Main Modules","FormOpenDentalModuleWindows.cs");
			StringAssert.Contains(TestPaths.GetMethodBody(sourceWindows,"private void ModuleWindows_PutBack("),"ModuleWindows_SaveNotes(moduleType);");
			StringAssert.Contains(sourceWindows,"formModuleWindow.EventLeft+=(sender,e) => ModuleWindows_SaveNotes(moduleType);");
			string saveNotes=TestPaths.GetMethodBody(sourceWindows,"private void ModuleWindows_SaveNotes(");
			StringAssert.Contains(saveNotes,"UpdateUrgFinNote");
			StringAssert.Contains(saveNotes,"UpdateFinNote");
			StringAssert.Contains(saveNotes,"UpdateTreatmentNote");
			StringAssert.Contains(saveNotes,"UpdateTPNoteIfNeeded");
			StringAssert.Contains(TestPaths.GetMethodBody(sourceWindows,"private void ModuleWindows_Open("),"ChartLetterL.WatchProgramClosing(this)");
			string goTo=TestPaths.GetMethodBody(source,"private void GotoModule_ModuleSelected(ModuleEventArgs e)");
			StringAssert.Contains(goTo,"controlAppt.ModuleSelectedWithPinboard(");
			StringAssert.Contains(goTo,"controlAppt.ModuleSelectedGoToAppt(");
			StringAssert.Contains(goTo,"controlImages.ModuleSelected(PatNumCur,e.DocNum)");
		}

		[TestMethod]
		public void Modules_RaiseModuleRefreshed_AtTheEndOfTheirRefresh() {
			foreach(string file in new[] { "ControlFamily.cs","ControlAccount.cs","ControlTreat.cs","ControlChart.cs","ControlAppt.cs" }) {
				string source=TestPaths.ReadRepoFile("OpenPmsDental","Main Modules",file);
				StringAssert.Contains(source,"public event EventHandler<long> ModuleRefreshed;",file);
				StringAssert.Contains(source,"ModuleRefreshed?.Invoke(this,",file);
			}
		}
	}
}

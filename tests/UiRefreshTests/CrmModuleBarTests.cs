// NO-API-QUESTION (docs/specs/no-api-question.md, section 2; owner, 2026-12-31: "CRM tab loads differently than the rest"): the CRM module's button is in the module bar from the first drawing, the eighth, after
// Manage. Nothing is put in or taken out later, so the signal lights under the bar never move. Basic Modules Only hides it with Treatment Plan, Imaging
// and Manage; a hidden button keeps its place. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace UiRefreshTests {
	[TestClass]
	public class CrmModuleBarTests {
		[TestMethod]
		public void TheCrm_IsThereFromTheStart_AndAHiddenButtonKeepsItsPlace() {
			StaRunnerHelpers.RunSta(() => {
				using ModuleBar moduleBar=new ModuleBar();
				moduleBar.Width=51;
				int heightSlot=moduleBar.LayoutManager.Scale(39+18)+1;
				Assert.IsTrue(moduleBar.IsModuleVisible(EnumModuleType.Crm));
				Assert.AreEqual(7,moduleBar.IndexOf(EnumModuleType.Crm),"After Manage, so the other modules' numbers stay.");
				Assert.AreEqual(8*heightSlot,moduleBar.GetButtonsHeight());
				int topLights=moduleBar.GetTopUnderButtons(moduleBar.LayoutManager.Scale(489),moduleBar.LayoutManager.Scale(CodeBase.UiGrid.SECTION_GAP));
				moduleBar.SetVisible(EnumModuleType.Crm,false);
				moduleBar.SetVisible(EnumModuleType.Imaging,false);
				Assert.IsFalse(moduleBar.IsModuleVisible(EnumModuleType.Crm));
				Assert.AreEqual(8*heightSlot,moduleBar.GetButtonsHeight());
				Assert.AreEqual(topLights,moduleBar.GetTopUnderButtons(moduleBar.LayoutManager.Scale(489),moduleBar.LayoutManager.Scale(CodeBase.UiGrid.SECTION_GAP)),"The signal lights stay where they are.");
			});
		}

		///<summary>The one setting that leaves modules out leaves the CRM out too, and nothing else does.</summary>
		[TestMethod]
		public void MainWindow_HidesTheCrm_OnlyWithBasicModulesOnly() {
			string folder=Path.Combine(UiRefreshTests.Scan.RepoPaths.Root(),"OpenPmsDental","Main Modules");
			string source=File.ReadAllText(Path.Combine(folder,"FormOpenDental.cs")).Replace("\r\n","\n");
			int index=source.IndexOf("if(PrefC.GetBool(PrefName.EasyBasicModules)) {",System.StringComparison.Ordinal);
			Assert.IsTrue(index>=0);
			string block=source.Substring(index,900);
			StringAssert.Contains(block,"moduleBar.SetVisible(EnumModuleType.Manage,false);\n\t\t\t\t\tCrmShowEntries(false);");
			StringAssert.Contains(block,"CrmShowEntries(true);");
			string sourceAll=source+File.ReadAllText(Path.Combine(folder,"FormOpenDentalCrm.cs"));
			Assert.AreEqual(3,System.Text.RegularExpressions.Regex.Matches(sourceAll,@"CrmShowEntries\(").Count,"The two calls and the method.");
			StringAssert.Contains(source,"moduleBar.GetTopUnderButtons(");
		}
	}
}

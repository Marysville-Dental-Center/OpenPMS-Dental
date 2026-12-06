// CRM-1 (docs/specs/crm.md, 11.1 and 11.2; review finding 3): the CRM module's button takes no slot in the module bar while it is hidden, so the bar
// and the signal grid placed under it are where they were before CRM-1 for every office without the CRM; shown, it is the eighth button, after
// Manage. The other modules' hidden buttons keep their slots, as before. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace UiRefreshTests {
	[TestClass]
	public class CrmModuleBarTests {
		[TestMethod]
		public void HiddenCrm_TakesNoSlot_ShownIsTheEighthButton() {
			StaRunnerHelpers.RunSta(() => {
				using ModuleBar moduleBar=new ModuleBar();
				moduleBar.Width=51;
				int heightSlot=moduleBar.LayoutManager.Scale(39+18)+1;
				Assert.AreEqual(7*heightSlot,moduleBar.GetButtonsHeight(),"The CRM hidden (no API, no permission): the seven modules' height, as before.");
				Assert.AreEqual(7,moduleBar.IndexOf(EnumModuleType.Crm),"After Manage, so the other modules' numbers stay.");
				moduleBar.SetVisible(EnumModuleType.Crm,true);
				Assert.AreEqual(8*heightSlot,moduleBar.GetButtonsHeight(),"Shown: one more slot.");
				moduleBar.SetVisible(EnumModuleType.Crm,false);
				moduleBar.SetVisible(EnumModuleType.Imaging,false);
				Assert.AreEqual(7*heightSlot,moduleBar.GetButtonsHeight(),"Another module hidden keeps its slot, as before CRM-1.");
			});
		}

		///<summary>Owner, 2026-12-02: "the left side bar has an issue: CRM is sometimes covered by Op1, Op2 etc". A button that takes or gives up its slot
		///raises SlotsChanged, and what the main window places under the bar (the signal lights, here a stand-in control laid out as LayoutControls does)
		///is then under the buttons, after the CRM button appears and after it goes; a change that keeps the slots raises nothing.</summary>
		[TestMethod]
		public void CrmButtonShownOrHidden_SignalLightsMoveUnderTheButtons() {
			StaRunnerHelpers.RunSta(() => {
				using ModuleBar moduleBar=new ModuleBar();
				using System.Windows.Forms.Control controlLights=new System.Windows.Forms.Control();
				moduleBar.Width=51;
				int gap=moduleBar.LayoutManager.Scale(CodeBase.UiGrid.SECTION_GAP);
				int countRaised=0;
				moduleBar.SlotsChanged+=(sender,e) => {
					countRaised++;
					controlLights.Top=moduleBar.GetTopUnderButtons(moduleBar.LayoutManager.Scale(489),gap);
				};
				controlLights.Top=moduleBar.GetTopUnderButtons(moduleBar.LayoutManager.Scale(489),gap);
				int topBefore=controlLights.Top;
				moduleBar.SetVisible(EnumModuleType.Crm,true);
				Assert.AreEqual(1,countRaised,"The CRM button took a slot.");
				Assert.AreEqual(moduleBar.Top+moduleBar.GetButtonsHeight()+gap,controlLights.Top,"The lights are a section gap under the eight buttons.");
				Assert.IsTrue(controlLights.Top>topBefore,"They moved down with the new button, not left over it.");
				moduleBar.SetVisible(EnumModuleType.Crm,true);
				Assert.AreEqual(1,countRaised,"Shown again: no change of slot, nothing raised.");
				moduleBar.SetVisible(EnumModuleType.Imaging,false);
				Assert.AreEqual(1,countRaised,"A module that keeps its slot when hidden raises nothing.");
				moduleBar.SetVisible(EnumModuleType.Crm,false);
				Assert.AreEqual(2,countRaised,"The CRM button gave up its slot.");
				Assert.AreEqual(topBefore,controlLights.Top,"The lights are back under the seven buttons.");
			});
		}

		///<summary>The main window handles SlotsChanged by laying out its controls again (LayoutControls places the lights with GetTopUnderButtons).
		///</summary>
		[TestMethod]
		public void MainWindow_LaysOutAgainWhenASlotChanges() {
			string source=System.IO.File.ReadAllText(System.IO.Path.Combine(UiRefreshTests.Scan.RepoPaths.Root(),"OpenPmsDental","Main Modules","FormOpenDental.cs"));
			StringAssert.Contains(source,"moduleBar.SlotsChanged+=moduleBar_SlotsChanged;");
			int indexHandler=source.IndexOf("private void moduleBar_SlotsChanged(",System.StringComparison.Ordinal);
			Assert.IsTrue(indexHandler>=0);
			StringAssert.Contains(source.Substring(indexHandler,600),"LayoutControls();");
			StringAssert.Contains(source,"moduleBar.GetTopUnderButtons(");
		}
	}
}

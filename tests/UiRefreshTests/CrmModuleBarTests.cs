// CRM-1 (docs/specs/crm.md, 11.1 and 11.2; review finding 3): the CRM module's button takes no slot in the module bar while it is hidden, so the bar
// and the signal grid placed under it are where they were before CRM-1 for every office without the CRM; shown, it is the eighth button, after
// Manage. The other modules' hidden buttons keep their slots, as before. Nothing is shown; no database.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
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
	}
}

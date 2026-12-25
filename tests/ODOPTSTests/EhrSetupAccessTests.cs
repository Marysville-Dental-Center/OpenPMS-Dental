// Who may change what in Setup, Chart, EHR (docs/specs/api-chart-clinical.md, section 9, number 85), on this run's scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class EhrSetupAccessTests {
		private static readonly string[] _arrayLookOnly=new[] { "butEmergencyNow","butICD9s","butLoincs","butRxNorm","butSnomeds" };

		private static List<string> GetButtonsShown(params EnumPermType[] arrayPermTypes) {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-7",null,AccessRig.NewGroup(arrayPermTypes));
			List<string> listNames=new List<string>();
			AccessRig.Run(() => {
				using FormEhrSetup formEhrSetup=new FormEhrSetup { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				formEhrSetup.ShowDialog();
			},actionWindow:form => listNames.AddRange(form.GetType().GetFields(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)
				.Where(x => x.Name.StartsWith("but",System.StringComparison.Ordinal) && x.GetValue(form) is Control { Visible:true }).Select(x => x.Name)));
			return listNames.OrderBy(x => x,System.StringComparer.Ordinal).ToList();
		}

		///<summary>Bug 85: the practice's identifiers could be opened and changed without the Setup permission, which every other button that changes something needs.</summary>
		[TestMethod]
		public void WithoutSetup_OnlyWhatIsLookedAt_AndEmergencyNow() {
			CollectionAssert.AreEqual(_arrayLookOnly,GetButtonsShown());
			CollectionAssert.Contains(GetButtonsShown(EnumPermType.Setup),"butOIDs");
		}
	}
}

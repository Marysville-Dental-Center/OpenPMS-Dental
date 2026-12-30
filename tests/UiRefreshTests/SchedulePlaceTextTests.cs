// The text that stands in the place of the schedule while its days are read, or when they cannot be (ControlApptPanel.SetNotice): nothing of the schedule lies over it. No database, nothing is shown.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class SchedulePlaceTextTests {
		///<summary>The program opened while the server was away: the vertical scroll bar stood in the middle of the sentence that says so.</summary>
		[TestMethod]
		public void WhileATextStandsThere_TheScrollBarsAreHidden_AndComeBackWithTheDays() {
			StaRunner.Run(() => {
				using ControlApptPanel controlApptPanel=new ControlApptPanel();
				ScrollBar get(string name) => (ScrollBar)typeof(ControlApptPanel).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(controlApptPanel)!;
				void assertVisible(bool isVisible,string what) {
					Assert.AreEqual(isVisible,get("vScrollBar1").Visible,what);
					Assert.AreEqual(isVisible,get("hScrollBar1").Visible,what);
				}
				assertVisible(true,"New");
				controlApptPanel.SetNotice(ScreenLoadNoticeKind.Waiting,"");
				assertVisible(true,"The picture stays for the moment");
				controlApptPanel.SetNotice(ScreenLoadNoticeKind.Loading,"Loading...");
				assertVisible(false,"Loading");
				controlApptPanel.SetNotice(ScreenLoadNoticeKind.Failed,"The schedule cannot be shown now.");
				assertVisible(false,"No answer");
				controlApptPanel.SetNotice(ScreenLoadNoticeKind.Waiting,"");
				assertVisible(true,"Asked again");
			});
		}
	}
}

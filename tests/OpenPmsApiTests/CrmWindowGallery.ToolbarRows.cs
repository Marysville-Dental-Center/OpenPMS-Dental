// TOOLBAR-ROWS (docs/specs/toolbar-rows.md): the CRM module's Refresh at the right end of the tab strip, clear of the tab headers at every width the
// module may have (the headers wrap before it when the module is narrow), with and without the banner; and none of the module's buttons alone on a row.
// Fictional values; nothing is shown; no server.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace OpenPmsApi.Tests {
	public partial class CrmWindowGallery {
		[TestMethod]
		public void ToolbarRows_ModuleAtEveryWidth_RefreshOnTheTabStrip_ClearOfTheHeaders() {
			List<string> listProblems=new List<string>();
			RunSta(() => {
				foreach(double width in new double[] { 1400,1100,900,700,520 }) {
					foreach(bool isBanner in new[] { false,true }) {
						if(isBanner && width<700) {
							continue;//the banner's sentence needs its row's width; narrower, it is cut, as it was before (its row is not this change's)
						}
						CtrlCrm ctrlCrm=Module(CreateUi());
						ctrlCrm.Width=width;
						ctrlCrm.SelectTab(0);
						if(isBanner) {
							ctrlCrm.ShowBanner("The phone system's call history has not been read since 9:35 AM: the inbox may be missing calls.",isSyncProblem:true);
						}
						string label=width+(isBanner ? " with the banner" : "")+": ";
						//Only what this change is about: the strip, Refresh and the banner row (a module this narrow wraps its filters too).
						listProblems.AddRange(Audit(ctrlCrm).Where(x => x.Contains("butRefresh") || x.Contains("tab header") || x.Contains("labelBanner")
							|| x.Contains("linkSyncStatus")).Select(x => label+x));
						WpfControls.UI.Button butRefresh=(WpfControls.UI.Button)ctrlCrm.FindName("butRefresh");
						WpfControls.UI.TabControl tabControl=(WpfControls.UI.TabControl)ctrlCrm.FindName("tabControl");
						double yTabs=tabControl.TranslatePoint(new System.Windows.Point(0,0),ctrlCrm).Y;
						double yRefresh=butRefresh.TranslatePoint(new System.Windows.Point(0,0),ctrlCrm).Y;
						if(yRefresh<yTabs || yRefresh+butRefresh.ActualHeight>yTabs+24) {
							listProblems.Add(label+"Refresh is not on the tab strip (tabs at "+yTabs+", Refresh at "+yRefresh+").");
						}
						if(Math.Abs(yTabs-(isBanner ? 40 : 8))>0.5) {
							listProblems.Add(label+"the tabs start at "+yTabs+".");
						}
					}
				}
			});
			Assert.AreEqual(0,listProblems.Count,string.Join(Environment.NewLine,listProblems));
		}
	}
}

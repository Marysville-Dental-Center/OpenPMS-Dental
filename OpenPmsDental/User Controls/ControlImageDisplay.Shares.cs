// The picture in the Imaging module: Before and After and Share with Patient at the end of its menu (docs/specs/share-images.md, section 4). There only while the server has the feature, and not in the Chart's own image window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.ImageShares;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class ControlImageDisplay {
		public event EventHandler? EventShareRequested;
		public event EventHandler? EventBeforeAfterRequested;
		///<summary>The module asks when the patient sees what is to be deleted; false to leave it. Null outside the module.</summary>
		public Func<IReadOnlyList<long>,long,bool>? FuncMayDelete { get; set; }

		private void AddShareMenuItems() {
			ToolStripMenuItem menuItemBeforeAfter=new ToolStripMenuItem("Before and After") { Name="menuItemBeforeAfter" };
			menuItemBeforeAfter.Click+=(sender,e) => BeginInvoke(new Action(() => EventBeforeAfterRequested?.Invoke(this,EventArgs.Empty)));//after the menu has closed
			ToolStripMenuItem menuItemShare=new ToolStripMenuItem("Share with Patient...") { Name="menuItemShare" };
			menuItemShare.Click+=(sender,e) => BeginInvoke(new Action(() => EventShareRequested?.Invoke(this,EventArgs.Empty)));
			menuPanelMain.Items.Add(menuItemBeforeAfter);
			menuPanelMain.Items.Add(menuItemShare);
			menuPanelMain.Opening+=menuPanelMain_OpeningShares;
		}

		private void menuPanelMain_OpeningShares(object? sender,CancelEventArgs e) {
			bool isShown=ImageShareCalls.IsServed() && !DidLaunchFromChartModule;
			menuPanelMain.Items["menuItemBeforeAfter"]!.Visible=isShown;
			menuPanelMain.Items["menuItemShare"]!.Visible=isShown;
		}

		///<summary>The images that a delete or a move takes away, and the mount that they are in; 0 for none.</summary>
		public List<long> GetDocNumsLeaving(bool isWholeMount,out long mountNum) {
			mountNum=GetMountShowing()?.MountNum??0;
			List<long> listDocNums=(_documentArrayShowing??Array.Empty<Document>()).Select(x => x?.DocNum??0).ToList();
			return ImageSharesShown.GetLeaving(listDocNums,mountNum!=0 && IsMountItemSelected() ? _idxSelectedInMount : -1,isWholeMount);
		}

		///<summary>As HasDrawingsOn, for the whole mount that shows.</summary>
		public bool HasDrawingsInMount(long mountNum) {
			return mountNum!=0 && GetMountShowing()?.MountNum==mountNum && _listImageDraws?.Any()==true;
		}

		///<summary>Arrows, lines or texts lie on this image: the patient does not get them. False for an image that is not shown here.</summary>
		public bool HasDrawingsOn(long docNum) {
			return _listImageDraws?.Any(x => x.DocNum==docNum)==true;
		}
	}
}

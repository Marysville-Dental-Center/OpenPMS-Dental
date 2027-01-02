// The Chart: Before and After in the menu of a completed procedure (docs/specs/share-images.md, section 4). There only while the server has the feature.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Data;
using System.Windows.Forms;
using OpenPmsDental.ImageShares;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class ControlChart {
		private ToolStripMenuItem? _menuItemBeforeAfter;

		///<summary>menuProgRight opens: shown for one completed procedure that changes how teeth look; disabled with the reason when there is no before and after of it.</summary>
		private void BeforeAfter_MenuPopup() {
			ChartModuleBeforeAndAfterItem? item=GetBeforeAfterOfSelected();
			if(_menuItemBeforeAfter==null) {
				if(item==null) {
					return;
				}
				_menuItemBeforeAfter=new ToolStripMenuItem("",null,(sender,e) => {
					if(_menuItemBeforeAfter!.Tag is long comparisonNum && Pd?.Patient!=null) {
						BeforeAfterL.ReadAndOpen(this,Pd.Patient.PatNum,comparisonNum);
					}
				}) { Name="menuItemBeforeAfter" };
				menuProgRight.Items.Add(_menuItemBeforeAfter);
			}
			_menuItemBeforeAfter.Visible=item!=null;
			if(item==null) {
				return;
			}
			_menuItemBeforeAfter.Text=ShareTexts.GetChartMenu(item);
			_menuItemBeforeAfter.Enabled=item.ComparisonNums.Count>0;
			_menuItemBeforeAfter.Tag=item.ComparisonNums.Count>0 ? item.ComparisonNums[0] : (object?)null;
		}

		///<summary>Null without the feature, which then is no part of the answer, and for any other row.</summary>
		private ChartModuleBeforeAndAfterItem? GetBeforeAfterOfSelected() {
			if(gridProg.SelectedIndices.Length!=1 || _chartModuleData==null || !(gridProg.ListGridRows[gridProg.SelectedIndices[0]].Tag is DataRow dataRow)) {
				return null;
			}
			long procNum=PIn.Long(dataRow["ProcNum"].ToString());
			return procNum==0 ? null : _chartModuleData.GetBeforeAfter(procNum);
		}
	}
}

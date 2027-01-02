// What the patient's eForms say of allergies, problems and medications and somebody still has to look at, in the patient information of the Chart: a line below each list. A double-click opens the form.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Drawing;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class ControlChart {
		///<summary>row: the last one of the list, which is not in the grid yet. Returns the one that is the last now.</summary>
		private GridRow AddHealthWaiting(GridRow row,HealthWaitingKind healthWaitingKind,string tagOfList,Color colorBack) {
			foreach(HealthWaitingLine healthWaitingLine in IsReadThroughApi ? _chartModuleData.GetHealthWaiting(healthWaitingKind) : new List<HealthWaitingLine>()) {
				gridPtInfo.ListGridRows.Add(row);
				row=new GridRow();
				row.Cells.Add(Lan.g("TableChartPtInfo","From a form"));
				row.Cells.Add(healthWaitingLine.Text);
				row.ColorBackG=colorBack;
				row.Tag=healthWaitingLine.EFormNum==0 ? tagOfList : (object)healthWaitingLine;
			}
			return row;
		}

		///<summary>False when the row is another one.</summary>
		private bool TryOpenHealthWaiting(GridRow row) {
			if(!(row.Tag is HealthWaitingLine healthWaitingLine)) {
				return false;
			}
			HealthWaitingL.OpenForm(healthWaitingLine.EFormNum);
			ModuleSelected(Pd.PatNum);
			return true;
		}
	}
}

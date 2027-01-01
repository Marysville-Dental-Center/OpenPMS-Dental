// VIEW-DRAG (docs/specs/tooth-chart-view.md): the Chart module's tooth chart turned with the right mouse button. The next patient, and the next visit to the module, begin with the normal view.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDental.UI;

namespace OpenPmsDental {
	public partial class ControlChart {
		private ToothChartViewBar? _toothChartViewBar;
		///<summary>Whose teeth were turned.</summary>
		private long _patNumToothChartView;

		///<summary>After the chart was laid out.</summary>
		private void ToothChartView_Place() {
			if(_toothChartViewBar==null) {
				_toothChartViewBar=new ToothChartViewBar(toothChartWrapper,LayoutManager,this,menuToothChart);
				return;
			}
			_toothChartViewBar.Place();
		}

		///<summary>Before the chart is filled.</summary>
		private void ToothChartView_ResetIfOtherPatient() {
			long patNum=IsPatientNull() ? 0 : Pd.PatNum;
			if(_patNumToothChartView==patNum) {
				return;
			}
			_patNumToothChartView=patNum;
			toothChartWrapper.ResetView();
		}
	}
}

// READS-ORTHO, part 4 (docs/port-notes/READS-ORTHO.md): before a column is taken off the Ortho Chart: whether charts use it, asked of the OpenPMS API. All else in the window comes from the lists in memory. Off in
// this build, where the database answers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormDisplayFieldsOrthoChart {
		///<summary>Null, having said why, when nobody knows: then nothing is taken off, as staff could not be warned.</summary>
		private bool? GetIsInUse(string fieldName) {
			if(!OrthoChartReads.IsOn()) {
				return OrthoCharts.IsInUse(fieldName);
			}
			bool isInUse=false;
			return ApiListWindow.TryRead(this,() => isInUse=OrthoChartReads.IsFieldInUse(fieldName)) ? isInUse : (bool?)null;
		}
	}
}

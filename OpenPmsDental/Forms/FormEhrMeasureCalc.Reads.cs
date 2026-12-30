// READS-EHR, part 7 (docs/port-notes/READS-EHR.md): the OpenPMS API has no operation for the calculation of the measures. Where the window reads through the API it opens, says so in the place of the calculation's
// progress, and asks nothing: no work table is made. Off in this build, where the database answers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class FormEhrMeasureCalc {
		public const string TEXT_NOT_THROUGH_API="The calculation of the measures isn't available through the OpenPMS API yet.";

		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Clinical);

		///<summary>Instead of the providers and of the text that asks to choose one.</summary>
		private void ShowNotThroughApi() {
			labelProgress.Text=Lan.g(this,TEXT_NOT_THROUGH_API);
			FillGrid();
			SetControlsForRun(isRunning:false);//without a provider there is nothing to refresh
			comboProv.Enabled=false;
			comboStage.Enabled=false;
			textDateStart.ReadOnly=true;
			textDateEnd.ReadOnly=true;
		}
	}
}

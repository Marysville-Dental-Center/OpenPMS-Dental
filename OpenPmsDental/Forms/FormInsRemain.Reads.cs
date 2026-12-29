// READS-TP (docs/port-notes/READS-TP.md, step 5): Insurance Remaining, opened with one answer of the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TreatPlansArea;

namespace OpenPmsDental {
	public partial class FormInsRemain {
		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.TreatmentPlans);

		private void Reads_Open(long patNum) {
			ApiWindowRead.Open(this,LayoutManager,() => InsuranceLeftData.Read(patNum),insuranceLeftData => {
				ShowServiceLimits(insuranceLeftData.ListServiceLimits);
				ShowSummary(insuranceLeftData.ListCoverages);
			},apiException => {
				MessageBox.Show(this,Lan.g(this,"Insurance Remaining cannot be opened now.")+"\r\n"+TreatPlanCalls.GetUserText(apiException));
				DialogResult=DialogResult.Cancel;
			});
		}
	}
}

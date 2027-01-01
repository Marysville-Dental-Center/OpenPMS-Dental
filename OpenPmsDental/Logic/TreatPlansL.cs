// MA-ROUTE-TP (docs/specs/api-treatment-plans.md, section 7): what the windows of treatment plans do with an answer of the OpenPMS API: a refusal shown in its
// words, and the plan list's title when the plans could not be brought in step.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TreatPlansArea;

namespace OpenPmsDental {
	public static class TreatPlansL {
		private const string SEPARATOR=" - ";

		///<summary>Runs a save; a refusal is shown, and the caller stays open.</summary>
		public static bool TrySave(IWin32Window? owner,Action actionSave) {
			try {
				actionSave();
				return true;
			}
			catch(ApiException ex) {
				string text=TreatPlanCalls.GetUserText(ex);
				if(text!="") {//none for a save that the user stopped
					MessageBox.Show(owner,text);
				}
				return false;
			}
		}

		///<summary>Says in the title of a list of plans why they may not be up to date (TreatPlans.AuditPlans), or takes that away ("").</summary>
		public static void ShowNotInStep(GridOD gridOD,string text) {
			string title=gridOD.Title??"";
			int index=title.IndexOf(SEPARATOR,StringComparison.Ordinal);
			if(index<0 && string.IsNullOrEmpty(text)) {
				return;
			}
			gridOD.Title=(index<0 ? title : title.Substring(0,index))+(string.IsNullOrEmpty(text) ? "" : SEPARATOR+text);
		}
	}
}

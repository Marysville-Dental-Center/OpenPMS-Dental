// READS-INS, piece 3 (docs/port-notes/READS-INS.md): what a click in the windows for insurance plans reads, from the OpenPMS API or from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	internal static class InsuranceReadsL {
		///<summary>Runs what reads something, through the API under the progress window. False, having said why, when there is no answer.</summary>
		public static bool TryRead(Form owner,Action action) {
			if(InsuranceLists.IsOn()) {
				return ApiListWindow.TryRead(owner,action);
			}
			action();
			return true;
		}
	}
}

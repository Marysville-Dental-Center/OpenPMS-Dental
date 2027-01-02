// Opens the eForm of a line of HealthWaitingLines, where Import puts the answers into the chart.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class HealthWaitingL {
		///<summary>False when nothing was saved, or the form could not be opened, which the user has been told.</summary>
		public static bool OpenForm(long eFormNum) {
			if(!FormOpenL.TryGetEForm(eFormNum,out EForm? eForm)) {
				return false;
			}
			FrmEFormFillEdit frmEFormFillEdit=new FrmEFormFillEdit();
			frmEFormFillEdit.EFormCur=eForm;
			frmEFormFillEdit.ShowDialog();
			return !frmEFormFillEdit.IsDialogCancel;
		}
	}
}

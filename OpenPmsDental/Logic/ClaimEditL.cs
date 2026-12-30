// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): Edit Claim for a claim of which only the number is at hand. The one place that knows what the window is opened with.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Claim=OpenPmsDentalBusiness.Claim;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDental {
	public static class ClaimEditL {
		public const string TextClaimGone="The claim has been deleted.";

		///<summary>The window, for the caller to show and dispose. Null, after saying it: the claim or its patient does not exist any more, or the claim cannot be read now. The caller has looked at
		///the permission.</summary>
		public static FormClaimEdit? TryMake(IWin32Window owner,long claimNum) {
			Claim? claim;
			try {
				claim=claimNum==0 ? null : Claims.GetClaim(claimNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: claim "+claimNum+" not opened: "+ex.ToLogLine());
				MessageBox.Show(owner,ex.Message);
				return null;
			}
			if(claim==null) {
				MsgBox.Show(owner,TextClaimGone);
				return null;
			}
			Patient? patient=Patients.GetPat(claim.PatNum);
			if(patient==null) {
				MsgBox.Show(owner,Claims.MESSAGE_PATIENT_GONE);
				return null;
			}
			return new FormClaimEdit(claim,patient,Patients.GetFamily(claim.PatNum));
		}
	}
}

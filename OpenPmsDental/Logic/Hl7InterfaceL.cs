// HL7-GUARD (docs/specs/api-hl7.md, section 5): HL7 Defs and eClinicalWorks ask here before HL7 messages are turned on.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class Hl7InterfaceL {
		///<summary>Whether these messages can be turned on in this version; says why when not. Always without a word while this version saves nothing they write through
		///the OpenPMS API.</summary>
		public static bool MayEnable(Hl7Exchange hl7Exchange) {
			string reason=Hl7InterfaceGuard.GetReasonNotToEnable(hl7Exchange);
			if(reason=="") {
				return true;
			}
			MessageBox.Show(reason);
			return false;
		}
	}
}

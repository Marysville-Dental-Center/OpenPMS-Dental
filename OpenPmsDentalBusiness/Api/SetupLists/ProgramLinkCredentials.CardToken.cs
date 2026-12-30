// READS-PAYMENTS, piece P10 (docs/port-notes/READS-PAYMENTS.md): showProgramLinkCredentials with a saved card answers the token under which X-Charge holds that card, beside the password, for one start of
// X-Charge. The member is not in the thirteenth client (specification 01ddcee5) but in the small generation after it: this file goes with that one (it no longer compiles then).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Text.Json.Serialization;

namespace OpenPmsDentalBusiness.Api {
	public partial class ProgramLinkCredentials {
		[JsonPropertyName("CardToken")]
		public string? CardToken { get; set; }
	}
}

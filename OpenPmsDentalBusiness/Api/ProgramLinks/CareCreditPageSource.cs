// openCareCreditPage's Source: which window asks for a refund's page (docs/port-notes/OS-VENDOR.md, "Where a refund comes from"). The OpenPMS API
// asks the permission the window asks: the transactions window needs PaymentCreate today, the payment window has asked its own before. Sent only
// to an API that lists the feature CareCreditPageSource on /carecredit/pages; an older one refuses a field it does not know.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Text.Json.Serialization;

namespace OpenPmsDentalBusiness.Api.ProgramLinks {
	///<summary>The values of SystemCareCreditPageRequest.Source.</summary>
	public static class CareCreditPageSource {
		public const string ResourcePath="/carecredit/pages";
		public const string Feature="CareCreditPageSource";
		///<summary>CareCredit Transactions, Process Return.</summary>
		public const string TransactionList="TransactionList";
		///<summary>The Payment window, Return.</summary>
		public const string Payment="Payment";
	}
}

namespace OpenPmsDentalBusiness.Api {
	///<summary>By hand until the generated client is made from a specification that has the field; this part goes then.</summary>
	public partial class SystemCareCreditPageRequest {
		[JsonPropertyName("Source")]
		[JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
		public string? Source { get; set; }
	}
}

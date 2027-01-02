// A payment that stood on the claim before its ERA was entered, with an OpenPMS API that tells the two apart (feature TypedPayments on /etranss, docs/specs/era-typed-before.md): "the same payment" enters only what is
// missing, an ERA with money on no claim stays open, and staff may call it finished.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	public static class TypedPayments {
		public const string Feature="TypedPayments";
		///<summary>An answer to era_supplemental, and EnteredAs of the preview that it makes.</summary>
		public const string SamePayment="SamePayment";
		///<summary>EnterRestIn of a claim of the ERA: the payment window enters the rest. Else it is entered in the claim.</summary>
		public const string InPaymentWindow="PaymentWindow";
		///<summary>BatchRefusal of an ERA: what was entered from it is on a payment already.</summary>
		public const string RefusalAllOnPayments="AllOnPayments";

		///<summary>Tests only: decides IsServed instead of the capabilities.</summary>
		public static Func<bool>? FuncIsServedOverride { get; set; }

		///<summary>For previewEraClaim, receiveEraClaim and splitEraClaim alike: this program knows the third answer to era_supplemental. Null, which leaves the member out, for an API without the feature: it refuses the member.</summary>
		public static bool? GetTakesSamePayment() {
			return IsServed() ? true : (bool?)null;
		}

		///<summary>For the list of ERAs. The window of an ERA goes by the answer itself (EraRead.HasTypedPayments). Sends nothing, never throws.</summary>
		public static bool IsServed() {
			return FuncIsServedOverride?.Invoke()??(ApiConnection.GetCapabilities() is SystemCapabilities systemCapabilities && ApiRouting.IsFeatureServed(systemCapabilities,"/etranss",Feature));
		}
	}
}

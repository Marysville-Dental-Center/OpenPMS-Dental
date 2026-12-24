// THREE-SETTINGS (docs/specs/settings-made-to-work.md, section 2; owner, 2026-12-24: "By itself"): what became of the one text that confirms to a patient that staff turned
// their texts off (Text OK from Yes to No). The OpenPMS API sends it with the save; the program only tells staff when it did not go (OptOutText of the answer).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api.Comm {
	public static class OptOutTexts {
		///<summary>Where the capabilities say that the API sends the text.</summary>
		public const string ResourcePath="/comm/optouts";
		public const string FeatureOptOutText="OptOutText";

		///<summary>Whether this API sends the text. False with no API.</summary>
		public static bool IsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureOptOutText);
		}

		///<summary>What staff are told after the save, "" for nothing: the text went, none was due, or the answer does not say (state null). The save stands in every case.</summary>
		public static string GetMessage(string? state,string? reason) {
			switch(state) {
				case null:
				case "NotDue":
				case "Sent":
					return "";
				case "NotSent":
				case "Failed":
					string words=GetReason(reason);
					return Lans.g("OptOutTexts","Texts are off for this patient. The text that confirms it was not sent")+(words=="" ? "" : ": "+words)+".";
				default://Unknown, and a state this version does not know: the text may have gone.
					return Lans.g("OptOutTexts","Texts are off for this patient. The text that confirms it was handed over, but the text service has not answered yet. "
						+"The patient's texts show whether it went. Do not send another.");
			}
		}

		///<summary>"" for a reason this version does not know: the sentence then says only that the text was not sent.</summary>
		private static string GetReason(string? reason) {
			switch(reason) {
				case "QuietHours":
					return Lans.g("OptOutTexts","it is outside the hours for texts");
				case "SendingDisabled":
					return Lans.g("OptOutTexts","texts are stopped for the practice");
				case "NotOnTestAllowlist":
					return Lans.g("OptOutTexts","only the test numbers can be texted now");
				case "DailyLimit":
					return Lans.g("OptOutTexts","the practice has sent the most texts it sends in a day");
				case "NotTextable":
					return Lans.g("OptOutTexts","the number cannot take texts");
				case "TooLate":
					return Lans.g("OptOutTexts","it is too late, more than five minutes after the change");
				case "CheckUnavailable":
					return Lans.g("OptOutTexts","Open PMS could not check whether a text may go");
				case "ProviderRejected":
					return Lans.g("OptOutTexts","the text service refused it");
				case "ProviderUnavailable":
					return Lans.g("OptOutTexts","the text service could not be reached");
				default:
					return "";
			}
		}
	}
}

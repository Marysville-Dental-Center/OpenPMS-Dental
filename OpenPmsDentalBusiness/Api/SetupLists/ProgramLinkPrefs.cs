// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 8): the preferences that five program links' setup windows save beside the link (CareCredit, Transworld, eClinicalWorks,
// Mountainside, QuickBooks Online), sent with it (Preferences of saveProgramLink), so that neither is saved without the other.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Bridges;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class ProgramLinkPrefs {
		public const string ResourcePath="/programs";
		public const string Feature="LinkPreferences";

		///<summary>Tests only: decides IsSentWithTheLink with the area on, instead of the capabilities.</summary>
		public static Func<bool>? FuncIsServedOverride { get; set; }

		///<summary>Whether a window's preferences go with its link: the area is the API's here, and the API takes them. Else the window writes them after the link was saved. Sends
		///nothing and does not throw.</summary>
		public static bool IsSentWithTheLink() {
			return SetupListsApi.IsOn() && (FuncIsServedOverride?.Invoke()??IsServed(ApiConnection.GetCapabilities()));
		}

		public static bool IsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,Feature);
		}

		///<summary>A time of day as the API takes CareCredit's two.</summary>
		public static string ToTime(TimeSpan timeOfDay) {
			return timeOfDay.ToString("hh\\:mm",CultureInfo.InvariantCulture);
		}

		///<summary>Those that differ from this computer's cache, as the program's own writers compare them: the window has read the others from there and leaves them alone.</summary>
		internal static JsonObject GetChanged(ProgramLinkPreferences preferences) {
			JsonObject jsonObject=new JsonObject();
			void Add(string name,JsonNode? jsonNode,bool isChanged) {
				if(jsonNode!=null && isChanged) {
					jsonObject[name]=jsonNode;
				}
			}
			void AddText(PrefName prefName,string? value) {
				Add(prefName.ToString(),value,value!=null && PrefC.GetString(prefName)!=value);
			}
			void AddTime(PrefName prefName,string? value) {
				Add(prefName.ToString(),value,value!=null && PrefC.GetDateT(prefName)!=CareCreditSettings.GetPrefValueForTime(TimeSpan.Parse(value,CultureInfo.InvariantCulture)));
			}
			Add(nameof(PrefName.AccountingSoftware),preferences.AccountingSoftware,preferences.AccountingSoftware!=((AccountingSoftware)PrefC.GetInt(PrefName.AccountingSoftware)).ToString());
			AddTime(PrefName.CareCreditBatchProcessDateTime,preferences.CareCreditBatchProcessDateTime);
			AddTime(PrefName.CareCreditBatchPullbackDateTime,preferences.CareCreditBatchPullbackDateTime);
			AddText(PrefName.HL7FolderIn,preferences.HL7FolderIn);
			AddText(PrefName.HL7FolderOut,preferences.HL7FolderOut);
			AddText(PrefName.TransworldServiceTimeDue,preferences.TransworldServiceTimeDue);//the API sets TransworldDateTimeLastUpdated back for this one and the next
			AddText(PrefName.TransworldServiceSendFrequency,preferences.TransworldServiceSendFrequency);
			Add(nameof(PrefName.TransworldPaidInFullBillingType),preferences.TransworldPaidInFullBillingType,
				preferences.TransworldPaidInFullBillingType!=PrefC.GetLong(PrefName.TransworldPaidInFullBillingType));
			return jsonObject;
		}
	}
}

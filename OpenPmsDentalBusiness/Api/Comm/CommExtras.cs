// CRM-1: the fields the API's session is adding to the communication part (owner-decided, 2026-11-29; docs/specs/crm.md, 11.8), read before they are
// in the pinned specification. The generated types skip members they do not know; these hand-written partial declarations (beside the generated
// file, which is not edited) keep such members, and CommExtras reads them. When the pin moves and the fields become generated properties, the
// accessors below are the one place that changes: each reads its typed property instead. Nothing here sends a field.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenPmsDentalBusiness.Api {
	public partial class CommContact {
		///<summary>Members of the answer the pinned specification does not have (Contacted, Booking, Source, ETag), as the server sent them.</summary>
		[JsonExtensionData]
		public Dictionary<string,JsonElement>? ExtraMembers { get; set; }
	}

	public partial class CommCall {
		[JsonExtensionData]
		public Dictionary<string,JsonElement>? ExtraMembers { get; set; }
	}

	public partial class CommVoicemail {
		[JsonExtensionData]
		public Dictionary<string,JsonElement>? ExtraMembers { get; set; }
	}
}

namespace OpenPmsDentalBusiness.Api.Comm {
	///<summary>A derived fact of a contact (owner, 2026-11-29: "Crm should know whether it's scheduled or not"): its state and when, never set by staff.
	///</summary>
	public sealed class CommContactFact {
		public string State { get; }
		public DateTimeOffset? DateTime { get; }

		public CommContactFact(string state,DateTimeOffset? dateTime) {
			State=state;
			DateTime=dateTime;
		}
	}

	///<summary>Reads the fields being added to the specification (11.8), when the server's answer has them; null or "" when it does not, and the
	///windows then show nothing of them.</summary>
	public static class CommExtras {
		///<summary>Contacted {State NotYet|Tried|Reached, DateTime}: derived from the calls and texts the practice made.</summary>
		public static CommContactFact? GetContacted(CommContact commContact) {
			return GetFact(commContact.ExtraMembers,"Contacted","DateTime");
		}

		///<summary>Booking {State None|Scheduled|FirstVisitDone, AptDateTime}: derived from the linked chart's appointments.</summary>
		public static CommContactFact? GetBooking(CommContact commContact) {
			return GetFact(commContact.ExtraMembers,"Booking","AptDateTime");
		}

		///<summary>The lead source from the practice's list (a comm setting), or "".</summary>
		public static string GetSource(CommContact commContact) {
			return GetString(commContact.ExtraMembers,"Source");
		}

		///<summary>The ETag a list item carries, or "" (the window then reads the contact alone before saving).</summary>
		public static string GetItemETag(CommContact commContact) {
			return GetString(commContact.ExtraMembers,"ETag");
		}

		///<summary>A call's contact name, or "" (the window then shows the caller ID name and the program's patient).</summary>
		public static string GetContactName(CommCall commCall) {
			return GetString(commCall.ExtraMembers,"ContactName");
		}

		public static string GetContactName(CommVoicemail commVoicemail) {
			return GetString(commVoicemail.ExtraMembers,"ContactName");
		}

		public static string ContactedText(CommContactFact? commContactFact,TimeZoneInfo timeZoneInfo) {
			if(commContactFact==null) {
				return "";
			}
			string state;
			switch(commContactFact.State) {
				case "NotYet": return "Not yet";
				case "Tried": state="Tried"; break;
				case "Reached": state="Reached"; break;
				default: state=commContactFact.State; break;
			}
			return commContactFact.DateTime==null ? state : state+", "+CommFormat.DateTimeText(commContactFact.DateTime,timeZoneInfo);
		}

		public static string BookingText(CommContactFact? commContactFact,TimeZoneInfo timeZoneInfo) {
			if(commContactFact==null) {
				return "";
			}
			string state;
			switch(commContactFact.State) {
				case "None": return "Not booked";
				case "Scheduled": state="Scheduled"; break;
				case "FirstVisitDone": state="First visit done"; break;
				default: state=commContactFact.State; break;
			}
			return commContactFact.DateTime==null ? state : state+", "+CommFormat.DateTimeText(commContactFact.DateTime,timeZoneInfo);
		}

		private static CommContactFact? GetFact(Dictionary<string,JsonElement>? dictMembers,string name,string nameDateTime) {
			if(dictMembers==null || !dictMembers.TryGetValue(name,out JsonElement jsonElement) || jsonElement.ValueKind!=JsonValueKind.Object) {
				return null;
			}
			if(!jsonElement.TryGetProperty("State",out JsonElement jsonElementState) || jsonElementState.ValueKind!=JsonValueKind.String) {
				return null;
			}
			string state=ApiTransport.CleanText(jsonElementState.GetString(),40);
			DateTimeOffset? dateTime=null;
			if(jsonElement.TryGetProperty(nameDateTime,out JsonElement jsonElementDate) && jsonElementDate.ValueKind==JsonValueKind.String
				&& DateTimeOffset.TryParse(jsonElementDate.GetString(),CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTimeOffset dateTimeOffset))
			{
				dateTime=dateTimeOffset;
			}
			return state=="" ? null : new CommContactFact(state,dateTime);
		}

		///<summary>A string member, cleaned (control characters removed, at most 200 characters): the server's text is untrusted.</summary>
		private static string GetString(Dictionary<string,JsonElement>? dictMembers,string name) {
			if(dictMembers==null || !dictMembers.TryGetValue(name,out JsonElement jsonElement) || jsonElement.ValueKind!=JsonValueKind.String) {
				return "";
			}
			return ApiTransport.CleanText(jsonElement.GetString(),200);
		}
	}
}

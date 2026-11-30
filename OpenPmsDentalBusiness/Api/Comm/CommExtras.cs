// CRM-1: the fields the API's session added to the communication part (owner-decided, 2026-11-29; docs/specs/crm.md, 11.8). CRM-1 read them from
// the answer before they were in the pinned specification; API-PIN2 (docs/specs/openpms-api-mode.md, 3.12) moved the pin, so each accessor reads
// its generated property now. A server of an older specification sends none of them, and the windows then show nothing of them. Nothing here
// sends a field.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;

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

	///<summary>Reads the fields of 11.8 from a contact, a call or a voicemail; null or "" when the server's answer does not have them (an older
	///specification), and the windows then show nothing of them.</summary>
	public static class CommExtras {
		///<summary>Contacted {State NotYet|Tried|Reached, DateTime}: derived from the calls and texts the practice made.</summary>
		public static CommContactFact? GetContacted(CommContact commContact) {
			CommContactContacted? commContactContacted=commContact.Contacted;
			return commContactContacted==null ? null : GetFact(commContactContacted.State,commContactContacted.DateTime);
		}

		///<summary>Booking {State None|Scheduled|FirstVisitDone, AptDateTime}: derived from the linked chart's appointments.</summary>
		public static CommContactFact? GetBooking(CommContact commContact) {
			CommContactBooking? commContactBooking=commContact.Booking;
			return commContactBooking==null ? null : GetFact(commContactBooking.State,commContactBooking.AptDateTime);
		}

		///<summary>The contact's lead source for the source filter, cleaned, when the server says whether it is on the practice's list
		///(IsReferralSourceListed: a server of the specification with lead sources, whose listCommContacts filters by ReferralSource); else "".</summary>
		public static string GetFilterSource(CommContact commContact) {
			return commContact.IsReferralSourceListed==null ? "" : ApiTransport.CleanText(commContact.ReferralSource,100).Trim();
		}

		///<summary>The ETag a list item carries, or "" (the window then reads the contact alone before saving).</summary>
		public static string GetItemETag(CommContact commContact) {
			return ApiTransport.CleanText(commContact.ETag,200);
		}

		///<summary>A call's contact name, or "" (the window then shows the caller ID name and the program's patient).</summary>
		public static string GetContactName(CommCall commCall) {
			return ApiTransport.CleanText(commCall.ContactName,200);
		}

		public static string GetContactName(CommVoicemail commVoicemail) {
			return ApiTransport.CleanText(commVoicemail.ContactName,200);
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

		///<summary>The fact, its state cleaned (the server's text is untrusted; an unknown state is shown as given); null without a state.</summary>
		private static CommContactFact? GetFact(string? state,DateTimeOffset? dateTime) {
			string stateClean=ApiTransport.CleanText(state,40);
			return stateClean=="" ? null : new CommContactFact(stateClean,dateTime);
		}
	}
}

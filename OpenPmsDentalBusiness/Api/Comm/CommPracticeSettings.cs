// API-SET-1 (docs/specs/api-practice-settings.md, section 2.4): the communication settings the CRM itself uses (the inbox's amber and red waits, the
// practice's lead sources, the users communication never names as staff), read from the OpenPMS API's settings catalog (part Comm, getSettingValues)
// in place of the deprecated CommSettings object. Setup > CRM edits them with the other catalog sections (ApiSettingsEditor).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Comm {
	///<summary>The communication settings the CRM's windows read; a value the API does not send is null (the windows then show no colours, or keep
	///the free-text source).</summary>
	public sealed class CommPracticeSettings {
		public const string KeyAmberMinutes="Comm.Inbox.AmberMinutes";
		public const string KeyRedMinutes="Comm.Inbox.RedMinutes";
		public const string KeyLeadSources="Comm.LeadSources";
		public const string KeyExcludedUserNames="Comm.ExcludedUserNames";
		///<summary>The most lead sources kept (the catalog's own limit is lower).</summary>
		public const int MaxSources=500;

		public int? InboxAmberMinutes { get; set; }
		public int? InboxRedMinutes { get; set; }
		///<summary>The sources offered, in order; null when the API keeps none (the source is then typed freely).</summary>
		public List<string>? LeadSources { get; set; }
		public List<string>? ExcludedUserNames { get; set; }

		///<summary>From getSettingValues' Values (part Comm): each key read when it has the expected type, else left null.</summary>
		public static CommPracticeSettings FromValues(JsonObject jsonObjectValues) {
			return new CommPracticeSettings {
				InboxAmberMinutes=GetInt(jsonObjectValues,KeyAmberMinutes),
				InboxRedMinutes=GetInt(jsonObjectValues,KeyRedMinutes),
				LeadSources=GetStrings(jsonObjectValues,KeyLeadSources),
				ExcludedUserNames=GetStrings(jsonObjectValues,KeyExcludedUserNames),
			};
		}

		private static int? GetInt(JsonObject jsonObject,string key) {
			if(jsonObject.TryGetPropertyValue(key,out JsonNode? jsonNode) && jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out long value)
				&& value>=int.MinValue && value<=int.MaxValue)
			{
				return (int)value;
			}
			return null;
		}

		private static List<string>? GetStrings(JsonObject jsonObject,string key) {
			if(!jsonObject.TryGetPropertyValue(key,out JsonNode? jsonNode) || !(jsonNode is JsonArray jsonArray)) {
				return null;
			}
			List<string> listItems=new List<string>();
			foreach(JsonNode? jsonNodeItem in jsonArray) {
				if(jsonNodeItem is JsonValue jsonValue && jsonValue.TryGetValue(out string? item) && item!=null) {
					listItems.Add(item);
				}
			}
			return listItems.Take(MaxSources).ToList();
		}
	}
}

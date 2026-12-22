// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3; scribing.md, sections 9 and 11): the practice's settings for recorded visits, entries
// Speech.Ambient.* of the API's settings catalog. They are read again at each start, so nobody is asked with an old text and no visit is recorded after the
// practice turned it off. The consent text's version is a value the API counts (a Derived entry), so it comes with the catalog's entries and not with the
// values; it is read before the text, so that a text changed in between is refused when its answer is recorded, and never recorded as the new one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>What the practice set for recorded visits. Immutable.</summary>
	public sealed class VisitSettings {
		public const string KeyEnabled="Speech.Ambient.Enabled";
		public const string KeyAppointmentTypes="Speech.Ambient.AppointmentTypes";
		public const string KeyConsentText="Speech.Ambient.ConsentText";
		public const string KeyConsentVersion="Speech.Ambient.ConsentVersion";
		public const string KeyAnnouncement="Speech.Ambient.Announcement";
		public const string KeyResumeLine="Speech.Ambient.ResumeLine";
		public const string KeyMaxMinutes="Speech.Ambient.MaxMinutes";
		///<summary>The specification's defaults and bounds.</summary>
		public const string DefaultResumeLine="We're recording again.";
		public const int DefaultMaxMinutes=60;
		public const int MostMinutes=90;
		private const int _maxConsentText=4000;
		private const int _maxAnnouncement=2000;
		private const int _maxResumeLine=500;
		private readonly HashSet<long> _hashSetAppointmentTypes=new HashSet<long>();
		///<summary>Not served, or not read.</summary>
		public static VisitSettings Off { get; }=new VisitSettings();
		///<summary>The API serves what recording a visit needs.</summary>
		public bool IsServed { get; private set; }
		public bool IsOn { get; private set; }
		public bool AreDraftsOn { get; private set; }
		///<summary>The practice's own consent text, "" when none was written.</summary>
		public string ConsentText { get; private set; }="";
		///<summary>Which text it is; 0 when not known, and then nobody can be asked (Read knows it, FromValues does not).</summary>
		public int ConsentVersion { get; private set; }
		///<summary>What is read aloud as the recording starts, "" when none was written.</summary>
		public string Announcement { get; private set; }="";
		///<summary>What is said when the recording goes on after a pause; never "".</summary>
		public string ResumeLine { get; private set; }=DefaultResumeLine;
		public int MaxMinutes { get; private set; }=DefaultMaxMinutes;

		private VisitSettings() {
		}

		///<summary>Whether Record Visit is shown for an appointment of this type: the practice records visits, at this type.</summary>
		public bool IsOffered(long appointmentTypeNum) {
			return IsServed && IsOn && appointmentTypeNum>0 && _hashSetAppointmentTypes.Contains(appointmentTypeNum);
		}

		///<summary>Reads them now. Throws ApiException: an API that does not answer records no visit. Call it on a background thread.</summary>
		public static VisitSettings Read(Func<ApiSession> funcSession,ApiETags apiETags,bool isBackground=false) {
			SystemCapabilities systemCapabilities=funcSession().Send<SystemCapabilities>(
				new ApiCall(ApiOperations.GetCapabilities) { IsBackground=isBackground }).Value!;
			if(!SpeechEntry.IsServed(systemCapabilities)) {
				return Off;
			}
			ApiSettingsClient apiSettingsClient=new ApiSettingsClient(funcSession,apiETags);
			List<SystemSetting> listEntries=apiSettingsClient.GetCatalog(ApiSettingsParts.Speech);//before the values: see the top of this file
			VisitSettings visitSettings=FromValues(systemCapabilities,apiSettingsClient.GetValues(ApiSettingsParts.Speech).Values);
			JsonElement? jsonElement=listEntries.FirstOrDefault(x => x.Key==KeyConsentVersion)?.Value;
			if(jsonElement?.ValueKind==JsonValueKind.Number && jsonElement.Value.TryGetInt32(out int version) && version>0) {
				visitSettings.ConsentVersion=version;
			}
			return visitSettings;
		}

		///<summary>The settings of these capabilities and the Speech part's values, without the consent text's version. A value missing, of another type or
		///over its bounds reads as not set.</summary>
		public static VisitSettings FromValues(SystemCapabilities systemCapabilities,JsonObject jsonObjectValues) {
			VisitSettings visitSettings=new VisitSettings {
				IsServed=ApiRouting.IsServed(systemCapabilities,SpeechClient.OperationIdsVisits),
				IsOn=GetBoolean(jsonObjectValues,KeyEnabled),
				AreDraftsOn=GetBoolean(jsonObjectValues,SpeechSetup.KeyDraftsEnabled),
				ConsentText=GetText(jsonObjectValues,KeyConsentText,_maxConsentText),
				Announcement=GetText(jsonObjectValues,KeyAnnouncement,_maxAnnouncement),
			};
			string resumeLine=GetText(jsonObjectValues,KeyResumeLine,_maxResumeLine);
			if(resumeLine!="") {
				visitSettings.ResumeLine=resumeLine;
			}
			if(jsonObjectValues[KeyMaxMinutes] is JsonValue jsonValueMinutes && jsonValueMinutes.TryGetValue(out int minutes) && minutes>=1 && minutes<=MostMinutes) {
				visitSettings.MaxMinutes=minutes;
			}
			if(jsonObjectValues[KeyAppointmentTypes] is JsonArray jsonArray) {
				foreach(JsonNode? jsonNode in jsonArray) {
					if(jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out long appointmentTypeNum) && appointmentTypeNum>0) {
						visitSettings._hashSetAppointmentTypes.Add(appointmentTypeNum);
					}
				}
			}
			return visitSettings;
		}

		///<summary>For tests and the windows' galleries.</summary>
		public static VisitSettings ForTests(string consentText,int consentVersion,string announcement,IEnumerable<long> appointmentTypeNums,bool isOn=true,
			bool areDraftsOn=true,string resumeLine=DefaultResumeLine,int maxMinutes=DefaultMaxMinutes)
		{
			VisitSettings visitSettings=new VisitSettings { IsServed=true,IsOn=isOn,AreDraftsOn=areDraftsOn,ConsentText=consentText,ConsentVersion=consentVersion,
				Announcement=announcement,ResumeLine=resumeLine,MaxMinutes=maxMinutes };
			visitSettings._hashSetAppointmentTypes.UnionWith(appointmentTypeNums);
			return visitSettings;
		}

		private static bool GetBoolean(JsonObject jsonObjectValues,string key) {
			return jsonObjectValues[key] is JsonValue jsonValue && jsonValue.TryGetValue(out bool value) && value;
		}

		private static string GetText(JsonObject jsonObjectValues,string key,int maxLength) {
			string text=jsonObjectValues[key] is JsonValue jsonValue && jsonValue.TryGetValue(out string? value) ? value??"" : "";
			return text.Length>maxLength ? "" : DictationInsertion.Clean(text).Trim();
		}
	}
}

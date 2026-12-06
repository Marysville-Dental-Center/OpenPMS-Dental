// API-2: times in the practice's time zone, from the capabilities (docs/specs/openpms-api-mode.md, sections 3.7.1 and 3.10).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>Shows the API's times in the practice's time zone (an IANA name from getCapabilities) with the user's culture, and reads a date and time
	///typed in that zone. The name is untrusted: at most 64 characters of A-Za-z0-9_+-/; one this computer does not know makes times UTC, marked
	///"UTC". Immutable.</summary>
	public sealed class WorkflowTime {
		public const string MessageZoneUnknown="This computer does not know the practice's time zone, so times of day are shown as they are and cannot be "
			+"changed here.";
		private static readonly Regex _regexZone=new Regex("^[A-Za-z0-9_+/-]{1,64}$",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
		private readonly TimeZoneInfo _timeZoneInfo;

		///<summary>The practice's zone as the server named it (cleaned), or "UTC".</summary>
		public string ZoneName { get; }
		///<summary>False when this computer does not know the zone (or it was not a zone name): times are UTC.</summary>
		public bool IsZoneKnown { get; }

		private WorkflowTime(TimeZoneInfo timeZoneInfo,string zoneName,bool isZoneKnown) {
			_timeZoneInfo=timeZoneInfo;
			ZoneName=zoneName;
			IsZoneKnown=isZoneKnown;
		}

		///<summary>UTC, marked so (the zone is not known).</summary>
		public static WorkflowTime Utc { get; }=new WorkflowTime(TimeZoneInfo.Utc,"UTC",false);

		///<summary>The zone the capabilities name (TimeZone), or Utc when it is empty, not a zone name, or not known to this computer.</summary>
		public static WorkflowTime FromZoneName(string? zoneName) {
			string name=(zoneName??"").Trim();
			if(!_regexZone.IsMatch(name)) {
				return Utc;
			}
			TimeZoneInfo? timeZoneInfo=Find(name);
			if(timeZoneInfo==null && TimeZoneInfo.TryConvertIanaIdToWindowsId(name,out string? windowsId)) {
				timeZoneInfo=Find(windowsId);
			}
			if(timeZoneInfo==null && _dictIanaToWindows.TryGetValue(name,out string? windowsIdKnown)) {
				timeZoneInfo=Find(windowsIdKnown);
			}
			return timeZoneInfo==null ? Utc : new WorkflowTime(timeZoneInfo,name,true);
		}

		private static TimeZoneInfo? Find(string id) {
			try {
				return TimeZoneInfo.FindSystemTimeZoneById(id);
			}
			catch(TimeZoneNotFoundException) {
				return null;
			}
			catch(InvalidTimeZoneException) {
				return null;
			}
		}

		///<summary>IANA names and the Windows zone each is (CLDR's windowsZones), for a process that does not use ICU: the program runs with NLS
		///(System.Globalization.UseNls), where Windows knows only its own zone names. The zones of North America and a few others; a zone not here
		///and not known to Windows makes the times UTC, marked so.</summary>
		private static readonly System.Collections.Generic.Dictionary<string,string> _dictIanaToWindows=new System.Collections.Generic.Dictionary<string,string>(
			StringComparer.Ordinal)
		{
			{ "America/New_York","Eastern Standard Time" },{ "America/Detroit","Eastern Standard Time" },{ "America/Toronto","Eastern Standard Time" },
			{ "America/Kentucky/Louisville","Eastern Standard Time" },{ "America/Indiana/Indianapolis","US Eastern Standard Time" },
			{ "America/Chicago","Central Standard Time" },{ "America/Winnipeg","Central Standard Time" },{ "America/Regina","Canada Central Standard Time" },
			{ "America/Mexico_City","Central Standard Time (Mexico)" },{ "America/Denver","Mountain Standard Time" },{ "America/Boise","Mountain Standard Time" },
			{ "America/Edmonton","Mountain Standard Time" },{ "America/Phoenix","US Mountain Standard Time" },{ "America/Los_Angeles","Pacific Standard Time" },
			{ "America/Vancouver","Pacific Standard Time" },{ "America/Tijuana","Pacific Standard Time (Mexico)" },{ "America/Anchorage","Alaskan Standard Time" },
			{ "Pacific/Honolulu","Hawaiian Standard Time" },{ "America/Halifax","Atlantic Standard Time" },{ "America/St_Johns","Newfoundland Standard Time" },
			{ "America/Puerto_Rico","SA Western Standard Time" },{ "Pacific/Guam","West Pacific Standard Time" },{ "Etc/UTC","UTC" },{ "UTC","UTC" },
			{ "Europe/London","GMT Standard Time" },{ "Europe/Dublin","GMT Standard Time" },{ "Europe/Berlin","W. Europe Standard Time" },
			{ "Europe/Paris","Romance Standard Time" },{ "Australia/Sydney","AUS Eastern Standard Time" },{ "Pacific/Auckland","New Zealand Standard Time" },
		};

		///<summary>For the tests: a zone given directly.</summary>
		public static WorkflowTime FromTimeZoneInfo(TimeZoneInfo timeZoneInfo,string zoneName) {
			return new WorkflowTime(timeZoneInfo,zoneName,true);
		}

		///<summary>The moment in the practice's zone, short date and time of the user's culture, "UTC" after it when the zone is not known; "" for none.
		///</summary>
		public string Format(DateTimeOffset? dateTimeOffset) {
			if(dateTimeOffset==null) {
				return "";
			}
			string text=FormatForEntry(dateTimeOffset.Value);
			return IsZoneKnown ? text : text+" UTC";
		}

		///<summary>The moment as a person types it back: the practice's wall-clock time, short date and time of the user's culture.</summary>
		public string FormatForEntry(DateTimeOffset dateTimeOffset) {
			DateTime dateTimeLocal=TimeZoneInfo.ConvertTime(dateTimeOffset,_timeZoneInfo).DateTime;
			return dateTimeLocal.ToString("g",CultureInfo.CurrentCulture);
		}

		///<summary>A date and time typed in the practice's zone (the user's culture), or null when it is not one, or falls in a gap of a clock change.
		///</summary>
		public DateTimeOffset? ParseEntry(string text) {
			if(!DateTime.TryParse(text,CultureInfo.CurrentCulture,DateTimeStyles.AllowWhiteSpaces,out DateTime dateTime)) {
				return null;
			}
			DateTime dateTimeWall=DateTime.SpecifyKind(dateTime,DateTimeKind.Unspecified);
			if(_timeZoneInfo.IsInvalidTime(dateTimeWall)) {
				return null;
			}
			return new DateTimeOffset(dateTimeWall,_timeZoneInfo.GetUtcOffset(dateTimeWall));
		}
	}
}

// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md, "Which day, and which note"): when a visit was recorded, as its
// job carries it. A recording can be sent days later, and its appointment can be moved meanwhile; the note is of the day it was recorded.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Text.Json;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static class VisitRecorded {
		///<summary>Of the job's place: the computer's date and time as the recording began, as the whole number 202612210905 (the API's keys are whole numbers).
		///</summary>
		public const string Key="DateTimeRecorded";
		private const string _format="yyyyMMddHHmm";

		public static long ToKey(DateTime dateTimeRecorded) {
			return long.Parse(dateTimeRecorded.ToString(_format,CultureInfo.InvariantCulture),CultureInfo.InvariantCulture);
		}

		///<summary>When the visit of a job was recorded, in the practice's time. A job that does not say, or says what cannot be (after it was sent, or a year
		///before), is taken as recorded when it was sent.</summary>
		public static DateTime Get(SpeechJob speechJob,TimeZoneInfo timeZoneInfo) {
			DateTime dateTimeSent=TimeZoneInfo.ConvertTime(speechJob.DateTimeCreated,timeZoneInfo).DateTime;
			if(speechJob.Place?.Keys?.ValueKind==JsonValueKind.Object && speechJob.Place.Keys.Value.TryGetProperty(Key,out JsonElement jsonElement)
				&& jsonElement.ValueKind==JsonValueKind.Number && jsonElement.TryGetInt64(out long value)
				&& DateTime.TryParseExact(value.ToString(CultureInfo.InvariantCulture),_format,CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTimeRecorded)
				&& dateTimeRecorded<=dateTimeSent.AddDays(1) && dateTimeRecorded>=dateTimeSent.AddYears(-1))//a day: the two computers' clocks can differ
			{
				return dateTimeRecorded;
			}
			return dateTimeSent;
		}
	}
}

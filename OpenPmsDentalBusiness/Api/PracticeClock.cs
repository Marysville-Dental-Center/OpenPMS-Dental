// API-CLOCK (docs/port-notes/API-CLOCK.md): the one place where a date and time of the program becomes one of the OpenPMS API, and back. The program and the practice's
// database keep the practice's wall clock, without a zone; the API takes and gives a moment, with an offset. The offset is that of the practice's time zone, which the API names
// when the session opens, never that of the computer: a computer may stand in another zone, or have the wrong one set.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>A moment that the program knows as one (now, a token's end) has its offset already, and does not come here. Stateless.</summary>
	public static class PracticeClock {
		public const string FORMAT="yyyy-MM-dd'T'HH:mm:sszzz";
		public const string TEXT_UNKNOWN="The time zone of the practice is not known on this computer, so times could be stored wrongly, and nothing was saved. Close the program and open it again. "
			+"If this comes again, tell the administrator: the OpenPMS API did not name the practice's time zone, or Windows on this computer does not know it.";
		///<summary>The program's schema has "no date" before this year.</summary>
		private const int YEAR_MIN=1880;

		///<summary>Tests only: the practice's time in place of what the API named. Null in the program.</summary>
		public static Func<ApiPracticeTime?>? FuncGetPracticeTimeOverride { get; set; }

		#region For the API
		///<summary>A date and time of the program for the API; null for none. Throws ApiException when the practice's zone is not known: a time stored wrongly is worse than one not stored.</summary>
		public static DateTimeOffset? ToApi(DateTime dateTime) {
			if(dateTime.Year<YEAR_MIN) {
				return null;
			}
			return ToMoment(dateTime,(GetPracticeTime(isOpening:true)??throw new ApiConfigurationException(TEXT_UNKNOWN)).TimeZone);
		}

		///<summary>The same as the text in a request.</summary>
		public static string? ToApiText(DateTime dateTime) {
			return ToApi(dateTime)?.ToString(FORMAT,CultureInfo.InvariantCulture);
		}

		///<summary>The same for what went through the API before the zone was asked for (e-mail, claims): with this computer's zone when the practice's is not known, as until now, so that nothing that worked
		///stops. ApiSignInSession has logged it.</summary>
		public static DateTimeOffset? ToApiOrByThisComputer(DateTime dateTime) {
			if(dateTime.Year<YEAR_MIN) {
				return null;
			}
			return ToMoment(dateTime,GetTimeZone());
		}

		///<summary>The practice's zone; this computer's when it is not known.</summary>
		public static TimeZoneInfo GetTimeZone() {
			return GetPracticeTime(isOpening:false)?.TimeZone??TimeZoneInfo.Local;
		}

		///<summary>The moment of a wall clock's time, by the zone's rule for that day, not for today. In the hour that comes twice when the clocks go back it is the first of the two; in the hour that is
		///skipped when they go forward, which no clock shows, .NET has the offset of the standard time, so it is the time one hour later. The API does the same with what the database holds.</summary>
		public static DateTimeOffset ToMoment(DateTime dateTimeWall,TimeZoneInfo timeZoneInfo) {
			DateTime dateTime=DateTime.SpecifyKind(dateTimeWall,DateTimeKind.Unspecified);
			TimeSpan timeSpanOffset=timeZoneInfo.IsAmbiguousTime(dateTime) ? timeZoneInfo.GetAmbiguousTimeOffsets(dateTime).Max() : timeZoneInfo.GetUtcOffset(dateTime);
			return new DateTimeOffset(dateTime,timeSpanOffset);
		}
		#endregion For the API

		#region From the API
		///<summary>A moment of the API as the program keeps and shows it: on the practice's clock; DateTime.MinValue for none. The API gives the practice's records with the practice's offset and its own
		///in UTC. When the zone is not known, the first are right as they are, and the others are shown in this computer's time.</summary>
		public static DateTime FromApi(DateTimeOffset? dateTimeOffset) {
			if(dateTimeOffset==null) {
				return DateTime.MinValue;
			}
			ApiPracticeTime? apiPracticeTime=GetPracticeTime(isOpening:false);
			if(apiPracticeTime!=null) {
				return apiPracticeTime.ToPractice(dateTimeOffset.Value);
			}
			return dateTimeOffset.Value.Offset==TimeSpan.Zero ? dateTimeOffset.Value.LocalDateTime : dateTimeOffset.Value.DateTime;
		}

		///<summary>Now by the server's clock, for a screen that was read through the API; by this computer's only while the server has not said it (ServerNow.GetNow asks for it then).</summary>
		public static DateTime GetNow() {
			return FromApi(ApiConnection.ServerClock.GetNow()??DateTimeOffset.UtcNow);
		}
		#endregion From the API

		///<summary>Null when it is not known. isOpening: a session is opened when none was yet, which can throw ApiException.</summary>
		private static ApiPracticeTime? GetPracticeTime(bool isOpening) {
			if(FuncGetPracticeTimeOverride!=null) {
				return FuncGetPracticeTimeOverride();
			}
			if(ApiRouting.FuncIsRoutedOverride!=null) {//tests, whose session has no capabilities
				return new ApiPracticeTime(TimeZoneInfo.Local,true);
			}
			ApiPracticeTime? apiPracticeTime=ApiConnection.GetPracticeTime();
			if(apiPracticeTime==null && isOpening) {
				ApiConnection.GetSession();
				apiPracticeTime=ApiConnection.GetPracticeTime();
			}
			return apiPracticeTime;
		}
	}
}

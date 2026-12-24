// MA-ROUTE-9 (docs/specs/openpms-api-mode.md, 3.5): how the Audit Trail's lines that the OpenPMS API writes show dates and amounts: as the program writes them itself on this
// computer, in its culture with the short date the program made of it (DateTimeOD.NormalizeApplicationShortDateFormat) and what the user set in Windows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	public static class ApiLogFormats {
		///<summary>createAuthSession's LogCulture: the .NET name, null for the invariant culture, which has none.</summary>
		public static string? GetName(CultureInfo cultureInfo) {
			return cultureInfo.Name=="" ? null : cultureInfo.Name;
		}

		///<summary>createAuthSession's LogFormat. A field longer than the API takes is left out, and is then as in en-US.</summary>
		public static AuthSessionLogFormat Make(CultureInfo cultureInfo) {
			DateTimeFormatInfo dateTimeFormatInfo=cultureInfo.DateTimeFormat;
			NumberFormatInfo numberFormatInfo=cultureInfo.NumberFormat;
			return new AuthSessionLogFormat {
				ShortDate=Limit(dateTimeFormatInfo.ShortDatePattern,80),
				ShortTime=Limit(dateTimeFormatInfo.ShortTimePattern,80),
				LongTime=Limit(dateTimeFormatInfo.LongTimePattern,80),
				DateSeparator=Limit(dateTimeFormatInfo.DateSeparator,10),
				TimeSeparator=Limit(dateTimeFormatInfo.TimeSeparator,10),
				AMDesignator=Limit(dateTimeFormatInfo.AMDesignator,20),
				PMDesignator=Limit(dateTimeFormatInfo.PMDesignator,20),
				CurrencySymbol=Limit(numberFormatInfo.CurrencySymbol,20),
				CurrencyDecimalDigits=Math.Min(numberFormatInfo.CurrencyDecimalDigits,9),
				CurrencyDecimalSeparator=Limit(numberFormatInfo.CurrencyDecimalSeparator,10),
				CurrencyGroupSeparator=Limit(numberFormatInfo.CurrencyGroupSeparator,10),
				CurrencyGroupSizes=GetSizes(numberFormatInfo.CurrencyGroupSizes),
				CurrencyPositivePattern=numberFormatInfo.CurrencyPositivePattern,
				CurrencyNegativePattern=numberFormatInfo.CurrencyNegativePattern,
				NumberDecimalSeparator=Limit(numberFormatInfo.NumberDecimalSeparator,10),
				NumberGroupSeparator=Limit(numberFormatInfo.NumberGroupSeparator,10),
				NumberGroupSizes=GetSizes(numberFormatInfo.NumberGroupSizes),
				NegativeSign=Limit(numberFormatInfo.NegativeSign,10),
			};
		}

		private static string? Limit(string text,int lengthMax) {
			return text.Length>lengthMax || text.Any(char.IsControl) ? null : text;
		}

		private static List<int> GetSizes(int[] arraySizes) {
			return arraySizes.Take(9).ToList();
		}
	}
}

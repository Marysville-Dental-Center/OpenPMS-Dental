// PII-MASK (docs/specs/private-fields-on-screens.md, section 2c): what has the look of a full date or of a Social Security number in a short text, where the patient's own values can't be had.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	///<summary>By shape alone. A date is one with day, month and year; a single year, a month with its year, a time, a tooth number, a measurement and a capture setting are none.</summary>
	public static class PrivateShapes {
		///<summary>3/17/1984, 17.03.84, 84-3-17, 1984-03-17.</summary>
		private static readonly Regex _regexDateSeparated=new Regex(@"(?<![0-9])(?<a>[0-9]{4}|[0-9]{1,2})(?<sep>[-/.])(?<b>[0-9]{1,2})\k<sep>(?<c>[0-9]{4}|[0-9]{1,2})(?![0-9])");
		///<summary>With blanks only when the year has four digits: tooth numbers are written so too.</summary>
		private static readonly Regex _regexDateBlanks=new Regex(@"(?<![0-9])(?:(?<a>[0-9]{1,2}) +(?<b>[0-9]{1,2}) +(?<c>[0-9]{4})|(?<a>[0-9]{4}) +(?<b>[0-9]{1,2}) +(?<c>[0-9]{1,2}))(?![0-9])");
		///<summary>19840317, 03171984, 031784.</summary>
		private static readonly Regex _regexDateRun=new Regex(@"(?<![0-9.,])(?:[0-9]{8}|[0-9]{6})(?![0-9]|[.,][0-9])");
		private static readonly string _month="(?:"+string.Join("|",new[] { CultureInfo.InvariantCulture,CultureInfo.CurrentCulture }.SelectMany(x => x.DateTimeFormat.MonthNames.Concat(x.DateTimeFormat.AbbreviatedMonthNames))
			.Append("Sept").Select(x => x.Trim('.')).Where(x => x.Length>2 && x.All(char.IsLetter)).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(x => x.Length).Select(Regex.Escape))+")";
		///<summary>A year of two digits is none when a unit follows: May 5, 14 mm.</summary>
		private const string YEAR=@"(?:[0-9]{4}|'?[0-9]{2}(?!\s*(?:mm|cm|kv|ma|mas|ms|sec|s|%)(?![a-z])))(?![0-9])";
		private const string DAY=@"[0-9]{1,2}(?:st|nd|rd|th)?";
		///<summary>Mar 17, 1984; March 17th 84; 17 March 1984; 17-Mar-84; 1984 Mar 17.</summary>
		private static readonly Regex _regexDateWords=new Regex(@"(?<![A-Za-z0-9])(?:"+_month+@"[ .,\-/]*"+DAY+@"[ .,\-/]+"+YEAR+"|"+DAY+@"[ .,\-/]*(?:of )?"+_month+@"[ .,\-/]*"+YEAR+@"|[0-9]{4}[ .,\-/]*"+_month+@"[ .,\-/]*[0-9]{1,2}(?![0-9]))",
			RegexOptions.IgnoreCase);
		private static readonly Regex _regexSsn=new Regex(@"(?<![0-9])[0-9]{3}(?<sep>[-. ]?)[0-9]{2}\k<sep>[0-9]{4}(?![0-9])");
		///<summary>The last four alone, with what stands for the others.</summary>
		private static readonly Regex _regexSsnLastFour=new Regex(@"(?<![A-Za-z])(?:SSN|SS ?#|SS ?No\.?|Social(?: Security)?(?: (?:Number|No\.?|#))?)[^A-Za-z0-9]{0,4}(?:[xX*#\-]{1,8})?(?<value>[0-9]{4})(?![0-9])",RegexOptions.IgnoreCase);

		public static string Mask(string text,bool isBirthdateHidden,bool isSsnHidden) {
			if(isSsnHidden) {
				text=_regexSsnLastFour.Replace(text,x => x.Value.Substring(0,x.Length-4)+"xxxx");
				text=_regexSsn.Replace(text,x => Regex.Replace(x.Value.Substring(0,x.Length-4),"[0-9]","x")+x.Value.Substring(x.Length-4));//a whole one as every screen shows it
			}
			if(isBirthdateHidden) {
				text=_regexDateSeparated.Replace(text,x => IsDate(x.Groups["a"].Value,x.Groups["b"].Value,x.Groups["c"].Value) ? Hide(x.Value) : x.Value);
				text=_regexDateBlanks.Replace(text,x => IsDate(x.Groups["a"].Value,x.Groups["b"].Value,x.Groups["c"].Value) ? Hide(x.Value) : x.Value);
				text=_regexDateRun.Replace(text,x => IsDateRun(x.Value) ? Hide(x.Value) : x.Value);
				text=_regexDateWords.Replace(text,x => Hide(x.Value));
			}
			return text;
		}

		private static string Hide(string text) {
			return Regex.Replace(text,@"[\p{L}0-9]","x");
		}

		///<summary>The year first or last, day and month in either order. A year has two digits or four.</summary>
		private static bool IsDate(string a,string b,string c) {
			return (IsYear(c) && IsDayAndMonth(a,b)) || (IsYear(a) && IsDayAndMonth(b,c));
		}

		private static bool IsYear(string text) {
			int year=int.Parse(text,CultureInfo.InvariantCulture);
			return text.Length==2 || (text.Length==4 && year>=1850 && year<=2100);
		}

		private static bool IsDayAndMonth(string text1,string text2) {
			if(text1.Length>2 || text2.Length>2) {
				return false;
			}
			int number1=int.Parse(text1,CultureInfo.InvariantCulture);
			int number2=int.Parse(text2,CultureInfo.InvariantCulture);
			return number1>=1 && number2>=1 && Math.Min(number1,number2)<=12 && Math.Max(number1,number2)<=31;
		}

		private static bool IsDateRun(string text) {
			int length=text.Length-4;//of the year
			return IsDate(text.Substring(0,2),text.Substring(2,2),text.Substring(4)) || IsDate(text.Substring(0,length),text.Substring(length,2),text.Substring(length+2));
		}
	}
}

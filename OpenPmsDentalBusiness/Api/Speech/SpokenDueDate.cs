// SCRIBE-6 (docs/specs/scribe-orders-documents-visits.md, section 1; docs/port-notes/SCRIBE-6.md): when a lab case is due, as it was said, into a date: a date, or what can be counted
// from today ("in ten days", "tomorrow", "Friday"). What can mean two days ("next Friday") gives none: staff read the words and enter the date.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static class SpokenDueDate {
		///<summary>A date later than this was misheard, or is no due date.</summary>
		public const int MaxDays=366;
		private static readonly string[] _arrayNumbers={ "zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen","fourteen","fifteen",
			"sixteen","seventeen","eighteen","nineteen","twenty" };
		private static readonly string[] _arrayMonths={ "january","february","march","april","may","june","july","august","september","october","november","december" };
		private static readonly string[] _arrayOrdinals={ "","first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth","eleventh","twelfth","thirteenth",
			"fourteenth","fifteenth","sixteenth","seventeenth","eighteenth","nineteenth","twentieth" };
		private static readonly HashSet<string> _hashSetFillers=new HashSet<string>(StringComparer.Ordinal) { "by","on","due","for","needed","the","back","of","about","please","it","is" };

		///<summary>The day meant, after today and within a year of it; null when the words do not say one without a doubt.</summary>
		public static DateTime? Read(string said,DateTime dateToday,CultureInfo cultureInfo) {
			DateTime? date=said.Length>80 ? null : ReadAny(said.Trim(),dateToday.Date,cultureInfo);
			return date==null || date.Value<=dateToday.Date || (date.Value-dateToday.Date).TotalDays>MaxDays ? null : date;
		}

		private static DateTime? ReadAny(string said,DateTime dateToday,CultureInfo cultureInfo) {
			if(DateTime.TryParseExact(said,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime date)
				|| DateTime.TryParseExact(said,"d",cultureInfo,DateTimeStyles.None,out date))
			{
				return date;
			}
			List<string> listWords=GetWords(said).FindAll(x => !_hashSetFillers.Contains(x));
			switch(string.Join(" ",listWords)) {
				case "": return null;
				case "tomorrow": return dateToday.AddDays(1);
				case "day after tomorrow": return dateToday.AddDays(2);
			}
			return ReadCount(listWords,dateToday)??ReadWeekday(listWords,dateToday)??ReadMonth(listWords,dateToday);
		}

		///<summary>Lower case, without punctuation.</summary>
		private static List<string> GetWords(string said) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(char c in said.ToLowerInvariant()) {
				stringBuilder.Append(char.IsLetterOrDigit(c) ? c : ' ');
			}
			return stringBuilder.ToString().Split(' ',StringSplitOptions.RemoveEmptyEntries).ToList();
		}

		private static int? GetNumber(string word) {
			if(word=="a" || word=="an") {
				return 1;
			}
			int index=Array.IndexOf(_arrayNumbers,word);
			if(index>0) {
				return index;
			}
			return int.TryParse(word,NumberStyles.None,CultureInfo.InvariantCulture,out int number) && number>0 && number<=MaxDays ? number : (int?)null;
		}

		///<summary>"In ten days", "two weeks from today", "a month". Not business days, whose count is the practice's.</summary>
		private static DateTime? ReadCount(List<string> listWords,DateTime dateToday) {
			List<string> listRest=listWords.SkipWhile(x => x=="in" || x=="within").ToList();
			string end=string.Join(" ",listRest.Skip(2));
			int? number=listRest.Count<2 ? null : GetNumber(listRest[0]);
			if(number==null || !(end=="" || end=="from now" || end=="from today")) {
				return null;
			}
			switch(listRest[1]) {
				case "day":
				case "days": return dateToday.AddDays(number.Value);
				case "week":
				case "weeks": return dateToday.AddDays(number.Value*7);
				case "month":
				case "months": return number>12 ? (DateTime?)null : dateToday.AddMonths(number.Value);
				default: return null;
			}
		}

		///<summary>"Friday", "this Friday": the next one. Said on a Friday it is today or in a week: none.</summary>
		private static DateTime? ReadWeekday(List<string> listWords,DateTime dateToday) {
			List<string> listRest=listWords.SkipWhile(x => x=="this").ToList();
			int dayOfWeek=listRest.Count!=1 ? -1 : Array.FindIndex(Enum.GetNames<DayOfWeek>(),x => string.Equals(x,listRest[0],StringComparison.OrdinalIgnoreCase));
			if(dayOfWeek<0) {
				return null;
			}
			int days=(dayOfWeek-(int)dateToday.DayOfWeek+7)%7;
			return days==0 ? (DateTime?)null : dateToday.AddDays(days);
		}

		///<summary>"January 5", "January fifth", "the fifth of January", with or without its year: the next such day.</summary>
		private static DateTime? ReadMonth(List<string> listWords,DateTime dateToday) {
			int indexMonth=listWords.FindIndex(x => Array.IndexOf(_arrayMonths,x)>=0);
			if(indexMonth<0) {
				return null;
			}
			int month=Array.IndexOf(_arrayMonths,listWords[indexMonth])+1;
			List<string> listRest=listWords.Where((x,i) => i!=indexMonth).ToList();
			int year=0;
			if(listRest.Count>1 && int.TryParse(listRest[^1],NumberStyles.None,CultureInfo.InvariantCulture,out int yearSaid) && yearSaid>=2000 && yearSaid<2200) {
				year=yearSaid;
				listRest.RemoveAt(listRest.Count-1);
			}
			int? day=ReadDay(listRest);
			if(day==null) {
				return null;
			}
			foreach(int yearTried in year==0 ? new[] { dateToday.Year,dateToday.Year+1 } : new[] { year }) {
				if(day<=DateTime.DaysInMonth(yearTried,month) && new DateTime(yearTried,month,day.Value)>dateToday) {
					return new DateTime(yearTried,month,day.Value);
				}
			}
			return null;
		}

		private static int? ReadDay(List<string> listWords) {
			if(listWords.Count==2 && (listWords[0]=="twenty" || listWords[0]=="thirty")) {//twenty first
				int unit=Array.IndexOf(_arrayOrdinals,listWords[1]);
				return unit>=1 && unit<=9 ? (listWords[0]=="twenty" ? 20 : 30)+unit : (int?)null;
			}
			if(listWords.Count!=1) {
				return null;
			}
			string word=listWords[0];
			int index=word=="thirtieth" ? 30 : Array.IndexOf(_arrayOrdinals,word);
			if(index>0) {
				return index;
			}
			string digits=word.Length>2 && new[] { "st","nd","rd","th" }.Contains(word[^2..]) ? word[..^2] : word;
			return int.TryParse(digits,NumberStyles.None,CultureInfo.InvariantCulture,out int day) && day>=1 && day<=31 ? day : (int?)null;
		}
	}
}

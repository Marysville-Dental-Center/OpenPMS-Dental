// PII-MASK (docs/specs/private-fields-on-screens.md, section 2a): the values of the persons that a message is about, wherever they stand in it. The text is read once and what looks like a number or a date is looked up, so that a batch of hundreds of
// persons takes no longer than one claim.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	public static partial class MessageTextShown {
		private static readonly string[] _arrayDateFormats=new[] { "MMddyyyy","yyyyMMdd","yyyy-MM-dd","yyyy/MM/dd","MM/dd/yyyy","M/d/yyyy","MM-dd-yyyy","M-d-yyyy","MM/dd/yy","M/d/yy","MM-dd-yy","M-d-yy","yy-MM-dd","MM.dd.yyyy","M.d.yyyy","MMddyy" };
		private static readonly Regex _regexDateDigits=new Regex(@"\G(?:[0-9]{1,4}(?<sep>[-/.])[0-9]{1,2}\k<sep>[0-9]{1,4}|[0-9]{8}|[0-9]{6})(?![0-9])");
		private static readonly Regex _regexDateWords=new Regex(@"\G(?:(?<month>[A-Za-z]{3,9})\.?[ -](?<day>[0-9]{1,2}),?[ -](?<year>[0-9]{4})|(?<day>[0-9]{1,2})[ -](?<month>[A-Za-z]{3,9})\.?,?[ -](?<year>[0-9]{4}))(?![0-9])");

		private static string MaskOwn(string shown,bool isBirthdateHidden,bool isSsnHidden,List<Patient>? listPatients) {
			//PLAIN-READS: a value that the API did not tell this user is fetched for the masking alone.
			listPatients=listPatients?.ConvertAll(x => OpenPmsDentalBusiness.Api.PatientsArea.PatientRows.WithHiddenValues(x,OpenPmsDentalBusiness.Api.PatientsArea.HiddenValuesFor.Masking)!);
			if(isSsnHidden) {
				shown=MaskOwnNumbers(shown,new HashSet<string>((listPatients??new List<Patient>()).Where(x => IsNineDigits(x.SSN??"")).Select(x => Strip(x.SSN!)),StringComparer.Ordinal));
			}
			if(isBirthdateHidden) {
				shown=MaskOwnDates(shown,new HashSet<DateTime>((listPatients??new List<Patient>()).Where(x => x.Birthdate.Year>1880).Select(x => x.Birthdate.Date)));
			}
			return shown;
		}

		///<summary>These values wherever they stand in the text, however they are written (HealthRecordShown).</summary>
		internal static string MaskValues(string text,HashSet<string> hashSetNumbers,HashSet<DateTime> hashSetDates) {
			return MaskOwnDates(MaskOwnNumbers(text,hashSetNumbers),hashSetDates);
		}

		///<summary>Also with dashes, points or spaces, and within other digits, as the fields of a CDAnet message have no separators.</summary>
		private static string MaskOwnNumbers(string text,HashSet<string> hashSetNumbers) {
			if(hashSetNumbers.Count==0) {
				return text;
			}
			StringBuilder stringBuilder=new StringBuilder(text);
			char[] arrayDigits=new char[9];
			for(int i=0;i<text.Length;i++) {
				int length=ReadNumber(text,i,arrayDigits);
				if(length==0 || !hashSetNumbers.Contains(new string(arrayDigits))) {
					continue;
				}
				for(int j=i;j<i+length-4;j++) {
					stringBuilder[j]=text[j]>='0' && text[j]<='9' ? 'x' : text[j];
				}
				i+=length-1;
			}
			return stringBuilder.ToString();
		}

		///<summary>The length of nine digits that begin here, with or without a separator after the third and the fifth. 0: none.</summary>
		private static int ReadNumber(string text,int idx,char[] arrayDigits) {
			int count=0;
			int i=idx;
			while(count<9) {
				if((count==3 || count==5) && i<text.Length && (text[i]=='-' || text[i]=='.' || text[i]==' ')) {
					i++;
				}
				if(i>=text.Length || text[i]<'0' || text[i]>'9') {
					return 0;
				}
				arrayDigits[count++]=text[i++];
			}
			return i-idx;
		}

		private static string MaskOwnDates(string text,HashSet<DateTime> hashSetDates) {
			if(hashSetDates.Count==0) {
				return text;
			}
			HashSet<string> hashSetWritten=new HashSet<string>(hashSetDates.SelectMany(x => _arrayDateFormats.Select(y => x.ToString(y,CultureInfo.InvariantCulture)).Append(x.ToShortDateString())),StringComparer.Ordinal);
			HashSet<string> hashSetYearFirst=new HashSet<string>(hashSetDates.Select(x => x.ToString("yyyyMMdd",CultureInfo.InvariantCulture)),StringComparer.Ordinal);
			StringBuilder stringBuilder=new StringBuilder(text);
			bool IsOwn(Match match) {
				if(!match.Success) {
					return false;
				}
				if(!match.Groups["month"].Success) {
					return hashSetWritten.Contains(match.Value);
				}
				return DateTime.TryParseExact(match.Groups["month"].Value+" "+match.Groups["day"].Value+" "+match.Groups["year"].Value,new[] { "MMM d yyyy","MMMM d yyyy","MMM dd yyyy","MMMM dd yyyy" },CultureInfo.InvariantCulture,
					DateTimeStyles.None,out DateTime date) && hashSetDates.Contains(date);
			}
			for(int i=0;i<text.Length;i++) {
				bool isDigit=text[i]>='0' && text[i]<='9';
				if(!isDigit && !IsLetter(text[i])) {
					continue;
				}
				int length=0;
				if(isDigit && i+8<=text.Length && hashSetYearFirst.Contains(text.Substring(i,8))) {
					length=8;//yyyyMMdd also within other digits
				}
				if(length==0 && isDigit && (i==0 || text[i-1]<'0' || text[i-1]>'9')) {
					Match match=_regexDateDigits.Match(text,i);
					length=IsOwn(match) ? match.Length : 0;
				}
				if(length==0 && (i==0 || !(IsLetter(text[i-1]) || (text[i-1]>='0' && text[i-1]<='9')))) {
					Match match=_regexDateWords.Match(text,i);
					length=IsOwn(match) ? match.Length : 0;
				}
				for(int j=i;j<i+length;j++) {
					stringBuilder[j]=char.IsLetterOrDigit(text[j]) ? 'x' : text[j];
				}
				i+=Math.Max(length,1)-1;
			}
			text=stringBuilder.ToString();
			//A short date of this computer that is written in another way, such as with spaces.
			foreach(string written in hashSetDates.Select(x => x.ToShortDateString()).Where(x => _regexDateDigits.Match(x).Length!=x.Length && text.IndexOf(x,StringComparison.Ordinal)>=0)) {
				text=text.Replace(written,MaskDate(written));
			}
			return text;
		}

		private static bool IsLetter(char character) {
			return (character>='A' && character<='Z') || (character>='a' && character<='z');
		}
	}
}

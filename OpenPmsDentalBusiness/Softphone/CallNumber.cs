// Click to call (CRM-3c, docs/specs/click-to-call.md, section 4): a stored phone number parsed into what the softphone dials, the extension
// sent as tones after the call connects, and the text shown to staff. A number is refused as a whole rather than guessed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Text;

namespace OpenPmsDentalBusiness.Softphone {
	///<summary>What a number belongs to: the words of the menu item and whether the dial prefix applies (not to an internal extension).</summary>
	public enum CallKind {
		Home,
		Work,
		Wireless,
		EmergencyContact,
		Other,
		Carrier,
		Referral,
		Pharmacy,
		Lab,
		Contact,
		Supplier,
		Employee,
		Clinic,
		///<summary>An internal extension (the employee's extension field): 2 to 6 digits, dialled as is, without the prefix.</summary>
		Extension,
	}

	///<summary>Why a number was refused. The reason never carries the number.</summary>
	public enum CallNumberProblem {
		None,
		Empty,
		TooLong,
		NotANumber,
		TooFewDigits,
		TooManyDigits,
		TwoNumbers,
	}

	///<summary>A stored number parsed for dialling (Parse). Immutable.</summary>
	public sealed class CallNumber {
		///<summary>The fewest digits of an outside number (a local number without its area code).</summary>
		public const int MinDigits=7;
		///<summary>The most digits of an outside number (E.164's longest).</summary>
		public const int MaxDigits=15;
		public const int MinExtensionDigits=1;
		public const int MaxExtensionDigits=8;
		public const int MinInternalDigits=2;
		public const int MaxInternalDigits=6;
		///<summary>Longer stored text is refused unread (the phone fields hold 30 characters; a note field more).</summary>
		public const int MaxTextLength=100;
		public const int MaxPrefixLength=8;
		///<summary>The tool tip and the disabled state's reason for a field without a number that can be called.</summary>
		public const string TextNoNumber="There is no number to call.";

		private CallNumber(bool isValid,string digits,string extension,string displayText,CallNumberProblem problem) {
			IsValid=isValid;
			Digits=digits;
			Extension=extension;
			DisplayText=displayText;
			Problem=problem;
		}

		public bool IsValid { get; }
		///<summary>What is dialled, without the prefix: the digits and a leading + (DialString.Normalize). "" when refused.</summary>
		public string Digits { get; }
		///<summary>The extension sent as tones after the call connects ("" for none).</summary>
		public string Extension { get; }
		///<summary>The number as stored, without the label or a note, and " ext. 45" after it: what staff see. "" when refused.</summary>
		public string DisplayText { get; }
		public CallNumberProblem Problem { get; }

		private static CallNumber Refuse(CallNumberProblem problem) {
			return new CallNumber(false,"","","",problem);
		}

		///<summary>Parses stored text (section 4): an extension at the end ("x", "ext", "ext.", "extension" or "#", then 1 to 8 digits) is split
		///off; the number is the first run of phone characters (digits, space, -, ., (, ), /, a leading +) holding 7 to 15 digits; text after it
		///that is not an extension is a note and ignored; text before it only when it is a label ending in ":" ("Hm:(555)555-0123"). Letters inside
		///the number, two numbers, too few or too many digits: refused. kind Extension: 2 to 6 digits only.</summary>
		public static CallNumber Parse(string? text,CallKind kind=CallKind.Other) {
			if(string.IsNullOrWhiteSpace(text)) {
				return Refuse(CallNumberProblem.Empty);
			}
			if(text.Length>MaxTextLength) {
				return Refuse(CallNumberProblem.TooLong);
			}
			string textTrimmed=text.Trim();
			if(kind==CallKind.Extension) {
				return ParseInternal(textTrimmed);
			}
			string extension=SplitExtension(ref textTrimmed);
			//The label before the number: everything before the first digit, + or (.
			int indexStart=-1;
			for(int i=0;i<textTrimmed.Length;i++) {
				char c=textTrimmed[i];
				if(IsDigit(c) || c=='+' || c=='(') {
					indexStart=i;
					break;
				}
			}
			if(indexStart<0) {
				return Refuse(CallNumberProblem.NotANumber);
			}
			string label=textTrimmed.Substring(0,indexStart).Trim();
			if(label!="" && !label.EndsWith(":",StringComparison.Ordinal)) {
				return Refuse(CallNumberProblem.NotANumber);//letters before the number that are not a label ("call after 5")
			}
			//The run of phone characters.
			int indexEnd=indexStart;
			while(indexEnd<textTrimmed.Length && IsPhoneCharacter(textTrimmed[indexEnd],indexEnd==indexStart)) {
				indexEnd++;
			}
			string run=textTrimmed.Substring(indexStart,indexEnd-indexStart);
			string rest=textTrimmed.Substring(indexEnd);
			//A note in brackets after the number ("555-0123 (mom)") leaves "(" and spaces at the run's end: they are not part of the number.
			string number=run.TrimEnd(' ','(','-','.','/','\t');
			if(rest.Length>0 && char.IsLetterOrDigit(rest[0]) && number.Length==run.Length) {
				return Refuse(CallNumberProblem.NotANumber);//a letter right after a digit ("555-01a23")
			}
			int countDigits=number.Count(IsDigit);
			if(countDigits<MinDigits) {
				return Refuse(CallNumberProblem.TooFewDigits);
			}
			if(countDigits>MaxDigits) {
				return Refuse(CallNumberProblem.TooManyDigits);
			}
			if(IsTwoNumbers(number) || CountLongestDigitRun(rest)>=MinDigits) {
				return Refuse(CallNumberProblem.TwoNumbers);
			}
			string? digits=DialString.Normalize(number);
			if(digits==null) {
				return Refuse(CallNumberProblem.NotANumber);
			}
			string display=number.Trim();
			if(extension!="") {
				display+=" ext. "+extension;
			}
			return new CallNumber(true,digits,extension,display,CallNumberProblem.None);
		}

		///<summary>An internal extension: 2 to 6 digits and nothing else.</summary>
		private static CallNumber ParseInternal(string text) {
			if(text.Length<MinInternalDigits || text.Length>MaxInternalDigits) {
				return Refuse(text.All(IsDigit) ? (text.Length<MinInternalDigits ? CallNumberProblem.TooFewDigits : CallNumberProblem.TooManyDigits)
					: CallNumberProblem.NotANumber);
			}
			if(!text.All(IsDigit)) {
				return Refuse(CallNumberProblem.NotANumber);
			}
			return new CallNumber(true,text,"",text,CallNumberProblem.None);
		}

		///<summary>Splits an extension off the end of text ("x45", " ext. 45", "extension 45", "#45") and returns it ("" when there is none).</summary>
		private static string SplitExtension(ref string text) {
			int indexEnd=text.Length;
			int indexDigits=indexEnd;
			while(indexDigits>0 && IsDigit(text[indexDigits-1])) {
				indexDigits--;
			}
			int countDigits=indexEnd-indexDigits;
			if(countDigits<MinExtensionDigits || countDigits>MaxExtensionDigits) {
				return "";
			}
			int indexMarker=indexDigits;
			while(indexMarker>0 && (text[indexMarker-1]==' ' || text[indexMarker-1]=='\t')) {
				indexMarker--;
			}
			string before=text.Substring(0,indexMarker);
			foreach(string marker in new[] { "extension","ext.","ext","x","#" }) {
				if(!before.EndsWith(marker,StringComparison.OrdinalIgnoreCase)) {
					continue;
				}
				int indexMarkerStart=before.Length-marker.Length;
				//A word marker stands alone: "ext" in "next" is not one; "x" right after a digit is ("555-0123x45").
				if(char.IsLetter(marker[0]) && indexMarkerStart>0 && char.IsLetter(before[indexMarkerStart-1])) {
					continue;
				}
				string extension=text.Substring(indexDigits);
				text=before.Substring(0,indexMarkerStart).TrimEnd();
				return extension;
			}
			return "";
		}

		///<summary>True when a space or / inside the run splits it into two parts that each hold a whole number ("555-0123 555-0199").</summary>
		private static bool IsTwoNumbers(string number) {
			int total=number.Count(IsDigit);
			int digitsBefore=0;
			for(int i=0;i<number.Length;i++) {
				char c=number[i];
				if(IsDigit(c)) {
					digitsBefore++;
					continue;
				}
				if((c==' ' || c=='/') && digitsBefore>=MinDigits && total-digitsBefore>=MinDigits) {
					return true;
				}
			}
			return false;
		}

		private static int CountLongestDigitRun(string text) {
			int longest=0;
			int count=0;
			foreach(char c in text) {
				if(IsDigit(c)) {
					count++;
					longest=Math.Max(longest,count);
				}
				else if(c!='-' && c!='.' && c!=' ' && c!='(' && c!=')') {
					count=0;
				}
			}
			return longest;
		}

		private static bool IsDigit(char c) {
			return c>='0' && c<='9';
		}

		private static bool IsPhoneCharacter(char c,bool isFirst) {
			return IsDigit(c) || c==' ' || c=='-' || c=='.' || c=='(' || c==')' || c=='/' || c=='+' && isFirst;
		}

		#region Prefix
		///<summary>A dial prefix: 0 to 8 characters (the API's limit) of digits, * and #.</summary>
		public static bool IsValidPrefix(string? prefix) {
			return prefix!=null && prefix.Length<=MaxPrefixLength && prefix.All(x => IsDigit(x) || x=='*' || x=='#');
		}

		///<summary>What is dialled for digits (from Parse): the prefix in front, except for an internal extension and a number that starts with +
		///(dialled as stored; the phone system's dial plan routes it). A prefix that is not valid is never applied.</summary>
		///<summary>A number typed in the softphone window (CRM-3b, owner 2026-11-30: "Don't double it"): when it starts with the workstation's dial
		///prefix, is longer than a normal number (not 7 or 10 digits, nor 11 starting with 1, nor starting with +), and what follows the prefix
		///parses as a complete number (Parse), the prefix is removed, so the API's dial string adds it once. Otherwise, and without a prefix, the
		///digits are returned as typed.</summary>
		public static string RemoveTypedPrefix(string digits,string? prefix) {
			digits??="";
			if(string.IsNullOrEmpty(prefix) || !IsValidPrefix(prefix) || !digits.StartsWith(prefix,StringComparison.Ordinal) || IsNormalLength(digits)) {
				return digits;
			}
			string rest=digits.Substring(prefix.Length);
			CallNumber callNumber=Parse(rest);
			if(!callNumber.IsValid || callNumber.Extension!="" || callNumber.Digits!=rest) {
				return digits;
			}
			return rest;
		}

		///<summary>The lengths a number has without a prefix: 7 or 10 digits, 11 starting with 1, or any number written with +.</summary>
		private static bool IsNormalLength(string digits) {
			return digits.StartsWith("+",StringComparison.Ordinal) || digits.Length==7 || digits.Length==10
				|| digits.Length==11 && digits.StartsWith("1",StringComparison.Ordinal);
		}

		public static string ApplyPrefix(string digits,string? prefix,CallKind kind) {
			if(string.IsNullOrEmpty(prefix) || !IsValidPrefix(prefix) || kind==CallKind.Extension || digits.StartsWith("+",StringComparison.Ordinal)) {
				return digits;
			}
			return prefix+digits;
		}
		#endregion Prefix

		#region Words
		///<summary>The word of the kind in a menu item ("Call Home ..."); "" for the kinds whose item says only the number.</summary>
		public static string GetKindWord(CallKind kind) {
			switch(kind) {
				case CallKind.Home:
					return "Home";
				case CallKind.Work:
					return "Work";
				case CallKind.Wireless:
					return "Wireless";
				case CallKind.EmergencyContact:
					return "Emergency contact";
				case CallKind.Extension:
					return "extension";
				default:
					return "";
			}
		}

		///<summary>"Call Home (555)555-0123 ext. 45": the menu item and the tool tip's text for a number.</summary>
		public static string GetCallText(CallKind kind,string displayText) {
			StringBuilder stringBuilder=new StringBuilder("Call ");
			string word=GetKindWord(kind);
			if(word!="") {
				stringBuilder.Append(word).Append(' ');
			}
			stringBuilder.Append(displayText);
			return stringBuilder.ToString();
		}
		#endregion Words
	}
}

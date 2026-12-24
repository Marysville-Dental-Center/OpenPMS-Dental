// A card number as the program keeps and shows it: twelve X's and the last four digits, never the whole number (BUGS-LEDGER-2; docs/specs/api-ledger.md, section 9, bugs 55 and 56).
// The one place for this rule: saved cards, payment notes, the Audit Trail, statements and what the windows show all use it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;

namespace OpenPmsDentalBusiness.VendorDirect {
	///<summary>Masks card numbers. A text that is not a whole number (masked already, a processor's text, a short bank account) is left as it is.</summary>
	public static class CardNumberMask {
		///<summary>The fewest digits of a card number.</summary>
		public const int MinDigits=12;
		///<summary>The most digits of a card number.</summary>
		public const int MaxDigits=19;
		private const string MASKED="XXXXXXXXXXXX";
		private const string ACCOUNT="ACCOUNT";

		private static string GetDigits(string? text) {
			return new string((text??"").Where(char.IsAsciiDigit).ToArray());
		}

		///<summary>True when text holds a whole card number: 12 to 19 digits, whatever stands between or before them. A masked number has fewer.</summary>
		public static bool IsWholeNumber(string? text) {
			int countDigits=GetDigits(text).Length;
			return countDigits>=MinDigits && countDigits<=MaxDigits;
		}

		///<summary>True when text has more digits than a card number: a number typed with its expiration date or security code behind it. Which digits are the number is not known.</summary>
		public static bool IsTooLong(string? text) {
			return GetDigits(text).Length>MaxDigits;
		}

		///<summary>A whole card number as twelve X's and its last four digits; digits beyond a card number as X's alone; every other text as it is.</summary>
		public static string Mask(string? text) {
			string digits=GetDigits(text);
			if(digits.Length<MinDigits) {
				return text??"";
			}
			return MASKED+(digits.Length>MaxDigits ? "XXXX" : digits.Substring(digits.Length-4));
		}

		///<summary>True when Mask changes it: a whole card number, or more digits than one has.</summary>
		public static bool GetIsNumberToMask(string? text) {
			return IsWholeNumber(text) || IsTooLong(text);
		}

		///<summary>What stands in a text where a saved card's token was.</summary>
		public const string Removed="(not kept)";
		private const string XCHARGE_TOKEN="XCACCOUNTID=";

		///<summary>One line of a processor's answer or of a payment's note: the number of a line "ACCOUNT=" or "ACCOUNT:" is masked, and X-Charge's token of the card ("XCACCOUNTID=") is taken out; every
		///other line is left as it is.</summary>
		public static string MaskLine(string? line) {
			if(line!=null && line.Length>XCHARGE_TOKEN.Length && line.StartsWith(XCHARGE_TOKEN,StringComparison.Ordinal)) {
				return XCHARGE_TOKEN+Removed;
			}
			if(line==null || !line.StartsWith(ACCOUNT,StringComparison.OrdinalIgnoreCase) || line.Length<=ACCOUNT.Length || (line[ACCOUNT.Length]!='=' && line[ACCOUNT.Length]!=':')) {
				return line??"";
			}
			string number=line.Substring(ACCOUNT.Length+1);
			if(!IsWholeNumber(number) && !IsTooLong(number)) {
				return line;
			}
			return line.Substring(0,ACCOUNT.Length+1)+(number.StartsWith(' ') ? " " : "")+Mask(number);
		}

		///<summary>True when both are the same card as far as a masked number tells: the same last four digits, or the same text.</summary>
		public static bool IsSameNumber(string? number1,string? number2) {
			string masked1=Mask(number1).Trim();
			string masked2=Mask(number2).Trim();
			if(masked1==masked2) {
				return true;
			}
			return masked1.Length>4 && masked2.Length>4 && masked1.Substring(masked1.Length-4).All(char.IsAsciiDigit) && masked1.Substring(masked1.Length-4)==masked2.Substring(masked2.Length-4);
		}
	}
}

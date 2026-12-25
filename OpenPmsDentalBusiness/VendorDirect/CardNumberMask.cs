// A card number as the program keeps and shows it: twelve X's and the last four digits, never the whole number (BUGS-LEDGER-2; docs/specs/api-ledger.md, section 9, bugs 55 and 56).
// The one place for this rule: saved cards, payment notes, the Audit Trail, statements and what the windows show all use it. A card number that people type into a note is found and masked
// here too (section 9, number 77).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.VendorDirect {
	///<summary>A text was not read to its end for card numbers. It must not be stored or sent then: a card number could be in it. The program shows the message and keeps running, with the window as it is
	///(ProgramEntry).</summary>
	public sealed class CardNumberCheckException:ApplicationException {
		public CardNumberCheckException()
			:base(Lans.g("CardNumberMask","This text is too long to be checked for card numbers, so nothing was saved. Shorten the note and save again."))
		{
		}
	}

	///<summary>Masks card numbers. A text that is not a whole number (masked already, a processor's text, a short bank account) is left as it is.</summary>
	public static class CardNumberMask {
		///<summary>The fewest digits of a card number.</summary>
		public const int MinDigits=12;
		///<summary>The most digits of a card number.</summary>
		public const int MaxDigits=19;
		private const string MASKED="XXXXXXXXXXXX";
		private const string ACCOUNT="ACCOUNT";

		///<summary>The longest that one search in a text may take. The searches read a text once from its beginning to its end, so none should ever get there.</summary>
		internal static readonly TimeSpan TimeMax=TimeSpan.FromSeconds(5);

		///<summary>Throws CardNumberCheckException when a search took too long.</summary>
		internal static T Check<T>(Func<T> func) {
			try {
				return func();
			}
			catch(RegexMatchTimeoutException) {//it holds the text, so it goes no further
				throw new CardNumberCheckException();
			}
		}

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

		///<summary>True when 12 to 19 digits in a row, anywhere in the text and spaces and dashes aside, have a check digit that is right: what the OpenPMS API takes for a card number where none may
		///be. Wider than MaskText, for a number that the program can choose anew.</summary>
		public static bool HasCardLikeNumber(string? text) {
			foreach(Match match in Regex.Matches(text??"","[0-9](?:[ -]*[0-9])*",RegexOptions.CultureInvariant)) {
				string digits=GetDigits(match.Value);
				for(int first=0;first+MinDigits<=digits.Length;first++) {
					for(int length=MinDigits;length<=MaxDigits && first+length<=digits.Length;length++) {
						if(IsCheckDigitRight(digits.Substring(first,length))) {
							return true;
						}
					}
				}
			}
			return false;
		}

		///<summary>True for a number that MaskText masked: ten X's or more and what is left.</summary>
		public static bool GetIsMasked(string? number) {
			return (number??"").StartsWith("XXXXXXXXXX",StringComparison.Ordinal);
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

		#region Card numbers in a text (api-ledger.md, section 9, number 77)
		///<summary>The fewest digits of the companies' numbers: Diners Club's.</summary>
		private const int DIGITS_MIN_COMPANY=14;
		private const string _separator="[ -]{1,3}";
		///<summary>Groups of digits, up to three spaces or dashes between two of them.</summary>
		private static readonly Regex _regexRow=new Regex("[0-9]+(?:"+_separator+"[0-9]+)*",RegexOptions.CultureInvariant,TimeMax);
		private static readonly Regex _regexDigits=new Regex("[0-9]+",RegexOptions.CultureInvariant,TimeMax);
		///<summary>The security code after a word for it. The longer code first, each its own pass, as the fork step for older notes does it (2026122420).</summary>
		private static readonly Regex[] _arrayRegexCodes=new[] { 4,3 }.Select(x => new Regex("(?<![A-Za-z0-9_])((?:cvv2?|cvc2?|cid|security code)[^A-Za-z0-9\\r\\n]{0,5})[0-9]{"+x+"}(?![0-9])",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeMax)).ToArray();
		///<summary>The security code of three digits and of four behind a card number and its expiration with a slash (05/30, 5/2030), from the end of the number. A postal code of five may follow it; other
		///digits, and a point with digits (an amount), say that it is none.</summary>
		private static readonly Regex[] _arrayRegexCodesBehindSlash=new[] { 3,4 }.Select(x => new Regex("\\G"+_separator+"(?:0?[1-9]|1[0-2])/(?:[0-9]{4}|[0-9]{2})"+_separator
			+"([0-9]{"+x+"})(?:"+_separator+"[0-9]{5})?(?![ -]{0,3}[0-9]|\\.[0-9])",RegexOptions.CultureInvariant,TimeMax)).ToArray();
		///<summary>How the companies group their numbers.</summary>
		private static readonly int[][] _arrayGroupings={ new[] { 4,4,4,4 },new[] { 4,4,4,4,3 },new[] { 4,6,5 },new[] { 4,6,4 } };

		///<summary>A text that people or a processor wrote, with every whole card number in it masked (each digit an X, the last four stay) and the security code beside such a number too (***).
		///Everything else stays as it is: dates, telephone numbers, amounts, expirations, postal codes. A card number has a company's first digits, that company's length and a check digit that is
		///right, and is one group of digits or grouped as the company does it. arrayExempt are numbers that stay whatever they look like: a transaction's own, by which a void finds it. The OpenPMS
		///API has the same rule. Masking a masked text changes nothing.</summary>
		public static string MaskText(string? text,params string?[] arrayExempt) {
			return Check(() => MaskText(text,Array.Empty<(int First,int Length)>(),arrayExempt));
		}

		///<summary>The same; what stands at these places of the text stays as well.</summary>
		internal static string MaskText(string? text,IEnumerable<(int First,int Length)> listPlacesExempt,IEnumerable<string?> listNumbersExempt) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			char[] arrayRead=text.ToCharArray();//what is read: an exempt number has no digits here
			void setExempt(int first,int length) {
				for(int i=first;i<first+length;i++) {
					arrayRead[i]=char.IsAsciiDigit(arrayRead[i]) ? 'x' : arrayRead[i];
				}
			}
			foreach((int first,int length) in listPlacesExempt) {
				setExempt(first,length);
			}
			foreach(string exempt in listNumbersExempt.Select(x => (x??"").Trim()).Where(x => x.Count(char.IsAsciiDigit)>=DIGITS_MIN_COMPANY)) {//A shorter one is no card, and could be a part of one.
				//the whole number, also where it is written in groups
				string pattern="(?<![0-9])"+Regex.Replace(Regex.Escape(exempt),"([0-9])(?=[0-9])","$1[ -]{0,3}")+"(?![0-9])";
				foreach(Match match in Regex.Matches(text,pattern,RegexOptions.CultureInvariant,TimeMax)) {
					setExempt(match.Index,match.Length);
				}
			}
			char[] arrayResult=text.ToCharArray();
			bool hasCard=false;
			string read=new string(arrayRead);
			foreach(Match match in _regexRow.Matches(read)) {
				hasCard|=new DigitRow(match,read,arrayResult).MaskCards();
			}
			if(!hasCard) {
				return text;
			}
			string result=new string(arrayResult);
			foreach(Regex regex in _arrayRegexCodes) {
				result=regex.Replace(result,x => x.Groups[1].Value+new string('*',x.Length-x.Groups[1].Length));
			}
			return result;
		}

		///<summary>The lengths of the card numbers that begin like this; empty when no company's do.</summary>
		private static int[] GetLengths(string digits) {
			int first(int count) => digits.Length<count ? -1 : int.Parse(digits.Substring(0,count),NumberStyles.None,CultureInfo.InvariantCulture);
			int first2=first(2);
			int first3=first(3);
			int first4=first(4);
			if(digits[0]=='4' || first4==6011 || (first3>=644 && first3<=649) || first2==65 || first2==62) {//Visa, Discover, UnionPay
				return new[] { 16,19 };
			}
			if((first2>=51 && first2<=55) || (first4>=2221 && first4<=2720) || (first4>=3528 && first4<=3589)) {//Mastercard, JCB
				return new[] { 16 };
			}
			if(first2==34 || first2==37) {//American Express
				return new[] { 15 };
			}
			return (first3>=300 && first3<=305) || first2==36 || first2==38 || first2==39 ? new[] { 14 } : Array.Empty<int>();//Diners Club
		}

		private static bool IsCheckDigitRight(string digits) {
			int sum=0;
			for(int i=0;i<digits.Length;i++) {
				int digit=digits[digits.Length-1-i]-'0';
				sum+=i%2==0 ? digit : digit>4 ? digit*2-9 : digit*2;
			}
			return sum%10==0;
		}

		private static bool IsMonth(string digits) {
			return digits.Length==2 && string.CompareOrdinal(digits,"01")>=0 && string.CompareOrdinal(digits,"12")<=0;
		}

		///<summary>MMYY or MM20YY.</summary>
		private static bool IsExpiration(string digits) {
			return (digits.Length==4 || (digits.Length==6 && digits.Substring(2,2)=="20")) && IsMonth(digits.Substring(0,2));
		}

		///<summary>One row of digits in a text.</summary>
		private sealed class DigitRow {
			private readonly string _read;
			private readonly char[] _arrayResult;
			///<summary>The row's digits alone.</summary>
			private readonly string _digits;
			///<summary>Where each of them is in the text.</summary>
			private readonly List<int> _listPositions=new List<int>();
			///<summary>The groups, by the numbers of their digits: the first, and the one after the last.</summary>
			private readonly List<(int First,int End)> _listGroups=new List<(int First,int End)>();

			public DigitRow(Match match,string read,char[] arrayResult) {
				_read=read;
				_arrayResult=arrayResult;
				foreach(Match matchGroup in _regexDigits.Matches(match.Value)) {
					_listGroups.Add((_listPositions.Count,_listPositions.Count+matchGroup.Length));
					_listPositions.AddRange(Enumerable.Range(match.Index+matchGroup.Index,matchGroup.Length));
				}
				_digits=new string(_listPositions.Select(x => read[x]).ToArray());
			}

			///<summary>Masks the cards of the row, and a code that ends it. False when there is no card.</summary>
			public bool MaskCards() {
				bool hasCard=false;
				int idx=0;
				while(idx<_listGroups.Count) {
					int first=_listGroups[idx].First;
					int[] arrayLengths=GetLengths(_digits.Substring(first,Math.Min(4,_digits.Length-first)));
					int length=Array.Find(arrayLengths,x => IsCard(idx,x));
					if(length==0) {
						idx++;
						continue;
					}
					hasCard=true;
					Write(first,first+length-4,'X');
					int end=first+length;
					if(length==16 && arrayLengths.Contains(19) && IsCard(idx,19)) {//Both are right: the three behind the 16 are a code or the number's end.
						Write(end,end+3,'*');
						end+=3;
					}
					MaskCode(idx,end,GetCodeLength(length));
					while(idx<_listGroups.Count && _listGroups[idx].First<end) {
						idx++;
					}
				}
				return hasCard;
			}

			private static int GetCodeLength(int length) {
				return length==15 ? 4 : 3;
			}

			///<summary>True when a card number of this length begins with the group: the whole group or its beginning, or the company's groups.</summary>
			private bool IsCard(int idxGroup,int length) {
				(int first,int end)=_listGroups[idxGroup];
				if(first+length>_digits.Length || !IsCheckDigitRight(_digits.Substring(first,length))) {
					return false;
				}
				if(first+length<=end) {
					return IsBehindCard(_digits.Substring(first+length,end-first-length),GetCodeLength(length));
				}
				if(IsBehindMask(_listPositions[first])) {//The last digits of a number that is masked begin no other.
					return false;
				}
				return _arrayGroupings.Any(x => x.Sum()==length && _listGroups.Skip(idxGroup).Take(x.Length).Select(y => y.End-y.First).SequenceEqual(x));
			}

			///<summary>True when ten X's or more stand before the position, spaces and dashes aside: the shortest masked number has ten. Fewer are letters that somebody typed.</summary>
			private bool IsBehindMask(int position) {
				int count=0;
				for(int i=position-1;i>=0 && (_read[i]=='X' || _read[i]==' ' || _read[i]=='-');i--) {
					count+=_read[i]=='X' ? 1 : 0;
				}
				return count>=10;
			}

			///<summary>What may follow a card number in its own group of digits: nothing, an expiration, a code, or both.</summary>
			private static bool IsBehindCard(string digits,int lengthCode) {
				return digits=="" || digits.Length==lengthCode || IsExpiration(digits)
					|| (digits.Length>lengthCode && IsExpiration(digits.Substring(0,digits.Length-lengthCode)));
			}

			///<summary>Masks the security code behind a card number: the row's last group after the number and its expiration, if there is one. After an expiration a postal code may follow it. A
			///group that an amount begins with is none.</summary>
			private void MaskCode(int idxGroup,int end,int lengthCode) {
				Match matchBehindSlash=_arrayRegexCodesBehindSlash[lengthCode-3].Match(_read,_listPositions[end-1]+1);
				if(matchBehindSlash.Success) {//The slash ends the row, so the code is in the next one.
					Array.Fill(_arrayResult,'*',matchBehindSlash.Groups[1].Index,lengthCode);
					return;
				}
				//An expiration in two groups, a code and a postal code are four: five say that more follows.
				List<(int First,int End)> listGroupsBehind=_listGroups.Skip(idxGroup).Where(x => x.End>end).Take(5).ToList();
				List<(int First,int End)> listParts=listGroupsBehind.ConvertAll(x => (Math.Max(x.First,end),x.End));
				if(listParts.Count==0) {
					return;
				}
				string part=Get(listParts[0]);
				bool isGlued=listGroupsBehind[0].First<end;
				int idxCode;
				if(IsExpiration(part)) {
					idxCode=1;
				}
				else if(isGlued && part.Length>lengthCode && IsExpiration(part.Substring(0,part.Length-lengthCode))) {
					listParts[0]=(listParts[0].End-lengthCode,listParts[0].End);
					idxCode=0;
				}
				else if(IsMonth(part) && listParts.Count>1 && (Get(listParts[1]).Length==2 || Get(listParts[1]).Length==4)) {
					idxCode=2;
				}
				else {
					if((listParts.Count==1 || isGlued) && part.Length==lengthCode && !IsAmount(listParts[0])) {
						Write(listParts[0].First,listParts[0].End,'*');
					}
					return;
				}
				int countBehind=listParts.Count-idxCode-1;
				if(countBehind<0 || countBehind>1 || Get(listParts[idxCode]).Length!=lengthCode || (countBehind==1 && Get(listParts[idxCode+1]).Length!=5) || IsAmount(listParts[listParts.Count-1])) {
					return;
				}
				Write(listParts[idxCode].First,listParts[idxCode].End,'*');
			}

			private string Get((int First,int End) part) {
				return _digits.Substring(part.First,part.End-part.First);
			}

			///<summary>True when a point and digits follow.</summary>
			private bool IsAmount((int First,int End) part) {
				int position=_listPositions[part.End-1]+1;
				return position+1<_read.Length && _read[position]=='.' && char.IsAsciiDigit(_read[position+1]);
			}

			private void Write(int first,int end,char mask) {
				for(int i=first;i<end;i++) {
					_arrayResult[_listPositions[i]]=mask;
				}
			}
		}
		#endregion Card numbers in a text
	}
}

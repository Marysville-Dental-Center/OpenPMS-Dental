// PII-MASK (docs/specs/private-fields-on-screens.md): the text of an electronic message or a report as a window shows it. What is stored, saved as a file or printed is the text itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	///<summary>Masks Social Security numbers and birth dates in X12 (Raw Message, Send Claims' history, eligibility) and HL7 messages by their fields, and in every other text by pattern: whoever sends claims must be able to read
	///why one was refused, so a text is never withheld. By the rights alone, as in the Audit Trail: there is no View.</summary>
	public static class MessageTextShown {
		private const string NINE_DIGITS=@"(?:(?<=SSN)|(?<![A-Za-z0-9]))\d{3}[- ]?\d{2}[- ]?\d{4}(?![0-9])";
		private const string WORDS_SSN=@"(?<![A-Za-z])(?:SSN|SS ?#|SS ?NO(?![A-Za-z])|SOC(?:IAL)? SEC|SOCIAL|(?:SUBSCRIBER|SUBSCR|MEMBER|MBR|INSURED|POLICYHOLDER|PATIENT)(?:'?S)?[ _.-]*(?:ID|NO(?![A-Za-z])|NUM|#))";
		private const string WORDS_BIRTH=@"(?<![A-Za-z])(?:PATIENT|SUBSCRIBER|MEMBER|INSURED)?(?:DOB(?![A-Za-z])|D\.O\.B|BIRTH|BORN)";
		private const string MONTH=@"(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC)[A-Z]*\.?";
		private const string DATE=@"(?:\d{1,4}(?<sep>[-/.])\d{1,2}\k<sep>\d{1,4}|\d{8}|\d{6}|"+MONTH+@"[ -]\d{1,2},?[ -]\d{4}|\d{1,2}[ -]"+MONTH+@"[ -]\d{4})(?![0-9])";
		private static readonly Regex _regexDashed=new Regex(@"(?<![0-9])\d{3}-\d{2}-\d{4}(?![0-9])");
		///<summary>After the word on the same line, unless another number or date is named in between.</summary>
		private static readonly Regex _regexSsnAfterWord=new Regex(WORDS_SSN+@"(?:(?!CLAIM|BATCH|CONTROL|TRACE|CHECK|REFERENCE|PAYER|PROVIDER|NPI|TAX|ZIP|PHONE|CARRIER|GROUP|SERVICE)[^0-9\r\n]){0,40}?(?<value>"+NINE_DIGITS+")",RegexOptions.IgnoreCase);
		private static readonly Regex _regexDateAfterWord=new Regex(WORDS_BIRTH+@"(?:(?!SERVICE|DOS|RECEIVED|PROCESSED|SENT|ENTERED|EFFECTIVE|CLAIM|PAID)[^0-9\r\n]){0,40}?(?<value>"+DATE+")",RegexOptions.IgnoreCase);
		private static readonly Regex _regexWordSsn=new Regex(WORDS_SSN+"[A-Za-z]*",RegexOptions.IgnoreCase);
		private static readonly Regex _regexWordBirth=new Regex(WORDS_BIRTH+"[A-Za-z]*(?: DATE)?",RegexOptions.IgnoreCase);
		private static readonly Regex _regexNineDigits=new Regex("(?<value>"+NINE_DIGITS+")");
		private static readonly Regex _regexDate=new Regex("(?<![0-9])(?<value>"+DATE+")",RegexOptions.IgnoreCase);
		///<summary>Of an X12 message that is not whole: its segments still say what follows.</summary>
		private static readonly Regex _regexX12Ssn=new Regex(@"(?<![A-Za-z0-9])(?:34|SY)[^A-Za-z0-9\s]\s*(?<value>"+NINE_DIGITS+")");
		private static readonly Regex _regexX12Birth=new Regex(@"(?<![A-Za-z0-9])DMG[^A-Za-z0-9\s]D8[^A-Za-z0-9\s]\s*(?<value>\d{8})");
		private static readonly Regex _regexX12Segment=new Regex(@"(?<![A-Za-z0-9])(?:ISA|NM1|REF|DMG)[^A-Za-z0-9\s]");
		///<summary>Fields of HL7 2.x that hold a birth date, and those that hold a Social Security number: of the patient, the insured, the guarantor and the next of kin.</summary>
		private static readonly Dictionary<string,int> _dictHl7Birth=new Dictionary<string,int> { ["PID"]=7,["IN1"]=18,["GT1"]=8,["NK1"]=16 };
		private static readonly Dictionary<string,int> _dictHl7Ssn=new Dictionary<string,int> { ["PID"]=19,["IN1"]=49,["IN2"]=2,["GT1"]=12,["NK1"]=37 };

		///<summary>A birth date that was read out of a message, for this user: by the right alone, as the message itself.</summary>
		public static string GetBirthdateShown(string birthdate) {
			return Security.IsAuthorized(EnumPermType.PatientDOBView,true) ? birthdate : Regex.Replace(birthdate,"[0-9]","x");
		}

		///<summary>The text for this user.</summary>
		public static string GetShown(string? text) {
			return GetShown(text,null);
		}

		///<summary>With the transaction, the patient's and the subscribers' own values are masked wherever they stand. An acknowledgment of a batch names no patient: give the claim's transaction.</summary>
		public static string GetShown(string? text,Etrans? etrans) {
			bool isBirthdateHidden=!Security.IsAuthorized(EnumPermType.PatientDOBView,true);
			bool isSsnHidden=!Security.IsAuthorized(EnumPermType.PatientSSNView,true);
			if(string.IsNullOrWhiteSpace(text) || (!isBirthdateHidden && !isSsnHidden)) {
				return text??"";
			}
			return GetShown(text,isBirthdateHidden,isSsnHidden,etrans==null ? null : GetPatients(etrans));
		}

		public static string GetShown(string? text,bool isBirthdateHidden,bool isSsnHidden,List<Patient>? listPatients=null) {
			if(string.IsNullOrWhiteSpace(text) || (!isBirthdateHidden && !isSsnHidden)) {
				return text??"";
			}
			//As it is, else without line breaks: some senders wrap a message at 80 characters, in the middle of a value.
			string shown=MaskX12(text!,isBirthdateHidden,isSsnHidden)??MaskX12(text!.Replace("\r","").Replace("\n",""),isBirthdateHidden,isSsnHidden)
				??MaskByPattern(MaskHl7(text!,isBirthdateHidden,isSsnHidden),isBirthdateHidden,isSsnHidden);
			foreach(Patient patient in listPatients??new List<Patient>()) {
				if(isSsnHidden && IsNineDigits(patient.SSN??"")) {
					shown=ReplaceNumber(shown,Strip(patient.SSN!));
				}
				if(isBirthdateHidden && patient.Birthdate.Year>1880) {
					shown=ReplaceBirthdate(shown,patient.Birthdate);
				}
			}
			return shown;
		}

		///<summary>The message that places an account with a collection agency (TsiMsgConstructor.GeneratePlacement): its fields are named by the header. Every other message to the agency has neither value.</summary>
		public static string GetPlacementShown(string? text) {
			return GetPlacementShown(text,!Security.IsAuthorized(EnumPermType.PatientDOBView,true),!Security.IsAuthorized(EnumPermType.PatientSSNView,true));
		}

		public static string GetPlacementShown(string? text,bool isBirthdateHidden,bool isSsnHidden) {
			string[] arrayFields=(text??"").Split('|');
			string[] arrayNames=TsiMsgConstructor.GetPlacementFileHeader().Split('|');
			if(arrayFields.Length<=TsiMsgConstructor.GetUpdateFileHeader().Split('|').Length) {
				return text??"";
			}
			for(int i=0;i<arrayFields.Length;i++) {
				//With a | in a name or an address the names no longer fit: then by the look of each field.
				bool isFit=arrayFields.Length==arrayNames.Length;
				if(isSsnHidden && (isFit ? arrayNames[i].EndsWith("SSN",StringComparison.Ordinal) : IsNineDigits(arrayFields[i]))) {
					arrayFields[i]=MaskNumber(arrayFields[i],new HashSet<string>());
				}
				if(isBirthdateHidden && (isFit ? arrayNames[i].EndsWith("DOB",StringComparison.Ordinal) || arrayNames[i].EndsWith("DATE OF BIRTH",StringComparison.Ordinal) : Regex.IsMatch(arrayFields[i],"^[0-9]{8}$"))) {
					arrayFields[i]=AuditTrailText.MaskDigits(arrayFields[i]);
				}
			}
			return string.Join("|",arrayFields);
		}

		///<summary>The patient of the transaction and of its claim, and the subscribers of both plans.</summary>
		private static List<Patient> GetPatients(Etrans etrans) {
			List<long> listPatNums=new List<long> { etrans.PatNum };
			List<long> listInsSubNums=new List<long> { etrans.InsSubNum };
			Claim? claim=etrans.ClaimNum==0 ? null : Claims.GetClaim(etrans.ClaimNum);
			if(claim!=null) {
				listPatNums.Add(claim.PatNum);
				listInsSubNums.Add(claim.InsSubNum);
				listInsSubNums.Add(claim.InsSubNum2);
			}
			foreach(long insSubNum in listInsSubNums.Where(x => x!=0).Distinct()) {
				listPatNums.Add(InsSubs.GetOne(insSubNum)?.Subscriber??0);
			}
			return listPatNums.Where(x => x!=0).Distinct().Select(x => Patients.GetPat(x)).Where(x => x!=null).ToList();
		}

		#region X12
		///<summary>Null when the text is not a whole X12 message with separators of its own.</summary>
		private static string? MaskX12(string text,bool isBirthdateHidden,bool isSsnHidden) {
			//ISA has a fixed length: the separators are at 3, 104 and 105.
			if(text.Length<106 || !text.StartsWith("ISA",StringComparison.Ordinal)) {
				return null;
			}
			char element=text[3];
			char subelement=text[104];
			char segment=text[105];
			if(new[] { element,subelement,segment }.Any(char.IsLetterOrDigit) || element==segment || element==subelement || subelement==segment) {
				return null;
			}
			List<string[]> listSegments=text.Split(segment).Select(x => x.Split(element)).ToList();
			if(listSegments[0].Length!=17 || !listSegments.Exists(x => x[0].Trim()=="IEA")) {
				return null;
			}
			HashSet<string> hashSetNumbers=new HashSet<string>(StringComparer.Ordinal);
			foreach(string[] arrayElements in listSegments) {
				string id=arrayElements[0].Trim();
				if(isBirthdateHidden && id=="DMG" && arrayElements.Length>2) {
					arrayElements[2]=AuditTrailText.MaskDigits(arrayElements[2]);
				}
				if(!isSsnHidden) {
					continue;
				}
				bool isIdentification=id=="NM1" || id=="N1" || id=="REF";
				for(int i=1;i<arrayElements.Length;i++) {
					if(IsSsnQualifier(arrayElements[i-1]) && i>1 && (isIdentification || IsNineDigits(arrayElements[i]))) {
						arrayElements[i]=MaskNumber(arrayElements[i],hashSetNumbers);
					}
					string[] arraySubelements=arrayElements[i].Split(subelement);
					for(int j=1;j<arraySubelements.Length;j++) {
						if(IsSsnQualifier(arraySubelements[j-1]) && (id=="REF" || IsNineDigits(arraySubelements[j]))) {
							arraySubelements[j]=MaskNumber(arraySubelements[j],hashSetNumbers);
						}
					}
					arrayElements[i]=string.Join(subelement.ToString(),arraySubelements);
				}
			}
			//The same number again without its qualifier, such as a member number that is the Social Security number.
			foreach(string[] arrayElements in listSegments.Where(x => hashSetNumbers.Count>0)) {
				for(int i=1;i<arrayElements.Length;i++) {
					arrayElements[i]=string.Join(subelement.ToString(),arrayElements[i].Split(subelement).Select(x => hashSetNumbers.Contains(Strip(x)) ? MaskNumber(x,hashSetNumbers) : x));
				}
			}
			return string.Join(segment.ToString(),listSegments.Select(x => string.Join(element.ToString(),x)));
		}
		#endregion X12

		#region HL7
		///<summary>As it is when the text is no HL7 message. The separators are those that MSH names; a file can hold several messages.</summary>
		private static string MaskHl7(string text,bool isBirthdateHidden,bool isSsnHidden) {
			string[] arrayLines=Regex.Split(text,"(\r\n|\r|\n)");//With the breaks, to join them again.
			char field='\0';
			char component='^';
			char repetition='~';
			HashSet<string> hashSetNumbers=new HashSet<string>(StringComparer.Ordinal);
			for(int i=0;i<arrayLines.Length;i+=2) {
				string line=arrayLines[i].TrimStart('\v',' ');
				if(Regex.IsMatch(line,@"^(?:MSH|FHS|BHS)[^A-Za-z0-9\s]")) {
					field=line[3];
					string encoding=line.Substring(4).Split(field)[0];
					component=encoding.Length>0 ? encoding[0] : '^';
					repetition=encoding.Length>1 ? encoding[1] : '~';
					continue;
				}
				if(field=='\0') {
					continue;
				}
				string[] arrayFields=arrayLines[i].Split(field);
				string id=arrayFields[0].Trim('\v',' ');
				if(isBirthdateHidden && _dictHl7Birth.TryGetValue(id,out int idxBirth) && arrayFields.Length>idxBirth) {
					arrayFields[idxBirth]=AuditTrailText.MaskDigits(arrayFields[idxBirth]);
				}
				if(isSsnHidden && _dictHl7Ssn.TryGetValue(id,out int idxSsn) && arrayFields.Length>idxSsn) {
					arrayFields[idxSsn]=MaskHl7Numbers(arrayFields[idxSsn],component,repetition,isOnlyTypeSs:false,hashSetNumbers);
				}
				for(int j=2;isSsnHidden && id=="PID" && j<=4 && j<arrayFields.Length;j++) {//The patient's identifiers: each with its type.
					arrayFields[j]=MaskHl7Numbers(arrayFields[j],component,repetition,isOnlyTypeSs:true,hashSetNumbers);
				}
				arrayLines[i]=string.Join(field.ToString(),arrayFields);
			}
			return hashSetNumbers.Aggregate(string.Concat(arrayLines),ReplaceNumber);
		}

		private static string MaskHl7Numbers(string text,char component,char repetition,bool isOnlyTypeSs,HashSet<string> hashSetNumbers) {
			string[] arrayRepetitions=text.Split(repetition);
			for(int i=0;i<arrayRepetitions.Length;i++) {
				string[] arrayComponents=arrayRepetitions[i].Split(component);
				if(!isOnlyTypeSs || (arrayComponents.Length>4 && arrayComponents[4].Trim()=="SS")) {
					arrayComponents[0]=MaskNumber(arrayComponents[0],hashSetNumbers);
				}
				arrayRepetitions[i]=string.Join(component.ToString(),arrayComponents);
			}
			return string.Join(repetition.ToString(),arrayRepetitions);
		}
		#endregion HL7

		#region By pattern
		///<summary>Of a report or an acknowledgment that nobody can read by fields. It misses what no word names and masks another number that looks the same: the text stays readable, which matters more here.</summary>
		private static string MaskByPattern(string text,bool isBirthdateHidden,bool isSsnHidden) {
			bool isX12=_regexX12Segment.IsMatch(text);
			if(isBirthdateHidden) {
				text=_regexDateAfterWord.Replace(text,x => ReplaceValue(x,MaskDate));
				text=MaskColumn(text,_regexWordBirth,_regexDate,MaskDate);
				if(isX12) {
					text=_regexX12Birth.Replace(text,x => ReplaceValue(x,MaskDate));
				}
			}
			if(!isSsnHidden) {
				return text;
			}
			HashSet<string> hashSetNumbers=new HashSet<string>(StringComparer.Ordinal);
			string Mask(string number) {
				hashSetNumbers.Add(Strip(number));
				return MaskDigitsButFour(number);
			}
			text=_regexDashed.Replace(text,x => Mask(x.Value));
			text=_regexSsnAfterWord.Replace(text,x => ReplaceValue(x,Mask));
			text=MaskColumn(text,_regexWordSsn,_regexNineDigits,Mask);
			if(isX12) {
				text=_regexX12Ssn.Replace(text,x => ReplaceValue(x,Mask));
			}
			return hashSetNumbers.Aggregate(text,ReplaceNumber);//the same numbers where no word names them
		}

		///<summary>A report laid out in columns: the word is in a heading, a line without digits, and the values stand below it.</summary>
		private static string MaskColumn(string text,Regex regexWord,Regex regexValue,Func<string,string> funcMask) {
			string[] arrayLines=Regex.Split(text,"(\r\n|\r|\n)");
			List<Match> listHeadings=new List<Match>();
			for(int i=0;i<arrayLines.Length;i+=2) {
				if(!arrayLines[i].Any(char.IsDigit)) {
					List<Match> listMatches=regexWord.Matches(arrayLines[i]).Cast<Match>().ToList();
					if(listMatches.Count>0) {
						listHeadings=listMatches;
					}
					continue;
				}
				if(listHeadings.Count>0) {
					arrayLines[i]=regexValue.Replace(arrayLines[i],x => listHeadings.Exists(y => x.Index<y.Index+y.Length && y.Index<x.Index+x.Length) ? ReplaceValue(x,funcMask) : x.Value);
				}
			}
			return string.Concat(arrayLines);
		}

		///<summary>The match with its value masked, as long as before.</summary>
		private static string ReplaceValue(Match match,Func<string,string> funcMask) {
			Group group=match.Groups["value"];
			int idx=group.Index-match.Index;
			return match.Value.Substring(0,idx)+funcMask(group.Value)+match.Value.Substring(idx+group.Length);
		}

		private static string MaskDate(string text) {
			return Regex.Replace(text,"[A-Za-z0-9]","x");
		}
		#endregion By pattern

		///<summary>NM108 and N103: 34. REF01: SY.</summary>
		private static bool IsSsnQualifier(string text) {
			return text.Trim()=="34" || text.Trim()=="SY";
		}

		private static string Strip(string text) {
			return text.Replace("-","").Replace(" ","").Replace("\r","").Replace("\n","");
		}

		private static bool IsNineDigits(string text) {
			string stripped=Strip(text);
			return stripped.Length==9 && stripped.All(char.IsDigit);
		}

		///<summary>As long as the number, with its last four characters, as Patients.SSNFormatHelper shows one.</summary>
		private static string MaskNumber(string text,HashSet<string> hashSetNumbers) {
			string number=Strip(text);
			if(number.Length<=4) {
				return text;
			}
			if(number.Length>=9) {//a shorter one could be anything elsewhere
				hashSetNumbers.Add(number);
			}
			return number.Substring(number.Length-4).PadLeft(number.Length,'x');
		}

		///<summary>With its dashes: xxx-xx-1234.</summary>
		private static string MaskDigitsButFour(string text) {
			return Regex.Replace(text.Substring(0,text.Length-4),"[A-Za-z0-9]","x")+text.Substring(text.Length-4);
		}

		///<summary>A nine-digit number also with dashes; also within other digits, as the fields of a CDAnet message have no separators.</summary>
		private static string ReplaceNumber(string text,string number) {
			string pattern=IsNineDigits(number) ? number.Substring(0,3)+"[- ]?"+number.Substring(3,2)+"[- ]?"+number.Substring(5) : Regex.Escape(number);
			return Regex.Replace(text,pattern,x => MaskDigitsButFour(x.Value));
		}

		private static string ReplaceBirthdate(string text,DateTime birthdate) {
			text=text.Replace(birthdate.ToString("yyyyMMdd",CultureInfo.InvariantCulture),"xxxxxxxx");
			IEnumerable<string> formats=new[] { "MMddyyyy","yyyy-MM-dd","yyyy/MM/dd","MM/dd/yyyy","M/d/yyyy","MM-dd-yyyy","M-d-yyyy","MM/dd/yy","M/d/yy" };
			string pattern=string.Join("|",formats.Select(x => Regex.Escape(birthdate.ToString(x,CultureInfo.InvariantCulture))).Append(Regex.Escape(birthdate.ToShortDateString())).Distinct());
			return Regex.Replace(text,"(?<![0-9])(?:"+pattern+")(?![0-9])",x => MaskDate(x.Value));
		}
	}
}

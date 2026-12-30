// PII-MASK (docs/specs/private-fields-on-screens.md, section 2b): a patient's clinical document (CCD, C-CDA, C32, CCR) on the screen, for a user who may not see birth dates or Social Security numbers. What is
// stored, sent, saved as a file and printed is whole.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenPmsDentalBusiness {
	public static class HealthRecordShown {
		///<summary>The identifiers of this root are Social Security numbers.</summary>
		private const string ROOT_SSN="2.16.840.1.113883.4.1";
		///<summary>HL7: there is a value, and it is hidden. The stylesheet of a CCD says so in words.</summary>
		private const string NULL_FLAVOR_MASKED="MSK";
		private static readonly Regex _regexBirthTime=new Regex(@"<(?:[\w.-]+:)?birthTime\b[^>]*>",RegexOptions.IgnoreCase);
		private static readonly Regex _regexId=new Regex(@"<(?:[\w.-]+:)?id\b[^>]*"+Regex.Escape(ROOT_SSN)+"[^>]*>",RegexOptions.IgnoreCase);
		private static readonly Regex _regexDateOfBirth=new Regex(@"<(?<name>(?:[\w.-]+:)?DateOfBirth)\b[^>]*>.*?(</\k<name>\s*>|$)",RegexOptions.IgnoreCase|RegexOptions.Singleline);
		private static readonly Regex _regexSsnWords=new Regex(@"\bSSN\b|Social\s+Security",RegexOptions.IgnoreCase);

		///<summary>Whether anything is hidden from this user.</summary>
		public static bool IsHidden() {
			return IsBirthdateHidden() || IsSsnHidden();
		}

		private static bool IsBirthdateHidden() {
			return !Security.IsAuthorized(EnumPermType.PatientDOBView,true);
		}

		private static bool IsSsnHidden() {
			return !Security.IsAuthorized(EnumPermType.PatientSSNView,true);
		}

		///<summary>The document as this user may see it. xml has passed EhrStylesheetStarter.GetLimitError; the same text when nothing is hidden from the user.</summary>
		public static string GetShown(string xml) {
			return GetShown(xml,IsBirthdateHidden(),IsSsnHidden());
		}

		///<summary>The birth dates and the numbers that the document has in their own places, and the same values wherever they stand in its texts: a section can repeat them.</summary>
		public static string GetShown(string xml,bool isBirthdateHidden,bool isSsnHidden) {
			if(!isBirthdateHidden && !isSsnHidden) {
				return xml;
			}
			XmlDocument xmlDocument=EhrStylesheetStarter.LoadXmlDocument(xml);
			HashSet<DateTime> hashSetDates=new HashSet<DateTime>();
			HashSet<string> hashSetNumbers=new HashSet<string>(StringComparer.Ordinal);
			List<XmlElement> listXmlElements=xmlDocument.SelectNodes("//*")!.OfType<XmlElement>().ToList();
			foreach(XmlElement xmlElement in listXmlElements) {
				if(isBirthdateHidden && IsNamed(xmlElement,"birthTime")) {
					AddDate(hashSetDates,xmlElement.GetAttribute("value"));
					Hide(xmlElement,"value");
				}
				else if(isBirthdateHidden && IsNamed(xmlElement,"DateOfBirth")) {//CCR
					foreach(XmlText xmlText in xmlElement.SelectNodes(".//text()")!.OfType<XmlText>()) {
						AddDate(hashSetDates,xmlText.Value??"");
						xmlText.Value=HideDigits(xmlText.Value??"");
					}
				}
				else if(isSsnHidden && IsNamed(xmlElement,"id") && xmlElement.GetAttribute("root").Trim()==ROOT_SSN) {
					AddNumber(hashSetNumbers,xmlElement.GetAttribute("extension"));
					Hide(xmlElement,"extension");
				}
				else if(isSsnHidden && IsNamed(xmlElement,"IDs") && _regexSsnWords.IsMatch(GetChild(xmlElement,"Type")?.InnerText??"") && GetChild(xmlElement,"ID") is XmlElement xmlElementId) {//CCR
					AddNumber(hashSetNumbers,xmlElementId.InnerText);
					xmlElementId.InnerText=HideDigits(xmlElementId.InnerText);
				}
			}
			foreach(XmlElement xmlElement in listXmlElements) {//the time of the care that a document tells of often begins with the birth
				if(TryGetDate(xmlElement.GetAttribute("value"),out DateTime date) && hashSetDates.Contains(date)) {
					Hide(xmlElement,"value");
				}
				if(hashSetNumbers.Contains(Regex.Replace(xmlElement.GetAttribute("extension"),"[^0-9]",""))) {
					Hide(xmlElement,"extension");
				}
			}
			foreach(XmlCharacterData xmlCharacterData in xmlDocument.SelectNodes("//text()|//comment()")!.OfType<XmlCharacterData>().ToList()) {
				string text=xmlCharacterData.Value??"";
				string shown=MessageTextShown.MaskValues(text,hashSetNumbers,hashSetDates);
				if(shown!=text) {
					xmlCharacterData.Value=shown;
				}
			}
			return xmlDocument.OuterXml;
		}

		///<summary>PII-MASK: a document's XML for a box of text, by the same rule as its window: in its own places and wherever the values stand. The same text for a user with both rights.</summary>
		public static string GetXmlShown(string xml) {
			return GetXmlShown(xml,IsBirthdateHidden(),IsSsnHidden());
		}

		public static string GetXmlShown(string xml,bool isBirthdateHidden,bool isSsnHidden) {
			if(string.IsNullOrEmpty(xml) || (!isBirthdateHidden && !isSsnHidden)) {
				return xml;
			}
			if(EhrStylesheetStarter.GetLimitError(xml)!=null) {
				return GetTextShown(xml,isBirthdateHidden,isSsnHidden);
			}
			try {
				return GetShown(xml,isBirthdateHidden,isSsnHidden);
			}
			catch(XmlException) {
				return GetTextShown(xml,isBirthdateHidden,isSsnHidden);
			}
		}

		///<summary>A document that is shown as its text alone, because it is too large, too deep or not well-formed: by pattern.</summary>
		public static string GetTextShown(string text) {
			return GetTextShown(text,IsBirthdateHidden(),IsSsnHidden());
		}

		public static string GetTextShown(string text,bool isBirthdateHidden,bool isSsnHidden) {
			if(string.IsNullOrEmpty(text) || (!isBirthdateHidden && !isSsnHidden)) {
				return text;
			}
			if(isBirthdateHidden) {
				text=_regexBirthTime.Replace(text,x => HideAttribute(x.Value,"value"));
				text=_regexDateOfBirth.Replace(text,x => Regex.Replace(x.Value,">[^<]*",y => HideDigits(y.Value)));
			}
			if(isSsnHidden) {
				text=_regexId.Replace(text,x => HideAttribute(x.Value,"extension"));
			}
			return MessageTextShown.GetShown(text,isBirthdateHidden,isSsnHidden);
		}

		private static string HideAttribute(string tag,string attribute) {
			return Regex.Replace(tag,@"(?<=\b"+attribute+@"\s*=\s*)(""[^""]*""|'[^']*')",x => HideDigits(x.Value),RegexOptions.IgnoreCase);
		}

		private static string HideDigits(string text) {
			return Regex.Replace(text,"[0-9]","x");
		}

		private static void Hide(XmlElement xmlElement,string attribute) {
			if(xmlElement.HasAttribute(attribute)) {
				xmlElement.RemoveAttribute(attribute);
				xmlElement.SetAttribute("nullFlavor",NULL_FLAVOR_MASKED);
			}
		}

		private static bool IsNamed(XmlElement xmlElement,string name) {
			return string.Equals(xmlElement.LocalName,name,StringComparison.Ordinal);
		}

		private static XmlElement? GetChild(XmlElement xmlElement,string name) {
			return xmlElement.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => IsNamed(x,name));
		}

		///<summary>19840317, also with a time after it, or 1984-03-17 and the like.</summary>
		private static bool TryGetDate(string value,out DateTime date) {
			value=value.Trim();
			date=DateTime.MinValue;
			return (value.Length>=8 && DateTime.TryParseExact(value.Substring(0,8),"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date))
				|| (value.Length>=10 && DateTime.TryParseExact(value.Substring(0,10),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date));
		}

		private static void AddDate(HashSet<DateTime> hashSetDates,string value) {
			if(TryGetDate(value,out DateTime date)) {
				hashSetDates.Add(date);
			}
		}

		private static void AddNumber(HashSet<string> hashSetNumbers,string value) {
			string digits=Regex.Replace(value,"[^0-9]","");
			if(digits.Length==9) {
				hashSetNumbers.Add(digits);
			}
		}
	}
}

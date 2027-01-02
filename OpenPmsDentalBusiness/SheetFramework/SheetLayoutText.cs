// What a fixed text of a sheet is made from: the layout's text has words in square brackets, such as "Patient: [nameFL]", and the sheet has the filled one. SHEET-FIT (docs/specs/sheet-fit.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public static class SheetLayoutText {
		private static readonly Regex _regexMark=new Regex(@"\[[A-Za-z0-9_]+\]",RegexOptions.NonBacktracking);
		///<summary>Those that are a person's name or an address.</summary>
		private static readonly HashSet<string> _hashSetNameMarks=new[] {
			EnumStaticTextField.address,EnumStaticTextField.apptProvNameFormal,EnumStaticTextField.carrierName,EnumStaticTextField.carrier2Name,EnumStaticTextField.carrierAddress,EnumStaticTextField.carrier2Address,
			EnumStaticTextField.carrierCityStZip,EnumStaticTextField.carrier2CityStZip,EnumStaticTextField.cityStateZip,EnumStaticTextField.clinicDescription,EnumStaticTextField.clinicAddress,
			EnumStaticTextField.clinicCityStZip,EnumStaticTextField.clinicPatDescription,EnumStaticTextField.clinicPatAddress,EnumStaticTextField.clinicPatCityStZip,EnumStaticTextField.clinicCurDescription,
			EnumStaticTextField.clinicCurAddress,EnumStaticTextField.clinicCurCityStZip,EnumStaticTextField.guarantorNameF,EnumStaticTextField.guarantorNameFL,EnumStaticTextField.guarantorNameL,
			EnumStaticTextField.guarantorNameLF,EnumStaticTextField.guarantorNamePref,EnumStaticTextField.nameF,EnumStaticTextField.nameFL,EnumStaticTextField.nameFLFormal,EnumStaticTextField.nameL,
			EnumStaticTextField.nameLF,EnumStaticTextField.namePref,EnumStaticTextField.namePreferredOrFirst,EnumStaticTextField.practiceTitle,EnumStaticTextField.priProvNameFormal,EnumStaticTextField.salutation,
			EnumStaticTextField.subscriberNameFL,EnumStaticTextField.subscriber2NameFL,EnumStaticTextField.tpResponsPartyAddress,EnumStaticTextField.tpResponsPartyCityStZip,EnumStaticTextField.tpResponsPartyNameFL,
		}.Select(x => "["+x+"]").ToHashSet(StringComparer.Ordinal);

		public static bool HasMark(string? textLayout) {
			return _regexMark.IsMatch(textLayout??"");
		}

		///<summary>True when the text can have been made from the layout's: outside of the words in brackets they are the same.</summary>
		public static bool IsTextOf(string? textLayout,string? text) {
			string layout=Normalize(textLayout);
			if(layout=="") {
				return true;//the text comes from a parameter, as that of a label
			}
			string pattern=string.Join("(?s:.*)",_regexMark.Split(layout).Select(x => Regex.Escape(x)));
			return Regex.IsMatch(Normalize(text),@"\A"+pattern+@"\z",RegexOptions.NonBacktracking|RegexOptions.CultureInvariant);
		}

		///<summary>The words in brackets of this fixed text in the sheet's layout, each with what stands on the sheet in its place. Empty also when the layout is not known any more, as when it was changed since.</summary>
		public static List<SheetMark> GetMarks(Sheet sheet,SheetField field) {
			string? textLayout=FindLayoutText(sheet,field);
			if(!HasMark(textLayout)) {
				return new List<SheetMark>();
			}
			string layout=Normalize(textLayout);
			string pattern=string.Join("((?s:.*))",_regexMark.Split(layout).Select(x => Regex.Escape(x)));
			Match match=Regex.Match(Normalize(field.FieldValue),@"\A"+pattern+@"\z",RegexOptions.NonBacktracking|RegexOptions.CultureInvariant);
			return _regexMark.Matches(layout).Select((x,i) => new SheetMark(x.Value.Trim('[',']'),match.Groups[i+1].Value,match.Groups[i+1].Index)).ToList();
		}

		///<summary>True when the layout of this sheet has a name or an address in this fixed text.</summary>
		public static bool HasNameMark(Sheet sheet,SheetField field) {
			return GetMarks(sheet,field).Exists(x => _hashSetNameMarks.Contains("["+x.Name+"]"));
		}

		///<summary>True when the text comes from a parameter: the labels of a list have name, street and city in one text, and nothing in the layout.</summary>
		public static bool IsFromParameter(Sheet sheet,SheetField field) {
			return field.FieldName=="text" && string.IsNullOrEmpty(FindLayoutText(sheet,field));
		}

		///<summary>With the line ends as the places of the marks count them.</summary>
		public static string Normalize(string? text) {
			return (text??"").Replace("\r\n","\n").Replace('\r','\n');
		}

		///<summary>Null when it is not known.</summary>
		private static string? FindLayoutText(Sheet sheet,SheetField field) {
			return GetLayout(sheet).Find(x => x.FieldType==SheetFieldType.StaticText && x.SheetFieldDefNum==field.SheetFieldDefNum && IsTextOf(x.FieldValue,field.FieldValue))?.FieldValue;
		}

		private static List<SheetFieldDef> GetLayout(Sheet sheet) {
			if(sheet.SheetDefNum>0) {
				return SheetFieldDefs.GetWhere(x => x.SheetDefNum==sheet.SheetDefNum);//in memory
			}
			if(sheet.InternalType!=null) {
				return SheetsInternal.GetSheetDef(sheet.InternalType.Value).SheetFieldDefs;
			}
			//A stored sheet does not say which built-in layout it was made from, and there are several for a patient's label and for forms. What is found has to fit the text.
			if(sheet.SheetType==SheetTypeEnum.LabelPatient) {
				return _arrayLabelsOfPatient.SelectMany(x => SheetsInternal.GetSheetDef(x).SheetFieldDefs).ToList();
			}
			if(sheet.SheetType.In(SheetTypeEnum.PatientForm,SheetTypeEnum.MedicalHistory)) {
				return _arrayForms.SelectMany(x => SheetsInternal.GetSheetDef(x).SheetFieldDefs).ToList();
			}
			return _hashSetOneLayout.Contains(sheet.SheetType) ? SheetsInternal.GetSheetDef(SheetsInternal.GetInternalType(sheet.SheetType)).SheetFieldDefs : new List<SheetFieldDef>();
		}

		private static readonly SheetInternalType[] _arrayLabelsOfPatient={ SheetInternalType.LabelPatientMail,SheetInternalType.LabelPatientLFAddress,SheetInternalType.LabelPatientLFChartNumber,
			SheetInternalType.LabelPatientLFPatNum,SheetInternalType.LabelPatientRadiograph,SheetInternalType.LabelText };
		private static readonly SheetInternalType[] _arrayForms={ SheetInternalType.PatientRegistration,SheetInternalType.FinancialAgreement,SheetInternalType.HIPAA,SheetInternalType.COVID19,SheetInternalType.MedicalHist };
		///<summary>Those for which SheetsInternal.GetInternalType knows the one built-in layout, and that have fixed texts with words in brackets or are made by practices from such.</summary>
		private static readonly HashSet<SheetTypeEnum> _hashSetOneLayout=new HashSet<SheetTypeEnum> { SheetTypeEnum.Consent,SheetTypeEnum.ExamSheet,SheetTypeEnum.LabSlip,SheetTypeEnum.LabelAppointment,
			SheetTypeEnum.LabelCarrier,SheetTypeEnum.LabelReferral,SheetTypeEnum.PatientLetter,SheetTypeEnum.ReferralLetter,SheetTypeEnum.ReferralSlip,SheetTypeEnum.RoutingSlip };
	}

	///<summary>A word in brackets of a layout's fixed text, and what stands on the sheet in its place.</summary>
	public readonly struct SheetMark {
		///<summary>Without the brackets.</summary>
		public readonly string Name;
		public readonly string Value;
		///<summary>In the normalized text (SheetLayoutText.Normalize).</summary>
		public readonly int Index;

		public SheetMark(string name,string value,int index) {
			Name=name;
			Value=value;
			Index=index;
		}
	}
}

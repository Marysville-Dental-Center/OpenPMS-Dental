// PARITY-WEB (docs/specs/parity-web.md, section 12): a made-up claim for the claim form editor, to see a form as it prints and to lay it over a printed one. Nothing of a patient or a practice.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	public static class ClaimFormSample {
		private static readonly Regex _regexLine=new Regex("^P([0-9]+)(.+)$",RegexOptions.CultureInvariant);
		///<summary>A box that is checked or not: PatientIsMale, PlaceIsOffice, OtherInsExists, Miss1.</summary>
		private static readonly Regex _regexBox=new Regex("(^|[a-z])Is[A-Z]|Exists|^Miss[0-9]+$|^RadiographsNotAttached$|^AcceptAssignmentN$",RegexOptions.CultureInvariant);
		private static readonly Regex _regexDate=new Regex("^Date|Date$|DateFrom$|DateTo$|DOB$",RegexOptions.CultureInvariant);
		///<summary>What a claim of one visit with one insurance leaves empty.</summary>
		private static readonly Regex _regexEmpty=new Regex("^(Med|OtherIns|Diagnosis|MonthsOrtho|Hospitalization|CorrectionType|OrigRefNum|AccidentST|OutsideLabFee)",RegexOptions.CultureInvariant);
		private static readonly HashSet<string> _setChecked=new HashSet<string>(StringComparer.Ordinal) { "IsStandardClaim","IsGroupHealthPlan","OtherInsNotExists","SubscrIsFemale","PatientIsFemale","PatientIsSingle","SubscrIsSingle",
			"RelatIsSelf","PlaceIsOffice","IsNotAccident","IsNotAutoAccident","IsNotOtherAccident","IsNotOccupational","IsNotOrtho","IsNotReplacementProsth","RadiographsNotAttached","BillingDentistNumIsTIN" };
		private static readonly HashSet<string> _setDates=new HashSet<string>(StringComparer.Ordinal) { "DateService","PatientReleaseDate","PatientAssignmentDate","TreatingDentistSigDate" };
		private static readonly (string code,string description,string tooth,string surface,string fee)[] _arrayLines={
			("D0120","Periodic Oral Evaluation","","","62.00"),("D1110","Adult Prophylaxis","","","98.00"),("D2391","Composite, One Surface","14","O","195.00") };
		private static readonly Dictionary<string,string> _dictTexts=new Dictionary<string,string>(StringComparer.Ordinal) {
			["BillingDentist"]="Example Dental",
			["BillingDentistLicenseNum"]="DE00001234",
			["BillingDentistMedicaidID"]="",
			["BillingDentistNPI"]="1234567893",
			["BillingDentistPh123"]="555",
			["BillingDentistPh456"]="555",
			["BillingDentistPh78910"]="0123",
			["BillingDentistPhoneFormatted"]="(555)555-0123",
			["BillingDentistPhoneRaw"]="5555550123",
			["BillingDentistProviderID"]="",
			["BillingDentistSSNorTIN"]="123456789",
			["EmployerName"]="Example Company",
			["GroupNum"]="10234",
			["GroupName"]="Example Group",
			["OtherInsCarrierName"]="",
			["PatientAddress"]="12 Sample Street",
			["PatientAddress2"]="",
			["PatientAddressComplete"]="12 Sample Street, Sampletown, NY 10001",
			["PatientAssignment"]="Signature on File",
			["PatientChartNum"]="S1234",
			["PatientCity"]="Sampletown",
			["PatientFirstMiddleLast"]="Jane A Sample",
			["PatientFirstName"]="Jane",
			["PatientGender"]="Female",
			["PatientGenderLetter"]="F",
			["PatientID-MedicaidOrSSN"]="",
			["PatientLastFirst"]="Sample, Jane A",
			["PatientLastFirstMiCommas"]="Sample, Jane, A",
			["PatientLastName"]="Sample",
			["PatientMedicaidID"]="",
			["PatientMiddleName"]="A",
			["PatientPatNum"]="1234",
			["PatIDFromPatPlan"]="",
			["PatientPhone"]="(555)555-0142",
			["PatientRelease"]="Signature on File",
			["PatientSSN"]="",
			["PatientST"]="NY",
			["PatientZip"]="10001",
			["PayToDentistAddress"]="34 Example Avenue",
			["PayToDentistAddress2"]="",
			["PayToDentistCity"]="Sampletown",
			["PayToDentistST"]="NY",
			["PayToDentistZip"]="10001",
			["PayToDentistPh123"]="555",
			["PayToDentistPh456"]="555",
			["PayToDentistPh78910"]="0123",
			["PayToDentistPhoneFormatted"]="(555)555-0123",
			["PayToDentistPhoneRaw"]="5555550123",
			["PlaceNumericCode"]="11",
			["PreAuthString"]="",
			["PriorAuthString"]="",
			["PriInsAddress"]="PO Box 100",
			["PriInsAddress2"]="",
			["PriInsAddressComplete"]="PO Box 100, Sampletown, NY 10001",
			["PriInsCarrierName"]="Example Insurance",
			["PriInsCity"]="Sampletown",
			["PriInsElectID"]="00000",
			["PriInsST"]="NY",
			["PriInsZip"]="10001",
			["ReferringProvNPI"]="",
			["ReferringProvNameFL"]="",
			["Relationship"]="Self",
			["Remarks"]="SAMPLE CLAIM. DO NOT SEND.",
			["SubscrAddress"]="12 Sample Street",
			["SubscrAddress2"]="",
			["SubscrAddressComplete"]="12 Sample Street, Sampletown, NY 10001",
			["SubscrCity"]="Sampletown",
			["SubscrFirstName"]="Jane",
			["SubscrGender"]="Female",
			["SubscrID"]="XYZ123456",
			["SubscrIDStrict"]="XYZ123456",
			["SubscrLastFirst"]="Sample, Jane A",
			["SubscrLastName"]="Sample",
			["SubscrPhone"]="(555)555-0142",
			["SubscrST"]="NY",
			["SubscrZip"]="10001",
			["TotalFee"]="355.00",
			["TotalPages"]="1",
			["TreatDentMedicaidID"]="",
			["TreatProvNPI"]="1234567893",
			["TreatProvSpecialty"]="1223G0001X",
			["TreatingDentist"]="Alex Example, DDS",
			["TreatingDentistAddress"]="34 Example Avenue",
			["TreatingDentistAddress2"]="",
			["TreatingDentistCity"]="Sampletown",
			["TreatingDentistFName"]="Alex",
			["TreatingDentistLName"]="Example",
			["TreatingDentistLicense"]="DE00001234",
			["TreatingDentistMedicaidID"]="",
			["TreatingDentistNPI"]="1234567893",
			["TreatingDentistPh123"]="555",
			["TreatingDentistPh456"]="555",
			["TreatingDentistPh78910"]="0123",
			["TreatingDentistPhoneRaw"]="5555550123",
			["TreatingDentistProviderID"]="",
			["TreatingDentistST"]="NY",
			["TreatingDentistSignature"]="Signature on File",
			["TreatingDentistZip"]="10001",
			["TreatingProviderSpecialty"]="1223G0001X",
			["ICDindicator"]="AB",
			["ICDindicatorAB"]="AB",
			["DiagnosisA"]="K02.9",
			["Diagnosis1"]="K02.9",
			["AttachedImagesNum"]="0",
			["AttachedModelsNum"]="0",
			["RadiographsNumAttached"]="0",
			["ClaimIdentifier"]="1234/1",
			["OfficeNumber"]="",
			["AcceptAssignmentY"]="X",
			["CollegeName"]="",
			["DivisionNo"]="",
			["ShowPreauthorizationIfPreauth"]="",
		};

		///<summary>What stands in the field. A field that is not known shows its name, so that it isn't taken for an empty one.</summary>
		public static string GetText(string fieldName,string formatString,DateTime dateToday) {
			if(fieldName=="FixedText") {
				return formatString;
			}
			Match match=_regexLine.Match(fieldName);
			if(match.Success) {
				return GetTextOfLine(int.Parse(match.Groups[1].Value),match.Groups[2].Value,fieldName,formatString,dateToday);
			}
			if(_dictTexts.TryGetValue(fieldName,out string? text)) {
				return text;
			}
			if(_regexBox.IsMatch(fieldName)) {
				return _setChecked.Contains(fieldName) ? "X" : "";
			}
			if(_regexDate.IsMatch(fieldName)) {
				return fieldName=="PatientDOB" || fieldName=="SubscrDOB" ? Show(new DateTime(1985,3,4),formatString) : _setDates.Contains(fieldName) ? Show(dateToday,formatString) : "";
			}
			return _regexEmpty.IsMatch(fieldName) ? "" : fieldName;
		}

		private static string GetTextOfLine(int line,string part,string fieldName,string formatString,DateTime dateToday) {
			if(line<1 || line>_arrayLines.Length) {
				return "";
			}
			(string code,string description,string tooth,string surface,string fee)=_arrayLines[line-1];
			return part switch {
				"Date" => Show(dateToday,formatString),
				"Code" => code,
				"CodeAndMods" => code,
				"Description" => description,
				"ToothNumber" => tooth,
				"ToothNumOrArea" => tooth,
				"SystemAndTeeth" => tooth=="" ? "" : "JP"+tooth,
				"System" => tooth=="" ? "" : "JP",
				"Surface" => surface,
				"Fee" => fee,
				"FeeMinusLab" => fee,
				"DiagnosisPoint" => "A",
				"Diagnosis" => "A",
				"UnitQty" => "1",
				"UnitQtyOrCount" => "1",
				"PlaceNumericCode" => "11",
				"TreatProvNPI" => "1234567893",
				"TreatProvSpecialty" => "1223G0001X",
				"TreatDentMedicaidID" => "",
				"Area" => "",
				"Lab" => "",
				"Minutes" => "",
				"RevCode" => "",
				"SupplementalInfo" => "",
				"IsEmergency" => "",
				"eClaimNote" => "",
				_ => part.StartsWith("CodeMod",StringComparison.Ordinal) ? "" : fieldName,
			};
		}

		private static string Show(DateTime date,string formatString) {
			return formatString=="" ? date.ToShortDateString() : date.ToString(formatString);
		}
	}
}

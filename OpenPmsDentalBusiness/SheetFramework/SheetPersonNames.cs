// Shorter forms of a person's name that has no room on a sheet: never without the last name. The OpenPMS API fills the sheets, so the text on the sheet is all there is: whose name it is, is looked up, and only a name that is
// on the sheet as the program writes it is shortened. SHEET-FIT (docs/specs/sheet-fit.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	///<summary>Who can be named on a sheet, besides the providers, who are in memory. Read only when a name has no room (SheetTextCutL), before the print's own work.</summary>
	public class SheetPeople {
		public Patient? Patient;
		public Patient? Guarantor;
		public Referral? Referral;
		///<summary>There was no answer, or the user did not wait for it: nobody asks again for this print.</summary>
		public bool IsUnknown;

		///<summary>Asks the OpenPMS API or the database, and waits for the answer.</summary>
		public static SheetPeople Read(Sheet sheet) {
			SheetPeople sheetPeople=new SheetPeople();
			if(Referrals.TryGetReferral(GetNum(sheet,"ReferralNum"),out Referral referral)) {
				sheetPeople.Referral=referral;
			}
			sheetPeople.Patient=Patients.GetPat(GetPatNum(sheet));
			if(sheetPeople.Patient!=null && sheetPeople.Patient.Guarantor!=sheetPeople.Patient.PatNum) {
				sheetPeople.Guarantor=Patients.GetPat(sheetPeople.Patient.Guarantor);
			}
			return sheetPeople;
		}

		public static bool HasAny(Sheet sheet) {
			return GetPatNum(sheet)>0 || GetNum(sheet,"ReferralNum")>0;
		}

		///<summary>A label has its patient only as a parameter.</summary>
		private static long GetPatNum(Sheet sheet) {
			return sheet.PatNum>0 ? sheet.PatNum : GetNum(sheet,"PatNum");
		}

		private static long GetNum(Sheet sheet,string paramName) {
			object? value=sheet.Parameters?.Find(x => x.ParamName==paramName)?.ParamValue;
			return value==null ? 0 : PIn.Long(Convert.ToString(value,CultureInfo.InvariantCulture)!);
		}
	}

	public static class SheetPersonNames {
		///<summary>The text with the name in it ever shorter, the longest first: without the preferred name, without titles and middle names, and with the first name's initial. None when nobody knows whose it is (Sheet.People): nothing
		///is read here. The whole text of the field has to be that person's name, or in a fixed text all that stands for a word in brackets: a part of it may be a part of somebody else's name.</summary>
		public static List<string> GetShorter(Sheet sheet,SheetField field) {
			if(field.FieldType!=SheetFieldType.StaticText) {
				return Find(field.FieldValue,GetNames(sheet,GetWhose(sheet,field.FieldName??"")))?.GetShorter(sheet)??new List<string>();
			}
			string text=SheetLayoutText.Normalize(field.FieldValue);
			foreach(SheetMark sheetMark in SheetLayoutText.GetMarks(sheet,field)) {
				PersonName? personName=Find(sheetMark.Value,GetNames(sheet,GetWhose(sheetMark.Name)));
				if(personName!=null) {
					return personName.GetShorter(sheet).ConvertAll(x => text.Substring(0,sheetMark.Index)+x+text.Substring(sheetMark.Index+sheetMark.Value.Length));
				}
			}
			return new List<string>();
		}

		///<summary>True when it has to be read whose name this is. The providers are in memory.</summary>
		public static bool NeedsPeople(Sheet sheet,SheetField field) {
			List<Whose> listWhose=field.FieldType==SheetFieldType.StaticText ? SheetLayoutText.GetMarks(sheet,field).ConvertAll(x => GetWhose(x.Name)) : new List<Whose> { GetWhose(sheet,field.FieldName??"") };
			return listWhose.Exists(x => x==Whose.Patient || x==Whose.Guarantor || x==Whose.Referral);
		}

		///<summary>True for a field that has a person's whole name, which says whose label or lab slip it is. Not a carrier's or a laboratory's.</summary>
		public static bool IsPersonsName(Sheet sheet,SheetField field) {
			return field.FieldType==SheetFieldType.StaticText ? SheetLayoutText.GetMarks(sheet,field).Exists(x => GetWhose(x.Name)!=Whose.Nobody || x.Name==nameof(EnumStaticTextField.nameL))
				: GetWhose(sheet,field.FieldName??"")!=Whose.Nobody;
		}

		private enum Whose { Nobody,Patient,Guarantor,Provider,Referral }

		private static Whose GetWhose(Sheet sheet,string fieldName) {
			switch(fieldName.TrimEnd('1','2','3','4','5','6').ToLowerInvariant()) {
				case "namefl":
				case "namelf":
					return sheet.SheetType==SheetTypeEnum.LabelReferral ? Whose.Referral : Whose.Patient;
				case "pat.namefl":
				case "patient.namefl":
					return Whose.Patient;
				case "guarantor":
					return Whose.Guarantor;
				case "referral.namefl":
				case "referral.flname":
					return Whose.Referral;
				case "medlab.provnamelf":
				case "patient.priprovnamefl":
				case "patient.provider":
				case "priprovname":
				case "prov.namefl":
				case "prov.nameformal":
					return Whose.Provider;
				default:
					return Whose.Nobody;
			}
		}

		///<summary>Of a word in brackets.</summary>
		private static Whose GetWhose(string mark) {
			switch(mark) {
				case nameof(EnumStaticTextField.nameFL):
				case nameof(EnumStaticTextField.nameFLFormal):
				case nameof(EnumStaticTextField.nameLF):
					return Whose.Patient;
				case nameof(EnumStaticTextField.guarantorNameFL):
				case nameof(EnumStaticTextField.guarantorNameLF):
					return Whose.Guarantor;
				case nameof(EnumStaticTextField.apptProvNameFormal):
				case nameof(EnumStaticTextField.priProvNameFormal):
					return Whose.Provider;
				default:
					return Whose.Nobody;
			}
		}

		private static IEnumerable<PersonName> GetNames(Sheet sheet,Whose whose) {
			switch(whose) {
				case Whose.Patient:
					return sheet.People?.Patient==null ? Enumerable.Empty<PersonName>() : Of(sheet.People.Patient);
				case Whose.Guarantor:
					return sheet.People?.Patient==null ? Enumerable.Empty<PersonName>() : Of(sheet.People.Guarantor??sheet.People.Patient);
				case Whose.Referral:
					return sheet.People?.Referral==null ? Enumerable.Empty<PersonName>() : Of(sheet.People.Referral);
				case Whose.Provider:
					return Providers.GetDeepCopy().SelectMany(Of);//in memory
				default:
					return Enumerable.Empty<PersonName>();
			}
		}

		private static PersonName? Find(string? text,IEnumerable<PersonName> names) {
			string name=CollapseSpaces(text);
			return names.FirstOrDefault(x => x.Shorter.Count>0 && x.Full==name);
		}

		///<summary>For a person who is known already.</summary>
		public static List<string> GetShorter(string text,Patient? patient=null,Provider? provider=null,Referral? referral=null) {
			IEnumerable<PersonName> names=(patient==null ? Enumerable.Empty<PersonName>() : Of(patient)).Concat(provider==null ? Enumerable.Empty<PersonName>() : Of(provider))
				.Concat(referral==null ? Enumerable.Empty<PersonName>() : Of(referral));
			return Find(text,names)?.Shorter??new List<string>();
		}

		///<summary>A prescription has three spaces between the first and the last name.</summary>
		private static string CollapseSpaces(string? text) {
			return Regex.Replace(text??""," {2,}"," ").Trim();
		}

		///<summary>Each way in which the program writes the name.</summary>
		private static IEnumerable<PersonName> Of(Patient patient) {
			string first=patient.FName??"";
			string last=patient.LName??"";
			string preferred=string.IsNullOrWhiteSpace(patient.Preferred) ? first : patient.Preferred;
			string title=patient.Title??"";
			foreach(string full in new[] { patient.GetNameFL(),patient.GetNameFLFormal(),patient.GetNameFLnoPref() }) {
				yield return new PersonName(full,first,last,patient.GetNameFLnoPref(),isLastFirst:false);
			}
			foreach(string full in new[] { patient.GetNameFirstOrPrefML(),patient.GetNameFirstOrPrefL() }) {
				yield return new PersonName(full,preferred,last,"",isLastFirst:false);
			}
			foreach(string full in new[] { patient.GetNameLF(),patient.GetNameLFnoPref() }) {
				yield return new PersonName(full,first,last,patient.GetNameLFnoPref(),isLastFirst:true);
			}
		}

		private static IEnumerable<PersonName> Of(Provider provider) {
			yield return new PersonName(provider.GetFormalName(),provider.FName??"",WithSuffix(provider.LName,provider.Suffix),"",isLastFirst:false);
		}

		///<summary>A practice has no first name, and is not shortened.</summary>
		private static IEnumerable<PersonName> Of(Referral referral) {
			return referral.NotPerson ? Enumerable.Empty<PersonName>() : new[] { new PersonName(referral.GetNameFL(),referral.FName??"",WithSuffix(referral.LName,referral.Title),"",isLastFirst:false) };
		}

		///<summary>"Sample" and "Jr, DDS" are "Sample Jr".</summary>
		private static string WithSuffix(string? lastName,string? titles) {
			return string.Join(" ",(titles??"").Split(new[] { ' ',',' },StringSplitOptions.RemoveEmptyEntries).Where(SheetFieldWords.IsSuffix).Prepend(lastName??""));
		}

		private sealed class PersonName {
			///<summary>As it stands on the sheet.</summary>
			public readonly string Full;
			public readonly List<string> Shorter=new List<string>();
			private readonly string _withInitial="";

			///<param name="withMiddle">The whole name without its preferred one. Empty when the full one has none.</param>
			public PersonName(string full,string first,string last,string withMiddle,bool isLastFirst) {
				Full=CollapseSpaces(full);
				if(first.Trim()=="" || last.Trim()=="") {
					return;
				}
				string initial=StringInfo.GetNextTextElement(first.Trim())+".";
				_withInitial=isLastFirst ? last+", "+initial : initial+" "+last;
				foreach(string name in new[] { withMiddle,isLastFirst ? last+", "+first : first+" "+last,_withInitial }) {
					if(name!="" && name.Length<(Shorter.LastOrDefault()??Full).Length) {
						Shorter.Add(name);
					}
				}
			}

			///<summary>On a lab slip the first name stays: an initial could be a brother's or a sister's.</summary>
			public List<string> GetShorter(Sheet sheet) {
				return sheet.SheetType==SheetTypeEnum.LabSlip ? Shorter.FindAll(x => x!=_withInitial) : Shorter;
			}
		}
	}
}

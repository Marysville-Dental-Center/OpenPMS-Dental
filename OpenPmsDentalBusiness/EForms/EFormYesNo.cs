// What an eForm answers to an allergy or a problem: read by the field's own choices, which a practice words and stores as it likes, and then by X, Y and N (docs/port-notes/MA-ROUTE-FORMS.md,
// "What follows a save"). The OpenPMS API reads the same way. An answer that is neither a clear Yes nor a clear No is never passed over: staff decide.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public enum EnumEFormYesNo {
		///<summary>No answer was chosen.</summary>
		Nothing,
		Yes,
		No,
		///<summary>There is an answer, and it is none that can be read, or its parts contradict each other.</summary>
		Unclear,
	}

	public static class EFormYesNo {
		private const int WORDS_MAX=80;

		///<summary>For allergy: and problem: fields. An empty check box is a No.</summary>
		public static EnumEFormYesNo Read(EFormField eFormField) {
			string value=GetValue(eFormField);
			if(value=="") {
				return eFormField.FieldType==EnumEFormFieldType.CheckBox ? EnumEFormYesNo.No : EnumEFormYesNo.Nothing;
			}
			string[] arrayVis=Split(eFormField.PickListVis);
			string[] arrayEnglish=Split(eFormField.PickListVisEnglish);
			string[] arrayTexts=!string.IsNullOrEmpty(eFormField.PickListVisEnglish) && arrayEnglish.Length==arrayVis.Length ? arrayEnglish : arrayVis;
			List<bool> listSaid=GetPlacesChosen(eFormField,arrayTexts).Select(x => arrayTexts[x]).Prepend(value).Select(x => ReadWord(x)).Where(x => x!=null).Select(x => x!.Value).Distinct().ToList();
			if(listSaid.Count!=1) {
				return EnumEFormYesNo.Unclear;
			}
			return listSaid[0] ? EnumEFormYesNo.Yes : EnumEFormYesNo.No;
		}

		///<summary>For allergiesNone and problemsNone: a check mark.</summary>
		public static bool IsNone(EFormField eFormField) {
			return string.Equals(GetValue(eFormField),"X",StringComparison.OrdinalIgnoreCase);
		}

		///<summary>Whether staff have to decide what the patient meant: of an allergy: or problem: field, or of None. Any other field is not asked about here.</summary>
		public static bool IsUnclear(EFormField eFormField) {
			string link=eFormField.DbLink??"";
			if(link=="allergiesNone" || link=="problemsNone") {
				return GetValue(eFormField)!="" && !IsNone(eFormField);
			}
			return (link.StartsWith("allergy:",StringComparison.Ordinal) || link.StartsWith("problem:",StringComparison.Ordinal)) && Read(eFormField)==EnumEFormYesNo.Unclear;
		}

		///<summary>The answer in the words that the patient saw; else as it is stored. "No, stored as Y" where the two contradict each other.</summary>
		public static string GetWords(EFormField eFormField) {
			string value=GetValue(eFormField);
			string[] arrayVis=Split(eFormField.PickListVis);
			string[] arrayEnglish=Split(eFormField.PickListVisEnglish);
			bool isEnglish=!string.IsNullOrEmpty(eFormField.PickListVisEnglish) && arrayEnglish.Length==arrayVis.Length;
			List<string> listWords=GetPlacesChosen(eFormField,isEnglish ? arrayEnglish : arrayVis).Select(x => arrayVis[x].Trim()).Where(x => x!="").Distinct().ToList();
			string words=string.Join(" / ",listWords);
			if(words=="") {
				words=value;
			}
			else if(ReadWord(value)!=null && !listWords.Contains(value)) {
				words+=", stored as "+value;
			}
			return words.Length>WORDS_MAX ? words.Substring(0,WORDS_MAX)+"..." : words;
		}

		///<summary>Whether a question without an answer had one that stood at Yes where the chart has its entry: EFormFiller fills in "Y", which only a choice that is stored as Y shows.</summary>
		public static bool CanShowYesOfChart(EFormField eFormField) {
			bool HasNamed(string[] arrayChoices) => arrayChoices.Any(x => x.Trim()!="");
			string[] arrayChoices=Split(eFormField.PickListDb);
			if(!HasNamed(arrayChoices)) {
				arrayChoices=Split(eFormField.PickListVis);
			}
			return !HasNamed(arrayChoices) || arrayChoices.Contains("Y");
		}

		///<summary>The places in arrayTexts of the choices that are stored as this answer. A form on the web leaves out a choice without a text and counts the places without it, so a place can mean two.</summary>
		private static List<int> GetPlacesChosen(EFormField eFormField,string[] arrayTexts) {
			string value=GetValue(eFormField);
			string[] arrayDb=Split(eFormField.PickListDb);
			bool IsStored(int placeDb,int place) {
				string stored=placeDb<arrayDb.Length ? arrayDb[placeDb].Trim() : "";
				return (stored=="" ? arrayTexts[place].Trim() : stored)==value;
			}
			List<int> listAll=Enumerable.Range(0,arrayTexts.Length).ToList();
			List<int> listShown=listAll.FindAll(x => arrayTexts[x]!="");
			return listAll.FindAll(x => IsStored(x,x)).Concat(listShown.Where((x,i) => IsStored(i,x))).Distinct().ToList();
		}

		private static bool? ReadWord(string word) {
			switch(word.Trim().ToLowerInvariant()) {
				case "x":
				case "y":
				case "yes":
					return true;
				case "n":
				case "no":
					return false;
				default:
					return null;
			}
		}

		private static string GetValue(EFormField eFormField) {
			return (eFormField.ValueString??"").Trim();
		}

		private static string[] Split(string? choices) {
			return (choices??"").Split('|');
		}
	}
}

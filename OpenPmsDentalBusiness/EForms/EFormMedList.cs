// The medication list of an eForm as it is stored (EFormField.ValueString, docs/specs/api-chart-clinical.md, section 9, bug 124): JSON, or in old copies of forms that were filled outside the
// program the plain text that the patient typed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace OpenPmsDentalBusiness {
	public static class EFormMedList {
		///<summary>The entries of the list. Text that is no list is one entry, as if it were typed in the first column; its lines stand behind each other. Never throws, and never null.</summary>
		public static List<EFormMed> Read(string? valueString) {
			if(string.IsNullOrWhiteSpace(valueString)) {
				return new List<EFormMed>();
			}
			try {
				List<EFormMed?>? listEFormMeds=JsonConvert.DeserializeObject<List<EFormMed?>>(valueString);
				return listEFormMeds?.OfType<EFormMed>().ToList()??new List<EFormMed>();
			}
			catch(JsonException) {
				string text=string.Join(", ",valueString.Split(new[] { '\r','\n' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x!=""));
				return new List<EFormMed> { new EFormMed { MedName=text } };
			}
		}

		///<summary>The medication list of a form, whose layout says what is imported; null when there is none. listEFormMeds: the entries of every list that the patient saw, each once. isList: whether all of them are lists (IsList).
		///Only what was hidden is taken where none showed. Call EFormFields.SetIsHiddenConditFlags first.</summary>
		public static EFormField? GetFirst(List<EFormField> listEFormFields,out List<EFormMed> listEFormMeds,out bool isList) {
			List<EFormField> listLists=listEFormFields.FindAll(x => x.FieldType==EnumEFormFieldType.MedicationList);
			if(listLists.Exists(x => !x.IsHiddenCondit)) {
				listLists.RemoveAll(x => x.IsHiddenCondit);
			}
			listEFormMeds=listLists.Take(1).SelectMany(x => Read(x.ValueString)).ToList();
			foreach(EFormMed eFormMed in listLists.Skip(1).SelectMany(x => Read(x.ValueString)).ToList()) {
				if(!listEFormMeds.Exists(x => HealthImportMatch.IsSameName(x.MedName,eFormMed.MedName) && HealthImportMatch.IsSameName(x.StrengthFreq,eFormMed.StrengthFreq))) {
					listEFormMeds.Add(eFormMed);
				}
			}
			isList=listLists.Count>0 && listLists.All(x => IsList(x.ValueString));
			return listLists.FirstOrDefault();
		}

		///<summary>Whether this is a list, also an empty one (None). Only then does a medication's absence from it mean anything: not when nobody filled it in, or when it is text.</summary>
		public static bool IsList(string? valueString) {
			try {
				return JsonConvert.DeserializeObject<List<EFormMed?>>(valueString??"")!=null;
			}
			catch(JsonException) {
				return false;
			}
		}
	}
}

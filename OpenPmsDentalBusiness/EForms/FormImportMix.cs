// The import window of a sheet or an eForm (docs/port-notes/MA-ROUTE-FORMS.md): a new street beside the chart's old city, state or ZIP is nobody's address, and so a new emergency contact beside the old phone number.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>One field of an address or an emergency contact as the window has it.</summary>
	public sealed class FormImportMixField {
		public string Name { get; set; }="";
		///<summary>What the chart has.</summary>
		public string Chart { get; set; }="";
		///<summary>What would go into the chart; null when the form does not have the field.</summary>
		public string? Import { get; set; }
		///<summary>Do Import.</summary>
		public bool IsTicked { get; set; }
	}

	public static class FormImportMix {
		///<summary>The fields that belong together, the one that says whose they are first.</summary>
		public static readonly IReadOnlyList<string> Address=new[] { "Address","City","State","Zip" };
		public static readonly IReadOnlyList<string> Contact=new[] { "ICEName","ICEPhone" };

		///<summary>The names of the chart's old parts that would stay beside a new street (or a new contact's name), which is the first of the fields; none when that one is not taken over. A part that the form gives as the
		///chart has it is no old one.</summary>
		public static List<string> GetOldParts(List<FormImportMixField> listFields) {
			bool isNew(FormImportMixField formImportMixField) => formImportMixField.IsTicked && !IsSame(formImportMixField.Import,formImportMixField.Chart);
			if(listFields.Count==0 || !isNew(listFields[0]) || string.IsNullOrWhiteSpace(listFields[0].Import)) {
				return new List<string>();
			}
			return listFields.Skip(1).Where(x => !string.IsNullOrWhiteSpace(x.Chart) && !isNew(x) && !IsSame(x.Import,x.Chart)).Select(x => x.Name).ToList();
		}

		private static bool IsSame(string? text1,string? text2) {
			return string.Equals((text1??"").Trim(),(text2??"").Trim(),StringComparison.OrdinalIgnoreCase);
		}
	}
}

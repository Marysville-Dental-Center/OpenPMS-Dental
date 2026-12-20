// SEAT-DATE-3 (docs/specs/seat-date-claims.md, section 6): the records Edit Setting offers for a ReferenceList setting, narrowed by what the user types
// in its filter box (a carrier list can be long), with the records checked kept while the filter hides them; and the one-line summary of the records a
// row names, cut to its width. No window, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>Several of a list of options, checked through a filter: GetShown gives the options whose text holds the filter, each checked as the user
	///left it; SetSelected records a check; GetValueText gives every checked option, shown or not, in the list's order, as SetValue takes it.</summary>
	public sealed class ApiSettingOptionFilter {
		///<summary>The longest filter used; the rest of what is typed is ignored.</summary>
		public const int MaxFilterLength=100;
		private readonly List<ApiSettingOption> _listOptions;
		private readonly HashSet<string> _hashSetSelected;

		public ApiSettingOptionFilter(IEnumerable<ApiSettingOption> options) {
			_listOptions=options.ToList();
			_hashSetSelected=new HashSet<string>(_listOptions.Where(x => x.IsSelected).Select(x => x.Value),StringComparer.Ordinal);
		}

		///<summary>How many options are checked, shown or not.</summary>
		public int CountSelected {
			get {
				return _listOptions.Count(x => _hashSetSelected.Contains(x.Value));
			}
		}

		///<summary>The options whose text holds the filter (case ignored; every option for an empty filter), in the list's order, each checked as it is
		///now.</summary>
		public List<ApiSettingOption> GetShown(string? filter) {
			string text=(filter??"").Trim();
			if(text.Length>MaxFilterLength) {
				text=text.Substring(0,MaxFilterLength);
			}
			return _listOptions.Where(x => text=="" || x.Text.IndexOf(text,StringComparison.CurrentCultureIgnoreCase)>=0)
				.Select(x => new ApiSettingOption(x.Value,x.Text,_hashSetSelected.Contains(x.Value))).ToList();
		}

		///<summary>Checks or unchecks an option by its value; a value not in the list is ignored.</summary>
		public void SetSelected(string value,bool isSelected) {
			if(!_listOptions.Any(x => x.Value==value)) {
				return;
			}
			if(isSelected) {
				_hashSetSelected.Add(value);
			}
			else {
				_hashSetSelected.Remove(value);
			}
		}

		///<summary>Every checked option's value, in the list's order, joined with commas (as ApiSettingsEditor.SetValue takes a list).</summary>
		public string GetValueText() {
			return string.Join(",",_listOptions.Where(x => _hashSetSelected.Contains(x.Value)).Select(x => x.Value));
		}

		///<summary>A row's records in one line: "None" for none, the names with commas between them while they fit, else the first names that fit and
		///"and n more", else "n chosen". fits(text) says whether a text fits the row (null: always).</summary>
		public static string GetSummary(IReadOnlyList<string> listNames,Func<string,bool>? fits=null) {
			if(listNames.Count==0) {
				return "None";
			}
			string all=string.Join(", ",listNames);
			if(fits==null || fits(all)) {
				return all;
			}
			for(int count=listNames.Count-1;count>=1;count--) {
				string text=string.Join(", ",listNames.Take(count))+" and "+(listNames.Count-count).ToString(CultureInfo.CurrentCulture)+" more";
				if(fits(text)) {
					return text;
				}
			}
			return listNames.Count.ToString(CultureInfo.CurrentCulture)+" chosen";
		}
	}
}

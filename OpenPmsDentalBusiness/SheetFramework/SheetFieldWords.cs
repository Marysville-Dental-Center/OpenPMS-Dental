// Which fields of a sheet are names and addresses, and how staff call a field: sheet-names.json, which the web app has too. SHEET-FIT (docs/specs/sheet-fit.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace OpenPmsDentalBusiness {
	public static class SheetFieldWords {
		private static readonly Lazy<Names> _lazyNames=new Lazy<Names>(Read);

		///<summary>The whole name counts, not a part: ins1GroupName is no name of a person. The number of a place on Rx Multi does not count.</summary>
		public static bool IsNameOrAddress(string? fieldName) {
			return _lazyNames.Value.Addresses.Contains(Normalize(fieldName));
		}

		///<summary>A last name alone: a paper that the patient signs is not made with a part of it.</summary>
		public static bool IsLastName(string? fieldName) {
			return _lazyNames.Value.LastNames.Contains(Normalize(fieldName));
		}

		///<summary>Such as "the patient's name". Null when there are no words for the field.</summary>
		public static string? Find(SheetTypeEnum sheetType,string? fieldName) {
			string name=Normalize(fieldName);
			return _lazyNames.Value.Words.TryGetValue(sheetType.ToString().ToLowerInvariant()+":"+name,out string? words) || _lazyNames.Value.Words.TryGetValue(name,out words) ? words : null;
		}

		///<summary>Jr and the like: it stays with the last name.</summary>
		public static bool IsSuffix(string word) {
			return _lazyNames.Value.Suffixes.Contains(word.Trim('.',',',' '));
		}

		private static string Normalize(string? fieldName) {
			return (fieldName??"").TrimEnd('1','2','3','4','5','6').ToLowerInvariant();
		}

		private static Names Read() {
			using Stream stream=typeof(SheetFieldWords).Assembly.GetManifestResourceStream("OpenPmsDentalBusiness.sheet-names.json")!;
			using JsonDocument jsonDocument=JsonDocument.Parse(stream);
			JsonElement root=jsonDocument.RootElement;
			HashSet<string> ToSet(string name) => root.GetProperty(name).EnumerateArray().Select(x => x.GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
			return new Names(ToSet("Addresses"),ToSet("LastNames"),ToSet("Suffixes"),root.GetProperty("Words").EnumerateObject().ToDictionary(x => x.Name,x => x.Value.GetString()!,StringComparer.Ordinal));
		}

		private sealed class Names {
			public readonly HashSet<string> Addresses;
			public readonly HashSet<string> LastNames;
			public readonly HashSet<string> Suffixes;
			public readonly Dictionary<string,string> Words;

			public Names(HashSet<string> addresses,HashSet<string> lastNames,HashSet<string> suffixes,Dictionary<string,string> words) {
				Addresses=addresses;
				LastNames=lastNames;
				Suffixes=suffixes;
				Words=words;
			}
		}
	}
}

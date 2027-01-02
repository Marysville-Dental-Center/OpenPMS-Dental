// RX-ALLERGIES (docs/specs/rx-allergies.md, section 3): whether the name of a drug and that of an allergy have a word in common. The same rule as the web app's, by the same lists of words
// (Resources/rx-allergy-words.json) and held to the same cases (tests/Shared/rx-allergy-cases.json). It compares names, and never says that a drug is safe.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness {
	///<summary>What is compared: the words of one or more names of the same thing, and their RxNorm numbers.</summary>
	public sealed class RxAllergyTerms {
		public HashSet<string> SetWords { get; }=new HashSet<string>(StringComparer.Ordinal);
		public HashSet<long> SetRxCuis { get; }=new HashSet<long>();
		///<summary>The names of common words alone, whole.</summary>
		public HashSet<string> SetWholeNames { get; }=new HashSet<string>(StringComparer.Ordinal);

		public void Add(string? name,long rxCui=0) {
			HashSet<string> setWords=RxAllergyWords.GetWords(name);
			SetWords.UnionWith(setWords);
			string whole=RxAllergyWords.GetWhole(name);
			if(setWords.Count==0 && whole!="") {
				SetWholeNames.Add(whole);
			}
			if(rxCui>0) {
				SetRxCuis.Add(rxCui);
			}
		}

		///<summary>One word is enough, whichever name it stands in, or one number.</summary>
		public bool IsMet(RxAllergyTerms rxAllergyTermsDrug) {
			return SetWords.Overlaps(rxAllergyTermsDrug.SetWords) || SetRxCuis.Overlaps(rxAllergyTermsDrug.SetRxCuis) || SetWholeNames.Overlaps(rxAllergyTermsDrug.SetWholeNames);
		}
	}

	///<summary>Substances of which an allergy to one is asked about for the others.</summary>
	public sealed class RxAllergyFamily {
		///<summary>oneOfThem: "a penicillin". say: the words of a mixed group in place of "amoxicillin is a penicillin", with {drug} and {allergy} for the two members; "" for the usual ones.</summary>
		public RxAllergyFamily(string oneOfThem,IReadOnlyList<string> listMembers,string say="") {
			OneOfThem=oneOfThem;
			ListMembers=listMembers;
			Say=say;
		}

		public string OneOfThem { get; }
		public string Say { get; }
		///<summary>Words as RxAllergyWords.GetWords makes them.</summary>
		public IReadOnlyList<string> ListMembers { get; }

		///<summary>Those of the families' groups in the file that are approved. Any other is as if it weren't there.</summary>
		public static List<RxAllergyFamily> Read(JsonArray jsonArrayGroups) {
			return jsonArrayGroups.Where(x => x!["approved"] is JsonValue jsonValue && jsonValue.TryGetValue(out bool isApproved) && isApproved)
				.Select(x => new RxAllergyFamily((string?)x!["oneOfThem"]??"",x["members"]!.AsArray().SelectMany(y => RxAllergyWords.GetWords((string)y!)).Distinct().ToList(),(string?)x["say"]??"")).ToList();
		}
	}

	public static class RxAllergyWords {
		private const string RESOURCE="OpenPmsDentalBusiness.rx-allergy-words.json";
		private static readonly JsonNode _jsonNode=Load();
		private static readonly int _lettersShortest=(int)_jsonNode["shortestWord"]!["letters"]!;
		private static readonly int _lettersPlural=(int)_jsonNode["plural"]!["letters"]!;
		private static readonly HashSet<string> _setCommon=GetTexts(_jsonNode["common"]!["words"]).ToHashSet(StringComparer.Ordinal);
		private static readonly HashSet<string> _setNone=GetTexts(_jsonNode["none"]!["names"]).ToHashSet(StringComparer.Ordinal);
		///<summary>Each word of a group means its first. A brand of two substances stands in two groups and means both.</summary>
		private static readonly ILookup<string,string> _lookupSame=_jsonNode["sameSubstance"]!["groups"]!.AsArray().SelectMany(x => GetTexts(x).Select(y => (word:y,first:GetTexts(x)[0])))
			.ToLookup(x => x.word,x => x.first,StringComparer.Ordinal);
		///<summary>The approved ones alone.</summary>
		public static readonly IReadOnlyList<RxAllergyFamily> ListFamilies=RxAllergyFamily.Read(_jsonNode["families"]!["groups"]!.AsArray());

		private static JsonNode Load() {
			using Stream stream=typeof(RxAllergyWords).Assembly.GetManifestResourceStream(RESOURCE)??throw new InvalidOperationException("No resource "+RESOURCE);
			return JsonNode.Parse(stream)!;
		}

		private static List<string> GetTexts(JsonNode? jsonNode) {
			return jsonNode!.AsArray().Select(x => (string)x!).ToList();
		}

		///<summary>Every word of letters: small, without accents. Whatever is no letter parts two words.</summary>
		private static string[] GetAll(string? name) {
			string folded=new string((name??"").Where(x => !char.IsSurrogate(x)).ToArray()).Normalize(NormalizationForm.FormD);
			folded=new string(folded.Where(x => CharUnicodeInfo.GetUnicodeCategory(x)!=UnicodeCategory.NonSpacingMark).ToArray()).Normalize(NormalizationForm.FormC).ToLowerInvariant();
			return new string(folded.Select(x => char.IsLetter(x) ? x : ' ').ToArray()).Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries);
		}

		///<summary>The words that count, in this order: the short and the common ones go, then the s at the end, then the other word for the same substance.</summary>
		internal static HashSet<string> GetWords(string? name) {
			return GetAll(name).Where(x => x.Length>=_lettersShortest && !_setCommon.Contains(x))
				.Select(x => x.Length>=_lettersPlural && x.EndsWith("s",StringComparison.Ordinal) ? x.Substring(0,x.Length-1) : x)
				.SelectMany(x => _lookupSame.Contains(x) ? _lookupSame[x] : new[] { x }).ToHashSet(StringComparer.Ordinal);
		}

		///<summary>All words of the name, for one of common words alone.</summary>
		internal static string GetWhole(string? name) {
			return string.Join(" ",GetAll(name));
		}

		///<summary>The name says that there are no known allergies.</summary>
		internal static bool IsNone(string name) {
			string text=name.Trim();
			return _setNone.Contains((text.EndsWith(".",StringComparison.Ordinal) ? text.Substring(0,text.Length-1).TrimEnd() : text).ToLowerInvariant());
		}
	}
}

// SCRIBE-API (docs/port-notes/SCRIBE-API.md): the words the OpenPMS API writes for something of the patient's it took out before a text left the practice:
// [patient] for whatever it was, or one word for each kind (Feature PlaceholderKinds). Each is a blank for a person to complete: it can stand for someone
// else's name or number, so the program never fills one, and says of each what it stood for.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static class DraftPlaceholders {
		///<summary>SpeechDraftContext.Placeholders: one word for each kind.</summary>
		public const string Kinds="Kinds";
		///<summary>Each with what it stands for. [patient] is a name where the kinds are written, and anything else of the patient's where they are not, which a
		///draft does not say.</summary>
		private static readonly (string word,string kind)[] _arrayWords={ (DictationDraftReader.Placeholder,"a name"),("[birth date]","a birth date"),
			("[phone]","a phone number"),("[email]","an e-mail address"),("[address]","an address"),("[number]","a chart, insurance or Social Security number") };
		private static readonly Regex _regex=new Regex(string.Join("|",_arrayWords.Select(x => Regex.Escape(x.word))),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

		public static IReadOnlyList<string> All { get; }=Array.AsReadOnly(_arrayWords.Select(x => x.word).ToArray());

		public static bool IsIn(string text) {
			return _regex.IsMatch(text);
		}

		public static bool IsOne(string word) {
			return All.Contains(word,StringComparer.OrdinalIgnoreCase);
		}

		///<summary>What stands around them; the whole text when there are none.</summary>
		public static string[] Split(string text) {
			return _regex.Split(text);
		}

		///<summary>"a birth date", "a name and a phone number"; "" for a text with none, or with [patient] alone, which may stand for any of them.</summary>
		public static string GetKinds(string text) {
			List<string> listWords=_regex.Matches(text).Select(x => x.Value.ToLowerInvariant()).Distinct().ToList();
			if(listWords.All(x => x==DictationDraftReader.Placeholder)) {
				return "";
			}
			List<string> listKinds=_arrayWords.Where(x => listWords.Contains(x.word)).Select(x => x.kind).ToList();
			return listKinds.Count==1 ? listKinds[0] : string.Join(", ",listKinds.Take(listKinds.Count-1))+" and "+listKinds.Last();
		}
	}
}

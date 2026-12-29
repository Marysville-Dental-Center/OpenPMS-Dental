// READS-SETUP (docs/port-notes/READS-SETUP.md): texts compared as the database compares its text columns (utf8mb3_general_ci). A read that a list in memory answers finds, counts and sorts the same rows as
// the statement did that asked the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text;

namespace OpenPmsDentalBusiness {
	///<summary>Capitals and accents do not count, nor do blanks at the end. Null is as "". Thread-safe.</summary>
	public sealed class DatabaseText:IComparer<string?>,IEqualityComparer<string?> {
		///<summary>For OrderBy, GroupBy, Distinct and sets.</summary>
		public static readonly DatabaseText Comparer=new DatabaseText();

		private DatabaseText() {
		}

		///<summary>column = 'text'</summary>
		public static bool IsSame(string? text1,string? text2) {
			return Comparer.Equals(text1,text2);
		}

		///<summary>column LIKE '%text%', where a percent sign or an underscore in the text is itself. Blanks at the end count, as they do there.</summary>
		public static bool Contains(string? text,string? part) {
			return Fold(text??"").Contains(Fold(part??""),StringComparison.Ordinal);
		}

		///<summary>column LIKE 'text%', in the same way.</summary>
		public static bool StartsWith(string? text,string? part) {
			return Fold(text??"").StartsWith(Fold(part??""),StringComparison.Ordinal);
		}

		public int Compare(string? text1,string? text2) {
			return string.CompareOrdinal(ToKey(text1),ToKey(text2));
		}

		public bool Equals(string? text1,string? text2) {
			return string.Equals(ToKey(text1),ToKey(text2),StringComparison.Ordinal);
		}

		public int GetHashCode(string? text) {
			return StringComparer.Ordinal.GetHashCode(ToKey(text));
		}

		private static string ToKey(string? text) {
			return Fold((text??"").TrimEnd(' '));
		}

		///<summary>Each character by the letter it is made of, as a capital: one for one, so a German sharp s is a single S.</summary>
		private static string Fold(string text) {
			StringBuilder stringBuilder=new StringBuilder(text.Length);
			foreach(char character in text) {
				if(character<0x80) {
					stringBuilder.Append(char.ToUpperInvariant(character));
				}
				else if(character=='\u00DF') {
					stringBuilder.Append('S');
				}
				else {
					stringBuilder.Append(char.IsSurrogate(character) ? character : char.ToUpperInvariant(character.ToString().Normalize(NormalizationForm.FormD)[0]));
				}
			}
			return stringBuilder.ToString();
		}
	}
}

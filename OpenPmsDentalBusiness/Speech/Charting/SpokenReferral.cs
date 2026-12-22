// SCRIBE-6 (docs/specs/scribe-orders-documents-visits.md, section 1; docs/port-notes/SCRIBE-6.md): the practice's referral source whose name was said, to be offered in a new
// "referred to". Only when exactly one can be meant: with none, or two of one name, the user chooses from the list.
// What was said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OpenPmsDentalBusiness.Speech.Charting {
	public static class SpokenReferral {
		///<summary>Shorter names are words of their own ("An", "To").</summary>
		private const int _lengthLeast=3;

		///<summary>The ReferralNum, or 0. listReferrals: those staff can choose from; a patient who refers others is none to refer to.</summary>
		public static long Find(string said,IEnumerable<Referral> listReferrals) {
			string words=GetWords(said);
			List<Referral> listNamed=listReferrals.Where(x => x.PatNum==0 && !x.IsHidden && (IsSaid(words,x.LName) || IsSaid(words,x.BusinessName))).ToList();
			if(listNamed.Count>1) {
				listNamed=listNamed.FindAll(x => IsSaid(words,x.FName));//two of one last name: the one whose first name was said too
			}
			return listNamed.Count==1 ? listNamed[0].ReferralNum : 0;
		}

		private static bool IsSaid(string words,string? name) {
			string nameWords=GetWords(name??"");
			return nameWords.Trim().Length>=_lengthLeast && words.Contains(nameWords,StringComparison.Ordinal);
		}

		///<summary>Lower case letters and digits, each word between spaces; "Dr. O'Example" is " dr oexample ".</summary>
		private static string GetWords(string text) {
			StringBuilder stringBuilder=new StringBuilder(" ");
			foreach(char c in text) {
				if(char.IsLetterOrDigit(c)) {
					stringBuilder.Append(char.ToLowerInvariant(c));
				}
				else if(c!='\'' && c!='\u2019' && stringBuilder[stringBuilder.Length-1]!=' ') {
					stringBuilder.Append(' ');
				}
			}
			return stringBuilder[stringBuilder.Length-1]==' ' ? stringBuilder.ToString() : stringBuilder.Append(' ').ToString();
		}
	}
}

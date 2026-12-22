// SCRIBE-6 (docs/specs/scribe-orders-documents-visits.md, section 1; docs/port-notes/SCRIBE-6.md): the practice's referral source whose name was said, to be offered in a new
// "referred to". Only when exactly one can be meant: with none, with two of one name, or with a last name that stands alone or after another first name ("Sam Example", and the list has
// Alex Example), the user chooses from the list. A last name that is a word of its own ("Post", "Long") counts only as a doctor's.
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
		public static long Find(string said,IReadOnlyCollection<Referral> listReferrals) {
			string words=GetWords(said);
			List<Referral> listNamed=listReferrals.Where(x => x.PatNum==0 && !x.IsHidden && (IsDoctorSaid(words,x) || IsBusinessSaid(words,x.BusinessName))).ToList();
			if(listNamed.Count>1) {
				listNamed=listNamed.FindAll(x => IsSaid(words,x.FName));//two of one last name: the one whose first name was said too
			}
			if(listNamed.Count!=1) {
				return 0;
			}
			//"To Example or Sample Oral Surgery": another of the list may be meant.
			bool isAnotherSaid=listReferrals.Any(x => x.PatNum==0 && !x.IsHidden && IsSaid(words,x.LName) && GetWords(x.LName)!=GetWords(listNamed[0].LName??""));
			return isAnotherSaid ? 0 : listNamed[0].ReferralNum;
		}

		///<summary>"Doctor Example", "Alex Example", "Dr. A. Example": the last name, with a doctor's title or its own first name right before it.</summary>
		private static bool IsDoctorSaid(string words,Referral referral) {
			string firstName=GetWords(referral.FName??"").Trim();
			string lastName=GetWords(referral.LName??"");
			if(lastName.Trim().Length<_lengthLeast) {
				return false;
			}
			for(int index=words.IndexOf(lastName,StringComparison.Ordinal);index>=0;index=words.IndexOf(lastName,index+1,StringComparison.Ordinal)) {
				string before=words.Substring(0,index+1);
				if(before.EndsWith(" doctor ",StringComparison.Ordinal) || before.EndsWith(" dr ",StringComparison.Ordinal)
					|| (firstName!="" && (before.EndsWith(" "+firstName+" ",StringComparison.Ordinal) || before.EndsWith(" "+firstName[0]+" ",StringComparison.Ordinal))))
				{
					return true;
				}
			}
			return false;
		}

		///<summary>A name of one word can be a word of its own.</summary>
		private static bool IsBusinessSaid(string words,string? businessName) {
			return GetWords(businessName??"").Trim().Contains(' ',StringComparison.Ordinal) && IsSaid(words,businessName);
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

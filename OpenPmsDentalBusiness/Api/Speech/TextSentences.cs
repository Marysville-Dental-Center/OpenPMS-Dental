// SCRIBE-7 (docs/port-notes/SCRIBE-7.md, "After the review"): the sentences of a text, for the marks of a document (one for each sentence), for which medicine a dose
// belongs to, and for comparing two texts. A sentence ends at a line's end, or at ".", "!" or "?" before white space and a word that is not in small
// letters; "Dr.", "a.m." and an initial end none. No window; nothing is logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Speech {
	internal static class TextSentences {
		private static readonly HashSet<string> _hashSetAbbreviations=new HashSet<string>("dr,drs,mr,mrs,ms,prof,st,no,vs,approx,dept,ext,jr,sr,fig,incl,etc,tel".Split(','),
			StringComparer.OrdinalIgnoreCase);

		///<summary>Each sentence without the white space around it, in the text's order.</summary>
		public static List<(int start,int length)> Split(string text) {
			List<(int start,int length)> listSentences=new List<(int start,int length)>();
			int start=0;
			void Cut(int end) {
				int from=start;
				int to=end;
				while(from<to && char.IsWhiteSpace(text[from])) {
					from++;
				}
				while(to>from && char.IsWhiteSpace(text[to-1])) {
					to--;
				}
				if(to>from) {
					listSentences.Add((from,to-from));
				}
				start=end;
			}
			for(int i=0;i<text.Length;i++) {
				if(text[i]=='\n' || text[i]=='\r') {
					Cut(i);
					continue;
				}
				if(text[i]!='.' && text[i]!='!' && text[i]!='?') {
					continue;
				}
				int end=i+1;
				while(end<text.Length && ".!?\"')]\u201D\u2019".Contains(text[end])) {
					end++;
				}
				if(end<text.Length && !char.IsWhiteSpace(text[end])) {
					continue;//"3.5", "example.com"
				}
				int next=end;
				while(next<text.Length && char.IsWhiteSpace(text[next])) {
					next++;
				}
				if(next<text.Length && (char.IsLower(text[next]) || (text[i]=='.' && IsAbbreviation(text,start,i)))) {
					continue;
				}
				Cut(end);
				i=end-1;
			}
			Cut(text.Length);
			return listSentences;
		}

		private static bool IsAbbreviation(string text,int start,int indexDot) {
			int from=indexDot;
			while(from>start && (char.IsLetter(text[from-1]) || (text[from-1]=='.' && from<indexDot))) {
				from--;
			}
			string word=text.Substring(from,indexDot-from);
			return word.Contains('.') || (word.Length==1 && char.IsUpper(word[0])) || _hashSetAbbreviations.Contains(word);
		}
	}
}

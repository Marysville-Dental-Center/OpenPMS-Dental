// What was dictated and stands nowhere (SCRIBE-4b, SCRIBE-6; docs/port-notes/SCRIBE-4b.md, "After the review"): a recording is deleted once its lines are dealt with, so what none of
// them rests on is listed as said, and a sentence of the draft's note is left out only when a line writes all it says. Compared by words: those that say nothing by themselves
// ("okay", "and then") and those the chart's own entry says (the tooth, the surfaces, the kind of work) do not count.
// What was said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	internal static class UnwrittenWords {
		///<summary>Between two things said.</summary>
		private static readonly HashSet<string> _hashSetBetween=NewSet("and then so also but okay ok um uh er ah hmm please");
		private static readonly HashSet<string> _hashSetNothing=NewSet("next now well thanks thank alright right the a an on at in of to for from with is are was were be been has have had it its that this these those there i we you she he they her his him them "
			+"my our today patient all yes number tooth teeth completed finished done did");
		private static readonly HashSet<string> _hashSetOfEntry=NewSet("completed complete finished did done placed plan plans planned planning existing old upper lower left right quadrant maxillary mandibular "
			+"surface surfaces mesial distal occlusal buccal buckle facial lingual palatal labial incisal m o d b l f i mo mod do dol ol ob extract extracted extraction");

		private static HashSet<string> NewSet(string words) {
			return new HashSet<string>(words.Split(' '),StringComparer.Ordinal);
		}

		///<summary>The words that say something.</summary>
		public static HashSet<string> GetContent(string text) {
			return SpokenDental.Tokenize(text).Select(x => x.Text).Where(x => !_hashSetBetween.Contains(x) && !_hashSetNothing.Contains(x)).ToHashSet(StringComparer.Ordinal);
		}

		///<summary>The words that are not among hashSetWritten. isEntry: something is entered on the chart, which says its tooth, surfaces and kind of work itself.</summary>
		public static HashSet<string> GetLeft(HashSet<string> hashSetContent,HashSet<string> hashSetWritten,bool isEntry) {
			return hashSetContent.Where(x => !hashSetWritten.Contains(x) && !(isEntry && (_hashSetOfEntry.Contains(x) || WorkWords.IsPartOfOne(x)))).ToHashSet(StringComparer.Ordinal);
		}

		///<summary>The parts of the text that are in none of listTaken and say something, each without the words around it that join it to the rest.</summary>
		public static List<(int Start,int Length)> GetUncovered(string text,IEnumerable<(int Start,int End)> listTaken) {
			bool[] arrayTaken=new bool[text.Length];
			foreach((int start,int end) in listTaken) {
				for(int i=Math.Max(0,start);i<Math.Min(end,text.Length);i++) {
					arrayTaken[i]=true;
				}
			}
			List<(int,int)> listUncovered=new List<(int,int)>();
			foreach((int start,int length) in SpokenSentences.Split(text)) {
				int i=start;
				while(i<start+length) {
					int first=i;
					while(i<start+length && !arrayTaken[i]) {
						i++;
					}
					if(i>first) {
						AddPart(text,first,i,listUncovered);
					}
					while(i<start+length && arrayTaken[i]) {
						i++;
					}
				}
			}
			return listUncovered;
		}

		private static void AddPart(string text,int start,int end,List<(int,int)> listUncovered) {
			List<SpokenToken> listTokens=SpokenDental.Tokenize(text.Substring(start,end-start));
			if(GetContent(text.Substring(start,end-start)).All(x => char.IsAsciiDigit(x[0]))) {//nothing, or a number alone
				return;
			}
			int first=listTokens.FindIndex(x => !_hashSetBetween.Contains(x.Text));
			int last=listTokens.FindLastIndex(x => !_hashSetBetween.Contains(x.Text));
			listUncovered.Add((start+listTokens[first].Start,listTokens[last].Start+listTokens[last].Length-listTokens[first].Start));
		}
	}
}

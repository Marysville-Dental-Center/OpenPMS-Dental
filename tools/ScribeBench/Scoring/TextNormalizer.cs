// The benchmark's normalising of a reference and a transcript before they are compared (SCRIBE-0, docs/specs/scribing.md section 8.1): the same
// rules for both, fixed before the first run and unit-tested (tests\SpeechTests, NormalizerTests). Not the dictation's own normalising, which is
// SCRIBE-2's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScribeBench {
	///<summary>A word of a normalised text and whether it is a dental term (tagged in the reference with braces).</summary>
	public class NormalWord {
		public string Text { get; }
		public bool IsDental { get; }

		public NormalWord(string text,bool isDental) {
			Text=text;
			IsDental=isDental;
		}

		public override string ToString() {
			return IsDental ? "{"+Text+"}" : Text;
		}
	}

	///<summary>Lower case; "{" and "}" mark dental terms (references only); hyphens, slashes and punctuation become spaces, except a point between
	///digits; "#" is dropped; number words become digits ("twenty one" 21, "one point five" 1.5); millimetre words become "mm"; runs of two or more
	///single letters are joined ("m o d" and "M.O.D." become "mod").</summary>
	public static class TextNormalizer {
		private static readonly Dictionary<string,int> _dictUnits=new Dictionary<string,int>(StringComparer.Ordinal) {
			{ "zero",0 },{ "oh",-1 },{ "one",1 },{ "two",2 },{ "three",3 },{ "four",4 },{ "five",5 },{ "six",6 },{ "seven",7 },{ "eight",8 },{ "nine",9 },
			{ "ten",10 },{ "eleven",11 },{ "twelve",12 },{ "thirteen",13 },{ "fourteen",14 },{ "fifteen",15 },{ "sixteen",16 },{ "seventeen",17 },
			{ "eighteen",18 },{ "nineteen",19 },
		};
		private static readonly Dictionary<string,int> _dictTens=new Dictionary<string,int>(StringComparer.Ordinal) {
			{ "twenty",20 },{ "thirty",30 },{ "forty",40 },{ "fifty",50 },{ "sixty",60 },{ "seventy",70 },{ "eighty",80 },{ "ninety",90 },
		};
		private static readonly HashSet<string> _setMillimetre=new HashSet<string>(StringComparer.Ordinal) {
			"mm","millimeter","millimeters","millimetre","millimetres",
		};

		public static List<NormalWord> Normalize(string text) {
			List<NormalWord> listRaw=Tokenize(text);
			List<NormalWord> listNumbers=JoinNumbers(listRaw);
			List<NormalWord> listUnits=new List<NormalWord>();
			foreach(NormalWord normalWord in listNumbers) {
				listUnits.Add(_setMillimetre.Contains(normalWord.Text) ? new NormalWord("mm",normalWord.IsDental) : normalWord);
			}
			return JoinLetters(listUnits);
		}

		///<summary>The words of the normalised text, separated by spaces, dental terms in braces.</summary>
		public static string ToText(List<NormalWord> listWords) {
			return string.Join(" ",listWords);
		}

		private static List<NormalWord> Tokenize(string text) {
			List<NormalWord> listWords=new List<NormalWord>();
			StringBuilder stringBuilder=new StringBuilder();
			bool isDental=false;
			string lower=text.ToLowerInvariant();
			void Flush() {
				if(stringBuilder.Length>0) {
					listWords.Add(new NormalWord(stringBuilder.ToString(),isDental));
					stringBuilder.Clear();
				}
			}
			for(int i=0;i<lower.Length;i++) {
				char c=lower[i];
				if(c=='{') {
					Flush();
					isDental=true;
					continue;
				}
				if(c=='}') {
					Flush();
					isDental=false;
					continue;
				}
				if(c=='.' && i>0 && i<lower.Length-1 && char.IsDigit(lower[i-1]) && char.IsDigit(lower[i+1])) {
					stringBuilder.Append('.');
					continue;
				}
				if(c=='#') {
					Flush();
					continue;
				}
				if(char.IsLetterOrDigit(c) || c=='\'') {
					if(c!='\'') {
						stringBuilder.Append(c);
					}
					continue;
				}
				Flush();
			}
			Flush();
			return listWords;
		}

		///<summary>Number words to digits: a tens word with an optional unit word after it, a unit or teen word, and "point" between two numbers.</summary>
		private static List<NormalWord> JoinNumbers(List<NormalWord> listWords) {
			List<NormalWord> listOut=new List<NormalWord>();
			int i=0;
			while(i<listWords.Count) {
				int value;
				int used=ReadNumber(listWords,i,out value);
				if(used==0) {
					listOut.Add(listWords[i]);
					i++;
					continue;
				}
				bool isDental=listWords[i].IsDental;
				string number=value.ToString(CultureInfo.InvariantCulture);
				int next=i+used;
				//"one point five": a decimal of one digit word after "point".
				if(next+1<listWords.Count && listWords[next].Text=="point") {
					int valueFraction;
					int usedFraction=ReadNumber(listWords,next+1,out valueFraction);
					if(usedFraction==1 && valueFraction>=0 && valueFraction<10) {
						number=number+"."+valueFraction.ToString(CultureInfo.InvariantCulture);
						next=next+2;
					}
				}
				listOut.Add(new NormalWord(number,isDental));
				i=next;
			}
			return listOut;
		}

		///<summary>The number of words a number in words takes at index (0 when none), with its value. Digits pass as they are (0 used).</summary>
		private static int ReadNumber(List<NormalWord> listWords,int index,out int value) {
			value=0;
			string word=listWords[index].Text;
			int tens;
			if(_dictTens.TryGetValue(word,out tens)) {
				value=tens;
				if(index+1<listWords.Count) {
					int unit;
					if(_dictUnits.TryGetValue(listWords[index+1].Text,out unit) && unit>=1 && unit<=9) {
						value=tens+unit;
						return 2;
					}
				}
				return 1;
			}
			int units;
			if(_dictUnits.TryGetValue(word,out units) && units>=0) {
				value=units;
				return 1;
			}
			return 0;
		}

		///<summary>Runs of two or more single letters become one word ("m o d" to "mod"); a run is dental when any of its letters is.</summary>
		private static List<NormalWord> JoinLetters(List<NormalWord> listWords) {
			List<NormalWord> listOut=new List<NormalWord>();
			int i=0;
			while(i<listWords.Count) {
				int end=i;
				while(end<listWords.Count && IsSingleLetter(listWords[end].Text)) {
					end++;
				}
				if(end-i>=2) {
					StringBuilder stringBuilder=new StringBuilder();
					bool isDental=false;
					for(int j=i;j<end;j++) {
						stringBuilder.Append(listWords[j].Text);
						isDental|=listWords[j].IsDental;
					}
					listOut.Add(new NormalWord(stringBuilder.ToString(),isDental));
					i=end;
					continue;
				}
				listOut.Add(listWords[i]);
				i++;
			}
			return listOut;
		}

		private static bool IsSingleLetter(string word) {
			return word.Length==1 && word[0]>='a' && word[0]<='z';
		}
	}
}

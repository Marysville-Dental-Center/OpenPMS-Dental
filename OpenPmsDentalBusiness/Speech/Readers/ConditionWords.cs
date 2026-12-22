// The words of a spoken exam with how they were written: sentences, commas, capitals, and where each stands in the whole text (SCRIBE-2;
// docs/port-notes/SCRIBE-2.md). The words themselves come from SpokenDental.Tokenize.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Speech.Readers {
	///<summary>A word with how it was written: what stands before it, and its place in the whole text.</summary>
	internal sealed class ConditionWord {
		public SpokenToken Token=null!;
		public string Text="";
		///<summary>In ConditionsReader.Text.</summary>
		public int Start;
		public int End;
		///<summary>A comma, colon or dash stands before it.</summary>
		public bool IsCommaBefore;
		///<summary>Only a hyphen or slash stands between it and the word before.</summary>
		public bool IsHyphenBefore;
		///<summary>A phrase or sentence begins with it.</summary>
		public bool IsPhraseStart;
		///<summary>Written with capitals only.</summary>
		public bool IsUpper;
		///<summary>A number with punctuation inside, or half in digits ("twenty, three", "twenty 3"): 23, or 20 and 3?</summary>
		public bool IsBad;
		///<summary>"No." with a period, right before a number.</summary>
		public bool IsDotted;

		public bool IsNumber {
			get {
				return Token.Number!=null;
			}
		}

		public bool IsBoundaryBefore {
			get {
				return IsCommaBefore || IsPhraseStart;
			}
		}
	}

	///<summary>A sentence, or what a phrase has of one.</summary>
	internal sealed class ConditionUnit {
		public List<ConditionWord> ListWords=new List<ConditionWord>();
		///<summary>As transcribed, without the spaces around it.</summary>
		public string Raw="";
		public int Start;
		public bool IsQuestion;
		///<summary>It ends with a comma: a list that goes on.</summary>
		public bool IsCommaLast;
		///<summary>The last of its phrase: a pause, or the longest a phrase may be, ended it, not the end of what was meant.</summary>
		public bool IsPhraseEnd;
		///<summary>Which phrase it is of (ConditionsReader).</summary>
		public int PhraseNum;
	}

	internal static class ConditionWords {
		private static readonly HashSet<string> _hashSetFillers=new HashSet<string>(StringComparer.Ordinal) { "um","uh","er","ah","hmm" };
		///<summary>What begins a correction, besides "no,".</summary>
		public static readonly string[][] ArrayCorrections=new[] { "correction","sorry","i mean","i meant","make that" }.Select(x => x.Split(' ')).ToArray();

		///<summary>The sentences of a phrase or transcript. offset is where the text begins in ConditionsReader.Text.</summary>
		public static List<ConditionUnit> Split(string text,int offset) {
			List<ConditionUnit> listUnits=new List<ConditionUnit>();
			int start=0;
			for(int i=0;i<=text.Length;i++) {
				if(i<text.Length && !IsSentenceEnd(text,i)) {
					continue;
				}
				ConditionUnit unit=CreateUnit(text.Substring(start,i-start),offset+start);
				unit.IsQuestion=i<text.Length && text[i]=='?';
				start=i+1;
				if(unit.ListWords.Count>0) {
					listUnits.Add(unit);
				}
			}
			if(listUnits.Count>0) {
				listUnits[listUnits.Count-1].IsPhraseEnd=true;
			}
			return listUnits;
		}

		///<summary>A period ends a sentence when a capital, a digit or nothing follows: not in "M.O.D. amalgam" or "21.5", nor after "No." before a number.</summary>
		private static bool IsSentenceEnd(string text,int index) {
			char c=text[index];
			if(c=='?' || c=='!' || c==';' || c=='\n' || c=='\r' || c=='\u2026') {
				return true;
			}
			if(c!='.') {
				return false;
			}
			int next=index+1;
			while(next<text.Length && (char.IsWhiteSpace(text[next]) || text[next]=='"' || text[next]=='\u201D')) {
				next++;
			}
			if(next==text.Length) {
				return true;
			}
			if(next==index+1 || char.IsLower(text[next]) || text[next]==',') {
				return false;
			}
			bool isAfterNo=index>=2 && char.ToLowerInvariant(text[index-1])=='o' && char.ToLowerInvariant(text[index-2])=='n' && (index==2 || !char.IsLetter(text[index-3]));
			return !(isAfterNo && char.IsDigit(text[next]));
		}

		private static ConditionUnit CreateUnit(string text,int offset) {
			int countSpaces=text.Length-text.TrimStart().Length;
			ConditionUnit unit=new ConditionUnit { Raw=text.Trim(),Start=offset+countSpaces };
			unit.IsCommaLast=unit.Raw.EndsWith(",",StringComparison.Ordinal);
			if(SpokenDental.IsSilence(text)) {
				return unit;
			}
			int endBefore=0;
			bool isCommaPending=false;
			foreach(SpokenToken token in SpokenDental.Tokenize(text)) {
				string source=text.Substring(token.Start,token.Length);
				string gap=text.Substring(endBefore,token.Start-endBefore);
				ConditionWord word=new ConditionWord { Token=token,Text=token.Text=="&" ? "and" : token.Text.Replace('\u2019','\''),Start=offset+token.Start,
					End=offset+token.Start+token.Length };
				bool isNumbers=unit.ListWords.Count>0 && unit.ListWords[unit.ListWords.Count-1].IsNumber && word.IsNumber;
				bool isHyphen=gap=="-" || gap=="\u2013" || gap=="/" || (isNumbers && (gap.Trim()=="-" || gap.Trim()=="\u2013"));
				word.IsHyphenBefore=isHyphen;
				word.IsCommaBefore=isCommaPending || gap.IndexOfAny(new[] { ',',':','\u2014','(',')' })>=0 || (!isHyphen && gap.IndexOfAny(new[] { '-','\u2013' })>=0);
				word.IsUpper=source.Any(x => char.IsLetter(x)) && !source.Any(x => char.IsLower(x));
				word.IsBad=token.IsNumberWord && (source.IndexOfAny(new[] { ',','.',':','/' })>=0 || source.Any(x => char.IsDigit(x)));
				if(unit.ListWords.Count>0 && gap.IndexOf('.')>=0) {
					unit.ListWords[unit.ListWords.Count-1].IsDotted=true;
				}
				endBefore=token.Start+token.Length;
				if(_hashSetFillers.Contains(word.Text)) {
					isCommaPending|=word.IsCommaBefore;
					continue;
				}
				isCommaPending=false;
				word.IsPhraseStart=unit.ListWords.Count==0;
				unit.ListWords.Add(word);
			}
			return unit;
		}
	}
}

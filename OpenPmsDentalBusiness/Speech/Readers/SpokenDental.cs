// Spoken dental words, as speech recognition writes them, turned into tokens the readers understand (SCRIBE-5; docs/specs/scribe-structured-entry.md,
// section 2): lower case, punctuation away, number words to numbers, digits kept as they were written, the spoken forms of a tooth in each tooth
// numbering of the program, and surfaces. Pure functions: no window, no database, no setting read here (the numbering is passed in).
// A word speech recognition is known to miswrite is never replaced here on its own; each function that reads a tooth, a side or a surface accepts the
// miswritten form only where the right one could stand. What is said is patient data: nothing here logs it or puts it in an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OpenPmsDentalBusiness.Speech.Readers {
	///<summary>One word or number of a phrase, with its place in the text it came from.</summary>
	public sealed class SpokenToken {
		///<summary>Lower case. For a number, its digits as they were written ("323", "03"), or the value of the number words ("23").</summary>
		public string Text { get; }
		///<summary>The value, or null when this is not a number or has more digits than SpokenDental.MAX_DIGITS.</summary>
		public int? Number { get; }
		///<summary>True for number words ("fourteen"), false for digits ("14"): digits run together may be several numbers, number words are one.</summary>
		public bool IsNumberWord { get; }
		///<summary>True for digits.</summary>
		public bool IsDigits { get; }
		public int Start { get; }
		public int Length { get; }

		internal SpokenToken(string text,int start,int length,bool isDigits=false,bool isNumberWord=false,int? number=null) {
			Text=text;
			Start=start;
			Length=length;
			IsDigits=isDigits;
			IsNumberWord=isNumberWord;
			Number=number;
		}

		///<summary>Words said are never written out by accident (a log, an exception, a debugger's trace).</summary>
		public override string ToString() {
			return nameof(SpokenToken);
		}
	}

	///<summary>A tooth read from tokens.</summary>
	public sealed class SpokenTooth {
		///<summary>As the database has it (Universal): "14", or "A" for a primary tooth.</summary>
		public string ToothNum { get; }
		///<summary>How many tokens it took.</summary>
		public int CountTokens { get; }

		internal SpokenTooth(string toothNum,int countTokens) {
			ToothNum=toothNum;
			CountTokens=countTokens;
		}

		///<summary>1 to 32, or -1 for a primary or supernumerary tooth, which a perio chart does not have.</summary>
		public int ToPermanent() {
			if(int.TryParse(ToothNum,NumberStyles.None,CultureInfo.InvariantCulture,out int tooth) && tooth>=1 && tooth<=32) {
				return tooth;
			}
			return -1;
		}
	}

	///<summary>See the head of this file.</summary>
	public static class SpokenDental {
		///<summary>Longer runs of digits are no number anyone dictates.</summary>
		public const int MAX_DIGITS=9;
		///<summary>A phrase is at most a few seconds; anything longer is not one, and is not read.</summary>
		public const int MAX_CHARS=1000;
		private static readonly string[] _arrayUnits={ "zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen",
			"fourteen","fifteen","sixteen","seventeen","eighteen","nineteen" };
		private static readonly string[] _arrayTens={ "twenty","thirty","forty","fifty","sixty","seventy","eighty","ninety" };
		///<summary>Letters of surfaces run together, as they are written for "M O" and the like. "do" is an ordinary word too: only where a surface may stand.
		///</summary>
		private static readonly HashSet<string> _hashSetSurfaceLetters=new HashSet<string>(StringComparer.Ordinal) { "mo","do","mod","mob","mol","dob","dol","ob","ol",
			"modb","modl","mobl","dobl","modbl","mi","di","mid","mif","dif","mil","dil","midf","midl","midfl" };

		#region Tokens
		///<summary>The words and numbers of a phrase, in order. Punctuation separates and is gone; a sign with a meaning ("%", "$") stays as a token of its own, so
		///that a reader does not read past it. "#" is the word "number" and "+" the word "plus". Empty when nothing was said.</summary>
		public static List<SpokenToken> Tokenize(string? text) {
			List<SpokenToken> listTokens=new List<SpokenToken>();
			if(string.IsNullOrWhiteSpace(text)) {
				return listTokens;
			}
			int i=0;
			while(i<text.Length) {
				char c=text[i];
				int start=i;
				if(c>='0' && c<='9') {
					while(i<text.Length && text[i]>='0' && text[i]<='9') {
						i++;
					}
					string digits=text.Substring(start,i-start);
					int? number=null;
					if(digits.Length<=MAX_DIGITS) {
						number=int.Parse(digits,NumberStyles.None,CultureInfo.InvariantCulture);
					}
					listTokens.Add(new SpokenToken(digits,start,digits.Length,isDigits:true,number:number));
					continue;
				}
				if(char.IsLetter(c)) {
					while(i<text.Length && (char.IsLetter(text[i]) || (IsApostrophe(text[i]) && i+1<text.Length && char.IsLetter(text[i+1])))) {
						i++;
					}
					listTokens.Add(new SpokenToken(text.Substring(start,i-start).ToLowerInvariant(),start,i-start));
					continue;
				}
				i++;
				if(c=='#') {
					listTokens.Add(new SpokenToken("number",start,1));
				}
				else if(c=='+') {
					listTokens.Add(new SpokenToken("plus",start,1));
				}
				else if(IsMinus(text,start)) {
					listTokens.Add(new SpokenToken("minus",start,1));
				}
				else if(!char.IsWhiteSpace(c) && !IsSeparator(c)) {
					listTokens.Add(new SpokenToken(c.ToString(),start,1));
				}
			}
			return CombineNumberWords(listTokens);
		}

		///<summary>True when the text holds no speech: nothing, punctuation only, or only a remark of the recogniser in brackets ("[BLANK_AUDIO]", "(music)").
		///</summary>
		public static bool IsSilence(string? text) {
			if(string.IsNullOrWhiteSpace(text)) {
				return true;
			}
			StringBuilder stringBuilder=new StringBuilder();
			int depth=0;
			for(int i=0;i<text.Length;i++) {
				if(text[i]=='[' || text[i]=='(') {
					depth++;
				}
				else if((text[i]==']' || text[i]==')') && depth>0) {
					depth--;
				}
				else if(depth==0) {
					stringBuilder.Append(text[i]);
				}
			}
			return Tokenize(stringBuilder.ToString()).Count==0;
		}

		///<summary>The phrase with the design's normalising: lower case, no punctuation, numbers as digits, run-together digits as they were written. With a numbering,
		///also each named tooth as "#" and its label in that numbering, sides in one spelling, and surfaces as letters ("MOD").</summary>
		public static string Normalize(string? text,ToothNumberingNomenclature? numbering=null) {
			List<SpokenToken> listTokens=Tokenize(text);
			List<string> listWords=new List<string>();
			int i=0;
			while(i<listTokens.Count) {
				if(numbering!=null) {
					SpokenTooth? spokenTooth=ReadNamedTooth(listTokens,i,numbering.Value);
					if(spokenTooth!=null) {
						listWords.Add("#"+Tooth.Display(spokenTooth.ToothNum,numbering.Value));
						i+=spokenTooth.CountTokens;
						continue;
					}
					string surfaces=ReadSurfaces(listTokens,i,out int countTokens);
					if(surfaces.Length>1) {
						listWords.Add(surfaces);
						i+=countTokens;
						continue;
					}
					if(IsFacial(listTokens[i].Text)) {
						listWords.Add("facial");
						i++;
						continue;
					}
					if(IsLingual(listTokens[i].Text)) {
						listWords.Add("lingual");
						i++;
						continue;
					}
				}
				listWords.Add(listTokens[i].Text);
				i++;
			}
			return string.Join(" ",listWords);
		}

		private static bool IsApostrophe(char c) {
			return c=='\'' || c=='\u2019';
		}

		private static bool IsSeparator(char c) {
			return ".,;:!?\"'()[]/-_".IndexOf(c)>=0 || c=='\u2013' || c=='\u2014' || c=='\u2026' || c=='\u2018' || c=='\u2019' || c=='\u201C' || c=='\u201D';
		}

		///<summary>"-8" and "8-" (Haderup) stand alone on their open side; the hyphens of "3-2-3" and "twenty-three" do not, and " - " is a dash.</summary>
		private static bool IsMinus(string text,int index) {
			if(text[index]!='-') {
				return false;
			}
			bool isDigitBefore=index>0 && text[index-1]>='0' && text[index-1]<='9';
			bool isDigitAfter=index+1<text.Length && text[index+1]>='0' && text[index+1]<='9';
			bool isOpenBefore=index==0 || char.IsWhiteSpace(text[index-1]) || text[index-1]=='#';
			bool isOpenAfter=index+1==text.Length || char.IsWhiteSpace(text[index+1]) || text[index+1]==',' || text[index+1]=='.';
			return (isOpenBefore && isDigitAfter) || (isDigitBefore && isOpenAfter);
		}

		///<summary>Number words to numbers. "Twenty" and a following "three" are always 23, whatever the recogniser put between them: a reader that expects 20 and
		///3 then finds a number too few and reads nothing, which is right, because the two sound the same.</summary>
		private static List<SpokenToken> CombineNumberWords(List<SpokenToken> listTokens) {
			List<SpokenToken> listCombined=new List<SpokenToken>();
			for(int i=0;i<listTokens.Count;i++) {
				SpokenToken token=listTokens[i];
				if(token.IsDigits) {
					listCombined.Add(token);
					continue;
				}
				int unit=GetUnit(token.Text);
				if(unit>=0) {
					listCombined.Add(CreateNumberWord(unit,token,token));
					continue;
				}
				int idxTens=Array.IndexOf(_arrayTens,token.Text);
				if(idxTens<0) {
					listCombined.Add(token);
					continue;
				}
				int number=(idxTens+2)*10;
				SpokenToken tokenLast=token;
				if(i+1<listTokens.Count) {
					SpokenToken tokenNext=listTokens[i+1];
					int unitNext=GetUnit(tokenNext.Text);
					if(tokenNext.IsDigits && tokenNext.Text.Length==1) {
						unitNext=tokenNext.Number??0;
					}
					if(unitNext>=1 && unitNext<=9) {
						number+=unitNext;
						tokenLast=tokenNext;
						i++;
					}
				}
				listCombined.Add(CreateNumberWord(number,token,tokenLast));
			}
			return listCombined;
		}

		private static SpokenToken CreateNumberWord(int number,SpokenToken tokenFirst,SpokenToken tokenLast) {
			return new SpokenToken(number.ToString(CultureInfo.InvariantCulture),tokenFirst.Start,tokenLast.Start+tokenLast.Length-tokenFirst.Start,
				isNumberWord:true,number:number);
		}

		private static int GetUnit(string text) {
			if(text=="eightteen") {//the spelling of the voice commands this replaces
				return 18;
			}
			return Array.IndexOf(_arrayUnits,text);
		}
		#endregion Tokens

		#region Numbers
		///<summary>The number of a token where a number must stand: also "to" and "too" for two, and "for" for four. Null when it can be none.</summary>
		public static int? GetNumber(SpokenToken token) {
			if(token.Number!=null) {
				return token.Number;
			}
			if(token.Text=="to" || token.Text=="too") {
				return 2;
			}
			if(token.Text=="for") {
				return 4;
			}
			return null;
		}

		///<summary>True for a word that is a number only where nothing else can stand ("to", "too", "for").</summary>
		public static bool IsNumberByMishearing(SpokenToken token) {
			return token.Number==null && GetNumber(token)!=null;
		}
		#endregion Numbers

		#region Sides and surfaces
		public static bool IsFacial(string word) {
			return word=="facial" || word=="buccal" || word=="buckle" || word=="labial";
		}

		public static bool IsLingual(string word) {
			return word=="lingual" || word=="palatal";
		}

		///<summary>The surfaces said at a place where surfaces may stand, as letters in the order said ("MOD"), or "" for none: "mesial occlusal distal", "M O D",
		///"MOD", "ammo" for MO, "buckle" for buccal. A surface said twice ends them.</summary>
		public static string ReadSurfaces(IReadOnlyList<SpokenToken> listTokens,int index,out int countTokens) {
			countTokens=0;
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=index;i<listTokens.Count;i++) {
				string letters=GetSurfaceLetters(listTokens[i].Text);
				if(letters=="" || letters.Any(x => stringBuilder.ToString().IndexOf(x)>=0)) {
					break;
				}
				stringBuilder.Append(letters);
				countTokens++;
			}
			return stringBuilder.ToString();
		}

		private static string GetSurfaceLetters(string word) {
			switch(word) {
				case "mesial":
				case "m":
					return "M";
				case "occlusal":
				case "o":
					return "O";
				case "distal":
				case "d":
					return "D";
				case "incisal":
				case "i":
					return "I";
				case "buccal":
				case "buckle":
				case "b":
					return "B";
				case "facial":
				case "labial":
				case "f":
					return "F";
				case "lingual":
				case "palatal":
				case "l":
					return "L";
				case "ammo":
					return "MO";
				default:
					return _hashSetSurfaceLetters.Contains(word) ? word.ToUpperInvariant() : "";
			}
		}
		#endregion Sides and surfaces

		#region Teeth
		///<summary>A tooth named at this place: "tooth fourteen", "tooth number 14", "#14", "upper right six" (Palmer needs no "tooth"), and "two fourteen" or "to
		///fourteen" for "tooth fourteen". Null when no tooth is named here. "Two" stands for "tooth" only before a number written as a word above nine: "2 14" may
		///as well be the digits 2, 1 and 4.</summary>
		public static SpokenTooth? ReadNamedTooth(IReadOnlyList<SpokenToken> listTokens,int index,ToothNumberingNomenclature numbering) {
			if(index>=listTokens.Count) {
				return null;
			}
			string word=listTokens[index].Text;
			int countWords=0;
			if(word=="tooth") {
				countWords=1;
				if(index+1<listTokens.Count && listTokens[index+1].Text=="number") {
					countWords=2;
				}
			}
			else if(word=="number") {
				countWords=1;
			}
			if(countWords>0) {
				return AddTokens(ReadToothNumber(listTokens,index+countWords,numbering),countWords);
			}
			if(numbering==ToothNumberingNomenclature.Palmer) {
				SpokenTooth? spokenTooth=ReadToothNumber(listTokens,index,numbering);
				if(spokenTooth!=null) {
					return spokenTooth;
				}
			}
			if(!IsToothByMishearing(listTokens[index]) || index+1>=listTokens.Count) {
				return null;
			}
			if(numbering==ToothNumberingNomenclature.Palmer) {
				return AddTokens(ReadToothNumber(listTokens,index+1,numbering),1);
			}
			if(!listTokens[index+1].IsNumberWord || listTokens[index+1].Number<10) {
				return null;
			}
			return AddTokens(ReadToothNumber(listTokens,index+1,numbering),1);
		}

		///<summary>"Two", "to" and "too", which are written for "tooth". Not the digit 2.</summary>
		public static bool IsToothByMishearing(SpokenToken token) {
			return (token.IsNumberWord && token.Number==2) || token.Text=="to" || token.Text=="too";
		}

		private static SpokenTooth? AddTokens(SpokenTooth? spokenTooth,int countTokens) {
			return spokenTooth==null ? null : new SpokenTooth(spokenTooth.ToothNum,spokenTooth.CountTokens+countTokens);
		}

		///<summary>The number of a tooth where only a tooth can stand (after "tooth", or "go to"), in the practice's numbering, or null when there is none:
		///Universal "fourteen", "14"; FDI "one four", "fourteen", "14"; Haderup "four plus", "plus four", "4+"; Palmer "upper right six", "UR6". A run of more than
		///two digits is refused: where the tooth ends in it cannot be known.</summary>
		public static SpokenTooth? ReadToothNumber(IReadOnlyList<SpokenToken> listTokens,int index,ToothNumberingNomenclature numbering) {
			if(index>=listTokens.Count) {
				return null;
			}
			switch(numbering) {
				case ToothNumberingNomenclature.Universal:
					return CreateTooth(GetToothDigits(listTokens[index]),numbering,1);
				case ToothNumberingNomenclature.FDI:
					string label=GetToothDigits(listTokens[index]);
					if(label.Length==2) {
						return CreateTooth(label,numbering,1);
					}
					if(label.Length!=1 || index+1>=listTokens.Count) {
						return null;
					}
					string labelSecond=GetToothDigits(listTokens[index+1]);
					if(labelSecond.Length!=1) {
						return null;
					}
					return CreateTooth(label+labelSecond,numbering,2);
				case ToothNumberingNomenclature.Haderup:
					if(index+1>=listTokens.Count) {
						return null;
					}
					string sign=GetSign(listTokens[index]);
					if(sign!="") {
						return CreateTooth(sign+GetToothDigits(listTokens[index+1]),numbering,2);
					}
					sign=GetSign(listTokens[index+1]);
					if(sign=="") {
						return null;
					}
					return CreateTooth(GetToothDigits(listTokens[index])+sign,numbering,2);
				case ToothNumberingNomenclature.Palmer:
					string quadrant=ReadQuadrant(listTokens,index,out int countTokens);
					if(quadrant=="" || index+countTokens>=listTokens.Count) {
						return null;
					}
					return CreateTooth(quadrant+GetToothDigits(listTokens[index+countTokens]),numbering,countTokens+1);
				default:
					return null;
			}
		}

		///<summary>The primary tooth of a letter at this place, in the numberings that name primary teeth by letters (SCRIBE-2): "A" to "T" in Universal and Haderup, "upper
		///right E" and "URE" in Palmer; null in FDI, whose primary teeth are numbers. "A", "I" and the letters of surfaces are words of their own: whether a letter can be a
		///tooth here is the reader's to decide.</summary>
		public static SpokenTooth? ReadPrimaryLetter(IReadOnlyList<SpokenToken> listTokens,int index,ToothNumberingNomenclature numbering) {
			if(index>=listTokens.Count) {
				return null;
			}
			string letter=listTokens[index].Text;
			if(numbering==ToothNumberingNomenclature.Universal || numbering==ToothNumberingNomenclature.Haderup) {
				return letter.Length==1 && letter[0]>='a' && letter[0]<='t' ? CreateTooth(letter.ToUpperInvariant(),numbering,1) : null;
			}
			if(numbering!=ToothNumberingNomenclature.Palmer) {
				return null;
			}
			if(letter.Length==3 && letter[2]>='a' && letter[2]<='e') {
				return CreateTooth(letter.ToUpperInvariant(),numbering,1);
			}
			string quadrant=ReadQuadrant(listTokens,index,out int countTokens);
			if(quadrant=="" || index+countTokens>=listTokens.Count) {
				return null;
			}
			letter=listTokens[index+countTokens].Text;
			return letter.Length==1 && letter[0]>='a' && letter[0]<='e' ? CreateTooth(quadrant+letter.ToUpperInvariant(),numbering,countTokens+1) : null;
		}

		///<summary>True for "14" where it is a permanent tooth, in the numberings that name teeth by numbers alone.</summary>
		public static bool IsToothOfTwoDigits(string label,ToothNumberingNomenclature numbering) {
			if(label.Length!=2 || (numbering!=ToothNumberingNomenclature.Universal && numbering!=ToothNumberingNomenclature.FDI)) {
				return false;
			}
			SpokenTooth? spokenTooth=CreateTooth(label,numbering,1);
			return spokenTooth!=null && spokenTooth.ToPermanent()!=-1;
		}

		///<summary>The digits of a tooth's number, "" when the token cannot be one. "03" is not a tooth.</summary>
		private static string GetToothDigits(SpokenToken token) {
			int? number=GetNumber(token);
			if(number==null || number<1 || number>99 || (token.IsDigits && (token.Text.Length>2 || token.Text[0]=='0'))) {
				return "";
			}
			return number.Value.ToString(CultureInfo.InvariantCulture);
		}

		private static string GetSign(SpokenToken token) {
			return token.Text=="plus" ? "+" : (token.Text=="minus" ? "-" : "");
		}

		///<summary>"UR", "UL", "LR" or "LL", or "" for none: "upper right", "right upper", "maxillary left", "UR", "U R".</summary>
		public static string ReadQuadrant(IReadOnlyList<SpokenToken> listTokens,int index,out int countTokens) {
			countTokens=1;
			string word=listTokens[index].Text;
			if(word=="ur" || word=="ul" || word=="lr" || word=="ll") {
				return word.ToUpperInvariant();
			}
			if(index+1>=listTokens.Count) {
				return "";
			}
			countTokens=2;
			string wordNext=listTokens[index+1].Text;
			string arch=GetArch(word);
			if(arch!="") {
				string half=GetHalf(wordNext);
				return half=="" ? "" : arch+half;
			}
			arch=GetArch(wordNext);
			string halfFirst=GetHalf(word);
			//"L" alone is lower or left; the letters are only read in the order the labels have, "U R"
			return arch=="" || halfFirst=="" || word.Length==1 || wordNext.Length==1 ? "" : arch+halfFirst;
		}

		private static string GetArch(string word) {
			switch(word) {
				case "upper":
				case "maxillary":
				case "u":
					return "U";
				case "lower":
				case "mandibular":
				case "l":
					return "L";
				default:
					return "";
			}
		}

		private static string GetHalf(string word) {
			switch(word) {
				case "right":
				case "r":
					return "R";
				case "left":
				case "l":
					return "L";
				default:
					return "";
			}
		}

		private static SpokenTooth? CreateTooth(string label,ToothNumberingNomenclature numbering,int countTokens) {
			if(!Tooth.IsValidEntry(label,numbering)) {
				return null;
			}
			string toothNum=Tooth.Parse(label,numbering);
			if(Tooth.IsSuperNum(toothNum)) {
				return null;
			}
			return new SpokenTooth(toothNum,countTokens);
		}
		#endregion Teeth
	}
}

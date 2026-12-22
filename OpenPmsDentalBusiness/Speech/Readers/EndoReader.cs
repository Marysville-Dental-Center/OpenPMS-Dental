// Spoken endodontic measurements, already transcribed to text, into a line for the root canal's procedure note (SCRIBE-2; docs/specs/scribe-structured-entry.md, section
// 4; the grammar as built is in docs/port-notes/SCRIBE-2.md): the tooth, and for each canal its working length, reference point and file size. A phrase is read whole or
// not at all, and two numbers side by side are never told apart by guess: a file size is said as one ("size 25", "25 file").
// What is said is patient data: it is in the answer and nowhere else, never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Speech.Readers {
	///<summary>One canal's measurements.</summary>
	public sealed class EndoCanal {
		///<summary>As it is written in a note: MB, MB2, ML, D, "Canal" for the only one.</summary>
		public string Canal { get; internal set; }="";
		///<summary>Working length in millimetres.</summary>
		public decimal Length { get; internal set; }
		///<summary>"MB cusp", "incisal edge", or "" when it was not said.</summary>
		public string ReferencePoint { get; internal set; }="";
		///<summary>The file's size, or 0 when it was not said.</summary>
		public int FileSize { get; internal set; }
	}

	///<summary>The answer to a phrase.</summary>
	public sealed class EndoReading {
		///<summary>As the database has it, or "" when nothing was read.</summary>
		public string ToothNum { get; internal set; }="";
		public IReadOnlyList<EndoCanal> ListCanals { get; internal set; }=Array.Empty<EndoCanal>();
		///<summary>For the note: "#30: MB 21 mm, reference MB cusp, file 25; ML 20.5 mm". Empty when nothing was read.</summary>
		public string Line { get; internal set; }="";
		///<summary>What was said, when it was not read.</summary>
		public string WordsNotRead { get; internal set; }="";
		///<summary>Canals were read, and the tooth was not said: name it.</summary>
		public bool IsToothMissing { get; internal set; }

		public bool IsRead {
			get {
				return ListCanals.Count>0;
			}
		}

		public override string ToString() {
			return nameof(EndoReading);
		}
	}

	///<summary>Reads one root canal's or one visit's measurements. A tooth named holds for the phrases after it, until one is lost or not read.</summary>
	public sealed class EndoReader {
		public const decimal LENGTH_MIN=10;
		public const decimal LENGTH_MAX=35;
		private static readonly int[] _arrayFileSizes={ 6,8,10,15,20,25,30,35,40,45,50,55,60,70,80,90,100,110,120,130,140 };
		///<summary>The longest first.</summary>
		private static readonly (string[] Words,string Name)[] _arrayPlaces=Pairs("mesial buccal","MB","mesiobuccal","MB","mesio buccal","MB","mesial lingual","ML","mesiolingual","ML",
			"mesio lingual","ML","distal buccal","DB","distobuccal","DB","disto buccal","DB","distal lingual","DL","distolingual","DL","disto lingual","DL","mid mesial","MM",
			"middle mesial","MM","mb","MB","ml","ML","db","DB","dl","DL","mesial","M","distal","D","buccal","B","buckle","B","palatal","P","lingual","L",
			"m","M","d","D","b","B","p","P","l","L");
		private static readonly (string[] Words,string Name)[] _arrayReferences=Pairs("incisal edge","incisal edge","mesial marginal ridge","mesial marginal ridge","distal marginal ridge",
			"distal marginal ridge","occlusal surface","occlusal surface","cusp tip","cusp tip");
		private static readonly HashSet<string> _hashSetFillers=new HashSet<string>(StringComparer.Ordinal) { "um","uh","er","ah","hmm" };

		private readonly ToothNumberingNomenclature _numbering;
		private string _toothNum="";
		private List<SpokenToken> _listTokens=new List<SpokenToken>();
		private string _text="";

		private static (string[],string)[] Pairs(params string[] arrayPairs) {
			return Enumerable.Range(0,arrayPairs.Length/2).Select(x => (arrayPairs[x*2].Split(' '),arrayPairs[x*2+1])).OrderByDescending(x => x.Item1.Length).ToArray();
		}

		public EndoReader(ToothNumberingNomenclature numbering) {
			_numbering=numbering;
		}

		///<summary>The tooth of the root canal's procedure, when the note's window knows it.</summary>
		public void SetTooth(string toothNum) {
			_toothNum=toothNum??"";
		}

		///<summary>A phrase was lost: it may have named another tooth.</summary>
		public void Lost() {
			_toothNum="";
		}

		public EndoReading Read(string? text) {
			_text=(text??"").Trim();
			_listTokens=SpokenDental.Tokenize(_text).FindAll(x => !_hashSetFillers.Contains(x.Text));
			int index=0;
			string toothNum=_toothNum;
			SpokenTooth? spokenTooth=ReadTooth();
			if(spokenTooth!=null) {
				toothNum=spokenTooth.ToothNum;
				index=spokenTooth.CountTokens;
			}
			List<EndoCanal> listCanals=new List<EndoCanal>();
			while(index<_listTokens.Count) {
				index=Skip(index,"and","then");
				EndoCanal? endoCanal=ReadCanal(ref index);
				if(endoCanal==null || listCanals.Exists(x => x.Canal==endoCanal.Canal)) {
					listCanals.Clear();
					break;
				}
				listCanals.Add(endoCanal);
			}
			if(spokenTooth!=null && spokenTooth.CountTokens==_listTokens.Count) {
				_toothNum=toothNum;//"Tooth thirty" alone: the canals follow.
				return new EndoReading { ToothNum=toothNum };
			}
			if(listCanals.Count==0 || toothNum=="") {
				_toothNum="";
				return new EndoReading { WordsNotRead=_text,IsToothMissing=listCanals.Count>0 };
			}
			_toothNum=toothNum;
			return new EndoReading { ToothNum=toothNum,ListCanals=listCanals,Line="#"+Tooth.Display(toothNum,_numbering)+": "+string.Join("; ",listCanals.Select(x => GetText(x))) };
		}

		private static string GetText(EndoCanal endoCanal) {
			return endoCanal.Canal+" "+endoCanal.Length.ToString("0.##",CultureInfo.InvariantCulture)+" mm"
				+(endoCanal.ReferencePoint=="" ? "" : ", reference "+endoCanal.ReferencePoint)
				+(endoCanal.FileSize==0 ? "" : ", file "+endoCanal.FileSize.ToString(CultureInfo.InvariantCulture));
		}

		#region Parts
		private string W(int index) {
			return index>=0 && index<_listTokens.Count ? _listTokens[index].Text : "";
		}

		private int Skip(int index,params string[] arrayWords) {
			while(arrayWords.Contains(W(index))) {
				index++;
			}
			return index;
		}

		///<summary>"Tooth thirty", "number 30", or the number alone before a canal.</summary>
		private SpokenTooth? ReadTooth() {
			SpokenTooth? spokenTooth=SpokenDental.ReadNamedTooth(_listTokens,0,_numbering);
			if(spokenTooth!=null || _listTokens.Count==0 || _listTokens[0].Number==null) {
				return spokenTooth;
			}
			spokenTooth=SpokenDental.ReadToothNumber(_listTokens,0,_numbering);
			return spokenTooth!=null && ReadName(_arrayPlaces,spokenTooth.CountTokens,out _)!="" ? spokenTooth : null;
		}

		private string ReadName((string[] Words,string Name)[] arrayNames,int index,out int end) {
			foreach((string[] arrayWords,string name) in arrayNames) {
				if(Enumerable.Range(0,arrayWords.Length).All(x => W(index+x)==arrayWords[x])) {
					end=index+arrayWords.Length;
					return name;
				}
			}
			end=index;
			return "";
		}

		private EndoCanal? ReadCanal(ref int index) {
			EndoCanal endoCanal=new EndoCanal();
			index=Skip(index,"the");
			endoCanal.Canal=ReadName(_arrayPlaces,index,out int end);
			if(endoCanal.Canal=="") {
				end=Skip(index,"single");
				if(W(end)!="canal") {
					return null;
				}
				endoCanal.Canal="Canal";
				end++;
			}
			else {
				if(endoCanal.Canal=="MB" && end<_listTokens.Count && (_listTokens[end].Number==1 || _listTokens[end].Number==2) && _listTokens[end].Text.Length==1) {
					endoCanal.Canal+=W(end);//"MB two"
					end++;
				}
				end=Skip(end,"canal");
			}
			end=Skip(end,"working","length","is","at","measures","to");
			decimal? length=ReadLength(ref end);
			if(length==null) {
				return null;
			}
			endoCanal.Length=length.Value;
			end=Skip(end,"mm","millimeter","millimeters","millimetre","millimetres");
			for(int i=0;i<2;i++) {
				if(endoCanal.ReferencePoint=="") {
					endoCanal.ReferencePoint=ReadReference(ref end);
				}
				if(endoCanal.FileSize==0) {
					endoCanal.FileSize=ReadFile(ref end);
				}
			}
			index=end;
			return endoCanal;
		}

		///<summary>"21", "21.5", "twenty-one and a half", "twenty point five". Null when it is no length, or when another number follows it and nothing says whose it is.
		///</summary>
		private decimal? ReadLength(ref int index) {
			if(index>=_listTokens.Count || _listTokens[index].Number==null) {
				return null;
			}
			SpokenToken token=_listTokens[index];
			string source=_text.Substring(token.Start,token.Length);
			if(token.IsNumberWord && source.IndexOfAny(new[] { ',','.' })>=0) {
				return null;
			}
			decimal length=token.Number!.Value;
			index++;
			if(W(index)=="and" && W(index+1)=="a" && W(index+2)=="half") {
				length+=0.5m;
				index+=3;
			}
			else {
				bool isPoint=W(index)=="point";
				int indexDigit=isPoint ? index+1 : index;
				if(indexDigit<_listTokens.Count && (isPoint || _text.Substring(token.Start+token.Length,_listTokens[indexDigit].Start-token.Start-token.Length)==".")) {
					if(_listTokens[indexDigit].Number==null || W(indexDigit).Length!=1) {
						return null;
					}
					length+=_listTokens[indexDigit].Number!.Value/10m;
					index=indexDigit+1;
				}
			}
			if(index<_listTokens.Count && _listTokens[index].Number!=null && W(index+1)!="file") {
				return null;
			}
			return length>=LENGTH_MIN && length<=LENGTH_MAX ? length : (decimal?)null;
		}

		///<summary>"From the MB cusp", "reference point incisal edge", "buccal cusp reference". Leaves index alone when none stands here.</summary>
		private string ReadReference(ref int index) {
			int i=Skip(index,"from","to","at","using","with","reference","point","is","the");
			string name=ReadName(_arrayReferences,i,out int end);
			if(name=="") {
				string place=ReadName(_arrayPlaces,i,out end);
				if(place=="" || W(end)!="cusp") {
					return "";
				}
				end=Skip(end+1,"tip");
				name=place+" cusp";
			}
			index=Skip(end,"reference","point");
			return name;
		}

		///<summary>"Size 25", "file size 25", "master apical file 30", "25 file". 0 and index alone when none stands here.</summary>
		private int ReadFile(ref int index) {
			int i=Skip(index,"to","a","with","number");
			int afterNames=Skip(i,"master","apical","file","size","number");
			if(afterNames>=_listTokens.Count || _listTokens[afterNames].Number==null) {
				return 0;
			}
			int size=_listTokens[afterNames].Number!.Value;
			bool isNamed=Enumerable.Range(i,afterNames-i).Any(x => W(x)=="file" || W(x)=="size");
			int end=afterNames+1;
			if(W(end)=="file") {
				isNamed=true;
				end++;
			}
			if(!isNamed || !_arrayFileSizes.Contains(size)) {
				return 0;
			}
			index=end;
			return size;
		}
		#endregion Parts
	}
}

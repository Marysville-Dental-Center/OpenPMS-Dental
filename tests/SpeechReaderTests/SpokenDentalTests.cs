// The normaliser (SCRIBE-5; docs/specs/scribe-structured-entry.md, section 2): numbers, teeth in every numbering the program has, surfaces, and the words
// speech recognition is known to miswrite. Synthetic phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class SpokenDentalTests {
		private static readonly string[] _arrayUnits={ "zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen",
			"fourteen","fifteen","sixteen","seventeen","eighteen","nineteen" };
		private static readonly string[] _arrayTens={ "twenty","thirty","forty","fifty","sixty","seventy","eighty","ninety" };

		internal static string Spell(int number) {
			if(number<20) {
				return _arrayUnits[number];
			}
			return _arrayTens[number/10-2]+(number%10==0 ? "" : " "+_arrayUnits[number%10]);
		}

		[TestMethod]
		[DataRow("Three, two, three.","3 2 3")]
		[DataRow("3-2-3","3 2 3")]
		[DataRow("3.2.3","3 2 3")]
		[DataRow("3:23","3 23")]
		[DataRow("323","323")]
		[DataRow("445","445")]
		[DataRow("Tooth Twenty-Three","tooth 23")]
		[DataRow("tooth twenty three","tooth 23")]
		[DataRow("tooth twenty, three","tooth 23")]
		[DataRow("Thirty 2","32")]
		[DataRow("twenty ten","20 10")]
		[DataRow("eightteen eighteen","18 18")]
		[DataRow("zero","0")]
		[DataRow("#14","number 14")]
		[DataRow("four plus, plus four, 4+","4 plus plus 4 4 plus")]
		[DataRow("-8 and 8-","minus 8 and 8 minus")]
		[DataRow("3 - 2 - 3","3 2 3")]
		[DataRow("20%","20 %")]
		[DataRow("Don\u2019t \u201Cprobe\u201D \u2014 yet\u2026","don\u2019t probe yet")]
		[DataRow("  ","")]
		[DataRow(null,"")]
		public void WordsAndNumbers(string? text,string expected) {
			Assert.AreEqual(expected,SpokenDental.Normalize(text));
		}

		[TestMethod]
		public void EveryNumberUpToNinetyNine() {
			for(int i=0;i<100;i++) {
				List<SpokenToken> listTokens=SpokenDental.Tokenize(Spell(i));
				Assert.AreEqual(1,listTokens.Count,Spell(i));
				Assert.AreEqual(i,listTokens[0].Number,Spell(i));
				Assert.AreEqual(Spell(i).Length,listTokens[0].Length,"The words it came from");
			}
		}

		[TestMethod]
		public void ATokenSaysNothingOfWhatWasSaid() {
			Assert.AreEqual("SpokenToken",SpokenDental.Tokenize("patient")[0].ToString());
		}

		[TestMethod]
		[DataRow("",true)]
		[DataRow(" . ",true)]
		[DataRow("[BLANK_AUDIO]",true)]
		[DataRow("(suction) [music]",true)]
		[DataRow("[noise] three",false)]
		[DataRow("you",false)]
		public void Silence(string text,bool isSilence) {
			Assert.AreEqual(isSilence,SpokenDental.IsSilence(text));
		}

		#region Teeth
		///<summary>The 32 teeth in each numbering, in each form they are said and written.</summary>
		[TestMethod]
		[DataRow(ToothNumberingNomenclature.Universal)]
		[DataRow(ToothNumberingNomenclature.FDI)]
		[DataRow(ToothNumberingNomenclature.Haderup)]
		[DataRow(ToothNumberingNomenclature.Palmer)]
		public void EveryToothInEveryForm(ToothNumberingNomenclature numbering) {
			for(int tooth=1;tooth<=32;tooth++) {
				string toothNum=tooth.ToString(CultureInfo.InvariantCulture);
				string label=Tooth.Display(toothNum,numbering);
				foreach(string form in GetForms(label,numbering)) {
					foreach(string prefix in new[] { "tooth ","Tooth number ","tooth, ","#" }) {
						List<SpokenToken> listTokens=SpokenDental.Tokenize(prefix+form+" facial");
						SpokenTooth? spokenTooth=SpokenDental.ReadNamedTooth(listTokens,0,numbering);
						Assert.IsNotNull(spokenTooth,numbering+": "+prefix+form);
						Assert.AreEqual(toothNum,spokenTooth.ToothNum,numbering+": "+prefix+form);
						Assert.AreEqual(tooth,spokenTooth.ToPermanent());
						Assert.AreEqual(listTokens.Count-1,spokenTooth.CountTokens,"The rest of the phrase is left: "+prefix+form);
						Assert.AreEqual("#"+label+" facial",SpokenDental.Normalize(prefix+form+" facial",numbering));
					}
				}
			}
		}

		internal static List<string> GetForms(string label,ToothNumberingNomenclature numbering) {
			List<string> listForms=new List<string> { label };
			switch(numbering) {
				case ToothNumberingNomenclature.Universal:
					listForms.Add(Spell(int.Parse(label,CultureInfo.InvariantCulture)));
					break;
				case ToothNumberingNomenclature.FDI:
					listForms.Add(Spell(int.Parse(label,CultureInfo.InvariantCulture)));
					listForms.Add(Spell(label[0]-'0')+" "+Spell(label[1]-'0'));
					listForms.Add(label[0]+" "+label[1]);
					break;
				case ToothNumberingNomenclature.Haderup:
					listForms.Add(string.Join(" ",label.Select(x => x=='+' ? "plus" : (x=='-' ? "minus" : Spell(x-'0')))));
					break;
				case ToothNumberingNomenclature.Palmer:
					string arch=label[0]=='U' ? "upper" : "lower";
					string half=label[1]=='R' ? "right" : "left";
					string number=Spell(label[2]-'0');
					listForms.Add(arch+" "+half+" "+number);
					listForms.Add(half+" "+arch+" "+number);
					listForms.Add((label[0]=='U' ? "maxillary " : "mandibular ")+half+" "+number);
					listForms.Add(label[0]+" "+label[1]+" "+label[2]);
					break;
			}
			return listForms;
		}

		[TestMethod]
		//"Two" is "tooth" only before a number said as one word above nine
		[DataRow("two fourteen",ToothNumberingNomenclature.Universal,"14")]
		[DataRow("to fourteen",ToothNumberingNomenclature.Universal,"14")]
		[DataRow("too twenty-three",ToothNumberingNomenclature.Universal,"23")]
		[DataRow("two twenty three",ToothNumberingNomenclature.FDI,"11")]
		[DataRow("two upper right six",ToothNumberingNomenclature.Palmer,"3")]
		[DataRow("tooth two",ToothNumberingNomenclature.Universal,"2")]
		[DataRow("tooth to",ToothNumberingNomenclature.Universal,"2")]
		[DataRow("tooth for",ToothNumberingNomenclature.Universal,"4")]
		[DataRow("tooth to for",ToothNumberingNomenclature.FDI,"12")]
		[DataRow("tooth 55",ToothNumberingNomenclature.FDI,"A")]
		//Not a tooth
		[DataRow("two three",ToothNumberingNomenclature.Universal,"")]
		[DataRow("two 14",ToothNumberingNomenclature.Universal,"")]
		[DataRow("2 14",ToothNumberingNomenclature.Universal,"")]
		[DataRow("2 fourteen",ToothNumberingNomenclature.Universal,"")]
		[DataRow("for fourteen",ToothNumberingNomenclature.Universal,"")]
		[DataRow("fourteen",ToothNumberingNomenclature.Universal,"")]
		[DataRow("tooth",ToothNumberingNomenclature.Universal,"")]
		[DataRow("tooth zero",ToothNumberingNomenclature.Universal,"")]
		[DataRow("tooth 33",ToothNumberingNomenclature.Universal,"")]
		[DataRow("tooth 51",ToothNumberingNomenclature.Universal,"")]
		[DataRow("tooth 03",ToothNumberingNomenclature.Universal,"")]
		[DataRow("tooth 143",ToothNumberingNomenclature.Universal,"")]
		[DataRow("tooth nineteen",ToothNumberingNomenclature.FDI,"")]
		[DataRow("tooth one",ToothNumberingNomenclature.FDI,"")]
		[DataRow("tooth one nine",ToothNumberingNomenclature.FDI,"")]
		[DataRow("tooth 99",ToothNumberingNomenclature.FDI,"")]
		[DataRow("tooth eight",ToothNumberingNomenclature.Haderup,"")]
		[DataRow("tooth nine plus",ToothNumberingNomenclature.Haderup,"")]
		[DataRow("tooth six",ToothNumberingNomenclature.Palmer,"")]
		[DataRow("tooth upper right nine",ToothNumberingNomenclature.Palmer,"")]
		[DataRow("upper right",ToothNumberingNomenclature.Palmer,"")]
		[DataRow("upper right six",ToothNumberingNomenclature.Universal,"")]
		public void ToothOrNot(string text,ToothNumberingNomenclature numbering,string toothNum) {
			Assert.AreEqual(toothNum,SpokenDental.ReadNamedTooth(SpokenDental.Tokenize(text),0,numbering)?.ToothNum??"");
		}
		#endregion Teeth

		[TestMethod]
		[DataRow("mesial occlusal distal amalgam","MOD",3)]
		[DataRow("M.O.D. amalgam","MOD",3)]
		[DataRow("MOD amalgam","MOD",1)]
		[DataRow("ammo amalgam","MO",1)]
		[DataRow("Occlusal, buckle","OB",2)]
		[DataRow("buccal","B",1)]
		[DataRow("mesial mesial","M",1)]
		[DataRow("MOD distal","MOD",1)]
		[DataRow("do","DO",1)]
		[DataRow("amalgam","",0)]
		[DataRow("","",0)]
		public void Surfaces(string text,string letters,int countTokens) {
			Assert.AreEqual(letters,SpokenDental.ReadSurfaces(SpokenDental.Tokenize(text),0,out int count));
			Assert.AreEqual(countTokens,count);
		}

		[TestMethod]
		public void APhraseWithTeethAndSurfaces() {
			Assert.AreEqual("#14 MO amalgam",SpokenDental.Normalize("Two fourteen ammo amalgam.",ToothNumberingNomenclature.Universal));
			Assert.AreEqual("#3 facial 4 4 5",SpokenDental.Normalize("Tooth three buckle, four four five.",ToothNumberingNomenclature.Universal));
			Assert.AreEqual("#UR6 facial 445",SpokenDental.Normalize("Upper right six buckle 445",ToothNumberingNomenclature.Palmer));
		}
	}
}

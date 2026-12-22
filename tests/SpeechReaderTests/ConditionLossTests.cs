// Whole exams dictated to the conditions reader, cut in two and three phrases at every word, with phrases lost and talk between them (SCRIBE-2;
// docs/port-notes/SCRIBE-2.md): whatever is given without a doubt must be what was said. Synthetic exams from a fixed seed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class ConditionLossTests {
		public TestContext TestContext { get; set; }=null!;

		///<summary>What is said and what it means, as ExamDictation.Describe writes it.</summary>
		private sealed class Said {
			public string Text="";
			public List<string> ListMeant=new List<string>();
		}

		private static readonly string[] _arrayTalk={ "and how is the family","open a little wider","let me see that again","she is doing fine" };

		private static List<Said> CreateExam(Random random,ToothNumberingNomenclature numbering,int count) {
			List<int> listTeeth=Enumerable.Range(1,32).OrderBy(x => random.Next()).ToList();
			List<Said> listSaids=new List<Said>();
			int next=0;
			string Num() {
				return listTeeth[next++].ToString(CultureInfo.InvariantCulture);
			}
			string Say(string toothNum) {
				List<string> listForms=SpokenDentalTests.GetForms(Tooth.Display(toothNum,numbering),numbering);
				return listForms[random.Next(listForms.Count)];
			}
			while(listSaids.Count<count && next<26) {
				string one=Num();
				string two=Num();
				string three=Num();
				Said said=new Said();
				switch(random.Next(14)) {
					case 0:
						said.Text="missing "+Say(one)+", "+Say(two)+" and "+Say(three);
						said.ListMeant.AddRange(new[] { "-"+one,"-"+two,"-"+three });
						break;
					case 1:
						said.Text=Say(one)+" is missing";
						said.ListMeant.Add("-"+one);
						break;
					case 2:
						said.Text="existing crown on "+Say(one);
						said.ListMeant.Add(one+" Crown");
						break;
					case 3:
						said.Text="MO amalgam on "+Say(one);
						said.ListMeant.Add(one+" Amalgam MO");
						break;
					case 4:
						said.Text="tooth "+Say(one)+" MOD composite";
						said.ListMeant.Add(one+" Composite MOD");
						break;
					case 5:
						said.Text="root canal and crown on "+Say(one);
						said.ListMeant.AddRange(new[] { one+" RootCanal",one+" Crown" });
						break;
					case 6:
						said.Text="sealants on "+Say(one)+" and "+Say(two);
						said.ListMeant.AddRange(new[] { one+" Sealant",two+" Sealant" });
						break;
					case 7:
						said.Text="watch "+Say(one)+" distal";
						said.ListMeant.Add(one+" finding D");
						break;
					case 8:
						said.Text="fracture on "+Say(one);
						said.ListMeant.Add(one+" finding");
						break;
					case 9:
						said.Text="porcelain fused to metal crown on "+Say(one)+" done here";
						said.ListMeant.Add(one+" CrownPfm here");
						break;
					case 10:
						said.Text="implant at "+Say(one);
						said.ListMeant.Add(one+" Implant");
						break;
					case 11:
						said.Text=Say(one)+" has a veneer";
						said.ListMeant.Add(one+" Veneer");
						break;
					case 12:
						said.Text="caries on the mesial of "+Say(one);
						said.ListMeant.Add(one+" finding M");
						break;
					default:
						said.Text="missing "+Say(one)+", "+Say(two);
						said.ListMeant.AddRange(new[] { "-"+one,"-"+two });
						break;
				}
				listSaids.Add(said);
			}
			return listSaids;
		}

		///<summary>What may be said of an item wrongly, and is known: a statement cut in two gives its first part whole ("amalgam on three" without its surface, "done here"
		///lost). The place and the kind are right; the assistant sees the surfaces missing.</summary>
		private static bool IsWrong(string described,HashSet<string> hashSetMeant,bool isExact) {
			if(hashSetMeant.Contains(described)) {
				return false;
			}
			if(described.EndsWith(" Pontic",StringComparison.Ordinal) || described.EndsWith(" BridgeRetainer",StringComparison.Ordinal)) {
				return !hashSetMeant.Any(x => x.StartsWith(described,StringComparison.Ordinal));//without its material it has no code: it always waits for a person
			}
			return isExact || !hashSetMeant.Any(x => x.StartsWith(described+" ",StringComparison.Ordinal));
		}

		private void Check(ExamDictation examDictation,IEnumerable<Said> saids,string where,ref int countRight,ref int countDoubted,ref int countMeant,bool isExact) {
			HashSet<string> hashSetMeant=new HashSet<string>(saids.SelectMany(x => x.ListMeant),StringComparer.Ordinal);
			countMeant+=hashSetMeant.Count;
			foreach(SpokenCondition item in examDictation.DictItems.Values) {
				string described=ExamDictation.Describe(item);
				if(item.Doubts!=ConditionDoubt.None) {
					countDoubted++;
					continue;
				}
				if(IsWrong(described,hashSetMeant,isExact)) {
					_listWrong.Add(described+" was not said: "+where);
					continue;
				}
				countRight++;
			}
		}

		private readonly List<string> _listWrong=new List<string>();

		private void Report(string name,int countRight,int countDoubted,int countMeant) {
			Assert.AreEqual(0,_listWrong.Count,name+", "+_listWrong.Count+" of "+countMeant+" wrong:\n"+string.Join("\n",_listWrong.Take(20)));
			TestContext.WriteLine(name+": right "+countRight+", doubted "+countDoubted+", of "+countMeant);
		}

		private static IEnumerable<(ToothNumberingNomenclature,List<Said>)> GetExams(int seed,int countExams,int countStatements) {
			Random random=new Random(seed);
			for(int i=0;i<countExams;i++) {
				ToothNumberingNomenclature numbering=(ToothNumberingNomenclature)(i%4);
				yield return (numbering,CreateExam(random,numbering,countStatements));
			}
		}

		///<summary>Phrases as they were meant: all of it is read, and nothing is doubted, live and as one recording.</summary>
		[TestMethod]
		public void WholePhrases_AllRead() {
			foreach((ToothNumberingNomenclature numbering,List<Said> listSaids) in GetExams(1,200,8)) {
				string text=string.Join("|",listSaids.Select(x => x.Text));
				string expected=string.Join(", ",listSaids.SelectMany(x => x.ListMeant));
				Assert.AreEqual(expected,ExamDictation.Of(text,numbering).Items,numbering+": "+text);
				ExamDictation examDictation=new ExamDictation(numbering);
				examDictation.Apply(examDictation.Reader.ReadTranscript(string.Join(" ",listSaids.Select(x => char.ToUpperInvariant(x.Text[0])+x.Text.Substring(1)+"."))));
				Assert.AreEqual(expected,examDictation.Items,numbering+", a recording: "+text);
			}
		}

		///<summary>Three statements as a stream of words, cut at every one place and every two places, with no punctuation to help.</summary>
		[TestMethod]
		public void CutAnywhere_NothingWrong() {
			int countRight=0;
			int countDoubted=0;
			int countMeant=0;
			foreach((ToothNumberingNomenclature numbering,List<Said> listSaids) in GetExams(2,80,3)) {
				string[] arrayWords=string.Join(" ",listSaids.Select(x => x.Text)).Split(' ');
				for(int i=1;i<arrayWords.Length;i++) {
					for(int j=i;j<arrayWords.Length;j++) {
						string text=string.Join(" ",arrayWords.Take(i))+"|"+string.Join(" ",arrayWords.Skip(i).Take(j-i))+(j>i ? "|" : "")+string.Join(" ",arrayWords.Skip(j));
						Check(ExamDictation.Of(text,numbering),listSaids,numbering+": "+text,ref countRight,ref countDoubted,ref countMeant,isExact:false);
					}
				}
			}
			Report("Cut anywhere",countRight,countDoubted,countMeant);
			Assert.IsTrue(countRight>countMeant*7/10,"Most of it is still read: "+countRight+" of "+countMeant);
		}

		///<summary>Each phrase of a cut exam lost.</summary>
		[TestMethod]
		public void APhraseLost_NothingWrong() {
			int countRight=0;
			int countDoubted=0;
			int countMeant=0;
			foreach((ToothNumberingNomenclature numbering,List<Said> listSaids) in GetExams(3,30,3)) {
				string[] arrayWords=string.Join(" ",listSaids.Select(x => x.Text)).Split(' ');
				for(int i=1;i<arrayWords.Length;i++) {
					for(int j=i+1;j<arrayWords.Length;j++) {
						string[] arrayPhrases={ string.Join(" ",arrayWords.Take(i)),string.Join(" ",arrayWords.Skip(i).Take(j-i)),string.Join(" ",arrayWords.Skip(j)) };
						for(int k=0;k<3;k++) {
							string text=string.Join("|",arrayPhrases.Select((x,y) => y==k ? "(lost)" : x));
							Check(ExamDictation.Of(text,numbering),listSaids,numbering+": "+text,ref countRight,ref countDoubted,ref countMeant,isExact:false);
						}
					}
				}
			}
			Report("A phrase lost",countRight,countDoubted,countMeant);
		}

		///<summary>Talk with the patient between the phrases, and in the middle of one.</summary>
		[TestMethod]
		public void TalkBetween_NothingWrong() {
			int countRight=0;
			int countDoubted=0;
			int countMeant=0;
			foreach((ToothNumberingNomenclature numbering,List<Said> listSaids) in GetExams(4,120,3)) {
				string[] arrayWords=string.Join(" ",listSaids.Select(x => x.Text)).Split(' ');
				for(int i=1;i<arrayWords.Length;i++) {
					string text=string.Join(" ",arrayWords.Take(i))+"|"+_arrayTalk[i%_arrayTalk.Length]+"|"+string.Join(" ",arrayWords.Skip(i));
					Check(ExamDictation.Of(text,numbering),listSaids,numbering+": "+text,ref countRight,ref countDoubted,ref countMeant,isExact:false);
				}
			}
			Report("Talk between",countRight,countDoubted,countMeant);
		}

		///<summary>Statements run together without a pause or a comma, two by two.</summary>
		[TestMethod]
		public void RunTogether_NothingWrong() {
			int countRight=0;
			int countDoubted=0;
			int countMeant=0;
			foreach((ToothNumberingNomenclature numbering,List<Said> listSaids) in GetExams(5,600,6)) {
				string text=string.Join("|",Enumerable.Range(0,(listSaids.Count+1)/2).Select(x => string.Join(" ",listSaids.Skip(x*2).Take(2).Select(y => y.Text))));
				Check(ExamDictation.Of(text,numbering),listSaids,numbering+": "+text,ref countRight,ref countDoubted,ref countMeant,isExact:true);
			}
			Report("Run together",countRight,countDoubted,countMeant);
			Assert.IsTrue(countRight>countMeant*8/10,"Most of it is still read: "+countRight+" of "+countMeant);
		}

		#region Bridges by material
		///<summary>A bridge between two other statements, all of different teeth.</summary>
		private static List<Said> CreateBridgeExam(Random random,ToothNumberingNomenclature numbering) {
			string Say(int toothNum) {
				List<string> listForms=SpokenDentalTests.GetForms(Tooth.Display(toothNum.ToString(CultureInfo.InvariantCulture),numbering),numbering);
				return listForms[random.Next(listForms.Count)];
			}
			Said SayOther(int toothNum) {
				string tooth=toothNum.ToString(CultureInfo.InvariantCulture);
				switch(random.Next(5)) {
					case 0:
						return new Said { Text="existing crown on "+Say(toothNum),ListMeant=new List<string> { tooth+" Crown" } };
					case 1:
						return new Said { Text="zirconia crown on "+Say(toothNum),ListMeant=new List<string> { tooth+" CrownZirconia" } };
					case 2:
						return new Said { Text=Say(toothNum)+" is missing",ListMeant=new List<string> { "-"+tooth } };
					case 3:
						return new Said { Text="PFM crown on "+Say(toothNum),ListMeant=new List<string> { tooth+" CrownPfm" } };
					default:
						return new Said { Text="full gold crown on "+Say(toothNum),ListMeant=new List<string> { tooth+" CrownGold" } };
				}
			}
			int first=new[] { 3,12,19,28 }[random.Next(4)];
			(string said,string key)=new[] { ("PFM","Pfm"),("porcelain fused to metal","Pfm"),("ceramic","Ceramic"),("zirconia","Ceramic"),("full metal","Metal"),("gold","Metal"),("","") }[random.Next(7)];
			string bridge=(random.Next(3)==0 ? "existing " : "")+(random.Next(2)==0 ? said+" three unit bridge" : (random.Next(2)==0 ? "three unit " : "")+said+" bridge").Trim().Replace("  "," ");
			string teeth=random.Next(2)==0 ? " from "+Say(first)+" to "+Say(first+2)+" with pontic on "+Say(first+1) : " with abutments "+Say(first)+" and "+Say(first+2)+" and pontic "+Say(first+1);
			Said saidBridge=new Said { Text=bridge+teeth,ListMeant=new List<string> { first+" BridgeRetainer"+key,(first+1)+" Pontic"+key,(first+2)+" BridgeRetainer"+key } };
			List<int> listOthers=Enumerable.Range(1,32).Where(x => x<first || x>first+2).OrderBy(x => random.Next()).Take(2).ToList();
			return new List<Said> { SayOther(listOthers[0]),saidBridge,SayOther(listOthers[1]) };
		}

		///<summary>The material belongs to the bridge or to the crown beside it, never to the other: cut anywhere, a phrase lost, talk between, run together.</summary>
		[TestMethod]
		public void BridgesByMaterial_NothingWrong() {
			Random random=new Random(7);
			int countRight=0;
			int countDoubted=0;
			int countMeant=0;
			int countWhole=0;
			for(int n=0;n<160;n++) {
				ToothNumberingNomenclature numbering=(ToothNumberingNomenclature)(n%4);
				List<Said> listSaids=CreateBridgeExam(random,numbering);
				string whole=string.Join("|",listSaids.Select(x => x.Text));
				countWhole+=ExamDictation.Of(whole,numbering).Items.Contains("Pontic",StringComparison.Ordinal) ? 1 : 0;
				string[] arrayWords=string.Join(" ",listSaids.Select(x => x.Text)).Split(' ');
				List<string> listTexts=new List<string> { whole,string.Join(" ",arrayWords) };
				for(int i=1;i<arrayWords.Length;i++) {
					string before=string.Join(" ",arrayWords.Take(i));
					string after=string.Join(" ",arrayWords.Skip(i));
					listTexts.Add(before+"|"+after);
					listTexts.Add(before+"|"+_arrayTalk[i%_arrayTalk.Length]+"|"+after);
					for(int j=i+1;j<arrayWords.Length;j+=3) {
						string middle=string.Join(" ",arrayWords.Skip(i).Take(j-i));
						string rest=string.Join(" ",arrayWords.Skip(j));
						listTexts.AddRange(new[] { before+"|"+middle+"|"+rest,"(lost)|"+middle+"|"+rest,before+"|(lost)|"+rest,before+"|"+middle+"|(lost)" });
					}
				}
				foreach(string text in listTexts) {
					Check(ExamDictation.Of(text,numbering),listSaids,numbering+": "+text,ref countRight,ref countDoubted,ref countMeant,isExact:false);
				}
			}
			Report("Bridges by material",countRight,countDoubted,countMeant);
			Assert.IsTrue(countWhole>=150,"Said whole, bridges are read: "+countWhole+" of 160");
		}
		#endregion Bridges by material

		///<summary>"Undo" after any phrase leaves what was there before that phrase.</summary>
		[TestMethod]
		public void UndoTakesBackThePhrase() {
			foreach((ToothNumberingNomenclature numbering,List<Said> listSaids) in GetExams(6,100,4)) {
				string[] arrayWords=string.Join(" ",listSaids.Select(x => x.Text)).Split(' ');
				for(int i=1;i<arrayWords.Length;i++) {
					string first=string.Join(" ",arrayWords.Take(i));
					string text=first+"|"+string.Join(" ",arrayWords.Skip(i));
					ExamDictation examDictation=new ExamDictation(numbering);
					examDictation.Say(first);
					string itemsBefore=examDictation.Items;
					examDictation.Say(string.Join(" ",arrayWords.Skip(i)));
					examDictation.Say("undo");
					Assert.AreEqual(itemsBefore,examDictation.Items,numbering+": "+text);
				}
			}
		}
	}
}

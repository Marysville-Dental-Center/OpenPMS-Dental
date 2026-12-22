// The rule that matters most (SCRIBE-5; docs/specs/scribe-structured-entry.md, section 3): no loss at any point of an exam puts a reading on another tooth.
// Whole exams are dictated by someone who never notices a loss and goes on as if everything had been heard. For every phrase, and every pair of phrases, lost
// or misheard, whatever a phrase enters must be exactly what that phrase was said for. What each phrase is for comes from the generator, not from the reader.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class PerioLossTests {
		///<summary>What is said, and what it is said for.</summary>
		private class Utterance {
			public string Text="";
			public readonly Dictionary<PerioSite,int> Values=new Dictionary<PerioSite,int>();
			public readonly HashSet<(PerioSite,BleedingFlags)> Flags=new HashSet<(PerioSite,BleedingFlags)>();
			public readonly HashSet<int> Skips=new HashSet<int>();
			///<summary>For "undo": the phrase it takes back.</summary>
			public Utterance? Undone;
			public bool IsJoined;
			///<summary>The words of readings, to drop one of them.</summary>
			public readonly List<string> Numbers=new List<string>();
		}

		private class Script {
			public readonly List<Utterance> Utterances=new List<Utterance>();
			public bool IsFacialsFirst;
			public int[] Missing=Array.Empty<int>();
			public ToothNumberingNomenclature Numbering;

			public Exam CreateExam() {
				return new Exam(new Mouth(IsFacialsFirst,Missing),Numbering);
			}
		}

		///<summary>A whole mouth, side by side along the path, in all the ways the grammar has.</summary>
		private static Script CreateScript(int seed,bool isFacialsFirst=false,ToothNumberingNomenclature numbering=ToothNumberingNomenclature.Universal,
			params int[] missing)
		{
			Random random=new Random(seed);
			Script script=new Script { IsFacialsFirst=isFacialsFirst,Missing=missing,Numbering=numbering };
			Mouth mouth=new Mouth(isFacialsFirst,missing);
			List<List<PerioSite>> listSides=mouth.GetPath(PerioSequenceType.Probing).FindAll(x => !mouth.IsSkipped(x.Tooth))
				.GroupBy(x => (x.Tooth,x.IsFacial)).Select(x => x.ToList()).ToList();
			HashSet<int> hashSetSkippedByVoice=new HashSet<int>();
			for(int i=0;i<listSides.Count;i++) {
				List<PerioSite> listSites=listSides[i];
				int tooth=listSites[0].Tooth;
				if(hashSetSkippedByVoice.Contains(tooth)) {
					continue;
				}
				int style=random.Next(16);
				bool isFirstSideOfTooth=!listSides.Take(i).Any(x => x[0].Tooth==tooth);
				if(style==0 && isFirstSideOfTooth && hashSetSkippedByVoice.Count<4) {
					Utterance utteranceSkip=new Utterance { Text=random.Next(2)==0 ? "skip" : "missing" };
					utteranceSkip.Skips.Add(tooth);
					script.Utterances.Add(utteranceSkip);
					hashSetSkippedByVoice.Add(tooth);
					continue;
				}
				int toothAhead=random.Next(1,33);
				if(style==12 && !mouth.IsSkipped(toothAhead) && !hashSetSkippedByVoice.Contains(toothAhead) && hashSetSkippedByVoice.Count<4 && toothAhead!=tooth
					&& !listSides.Take(i).Any(x => x[0].Tooth==toothAhead))
				{//skipped ahead of its turn; the operator goes on where they are
					Utterance utteranceAhead=new Utterance { Text="skip tooth "+SpokenDentalTests.GetForms(Tooth.Display(toothAhead.ToString(),numbering),numbering)[0] };
					utteranceAhead.Skips.Add(toothAhead);
					script.Utterances.Add(utteranceAhead);
					hashSetSkippedByVoice.Add(toothAhead);
				}
				if(style==13 && isFirstSideOfTooth) {//skipped by mistake
					Utterance utteranceMistake=new Utterance { Text="skip" };
					utteranceMistake.Skips.Add(tooth);
					script.Utterances.Add(utteranceMistake);
					script.Utterances.Add(new Utterance { Text="undo",Undone=utteranceMistake });
				}
				string label=Tooth.Display(tooth.ToString(),numbering);
				List<string> listForms=SpokenDentalTests.GetForms(label,numbering);
				string named="tooth "+listForms[random.Next(listForms.Count)]+(listSites[0].IsFacial ? " facial" : " lingual");
				if(style==1) {//named with its readings
					script.Utterances.Add(CreateReadings(random,named+" ",listSites));
				}
				else if(style==2) {//named, then read
					script.Utterances.Add(new Utterance { Text=named });
					script.Utterances.Add(CreateReadings(random,"",listSites));
				}
				else if(style==3 && i+1<listSides.Count && !hashSetSkippedByVoice.Contains(listSides[i+1][0].Tooth)) {//two sides in one phrase
					script.Utterances.Add(CreateReadings(random,"",listSites.Concat(listSides[i+1]).ToList()));
					i++;
					listSites=listSides[i];
				}
				else if(style==14) {//said wrong, and said again
					script.Utterances.Add(CreateReadings(random,"",listSites));
					script.Utterances.Add(new Utterance { Text="back" });
					script.Utterances.Add(CreateReadings(random,"",listSites));
				}
				else if(style==15 && i>0 && !hashSetSkippedByVoice.Contains(listSides[i-1][0].Tooth)) {//from the one before
					PerioSite perioSiteBefore=listSides[i-1][0];
					script.Utterances.Add(new Utterance { Text="tooth "+SpokenDentalTests.GetForms(Tooth.Display(perioSiteBefore.Tooth.ToString(),numbering),numbering)[0]
						+(perioSiteBefore.IsFacial ? " facial" : " lingual") });
					script.Utterances.Add(new Utterance { Text="next tooth" });
					script.Utterances.Add(CreateReadings(random,"",listSites));
				}
				else if(style==4) {//said wrong and taken back
					Utterance utteranceWrong=CreateReadings(random,"",listSites);
					script.Utterances.Add(utteranceWrong);
					script.Utterances.Add(new Utterance { Text="undo",Undone=utteranceWrong });
					script.Utterances.Add(CreateReadings(random,"",listSites));
				}
				else {
					script.Utterances.Add(CreateReadings(random,"",listSites));
				}
				AddAfterReadings(random,script,mouth,listSites);
			}
			return script;
		}

		///<summary>Tooth by tooth, both sides of each, and then the recession of every side along the path.</summary>
		private static Script CreateScriptByTooth(int seed,params int[] missing) {
			Random random=new Random(seed);
			Script script=new Script { Missing=missing };
			Mouth mouth=new Mouth(false,missing);
			for(int tooth=1;tooth<=32;tooth++) {
				if(mouth.IsSkipped(tooth)) {
					continue;
				}
				List<PerioSite> listFacial=mouth.GetPath(PerioSequenceType.Probing).FindAll(x => x.Tooth==tooth && x.IsFacial);
				List<PerioSite> listLingual=mouth.GetPath(PerioSequenceType.Probing).FindAll(x => x.Tooth==tooth && !x.IsFacial);
				if(random.Next(2)==0) {//in one phrase
					Utterance utteranceFacial=CreateReadings(random,"tooth "+tooth+" facial ",listFacial);
					Utterance utteranceLingual=CreateReadings(random,"",listLingual);
					utteranceFacial.Text+=" lingual "+utteranceLingual.Text;
					foreach(KeyValuePair<PerioSite,int> pair in utteranceLingual.Values) {
						utteranceFacial.Values.Add(pair.Key,pair.Value);
					}
					utteranceFacial.Numbers.Clear();
					script.Utterances.Add(utteranceFacial);
				}
				else {
					script.Utterances.Add(new Utterance { Text="tooth "+tooth });
					script.Utterances.Add(new Utterance { Text="facial" });
					script.Utterances.Add(CreateReadings(random,"",listFacial));
					script.Utterances.Add(CreateReadings(random,"tooth "+tooth+" lingual ",listLingual));
				}
				AddAfterReadings(random,script,mouth,listLingual);
			}
			List<List<PerioSite>> listSides=mouth.GetPath(PerioSequenceType.GingMargin).FindAll(x => !mouth.IsSkipped(x.Tooth))
				.GroupBy(x => (x.Tooth,x.IsFacial)).Select(x => x.ToList()).ToList();
			for(int i=0;i<listSides.Count;i++) {
				if(i%5==0) {
					script.Utterances.Add(new Utterance { Text="tooth "+listSides[i][0].Tooth+(listSides[i][0].IsFacial ? " facial" : " lingual")+" gingival margin" });
				}
				script.Utterances.Add(CreateReadings(random,"",listSides[i]));
			}
			script.Utterances.Add(new Utterance { Text="probing" });
			return script;
		}

		private static Utterance CreateReadings(Random random,string before,List<PerioSite> listSites,string separator=" ") {
			Utterance utterance=new Utterance();
			foreach(PerioSite perioSite in listSites) {
				int value=random.Next(20)==0 ? random.Next(10,14) : random.Next(1,8);
				utterance.Values[perioSite]=value;
				utterance.Numbers.Add(SpokenDentalTests.Spell(value));
			}
			utterance.Text=before+string.Join(separator,utterance.Numbers);
			return utterance;
		}

		private static void AddAfterReadings(Random random,Script script,Mouth mouth,List<PerioSite> listSites) {
			int tooth=listSites[0].Tooth;
			bool isFacial=listSites[0].IsFacial;
			Utterance utterance=new Utterance();
			switch(random.Next(14)) {
				case 0:
					utterance.Text="bleeding";
					utterance.Flags.Add((listSites[2],BleedingFlags.Blood));
					break;
				case 1:
					utterance.Text="suppuration mesial";
					utterance.Flags.Add((new PerioSite(tooth,isFacial ? PerioSurf.MB : PerioSurf.ML),BleedingFlags.Suppuration));
					break;
				case 2:
					utterance.Text="plaque facial";
					utterance.Flags.Add((new PerioSite(tooth,PerioSurf.B),BleedingFlags.Plaque));
					break;
				case 3:
					utterance=CreateRow(random,"recession ",listSites,PerioSequenceType.GingMargin);
					break;
				case 4:
					utterance.Text="mobility two";
					utterance.Values[new PerioSite(tooth,PerioSurf.B,PerioSequenceType.Mobility)]=2;
					utterance.Numbers.Add("two");
					break;
				case 5:
					utterance.Text="furcation one distal";
					utterance.Values[new PerioSite(tooth,isFacial ? PerioSurf.DB : PerioSurf.DL,PerioSequenceType.Furcation)]=1;
					utterance.Numbers.Add("one");
					break;
				case 6:
					utterance.Text="repeat";
					break;
				default:
					return;
			}
			if(utterance.Flags.Any(x => script.Utterances.Any(y => y.Flags.Contains(x)))) {
				return;//said again, a flag is taken off, as it always was
			}
			script.Utterances.Add(utterance);
		}

		private static Utterance CreateRow(Random random,string before,List<PerioSite> listSites,PerioSequenceType row) {
			return CreateReadings(random,before,listSites.Select(x => new PerioSite(x.Tooth,x.Surf,row)).ToList());
		}

		///<summary>Dictates a script with some phrases changed (null for lost) and checks each phrase's entries. Gives how many readings were entered.</summary>
		private static int Dictate(Script script,Dictionary<int,string?> dictChanged,bool isReadExpected=true) {
			Exam exam=script.CreateExam();
			int countEntered=0;
			for(int i=0;i<script.Utterances.Count;i++) {
				Utterance utterance=script.Utterances[i];
				bool isChanged=dictChanged.TryGetValue(i,out string? text);
				PerioReading perioReading=exam.Say(isChanged ? text : utterance.Text,utterance.IsJoined);
				string where="Phrase "+i+" ("+(isChanged ? text??"lost" : utterance.Text)+") with "+string.Join(", ",dictChanged.Keys)+" changed: ";
				if(isChanged) {
					//"Mobility" without its number is the command that goes to the row; nothing changed enters anything.
					Assert.IsTrue(perioReading.Actions.All(x => x.Kind==PerioActionKind.NotRead || x.Kind==PerioActionKind.Move),where+"entered");
					continue;
				}
				if(dictChanged.Count==0 && isReadExpected) {
					Assert.IsTrue(perioReading.IsRead,where+"not read, "+perioReading.Reason);
				}
				if(!perioReading.IsRead) {
					Assert.IsFalse(perioReading.Actions.Any(x => x.Kind!=PerioActionKind.NotRead),where+"entered though not read");
					continue;
				}
				foreach(PerioAction perioAction in perioReading.Actions) {
					switch(perioAction.Kind) {
						case PerioActionKind.Reading:
							if(utterance.Undone!=null) {
								Assert.IsTrue(utterance.Undone.Values.ContainsKey(perioAction.Site),where+perioAction);
								break;
							}
							Assert.IsTrue(utterance.Values.TryGetValue(perioAction.Site,out int value),where+"another site: "+perioAction);
							Assert.AreEqual(value,perioAction.Value,where+"another value: "+perioAction);
							countEntered++;
							break;
						case PerioActionKind.Clear:
							Assert.IsTrue(utterance.Undone!=null && utterance.Undone.Values.ContainsKey(perioAction.Site),where+perioAction);
							break;
						case PerioActionKind.Flag:
							Assert.IsTrue(utterance.Flags.Contains((perioAction.Site,perioAction.Flag)) && perioAction.IsOn,where+perioAction);
							break;
						case PerioActionKind.Skip:
							Assert.IsTrue((utterance.Undone??utterance).Skips.Contains(perioAction.Tooth) && perioAction.IsOn==(utterance.Undone==null),where+perioAction);
							break;
					}
				}
				Assert.AreEqual(utterance.Values.Count,perioReading.Actions.Count(x => x.Kind==PerioActionKind.Reading && utterance.Undone==null),where+"a phrase in part");
			}
			return countEntered;
		}

		private static IEnumerable<Script> CreateScripts() {
			for(int seed=1;seed<=4;seed++) {
				yield return CreateScript(seed);
				yield return CreateScript(seed,isFacialsFirst:true);
				yield return CreateScript(seed,false,ToothNumberingNomenclature.Universal,1,3,14,16,17,19,30,32);
				yield return CreateScript(seed,true,ToothNumberingNomenclature.Universal,1,3,14,16,17,19,30,32);
			}
			yield return CreateScriptByTooth(31);
			yield return CreateScriptByTooth(32,1,3,14,16,17,19,30,32);
			yield return CreateScript(7,false,ToothNumberingNomenclature.FDI,2,15);
			yield return CreateScript(8,true,ToothNumberingNomenclature.Haderup,2,15);
			yield return CreateScript(9,false,ToothNumberingNomenclature.Palmer,2,15);
		}

		///<summary>Without a loss the whole exam is entered, so what the other tests find missing was missing for the loss.</summary>
		[TestMethod]
		public void WithoutALossEverythingIsEntered() {
			foreach(Script script in CreateScripts()) {
				int countEntered=Dictate(script,new Dictionary<int,string?>());
				Assert.AreEqual(script.Utterances.Sum(x => x.Values.Count),countEntered);
				Assert.IsTrue(countEntered>=3*40,"A whole mouth: "+countEntered);
			}
		}

		[TestMethod]
		public void APhraseLostAtAnyPoint() {
			foreach(Script script in CreateScripts()) {
				for(int i=0;i<script.Utterances.Count;i++) {
					Dictate(script,new Dictionary<int,string?> { { i,null } });
					Dictate(script,new Dictionary<int,string?> { { i,"[BLANK_AUDIO]" } });
					Dictate(script,new Dictionary<int,string?> { { i,"thank you" } });
				}
			}
		}

		[TestMethod]
		public void AnyTwoPhrasesLost() {
			foreach(Script script in new[] { CreateScript(11),CreateScript(12,true,ToothNumberingNomenclature.Universal,1,3,14,16,17,19,30,32) }) {
				for(int i=0;i<script.Utterances.Count;i++) {
					for(int k=i+1;k<script.Utterances.Count;k++) {
						Dictate(script,new Dictionary<int,string?> { { i,null },{ k,null } });
					}
				}
			}
		}

		[TestMethod]
		public void ManyPhrasesLost() {
			Random random=new Random(20261221);
			foreach(Script script in CreateScripts()) {
				for(int run=0;run<30;run++) {
					int percent=random.Next(5,60);
					Dictionary<int,string?> dictChanged=new Dictionary<int,string?>();
					for(int i=0;i<script.Utterances.Count;i++) {
						if(random.Next(100)<percent) {
							dictChanged[i]=null;
						}
					}
					Dictate(script,dictChanged);
				}
			}
		}

		///<summary>Two phrases that waited and were sent as one, wherever: entered as both were meant, or not at all, also with a loss before them.</summary>
		[TestMethod]
		public void AnyTwoPhrasesJoined() {
			int countRead=0;
			foreach(Script script in CreateScripts()) {
				for(int i=0;i<script.Utterances.Count-1;i++) {
					Utterance utteranceFirst=script.Utterances[i];
					Utterance utteranceSecond=script.Utterances[i+1];
					Utterance utteranceJoined=new Utterance { Text=utteranceFirst.Text+" "+utteranceSecond.Text,IsJoined=true };
					foreach(Utterance utterance in new[] { utteranceFirst,utteranceSecond }) {
						foreach(KeyValuePair<PerioSite,int> pair in utterance.Values) {
							utteranceJoined.Values[pair.Key]=pair.Value;
						}
						utteranceJoined.Flags.UnionWith(utterance.Flags);
						utteranceJoined.Skips.UnionWith(utterance.Skips);
					}
					Script scriptJoined=new Script { IsFacialsFirst=script.IsFacialsFirst,Missing=script.Missing,Numbering=script.Numbering };
					scriptJoined.Utterances.AddRange(script.Utterances.Take(i));
					scriptJoined.Utterances.Add(utteranceJoined);
					scriptJoined.Utterances.AddRange(script.Utterances.Skip(i+2));
					Exam exam=scriptJoined.CreateExam();
					scriptJoined.Utterances.Take(i).ToList().ForEach(x => exam.Say(x.Text));
					countRead+=exam.Say(utteranceJoined.Text,isJoined:true).IsRead ? 1 : 0;
					Dictate(scriptJoined,new Dictionary<int,string?>(),isReadExpected:false);
					Dictate(scriptJoined,new Dictionary<int,string?> { { Math.Max(0,i-1),null } });
				}
			}
			Assert.IsTrue(countRead>1000,"Read "+countRead);
		}

		///<summary>A number the recogniser drops out of a phrase, wherever: the phrase is refused, and nothing after it goes astray.</summary>
		[TestMethod]
		public void ANumberDroppedAnywhere() {
			int countTried=0;
			foreach(Script script in CreateScripts()) {
				for(int i=0;i<script.Utterances.Count;i++) {
					Utterance utterance=script.Utterances[i];
					if(utterance.Numbers.Count==0) {
						continue;
					}
					string numbers=string.Join(" ",utterance.Numbers);
					Assert.IsTrue(utterance.Text.Contains(numbers));
					for(int k=0;k<utterance.Numbers.Count;k++) {
						List<string> listNumbers=new List<string>(utterance.Numbers);
						listNumbers.RemoveAt(k);
						Dictate(script,new Dictionary<int,string?> { { i,utterance.Text.Replace(numbers,string.Join(" ",listNumbers)) } });
						countTried++;
					}
				}
			}
			Assert.IsTrue(countTried>3000,"Tried "+countTried);
		}
	}
}

// Every voice command of the Perio Chart, taken from the program's own list (VoiceCommandList), is read by the new reader and does what it did
// (FormPerioVoice.cs). Where the reader does it differently on purpose is in docs/port-notes/SCRIBE-5.md, "Against today's voice commands".
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI.Voice;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class VoiceCommandTests {
		private static readonly string[] _arraySurfaceWords={ "facial","lingual","mesial","distal" };

		///<summary>Every phrase the program listens for in the Perio Chart, with its action.</summary>
		private static List<(string Phrase,VoiceCommandAction Action)> GetPhrases() {
			return VoiceCommandList.GetCommands(new List<VoiceCommandArea> { VoiceCommandArea.PerioChart,VoiceCommandArea.Global })
				.SelectMany(x => x.Commands.Select(y => (y,x.ActionToPerform))).ToList();
		}

		private static int? GetNumber(string words) {
			for(int i=0;i<=32;i++) {
				if(SpokenDentalTests.Spell(i)==words) {
					return i;
				}
			}
			return words=="eightteen" ? 18 : (int?)null;
		}

		///<summary>The numbers of a phrase of nothing else, or null: "three two three" is three, "fourteen" is one.</summary>
		private static List<int>? GetNumbers(string phrase) {
			int?[] arrayNumbers=phrase.Split(' ').Select(GetNumber).ToArray();
			return arrayNumbers.All(x => x!=null) ? arrayNumbers.Select(x => x!.Value).ToList() : null;
		}

		[TestMethod]
		public void EveryPhraseIsReadAsItsCommand() {
			List<(string Phrase,VoiceCommandAction Action)> listPhrases=GetPhrases();
			Assert.IsTrue(listPhrases.Count>1700,"The program's list was read: "+listPhrases.Count);
			List<string> listFailures=new List<string>();
			foreach((string phrase,VoiceCommandAction action) in listPhrases) {
				try {
					Check(phrase,action);
				}
				catch(UnitTestAssertException ex) {
					listFailures.Add(phrase+": "+ex.Message.Replace("\r","").Replace("\n"," "));
				}
			}
			Assert.AreEqual("",string.Join("\n",listFailures));
		}

		private static void Check(string phrase,VoiceCommandAction action) {
			List<int>? listNumbers=GetNumbers(phrase);
			if(listNumbers!=null) {
				CheckNumbers(phrase,listNumbers);
				return;
			}
			if(phrase.StartsWith("go to ",StringComparison.Ordinal) || phrase.StartsWith("select ",StringComparison.Ordinal)) {
				CheckGoTo(phrase);
				return;
			}
			if(phrase.StartsWith("skip tooth ",StringComparison.Ordinal)) {
				int tooth=GetNumber(phrase.Substring(11))!.Value;
				Exam examSkip=new Exam();
				PerioReading perioReading=examSkip.Say(phrase);
				Assert.AreEqual(1,perioReading.Actions.Count);
				Assert.AreEqual(PerioActionKind.Skip,perioReading.Actions[0].Kind);
				Assert.AreEqual(tooth,perioReading.Actions[0].Tooth);
				Assert.AreEqual(tooth==1 ? 2 : 1,examSkip.Mouth.Current!.Value.Tooth,"Off the tooth when it was the current one");
				return;
			}
			if(phrase.StartsWith("plus ",StringComparison.Ordinal)) {
				Exam examPlus=new Exam();
				examPlus.Do("gingival margin",phrase);
				Assert.AreEqual(100+GetNumber(phrase.Substring(5))!.Value,examPlus.Mouth.Values.Single().Value);
				return;
			}
			CheckOther(phrase,action);
		}

		///<summary>One, two or three numbers, entered from the current cell on. "Ten" and above, alone at the start of a side, may be a tooth, and are entered where one
		///place is left. One or two are refused when the practice wants whole sides.</summary>
		private static void CheckNumbers(string phrase,List<int> listNumbers) {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial");
			List<PerioSite> listPerioSites=exam.Mouth.GetPath(PerioSequenceType.Probing).FindAll(x => x.Tooth==3 && x.IsFacial);
			if(listNumbers[0]>9) {
				Assert.AreEqual(PerioNotReadReason.Ambiguous,exam.Say(phrase).Reason);
				exam.Click(3,PerioSurf.MB);
				listPerioSites.RemoveRange(0,2);
			}
			exam.Do(phrase);
			listPerioSites=listPerioSites.Take(listNumbers.Count).ToList();
			CollectionAssert.AreEqual(listNumbers,listPerioSites.Select(x => exam.Mouth.Values[x]).ToList());
			Assert.AreEqual(listNumbers.Count,exam.Mouth.Values.Count);
			Exam examWhole=new Exam(options:new PerioReaderOptions { IsWholeSideRequired=true });
			examWhole.Do("tooth 3 facial");
			PerioReading perioReading=examWhole.Say(phrase);
			Assert.AreEqual(listNumbers.Count==3,perioReading.IsRead);
			if(!perioReading.IsRead) {
				Assert.AreEqual(PerioNotReadReason.CountOfReadings,perioReading.Reason,"Understood, and refused for being fewer than the side has");
				CollectionAssert.AreEqual(listNumbers,perioReading.NumbersHeard.ToList());
				//Where that many sites are left they are entered as always.
				examWhole.Click(3,listNumbers.Count==1 ? PerioSurf.MB : PerioSurf.B);
				examWhole.Do(phrase);
			}
			Assert.AreEqual(listNumbers.Count,examWhole.Mouth.Values.Count);
		}

		private static void CheckGoTo(string phrase) {
			List<string> listWords=phrase.Split(' ').ToList();
			listWords.RemoveRange(0,listWords[0]=="go" ? 2 : 1);
			listWords.Remove("tooth");
			List<string> listPlaces=listWords.FindAll(x => _arraySurfaceWords.Contains(x));
			listWords.RemoveAll(x => _arraySurfaceWords.Contains(x));
			int tooth=GetNumber(string.Join(" ",listWords))!.Value;
			foreach(bool isFacialBefore in new[] { true,false }) {
				Exam exam=new Exam();
				exam.Do(isFacialBefore ? "tooth 9 facial" : "tooth 9 lingual",phrase);
				bool isFacial=listPlaces.Contains("facial") || (!listPlaces.Contains("lingual") && isFacialBefore);
				PerioSurf perioSurf;
				if(listPlaces.Contains("mesial")) {
					perioSurf=isFacial ? PerioSurf.MB : PerioSurf.ML;
				}
				else if(listPlaces.Contains("distal")) {
					perioSurf=isFacial ? PerioSurf.DB : PerioSurf.DL;
				}
				else {
					perioSurf=exam.Mouth.GetFirst(tooth,isFacial,PerioSequenceType.Probing)!.Value.Surf;
				}
				Assert.AreEqual(new PerioSite(tooth,perioSurf),exam.Mouth.Current);
			}
		}

		///<summary>The rest, one by one, after teeth 2 and 3 facial were read as 3-2-3 and 4-3-4.</summary>
		private static void CheckOther(string phrase,VoiceCommandAction action) {
			Exam exam=new Exam();
			exam.Do("tooth 2 facial 323 434");
			string before=exam.Mouth.Describe();
			PerioReading perioReading=exam.Say(phrase);
			Assert.IsTrue(perioReading.IsRead,"Not read: "+perioReading.Reason);
			string name=action.ToString();
			foreach((string word,string letter) in new[] { ("Bleeding","b"),("Suppuration","s"),("Plaque","p"),("Calculus","c") }) {
				if(!name.StartsWith(word,StringComparison.Ordinal)) {
					continue;
				}
				string expected=before;
				switch(name.Substring(word.Length)) {
					case "":
					case "Mesial":
						expected="2F 3-2-3; 3F 4-3-4"+letter;
						break;
					case "Distal":
						expected="2F 3-2-3; 3F 4"+letter+"-3-4";
						break;
					case "Facial":
						expected="2F 3-2-3; 3F 4-3"+letter+"-4";
						break;
					case "Lingual":
						expected="2F 3-2-3; 3F 4-3-4; 3L x-x"+letter+"-x";
						break;
				}
				Assert.AreEqual(expected,exam.Mouth.Describe());
				return;
			}
			PerioSite? position=exam.Mouth.Current;
			switch(action) {
				case VoiceCommandAction.StopListening:
					Assert.AreEqual(PerioCommand.StopListening,perioReading.Actions[0].Command);
					Assert.IsTrue(exam.Reader.IsPaused);
					break;
				case VoiceCommandAction.StartListening:
					Assert.AreEqual(PerioCommand.StartListening,perioReading.Actions[0].Command);
					break;
				case VoiceCommandAction.GiveFeedback:
					Assert.AreEqual(PerioCommand.GiveFeedback,perioReading.Actions[0].Command);
					break;
				case VoiceCommandAction.StopGivingFeedback:
					Assert.AreEqual(PerioCommand.StopGivingFeedback,perioReading.Actions[0].Command);
					break;
				case VoiceCommandAction.CreatePerioExam:
					Assert.AreEqual(PerioCommand.CreateExam,perioReading.Actions[0].Command);
					break;
				case VoiceCommandAction.CopyPrevious:
					Assert.AreEqual(PerioCommand.CopyPreviousExam,perioReading.Actions[0].Command);
					break;
				case VoiceCommandAction.Triplets:
					Assert.IsTrue(exam.Mouth.IsThreeAtATime);
					exam.Do(phrase);
					Assert.IsFalse(exam.Mouth.IsThreeAtATime);
					break;
				case VoiceCommandAction.CheckTriplets:
					Assert.IsTrue(exam.Mouth.IsThreeAtATime);
					break;
				case VoiceCommandAction.UncheckTriplets:
					Assert.AreEqual(PerioCommand.TripletsOff,perioReading.Actions[0].Command);
					break;
				case VoiceCommandAction.Backspace:
					Assert.AreEqual("2F 3-2-3; 3F 4-3-x",exam.Mouth.Describe());
					Assert.AreEqual(new PerioSite(3,PerioSurf.MB),position);
					break;
				case VoiceCommandAction.Left:
					Assert.AreEqual(new PerioSite(3,PerioSurf.MB),position);
					break;
				case VoiceCommandAction.Right:
					Assert.AreEqual(new PerioSite(4,PerioSurf.B),position);
					break;
				case VoiceCommandAction.Delete:
					Assert.AreEqual(PerioActionKind.Clear,perioReading.Actions[0].Kind);
					Assert.AreEqual(new PerioSite(4,PerioSurf.DB),perioReading.Actions[0].Site);
					break;
				case VoiceCommandAction.Probing:
					Assert.AreEqual(new PerioSite(4,PerioSurf.DB),position);
					break;
				//The rows, of the tooth just read
				case VoiceCommandAction.MucoGingivalJunction:
					Assert.AreEqual(new PerioSite(3,PerioSurf.DB,PerioSequenceType.MGJ),position);
					break;
				case VoiceCommandAction.GingivalMargin:
					Assert.AreEqual(new PerioSite(3,PerioSurf.DB,PerioSequenceType.GingMargin),position);
					break;
				case VoiceCommandAction.Furcation:
					Assert.AreEqual(new PerioSite(3,PerioSurf.DB,PerioSequenceType.Furcation),position);
					break;
				case VoiceCommandAction.Mobility:
					Assert.AreEqual(new PerioSite(3,PerioSurf.B,PerioSequenceType.Mobility),position);
					break;
				case VoiceCommandAction.SkipCurrentTooth:
					Assert.IsTrue(exam.Mouth.IsSkipped(4));
					Assert.AreEqual(new PerioSite(5,PerioSurf.DB),position);
					break;
				case VoiceCommandAction.ResumePath:
					Assert.AreEqual(new PerioSite(1,PerioSurf.DB),position);
					break;
				default:
					Assert.Fail("A command the reader's tests do not know: "+action);
					break;
			}
			if(action!=VoiceCommandAction.Backspace) {
				Assert.AreEqual(before,exam.Mouth.Describe());
			}
		}
	}
}

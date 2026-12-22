// SCRIBE-5b: whole exams charted by voice on the program's own grid (ContrPerio), from the texts of phrases to every cell: both advance orders, the numbering
// of each practice, missing teeth, sides read in parts, rows and flags, undo, skips, phrases lost on the way, clicks out of turn, readings said again.
// What each phrase is for comes from this generator, not from the reader; at the end every one of the grid's cells is compared with it, the empty ones too.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class PerioVoiceExamTests {
		private static readonly string[] _arrayWords={ "zero","one","two","three","four","five","six","seven","eight","nine" };
		private static readonly PerioSequenceType[] _arrayRows={ PerioSequenceType.Probing,PerioSequenceType.GingMargin,PerioSequenceType.MGJ,PerioSequenceType.Furcation,
			PerioSequenceType.Mobility };
		private static DrivenGrid? _drivenGrid;

		[ClassInitialize]
		public static void Initialize(TestContext testContext) {
			_drivenGrid=GridPath.CreateGrid();
		}

		[ClassCleanup]
		public static void Cleanup() {
			_drivenGrid?.Dispose();
		}

		///<summary>Someone who looks at the screen: what is not entered is said again with its tooth and side, and the skipped teeth are confirmed when asked.
		///</summary>
		private sealed class Speaker {
			private readonly PerioVoiceRig _rig;
			private readonly Random _random;
			private readonly ToothNumberingNomenclature _numbering;
			public readonly Dictionary<PerioSite,int> Values=new Dictionary<PerioSite,int>();
			public readonly Dictionary<PerioSite,BleedingFlags> Flags=new Dictionary<PerioSite,BleedingFlags>();
			public int CountLost;
			public int CountClicks;
			public int CountUndone;

			public Speaker(PerioVoiceRig rig,int seed,ToothNumberingNomenclature numbering) {
				_rig=rig;
				_random=new Random(seed);
				_numbering=numbering;
			}

			public string GetName(int tooth,bool isFacial) {
				string name=Tooth.Display(tooth.ToString(),_numbering);
				return (_numbering==ToothNumberingNomenclature.Palmer ? name : "tooth "+name)+(isFacial ? " facial" : _random.Next(2)==0 ? " lingual" : " palatal");
			}

			private string GetNumbers(int[] arrayValues) {
				switch(_random.Next(3)) {
					case 0 when arrayValues.Length==3://"11" is eleven, or 1 and 1: it is not read
						return string.Concat(arrayValues)+".";
					case 1:
						return string.Join("-",arrayValues);
					default:
						return string.Join(" ",arrayValues.Select(x => _arrayWords[x]));
				}
			}

			private int[] GetValues(int count) {
				return Enumerable.Range(0,count).Select(x => 1+_random.Next(5)).ToArray();
			}

			///<summary>What the screen asks for before anything else.</summary>
			private void AnswerTheScreen() {
				if(_rig.Session.IsSkipQuestion) {
					_rig.Session.SkippedTeethConfirmed();
				}
			}

			private void Enter(List<PerioSite> listSites,int[] arrayValues) {
				for(int i=0;i<listSites.Count;i++) {
					Values[listSites[i]]=arrayValues[i];
				}
			}

			///<summary>One side, read in one of the ways it can be, and what is said of it after.</summary>
			public void ReadSide(List<PerioSite> listSites,bool isNamed) {
				PerioSite first=listSites[0];
				string name=isNamed ? GetName(first.Tooth,first.IsFacial)+" " : "";
				int[] arrayValues=GetValues(3);
				switch(_random.Next(8)) {
					case 0://in two parts
						_rig.Do(name+GetNumbers(arrayValues.Take(1).ToArray()),GetNumbers(arrayValues.Skip(1).ToArray()));
						break;
					case 1://lost, and said again as the screen asks
						_rig.Say(PerioVoiceRig.Lost);
						CountLost++;
						Assert.IsFalse(_rig.Session.IsLastEntered);
						_rig.Say(GetNumbers(arrayValues));//the speaker looks up only now: it must not be entered
						Assert.IsFalse(_rig.Session.IsLastEntered);
						AnswerTheScreen();
						_rig.Do(GetName(first.Tooth,first.IsFacial)+" "+GetNumbers(arrayValues));
						break;
					case 2://misspoken and taken back
						_rig.Do(name+GetNumbers(GetValues(3)),"undo",name+GetNumbers(arrayValues));
						CountUndone++;
						break;
					case 3 when listSites.Count==3://a click on the tooth out of turn, a correction by hand, and back
						_rig.Click(first.Tooth,first.Surf);
						CountClicks++;
						_rig.Do(GetNumbers(arrayValues));
						break;
					default:
						_rig.Do(name+GetNumbers(arrayValues));
						break;
				}
				Enter(listSites,arrayValues);
				SayMore(listSites);
			}

			///<summary>Flags and rows of the tooth just read; the chart then goes on where it was.</summary>
			private void SayMore(List<PerioSite> listSites) {
				PerioSite last=listSites[2];
				PerioSite first=listSites[0];
				bool isFacial=first.IsFacial;
				switch(_random.Next(9)) {
					case 0:
						_rig.Do("bleeding");
						Flag(last,BleedingFlags.Blood);
						break;
					case 1:
						_rig.Do("suppuration "+(isFacial ? "facial" : "lingual"));
						Flag(listSites[1],BleedingFlags.Suppuration);
						break;
					case 2:
						_rig.Do("plaque mesial","calculus distal");
						Flag(new PerioSite(first.Tooth,isFacial ? PerioSurf.MB : PerioSurf.ML),BleedingFlags.Plaque);
						Flag(new PerioSite(first.Tooth,isFacial ? PerioSurf.DB : PerioSurf.DL),BleedingFlags.Calculus);
						break;
					case 3:
						SayRow("recession",PerioSequenceType.GingMargin,listSites,GetValues(3));
						break;
					case 4 when isFacial || first.Tooth>16:
						SayRow("MGJ",PerioSequenceType.MGJ,listSites,Enumerable.Range(0,3).Select(x => 5+_random.Next(4)).ToArray());
						break;
					case 5 when isFacial:
						int mobility=1+_random.Next(3);
						_rig.Do("mobility "+_arrayWords[mobility]);
						Values[new PerioSite(first.Tooth,PerioSurf.B,PerioSequenceType.Mobility)]=mobility;
						break;
					case 6:
						_rig.Do("furcation two "+(isFacial ? "buccal" : "lingual"));
						Values[new PerioSite(first.Tooth,listSites[1].Surf,PerioSequenceType.Furcation)]=2;
						break;
				}
			}

			private void SayRow(string word,PerioSequenceType row,List<PerioSite> listSites,int[] arrayValues) {
				_rig.Do(word+" "+string.Join(" ",arrayValues));
				Enter(listSites.Select(x => new PerioSite(x.Tooth,x.Surf,row)).ToList(),arrayValues);
			}

			private void Flag(PerioSite perioSite,BleedingFlags flag) {
				Flags[perioSite]=(Flags.TryGetValue(perioSite,out BleedingFlags flags) ? flags : BleedingFlags.None)|flag;
			}
		}

		[TestMethod]
		[DataRow(1,EnumAdvanceSequence.MaxFirst,ToothNumberingNomenclature.Universal,"")]
		[DataRow(2,EnumAdvanceSequence.FacialsFirst,ToothNumberingNomenclature.Universal,"")]
		[DataRow(3,EnumAdvanceSequence.MaxFirst,ToothNumberingNomenclature.Universal,"1,16,17,32")]
		[DataRow(4,EnumAdvanceSequence.FacialsFirst,ToothNumberingNomenclature.Universal,"1,16,17,32")]
		[DataRow(5,EnumAdvanceSequence.MaxFirst,ToothNumberingNomenclature.FDI,"3,14,15,16,19,30")]
		[DataRow(6,EnumAdvanceSequence.FacialsFirst,ToothNumberingNomenclature.FDI,"1,2,17,18")]
		[DataRow(7,EnumAdvanceSequence.MaxFirst,ToothNumberingNomenclature.Palmer,"8,9")]
		public void AWholeExam_EveryCell(int seed,EnumAdvanceSequence enumAdvanceSequence,ToothNumberingNomenclature numbering,string skipped) {
			int[] arraySkipped=skipped=="" ? Array.Empty<int>() : skipped.Split(',').Select(int.Parse).ToArray();
			using PerioVoiceRig rig=new PerioVoiceRig(_drivenGrid!,enumAdvanceSequence,numbering,skipped:arraySkipped);
			Speaker speaker=new Speaker(rig,seed,numbering);
			//The order comes from the tests' own model of a mouth.
			Mouth mouth=new Mouth(enumAdvanceSequence==EnumAdvanceSequence.FacialsFirst,arraySkipped);
			List<List<PerioSite>> listSides=mouth.GetPath(PerioSequenceType.Probing).FindAll(x => !mouth.IsSkipped(x.Tooth)).GroupBy(x => (x.Tooth,x.IsFacial))
				.Select(x => x.ToList()).ToList();
			int toothSkippedByVoice=listSides[listSides.Count/3][0].Tooth;
			bool isSkipSaid=false;
			rig.Start();
			for(int i=0;i<listSides.Count;i++) {
				int tooth=listSides[i][0].Tooth;
				if(tooth==toothSkippedByVoice && !isSkipSaid && !speaker.Values.Keys.Any(x => x.Tooth==tooth)) {
					rig.Do("skip");
					isSkipSaid=true;
				}
				if(rig.Chart.IsSkipped(tooth)) {
					continue;
				}
				speaker.ReadSide(listSides[i],isNamed:i%7==3);
			}
			rig.Session.Stop();
			rig.Pump(() => !rig.Session.IsOn);
			Assert.IsTrue(speaker.CountLost>2 && speaker.CountClicks>0 && speaker.CountUndone>2,"The exam was too easy.");
			AssertEveryCell(rig,speaker);
			rig.Say("323");
			AssertEveryCell(rig,speaker);//off is off
		}

		private static void AssertEveryCell(PerioVoiceRig rig,Speaker speaker) {
			List<string> listDifferences=new List<string>();
			int countValues=0;
			foreach(PerioSequenceType row in _arrayRows) {
				foreach(int tooth in Enumerable.Range(1,32)) {
					foreach(PerioSurf perioSurf in new[] { PerioSurf.DB,PerioSurf.B,PerioSurf.MB,PerioSurf.DL,PerioSurf.L,PerioSurf.ML }) {
						PerioSite perioSite=new PerioSite(tooth,perioSurf,row);
						int? expected=speaker.Values.TryGetValue(perioSite,out int value) ? value : (int?)null;
						int? actual=rig.Chart.GetReading(perioSite);
						countValues+=actual==null ? 0 : 1;
						if(expected!=actual) {
							listDifferences.Add(perioSite+": said "+expected+", on the chart "+actual);
						}
						BleedingFlags flagsExpected=speaker.Flags.TryGetValue(perioSite,out BleedingFlags flags) ? flags : BleedingFlags.None;
						if(row==PerioSequenceType.Probing && rig.Chart.GetFlags(perioSite)!=flagsExpected) {
							listDifferences.Add(perioSite+": said "+flagsExpected+", on the chart "+rig.Chart.GetFlags(perioSite));
						}
					}
				}
			}
			Assert.AreEqual("",string.Join("\n",listDifferences));
			Assert.AreEqual(speaker.Values.Count,countValues);
			//What will be saved: every tooth and row that was charted, through the grid's own list of changes.
			List<(PerioSequenceType,int)> listNotSaved=speaker.Values.Keys.Select(x => (x.Row,x.Tooth)).Distinct()
				.Where(x => !rig.Grid.ListPerioMeasureItemsChanged.Any(y => y.SeqType==x.Row && y.ToothNum==x.Tooth)).ToList();
			Assert.AreEqual(0,listNotSaved.Count,"Not to be saved: "+string.Join(", ",listNotSaved));
		}

		///<summary>The same exam said without a pause for the answers: phrases wait, are joined, and come late. What is entered must be what was said, where it was
		///said for; what cannot be told apart is not entered.</summary>
		[TestMethod]
		[DataRow(EnumAdvanceSequence.MaxFirst)]
		[DataRow(EnumAdvanceSequence.FacialsFirst)]
		public void AnExamSaidFasterThanItsAnswers(EnumAdvanceSequence enumAdvanceSequence) {
			using PerioVoiceRig rig=new PerioVoiceRig(_drivenGrid!,enumAdvanceSequence,skipped:new[] { 1,16,17,32 });
			Mouth mouth=new Mouth(enumAdvanceSequence==EnumAdvanceSequence.FacialsFirst,new[] { 1,16,17,32 });
			List<PerioSite> listSites=mouth.GetPath(PerioSequenceType.Probing).FindAll(x => !mouth.IsSkipped(x.Tooth));
			Random random=new Random(11);
			Dictionary<PerioSite,int> dictValues=listSites.ToDictionary(x => x,x => 1+random.Next(6));
			rig.Start();
			for(int i=0;i<listSites.Count;i+=3) {
				if(i%30==0) {
					rig.Settle();
					rig.Hold();
				}
				rig.Speak(string.Join(" ",listSites.GetRange(i,3).Select(x => dictValues[x])),400);
				rig.BeQuiet(600);
				if(i%30==27) {
					rig.Answer();
				}
			}
			rig.Answer();
			rig.Settle();
			List<PerioSite> listWrong=listSites.FindAll(x => rig.Chart.GetReading(x)!=dictValues[x]);
			Assert.AreEqual(0,listWrong.Count,"Not as said: "+string.Join(", ",listWrong.Take(5))+" "+rig.Session.NoticeText);
			Assert.IsTrue(rig.CountAsked<listSites.Count/3,"Phrases were joined.");
		}
	}
}

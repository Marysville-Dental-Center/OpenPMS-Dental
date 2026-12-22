// The phrase cutter (SCRIBE-5; docs/specs/scribe-structured-entry.md, section 1) on synthetic signals: bursts of a tone for speech, noise for the room.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class PhraseCutterTests {
		private const int RATE=PhraseCutter.SAMPLE_RATE;

		///<summary>A recording made of pieces. Levels are in dB below full scale.</summary>
		private class Signal {
			private readonly Random _random=new Random(5);
			public readonly List<short> Samples=new List<short>();

			///<summary>Noise alone.</summary>
			public Signal Room(int milliseconds,double level) {
				return Add(milliseconds,level,null);
			}

			///<summary>A voice (a tone) over the noise.</summary>
			public Signal Voice(int milliseconds,double level,double levelRoom) {
				return Add(milliseconds,levelRoom,level);
			}

			private Signal Add(int milliseconds,double levelRoom,double? levelVoice) {
				double amplitudeRoom=32768*Math.Pow(10,levelRoom/20)*Math.Sqrt(3);//uniform noise of that loudness
				double amplitudeVoice=levelVoice==null ? 0 : 32768*Math.Pow(10,levelVoice.Value/20)*Math.Sqrt(2);
				for(int i=0;i<milliseconds*RATE/1000;i++) {
					double sample=amplitudeRoom*(_random.NextDouble()*2-1)+amplitudeVoice*Math.Sin(2*Math.PI*220*Samples.Count/RATE);
					Samples.Add((short)Math.Round(Math.Max(-32768,Math.Min(32767,sample))));
				}
				return this;
			}
		}

		private static List<SpokenPhrase> Cut(Signal signal,int block=1600,PhraseCutterOptions? options=null) {
			PhraseCutter phraseCutter=new PhraseCutter(options);
			short[] arraySamples=signal.Samples.ToArray();
			List<SpokenPhrase> listSpokenPhrases=new List<SpokenPhrase>();
			for(int i=0;i<arraySamples.Length;i+=block) {
				listSpokenPhrases.AddRange(phraseCutter.Add(new ReadOnlySpan<short>(arraySamples,i,Math.Min(block,arraySamples.Length-i))));
			}
			Assert.AreEqual(arraySamples.Length,phraseCutter.SamplesTaken);
			SpokenPhrase? spokenPhrase=phraseCutter.Finish();
			if(spokenPhrase!=null) {
				listSpokenPhrases.Add(spokenPhrase);
			}
			//True of every recording: a phrase is that part of it, no longer than allowed, and none overlaps another.
			long end=0;
			foreach(SpokenPhrase spokenPhraseCur in listSpokenPhrases) {
				Assert.IsTrue(spokenPhraseCur.First>=end,"A sample twice");
				Assert.IsTrue(spokenPhraseCur.SpeechStart>=spokenPhraseCur.First && spokenPhraseCur.SpeechStart<spokenPhraseCur.End);
				Assert.IsTrue(spokenPhraseCur.Duration<=(options??new PhraseCutterOptions()).MaxPhrase,"Too long: "+spokenPhraseCur.Duration);
				CollectionAssert.AreEqual(arraySamples.Skip((int)spokenPhraseCur.First).Take(spokenPhraseCur.Samples.Length).ToArray(),spokenPhraseCur.Samples);
				end=spokenPhraseCur.End;
			}
			return listSpokenPhrases;
		}

		private static void AssertAt(double expectedSeconds,long sample,double within=0.021) {
			Assert.AreEqual(expectedSeconds,sample/(double)RATE,within);
		}

		[TestMethod]
		[DataRow(-70.0,-30.0)]
		[DataRow(-45.0,-25.0)]//suction
		[DataRow(-35.0,-20.0)]//a handpiece
		public void PhrasesWithPauses(double levelRoom,double levelVoice) {
			Signal signal=new Signal().Room(4000,levelRoom).Voice(700,levelVoice,levelRoom).Room(800,levelRoom).Voice(300,levelVoice,levelRoom)
				.Room(300,levelRoom).Voice(300,levelVoice,levelRoom).Room(2000,levelRoom);
			List<SpokenPhrase> listSpokenPhrases=Cut(signal,options:new PhraseCutterOptions { FloorAtStart=levelRoom });
			Assert.AreEqual(2,listSpokenPhrases.Count);
			//200 ms are kept on each side; 300 ms of quiet do not end a phrase
			AssertAt(3.8,listSpokenPhrases[0].First);
			AssertAt(4.0,listSpokenPhrases[0].SpeechStart);
			AssertAt(4.9,listSpokenPhrases[0].End);
			AssertAt(5.3,listSpokenPhrases[1].First);
			AssertAt(6.6,listSpokenPhrases[1].End);
		}

		///<summary>The same phrases whatever the blocks.</summary>
		[TestMethod]
		public void BlocksOfAnySize() {
			Signal signal=new Signal().Room(500,-50).Voice(900,-25,-50).Room(700,-50).Voice(6000,-25,-50).Room(130,-50).Voice(333,-25,-50);
			List<(long,int)> listExpected=Cut(signal).Select(x => (x.First,x.Samples.Length)).ToList();
			Assert.IsTrue(listExpected.Count>=3);
			foreach(int block in new[] { 1,7,160,319,320,321,4800,1000000 }) {
				CollectionAssert.AreEqual(listExpected,Cut(signal,block).Select(x => (x.First,x.Samples.Length)).ToList(),"Blocks of "+block);
			}
		}

		///<summary>Someone who does not pause: cut at the quietest moment of the last second, with every sample in one phrase and none in two.</summary>
		[TestMethod]
		public void ALongPhraseIsCutAtItsQuietestMoment() {
			Signal signal=new Signal().Room(3000,-55).Voice(3300,-20,-55).Room(100,-55).Voice(3000,-20,-55).Room(1000,-55);
			List<SpokenPhrase> listSpokenPhrases=Cut(signal);
			Assert.AreEqual(2,listSpokenPhrases.Count);
			AssertAt(6.35,listSpokenPhrases[0].End,0.04);//the 100 ms pause is from 6.30 to 6.40
			Assert.AreEqual(listSpokenPhrases[0].End,listSpokenPhrases[1].First,"Nothing between them is left out");
			AssertAt(9.6,listSpokenPhrases[1].End);
		}

		[TestMethod]
		public void SpeechWithoutAnyPauseIsCutAndNothingOfItLost() {
			Signal signal=new Signal().Room(3000,-55);
			for(int i=0;i<50;i++) {
				signal.Voice(260,-20,-55).Voice(40,-38,-55);//syllables; a sound that never changes for three seconds is the room's
			}
			signal.Room(1000,-55);
			List<SpokenPhrase> listSpokenPhrases=Cut(signal);
			Assert.IsTrue(listSpokenPhrases.Count>=4);
			for(int i=1;i<listSpokenPhrases.Count;i++) {
				Assert.AreEqual(listSpokenPhrases[i-1].End,listSpokenPhrases[i].First);
				Assert.IsTrue(listSpokenPhrases[i-1].Duration>=TimeSpan.FromSeconds(2.9));
			}
			Assert.IsTrue(listSpokenPhrases[0].First<=3*RATE && listSpokenPhrases.Last().End>=18*RATE,"All of it");
		}

		///<summary>Suction turned on: until the cutter is used to it, it is taken for speech, never the other way round.</summary>
		[TestMethod]
		public void TheFloorFollowsTheRoom() {
			Signal signal=new Signal().Room(4000,-65).Room(8000,-40).Voice(600,-25,-40).Room(1000,-40);
			List<SpokenPhrase> listSpokenPhrases=Cut(signal);
			SpokenPhrase spokenPhraseLast=listSpokenPhrases.Last();
			AssertAt(12.0,spokenPhraseLast.SpeechStart);
			AssertAt(12.8,spokenPhraseLast.End);
			Assert.IsTrue(listSpokenPhrases[listSpokenPhrases.Count-2].End<=(4+3+0.6)*RATE,"The suction is speech for the length of the floor's window at most.");
			//Turned off again: quiet at once, and a softer voice is heard
			signal=new Signal().Room(5000,-40).Room(1000,-65).Voice(600,-45,-65).Room(1000,-65);
			AssertAt(6.0,Cut(signal,options:new PhraseCutterOptions { FloorAtStart=-40 }).Single().SpeechStart);
		}

		[TestMethod]
		public void SpeechFromTheFirstMomentIsHeard() {
			List<SpokenPhrase> listSpokenPhrases=Cut(new Signal().Voice(800,-30,-55).Room(1000,-55));
			Assert.AreEqual(1,listSpokenPhrases.Count);
			Assert.AreEqual(0,listSpokenPhrases[0].First);
			AssertAt(1.0,listSpokenPhrases[0].End);
		}

		[TestMethod]
		public void SilenceAndClicksAreNoPhrases() {
			Assert.AreEqual(0,Cut(new Signal().Room(10000,-62)).Count);
			Assert.AreEqual(0,Cut(new Signal().Room(10000,-200)).Count,"Digital silence");
			Assert.AreEqual(0,Cut(new Signal().Room(4000,-60).Voice(20,-20,-60).Room(2000,-60)).Count,"A click");
			//A microphone's constant offset is no sound
			Signal signal=new Signal().Room(5000,-62);
			for(int i=0;i<signal.Samples.Count;i++) {
				signal.Samples[i]+=3000;
			}
			Assert.AreEqual(0,Cut(signal).Count);
		}

		[TestMethod]
		public void WhatIsSaidWhenTheRecordingEndsIsAPhrase() {
			List<SpokenPhrase> listSpokenPhrases=Cut(new Signal().Room(1000,-62).Voice(507,-25,-62));
			Assert.AreEqual(1,listSpokenPhrases.Count);
			AssertAt(1.507,listSpokenPhrases[0].End,0.0001);
			PhraseCutter phraseCutter=new PhraseCutter();
			Assert.IsNull(phraseCutter.Finish());
			Assert.ThrowsExactly<InvalidOperationException>(() => phraseCutter.Add(new short[1]));
		}

		[TestMethod]
		public void ThePhraseFitsTheApi() {
			Assert.IsTrue(4*RATE<=PhraseCutter.MAX_SAMPLES);
			Assert.ThrowsExactly<ArgumentException>(() => new PhraseCutter(new PhraseCutterOptions { MaxPhrase=TimeSpan.FromSeconds(4.2) }));
			Assert.ThrowsExactly<ArgumentException>(() => new PhraseCutter(new PhraseCutterOptions { Quiet=TimeSpan.Zero }));
			Assert.ThrowsExactly<ArgumentException>(() => new PhraseCutter(new PhraseCutterOptions { CutSearch=TimeSpan.FromSeconds(4) }));
			Assert.ThrowsExactly<ArgumentException>(() => new PhraseCutter(new PhraseCutterOptions { Margin=0 }));
		}

		[TestMethod]
		public void TheFiguresAreParameters() {
			Signal signal=new Signal().Room(3000,-62).Voice(300,-25,-62).Room(300,-62).Voice(300,-25,-62).Room(1000,-62);
			Assert.AreEqual(1,Cut(signal).Count);
			List<SpokenPhrase> listSpokenPhrases=Cut(signal,options:new PhraseCutterOptions { Quiet=TimeSpan.FromMilliseconds(200),Kept=TimeSpan.FromMilliseconds(150) });
			Assert.AreEqual(2,listSpokenPhrases.Count);
			AssertAt(2.85,listSpokenPhrases[0].First);
			Assert.AreEqual(listSpokenPhrases[0].End,listSpokenPhrases[1].First,"What is kept on both sides of a short pause is shared, not repeated.");
		}

		[TestMethod]
		public void Joining() {
			SpokenPhrase spokenPhrase=new SpokenPhrase(10,12,new short[] { 1,2,3 }).Join(new SpokenPhrase(20,21,new short[] { 4,5 }));
			Assert.AreEqual(10,spokenPhrase.First);
			Assert.AreEqual(12,spokenPhrase.SpeechStart);
			CollectionAssert.AreEqual(new short[] { 1,2,3,4,5 },spokenPhrase.Samples);
			Assert.ThrowsExactly<ArgumentException>(() => new SpokenPhrase(10,12,new short[3]).Join(new SpokenPhrase(12,12,new short[3])));
		}
	}
}

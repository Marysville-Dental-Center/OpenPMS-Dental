// The benchmark's corpus, normaliser and scoring (tools\ScribeBench\Scoring, SCRIBE-0), fixed before the first run so they are not tuned to its
// outputs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ScribeBench;

namespace SpeechTests {
	[TestClass]
	public class ScoringTests {
		private static string N(string text) {
			return TextNormalizer.ToText(TextNormalizer.Normalize(text));
		}

		[TestMethod]
		public void Normalizer_CasePunctuationAndHash() {
			Assert.AreEqual("tooth 14 has a do amalgam",N("Tooth #14 has a DO amalgam."));
			Assert.AreEqual("upper right quadrant",N("Upper-right quadrant!"));
			Assert.AreEqual("patients chart",N("Patient's chart"));
		}

		[TestMethod]
		public void Normalizer_NumberWords() {
			Assert.AreEqual("tooth 14",N("tooth fourteen"));
			Assert.AreEqual("tooth 21 and 30",N("tooth twenty one and thirty"));
			Assert.AreEqual("tooth 21",N("tooth twenty-one"));
			Assert.AreEqual("1.5 mm",N("one point five millimeters"));
			Assert.AreEqual("1.5 mm",N("1.5 mm"));
			Assert.AreEqual("5 4 6",N("five, four, six"));
			Assert.AreEqual("oh",N("oh"));
		}

		[TestMethod]
		public void Normalizer_SpeltLettersAndUnits() {
			Assert.AreEqual("mod composite",N("M.O.D. composite"));
			Assert.AreEqual("mod composite",N("M O D composite"));
			Assert.AreEqual("mod composite",N("MOD composite"));
			Assert.AreEqual("a crown",N("a crown"));
			Assert.AreEqual("3 mm",N("3 millimetres"));
			Assert.AreEqual("3 mm",N("3mm".Replace("3mm","3 mm")));
		}

		[TestMethod]
		public void Normalizer_TagsDentalTerms() {
			List<NormalWord> listWords=TextNormalizer.Normalize("Tooth {14} {MOD}, {upper right}.");
			Assert.AreEqual("tooth {14} {mod} {upper} {right}",TextNormalizer.ToText(listWords));
			Assert.AreEqual(4,listWords.Count(x => x.IsDental));
		}

		[TestMethod]
		public void Score_CountsSubstitutionsDeletionsInsertions_AndDentalErrors() {
			List<NormalWord> listReference=TextNormalizer.Normalize("Tooth {14} {MOD} composite");
			ClipScore clipScore=WordScore.Score(listReference,TextNormalizer.Normalize("tooth 14 MOD composite"));
			Assert.AreEqual(0,clipScore.Errors);
			Assert.AreEqual(2,clipScore.DentalTerms);
			clipScore=WordScore.Score(listReference,TextNormalizer.Normalize("tooth 40 mod a composite"));
			Assert.AreEqual(1,clipScore.Substitutions);
			Assert.AreEqual(1,clipScore.Insertions);
			Assert.AreEqual(0,clipScore.Deletions);
			Assert.AreEqual(1,clipScore.DentalErrors);
			clipScore=WordScore.Score(listReference,TextNormalizer.Normalize("tooth composite"));
			Assert.AreEqual(2,clipScore.Deletions);
			Assert.AreEqual(2,clipScore.DentalErrors);
			Assert.AreEqual(4,clipScore.ReferenceWords);
		}

		[TestMethod]
		public void Rates_AndBootstrapInterval() {
			List<ClipScore> listScores=new List<ClipScore> {
				new ClipScore { ReferenceWords=10,Substitutions=1,DentalTerms=4,DentalErrors=1 },
				new ClipScore { ReferenceWords=10,DentalTerms=4 },
			};
			Assert.AreEqual(0.05,WordScore.GetWordErrorRate(listScores),1e-9);
			Assert.AreEqual(0.125,WordScore.GetDentalErrorRate(listScores),1e-9);
			(double low,double high)=WordScore.GetBootstrapInterval(listScores,WordScore.GetWordErrorRate);
			Assert.IsTrue(low>=0 && low<=0.05 && high>=0.05 && high<=0.1,low+" - "+high);
			Assert.AreEqual((low,high),WordScore.GetBootstrapInterval(listScores,WordScore.GetWordErrorRate),"The seed is fixed.");
		}

		[TestMethod]
		public void Corpus_SpokenForm_SpellsAbbreviations_AndHasNoCdtCode() {
			Assert.AreEqual("Tooth 3 M. O. D. composite, no complications.",Corpus.GetSpoken(Corpus.Sentences[0]));
			Assert.AreEqual("Took B. W. X. and a P. A. of tooth 12.",Corpus.GetSpoken(Corpus.Sentences[4]));
			Assert.IsTrue(Corpus.Sentences.Length>=55,"About 60 sentences.");
			foreach(string sentence in Corpus.Sentences) {
				Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(sentence,@"\bD\d{4}\b"),"No CDT code: "+sentence);
				Assert.AreEqual(sentence.Count(x => x=='{'),sentence.Count(x => x=='}'),sentence);
				Assert.IsTrue(TextNormalizer.Normalize(sentence).Any(x => x.IsDental),"Every sentence has a dental term: "+sentence);
			}
		}

		[TestMethod]
		public void WavReader_ReadsPcm16Mono16k_AndRefusesOtherFormats() {
			byte[] arrayWav=MakeWav(16000,1,16,new byte[] { 0x00,0x40,0x00,0xC0 });
			CollectionAssert.AreEqual(new[] { 0.5f,-0.5f },WavReader.ReadSamples(arrayWav));
			Assert.ThrowsExactly<InvalidDataException>(() => WavReader.ReadSamples(MakeWav(44100,1,16,new byte[4])));
			Assert.ThrowsExactly<InvalidDataException>(() => WavReader.ReadSamples(MakeWav(16000,2,16,new byte[4])));
			Assert.ThrowsExactly<InvalidDataException>(() => WavReader.ReadSamples(new byte[] { 1,2,3 }));
			byte[] arrayBad=MakeWav(16000,1,16,new byte[4]);
			BitConverter.GetBytes(int.MaxValue).CopyTo(arrayBad,40);//the data chunk's size runs past the end
			Assert.ThrowsExactly<InvalidDataException>(() => WavReader.ReadSamples(arrayBad));
		}

		public static byte[] MakeWav(int rate,int channels,int bits,byte[] arrayData) {
			using(MemoryStream memoryStream=new MemoryStream())
			using(BinaryWriter binaryWriter=new BinaryWriter(memoryStream)) {
				binaryWriter.Write("RIFF".ToCharArray());
				binaryWriter.Write(36+arrayData.Length);
				binaryWriter.Write("WAVE".ToCharArray());
				binaryWriter.Write("fmt ".ToCharArray());
				binaryWriter.Write(16);
				binaryWriter.Write((short)1);
				binaryWriter.Write((short)channels);
				binaryWriter.Write(rate);
				binaryWriter.Write(rate*channels*bits/8);
				binaryWriter.Write((short)(channels*bits/8));
				binaryWriter.Write((short)bits);
				binaryWriter.Write("data".ToCharArray());
				binaryWriter.Write(arrayData.Length);
				binaryWriter.Write(arrayData);
				binaryWriter.Flush();
				return memoryStream.ToArray();
			}
		}
	}
}

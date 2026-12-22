// The three tones (SCRIBE-1b), as samples: none is played.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api.Speech;

namespace DictationTests {
	[TestClass]
	public class DictationTonesTests {
		[TestMethod]
		public void Tones_AreShort_SoftAtTheirEnds_AndDiffer() {
			DictationTone[] dictationTones=((DictationTone[])Enum.GetValues(typeof(DictationTone))).Where(x => x!=DictationTone.None).ToArray();
			Assert.AreEqual(4,dictationTones.Length);
			foreach(DictationTone dictationTone in dictationTones) {
				short[] samples=DictationTones.GetSamples(dictationTone);
				Assert.IsTrue(samples.Length<DictationTones.SampleRate*0.4,dictationTone+" is too long.");
				Assert.IsTrue(samples.Max(x => Math.Abs((int)x))>4000,dictationTone+" is too quiet.");
				Assert.IsTrue(samples.Max(x => Math.Abs((int)x))<10000,dictationTone+" is too loud.");
				Assert.AreEqual(0,samples[0]);
				Assert.IsTrue(samples.Skip(samples.Length-DictationTones.SampleRate/20).All(x => x==0),dictationTone+" does not end in silence.");
				for(int i=1;i<samples.Length;i++) {
					Assert.IsTrue(Math.Abs(samples[i]-samples[i-1])<2000,dictationTone+" clicks at "+i);
				}
			}
			for(int i=0;i<dictationTones.Length;i++) {
				for(int j=i+1;j<dictationTones.Length;j++) {
					Assert.IsFalse(DictationTones.GetSamples(dictationTones[i]).SequenceEqual(DictationTones.GetSamples(dictationTones[j])),dictationTones[i]+" and "
						+dictationTones[j]+" are the same.");
				}
			}
		}
	}
}

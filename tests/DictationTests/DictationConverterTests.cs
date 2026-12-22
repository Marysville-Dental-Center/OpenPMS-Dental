// The converter to 16 kHz, 16-bit, mono (SCRIBE-1b), with made-up signals: length, level, what is above 8 kHz, and buffers of any size.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace DictationTests {
	///<summary>Signals as a microphone would give them.</summary>
	internal static class Signal {
		///<summary>A sine at half of full scale, the same in every channel.</summary>
		public static byte[] GetTone(DictationCaptureFormat dictationCaptureFormat,double hertz,int frames,int frameFirst=0) {
			return GetBytes(dictationCaptureFormat,frames,(frame,channel) => 0.5*Math.Sin(2*Math.PI*hertz*(frame+frameFirst)/dictationCaptureFormat.SampleRate));
		}

		public static byte[] GetBytes(DictationCaptureFormat dictationCaptureFormat,int frames,Func<int,int,double> funcSample) {
			List<byte> listBytes=new List<byte>(frames*dictationCaptureFormat.BytesPerFrame);
			for(int i=0;i<frames;i++) {
				for(int c=0;c<dictationCaptureFormat.Channels;c++) {
					double sample=funcSample(i,c);
					switch(dictationCaptureFormat.SampleType) {
						case DictationSampleType.Float32:
							listBytes.AddRange(BitConverter.GetBytes((float)sample));
							break;
						case DictationSampleType.Pcm16:
							listBytes.AddRange(BitConverter.GetBytes((short)Math.Round(sample*32767)));
							break;
						case DictationSampleType.Pcm24:
							listBytes.AddRange(BitConverter.GetBytes((int)Math.Round(sample*8388607)).Take(3));
							break;
						default:
							listBytes.AddRange(BitConverter.GetBytes((int)Math.Round(sample*2147483647.0)));
							break;
					}
				}
			}
			return listBytes.ToArray();
		}

		///<summary>The level against a sine at half of full scale, in dB, without the first and last 50 ms.</summary>
		public static double GetLevel(short[] samples) {
			double[] middle=samples.Skip(800).Take(samples.Length-1600).Select(x => x/32768.0).ToArray();
			double rms=Math.Sqrt(middle.Sum(x => x*x)/middle.Length);
			return 20*Math.Log10(Math.Max(rms,1e-9)/(0.5/Math.Sqrt(2)));
		}
	}

	[TestClass]
	public class DictationConverterTests {
		private static short[] ConvertAll(DictationCaptureFormat dictationCaptureFormat,byte[] bytes,Func<int> funcSize) {
			DictationConverter dictationConverter=new DictationConverter(dictationCaptureFormat);
			List<short> listSamples=new List<short>();
			for(int i=0;i<bytes.Length;) {
				int count=Math.Min(funcSize(),bytes.Length-i);
				listSamples.AddRange(dictationConverter.Convert(bytes.AsSpan(i,count)));
				i+=count;
			}
			listSamples.AddRange(dictationConverter.Finish());
			return listSamples.ToArray();
		}

		[TestMethod]
		[DataRow(48000,2,DictationSampleType.Float32)]
		[DataRow(48000,1,DictationSampleType.Pcm24)]
		[DataRow(44100,2,DictationSampleType.Float32)]
		[DataRow(44100,1,DictationSampleType.Pcm16)]
		[DataRow(32000,1,DictationSampleType.Pcm32)]
		[DataRow(16000,1,DictationSampleType.Pcm16)]
		[DataRow(16000,2,DictationSampleType.Float32)]
		[DataRow(8000,1,DictationSampleType.Pcm16)]
		[DataRow(96000,2,DictationSampleType.Pcm32)]
		[DataRow(192000,8,DictationSampleType.Float32)]
		public void Tone_KeepsItsLengthAndLevel(int sampleRate,int channels,DictationSampleType dictationSampleType) {
			DictationCaptureFormat dictationCaptureFormat=new DictationCaptureFormat(sampleRate,channels,dictationSampleType);
			short[] samples=ConvertAll(dictationCaptureFormat,Signal.GetTone(dictationCaptureFormat,1000,sampleRate),
				() => sampleRate/100*dictationCaptureFormat.BytesPerFrame);
			Assert.AreEqual(16000,samples.Length);
			Assert.AreEqual(0,Signal.GetLevel(samples),0.05);
			//The same tone made at 16 kHz: the sound is not moved in time, and nothing is added to it.
			for(int i=800;i<15200;i++) {
				Assert.AreEqual(0.5*Math.Sin(2*Math.PI*1000*i/16000),samples[i]/32768.0,0.0005,"Sample "+i);
			}
		}

		[TestMethod]
		[DataRow(48000)]
		[DataRow(44100)]
		[DataRow(96000)]
		[DataRow(192000)]
		public void SoundAbove8kHz_IsNotFoldedIntoSpeech(int sampleRate) {
			DictationCaptureFormat dictationCaptureFormat=new DictationCaptureFormat(sampleRate,1,DictationSampleType.Float32);
			foreach(int hertz in new[] { 8500,10000,12000,15900,20000 }) {
				short[] samples=ConvertAll(dictationCaptureFormat,Signal.GetTone(dictationCaptureFormat,hertz,sampleRate),() => 1920);
				Assert.IsTrue(Signal.GetLevel(samples)<-80,hertz+" Hz at "+sampleRate+": "+Signal.GetLevel(samples)+" dB");
			}
			foreach(int hertz in new[] { 100,3000,6000,7000 }) {
				short[] samples=ConvertAll(dictationCaptureFormat,Signal.GetTone(dictationCaptureFormat,hertz,sampleRate),() => 1920);
				Assert.AreEqual(0,Signal.GetLevel(samples),0.1,hertz+" Hz at "+sampleRate);
			}
		}

		[TestMethod]
		[DataRow(48000,2,DictationSampleType.Float32)]
		[DataRow(44100,1,DictationSampleType.Pcm24)]
		[DataRow(8000,2,DictationSampleType.Pcm16)]
		[DataRow(16000,1,DictationSampleType.Pcm16)]
		public void BuffersOfAnySize_GiveTheSameSamples(int sampleRate,int channels,DictationSampleType dictationSampleType) {
			DictationCaptureFormat dictationCaptureFormat=new DictationCaptureFormat(sampleRate,channels,dictationSampleType);
			Random random=new Random(11);
			byte[] bytes=Signal.GetBytes(dictationCaptureFormat,sampleRate+137,(frame,channel) => random.NextDouble()-0.5);
			short[] whole=ConvertAll(dictationCaptureFormat,bytes,() => bytes.Length);
			Assert.AreEqual((int)Math.Round((sampleRate+137)*16000.0/sampleRate,MidpointRounding.AwayFromZero),whole.Length);
			foreach(Func<int> funcSize in new Func<int>[] { () => 1,() => 7,() => 4096,() => random.Next(1,5000) }) {
				short[] samples=ConvertAll(dictationCaptureFormat,bytes,funcSize);
				Assert.AreEqual(whole.Length,samples.Length);
				for(int i=0;i<whole.Length;i++) {
					Assert.IsTrue(Math.Abs(whole[i]-samples[i])<=1,"Sample "+i);
				}
			}
		}

		[TestMethod]
		public void ShortStretches_HaveTheirExactLength() {
			foreach(int sampleRate in new[] { 48000,44100,16000,8000 }) {
				DictationCaptureFormat dictationCaptureFormat=new DictationCaptureFormat(sampleRate,1,DictationSampleType.Pcm16);
				foreach(int frames in new[] { 0,1,2,3,100,441,1000 }) {
					short[] samples=ConvertAll(dictationCaptureFormat,new byte[frames*2],() => 64);
					Assert.AreEqual((int)Math.Round(frames*16000.0/sampleRate,MidpointRounding.AwayFromZero),samples.Length,frames+" at "+sampleRate);
				}
			}
		}

		[TestMethod]
		public void Channels_AreAveraged() {
			DictationCaptureFormat dictationCaptureFormat=new DictationCaptureFormat(16000,2,DictationSampleType.Pcm16);
			short[] samples=ConvertAll(dictationCaptureFormat,Signal.GetBytes(dictationCaptureFormat,100,(frame,channel) => channel==0 ? 0.5 : 0),() => 400);
			Assert.AreEqual(100,samples.Length);
			Assert.IsTrue(samples.All(x => Math.Abs(x-8192)<=1));
		}

		[TestMethod]
		public void SoundTooLoud_IsLimitedNotWrapped_AndNotANumberIsSilence() {
			DictationCaptureFormat dictationCaptureFormat=new DictationCaptureFormat(16000,1,DictationSampleType.Float32);
			double[] values=new double[] { 1.5,-1.5,double.NaN,double.PositiveInfinity,1e30,0.25 };
			short[] samples=ConvertAll(dictationCaptureFormat,Signal.GetBytes(dictationCaptureFormat,values.Length,(frame,channel) => values[frame]),() => 24);
			CollectionAssert.AreEqual(new short[] { 32767,-32768,0,0,32767,8192 },samples);
			//In the filter too, it does not stay.
			dictationCaptureFormat=new DictationCaptureFormat(48000,1,DictationSampleType.Float32);
			samples=ConvertAll(dictationCaptureFormat,Signal.GetBytes(dictationCaptureFormat,48000,
				(frame,channel) => frame==10 ? double.NaN : 0.5*Math.Sin(2*Math.PI*1000*frame/48000)),() => 1920);
			Assert.AreEqual(0,Signal.GetLevel(samples),0.05);
		}

		[TestMethod]
		public void FormatsNoMicrophoneGives_AreRefused() {
			foreach((int sampleRate,int channels) in new[] { (0,1),(-48000,1),(3999,1),(384001,1),(48000,0),(48000,33),(int.MaxValue,2) }) {
				DictationCaptureFormat dictationCaptureFormat=new DictationCaptureFormat(sampleRate,channels,DictationSampleType.Pcm16);
				Assert.IsFalse(dictationCaptureFormat.IsSupported());
				Assert.ThrowsExactly<ArgumentException>(() => new DictationConverter(dictationCaptureFormat));
			}
		}
	}
}

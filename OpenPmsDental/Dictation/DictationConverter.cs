// SCRIBE-1b (docs/specs/scribe-1-dictation.md, section 3; docs/port-notes/SCRIBE-1b.md): what a microphone gives, in its own format, converted while
// recording to dictation's 16 kHz, 16-bit, mono. The resampler is NAudio's WdlResampler with its windowed-sinc filter, chosen by measuring (the port
// note has the figures): NAudio's ready-made WdlResamplingSampleProvider uses the same class's weak filter, which dulls speech and folds what is
// above 8 kHz back into it. Pure code: no device, no thread, no file.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Buffers.Binary;
using NAudio.Dsp;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public enum DictationSampleType {
		Float32,
		Pcm16,
		///<summary>Three bytes a sample.</summary>
		Pcm24,
		///<summary>Four bytes, also for 24-bit sound in 32-bit samples, which has its bits at the top.</summary>
		Pcm32,
	}

	///<summary>The format a capture gives its sound in, interleaved.</summary>
	public sealed class DictationCaptureFormat {
		public const int SampleRateMin=4000;
		public const int SampleRateMax=384000;
		public const int ChannelsMax=32;

		public int SampleRate { get; }
		public int Channels { get; }
		public DictationSampleType SampleType { get; }

		public int BytesPerSample {
			get {
				switch(SampleType) {
					case DictationSampleType.Pcm16:
						return 2;
					case DictationSampleType.Pcm24:
						return 3;
					default:
						return 4;
				}
			}
		}

		public int BytesPerFrame {
			get { return BytesPerSample*Channels; }
		}

		public DictationCaptureFormat(int sampleRate,int channels,DictationSampleType sampleType) {
			SampleRate=sampleRate;
			Channels=channels;
			SampleType=sampleType;
		}

		///<summary>False for numbers no microphone gives: they come from a driver, which is not trusted.</summary>
		public bool IsSupported() {
			return SampleRate>=SampleRateMin && SampleRate<=SampleRateMax && Channels>=1 && Channels<=ChannelsMax;
		}
	}

	///<summary>Converts one stretch of sound: Convert for each buffer, whatever its size, then Finish once. The buffers' sizes do not change the result,
	///and the stretch comes out exactly as long as it went in, to the nearest sample at 16 kHz.</summary>
	public sealed class DictationConverter {
		///<summary>The filter's length at up to 48 kHz, in samples of the device; longer in proportion above. Its pass band ends at 7.2 kHz and it is
		///more than 100 dB down from 8.5 kHz.</summary>
		private const int FilterSamples=256;
		private const int FilterPhases=32;

		private readonly DictationCaptureFormat _format;
		///<summary>Null when the device already gives 16 kHz.</summary>
		private readonly WdlResampler? _wdlResampler;
		private readonly int _filterSamples;
		///<summary>The bytes of a frame that the last buffer cut in two.</summary>
		private readonly byte[] _bytesLeft;
		private int _bytesLeftCount;
		private float[] _mono=new float[4800];
		private float[] _converted=new float[1600];
		private long _framesIn;
		private long _samplesOut;

		public DictationConverter(DictationCaptureFormat dictationCaptureFormat) {
			if(!dictationCaptureFormat.IsSupported()) {
				throw new ArgumentException("Not a format of a microphone.",nameof(dictationCaptureFormat));
			}
			_format=dictationCaptureFormat;
			_bytesLeft=new byte[dictationCaptureFormat.BytesPerFrame];
			if(dictationCaptureFormat.SampleRate==PcmWavFile.SampleRate) {
				return;
			}
			_filterSamples=FilterSamples*((dictationCaptureFormat.SampleRate+47999)/48000);
			_wdlResampler=new WdlResampler();
			_wdlResampler.SetMode(false,0,true,_filterSamples,FilterPhases);
			_wdlResampler.SetFeedMode(true);
			_wdlResampler.SetRates(dictationCaptureFormat.SampleRate,PcmWavFile.SampleRate);
		}

		///<summary>The samples that are ready after these bytes; the last few milliseconds come with a later buffer or Finish.</summary>
		public short[] Convert(ReadOnlySpan<byte> bytes) {
			int bytesPerFrame=_format.BytesPerFrame;
			int frames=(_bytesLeftCount+bytes.Length)/bytesPerFrame;
			if(_mono.Length<frames) {
				_mono=new float[frames];
			}
			int frame=0;
			if(_bytesLeftCount>0) {
				int count=Math.Min(bytesPerFrame-_bytesLeftCount,bytes.Length);
				bytes.Slice(0,count).CopyTo(_bytesLeft.AsSpan(_bytesLeftCount));
				_bytesLeftCount+=count;
				bytes=bytes.Slice(count);
				if(_bytesLeftCount<bytesPerFrame) {
					return Array.Empty<short>();
				}
				_mono[frame++]=GetMono(_bytesLeft);
				_bytesLeftCount=0;
			}
			for(;frame<frames;frame++) {
				_mono[frame]=GetMono(bytes);
				bytes=bytes.Slice(bytesPerFrame);
			}
			bytes.CopyTo(_bytesLeft);
			_bytesLeftCount=bytes.Length;
			_framesIn+=frames;
			return Resample(_mono.AsSpan(0,frames),long.MaxValue);
		}

		///<summary>The samples still inside the filter, so that the stretch has its exact length.</summary>
		public short[] Finish() {
			long samplesWanted=(_framesIn*PcmWavFile.SampleRate+_format.SampleRate/2)/_format.SampleRate;
			short[] samples=new short[(int)Math.Max(0,samplesWanted-_samplesOut)];
			int used=0;
			float[] silence=new float[_filterSamples];
			//Each turn moves the filter by its whole length; two are enough.
			for(int i=0;i<4 && used<samples.Length;i++) {
				short[] samplesMore=Resample(silence,samplesWanted);
				samplesMore.CopyTo(samples,used);
				used+=samplesMore.Length;
			}
			return samples;
		}

		private short[] Resample(ReadOnlySpan<float> mono,long samplesOutMax) {
			ReadOnlySpan<float> converted=mono;
			if(_wdlResampler!=null) {
				if(mono.Length==0) {
					return Array.Empty<short>();
				}
				_wdlResampler.ResamplePrepare(mono.Length,1,out Span<float> spanInput);
				mono.CopyTo(spanInput);
				int size=(int)(mono.Length*(long)PcmWavFile.SampleRate/_format.SampleRate)+_filterSamples+2;
				if(_converted.Length<size) {
					_converted=new float[size];
				}
				int count=_wdlResampler.ResampleOut(_converted,mono.Length,_converted.Length,1);
				converted=_converted.AsSpan(0,count);
			}
			int countOut=(int)Math.Min(converted.Length,samplesOutMax-_samplesOut);
			short[] samples=new short[countOut];
			for(int i=0;i<countOut;i++) {
				samples[i]=ToSample(converted[i]);
			}
			_samplesOut+=countOut;
			return samples;
		}

		///<summary>The average of the frame's channels.</summary>
		private float GetMono(ReadOnlySpan<byte> bytes) {
			float sum=0;
			int bytesPerSample=_format.BytesPerSample;
			for(int i=0;i<_format.Channels;i++) {
				ReadOnlySpan<byte> bytesSample=bytes.Slice(i*bytesPerSample,bytesPerSample);
				switch(_format.SampleType) {
					case DictationSampleType.Pcm16:
						sum+=BinaryPrimitives.ReadInt16LittleEndian(bytesSample)/32768f;
						break;
					case DictationSampleType.Pcm24:
						sum+=(bytesSample[0]<<8 | bytesSample[1]<<16 | bytesSample[2]<<24)/2147483648f;
						break;
					case DictationSampleType.Pcm32:
						sum+=BinaryPrimitives.ReadInt32LittleEndian(bytesSample)/2147483648f;
						break;
					default:
						float sample=BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytesSample));
						//One "not a number" of a driver would stay in the filter and silence what follows.
						sum+=float.IsFinite(sample) ? Math.Clamp(sample,-4f,4f) : 0;
						break;
				}
			}
			return sum/_format.Channels;
		}

		private static short ToSample(float value) {
			return (short)Math.Clamp((int)MathF.Round(value*32768f),short.MinValue,short.MaxValue);
		}
	}
}

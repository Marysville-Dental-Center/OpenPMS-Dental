// SCRIBE-1b (docs/specs/scribe-1-dictation.md, section 7): the short tones a doctor hears without looking at the screen. Made here, no sound
// files. Each plays through a stream of its own to Windows' mixer (WASAPI, shared mode), as the CRM's recordings do, so it neither cuts off another
// sound of the program nor is cut off by one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {

	public static class DictationTones {
		public const int SampleRate=48000;
		private const double Volume=0.25;
		private const int EdgeMilliseconds=8;
		///<summary>Silence at the end: what the sound card still holds when the last sample was taken is cut off.</summary>
		private const int EndMilliseconds=60;
		private static readonly TimeSpan _timeSpanMax=TimeSpan.FromSeconds(3);

		///<summary>Plays the tone and returns at once, on any thread. A computer without a sound device stays silent; it never throws.</summary>
		public static void Play(DictationTone dictationTone) {
			if(dictationTone==DictationTone.None) {
				return;
			}
			Task.Run(() => PlayAsync(dictationTone));//PlayAsync catches all that playing can throw
		}

		private static async Task PlayAsync(DictationTone dictationTone) {
			try {
				byte[] bytes=MemoryMarshal.AsBytes(GetSamples(dictationTone).AsSpan()).ToArray();
				using MemoryStream memoryStream=new MemoryStream(bytes,writable:false);
				using RawSourceWaveStream rawSourceWaveStream=new RawSourceWaveStream(memoryStream,new WaveFormat(SampleRate,16,1));
				await using WasapiPlayer wasapiPlayer=new WasapiPlayerBuilder().WithSharedMode().WithLatency(60).Build();
				TaskCompletionSource<bool> taskCompletionSource=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
				wasapiPlayer.PlaybackStopped+=(sender,e) => taskCompletionSource.TrySetResult(true);
				wasapiPlayer.Init(rawSourceWaveStream);
				wasapiPlayer.Play();
				await Task.WhenAny(taskCompletionSource.Task,Task.Delay(_timeSpanMax)).ConfigureAwait(false);
			}
			catch(Exception ex) when(ex is COMException || ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException) {
				ApiLog.Write("Dictation: a tone could not be played: "+ex.GetType().Name);
			}
		}

		///<summary>The tone's samples, 16-bit mono: started is two notes rising, ended the same two falling, not started one low note twice. Started in an
		///exam just added is the two rising and a third above them, over within what the Perio Chart does not listen to (DictationHost).</summary>
		public static short[] GetSamples(DictationTone dictationTone) {
			switch(dictationTone) {
				case DictationTone.Started:
					return GetNotes((660,70),(990,90));
				case DictationTone.StartedInNewExam:
					return GetNotes((660,70),(990,70),(1320,110));
				case DictationTone.Ended:
					return GetNotes((990,70),(660,90));
				default:
					return GetNotes((220,110),(0,50),(220,110));
			}
		}

		///<summary>Notes one after another, each softened at both ends so it does not click; 0 Hz is silence.</summary>
		private static short[] GetNotes(params (int hertz,int milliseconds)[] notes) {
			int length=EndMilliseconds*SampleRate/1000;
			foreach((int _,int milliseconds) in notes) {
				length+=milliseconds*SampleRate/1000;
			}
			short[] samples=new short[length];
			int start=0;
			foreach((int hertz,int milliseconds) in notes) {
				int count=milliseconds*SampleRate/1000;
				int edge=EdgeMilliseconds*SampleRate/1000;
				for(int i=0;i<count;i++) {
					double level=Math.Min(1,Math.Min(i,count-1-i)/(double)edge);
					double time=i/(double)SampleRate;
					//A little of the octave above, so the low note is heard on a small speaker.
					double wave=Math.Sin(2*Math.PI*hertz*time)*0.75+Math.Sin(4*Math.PI*hertz*time)*0.25;
					samples[start+i]=(short)(wave*Volume*level*short.MaxValue);
				}
				start+=count;
			}
			return samples;
		}
	}
}

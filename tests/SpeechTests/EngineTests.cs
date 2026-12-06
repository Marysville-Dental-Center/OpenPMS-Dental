// The real engine (SCRIBE-0, docs/specs/scribing.md section 8.1): runs only when OPMS_SCRIBE_MODEL names a whisper.cpp model file (a small model on
// the build PC; nothing is downloaded), and transcribes one synthetic sentence made with Windows speech synthesis. It loads the native library,
// whose choice holds for the whole test process, so it runs alone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Speech;
using ScribeBench;

namespace SpeechTests {
	[TestClass]
	[DoNotParallelize]
	public class EngineTests {
		public const string VARIABLE_NAME="OPMS_SCRIBE_MODEL";

		private static string GetModelPath() {
			string? path=Environment.GetEnvironmentVariable(VARIABLE_NAME);
			if(string.IsNullOrWhiteSpace(path)) {
				Assert.Inconclusive(VARIABLE_NAME+" is not set: set it to a whisper.cpp model file (ggml-small.bin, for one) to run the engine test.");
			}
			if(!File.Exists(path)) {
				Assert.Fail(VARIABLE_NAME+" names a file that does not exist: "+path);
			}
			return path!;
		}

		private static float[] Synthesize(string text) {
			using(SpeechSynthesizer speechSynthesizer=new SpeechSynthesizer())
			using(MemoryStream memoryStream=new MemoryStream()) {
				speechSynthesizer.SetOutputToAudioStream(memoryStream,new SpeechAudioFormatInfo(SpeechAudio.SampleRate,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
				speechSynthesizer.Speak(text);
				speechSynthesizer.SetOutputToNull();
				return SpeechAudio.FromPcm16(memoryStream.ToArray());
			}
		}

		[TestMethod]
		public async Task Engine_TranscribesASyntheticDentalSentence_AndCancels() {
			string path=GetModelPath();
			float[] arraySamples=Synthesize("Tooth 14, M. O. D. composite, 3 millimeters on the buccal.");
			List<string> listLog=new List<string>();
			WhisperSpeechEngineFactory whisperSpeechEngineFactory=new WhisperSpeechEngineFactory(actionLog: x => { lock(listLog) { listLog.Add(x); } });
			using(ISpeechEngine speechEngine=await whisperSpeechEngineFactory.LoadAsync(path,SpeechDevice.GpuThenCpu)) {
				Console.WriteLine("Backend "+speechEngine.Backend+" "+speechEngine.DeviceName+" "+speechEngine.FallbackReason+"; model "+speechEngine.ModelType);
				StringBuilder stringBuilder=new StringBuilder();
				int segments=0;
				await foreach(SpeechSegment speechSegment in speechEngine.TranscribeAsync(arraySamples,new SpeechOptions { Prompt=Corpus.DentalPrompt })) {
					stringBuilder.Append(speechSegment.Text);
					segments++;
				}
				string normalized=TextNormalizer.ToText(TextNormalizer.Normalize(stringBuilder.ToString()));
				Console.WriteLine(normalized);
				Assert.IsTrue(segments>=1);
				StringAssert.Contains(normalized,"14");
				StringAssert.Contains(normalized,"buccal");
				//A cancelled transcription ends with OperationCanceledException.
				using(CancellationTokenSource cancellationTokenSource=new CancellationTokenSource()) {
					cancellationTokenSource.Cancel();
					bool isCancelled=false;
					try {
						await foreach(SpeechSegment speechSegment in speechEngine.TranscribeAsync(arraySamples,new SpeechOptions(),cancellationTokenSource.Token)) {
						}
					}
					catch(OperationCanceledException) {
						isCancelled=true;
					}
					Assert.IsTrue(isCancelled,"The cancelled transcription ended with OperationCanceledException.");
				}
			}
			Assert.IsTrue(listLog.Any(x => x.StartsWith("Model loaded: ",StringComparison.Ordinal)),string.Join("\n",listLog));
		}
	}
}

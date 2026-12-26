// SCRIBE-1d (docs/specs/scribe-1-dictation.md, section 8): Setup > Chart > Dictation's Test: five seconds of the microphone, recorded to a file in the Windows
// user's own temporary folder, read into memory to be played back, and deleted. Nothing is sent, and nothing of it stays.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>What Test came to. Problem is "" when it recorded; Bytes is the WAV to play back.</summary>
	public sealed class DictationMicrophoneTestResult {
		public string Problem { get; internal set; }="";
		public bool IsCancelled { get; internal set; }
		public float PeakLevel { get; internal set; }
		public byte[] Bytes { get; internal set; }=Array.Empty<byte>();
	}

	public static class DictationMicrophoneTest {
		public static readonly TimeSpan Length=TimeSpan.FromSeconds(5);
		private const string _prefix="OpenPMS-microphone-test-";
		private const string _textNotRecorded="The test could not be recorded on this computer.";

		///<summary>Records for length into folder and reads it back; the file is deleted before this returns. actionLevel: the level and how long it has
		///recorded, on the recording's thread. Disposes the recorder. Blocks for as long as it records: call it on a background thread.</summary>
		public static DictationMicrophoneTestResult Run(IDictationRecorder dictationRecorder,string deviceId,string folder,TimeSpan length,
			Action<float,TimeSpan> actionLevel,CancellationToken cancellationToken)
		{
			DeleteLeftovers(folder);
			string path=Path.Combine(folder,_prefix+DictationFolder.MakeId()+DictationFolder.Extension);
			using ManualResetEventSlim manualResetEventSlimEnded=new ManualResetEventSlim(false);
			try {
				using(dictationRecorder) {
					float peakLevel=0;
					dictationRecorder.LevelChanged+=level => {
						peakLevel=Math.Max(peakLevel,level);
						actionLevel(level,dictationRecorder.Elapsed);
					};
					dictationRecorder.EndedEarly+=x => manualResetEventSlimEnded.Set();
					string problem=dictationRecorder.Start(deviceId,path);
					if(problem!="") {
						return new DictationMicrophoneTestResult { Problem=problem };
					}
					try {
						manualResetEventSlimEnded.Wait(length,cancellationToken);
					}
					catch(OperationCanceledException) {
						dictationRecorder.Cancel();
						return new DictationMicrophoneTestResult { IsCancelled=true };
					}
					DictationRecording dictationRecording=dictationRecorder.Stop();
					if(dictationRecording.End==DictationRecorderEnd.DeviceLost) {
						return new DictationMicrophoneTestResult { Problem="The microphone was disconnected." };
					}
					if(dictationRecording.End!=DictationRecorderEnd.Stopped) {
						return new DictationMicrophoneTestResult { Problem=_textNotRecorded };
					}
					return new DictationMicrophoneTestResult { PeakLevel=Math.Max(peakLevel,dictationRecording.PeakLevel),Bytes=File.ReadAllBytes(path) };
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("Dictation: the microphone's test: "+ex.GetType().Name);
				return new DictationMicrophoneTestResult { Problem=_textNotRecorded };
			}
			finally {
				TryDelete(path);
			}
		}

		///<summary>What a crash in the middle of a test left.</summary>
		private static void DeleteLeftovers(string folder) {
			try {
				foreach(string path in Directory.GetFiles(folder,_prefix+"*"+DictationFolder.Extension)) {
					if(File.GetLastWriteTimeUtc(path)<DateTime.UtcNow.AddMinutes(-5)) {//a newer one can be another program's test under way
						TryDelete(path);
					}
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("Dictation: an earlier test's file: "+ex.GetType().Name);
			}
		}

		private static void TryDelete(string path) {
			try {
				File.Delete(path);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("Dictation: a test's file could not be deleted now; a later test deletes it: "+ex.GetType().Name);
			}
		}
	}
}

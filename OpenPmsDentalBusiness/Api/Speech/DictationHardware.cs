// SCRIBE-1 (docs/specs/scribe-1-dictation.md, sections 3, 7 and 9): what dictation needs of the computer's hardware, as seams: a recorder, the list of
// microphones and the buttons of a worn button device. The program implements them in OpenPmsDental\Dictation; the tests use fakes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>A microphone Windows offers for recording. DeviceId is Windows' own on this computer; DeviceKey is the same on every computer when IsKeyUnique.</summary>
	public sealed class DictationMicrophone {
		public string DeviceId { get; set; }="";
		public string DeviceKey { get; set; }="";
		public bool IsKeyUnique { get; set; }
		public string Name { get; set; }="";
		///<summary>The sample rate the device itself gives, 0 when unknown.</summary>
		public int SampleRate { get; set; }
		public bool IsDefault { get; set; }
	}

	public enum DictationRecorderEnd { Stopped,Cancelled,DeviceLost,WriteFailed }

	///<summary>What a recording came to: the file is closed and whole unless End is Cancelled (deleted). After WriteFailed (a full disk) it holds what was
	///said until then; with no Length nobody knows yet what the file holds (the disk is slow, or another program holds the file).</summary>
	public sealed class DictationRecording {
		public string FilePath { get; set; }="";
		public TimeSpan Length { get; set; }
		public DictationRecorderEnd End { get; set; }
		///<summary>The loudest level heard, 0 to 1.</summary>
		public float PeakLevel { get; set; }
	}

	///<summary>Records one microphone to a WAV file (PCM, format tag 1, 16 kHz, 16-bit, mono). Events may come on any thread.</summary>
	public interface IDictationRecorder:IDisposable {
		///<summary>About ten times a second while recording: the level, 0 to 1.</summary>
		event Action<float>? LevelChanged;
		///<summary>16 kHz mono samples as recorded (live phrases, SCRIBE-5); not raised while paused.</summary>
		event Action<short[]>? SamplesRecorded;
		///<summary>The recording ended without Stop or Cancel being called (DeviceLost, WriteFailed).</summary>
		event Action<DictationRecording>? EndedEarly;
		TimeSpan Elapsed { get; }
		bool IsRecording { get; }
		bool IsPaused { get; }
		///<summary>deviceId "" is Windows' default. "" when it started, else why not, in staff words.</summary>
		string Start(string deviceId,string filePath);
		void Pause();
		void Resume();
		DictationRecording Stop();
		void Cancel();
	}

	public interface IDictationMicrophones {
		List<DictationMicrophone> GetMicrophones();
	}

	///<summary>One press of a button of a button device. Button is the name kept in the API ("Key.F13", "Consumer.00CD").</summary>
	public sealed class DictationButtonPress {
		public string DeviceKey { get; set; }="";
		public bool IsKeyUnique { get; set; }
		public string DeviceName { get; set; }="";
		public string Button { get; set; }="";
		///<summary>Windows also gives this key to the window in front and it types or acts there (a letter, Enter, a volume key).</summary>
		public bool ActsElsewhere { get; set; }
	}

	public interface IDictationButtonSource:IDisposable {
		///<summary>Presses only: no repeats, no releases, each at most once in 300 ms. On the UI thread.</summary>
		event Action<DictationButtonPress>? Pressed;
		///<summary>Only presses of these devices are raised; null raises every device's (Setup's "Press the button").</summary>
		void SetDevices(IReadOnlyCollection<string>? deviceKeys);
	}
}

// The types of the program's speech-to-text layer: the device preference, what a loaded model runs on, a recognised segment, the options of one
// transcription, the input limits and the layer's exception. Package SCRIBE-0 (docs/specs/scribing.md, section 8.1).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Speech {
	///<summary>Where a model should run.</summary>
	public enum SpeechDevice {
		///<summary>On the GPU through Vulkan (any vendor) when the computer has one that whisper.cpp can use, otherwise on the CPU.</summary>
		GpuThenCpu,
		///<summary>On the CPU only.</summary>
		Cpu,
	}

	///<summary>Where a loaded model actually runs.</summary>
	public enum SpeechBackend {
		Gpu,
		Cpu,
	}

	///<summary>One piece of recognised text with its place in the audio. Probability is whisper.cpp's average token probability, 0 to 1.</summary>
	public class SpeechSegment {
		public string Text { get; }
		public TimeSpan Start { get; }
		public TimeSpan End { get; }
		public float Probability { get; }

		public SpeechSegment(string text,TimeSpan start,TimeSpan end,float probability) {
			Text=text??"";
			Start=start;
			End=end;
			Probability=probability;
		}

		public override string ToString() {
			return "["+Start+" - "+End+"] "+Text;
		}
	}

	///<summary>The options of one transcription. Language is an ISO 639-1 code (two or three lower-case letters), "en" unless set. Prompt is text the
	///model is told came before the audio, so it expects those words (the dental terms of section 4); it is cleaned and bounded by SpeechLimits.
	///Threads is the number of CPU threads whisper.cpp uses, 0 for its default.</summary>
	public class SpeechOptions {
		public string Language { get; set; }="en";
		public string Prompt { get; set; }="";
		public int Threads { get; set; }
	}

	///<summary>The bounds of the layer's inputs (CLAUDE.md, untrusted input). These are the defaults; a caller passes its own (SCRIBE-1 makes them
	///settings).</summary>
	public class SpeechLimits {
		///<summary>The largest model file accepted, in bytes. large-v3, the largest Whisper model, is 3.1 GB.</summary>
		public long MaxModelBytes { get; set; }=4L*1024*1024*1024;
		///<summary>The longest audio accepted for one transcription.</summary>
		public TimeSpan MaxAudio { get; set; }=TimeSpan.FromMinutes(30);
		///<summary>The longest prompt kept, in characters (whisper.cpp keeps at most the last 224 tokens of it anyway).</summary>
		public int MaxPromptChars { get; set; }=1000;
		///<summary>The most CPU threads one transcription may ask for.</summary>
		public int MaxThreads { get; set; }=64;
	}

	///<summary>The layer refused an input or the engine failed. Message is a sentence for the user and the log; it never holds audio or transcript
	///text.</summary>
	public class SpeechEngineException:Exception {
		public SpeechEngineException(string message,Exception? inner=null)
			:base(message,inner)
		{
		}
	}
}

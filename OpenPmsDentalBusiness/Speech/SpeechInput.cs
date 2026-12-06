// The checks of the speech layer's inputs (CLAUDE.md, untrusted input) and the conversion of 16-bit PCM. Package SCRIBE-0 (docs/specs/scribing.md,
// section 8.1). Nothing here touches the native engine, so every check runs without a model.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using CodeBase;

namespace OpenPmsDentalBusiness.Speech {
	///<summary>16 kHz mono audio, the only format the engine takes.</summary>
	public static class SpeechAudio {
		public const int SampleRate=16000;

		///<summary>16-bit signed little-endian mono PCM at 16 kHz to samples in [-1, 1]. An odd byte count is refused.</summary>
		public static float[] FromPcm16(ReadOnlySpan<byte> pcm) {
			if(pcm.Length%2!=0) {
				throw new SpeechEngineException("The audio is not 16-bit PCM: it has an odd number of bytes ("+pcm.Length+").");
			}
			float[] samples=new float[pcm.Length/2];
			for(int i=0;i<samples.Length;i++) {
				short value=unchecked((short)(pcm[2*i]|(pcm[2*i+1]<<8)));//the project checks overflow; the bytes are two's complement
				samples[i]=value/32768f;
			}
			return samples;
		}

		///<summary>The length of that many samples at 16 kHz.</summary>
		public static TimeSpan GetDuration(int sampleCount) {
			return TimeSpan.FromTicks(sampleCount*(TimeSpan.TicksPerSecond/SampleRate));
		}
	}

	///<summary>The checks every input passes before it reaches the engine. Each throws SpeechEngineException with the reason.</summary>
	public static class SpeechInputChecks {
		///<summary>The first four bytes of a whisper.cpp model file: the uint32 0x67676d6c ("ggml") little-endian.</summary>
		private static readonly byte[] _arrayModelMagic={ 0x6c,0x6d,0x67,0x67 };
		private static readonly Regex _regexLanguage=new Regex("^[a-z]{2,3}$",RegexOptions.CultureInvariant);

		///<summary>The model file exists, is no larger than the limit and starts with whisper.cpp's model magic. Returns the full path.</summary>
		public static string CheckModelFile(string modelPath,SpeechLimits speechLimits) {
			if(string.IsNullOrWhiteSpace(modelPath)) {
				throw new SpeechEngineException("No model file was given.");
			}
			string pathFull;
			try {
				pathFull=Path.GetFullPath(modelPath);
			}
			catch(Exception ex) when(ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) {
				throw new SpeechEngineException("The model path is not a valid path.",ex);
			}
			FileInfo fileInfo=new FileInfo(pathFull);
			if(!fileInfo.Exists) {
				throw new SpeechEngineException("The model file is missing: "+pathFull);
			}
			if(fileInfo.Length<_arrayModelMagic.Length) {
				throw new SpeechEngineException("The model file is too small to be a model: "+pathFull);
			}
			if(fileInfo.Length>speechLimits.MaxModelBytes) {
				throw new SpeechEngineException("The model file is larger than "+speechLimits.MaxModelBytes.ToString(System.Globalization.CultureInfo.InvariantCulture)
					+" bytes: "+pathFull);
			}
			byte[] arrayHead=new byte[_arrayModelMagic.Length];
			try {
				using(FileStream fileStream=new FileStream(pathFull,FileMode.Open,FileAccess.Read,FileShare.Read)) {
					int read=0;
					while(read<arrayHead.Length) {
						int count=fileStream.Read(arrayHead,read,arrayHead.Length-read);
						if(count==0) {
							break;
						}
						read+=count;
					}
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				throw new SpeechEngineException("The model file cannot be read: "+pathFull+" ("+ex.Message+")",ex);
			}
			for(int i=0;i<_arrayModelMagic.Length;i++) {
				if(arrayHead[i]!=_arrayModelMagic[i]) {
					throw new SpeechEngineException("The file is not a whisper.cpp model (ggml): "+pathFull);
				}
			}
			return pathFull;
		}

		///<summary>The audio is not empty, not longer than the limit, and every sample is finite.</summary>
		public static void CheckAudio(ReadOnlySpan<float> samples,SpeechLimits speechLimits) {
			if(samples.Length==0) {
				throw new SpeechEngineException("There is no audio to transcribe.");
			}
			if(SpeechAudio.GetDuration(samples.Length)>speechLimits.MaxAudio) {
				throw new SpeechEngineException("The audio is longer than "+(long)speechLimits.MaxAudio.TotalSeconds+" seconds.");
			}
			for(int i=0;i<samples.Length;i++) {
				if(float.IsNaN(samples[i]) || float.IsInfinity(samples[i])) {
					throw new SpeechEngineException("The audio has a sample that is not a number (at "+i+").");
				}
			}
		}

		///<summary>Two or three lower-case letters (an ISO 639 code such as "en").</summary>
		public static string CheckLanguage(string? language) {
			string languageUsed=language??"";
			if(!_regexLanguage.IsMatch(languageUsed)) {
				throw new SpeechEngineException("The language must be two or three lower-case letters (such as en), not \""+TrimForMessage(languageUsed)+"\".");
			}
			return languageUsed;
		}

		///<summary>The prompt without control characters (line breaks and tabs become spaces), runs of spaces made one, trimmed and cut to the limit.
		///</summary>
		public static string CleanPrompt(string? prompt,SpeechLimits speechLimits) {
			if(string.IsNullOrEmpty(prompt)) {
				return "";
			}
			StringBuilder stringBuilder=new StringBuilder(prompt!.Length);
			bool isSpacePending=false;
			foreach(char c in prompt) {
				if(char.IsControl(c) || char.IsWhiteSpace(c)) {
					isSpacePending=stringBuilder.Length>0;
					continue;
				}
				if(char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format) {
					continue;//Zero-width and direction marks.
				}
				if(isSpacePending) {
					stringBuilder.Append(' ');
					isSpacePending=false;
				}
				stringBuilder.Append(c);
			}
			string cleaned=stringBuilder.ToString();
			if(cleaned.Length>speechLimits.MaxPromptChars) {
				cleaned=cleaned.Substring(0,speechLimits.MaxPromptChars).TrimEnd();
				if(cleaned.Length>0 && char.IsHighSurrogate(cleaned[cleaned.Length-1])) {
					cleaned=cleaned.Substring(0,cleaned.Length-1);
				}
			}
			return cleaned;
		}

		///<summary>0 (the engine's default) to the limit.</summary>
		public static int CheckThreads(int threads,SpeechLimits speechLimits) {
			if(threads<0 || threads>speechLimits.MaxThreads) {
				throw new SpeechEngineException("The number of threads must be 0 (the default) to "+speechLimits.MaxThreads+", not "+threads+".");
			}
			return threads;
		}

		///<summary>A value for a message: at most 20 characters, control characters dropped.</summary>
		private static string TrimForMessage(string value) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(char c in value) {
				if(stringBuilder.Length>=20) {
					stringBuilder.Append("...");
					break;
				}
				if(!char.IsControl(c)) {
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString();
		}
	}

	///<summary>The speech layer's log: the program's log folder Speech. Lines name the model file, the device and what failed, never audio or
	///transcript text.</summary>
	public static class SpeechLog {
		public const string SubDirectory="Speech";

		public static void Write(string line) {
			ODException.SwallowAnyException(() => Logger.WriteLine(line,SubDirectory));
		}
	}
}

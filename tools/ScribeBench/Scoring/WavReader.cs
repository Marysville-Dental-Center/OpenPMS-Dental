// Reads a WAV file of 16 kHz 16-bit mono PCM, the only format the benchmark writes and the engine takes (SCRIBE-0). Anything else is refused as a
// whole, with the reason: other formats, a chunk that runs past the end, more than the size limit.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Text;
using OpenPmsDentalBusiness.Speech;

namespace ScribeBench {
	public static class WavReader {
		///<summary>The largest WAV accepted: 30 minutes of 16 kHz 16-bit mono and its header.</summary>
		public const int MaxBytes=30*60*SpeechAudio.SampleRate*2+4096;

		public static float[] ReadSamples(byte[] arrayWav) {
			if(arrayWav.Length>MaxBytes) {
				throw new InvalidDataException("The WAV file is larger than "+MaxBytes+" bytes.");
			}
			if(arrayWav.Length<12 || Ascii(arrayWav,0)!="RIFF" || Ascii(arrayWav,8)!="WAVE") {
				throw new InvalidDataException("Not a RIFF WAVE file.");
			}
			int position=12;
			bool isFormatSeen=false;
			while(position+8<=arrayWav.Length) {
				string id=Ascii(arrayWav,position);
				int size=BitConverter.ToInt32(arrayWav,position+4);
				int start=position+8;
				if(size<0 || size>arrayWav.Length-start) {
					throw new InvalidDataException("The WAV chunk "+id+" runs past the end of the file.");
				}
				if(id=="fmt ") {
					if(size<16) {
						throw new InvalidDataException("The WAV format chunk is too short.");
					}
					int format=BitConverter.ToUInt16(arrayWav,start);
					int channels=BitConverter.ToUInt16(arrayWav,start+2);
					int rate=BitConverter.ToInt32(arrayWav,start+4);
					int bits=BitConverter.ToUInt16(arrayWav,start+14);
					if(format!=1 || channels!=1 || rate!=SpeechAudio.SampleRate || bits!=16) {
						throw new InvalidDataException("The WAV file is not 16 kHz 16-bit mono PCM (format "+format+", "+channels+" channels, "+rate+" Hz, "+bits+" bits).");
					}
					isFormatSeen=true;
				}
				else if(id=="data") {
					if(!isFormatSeen) {
						throw new InvalidDataException("The WAV data chunk comes before its format chunk.");
					}
					return SpeechAudio.FromPcm16(new ReadOnlySpan<byte>(arrayWav,start,size-(size%2)));
				}
				position=start+size+(size%2);
			}
			throw new InvalidDataException("The WAV file has no data chunk.");
		}

		private static string Ascii(byte[] array,int offset) {
			return Encoding.ASCII.GetString(array,offset,4);
		}
	}
}

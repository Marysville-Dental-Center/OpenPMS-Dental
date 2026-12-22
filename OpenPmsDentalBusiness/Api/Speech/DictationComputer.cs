// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 7 and 8): what dictation keeps on this computer for its Windows user: the microphone, the key
// that starts and stops a dictation, and whether the tones play (Setup > Dictation, This Computer). One small file under the user's local application
// data, beside the outbox's folder and not in it (the outbox deletes what is old there). A file that is missing or cannot be read gives the defaults.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Speech {
	public sealed class DictationComputer {
		public const string FileName="Dictation.json";
		private const int _maxFileBytes=16*1024;
		private const int _maxTextLength=300;
		///<summary>Windows' ID of the microphone (DictationMicrophone.DeviceId), "" for Windows' default.</summary>
		public string MicrophoneDeviceId { get; set; }="";
		///<summary>The key that does what Dictate does in a note, a System.Windows.Forms.Keys value without Shift, Ctrl or Alt; 0 for none. A foot pedal
		///is set to send it.</summary>
		public int KeyDictate { get; set; }
		public bool IsTonesOn { get; set; }=true;

		///<summary>%LOCALAPPDATA%\OpenPMS-Dental\Dictation.json.</summary>
		public static string GetDefaultPath() {
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,FileName);
		}

		///<summary>Call it on a background thread. Never throws for the file.</summary>
		public static DictationComputer Read(string path) {
			try {
				if(!File.Exists(path) || new FileInfo(path).Length>_maxFileBytes) {
					return new DictationComputer();
				}
				DictationComputer dictationComputer=JsonSerializer.Deserialize<DictationComputer>(File.ReadAllBytes(path),ApiJson.Options)??new DictationComputer();
				if(dictationComputer.MicrophoneDeviceId==null || dictationComputer.MicrophoneDeviceId.Length>_maxTextLength
					|| dictationComputer.MicrophoneDeviceId.Any(char.IsControl))
				{
					dictationComputer.MicrophoneDeviceId="";
				}
				if(dictationComputer.KeyDictate<0 || dictationComputer.KeyDictate>255) {
					dictationComputer.KeyDictate=0;
				}
				return dictationComputer;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is JsonException) {
				ApiLog.Write("Dictation: this computer's settings could not be read; the defaults are used: "+ex.GetType().Name);
				return new DictationComputer();
			}
		}

		///<summary>Call it on a background thread. Throws IOException or UnauthorizedAccessException.</summary>
		public void Write(string path) {
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			string pathNew=path+".new";
			File.WriteAllBytes(pathNew,JsonSerializer.SerializeToUtf8Bytes(this,ApiJson.Options));
			File.Move(pathNew,path,overwrite:true);
		}
	}
}

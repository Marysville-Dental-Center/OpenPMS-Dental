// SCRIBE-1 (docs/specs/scribe-1-dictation.md, sections 2 and 3; scribing.md, section 10): the practice's dictation folder. It is a shared folder (a UNC
// path), so every computer and the transcription service reach the same one. A recording is copied there under a random name, 32 lower-case
// hexadecimal characters and ".wav", never over another file, and its length is checked. Playback takes nothing from the job on trust: the name's
// form, the path inside the folder, the size, and the SHA-256 the job holds are checked, and any that is wrong refuses the file as a whole. The
// recording is read into memory with FileShare.Delete and closed before it plays, so it is never held open when the job is accepted or thrown away and
// the service deletes it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>A recording read for playback: its bytes, or why it cannot be played, in staff words.</summary>
	public sealed class DictationAudio {
		public byte[] Bytes { get; }
		public string Problem { get; }
		///<summary>Where in the recording Bytes begin.</summary>
		public TimeSpan Start { get; }

		private DictationAudio(byte[] bytes,string problem,TimeSpan start=default) {
			Bytes=bytes;
			Problem=problem;
			Start=start;
		}

		///<summary>From this place of the recording on; as it is when there is no such place.</summary>
		public DictationAudio From(TimeSpan start) {
			byte[]? bytes=Problem!="" || start<=TimeSpan.Zero ? null : PcmWavFile.CutFrom(Bytes,start);
			return bytes==null ? this : new DictationAudio(bytes,"",start);
		}

		public static DictationAudio Of(byte[] bytes) {
			return new DictationAudio(bytes,"");
		}

		public static DictationAudio Refused(string problem) {
			return new DictationAudio(Array.Empty<byte>(),problem);
		}
	}

	///<summary>The dictation folder. Its members reach the share: call them on a background thread. Immutable.</summary>
	public sealed class DictationFolder {
		public const int MaxPathLength=260;
		///<summary>30 minutes of 16 kHz, 16-bit, mono, and room for the file's header.</summary>
		public const long MaxAudioBytes=30L*60*32000+4096;
		public const string Extension=".wav";
		public const string TextNotShared="The dictation folder must be a shared folder every computer can reach, written \\\\server\\share.";
		public const string TextNotAuthor="Only the person who made the recording can play it.";
		public const string TextGone="The recording is no longer in the dictation folder.";
		public const string TextNotReached="The recording could not be reached in the dictation folder.";
		public const string TextNotTheRecording="The file in the dictation folder is not the recording that was sent, so it is not played.";
		public string Path { get; }

		private DictationFolder(string path) {
			Path=path;
		}

		///<summary>The folder of a path as the setting holds it, or null with why it cannot be used. Only its form is checked: nothing is opened.
		///</summary>
		public static DictationFolder? TryParse(string? path,out string problem) {
			string text=(path??"").Trim();
			problem="";
			if(text=="") {
				problem="Enter the dictation folder.";
				return null;
			}
			if(text.Length>MaxPathLength) {
				problem="The dictation folder's path is longer than "+MaxPathLength+" characters.";
				return null;
			}
			if(!text.StartsWith("\\\\",StringComparison.Ordinal)) {
				problem=TextNotShared;
				return null;
			}
			string body=text.Substring(2);
			if(body.EndsWith("\\",StringComparison.Ordinal)) {
				body=body.Substring(0,body.Length-1);
			}
			string[] arrayParts=body.Split('\\');
			//No device paths (\\?\, \\.\), no "..", no web folder (server@SSL), and no character a file name cannot have.
			bool isBad=arrayParts.Length<2 || arrayParts[0].Contains('@')
				|| arrayParts.Any(x => x=="" || x!=x.TrimEnd(' ','.') || x.Any(c => c<' ' || "/:*?\"<>|".IndexOf(c)>=0));
			if(isBad) {
				problem=TextNotShared;
				return null;
			}
			return new DictationFolder("\\\\"+body);
		}

		///<summary>For tests and galleries only: a folder of this computer.</summary>
		public static DictationFolder ForTests(string path) {
			return new DictationFolder(path);
		}

		#region Names
		///<summary>A new name: 128 random bits. Nothing about the patient, the user or the time can be read from it.</summary>
		public static string MakeName() {
			return MakeId()+Extension;
		}

		///<summary>32 lower-case hexadecimal characters from a cryptographic random number.</summary>
		public static string MakeId() {
			byte[] arrayBytes=new byte[16];
			RandomNumberGenerator.Fill(arrayBytes);
			return Convert.ToHexString(arrayBytes).ToLowerInvariant();
		}

		public static bool IsId(string? text) {
			return text!=null && text.Length==32 && text.All(IsLowerHex);
		}

		public static bool IsName(string? name) {
			return name!=null && name.Length==32+Extension.Length && name.EndsWith(Extension,StringComparison.Ordinal) && IsId(name.Substring(0,32));
		}

		public static bool IsSha256(string? text) {
			return text!=null && text.Length==64 && text.All(IsLowerHex);
		}

		private static bool IsLowerHex(char c) {
			return (c>='0' && c<='9') || (c>='a' && c<='f');
		}

		///<summary>The full path of a recording. Throws ArgumentException for a name that is not one, so no other path is ever opened.</summary>
		public string GetFilePath(string name) {
			if(!IsName(name)) {
				throw new ArgumentException("Not a recording's name.",nameof(name));
			}
			return System.IO.Path.Combine(Path,name);
		}
		#endregion Names

		///<summary>Copies a closed recording to the folder as name, a new file, and checks the copy's length. Returns the SHA-256 of what was copied.
		///Throws IOException or UnauthorizedAccessException; what was made of the copy is then deleted when it can be.</summary>
		public string Put(string pathLocal,string name) {
			string path=GetFilePath(name);
			using FileStream fileStreamLocal=new FileStream(pathLocal,FileMode.Open,FileAccess.Read,FileShare.Read);
			using IncrementalHash incrementalHash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			FileStream fileStream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
			bool isDone=false;
			try {
				using(fileStream) {
					byte[] arrayBuffer=new byte[81920];
					int count;
					while((count=fileStreamLocal.Read(arrayBuffer,0,arrayBuffer.Length))>0) {
						incrementalHash.AppendData(arrayBuffer,0,count);
						fileStream.Write(arrayBuffer,0,count);
					}
					fileStream.Flush(flushToDisk:true);
				}
				isDone=new FileInfo(path).Length==fileStreamLocal.Length;
			}
			finally {
				if(!isDone) {
					TryDelete(name);
				}
			}
			if(!isDone) {
				throw new IOException("The copy in the dictation folder is not as long as the recording.");
			}
			return Convert.ToHexString(incrementalHash.GetHashAndReset()).ToLowerInvariant();
		}

		///<summary>Deletes a recording this user copied that no job names. False when it could not be; the file then stays in the folder.</summary>
		public bool TryDelete(string name) {
			try {
				File.Delete(GetFilePath(name));
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("Dictation: a recording no job names could not be deleted from the dictation folder: "+ex.GetType().Name);
				return false;
			}
		}

		///<summary>Whether a file can be made and deleted in the folder from this computer (Setup's test): "" when it can, else why not, in staff words.
		///</summary>
		public string GetTestProblem() {
			string path=GetFilePath(MakeName());
			try {
				using(FileStream fileStream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
					fileStream.WriteByte(0);
				}
				File.Delete(path);
				return "";
			}
			catch(DirectoryNotFoundException) {
				return "The folder "+Path+" was not found.";
			}
			catch(UnauthorizedAccessException) {
				return "You may not write to the folder "+Path+". Staff need permission to make files in it and to delete their own.";
			}
			catch(IOException) {
				return "The folder "+Path+" could not be reached from this computer.";
			}
		}

		#region Playback
		///<summary>Whether this user may play the job's recording, "" or why not: the folder lets only the person who made a file read it.</summary>
		public static string GetPlayRefusal(SpeechJob speechJob,long userNum) {
			if(speechJob.AuthorUserNum!=userNum) {
				return TextNotAuthor;
			}
			if(speechJob.AudioDeleted==true || string.IsNullOrEmpty(speechJob.AudioFileName)) {
				return TextGone;
			}
			return "";
		}

		///<summary>Reads the job's recording for playback, checked. The file is closed when this returns.</summary>
		public DictationAudio ReadForPlayback(SpeechJob speechJob,long userNum) {
			string refusal=GetPlayRefusal(speechJob,userNum);
			if(refusal!="") {
				return DictationAudio.Refused(refusal);
			}
			if(!IsName(speechJob.AudioFileName) || !IsSha256(speechJob.AudioSha256)) {
				return Refuse(speechJob,"name or hash form",TextNotTheRecording);
			}
			string path=GetFilePath(speechJob.AudioFileName!);
			byte[] arrayBytes;
			try {
				if((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory))!=0) {
					return Refuse(speechJob,"not a plain file",TextNotTheRecording);//a link could lead out of the folder
				}
				using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read | FileShare.Delete);
				if(fileStream.Length>MaxAudioBytes) {
					return Refuse(speechJob,"too large",TextNotTheRecording);
				}
				arrayBytes=new byte[(int)fileStream.Length];
				fileStream.ReadExactly(arrayBytes);
			}
			catch(FileNotFoundException) {
				return DictationAudio.Refused(TextGone);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return Refuse(speechJob,ex.GetType().Name,TextNotReached);
			}
			using SHA256 sha256=SHA256.Create();
			if(!string.Equals(Convert.ToHexString(sha256.ComputeHash(arrayBytes)).ToLowerInvariant(),speechJob.AudioSha256,StringComparison.Ordinal)) {
				return Refuse(speechJob,"wrong hash",TextNotTheRecording);
			}
			return DictationAudio.Of(arrayBytes);
		}

		private static DictationAudio Refuse(SpeechJob speechJob,string reason,string text) {
			ApiLog.Write("Speech job "+speechJob.JobNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+": its recording is not played: "+reason);
			return DictationAudio.Refused(text);
		}
		#endregion Playback
	}
}

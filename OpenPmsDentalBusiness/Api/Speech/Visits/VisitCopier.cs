// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3): copies a long recording (90 minutes are about 173 MB) to the dictation folder. The
// SHA-256 is taken of the recording here while it is copied, through one buffer of 1 MB. What is known to be on the folder's disk is told as it grows, so a
// copy a failure cut off goes on from there. The first part of such a copy was written before, by a run whose end nobody saw, so a copy that went on is read
// back whole and compared before it counts: a recorded conversation cannot be said again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>How much of a recording is in the dictation folder. Immutable.</summary>
	public sealed class VisitCopyProgress {
		public long Bytes { get; }
		public long BytesInAll { get; }

		public VisitCopyProgress(long bytes,long bytesInAll) {
			Bytes=bytes;
			BytesInAll=bytesInAll;
		}

		///<summary>0 to 100.</summary>
		public int Percent {
			get {
				return BytesInAll<=0 ? 0 : (int)Math.Max(0,Math.Min(100,Bytes*100/BytesInAll));
			}
		}
	}

	///<summary>One copy. Used on a background thread.</summary>
	public sealed class VisitCopier {
		public const int BufferBytes=1024*1024;
		///<summary>The copy is put on the folder's disk and noted each time this much was written.</summary>
		public const long NoteEveryBytes=16L*1024*1024;
		private readonly DictationFolder _dictationFolder;
		///<summary>So many bytes are on the folder's disk.</summary>
		public Action<long> ActionNoted { get; set; }=x => { };
		///<summary>After every buffer.</summary>
		public Action<VisitCopyProgress> ActionProgress { get; set; }=x => { };

		public VisitCopier(DictationFolder dictationFolder) {
			_dictationFolder=dictationFolder;
		}

		///<summary>Copies the closed recording pathLocal as name, from bytesNoted on (0: a new file). Returns the SHA-256 of the recording. Throws
		///InvalidDataException when the copy to go on with is not the beginning of the recording: delete it and copy anew. Throws IOException,
		///UnauthorizedAccessException or OperationCanceledException; what was copied then stays, to go on with.</summary>
		public string Copy(string pathLocal,string name,long bytesNoted,CancellationToken cancellationToken) {
			using FileStream fileStreamLocal=new FileStream(pathLocal,FileMode.Open,FileAccess.Read,FileShare.Read,bufferSize:0);
			using IncrementalHash incrementalHash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			byte[] arrayBuffer=new byte[BufferBytes];
			long bytesInAll=fileStreamLocal.Length;
			string path=_dictationFolder.GetFilePath(name);
			string sha256;
			using(FileStream fileStream=new FileStream(path,bytesNoted>0 ? FileMode.Open : FileMode.CreateNew,FileAccess.Write,FileShare.None,bufferSize:0)) {
				if(bytesNoted>0) {
					if(fileStream.Length<bytesNoted || bytesNoted>bytesInAll) {
						throw new InvalidDataException("the copy is shorter than was noted");
					}
					fileStream.SetLength(bytesNoted);
					fileStream.Position=bytesNoted;
					Read(fileStreamLocal,bytesNoted,arrayBuffer,cancellationToken,count => incrementalHash.AppendData(arrayBuffer,0,count));
				}
				long bytes=bytesNoted;
				long bytesFlushed=bytesNoted;
				ActionProgress(new VisitCopyProgress(bytes,bytesInAll));
				Read(fileStreamLocal,bytesInAll-bytesNoted,arrayBuffer,cancellationToken,count => {
					incrementalHash.AppendData(arrayBuffer,0,count);
					fileStream.Write(arrayBuffer,0,count);
					bytes+=count;
					if(bytes-bytesFlushed>=NoteEveryBytes) {
						fileStream.Flush(flushToDisk:true);
						bytesFlushed=bytes;
						ActionNoted(bytes);
					}
					ActionProgress(new VisitCopyProgress(bytes,bytesInAll));
				});
				fileStream.Flush(flushToDisk:true);
				sha256=ToText(incrementalHash);
			}
			if(new FileInfo(path).Length!=bytesInAll) {
				throw new IOException("The copy in the dictation folder is not as long as the recording.");
			}
			if(bytesNoted>0) {
				using FileStream fileStreamCopy=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,bufferSize:0);
				Read(fileStreamCopy,bytesInAll,arrayBuffer,cancellationToken,count => incrementalHash.AppendData(arrayBuffer,0,count));
				if(ToText(incrementalHash)!=sha256) {
					throw new InvalidDataException("the copy is not the recording");
				}
			}
			return sha256;
		}

		private static void Read(FileStream fileStream,long bytes,byte[] arrayBuffer,CancellationToken cancellationToken,Action<int> actionRead) {
			while(bytes>0) {
				cancellationToken.ThrowIfCancellationRequested();
				int count=fileStream.Read(arrayBuffer,0,(int)Math.Min(bytes,arrayBuffer.Length));
				if(count==0) {
					throw new IOException("A recording ended before its length.");
				}
				actionRead(count);
				bytes-=count;
			}
		}

		private static string ToText(IncrementalHash incrementalHash) {
			return Convert.ToHexString(incrementalHash.GetHashAndReset()).ToLowerInvariant();
		}
	}
}

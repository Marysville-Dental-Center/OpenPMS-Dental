// SCRIBE-1 (docs/specs/scribe-1-dictation.md, section 3): the one WAV file dictation writes and the transcription service takes: PCM with format
// tag 1 (never WAVE_FORMAT_EXTENSIBLE), 16 kHz, 16-bit, mono, a 44-byte header, and RIFF and data lengths that are the file's. Written as it is
// recorded; a file a crash left open is repaired from its size; a file read back is checked field by field and refused as a whole.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>Writes dictation's WAV file bit by bit; its static methods repair, check and read one. An instance is used by one thread at a time.
	///Until Close, the header says the file is empty: a file whose lengths are not its size was not closed (Repair).</summary>
	public sealed class PcmWavFile:IDisposable {
		public const int SampleRate=16000;
		public const int BytesPerSample=2;
		public const int HeaderBytes=44;
		///<summary>The most sound a file may hold when the caller names no other bound: 30 minutes, the service's own bound for dictation.</summary>
		public const long MaxDataBytesDefault=30L*60*SampleRate*BytesPerSample;
		///<summary>What Write refuses to go beyond (about 4.6 hours): far under the 4 GB the header's 32-bit lengths can say.</summary>
		private const long MaxDataBytesWritten=512L*1024*1024;
		///<summary>Samples reach Windows at least every fifth of a second, so a crash loses no more than that.</summary>
		private const int BufferBytes=SampleRate*BytesPerSample/5;

		private readonly Stream _stream;
		private readonly byte[] _buffer=new byte[BufferBytes];
		private int _bufferUsed;
		private bool _isClosed;

		///<summary>The samples given to Write so far.</summary>
		public long SampleCount { get; private set; }

		///<summary>Creates the file; it must not exist.</summary>
		public static PcmWavFile Create(string path) {
			//No buffer in the stream: this class keeps its own, and a failed write must not be tried again when the stream is disposed.
			FileStream fileStream=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.Read,bufferSize:0);
			try {
				return new PcmWavFile(fileStream);
			}
			catch {
				fileStream.Dispose();
				throw;
			}
		}

		///<summary>Writes to an empty stream that can seek, which this object then owns.</summary>
		public PcmWavFile(Stream stream) {
			_stream=stream;
			_stream.Write(GetHeader(0),0,HeaderBytes);
		}

		///<summary>Adds samples. Throws IOException when they cannot be written (a full disk); the file then keeps what it has, for Repair.</summary>
		public void Write(ReadOnlySpan<short> samples) {
			if(_isClosed) {
				throw new ObjectDisposedException(nameof(PcmWavFile));
			}
			if((SampleCount+samples.Length)*BytesPerSample>MaxDataBytesWritten) {
				throw new IOException("The recording is too long for one file.");
			}
			ReadOnlySpan<byte> bytes=MemoryMarshal.AsBytes(samples);//Windows is little-endian, as the file is
			while(bytes.Length>0) {
				int count=Math.Min(bytes.Length,_buffer.Length-_bufferUsed);
				bytes.Slice(0,count).CopyTo(_buffer.AsSpan(_bufferUsed));
				_bufferUsed+=count;
				bytes=bytes.Slice(count);
				if(_bufferUsed==_buffer.Length) {
					FlushBuffer();
				}
			}
			SampleCount+=samples.Length;
		}

		///<summary>Writes the rest and the exact lengths, puts the file on the disk and closes it.</summary>
		public void Close() {
			if(_isClosed) {
				return;
			}
			_isClosed=true;
			try {
				FlushBuffer();
				_stream.Position=0;
				_stream.Write(GetHeader(SampleCount*BytesPerSample),0,HeaderBytes);
				if(_stream is FileStream fileStream) {
					fileStream.Flush(flushToDisk:true);
				}
				else {
					_stream.Flush();
				}
			}
			finally {
				_stream.Dispose();
			}
		}

		///<summary>Lets the file go. Without Close it stays as a crash would leave it.</summary>
		public void Dispose() {
			if(!_isClosed) {
				_isClosed=true;
				_stream.Dispose();
			}
		}

		private void FlushBuffer() {
			if(_bufferUsed==0) {
				return;
			}
			_stream.Write(_buffer,0,_bufferUsed);
			_bufferUsed=0;
		}

		///<summary>The 44 bytes before dataBytes bytes of sound.</summary>
		public static byte[] GetHeader(long dataBytes) {
			byte[] header=new byte[HeaderBytes];
			Span<byte> span=header;
			Encoding.ASCII.GetBytes("RIFF",span);
			BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(4),checked((uint)(HeaderBytes-8+dataBytes)));
			Encoding.ASCII.GetBytes("WAVE",span.Slice(8));
			Encoding.ASCII.GetBytes("fmt ",span.Slice(12));
			BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(16),16);//the PCM format chunk's length
			BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(20),1);//WAVE_FORMAT_PCM
			BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(22),1);//channels
			BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(24),SampleRate);
			BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(28),SampleRate*BytesPerSample);//bytes a second
			BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(32),BytesPerSample);//bytes a frame
			BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(34),BytesPerSample*8);//bits a sample
			Encoding.ASCII.GetBytes("data",span.Slice(36));
			BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(40),checked((uint)dataBytes));
			return header;
		}

		///<summary>Makes a file this class wrote and a crash left open whole again: the lengths from the file's size, a last half sample cut off. A
		///whole file is left as it is. The length of its sound, or null with the problem and the file untouched: it is shorter than a header or its
		///header is not this class's. Throws IOException or UnauthorizedAccessException when the file cannot be opened or written.</summary>
		public static TimeSpan? Repair(string path,out string problem) {
			using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
			byte[]? header=ReadHeader(fileStream,out problem);
			if(header==null) {
				return null;
			}
			byte[] headerExpected=GetHeader(0);
			for(int i=0;i<HeaderBytes;i++) {
				bool isLength=(i>=4 && i<8) || i>=40;
				if(!isLength && header[i]!=headerExpected[i]) {
					problem="The file is not a dictation recording.";
					return null;
				}
			}
			long dataBytes=(fileStream.Length-HeaderBytes)/BytesPerSample*BytesPerSample;
			if(dataBytes>MaxDataBytesWritten) {
				problem="The file is too long for a dictation recording.";
				return null;
			}
			byte[] headerRight=GetHeader(dataBytes);
			if(fileStream.Length!=HeaderBytes+dataBytes || !header.AsSpan().SequenceEqual(headerRight)) {
				fileStream.SetLength(HeaderBytes+dataBytes);
				fileStream.Position=0;
				fileStream.Write(headerRight,0,HeaderBytes);
				fileStream.Flush(flushToDisk:true);
			}
			return GetLength(dataBytes);
		}

		///<summary>Checks a file as the transcription service does: every field of the header, lengths that are the file's, and no more sound than the
		///bound. The length of its sound, or null with the problem (for a log: it holds nothing of the file).</summary>
		public static TimeSpan? Check(Stream stream,out string problem,long maxDataBytes=MaxDataBytesDefault) {
			byte[]? header=ReadHeader(stream,out problem);
			if(header==null) {
				return null;
			}
			problem=GetProblem(header,stream.Length,maxDataBytes);
			if(problem!="") {
				return null;
			}
			return GetLength(stream.Length-HeaderBytes);
		}

		///<summary>The samples of a file that passes Check, or null with the problem.</summary>
		public static short[]? ReadSamples(string path,out string problem,long maxDataBytes=MaxDataBytesDefault) {
			using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
			return ReadSamples(fileStream,out problem,maxDataBytes);
		}

		///<summary>The samples of a stream that passes Check, or null with the problem.</summary>
		public static short[]? ReadSamples(Stream stream,out string problem,long maxDataBytes=MaxDataBytesDefault) {
			if(Check(stream,out problem,maxDataBytes)==null) {
				return null;
			}
			short[] samples=new short[(stream.Length-HeaderBytes)/BytesPerSample];
			Span<byte> bytes=MemoryMarshal.AsBytes(samples.AsSpan());
			while(bytes.Length>0) {
				int count=stream.Read(bytes);
				if(count==0) {
					problem="The file ended before its data did.";
					return null;
				}
				bytes=bytes.Slice(count);
			}
			return samples;
		}

		///<summary>The sound from start on, as a file of its own; null for a file that does not pass Check, or that ends before it.</summary>
		public static byte[]? CutFrom(byte[] arrayFile,TimeSpan start) {
			using MemoryStream memoryStream=new MemoryStream(arrayFile,writable:false);
			TimeSpan? length=Check(memoryStream,out _);
			if(length==null || start<TimeSpan.Zero || start>=length) {
				return null;
			}
			int skipped=(int)(start.Ticks/(TimeSpan.TicksPerSecond/SampleRate))*BytesPerSample;
			byte[] arrayCut=new byte[arrayFile.Length-skipped];
			GetHeader(arrayCut.Length-HeaderBytes).CopyTo(arrayCut,0);
			Buffer.BlockCopy(arrayFile,HeaderBytes+skipped,arrayCut,HeaderBytes,arrayCut.Length-HeaderBytes);
			return arrayCut;
		}

		public static TimeSpan GetLength(long dataBytes) {
			return TimeSpan.FromTicks(dataBytes/BytesPerSample*(TimeSpan.TicksPerSecond/SampleRate));//625 ticks a sample, exactly
		}

		private static byte[]? ReadHeader(Stream stream,out string problem) {
			problem="";
			if(stream.Length<HeaderBytes) {
				problem="The file is shorter than a WAV header.";
				return null;
			}
			stream.Position=0;
			byte[] header=new byte[HeaderBytes];
			int used=0;
			while(used<HeaderBytes) {
				int count=stream.Read(header,used,HeaderBytes-used);
				if(count==0) {
					problem="The file is shorter than a WAV header.";
					return null;
				}
				used+=count;
			}
			return header;
		}

		private static string GetProblem(byte[] header,long fileBytes,long maxDataBytes) {
			ReadOnlySpan<byte> span=header;
			byte[] headerExpected=GetHeader(0);
			if(!span.Slice(0,4).SequenceEqual(headerExpected.AsSpan(0,4)) || !span.Slice(8,4).SequenceEqual(headerExpected.AsSpan(8,4))) {
				return "The file is not a WAV file.";
			}
			if(BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(4))!=fileBytes-8) {
				return "The file's RIFF length is not its size.";
			}
			if(!span.Slice(12,8).SequenceEqual(headerExpected.AsSpan(12,8))) {
				return "The file does not start with a 16-byte format chunk.";
			}
			if(!span.Slice(20,2).SequenceEqual(headerExpected.AsSpan(20,2))) {
				return "The file's format tag is not 1 (PCM).";
			}
			if(!span.Slice(22,14).SequenceEqual(headerExpected.AsSpan(22,14))) {
				return "The file's sound is not 16 kHz, 16-bit, mono.";
			}
			if(!span.Slice(36,4).SequenceEqual(headerExpected.AsSpan(36,4))) {
				return "The file's data does not follow its format.";
			}
			long dataBytes=BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(40));
			if(dataBytes!=fileBytes-HeaderBytes) {
				return "The file's data length is not its size.";
			}
			if(dataBytes%BytesPerSample!=0) {
				return "The file ends in the middle of a sample.";
			}
			if(dataBytes>maxDataBytes) {
				return "The file holds more sound than allowed.";
			}
			return "";
		}
	}
}

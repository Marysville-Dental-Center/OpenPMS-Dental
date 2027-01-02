// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, section 6.4): the program's own note of a send it asked the OpenPMS API about, kept on this computer from before the question until
// the API has the result, so that a program or a computer that stops in between never makes a claim go twice, nor wait unsent unseen. One small file for each send, a line for each step, written to
// the disk before the step is taken: IDs, times, and the batch's own files (path, size and hash); no name, no text of a claim, no words of a connection. The acknowledgment that came back with a
// batch is kept until the API has it, protected by Windows for the Windows user, for some senders' acknowledgments quote what they refuse. So is the answer of a Canadian carrier (CdaExchange).
//   Asking       the request and its key. No number yet, so nothing can have gone.
//   Begun        the API gave the send its numbers. Nothing has gone.
//   FileNamed    a file of the batch is about to be written, for a connection that uploads it itself. It alone sends nothing, for nobody else uploads it: ClaimConnect's folder is the
//                computer's own, the others upload the one file by its name, and WebMD's folder, of which every file goes, is held until its program ended (ClaimExportFolder.Hold). An older
//                version of Open PMS on another computer does not know that it is held: a file of WebMD's that is gone after a stop may have gone with that one's (LegacyBatchFiles.MayBeTaken).
//   HandingOver  from here on nobody knows: the batch is uploaded, or its file is written where the vendor's program takes it.
//   Known        what became of it. Only the API has to hear it yet.
//   AckAwaited   the API has the result; only the acknowledgment of the OpenPMS API's own clearinghouse could not be read yet.
//   ToShow       the API did not take it, or has it otherwise, or a file of it is still there that may go, and nobody was there: a person has to read it first (LegacySendRecovery.ShowLeft).
//   Done         the API has it; the file is about to go.
// The file is held open while the send runs: another program on this computer cannot take it, and one that ended lets go of it. It is in the Windows user's own profile (as DictationOutbox's), for
// LegacySendRecovery acts on it: files are removed and sends are finished by what it says.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	public enum LegacySendStep { Asking,Begun,FileNamed,HandingOver,Known,AckAwaited,ToShow,Done }

	///<summary>What is at the path of a batch's file.</summary>
	public enum LegacyFileFound {
		///<summary>Nothing.</summary>
		None,
		///<summary>The batch's file, whole or cut short by a stop while it was written.</summary>
		Own,
		///<summary>Another batch's: the names begin again after 999, and some formats have one name for every batch, or for every send of a claim.</summary>
		Other,
		///<summary>Somebody has it open, or it is too short to tell whose it was.</summary>
		NotKnown,
	}

	///<summary>A file of a batch as it is about to be written: where, and what tells it from another batch's of the same name. Immutable.</summary>
	public sealed class LegacySendFile {
		private const int HEAD_BYTES=512;
		public string Path { get; }
		public long Size { get; }
		public string Sha256 { get; }
		///<summary>Of its first 512 bytes, which name the sender, the time and the batch: a file that was cut short is known by them. "" for a shorter file.</summary>
		public string Sha256Head { get; }
		///<summary>When it was about to be written. Null: it is being written now.</summary>
		public DateTimeOffset? DateTimeNoted { get; }
		///<summary>How long after that the API awaited the result: before, no person could settle a claim of the send, and nobody could send it again.</summary>
		public TimeSpan TimeSpanAlone { get; }

		public LegacySendFile(string path,long size,string sha256,string sha256Head,DateTimeOffset? dateTimeNoted=null,TimeSpan timeSpanAlone=default) {
			Path=path;
			Size=size;
			Sha256=sha256;
			Sha256Head=sha256Head;
			DateTimeNoted=dateTimeNoted;
			TimeSpanAlone=timeSpanAlone;
		}

		public static LegacySendFile Of(string path,byte[] arrayBytes) {
			return new LegacySendFile(path,arrayBytes.Length,GetHash(arrayBytes,arrayBytes.Length),arrayBytes.Length<HEAD_BYTES ? "" : GetHash(arrayBytes,HEAD_BYTES));
		}

		private static string GetHash(byte[] arrayBytes,int length) {
			return Convert.ToHexString(SHA256.HashData(arrayBytes.AsSpan(0,length)));
		}

		public bool IsContent(byte[] arrayBytes) {
			return arrayBytes.Length==Size && GetHash(arrayBytes,arrayBytes.Length)==Sha256;
		}

		public LegacyFileFound Find() {
			return FindAt(Path);
		}

		///<summary>How far the clock of the computer that has the folder may be from this one's.</summary>
		public static readonly TimeSpan TimeSpanClocks=TimeSpan.FromMinutes(10);

		///<summary>Find after a stop: a file written at another time than this one's note may be another send's, whatever is in it: NotKnown. A Dutch claim that is sent again has the same name and the
		///same content. isSettled: a claim of the send is settled, so it may have been sent again; then the time tells the two apart only when the API awaited the result for longer after the note than the
		///clocks may differ.</summary>
		public LegacyFileFound FindAfterStop(bool isSettled) {
			LegacyFileFound legacyFileFound=Find();
			if(legacyFileFound!=LegacyFileFound.Own || DateTimeNoted==null) {
				return legacyFileFound;
			}
			if(isSettled && TimeSpanAlone<=TimeSpanClocks) {
				return LegacyFileFound.NotKnown;
			}
			try {
				return (new DateTimeOffset(File.GetLastWriteTimeUtc(Path))-DateTimeNoted.Value).Duration()<=TimeSpanClocks ? LegacyFileFound.Own : LegacyFileFound.NotKnown;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return LegacyFileFound.NotKnown;
			}
		}

		public LegacyFileFound FindAt(string path) {
			try {
				using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
				if(fileStream.Length>Size) {
					return LegacyFileFound.Other;
				}
				byte[] arrayBytes=new byte[fileStream.Length];
				fileStream.ReadExactly(arrayBytes);
				if(IsContent(arrayBytes) || Array.TrueForAll(arrayBytes,x => x==0)) {//empty, or as large as it was to be but never filled: the power failed
					return LegacyFileFound.Own;
				}
				if(arrayBytes.Length==Size) {
					return LegacyFileFound.Other;
				}
				return arrayBytes.Length<HEAD_BYTES ? LegacyFileFound.NotKnown : GetHash(arrayBytes,HEAD_BYTES)==Sha256Head ? LegacyFileFound.Own : LegacyFileFound.Other;
			}
			catch(FileNotFoundException) {
				return LegacyFileFound.None;
			}
			catch(DirectoryNotFoundException) {//a drive that is gone looks like this: the file may be there all the same, and may go
				return LegacyFileFound.NotKnown;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return Directory.Exists(path) ? LegacyFileFound.None : LegacyFileFound.NotKnown;
			}
		}
	}

	///<summary>One line of a note: the step about to be taken, and what is new with it.</summary>
	public sealed class LegacySendLine {
		public string Step { get; set; }="";
		public DateTimeOffset At { get; set; }
		public string? Api { get; set; }
		public long? UserNum { get; set; }
		public string? ComputerName { get; set; }
		public string? IdempotencyKey { get; set; }
		public BeginLegacyClaimSendRequest? Request { get; set; }
		public long? LegacySendNum { get; set; }
		///<summary>Of a message to Canada's networks that is no claim's send (CanadianRequester), in place of LegacySendNum.</summary>
		public long? LegacyRequestNum { get; set; }
		public int? BatchNumber { get; set; }
		///<summary>Of the step Begun: how long the API awaits the result, by its own two times.</summary>
		public long? SecondsAwaited { get; set; }
		public string? CommBridge { get; set; }
		public string? Path { get; set; }
		public long? Size { get; set; }
		public string? Sha256 { get; set; }
		public string? Sha256Head { get; set; }
		public string? Result { get; set; }
		public string? HandedOver { get; set; }
		///<summary>Of a result the program found out after a stop: its own words. A connection's are not kept.</summary>
		public string? Reason { get; set; }
		///<summary>The claims of which nobody knows, when Result is only the others'.</summary>
		public List<long>? ClaimNumsNotKnown { get; set; }
		///<summary>Protected by Windows for the Windows user (LegacySendJournal.Protect).</summary>
		public string? Acknowledgment { get; set; }
		///<summary>What the acknowledgment says of the batch (LegacyFinish.GetAckCode), kept beside it: it may be lost.</summary>
		public string? AckCode { get; set; }
		///<summary>Of a message to Canada's networks (CdaExchange), with the step HandingOver: its sequence number (field A02) and its type (A04), by which its answer is known.</summary>
		public int? SequenceNumber { get; set; }
		public string? MessageType { get; set; }
		///<summary>Its text, which the OpenPMS API keeps with the answer: after a stop nobody else has it. Protected as Acknowledgment is.</summary>
		public string? Message { get; set; }
		///<summary>What came back for it, as the service wrote it: a payment perhaps, which is nowhere else any more. Protected as Acknowledgment is.</summary>
		public string? Answer { get; set; }
		///<summary>The files of the send that are still there and may go.</summary>
		public List<string>? PathsLeft { get; set; }
		///<summary>Of the step ToShow: LegacyFinishOutcome, and whether the send is settled as sent all the same.</summary>
		public string? Outcome { get; set; }
		public bool? IsSettledAsSent { get; set; }
	}

	///<summary>What the lines of a note come to.</summary>
	public sealed class LegacySendEntry {
		public LegacySendStep Step { get; private set; }
		public DateTimeOffset DateTimeCreated { get; private set; }
		///<summary>The API it is for: a computer that works with another practice's database never tells it there.</summary>
		public string Api { get; private set; }="";
		public long UserNum { get; private set; }
		public string ComputerName { get; private set; }="";
		///<summary>When the newest question was asked, with its key and what it asked.</summary>
		public DateTimeOffset DateTimeAsked { get; private set; }
		public string IdempotencyKey { get; private set; }="";
		public BeginLegacyClaimSendRequest Request { get; private set; }=new BeginLegacyClaimSendRequest();
		public long LegacySendNum { get; private set; }
		public long LegacyRequestNum { get; private set; }
		public int BatchNumber { get; private set; }
		public TimeSpan TimeSpanAwaited { get; private set; }
		///<summary>When the hand-over was about to begin; when the send was asked, for one that did not come so far.</summary>
		public DateTimeOffset DateTimeHandingOver { get; private set; }
		public EclaimsCommBridge CommBridge { get; private set; }
		public List<LegacySendFile> ListFiles { get; }=new List<LegacySendFile>();
		///<summary>Of the step Known: the specification's names.</summary>
		public string Result { get; private set; }="";
		public string HandedOver { get; private set; }="";
		public string? Reason { get; private set; }
		public List<long> ListClaimNumsNotKnown { get; private set; }=new List<long>();
		public string? Acknowledgment { get; private set; }
		public string AckCode { get; private set; }="";
		public int SequenceNumber { get; private set; }
		public string MessageType { get; private set; }="";
		public string? Message { get; private set; }
		public string? Answer { get; private set; }
		public List<string> ListPathsLeft { get; private set; }=new List<string>();
		public string Outcome { get; private set; }="";
		public bool IsSettledAsSent { get; private set; }

		internal void Add(LegacySendLine legacySendLine,LegacySendStep legacySendStep) {
			if(DateTimeCreated==default) {
				DateTimeCreated=legacySendLine.At;
			}
			Step=legacySendStep;
			Api=legacySendLine.Api??Api;
			UserNum=legacySendLine.UserNum??UserNum;
			ComputerName=legacySendLine.ComputerName??ComputerName;
			if(legacySendStep==LegacySendStep.Asking) {
				DateTimeAsked=legacySendLine.At;
				DateTimeHandingOver=legacySendLine.At;
				IdempotencyKey=legacySendLine.IdempotencyKey??"";
				Request=legacySendLine.Request??new BeginLegacyClaimSendRequest();
			}
			LegacySendNum=legacySendLine.LegacySendNum??LegacySendNum;
			LegacyRequestNum=legacySendLine.LegacyRequestNum??LegacyRequestNum;
			Request=legacySendLine.Request??Request;
			if(legacySendStep==LegacySendStep.HandingOver) {
				DateTimeHandingOver=legacySendLine.At;
			}
			BatchNumber=legacySendLine.BatchNumber??BatchNumber;
			TimeSpanAwaited=legacySendLine.SecondsAwaited==null ? TimeSpanAwaited : TimeSpan.FromSeconds(legacySendLine.SecondsAwaited.Value);
			AckCode=legacySendLine.AckCode??AckCode;
			SequenceNumber=legacySendLine.SequenceNumber??SequenceNumber;
			MessageType=legacySendLine.MessageType??MessageType;
			Message=legacySendLine.Message==null ? Message : LegacySendJournal.Unprotect(legacySendLine.Message);
			Answer=legacySendLine.Answer==null ? Answer : LegacySendJournal.Unprotect(legacySendLine.Answer);
			ListPathsLeft=legacySendLine.PathsLeft??ListPathsLeft;
			if(Enum.TryParse(legacySendLine.CommBridge,out EclaimsCommBridge eclaimsCommBridge)) {
				CommBridge=eclaimsCommBridge;
			}
			if(!string.IsNullOrEmpty(legacySendLine.Path)) {
				ListFiles.Add(new LegacySendFile(legacySendLine.Path!,legacySendLine.Size??-1,legacySendLine.Sha256??"",legacySendLine.Sha256Head??"",legacySendLine.At,
					DateTimeAsked+TimeSpanAwaited-legacySendLine.At));
			}
			Result=legacySendLine.Result??Result;
			HandedOver=legacySendLine.HandedOver??HandedOver;
			Reason=legacySendLine.Reason??Reason;
			ListClaimNumsNotKnown=legacySendLine.ClaimNumsNotKnown??ListClaimNumsNotKnown;
			Acknowledgment=legacySendLine.Acknowledgment==null ? Acknowledgment : LegacySendJournal.Unprotect(legacySendLine.Acknowledgment);
			Outcome=legacySendLine.Outcome??Outcome;
			IsSettledAsSent=legacySendLine.IsSettledAsSent??IsSettledAsSent;
		}
	}

	///<summary>The note of one send, held by this program. Dispose to let go of it and leave it for LegacySendRecovery; Delete when the API has the result.</summary>
	public sealed class LegacySendNote:IDisposable {
		private readonly LegacySendJournal _legacySendJournal;
		private readonly string _path;
		private FileStream? _fileStream;
		///<summary>A step could not be written, and the note could not be removed either: what it says may be too little.</summary>
		private bool _isStale;
		///<summary>A later step could not be written. What the note says, that the claims were being handed over, still holds, so it stays until Delete.</summary>
		private bool _isKept;
		public LegacySendEntry Entry { get; }
		///<summary>Whether what was added is there after a stop.</summary>
		public bool IsOnDisk => _fileStream!=null;

		///<summary>fileStream: null when no note could be made. The send goes on without one: after a stop only the API's own clock tells then, and it says that nobody knows.</summary>
		internal LegacySendNote(LegacySendJournal legacySendJournal,string path,FileStream? fileStream,LegacySendEntry legacySendEntry) {
			_legacySendJournal=legacySendJournal;
			_path=path;
			_fileStream=fileStream;
			Entry=legacySendEntry;
		}

		///<summary>Notes the step before it is taken; it is on the disk when this returns true, or there is no note at all, which is as safe. False: the note is there without this step. It
		///would say after a stop that nothing had gone, so the step must not be taken. A note that says that the claims were being handed over is never removed for want of space: nothing else on this
		///computer knows of them then.</summary>
		public bool Add(LegacySendStep legacySendStep,Action<LegacySendLine>? actionFill=null) {
			LegacySendLine legacySendLine=_legacySendJournal.MakeLine(legacySendStep);
			actionFill?.Invoke(legacySendLine);
			if(_isKept) {
				Entry.Add(legacySendLine,legacySendStep);
				return true;
			}
			if(_fileStream==null) {
				if(_isStale && !_legacySendJournal.TryDelete(_path)) {
					return false;
				}
				_isStale=false;
				Entry.Add(legacySendLine,legacySendStep);
				return true;
			}
			try {
				_legacySendJournal.ActionWriting?.Invoke(legacySendStep);
				byte[] arrayBytes=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(legacySendLine,ApiJson.Options)+"\n");
				_fileStream.Write(arrayBytes,0,arrayBytes.Length);
				_fileStream.Flush(flushToDisk:true);
				Entry.Add(legacySendLine,legacySendStep);
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_legacySendJournal.Log("the note of a send could not be written: "+ex.GetType().Name);
				Dispose();
				if(Entry.Step==LegacySendStep.HandingOver || Entry.Step==LegacySendStep.Known || Entry.Step==LegacySendStep.AckAwaited || Entry.Step==LegacySendStep.ToShow) {
					_isKept=true;//half a line at its end is not read
					Entry.Add(legacySendLine,legacySendStep);
					return true;
				}
				if(!_legacySendJournal.TryDelete(_path)) {
					_isStale=true;
					return false;
				}
				Entry.Add(legacySendLine,legacySendStep);
				return true;
			}
		}

		///<summary>The API has the result, or the send never was one.</summary>
		public void Delete() {
			if(_fileStream==null) {
				if(_isStale || _isKept) {
					_legacySendJournal.TryDelete(_path);
				}
				return;
			}
			Add(LegacySendStep.Done);//between the two lines below another program could take it
			Dispose();
			_legacySendJournal.TryDelete(_path);
		}

		public void Dispose() {
			try {
				_fileStream?.Dispose();
			}
			catch(IOException ex) {//what could not be written before cannot be now
				_legacySendJournal.Log("the note of a send could not be closed: "+ex.GetType().Name);
			}
			_fileStream=null;
		}
	}

	///<summary>The notes of the sends of one Windows user on this computer.</summary>
	public sealed class LegacySendJournal {
		private const string EXTENSION=".send";
		private const int FILE_BYTES_MAX=1024*1024;
		private readonly string _folder;
		private readonly string _api;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		///<summary>Tests only: before each line, for a disk that is full.</summary>
		internal Action<LegacySendStep>? ActionWriting;

		///<summary>folder: GetDefaultFolder in the program. api: the API's address on this computer (ApiConnection.GetAddressText).</summary>
		public LegacySendJournal(string folder,string api,TimeProvider timeProvider,Action<string>? actionLog=null) {
			_folder=folder;
			_api=api;
			_timeProvider=timeProvider;
			_actionLog=actionLog??ApiLog.Write;
		}

		///<summary>%LOCALAPPDATA%\OpenPMS-Dental\ClaimSends: in the Windows user's own profile, where no other user's account may write.</summary>
		public static string GetDefaultFolder() {
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,"ClaimSends");
		}

		public static LegacySendJournal ForThisComputer() {
			return new LegacySendJournal(GetDefaultFolder(),ApiConnection.GetAddressText(),TimeProvider.System);
		}

		internal void Log(string line) {
			_actionLog("LEGACY-SEND: "+line);
		}

		private static readonly byte[] _arrayEntropy=Encoding.ASCII.GetBytes("Open PMS - Dental claim sends, v1");
		private const int ACKNOWLEDGMENT_CHARS_MAX=256*1024;

		///<summary>For the note only: readable by this Windows user alone. Null when there is none, it is too large, or Windows cannot: then the acknowledgment is lost if the API is away
		///(the file of a Canadian answer stays then, CdaExchange).</summary>
		internal static string? Protect(string? text) {
			if(string.IsNullOrEmpty(text) || text.Length>ACKNOWLEDGMENT_CHARS_MAX) {
				return null;
			}
			try {
				return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(text),_arrayEntropy,DataProtectionScope.CurrentUser));
			}
			catch(CryptographicException ex) {
				ApiLog.Write("LEGACY-SEND: an acknowledgment could not be kept: "+ex.GetType().Name);
				return null;
			}
		}

		internal static string? Unprotect(string text) {
			try {
				return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(text),_arrayEntropy,DataProtectionScope.CurrentUser));
			}
			catch(Exception ex) when(ex is CryptographicException || ex is FormatException) {
				ApiLog.Write("LEGACY-SEND: a kept acknowledgment could not be read: "+ex.GetType().Name);
				return null;
			}
		}

		internal LegacySendLine MakeLine(LegacySendStep legacySendStep) {
			return new LegacySendLine { Step=legacySendStep.ToString(),At=_timeProvider.GetUtcNow() };
		}

		///<summary>The note of a new send, still without a line.</summary>
		public LegacySendNote Open() {
			string path=Path.Combine(_folder,Guid.NewGuid().ToString("N")+EXTENSION);
			FileStream? fileStream=null;
			try {
				Directory.CreateDirectory(_folder);
				fileStream=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,4096,FileOptions.WriteThrough);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Log("no note of a send could be made: "+ex.GetType().Name);
			}
			return new LegacySendNote(this,path,fileStream,new LegacySendEntry());
		}

		///<summary>The first line of a send: whose it is, and the question.</summary>
		public bool AddAsking(LegacySendNote legacySendNote,long userNum,string computerName,BeginLegacyClaimSendRequest beginLegacyClaimSendRequest,string idempotencyKey) {
			return legacySendNote.Add(LegacySendStep.Asking,x => {
				x.Api=_api;
				x.UserNum=userNum;
				x.ComputerName=computerName;
				x.Request=beginLegacyClaimSendRequest;
				x.IdempotencyKey=idempotencyKey;
			});
		}

		///<summary>The first line of a message to Canada's networks that is no claim's send: the API has begun it (CanadianRequester).</summary>
		public bool AddRequest(LegacySendNote legacySendNote,long userNum,string computerName,Clearinghouse clearinghouse,LegacyRequest legacyRequest) {
			return legacySendNote.Add(LegacySendStep.Begun,x => {
				x.Api=_api;
				x.UserNum=userNum;
				x.ComputerName=computerName;
				x.LegacyRequestNum=legacyRequest.LegacyRequestNum;
				x.Request=new BeginLegacyClaimSendRequest { ClearinghouseNum=clearinghouse.HqClearinghouseNum };
				x.CommBridge=clearinghouse.CommBridge.ToString();
			}) && legacySendNote.IsOnDisk;
		}

		///<summary>Whether any note is there, running or left. Never throws.</summary>
		public bool IsAny() {
			try {
				return Directory.Exists(_folder) && Directory.EnumerateFiles(_folder,"*"+EXTENSION).Any();
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Log("the notes of sends could not be listed: "+ex.GetType().Name);
				return false;
			}
		}

		///<summary>The notes that a program that ended left for this API, the oldest first, each held until it is disposed. One of a send that runs now cannot be opened and is left alone, as is
		///one that cannot be read: the API ends its send by itself. Those that wait for a person are TakeToShow's.</summary>
		public List<LegacySendNote> TakeLeft() {
			return Take(x => x.Step!=LegacySendStep.ToShow);
		}

		public List<LegacySendNote> TakeToShow() {
			return Take(x => x.Step==LegacySendStep.ToShow);
		}

		///<summary>The notes nobody comes for: another API's (its practice's database is not this one, so nothing of them can be told or shown here) and those that cannot be read, once they are
		///older than dateTimeOldest. Their API said long ago that nobody knows. A result the API has not heard, or that nobody has read, stays.</summary>
		public void RemoveOld(DateTimeOffset dateTimeOldest) {
			if(!IsAny()) {
				return;
			}
			foreach(string path in Directory.EnumerateFiles(_folder,"*"+EXTENSION).ToList()) {
				try {
					using(FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {
						LegacySendEntry? legacySendEntry=null;
						try {
							legacySendEntry=Read(fileStream);
						}
						catch(JsonException) {
							if(File.GetLastWriteTimeUtc(path)>=dateTimeOldest.UtcDateTime || IsResultIn(fileStream)) {
								continue;
							}
						}
						if(legacySendEntry!=null) {
							if(legacySendEntry.Api==_api || legacySendEntry.DateTimeCreated>=dateTimeOldest || legacySendEntry.Step==LegacySendStep.Known || legacySendEntry.Step==LegacySendStep.ToShow
								|| LegacyBatchFiles.FindLeft(legacySendEntry.CommBridge,legacySendEntry.ListFiles).Count>0)//nobody may forget a file that may still go
							{
								continue;
							}
						}
					}
					Log("an old note of a send goes, of another API or not readable: "+Path.GetFileName(path));
					TryDelete(path);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					continue;//in use
				}
			}
		}

		///<summary>Whether a note that cannot be read says all the same that a result is in it.</summary>
		private static bool IsResultIn(FileStream fileStream) {
			fileStream.Seek(0,SeekOrigin.Begin);
			byte[] arrayBytes=new byte[Math.Min(fileStream.Length,FILE_BYTES_MAX)];
			int count=fileStream.ReadAtLeast(arrayBytes,arrayBytes.Length,throwOnEndOfStream:false);
			string text=Encoding.UTF8.GetString(arrayBytes,0,count);
			return new[] { LegacySendStep.Known,LegacySendStep.ToShow }.Any(x => text.Contains("\"Step\":\""+x+"\"",StringComparison.Ordinal));
		}

		private List<LegacySendNote> Take(Func<LegacySendEntry,bool> funcIsWanted) {
			List<LegacySendNote> listLegacySendNotes=new List<LegacySendNote>();
			if(!IsAny()) {
				return listLegacySendNotes;
			}
			foreach(string path in Directory.EnumerateFiles(_folder,"*"+EXTENSION).ToList()) {
				FileStream? fileStream=null;
				try {
					fileStream=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None,4096,FileOptions.WriteThrough);
					LegacySendEntry? legacySendEntry=Read(fileStream);
					if(legacySendEntry==null || legacySendEntry.Step==LegacySendStep.Done) {//nothing was asked yet, or the API has it
						fileStream.Dispose();
						TryDelete(path);
						continue;
					}
					if(legacySendEntry.Api!=_api || !funcIsWanted(legacySendEntry)) {
						fileStream.Dispose();
						continue;
					}
					listLegacySendNotes.Add(new LegacySendNote(this,path,fileStream,legacySendEntry));
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					fileStream?.Dispose();//in use: its send runs
				}
				catch(JsonException) {
					fileStream?.Dispose();
					Log("a note of a send cannot be read and is left alone: "+Path.GetFileName(path));
				}
			}
			return listLegacySendNotes.OrderBy(x => x.Entry.DateTimeCreated).ToList();
		}

		///<summary>The lines that are whole. One that was cut short by a stop was about a step that was not taken. What comes after the last whole line is taken off, for the next line. Null for
		///none. Throws JsonException for a whole line that is none of this program's.</summary>
		private static LegacySendEntry? Read(FileStream fileStream) {
			if(fileStream.Length>FILE_BYTES_MAX) {
				throw new JsonException("too large");
			}
			byte[] arrayBytes=new byte[fileStream.Length];
			fileStream.ReadExactly(arrayBytes);
			int length=Array.LastIndexOf(arrayBytes,(byte)'\n')+1;
			LegacySendEntry legacySendEntry=new LegacySendEntry();
			int count=0;
			foreach(string line in Encoding.UTF8.GetString(arrayBytes,0,length).Split('\n',StringSplitOptions.RemoveEmptyEntries)) {
				LegacySendLine legacySendLine=JsonSerializer.Deserialize<LegacySendLine>(line,ApiJson.Options)??throw new JsonException("empty");
				if(!Enum.TryParse(legacySendLine.Step,out LegacySendStep legacySendStep) || !Enum.IsDefined(legacySendStep)) {
					throw new JsonException("an unknown step");
				}
				legacySendEntry.Add(legacySendLine,legacySendStep);
				count++;
			}
			fileStream.SetLength(length);
			fileStream.Seek(0,SeekOrigin.End);
			return count==0 ? null : legacySendEntry;
		}

		internal bool TryDelete(string path) {
			try {
				File.Delete(path);
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Log("the note of a send could not be removed: "+ex.GetType().Name);
				return false;
			}
		}
	}
}

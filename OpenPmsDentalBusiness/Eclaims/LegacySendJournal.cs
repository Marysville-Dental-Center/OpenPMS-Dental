// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, section 6.4): the program's own note of a send it asked the OpenPMS API about, kept on this computer from before the question until
// the API has the result, so that a program or a computer that stops in between never makes a claim go twice, nor wait unsent unseen. One small file for each send, a line for each step, written to
// the disk before the step is taken: IDs, times, and the paths of the batch's own files; no name, no text of a claim, no words of a connection.
//   Asking       the request and its key. No number yet, so nothing can have gone.
//   Begun        the API gave the send its numbers. Nothing has gone.
//   FileNamed    a file of the batch is about to be written, for a connection that uploads it itself. It alone sends nothing.
//   HandingOver  from here on nobody knows: the batch is uploaded, or its file is written where the vendor's program takes it.
//   Known        what became of it. Only the API has to hear it yet.
//   Done         the API has it; the file is about to go.
// The file is held open while the send runs: another program on this computer cannot take it, and one that ended lets go of it. It is in the Windows user's own profile (as DictationOutbox's), for
// LegacySendRecovery acts on it: files are removed and sends are finished by what it says.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	public enum LegacySendStep { Asking,Begun,FileNamed,HandingOver,Known,Done }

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
		public string? CommBridge { get; set; }
		public string? Path { get; set; }
		public string? Result { get; set; }
		public string? HandedOver { get; set; }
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
		public EclaimsCommBridge CommBridge { get; private set; }
		public List<string> ListPaths { get; }=new List<string>();
		///<summary>Of the step Known: the specification's names.</summary>
		public string Result { get; private set; }="";
		public string HandedOver { get; private set; }="";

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
				IdempotencyKey=legacySendLine.IdempotencyKey??"";
				Request=legacySendLine.Request??new BeginLegacyClaimSendRequest();
			}
			LegacySendNum=legacySendLine.LegacySendNum??LegacySendNum;
			if(Enum.TryParse(legacySendLine.CommBridge,out EclaimsCommBridge eclaimsCommBridge)) {
				CommBridge=eclaimsCommBridge;
			}
			if(!string.IsNullOrEmpty(legacySendLine.Path)) {
				ListPaths.Add(legacySendLine.Path!);
			}
			Result=legacySendLine.Result??Result;
			HandedOver=legacySendLine.HandedOver??HandedOver;
		}
	}

	///<summary>The note of one send, held by this program. Dispose to let go of it and leave it for LegacySendRecovery; Delete when the API has the result.</summary>
	public sealed class LegacySendNote:IDisposable {
		private readonly LegacySendJournal _legacySendJournal;
		private readonly string _path;
		private FileStream? _fileStream;
		///<summary>A step could not be written, and the note could not be removed either: what it says may be too little.</summary>
		private bool _isStale;
		public LegacySendEntry Entry { get; }

		///<summary>fileStream: null when no note could be made. The send goes on without one: after a stop only the API's own clock tells then, and it says that nobody knows.</summary>
		internal LegacySendNote(LegacySendJournal legacySendJournal,string path,FileStream? fileStream,LegacySendEntry legacySendEntry) {
			_legacySendJournal=legacySendJournal;
			_path=path;
			_fileStream=fileStream;
			Entry=legacySendEntry;
		}

		///<summary>Notes the step before it is taken; it is on the disk when this returns true, or there is no note at all, which is as safe. False: the note is there without this step. It
		///would say after a stop that nothing had gone, so the step must not be taken.</summary>
		public bool Add(LegacySendStep legacySendStep,Action<LegacySendLine>? actionFill=null) {
			LegacySendLine legacySendLine=_legacySendJournal.MakeLine(legacySendStep);
			actionFill?.Invoke(legacySendLine);
			if(_fileStream==null) {
				if(_isStale && !_legacySendJournal.TryDelete(_path)) {
					return false;
				}
				_isStale=false;
				Entry.Add(legacySendLine,legacySendStep);
				return true;
			}
			try {
				byte[] arrayBytes=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(legacySendLine,ApiJson.Options)+"\n");
				_fileStream.Write(arrayBytes,0,arrayBytes.Length);
				_fileStream.Flush(flushToDisk:true);
				Entry.Add(legacySendLine,legacySendStep);
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_legacySendJournal.Log("the note of a send could not be written: "+ex.GetType().Name);
				Dispose();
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
				if(_isStale) {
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
		///one that cannot be read: the API ends its send by itself.</summary>
		public List<LegacySendNote> TakeLeft() {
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
					if(legacySendEntry.Api!=_api) {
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

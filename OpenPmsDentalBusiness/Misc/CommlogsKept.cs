// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, section 7, "The API away"): commlog entries that could not be saved when the program was closed without asking (all
// workstations shut down, an automatic log off): kept on this computer, protected by Windows for the Windows user, until the same user signs in here again. Then an entry
// on its way to the OpenPMS API is sent again with its Idempotency-Key, so that it is entered once, and any other is offered in the Commlog window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDentalBusiness {
	///<summary>One entry as it was shown when the program closed.</summary>
	public sealed class CommlogKept {
		public string Id { get; set; }="";
		///<summary>The practice it is for: a computer that works with another database never offers it there.</summary>
		public string Practice { get; set; }="";
		public long UserNum { get; set; }
		public DateTimeOffset DateTimeKept { get; set; }
		///<summary>0 for an entry that was not stored.</summary>
		public long CommlogNum { get; set; }
		public long PatNum { get; set; }
		public DateTime CommDateTime { get; set; }
		public DateTime DateTimeEnd { get; set; }
		public long CommType { get; set; }
		public CommItemMode Mode { get; set; }
		public CommSentOrReceived SentOrReceived { get; set; }
		public string Note { get; set; }="";
		///<summary>The request that may have reached the OpenPMS API, with its key; null when there is none.</summary>
		public JsonObject? Body { get; set; }
		public string IdempotencyKey { get; set; }="";

		///<summary>Puts what was shown into the entry the window opens with. A signature is made again: its key holds what the entry says.</summary>
		public void ApplyTo(Commlog commlog) {
			commlog.CommDateTime=CommDateTime;
			commlog.DateTimeEnd=DateTimeEnd;
			commlog.CommType=CommType;
			commlog.Mode_=Mode;
			commlog.SentOrReceived=SentOrReceived;
			commlog.Note=Note;
		}
	}

	///<summary>The entries of one user of the program kept on this computer, a file each.</summary>
	public sealed class CommlogsKept {
		private const string _extension=".commlog";
		private const long _countBytesMax=4*1024*1024;
		///<summary>The API replays its answer to a key for this long.</summary>
		private static readonly TimeSpan _timeSpanKey=TimeSpan.FromHours(23);
		private static readonly byte[] _arrayEntropy=Encoding.ASCII.GetBytes("Open PMS - Dental commlogs kept at closing, v1");
		private readonly string _folder;
		private readonly string _practice;
		private readonly long _userNum;
		private readonly TimeProvider _timeProvider;

		///<summary>Tests only: the folder in place of the Windows user's own.</summary>
		public static string? FolderOverride { get; set; }

		public CommlogsKept(string folder,string practice,long userNum,TimeProvider timeProvider) {
			_folder=folder;
			_practice=practice;
			_userNum=userNum;
			_timeProvider=timeProvider;
		}

		///<summary>The signed-in user's, for the database the program works with.</summary>
		public static CommlogsKept ForCurrentUser() {
			string folder=FolderOverride??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,"Commlogs");
			return new CommlogsKept(folder,DataConnection.GetServerName()+"/"+DataConnection.GetDatabaseName(),Security.CurUser?.UserNum??0,TimeProvider.System);
		}

		///<summary>Keeps an entry. False when it could not be written, which is noted in the log without what it says.</summary>
		public bool Keep(Commlog commlog,JsonObject? body=null,string idempotencyKey="") {
			string note;
			try {
				note=GetNoteToKeep(commlog);
			}
			catch(VendorDirect.CardNumberCheckException) {//a card number could be in it
				Logger.WriteError("A commlog that was not saved when the program closed could not be checked for card numbers, so it was not kept on this computer.","Commlog");
				return false;
			}
			CommlogKept commlogKept=new CommlogKept { Id=Guid.NewGuid().ToString("N"),Practice=_practice,UserNum=_userNum,DateTimeKept=_timeProvider.GetUtcNow(),
				CommlogNum=commlog.CommlogNum,PatNum=commlog.PatNum,CommDateTime=commlog.CommDateTime,DateTimeEnd=commlog.DateTimeEnd,CommType=commlog.CommType,Mode=commlog.Mode_,
				SentOrReceived=commlog.SentOrReceived,Note=note,Body=body,IdempotencyKey=idempotencyKey };
			try {
				Directory.CreateDirectory(_folder);
				byte[] arrayProtected=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(commlogKept),_arrayEntropy,DataProtectionScope.CurrentUser);
				File.WriteAllBytes(GetPath(commlogKept.Id),arrayProtected);
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is CryptographicException) {
				Logger.WriteError("A commlog that was not saved when the program closed could not be kept on this computer: "+ex.GetType().Name,"Commlog");
				return false;
			}
		}

		///<summary>Without a card number. The program may be closing because nothing answers: the numbers of the patient's plans are then not known, and one that looks like a card's is masked too.
		///</summary>
		private static string GetNoteToKeep(Commlog commlog) {
			try {
				return TypedNotes.OfCommlog(commlog.Note,commlog.CommlogNum==0 ? (Func<string?>?)null : () => Commlogs.GetOne(commlog.CommlogNum)?.Note,commlog.PatNum)??"";
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Logger.WriteError("The plans of a commlog's patient could not be read as it was kept on this computer: "+ex.GetType().Name,"Commlog");
				return VendorDirect.CardNote.WithoutCardNumbers(commlog.Note,null);
			}
		}

		///<summary>What this user has here for this practice, the oldest first. A file that cannot be read is left alone.</summary>
		public List<CommlogKept> GetAll() {
			List<CommlogKept> listKept=new List<CommlogKept>();
			if(!Directory.Exists(_folder)) {
				return listKept;
			}
			foreach(string path in Directory.EnumerateFiles(_folder,"*"+_extension)) {
				CommlogKept? commlogKept=Read(path);
				if(commlogKept!=null && commlogKept.UserNum==_userNum && commlogKept.Practice==_practice && GetPath(commlogKept.Id)==path) {
					listKept.Add(commlogKept);
				}
			}
			return listKept.OrderBy(x => x.DateTimeKept).ToList();
		}

		private static CommlogKept? Read(string path) {
			try {
				if(new FileInfo(path).Length>_countBytesMax) {
					return null;
				}
				return JsonSerializer.Deserialize<CommlogKept>(ProtectedData.Unprotect(File.ReadAllBytes(path),_arrayEntropy,DataProtectionScope.CurrentUser));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is CryptographicException || ex is JsonException) {
				Logger.WriteError("A commlog kept on this computer could not be read: "+ex.GetType().Name,"Commlog");
				return null;
			}
		}

		///<summary>The entry is saved, or the user threw it away.</summary>
		public void Delete(CommlogKept commlogKept) {
			try {
				File.Delete(GetPath(commlogKept.Id));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Logger.WriteError("A commlog kept on this computer could not be deleted: "+ex.GetType().Name,"Commlog");
			}
		}

		///<summary>Sends again what was on its way to the OpenPMS API when the program closed, and forgets what is entered now. Returns the rest, for the user to look at. An API
		///that does not answer leaves everything for the next sign-in. Not on the screen's thread.</summary>
		public List<CommlogKept> SendAgain() {
			List<CommlogKept> listLeft=new List<CommlogKept>();
			foreach(CommlogKept commlogKept in GetAll()) {
				if(commlogKept.Body==null || commlogKept.IdempotencyKey=="" || !TaskCalls.IsOn() || _timeProvider.GetUtcNow()-commlogKept.DateTimeKept>_timeSpanKey) {
					listLeft.Add(commlogKept);
					continue;
				}
				try {
					Commlog commlogStored=TaskCalls.ToRow<Commlog>(TaskCalls.GetSession().Send<JsonObject>(new ApiCall(ApiOperations.CreateCommlog) { Body=commlogKept.Body,
						IdempotencyKey=commlogKept.IdempotencyKey }).Value!,ApiOperations.CreateCommlog);
					Commlog commlog=commlogStored.Copy();
					commlogKept.ApplyTo(commlog);
					if(!TaskCalls.IsSame(commlog,commlogStored)) {//typed after the request that got no answer
						commlogKept.CommlogNum=commlogStored.CommlogNum;
						CommlogSaves.Update(commlog,commlogStored,CommlogOfNew.Save);
					}
					Delete(commlogKept);
				}
				catch(ApiException ex) {
					ApiLog.Write("MA-ROUTE-TASKS: a commlog kept at closing was not saved: "+ex.ToLogLine());
					if(ex.Status>=400 && ex.Status<500 && !ex.IsRecordBusy) {//refused: the user sees it
						listLeft.Add(commlogKept);
					}
				}
			}
			return listLeft;
		}

		private string GetPath(string id) {
			return Path.Combine(_folder,(id??"").All(char.IsAsciiHexDigitLower) ? id+_extension : "invalid"+_extension);
		}
	}
}

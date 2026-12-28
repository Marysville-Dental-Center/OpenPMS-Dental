// The schedule copy (docs/specs/schedule-copy.md, sections 2, 3 and 7): its file on this computer, encrypted by Windows for the Windows user, and the record of who looked at it, which has files of its own
// and stays until the OpenPMS API has taken it. Neither the log nor a file's name has a patient in it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>Packed and encrypted for the Windows user: neither another Windows user of this computer nor another computer can read it.</summary>
	public static class ScheduleCopyFiles {
		private static readonly byte[] _arrayEntropy=Encoding.ASCII.GetBytes("Open PMS - Dental schedule copy, v1");

		///<summary>Tests only: the folder in place of the Windows user's own.</summary>
		public static string? FolderOverride { get; set; }

		public static string GetFolder() {
			return FolderOverride??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,"Schedule");
		}

		///<summary>The practice's name in a file is no clear text.</summary>
		public static string ToHash(string practice) {
			return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(practice.ToLowerInvariant())));
		}

		///<summary>Whole or not at all. Throws for the disk and for Windows' protection (IsForFile).</summary>
		public static void Write(string path,object value,int countBytesMax) {
			using MemoryStream memoryStream=new MemoryStream();
			using(GZipStream gZipStream=new GZipStream(memoryStream,CompressionLevel.Fastest,leaveOpen:true)) {
				JsonSerializer.Serialize(gZipStream,value,value.GetType());
			}
			byte[] arrayBytes=ProtectedData.Protect(memoryStream.ToArray(),_arrayEntropy,DataProtectionScope.CurrentUser);
			if(arrayBytes.Length>countBytesMax) {
				throw new InvalidDataException("too large");
			}
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			string pathNew=path+".new";
			File.WriteAllBytes(pathNew,arrayBytes);
			File.Move(pathNew,path,overwrite:true);
		}

		///<summary>Throws InvalidDataException, CryptographicException or JsonException for a file that is not one of ours or is damaged, and what the disk throws.</summary>
		public static T Read<T>(string path,int countBytesMax) where T:class {
			if(new FileInfo(path).Length>countBytesMax) {
				throw new InvalidDataException("too large");
			}
			using MemoryStream memoryStreamPacked=new MemoryStream(ProtectedData.Unprotect(File.ReadAllBytes(path),_arrayEntropy,DataProtectionScope.CurrentUser));
			using GZipStream gZipStream=new GZipStream(memoryStreamPacked,CompressionMode.Decompress);
			using MemoryStream memoryStream=new MemoryStream();
			byte[] arrayPart=new byte[81920];
			int count;
			while((count=gZipStream.Read(arrayPart,0,arrayPart.Length))>0) {
				if(memoryStream.Length+count>10L*countBytesMax) {
					throw new InvalidDataException("too large unpacked");
				}
				memoryStream.Write(arrayPart,0,count);
			}
			return JsonSerializer.Deserialize<T>(memoryStream.ToArray())??throw new InvalidDataException("empty");
		}

		public static bool IsDamaged(Exception ex) {
			return ex is InvalidDataException || ex is CryptographicException || ex is JsonException;
		}

		public static bool IsForDisk(Exception ex) {
			return ex is IOException || ex is UnauthorizedAccessException;
		}

		public static bool TryDelete(string path) {
			try {
				File.Delete(path);
				return true;
			}
			catch(Exception ex) when(IsForDisk(ex)) {
				ApiLog.Write("Schedule copy: a file could not be deleted ("+ex.GetType().Name+").");
				return false;
			}
		}
	}

	///<summary>The copy of one practice under this Windows account. Nothing here throws for the disk or the file. Not for a window's thread.</summary>
	public sealed class ScheduleCopyStore {
		///<summary>Of the file's own form: a file of another one is thrown away.</summary>
		internal const int FORMAT=1;
		///<summary>Fifty times what two full days need.</summary>
		private const int COUNT_BYTES_MAX=4*1024*1024;
		///<summary>One at a time in this program.</summary>
		private static readonly object _lock=new object();
		private readonly string _practice;
		private readonly string _path;

		internal sealed class KeptFile {
			public int Format { get; set; }
			public string Practice { get; set; }="";
			public ScheduleCopy Copy { get; set; }=new ScheduleCopy();
		}

		public ScheduleCopyStore(string folder,string practice) {
			_practice=ScheduleCopyFiles.ToHash(practice);
			_path=Path.Combine(folder,"schedule-"+_practice.Substring(0,12)+".dat");
		}

		///<summary>Null when there is none. One that is damaged, of another practice or another form, or over (its last day is before dateToday) is thrown away.</summary>
		public ScheduleCopy? Read(DateTime dateToday) {
			lock(_lock) {
				string reason;
				try {
					if(!File.Exists(_path)) {
						return null;
					}
					KeptFile keptFile=ScheduleCopyFiles.Read<KeptFile>(_path,COUNT_BYTES_MAX);
					reason=GetProblem(keptFile,dateToday);
					if(reason=="") {
						return keptFile.Copy;
					}
				}
				catch(Exception ex) when(ScheduleCopyFiles.IsDamaged(ex)) {
					reason=ex.GetType().Name;
				}
				catch(Exception ex) when(ScheduleCopyFiles.IsForDisk(ex)) {//in use or not allowed: the file itself may be good
					ApiLog.Write("Schedule copy: it could not be read ("+ex.GetType().Name+").");
					return null;
				}
				ApiLog.Write("Schedule copy: thrown away ("+reason+").");
				ScheduleCopyFiles.TryDelete(_path);
				return null;
			}
		}

		private string GetProblem(KeptFile keptFile,DateTime dateToday) {
			if(keptFile.Format!=FORMAT) {
				return "another version of the program";
			}
			if(keptFile.Practice!=_practice) {
				return "another practice";
			}
			if(keptFile.Copy?.Days==null || keptFile.Copy.Days.Count==0 || keptFile.Copy.UserNum<=0 || keptFile.Copy.Days.Any(x => x?.Entries==null || x.Entries.Contains(null!))) {
				return "not a copy of the schedule";
			}
			return keptFile.Copy.GetDateLast()<dateToday.Date ? "its days are over" : "";
		}

		///<summary>Puts the copy in place of the one that is there, unless that one is newer: of another program under the same Windows account, or of a user who signed in there later.</summary>
		public void Write(ScheduleCopy scheduleCopy,DateTime dateToday) {
			lock(_lock) {
				ScheduleCopy? scheduleCopyKept=Read(dateToday);
				if(scheduleCopyKept!=null) {
					DateTime dateTimeKept=scheduleCopyKept.UserNum==scheduleCopy.UserNum ? scheduleCopyKept.CopiedAt : scheduleCopyKept.SignedInAt;
					DateTime dateTimeNew=scheduleCopyKept.UserNum==scheduleCopy.UserNum ? scheduleCopy.CopiedAt : scheduleCopy.SignedInAt;
					if(dateTimeKept>dateTimeNew && dateTimeKept<=dateTimeNew.AddDays(1)) {//more is a clock that was wrong
						return;
					}
				}
				try {
					ScheduleCopyFiles.Write(_path,new KeptFile { Format=FORMAT,Practice=_practice,Copy=scheduleCopy },COUNT_BYTES_MAX);
				}
				catch(Exception ex) when(ScheduleCopyFiles.IsDamaged(ex) || ScheduleCopyFiles.IsForDisk(ex)) {
					ApiLog.Write("Schedule copy: it could not be kept ("+ex.GetType().Name+").");
				}
			}
		}

		public void Delete() {
			lock(_lock) {
				if(File.Exists(_path)) {
					ScheduleCopyFiles.TryDelete(_path);
				}
			}
		}
	}

	///<summary>The names are the specification's.</summary>
	public enum ScheduleCopyUseKind {
		Opened,
		Printed,
	}

	///<summary>One look at the copy, until the API has written its line in the audit trail. Numbers only.</summary>
	public sealed class ScheduleCopyUse {
		///<summary>The Idempotency-Key: however often it is sent, it is one line.</summary>
		public string UseKey { get; set; }="";
		public string Practice { get; set; }="";
		public ScheduleCopyUseKind Kind { get; set; }
		public long UserNum { get; set; }
		public DateTime UsedAt { get; set; }
		public DateTime CopiedAt { get; set; }
		public DateTime Date { get; set; }
		public string ComputerName { get; set; }="";
		public List<long> PatNums { get; set; }=new List<long>();
		public DateTime? DateTimeRefused { get; set; }
	}

	///<summary>The uses that the API has not taken yet, a file each. Only the API's answer that it has one takes it away: neither the end of the copy nor a refusal does.</summary>
	public sealed class ScheduleCopyUses {
		public const int DAYS_OWN_USER_ONLY=7;
		///<summary>Openings of the same day of the same copy in this time are one use.</summary>
		private static readonly TimeSpan _timeSpanOneUse=TimeSpan.FromMinutes(10);
		private static readonly TimeSpan _timeSpanAfterRefusal=TimeSpan.FromHours(12);
		private const int PATNUMS_IN_USE_MAX=500;
		private const int PATNUMS_MAX=5000;
		private const int SENDS_MAX=20;
		///<summary>Many times what an absence of the API can bring together.</summary>
		private const int FILES_MAX=2000;
		private const int COUNT_BYTES_MAX=128*1024;
		private const string EXTENSION=".use";
		private const string EXTENSION_UNREADABLE=".unreadable";
		private static readonly object _lock=new object();
		private readonly string _folder;
		private readonly string _practice;

		public ScheduleCopyUses(string folder,string practice) {
			_folder=Path.Combine(folder,"uses");
			_practice=ScheduleCopyFiles.ToHash(practice);
		}

		///<summary>Before the copy is shown or printed. When it cannot be written the log says so, and the copy is shown all the same: it is for a day on which nothing else works.</summary>
		public void Add(ScheduleCopyUseKind scheduleCopyUseKind,ScheduleCopy scheduleCopy,DateTime date,DateTime dateTimeNow) {
			lock(_lock) {
				if(scheduleCopyUseKind==ScheduleCopyUseKind.Opened && GetAll().Exists(x => x.Kind==ScheduleCopyUseKind.Opened && x.UserNum==scheduleCopy.UserNum && x.CopiedAt==scheduleCopy.CopiedAt
					&& x.Date==date.Date && x.UsedAt<=dateTimeNow && dateTimeNow-x.UsedAt<_timeSpanOneUse))
				{
					return;
				}
				ScheduleCopyUse scheduleCopyUse=new ScheduleCopyUse { UseKey=Guid.NewGuid().ToString("D"),Practice=_practice,Kind=scheduleCopyUseKind,UserNum=scheduleCopy.UserNum,UsedAt=dateTimeNow,
					CopiedAt=scheduleCopy.CopiedAt,Date=date.Date,ComputerName=ODEnvironment.MachineName,PatNums=scheduleCopy.Days.Where(x => x.Date==date.Date).SelectMany(x => x.Entries).Select(x => x.PatNum)
						.Where(x => x>0).Distinct().OrderBy(x => x).Take(PATNUMS_MAX).ToList() };
				try {
					if(Directory.Exists(_folder) && Directory.EnumerateFiles(_folder).Take(FILES_MAX).Count()==FILES_MAX) {
						throw new IOException("Too many files.");
					}
					ScheduleCopyFiles.Write(GetPath(scheduleCopyUse),scheduleCopyUse,COUNT_BYTES_MAX);
				}
				catch(Exception ex) when(ScheduleCopyFiles.IsDamaged(ex) || ScheduleCopyFiles.IsForDisk(ex)) {
					ApiLog.Write("Schedule copy: a use could not be written down ("+ex.GetType().Name+"): "+scheduleCopyUseKind+", "+date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)
						+", UserNum "+scheduleCopy.UserNum.ToString(CultureInfo.InvariantCulture)+", "+scheduleCopyUse.PatNums.Count.ToString(CultureInfo.InvariantCulture)+" patients.");
				}
			}
		}

		///<summary>The oldest first. A file that cannot be read is told in the log once, and set aside.</summary>
		public List<ScheduleCopyUse> GetAll() {
			lock(_lock) {
				List<ScheduleCopyUse> listUses=new List<ScheduleCopyUse>();
				if(!Directory.Exists(_folder)) {
					return listUses;
				}
				foreach(string path in Directory.GetFiles(_folder,"*"+EXTENSION)) {
					try {
						ScheduleCopyUse scheduleCopyUse=ScheduleCopyFiles.Read<ScheduleCopyUse>(path,COUNT_BYTES_MAX);
						if(!Guid.TryParseExact(scheduleCopyUse.UseKey,"D",out Guid _) || Path.GetFileName(path)!=Path.GetFileName(GetPath(scheduleCopyUse)) || scheduleCopyUse.PatNums==null) {
							throw new InvalidDataException("not a use");
						}
						if(scheduleCopyUse.Practice==_practice) {
							listUses.Add(scheduleCopyUse);
						}
					}
					catch(Exception ex) when(ScheduleCopyFiles.IsDamaged(ex)) {
						ApiLog.Write("Schedule copy: a use that was written down cannot be read and gets no line in the audit trail ("+ex.GetType().Name+"): "+Path.GetFileName(path));
						SetAside(path);
					}
					catch(Exception ex) when(ScheduleCopyFiles.IsForDisk(ex)) {
						ApiLog.Write("Schedule copy: a use could not be read now ("+ex.GetType().Name+").");
					}
				}
				return listUses.OrderBy(x => x.UsedAt).ToList();
			}
		}

		private static void SetAside(string path) {
			try {
				File.Move(path,Path.ChangeExtension(path,EXTENSION_UNREADABLE),overwrite:true);
			}
			catch(Exception ex) when(ScheduleCopyFiles.IsForDisk(ex)) {
				ApiLog.Write("Schedule copy: a file could not be set aside ("+ex.GetType().Name+").");
			}
		}

		///<summary>Hands over what the signed-in user may: their own uses, and after seven days those of others under this Windows account. Returns how many the API has now. Ends at the first one without an
		///answer; one that is refused stays, and is sent again after half a day. actionSend throws ApiException.</summary>
		public int Send(long userNum,DateTime dateTimeNow,Action<ApiCall> actionSend) {
			int count=0;
			foreach(ScheduleCopyUse scheduleCopyUse in GetAll().Where(x => (x.UserNum==userNum || dateTimeNow-x.UsedAt>TimeSpan.FromDays(DAYS_OWN_USER_ONLY))
				&& (x.DateTimeRefused==null || (dateTimeNow-x.DateTimeRefused.Value).Duration()>=_timeSpanAfterRefusal)).Take(SENDS_MAX))
			{
				try {
					actionSend(MakeCall(scheduleCopyUse,userNum));
				}
				catch(ApiException ex) when(ImagesArea.ImagesCalls.IsWithoutAnswer(ex) || ex.Status==408 || ex.Status==429) {
					return count;
				}
				catch(ApiException ex) {
					ApiLog.Write("Schedule copy: a use was refused and stays on this computer: "+ex.ToLogLine());
					scheduleCopyUse.DateTimeRefused=dateTimeNow;
					TryWriteAgain(scheduleCopyUse);
					continue;
				}
				if(ScheduleCopyFiles.TryDelete(GetPath(scheduleCopyUse))) {//else it is sent again: its key makes it the same line
					count++;
				}
			}
			return count;
		}

		private void TryWriteAgain(ScheduleCopyUse scheduleCopyUse) {
			try {
				ScheduleCopyFiles.Write(GetPath(scheduleCopyUse),scheduleCopyUse,COUNT_BYTES_MAX);
			}
			catch(Exception ex) when(ScheduleCopyFiles.IsDamaged(ex) || ScheduleCopyFiles.IsForDisk(ex)) {
				ApiLog.Write("Schedule copy: a refusal could not be written down ("+ex.GetType().Name+").");
			}
		}

		///<summary>logScheduleCopyUse. The generated client does not have it yet; when it does, this takes ApiOperations.LogScheduleCopyUse and its request.</summary>
		private static readonly ApiOperation _apiOperation=new ApiOperation("logScheduleCopyUse","POST","/appointments/LogScheduleCopyUse","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
			permission:"",typeRequest:typeof(JsonObject),typeResponse:null);

		internal static ApiCall MakeCall(ScheduleCopyUse scheduleCopyUse,long userNum) {
			JsonArray jsonArrayUses=new JsonArray();
			for(int i=0;i==0 || i<scheduleCopyUse.PatNums.Count;i+=PATNUMS_IN_USE_MAX) {
				JsonObject jsonObject=new JsonObject {
					["Use"]=scheduleCopyUse.Kind.ToString(),["UsedAt"]=JsonSerializer.SerializeToNode(PracticeClock.ToApiOrByThisComputer(scheduleCopyUse.UsedAt)),
					["CopiedAt"]=JsonSerializer.SerializeToNode(PracticeClock.ToApiOrByThisComputer(scheduleCopyUse.CopiedAt)),["Date"]=AppointmentCalls.ToDate(scheduleCopyUse.Date),
					["PatNums"]=AppointmentCalls.ToArray(scheduleCopyUse.PatNums.Skip(i).Take(PATNUMS_IN_USE_MAX)),["ComputerName"]=scheduleCopyUse.ComputerName };
				if(scheduleCopyUse.UserNum!=userNum) {
					jsonObject["CopyUserNum"]=scheduleCopyUse.UserNum;
				}
				jsonArrayUses.Add((JsonNode)jsonObject);
			}
			return new ApiCall(_apiOperation) { Body=new JsonObject { ["Uses"]=jsonArrayUses },IdempotencyKey=scheduleCopyUse.UseKey,IsBackground=true };
		}

		private string GetPath(ScheduleCopyUse scheduleCopyUse) {
			return Path.Combine(_folder,scheduleCopyUse.UseKey+EXTENSION);
		}
	}
}

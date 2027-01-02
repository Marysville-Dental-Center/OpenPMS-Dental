// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, 4.1 and 4.2): clocking in and out through the OpenPMS API. A punch is never refused because the API does not answer:
// it is written on this computer first, with its time, and sent when the API is back. Protected by Windows for the Windows user; it has numbers and a time, no name.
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
using DataConnectionBase;
using OpenPmsDentalBusiness.Api.Email;

namespace OpenPmsDentalBusiness.Api.TimeClock {
	///<summary>What the button says; the names are the API's.</summary>
	public enum PunchKind {
		///<summary>Clock in, also back from a break.</summary>
		In,
		Break,
		Lunch,
		Home,
	}

	///<summary>One punch as it was made.</summary>
	public sealed class Punch {
		///<summary>Made when the button is pressed, and the same however often the punch is sent, so that it is recorded once.</summary>
		public string PunchKey { get; set; }="";
		///<summary>The practice it is for: a computer that works with another database never sends it there.</summary>
		public string Practice { get; set; }="";
		public long EmployeeNum { get; set; }
		public PunchKind Kind { get; set; }
		public bool IsWorkingHome { get; set; }
		public long ClinicNum { get; set; }
		public long UserNumPressed { get; set; }
		public DateTime DateTimeMade { get; set; }
		///<summary>When the API first refused it, null until then: another computer's punch may have to come first.</summary>
		public DateTimeOffset? DateTimeRefused { get; set; }
	}

	///<summary>What became of a punch.</summary>
	public sealed class PunchResult {
		///<summary>It is on this computer and is recorded when the API is back.</summary>
		public bool IsWaiting { get; internal set; }
		public DateTime DateTimeMade { get; internal set; }
		///<summary>Whether that day is in a pay period; true when it is not known.</summary>
		public bool HasPayPeriod { get; internal set; }=true;
	}

	///<summary>The punches of this Windows user's computer that are not recorded yet, a file each, and the sending of all.</summary>
	public sealed class Punches {
		private const string EXTENSION=".punch";
		private const long COUNT_BYTES_MAX=64*1024;
		///<summary>An answer that takes longer counts as none: people stand in line.</summary>
		private static readonly TimeSpan _timeoutAtButton=TimeSpan.FromSeconds(3);
		private static readonly TimeSpan _timeoutLate=TimeSpan.FromSeconds(5);
		///<summary>How long a refused punch is sent again before a person has to correct the time card.</summary>
		public static readonly TimeSpan TimeUntilGivenUp=TimeSpan.FromMinutes(15);
		private static readonly byte[] _arrayEntropy=Encoding.ASCII.GetBytes("Open PMS - Dental punches waiting, v1");
		///<summary>One sending at a time in this program: the button's and the timer's.</summary>
		private static readonly object _lock=new object();
		private readonly string _folder;
		private readonly string _practice;
		private readonly TimeProvider _timeProvider;
		private readonly Func<DateTime> _funcGetNow;

		///<summary>Tests only: the folder in place of the Windows user's own, and the clock in place of the one the time clock counts by.</summary>
		public static string? FolderOverride { get; set; }
		public static Func<DateTime>? FuncGetNowOverride { get; set; }

		public Punches(string folder,string practice,TimeProvider timeProvider,Func<DateTime> funcGetNow) {
			_folder=folder;
			_practice=practice;
			_timeProvider=timeProvider;
			_funcGetNow=funcGetNow;
		}

		public static Punches ForThisComputer() {
			string folder=FolderOverride??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,"TimeClock","waiting");
			return new Punches(folder,DataConnection.GetServerName()+"/"+DataConnection.GetDatabaseName(),TimeProvider.System,FuncGetNowOverride??ClockEvents.GetNowForPunch);
		}

		#region At the button
		///<summary>Clocks the employee in or out. Throws ODException with the program's words when the API refuses it; nothing is kept then.</summary>
		public PunchResult Make(long employeeNum,PunchKind punchKind,bool isWorkingHome,long clinicNum) {
			lock(_lock) {
				Punch punch=new Punch { PunchKey=Guid.NewGuid().ToString("N"),Practice=_practice,EmployeeNum=employeeNum,Kind=punchKind,IsWorkingHome=isWorkingHome,ClinicNum=clinicNum,
					UserNumPressed=Security.CurUser?.UserNum??0,DateTimeMade=_funcGetNow() };
				bool isKept=TryWrite(punch);//first, so that a program that is closed now loses nothing
				PunchResult punchResultWaiting=new PunchResult { IsWaiting=true,DateTimeMade=punch.DateTimeMade };
				if(isKept && GetWaiting(employeeNum).Count>1) {
					return punchResultWaiting;//an earlier one of theirs comes first
				}
				try {
					ClockEventPunched clockEventPunched=Send(punch,isLate:false,isGivingUp:false);
					if(!IsDone(clockEventPunched)) {
						if(isKept) {
							return punchResultWaiting;
						}
						throw new ODException(Lans.g("ClockEvents","The punch was not recorded. Please try again."));
					}
					Delete(punch);
					return new PunchResult { DateTimeMade=PracticeClock.FromApi(clockEventPunched.DateTime),HasPayPeriod=clockEventPunched.HasPayPeriod };
				}
				catch(ApiException ex) when(IsWithoutAnswer(ex) && isKept) {
					ApiLog.Write("MA-ROUTE-ACCT: a punch waits on this computer: "+ex.ToLogLine());
					return punchResultWaiting;
				}
				catch(ApiException ex) {
					Delete(punch);
					throw new ODException(GetRefusal(ex,employeeNum),ex);
				}
			}
		}

		///<summary>Only its rows, or that those who can correct the time card were told, say that a punch is done with. It is kept on every other answer.</summary>
		private static bool IsDone(ClockEventPunched clockEventPunched) {
			return clockEventPunched.IsGivenUp || clockEventPunched.ClockEvents.Count>0;
		}

		///<summary>No answer, or one that is not about the punch: the API is down, starting, or too busy, or the session timed out and no new one could be opened yet.</summary>
		private static bool IsWithoutAnswer(ApiException ex) {
			if(ApiSession.IsTimedOutException(ex)) {
				return true;
			}
			if(ex is ApiAreaUnavailableException) {
				return ex.Code==ApiAreaUnavailableException.CODE_NOT_ANSWERING;
			}
			return !(ex is ApiConfigurationException) && (ex.Status==0 && ex.Code!="signed_out" || ex.Status==408 || ex.Status==429 || ex.Status>=500 || ex.IsRecordBusy);
		}

		///<summary>For a punch that waits: nobody is signed in who could send it, or this computer cannot use the API now. The punch itself was not refused.</summary>
		private static bool IsNotYet(ApiException ex) {
			return IsWithoutAnswer(ex) || ex is ApiAreaUnavailableException || ex is ApiConfigurationException || ex.Status==401 || ex.Code=="signed_out";
		}

		private static string GetRefusal(ApiException ex,long employeeNum) {
			switch(ex.Code) {
				case "too_early":
					TimeSpan timeSpanMinClockIn=TimeCardRules.GetWhere(x => (x.EmployeeNum==0 || x.EmployeeNum==employeeNum) && x.MinClockInTime!=TimeSpan.Zero)
						.Select(x => x.MinClockInTime).DefaultIfEmpty(TimeSpan.Zero).Min();
					return Lans.g("ClockEvents","Error. Cannot clock in until")+": "+timeSpanMinClockIn.ToStringHmm();
				case "already_clocked_in":
					return Lans.g("ClockEvents","Error.  Already clocked in.");
				case "never_clocked_in":
					return Lans.g("ClockEvents","Error.  New employee never clocked in.");
				case "on_break":
					return Lans.g("ClockEvents","Error.  Already clocked out for break.");
				case "already_clocked_out":
					return Lans.g("ClockEvents","Error.  Already clocked out.");
				case "clocked_in_until":
					return GetClockedInUntil(employeeNum)??ex.Message;
				default:
					return ex.Message;
			}
		}

		private static string? GetClockedInUntil(long employeeNum) {
			try {
				DateTime clockedOut=TimeClockReads.GetStanding(employeeNum).ClockedOut;
				return clockedOut.Year<1880 ? null : Lans.g("ClockEvents","Error.  Already clocked in until")+" "+clockedOut.ToString()+".";
			}
			catch(ApiException) {
				return null;//the refusal says it without the time
			}
		}
		#endregion At the button

		#region Those that wait
		///<summary>What waits here for this practice, the oldest first. A file that cannot be read is left alone.</summary>
		public List<Punch> GetWaiting(long employeeNum=0) {
			if(!Directory.Exists(_folder)) {
				return new List<Punch>();
			}
			return Directory.EnumerateFiles(_folder,"*"+EXTENSION).Select(Read).Where(x => x!=null && x.Practice==_practice && (employeeNum==0 || x.EmployeeNum==employeeNum))
				.Select(x => x!).OrderBy(x => x.DateTimeMade).ToList();
		}

		///<summary>When each of those was made, for how many there are (KeptOnComputerCounter), with the files that can't be read any more, by the time of the file. Whose practice those are for, nobody can tell.</summary>
		public List<DateTime> GetTimesKept() {
			if(!Directory.Exists(_folder)) {
				return new List<DateTime>();
			}
			return Directory.EnumerateFiles(_folder,"*"+EXTENSION).Select(x => (path:x,punch:Read(x))).Where(x => x.punch==null || x.punch.Practice==_practice)
				.Select(x => x.punch?.DateTimeMade??File.GetLastWriteTime(x.path)).ToList();
		}

		///<summary>Sends what waits, each employee's oldest first, and forgets what is recorded. Returns how many were. Not on the screen's thread.</summary>
		public int SendWaiting() {
			int count=0;
			foreach(IGrouping<long,Punch> grouping in GetWaiting().GroupBy(x => x.EmployeeNum)) {
				foreach(Punch punch in grouping) {
					lock(_lock) {//for one punch, so that a button waits for one at most
						if(!File.Exists(GetPath(punch))) {
							continue;//recorded by its button meanwhile
						}
						try {
							if(!IsDone(Send(punch,isLate:true,isGivingUp:false))) {
								break;
							}
						}
						catch(ApiException ex) when(IsNotYet(ex)) {
							return count;
						}
						catch(ApiException ex) {
							if(!TryGiveUp(punch,ex)) {
								break;//the employee's later ones stay behind it
							}
						}
						Delete(punch);
						count++;
					}
				}
			}
			return count;
		}

		///<summary>A refused punch is sent again for a while, then once more so that the API tells those who can correct the time card. True when that is done, or it was recorded
		///after all.</summary>
		private bool TryGiveUp(Punch punch,ApiException exRefused) {
			ApiLog.Write("MA-ROUTE-ACCT: a punch that waited was refused: "+exRefused.ToLogLine());
			if(punch.DateTimeRefused==null) {
				punch.DateTimeRefused=_timeProvider.GetUtcNow();
				TryWrite(punch);
			}
			if(exRefused.Code!="older_than_last" && _timeProvider.GetUtcNow()-punch.DateTimeRefused<TimeUntilGivenUp) {
				return false;
			}
			try {
				return IsDone(Send(punch,isLate:true,isGivingUp:true));
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-ACCT: a punch could not be given up: "+ex.ToLogLine());
				return false;
			}
		}

		private static ClockEventPunched Send(Punch punch,bool isLate,bool isGivingUp) {
			PunchClockEventRequest punchClockEventRequest=new PunchClockEventRequest { PunchKey=Guid.ParseExact(punch.PunchKey,"N").ToString("D"),EmployeeNum=punch.EmployeeNum,Punch=punch.Kind.ToString() };
			if(punch.Kind==PunchKind.In) {
				punchClockEventRequest.IsWorkingHome=punch.IsWorkingHome;
				punchClockEventRequest.ClinicNum=punch.ClinicNum;
			}
			if(isLate || PrefC.GetBool(PrefName.LocalTimeOverridesServerTime)) {
				punchClockEventRequest.DateTime=PracticeClock.ToApi(punch.DateTimeMade);
			}
			if(isLate) {
				punchClockEventRequest.IsLate=true;
				punchClockEventRequest.PressedByUserNum=punch.UserNumPressed;
				punchClockEventRequest.GiveUp=isGivingUp ? true : (bool?)null;
			}
			return TimeClockCalls.Area.Save<ClockEventPunched>(punch,ApiOperations.PunchClockEvent,punchClockEventRequest,timeout:isLate ? _timeoutLate : _timeoutAtButton,
				isBackground:isLate).Value!;
		}
		#endregion Those that wait

		#region Files
		private bool TryWrite(Punch punch) {
			try {
				Directory.CreateDirectory(_folder);
				byte[] arrayProtected=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(punch),_arrayEntropy,DataProtectionScope.CurrentUser);
				string pathNew=GetPath(punch)+".new";
				File.WriteAllBytes(pathNew,arrayProtected);
				File.Move(pathNew,GetPath(punch),overwrite:true);//whole or not at all
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is CryptographicException) {
				Logger.WriteError("A punch could not be kept on this computer: "+ex.GetType().Name,"TimeClock");
				return false;
			}
		}

		private static Punch? Read(string path) {
			try {
				if(new FileInfo(path).Length>COUNT_BYTES_MAX) {
					return null;
				}
				Punch? punch=JsonSerializer.Deserialize<Punch>(ProtectedData.Unprotect(File.ReadAllBytes(path),_arrayEntropy,DataProtectionScope.CurrentUser));
				return punch!=null && Path.GetFileNameWithoutExtension(path)==punch.PunchKey && Guid.TryParseExact(punch.PunchKey,"N",out Guid _) ? punch : null;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is CryptographicException || ex is JsonException) {
				Logger.WriteError("A punch kept on this computer could not be read: "+ex.GetType().Name,"TimeClock");
				return null;
			}
		}

		private void Delete(Punch punch) {
			try {
				File.Delete(GetPath(punch));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {//sent again later: its key makes it the same punch
				Logger.WriteError("A punch kept on this computer could not be deleted: "+ex.GetType().Name,"TimeClock");
			}
		}

		private string GetPath(Punch punch) {
			return Path.Combine(_folder,punch.PunchKey.All(char.IsAsciiHexDigitLower) ? punch.PunchKey+EXTENSION : "invalid"+EXTENSION);
		}
		#endregion Files
	}
}

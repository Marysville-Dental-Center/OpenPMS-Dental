// Edit Claim, one person at a time (docs/specs/fb2d-windows-beside-the-program.md, section 3.2; package FB-2d-1 part C; owner, 2026-12-03:
// "do not allow another person to edit claim, while someone is already editing claim"). The record locks in forkrecordlock: one row per record
// open for editing, taken by one insert against the unique key, marked "still here" every minute, and counted as free once it has not been
// marked for the setting's minutes. All times are the database server's clock, so the workstations' clocks do not matter.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using CodeBase;
using DataConnectionBase;
using MySqlConnector;

namespace OpenPmsDentalBusiness {
	///<summary>Who holds a record's lock: the user, the computer and since when (the server's time). Plain data, passed through Middle Tier.</summary>
	[Serializable]
	public class RecordLock {
		public long ForkRecordLockNum;
		public string RecordType="";
		public long RecordNum;
		public long UserNum;
		public string ComputerName="";
		public DateTime DateTimeTaken;
		public DateTime DateTimeSeen;

		///<summary>True when the lock is held by this user at this computer.</summary>
		public bool IsHeldBy(long userNum,string computerName) {
			return UserNum==userNum && string.Equals(ComputerName,computerName,StringComparison.OrdinalIgnoreCase);
		}
	}

	///<summary>The record locks (forkrecordlock). Every statement runs with parameters on a connection of its own; Middle Tier aware; not cached.
	///A lock not marked for staleMinutes counts as free: TryTake removes it before it inserts, and GetHolder does not return it.</summary>
	public class RecordLocks {
		///<summary>The record type of Edit Claim's lock (the only one so far; the column takes others without a schema change).</summary>
		public const string TYPE_CLAIM="Claim";
		public const int RECORD_TYPE_LENGTH_MAX=32;
		public const int COMPUTER_NAME_LENGTH_MAX=255;

		///<summary>Takes the record's lock for this user at this computer. Returns null when it is now theirs (newly taken, or theirs already, as
		///after the program stopped at this computer and the same user opens the record again), else the holder. A holder not marked for
		///staleMinutes is removed first, so its record is free.</summary>
		public static RecordLock? TryTake(string recordType,long recordNum,long userNum,string computerName,int staleMinutes) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<RecordLock?>(MethodBase.GetCurrentMethod(),recordType,recordNum,userNum,computerName,staleMinutes);
			}
			Validate(recordType,recordNum);
			string computer=Bound(computerName,COMPUTER_NAME_LENGTH_MAX);
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				DeleteStale(mySqlConnection,recordType,recordNum,staleMinutes);
				using(MySqlCommand mySqlCommand=new MySqlCommand("INSERT IGNORE INTO forkrecordlock (RecordType,RecordNum,UserNum,ComputerName,"
					+"DateTimeTaken,DateTimeSeen) VALUES (@type,@num,@user,@computer,NOW(),NOW())",mySqlConnection))
				{
					AddKey(mySqlCommand,recordType,recordNum);
					mySqlCommand.Parameters.Add(new MySqlParameter("@user",userNum));
					mySqlCommand.Parameters.Add(new MySqlParameter("@computer",computer));
					if(mySqlCommand.ExecuteNonQuery()==1) {
						return null;
					}
				}
				RecordLock? recordLock=Select(mySqlConnection,recordType,recordNum);
				if(recordLock==null) {//given back between the insert and the select: try once more
					using(MySqlCommand mySqlCommand=new MySqlCommand("INSERT IGNORE INTO forkrecordlock (RecordType,RecordNum,UserNum,ComputerName,"
						+"DateTimeTaken,DateTimeSeen) VALUES (@type,@num,@user,@computer,NOW(),NOW())",mySqlConnection))
					{
						AddKey(mySqlCommand,recordType,recordNum);
						mySqlCommand.Parameters.Add(new MySqlParameter("@user",userNum));
						mySqlCommand.Parameters.Add(new MySqlParameter("@computer",computer));
						if(mySqlCommand.ExecuteNonQuery()==1) {
							return null;
						}
					}
					return Select(mySqlConnection,recordType,recordNum);
				}
				if(recordLock.IsHeldBy(userNum,computer)) {
					MarkSeen(mySqlConnection,recordType,recordNum,userNum,computer);
					return null;
				}
				return recordLock;
			}
		}

		///<summary>Marks the lock "still here". False when this user at this computer no longer holds it (released by hand, or freed as stale and
		///taken by someone else): the window turns read-only.</summary>
		public static bool KeepAlive(string recordType,long recordNum,long userNum,string computerName) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),recordType,recordNum,userNum,computerName);
			}
			Validate(recordType,recordNum);
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				return MarkSeen(mySqlConnection,recordType,recordNum,userNum,Bound(computerName,COMPUTER_NAME_LENGTH_MAX));
			}
		}

		///<summary>Gives the lock back, only when this user at this computer holds it (never someone else's).</summary>
		public static void Release(string recordType,long recordNum,long userNum,string computerName) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),recordType,recordNum,userNum,computerName);
				return;
			}
			Validate(recordType,recordNum);
			using(MySqlConnection mySqlConnection=OpenConnection())
			using(MySqlCommand mySqlCommand=new MySqlCommand("DELETE FROM forkrecordlock WHERE RecordType=@type AND RecordNum=@num AND UserNum=@user "
				+"AND ComputerName=@computer",mySqlConnection))
			{
				AddKey(mySqlCommand,recordType,recordNum);
				mySqlCommand.Parameters.Add(new MySqlParameter("@user",userNum));
				mySqlCommand.Parameters.Add(new MySqlParameter("@computer",Bound(computerName,COMPUTER_NAME_LENGTH_MAX)));
				mySqlCommand.ExecuteNonQuery();
			}
		}

		///<summary>Frees the lock whoever holds it (release by hand; the caller checks Security Admin and writes the security log). Returns the
		///lock that was freed, or null when there was none.</summary>
		public static RecordLock? ReleaseAny(string recordType,long recordNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<RecordLock?>(MethodBase.GetCurrentMethod(),recordType,recordNum);
			}
			Validate(recordType,recordNum);
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				RecordLock? recordLock=Select(mySqlConnection,recordType,recordNum);
				if(recordLock==null) {
					return null;
				}
				using(MySqlCommand mySqlCommand=new MySqlCommand("DELETE FROM forkrecordlock WHERE ForkRecordLockNum=@lockNum",mySqlConnection)) {
					mySqlCommand.Parameters.Add(new MySqlParameter("@lockNum",recordLock.ForkRecordLockNum));
					mySqlCommand.ExecuteNonQuery();
				}
				return recordLock;
			}
		}

		///<summary>The record's holder, or null when it is free (no row, or a row not marked for staleMinutes).</summary>
		public static RecordLock? GetHolder(string recordType,long recordNum,int staleMinutes) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<RecordLock?>(MethodBase.GetCurrentMethod(),recordType,recordNum,staleMinutes);
			}
			Validate(recordType,recordNum);
			using(MySqlConnection mySqlConnection=OpenConnection())
			using(MySqlCommand mySqlCommand=new MySqlCommand("SELECT * FROM forkrecordlock WHERE RecordType=@type AND RecordNum=@num "
				+"AND DateTimeSeen>=NOW()-INTERVAL @minutes MINUTE",mySqlConnection))
			{
				AddKey(mySqlCommand,recordType,recordNum);
				mySqlCommand.Parameters.Add(new MySqlParameter("@minutes",Math.Max(1,staleMinutes)));
				return Read(mySqlCommand);
			}
		}

		#region Helpers
		private static void Validate(string recordType,long recordNum) {
			if(string.IsNullOrEmpty(recordType) || recordType.Length>RECORD_TYPE_LENGTH_MAX || recordNum<=0) {
				throw new ArgumentException("A record lock names a record type of up to "+RECORD_TYPE_LENGTH_MAX+" characters and a record number.");
			}
		}

		private static void DeleteStale(MySqlConnection mySqlConnection,string recordType,long recordNum,int staleMinutes) {
			using(MySqlCommand mySqlCommand=new MySqlCommand("DELETE FROM forkrecordlock WHERE RecordType=@type AND RecordNum=@num "
				+"AND DateTimeSeen<NOW()-INTERVAL @minutes MINUTE",mySqlConnection))
			{
				AddKey(mySqlCommand,recordType,recordNum);
				mySqlCommand.Parameters.Add(new MySqlParameter("@minutes",Math.Max(1,staleMinutes)));
				mySqlCommand.ExecuteNonQuery();
			}
		}

		///<summary>True when the row of this holder exists (the connector counts found rows, so a mark within the same second counts).</summary>
		private static bool MarkSeen(MySqlConnection mySqlConnection,string recordType,long recordNum,long userNum,string computerName) {
			using(MySqlCommand mySqlCommand=new MySqlCommand("UPDATE forkrecordlock SET DateTimeSeen=NOW() WHERE RecordType=@type AND RecordNum=@num "
				+"AND UserNum=@user AND ComputerName=@computer",mySqlConnection))
			{
				AddKey(mySqlCommand,recordType,recordNum);
				mySqlCommand.Parameters.Add(new MySqlParameter("@user",userNum));
				mySqlCommand.Parameters.Add(new MySqlParameter("@computer",computerName));
				return mySqlCommand.ExecuteNonQuery()>0;
			}
		}

		private static void AddKey(MySqlCommand mySqlCommand,string recordType,long recordNum) {
			mySqlCommand.Parameters.Add(new MySqlParameter("@type",recordType));
			mySqlCommand.Parameters.Add(new MySqlParameter("@num",recordNum));
		}

		private static RecordLock? Select(MySqlConnection mySqlConnection,string recordType,long recordNum) {
			using(MySqlCommand mySqlCommand=new MySqlCommand("SELECT * FROM forkrecordlock WHERE RecordType=@type AND RecordNum=@num",mySqlConnection)) {
				AddKey(mySqlCommand,recordType,recordNum);
				return Read(mySqlCommand);
			}
		}

		private static RecordLock? Read(MySqlCommand mySqlCommand) {
			using(MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader()) {
				if(!mySqlDataReader.Read()) {
					return null;
				}
				return new RecordLock {
					ForkRecordLockNum=mySqlDataReader.GetInt64("ForkRecordLockNum"),
					RecordType=mySqlDataReader.GetString("RecordType"),
					RecordNum=mySqlDataReader.GetInt64("RecordNum"),
					UserNum=mySqlDataReader.GetInt64("UserNum"),
					ComputerName=mySqlDataReader.GetString("ComputerName"),
					DateTimeTaken=mySqlDataReader.GetDateTime("DateTimeTaken"),
					DateTimeSeen=mySqlDataReader.GetDateTime("DateTimeSeen"),
				};
			}
		}

		private static string Bound(string? text,int max) {
			string value=text??"";
			return value.Length>max ? value.Substring(0,max) : value;
		}

		///<summary>A connection of its own to the database this program uses.</summary>
		private static MySqlConnection OpenConnection() {
			MySqlConnection mySqlConnection=DbConnectionSecurity.NewMySqlConnection(DataConnection.GetCurrentConnectionString());
			try {
				mySqlConnection.Open();
			}
			catch(Exception) {
				mySqlConnection.Dispose();
				throw;
			}
			return mySqlConnection;
		}
		#endregion Helpers
	}

	///<summary>Edit Claim's lock (design 3.2): the claim type of RecordLocks, its setting and the words of the read-only band. The setting
	///"Edit Claim: free a claim held by a computer that stopped after ... minutes" is in Setup > Preferences, Account - Claim Receive; 5 by
	///default, 1 to 60.</summary>
	public static class ClaimEditLocks {
		public const string KEY_FREE_MINUTES="ClaimEditLockFreeMinutes";
		public const int FREE_MINUTES_DEFAULT=5;
		public const int FREE_MINUTES_MIN=1;
		public const int FREE_MINUTES_MAX=60;
		///<summary>How often an open Edit Claim marks its lock "still here", and a read-only one looks whether it was given back.</summary>
		public const int KEEP_ALIVE_SECONDS=60;
		public const string LOG_PREFIX="Account - Claim Receive preferences";

		///<summary>The setting's minutes, the default for a missing, blank, unreadable or out-of-range value. Never throws.</summary>
		public static int GetFreeMinutes() {
			Meth.NoCheckMiddleTierRole();
			try {
				string? value=ForkSettings.GetCachedOrDefault(KEY_FREE_MINUTES,FREE_MINUTES_DEFAULT.ToString(System.Globalization.CultureInfo.InvariantCulture));
				return ParseMinutes(value);
			}
			catch(Exception ex) {
				ex.DoNothing();
				return FREE_MINUTES_DEFAULT;
			}
		}

		///<summary>The minutes of a stored value; the default when it is not a whole number from 1 to 60.</summary>
		public static int ParseMinutes(string? value) {
			if(int.TryParse((value??"").Trim(),System.Globalization.NumberStyles.Integer,System.Globalization.CultureInfo.InvariantCulture,out int minutes)
				&& minutes>=FREE_MINUTES_MIN && minutes<=FREE_MINUTES_MAX)
			{
				return minutes;
			}
			return FREE_MINUTES_DEFAULT;
		}

		///<summary>Saves the setting (Setup; one security-log entry). True when it changed. Throws ArgumentOutOfRangeException outside 1 to 60.</summary>
		public static bool SaveFreeMinutes(int minutes) {
			Meth.NoCheckMiddleTierRole();
			if(minutes<FREE_MINUTES_MIN || minutes>FREE_MINUTES_MAX) {
				throw new ArgumentOutOfRangeException(nameof(minutes));
			}
			if(GetFreeMinutes()==minutes) {
				return false;
			}
			return ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=KEY_FREE_MINUTES,
				SettingValue=minutes.ToString(System.Globalization.CultureInfo.InvariantCulture) } },EnumPermType.Setup,LOG_PREFIX).Count>0;
		}

		///<summary>The read-only band while someone else holds the claim: "Being edited by Dana Devlin on FRONT-2 since 10:42. You can look; editing
		///waits until it is closed."</summary>
		public static string GetTextHeld(string userName,string computerName,DateTime dateTimeTaken) {
			return "Being edited by "+userName+" on "+computerName+" since "+dateTimeTaken.ToShortTimeString()
				+". You can look; editing waits until it is closed.";
		}

		///<summary>The band once the holder gave the claim back: "Dana Devlin closed the claim."</summary>
		public static string GetTextFreed(string userName) {
			return userName+" closed the claim.";
		}

		///<summary>The band of the holder's own window after a release by hand.</summary>
		public const string TEXT_LOST="Your hold on this claim was released by an administrator. The claim is read-only now; payments typed but not "
			+"saved stay on screen to copy.";

		///<summary>The security-log text of a release by hand.</summary>
		public static string GetLogTextReleased(long claimNum,string userNameHolder,string computerName) {
			return "Edit Claim lock released by hand: "+RecordReferenceText.Of(RecordKind.Claim,claimNum)+", held by "+userNameHolder+" on "+computerName+".";
		}
	}
}

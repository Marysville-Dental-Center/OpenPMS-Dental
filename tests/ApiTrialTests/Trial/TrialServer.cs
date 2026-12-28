// The databases of the trial: where they are, and what the harness refuses (docs/specs/api-trial.md, section 10).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using DataConnectionBase;
using MySqlConnector;

namespace ApiTrialTests {
	///<summary>One database: enough for a side's process to connect, and nothing secret (the trial's user is known).</summary>
	public sealed class TrialDatabaseAddress {
		public string Host { get; set; }="127.0.0.1";
		public int Port { get; set; }=3306;
		public string Name { get; set; }="";
		public string User { get; set; }="root";
		public string Password { get; set; }="";
		///<summary>What this side's openpms_trial_mark must hold: the settings name it for each side, and the two differ. "" for the harness's own scratch databases.</summary>
		public string Mark { get; set; }="";
		///<summary>TrialMail.HOST where the trial has a stand-in for the mail server, "" where it has none: what the database's e-mail addresses may name.</summary>
		public string MailHost { get; set; }="";

		public MySqlConnection Open(bool isDatabaseNamed=true) {
			TrialGuard.CheckAddress(Host);
			MySqlConnection mySqlConnection=new MySqlConnection(DevDbTls.Apply("Server="+Host+";Port="+Port.ToString(CultureInfo.InvariantCulture)+";User ID="+User+";Password="+Password
				+(isDatabaseNamed ? ";Database="+Name : "")+";Connection Timeout=15;Default Command Timeout=600;Allow User Variables=true"));
			mySqlConnection.Open();
			return mySqlConnection;
		}

		public TrialDatabaseAddress WithName(string name) {
			return new TrialDatabaseAddress { Host=Host,Port=Port,Name=name,User=User,Password=Password,MailHost=MailHost };
		}
	}

	///<summary>The trial must not go on: what it was given may not be a trial's.</summary>
	public sealed class TrialRefusedException:Exception {
		public TrialRefusedException(string message):base(message) {
		}
	}

	///<summary>The one place that decides whether something may be written to. Both sides' processes ask it, before they connect.</summary>
	public static class TrialGuard {
		public const string TABLE_START="openpms_trial_start";
		public const string TABLE_MARK="openpms_trial_mark";
		///<summary>Names of the databases the harness makes itself on the tests' MariaDB (ScratchPair).</summary>
		public const string PREFIX_SCRATCH="apitrial_";
		private const int PORT_OF_THE_TESTS=3306;

		///<summary>Only this computer: the name must lead to loopback addresses and to nothing else.</summary>
		public static void CheckAddress(string host) {
			IPAddress[] arrayAddresses;
			try {
				arrayAddresses=IPAddress.TryParse(host,out IPAddress? ipAddress) ? new[] { ipAddress } : Dns.GetHostAddresses(host);
			}
			catch(System.Net.Sockets.SocketException) {
				throw new TrialRefusedException("The trial's server "+host+" is not known.");
			}
			if(arrayAddresses.Length==0 || arrayAddresses.Any(x => !IPAddress.IsLoopback(x))) {
				throw new TrialRefusedException("The trial runs on this computer only: "+host+" is not a loopback address.");
			}
		}

		///<summary>A database may be written to when the harness made it itself, or when it has the start of a trial and the mark that the settings name for this side. Returns its
		///start as one text ("" for the harness's own).</summary>
		public static string CheckDatabase(TrialDatabaseAddress trialDatabaseAddress) {
			CheckAddress(trialDatabaseAddress.Host);
			if(trialDatabaseAddress.Port==PORT_OF_THE_TESTS) {
				if(!trialDatabaseAddress.Name.StartsWith(PREFIX_SCRATCH,StringComparison.Ordinal)) {
					throw new TrialRefusedException(trialDatabaseAddress.Name+" is on the port of the tests' MariaDB and is not one of the harness's own databases ("+PREFIX_SCRATCH+"...).");
				}
				return "";
			}
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
			return ReadStart(mySqlConnection,trialDatabaseAddress.Name,trialDatabaseAddress.Mark);
		}

		///<summary>mark: what the settings name for it, so that a client of one side can never write to the other unnoticed.</summary>
		public static string ReadStart(MySqlConnection mySqlConnection,string name,string mark) {
			string start=ReadOneRow(mySqlConnection,name,TABLE_START);
			string markRead=ReadOneRow(mySqlConnection,name,TABLE_MARK);
			if(mark=="" || markRead!=mark) {
				throw new TrialRefusedException(name+" is not the database the settings mean: its mark is "+markRead+", not "+(mark=="" ? "named" : mark)+".");
			}
			return start;
		}

		private static string ReadOneRow(MySqlConnection mySqlConnection,string name,string table) {
			List<string> listRows=new List<string>();
			try {
				using MySqlCommand mySqlCommand=new MySqlCommand("SELECT * FROM `"+table+"`",mySqlConnection);
				using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
				while(mySqlDataReader.Read()) {
					listRows.Add(string.Join("|",Enumerable.Range(0,mySqlDataReader.FieldCount).Select(x => Convert.ToString(mySqlDataReader.GetValue(x),CultureInfo.InvariantCulture))));
				}
			}
			catch(MySqlException ex) when(ex.ErrorCode==MySqlErrorCode.NoSuchTable) {
				throw new TrialRefusedException(name+" is not a trial's database: it has no "+table+".");
			}
			if(listRows.Count!=1) {
				throw new TrialRefusedException(name+" is not a trial's database: "+table+" has "+listRows.Count.ToString(CultureInfo.InvariantCulture)+" rows, not one.");
			}
			return listRows[0];
		}

		///<summary>Both databases, after each reset and before an area's first write: two different ones from the same start, and nothing in them can reach the outside.</summary>
		public static void CheckPair(TrialDatabaseAddress addressA,TrialDatabaseAddress addressB) {
			CheckMarks(addressA,addressB);
			CheckNothingGetsOut(addressA);
			CheckNothingGetsOut(addressB);
		}

		///<summary>Whether they are the trial's two databases. This is all that a reset asks before it: a connection that an action left on is what the reset takes away.</summary>
		public static void CheckMarks(TrialDatabaseAddress addressA,TrialDatabaseAddress addressB) {
			string startA=CheckDatabase(addressA);
			string startB=CheckDatabase(addressB);
			if(startA!=startB) {
				throw new TrialRefusedException("The two databases are not of the same start: "+startA+" and "+startB);
			}
			if(addressA.Mark!="" && addressA.Mark==addressB.Mark) {
				throw new TrialRefusedException("The two sides have one mark: "+addressA.Mark+". Nothing would tell them apart.");
			}
			if(addressA.Port==addressB.Port && string.Equals(addressA.Name,addressB.Name,StringComparison.OrdinalIgnoreCase)) {
				throw new TrialRefusedException("The direct side and the routed side are the same database: "+addressA.Name+".");
			}
		}

		///<summary>tools/ApiTrial/outside-connections.sql names what would connect this database to the outside.</summary>
		public static void CheckNothingGetsOut(TrialDatabaseAddress trialDatabaseAddress) {
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
			using(MySqlCommand mySqlCommand=new MySqlCommand("SET @trial_hl7='',@trial_mail=@mail",mySqlConnection)) {
				mySqlCommand.Parameters.AddWithValue("@mail",trialDatabaseAddress.MailHost);
				mySqlCommand.ExecuteNonQuery();
			}
			List<string> listNotOff=new List<string>();
			using(MySqlCommand mySqlCommand=new MySqlCommand(File.ReadAllText(RepoFile.Find("tools","ApiTrial","outside-connections.sql")),mySqlConnection))
			using(MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader()) {
				while(mySqlDataReader.Read()) {
					listNotOff.Add(mySqlDataReader.GetString(0));
				}
			}
			if(listNotOff.Count>0) {
				throw new TrialRefusedException("Nothing may get out of a trial, but "+trialDatabaseAddress.Name+" has: "+string.Join(", ",listNotOff));
			}
		}
	}
}

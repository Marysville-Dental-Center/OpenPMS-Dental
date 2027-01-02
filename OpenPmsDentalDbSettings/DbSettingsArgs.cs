// The connection settings tool's command-line switches (docs/specs/db-connection-security.md section 4.2).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;

namespace OpenPmsDentalDbSettings {
	///<summary>How the client authenticates: the switches' choice, or Unchanged to keep the mode of the current settings.</summary>
	public enum DbSettingsAuth {
		Unchanged,
		Certificate,
		Password,
	}

	///<summary>A failure of the tool with its exit code (DbSettingsRunner.EXIT_*). The message is for the user and the log, and never contains a
	///secret: the values of switches named like a password are never repeated.</summary>
	public class DbSettingsException:Exception {
		public int ExitCode { get; private set; }

		public DbSettingsException(int exitCode,string message):base(message) {
			ExitCode=exitCode;
		}
	}

	///<summary>The parsed switches. Names are case-insensitive, "/name=value" or "-name=value"; the value may be in double quotes. A value
	///switch that is not given is null. Secrets are never accepted on the command line: they come from /secretsfile or /prompt.</summary>
	public class DbSettingsArgs {
		public string Server;
		public string Database;
		public string User;
		///<summary>The office CA certificate file to copy in.</summary>
		public string CaFile;
		///<summary>CA-GPO: /ca=grouppolicy, use the root certificates Group Policy gives this computer instead of a CA file (removes SslCa).
		///</summary>
		public bool IsCaGroupPolicy;
		///<summary>A client certificate (.pfx) to import.</summary>
		public string PfxFile;
		///<summary>A client certificate already in LocalMachine\My, normalized (upper-case hex).</summary>
		public string Thumbprint;
		public DbSettingsAuth Auth=DbSettingsAuth.Unchanged;
		///<summary>A file with the lines PfxPassword=... and DbPassword=... (DbSettingsSecrets). Read, never written or deleted.</summary>
		public string SecretsFile;
		///<summary>A file the result line is appended to.</summary>
		public string LogFile;
		public bool IsSilent;
		public bool IsPrompt;
		public bool IsCheck;
		public bool IsTest;
		public bool IsHelp;
		///<summary>/apiaddress=: the OpenPMS API's address (host[:port], normalized), or null. Package API-0. With /silent it is saved on its own;
		///without, the window opens with it in its OpenPMS API section (API-0b, as setup passes its connection page's address).</summary>
		public string ApiAddress;
		///<summary>/apioff: remove the OpenPMS API's address (with /silent), or open the window with none.</summary>
		public bool IsApiOff;
		///<summary>NO-DB-PAGES: /removedatabase: takes the old database connection out of the settings and keeps the certificates. Every other save of the certificates does so too.</summary>
		public bool IsDatabaseRemoved;
		///<summary>MOVE-PRACTICE: /keepold: a save that takes the old database connection out keeps it for the way back (OldConnection).</summary>
		public bool IsOldKept;
		///<summary>/forgetold: deletes what /keepold kept, when its time is over.</summary>
		public bool IsOldForgotten;
		///<summary>/goback: the first step of connect.cmd /back.</summary>
		public bool IsGoingBack;

		///<summary>PUBLIC-INSTALL (docs/specs/public-install.md, section 3): /connect: connects this computer with the server of a workstations' folder (ConnectRun): everything is asked first, and nothing is changed
		///unless the server is right.</summary>
		public bool IsConnect;
		///<summary>/connectother: the same, also when this computer is connected with the server of another authority.</summary>
		public bool IsConnectOther;
		///<summary>PUBLIC-INSTALL (docs/specs/public-install.md, section 1): /replaces=: a program folder. The tool only looks whether its own version may take the place of the program there (ReplaceCheck).</summary>
		public string FolderReplaced;
		///<summary>/level=: with /replaces=: what the practice's database must have been brought to, ten digits.</summary>
		public string LevelNeeded;

		private static readonly string[] _arrayValueSwitches={ "server","database","user","ca","pfx","thumbprint","auth","secretsfile","log","apiaddress","replaces","level" };
		private static readonly string[] _arrayFlagSwitches={ "silent","prompt","check","test","help","?","apioff","removedatabase","connect","connectother","keepold","forgetold","goback" };
		///<summary>Names that would put a secret on the command line. Refused, and their values are never repeated.</summary>
		private static readonly string[] _arraySecretSwitches={ "password","pass","pwd","dbpassword","dbpass","pfxpassword","pfxpass","secret" };

		///<summary>True when any switch that changes the settings was given.</summary>
		///<summary>CA-GPO: the value of /ca= that means the root certificates Group Policy gives this computer, not a file.</summary>
		public const string CA_GROUP_POLICY="grouppolicy";

		public bool HasChanges {
			get {
				return Server!=null || Database!=null || User!=null || CaFile!=null || IsCaGroupPolicy || PfxFile!=null || Thumbprint!=null
					|| Auth!=DbSettingsAuth.Unchanged || IsDatabaseRemoved;
			}
		}

		///<summary>NO-DB-PAGES: why the tool does nothing with these switches: one of them is for the connection to the database, which a computer no longer has. "" for none.</summary>
		public string GetDatabaseSwitchProblem() {
			string name=Server!=null ? "server" : Database!=null ? "database" : User!=null ? "user" : Auth==DbSettingsAuth.Password ? "auth" : "";
			return name=="" ? "" : "The switch /"+name+"= is no longer used: the program works through the OpenPMS API and has no connection to the database. Give the API's address (/apiaddress=), the office CA (/ca=) "
				+"and this computer's certificate (/pfx= or /thumbprint=).";
		}

		///<summary>The usage text the tool shows for /help.</summary>
		public static string Usage() {
			return "OpenPmsDentalDbSettings.exe [switches]\r\n"
				+"Without /silent the window opens, filled from FreeDentalConfig.xml and the switches.\r\n\r\n"
				+"/apiaddress=<host[:port]>  the OpenPMS API's address  /apioff  removes it (with /silent alone)\r\n"
				+"/ca=<office CA certificate file>  or  /ca=grouppolicy (the root certificates Group Policy gives this computer)\r\n"
				+"/pfx=<client certificate .pfx to import>  or  /thumbprint=<certificate in LocalMachine\\My>\r\n"
				+"/secretsfile=<file with a PfxPassword=... line; the caller deletes it>\r\n"
				+"/prompt  ask for the certificate file's password\r\n"
				+"/removedatabase  take the database connection of a version before out of the settings, which every save of a certificate does too\r\n"
				+"/keepold  with a save that takes that connection out: keep it for the way back, readable by administrators only, for 30 days or until the next release\r\n"
				+"/silent /forgetold  delete what was kept, when its time is over; /silent /goback  the first step of connect.cmd /back\r\n"
				+"/silent  no window; /test  with /silent: the address is saved only when the server answers there and its certificate fits (exit code 4 otherwise)\r\n"
				+"/check  only check whether the address, the certificate and the office CA are there (exit code 0 or 5)\r\n"
				+"/connect  with /silent /apiaddress= /ca= /pfx= /secretsfile=: ask the server first, and change nothing unless it is right; /connectother  also when this computer is connected with another practice's server\r\n"
				+"/replaces=<program folder> /level=<database step>  only look whether this version may take the place of the program there (exit code 0 or 7)\r\n"
				+"/log=<file>  append the result\r\n\r\n"
				+"Exit codes: 0 done, 1 bad switches, 2 invalid value, 3 writing failed, 4 connection test failed, 5 refused by the rule, 6 cancelled, 7 may not replace, 8 done, but read the message, 9 connected with another server.";
		}

		///<summary>Parses the switches. Throws DbSettingsException (exit code 1) for an unknown, repeated or secret switch, a bad value or a bad
		///combination.</summary>
		public static DbSettingsArgs Parse(string[] arrayArgs) {
			DbSettingsArgs dbSettingsArgs=new DbSettingsArgs();
			HashSet<string> hashSetSeen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			string[] arrayArgsAll=arrayArgs??new string[0];
			for(int i=0;i<arrayArgsAll.Length;i++) {
				string arg=arrayArgsAll[i];
				if(string.IsNullOrWhiteSpace(arg)) {
					continue;
				}
				string text=arg.Trim();
				if(text[0]!='/' && text[0]!='-') {
					//Never repeated: it could be a secret typed in the wrong place.
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"Argument "+(i+1)+" is not a switch. Switches start with /.");
				}
				text=text.Substring(1);
				string name=text;
				string value=null;
				int indexEquals=text.IndexOf('=');
				if(indexEquals>=0) {
					name=text.Substring(0,indexEquals);
					value=Unquote(text.Substring(indexEquals+1));
				}
				name=name.Trim().ToLowerInvariant();
				if(_arraySecretSwitches.Contains(name)) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"Secrets are not accepted on the command line (/"+name
						+"). Put them in a file named by /secretsfile=, or use /prompt.");
				}
				bool isValueSwitch=_arrayValueSwitches.Contains(name);
				bool isFlagSwitch=_arrayFlagSwitches.Contains(name);
				if(!isValueSwitch && !isFlagSwitch) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"Unknown switch: /"+name+".");
				}
				if(!hashSetSeen.Add(name)) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"The switch /"+name+" is given twice.");
				}
				if(isFlagSwitch) {
					if(value!=null) {
						throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"The switch /"+name+" takes no value.");
					}
					SetFlag(dbSettingsArgs,name);
					continue;
				}
				if(string.IsNullOrWhiteSpace(value)) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"The switch /"+name+" needs a value: /"+name+"=...");
				}
				SetValue(dbSettingsArgs,name,value.Trim());
			}
			CheckCombination(dbSettingsArgs);
			return dbSettingsArgs;
		}

		private static void SetFlag(DbSettingsArgs dbSettingsArgs,string name) {
			switch(name) {
				case "silent":
					dbSettingsArgs.IsSilent=true;
					break;
				case "prompt":
					dbSettingsArgs.IsPrompt=true;
					break;
				case "check":
					dbSettingsArgs.IsCheck=true;
					break;
				case "test":
					dbSettingsArgs.IsTest=true;
					break;
				case "apioff":
					dbSettingsArgs.IsApiOff=true;
					break;
				case "removedatabase":
					dbSettingsArgs.IsDatabaseRemoved=true;
					break;
				case "keepold":
					dbSettingsArgs.IsOldKept=true;
					break;
				case "forgetold":
					dbSettingsArgs.IsOldForgotten=true;
					break;
				case "goback":
					dbSettingsArgs.IsGoingBack=true;
					break;
				case "connectother":
					dbSettingsArgs.IsConnectOther=true;
					dbSettingsArgs.IsConnect=true;
					break;
				case "connect":
					dbSettingsArgs.IsConnect=true;
					break;
				default://help, ?
					dbSettingsArgs.IsHelp=true;
					break;
			}
		}

		private static void SetValue(DbSettingsArgs dbSettingsArgs,string name,string value) {
			switch(name) {
				case "server":
					CheckValue("The server",value,isDatabase:false,isServer:true);
					dbSettingsArgs.Server=value;
					break;
				case "database":
					CheckValue("The database",value,isDatabase:true,isServer:false);
					dbSettingsArgs.Database=value;
					break;
				case "user":
					CheckValue("The user",value,isDatabase:false,isServer:false);
					dbSettingsArgs.User=value;
					break;
				case "ca":
					if(string.Equals(value?.Trim(),CA_GROUP_POLICY,StringComparison.OrdinalIgnoreCase)) {
						dbSettingsArgs.IsCaGroupPolicy=true;
						dbSettingsArgs.CaFile=null;
					}
					else {
						dbSettingsArgs.CaFile=value;
						dbSettingsArgs.IsCaGroupPolicy=false;
					}
					break;
				case "pfx":
					dbSettingsArgs.PfxFile=value;
					break;
				case "thumbprint":
					string thumbprint=DbConnectionConfig.NormalizeThumbprint(value);
					if(thumbprint.Length!=40) {
						throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"The thumbprint must be 40 hexadecimal digits (SHA-1).");
					}
					dbSettingsArgs.Thumbprint=thumbprint;
					break;
				case "auth":
					if(value.Equals("certificate",StringComparison.OrdinalIgnoreCase) || value.Equals("cert",StringComparison.OrdinalIgnoreCase)) {
						dbSettingsArgs.Auth=DbSettingsAuth.Certificate;
					}
					else if(value.Equals("password",StringComparison.OrdinalIgnoreCase)) {
						dbSettingsArgs.Auth=DbSettingsAuth.Password;
					}
					else {
						throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"/auth must be certificate or password.");
					}
					break;
				case "secretsfile":
					dbSettingsArgs.SecretsFile=value;
					break;
				case "log":
					dbSettingsArgs.LogFile=value;
					break;
				case "replaces":
					dbSettingsArgs.FolderReplaced=value;
					break;
				case "level":
					if(value.Length!=10 || value.Any(x => x<'0' || x>'9')) {
						throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"/level must be ten digits.");
					}
					dbSettingsArgs.LevelNeeded=value;
					break;
				case "apiaddress":
					string problem=ApiConnectionConfig.GetAddressProblem(value,out _,out _);
					if(problem!="") {
						throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_VALUE,"/apiaddress: "+problem);
					}
					dbSettingsArgs.ApiAddress=ApiConnectionConfig.Normalize(value);
					break;
			}
		}

		private static void CheckCombination(DbSettingsArgs dbSettingsArgs) {
			if(dbSettingsArgs.IsOldForgotten || dbSettingsArgs.IsGoingBack) {
				if(!dbSettingsArgs.IsSilent || dbSettingsArgs.IsOldForgotten==dbSettingsArgs.IsGoingBack || dbSettingsArgs.HasChanges || dbSettingsArgs.IsOldKept || dbSettingsArgs.IsConnect || dbSettingsArgs.IsPrompt || dbSettingsArgs.IsTest
					|| dbSettingsArgs.IsCheck || dbSettingsArgs.IsApiOff || dbSettingsArgs.ApiAddress!=null || dbSettingsArgs.SecretsFile!=null || dbSettingsArgs.FolderReplaced!=null || dbSettingsArgs.LevelNeeded!=null)
				{
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"/forgetold and /goback each go with /silent and /log only.");
				}
				return;
			}
			if(dbSettingsArgs.IsOldKept && (dbSettingsArgs.IsCheck || dbSettingsArgs.FolderReplaced!=null)) {
				throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"/keepold goes with a save only.");
			}
			if(dbSettingsArgs.IsConnect && (!dbSettingsArgs.IsSilent || dbSettingsArgs.ApiAddress==null || dbSettingsArgs.CaFile==null || dbSettingsArgs.PfxFile==null || dbSettingsArgs.SecretsFile==null || dbSettingsArgs.IsPrompt
				|| dbSettingsArgs.IsTest || dbSettingsArgs.IsCheck || dbSettingsArgs.IsDatabaseRemoved || dbSettingsArgs.Thumbprint!=null || dbSettingsArgs.FolderReplaced!=null))
			{
				throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"/connect and /connectother go with /silent, /apiaddress=, a file in /ca=, /pfx= and /secretsfile=, and with /log only.");
			}
			if(dbSettingsArgs.FolderReplaced!=null || dbSettingsArgs.LevelNeeded!=null) {
				if(dbSettingsArgs.FolderReplaced==null || dbSettingsArgs.LevelNeeded==null || dbSettingsArgs.IsSilent || dbSettingsArgs.IsTest || dbSettingsArgs.IsCheck || dbSettingsArgs.IsApiOff || dbSettingsArgs.IsDatabaseRemoved
					|| (dbSettingsArgs.PfxFile!=null && dbSettingsArgs.Thumbprint!=null) || dbSettingsArgs.GetDatabaseSwitchProblem()!="")
				{
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"/replaces= and /level= go together, and with /apiaddress=, /ca=, /pfx= or /thumbprint=, /secretsfile=, /prompt and /log only.");
				}
				return;
			}
			//API-0: the OpenPMS API's address is saved on its own, silently. API-0b (docs/specs/openpms-api-mode.md, section 3.9): with /log too (only
			//setup and administrators start the tool, which needs administrator rights; the program no longer starts it), and without /silent it fills
			//the window's OpenPMS API section, beside the database switches.
			if(dbSettingsArgs.ApiAddress!=null || dbSettingsArgs.IsApiOff) {
				if(dbSettingsArgs.ApiAddress!=null && dbSettingsArgs.IsApiOff) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"Give /apiaddress= or /apioff, not both.");
				}
				if(dbSettingsArgs.IsCheck) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"/check changes nothing and takes only /log.");
				}
				if(dbSettingsArgs.IsSilent) {
					bool hasSecrets=dbSettingsArgs.IsPrompt || dbSettingsArgs.SecretsFile!=null;
					if(dbSettingsArgs.IsApiOff && (dbSettingsArgs.HasChanges || hasSecrets || dbSettingsArgs.IsTest)) {
						throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"With /silent, /apioff goes alone (and with /log).");
					}
					//NO-DB-PAGES: the certificates and the address in one run. The secrets are the .pfx's.
					if(dbSettingsArgs.Server!=null || dbSettingsArgs.Database!=null || dbSettingsArgs.User!=null || dbSettingsArgs.Auth==DbSettingsAuth.Password || (hasSecrets && dbSettingsArgs.PfxFile==null)) {
						throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"With /silent, /apiaddress= goes with /ca=, /pfx= or /thumbprint=, /removedatabase, /test and /log; /secretsfile= and /prompt only with "
							+"/pfx=.");
					}
				}
			}
			if(dbSettingsArgs.PfxFile!=null && dbSettingsArgs.Thumbprint!=null) {
				throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"Give /pfx or /thumbprint, not both.");
			}
			if((dbSettingsArgs.PfxFile!=null || dbSettingsArgs.Thumbprint!=null)) {
				if(dbSettingsArgs.Auth==DbSettingsAuth.Password) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"/auth=password does not go with /pfx or /thumbprint.");
				}
				dbSettingsArgs.Auth=DbSettingsAuth.Certificate;
			}
			if(dbSettingsArgs.IsCheck && (dbSettingsArgs.HasChanges || dbSettingsArgs.IsSilent || dbSettingsArgs.IsPrompt || dbSettingsArgs.IsTest
				|| dbSettingsArgs.SecretsFile!=null))
			{
				throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"/check changes nothing and takes only /log.");
			}
			if(dbSettingsArgs.IsTest && !dbSettingsArgs.IsSilent) {
				throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_ARGS,"/test goes with /silent (the window has its own Test connection button).");
			}
		}

		///<summary>Returns when value may go into the connection settings, as the installer checks it; throws DbSettingsException otherwise.
		///</summary>
		public static void CheckValue(string caption,string value,bool isDatabase,bool isServer) {
			if(string.IsNullOrEmpty(value)) {
				throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_VALUE,caption+" is empty.");
			}
			foreach(char c in value) {
				if(c<32 || c==';' || c==' ' || c=='"' || (isServer && c==',')) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_VALUE,caption+" may not contain spaces, semicolons, quotes or control characters"
						+(isServer ? " (or a list of servers)." : "."));
				}
				if(isDatabase && !(char.IsLetterOrDigit(c) && c<128 || c=='_' || c=='$' || c=='-')) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_VALUE,caption+" may contain only letters, digits, _, $ and -.");
				}
			}
		}

		///<summary>The value without one pair of surrounding double quotes.</summary>
		private static string Unquote(string value) {
			if(value.Length>=2 && value[0]=='"' && value[value.Length-1]=='"') {
				return value.Substring(1,value.Length-2);
			}
			return value;
		}
	}
}

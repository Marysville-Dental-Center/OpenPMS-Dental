using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>The three preferences that domain login reads.</summary>
	public class DomainLoginSettings {
		public bool IsEnabled;
		///<summary>The DomainLoginPath preference, for example "LDAP://DC=example,DC=local".</summary>
		public string LdapPath="";
		///<summary>The DomainObjectGuid preference. Blank until a user with SecurityAdmin is signed in after the first domain login; until then the
		///one this computer found (DomainGuid).</summary>
		public string DomainObjectGuid="";

		///<summary>Domain login is turned on and has a path.</summary>
		public bool IsUsable {
			get { return IsEnabled && !string.IsNullOrWhiteSpace(LdapPath); }
		}

		public static DomainLoginSettings FromPrefs() {
			return new DomainLoginSettings {
				IsEnabled=DomainLogin.IsSwitchedOn(),
				LdapPath=PrefC.GetString(PrefName.DomainLoginPath),
				DomainObjectGuid=DomainGuid.Get(),
			};
		}
	}

	///<summary>What saving another path of the practice's domain would do, while people sign in with Windows accounts only.</summary>
	public class DomainPathCheck {
		///<summary>Why it can't be saved, "" when it can.</summary>
		public string Refusal="";
		///<summary>The identifier to store with the path; null when the path is not a new one and the stored identifier stays.</summary>
		public string DomainObjectGuid=null;
		///<summary>The users' links are to another domain, or to another part of it, than the one at the path.</summary>
		public bool IsOtherDomain=false;
	}

	public enum DomainSwitchStatus {
		///<summary>The domain accepted the credentials and at least one Open Dental user is linked to the account. See ListUserods.</summary>
		Success,
		///<summary>Domain login is off, or has no path.</summary>
		NotEnabled,
		///<summary>Blank name or password, or the domain says that one of them is wrong.</summary>
		InvalidCredentials,
		///<summary>No non-hidden Open Dental user is linked to that domain account. The domain was not asked, and the person gets the same text as for InvalidCredentials.</summary>
		NoLinkedUser,
		///<summary>Every Open Dental user linked to the account is locked by failed log on attempts.</summary>
		LockedOut,
		///<summary>The domain could not be reached or the path is not a domain path.</summary>
		DirectoryError,
		///<summary>The domain says why this account cannot sign in now, although nobody typed anything wrong: see DomainSwitchResult.Answer.</summary>
		RefusedByWindows,
	}

	///<summary>What a change-user prompt gets back from a domain log on.</summary>
	public class DomainSwitchResult {
		public DomainSwitchStatus Status;
		///<summary>What the domain said, when it was asked; else null.</summary>
		public DirectoryAnswer? Answer;
		///<summary>The Open Dental users the domain account maps to, without hidden or locked users. More than one means the caller shows a pick list.</summary>
		public List<Userod> ListUserods=new List<Userod>();
		///<summary>The userod.DomainUser value that was looked up: "{DomainObjectGuid}\{account}".</summary>
		public string DomainUser="";
		///<summary>Set when the DomainObjectGuid preference was blank and the guid was read from the directory. The caller gives it to
		///DomainGuid, as startup does.</summary>
		public string DomainObjectGuidDiscovered="";
		///<summary>Text to show the user when Status is not Success.</summary>
		public string Message="";

		public bool IsSuccess {
			get { return Status==DomainSwitchStatus.Success; }
		}
	}

	///<summary>Domain (Active Directory) log on, shared by program start and the change-user prompts (procedure notes, group notes, sheet and
	///treatment plan signature boxes, ortho chart). The change-user prompts accept a domain account name and password, check them against the
	///domain at DomainLoginPath, and map the account to Open Dental users through userod.DomainUser. The password is never stored or logged.
	///Failed attempts count toward the same lockout as Open Dental passwords (5 failures within 5 minutes).</summary>
	public static class DomainLogin {
		///<summary>Replaced by tests. Null means the real Active Directory.</summary>
		public static IDomainDirectory Directory=null;

		///<summary>Whether people sign in with Windows accounts only, and no password of the program and no badge without a linked account signs anybody in (docs/specs/api-reads.md, section 8; owner,
		///2026-12-27). Tests turn it on with FuncIsWindowsAccountsOnlyOverride; without it a test has the way of before, as with the areas (ApiRouting.AreasReadInThisBuildOverride).</summary>
		public static bool IsWindowsAccountsOnly {
			get { return FuncIsWindowsAccountsOnlyOverride?.Invoke()??(IsWindowsAccountsOnlyOfRelease && Api.ApiRouting.AreasReadInThisBuildOverride==null); }
		}

		///<summary>The one switch for all of it, on in this build.</summary>
		public static bool IsWindowsAccountsOnlyOfRelease => true;

		///<summary>Tests only.</summary>
		public static Func<bool> FuncIsWindowsAccountsOnlyOverride=null;

		private static IDomainDirectory GetDirectory(IDomainDirectory directory) {
			return directory??Directory??new ActiveDirectoryDomainDirectory();
		}

		///<summary>For a caller that asks something itself: the practice's domain, or the tests'.</summary>
		public static IDomainDirectory GetDirectory() {
			return GetDirectory(null);
		}

		///<summary>The switch in Global Security Settings. With Windows accounts only there is no other way to sign in, so it is always on.</summary>
		public static bool IsSwitchedOn() {
			return IsWindowsAccountsOnly || PrefC.GetBool(PrefName.DomainLoginEnabled);
		}

		///<summary>For Global Security Settings with Windows accounts only: nobody gets in without the domain, so a path that leads to none is refused, and one to another domain is told apart. Asks the
		///domain, unless the path is the stored one.</summary>
		public static DomainPathCheck CheckPath(string ldapPath,IDomainDirectory directory=null) {
			Meth.NoCheckMiddleTierRole();
			DomainPathCheck domainPathCheck=new DomainPathCheck();
			ldapPath=(ldapPath??"").Trim();
			if(ldapPath==PrefC.GetString(PrefName.DomainLoginPath).Trim()) {
				return domainPathCheck;
			}
			if(ldapPath=="") {
				domainPathCheck.Refusal=Lans.g("DomainLogin","The domain path can't be empty: everybody signs in with a Windows account of this domain.");
				return domainPathCheck;
			}
			string problem="";
			try {
				domainPathCheck.DomainObjectGuid=GetDirectory(directory).GetDomainObjectGuid(ldapPath);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the interfaces of Windows throw many kinds for a server that is away
				problem=ex.Message;
			}
			if(string.IsNullOrWhiteSpace(domainPathCheck.DomainObjectGuid)) {
				domainPathCheck.DomainObjectGuid=null;
				domainPathCheck.Refusal=(Lans.g("DomainLogin","No domain answers at this path, so it is not saved: nobody could sign in with it.")+"\r\n\r\n"+problem).Trim();
				return domainPathCheck;
			}
			string domainObjectGuidStored=DomainGuid.Get();
			domainPathCheck.IsOtherDomain=!string.IsNullOrWhiteSpace(domainObjectGuidStored)
				&& !string.Equals(domainObjectGuidStored,domainPathCheck.DomainObjectGuid,StringComparison.OrdinalIgnoreCase);
			return domainPathCheck;
		}

		///<summary>True when domain login is on and has a path. The log on window shows its domain option only then.</summary>
		public static bool IsEnabled() {
			return SignInSource.Get().GetDomainSettings().IsUsable;
		}

		///<summary>Open Dental's preference row of the switch for domain login in the change-user prompts of signature boxes (ODOPTS; Open Dental
		///25.3.48 has it): 1 = those prompts offer domain login while domain login is on, 0 = they ask for the program's own password only. Read and
		///written by name outside PrefName, so the office's value carries over. A missing row reads as on, the behaviour of 25.2, which added domain
		///login to these prompts (INFERRED; Open Dental's default is not public). docs/port-notes/ODOPTS.md.</summary>
		public const string PREF_FOR_SIG_BOXES="DomainLoginForSigBoxes";

		///<summary>The switch for signature boxes as stored (on when the row is missing), whether or not domain login itself is on.</summary>
		public static bool IsForSigBoxesSettingOn() {
			return OdOptions.GetBool(PREF_FOR_SIG_BOXES,defaultValue:true);
		}

		///<summary>Saves the switch for signature boxes and updates this workstation's cache. Returns true if the stored value changed; the caller
		///signals InvalidType.Prefs and makes the security log entry.</summary>
		public static bool SetForSigBoxesSetting(bool isOn) {
			return OdOptions.SetBool(PREF_FOR_SIG_BOXES,isOn,defaultValue:true);
		}

		///<summary>Whether a change-user prompt offers domain login. Every prompt needs domain login on with a path; the prompt of a signature box
		///(procedure notes, group notes, sheets, treatment plan signing, the ortho chart) also needs the switch for signature boxes. The other
		///change-user prompts (a task's From User) are not signature boxes and keep offering it whenever domain login is on.</summary>
		public static bool IsOfferedInChangeUser(bool isSigBox,bool isDomainLoginUsable,bool isForSigBoxesOn) {
			if(!isDomainLoginUsable) {
				return false;
			}
			return !isSigBox || isForSigBoxesOn;
		}

		///<summary>IsOfferedInChangeUser from the preferences.</summary>
		public static bool IsOfferedInChangeUser(bool isSigBox) {
			return IsOfferedInChangeUser(isSigBox,IsEnabled(),IsWindowsAccountsOnly || IsForSigBoxesSettingOn());
		}

		///<summary>Reduces what the user typed to the bare account name: "EXAMPLE\jsmith" and "jsmith@example.local" both become "jsmith".</summary>
		public static string NormalizeAccountName(string typed) {
			string account=(typed??"").Trim();
			int idxSlash=account.LastIndexOf('\\');
			if(idxSlash>=0) {
				account=account.Substring(idxSlash+1);
			}
			int idxAt=account.IndexOf('@');
			if(idxAt>=0) {
				account=account.Substring(0,idxAt);
			}
			return account.Trim();
		}

		///<summary>The userod.DomainUser value for an account: "{DomainObjectGuid}\{account}", the format FormUserEdit stores and startup matches. "" without an account: no link.</summary>
		public static string BuildDomainUser(string domainObjectGuid,string accountName) {
			return string.IsNullOrWhiteSpace(accountName) ? "" : (domainObjectGuid??"")+"\\"+accountName;
		}

		///<summary>The account name in a userod.DomainUser, "" for a user who is linked to no account. A row can hold the domain's identifier without a name: "None" was stored like that.</summary>
		public static string GetAccountName(string domainUser) {
			string text=domainUser??"";
			return text.Substring(text.LastIndexOf('\\')+1).Trim();
		}

		///<summary>Whether a userod.DomainUser is a link to a Windows account.</summary>
		public static bool IsLinked(string domainUser) {
			return GetAccountName(domainUser)!="";
		}

		///<summary>Whether a userod.DomainUser is a link to an account of the practice's own domain, by the identifier that is stored for it. While none is stored, any link is taken for one.</summary>
		public static bool IsOfPracticeDomain(string domainUser) {
			string domainObjectGuid=SignInSource.Get().GetDomainSettings().DomainObjectGuid;
			return IsLinked(domainUser)
				&& (string.IsNullOrWhiteSpace(domainObjectGuid) || string.Equals(domainUser.Trim(),BuildDomainUser(domainObjectGuid,GetAccountName(domainUser)),StringComparison.OrdinalIgnoreCase));
		}

		///<summary>The userod.DomainUser value program start signs in without asking for a password, or "" for the log-on window: always the Windows user who
		///runs the program (windowsUserName), and only when their domain (defaultNamingContext) is the domain at the domain login path (distinguishedName).
		///domainUserFromCmd is the command line's DomainUser, which the Central Manager passes with the user signed in there: it signs in only when it names
		///that same Windows user, under the guid of the domain login path (domainGuid); another one gets the log-on window. Without it, the stored guid
		///(domainGuidPref) must be that of the path.</summary>
		public static string GetStartupDomainUser(string domainUserFromCmd,string windowsUserName,string distinguishedName,string defaultNamingContext,
			string domainGuid,string domainGuidPref)
		{
			Meth.NoCheckMiddleTierRole();
			string domain=GetDomainOfName(defaultNamingContext);
			if(string.IsNullOrEmpty(windowsUserName) || string.IsNullOrEmpty(domainGuid) || domain=="" || GetDomainOfName(distinguishedName)!=domain) {
				return "";
			}
			string domainUser=BuildDomainUser(domainGuid,windowsUserName);
			if(string.IsNullOrEmpty(domainUserFromCmd)) {
				return domainGuid==domainGuidPref ? domainUser : "";
			}
			return string.Equals(domainUserFromCmd,domainUser,StringComparison.OrdinalIgnoreCase) ? domainUser : "";
		}

		///<summary>The users whom program start signs in without asking, by UserNum: those linked to the Windows user who runs the program (GetStartupDomainUser), when the domain says that this account is
		///active (SIGNIN-1; docs/specs/api-reads.md, 8.1). Empty for the log-on window. Throws when the domain cannot be reached. windowsUserName: Environment.UserName. actionTellWhy: gets, for the log, which step
		///ended it and why whenever nobody is given, also before it throws: states and kinds of exceptions, never a name.</summary>
		public static SerializableDictionary<long,string> GetStartupUsers(string domainUserFromCmd,string windowsUserName,IDomainDirectory directory=null,Action<string> actionTellWhy=null) {
			Meth.NoCheckMiddleTierRole();
			string step="the practice's domain settings";
			try {
				IDomainDirectory domainDirectory=GetDirectory(directory);
				ISignInSource signInSource=SignInSource.Get();
				string ldapPath=signInSource.GetDomainSettings().LdapPath;
				step="the name of the domain at the login path";
				string distinguishedName=domainDirectory.GetDistinguishedName(ldapPath);
				step="the identifier of the domain at the login path";
				string domainGuid=domainDirectory.GetDomainObjectGuid(ldapPath);
				step="the stored identifier of the domain";
				//Domain login may have been set up before the domain's ObjectGuid was recorded: it is then stored once a user with SecurityAdmin is signed in.
				string domainGuidPref=signInSource.TakeDomainGuid(domainGuid);
				step="the domain of the Windows user";
				string defaultNamingContext=domainDirectory.GetDefaultNamingContext();
				string domainUser=GetStartupDomainUser(domainUserFromCmd,windowsUserName,distinguishedName,defaultNamingContext,domainGuid,domainGuidPref);
				if(domainUser=="") {
					actionTellWhy?.Invoke(GetWhyNoStartupDomainUser(domainUserFromCmd,windowsUserName,distinguishedName,defaultNamingContext,domainGuid,domainGuidPref));
					return new SerializableDictionary<long,string>();
				}
				step="the users of the Windows account";
				SerializableDictionary<long,string> dictUserNamesByNum=signInSource.GetUsersOfAccount(domainUser).ToSerializableDictionary(x => x.UserNum,x => x.UserName);
				if(dictUserNamesByNum.Count==0) {
					actionTellWhy?.Invoke("the Windows account is linked to no user");
					return dictUserNamesByNum;
				}
				step="the state of the Windows account";
				DirectoryAccountState directoryAccountState=WindowsAccountCheck.GetState(domainDirectory,ldapPath,windowsUserName,out string problem);
				if(directoryAccountState!=DirectoryAccountState.Active) {
					actionTellWhy?.Invoke(step+" is "+directoryAccountState+(problem=="" ? "" : ": "+problem));
					Logger.LogToPath("Domain Login: the Windows user is not signed in, the account is not active: "+directoryAccountState,LogPath.Startup,LogPhase.Unspecified);
					return new SerializableDictionary<long,string>();
				}
				return dictUserNamesByNum;
			}
			catch(Exception ex) {
				actionTellWhy?.Invoke(step+" could not be read: "+WindowsAccountCheck.GetKind(ex));
				throw;
			}
		}

		///<summary>For the log: which rule of GetStartupDomainUser gave "". No name and no identifier.</summary>
		private static string GetWhyNoStartupDomainUser(string domainUserFromCmd,string windowsUserName,string distinguishedName,string defaultNamingContext,string domainGuid,string domainGuidPref) {
			if(string.IsNullOrEmpty(windowsUserName)) {
				return "Windows gives no name of the user who runs the program";
			}
			if(string.IsNullOrEmpty(domainGuid)) {
				return "the domain at the login path gives no identifier";
			}
			if(GetDomainOfName(defaultNamingContext)=="") {
				return "the domain of the Windows user is not known";
			}
			if(GetDomainOfName(distinguishedName)=="") {
				return "the login path gives no name of a domain";
			}
			if(GetDomainOfName(distinguishedName)!=GetDomainOfName(defaultNamingContext)) {
				return "the login path is of another domain than the Windows user";
			}
			if(!string.IsNullOrEmpty(domainUserFromCmd)) {
				return "the command line names another Windows account";
			}
			return "the stored identifier of the domain is "+(string.IsNullOrEmpty(domainGuidPref) ? "blank" : "another one than the domain's");
		}

		///<summary>The domain in a distinguished name: "OU=Staff,DC=Example,DC=local" gives "example.local". Empty when it names none.</summary>
		internal static string GetDomainOfName(string distinguishedName) {
			return string.Join(".",(distinguishedName??"").Split(',')
				.Select(x => x.Trim())
				.Where(x => x.StartsWith("DC=",StringComparison.OrdinalIgnoreCase))
				.Select(x => x.Substring(3).Trim().ToLowerInvariant()));
		}

		///<summary>Splits a DomainLoginPath into the arguments of a domain PrincipalContext. Accepts "LDAP://DC=a,DC=b", "LDAP://server/DC=a,DC=b"
		///and "LDAP://a.b". The name is the server when one is given, otherwise the DC components joined with dots. Returns false when the path does not
		///name a domain, so the check can never fall back to the local machine.</summary>
		public static bool TryGetPrincipalContextArgs(string ldapPath,out string name,out string container) {
			name="";
			container="";
			string rest=(ldapPath??"").Trim();
			if(rest.StartsWith("LDAP://",StringComparison.OrdinalIgnoreCase)) {
				rest=rest.Substring("LDAP://".Length);
			}
			else if(rest.Contains("://")) {
				return false;//GC:// or other providers are not domain paths for this purpose.
			}
			if(rest=="") {
				return false;
			}
			string server="";
			int idxSlash=rest.IndexOf('/');
			if(idxSlash>=0) {
				server=rest.Substring(0,idxSlash).Trim();
				container=rest.Substring(idxSlash+1).Trim();
			}
			else if(rest.Contains("=")) {
				container=rest;
			}
			else {
				server=rest;
			}
			if(server=="" && container!="") {
				List<string> listDcs=container.Split(',')
					.Select(x => x.Trim())
					.Where(x => x.StartsWith("DC=",StringComparison.OrdinalIgnoreCase))
					.Select(x => x.Substring(3).Trim())
					.Where(x => x!="")
					.ToList();
				server=string.Join(".",listDcs);
			}
			name=server;
			return name!="";
		}

		///<summary>Checks a domain account for a change-user prompt. Does not change Security.CurUser. Hidden users are never returned. Records the attempt
		///on every linked user's lockout counters, when the domain says that name and password are right or wrong; nothing else it says counts. The domain is asked once, and not at all about an account
		///that is linked to nobody. settings and directory default to the preferences and the real domain.</summary>
		public static DomainSwitchResult AuthenticateForSwitch(string typedName,string password,DomainLoginSettings settings=null,IDomainDirectory directory=null) {
			settings=settings??SignInSource.Get().GetDomainSettings();
			DomainSwitchResult result=new DomainSwitchResult();
			if(!settings.IsUsable) {
				result.Status=DomainSwitchStatus.NotEnabled;
				result.Message=Lans.g("DomainLogin","Domain login is not turned on.");
				return result;
			}
			string account=NormalizeAccountName(typedName);
			//A blank password can be an anonymous bind, which some domains accept. Never treat that as a log on.
			if(account=="" || string.IsNullOrEmpty(password)) {
				result.Status=DomainSwitchStatus.InvalidCredentials;
				result.Message=!IsWindowsAccountsOnly ? Lans.g("DomainLogin","Enter a domain user name and password.")
					: account=="" ? Lans.g("DomainLogin","Type your Windows account and its password.") : Lans.g("DomainLogin","Type your Windows password.");
				return result;
			}
			IDomainDirectory domainDirectory=GetDirectory(directory);
			string domainGuid=settings.DomainObjectGuid;
			if(string.IsNullOrWhiteSpace(domainGuid)) {
				try {
					domainGuid=domainDirectory.GetDomainObjectGuid(settings.LdapPath);
				}
				catch(Exception ex) {
					result.Status=DomainSwitchStatus.DirectoryError;
					result.Message=Lans.g("DomainLogin","The domain could not be reached:")+" "+ex.Message;
					return result;
				}
				result.DomainObjectGuidDiscovered=domainGuid??"";
			}
			result.DomainUser=BuildDomainUser(domainGuid,account);
			ISignInSource signInSource=SignInSource.Get();
			List<Userod> listUserodsLinked;
			try {
				listUserodsLinked=signInSource.GetUsersOfAccount(result.DomainUser);
			}
			catch(Api.ApiException ex) {//nobody was asked about, and no attempt is counted
				result.Status=DomainSwitchStatus.DirectoryError;
				result.Message=Api.SignInFromApi.GetText(ex);
				return result;
			}
			List<Userod> listUserodsOpen=listUserodsLinked.FindAll(x => !signInSource.IsLockedOut(x));
			if(listUserodsLinked.Count==0) {//not asked: the program is no place to try the passwords of other accounts
				result.Status=DomainSwitchStatus.NoLinkedUser;
				result.Message=WindowsAccountCheck.GetText(new DirectoryReply(DirectoryAnswer.Wrong));
				return result;
			}
			if(listUserodsOpen.Count==0) {
				result.Status=DomainSwitchStatus.LockedOut;
				result.Message=Lans.g("DomainLogin","Account has been locked due to failed log in attempts."
					+"\r\nCall your security admin to unlock your account or wait at least 5 minutes.");
				return result;
			}
			DirectoryReply directoryReply=WindowsAccountCheck.Check(domainDirectory,settings.LdapPath,account,password);
			result.Answer=directoryReply.Answer;
			result.Message=WindowsAccountCheck.GetText(directoryReply);
			if(directoryReply.Answer==DirectoryAnswer.Right || directoryReply.Answer==DirectoryAnswer.Wrong) {
				try {
					listUserodsOpen=signInSource.RecordAttempt(listUserodsOpen,directoryReply.Answer==DirectoryAnswer.Right);
				}
				catch(Api.ApiException ex) {//an attempt that isn't counted signs nobody in: else guessing would be free while the service is away
					result.Status=DomainSwitchStatus.DirectoryError;
					result.Message=Api.SignInFromApi.GetText(ex);
					return result;
				}
			}
			if(directoryReply.Answer!=DirectoryAnswer.Right) {
				result.Status=directoryReply.Answer==DirectoryAnswer.Wrong ? DomainSwitchStatus.InvalidCredentials
					: directoryReply.Answer==DirectoryAnswer.NoAnswer ? DomainSwitchStatus.DirectoryError : DomainSwitchStatus.RefusedByWindows;
				return result;
			}
			result.ListUserods=listUserodsOpen.OrderBy(x => x.UserName).ToList();
			result.Status=DomainSwitchStatus.Success;
			return result;
		}

		///<summary>Security log text for a change of signing user. Says whether the domain checked the credentials. Never contains a password.</summary>
		public static string GetSwitchLogText(string place,Userod userodFrom,Userod userodTo,bool isDomainAuthenticated) {
			string text=place+": "+Lans.g("DomainLogin","signing user changed from")+" "+(userodFrom?.UserName??"")
				+" "+Lans.g("DomainLogin","to")+" "+(userodTo?.UserName??"");
			if(isDomainAuthenticated) {
				text+=" "+Lans.g("DomainLogin","(domain authentication)");
			}
			return text;
		}
	}
}

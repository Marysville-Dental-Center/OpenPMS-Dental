// SIGNIN-1 (docs/port-notes/SIGNIN-1.md; docs/specs/api-reads.md, section 8.1): what the practice's Windows domain (Active Directory) says of an account: whether the name and the password are
// right, else why not, and whether an account is active, without a password. The one place that asks, for every way to sign in with a Windows account.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.DirectoryServices;
using System.DirectoryServices.AccountManagement;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using CodeBase;
using Microsoft.Win32.SafeHandles;

namespace OpenPmsDentalBusiness {
	///<summary>What the directory says of a name and a password.</summary>
	public enum DirectoryAnswer {
		Right,
		///<summary>The name or the password is wrong. The only one that counts as a wrong attempt.</summary>
		Wrong,
		///<summary>The account is disabled or has expired, or its owner may not sign in here or now.</summary>
		AccountOff,
		///<summary>The password has expired or must be changed first.</summary>
		PasswordExpired,
		///<summary>The account is locked in Windows.</summary>
		LockedOut,
		///<summary>Nobody knows: the directory could not be asked, or its answer says nothing of the account.</summary>
		NoAnswer,
	}

	///<summary>What the directory says of an account without its password.</summary>
	public enum DirectoryAccountState {
		///<summary>Not disabled, not locked, not expired. An expired password does not matter here.</summary>
		Active,
		///<summary>Disabled or expired.</summary>
		Off,
		LockedOut,
		///<summary>The domain has no such account.</summary>
		Missing,
		NoAnswer,
	}

	///<summary>The answer, with what Windows itself said, for the text and the log. Never holds a password.</summary>
	public readonly struct DirectoryReply {
		public DirectoryAnswer Answer { get; }
		///<summary>What Windows said when there was no answer; else "".</summary>
		public string Detail { get; }

		public DirectoryReply(DirectoryAnswer directoryAnswer,string detail="") {
			Answer=directoryAnswer;
			Detail=detail;
		}
	}

	///<summary>The questions to the directory that signing in needs. The real one asks the domain named by the DomainLoginPath preference. Tests replace it with a fake through DomainLogin.Directory;
	///the program has no setting that would.</summary>
	public interface IDomainDirectory {
		///<summary>One question to the domain, whatever the answer: each one counts toward the domain's own lock. Must ask the domain, never this computer's own accounts. Only WindowsAccountCheck
		///calls it.</summary>
		DirectoryReply CheckPassword(string ldapPath,string accountName,string password);
		DirectoryAccountState GetAccountState(string ldapPath,string accountName);
		///<summary>Every account of the domain that is a person's, with its state; NoAnswer for one whose state this answer does not say.</summary>
		List<DirectoryAccount> GetAccounts(string ldapPath);
		///<summary>The ObjectGuid of the directory entry at ldapPath, as text. Open Dental keys userod.DomainUser by it.</summary>
		string GetDomainObjectGuid(string ldapPath);
		///<summary>Of the directory entry at ldapPath, for example "OU=Staff,DC=example,DC=local".</summary>
		string GetDistinguishedName(string ldapPath);
		///<summary>The distinguished name of the domain of the Windows user who runs the program.</summary>
		string GetDefaultNamingContext();
	}

	public static class WindowsAccountCheck {
		private const int ACCOUNTDISABLE=0x0002;
		private const int LOCKOUT=0x0010;

		///<summary>Asks once whether the password is right. The caller has seen to it that the account is linked to a user, and records the attempt when it was a wrong one. Never throws for a
		///directory that is away. A blank password is never sent: some directories take it for "anybody".</summary>
		public static DirectoryReply Check(IDomainDirectory domainDirectory,string ldapPath,string accountName,string password) {
			if(string.IsNullOrWhiteSpace(accountName) || string.IsNullOrEmpty(password)) {
				return new DirectoryReply(DirectoryAnswer.Wrong);
			}
			try {
				return domainDirectory.CheckPassword(ldapPath,accountName,password);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the interfaces of Windows throw many kinds for a server that is away
				return new DirectoryReply(DirectoryAnswer.NoAnswer,ex.Message);
			}
		}

		///<summary>Whether the account is active, without a password. NoAnswer when the directory is away or does not let the Windows user who runs the program see it. Never throws for that.</summary>
		public static DirectoryAccountState GetState(IDomainDirectory domainDirectory,string ldapPath,string accountName) {
			return GetState(domainDirectory,ldapPath,accountName,out string _);
		}

		///<summary>The same. problem: with NoAnswer the kind of exception that was in the way (GetKind), else "".</summary>
		public static DirectoryAccountState GetState(IDomainDirectory domainDirectory,string ldapPath,string accountName,out string problem) {
			problem="";
			if(string.IsNullOrWhiteSpace(accountName)) {
				return DirectoryAccountState.Missing;
			}
			try {
				return domainDirectory.GetAccountState(ldapPath,accountName);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Logger.LogToPath("Domain Login: no answer about the account: "+ex.GetType().Name,LogPath.Startup,LogPhase.Unspecified);
				problem=GetKind(ex);
				return DirectoryAccountState.NoAnswer;
			}
		}

		///<summary>An exception for the log: its type, with Windows' number for it, and those inside it. Not its message, which can hold a name.</summary>
		public static string GetKind(Exception exception) {
			if(exception is Api.ApiException apiException) {
				return apiException.ToLogLine();
			}
			return exception.GetType().Name+" 0x"+exception.HResult.ToString("X8",CultureInfo.InvariantCulture)+(exception.InnerException==null ? "" : ", in it "+GetKind(exception.InnerException));
		}

		///<summary>What the person is told; "" for Right. Wrong has one text for a wrong name, a wrong password and an account that is linked to nobody, so that it does not say which.</summary>
		public static string GetText(DirectoryReply directoryReply) {
			switch(directoryReply.Answer) {
				case DirectoryAnswer.Right:
					return "";
				case DirectoryAnswer.Wrong:
					return Lans.g("DomainLogin","The name or the password is wrong, or the Windows account is linked to no user of Open PMS - Dental.")
						+(DomainLogin.IsWindowsAccountsOnly ? "\r\n"+Lans.g("DomainLogin","Type the password that you use to sign in to Windows, not your old Open PMS password.") : "");
				case DirectoryAnswer.AccountOff:
					return Lans.g("DomainLogin","This Windows account is switched off, has expired, or may not sign in here or at this time. Whoever looks after the practice's Windows accounts can help.");
				case DirectoryAnswer.PasswordExpired:
					return Lans.g("DomainLogin","The Windows password has expired or must be changed. Change it in Windows first (press Ctrl+Alt+Del, then Change a password). Then sign in here with the new one.");
				case DirectoryAnswer.LockedOut:
					return Lans.g("DomainLogin","This account is locked in Windows. Open PMS - Dental cannot unlock it. Wait until Windows does, or ask whoever looks after the practice's Windows accounts.");
				default:
					return (Lans.g("DomainLogin","The domain could not be reached:")+" "+directoryReply.Detail).TrimEnd();
			}
		}

		///<summary>The answer in the error of a sign-in that Windows refused (the system error codes of winerror.h). What is not known here is no answer, so that it never counts as a wrong password.
		///</summary>
		public static DirectoryAnswer FromWindowsError(int error) {
			switch(error) {
				case 1326://ERROR_LOGON_FAILURE
				case 1317://ERROR_NO_SUCH_USER
					return DirectoryAnswer.Wrong;
				case 1331://ERROR_ACCOUNT_DISABLED
				case 1793://ERROR_ACCOUNT_EXPIRED
				case 1327://ERROR_ACCOUNT_RESTRICTION
				case 1328://ERROR_INVALID_LOGON_HOURS
				case 1329://ERROR_INVALID_WORKSTATION
				case 1385://ERROR_LOGON_TYPE_NOT_GRANTED: a policy of this computer
					return DirectoryAnswer.AccountOff;
				case 1330://ERROR_PASSWORD_EXPIRED
				case 1907://ERROR_PASSWORD_MUST_CHANGE
					return DirectoryAnswer.PasswordExpired;
				case 1909://ERROR_ACCOUNT_LOCKED_OUT
					return DirectoryAnswer.LockedOut;
				default:
					return DirectoryAnswer.NoAnswer;
			}
		}

		///<summary>The state in an account's attributes. userAccountControl: null when it could not be read, which is never taken for active. userAccountControlComputed: as the domain works it out
		///(msDS-User-Account-Control-Computed), since a lock that is over still stands in the account until the next sign-in. accountExpires: 0 and the largest number are never.</summary>
		public static DirectoryAccountState GetState(int? userAccountControl,int? userAccountControlComputed,long accountExpires,DateTime dateTimeUtcNow) {
			if(userAccountControl==null || userAccountControlComputed==null) {
				return DirectoryAccountState.NoAnswer;
			}
			if((userAccountControl.Value & ACCOUNTDISABLE)!=0) {
				return DirectoryAccountState.Off;
			}
			if(accountExpires>0 && accountExpires<=dateTimeUtcNow.ToFileTimeUtc()) {
				return DirectoryAccountState.Off;
			}
			return (userAccountControlComputed.Value & LOCKOUT)!=0 ? DirectoryAccountState.LockedOut : DirectoryAccountState.Active;
		}

		///<summary>A name as it may stand in a directory's filter (RFC 4515): nothing in it is an operator or a wildcard.</summary>
		public static string EscapeForFilter(string text) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(char c in text) {
				if(c=='\\' || c=='*' || c=='(' || c==')' || c=='\0') {
					stringBuilder.Append('\\').Append(((int)c).ToString("x2",CultureInfo.InvariantCulture));
				}
				else {
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString();
		}
	}

	///<summary>The practice's domain. Used outside of tests.</summary>
	public class ActiveDirectoryDomainDirectory:IDomainDirectory {
		///<summary>On a computer of the domain at the path, Windows' own sign-in as a network client (LogonUser): it says why it refuses, keeps nothing on this computer, and is one call. On another
		///computer one bind to the domain's server, which says only yes or no. Never both. How often the domain counts a wrong password is tried on a test domain: docs/develop/windows-sign-in-test.md.
		///</summary>
		public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) {
			if(!DomainLogin.TryGetPrincipalContextArgs(ldapPath,out string name,out string container)) {
				throw new ApplicationException(Lans.g("DomainLogin","The domain login path does not name a domain:")+" "+ldapPath);
			}
			string domain=DomainLogin.GetDomainOfName(container);
			if(domain=="") {//a server or a domain alone
				domain=DomainLogin.GetDomainOfName(GetDistinguishedName(ldapPath));
			}
			if(domain!="" && string.Equals(NativeMethods.GetDomainOfThisComputer(),domain,StringComparison.OrdinalIgnoreCase)) {
				return CheckAsMember(domain,accountName,password);
			}
			//ContextType.Domain always: the domain's server checks, never this computer. The options are named, since without them several ways are tried in turn.
			using PrincipalContext principalContext=new PrincipalContext(ContextType.Domain,name,string.IsNullOrEmpty(container) ? null : container);
			bool isValid=principalContext.ValidateCredentials(accountName,password,ContextOptions.Negotiate|ContextOptions.Signing|ContextOptions.Sealing);
			return new DirectoryReply(isValid ? DirectoryAnswer.Right : DirectoryAnswer.Wrong);
		}

		private static DirectoryReply CheckAsMember(string domain,string accountName,string password) {
			if(!NativeMethods.TryLogOn(domain,accountName,password,out SafeAccessTokenHandle safeAccessTokenHandle,out int error)) {
				safeAccessTokenHandle?.Dispose();
				DirectoryAnswer directoryAnswer=WindowsAccountCheck.FromWindowsError(error);
				return new DirectoryReply(directoryAnswer,directoryAnswer==DirectoryAnswer.NoAnswer ? new Win32Exception(error).Message+" ("+error.ToString(CultureInfo.InvariantCulture)+")" : "");
			}
			using(safeAccessTokenHandle) {
				using WindowsIdentity windowsIdentity=new WindowsIdentity(safeAccessTokenHandle.DangerousGetHandle());
				//Windows can fall back to an account of this computer, or to Guest, for a domain that it does not know. Neither is anybody of the practice.
				bool isOfThisComputer=windowsIdentity.IsGuest || windowsIdentity.IsAnonymous || windowsIdentity.Name.StartsWith(Environment.MachineName+"\\",StringComparison.OrdinalIgnoreCase);
				return new DirectoryReply(isOfThisComputer ? DirectoryAnswer.Wrong : DirectoryAnswer.Right);
			}
		}

		public DirectoryAccountState GetAccountState(string ldapPath,string accountName) {
			using DirectoryEntry directoryEntryDomain=new DirectoryEntry(GetPathOfDomain(ldapPath));
			using DirectorySearcher directorySearcher=new DirectorySearcher(directoryEntryDomain,
				"(&(objectCategory=person)(objectClass=user)(sAMAccountName="+WindowsAccountCheck.EscapeForFilter(accountName)+"))",new[] { "distinguishedName" },SearchScope.Subtree);
			SearchResult? searchResult=directorySearcher.FindOne();
			if(searchResult==null) {
				return DirectoryAccountState.Missing;
			}
			using DirectoryEntry directoryEntry=searchResult.GetDirectoryEntry();
			directoryEntry.RefreshCache(new[] { "userAccountControl","msDS-User-Account-Control-Computed","accountExpires" });//the domain works the second out only when it is asked for by name
			return WindowsAccountCheck.GetState(directoryEntry.Properties["userAccountControl"].Value as int?,directoryEntry.Properties["msDS-User-Account-Control-Computed"].Value as int?,
				ToLong(directoryEntry.Properties["accountExpires"].Value),DateTime.UtcNow);
		}

		public List<DirectoryAccount> GetAccounts(string ldapPath) {
			using DirectoryEntry directoryEntryDomain=new DirectoryEntry(GetPathOfDomain(ldapPath));
			using DirectorySearcher directorySearcher=new DirectorySearcher(directoryEntryDomain,"(&(objectCategory=person)(objectClass=user))",
				new[] { "sAMAccountName","displayName","userAccountControl","msDS-User-Account-Control-Computed","accountExpires" },SearchScope.Subtree);
			directorySearcher.PageSize=1000;//without it the domain's server stops at 1000
			using SearchResultCollection searchResultCollection=directorySearcher.FindAll();
			List<DirectoryAccount> listDirectoryAccounts=new List<DirectoryAccount>();
			foreach(SearchResult searchResult in searchResultCollection) {
				object? Get(string name) => searchResult.Properties[name].Count>0 ? searchResult.Properties[name][0] : null;
				string accountName=Get("sAMAccountName")?.ToString()??"";
				if(accountName!="") {
					listDirectoryAccounts.Add(new DirectoryAccount(accountName,Get("displayName")?.ToString()??"",WindowsAccountCheck.GetState(Get("userAccountControl") as int?,
						Get("msDS-User-Account-Control-Computed") as int?,ToLong(Get("accountExpires")),DateTime.UtcNow)));
				}
			}
			return listDirectoryAccounts;
		}

		///<summary>The whole domain, also when the login path names a part of it: an account can have been moved since it was linked.</summary>
		private string GetPathOfDomain(string ldapPath) {
			string distinguishedName=string.Join(",",GetDistinguishedName(ldapPath).Split(',').Where(x => x.Trim().StartsWith("DC=",StringComparison.OrdinalIgnoreCase)));
			if(distinguishedName=="" || !DomainLogin.TryGetPrincipalContextArgs(ldapPath,out string name,out _)) {
				throw new ApplicationException(Lans.g("DomainLogin","The domain login path does not name a domain:")+" "+ldapPath);
			}
			return "LDAP://"+name+"/"+distinguishedName;
		}

		///<summary>A large number of the directory comes as an object of two halves (IADsLargeInteger), each a signed number of 32 bits. The lower half's highest bit is a part of the number and no sign: it is set
		///in "never" (0x7FFFFFFFFFFFFFFF) and in half of all times. This project checks casts for overflow, so the lower half is taken unchecked.</summary>
		public static long ToLong(object? value) {
			if(value==null) {
				return 0;
			}
			if(value is long number) {
				return number;
			}
			int high=(int)value.GetType().InvokeMember("HighPart",System.Reflection.BindingFlags.GetProperty,null,value,null,CultureInfo.InvariantCulture)!;
			int low=(int)value.GetType().InvokeMember("LowPart",System.Reflection.BindingFlags.GetProperty,null,value,null,CultureInfo.InvariantCulture)!;
			return ((long)high<<32) | unchecked((uint)low);
		}

		public string GetDomainObjectGuid(string ldapPath) {
			using DirectoryEntry directoryEntry=new DirectoryEntry(ldapPath);
			return directoryEntry.Guid.ToString();
		}

		public string GetDistinguishedName(string ldapPath) {
			using DirectoryEntry directoryEntry=new DirectoryEntry(ldapPath);
			return directoryEntry.Properties["distinguishedName"].Value?.ToString()??"";
		}

		public string GetDefaultNamingContext() {
			//All LDAP servers have a special entry, the root DSE. Without a server's name it is that of the domain of the Windows user who runs the program.
			using DirectoryEntry directoryEntry=new DirectoryEntry("LDAP://RootDSE");
			return directoryEntry.Properties["defaultNamingContext"].Value?.ToString()??"";
		}

		private static class NativeMethods {
			///<summary>As a client of the network. Not kept on this computer for a time without the domain, unlike the sign-in at its own screen.</summary>
			private const int LOGON32_LOGON_NETWORK=3;
			private const int LOGON32_PROVIDER_DEFAULT=0;
			private const int DsRolePrimaryDomainInfoBasic=1;

			[DllImport("advapi32.dll",EntryPoint="LogonUserW",CharSet=CharSet.Unicode,SetLastError=true)]
			[return:MarshalAs(UnmanagedType.Bool)]
			private static extern bool LogonUser(string userName,string domain,IntPtr password,int logonType,int logonProvider,out SafeAccessTokenHandle safeAccessTokenHandle);

			[StructLayout(LayoutKind.Sequential)]
			private struct DSROLE_PRIMARY_DOMAIN_INFO_BASIC {
				public int MachineRole;
				public uint Flags;
				public IntPtr DomainNameFlat;
				public IntPtr DomainNameDns;
				public IntPtr DomainForestName;
				public Guid DomainGuid;
			}

			[DllImport("netapi32.dll",CharSet=CharSet.Unicode)]
			private static extern int DsRoleGetPrimaryDomainInformation(string? server,int infoLevel,out IntPtr buffer);

			[DllImport("netapi32.dll")]
			private static extern void DsRoleFreeMemory(IntPtr buffer);

			///<summary>The copy of the password that Windows is given is overwritten at once.</summary>
			public static bool TryLogOn(string domain,string accountName,string password,out SafeAccessTokenHandle safeAccessTokenHandle,out int error) {
				IntPtr pointerPassword=Marshal.StringToCoTaskMemUni(password);
				try {
					bool isLoggedOn=LogonUser(accountName,domain,pointerPassword,LOGON32_LOGON_NETWORK,LOGON32_PROVIDER_DEFAULT,out safeAccessTokenHandle);
					error=isLoggedOn ? 0 : Marshal.GetLastWin32Error();
					return isLoggedOn;
				}
				finally {
					Marshal.ZeroFreeCoTaskMemUnicode(pointerPassword);
				}
			}

			///<summary>The DNS name of the domain this computer is in, "" for none. From this computer's own record: asks nobody.</summary>
			public static string GetDomainOfThisComputer() {
				int error=DsRoleGetPrimaryDomainInformation(null,DsRolePrimaryDomainInfoBasic,out IntPtr buffer);
				if(error!=0) {
					throw new Win32Exception(error);
				}
				try {
					DSROLE_PRIMARY_DOMAIN_INFO_BASIC info=Marshal.PtrToStructure<DSROLE_PRIMARY_DOMAIN_INFO_BASIC>(buffer);
					bool isMember=info.MachineRole!=0 && info.MachineRole!=2;//0 and 2: a computer or a server of its own
					return isMember ? Marshal.PtrToStringUni(info.DomainNameDns)??"" : "";
				}
				finally {
					DsRoleFreeMemory(buffer);
				}
			}
		}
	}
}

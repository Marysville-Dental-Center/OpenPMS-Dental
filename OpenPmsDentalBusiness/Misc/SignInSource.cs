// RD-9 (docs/port-notes/READS-RD9.md, section 2): what the log-on window, the domain login and a badge ask before anybody is signed in. One source for all
// of it, so that the same window and the same rules work whichever way it is answered.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public enum SignInBadgeOutcome {
		///<summary>One shown user has the badge.</summary>
		Found,
		NotFound,
		///<summary>More than one shown user answers to it.</summary>
		Several,
		///<summary>Nobody has it, but the number stored for a shown user is only the end of it.</summary>
		EndOnly,
	}

	///<summary>Whose badge it is.</summary>
	public sealed class SignInBadge {
		public SignInBadgeOutcome Outcome;
		///<summary>Set with Found.</summary>
		public Userod? Userod;
	}

	///<summary>A plug-in that the practice has turned on.</summary>
	public sealed class SignInPlugIn {
		public long ProgramNum;
		public string PluginDllName="";
	}

	///<summary>The questions that are asked before a user is signed in. The users it gives are for choosing and checking who it is: only what stands here
	///may be read of them.</summary>
	public interface ISignInSource {
		///<summary>A log-on window opens: what the source keeps of the names and settings is asked for again.</summary>
		void Open();
		///<summary>The plug-ins that are loaded before the log-on window.</summary>
		List<SignInPlugIn> GetPlugIns();
		///<summary>The name is typed, not picked from a list (Global Security Settings, "Manually enter log on credentials").</summary>
		bool IsNameTyped { get; }
		///<summary>A badge is enough. False when it only picks the name, and a password is typed.</summary>
		bool IsBadgeAlone { get; }
		///<summary>There are users of a Central Manager, whom the window lists on request.</summary>
		bool HasUsersOfCentralManager();
		///<summary>The names to pick from; with IsNameTyped, those that a typed name is compared with.</summary>
		List<string> GetUserNames(bool isOfCentralManager);
		///<summary>"" when there is no such user.</summary>
		string GetUserName(long userNum);
		///<summary>Of a name that GetUserNames gave; 0 when there is none.</summary>
		long GetUserNum(string userName);
		///<summary>Whether and where people sign in with a Windows account.</summary>
		DomainLoginSettings GetDomainSettings();
		///<summary>The shown users who are linked to a Windows account (DomainLogin.BuildDomainUser).</summary>
		List<Userod> GetUsersOfAccount(string domainUser);
		///<summary>The Windows account that a user who was picked is linked to, by its name alone; "" without one, or for one who is locked.</summary>
		string GetAccountOfUser(long userNum);
		///<summary>By the whole number as the reader sent it.</summary>
		SignInBadge FindBadge(string badgeNumber);
		///<summary>The identifier of the practice's domain that a sign-in compares with, given the one the directory says.</summary>
		string TakeDomainGuid(string guidDirectory);
		///<summary>The program's own lock after failed attempts, by the server's clock.</summary>
		bool IsLockedOut(Userod userod);
		///<summary>Records what the domain said of a name and a password on users who aren't locked. Returns them as they are after it.</summary>
		List<Userod> RecordAttempt(List<Userod> listUserods,bool isSuccess);
	}

	public static class SignInSource {
		private static readonly ISignInSource _database=new SignInFromDatabase();
		private static readonly ISignInSource _api=new Api.SignInFromApi(() => Api.ApiConnection.TransportOverride??Api.ApiConnection.GetTransport());

		///<summary>Tests only.</summary>
		public static Func<ISignInSource>? FuncSourceOverride=null;

		///<summary>The service answers once this build reads through it and people sign in with Windows accounts only: it knows no password. Both are off in this build.</summary>
		public static ISignInSource Get() {
			return FuncSourceOverride?.Invoke()??(DomainLogin.IsWindowsAccountsOnly && Api.ApiRouting.IsReadOn() ? _api : _database);
		}
	}

	///<summary>The practice's database, as before there was a choice.</summary>
	public sealed class SignInFromDatabase:ISignInSource {
		public void Open() {
			//Nothing is kept here.
		}

		public List<SignInPlugIn> GetPlugIns() {
			return Programs.GetWhere(x => x.Enabled && !string.IsNullOrEmpty(x.PluginDllName)).Select(x => new SignInPlugIn { ProgramNum=x.ProgramNum,PluginDllName=x.PluginDllName }).ToList();
		}

		public bool IsNameTyped {
			get { return PrefC.GetBool(PrefName.UserNameManualEntry); }
		}

		public bool IsBadgeAlone {
			get { return !PrefC.GetBool(PrefName.SecurityBadgesRequirePassword); }
		}

		public bool HasUsersOfCentralManager() {
			return Userods.HasUsersForCEMTNoCache();
		}

		public List<string> GetUserNames(bool isOfCentralManager) {
			return Userods.GetUserNamesNoCache(isOfCentralManager);
		}

		public string GetUserName(long userNum) {
			return Userods.GetUserNameNoCache(userNum);
		}

		public long GetUserNum(string userName) {
			return Userods.GetUserByNameNoCache(userName)?.UserNum??0;
		}

		public DomainLoginSettings GetDomainSettings() {
			return DomainLoginSettings.FromPrefs();
		}

		public List<Userod> GetUsersOfAccount(string domainUser) {
			return Userods.GetUsersByDomainUserNameNoCache(domainUser).Keys
				.Select(x => Userods.GetUserNoCache(x))
				.Where(x => x!=null && !x.IsHidden)
				.ToList();
		}

		public string GetAccountOfUser(long userNum) {
			Userod? userod=Userods.GetUserNoCache(userNum);
			return userod==null || userod.IsHidden || IsLockedOut(userod) ? "" : DomainLogin.GetAccountName(userod.DomainUser);
		}

		public SignInBadge FindBadge(string badgeNumber) {
			List<Userod> listUserods=Userods.GetUsersByBadgeId(badgeNumber);
			if(listUserods.Count==0) {
				return new SignInBadge { Outcome=Userods.HasUserWithEndOfBadgeId(badgeNumber) ? SignInBadgeOutcome.EndOnly : SignInBadgeOutcome.NotFound };
			}
			return listUserods.Count>1 ? new SignInBadge { Outcome=SignInBadgeOutcome.Several } : new SignInBadge { Outcome=SignInBadgeOutcome.Found,Userod=listUserods[0] };
		}

		public string TakeDomainGuid(string guidDirectory) {
			return DomainGuid.GetOrTake(guidDirectory);
		}

		public bool IsLockedOut(Userod userod) {
			return Userods.IsLockedOut(userod,MiscData.GetNowDateTime());
		}

		public List<Userod> RecordAttempt(List<Userod> listUserods,bool isSuccess) {
			foreach(Userod userod in listUserods) {
				Userods.RecordLogOnAttempt(userod.UserNum,isSuccess);
			}
			//Read again, so that they carry the lockout columns just written.
			return listUserods.Select(x => Userods.GetUserNoCache(x.UserNum)??x).ToList();
		}
	}
}

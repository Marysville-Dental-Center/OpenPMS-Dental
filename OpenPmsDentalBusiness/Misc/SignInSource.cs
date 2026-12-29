// RD-9 (docs/port-notes/READS-RD9.md, section 2): what the log-on window, the domain login and a badge ask before anybody is signed in. One source for all
// of it, so that the same window and the same rules work whichever way it is answered.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>The questions that are asked before a user is signed in. The users it gives are for choosing and checking who it is: only what stands here
	///may be read of them.</summary>
	public interface ISignInSource {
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
		///<summary>Whether and where people sign in with a Windows account.</summary>
		DomainLoginSettings GetDomainSettings();
		///<summary>The shown users who are linked to a Windows account (DomainLogin.BuildDomainUser).</summary>
		List<Userod> GetUsersOfAccount(string domainUser);
		///<summary>The shown users with this badge, by the whole number as the reader sent it.</summary>
		List<Userod> GetUsersOfBadge(string badgeNumber);
		///<summary>For a badge that nobody has: the number stored for a shown user is only the end of it.</summary>
		bool HasUserWithEndOfBadge(string badgeNumber);
		///<summary>The program's own lock after failed attempts, by the server's clock.</summary>
		bool IsLockedOut(Userod userod);
		///<summary>Records what the domain said of a name and a password on users who aren't locked. Returns them as they are after it.</summary>
		List<Userod> RecordAttempt(List<Userod> listUserods,bool isSuccess);
	}

	public static class SignInSource {
		private static readonly ISignInSource _database=new SignInFromDatabase();

		///<summary>Tests only.</summary>
		public static Func<ISignInSource>? FuncSourceOverride=null;

		public static ISignInSource Get() {
			return FuncSourceOverride?.Invoke()??_database;
		}
	}

	///<summary>The practice's database, as before there was a choice.</summary>
	public sealed class SignInFromDatabase:ISignInSource {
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

		public DomainLoginSettings GetDomainSettings() {
			return DomainLoginSettings.FromPrefs();
		}

		public List<Userod> GetUsersOfAccount(string domainUser) {
			return Userods.GetUsersByDomainUserNameNoCache(domainUser).Keys
				.Select(x => Userods.GetUserNoCache(x))
				.Where(x => x!=null && !x.IsHidden)
				.ToList();
		}

		public List<Userod> GetUsersOfBadge(string badgeNumber) {
			return Userods.GetUsersByBadgeId(badgeNumber);
		}

		public bool HasUserWithEndOfBadge(string badgeNumber) {
			return Userods.HasUserWithEndOfBadgeId(badgeNumber);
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

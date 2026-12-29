// BUGS-ACCESS (docs/port-notes/BUGS-ACCESS.md): the Audit Trail's lines, under Security Admin, for what changes who may sign in and what a group may
// do. The windows call these after the save. A line never holds a password, nor whether one is strong.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Globalization;

namespace OpenPmsDentalBusiness {
	public static class AccessLog {
		///<summary>With the area routed the OpenPMS API writes the line of what it saves (MA-ROUTE-SECURITY). isWithPassword: the save gives a user a password, which eClinicalWorks can keep to
		///itself.</summary>
		private static void LogUnlessRouted(string text,bool isWithPassword=false) {
			if(isWithPassword ? !Api.SecurityArea.SecurityCalls.IsOnForPasswords() : !Api.SecurityArea.SecurityCalls.IsOn()) {
				Log(text);
			}
		}

		private static void Log(string text) {
			SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,text);
		}

		///<summary>By the user themselves or by an administrator: the entry's user says who.</summary>
		public static void PasswordChanged(string userName) {
			Meth.NoCheckMiddleTierRole();
			LogUnlessRouted("Password changed for user '"+userName+"'",isWithPassword:true);
		}

		public static void AdminWithoutPasswordLoggedOn(string userName) {
			Meth.NoCheckMiddleTierRole();
			Log("User '"+userName+"' logged on without a password, because no administrator had one, and has now set one");
		}

		public static void UserHiddenOrShown(string userName,bool isHidden) {
			Meth.NoCheckMiddleTierRole();
			LogUnlessRouted("User '"+userName+"' "+(isHidden ? "hidden" : "shown"));
		}

		public static void UserUnlocked(string userName) {
			Meth.NoCheckMiddleTierRole();
			LogUnlessRouted("User '"+userName+"' unlocked");
		}

		///<summary>A user linked to a Windows account, or to none. Nothing when the link is the same. domainUser: as in userod.DomainUser.
		///The user by number, and no name of the account: with the area routed the OpenPMS API writes the same.</summary>
		public static void WindowsAccountChanged(long userNum,string? domainUser,string? domainUserOld) {
			Meth.NoCheckMiddleTierRole();
			if((domainUser??"")==(domainUserOld??"")) {
				return;
			}
			if(DomainLogin.IsLinked(domainUser)) {
				LogUnlessRouted("UserNum "+userNum.ToString(CultureInfo.InvariantCulture)+": Windows account linked");
			}
			else if(DomainLogin.IsLinked(domainUserOld)) {
				LogUnlessRouted("UserNum "+userNum.ToString(CultureInfo.InvariantCulture)+": Windows account link removed");
			}
		}

		///<summary>Somebody logged on or off. RD-9: without a database the OpenPMS API writes both lines with the session (createAuthSession, LogSignIn).</summary>
		public static void SignInOrOut(string text) {
			Meth.NoCheckMiddleTierRole();
			if(!Api.StartWithoutDatabase.IsOn) {
				SecurityLogs.MakeLogEntry(EnumPermType.UserLogOnOff,0,text);
			}
		}

		///<summary>The signed-in user, whom the program signed in without asking, by the Windows account that runs it. SecurityLogs.GetLastWindowsSignIns finds the line again.</summary>
		public static void WindowsSignIn() {
			Meth.NoCheckMiddleTierRole();
			SignInOrOut(Lans.g("FormOpenDental","User:")+" "+Security.CurUser.UserName+" "+Lans.g("FormOpenDental",SecurityLogs.WINDOWS_SIGN_IN));
		}

		public static void UserCopied(string userNameNew,string userNameFrom) {
			Meth.NoCheckMiddleTierRole();
			LogUnlessRouted("User '"+userNameNew+"' copied from '"+userNameFrom+"'",isWithPassword:true);
		}

		public static void UserGroupAdded(string description) {
			Meth.NoCheckMiddleTierRole();
			LogUnlessRouted("User group '"+description+"' added");
		}

		///<summary>Nothing when the name is the same.</summary>
		public static void UserGroupRenamed(string description,string descriptionOld) {
			Meth.NoCheckMiddleTierRole();
			if(description!=descriptionOld) {
				LogUnlessRouted("User group '"+description+"' renamed from '"+descriptionOld+"'");
			}
		}

		public static void UserGroupDeleted(string description) {
			Meth.NoCheckMiddleTierRole();
			LogUnlessRouted("User group '"+description+"' deleted");
		}

		///<summary>Set All and Set None of the permission tree.</summary>
		public static void AllPermissionsSet(long userGroupNum,bool isGranted) {
			Meth.NoCheckMiddleTierRole();
			string description=UserGroups.GetGroup(userGroupNum)?.Description??"";
			LogUnlessRouted(isGranted ? "All permissions granted to '"+description+"'" : "All permissions revoked from '"+description+"'");
		}
	}
}

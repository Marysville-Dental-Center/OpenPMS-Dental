// BUGS-ACCESS (docs/port-notes/BUGS-ACCESS.md): the Audit Trail's lines, under Security Admin, for what changes who may sign in and what a group may
// do. The windows call these after the save. A line never holds a password, nor whether one is strong.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDentalBusiness {
	public static class AccessLog {
		private static void Log(string text) {
			SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,text);
		}

		///<summary>By the user themselves or by an administrator: the entry's user says who.</summary>
		public static void PasswordChanged(string userName) {
			Meth.NoCheckMiddleTierRole();
			Log("Password changed for user '"+userName+"'");
		}

		public static void AdminWithoutPasswordLoggedOn(string userName) {
			Meth.NoCheckMiddleTierRole();
			Log("User '"+userName+"' logged on without a password, because no administrator had one, and has now set one");
		}

		public static void UserHiddenOrShown(string userName,bool isHidden) {
			Meth.NoCheckMiddleTierRole();
			Log("User '"+userName+"' "+(isHidden ? "hidden" : "shown"));
		}

		public static void UserUnlocked(string userName) {
			Meth.NoCheckMiddleTierRole();
			Log("User '"+userName+"' unlocked");
		}

		public static void UserCopied(string userNameNew,string userNameFrom) {
			Meth.NoCheckMiddleTierRole();
			Log("User '"+userNameNew+"' copied from '"+userNameFrom+"'");
		}

		public static void UserGroupAdded(string description) {
			Meth.NoCheckMiddleTierRole();
			Log("User group '"+description+"' added");
		}

		///<summary>Nothing when the name is the same.</summary>
		public static void UserGroupRenamed(string description,string descriptionOld) {
			Meth.NoCheckMiddleTierRole();
			if(description!=descriptionOld) {
				Log("User group '"+description+"' renamed from '"+descriptionOld+"'");
			}
		}

		public static void UserGroupDeleted(string description) {
			Meth.NoCheckMiddleTierRole();
			Log("User group '"+description+"' deleted");
		}

		///<summary>Set All and Set None of the permission tree.</summary>
		public static void AllPermissionsSet(long userGroupNum,bool isGranted) {
			Meth.NoCheckMiddleTierRole();
			string description=UserGroups.GetGroup(userGroupNum)?.Description??"";
			Log(isGranted ? "All permissions granted to '"+description+"'" : "All permissions revoked from '"+description+"'");
		}
	}
}

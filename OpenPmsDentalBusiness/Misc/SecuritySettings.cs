// BUGS-ACCESS (docs/port-notes/BUGS-ACCESS.md): one way to save a setting that decides how people sign in and what they may change, for the two windows
// that have them (Global Security Settings, and Preferences, Enterprise - General). Each change is logged under Security Admin with the old and the new
// value (the global lock's under SecurityGlobal), and strong passwords turned off takes the users' marks off, in either window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDentalBusiness {
	public static class SecuritySettings {
		///<summary>The settings both windows have, by the words the windows show.</summary>
		public const string LABEL_MUST_BE_STRONG="Passwords must be strong";
		public const string LABEL_STRONG_SPECIAL="Strong passwords require special character";
		public const string LABEL_WEAK_TO_STRONG="Force password change if not strong";
		public const string LABEL_LOG_OFF_MINUTES="Automatic logoff time in minutes";
		public const string LABEL_MANUAL_ENTRY="Manually enter log on credentials";

		///<summary>Who may change them: the same in both windows.</summary>
		public static bool IsAuthorized() {
			Meth.NoCheckMiddleTierRole();
			return Security.IsAuthorized(EnumPermType.SecurityAdmin,true);
		}

		///<summary>Each Update returns true when the value changed; the caller then signals InvalidType.Prefs.</summary>
		public static bool UpdateBool(PrefName prefName,bool isOn,string label) {
			Meth.NoCheckMiddleTierRole();
			bool isOnOld=PrefC.GetBool(prefName);
			if(!Prefs.UpdateBool(prefName,isOn)) {
				return false;
			}
			if(prefName==PrefName.PasswordsMustBeStrong && !isOn && !Api.PreferencesArea.PreferenceSave.IsApis(prefName.ToString())) {//the OpenPMS API takes them off with the save
				Userods.ResetStrongPasswordFlags();
			}
			Log(prefName,label,OdOptions.GetOnOff(isOnOld),OdOptions.GetOnOff(isOn));
			return true;
		}

		public static bool UpdateInt(PrefName prefName,int value,string label) {
			Meth.NoCheckMiddleTierRole();
			int valueOld=PrefC.GetInt(prefName);
			if(!Prefs.UpdateInt(prefName,value)) {
				return false;
			}
			Log(prefName,label,POut.Int(valueOld),POut.Int(value));
			return true;
		}

		///<summary>For a text that is no secret.</summary>
		public static bool UpdateString(PrefName prefName,string value,string label) {
			Meth.NoCheckMiddleTierRole();
			string valueOld=PrefC.GetString(prefName);
			if(!Prefs.UpdateString(prefName,value)) {
				return false;
			}
			Log(prefName,label,valueOld,value);
			return true;
		}

		///<summary>A preference that holds a user group (0, none), logged by the groups' names.</summary>
		public static bool UpdateUserGroup(PrefName prefName,long userGroupNum,string label) {
			Meth.NoCheckMiddleTierRole();
			long userGroupNumOld=PrefC.GetLong(prefName);
			if(!Prefs.UpdateLong(prefName,userGroupNum)) {
				return false;
			}
			Log(prefName,label,UserGroups.GetGroup(userGroupNumOld)?.Description??"",UserGroups.GetGroup(userGroupNum)?.Description??"");
			return true;
		}

		private static void Log(PrefName prefName,string label,string valueOld,string valueNew) {
			//A part of the global lock is logged where the Global Lock window logs it.
			OdOptions.LogChange(prefName==PrefName.SecurityLockIncludesAdmin ? EnumPermType.SecurityGlobal : EnumPermType.SecurityAdmin,label,prefName.ToString(),valueOld,valueNew);
		}
	}
}

// ANS-ACCESS (docs/port-notes/ANS-ACCESS.md, "Who may change what of a user"): what only a user with Security Admin does to a user (owner, 2026-12-25), outside of the windows, so that every place
// asks the same. The OpenPMS API refuses the same once it saves users.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDentalBusiness {
	public static class UserRules {
		public static bool IsAdmin(Userod userod) {
			Meth.NoCheckMiddleTierRole();
			return GroupPermissions.HasPermission(userod,EnumPermType.SecurityAdmin,0);
		}

		private static bool IsAdminSignedIn() {
			return Security.IsAuthorized(EnumPermType.SecurityAdmin,true);
		}

		///<summary>Why the signed-in user may not change this user's badge, or give them this number; "" when they may. An administrator's badge is changed by administrators only, and nobody gets a
		///number that another shown user has, since such a badge signs in neither. badgeId: null while no number is chosen yet.</summary>
		public static string GetRefusalOfBadge(Userod userod,string? badgeId) {
			Meth.NoCheckMiddleTierRole();
			bool isAdminSignedIn=IsAdminSignedIn();
			if(!isAdminSignedIn && userod.UserNum!=0 && IsAdmin(userod)) {
				return Lans.g("UserRules","This user has Security Admin. Only a user with Security Admin can change their badge.");
			}
			if(isAdminSignedIn && SecurityCalls.IsOn()) {
				return "";//MA-ROUTE-SECURITY: the OpenPMS API refuses a number that another shown user has (409 badge_in_use)
			}
			List<Userod> listUserodsOther=UserLogOn.GetBadgeCompared(badgeId)=="" ? new List<Userod>() : Userods.GetUsersByBadgeId(badgeId).FindAll(x => x.UserNum!=userod.UserNum);
			if(!isAdminSignedIn && listUserodsOther.Exists(x => IsAdmin(x))) {
				return Lans.g("UserRules","This badge belongs to a user with Security Admin. Only a user with Security Admin can give it to somebody else.");
			}
			if(listUserodsOther.Count>0) {
				return Lans.g("UserRules","Another user has this badge number already:")+" "+string.Join(", ",listUserodsOther.Select(x => x.UserName))+"\r\n"
					+Lans.g("UserRules","A badge belongs to one user only. Take the number away from the other user first, or enter another one.");
			}
			return "";
		}

		///<summary>Why the signed-in user, who may only add users (Add New User), may not add this one; "" when they may. Without Security Admin a new user gets no provider, no DoseSpot ID that
		///somebody else has, and no clinic that whoever adds them can't use; nor every clinic from somebody who is restricted to some.</summary>
		public static string GetRefusalOfNewUser(long provNum,bool hasErxIdOfOther,bool isRestricted,List<long> listClinicNums) {
			Meth.NoCheckMiddleTierRole();
			if(IsAdminSignedIn()) {
				return "";
			}
			if(provNum!=0) {
				return GetTextProvider();
			}
			if(hasErxIdOfOther) {
				return GetTextErxId();
			}
			if(!PrefC.HasClinicsEnabled || !Security.CurUser.ClinicIsRestricted) {
				return "";
			}
			List<Clinic> listClinics=Clinics.GetForUserod(Security.CurUser);
			return isRestricted && listClinicNums.All(x => listClinics.Exists(y => y.ClinicNum==x)) ? "" : GetTextClinics();
		}

		///<summary>The rules of a new user where one is stored (Userods.Insert), as Userods.UpdateBadgeId has those of a badge; "" when there is nothing to refuse, also while nobody is signed in. A
		///dental school's students and instructors keep the provider they are made with, and eClinicalWorks brings its own users.</summary>
		public static string GetRefusalAtInsert(Userod userod,List<long> listUserGroupNums) {
			Meth.NoCheckMiddleTierRole();
			if(Security.CurUser==null) {
				return "";
			}
			string refusalBadge=GetRefusalOfBadge(userod,userod.BadgeId);
			if(refusalBadge!="" || IsAdminSignedIn()) {
				return refusalBadge;
			}
			bool IsOnlyIn(long userGroupNum) => listUserGroupNums.Count==1 && listUserGroupNums[0]==userGroupNum;
			if(userod.ProvNum!=0 && ((Security.IsAuthorized(EnumPermType.AdminDentalStudents,true) && IsOnlyIn(PrefC.GetLong(PrefName.SecurityGroupForStudents)))
				|| (Security.IsAuthorized(EnumPermType.ProviderAdd,true) && IsOnlyIn(PrefC.GetLong(PrefName.SecurityGroupForInstructors)))))
			{
				return "";
			}
			if(userod.ProvNum==0 && Programs.UsingEcwTightOrFullMode() && IsOnlyIn(PIn.Long(ProgramProperties.GetPropVal(ProgramName.eClinicalWorks,"DefaultUserGroup")))) {
				return "";
			}
			if(!Security.IsAuthorized(EnumPermType.AddNewUser,true)) {
				return Lans.g("UserRules","Only a user with Security Admin or Add New User can add a user.");
			}
			if(!IsOnlyIn(PrefC.GetLong(PrefName.DefaultUserGroup))) {
				return Lans.g("FormUserEdit","This user must be assigned to the default user group.");
			}
			return UserGroups.GetRefusalAddUser()!="" ? UserGroups.GetRefusalAddUser()
				: GetRefusalOfNewUser(userod.ProvNum,hasErxIdOfOther:false,userod.ClinicIsRestricted,new List<long> { userod.ClinicNum });
		}

		///<summary>The rule of the DoseSpot IDs where they are stored (UserOdPrefs.Sync), since a new user is stored before them; "" when there is nothing to refuse, also while nobody is signed in. An
		///ID that somebody else has is given only by a user with Security Admin.</summary>
		public static string GetRefusalOfErxIds(List<UserOdPref> listUserOdPrefsNew,List<UserOdPref> listUserOdPrefsOld) {
			Meth.NoCheckMiddleTierRole();
			if(Security.CurUser==null || IsAdminSignedIn()) {
				return "";
			}
			long programNumErx=Programs.GetCur(ProgramName.eRx)?.ProgramNum??0;
			List<UserOdPref> listUserOdPrefsChanged=listUserOdPrefsNew.FindAll(x => x.FkeyType==UserOdFkeyType.Program && x.Fkey==programNumErx
				&& !listUserOdPrefsOld.Exists(y => y.UserOdPrefNum==x.UserOdPrefNum && y.UserNum==x.UserNum && DoseSpot.TrimUserId(y.ValueString)==DoseSpot.TrimUserId(x.ValueString)));
			bool isOfOther=listUserOdPrefsChanged.GroupBy(x => x.UserNum).Any(x => DoseSpot.GetUserIdsOfOthers(x.Key,x.Select(y => y.ValueString)).Count>0);
			return isOfOther ? GetTextErxId() : "";
		}

		private static string GetTextErxId() {
			return Lans.g("UserRules","Another user has this DoseSpot User ID. Only a user with Security Admin can give it to a new user.");
		}

		public static string GetTextProvider() {
			Meth.NoCheckMiddleTierRole();
			return Lans.g("UserRules","Only a user with Security Admin can choose a provider for a new user.");
		}

		public static string GetTextClinics() {
			Meth.NoCheckMiddleTierRole();
			return Lans.g("UserRules","You are restricted to clinics. Choose a default clinic and the restricted clinics among your own: only a user with Security Admin can give a new user other clinics, or All.");
		}
	}
}

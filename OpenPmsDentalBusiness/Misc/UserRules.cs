// ANS-ACCESS (docs/port-notes/ANS-ACCESS.md, "Who may change what of a user"): what only a user with Security Admin does to a user (owner, 2026-12-25), outside of the windows, so that every place
// asks the same. The OpenPMS API refuses the same once it saves users.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class UserRules {
		public static bool IsAdmin(Userod userod) {
			Meth.NoCheckMiddleTierRole();
			return GroupPermissions.HasPermission(userod,EnumPermType.SecurityAdmin,0);
		}

		private static bool IsAdminSignedIn() {
			return Security.IsAuthorized(EnumPermType.SecurityAdmin,true);
		}

		///<summary>Why the signed-in user may not change this user's badge, or give them this number; "" when they may. An administrator's badge is changed by administrators only, and an administrator's
		///number is given to nobody else by others. badgeId: null while no number is chosen yet.</summary>
		public static string GetRefusalOfBadge(Userod userod,string? badgeId) {
			Meth.NoCheckMiddleTierRole();
			if(IsAdminSignedIn()) {
				return "";
			}
			if(userod.UserNum!=0 && IsAdmin(userod)) {
				return Lans.g("UserRules","This user has Security Admin. Only a user with Security Admin can change their badge.");
			}
			if(UserLogOn.GetBadgeCompared(badgeId)!="" && Userods.GetUsersByBadgeId(badgeId).Exists(x => x.UserNum!=userod.UserNum && IsAdmin(x))) {
				return Lans.g("UserRules","This badge belongs to a user with Security Admin. Only a user with Security Admin can give it to somebody else.");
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
				return Lans.g("UserRules","Another user has this DoseSpot User ID. Only a user with Security Admin can give it to a new user.");
			}
			if(!PrefC.HasClinicsEnabled || !Security.CurUser.ClinicIsRestricted) {
				return "";
			}
			List<Clinic> listClinics=Clinics.GetForUserod(Security.CurUser);
			return isRestricted && listClinicNums.All(x => listClinics.Exists(y => y.ClinicNum==x)) ? "" : GetTextClinics();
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

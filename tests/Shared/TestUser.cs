// A user of the scratch database with exactly the permissions a test names, signed in for the length of a using block. The user before is signed in
// again afterwards; the rows go with the scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalTests {
	internal sealed class TestUser:IDisposable {
		private readonly Userod? _userodWas=Security.CurUser;
		private readonly long _userGroupNum;
		public readonly Userod Userod;

		///<summary>Signs in a new user who has only these permissions, without a date limit.</summary>
		public TestUser(params EnumPermType[] arrayPermTypes) {
			string name="Synthetic "+Guid.NewGuid().ToString("N").Substring(0,12);
			_userGroupNum=UserGroups.Insert(new UserGroup { Description=name });
			UserGroups.RefreshCache();
			Userod=new Userod { UserName=name };
			//Made as if nobody were signed in: what a signed-in user may give a new one (UserRules) is not what this is for.
			Userod? userodSignedIn=Security.CurUser;
			Security.CurUser=null;
			try {
				Userod.UserNum=Userods.Insert(Userod,new List<long> { _userGroupNum });
			}
			finally {
				Security.CurUser=userodSignedIn;
			}
			foreach(EnumPermType permType in arrayPermTypes) {
				Grant(permType);
			}
			Userods.RefreshCache();
			UserGroupAttaches.RefreshCache();
			GroupPermissions.RefreshCache();
			Security.CurUser=Userod;
		}

		///<summary>daysNewer: only for dates of the last so many days.</summary>
		public TestUser Grant(EnumPermType permType,int daysNewer=0) {
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=_userGroupNum,PermType=permType,NewerDays=daysNewer });
			GroupPermissions.RefreshCache();
			return this;
		}

		public void Dispose() {
			Security.CurUser=_userodWas;
		}
	}
}

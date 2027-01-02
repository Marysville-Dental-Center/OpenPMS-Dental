using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Linq;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class UserGroups {
		#region CachePattern

		private class UserGroupCache : CacheListAbs<UserGroup> {
			protected override List<UserGroup> GetCacheFromDb() {
				string command="SELECT * from usergroup ORDER BY Description";
				return Crud.UserGroupCrud.SelectMany(command);
			}
			protected override List<UserGroup> TableToList(DataTable table) {
				return Crud.UserGroupCrud.TableToList(table);
			}
			protected override UserGroup Copy(UserGroup userGroup) {
				return userGroup.Copy();
			}
			protected override DataTable ListToTable(List<UserGroup> listUserGroups) {
				return Crud.UserGroupCrud.ListToTable(listUserGroups,"UserGroup");
			}
			protected override void FillCacheIfNeeded() {
				UserGroups.GetTableFromCache(false);
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static UserGroupCache _userGroupCache=new UserGroupCache();

		public static List<UserGroup> GetDeepCopy(bool isShort=false) {
			return _userGroupCache.GetDeepCopy(isShort);
		}

		public static UserGroup GetFirstOrDefault(Func<UserGroup,bool> match,bool isShort=false) {
			return _userGroupCache.GetFirstOrDefault(match,isShort);
		}

		public static List<UserGroup> GetWhere(Predicate<UserGroup> match,bool isShort=false) {
			return _userGroupCache.GetWhere(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_userGroupCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool refreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),refreshCache);
				_userGroupCache.FillCacheFromTable(table);
				return table;
			}
			return _userGroupCache.GetTableFromCache(refreshCache);
		}

		public static void ClearCache() {
			_userGroupCache.ClearCache();
		}
		#endregion

		///<summary>A list of all user groups, ordered by description.</summary>
		public static List<UserGroup> GetList() {
			Meth.NoCheckMiddleTierRole();
			return GetDeepCopy(false);
		}

		///<summary></summary>
		public static void Update(UserGroup userGroup){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),userGroup);
				return;
			}
			if(SecurityCalls.IsOn()) {//MA-ROUTE-SECURITY
				GroupSaves.Rename(userGroup,GetGroup(userGroup.UserGroupNum)?.Description);
				return;
			}
			Crud.UserGroupCrud.Update(userGroup);
		}

		///<summary></summary>
		public static long Insert(UserGroup userGroup) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				userGroup.UserGroupNum=Meth.GetLong(MethodBase.GetCurrentMethod(),userGroup);
				return userGroup.UserGroupNum;
			}
			if(SecurityCalls.IsOn()) {//MA-ROUTE-SECURITY
				return GroupSaves.Insert(userGroup);
			}
			return Crud.UserGroupCrud.Insert(userGroup);
		}

		///<summary>Checks for dependencies first</summary>
		public static void Delete(UserGroup userGroup){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),userGroup);
				return;
			}
			if(SecurityCalls.IsOn()) {//MA-ROUTE-SECURITY: with these checks and the group's permissions
				GroupSaves.Delete(userGroup);
				return;
			}
			string command="SELECT COUNT(*) FROM usergroupattach WHERE UserGroupNum='"
				+POut.Long(userGroup.UserGroupNum)+"'";
			DataTable table=Db.GetTable(command);
			if(table.Rows[0][0].ToString()!="0"){
				throw new Exception(Lans.g("UserGroups","Must move users to another group first."));
			}
			if(PrefC.GetLong(PrefName.SecurityGroupForStudents)==userGroup.UserGroupNum) {
				throw new Exception(Lans.g("UserGroups","Group is the default group for students and cannot be deleted.  Change the default student group before deleting."));
			}
			if(PrefC.GetLong(PrefName.SecurityGroupForInstructors)==userGroup.UserGroupNum) {
				throw new Exception(Lans.g("UserGroups","Group is the default group for instructors and cannot be deleted.  Change the default instructors group before deleting."));
			}
			command= "DELETE FROM usergroup WHERE UserGroupNum='"
				+POut.Long(userGroup.UserGroupNum)+"'";
			Db.NonQ(command);
			command="DELETE FROM grouppermission WHERE UserGroupNum='"
				+POut.Long(userGroup.UserGroupNum)+"'";
			Db.NonQ(command);
			//The group's grants of the program's own permissions (FORK-ROWS).
			command="DELETE FROM "+GroupPermissions.TABLE_FORK_GROUP_PERMISSION+" WHERE UserGroupNum="+POut.Long(userGroup.UserGroupNum);
			Db.NonQ(command);
		}
		
		///<summary></summary>
		public static UserGroup GetGroup(long userGroupNum) {
			Meth.NoCheckMiddleTierRole();
			return GetFirstOrDefault(x => x.UserGroupNum==userGroupNum);
		}

		///<summary>Returns a list of usergroups given a list of usergroupnums.</summary>
		public static List<UserGroup> GetList(List<long> listUserGroupNums) {
			Meth.NoCheckMiddleTierRole();
			List<UserGroup> listUserGroupsRet = new List<UserGroup>();
			List<UserGroup> listUserGroups=GetList();
			for(int i=0;i<listUserGroupNums.Count;i++) {
				UserGroup userGroup = listUserGroups.FirstOrDefault(x => x.UserGroupNum == listUserGroupNums[i]);
				if(userGroup != null) { //should never be null.
					listUserGroupsRet.Add(listUserGroups.FirstOrDefault(x => x.UserGroupNum == listUserGroupNums[i]));
				}
			}
			return listUserGroupsRet;
		}

		///<summary>Returns a list of UserGroups that are associated to the permission passed in.</summary>
		public static List<UserGroup> GetForPermission(EnumPermType permissions) {
			Meth.NoCheckMiddleTierRole();
			if(GroupPermissions.IsReserved(permissions)) {//HQPERMS: no group holds a reserved permission, whatever the rows say.
				return new List<UserGroup>();
			}
			List<long> listUserGroupNums=GroupPermissions.GetWhere(x => x.PermType==permissions)
				.Select(x => x.UserGroupNum)
				.Distinct()
				.ToList();
			return GetWhere(x => listUserGroupNums.Contains(x.UserGroupNum));
		}

		///<summary>Returns a list of usergroups for a given user. 
		///Returns an empty list if the user is not associated to any user groups. (should never happen)</summary>
		public static List<UserGroup> GetForUser(long userNum) {
			Meth.NoCheckMiddleTierRole();
			//get the user group attaches.
			return GetList(UserGroupAttaches.GetForUser(userNum).Select(x => x.UserGroupNum).ToList());
		}

		///<summary>Why a user with the permission Add New User, but without Security Admin, cannot add one now: the default user group, the only one they can give, has Security Admin (GroupPermissions.
		///Insert refuses that now; a practice can have it from before). "" when they can.</summary>
		public static string GetRefusalAddUser() {
			Meth.NoCheckMiddleTierRole();
			if(!IsAdminGroup(new List<long> { PrefC.GetLong(PrefName.DefaultUserGroup) })) {
				return "";
			}
			return Lans.g("FormSecurity","The default user group for new users has Security Admin, so only a user with Security Admin can add a user now. Ask one to choose another default group in Global "
				+"Security Settings.");
		}

		///<summary>Returns true if at least one of the usergroups passed in has the SecurityAdmin permission.</summary>
		public static bool IsAdminGroup(List<long> listUserGroupNums) {
			Meth.NoCheckMiddleTierRole();
			List<GroupPermission> listGroupPermissionsAdmin=GroupPermissions.GetWhere(x => x.PermType==EnumPermType.SecurityAdmin);
			if(listUserGroupNums.Any(x => listGroupPermissionsAdmin.Select(y => y.UserGroupNum).Contains(x))) {
				return true;
			}
			return false;
		}
	}
 
	

	
}














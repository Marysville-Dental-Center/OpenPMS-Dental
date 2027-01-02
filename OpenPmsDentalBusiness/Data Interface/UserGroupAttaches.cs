using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;
using System.Linq;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class UserGroupAttaches{
		//If this table type will exist as cached data, uncomment the Cache Pattern region below and edit.

		#region Cache Pattern
		//This region can be eliminated if this is not a table type with cached data.
		//If leaving this region in place, be sure to add GetTableFromCache and FillCacheFromTable to the Cache.cs file with all the other Cache types.
		//Also, consider making an invalid type for this class in Cache.GetAllCachedInvalidTypes() if needed.

		private class UserGroupAttachCache : CacheListAbs<UserGroupAttach> {
			protected override List<UserGroupAttach> GetCacheFromDb() {
				string command="SELECT * FROM usergroupattach";
				return Crud.UserGroupAttachCrud.SelectMany(command);
			}
			protected override List<UserGroupAttach> TableToList(DataTable table) {
				return Crud.UserGroupAttachCrud.TableToList(table);
			}
			protected override UserGroupAttach Copy(UserGroupAttach userGroupAttach) {
				return userGroupAttach.Copy();
			}
			protected override DataTable ListToTable(List<UserGroupAttach> listUserGroupAttaches) {
				return Crud.UserGroupAttachCrud.ListToTable(listUserGroupAttaches,"UserGroupAttach");
			}
			protected override void FillCacheIfNeeded() {
				UserGroupAttaches.GetTableFromCache(false);
			}
			//protected override bool IsInListShort(UserGroupAttach userGroupAttach) {
			//	return true;//Either change this method or delete it.
			//}
		}

		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static UserGroupAttachCache _userGroupAttachCache=new UserGroupAttachCache();

		public static List<UserGroupAttach> GetWhere(Predicate<UserGroupAttach> match,bool isShort=false) {
			return _userGroupAttachCache.GetWhere(match,isShort);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			Meth.NoCheckMiddleTierRole();
			_userGroupAttachCache.FillCacheFromTable(table);
		}

		///<summary>Returns the cache in the form of a DataTable. Always refreshes the ClientWeb's cache.</summary>
		///<param name="refreshCache">If true, will refresh the cache if RemotingRole is ClientDirect or ServerWeb.</param> 
		public static DataTable GetTableFromCache(bool refreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),refreshCache);
				_userGroupAttachCache.FillCacheFromTable(table);
				return table;
			}
			return _userGroupAttachCache.GetTableFromCache(refreshCache);
		}

		public static void ClearCache() {
			_userGroupAttachCache.ClearCache();
		}

		public static void RefreshCache() {
			GetTableFromCache(true);
		}
		#endregion Cache Pattern
		
		#region Get Methods
		///<summary>Returns all usergroupattaches for a single user from the cache.</summary>
		public static List<UserGroupAttach> GetForUser(long userNum) {
			Meth.NoCheckMiddleTierRole();
			return GetWhere(x => x.UserNum == userNum);
		}

		public static List<UserGroupAttach> GetForUserGroup(long userGroupNum) {
			Meth.NoCheckMiddleTierRole();
			return GetWhere(x => x.UserGroupNum== userGroupNum);
		}

		///<summary>Gets a list of UserGroupAttaches from the database with filters for userGroupNum and userNum. 
		///This method is for use by the API, please notify the API team before changing.</summary>
		public static List<UserGroupAttach> GetGroupAttachesForApi(int limit,int offset,long userGroupNum,long userNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<UserGroupAttach>>(MethodBase.GetCurrentMethod(),limit,offset,userGroupNum,userNum);
			}
			string command="SELECT * FROM usergroupattach ";
			if(userGroupNum>0) {
				command+="WHERE UserGroupNum="+POut.Long(userGroupNum)+" ";
			}
			if(userNum>0) {
				command+="WHERE UserNum="+POut.Long(userNum)+" ";
			}
			command+="ORDER BY UserGroupAttachNum "
				+"LIMIT "+POut.Int(offset)+", "+POut.Int(limit);
			return Crud.UserGroupAttachCrud.SelectMany(command);
		}

		///<summary>Pass in a list of UserGroups and return a distinct list of longs for the UserNums</summary>
		public static List<long> GetUserNumsForUserGroups(List<UserGroup> listUserGroups) {
			Meth.NoCheckMiddleTierRole();
			return GetUserNumsForUserGroups(listUserGroups.Select(x => x.UserGroupNum).ToList());
		}

		///<summary>Pass in a list of UserGroupNums and return a distinct list of longs for the UserNums</summary>
		public static List<long> GetUserNumsForUserGroups(List<long> listUserGroupNums) {
			Meth.NoCheckMiddleTierRole();
			return GetWhere(x => listUserGroupNums.Contains(x.UserGroupNum)).Select(x => x.UserNum).Distinct().ToList();
		}

		#endregion

		#region Insert
		///<summary></summary>
		public static long Insert(UserGroupAttach userGroupAttach) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				userGroupAttach.UserGroupAttachNum=Meth.GetLong(MethodBase.GetCurrentMethod(),userGroupAttach);
				return userGroupAttach.UserGroupAttachNum;
			}
			SecurityCalls.CheckDirect("UserGroupAttaches.Insert");//MA-ROUTE-SECURITY
			return Crud.UserGroupAttachCrud.Insert(userGroupAttach);
		}
		#endregion

		#region Delete
		public static void Delete(UserGroupAttach userGroupAttach) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),userGroupAttach);
				return;
			}
			SecurityCalls.CheckDirect("UserGroupAttaches.Delete");//MA-ROUTE-SECURITY
			Crud.UserGroupAttachCrud.Delete(userGroupAttach.UserGroupAttachNum);
		}

		///<summary>Does not add a new usergroupattach if the passed-in userCur is already attached to userGroup.</summary>
		public static void AddForUser(Userod userod,long userGroupNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),userod,userGroupNum);
				return;
			}
			SecurityCalls.CheckDirect("UserGroupAttaches.AddForUser");//MA-ROUTE-SECURITY
			if(!userod.IsInUserGroup(userGroupNum)) {
				UserGroupAttach userGroupAttach = new UserGroupAttach();
				userGroupAttach.UserGroupNum = userGroupNum;
				userGroupAttach.UserNum = userod.UserNum;
				Crud.UserGroupAttachCrud.Insert(userGroupAttach);
			}
		}

		///<summary>Pass in the user and all of the userGroups that the user should be attached to.
		///Detaches the userCur from any usergroups that are not in the given list.
		///Returns a count of how many user group attaches were affected.</summary>
		public static long SyncForUser(Userod userod,List<long> listUserGroupNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),userod,listUserGroupNums);
			}
			SecurityCalls.CheckDirect("UserGroupAttaches.SyncForUser");//MA-ROUTE-SECURITY
			long rowsChanged=0;
			for(int i=0;i<listUserGroupNums.Count;i++) {
				if(!userod.IsInUserGroup(listUserGroupNums[i])) {
					UserGroupAttach userGroupAttach = new UserGroupAttach();
					userGroupAttach.UserGroupNum = listUserGroupNums[i];
					userGroupAttach.UserNum = userod.UserNum;
					Crud.UserGroupAttachCrud.Insert(userGroupAttach);
					rowsChanged++;
				}
			}
			List<UserGroupAttach> listUserGroupAttaches=UserGroupAttaches.GetForUser(userod.UserNum);
			for(int i=0;i<listUserGroupAttaches.Count;i++) {
				if(!listUserGroupNums.Contains(listUserGroupAttaches[i].UserGroupNum)) {
					Crud.UserGroupAttachCrud.Delete(listUserGroupAttaches[i].UserGroupAttachNum);
					rowsChanged++;
				}
			}
			return rowsChanged;
		}

		#endregion
	}
}
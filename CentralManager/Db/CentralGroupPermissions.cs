using OpenPmsDentalBusiness;
using System.Collections.Generic;

namespace CentralManager {
	public class CentralGroupPermissions {

		///<summary>Syncs the database to reflect what is contained within listNew. Writes the difference only, new grants first: the tables have no transactions, and a push that stops in between
		///must not leave a group without its rights.</summary>
		public static void Sync(List<GroupPermission> listNew,List<GroupPermission> listDB) {
			for(int i=0;i < listNew.Count;i++) {
				if(!listDB.Exists(x => IsSame(x,listNew[i]))) {
					GroupPermissions.InsertNoCache(listNew[i]);
				}
			}
			for(int i=0;i < listDB.Count;i++) {
				if(!listNew.Exists(x => IsSame(x,listDB[i]))) {
					GroupPermissions.DeleteNoCache(listDB[i]);
				}
			}
		}

		///<summary>Everything but the key, which differs between databases; as GroupPermissions.DeleteNoCache finds a grant.</summary>
		private static bool IsSame(GroupPermission groupPermission1,GroupPermission groupPermission2) {
			return groupPermission1.UserGroupNum==groupPermission2.UserGroupNum
				&& groupPermission1.PermType==groupPermission2.PermType
				&& groupPermission1.FKey==groupPermission2.FKey
				&& groupPermission1.NewerDays==groupPermission2.NewerDays
				&& groupPermission1.NewerDate.Date==groupPermission2.NewerDate.Date;
		}
	}
}

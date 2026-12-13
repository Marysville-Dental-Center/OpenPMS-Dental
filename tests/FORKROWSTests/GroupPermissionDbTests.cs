// FORK-ROWS (docs/specs/fork-rows.md, section 2) on the scratch database: every way the program writes a grant puts it in the table of its
// permission and nowhere else, the cache and Security read both tables, a stray grant of the program's numbers in grouppermission is ignored,
// deleting a user group removes its grants from both tables, and turning inventory tracking on grants Inventory Adjust once, in
// forkgrouppermission. Synthetic user groups only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace FORKROWSTests {
	[TestClass]
	public class GroupPermissionDbTests {
		private const string OD="grouppermission";
		private const string FORK="forkgrouppermission";

		[TestInitialize]
		public void TestInitialize() {
			ForkRowsDb.Begin();
		}

		private static long CountRows(string table,long userGroupNum,EnumPermType permType) {
			return ForkRowsDb.Count(table,"UserGroupNum="+userGroupNum+" AND PermType="+(int)permType);
		}

		private static GroupPermission NewGrant(long userGroupNum,EnumPermType permType,long fKey=0) {
			return new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,FKey=fKey,NewerDate=DateTime.MinValue,NewerDays=0 };
		}

		[TestMethod]
		public void TheScratchDatabase_HasNoRowOfTheProgramLeftInGrouppermission() {
			CollectionAssert.AreEqual(new List<string>(),ForkRowsCheck.GetProblems(),"Step 2026121241 moved every grant of the program's own permissions.");
			Assert.IsTrue(GroupPermissions.HasForkTable());
			Assert.IsTrue(ForkRowsDb.Count(FORK,"1=1")>0,"The seed's administrators hold the program's permissions the grant steps gave them.");
		}

		[TestMethod]
		public void InsertUpdateDelete_EachGrantInTheTableOfItsPermission_AndNowhereElse() {
			long userGroupNum=ForkRowsDb.NewUserGroup("Rows insert");
			GroupPermission grantOd=NewGrant(userGroupNum,EnumPermType.AppointmentEdit);
			GroupPermission grantFork=NewGrant(userGroupNum,EnumPermType.MaintenanceSetup);
			GroupPermissions.Insert(grantOd);
			GroupPermissions.Insert(grantFork);
			Assert.AreEqual(1,CountRows(OD,userGroupNum,EnumPermType.AppointmentEdit));
			Assert.AreEqual(0,CountRows(FORK,userGroupNum,EnumPermType.AppointmentEdit));
			Assert.AreEqual(1,CountRows(FORK,userGroupNum,EnumPermType.MaintenanceSetup));
			Assert.AreEqual(0,CountRows(OD,userGroupNum,EnumPermType.MaintenanceSetup));
			Assert.AreEqual(grantFork.GroupPermNum.ToString(),ForkRowsDb.Scalar("SELECT ForkGroupPermNum FROM forkgrouppermission WHERE UserGroupNum="+userGroupNum),
				"A grant of the program's permissions carries its forkgrouppermission key.");
			//Update by the key of its own table.
			grantFork.FKey=5;
			GroupPermissions.Update(grantFork);
			Assert.AreEqual("5",ForkRowsDb.Scalar("SELECT FKey FROM forkgrouppermission WHERE ForkGroupPermNum="+grantFork.GroupPermNum));
			Assert.AreEqual("0",ForkRowsDb.Scalar("SELECT FKey FROM grouppermission WHERE GroupPermNum="+grantOd.GroupPermNum));
			Assert.ThrowsExactly<Exception>(() => GroupPermissions.Update(new GroupPermission { GroupPermNum=grantFork.GroupPermNum,UserGroupNum=userGroupNum,
				PermType=EnumPermType.MaintenanceSetup,NewerDays=3 }),"The program's permissions take no date limit.");
			GroupPermissions.UpdateNoCache(NewGrant(userGroupNum,EnumPermType.MaintenanceSetup,fKey:6).Let(x => x.GroupPermNum=grantFork.GroupPermNum));
			Assert.AreEqual("6",ForkRowsDb.Scalar("SELECT FKey FROM forkgrouppermission WHERE ForkGroupPermNum="+grantFork.GroupPermNum));
			//Delete by key: only the row of its own table, even where the other table has a row with the same number.
			long countOdBefore=ForkRowsDb.Count(OD,"1=1");
			GroupPermissions.Delete(grantFork);
			Assert.AreEqual(0,CountRows(FORK,userGroupNum,EnumPermType.MaintenanceSetup));
			Assert.AreEqual(countOdBefore,ForkRowsDb.Count(OD,"1=1"),"No grouppermission row went with it.");
			//InsertNoCache and DeleteNoCache (the Central Manager's sync) by every column.
			GroupPermissions.InsertNoCache(NewGrant(userGroupNum,EnumPermType.CommContacts,fKey:2));
			Assert.AreEqual(1,CountRows(FORK,userGroupNum,EnumPermType.CommContacts));
			GroupPermissions.DeleteNoCache(NewGrant(userGroupNum,EnumPermType.CommContacts,fKey:2));
			Assert.AreEqual(0,CountRows(FORK,userGroupNum,EnumPermType.CommContacts));
			GroupPermissions.Delete(grantOd);
			Assert.AreEqual(0,CountRows(OD,userGroupNum,EnumPermType.AppointmentEdit));
		}

		[TestMethod]
		public void Sync_WritesEachKindToItsTable_AndGivesAnInsertedGrantItsKey() {
			long userGroupNum=ForkRowsDb.NewUserGroup("Rows sync");
			GroupPermission grantOd=NewGrant(userGroupNum,EnumPermType.Setup);
			GroupPermission grantFork=NewGrant(userGroupNum,EnumPermType.ImageAdjustPresets);
			GroupPermission grantFork2=NewGrant(userGroupNum,EnumPermType.InventoryAdjust);
			Assert.IsTrue(GroupPermissions.Sync(new List<GroupPermission> { grantFork2,grantOd,grantFork },new List<GroupPermission>()));
			Assert.AreEqual(1,CountRows(OD,userGroupNum,EnumPermType.Setup));
			Assert.AreEqual(1,CountRows(FORK,userGroupNum,EnumPermType.ImageAdjustPresets));
			Assert.AreEqual(1,CountRows(FORK,userGroupNum,EnumPermType.InventoryAdjust));
			Assert.AreEqual(0,ForkRowsDb.Count(OD,"UserGroupNum="+userGroupNum+" AND PermType>="+ForkEnums.FIRST_VALUE));
			Assert.AreEqual(grantFork.GroupPermNum.ToString(),ForkRowsDb.Scalar("SELECT ForkGroupPermNum FROM forkgrouppermission WHERE UserGroupNum="+userGroupNum
				+" AND PermType="+(int)EnumPermType.ImageAdjustPresets));
			Assert.AreEqual(grantFork2.GroupPermNum.ToString(),ForkRowsDb.Scalar("SELECT ForkGroupPermNum FROM forkgrouppermission WHERE UserGroupNum="+userGroupNum
				+" AND PermType="+(int)EnumPermType.InventoryAdjust));
			//Removing one of each kind deletes it from its table only.
			List<GroupPermission> listOld=GroupPermissions.GetPermsNoCache(userGroupNum);
			Assert.AreEqual(3,listOld.Count,"GetPermsNoCache reads both tables.");
			List<GroupPermission> listNew=listOld.Where(x => x.PermType==EnumPermType.InventoryAdjust).Select(x => x.Copy()).ToList();
			Assert.IsTrue(GroupPermissions.Sync(listNew,listOld));
			Assert.AreEqual(0,CountRows(OD,userGroupNum,EnumPermType.Setup));
			Assert.AreEqual(0,CountRows(FORK,userGroupNum,EnumPermType.ImageAdjustPresets));
			Assert.AreEqual(1,CountRows(FORK,userGroupNum,EnumPermType.InventoryAdjust));
			Assert.IsFalse(GroupPermissions.Sync(listNew,GroupPermissions.GetPermsNoCache(userGroupNum)),"Nothing left to change.");
		}

		[TestMethod]
		public void RemoveDeleteAndGiveAll_TouchTheTableOfThePermissionOnly() {
			long userGroupNum=ForkRowsDb.NewUserGroup("Rows remove");
			GroupPermissions.Insert(NewGrant(userGroupNum,EnumPermType.AppointmentEdit));
			GroupPermissions.Insert(NewGrant(userGroupNum,EnumPermType.WorkflowSetup,fKey:3));
			GroupPermissions.Insert(NewGrant(userGroupNum,EnumPermType.WorkflowSetup,fKey:4));
			GroupPermissions.GiveUserGroupPermissionAll(userGroupNum,EnumPermType.WorkflowSetup);
			Assert.AreEqual(1,CountRows(FORK,userGroupNum,EnumPermType.WorkflowSetup),"The FKey rows give way to one row for all.");
			Assert.AreEqual("0",ForkRowsDb.Scalar("SELECT FKey FROM forkgrouppermission WHERE UserGroupNum="+userGroupNum));
			GroupPermissions.RemovePermission(userGroupNum,EnumPermType.WorkflowSetup);
			Assert.AreEqual(0,CountRows(FORK,userGroupNum,EnumPermType.WorkflowSetup));
			Assert.AreEqual(1,CountRows(OD,userGroupNum,EnumPermType.AppointmentEdit));
			GroupPermissions.Insert(NewGrant(userGroupNum,EnumPermType.AnalyticsDrillDown));
			GroupPermissions.DeleteForPermTypeAndUserGroup(EnumPermType.AnalyticsDrillDown,userGroupNum);
			Assert.AreEqual(0,CountRows(FORK,userGroupNum,EnumPermType.AnalyticsDrillDown));
			GroupPermissions.DeleteForPermTypeAndUserGroup(EnumPermType.AppointmentEdit,userGroupNum);
			Assert.AreEqual(0,CountRows(OD,userGroupNum,EnumPermType.AppointmentEdit));
		}

		///<summary>Set All and Set None on one group, as Security's buttons do: every permission it may hold, each in its own table, then none.</summary>
		[TestMethod]
		public void SetAllThenSetNone_OnOneGroup() {
			long userGroupNum=ForkRowsDb.NewUserGroup("Rows set all");
			List<EnumPermType> listPermTypes=Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Distinct()
				.Where(x => x!=EnumPermType.None && x!=EnumPermType.SecurityAdmin && !GroupPermissions.IsReserved(x)).ToList();
			foreach(EnumPermType permType in listPermTypes) {
				GroupPermissions.GiveUserGroupPermissionAll(userGroupNum,permType);
			}
			List<EnumPermType> listFork=listPermTypes.Where(x => ForkEnums.IsForkOnly(x)).ToList();
			Assert.AreEqual(listFork.Count,ForkRowsDb.Count(FORK,"UserGroupNum="+userGroupNum),"One row of each of the program's permissions.");
			Assert.AreEqual(0,ForkRowsDb.Count(OD,"UserGroupNum="+userGroupNum+" AND PermType>="+ForkEnums.FIRST_VALUE));
			Assert.AreEqual(0,ForkRowsDb.Count(FORK,"UserGroupNum="+userGroupNum+" AND PermType<"+ForkEnums.FIRST_VALUE));
			Assert.IsTrue(ForkRowsDb.Count(OD,"UserGroupNum="+userGroupNum)>100,"Open Dental's permissions in grouppermission.");
			GroupPermissions.RefreshCache();
			foreach(EnumPermType permType in listFork) {
				Assert.IsTrue(GroupPermissions.HasPermission(userGroupNum,permType,0),permType.ToString());
			}
			foreach(EnumPermType permType in listPermTypes) {
				GroupPermissions.RemovePermission(userGroupNum,permType);
			}
			Assert.AreEqual(0,ForkRowsDb.Count(FORK,"UserGroupNum="+userGroupNum));
			Assert.AreEqual(0,ForkRowsDb.Count(OD,"UserGroupNum="+userGroupNum));
		}

		///<summary>The cache holds both tables' grants, and Security grants a permission held only in forkgrouppermission. A row of the program's
		///numbers in grouppermission (one an older tool or a hand edit wrote) is ignored: it grants nothing and is not read.</summary>
		[TestMethod]
		public void CacheAndSecurity_ReadBothTables_AndIgnoreAStrayRow() {
			Userod userod=ForkRowsDb.LogInWith(EnumPermType.Setup,EnumPermType.PatientServicesSetup);
			long userGroupNum=long.Parse(ForkRowsDb.Scalar("SELECT UserGroupNum FROM usergroupattach WHERE UserNum="+userod.UserNum));
			Assert.AreEqual(1,CountRows(FORK,userGroupNum,EnumPermType.PatientServicesSetup));
			Assert.AreEqual(0,CountRows(OD,userGroupNum,EnumPermType.PatientServicesSetup));
			Assert.IsTrue(Security.IsAuthorized(EnumPermType.PatientServicesSetup,true));
			Assert.IsTrue(Security.IsAuthorized(EnumPermType.Setup,true));
			Assert.IsFalse(Security.IsAuthorized(EnumPermType.CallRecordingListen,true));
			Assert.IsTrue(GroupPermissions.GetPerms(userGroupNum).Any(x => x.PermType==EnumPermType.PatientServicesSetup));
			//A stray row of 10200 (CommContacts) in grouppermission.
			Assert.AreEqual(10200,(int)EnumPermType.CommContacts);
			ForkRowsDb.Execute("INSERT INTO grouppermission (NewerDate,NewerDays,UserGroupNum,PermType,FKey) VALUES ('0001-01-01',0,"+userGroupNum+",10200,0)");
			try {
				GroupPermissions.RefreshCache();
				Assert.IsFalse(Security.IsAuthorized(EnumPermType.CommContacts,true),"The stray row grants nothing.");
				Assert.IsFalse(GroupPermissions.GetPerms(userGroupNum).Any(x => x.PermType==EnumPermType.CommContacts));
				Assert.IsFalse(GroupPermissions.GetPermsNoCache(userGroupNum).Any(x => x.PermType==EnumPermType.CommContacts));
				StringAssert.Contains(string.Join("\r\n",ForkRowsCheck.GetProblems()),"1 grouppermission row(s) grant one of the program's own permissions",
					"The check finds it.");
			}
			finally {
				ForkRowsDb.Execute("DELETE FROM grouppermission WHERE UserGroupNum="+userGroupNum+" AND PermType=10200");
				GroupPermissions.RefreshCache();
			}
		}

		[TestMethod]
		public void DeletingAUserGroup_RemovesItsGrantsFromBothTables() {
			long userGroupNum=ForkRowsDb.NewUserGroup("Rows delete group");
			GroupPermissions.Insert(NewGrant(userGroupNum,EnumPermType.AppointmentEdit));
			GroupPermissions.Insert(NewGrant(userGroupNum,EnumPermType.MaintenanceRecord));
			UserGroups.Delete(new UserGroup { UserGroupNum=userGroupNum });
			Assert.AreEqual(0,ForkRowsDb.Count(OD,"UserGroupNum="+userGroupNum));
			Assert.AreEqual(0,ForkRowsDb.Count(FORK,"UserGroupNum="+userGroupNum));
			long userGroupNum2=ForkRowsDb.NewUserGroup("Rows delete group no cache");
			GroupPermissions.Insert(NewGrant(userGroupNum2,EnumPermType.AppointmentEdit));
			GroupPermissions.Insert(NewGrant(userGroupNum2,EnumPermType.MaintenanceRecord));
			UserGroups.DeleteNoCache(new UserGroup { UserGroupNum=userGroupNum2 });
			Assert.AreEqual(0,ForkRowsDb.Count(OD,"UserGroupNum="+userGroupNum2));
			Assert.AreEqual(0,ForkRowsDb.Count(FORK,"UserGroupNum="+userGroupNum2));
		}

		///<summary>Turning inventory tracking on the first time grants Inventory Adjust, in forkgrouppermission, to the groups with Supplier Edit
		///(grouppermission), once; turning it on again grants nothing.</summary>
		[TestMethod]
		public void InventoryTracking_FirstSaveGrantsOnce_InTheProgramsTable() {
			ForkRowsDb.LogInWith(EnumPermType.Setup);
			ForkRowsDb.Execute("DELETE FROM forkgrouppermission WHERE PermType="+(int)EnumPermType.InventoryAdjust);
			long userGroupNum=ForkRowsDb.NewUserGroup("Rows suppliers");
			GroupPermissions.Insert(NewGrant(userGroupNum,EnumPermType.SupplierEdit));
			int countFirst=InventoryTracking.SaveSettings(true,30);
			Assert.IsTrue(countFirst>=1);
			Assert.AreEqual(1,CountRows(FORK,userGroupNum,EnumPermType.InventoryAdjust));
			Assert.AreEqual(0,CountRows(OD,userGroupNum,EnumPermType.InventoryAdjust));
			Assert.AreEqual(countFirst,ForkRowsDb.Count(FORK,"PermType="+(int)EnumPermType.InventoryAdjust));
			InventoryTracking.SaveSettings(false,30);
			Assert.AreEqual(0,InventoryTracking.SaveSettings(true,30),"Granted only the first time.");
			Assert.AreEqual(countFirst,ForkRowsDb.Count(FORK,"PermType="+(int)EnumPermType.InventoryAdjust));
		}
	}

	internal static class TestExtensions {
		///<summary>Runs the action on the object and returns it, for a value built in one expression.</summary>
		public static T Let<T>(this T value,Action<T> action) {
			action(value);
			return value;
		}
	}
}

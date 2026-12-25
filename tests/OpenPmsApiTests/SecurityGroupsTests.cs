// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.6 and 4.9): user groups and their permissions once they are routed, against the fake API, and the groups of a dental school's
// students and instructors. Made-up groups only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SecurityGroupsTests {
		private const long GROUP=4;
		private SecurityKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new SecurityKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static GroupPermission MakeGrant(EnumPermType enumPermType,long fKey=0,long userGroupNum=GROUP) {
			return new GroupPermission { UserGroupNum=userGroupNum,PermType=enumPermType,FKey=fKey };
		}

		private static string[] GetShown() {
			return GroupPermissions.GetPerms(GROUP).Select(x => x.PermType+(x.FKey==0 ? "" : ":"+x.FKey)).ToArray();
		}

		#region User groups
		[TestMethod]
		public void Group_Added_Renamed_Deleted() {
			JsonObject jsonObjectGroup=new JsonObject { ["UserGroupNum"]=9,["Description"]="Hygiene" };
			_kit.Api.Serve(ApiOperations.CreateUserGroup,call => jsonObjectGroup.DeepClone());
			UserGroup userGroup=new UserGroup { Description="Hygiene" };
			Assert.AreEqual(9,UserGroups.Insert(userGroup));
			Assert.AreEqual(9,userGroup.UserGroupNum);
			_kit.AssertBody("{'Description':'Hygiene'}");
			_kit.TakeRequests();
			_kit.Api.Documents["/usergroups/4"]=new JsonObject { ["UserGroupNum"]=4,["Description"]="Front desk" };
			_kit.Api.Serve(ApiOperations.UpdateUserGroup,call => new JsonObject { ["UserGroupNum"]=4,["Description"]=call.Body["Description"]!.DeepClone() },call => "/usergroups/4");
			_kit.Api.Serve(ApiOperations.DeleteUserGroup,call => null,call => "/usergroups/4");
			UserGroups.Update(new UserGroup { UserGroupNum=4,Description="Front desk" });//the same name
			_kit.AssertRequests();
			UserGroups.Update(new UserGroup { UserGroupNum=4,Description="Reception" });
			_kit.AssertBody("{'Description':'Reception'}");
			UserGroups.Delete(new UserGroup { UserGroupNum=4 });
			_kit.AssertRequests("GET /usergroups/4","PUT /usergroups/4","GET /usergroups/4","DELETE /usergroups/4");
			_kit.Api.Documents["/usergroups/4"]["Description"]="Renamed elsewhere";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => UserGroups.Update(new UserGroup { UserGroupNum=4,Description="Reception" }));
		}

		[TestMethod]
		public void Group_InUse_IsNotDeleted_WithTheProgramsWords() {
			_kit.Api.Documents["/usergroups/4"]=new JsonObject { ["UserGroupNum"]=4,["Description"]="Front desk" };
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"in_use","It is in use.",x => x["detail"]="Must move users to another group first.");
			ApiInUseException exception=Assert.ThrowsExactly<ApiInUseException>(() => UserGroups.Delete(new UserGroup { UserGroupNum=4 }));
			Assert.AreEqual("Must move users to another group first.",OpenPmsDental.SecurityAreaL.GetText(exception));
		}
		#endregion User groups

		#region Permissions
		[TestMethod]
		public void Grant_WithADate_IsOneSave_AndTheAnswerIsShown() {
			SecurityKit.SetGrants(MakeGrant(EnumPermType.Setup));
			_kit.ServeGrants(GROUP,new[] { "Setup" },body => new[] { "Setup","ProcExistingEdit","ProcCompleteNote","ProcCompleteAddAdj","ProcCompleteEditMisc" });
			GroupPermission groupPermission=MakeGrant(EnumPermType.ProcExistingEdit);
			groupPermission.NewerDate=new DateTime(2026,12,1);
			GroupSaves.Grant(groupPermission);
			_kit.AssertBody("{'Grant':[{'PermType':'ProcExistingEdit','NewerDate':'2026-12-01'}]}");
			_kit.AssertRequests("GET /grouppermissions?UserGroupNum=4&Limit=1000&Offset=0","POST /usergroups/4/Permissions");
			CollectionAssert.AreEqual(new[] { "Setup","ProcExistingEdit","ProcCompleteNote","ProcCompleteAddAdj","ProcCompleteEditMisc" },GetShown(),"The four that come with it too.");
			groupPermission.NewerDate=DateTime.MinValue;
			groupPermission.NewerDays=7;
			GroupSaves.Grant(groupPermission);
			_kit.AssertBody("{'Grant':[{'PermType':'ProcExistingEdit','NewerDays':7}]}");
		}

		[TestMethod]
		public void Revoke_SetAll_SetNone_AreOneSaveEach() {
			SecurityKit.SetGrants(MakeGrant(EnumPermType.Setup));
			_kit.ServeGrants(GROUP,new[] { "Setup" },body => body["SetAll"]!=null ? new[] { "Setup","Reports" } : new string[0]);
			GroupSaves.Revoke(GROUP,EnumPermType.Setup);
			_kit.AssertBody("{'Revoke':['Setup']}");
			Assert.AreEqual(0,GetShown().Length);
			GroupSaves.SetAll(GROUP,isGranted:true);
			_kit.AssertBody("{'SetAll':true}");
			GroupSaves.SetAll(GROUP,isGranted:false);
			_kit.AssertBody("{'SetNone':true}");
			Assert.AreEqual(3,_kit.TakeRequests().Count(x => x.StartsWith("POST",StringComparison.Ordinal)));
			Assert.IsTrue(GroupPermissions.GetPerms(SecurityKit.GroupMine).Count==0,"The kit's other group was replaced by the test's own list.");
		}

		[TestMethod]
		public void Permissions_ChangedElsewhere_AreNotOverwritten() {
			SecurityKit.SetGrants(MakeGrant(EnumPermType.Setup));
			_kit.ServeGrants(GROUP,new[] { "Setup","Backup" },body => new string[0]);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => GroupSaves.Revoke(GROUP,EnumPermType.Setup));
			_kit.AssertRequests("GET /grouppermissions?UserGroupNum=4&Limit=1000&Offset=0");
			CollectionAssert.AreEqual(new[] { "Setup" },GetShown());
		}

		[TestMethod]
		public void Permissions_TheLastAdministrators_StayAsTheyAre() {
			SecurityKit.SetGrants(MakeGrant(EnumPermType.SecurityAdmin));
			_kit.ServeGrants(GROUP,new[] { "SecurityAdmin" },body => new string[0]);
			const string words="There must always be at least one user in a user group that has the Security Admin permission.";
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"last_admin","The last one.",x => x["detail"]=words);
			ApiException exception=Assert.ThrowsExactly<ApiException>(() => GroupSaves.Revoke(GROUP,EnumPermType.SecurityAdmin));
			Assert.AreEqual(words,OpenPmsDental.SecurityAreaL.GetText(exception));
			CollectionAssert.AreEqual(new[] { "SecurityAdmin" },GetShown());
		}

		[TestMethod]
		public void DeniedAdjustmentTypes_ByOne_AllAndNone() {
			SecurityKit.SetGrants(MakeGrant(EnumPermType.AdjustmentTypeDeny,51));
			_kit.ServeGrants(GROUP,new[] { "AdjustmentTypeDeny:51" },body => body["AreAllAdjustmentTypesDenied"]!=null ? new[] { "AdjustmentTypeDeny" }
				: body["DeniedAdjustmentTypes"]!.AsArray().Select(x => "AdjustmentTypeDeny:"+x).ToArray());
			List<GroupPermission> listOld=GroupPermissions.GetAdjustmentTypeDenyPermsForUserGroup(GROUP);
			Assert.IsFalse(GroupPermissions.Sync(listOld,listOld),"Nothing changed.");
			_kit.AssertRequests();
			Assert.IsTrue(GroupPermissions.Sync(new List<GroupPermission> { MakeGrant(EnumPermType.AdjustmentTypeDeny,51),MakeGrant(EnumPermType.AdjustmentTypeDeny,52) },listOld));
			_kit.AssertBody("{'DeniedAdjustmentTypes':[51,52]}");
			listOld=GroupPermissions.GetAdjustmentTypeDenyPermsForUserGroup(GROUP);
			Assert.IsTrue(GroupPermissions.Sync(new List<GroupPermission> { MakeGrant(EnumPermType.AdjustmentTypeDeny) },listOld));
			_kit.AssertBody("{'AreAllAdjustmentTypesDenied':true}");
			listOld=GroupPermissions.GetAdjustmentTypeDenyPermsForUserGroup(GROUP);
			Assert.IsTrue(GroupPermissions.Sync(new List<GroupPermission>(),listOld));
			_kit.AssertBody("{'DeniedAdjustmentTypes':[]}");
			Assert.AreEqual(0,GetShown().Length);
		}

		[TestMethod]
		public void Reports_OfAllGroupsThatChanged_InOneSave() {
			_kit.Api.Serve(ApiOperations.SetItemPermissions,call => null);
			List<GroupPermission> listOld=new List<GroupPermission> { MakeGrant(EnumPermType.Reports,1),MakeGrant(EnumPermType.Reports,2),MakeGrant(EnumPermType.Reports,0,3),
				MakeGrant(EnumPermType.Reports,1,5) };
			List<GroupPermission> listNew=new List<GroupPermission> { MakeGrant(EnumPermType.Reports,2),MakeGrant(EnumPermType.Reports,8),MakeGrant(EnumPermType.Reports,1,3),
				MakeGrant(EnumPermType.Reports,1,5) };
			Assert.IsTrue(GroupPermissions.Sync(listNew,listOld));
			_kit.AssertBody("{'PermType':'Reports','Groups':[{'UserGroupNum':4,'FKeys':[2,8],'IsAll':false,'FKeysOld':[1,2],'IsAllOld':false},"
				+"{'UserGroupNum':3,'FKeys':[1],'IsAll':false,'FKeysOld':[],'IsAllOld':true}]}");
			_kit.AssertRequests("POST /grouppermissions/SetItems");
		}

		///<summary>Somebody with Setup alone allows a dashboard they just made: the API takes one group a request from them. After a refusal the next try goes on with the rest.</summary>
		[TestMethod]
		public void Dashboards_WithoutSecurityAdmin_GoGroupByGroup_AndARefusalKeepsWhatWasSaved() {
			SecurityKit.SetGrants(MakeGrant(EnumPermType.Setup,0,SecurityKit.GroupMine));
			int count=0;
			_kit.Api.Serve(ApiOperations.SetItemPermissions,call => ++count==2 ? throw new FakeSetupListsApi.Refusal(409,"record_busy","Busy.") : (JsonNode?)null);
			List<GroupPermission> listOld=new List<GroupPermission> { MakeGrant(EnumPermType.DashboardWidget,1) };
			List<GroupPermission> listNew=new List<GroupPermission> { MakeGrant(EnumPermType.DashboardWidget,1),MakeGrant(EnumPermType.DashboardWidget,8),MakeGrant(EnumPermType.DashboardWidget,9,5) };
			Assert.ThrowsExactly<ApiException>(() => GroupPermissions.Sync(listNew,listOld));
			Assert.IsTrue(GroupPermissions.Sync(listNew,listOld));
			CollectionAssert.AreEqual(new[] {
				"{'PermType':'DashboardWidget','Groups':[{'UserGroupNum':4,'FKeys':[1,8],'IsAll':false,'FKeysOld':[1],'IsAllOld':false}]}",
				"{'PermType':'DashboardWidget','Groups':[{'UserGroupNum':5,'FKeys':[9],'IsAll':false,'FKeysOld':[],'IsAllOld':false}]}",
				"{'PermType':'DashboardWidget','Groups':[{'UserGroupNum':5,'FKeys':[9],'IsAll':false,'FKeysOld':[],'IsAllOld':false}]}" },
				_kit.Server.GetRequests().Select(x => Sort(x.Body)).ToList());
			Assert.IsFalse(GroupPermissions.Sync(listNew,listOld));
		}

		///<summary>The members in the order the specification lists them, in single quotes.</summary>
		private static string Sort(string body) {
			JsonObject jsonObject=JsonNode.Parse(body)!.AsObject();
			return new JsonObject { ["PermType"]=jsonObject["PermType"]!.DeepClone(),["Groups"]=new JsonArray(jsonObject["Groups"]!.AsArray().Select(x => (JsonNode?)new JsonObject(
				new[] { "UserGroupNum","FKeys","IsAll","FKeysOld","IsAllOld" }.Select(y => new KeyValuePair<string,JsonNode?>(y,x![y]!.DeepClone())))).ToArray()) }.ToJsonString().Replace('"','\'');
		}
		#endregion Permissions

		#region Dental school
		[TestMethod]
		public void DentalSchool_AsksFirst_ThenMovesAndStoresTheGroup() {
			_kit.Api.Serve(ApiOperations.SetDentalSchoolUserGroup,call => call.Body["IsDryRun"]!=null
				? new JsonObject { ["Count"]=12,["Refusals"]=new JsonArray("last_admin") } : new JsonObject { ["Count"]=12 });
			(int count,List<string> listRefusals)=GroupSaves.CountMoved(GROUP,isInstructor:false);
			_kit.AssertBody("{'IsInstructor':false,'UserGroupNum':4,'MoveUsers':true,'IsDryRun':true}");
			Assert.AreEqual(12,count);
			CollectionAssert.AreEqual(new[] { "last_admin" },listRefusals);
			GroupSaves.SetDentalSchoolGroup(GROUP,isInstructor:false,isMoving:false);
			_kit.AssertBody("{'IsInstructor':false,'UserGroupNum':4,'MoveUsers':false}");
			Assert.AreEqual(GROUP,PrefC.GetLong(PrefName.SecurityGroupForStudents));
		}
		#endregion Dental school
	}
}

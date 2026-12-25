// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.4, S7 to S9 and S12, and 4.6): user groups and their permissions, and the groups of a dental school's students and
// instructors, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	public static class GroupSaves {
		private const string WHAT="user group";
		private const int _countPerPage=1000;
		///<summary>The most groups of one setItemPermissions.</summary>
		private const int _countGroupsMax=1000;

		#region User groups
		///<summary>The group gets its number.</summary>
		public static long Insert(UserGroup userGroup) {
			ApiUserGroup apiUserGroup=SecurityCalls.Save<ApiUserGroup>(userGroup,ApiOperations.CreateUserGroup,ProcedureCalls.ToBody(new UserGroupCreate { Description=userGroup.Description??"" }),
				isCreating:true).Value!;
			userGroup.UserGroupNum=apiUserGroup.UserGroupNum??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.CreateUserGroup.OperationId,"UserGroupNum");
			return userGroup.UserGroupNum;
		}

		///<summary>descriptionOld: the name as it was shown. The same name sends nothing.</summary>
		public static void Rename(UserGroup userGroup,string? descriptionOld) {
			if(userGroup.Description==descriptionOld) {
				return;
			}
			Dictionary<string,long> dictPath=SetupListCalls.Path("UserGroupNum",userGroup.UserGroupNum);
			SecurityCalls.Save<ApiUserGroup>(userGroup,ApiOperations.UpdateUserGroup,ProcedureCalls.ToBody(new UserGroupUpdate { Description=userGroup.Description??"" }),dictPath,
				() => ReadETag(dictPath,descriptionOld),what:WHAT);
		}

		///<summary>With its permissions. Refused, in the program's words, while users have it or a setting names it.</summary>
		public static void Delete(UserGroup userGroup) {
			Dictionary<string,long> dictPath=SetupListCalls.Path("UserGroupNum",userGroup.UserGroupNum);
			SecurityCalls.Save<ApiEmpty>(userGroup,ApiOperations.DeleteUserGroup,null,dictPath,() => ReadETag(dictPath,null),what:WHAT);
		}

		private static string ReadETag(Dictionary<string,long> dictPath,string? descriptionOld) {
			ApiResponse<ApiUserGroup> apiResponse=SecurityCalls.Read<ApiUserGroup>(ApiOperations.GetUserGroup,dictPath);
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetUserGroup.OperationId,"its ETag");
			}
			if(descriptionOld!=null && (apiResponse.Value!.Description??"")!=descriptionOld) {
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.UpdateUserGroup,WHAT);
			}
			return apiResponse.ETag;
		}
		#endregion User groups

		#region Permissions of one group
		///<summary>Gives the group the permission, or changes its date or days; the permissions that come with it come too.</summary>
		public static void Grant(GroupPermission groupPermission) {
			GroupPermissionChangeGrantItem groupPermissionChangeGrantItem=new GroupPermissionChangeGrantItem { PermType=groupPermission.PermType.ToString() };
			if(groupPermission.NewerDate.Year>1880) {
				groupPermissionChangeGrantItem.NewerDate=DateOnly.FromDateTime(groupPermission.NewerDate);
			}
			if(groupPermission.NewerDays!=0) {
				groupPermissionChangeGrantItem.NewerDays=groupPermission.NewerDays;
			}
			Change(groupPermission.UserGroupNum,new GroupPermissionChange { Grant=new List<GroupPermissionChangeGrantItem> { groupPermissionChangeGrantItem } });
		}

		public static void Revoke(long userGroupNum,EnumPermType enumPermType) {
			Change(userGroupNum,new GroupPermissionChange { Revoke=new List<string> { enumPermType.ToString() } });
		}

		///<summary>Set All and Set None of the permission tree.</summary>
		public static void SetAll(long userGroupNum,bool isGranted) {
			Change(userGroupNum,isGranted ? new GroupPermissionChange { SetAll=true } : new GroupPermissionChange { SetNone=true });
		}

		private static void Change(long userGroupNum,GroupPermissionChange groupPermissionChange) {
			GroupPermissionsOfGroup groupPermissionsOfGroup=SecurityCalls.Save<GroupPermissionsOfGroup>(new object(),ApiOperations.SetUserGroupPermissions,
				ProcedureCalls.ToBody(groupPermissionChange),SetupListCalls.Path("UserGroupNum",userGroupNum),() => ReadPermissionsETag(userGroupNum),what:WHAT).Value!;
			GroupPermissions.TakeSaved(userGroupNum,groupPermissionsOfGroup.Items.Select(ToRow).Where(x => x!=null).Select(x => x!).ToList());
		}

		///<summary>The ETag of all of the group's permissions. Throws when they are no longer those this computer shows.</summary>
		private static string ReadPermissionsETag(long userGroupNum) {
			List<ApiGroupPermission> listPermissions=new List<ApiGroupPermission>();
			string eTag="";
			while(true) {
				ApiResponse<GroupPermissionList> apiResponse=SecurityCalls.Read<GroupPermissionList>(ApiOperations.ListGroupPermissions,null,
					(nameof(ApiGroupPermission.UserGroupNum),ProcedureCalls.ToText(userGroupNum)),("Limit",ProcedureCalls.ToText(_countPerPage)),
					("Offset",ProcedureCalls.ToText(listPermissions.Count)));
				if(apiResponse.ETag=="") {
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListGroupPermissions.OperationId,"its ETag");
				}
				if(eTag!="" && apiResponse.ETag!=eTag) {//changed between two pages
					throw SetupListCalls.MakeChangedElsewhere(ApiOperations.SetUserGroupPermissions,WHAT);
				}
				eTag=apiResponse.ETag;
				listPermissions.AddRange(apiResponse.Value!.Items);
				if(string.IsNullOrEmpty(apiResponse.Value.Next) || apiResponse.Value.Items.Count==0) {
					break;
				}
			}
			//A permission this build does not know is not shown, and says nothing.
			HashSet<string> hashSetNow=new HashSet<string>(listPermissions.Select(ToRow).Where(x => x!=null).Select(x => GetText(x!)),StringComparer.Ordinal);
			if(!hashSetNow.SetEquals(GroupPermissions.GetPerms(userGroupNum).Where(x => Enum.IsDefined(x.PermType)).Select(GetText))) {
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.SetUserGroupPermissions,WHAT);
			}
			return eTag;
		}

		private static string GetText(GroupPermission groupPermission) {
			return string.Join("|",(int)groupPermission.PermType,groupPermission.FKey,groupPermission.NewerDays,
				groupPermission.NewerDate.Year>1880 ? groupPermission.NewerDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture) : "");
		}

		///<summary>Null for a permission this build does not know.</summary>
		private static GroupPermission? ToRow(ApiGroupPermission apiGroupPermission) {
			if(!Enum.TryParse(apiGroupPermission.PermType,out EnumPermType enumPermType) || !Enum.IsDefined(enumPermType)) {
				return null;
			}
			return new GroupPermission { PermType=enumPermType,UserGroupNum=apiGroupPermission.UserGroupNum??0,FKey=apiGroupPermission.FKey??0,NewerDays=apiGroupPermission.NewerDays??0,
				NewerDate=apiGroupPermission.NewerDate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
				GroupPermNum=long.TryParse(apiGroupPermission.GroupPermKey.Split('-').Last(),NumberStyles.None,CultureInfo.InvariantCulture,out long num) ? num : 0 };
		}
		#endregion Permissions of one group

		#region Permissions with items
		///<summary>GroupPermissions.Sync for the windows that save permissions with items: reports and dashboards, for all the groups that changed at once, and one group's denied adjustment
		///types. False when nothing changed, and nothing was sent. Without Security Admin somebody with Setup allows a dashboard they just made to one group a request, so each group has its own;
		///what was saved is then in listGroupPermissionsOld, so that a Save after a refusal goes on with the rest.</summary>
		public static bool Sync(List<GroupPermission> listGroupPermissionsNew,List<GroupPermission> listGroupPermissionsOld) {
			List<EnumPermType> listPermTypes=listGroupPermissionsNew.Concat(listGroupPermissionsOld).Select(x => x.PermType).Distinct().ToList();
			if(listPermTypes.Count==0) {
				return false;
			}
			if(listPermTypes.Count>1 || !GroupPermissions.DoesPermissionTreatZeroFKeyAsAll(listPermTypes[0])) {
				throw new InvalidOperationException("Only one permission with items is saved at a time.");
			}
			List<(long userGroupNum,List<long> listFKeys,bool isAll,List<long> listFKeysOld,bool isAllOld)> listGroups=
				new List<(long,List<long>,bool,List<long>,bool)>();
			foreach(long userGroupNum in listGroupPermissionsNew.Concat(listGroupPermissionsOld).Select(x => x.UserGroupNum).Distinct()) {
				List<long> listFKeys=GetFKeys(listGroupPermissionsNew,userGroupNum,out bool isAll);
				List<long> listFKeysOld=GetFKeys(listGroupPermissionsOld,userGroupNum,out bool isAllOld);
				if(isAll!=isAllOld || !new HashSet<long>(listFKeys).SetEquals(listFKeysOld)) {
					listGroups.Add((userGroupNum,listFKeys,isAll,listFKeysOld,isAllOld));
				}
			}
			if(listGroups.Count==0) {
				return false;
			}
			if(listPermTypes[0]==EnumPermType.AdjustmentTypeDeny) {
				foreach((long userGroupNum,List<long> listFKeys,bool isAll,List<long> listFKeysOld,bool isAllOld) group in listGroups) {//always one
					Change(group.userGroupNum,group.isAll ? new GroupPermissionChange { AreAllAdjustmentTypesDenied=true } : new GroupPermissionChange { DeniedAdjustmentTypes=group.listFKeys });
				}
				return true;
			}
			int countPerRequest=Security.IsAuthorized(EnumPermType.SecurityAdmin,true) ? _countGroupsMax : 1;
			for(int i=0;i<listGroups.Count;i+=countPerRequest) {
				List<GroupPermissionItemsSetGroupsItem> listItems=listGroups.Skip(i).Take(countPerRequest).Select(x => new GroupPermissionItemsSetGroupsItem { UserGroupNum=x.userGroupNum,
					FKeys=x.listFKeys,IsAll=x.isAll,FKeysOld=x.listFKeysOld,IsAllOld=x.isAllOld }).ToList();
				SecurityCalls.Save<ApiEmpty>(listGroupPermissionsNew,ApiOperations.SetItemPermissions,ProcedureCalls.ToBody(new GroupPermissionItemsSet { PermType=listPermTypes[0].ToString(),
					Groups=listItems }));
				listGroupPermissionsOld.RemoveAll(x => listItems.Exists(y => y.UserGroupNum==x.UserGroupNum));
				listGroupPermissionsOld.AddRange(listGroupPermissionsNew.FindAll(x => listItems.Exists(y => y.UserGroupNum==x.UserGroupNum)).Select(x => x.Copy()));
			}
			return true;
		}

		private static List<long> GetFKeys(List<GroupPermission> listGroupPermissions,long userGroupNum,out bool isAll) {
			List<long> listFKeys=listGroupPermissions.Where(x => x.UserGroupNum==userGroupNum).Select(x => x.FKey).Distinct().ToList();
			isAll=listFKeys.Contains(0);
			return isAll ? new List<long>() : listFKeys;
		}
		#endregion Permissions with items

		#region Dental school
		///<summary>How many users would get the group in place of theirs, and the codes the move would be refused with. Changes nothing.</summary>
		public static (int count,List<string> listRefusals) CountMoved(long userGroupNum,bool isInstructor) {
			DentalSchoolUserGroupSet dentalSchoolUserGroupSet=SecurityCalls.Save<DentalSchoolUserGroupSet>(new object(),ApiOperations.SetDentalSchoolUserGroup,
				ProcedureCalls.ToBody(new SetDentalSchoolUserGroupRequest { IsInstructor=isInstructor,UserGroupNum=userGroupNum,MoveUsers=true,IsDryRun=true })).Value!;
			return (dentalSchoolUserGroupSet.Count,dentalSchoolUserGroupSet.Refusals??new List<string>());
		}

		///<summary>The group that new students, or new instructors, get; with isMoving also those there are, in place of theirs. The setting is stored with it, and this computer has it.</summary>
		public static void SetDentalSchoolGroup(long userGroupNum,bool isInstructor,bool isMoving) {
			SecurityCalls.Save<DentalSchoolUserGroupSet>(new object(),ApiOperations.SetDentalSchoolUserGroup,
				ProcedureCalls.ToBody(new SetDentalSchoolUserGroupRequest { IsInstructor=isInstructor,UserGroupNum=userGroupNum,MoveUsers=isMoving }));
			Prefs.UpdateValueForKey(new Pref { PrefName=(isInstructor ? PrefName.SecurityGroupForInstructors : PrefName.SecurityGroupForStudents).ToString(),
				ValueString=ProcedureCalls.ToText(userGroupNum) });
		}
		#endregion Dental school
	}
}

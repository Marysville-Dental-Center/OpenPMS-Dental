// MA-ROUTE-SECURITY (docs/port-notes/MA-ROUTE-SECURITY.md): the windows of users, user groups and permissions, and signing in, with the area switched on: one request for a save, no row of the
// area's tables written by the program, no line of the program's own beside the API's, and the window open after a refusal. On this run's scratch database (ScratchDb); the OpenPMS API's
// answers are made here. Made-up users only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class SecurityRoutedWindowTests {
		private const string TABLES="userod,usergroup,usergroupattach,userclinic,grouppermission,forkgrouppermission,userodpref,alertsub";
		private long _securityLogNum;
		private Userod _userodAdmin=null!;
		private readonly List<(string operationId,JsonObject? body)> _listCalls=new List<(string,JsonObject?)>();
		private ApiException? _refusal;
		private Func<ApiCall,object?>? _funcAnswer;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_userodAdmin=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup));
			Security.CurUser=_userodAdmin.Copy();
			UserSettings.ActionScheduleOverride=x => { };
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiRouting.FuncIsReadRoutedOverride=null;
			SecurityCalls.FuncAnswerOverride=null;
			UserSettings.EndSignIn();
			UserSettings.ActionScheduleOverride=null;
			PasswordSaves.ActionRunInBackgroundOverride=null;
			Security.IsUserLoggedIn=false;
		}

		///<summary>From here on the area is the API's. What was made before is what the tables have.</summary>
		private void SwitchOn() {
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Security;
			SecurityCalls.FuncAnswerOverride=Answer;
		}

		private object? Answer(ApiCall apiCall) {
			_listCalls.Add((apiCall.Operation.OperationId,(apiCall.Body as JsonObject)?.DeepClone().AsObject()));
			if(_refusal!=null && apiCall.Operation.Method!="GET") {
				throw _refusal;
			}
			object? answer=_funcAnswer?.Invoke(apiCall);
			if(answer!=null) {
				return answer;
			}
			switch(apiCall.Operation.OperationId) {
				case "getUserodWhole":
					return MakeWhole(apiCall.PathValues!["UserNum"]);
				case "saveUserod":
					return new UserodSaved { UserNum=(apiCall.Body as JsonObject)!["UserNum"]?.GetValue<long>()??987654 };
				case "listGroupPermissions":
					return new GroupPermissionList { Items=_listGrants };
				case "setUserGroupPermissions":
					return new GroupPermissionsOfGroup { Items=_listGrants };
				default:
					return null;
			}
		}

		private List<ApiGroupPermission> _listGrants=new List<ApiGroupPermission>();

		private static UserodWhole MakeWhole(long userNum) {
			Userod userod=Userods.GetUserNoCache(userNum);
			List<AlertSub> listAlertSubs=AlertSubs.GetAllForUser(userNum);
			return new UserodWhole { Userod=new ApiUserod { UserNum=userNum,UserName=userod.UserName,ClinicNum=userod.ClinicNum,EmployeeNum=userod.EmployeeNum,ProvNum=userod.ProvNum,
					IsHidden=userod.IsHidden,DomainUser=userod.DomainUser,IsPasswordResetRequired=userod.IsPasswordResetRequired },
				UserGroupNums=DataCore.GetTable("SELECT UserGroupNum FROM usergroupattach WHERE UserNum="+POut.Long(userNum)).Select().Select(x => PIn.Long(x[0].ToString()!)).ToList(),
				ClinicIsRestricted=userod.ClinicIsRestricted,ClinicNums=UserClinics.GetForUser(userNum).Select(x => x.ClinicNum).ToList(),
				AlertCategoryNums=listAlertSubs.Select(x => x.AlertCategoryNum).Distinct().ToList(),AlertClinicNums=listAlertSubs.Select(x => x.ClinicNum).Distinct().ToList(),
				HasPassword=true,HasBadge=!string.IsNullOrEmpty(userod.BadgeId) };
		}

		///<summary>What the area's tables have, as one text.</summary>
		private static string GetTables() {
			return string.Join(";",DataCore.GetTable("CHECKSUM TABLE "+TABLES).Select().Select(x => x[0]+"="+x[1]));
		}

		private static FormUserEdit OpenUserEdit(Userod userod,bool isNew=false) {
			FormUserEdit formUserEdit=new FormUserEdit(userod);
			formUserEdit.IsNew=isNew;
			AccessRig.Call(formUserEdit,"FormUserEdit_Load");
			return formUserEdit;
		}

		private static ApiException MakeRefusal(string code,string words,int status=409) {
			ApiException apiException=new ApiException("saveUserod",status,code,"","Refused.");
			typeof(ApiException).GetProperty(nameof(ApiException.UserDetail))!.SetValue(apiException,words);
			return apiException;
		}

		private void AssertNoLines() {
			CollectionAssert.AreEqual(new string[0],AccessRig.LogTexts(_securityLogNum),"The API writes the lines of what it saves.");
			CollectionAssert.AreEqual(new string[0],AccessRig.LogTexts(_securityLogNum,EnumPermType.AddNewUser));
		}

		#region The list of users
		///<summary>READS-SETUP: an empty cell of Strong Pwd says that a password is weak. So the column is there only when it is known of everybody: from the user, or from the OpenPMS API's answer.</summary>
		[TestMethod]
		public void UsersInSecurity_WhetherAPasswordIsStrong_IsShownOnlyWhenItIsKnown() {
			Userod userodStrong=AccessRig.NewUser("Synthetic-1",x => x.PasswordIsStrong=true);
			Userod userodWeak=AccessRig.NewUser("Synthetic-1",x => x.PasswordIsStrong=false);
			//"no column", or the cells of the two users
			string GetShown(UserControlSecurityUserGroup userControlSecurityUserGroup) {
				OpenPmsDental.UI.GridOD gridUsers=AccessRig.Get<OpenPmsDental.UI.GridOD>(userControlSecurityUserGroup,"gridUsers");
				List<OpenPmsDental.UI.GridRow> listGridRows=new[] { userodStrong,userodWeak }.Select(x => gridUsers.ListGridRows.Single(y => ((Userod)y.Tag).UserNum==x.UserNum)).ToList();
				bool isColumn=gridUsers.Columns[gridUsers.Columns.Count-1].Heading.StartsWith("Strong",StringComparison.Ordinal);
				Assert.IsTrue(listGridRows.All(x => x.Cells.Count==gridUsers.Columns.Count));
				return isColumn ? string.Join(",",listGridRows.Select(x => x.Cells[x.Cells.Count-1].Text)) : "no column";
			}
			try {
				AccessRig.Run(() => {
					using UserControlSecurityUserGroup userControlSecurityUserGroup=new UserControlSecurityUserGroup();
					AccessRig.Call(userControlSecurityUserGroup,"UserControlUserGroupSecurity_Load");
					Assert.AreEqual("X,",GetShown(userControlSecurityUserGroup),"As today.");
					//The list in memory as the OpenPMS API fills it
					List<TableBase> listRows=Userods.GetDeepCopy().Select(x => {
						x.PasswordIsStrong=false;
						typeof(TableBase).GetMethod("SetColumnsNotKnown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
							.Invoke(x,new object[] { new[] { nameof(Userod.PasswordIsStrong) } });
						return (TableBase)x;
					}).ToList();
					((IRowsCache)typeof(Userods).GetField("_userodCache",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!.GetValue(null)!).FillFromRows(listRows);
					AccessRig.Call(userControlSecurityUserGroup,"FillGridUsersShown");
					Assert.AreEqual("no column",GetShown(userControlSecurityUserGroup),"No answer: nobody is called weak.");
					Dictionary<long,bool> dictStrengths=listRows.Cast<Userod>().ToDictionary(x => x.UserNum,x => x.UserNum==userodStrong.UserNum);
					typeof(UserControlSecurityUserGroup).GetField("_dictStrengths",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(userControlSecurityUserGroup,dictStrengths);
					AccessRig.Call(userControlSecurityUserGroup,"FillGridUsersShown");
					Assert.AreEqual("X,",GetShown(userControlSecurityUserGroup));
					dictStrengths.Remove(userodWeak.UserNum);//added since on another computer
					AccessRig.Call(userControlSecurityUserGroup,"FillGridUsersShown");
					Assert.AreEqual("no column",GetShown(userControlSecurityUserGroup));
				});
			}
			finally {
				Userods.RefreshCache();
			}
		}

		///<summary>The window keeps the providers of its users. A search among the providers stopped with an error once a colleague had added one with a user.</summary>
		[TestMethod]
		public void UsersInSecurity_AProviderAddedMeanwhile_IsFoundBySearch() {
			AccessRig.Run(() => {
				using UserControlSecurityUserGroup userControlSecurityUserGroup=new UserControlSecurityUserGroup();
				AccessRig.Call(userControlSecurityUserGroup,"UserControlUserGroupSecurity_Load");
				OpenPmsDental.UI.ComboBox comboShowOnly=AccessRig.Get<OpenPmsDental.UI.ComboBox>(userControlSecurityUserGroup,"comboShowOnly");
				while(comboShowOnly.GetSelected<object>().ToString()!="Providers") {
					comboShowOnly.SelectedIndex++;
				}
				Provider provider=new Provider { Abbr="LATE",FName="Pat",LName="Latecomer" };
				provider.ProvNum=Providers.Insert(provider);
				Providers.RefreshCache();
				Userod userod=AccessRig.NewUser("Synthetic-1",x => x.ProvNum=provider.ProvNum);
				List<long> Search(string text) {
					AccessRig.Get<Control>(userControlSecurityUserGroup,"textPowerSearch").Text=text;
					return ((List<Userod>)typeof(UserControlSecurityUserGroup).GetMethod("GetFilteredUsersHelper",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
						.Invoke(userControlSecurityUserGroup,null)!).Select(x => x.UserNum).ToList();
				}
				CollectionAssert.AreEqual(new[] { userod.UserNum },Search("latecomer"));
				DataCore.NonQ("UPDATE userod SET ProvNum=987654 WHERE UserNum="+POut.Long(userod.UserNum));//one who is gone altogether
				Userods.RefreshCache();
				Assert.IsFalse(Search("latecomer").Contains(userod.UserNum));
			});
		}
		#endregion The list of users

		#region Edit User
		[TestMethod]
		public void EditUser_IsOneRequest_AndWritesNothingItself() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			SwitchOn();
			string tables=GetTables();
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userod);
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text=userod.UserName+" B";
				AccessRig.Get<Control>(formUserEdit,"textDoseSpotUserID").Text="D-77";
				AccessRig.Get<Control>(formUserEdit,"textLogOffAfterMinutes").Text="20";
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
			});
			Assert.AreEqual(tables,GetTables());
			CollectionAssert.AreEqual(new[] { "getUserodWhole","saveUserod" },_listCalls.Select(x => x.operationId).ToList());
			CollectionAssert.AreEquivalent(new[] { "UserNum","UserName","LogOffAfterMinutes","ErxUserIds" },_listCalls[1].body!.Select(x => x.Key).ToList());
			AssertNoLines();
		}

		[TestMethod]
		public void EditUser_Unchanged_SendsNothing() {
			long clinicNum=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			Userod userod=AccessRig.NewUser("Synthetic-1",x => { x.ClinicNum=clinicNum; x.ClinicIsRestricted=true; });
			UserClinics.Sync(new List<UserClinic> { new UserClinic(clinicNum,userod.UserNum) },userod.UserNum);
			UserClinics.RefreshCache();
			AlertSubs.Insert(new AlertSub(userod.UserNum,clinicNum,AlertCategories.GetDeepCopy()[0].AlertCategoryNum));
			SwitchOn();
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(Userods.GetUserNoCache(userod.UserNum));
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
			});
			Assert.AreEqual("",string.Join(" | ",_listCalls.Select(x => x.operationId+" "+x.body?.ToJsonString())));
		}

		///<summary>READS-SETUP: the window opens from a list that has neither the Windows account nor the number of the badge. It asks once, and what it doesn't know is neither shown nor saved.</summary>
		[TestMethod]
		public void EditUser_OfTheListInMemory_AsksForTheUser_AndKeepsTheBadgeItDoesNotKnow() {
			Userod userod=AccessRig.NewUser("Synthetic-1",x => { x.BadgeId="4711"; x.IsPasswordResetRequired=true; x.DomainUser="{00000000-0000-0000-0000-000000000001}\\synthetic"; });
			Userod userodOfList=Userods.GetUserNoCache(userod.UserNum);
			foreach(string column in new[] { nameof(Userod.BadgeId),nameof(Userod.DomainUser),nameof(Userod.IsPasswordResetRequired),nameof(Userod.Password),nameof(Userod.PasswordIsStrong) }) {
				userodOfList.GetType().GetProperty(column)!.SetValue(userodOfList,column.StartsWith("Is",StringComparison.Ordinal) || column.EndsWith("Strong",StringComparison.Ordinal) ? (object)false : "");
			}
			typeof(TableBase).GetMethod("SetColumnsNotKnown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(userodOfList,new object[] { new[] { nameof(Userod.BadgeId),
				nameof(Userod.DomainUser),nameof(Userod.IsPasswordResetRequired),nameof(Userod.Password),nameof(Userod.PasswordIsStrong) } });
			SwitchOn();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Security;
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userodOfList);
				Assert.AreEqual("getUserodWhole",string.Join(",",_listCalls.Select(x => x.operationId)));
				Assert.IsTrue(formUserEdit.UserodCur.IsPasswordResetRequired);
				Assert.AreEqual(userod.DomainUser,formUserEdit.UserodCur.DomainUser);
				TextBox textBadgeId=AccessRig.Get<TextBox>(formUserEdit,"textBadgeId");
				Assert.AreEqual("|(set)",textBadgeId.Text+"|"+textBadgeId.PlaceholderText);
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text=userod.UserName+" B";
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
			});
			CollectionAssert.AreEquivalent(new[] { "UserNum","UserName" },_listCalls.Last().body!.Select(x => x.Key).ToList());
			_listCalls.Clear();
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userodOfList);
				AccessRig.Get<Control>(formUserEdit,"textBadgeId").Text="4720";
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
			});
			CollectionAssert.AreEquivalent(new[] { "UserNum","BadgeId" },_listCalls.Last().body!.Select(x => x.Key).ToList());
			Assert.AreEqual("4720",_listCalls.Last().body!["BadgeId"]!.GetValue<string>());
		}

		[TestMethod]
		public void EditUser_Refused_StaysOpen_WithTheProgramsWords() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			SwitchOn();
			_refusal=MakeRefusal("user_name_in_use","UserName already in use.");
			List<string> listMessages=AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userod);
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text="Taken";
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.None,formUserEdit.DialogResult);
				Assert.AreEqual("Taken",AccessRig.Get<Control>(formUserEdit,"textUserName").Text);
			});
			CollectionAssert.AreEqual(new[] { "UserName already in use." },listMessages);
		}

		[TestMethod]
		public void AddUser_ShowsTheStartPassword_ThatWasSent_AlsoAfterARefusal() {
			SwitchOn();
			string tables=GetTables();
			string name=AccessRig.NewName("new ");
			List<string> listShown=new List<string>();
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(new Userod(),isNew:true);
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text=name;
				_refusal=MakeRefusal("record_busy","Busy.");
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(0,listShown.Count);
				_refusal=null;
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
				Assert.AreEqual(987654,formUserEdit.UserodCur.UserNum);
			},actionWindow:form => listShown.Add(AccessRig.Get<Control>(form,"textMain").Text));
			Assert.AreEqual(tables,GetTables());
			CollectionAssert.AreEqual(new[] { "saveUserod","saveUserod" },_listCalls.Select(x => x.operationId).ToList());
			Assert.AreEqual(_listCalls[0].body!.ToJsonString(),_listCalls[1].body!.ToJsonString(),"Save again is the same request.");
			string password=listShown.Single().Split(name+": ")[1].Trim();
			Assert.IsTrue(Authentication.CheckPassword(new Userod { Password=_listCalls[1].body!["PasswordHash"]!.GetValue<string>() },password));
			Assert.IsFalse(_listCalls[1].body!.ToJsonString().Contains(password));
			Assert.IsTrue(_listCalls[1].body!["IsPasswordResetRequired"]!.GetValue<bool>());
			AssertNoLines();
		}

		///<summary>eClinicalWorks keeps the passwords then, and the API takes none: the one named exception.</summary>
		[TestMethod]
		public void EditUser_InEClinicalWorksTightMode_IsSavedAsBefore() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			AccessRig.WithEcw(true,"0",() => {
				SwitchOn();
				AccessRig.Run(() => {
					using FormUserEdit formUserEdit=OpenUserEdit(userod);
					AccessRig.Get<OpenPmsDental.UI.CheckBox>(formUserEdit,"checkIsHidden").Checked=true;
					AccessRig.Call(formUserEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
				});
				Assert.IsTrue(Userods.GetUserNoCache(userod.UserNum).IsHidden);
				Assert.AreEqual(0,_listCalls.Count);
				CollectionAssert.AreEqual(new[] { "User '"+userod.UserName+"' hidden" },AccessRig.LogTexts(_securityLogNum));
			});
		}
		#endregion Edit User

		#region User groups and permissions
		internal static void Click(UserControlSecurityTree userControlSecurityTree,EnumPermType enumPermType) {
			TreeView treeView=AccessRig.Get<TreeView>(userControlSecurityTree,"treePermissions");
			IEnumerable<TreeNode> All(TreeNodeCollection treeNodeCollection) {
				return treeNodeCollection.Cast<TreeNode>().SelectMany(x => new[] { x }.Concat(All(x.Nodes)));
			}
			TreeNode treeNode=All(treeView.Nodes).First(x => (EnumPermType)x.Tag==enumPermType);
			treeNode.EnsureVisible();
			int x=treeNode.Level==0 ? 30 : treeNode.Level==1 ? 48 : 67;//the check box, as the window finds it
			AccessRig.Call(userControlSecurityTree,"treePermissions_MouseDown",null,new MouseEventArgs(MouseButtons.Left,1,x,treeNode.Bounds.Top+treeNode.Bounds.Height/2,0));
		}

		///<summary>The texts of the messages shown.</summary>
		internal static List<string> RunTree(long userGroupNum,Action<UserControlSecurityTree> action) {
			return AccessRig.Run(() => {
				using Form form=new Form { Size=new Size(600,900) };
				UserControlSecurityTree userControlSecurityTree=new UserControlSecurityTree { Dock=DockStyle.Fill };
				form.Controls.Add(userControlSecurityTree);
				form.CreateControl();
				_=AccessRig.Get<TreeView>(userControlSecurityTree,"treePermissions").Handle;
				userControlSecurityTree.FillTreePermissionsInitial();
				userControlSecurityTree.FillForUserGroup(userGroupNum);
				action(userControlSecurityTree);
			});
		}

		[TestMethod]
		public void PermissionTree_EachClickIsOneSave() {
			long userGroupNum=AccessRig.NewGroup(EnumPermType.Backup);
			_listGrants=new List<ApiGroupPermission> { new ApiGroupPermission { GroupPermKey="grouppermission-1",UserGroupNum=userGroupNum,PermType="Backup" } };
			SwitchOn();
			string tables=GetTables();
			RunTree(userGroupNum,x => {
				Click(x,EnumPermType.ChooseDatabase);
				Click(x,EnumPermType.Backup);
				x.SetAll();
				x.SetNone();
			});
			Assert.AreEqual(tables,GetTables());
			CollectionAssert.AreEqual(new[] { "{\"Grant\":[{\"PermType\":\"ChooseDatabase\"}]}","{\"Revoke\":[\"Backup\"]}","{\"SetAll\":true}","{\"SetNone\":true}" },
				_listCalls.Where(x => x.body!=null).Select(x => x.body!.ToJsonString()).ToList());
			AssertNoLines();
		}

		///<summary>The reports that a group may open are chosen in a window of their own, whose save has a line for each: one more of the tree's own would tell the same twice.</summary>
		[TestMethod]
		public void PermissionTree_ReportsChosenInTheirWindow_HaveTheApisLinesAlone() {
			long userGroupNum=AccessRig.NewGroup(EnumPermType.Backup);
			int countOpened=0;
			void ClickReports() => RunTree(userGroupNum,x => {
				x.ReportPermissionChecked+=(sender,e) => {
					countOpened++;
					return DialogResult.OK;
				};
				Click(x,EnumPermType.Reports);
			});
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
			ClickReports();
			Assert.AreEqual(1,AccessRig.LogTexts(_securityLogNum).Count(x => x.StartsWith("Permission 'Reports' changes made",StringComparison.Ordinal)));
			SwitchOn();
			ClickReports();
			Assert.AreEqual(2,countOpened);
			AssertNoLines();
		}

		///<summary>The area is off here: Fee Schedule Edit brings the permission that comes with it only to a group that lacks it, not a second row of it.</summary>
		[TestMethod]
		public void PermissionTree_FeeSchedules_AddNoSecondRow() {
			long userGroupNum=AccessRig.NewGroup(EnumPermType.AllowFeeEditWhileReceivingClaim);
			RunTree(userGroupNum,x => Click(x,EnumPermType.FeeSchedEdit));
			CollectionAssert.AreEqual(new[] { "AllowFeeEditWhileReceivingClaim","FeeSchedEdit" },GroupPermissions.GetPermsNoCache(userGroupNum).Select(x => x.PermType.ToString()).OrderBy(x => x).ToList());
		}
		#endregion User groups and permissions

		#region Other windows
		[TestMethod]
		public void DentalSchool_SaysHowManyWouldMove_AndWhyTheyCannot() {
			UserGroup userGroup=UserGroups.GetGroup(AccessRig.NewGroup());
			SwitchOn();
			List<string> listRefusals=new List<string>();
			_funcAnswer=apiCall => new DentalSchoolUserGroupSet { Count=12,Refusals=listRefusals };
			List<string> Pick() {
				_listCalls.Clear();
				return AccessRig.Run(() => {
					using FormDentalSchoolSetup formDentalSchoolSetup=new FormDentalSchoolSetup();
					AccessRig.Call(formDentalSchoolSetup,"SaveUserGroup",userGroup,false);
				});
			}
			StringAssert.Contains(Pick().Single(),"Users who would get it in place of the user groups they have: 12");
			Assert.IsTrue(_listCalls[1].body!["MoveUsers"]!.GetValue<bool>());
			listRefusals.Add("last_admin");
			StringAssert.StartsWith(Pick().Single(),"Cannot move students to the new user group because it would leave no users with the SecurityAdmin permission.");
			Assert.AreEqual(2,_listCalls.Count);
			Assert.IsFalse(_listCalls[1].body!["MoveUsers"]!.GetValue<bool>(),"Only the group for new ones.");
			listRefusals[0]="school_group_admin";
			Assert.AreEqual("A user group with the Security Admin permission is not for students or instructors.",Pick().Single());
			Assert.AreEqual(1,_listCalls.Count,"Not for new ones either.");
		}

		[TestMethod]
		public void OryxUserSettings_APasswordThatIsStored_IsNeitherShownNorSent() {
			long programNum=Programs.GetCur(ProgramName.Oryx).ProgramNum;
			UserOdPrefs.Insert(new UserOdPref { UserNum=_userodAdmin.UserNum,Fkey=programNum,FkeyType=UserOdFkeyType.ProgramPassword,ValueString="synthetic" });
			UserOdPrefs.RefreshCache();
			SwitchOn();
			void Save(string? password) {
				_listCalls.Clear();
				AccessRig.Run(() => {
					using FormOryxUserSettings formOryxUserSettings=new FormOryxUserSettings();
					AccessRig.Call(formOryxUserSettings,"FormUserSetting_Load");
					Assert.AreEqual("",AccessRig.Get<Control>(formOryxUserSettings,"textPassword").Text);
					AccessRig.Get<Control>(formOryxUserSettings,"textUsername").Text="jane.example";
					if(password!=null) {
						AccessRig.Get<Control>(formOryxUserSettings,"textPassword").Text="typed";
						AccessRig.Get<Control>(formOryxUserSettings,"textPassword").Text=password;
					}
					AccessRig.Call(formOryxUserSettings,"butSave_Click");
				});
			}
			Save(null);
			CollectionAssert.AreEqual(new[] { "ProgramUserName" },_listCalls.Single().body!["Items"]!.AsArray().Select(x => x!["FkeyType"]!.GetValue<string>()).ToList());
			Save("");//typed and cleared again: the window says that an empty box keeps the password
			CollectionAssert.AreEqual(new[] { "ProgramUserName" },_listCalls.Single().body!["Items"]!.AsArray().Select(x => x!["FkeyType"]!.GetValue<string>()).ToList());
			Save("Synthetic-7");
			CollectionAssert.AreEqual(new[] { "ProgramUserName","ProgramPassword" },_listCalls.Single().body!["Items"]!.AsArray().Select(x => x!["FkeyType"]!.GetValue<string>()).ToList());
			Assert.IsFalse(_listCalls.Single().body!.ToJsonString().Contains("Synthetic-7"));
		}

		///<summary>Nobody but this window knows the start passwords: they stay until the API has answered or refused.</summary>
		[TestMethod]
		public void CreateUsers_WithoutAnAnswer_KeepsTheStartPasswords() {
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("P"),"Pat","Example");
			Providers.RefreshCache();
			AccessRig.NewGroup();
			SwitchOn();
			int countMade=0;
			_funcAnswer=apiCall => apiCall.Operation.OperationId!="createProviderUsers" ? null : new ProviderUsersCreated { Items=(apiCall.Body as JsonObject)!["Items"]!.AsArray()
				.Select(x => new ProviderUsersCreatedItemsItem { ProvNum=x!["ProvNum"]!.GetValue<long>(),UserNum=900+countMade,UserName="User"+(++countMade) }).ToList() };
			List<string> listShown=new List<string>();
			AccessRig.Run(() => {
				using FormProviderSetup formProviderSetup=new FormProviderSetup();
				AccessRig.Call(formProviderSetup,"FormProviderSetup_Load");
				AccessRig.Call(formProviderSetup,"FillGrid",true);
				OpenPmsDental.UI.GridOD gridOD=AccessRig.Get<OpenPmsDental.UI.GridOD>(formProviderSetup,"gridMain");
				void Create() {
					gridOD.SetAll(false);
					gridOD.SetSelected(gridOD.ListGridRows.Select(x => x.Tag).Cast<Provider>().ToList().FindIndex(x => x.ProvNum==provNum),true);
					AccessRig.Call(formProviderSetup,"butCreateUsers_Click");
				}
				foreach(ApiException refusal in new[] { ApiAreaUnavailableException.MakeNoAddress(ApiArea.Security),MakeRefusal("internal_error","Broken.",500),MakeRefusal("record_busy","Busy."),
					MakeRefusal("no_group","No group.") })
				{
					_refusal=refusal;
					Create();
				}
				_refusal=null;
				Create();
			},actionWindow:form => listShown.Add(AccessRig.Get<Control>(form,"textMain").Text));
			List<string> listHashes=_listCalls.Where(x => x.operationId=="createProviderUsers").Select(x => x.body!["Items"]![0]!["PasswordHash"]!.GetValue<string>()).ToList();
			Assert.AreEqual(5,listHashes.Count);
			Assert.AreEqual(1,listHashes.Take(4).Distinct().Count(),"The same request until it is refused for good.");
			Assert.AreNotEqual(listHashes[3],listHashes[4],"Refused for good: nobody has that one.");
			string password=listShown.Single().Split("User1: ")[1].Trim();
			Assert.IsTrue(Authentication.CheckPassword(new Userod { Password=listHashes[4] },password));
		}

		///<summary>With Windows accounts only a new user, a copied one and a student go to the API without a word about a password.</summary>
		[TestMethod]
		public void WindowsAccountsOnly_NothingIsSentAboutAPassword() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"),(PrefName.SecurityGroupForStudents,POut.Long(AccessRig.NewGroup())));
			SchoolClasses.Insert(new SchoolClass { GradYear=2032,Descript=AccessRig.NewName("Class ") });
			SchoolClasses.RefreshCache();
			Userod userod=AccessRig.NewUser("Synthetic-1");
			SwitchOn();
			_funcAnswer=apiCall => apiCall.Operation.OperationId=="copyUserod" ? (object)new UserodSaved { UserNum=987655 }
				: apiCall.Operation.OperationId=="saveProvider" ? new ProviderSaved { ProvNum=987656 } : null;
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			try {
				AccessRig.Run(() => {
					using FormUserEdit formUserEdit=OpenUserEdit(new Userod(),isNew:true);
					AccessRig.Get<Control>(formUserEdit,"textUserName").Text=AccessRig.NewName("new");
					AccessRig.Call(formUserEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
					using FormSecurity formSecurity=new FormSecurity();
					formSecurity.CreateControl();
					AccessRig.Call(formSecurity,"UserControlSecurityTabs_CopyUserClick",null,new SecurityEventArgs(userod));
					using FormProvStudentEdit formProvStudentEdit=new FormProvStudentEdit { ProviderStudent=new Provider { IsNew=true,FName="Sam",LName="Student" } };
					AccessRig.Call(formProvStudentEdit,"FormProvStudentEdit_Load");
					AccessRig.Get<Control>(formProvStudentEdit,"textAbbr").Text=AccessRig.NewName("S");
					AccessRig.Get<Control>(formProvStudentEdit,"textUserName").Text=AccessRig.NewName("student");
					AccessRig.Call(formProvStudentEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formProvStudentEdit.DialogResult);
				},actionWindow:form => Assert.Fail(form.GetType().Name+" opened."));
			}
			finally {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			}
			CollectionAssert.IsSubsetOf(new[] { "saveUserod","copyUserod","saveProvider" },_listCalls.Select(x => x.operationId).ToList());
			foreach((string operationId,JsonObject? body) in _listCalls) {
				string text=body?.ToJsonString()??"";
				Assert.IsFalse(text.Contains("PasswordHash") || text.Contains("IsStrong"),operationId);
				Assert.IsFalse(operationId!="saveUserod" && text.Contains("IsPasswordResetRequired"),operationId);
			}
		}

		///<summary>Copy User again after a lost answer is the same request, without the question for a password.</summary>
		[TestMethod]
		public void CopyUser_AfterALostAnswer_AsksAfterTheSameCopy() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			SwitchOn();
			_funcAnswer=apiCall => apiCall.Operation.OperationId=="copyUserod" ? new UserodSaved { UserNum=987655 } : null;
			int countPrompts=0;
			List<string> listMessages=AccessRig.Run(() => {
				using FormSecurity formSecurity=new FormSecurity();
				formSecurity.CreateControl();
				ApiUnavailableException apiUnavailableException=new ApiUnavailableException("copyUserod","The OpenPMS API is not answering.");
				typeof(ApiUnavailableException).GetProperty(nameof(ApiUnavailableException.MayHaveReachedApi))!.SetValue(apiUnavailableException,true);
				_refusal=apiUnavailableException;
				AccessRig.Call(formSecurity,"UserControlSecurityTabs_CopyUserClick",null,new SecurityEventArgs(userod));
				_refusal=null;
				AccessRig.Call(formSecurity,"UserControlSecurityTabs_CopyUserClick",null,new SecurityEventArgs(userod));
			},actionWindow:form => {
				countPrompts++;
				AccessRig.Get<Control>(form,"textPassword").Text="Synthetic-Pass-2";
				AccessRig.Call(form,"butSave_Click");
			});
			Assert.AreEqual(1,countPrompts);
			StringAssert.Contains(listMessages.Single(),"Click Copy User again for the same user to be sure");
			List<string> listBodies=_listCalls.Where(x => x.operationId=="copyUserod").Select(x => x.body!.ToJsonString()).ToList();
			Assert.AreEqual(2,listBodies.Count);
			Assert.AreEqual(listBodies[0],listBodies[1]);
		}

		///<summary>A Yes was for what the question named: changed since, it is asked again.</summary>
		[TestMethod]
		public void EditUser_AConfirmedQuestion_IsForgotten_WhenWhatItWasAboutChanges() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			SwitchOn();
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userod);
				AccessRig.Get<List<string>>(formUserEdit,"_listConfirmed").Add(UserEdit.REASON_ACTS_FOR_CLIENT);//answered for a save that was then refused
				AccessRig.Get<OpenPmsDental.UI.CheckBox>(formUserEdit,"checkIsHidden").Checked=true;
				_refusal=MakeRefusal("record_busy","Busy.");
				AccessRig.Call(formUserEdit,"butSave_Click");
				AccessRig.Get<List<string>>(formUserEdit,"_listConfirmed").Add(UserEdit.REASON_ACTS_FOR_CLIENT);
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(1,AccessRig.Get<List<string>>(formUserEdit,"_listConfirmed").Count,"The same save again needs no second answer.");
				AccessRig.Get<Control>(formUserEdit,"textDoseSpotUserID").Text="D-78";
				AccessRig.Call(formUserEdit,"butSave_Click");
			});
			List<JsonObject> listBodies=_listCalls.Where(x => x.operationId=="saveUserod").Select(x => x.body!).ToList();
			CollectionAssert.AreEqual(new[] { false,true,false },listBodies.Select(x => x["Confirm"]!=null).ToList());
		}
		#endregion Other windows

		#region Signing in, whatever the API does
		[TestMethod]
		public void SigningIn_DependsOnNothing_AndTheOldFormWaitsForTheApi() {
			Userod userod=AccessRig.NewUser("",x => x.SetPassword(Authentication.GenerateLoginDetailsMD5("Synthetic-3")));
			string stored=AccessRig.UserValue("Password",userod.UserNum);
			SwitchOn();
			SecurityCalls.FuncAnswerOverride=null;//no API at all: this computer has no address for one
			PasswordSaves.ActionRunInBackgroundOverride=action => action();
			Assert.IsNull(Userods.CheckUserAndPassword(userod.UserName,"wrong",isEcw:false,hasExceptions:false));
			Assert.AreEqual("1",AccessRig.UserValue("FailedAttempts",userod.UserNum),"Signing in writes its own columns.");
			Userod userodSignedIn=Userods.CheckUserAndPassword(userod.UserName,"Synthetic-3",isEcw:false);
			Assert.AreEqual(userod.UserNum,userodSignedIn.UserNum);
			Security.CurUser=userodSignedIn;
			Security.IsUserLoggedIn=true;
			userodSignedIn.DateTLastLogin=DateTime.Now;
			Userods.UpdateDateTLastLogin(userodSignedIn);
			Assert.AreEqual(stored,AccessRig.UserValue("Password",userod.UserNum),"The older form stays until the API stores the new one.");
			for(int i=0;i<5;i++) {
				Userods.RecordLogOnAttempt(userod.UserNum,isSuccess:false);
			}
			Assert.ThrowsExactly<ApplicationException>(() => Userods.CheckUserAndPassword(userod.UserName,"Synthetic-3",isEcw:false));
		}

		[TestMethod]
		public void APasswordAskedForAtSignIn_WithoutTheApi_KeepsTheOldOne_AndSignsIn() {
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.IsPasswordResetRequired=true);
			SwitchOn();
			SecurityCalls.FuncAnswerOverride=null;
			Security.CurUser=userod;
			PasswordResetStatus passwordResetStatus=UserLogOn.ResetPasswordIfRequired(userod,() => new NewPassword { Container=Authentication.GenerateLoginDetailsSHA512("Synthetic-2"),
				IsStrong=true,Typed="Synthetic-2" },out string message);
			Assert.AreEqual(PasswordResetStatus.NotSaved,passwordResetStatus);
			StringAssert.Contains(message,"at your next log on");
			Assert.IsTrue(Authentication.CheckPassword(Userods.GetUserNoCache(userod.UserNum),"Synthetic-1"));
			Assert.AreEqual("1",AccessRig.UserValue("IsPasswordResetRequired",userod.UserNum));
		}

		///<summary>A weak password that must be changed at the log-on window: true lets the user in. Only another password can help when the API refuses this one, so the window stays.</summary>
		[TestMethod]
		public void AWeakPassword_IsChangedAtLogOn_OrTheUserIsLetInWithIt() {
			Security.CurUser=AccessRig.NewUser("Synthetic-1");
			SwitchOn();
			(bool isLetIn,List<string> listMessages) Change() {
				bool isLetIn=false;
				List<string> listMessages=AccessRig.Run(() => isLetIn=SecurityL.ChangePassword(isForcedLogOff:true),actionWindow:form => {
					AccessRig.Get<Control>(form,"textCurrent").Text="Synthetic-1";
					AccessRig.Get<Control>(form,"textPassword").Text="Synthetic-2";
					AccessRig.Call(form,"butSave_Click");
				});
				return (isLetIn,listMessages);
			}
			_refusal=new ApiUnavailableException("setUserodPasswordHash","Not answering.");
			(bool isLetIn,List<string> listMessages)=Change();
			Assert.IsTrue(isLetIn);
			CollectionAssert.AreEqual(new[] { "Your password must be changed, but the OpenPMS API is not answering. You will be asked again at your next log on." },listMessages);
			_refusal=MakeRefusal("password_not_strong","Choose another one.",422);
			(isLetIn,listMessages)=Change();
			Assert.IsFalse(isLetIn);
			CollectionAssert.AreEqual(new[] { "Choose another one." },listMessages);
			_refusal=MakeRefusal("invalid_hash","Not a hash.",422);
			(isLetIn,listMessages)=Change();
			Assert.IsTrue(isLetIn,"No other password helps, so nobody is held here.");
			_refusal=null;
			(isLetIn,listMessages)=Change();
			Assert.IsTrue(isLetIn);
			Assert.AreEqual(0,listMessages.Count);
			AssertNoLines();
		}

		///<summary>The new password is refused and the log-on window stays open: what was begun with the API for this user ends, since somebody else can sign in now.</summary>
		[TestMethod]
		public void AWeakPasswordRefused_EndsTheSignInWithTheApi() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.PasswordsMustBeStrong,"1"),(PrefName.PasswordsWeakChangeToStrong,"1"));
			Userod userod=AccessRig.NewUser("weak");
			SwitchOn();
			_refusal=MakeRefusal("password_not_strong","Choose another one.",422);
			long generationSignIn=0;
			AccessRig.Run(() => {
				using FormLogOn formLogOn=new FormLogOn(userod.UserNum);
				AccessRig.Call(formLogOn,"FormLogOn_Load");
				AccessRig.Get<Control>(formLogOn,"textPassword").Text="weak";
				AccessRig.Call(formLogOn,"butOK_Click");
				Assert.AreEqual(DialogResult.None,formLogOn.DialogResult);
			},actionWindow:form => {
				generationSignIn=ApiConnection.GetGenerationSignIn();
				AccessRig.Get<Control>(form,"textCurrent").Text="weak";
				AccessRig.Get<Control>(form,"textPassword").Text="Synthetic-Pass-2";
				AccessRig.Call(form,"butSave_Click");
			});
			Assert.AreEqual(1,_listCalls.Count);
			Assert.AreNotEqual(generationSignIn,ApiConnection.GetGenerationSignIn());
		}

		[TestMethod]
		public void ABadge_IsABadge_ForTheApi() {
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.BadgeId="77004721");
			using PrefsFor prefsFor=new PrefsFor((PrefName.SecurityBadgesRequirePassword,"0"));
			AccessRig.Run(() => {
				using System.Windows.Forms.WindowsFormsSynchronizationContext windowsFormsSynchronizationContext=new System.Windows.Forms.WindowsFormsSynchronizationContext();
				System.Threading.SynchronizationContext.SetSynchronizationContext(windowsFormsSynchronizationContext);
				using FormLogOn formLogOn=new FormLogOn();
				typeof(FormLogOn).GetField("_keyboardInput",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(formLogOn,"77004721");
				AccessRig.Call(formLogOn,"_dispatcherTimer_Tick");
				for(int i=0;i<1000 && formLogOn.DialogResult==DialogResult.None;i++) {
					System.Windows.Forms.Application.DoEvents();
					System.Threading.Thread.Sleep(5);
				}
				Assert.AreEqual(DialogResult.OK,formLogOn.DialogResult);
				Assert.AreEqual(userod.UserNum,Security.CurUser.UserNum);
				Assert.AreEqual(ApiAuthMethod.Badge,ApiConnection.GetAuthMethod(Security.CurUser));
				ApiConnection.EndSession();
				Assert.AreEqual(ApiAuthMethod.Password,ApiConnection.GetAuthMethod(Security.CurUser));
			});
		}

		///<summary>The clinic a user leaves is one of their own settings: signing off neither writes it nor waits for it.</summary>
		[TestMethod]
		public void SigningOff_LeavesTheClinicToTheApi() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.ClinicTrackLast,"User"));
			long clinicNum=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			Clinics.RefreshCache();
			SwitchOn();
			string tables=GetTables();
			Clinics.LoadClinicNumForUser();
			Clinics.SetClinicNum(clinicNum);
			Assert.AreEqual(clinicNum,UserOdPrefs.GetByUserAndFkeyType(_userodAdmin.UserNum,UserOdFkeyType.ClinicLast).Single().Fkey,"This computer has it, also after a refresh.");
			Clinics.LogOff();
			Assert.AreEqual(tables,GetTables());
		}
		#endregion Signing in, whatever the API does
	}
}

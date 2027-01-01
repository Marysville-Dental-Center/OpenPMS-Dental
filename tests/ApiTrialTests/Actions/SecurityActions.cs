// The security area, first half (docs/specs/api-security-practice.md; port note MA-ROUTE-SECURITY): users, passwords, badges, user groups, permissions, a dental school's groups and a user's own
// settings. The second half is in SecuritySetupActions.cs. No action changes one of the five users of the start, and none says a password.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.User_Controls;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SecurityArea;
using UnitTestsCore;
using static ApiTrialTests.Actions.SecurityRows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class SecurityActions {
		private static readonly TrialAction[] _arrayUsers=new[] {
			#region Users
			new TrialAction("A user is added with a start password",x => {
				x.Keys["group"]=NewGroup("Example group ",EnumPermType.AppointmentsModule);
				ArrangeProvider(x);
			},x => AddUser(x,form => {
				Choose(form,"listProv",Get<List<Provider>>(form,"_listProviders").FindIndex(y => y.ProvNum==x.Keys["provider"])+1);
			})),
			new TrialAction("A user is added with a password that is typed",x => x.Keys["group"]=NewGroup("Example group "),x => AddUser(x,form => TypePassword(x,form))),
			new TrialAction("A user's name and time of automatic log-off are changed",ArrangeUser,x => EditUser(x,form => {
				Type(form,"textUserName",Get<Control>(form,"textUserName").Text+" B");
				Type(form,"textLogOffAfterMinutes","20");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user's time of automatic log-off is cleared",x => {
				ArrangeUser(x);
				UserOdPrefs.Insert(new UserOdPref { UserNum=x.Keys["user"],FkeyType=UserOdFkeyType.LogOffTimerOverride,ValueString="15" });
				UserOdPrefs.RefreshCache();
			},x => EditUser(x,form => {
				Type(form,"textLogOffAfterMinutes","");
				Press(form,"butSave_Click");
			})),
			//The settings of somebody else than who is signed in: the list in memory has the own ones alone
			new TrialAction("Another user's log-off time and DoseSpot numbers are shown, and kept when the name is changed",ArrangeUserWithSettings,x => EditUser(x,form => {
				SayUserSettings(x,form);
				Type(form,"textUserName",Get<Control>(form,"textUserName").Text+" B");
				Press(form,"butSave_Click");
			})),
			new TrialAction("Another user's stored log-off time is changed",ArrangeUserWithSettings,x => EditUser(x,form => {
				SayUserSettings(x,form);
				Type(form,"textLogOffAfterMinutes","25");
				Press(form,"butSave_Click");
			})),
			new TrialAction("Another user's stored log-off time is cleared, the DoseSpot numbers stay",ArrangeUserWithSettings,x => EditUser(x,form => {
				SayUserSettings(x,form);
				Type(form,"textLogOffAfterMinutes","");
				Press(form,"butSave_Click");
			})),
			new TrialAction("Another user's DoseSpot number is changed",ArrangeUserWithSettings,x => EditUser(x,form => {
				SayUserSettings(x,form);
				Get<Control>(form,"textDoseSpotUserID").Text="1003";
				Press(form,"butSave_Click");
			})),
			new TrialAction("Another user gets the DoseSpot number of a third one",x => {
				ArrangeUserWithSettings(x);
				x.Keys["third"]=NewUser(x.Keys["group"]);
				InsertDoseSpotNumber(x.Keys["third"],0,"1009");
				UserOdPrefs.RefreshCache();
			},x => EditUser(x,form => {
				Get<Control>(form,"textDoseSpotUserID").Text="1009";
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user gets a second user group",ArrangeUser,x => EditUser(x,form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listUserGroup").SetSelected(IndexOfGroup(form,x.Keys["second"]));
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user is moved to another user group",ArrangeUser,x => EditUser(x,form => {
				Choose(form,"listUserGroup",IndexOfGroup(form,x.Keys["second"]));
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user gets a provider and an employee",x => {
				ArrangeUser(x);
				ArrangeProvider(x);
			},x => EditUser(x,form => {
				Choose(form,"listProv",Get<List<Provider>>(form,"_listProviders").FindIndex(y => y.ProvNum==x.Keys["provider"])+1);
				Choose(form,"listEmployee",1);
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user is restricted to one clinic",ArrangeUser,x => EditUser(x,form => {
				int index=Get<List<Clinic>>(form,"_listClinicsToGive").FindIndex(y => y.ClinicNum==Rows.CLINIC);
				Choose(form,"listClinic",index+1);
				Choose(form,"listClinicMulti",index);
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user restricted to a clinic may use all",x => {
				ArrangeUser(x);
				DataCore.NonQ("UPDATE userod SET ClinicNum="+POut.Long(Rows.CLINIC)+",ClinicIsRestricted=1 WHERE UserNum="+POut.Long(x.Keys["user"]));
				DataCore.NonQ("INSERT INTO userclinic (UserNum,ClinicNum) VALUES ("+POut.Long(x.Keys["user"])+","+POut.Long(Rows.CLINIC)+")");
				RefreshCaches();
			},x => EditUser(x,form => {
				Choose(form,"listClinic",0);
				Choose(form,"listClinicMulti",-1);
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user subscribes to an alert of all clinics",ArrangeUser,x => EditUser(x,form => {
				Choose(form,"listAlertSubMulti",0);
				Choose(form,"listAlertSubsClinicsMulti",0);
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user's alerts are taken away",x => {
				ArrangeUser(x);
				AlertSubs.Insert(new AlertSub(x.Keys["user"],Rows.CLINIC,AlertCategories.GetDeepCopy()[0].AlertCategoryNum));
			},x => EditUser(x,form => {
				Choose(form,"listAlertSubMulti",-1);
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user is hidden",ArrangeUser,x => EditUser(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIsHidden").Checked=true;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A hidden user is shown again",x => {
				ArrangeUser(x);
				DataCore.NonQ("UPDATE userod SET IsHidden=1 WHERE UserNum="+POut.Long(x.Keys["user"]));
				RefreshCaches();
			},x => EditUser(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIsHidden").Checked=false;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user must choose a new password",ArrangeUser,x => EditUser(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkRequireReset").Checked=true;
				Press(form,"butSave_Click");
			})),
			new TrialAction("An administrator gives a user a new password",ArrangeUser,x => EditUser(x,form => {
				TypePassword(x,form);
				Press(form,"butSave_Click");
			})),
			new TrialAction("An administrator gives a user a new start password",ArrangeUser,x => EditUser(x,form => {
				x.Windows[nameof(FormUserPassword)]=formPassword => Press(formPassword,"butSave_Click");//nothing typed
				Press(form,"butPassword_Click");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user gets a DoseSpot ID",ArrangeUser,x => EditUser(x,form => {
				Type(form,"textDoseSpotUserID"," D-77 ");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user gets the DoseSpot ID of another one",ArrangeTwoWithDoseSpot,x => EditUser(x,form => {
				Type(form,"textDoseSpotUserID","D-SAME");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user does not get the DoseSpot ID of another one after all",ArrangeTwoWithDoseSpot,x => {
				x.Answers["DoseSpot"]=DialogResult.Cancel;
				EditUser(x,form => {
					Type(form,"textDoseSpotUserID","D-SAME");
					Press(form,"butSave_Click");
				});
			}) { ChangesNothing="Cancel is answered" },
			new TrialAction("A user gets a badge in Edit User",ArrangeUser,x => EditUser(x,form => {
				Type(form,"textBadgeId","0004711");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A user gets a name that another one has",x => {
				ArrangeUser(x);
				x.Keys["other"]=NewUser(x.Keys["group"]);
			},x => EditUser(x,form => {
				Type(form,"textUserName",Userods.GetUserNoCache(x.Keys["other"]).UserName);
				Press(form,"butSave_Click");
			})) { ChangesNothing="the name is refused" },
			new TrialAction("A user keeps a name at least",ArrangeUser,x => EditUser(x,form => {
				Type(form,"textUserName","");
				Press(form,"butSave_Click");
			})) { ChangesNothing="the window refuses" },
			new TrialAction("A user is saved unchanged",ArrangeUser,x => EditUser(x,form => Press(form,"butSave_Click"))) { ChangesNothing="nothing was changed" },
			new TrialAction("A user is changed while somebody else moves them to another group",ArrangeUser,x => {
				x.Windows[nameof(FormUserEdit)]=form => {
					Type(form,"textLogOffAfterMinutes","25");
					Press(form,"butSave_Click");
				};
				using FormUserEdit formUserEdit=new FormUserEdit((Userod)x.Kept["user"]);
				x.Say("Edit User",formUserEdit.ShowDialog());
			}) { Read=x => x.Kept["user"]=Userods.GetUserNoCache(x.Keys["user"]),
				Between=x => DataCore.NonQ("UPDATE usergroupattach SET UserGroupNum="+POut.Long(x.Keys["second"])+" WHERE UserNum="+POut.Long(x.Keys["user"])) },
			new TrialAction("A locked user is unlocked",x => {
				ArrangeUser(x);
				DataCore.NonQ("UPDATE userod SET FailedAttempts=5,DateTFail=CURDATE() WHERE UserNum="+POut.Long(x.Keys["user"]));
				RefreshCaches();
			},x => EditUser(x,form => Press(form,"butUnlock_Click"))),
			new TrialAction("A user is copied",x => {
				ArrangeUser(x);
				AlertSubs.Insert(new AlertSub(x.Keys["user"],Rows.CLINIC,AlertCategories.GetDeepCopy()[0].AlertCategoryNum));
			},x => InSecurity(x,form => {
				x.Windows[nameof(FormUserPassword)]=formPassword => {
					Type(formPassword,"textPassword",PASSWORD_NEW);
					Press(formPassword,"butSave_Click");
				};
				UserControlSecurityUserGroup userControlSecurityUserGroup=Get<UserControlSecurityUserGroup>(form,"userControlSecurityUserGroup");
				userControlSecurityUserGroup.SelectedUser=Userods.GetUser(x.Keys["user"]);
				Press(userControlSecurityUserGroup,"butCopyUser_Click");
			})),
			new TrialAction("The name of an old user is changed",x => { },x => EditUser(x,form => {
				Type(form,"textUserName","old."+x.Keys["userod"]);
				Press(form,"butSave_Click");
			},x.Keys["userod"])) { KindsOf="userod" },
			#endregion Users
		};

		private static readonly TrialAction[] _arrayGroups=new[] {
			#region User groups and permissions
			new TrialAction("A user group is added",x => { },x => InSecurity(x,form => {
				string name=NewName("Hygiene ");
				x.Windows[nameof(FrmUserGroupEdit)]=formGroup => {
					Type(formGroup,"textDescription",name);
					Press(formGroup,"butSave_Click");
				};
				Press(Get<UserControlSecurityUserGroup>(form,"userControlSecurityUserGroup"),"butAddGroup_Click");
			})),
			new TrialAction("A user group is renamed",ArrangeUser,x => InGroup(x,"group",userControlSecurityUserGroup => {
				x.Windows[nameof(FrmUserGroupEdit)]=formGroup => {
					Type(formGroup,"textDescription",NewName("Renamed "));
					Press(formGroup,"butSave_Click");
				};
				Press(userControlSecurityUserGroup,"butEditGroup_Click");
			})),
			new TrialAction("A user group nobody is in is deleted",ArrangeUser,x => InGroup(x,"second",userControlSecurityUserGroup => {
				x.Windows[nameof(FrmUserGroupEdit)]=formGroup => Press(formGroup,"butDelete_Click");
				Press(userControlSecurityUserGroup,"butEditGroup_Click");
			})),
			new TrialAction("A user group with users cannot be deleted",ArrangeUser,x => InGroup(x,"group",userControlSecurityUserGroup => {
				x.Windows[nameof(FrmUserGroupEdit)]=formGroup => Press(formGroup,"butDelete_Click");
				Press(userControlSecurityUserGroup,"butEditGroup_Click");
			})),
			new TrialAction("A permission is given to a user group",ArrangeUser,x => InTree(x,y => Tick(y,EnumPermType.Backup))),
			new TrialAction("A permission of the program's own is given to a user group",ArrangeUser,x => InTree(x,y => Tick(y,EnumPermType.EquipmentSetup))),
			new TrialAction("A permission is taken from a user group",ArrangeUser,x => InTree(x,y => Tick(y,EnumPermType.AppointmentsModule))),
			new TrialAction("A permission is given for changes of the last 30 days",ArrangeUser,x => {
				x.Windows[nameof(FormGroupPermEdit)]=form => {
					Type(form,"textDays","30");
					Press(form,"butSave_Click");
				};
				InTree(x,y => Tick(y,EnumPermType.AdjustmentCreate));
			}),
			new TrialAction("The permission for existing procedures brings those that belong to it",ArrangeUser,x => {
				x.Windows[nameof(FormGroupPermEdit)]=form => Press(form,"butSave_Click");
				InTree(x,y => Tick(y,EnumPermType.ProcExistingEdit));
			}),
			new TrialAction("The permission for fee schedules brings the one that belongs to it",ArrangeUser,x => InTree(x,y => Tick(y,EnumPermType.FeeSchedEdit))),
			new TrialAction("Security Admin is given to a user group",ArrangeUser,x => InTree(x,y => Tick(y,EnumPermType.SecurityAdmin))),
			new TrialAction("All permissions are given to a user group",ArrangeUser,x => InGroup(x,"group",y => Press(y,"butSetAll_Click"))),
			new TrialAction("All permissions are taken from a user group",ArrangeUser,x => InGroup(x,"group",y => Press(y,"butSetNone_Click"))),
			new TrialAction("Two adjustment types are denied to a user group",ArrangeUser,x => {
				x.Windows[nameof(FormDefinitionPicker)]=form => {
					Get<OpenPmsDental.UI.GridOD>(form,"gridMain").SetSelected(new[] { 0,1 },true);
					Press(form,"butOK_Click");
				};
				InTree(x,y => Tick(y,EnumPermType.AdjustmentTypeDeny));
			}),
			new TrialAction("A report is allowed to a user group",ArrangeUser,x => {
				x.Windows[nameof(FormReportSetup)]=form => {
					Get<UserControlReportSetup>(form,"userControlReportSetup").ListGroupPermissionsForReports.Add(new GroupPermission { UserGroupNum=x.Keys["group"],PermType=EnumPermType.Reports,
						FKey=DisplayReports.GetAll(true).OrderBy(y => y.DisplayReportNum).First().DisplayReportNum });
					Press(form,"butSave_Click");
				};
				InTree(x,y => Tick(y,EnumPermType.Reports));
			}),
			new TrialAction("A dashboard is allowed to a user group",x => {
				ArrangeUser(x);
				x.Keys["sheet"]=SheetDefs.InsertOrUpdate(new SheetDef(SheetTypeEnum.PatientDashboardWidget) { Description=NewName("Dashboard "),SheetFieldDefs=new List<SheetFieldDef>(),IsNew=true });
				SheetDefs.RefreshCache();
			},x => {
				x.Windows[nameof(FormDashboardWidgetSetup)]=form => {
					Get<List<GroupPermission>>(form,"_listGroupPermissions").Add(new GroupPermission { UserGroupNum=x.Keys["group"],PermType=EnumPermType.DashboardWidget,FKey=x.Keys["sheet"] });
					Press(form,"butSave_Click");
				};
				using FormDashboardWidgetSetup formDashboardWidgetSetup=new FormDashboardWidgetSetup();
				x.Say("Dashboard Setup",formDashboardWidgetSetup.ShowDialog());
			}),
			#endregion User groups and permissions
		};

		private static readonly TrialAction[] _arrayOther=new[] {
			#region Badges, inboxes, a dental school
			new TrialAction("A user gets a badge",ArrangeUser,x => EditBadge(x,"0004712")) { Permission=EnumPermType.BadgeIdEdit },
			new TrialAction("A user gets the badge number of another one",x => {
				ArrangeUser(x);
				x.Keys["other"]=NewUser(x.Keys["group"]);
				DataCore.NonQ("UPDATE userod SET BadgeId='4715' WHERE UserNum="+POut.Long(x.Keys["other"]));
				RefreshCaches();
			},x => EditBadge(x,"0004715")) { Permission=EnumPermType.BadgeIdEdit,ChangesNothing="the window refuses: somebody else has the number" },
			new TrialAction("A user's badge is taken away",x => {
				ArrangeUser(x);
				DataCore.NonQ("UPDATE userod SET BadgeId='4713' WHERE UserNum="+POut.Long(x.Keys["user"]));
				RefreshCaches();
			},x => EditBadge(x,"")) { Permission=EnumPermType.BadgeIdEdit },
			new TrialAction("A user gets an inbox",x => {
				ArrangeUser(x);
				x.Keys["list"]=TaskLists.Insert(new TaskList { Descript=NewName("Inbox "),DateType=TaskDateType.None,TaskListStatus=TaskListStatusEnum.Active });
			},x => {
				x.Windows[nameof(FormTaskInboxSetup)]=form => {
					Select(form,"gridMain",Get<List<Userod>>(form,"listUserods").FindIndex(y => y.UserNum==x.Keys["user"]));
					Choose(form,"listMain",Get<List<TaskList>>(form,"listTaskListsTrunk").FindIndex(y => y.TaskListNum==x.Keys["list"])+1);
					Press(form,"butSet_Click");
					Press(form,"butSave_Click");
				};
				using FormTaskInboxSetup formTaskInboxSetup=new FormTaskInboxSetup();
				x.Say("Inboxes",formTaskInboxSetup.ShowDialog());
			}) { Permission=EnumPermType.Setup },
			new TrialAction("New students get another user group",ArrangeStudents,x => SetSchoolGroup(x,DialogResult.No)),
			new TrialAction("All students get another user group",ArrangeStudents,x => SetSchoolGroup(x,DialogResult.Yes)),
			#endregion Badges, inboxes, a dental school
		};

		private static readonly TrialAction[] _arrayOwn=new[] {
			#region One's own password and settings, and a user who is added without Security Admin
			//The action signs in as a user of its own. Nobody else can do it for them, so no permission is asked.
			new TrialAction("One's own new password",ArrangeUser,x => {
				SignInAs(x.Keys["user"]);
				ChangeOwnPassword(x,PASSWORD);
			}),
			new TrialAction("One's own new password without the right one",ArrangeUser,x => {
				SignInAs(x.Keys["user"]);
				ChangeOwnPassword(x,"Not-this-one");
			}),
			new TrialAction("A user's own settings",ArrangeUser,x => {
				SignInAs(x.Keys["user"]);
				ChangeSettings(x,true);
			}),
			new TrialAction("A user's own settings are taken back",x => {
				ArrangeUser(x);
				foreach(UserOdFkeyType userOdFkeyType in new[] { UserOdFkeyType.SuppressLogOffMessage,UserOdFkeyType.ToothChartUsesDiffColorByProv }) {
					UserOdPrefs.Insert(new UserOdPref { UserNum=x.Keys["user"],FkeyType=userOdFkeyType });
				}
				UserOdPrefs.RefreshCache();
			},x => {
				SignInAs(x.Keys["user"]);
				ChangeSettings(x,false);
			}),
			new TrialAction("A user's own accounts of a program link",ArrangeUser,x => {
				SignInAs(x.Keys["user"]);
				x.Windows[nameof(FormOryxUserSettings)]=form => {
					Type(form,"textUsername","kim.example");
					Press(form,"butSave_Click");
				};
				using FormOryxUserSettings formOryxUserSettings=new FormOryxUserSettings();
				x.Say("Settings",formOryxUserSettings.ShowDialog());
				UserSettings.SendWaiting();
			}),
			new TrialAction("A user is added without Security Admin",x => {
				ArrangeUser(x);
				x.Keys["adder"]=NewUser(NewGroup("Office ",EnumPermType.AddNewUser));
				Prefs.UpdateLong(PrefName.DefaultUserGroup,x.Keys["second"]);
				Prefs.RefreshCache();
			},x => {
				SignInAs(x.Keys["adder"]);
				string name=NewName("lee.example");
				x.Windows[nameof(FormUserEdit)]=form => {
					Type(form,"textUserName",name);
					Press(form,"butSave_Click");
				};
				using FormUserEdit formUserEdit=new FormUserEdit(new Userod(),true) { IsNew=true };//File > Add User
				x.Say("Add User",formUserEdit.ShowDialog());
			}),
			#endregion One's own password and settings, and a user who is added without Security Admin
		};

		///<summary>One's own password first: the harness can say soonest what a session that is replaced does to it.</summary>
		public static readonly TrialAction[] Actions=_arrayOwn.Concat(_arrayUsers.Concat(_arrayGroups).Concat(_arrayOther).Select(ForAdministrator)).Concat(SecuritySetupActions.Actions).ToArray();

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two take Security Admin from two groups",x => {
				x.Keys["first"]=NewGroupNamed("First of two",EnumPermType.SecurityAdmin);
				x.Keys["second"]=NewGroupNamed("Second of two",EnumPermType.SecurityAdmin);
				NewUserNamed("one.example",x.Keys["first"]);
				NewUserNamed("two.example",x.Keys["second"]);
			},x => InTree(x,y => Tick(y,EnumPermType.SecurityAdmin),"first"),x => InTree(x,y => Tick(y,EnumPermType.SecurityAdmin),"second"),
				x => x.Say("Groups of the two with Security Admin",DataCore.GetScalar("SELECT COUNT(*) FROM grouppermission WHERE PermType="+POut.Int((int)EnumPermType.SecurityAdmin)
					+" AND UserGroupNum IN ("+POut.Long(x.Keys["first"])+","+POut.Long(x.Keys["second"])+")"))) { User=TrialUser.Administrator,Permission=EnumPermType.SecurityAdmin },
			new TrialRace("Two give one badge to two users",x => {
				DataCore.NonQ("UPDATE userod SET BadgeId='' WHERE BadgeId='4714'");//those of the other order
				x.Keys["group"]=NewGroupNamed("With badges",EnumPermType.AppointmentsModule);
				x.Keys["user"]=NewUserNamed("three.example",x.Keys["group"]);
				x.Keys["other"]=NewUserNamed("four.example",x.Keys["group"]);
			},x => EditBadge(x,"4714"),x => EditBadge(x,"4714","other"),x => x.Say("Users with it",DataCore.GetScalar("SELECT COUNT(*) FROM userod WHERE BadgeId='4714' AND UserNum IN ("
				+POut.Long(x.Keys["user"])+","+POut.Long(x.Keys["other"])+")"))) { User=TrialUser.Administrator,Permission=EnumPermType.BadgeIdEdit },
		};

		private static TrialAction ForAdministrator(TrialAction trialAction) {
			trialAction.User=TrialUser.Administrator;
			trialAction.Permission=trialAction.Permission==EnumPermType.None ? EnumPermType.SecurityAdmin : trialAction.Permission;
			return trialAction;
		}

		private static void Choose(Form form,string listBox,int index) {
			OpenPmsDental.UI.ListBox listBoxFound=Get<OpenPmsDental.UI.ListBox>(form,listBox);
			listBoxFound.ClearSelected();
			if(index>=0) {
				listBoxFound.SetSelected(index);
			}
		}

		private static int IndexOfGroup(Form form,long userGroupNum) {
			return Get<List<UserGroup>>(form,"_listUserGroups").FindIndex(x => x.UserGroupNum==userGroupNum);
		}

		private static void AddUser(TrialContext x,Action<Form> action) {
			InSecurity(x,form => {
				string name=NewName("lee.example");
				x.Windows[nameof(FormUserEdit)]=formUserEdit => {
					Type(formUserEdit,"textUserName",name);
					Choose(formUserEdit,"listUserGroup",IndexOfGroup(formUserEdit,x.Keys["group"]));
					action(formUserEdit);
					Press(formUserEdit,"butSave_Click");
				};
				Press(Get<UserControlSecurityUserGroup>(form,"userControlSecurityUserGroup"),"butAddUser_Click");
			});
		}

		private static void TypePassword(TrialContext x,Form form) {
			x.Windows[nameof(FormUserPassword)]=formPassword => {
				Type(formPassword,"textPassword",PASSWORD_NEW);
				Press(formPassword,"butSave_Click");
			};
			Press(form,"butPassword_Click");
		}

		private static void ArrangeTwoWithDoseSpot(TrialContext x) {
			ArrangeUser(x);
			x.Keys["other"]=NewUser(x.Keys["group"]);
			long programNum=Programs.GetCur(ProgramName.eRx).ProgramNum;
			DataCore.NonQ("DELETE FROM userodpref WHERE ValueString='D-SAME'");
			UserOdPrefs.Insert(new UserOdPref { UserNum=x.Keys["other"],Fkey=programNum,FkeyType=UserOdFkeyType.Program,ValueString="D-SAME" });
			UserOdPrefs.RefreshCache();
		}

		private static void InGroup(TrialContext x,string key,Action<UserControlSecurityUserGroup> action) {
			InSecurity(x,form => {
				UserControlSecurityUserGroup userControlSecurityUserGroup=Get<UserControlSecurityUserGroup>(form,"userControlSecurityUserGroup");
				Get<OpenPmsDental.UI.TabControl>(userControlSecurityUserGroup,"tabControlMain").SelectedTab=Get<OpenPmsDental.UI.TabPage>(userControlSecurityUserGroup,"tabPageUserGroups");
				userControlSecurityUserGroup.SelectedUserGroup=UserGroups.GetGroup(x.Keys[key]);
				action(userControlSecurityUserGroup);
			});
		}

		private static void InTree(TrialContext x,Action<UserControlSecurityTree> action,string key="group") {
			InGroup(x,key,y => action(Get<UserControlSecurityTree>(y,"userControlSecurityTree")));
		}

		///<summary>As the menu, after its list of users.</summary>
		private static void EditBadge(TrialContext x,string badgeId,string key="user") {
			Userod userod=Userods.GetUserNoCache(x.Keys[key]);
			string refusal=UserRules.GetRefusalOfBadge(userod,null);
			if(refusal!="") {
				x.Say("Refused",refusal);
				return;
			}
			x.Windows[nameof(FrmBadgeEdit)]=form => {
				Type(form,"textBadgeID",badgeId);
				Press(form,"butSave_Click");
			};
			new FrmBadgeEdit { UserodCur=userod }.ShowDialog();
		}

		private static void ArrangeStudents(TrialContext x) {
			ArrangeUser(x);
			SchoolClass schoolClass=new SchoolClass { GradYear=2039,Descript="Example" };
			SchoolClasses.Insert(schoolClass);
			SchoolClasses.RefreshCache();
			ArrangeProvider(x);
			DataCore.NonQ("UPDATE provider SET SchoolClassNum="+POut.Long(schoolClass.SchoolClassNum)+" WHERE ProvNum="+POut.Long(x.Keys["provider"]));
			DataCore.NonQ("UPDATE userod SET ProvNum="+POut.Long(x.Keys["provider"])+" WHERE UserNum="+POut.Long(x.Keys["user"]));
			RefreshCaches();
		}

		private static void SetSchoolGroup(TrialContext x,DialogResult answer) {
			x.Answers["Update all existing students"]=answer;
			x.Windows[nameof(FrmUserGroupPicker)]=form => {
				WpfControls.UI.ListBox listBox=Get<WpfControls.UI.ListBox>(form,"listGroups");
				listBox.SetSelected(listBox.Items.GetAll<UserGroup>().FindIndex(y => y.UserGroupNum==x.Keys["second"]));
				Press(form,"butOK_Click");
			};
			x.Windows[nameof(FormDentalSchoolSetup)]=form => Press(form,"butStudentPicker_Click");
			using FormDentalSchoolSetup formDentalSchoolSetup=new FormDentalSchoolSetup();
			formDentalSchoolSetup.ShowDialog();
		}

		private static void ChangeOwnPassword(TrialContext x,string passwordPresent) {
			x.Windows[nameof(FormUserPassword)]=form => {
				Type(form,"textCurrent",passwordPresent);
				Type(form,"textPassword",PASSWORD_NEW);
				Press(form,"butSave_Click");
			};
			x.Say("Changed",SecurityL.ChangePassword(isForcedLogOff:false));
		}

		private static void ChangeSettings(TrialContext x,bool isOn) {
			x.Windows[nameof(FrmUserSetting)]=form => {
				Get<WpfControls.UI.CheckBox>(form,"checkSuppressMessage").Checked=isOn;
				Get<WpfControls.UI.CheckBox>(form,"checkToothChartUsesDiffColorByProv").Checked=isOn;
				Press(form,"butSave_Click");
			};
			new FrmUserSetting().ShowDialog();
			UserSettings.SendWaiting();//else two seconds later, after the action was compared
		}

		///<summary>A user of their own with 15 minutes until the log-off, and with a DoseSpot number for all clinics and one for a clinic.</summary>
		private static void ArrangeUserWithSettings(TrialContext x) {
			ArrangeUser(x);
			UserOdPrefs.Insert(new UserOdPref { UserNum=x.Keys["user"],FkeyType=UserOdFkeyType.LogOffTimerOverride,ValueString="15" });
			InsertDoseSpotNumber(x.Keys["user"],0,"1001");
			InsertDoseSpotNumber(x.Keys["user"],Rows.CLINIC,"1002");
			UserOdPrefs.RefreshCache();
		}

		private static void InsertDoseSpotNumber(long userNum,long clinicNum,string number) {
			UserOdPrefs.Insert(new UserOdPref { UserNum=userNum,Fkey=Programs.GetCur(ProgramName.eRx).ProgramNum,FkeyType=UserOdFkeyType.Program,ClinicNum=clinicNum,ValueString=number });
		}

		private static void SayUserSettings(TrialContext x,Form form) {
			x.Say("Shown","minutes "+Get<Control>(form,"textLogOffAfterMinutes").Text+", DoseSpot "+Get<Control>(form,"textDoseSpotUserID").Text);
		}
	}
}

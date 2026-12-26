// BUGS-ACCESS: the windows that change users and user groups, driven unseen on this run's scratch database (ScratchDb) with made-up users.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class AccessUserTests {
		private static readonly DialogResult[] _arrayCancel=new[] { DialogResult.Cancel,DialogResult.No };
		private long _securityLogNum;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup));
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
		}

		///<summary>The row of the badge was held by the right and bottom edges: it moved over the lists when the window was enlarged, and up against the name at 150%.</summary>
		[TestMethod]
		public void EditUser_TheBadge_StaysUnderTheName() {
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(AccessRig.NewUser());
				foreach(string name in new[] { "labelBadgeId","textBadgeId","labelBadgeInstruction" }) {
					Assert.AreEqual(AccessRig.Get<Control>(formUserEdit,"textUserName").Anchor,AccessRig.Get<Control>(formUserEdit,name).Anchor,name);
				}
			});
		}

		private static FormUserEdit OpenUserEdit(Userod userod,bool isNew=false) {
			FormUserEdit formUserEdit=new FormUserEdit(userod);
			formUserEdit.IsNew=isNew;
			AccessRig.Call(formUserEdit,"FormUserEdit_Load");
			return formUserEdit;
		}

		private List<string> LogTexts() {
			return AccessRig.LogTexts(_securityLogNum);
		}

		#region Edit User (5, 13, 15, 16)
		[TestMethod]
		public void EditUser_SavesWhatWasChanged_AndKeepsTheRest() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userod);
				//Meanwhile, on another computer: the user changed their password and mistyped it since.
				DataCore.NonQ("UPDATE userod SET Password='"+POut.String(Authentication.GenerateLoginDetailsSHA512("Synthetic-2").ToString())
					+"',FailedAttempts=2 WHERE UserNum="+POut.Long(userod.UserNum));
				AccessRig.Get<Control>(formUserEdit,"textBadgeId").Text="4720";
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
			});
			Userod userodDb=Userods.GetUserNoCache(userod.UserNum);
			Assert.AreEqual("4720",userodDb.BadgeId);
			Assert.AreEqual(2,userodDb.FailedAttempts);
			Assert.IsTrue(Authentication.CheckPassword(userodDb,"Synthetic-2"));
		}

		[TestMethod]
		public void EditUser_ANewPassword_IsStoredAndLogged_WithoutThePassword() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userod);
				AccessRig.Call(formUserEdit,"butPassword_Click");
				AccessRig.Call(formUserEdit,"butSave_Click");
			},actionWindow:form => {
				AccessRig.Get<Control>(form,"textPassword").Text="Synthetic-2";
				AccessRig.Call(form,"butSave_Click");
			});
			Assert.IsTrue(Authentication.CheckPassword(Userods.GetUserNoCache(userod.UserNum),"Synthetic-2"));
			CollectionAssert.AreEqual(new[] { "Password changed for user '"+userod.UserName+"'" },LogTexts());
		}

		[TestMethod]
		public void EditUser_Unlock_StoresNoPasswordThatWasNotSaved() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			DataCore.NonQ("UPDATE userod SET FailedAttempts=5,DateTFail=NOW() WHERE UserNum="+POut.Long(userod.UserNum));
			List<string> listMessages=AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(Userods.GetUserNoCache(userod.UserNum));
				AccessRig.Call(formUserEdit,"butPassword_Click");
				AccessRig.Call(formUserEdit,"butUnlock_Click");
			},actionWindow:form => {
				AccessRig.Get<Control>(form,"textPassword").Text="Synthetic-2";
				AccessRig.Call(form,"butSave_Click");
			});
			Userod userodDb=Userods.GetUserNoCache(userod.UserNum);
			Assert.AreEqual(0,userodDb.FailedAttempts,string.Join("\r\n",listMessages));
			Assert.IsTrue(Authentication.CheckPassword(userodDb,"Synthetic-1"));
			CollectionAssert.AreEqual(new[] { "User '"+userod.UserName+"' unlocked" },LogTexts());
		}

		[TestMethod]
		public void EditUser_HiddenAndShown_AreLogged() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			foreach(bool isHidden in new[] { true,false }) {
				AccessRig.Run(() => {
					using FormUserEdit formUserEdit=OpenUserEdit(Userods.GetUserNoCache(userod.UserNum));
					AccessRig.Get<OpenPmsDental.UI.CheckBox>(formUserEdit,"checkIsHidden").Checked=isHidden;
					AccessRig.Call(formUserEdit,"butSave_Click");
				});
				Assert.AreEqual(isHidden,Userods.GetUserNoCache(userod.UserNum).IsHidden);
			}
			CollectionAssert.AreEqual(new[] { "User '"+userod.UserName+"' hidden","User '"+userod.UserName+"' shown" },LogTexts());
		}

		[TestMethod]
		public void EditUser_LeavesTheUsersProviderAlone() {
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("P"));
			Providers.RefreshCache();
			Userod userod=AccessRig.NewUser(actionFill:x => x.ProvNum=provNum);
			DataCore.NonQ("UPDATE provider SET NationalProvID='1234567893',IsInstructor=1 WHERE ProvNum="+POut.Long(provNum));//another computer
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userod);
				AccessRig.Call(formUserEdit,"butSave_Click");
			});
			Assert.AreEqual("1234567893",AccessRig.Value("provider","NationalProvID","ProvNum",provNum));
			Assert.AreEqual("1",AccessRig.Value("provider","IsInstructor","ProvNum",provNum));
			Assert.AreEqual(POut.Long(provNum),AccessRig.UserValue("ProvNum",userod.UserNum));
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userod);
				AccessRig.Get<OpenPmsDental.UI.ListBox>(formUserEdit,"listProv").SelectedIndex=0;//none
				AccessRig.Call(formUserEdit,"butSave_Click");
			});
			Assert.AreEqual("0",AccessRig.Value("provider","IsInstructor","ProvNum",provNum),"No longer an instructor without a user.");
			Assert.AreEqual("1234567893",AccessRig.Value("provider","NationalProvID","ProvNum",provNum));
			Assert.AreEqual("0",AccessRig.UserValue("ProvNum",userod.UserNum));
		}

		[TestMethod]
		public void EditUser_AHiddenProviderAndEmployee_StayWithTheUser() {
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("P"),isHidden:true);
			Providers.RefreshCache();
			Employee employee=new Employee { FName="Emma",LName=AccessRig.NewName("E"),IsHidden=true };
			employee.EmployeeNum=Employees.Insert(employee);
			Employees.RefreshCache();
			Userod userod=AccessRig.NewUser(actionFill:x => { x.ProvNum=provNum; x.EmployeeNum=employee.EmployeeNum; });
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userod);
				AccessRig.Call(formUserEdit,"butSave_Click");
			});
			Assert.AreEqual(POut.Long(provNum),AccessRig.UserValue("ProvNum",userod.UserNum));
			Assert.AreEqual(POut.Long(employee.EmployeeNum),AccessRig.UserValue("EmployeeNum",userod.UserNum));
		}

		private static long DoseSpotProgramNum() {
			return Programs.GetCur(ProgramName.eRx).ProgramNum;
		}

		private static void InsertDoseSpotId(long userNum,long clinicNum,string id) {
			UserOdPrefs.Insert(new UserOdPref { UserNum=userNum,Fkey=DoseSpotProgramNum(),FkeyType=UserOdFkeyType.Program,ClinicNum=clinicNum,ValueString=id });
			UserOdPrefs.RefreshCache();
		}

		///<summary>The user's DoseSpot ids as stored, "clinic:id".</summary>
		private static List<string> GetDoseSpotIds(long userNum) {
			return DataCore.GetTable("SELECT ClinicNum,ValueString FROM userodpref WHERE UserNum="+POut.Long(userNum)+" AND Fkey="+POut.Long(DoseSpotProgramNum())
				+" AND FkeyType="+POut.Int((int)UserOdFkeyType.Program)+" ORDER BY ClinicNum").Select().Select(x => x["ClinicNum"]+":"+x["ValueString"]).ToList();
		}

		[TestMethod]
		public void EditUser_WithoutADoseSpotId_StoresNone() {
			Userod userod=AccessRig.NewUser();
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userod);
				AccessRig.Call(formUserEdit,"butSave_Click");
			});
			Assert.AreEqual(0,GetDoseSpotIds(userod.UserNum).Count);
		}

		[TestMethod]
		public void EditUser_DoseSpotId_EnteredChangedAndCleared() {
			Userod userod=AccessRig.NewUser();
			string id=AccessRig.NewName("d");
			foreach(string text in new[] { id,id+"2","" }) {
				AccessRig.Run(() => {
					using FormUserEdit formUserEdit=OpenUserEdit(userod);
					AccessRig.Get<Control>(formUserEdit,"textDoseSpotUserID").Text=text;
					AccessRig.Call(formUserEdit,"butSave_Click");
				});
				CollectionAssert.AreEqual(text=="" ? new string[0] : new[] { "0:"+text },GetDoseSpotIds(userod.UserNum),text);
				UserOdPrefs.RefreshCache();
			}
		}

		///<summary>Whose settings the other computers were told of. FormOpenDental reads them again when they are those of its own user.</summary>
		private static List<long> GetUsersSignalled(long signalNumAfter) {
			return DataCore.GetTable("SELECT FKey FROM signalod WHERE SignalNum>"+POut.Long(signalNumAfter)+" AND IType="+POut.Int((int)InvalidType.UserOdPrefs)
				+" AND FKeyType='"+KeyType.UserOd+"' ORDER BY FKey").Select().Select(x => PIn.Long(x["FKey"].ToString())).ToList();
		}

		[TestMethod]
		public void EditUser_ChangedSettings_ReachTheComputersOfTheirUsers() {
			Userod userod=AccessRig.NewUser();
			Userod userodOther=AccessRig.NewUser();
			string id=AccessRig.NewName("d");
			InsertDoseSpotId(userodOther.UserNum,0,id);
			long signalNum=AccessRig.MaxNum("signalod","SignalNum");
			void Save(string textBox,string text) {
				AccessRig.Run(() => {
					using FormUserEdit formUserEdit=OpenUserEdit(userod);
					AccessRig.Get<Control>(formUserEdit,textBox).Text=text;
					AccessRig.Call(formUserEdit,"butSave_Click");
				});
			}
			Save("textLogOffAfterMinutes","25");
			CollectionAssert.AreEqual(new[] { userod.UserNum },GetUsersSignalled(signalNum),"The user's own setting.");
			signalNum=AccessRig.MaxNum("signalod","SignalNum");
			Save("textDoseSpotUserID",id);
			CollectionAssert.AreEqual(new[] { userod.UserNum,userodOther.UserNum }.OrderBy(x => x).ToList(),GetUsersSignalled(signalNum),"An ID that another user had.");
			signalNum=AccessRig.MaxNum("signalod","SignalNum");
			UserOdPrefs.RefreshCache();
			Save("textDoseSpotUserID",id);
			Assert.AreEqual(0,GetUsersSignalled(signalNum).Count,"Nothing changed.");
		}

		[TestMethod]
		public void EditUser_DefaultDoseSpotIdCleared_KeepsTheClinics() {
			long clinicNum=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			Userod userod=AccessRig.NewUser();
			string id=AccessRig.NewName("d");
			InsertDoseSpotId(userod.UserNum,0,id);
			InsertDoseSpotId(userod.UserNum,clinicNum,id+"c");
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userod);
				AccessRig.Get<Control>(formUserEdit,"textDoseSpotUserID").Text="";
				AccessRig.Call(formUserEdit,"butSave_Click");
			});
			CollectionAssert.AreEqual(new[] { clinicNum+":"+id+"c" },GetDoseSpotIds(userod.UserNum));
		}

		[TestMethod]
		public void EditUser_DoseSpotIdOfAnotherUser_IsAskedBeforeAnythingIsSaved() {
			Userod userodOther=AccessRig.NewUser();
			string id=AccessRig.NewName("d");
			InsertDoseSpotId(userodOther.UserNum,0,id);
			string userName=AccessRig.NewName("new ");
			string CountUsers() {
				return DataCore.GetScalar("SELECT COUNT(*) FROM userod WHERE UserName='"+POut.String(userName)+"'");
			}
			FormUserEdit? formUserEdit=null;
			List<string> listMessages=AccessRig.Run(() => {
				formUserEdit=OpenUserEdit(new Userod(),isNew:true);
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text=userName;
				AccessRig.Get<Control>(formUserEdit,"textDoseSpotUserID").Text=id;
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.None,formUserEdit.DialogResult);
			},_arrayCancel);
			Assert.AreEqual(1,listMessages.Count,string.Join("\r\n",listMessages));
			Assert.AreEqual("0",CountUsers());
			CollectionAssert.AreEqual(new[] { "0:"+id },GetDoseSpotIds(userodOther.UserNum));
			AccessRig.Run(() => {
				formUserEdit=OpenUserEdit(new Userod(),isNew:true);
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text=userName;
				AccessRig.Get<Control>(formUserEdit,"textDoseSpotUserID").Text=id;
				AccessRig.Call(formUserEdit,"butSave_Click");
			});
			Assert.AreEqual("1",CountUsers());
			CollectionAssert.AreEqual(new[] { "0:"+id },GetDoseSpotIds(formUserEdit!.UserodCur.UserNum));
			Assert.IsFalse(GetDoseSpotIds(userodOther.UserNum).Contains("0:"+id));
		}

		///<summary>An old database can hold the ID of a user who is not in the table any more. The window stopped with an error after the ID was taken from that user, and stored it for nobody.</summary>
		[TestMethod]
		public void EditUser_DoseSpotIdOfAUserWhoIsGone_IsMoved() {
			Userod userod=AccessRig.NewUser();
			Userod userodOther=AccessRig.NewUser();
			Userod userodGone=AccessRig.NewUser();
			string id=AccessRig.NewName("d");
			InsertDoseSpotId(userodGone.UserNum,0,id);
			InsertDoseSpotId(userodOther.UserNum,0,id);
			DataCore.NonQ("DELETE FROM userod WHERE UserNum="+POut.Long(userodGone.UserNum));
			Userods.RefreshCache();
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
			List<string> listMessages=AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(Userods.GetUserNoCache(userod.UserNum));
				AccessRig.Get<Control>(formUserEdit,"textDoseSpotUserID").Text=id;
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
			});
			string question=listMessages.Single();
			StringAssert.Contains(question,"(unknown)");
			StringAssert.Contains(question,userodOther.UserName);
			CollectionAssert.AreEqual(new[] { "0:"+id },GetDoseSpotIds(userod.UserNum));
			Assert.IsFalse(GetDoseSpotIds(userodOther.UserNum).Contains("0:"+id));
			Assert.IsFalse(GetDoseSpotIds(userodGone.UserNum).Contains("0:"+id));
			string log=LogTexts().Single();
			StringAssert.Contains(log,"DoseSpot ID "+id+" removed from user (unknown)\r\n");
			StringAssert.Contains(log,"DoseSpot ID "+id+" removed from user "+userodOther.UserName+"\r\n");
			StringAssert.EndsWith(log,"The DoseSpot ID(s) have been added to "+userod.UserName+".");
		}

		///<summary>Types an ID for a clinic in the window that Additional opens.</summary>
		internal static void TypeDoseSpotIdOfClinic(Form form,string clinicAbbr,string id) {
			OpenPmsDental.UI.GridOD gridOD=AccessRig.Get<OpenPmsDental.UI.GridOD>(form,"gridUserProperties");
			int row=gridOD.ListGridRows.FindIndex(x => x.Cells[0].Text==clinicAbbr);
			gridOD.ListGridRows[row].Cells[1].Text=id;
			AccessRig.Call(form,"gridProvProperties_CellLeave",null,new OpenPmsDental.UI.ODGridClickEventArgs(1,row,MouseButtons.Left));
			AccessRig.Call(form,"butOK_Click");
		}

		[TestMethod]
		public void EditUser_DoseSpotIds_AreStoredAndCompared_WithoutBlanksAroundThem() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			Clinic clinic=ClinicT.CreateClinic(AccessRig.NewName("Clinic "));
			Clinics.RefreshCache();
			foreach((bool isForClinic,long clinicNumOther,string start,string startOther) in new[] { (false,0L," ",""),(true,0L," ",""),(false,clinic.ClinicNum,""," "),(true,0L,""," ") }) {
				string what=isForClinic+" "+clinicNumOther+" '"+start+"' '"+startOther+"'";
				Userod userod=AccessRig.NewUser();
				Userod userodOther=AccessRig.NewUser();
				string id=AccessRig.NewName("d");
				InsertDoseSpotId(userodOther.UserNum,clinicNumOther,startOther+id+startOther);
				List<string> Save(DialogResult[] arrayAnswers) {
					return AccessRig.Run(() => {
						using FormUserEdit formUserEdit=OpenUserEdit(userod);
						if(isForClinic) {
							AccessRig.Call(formUserEdit,"butDoseSpotAdditional_Click");
						}
						else {
							AccessRig.Get<Control>(formUserEdit,"textDoseSpotUserID").Text=start+id+start;
						}
						AccessRig.Call(formUserEdit,"butSave_Click");
					},arrayAnswers,form => TypeDoseSpotIdOfClinic(form,clinic.Abbr,start+id+start));
				}
				StringAssert.Contains(Save(_arrayCancel).Single(),"Duplicate DoseSpot ID(s) found on multiple users.",what);
				Assert.AreEqual(0,GetDoseSpotIds(userod.UserNum).Count,what);
				Assert.AreEqual(1,Save(new[] { DialogResult.OK }).Count,what);
				CollectionAssert.AreEqual(new[] { (isForClinic ? clinic.ClinicNum : 0)+":"+id },GetDoseSpotIds(userod.UserNum),what);
				CollectionAssert.DoesNotContain(GetDoseSpotIds(userodOther.UserNum),clinicNumOther+":"+startOther+id+startOther,what);
				UserOdPrefs.RefreshCache();
			}
		}

		[TestMethod]
		public void ADoseSpotId_IsFound_WhateverBlanksAreStoredAroundIt() {
			Userod userod=AccessRig.NewUser();
			string id=AccessRig.NewName("d");
			InsertDoseSpotId(userod.UserNum,0," "+id+" ");
			Assert.AreEqual(userod.UserNum,DoseSpot.FindUserId(id)!.UserNum);
			Assert.IsNull(DoseSpot.FindUserId(id+"1"));
		}
		#endregion Edit User (5, 13, 15, 16)

		#region The other windows (4, 13)
		[TestMethod]
		public void CopyUser_KeepsGroupsAndClinics_AndIsLogged() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			AccessRig.Run(() => {
				using FormSecurity formSecurity=new FormSecurity();
				AccessRig.Call(formSecurity,"UserControlSecurityTabs_CopyUserClick",null,new SecurityEventArgs(userod));
			},actionWindow:form => {
				AccessRig.Get<Control>(form,"textPassword").Text="Synthetic-2";
				AccessRig.Call(form,"butSave_Click");
			});
			Userod userodCopy=Userods.GetUserByNameNoCache(userod.UserName+"(Copy)");
			Assert.IsNotNull(userodCopy);
			Assert.IsTrue(Authentication.CheckPassword(userodCopy,"Synthetic-2"));
			CollectionAssert.AreEqual(new[] { "User '"+userodCopy.UserName+"' copied from '"+userod.UserName+"'" },LogTexts());
		}

		[TestMethod]
		public void UserGroup_AddedRenamedAndDeleted_IsLogged() {
			string name=AccessRig.NewName("Group ");
			UserGroup userGroup=new UserGroup();
			AccessRig.Run(() => {
				FrmUserGroupEdit frmUserGroupEdit=new FrmUserGroupEdit(userGroup) { IsNew=true };
				frmUserGroupEdit.ShowDialog();
				Assert.IsTrue(frmUserGroupEdit.IsDialogOK);
				frmUserGroupEdit=new FrmUserGroupEdit(userGroup);
				frmUserGroupEdit.ShowDialog();
				frmUserGroupEdit=new FrmUserGroupEdit(userGroup);
				frmUserGroupEdit.ShowDialog();
			},actionWindow:NextGroupStep(name,userGroup));
			CollectionAssert.AreEqual(new[] { "User group '"+name+"' added","User group '"+name+" 2' renamed from '"+name+"'","User group '"+name+" 2' deleted" },LogTexts());
		}

		private static Action<Form> NextGroupStep(string name,UserGroup userGroup) {
			int step=0;
			return form => {
				object frmUserGroupEdit=FrmOf(form);
				step++;
				if(step==3) {
					AccessRig.Call(frmUserGroupEdit,"butDelete_Click");
					return;
				}
				object textDescription=AccessRig.Get<object>(frmUserGroupEdit,"textDescription");
				textDescription.GetType().GetProperty("Text")!.SetValue(textDescription,step==1 ? name : name+" 2");
				AccessRig.Call(frmUserGroupEdit,"butSave_Click");
			};
		}

		///<summary>The WPF window a frame shows.</summary>
		private static object FrmOf(Form form) {
			return AccessRig.Get<System.Windows.Forms.Integration.ElementHost>(form,"ElementHostUI").Child;
		}

		[TestMethod]
		public void SetAllAndSetNone_AreLogged() {
			long userGroupNum=AccessRig.NewGroup();
			string description=UserGroups.GetGroup(userGroupNum).Description;
			AccessRig.Run(() => {
				using UserControlSecurityTree userControlSecurityTree=new UserControlSecurityTree();
				userControlSecurityTree.FillTreePermissionsInitial();
				userControlSecurityTree.FillForUserGroup(userGroupNum);
				userControlSecurityTree.SetAll();
				userControlSecurityTree.SetNone();
			});
			CollectionAssert.AreEqual(new[] { "All permissions granted to '"+description+"'","All permissions revoked from '"+description+"'" },LogTexts());
		}

		[TestMethod]
		public void Student_EmptyPasswordBox_KeepsThePassword() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"));
			long schoolClassNum=SchoolClasses.Insert(new SchoolClass { GradYear=2030,Descript="Synthetic" });
			SchoolClasses.RefreshCache();
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("S"),"Sam","Student");
			DataCore.NonQ("UPDATE provider SET SchoolClassNum="+POut.Long(schoolClassNum)+" WHERE ProvNum="+POut.Long(provNum));
			Providers.RefreshCache();
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.ProvNum=provNum);
			foreach(string typed in new[] { "","Synthetic-2" }) {
				AccessRig.Run(() => {
					using FormProvStudentEdit formProvStudentEdit=new FormProvStudentEdit { ProviderStudent=Providers.GetProv(provNum) };
					AccessRig.Call(formProvStudentEdit,"FormProvStudentEdit_Load");
					AccessRig.Get<Control>(formProvStudentEdit,"textPassword").Text=typed;
					AccessRig.Call(formProvStudentEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formProvStudentEdit.DialogResult);
				});
				Userod userodDb=Userods.GetUserNoCache(userod.UserNum);
				Assert.IsTrue(Authentication.CheckPassword(userodDb,typed=="" ? "Synthetic-1" : typed),"Typed: "+(typed!=""));
				Assert.IsFalse(Authentication.CheckPassword(userodDb,""));
			}
			CollectionAssert.AreEqual(new[] { "Password changed for user '"+userod.UserName+"'" },LogTexts());
		}

		[TestMethod]
		public void Instructor_EmptyPasswordBox_KeepsThePassword() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"));
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("I"),"Ira","Instructor");
			DataCore.NonQ("UPDATE provider SET IsInstructor=1 WHERE ProvNum="+POut.Long(provNum));
			Providers.RefreshCache();
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.ProvNum=provNum);
			foreach(string typed in new[] { "","Synthetic-2" }) {
				List<string> listMessages=AccessRig.Run(() => {
					using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=Providers.GetProv(provNum) };
					AccessRig.Call(formProvEdit,"FormProvEdit_Load");
					AccessRig.Get<Control>(formProvEdit,"textPassword").Text=typed;
					AccessRig.Call(formProvEdit,"butSave_Click");
				});
				Userod userodDb=Userods.GetUserNoCache(userod.UserNum);
				Assert.IsTrue(Authentication.CheckPassword(userodDb,typed=="" ? "Synthetic-1" : typed),string.Join("\r\n",listMessages));
				Assert.IsFalse(Authentication.CheckPassword(userodDb,""));
			}
			CollectionAssert.AreEqual(new[] { "Password changed for user '"+userod.UserName+"'" },LogTexts());
		}

		///<summary>Global Security offers no group with Security Admin as the default user group, and the default one does not get it afterwards.</summary>
		[TestMethod]
		public void DefaultUserGroup_DoesNotGetSecurityAdmin() {
			long userGroupNum=AccessRig.NewGroup();
			using PrefsFor prefsFor=new PrefsFor((PrefName.DefaultUserGroup,POut.Long(userGroupNum)));
			List<string> listMessages=SecurityRoutedWindowTests.RunTree(userGroupNum,x => {
				SecurityRoutedWindowTests.Click(x,EnumPermType.SecurityAdmin);
				SecurityRoutedWindowTests.Click(x,EnumPermType.ChooseDatabase);//any other one
			});
			CollectionAssert.AreEqual(new[] { GroupPermissions.DEFAULT_GROUP_ADMIN_MESSAGE },listMessages);
			CollectionAssert.AreEqual(new[] { EnumPermType.ChooseDatabase },GroupPermissions.GetPermsNoCache(userGroupNum).Select(x => x.PermType).ToList());
		}

		///<summary>A practice that has it from before: nothing is taken away, but only a user with Security Admin adds a user.</summary>
		[TestMethod]
		public void AddUser_WhileTheDefaultUserGroupHasSecurityAdmin_IsForSecurityAdminOnly() {
			long userGroupNum=AccessRig.NewGroup(EnumPermType.SecurityAdmin);
			using PrefsFor prefsFor=new PrefsFor((PrefName.DefaultUserGroup,POut.Long(userGroupNum)));
			string name=AccessRig.NewName("new ");
			List<string> Add() {
				return AccessRig.Run(() => {
					using FormUserEdit formUserEdit=new FormUserEdit(new Userod(),isFromAddUser:true) { IsNew=true };
					AccessRig.Call(formUserEdit,"FormUserEdit_Load");
					AccessRig.Get<Control>(formUserEdit,"textUserName").Text=name;
					AccessRig.Call(formUserEdit,"butSave_Click");
				});
			}
			Userod userodAdmin=Security.CurUser;
			Security.CurUser=AccessRig.NewUser("Synthetic-1",null,AccessRig.NewGroup(EnumPermType.AddNewUser));
			StringAssert.StartsWith(Add().Single(),"The default user group for new users has Security Admin,");
			Assert.IsNull(Userods.GetUserByNameNoCache(name));
			Security.CurUser=userodAdmin;
			Assert.AreEqual(0,Add().Count);
			Assert.IsNotNull(Userods.GetUserByNameNoCache(name));
			Assert.IsTrue(GroupPermissions.HasPermission(userGroupNum,EnumPermType.SecurityAdmin,0));
		}

		///<summary>Dental School Setup, "Update all existing students to this user group?": they get the group in place of theirs. Before, nobody was moved.</summary>
		[TestMethod]
		public void DentalSchool_TheStudentsThereAre_GetTheUserGroup() {
			long schoolClassNum=SchoolClasses.Insert(new SchoolClass { GradYear=2031,Descript="Synthetic" });
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("S"),"Sue","Student");
			DataCore.NonQ("UPDATE provider SET SchoolClassNum=0,IsInstructor=0 WHERE ProvNum!="+POut.Long(provNum)+" AND ProvNum IN(SELECT ProvNum FROM userod)");//other tests' students
			DataCore.NonQ("UPDATE provider SET SchoolClassNum="+POut.Long(schoolClassNum)+" WHERE ProvNum="+POut.Long(provNum));
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.ProvNum=provNum);
			UserGroup userGroup=UserGroups.GetGroup(AccessRig.NewGroup(EnumPermType.ChartModule));
			string groupOld=userod.GetGroups().Single().Description;
			Userods.UpdateUserGroupsForDentalSchools(userGroup,isInstructor:false);
			Assert.AreEqual(POut.Long(userGroup.UserGroupNum),DataCore.GetScalar("SELECT GROUP_CONCAT(UserGroupNum) FROM usergroupattach WHERE UserNum="+POut.Long(userod.UserNum)));
			CollectionAssert.AreEqual(new[] { "User "+userod.UserName+" removed from User group(s): "+groupOld+" by: "+Security.CurUser.UserName,
				"User "+userod.UserName+" added to User group(s): "+userGroup.Description+" by: "+Security.CurUser.UserName },LogTexts());
			Userods.UpdateUserGroupsForDentalSchools(userGroup,isInstructor:false);
			Assert.AreEqual(2,LogTexts().Count,"Nothing changes for somebody who has it.");
		}

		///<summary>One of them cannot be moved: those moved before are moved, and this computer and the others hear of it.</summary>
		[TestMethod]
		public void DentalSchool_StoppedHalfWay_TheOnesMovedAreRefreshed() {
			long schoolClassNum=SchoolClasses.Insert(new SchoolClass { GradYear=2032,Descript="Synthetic" });
			DataCore.NonQ("UPDATE provider SET SchoolClassNum=0,IsInstructor=0 WHERE ProvNum IN(SELECT ProvNum FROM userod)");//other tests' students
			List<Userod> listUserods=new List<Userod>();
			foreach(string name in new[] { "A","B" }) {
				long provNum=ProviderT.CreateProvider(AccessRig.NewName(name),"Sue"+name,"Student");
				DataCore.NonQ("UPDATE provider SET SchoolClassNum="+POut.Long(schoolClassNum)+" WHERE ProvNum="+POut.Long(provNum));
				listUserods.Add(AccessRig.NewUser("Synthetic-1",x => { x.ProvNum=provNum; x.UserName=AccessRig.NewName(name+" "); }));
			}
			UserGroup userGroup=UserGroups.GetGroup(AccessRig.NewGroup(EnumPermType.ChartModule));
			UserGroupAttaches.RefreshCache();
			int countSignals;
			DataCore.NonQ("CREATE TRIGGER synthetic_stop BEFORE INSERT ON usergroupattach FOR EACH ROW BEGIN IF NEW.UserNum="+POut.Long(listUserods[1].UserNum)
				+" THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Stopped here.'; END IF; END");
			List<string> listMessages=new List<string>();
			try {
				countSignals=AccessRig.CountPrefSignals(() => listMessages=AccessRig.Run(() => {
					using FormDentalSchoolSetup formDentalSchoolSetup=new FormDentalSchoolSetup();
					AccessRig.Call(formDentalSchoolSetup,"SaveUserGroup",userGroup,false);
				}),InvalidType.Security);
			}
			finally {
				DataCore.NonQ("DROP TRIGGER synthetic_stop");
			}
			StringAssert.Contains(listMessages.Last(),"Stopped here.");
			Assert.IsTrue(listUserods[0].IsInUserGroup(userGroup.UserGroupNum),"This computer has it.");
			Assert.IsFalse(listUserods[1].IsInUserGroup(userGroup.UserGroupNum));
			Assert.AreEqual(1,countSignals,"The other computers hear of it.");
		}

		[TestMethod]
		public void DentalSchool_TheOnlyAdministrator_IsNotMoved() {
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("I"),"Ida","Instructor");
			DataCore.NonQ("UPDATE provider SET IsInstructor=1 WHERE ProvNum="+POut.Long(provNum));
			DataCore.NonQ("UPDATE userod SET ProvNum="+POut.Long(provNum)+" WHERE UserNum="+POut.Long(Security.CurUser.UserNum));
			List<long> listUserNumsShown=DataCore.GetTable("SELECT UserNum FROM userod WHERE IsHidden=0 AND UserNum!="+POut.Long(Security.CurUser.UserNum)).Select()
				.Select(x => PIn.Long(x[0].ToString()!)).ToList();
			UserGroup userGroup=UserGroups.GetGroup(AccessRig.NewGroup(EnumPermType.ChartModule));
			string command="UPDATE userod SET IsHidden={0} WHERE UserNum IN("+string.Join(",",listUserNumsShown.Append(0))+")";
			DataCore.NonQ(string.Format(command,1));
			try {
				ApplicationException exception=Assert.ThrowsExactly<ApplicationException>(() => Userods.UpdateUserGroupsForDentalSchools(userGroup,isInstructor:true));
				StringAssert.StartsWith(exception.Message,"Cannot move instructors to the new user group because it would leave no users with the SecurityAdmin permission.");
			}
			finally {
				DataCore.NonQ(string.Format(command,0));
			}
			UserGroupAttaches.RefreshCache();
			Assert.IsTrue(Security.IsAuthorized(EnumPermType.SecurityAdmin,true));
			Assert.AreEqual(0,LogTexts().Count);
		}

		///<summary>The list of clinics does not show a hidden one, so a save says nothing about it. Before, any save took the subscriptions there.</summary>
		[TestMethod]
		public void EditUser_AlertsOfAHiddenClinic_StayWithTheUser() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long clinicNumShown=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			Clinic clinicHidden=ClinicT.CreateClinic(AccessRig.NewName("Clinic "));
			DataCore.NonQ("UPDATE clinic SET IsHidden=1 WHERE ClinicNum="+POut.Long(clinicHidden.ClinicNum));
			Clinics.RefreshCache();
			Userod userod=AccessRig.NewUser();
			long alertCategoryNum=AlertCategories.GetDeepCopy()[0].AlertCategoryNum;
			AlertSubs.Insert(new AlertSub(userod.UserNum,clinicNumShown,alertCategoryNum));
			AlertSubs.Insert(new AlertSub(userod.UserNum,clinicHidden.ClinicNum,alertCategoryNum));
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=OpenUserEdit(userod);
				AccessRig.Get<Control>(formUserEdit,"textBadgeId").Text="4721";
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
			});
			CollectionAssert.AreEquivalent(new[] { clinicNumShown,clinicHidden.ClinicNum },AlertSubs.GetAllForUser(userod.UserNum).Select(x => x.ClinicNum).ToList());
		}
		#endregion The other windows (4, 13)
	}
}

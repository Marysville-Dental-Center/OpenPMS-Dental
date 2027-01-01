// SIGNIN-1 (docs/specs/windows-accounts-window.md): Security > Windows Accounts on this run's scratch database, with a directory made here: what each click saves, what it asks, the Audit Trail's
// lines, and the same through the OpenPMS API. Made-up users only; no real directory is asked.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class WindowsAccountsWindowTests {
		private const string GUID="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		private long _securityLogNum;
		private Userod _userodAdmin=null!;
		private PrefsFor _prefsFor=null!;
		private readonly DirectoryOfTest _directory=new DirectoryOfTest();

		private sealed class DirectoryOfTest:IDomainDirectory {
			public List<DirectoryAccount> ListAccounts=new List<DirectoryAccount>();
			public bool IsAway;
			public readonly List<string> ListStatesAsked=new List<string>();

			public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) => throw new InvalidOperationException("The window never tries a password.");
			public string GetDomainObjectGuid(string ldapPath) => GUID;
			public string GetDistinguishedName(string ldapPath) => "DC=example,DC=local";
			public string GetDefaultNamingContext() => "DC=example,DC=local";

			public DirectoryAccountState GetAccountState(string ldapPath,string accountName) {
				ListStatesAsked.Add(accountName);
				return DirectoryAccountState.LockedOut;
			}

			public List<DirectoryAccount> GetAccounts(string ldapPath) {
				return IsAway ? throw new InvalidOperationException("The server is not operational.") : ListAccounts;
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_prefsFor=new PrefsFor((PrefName.DomainLoginEnabled,"1"),(PrefName.DomainLoginPath,"LDAP://DC=example,DC=local"),(PrefName.DomainObjectGuid,GUID));
			DataCore.NonQ("UPDATE userod SET DomainUser=''");
			_userodAdmin=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			Security.CurUser=_userodAdmin.Copy();
			DomainLogin.Directory=_directory;
			DataValid.EventInvalid+=RefreshAsTheMainWindow;
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
		}

		///<summary>The main window reads this computer's lists again before the window that saved goes on.</summary>
		private static void RefreshAsTheMainWindow(object? sender,ValidEventArgs e) {
			if(e.ITypes.Contains(InvalidType.Security)) {
				Userods.RefreshCache();
			}
		}

		[TestCleanup]
		public void TestCleanup() {
			DataValid.EventInvalid-=RefreshAsTheMainWindow;
			DomainLogin.Directory=null;
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			_prefsFor.Dispose();
			ApiRouting.FuncIsRoutedOverride=x => false;
			SecurityCalls.FuncAnswerOverride=null;
			Security.IsUserLoggedIn=false;
		}

		private static void Wait(FormWindowsAccounts formWindowsAccounts) {
			ScreenLoader<WindowsAccountFacts> screenLoader=AccessRig.Get<ScreenLoader<WindowsAccountFacts>>(formWindowsAccounts,"_screenLoader");
			for(int i=0;i<1000 && screenLoader.IsLoading;i++) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
			Assert.IsTrue(screenLoader.IsShown,"The list did not come.");
		}

		///<summary>Opens the window, waits for the domain's answer, and does something with it.</summary>
		private static List<string> RunWindow(Action<FormWindowsAccounts,GridOD> action,DialogResult[]? arrayAnswers=null) {
			return AccessRig.Run(() => {
				using WindowsFormsSynchronizationContext windowsFormsSynchronizationContext=new WindowsFormsSynchronizationContext();
				SynchronizationContext.SetSynchronizationContext(windowsFormsSynchronizationContext);
				using FormWindowsAccounts formWindowsAccounts=new FormWindowsAccounts();
				formWindowsAccounts.CreateControl();
				AccessRig.Call(formWindowsAccounts,"FormWindowsAccounts_Load");
				Wait(formWindowsAccounts);
				action(formWindowsAccounts,AccessRig.Get<GridOD>(formWindowsAccounts,"gridMain"));
				Wait(formWindowsAccounts);
			},arrayAnswers);
		}

		private static WindowsAccountRow Row(GridOD gridOD,Userod userod) {
			return gridOD.ListGridRows.Select(x => (WindowsAccountRow)x.Tag).Single(x => x.Userod.UserNum==userod.UserNum);
		}

		private static void Select(FormWindowsAccounts formWindowsAccounts,GridOD gridOD,params Userod[] arrayUserods) {
			gridOD.SetAll(false);
			for(int i=0;i<gridOD.ListGridRows.Count;i++) {
				if(arrayUserods.Any(x => x.UserNum==((WindowsAccountRow)gridOD.ListGridRows[i].Tag).Userod.UserNum)) {
					gridOD.SetSelected(i,true);
				}
			}
			AccessRig.Call(formWindowsAccounts,"EnableButtons");
		}

		[TestMethod]
		public void LinkToSameName_LinksOnlyTheSelectedUsersThatHaveAProposal_AfterAQuestion() {
			Userod userod1=AccessRig.NewUser();
			Userod userod2=AccessRig.NewUser();
			Userod userodOther=AccessRig.NewUser();
			Userod userodNotSelected=AccessRig.NewUser();
			foreach(Userod userod in new[] { userod1,userod2,userodNotSelected }) {
				_directory.ListAccounts.Add(new DirectoryAccount(userod.UserName,"",DirectoryAccountState.Active));
			}
			List<string> listMessages=RunWindow((form,grid) => {
				Select(form,grid,userod1,userod2,userodOther);
				AccessRig.Call(form,"butLinkSame_Click");
			},new[] { DialogResult.No });
			StringAssert.Contains(listMessages.Single(),userod1.UserName+": "+userod1.UserName);
			Assert.IsFalse(listMessages.Single().Contains(userodOther.UserName));
			Assert.AreEqual("",AccessRig.UserValue("DomainUser",userod1.UserNum),"No.");
			RunWindow((form,grid) => {
				Select(form,grid,userod1,userod2,userodOther);
				AccessRig.Call(form,"butLinkSame_Click");
				Wait(form);
				Assert.AreEqual(userod1.UserName,Row(grid,userod1).AccountName,"Shown at once.");
			});
			Assert.AreEqual(GUID+"\\"+userod1.UserName,AccessRig.UserValue("DomainUser",userod1.UserNum));
			Assert.AreEqual(GUID+"\\"+userod2.UserName,AccessRig.UserValue("DomainUser",userod2.UserNum));
			Assert.AreEqual("",AccessRig.UserValue("DomainUser",userodOther.UserNum));
			Assert.AreEqual("",AccessRig.UserValue("DomainUser",userodNotSelected.UserNum));
			CollectionAssert.AreEquivalent(new[] { userod1,userod2 }.Select(x => "UserNum "+x.UserNum+": Windows account linked").ToList(),AccessRig.LogTexts(_securityLogNum));
		}

		[TestMethod]
		public void RemoveLink_AsksAndSaysWhenNobodyCanSignInThen() {
			Userod userod=AccessRig.NewUser("",x => x.DomainUser=GUID+"\\jsmith");
			List<string> listMessages=RunWindow((form,grid) => {
				Assert.IsTrue(Row(grid,userod).IsMarked,"The domain has no such account.");
				Select(form,grid,userod);
				AccessRig.Call(form,"butRemove_Click");
			});
			StringAssert.Contains(listMessages.Single(),"This user has no password either.");
			Assert.AreEqual("",AccessRig.UserValue("DomainUser",userod.UserNum));
			Assert.AreEqual("UserNum "+userod.UserNum+": Windows account link removed",AccessRig.LogTexts(_securityLogNum).Single());
		}

		///<summary>A password that is still stored signs nobody in then, so it is no reason to say nothing.</summary>
		[TestMethod]
		public void RemoveLink_WithWindowsAccountsOnly_SaysItAlsoOfAUserWithAPassword() {
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			Userod userod=AccessRig.NewUser(actionFill:x => x.DomainUser=GUID+"\\jsmith");
			string message=RunWindow((form,grid) => {
				Select(form,grid,userod);
				AccessRig.Call(form,"butRemove_Click");
			}).Single();
			StringAssert.Contains(message,"Nobody can sign in as them then.");
			Assert.IsFalse(message.Contains("password"),message);
			Assert.AreEqual("",AccessRig.UserValue("DomainUser",userod.UserNum));
		}

		///<summary>The only administrator who gets in could take that away from themselves, and nobody could let people in any more: here, and in Edit User by None or Hidden.</summary>
		[TestMethod]
		public void WithWindowsAccountsOnly_TheLastAdministrator_IsAskedFirst() {
			const string QUESTION="This is the only administrator who can sign in with a Windows account.";
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.DomainUser=GUID+"\\jsmith",AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			AccessRig.NewUser(actionFill:x => x.DomainUser=GUID+"\\pexample");//linked, but no administrator
			_directory.ListAccounts.Add(new DirectoryAccount("jsmith","",DirectoryAccountState.Active));
			string RemoveLink(DialogResult dialogResult) => RunWindow((form,grid) => {
				Select(form,grid,userod);
				AccessRig.Call(form,"butRemove_Click");
			},new[] { dialogResult }).Single();
			string EditUser(Action<FormUserEdit> action,DialogResult dialogResult,DialogResult dialogResultExpected) => string.Join("|",AccessRig.Run(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(Userods.GetUserNoCache(userod.UserNum));
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				action(formUserEdit);
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(dialogResultExpected,formUserEdit.DialogResult);
			},new[] { dialogResult }));
			StringAssert.Contains(RemoveLink(DialogResult.No),QUESTION);
			StringAssert.Contains(EditUser(x => x.UserodCur.DomainUser="",DialogResult.No,DialogResult.None),QUESTION);
			StringAssert.Contains(EditUser(x => AccessRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkIsHidden").Checked=true,DialogResult.No,DialogResult.None),QUESTION);
			Assert.AreEqual(GUID+"\\jsmith 0",AccessRig.UserValue("DomainUser",userod.UserNum)+" "+AccessRig.UserValue("IsHidden",userod.UserNum));
			long userGroupNumOther=AccessRig.NewGroup();
			StringAssert.Contains(EditUser(x => {
				OpenPmsDental.UI.ListBox listUserGroup=AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listUserGroup");
				listUserGroup.SetAll(false);
				listUserGroup.SetSelected(Enumerable.Range(0,listUserGroup.Items.Count).Single(y => ((UserGroup)listUserGroup.Items.GetObjectAt(y)).UserGroupNum==userGroupNumOther));
			},DialogResult.No,DialogResult.None),QUESTION);
			Assert.AreEqual("",EditUser(x => { },DialogResult.No,DialogResult.OK),"Nothing is taken away.");
			Userod userodSecond=AccessRig.NewUser("Synthetic-1",x => x.DomainUser=GUID+"\\asample",AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			_directory.ListAccounts.Add(new DirectoryAccount("asample","",DirectoryAccountState.Active));
			Assert.IsFalse(RemoveLink(DialogResult.No).Contains(QUESTION),"There is another one.");
			string textSaved=EditUser(x => x.UserodCur.DomainUser="",DialogResult.Yes,DialogResult.OK);
			StringAssert.StartsWith(textSaved,"This user is saved, but has no Windows account yet and cannot sign in","Told, and not asked.");
			Assert.IsFalse(textSaved.Contains(QUESTION),"There is another one.");
			Assert.AreEqual("",AccessRig.UserValue("DomainUser",userod.UserNum));
			userod=userodSecond;
			Userods.RefreshCache();
			StringAssert.Contains(RemoveLink(DialogResult.Yes),QUESTION);
			Assert.AreEqual("",AccessRig.UserValue("DomainUser",userod.UserNum),"Yes.");
		}

		///<summary>The same when the user group of the only administrators who get in loses Security Admin.</summary>
		[TestMethod]
		public void WithWindowsAccountsOnly_TheGroupOfTheLastAdministrators_IsAskedFirst() {
			const string QUESTION="Only administrators of this user group can sign in with a Windows account.";
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			long userGroupNum=AccessRig.NewGroup(EnumPermType.SecurityAdmin);
			AccessRig.NewUser("Synthetic-1",x => x.DomainUser=GUID+"\\jsmith",userGroupNum);
			AccessRig.NewUser("Synthetic-1",x => x.DomainUser=GUID+"\\asample",userGroupNum);
			string Untick(DialogResult dialogResult) => string.Join("|",AccessRig.Run(() => {
				using Form form=new Form { Size=new System.Drawing.Size(600,900) };
				UserControlSecurityTree userControlSecurityTree=new UserControlSecurityTree { Dock=DockStyle.Fill };
				form.Controls.Add(userControlSecurityTree);
				form.CreateControl();
				_=AccessRig.Get<TreeView>(userControlSecurityTree,"treePermissions").Handle;
				userControlSecurityTree.FillTreePermissionsInitial();
				userControlSecurityTree.FillForUserGroup(userGroupNum);
				SecurityRoutedWindowTests.Click(userControlSecurityTree,EnumPermType.SecurityAdmin);
			},new[] { DialogResult.OK,dialogResult }));
			StringAssert.Contains(Untick(DialogResult.No),QUESTION);
			Assert.IsTrue(GroupPermissions.HasPermission(userGroupNum,EnumPermType.SecurityAdmin,0));
			AccessRig.NewUser("Synthetic-1",x => x.DomainUser=GUID+"\\pexample",AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			Assert.IsFalse(Untick(DialogResult.Yes).Contains(QUESTION),"An administrator of another group gets in too.");
			GroupPermissions.RefreshCache();
			Assert.IsFalse(GroupPermissions.HasPermission(userGroupNum,EnumPermType.SecurityAdmin,0));
		}

		///<summary>Another computer linked the user while the window was open: that link stays, and the window shows it.</summary>
		[TestMethod]
		public void AChangeOnAnotherComputer_Stays() {
			Userod userod=AccessRig.NewUser(actionFill:x => x.DomainUser=GUID+"\\jsmith");
			List<string> listMessages=new List<string>();
			SecurityAreaL.ActionShowOverride=listMessages.Add;
			try {
				RunWindow((form,grid) => {
					Select(form,grid,userod);
					DataCore.NonQ("UPDATE userod SET DomainUser='"+GUID+"\\\\pexample' WHERE UserNum="+POut.Long(userod.UserNum));
					AccessRig.Call(form,"butRemove_Click");
				});
			}
			finally {
				SecurityAreaL.ActionShowOverride=null;
			}
			StringAssert.Contains(listMessages.Single(),"Somebody else has changed the Windows account of this user in the meantime:");
			Assert.AreEqual(GUID+"\\pexample",AccessRig.UserValue("DomainUser",userod.UserNum));
			Assert.AreEqual(0,AccessRig.LogTexts(_securityLogNum).Count);
		}

		[TestMethod]
		public void WhatTheDomainSays_AndWhenAnAccountWasLastUsed() {
			Userod userod=AccessRig.NewUser(actionFill:x => x.DomainUser=GUID+"\\jsmith");
			Userod userodPassword=AccessRig.NewUser(actionFill:x => x.DomainUser=GUID+"\\pexample");
			_directory.ListAccounts.Add(new DirectoryAccount("jsmith","",DirectoryAccountState.Active));
			_directory.ListAccounts.Add(new DirectoryAccount("pexample","",DirectoryAccountState.NoAnswer));
			_directory.ListAccounts.Add(new DirectoryAccount("nobody","",DirectoryAccountState.NoAnswer));
			Security.CurUser=userod;
			AccessLog.WindowsSignIn();
			SecurityLogs.MakeLogEntry(EnumPermType.UserLogOnOff,0,"User: x has logged on automatically via ActiveDirectory. Not this line");
			Security.CurUser=userodPassword;
			SecurityLogs.MakeLogEntry(EnumPermType.UserLogOnOff,0,"User: "+userodPassword.UserName+" has logged on.");
			DataCore.NonQ("UPDATE securitylog SET LogDateTime='2026-12-24 08:01:00' WHERE UserNum="+POut.Long(userod.UserNum)+" AND LogText LIKE '%ActiveDirectory.'");
			Security.CurUser=_userodAdmin.Copy();
			RunWindow((form,grid) => {
				Assert.AreEqual(new DateTime(2026,12,24,8,1,0),Row(grid,userod).DateTimeLastUsed);
				Assert.AreEqual(DateTime.MinValue,Row(grid,userodPassword).DateTimeLastUsed);
				Assert.AreEqual(DirectoryAccountState.LockedOut,Row(grid,userodPassword).State,"Asked for by itself.");
			});
			Assert.AreEqual("pexample",_directory.ListStatesAsked.Single(),"Only a linked one.");
			_directory.IsAway=true;
			RunWindow((form,grid) => {
				Assert.AreEqual(DirectoryAccountState.NoAnswer,Row(grid,userod).State);
				StringAssert.Contains(AccessRig.Get<Control>(form,"labelSummary").Text,"The server is not operational.");
			});
		}

		///<summary>MA-ROUTE-SECURITY: one request with the link alone, no row written by the program and no line beside the API's.</summary>
		[TestMethod]
		public void Routed_TheLinkAloneIsSent() {
			Userod userod=AccessRig.NewUser(actionFill:x => x.DomainUser=GUID+"\\jsmith");
			List<JsonObject> listBodies=new List<JsonObject>();
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Security;
			SecurityCalls.FuncAnswerOverride=apiCall => {
				if(apiCall.Operation.OperationId=="getUserodWhole") {
					return new UserodWhole { Userod=new ApiUserod { UserNum=userod.UserNum,UserName=userod.UserName,DomainUser=userod.DomainUser } };
				}
				if(apiCall.Operation.OperationId!="saveUserod") {
					return null;
				}
				listBodies.Add(((JsonObject)apiCall.Body!).DeepClone().AsObject());
				return new UserodSaved { UserNum=userod.UserNum };
			};
			RunWindow((form,grid) => {
				Select(form,grid,userod);
				AccessRig.Call(form,"butRemove_Click");
			});
			JsonObject jsonObject=listBodies.Single();
			Assert.AreEqual("DomainUser,UserNum",string.Join(",",jsonObject.Select(x => x.Key).OrderBy(x => x,StringComparer.Ordinal)));
			Assert.AreEqual("",jsonObject["DomainUser"]!.GetValue<string>());
			Assert.AreEqual(GUID+"\\jsmith",AccessRig.UserValue("DomainUser",userod.UserNum),"The API writes it.");
			Assert.AreEqual(0,AccessRig.LogTexts(_securityLogNum).Count);
		}

		///<summary>The same rule as the OpenPMS API's, which writes the line once it saves users.</summary>
		[TestMethod]
		public void TheLineInTheAuditTrail_IsWrittenOnlyWhenALinkChanges() {
			string Written(string domainUser,string domainUserOld) {
				long securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
				AccessLog.WindowsAccountChanged(12,domainUser,domainUserOld);
				return string.Join("|",AccessRig.LogTexts(securityLogNum));
			}
			Assert.AreEqual("UserNum 12: Windows account linked",Written(GUID+"\\jsmith",""));
			Assert.AreEqual("UserNum 12: Windows account linked",Written(GUID+"\\jsmith",GUID+"\\"));
			Assert.AreEqual("UserNum 12: Windows account linked",Written(GUID+"\\pexample",GUID+"\\jsmith"),"From one account to another.");
			Assert.AreEqual("UserNum 12: Windows account link removed",Written("",GUID+"\\jsmith"));
			Assert.AreEqual("UserNum 12: Windows account link removed",Written(GUID+"\\",GUID+"\\jsmith"));
			Assert.AreEqual("",Written(GUID+"\\jsmith",GUID+"\\jsmith"));
			Assert.AreEqual("",Written("",GUID+"\\"),"The domain's identifier without a name is no account.");
			Assert.AreEqual("",Written(GUID+"\\",""));
		}

		///<summary>Edit User and Add User write the line too.</summary>
		[TestMethod]
		public void EditUser_AndANewUserMadeWithALink_LeaveTheLine() {
			Userod userod=new Userod();
			string userName=AccessRig.NewName("new");
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(userod) { IsNew=true };
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text=userName;
				formUserEdit.UserodCur.DomainUser=GUID+"\\jsmith";
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
			});
			userod=Userods.GetUserByNameNoCache(userName);
			CollectionAssert.Contains(AccessRig.LogTexts(_securityLogNum),"UserNum "+userod.UserNum+": Windows account linked");
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
			Userods.RefreshCache();
			UserGroupAttaches.RefreshCache();
			AccessRig.Run(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(userod);
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				formUserEdit.UserodCur.DomainUser="";
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
			});
			Assert.AreEqual("UserNum "+userod.UserNum+": Windows account link removed",AccessRig.LogTexts(_securityLogNum).Single());
		}

		[TestMethod]
		public void WithoutDomainLogin_TheMenuSaysWhereItIsTurnedOn() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.DomainLoginEnabled,"0"));
			List<string> listMessages=AccessRig.Run(() => {
				using Form form=new Form();
				FormWindowsAccounts.ShowFor(form);
			});
			StringAssert.Contains(listMessages.Single(),"Turn on domain login in Global Security Settings first");
		}
	}
}

// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.4, 4.5 and 7.1): users once they are routed, against the fake API: Edit User's save, copies, badges, inboxes and the users of
// providers. The bodies are read by the generated request types, so a member the specification does not have fails. Made-up users only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SecurityArea;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SecurityUsersTests {
		private const string WHOLE="{'Userod':{'UserNum':20,'UserName':'Sam','EmployeeNum':null,'ClinicNum':1,'ProvNum':null,'IsHidden':false,'DomainUser':'','IsPasswordResetRequired':false},"
			+"'UserGroupNums':[4],'ClinicIsRestricted':true,'ClinicNums':[1,2,3],'LogOffAfterMinutes':null,'ErxUserIds':[{'ClinicNum':null,'ValueString':'E1'}],"
			+"'AlertCategoryNums':[],'AlertClinicNums':[],'HasPassword':true,'HasBadge':false}";
		private SecurityKit _kit=null!;
		private Userod _userod=null!;
		private Userod _userodOld=null!;
		private UserEditRows _rows=null!;
		private UserEditRows _rowsOld=null!;
		private readonly List<string> _listConfirmed=new List<string>();
		private readonly List<string> _listAsked=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new SecurityKit();
			SecurityKit.SetPref(PrefName.EasyNoClinics,"0");//clinics are on
			_kit.StoreUser(WHOLE);
			_kit.ServeSave();
			_userodOld=new Userod { UserNum=20,UserName="Sam",ClinicNum=1,ClinicIsRestricted=true };
			_userod=_userodOld.Copy();
			_rows=MakeRows();
			_rowsOld=MakeRows();
		}

		[TestCleanup]
		public void TestCleanup() {
			SecurityKit.SetPref(PrefName.EasyNoClinics,"1");
			_kit.Dispose();
		}

		private static UserEditRows MakeRows() {
			return new UserEditRows { UserGroupNums=new List<long> { 4 },ClinicNums=new List<long> { 1,2 },IsRestricted=true,DictErxIds=new Dictionary<long,string> { [0]="E1" } };
		}

		private UserodSaved? Save(PasswordContainer? passwordContainer=null,bool isYes=true) {
			return UserEdit.Save(this,_userod,_userodOld,_rows,_rowsOld,passwordContainer,x => x!=3,_listConfirmed,ex => {
				_listAsked.Add(ex.ConfirmReason+": "+string.Join(", ",ex.Clients));
				return isYes;
			});
		}

		#region The area
		[TestMethod]
		public void TheArea_IsOff_WithItsFeatureAndOperations() {
			CollectionAssert.DoesNotContain(ApiRouting.AreasInThisBuild.ToList(),ApiArea.Security,"Switched on last of all, with the release that routes it.");
			Assert.AreEqual(("/userods","SecurityArea"),ApiRouting.GetFeature(ApiArea.Security));
			List<string> listOperationIds=ApiRouting.GetOperationIds(ApiArea.Security).ToList();
			CollectionAssert.AllItemsAreUnique(listOperationIds);
			CollectionAssert.AreEquivalent(new[] { "getUserodWhole","saveUserod","copyUserod","unlockUserod","setUserodBadgeId","setUserodInboxes","createProviderUsers","setUserodPasswordHash",
				"getUserGroup","createUserGroup","updateUserGroup","deleteUserGroup","setDentalSchoolUserGroup","listGroupPermissions","setUserGroupPermissions","setItemPermissions",
				"setUserOdPrefs","getProviderWhole","saveProvider","reorderProviders","setProviderColors","ensureErxUnknownProvider","getClinicWhole","saveClinic","reorderClinics","setClinicPrefs",
				"deleteOldSecurityLogs","recordSshHostKey","acceptSshHostKey","getSshHostKey","deleteSshHostKey","getReplicationServer","createReplicationServer","updateReplicationServer",
				"deleteReplicationServer","setReplicationRanges","runSecurityMaintenanceCheck" },listOperationIds);
		}

		///<summary>What the database's writers of the area do with the area on: each names itself and stops, but in the named exceptions.</summary>
		[TestMethod]
		public void DirectWriters_Stop_ButForTheNamedReasons() {
			Action[] arrayWriters={ () => Userods.Insert(new Userod(),new List<long> { 4 }),() => Userods.Update(new Userod()),() => Userods.UpdateChanged(new Userod(),new Userod()),
				() => Userods.UpdateTaskListInBox(new Userod()),() => Userods.DisassociateTaskListInBox(1),() => Userods.ResetStrongPasswordFlags(),
				() => Userods.UpdateUserGroupsForDentalSchools(new UserGroup(),true),() => UserGroupAttaches.Insert(new UserGroupAttach()),() => UserGroupAttaches.SyncForUser(new Userod(),
				new List<long>()),() => UserGroups.DeleteNoCache(new UserGroup()),() => UserClinics.Sync(new List<UserClinic>(),1),() => UserClinics.Insert(new UserClinic()),
				() => GroupPermissions.Insert(new GroupPermission { PermType=EnumPermType.Setup }),() => GroupPermissions.Update(new GroupPermission { PermType=EnumPermType.Setup }),
				() => GroupPermissions.RemovePermission(4,EnumPermType.Setup),() => GroupPermissions.GiveUserGroupPermissionAll(4,EnumPermType.Reports),
				() => GroupPermissions.DeleteForPermTypeAndUserGroup(EnumPermType.Setup,4) };
			foreach(Action action in arrayWriters) {
				StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(action).Message,"through the OpenPMS API");
			}
			Assert.IsTrue(SecurityCalls.IsSignalSentByApi());
			using(SecurityCalls.KeepDirect(SecurityDirect.EClinicalWorks)) {
				Assert.IsFalse(SecurityCalls.IsOn());
				SecurityCalls.CheckDirect("A writer");
			}
			Assert.IsTrue(SecurityCalls.IsOn());
			Assert.IsFalse(SecurityCalls.IsSignalSentByApi(),"The program wrote, so it tells the other computers.");
			UserSaves.SetInboxes(this,new List<Userod>(),new List<Userod>());
			Assert.IsFalse(SecurityCalls.IsSignalSentByApi(),"Nothing was sent.");
			Save();
			Assert.IsFalse(SecurityCalls.IsSignalSentByApi(),"Nothing was changed.");
			_userod.UserName="Sam2";
			Save();
			Assert.IsTrue(SecurityCalls.IsSignalSentByApi());
		}

		///<summary>Each write of the area's tables in the classes of the area says whose it is: the API's, stopped with the area on, or one of the list here, with the reason.</summary>
		[TestMethod]
		public void EveryWriter_IsRouted_Stopped_OrNamedHere() {
			Dictionary<string,string> dictDirect=new Dictionary<string,string>(StringComparer.Ordinal) {
				["Userods.CheckUserAndPassword"]="signing in: FailedAttempts, DateTFail",
				["Userods.RecordLogOnAttempt"]="signing in: FailedAttempts, DateTFail",
				["Userods.UpdateColumns"]="the callers: UpdateDateTLastLogin is signing in's; UpdateBadgeId, UpdateTaskListInBox, Unlock and UpdatePassword are routed or stopped",
				["Userods.UpdateCEMT"]="the Central Manager's sync, never called by this program",
				["Userods.InsertNoCache"]="the Central Manager's sync, never called by this program",
				["Providers.RemoveProvsFromFutureSchedule"]="hours on the schedule: the appointments' area",
				["Providers.Merge"]="the caller, the merge window, is routed (mergeProviders, ProviderMergeApi)",
				["SecurityLogs.DeleteUpTo"]="the caller, DeleteBeforeDateInclusive, is stopped",
				["SecurityLogs.Insert"]="the lines of what the program does itself (not of what the API saves)",
				["SecurityLogs.InsertNoCache"]="the same",
				["GroupPermissions.InsertIntoTable"]="the callers: Insert and GiveUserGroupPermissionAll, both stopped",
				["GroupPermissions.UpdateInTable"]="the callers: Update and UpdateNoCache, both stopped",
			};
			List<string> listFound=new List<string>();
			List<string> listProblems=new List<string>();
			foreach(string className in new[] { "Userods","UserGroups","UserGroupAttaches","UserClinics","GroupPermissions","UserOdPrefs","Providers","ProviderIdents","ProviderClinics","ProviderClinicLinks",
				"Clinics","ClinicPrefs","SshHostKeys","ReplicationServers","SecurityLogs" })
			{
				string text=File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"OpenPmsDentalBusiness","Data Interface",className+".cs")).Replace("\r\n","\n");
				text=Regex.Replace(text,@"\n\s*/\*.*?\*/","",RegexOptions.Singleline);//what is commented out
				foreach(Match match in Regex.Matches(text,@"\n\t\t(?:public|private|internal) static [^\n(=]*?(\w+)\([^{]*\)\s*\{\n(.*?)\n\t\t\}\n",RegexOptions.Singleline)) {
					string body=Regex.Replace(match.Groups[2].Value,@"(?m)^\s*//.*$","");
					if(!Regex.IsMatch(body,@"Crud\.(Insert|Update|Delete|Sync)\w*\(|""(UPDATE|DELETE|INSERT)|\$@""(UPDATE|DELETE|INSERT)")) {
						continue;
					}
					string name=className+"."+match.Groups[1].Value;
					listFound.Add(name);
					if(!body.Contains("SecurityCalls.IsOn()") && !body.Contains("SecurityCalls.CheckDirect(") && !body.Contains("SecurityCalls.WriteDirect(") && !dictDirect.ContainsKey(name)) {
						listProblems.Add(name);
					}
				}
			}
			Assert.IsTrue(listFound.Count>60,"Found only: "+string.Join(", ",listFound));
			Assert.AreEqual("",string.Join(", ",listProblems),"A write beside the API.");
			Assert.AreEqual("",string.Join(", ",dictDirect.Keys.Where(x => !listFound.Contains(x))),"No longer there: take it out of the list.");
			//The Central Manager's own are called from nowhere else.
			foreach(string folder in new[] { "OpenPmsDental","WpfControlsOD","OpenPmsDentalBusiness" }) {
				foreach(string path in Directory.GetFiles(Path.Combine(ApiAreaTests.FindRepoRoot(),folder),"*.cs",SearchOption.AllDirectories).Where(x => !x.Contains("\\obj\\"))) {
					Assert.IsFalse(Regex.IsMatch(File.ReadAllText(path),@"Userods\.(UpdateCEMT|InsertNoCache)\("),path);
				}
			}
		}
		#endregion The area

		#region Edit User
		[TestMethod]
		public void EditUser_NothingChanged_SendsNothing() {
			Assert.IsNull(Save());
			_kit.AssertRequests();
		}

		[TestMethod]
		public void EditUser_SendsOnlyWhatChanged_WithTheETagRead() {
			_userod.UserName="Samuel";
			_userod.BadgeId="0042";
			_rows.UserGroupNums=new List<long> { 4,3 };
			_rows.LogOffAfterMinutes=15;
			UserodSaved userodSaved=Save()!;
			Assert.AreEqual(20,userodSaved.UserNum);
			_kit.AssertBody("{'UserNum':20,'UserName':'Samuel','UserGroupNums':[4,3],'LogOffAfterMinutes':15,'BadgeId':'0042'}");
			Assert.AreEqual(FakeSetupListsApi.ETagOf(_kit.Api.Documents[SecurityKit.PathWhole]),_kit.Server.GetRequests().Last().GetHeader("If-Match"));
			_kit.AssertRequests("GET /userods/20/Whole","POST /userods/Save");
		}

		[TestMethod]
		public void EditUser_AnotherPartChangedElsewhere_Stays_TheSamePart_StopsTheSave() {
			_kit.Api.Documents[SecurityKit.PathWhole]["LogOffAfterMinutes"]=30;
			_kit.Api.Documents[SecurityKit.PathWhole]["Userod"]!["EmployeeNum"]=9;
			_userod.UserName="Samuel";
			Save();
			_kit.AssertBody("{'UserNum':20,'UserName':'Samuel'}");
			_kit.TakeRequests();
			_rows.LogOffAfterMinutes=15;
			ApiPreconditionFailedException exception=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Save());
			StringAssert.Contains(exception.Message,"This user was changed on another computer");
			_kit.AssertRequests("GET /userods/20/Whole");
			Assert.AreEqual("saveUserod",exception.OperationId);
		}

		///<summary>One's own new password goes in a session opened after the present one was asked for; somebody else's in the one there is.</summary>
		[TestMethod]
		public void EditUser_OnesOwnPassword_InASessionOpenedForIt() {
			PasswordContainer passwordContainer=Authentication.GenerateLoginDetailsSHA512("Synthetic-2");
			List<ApiAuthMethod> listAuthMethods=new List<ApiAuthMethod>();
			PasswordSaves.FuncOpenAgainOverride=x => {
				listAuthMethods.Add(x);
				return _kit.Session;
			};
			long userNumWas=Security.CurUser.UserNum;
			try {
				Save(passwordContainer:passwordContainer);
				Assert.AreEqual(0,listAuthMethods.Count);
				Security.CurUser.UserNum=20;
				Save(passwordContainer:passwordContainer);
				CollectionAssert.AreEqual(new[] { ApiAuthMethod.Password },listAuthMethods);
				Assert.AreEqual(passwordContainer.ToString(),(string?)_kit.GetBody()["PasswordHash"]);
			}
			finally {
				Security.CurUser.UserNum=userNumWas;
				PasswordSaves.FuncOpenAgainOverride=null;
			}
		}

		///<summary>With the password that is stored; somebody without one has shown none, and it is how they signed in.</summary>
		[TestMethod]
		public void OnesOwnPassword_TheSessionSaysHowTheyShowedWhoTheyAre() {
			List<ApiAuthMethod> listAuthMethods=new List<ApiAuthMethod>();
			PasswordSaves.FuncOpenAgainOverride=x => {
				listAuthMethods.Add(x);
				return _kit.Session;
			};
			PasswordContainer passwordContainer=Authentication.GenerateLoginDetailsSHA512("Synthetic-2");
			_kit.Api.Serve(ApiOperations.SetUserodPasswordHash,call => null);
			ApiConnection.NoteSignIn(Security.CurUser,ApiAuthMethod.OperatingSystem);
			try {
				_userod.UserNum=_userodOld.UserNum=SecurityKit.UserNumMe;
				_kit.Api.Documents["/userods/"+SecurityKit.UserNumMe+"/Whole"]=_kit.Api.Documents[SecurityKit.PathWhole].DeepClone().AsObject();
				foreach(bool isStored in new[] { false,true }) {
					if(isStored) {
						Security.CurUser.SetPassword(Authentication.GenerateLoginDetailsSHA512("Synthetic-1"));
					}
					Save(passwordContainer);
					Userods.UpdatePassword(Security.CurUser,passwordContainer,isPasswordStrong:true);
				}
				CollectionAssert.AreEqual(new[] { ApiAuthMethod.OperatingSystem,ApiAuthMethod.OperatingSystem,ApiAuthMethod.Password,ApiAuthMethod.Password },listAuthMethods);
			}
			finally {
				ApiConnection.EndSession();
				ApiConnection.NoteSignIn(new Userod(),ApiAuthMethod.Password);
			}
		}

		///<summary>A part that is left out of the answer is not taken for somebody else's change.</summary>
		[TestMethod]
		public void EditUser_APartLeftOutOfTheAnswer_IsNotCompared() {
			foreach(string column in ApiLeftOut.GetColumns(typeof(Userod))) {
				_kit.Api.Documents[SecurityKit.PathWhole]["Userod"]!.AsObject().Remove(column);
			}
			_userodOld.DomainUser="sam";
			_userod.DomainUser="samuel";
			_userodOld.IsPasswordResetRequired=true;
			_userod.IsPasswordResetRequired=false;
			Save();
			_kit.AssertBody("{'UserNum':20,'DomainUser':'samuel','IsPasswordResetRequired':false}");
		}

		[TestMethod]
		public void EditUser_Clinics_AHiddenOne_IsLeftToTheApi_WhichNamesIt() {
			_kit.ServeSave(3);
			_rows.ClinicNums=new List<long> { 1 };
			UserodSaved userodSaved=Save()!;
			_kit.AssertBody("{'UserNum':20,'ClinicNums':[1]}");
			CollectionAssert.AreEqual(new long[] { 3 },userodSaved.KeptClinicNums);
		}

		[TestMethod]
		public void EditUser_TheRestriction_EndsOnlyWhenItIsTakenOff() {
			_rows.ClinicNums=new List<long>();//none picked, and still restricted
			Save();
			_kit.AssertBody("{'UserNum':20,'ClinicNums':[]}");
			_kit.TakeRequests();
			_rows.IsRestricted=false;
			_userod.ClinicNum=0;
			Save();
			_kit.AssertBody("{'UserNum':20,'ClinicNum':null,'ClinicIsRestricted':false}");
		}

		[TestMethod]
		public void EditUser_ErxIds_OneTakenAwayIsSentBlank_AndOthersAreAskedFor() {
			_rows.DictErxIds=new Dictionary<long,string> { [2]="E2" };
			_listConfirmed.Add(UserEdit.REASON_ERX_IDS);//the window asked before
			Save();
			_kit.AssertBody("{'UserNum':20,'ErxUserIds':[{'ClinicNum':null,'ValueString':''},{'ClinicNum':2,'ValueString':'E2'}],'Confirm':['erx_ids_in_use']}");
			Assert.AreEqual(0,_listAsked.Count);
		}

		[TestMethod]
		public void EditUser_Alerts_AsTheWindowHasThem() {
			_rows.AlertCategoryNums=new List<long> { 8 };
			_rows.AlertClinicNums=new List<long> { -1 };
			_rows.IsAlertsChanged=true;
			Save();
			_kit.AssertBody("{'UserNum':20,'AlertCategoryNums':[8],'AlertClinicNums':[-1]}");
		}

		private static FakeSetupListsApi.Refusal MakeQuestion() {
			return new FakeSetupListsApi.Refusal(409,"confirm_required","Confirm this.",x => { x["Reason"]="acts_for_client"; x["Clients"]=new JsonArray("Front desk tablet","Website"); });
		}

		[TestMethod]
		public void EditUser_AUserOtherProgramsWorkAs_IsHiddenOnceThatIsConfirmed() {
			_userod.IsHidden=true;
			_kit.Api.RefusalNext=MakeQuestion();
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => Save(isYes:false));
			CollectionAssert.AreEqual(new[] { "acts_for_client: Front desk tablet, Website" },_listAsked);
			Assert.AreEqual(0,_listConfirmed.Count);
			_kit.TakeRequests();
			_kit.Api.RefusalNext=MakeQuestion();
			Save();
			_kit.AssertBody("{'UserNum':20,'IsHidden':true,'Confirm':['acts_for_client']}");
			Assert.IsFalse(_kit.GetLog().Contains("tablet"),"Names of programs are for the question alone.");
		}

		[TestMethod]
		public void EditUser_ARefusal_HasTheProgramsWords() {
			_userod.UserName="Example";
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"user_name_in_use","The name is taken.",x => x["detail"]="UserName already in use.");
			ApiException exception=Assert.ThrowsExactly<ApiException>(() => Save());
			Assert.AreEqual("UserName already in use.",OpenPmsDental.SecurityAreaL.GetText(exception));
		}

		[TestMethod]
		public void AddUser_SendsEverything_AndGetsTheNumber_ALostAnswerMakesNoSecondUser() {
			_userodOld=new Userod { UserName="" };
			_userod=new Userod { UserName="New",ProvNum=5 };
			string startPassword=StartPasswords.Create();
			PasswordContainer passwordContainer=StartPasswords.GetContainer(startPassword);
			StartPasswords.GiveTo(_userod,passwordContainer);
			_rowsOld=new UserEditRows();
			_rows=new UserEditRows { UserGroupNums=new List<long> { 4 } };
			_kit.Api.CountAnswersToLose=2;//the try and its retry
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(passwordContainer));
			Assert.AreEqual(0,_userod.UserNum);
			string key=_kit.Server.GetRequests().Last().GetHeader("Idempotency-Key");
			Save(passwordContainer);
			Assert.AreEqual(21,_userod.UserNum);
			Assert.AreEqual(key,_kit.Server.GetRequests().Last().GetHeader("Idempotency-Key"),"The same request, so the start password shown is the stored one.");
			JsonObject jsonObjectBody=_kit.GetBody();
			Assert.AreEqual(passwordContainer.ToString(),jsonObjectBody["PasswordHash"]!.GetValue<string>());
			jsonObjectBody.Remove("PasswordHash");
			ClinicalKit.AssertJson("{'UserName':'New','EmployeeNum':null,'ClinicNum':null,'ProvNum':5,'IsHidden':false,'DomainUser':'','IsPasswordResetRequired':true,'UserGroupNums':[4],'LogOffAfterMinutes':null,'IsStrong':true}"
				.Replace('\'','"'),jsonObjectBody);
			foreach(RecordedRequest recordedRequest in _kit.Server.GetRequests()) {
				Assert.IsFalse(recordedRequest.GetAllText().Contains(startPassword));
			}
		}
		#endregion Edit User

		#region A new user, or a copy, whose answer was lost
		private void StartNew() {
			_userodOld=new Userod();
			_rowsOld=new UserEditRows();
			_userod=new Userod { UserName="Ann",ClinicNum=1 };
			_rows=new UserEditRows { UserGroupNums=new List<long> { 4 } };
			_kit.Api.IsPasswordHashIgnored=true;
			_kit.Api.Documents["/userods/21/Whole"]=JsonNode.Parse(WHOLE.Replace("20,'UserName':'Sam'","21,'UserName':'Ann'").Replace("true,'ClinicNums':[1,2,3]","false,'ClinicNums':[]")
				.Replace("{'ClinicNum':null,'ValueString':'E1'}","").Replace('\'','"'))!.AsObject();
			_kit.Api.Serve(ApiOperations.SaveUserod,call => new JsonObject { ["UserNum"]=21,["KeptClinicNums"]=new JsonArray() },call => call.Body["UserNum"]==null ? "" : "/userods/21/Whole");
		}

		///<summary>The API answers the same request with the first answer, whatever hash comes with it: another password is a change of the user who was made.</summary>
		[TestMethod]
		public void AddUser_AnotherPassword_AfterALostAnswer_IsTheStoredOne() {
			StartNew();
			PasswordContainer passwordContainer1=StartPasswords.GetContainer("Synthetic-1");
			PasswordContainer passwordContainer2=StartPasswords.GetContainer("Synthetic-2");
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(passwordContainer1));
			_kit.TakeRequests();
			_userod.SetPassword(passwordContainer2);
			Assert.AreEqual(21,Save(passwordContainer2)!.UserNum);
			Assert.AreEqual(21,_userod.UserNum);
			List<JsonObject> listBodies=_kit.Server.GetRequests().Where(x => x.Body!="").Select(x => JsonNode.Parse(x.Body)!.AsObject()).ToList();
			Assert.AreEqual(passwordContainer1.ToString(),listBodies[0]["PasswordHash"]!.GetValue<string>(),"The same request once more, to learn whether the user was made.");
			CollectionAssert.AreEquivalent(new[] { "UserNum","PasswordHash","IsStrong" },listBodies[1].Select(x => x.Key).ToList());
			Assert.AreEqual(passwordContainer2.ToString(),listBodies[1]["PasswordHash"]!.GetValue<string>());
			_kit.AssertRequests("POST /userods/Save","GET /userods/21/Whole","POST /userods/Save");
		}

		[TestMethod]
		public void AddUser_AnotherPassword_WhileTheApiIsStillAway_IsNotSaidToBeSaved_AndThenIs() {
			StartNew();
			_kit.Api.CountAnswersToLose=4;
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(StartPasswords.GetContainer("Synthetic-1")));
			PasswordContainer passwordContainer2=StartPasswords.GetContainer("Synthetic-2");
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(passwordContainer2));
			Assert.AreEqual(0,_userod.UserNum);
			_kit.TakeRequests();
			_kit.Api.ActionBeforeWrite=() => _kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"password_not_strong","Choose another one.");
			ApiException exception=Assert.ThrowsExactly<ApiException>(() => Save(passwordContainer2));
			StringAssert.StartsWith(exception.Message,"The user was added with what you entered first, the password too.");
			Assert.AreEqual(21,Save(passwordContainer2)!.UserNum);
			Assert.AreEqual(passwordContainer2.ToString(),_kit.GetBody()["PasswordHash"]!.GetValue<string>());
			Assert.AreEqual(21,_kit.GetBody()["UserNum"]!.GetValue<long>());
		}

		///<summary>The first request never got there, so there is only the new one.</summary>
		[TestMethod]
		public void AddUser_WhoseFirstRequestDidNothing_IsMadeAsTheyAreNow() {
			StartNew();
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(503,"store_unavailable","Later.");
			Assert.ThrowsExactly<ApiException>(() => Save(StartPasswords.GetContainer("Synthetic-1")));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"user_name_in_use","Taken.");
			_userod.UserName="Ann2";
			PasswordContainer passwordContainer2=StartPasswords.GetContainer("Synthetic-2");
			Assert.AreEqual(21,Save(passwordContainer2)!.UserNum);
			Assert.IsNull(_kit.GetBody()["UserNum"]);
			Assert.AreEqual("Ann2",_kit.GetBody()["UserName"]!.GetValue<string>());
			Assert.AreEqual(passwordContainer2.ToString(),_kit.GetBody()["PasswordHash"]!.GetValue<string>());
		}

		[TestMethod]
		public void CopyUser_ALostAnswer_TriedAgain_MakesNoSecondUser() {
			int countMade=0;
			_kit.Api.Serve(ApiOperations.CopyUserod,call => new JsonObject { ["UserNum"]=22+countMade++,["KeptClinicNums"]=new JsonArray() });
			UserCopy userCopy=new UserCopy(_userodOld,StartPasswords.GetContainer("Synthetic-1"),true,"Sam(Copy)",isPasswordResetRequired:true);
			_kit.Api.CountAnswersToLose=2;
			ApiUnavailableException exception=Assert.ThrowsExactly<ApiUnavailableException>(() => userCopy.Run());
			Assert.IsTrue(exception.MayHaveReachedApi);
			Assert.IsTrue(userCopy.IsOf(_userod));
			Userod userodCopy=userCopy.Run()!;
			Assert.AreEqual((22L,"Sam(Copy)"),(userodCopy.UserNum,userodCopy.UserName));
			Assert.AreEqual(1,countMade);
		}

		[TestMethod]
		public void ASaveStoppedBeforeItWasLookedAt_KeepsItsKey() {
			StartNew();
			PasswordContainer passwordContainer=StartPasswords.GetContainer("Synthetic-1");
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(passwordContainer));
			string key=_kit.Server.GetRequests().Last().GetHeader("Idempotency-Key");
			_kit.Server.ClearRequests();
			_kit.Server.EndAllSessions();//401
			Assert.ThrowsExactly<ApiException>(() => Save(passwordContainer));
			ApiKeptSaves apiKeptSaves=_kit.Session.KeptSaves;
			Assert.AreEqual(key,apiKeptSaves.Get(this)!.IdempotencyKey);
		}
		#endregion A new user, or a copy, whose answer was lost

		#region The other saves of users
		[TestMethod]
		public void CopyUser_TriesTheNextName_WhenOneIsTaken() {
			int countRefused=0;
			_kit.Api.Serve(ApiOperations.CopyUserod,call => {
				if(countRefused++<2) {
					throw new FakeSetupListsApi.Refusal(409,"user_name_in_use","Taken.");
				}
				return new JsonObject { ["UserNum"]=22,["KeptClinicNums"]=new JsonArray() };
			});
			Userod userodCopy=UserSaves.Copy(_userodOld,StartPasswords.GetContainer("Synthetic-1"),true,"Sam(Copy)",isPasswordResetRequired:true)!;
			Assert.AreEqual((22L,"Sam(Copy)(3)"),(userodCopy.UserNum,userodCopy.UserName));
			Assert.AreEqual("Sam(Copy)(3)",_kit.GetBody()["UserName"]!.GetValue<string>());
			_kit.AssertRequests("POST /userods/20/Copy","POST /userods/20/Copy","POST /userods/20/Copy");
		}

		[TestMethod]
		public void UnlockAndBadge_AreTheirOwnSaves() {
			_kit.Api.Serve(ApiOperations.UnlockUserod,call => new JsonObject { ["UserNum"]=20 });
			_kit.Api.Serve(ApiOperations.SetUserodBadgeId,call => new JsonObject { ["UserNum"]=20 });
			Userods.Unlock(_userod);
			_userod.BadgeId="4720";
			Userods.UpdateBadgeId(_userod);
			_kit.AssertBody("{'BadgeId':'4720'}");
			_userod.BadgeId="";
			Userods.UpdateBadgeId(_userod);
			_kit.AssertBody("{'BadgeId':null}");
			_kit.AssertRequests("POST /userods/20/Unlock","POST /userods/20/SetBadgeId","POST /userods/20/SetBadgeId");
			Assert.IsFalse(_kit.GetLog().Contains("4720"));
		}

		///<summary>A number that another user has: only the API can tell, and its words are what the user reads.</summary>
		[TestMethod]
		public void ABadgeOfAnotherUser_IsRefusedInTheApisWords() {
			_kit.Api.Serve(ApiOperations.SetUserodBadgeId,call => new JsonObject { ["UserNum"]=20 });
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"badge_in_use","The badge is taken.",x => x["detail"]="Another user has this badge number already.");
			_userod.BadgeId="4720";
			ApiException exception=Assert.ThrowsExactly<ApiException>(() => Userods.UpdateBadgeId(_userod));
			Assert.AreEqual("Another user has this badge number already.",OpenPmsDental.SecurityAreaL.GetText(exception));
		}

		///<summary>Setup, Security Badges: the list in memory is without the numbers. An empty box says nothing about the badge, so it is not taken away without a question.</summary>
		[TestMethod]
		public void ABadgeWhoseNumberIsNotTold_IsTakenAwayOnlyAfterAQuestion() {
			_kit.Api.Serve(ApiOperations.SetUserodBadgeId,call => new JsonObject { ["UserNum"]=20 });
			typeof(TableBase).GetMethod("SetColumnsNotKnown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(_userod,new object[] { new[] { nameof(Userod.BadgeId) } });
			List<string> listQuestions=new List<string>();
			bool isYes=false;
			WindowRig.Run(() => {
				OpenPmsDental.SecurityAreaL.FuncAskOverride=x => {
					listQuestions.Add(x);
					return isYes;
				};
				try {
					void save(string typed) {
						OpenPmsDental.FrmBadgeEdit frmBadgeEdit=new OpenPmsDental.FrmBadgeEdit { UserodCur=_userod };
						WindowRig.Call(frmBadgeEdit,"FrmBadgeEdit_Load");
						Assert.AreEqual("",WindowRig.Get<WpfControls.UI.TextBox>(frmBadgeEdit,"textBadgeID").Text);
						WindowRig.Get<WpfControls.UI.TextBox>(frmBadgeEdit,"textBadgeID").Text=typed;
						WindowRig.Call(frmBadgeEdit,"butSave_Click");
					}
					save("");
					_kit.AssertRequests();
					isYes=true;
					save("");
					_kit.AssertBody("{'BadgeId':null}");
					Assert.AreEqual(2,listQuestions.Count);
					StringAssert.EndsWith(listQuestions[0]," Sam?");
					save("4720");
					_kit.AssertBody("{'BadgeId':'4720'}");
					Assert.AreEqual(2,listQuestions.Count);
				}
				finally {
					OpenPmsDental.SecurityAreaL.FuncAskOverride=null;
				}
			});
		}

		[TestMethod]
		public void Inboxes_OnlyTheChangedOnes_InOneRequest() {
			_kit.Api.Serve(ApiOperations.SetUserodInboxes,call => null);
			List<Userod> listUserodsOld=new List<Userod> { new Userod { UserNum=1,TaskListInBox=5 },new Userod { UserNum=2,TaskListInBox=6 },new Userod { UserNum=3 } };
			List<Userod> listUserods=listUserodsOld.Select(x => x.Copy()).ToList();
			Assert.IsFalse(UserSaves.SetInboxes(this,listUserods,listUserodsOld));
			listUserods[0].TaskListInBox=0;
			listUserods[2].TaskListInBox=6;
			Assert.IsTrue(UserSaves.SetInboxes(this,listUserods,listUserodsOld));
			_kit.AssertBody("{'Items':[{'UserNum':1,'TaskListInBox':null,'TaskListInBoxOld':5},{'UserNum':3,'TaskListInBox':6,'TaskListInBoxOld':null}]}");
			_kit.AssertRequests("POST /userods/SetInboxes");
		}

		[TestMethod]
		public void ProviderUsers_ALostAnswer_IsAskedForAgain_WithTheSamePasswords() {
			_kit.Api.Serve(ApiOperations.CreateProviderUsers,call => new JsonObject { ["Items"]=new JsonArray(call.Body["Items"]!.AsArray().Select(x => (JsonNode?)new JsonObject {
				["ProvNum"]=x!["ProvNum"]!.DeepClone(),["UserNum"]=30,["UserName"]="User"+x["ProvNum"] }).ToArray()) });
			ProviderUsersCreate providerUsersCreate=new ProviderUsersCreate(new List<long> { 5,6 },new List<long> { 4 });
			List<(string userName,string password)> listPasswords=new List<(string,string)>();
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => providerUsersCreate.Run(listPasswords));
			Assert.AreEqual(0,listPasswords.Count);
			Assert.IsTrue(providerUsersCreate.IsSame(new List<long> { 5,6 },new List<long> { 4 }));
			Assert.IsFalse(providerUsersCreate.IsSame(new List<long> { 5 },new List<long> { 4 }));
			providerUsersCreate.Run(listPasswords);
			CollectionAssert.AreEqual(new[] { "User5","User6" },listPasswords.Select(x => x.userName).ToList());
			Assert.AreEqual(1,_kit.Server.GetRequests().Select(x => x.Body).Distinct().Count());
			JsonArray jsonArray=_kit.GetBody()["Items"]!.AsArray();
			for(int i=0;i<2;i++) {
				Userod userod=new Userod { Password=jsonArray[i]!["PasswordHash"]!.GetValue<string>() };
				Assert.IsTrue(Authentication.CheckPassword(userod,listPasswords[i].password),"The password shown is the one stored.");
				Assert.IsFalse(_kit.GetBody().ToJsonString().Contains(listPasswords[i].password));
			}
		}

		///<summary>With Windows accounts only: without a hash the API can't tell its own users from others', so it refuses the providers it made one for before the answer was lost. The rest is sent, and
		///what was answered is not sent again.</summary>
		[TestMethod]
		public void ProviderUsers_WithWindowsAccountsOnly_HaveNoPassword_AndGoOnAfterALostAnswer() {
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			List<string> listAsked=new List<string>();
			bool isLost=false;
			SecurityCalls.FuncAnswerOverride=apiCall => {
				JsonArray jsonArray=((JsonObject)apiCall.Body!)["Items"]!.AsArray();
				CollectionAssert.AreEqual(new[] { "ProvNum" },jsonArray.SelectMany(x => x!.AsObject().Select(y => y.Key)).Distinct().ToList(),"Nothing about a password.");
				List<long> listProvNums=jsonArray.Select(x => (long)x!["ProvNum"]!).ToList();
				listAsked.Add(listProvNums.First()+"-"+listProvNums.Last());
				if(listAsked.Count==2) {
					isLost=true;
					throw new ApiException("createProviderUsers",0,"","","The OpenPMS API is not answering.");
				}
				if(isLost && listProvNums.Contains(201)) {
					ApiException apiException=new ApiException("createProviderUsers",409,"provider_has_user","","Refused.");
					typeof(ApiException).GetProperty(nameof(ApiException.References))!.SetValue(apiException,new[] { new RecordReference(RecordKind.Provider,201),new RecordReference(RecordKind.Provider,202) });
					throw apiException;
				}
				return new ProviderUsersCreated();
			};
			try {
				ProviderUsersCreate providerUsersCreate=new ProviderUsersCreate(Enumerable.Range(1,205).Select(x => (long)x).ToList(),new List<long> { 4 });
				List<(string userName,string password)> listPasswords=new List<(string,string)>();
				Assert.ThrowsExactly<ApiException>(() => providerUsersCreate.Run(listPasswords));
				providerUsersCreate.Run(listPasswords);
				Assert.AreEqual("1-200 201-205 201-205 203-205",string.Join(" ",listAsked));
				Assert.AreEqual(0,listPasswords.Count);
				isLost=true;
				listAsked.Clear();
				listAsked.AddRange(new[] { "","" });
				Assert.ThrowsExactly<ApiException>(() => new ProviderUsersCreate(new List<long> { 201 },new List<long> { 4 }).Run(listPasswords),"Refused at once: that user is somebody else's.");
			}
			finally {
				SecurityCalls.FuncAnswerOverride=null;
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			}
		}
		#endregion The other saves of users
	}
}

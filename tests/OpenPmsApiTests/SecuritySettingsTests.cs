// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 3.6, 4.9 and 7.1): a user's own settings once they are routed, against the fake API: this computer has a change at once, it is sent
// together with the others in the background, and signing in and off never wait for it. Made-up settings only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SecuritySettingsTests {
		private const long ME=SecurityKit.UserNumMe;
		private const string PATH="POST /userodprefs/Set";
		private SecurityKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new SecurityKit();
			_kit.Api.Serve(ApiOperations.SetUserOdPrefs,call => null);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static UserOdPref Make(UserOdFkeyType userOdFkeyType,string value="",long fkey=0,long userNum=ME,long num=0) {
			return new UserOdPref { UserOdPrefNum=num,UserNum=userNum,FkeyType=userOdFkeyType,Fkey=fkey,ValueString=value };
		}

		private static string[] GetShown() {
			return UserOdPrefs.GetWhere(x => x.UserNum==ME).Select(x => x.FkeyType+":"+x.Fkey+"="+x.ValueString).ToArray();
		}

		[TestMethod]
		public void Changes_AreThereAtOnce_AndGoTogether_InTheBackground() {
			SecurityKit.SetSettings(Make(UserOdFkeyType.TaskCollapse,"0",num:11),Make(UserOdFkeyType.TaskCollapse,"0",userNum:8,num:12));
			UserOdPref userOdPref=UserOdPrefs.GetFirstOrNewByUserAndFkeyType(ME,UserOdFkeyType.TaskCollapse);
			userOdPref.ValueString="1";
			UserOdPrefs.Upsert(userOdPref);
			UserOdPrefs.Insert(Make(UserOdFkeyType.SuppressLogOffMessage));
			CollectionAssert.AreEqual(new[] { "TaskCollapse:0=1","SuppressLogOffMessage:0=" },GetShown());
			_kit.AssertRequests();
			UserSettings.SendWaiting();
			_kit.AssertBody("{'Items':[{'FkeyType':'TaskCollapse','Fkey':0,'ClinicNum':null,'ValueString':'1'},{'FkeyType':'SuppressLogOffMessage','Fkey':0,'ClinicNum':null,'ValueString':''}]}");
			Assert.AreEqual("true",_kit.Server.GetRequests().Last().GetHeader("Openpms-Background"));
			UserSettings.SendWaiting();
			_kit.AssertRequests(PATH);
			Assert.AreEqual("0",UserOdPrefs.GetFirstOrDefault(x => x.UserNum==8).ValueString);
		}

		///<summary>The tooth chart kept the setting of whoever was signed in first. Read through the API, the list in memory is the signed-in user's alone, so the next user's was never seen until the program was started
		///again.</summary>
		[TestMethod]
		public void TheToothChartsColors_AreThoseOfWhoeverIsSignedInNow() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
			Userod userodWas=Security.CurUser;
			try {
				SecurityKit.SetSettings(Make(UserOdFkeyType.TaskCollapse,"0",num:11));
				Assert.IsFalse(OpenPmsDental.ToothChartPainter.HasToothColorUserPref());
				Security.CurUser=new Userod { UserNum=8,UserName="Example 2" };
				SecurityKit.SetSettings(Make(UserOdFkeyType.ToothChartUsesDiffColorByProv,userNum:8,num:12));
				Assert.IsTrue(OpenPmsDental.ToothChartPainter.HasToothColorUserPref());
			}
			finally {
				Security.CurUser=userodWas;
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		[TestMethod]
		public void ADraggedDivider_IsOneValue() {
			for(int i=0;i<5;i++) {
				UserOdPref userOdPref=UserOdPrefs.GetFirstOrDefault(x => x.FkeyType==UserOdFkeyType.ImageSelectorWidth && x.UserNum==ME)??Make(UserOdFkeyType.ImageSelectorWidth);
				userOdPref.ValueString=(200+i).ToString();
				UserOdPrefs.Upsert(userOdPref);
			}
			UserSettings.SendWaiting();
			_kit.AssertBody("{'Items':[{'FkeyType':'ImageSelectorWidth','Fkey':0,'ClinicNum':null,'ValueString':'204'}]}");
			_kit.AssertRequests(PATH);
		}

		///<summary>The record is the value: the former one goes in the same request, as the API has one row for each.</summary>
		[TestMethod]
		public void TheClinicLastUsed_IsTwoItemsOfOneRequest() {
			SecurityKit.SetSettings(Make(UserOdFkeyType.ClinicLast,fkey:1,num:11));
			UserOdPref userOdPref=UserOdPrefs.GetByUserAndFkeyType(ME,UserOdFkeyType.ClinicLast)[0];
			UserOdPref userOdPrefOld=userOdPref.Clone();
			userOdPref.Fkey=2;
			Assert.IsTrue(UserOdPrefs.Update(userOdPref,userOdPrefOld));
			CollectionAssert.AreEqual(new[] { "ClinicLast:2=" },GetShown());
			UserSettings.SendWaiting();
			_kit.AssertBody("{'Items':[{'FkeyType':'ClinicLast','Fkey':1,'ClinicNum':null,'ValueString':null},{'FkeyType':'ClinicLast','Fkey':2,'ClinicNum':null,'ValueString':''}]}");
		}

		[TestMethod]
		public void ARowJustAdded_CanBeChangedAndDeleted_ByItsNumber() {
			UserOdPref userOdPref=Make(UserOdFkeyType.AutoNoteExpandedCats,"3");
			long num=UserOdPrefs.Insert(userOdPref);
			Assert.IsTrue(num<0 && userOdPref.UserOdPrefNum==num);
			userOdPref.ValueString="3,4";
			UserOdPrefs.Upsert(userOdPref);
			CollectionAssert.AreEqual(new[] { "AutoNoteExpandedCats:0=3,4" },GetShown());
			UserSettings.SendWaiting();
			UserOdPrefs.Delete(num);
			Assert.AreEqual(0,GetShown().Length);
			UserSettings.SendWaiting();
			_kit.AssertBody("{'Items':[{'FkeyType':'AutoNoteExpandedCats','Fkey':0,'ClinicNum':null,'ValueString':null}]}");
		}

		[TestMethod]
		public void ExpandAll_And_ATasksBlockList_SendTheirItems() {
			SecurityKit.SetSettings(Make(UserOdFkeyType.ImageCategoryExpanded,fkey:1,num:11),Make(UserOdFkeyType.TaskListBlock,"0",5,num:12),Make(UserOdFkeyType.TaskListBlock,"1",6,num:13));
			UserOdPrefs.DeleteManyForUserAndFkeyType(ME,UserOdFkeyType.ImageCategoryExpanded);
			UserOdPrefs.InsertMany(new List<UserOdPref> { Make(UserOdFkeyType.ImageCategoryExpanded,fkey:2),Make(UserOdFkeyType.ImageCategoryExpanded,fkey:3) });
			UserSettings.SendWaiting();
			CollectionAssert.AreEqual(new[] { "1:null","2:\"\"","3:\"\"" },_kit.GetBody()["Items"]!.AsArray().Select(x => x!["Fkey"]+":"+(x["ValueString"]?.ToJsonString()??"null")).ToList());
			Assert.IsTrue(UserOdPrefs.Sync(new List<UserOdPref> { Make(UserOdFkeyType.TaskListBlock,"1",5,num:12),Make(UserOdFkeyType.TaskListBlock,"1",6,num:13) },
				UserOdPrefs.GetByUserAndFkeyType(ME,UserOdFkeyType.TaskListBlock)));
			UserSettings.SendWaiting();
			_kit.AssertBody("{'Items':[{'FkeyType':'TaskListBlock','Fkey':5,'ClinicNum':null,'ValueString':'1'}]}");
			Assert.IsFalse(UserOdPrefs.Sync(UserOdPrefs.GetByUserAndFkeyType(ME,UserOdFkeyType.TaskListBlock),UserOdPrefs.GetByUserAndFkeyType(ME,UserOdFkeyType.TaskListBlock)));
		}

		[TestMethod]
		public void TheApiAway_TheChangeWaits_AndARefreshTakesNothingBack() {
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(503,"store_unavailable","Later.");
			UserOdPrefs.Insert(Make(UserOdFkeyType.TaskCollapse,"1"));
			UserSettings.SendWaiting();
			List<UserOdPref> listUserOdPrefs=new List<UserOdPref> { Make(UserOdFkeyType.TaskCollapse,"0",num:11) };//read from the database meanwhile
			UserSettings.ApplyWaiting(listUserOdPrefs);
			Assert.AreEqual("1",listUserOdPrefs.Single().ValueString);
			_kit.TakeRequests();
			UserSettings.SendWaiting();
			_kit.AssertRequests(PATH);
			listUserOdPrefs=new List<UserOdPref>();
			UserSettings.ApplyWaiting(listUserOdPrefs);
			Assert.AreEqual(0,listUserOdPrefs.Count,"Nothing waits any more.");
		}

		[TestMethod]
		public void Refused_IsGivenUp_AndNotSentAgain() {
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(400,"validation_failed","No.");
			UserOdPrefs.Insert(Make(UserOdFkeyType.TaskCollapse,"1"));
			UserSettings.SendWaiting();
			_kit.TakeRequests();
			UserSettings.SendWaiting();
			_kit.AssertRequests();
		}

		///<summary>The API refuses the whole request; what is not at fault is sent again without the one that is.</summary>
		[TestMethod]
		public void OneRefusedSetting_TakesNoOtherWithIt() {
			List<string> listStored=new List<string>();
			_kit.Api.Serve(ApiOperations.SetUserOdPrefs,call => {
				List<string> listTypes=call.Body["Items"]!.AsArray().Select(x => x!["FkeyType"]!.GetValue<string>()+(x["ValueString"]==null ? "-" : "")).ToList();
				if(listTypes.Contains("LogOffTimerOverride")) {
					throw new FakeSetupListsApi.Refusal(403,"not_granted","No.");
				}
				if(listTypes.Contains("ClinicLast")!=listTypes.Contains("ClinicLast-")) {
					throw new FakeSetupListsApi.Refusal(400,"validation_failed","The two halves were parted.");
				}
				listStored.AddRange(listTypes);
				return null;
			});
			SecurityKit.SetSettings(Make(UserOdFkeyType.ClinicLast,fkey:1,num:11));
			UserOdPrefs.Insert(Make(UserOdFkeyType.TaskCollapse,"1"));
			UserOdPref userOdPref=UserOdPrefs.GetByUserAndFkeyType(ME,UserOdFkeyType.ClinicLast)[0];
			foreach(long clinicNum in new long[] { 2,3 }) {
				UserOdPref userOdPrefOld=userOdPref.Clone();
				userOdPref.Fkey=clinicNum;
				UserOdPrefs.Update(userOdPref,userOdPrefOld);
			}
			UserOdPrefs.Insert(Make(UserOdFkeyType.LogOffTimerOverride,"5"));
			UserOdPrefs.Insert(Make(UserOdFkeyType.SuppressLogOffMessage));
			UserOdPrefs.Insert(Make(UserOdFkeyType.AutoNoteExpandedCats,"3"));
			UserSettings.SendWaiting();
			CollectionAssert.AreEquivalent(new[] { "TaskCollapse","ClinicLast-","ClinicLast-","ClinicLast","SuppressLogOffMessage","AutoNoteExpandedCats" },listStored);
			_kit.TakeRequests();
			UserSettings.SendWaiting();
			_kit.AssertRequests();
			StringAssert.Contains(_kit.GetLog(),"not_granted");
		}

		[TestMethod]
		public void OneChangedAgainWhileItWasRefused_IsSentAgain() {
			UserOdPrefs.Insert(Make(UserOdFkeyType.TaskCollapse,"1"));
			_kit.Api.ActionBeforeWrite=() => {
				UserOdPref userOdPref=UserOdPrefs.GetFirstOrNewByUserAndFkeyType(ME,UserOdFkeyType.TaskCollapse).Clone();
				userOdPref.ValueString="0";
				UserOdPrefs.Upsert(userOdPref);
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(400,"validation_failed","No.");
			};
			UserSettings.SendWaiting();
			_kit.AssertBody("{'Items':[{'FkeyType':'TaskCollapse','Fkey':0,'ClinicNum':null,'ValueString':'0'}]}");
			_kit.AssertRequests(PATH,PATH);
		}

		///<summary>Over in a moment, or no answer: the settings wait on, the pauses grow, and the log has one line.</summary>
		[TestMethod]
		public void NotYet_WaitsOn_WithGrowingPauses_AndOneLogLine() {
			List<string> listLog=new List<string>();
			UserSettings.ActionLogOverride=listLog.Add;
			try {
				UserOdPrefs.Insert(Make(UserOdFkeyType.TaskCollapse,"1"));
				foreach((int status,string code) in new[] { (429,"too_many_requests"),(409,"idempotency_in_progress"),(409,"record_busy"),(503,"store_unavailable"),(500,"internal_error") }) {
					_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(status,code,"Later.");
					UserSettings.SendWaiting();
				}
				ApiRows.FuncGetSessionOverride=() => throw new ApiConfigurationException("No address.");
				UserSettings.SendWaiting();
				UserOdPrefs.Insert(Make(UserOdFkeyType.SuppressLogOffMessage));
				CollectionAssert.AreEqual(new double[] { 2,60,120,240,480,600,600 },_kit.ListPauses.Select(x => x.TotalSeconds).ToList(),"The second change goes with the next try.");
				Assert.AreEqual(1,listLog.Count(x => x.Contains("are not saved yet")));
				ApiRows.FuncGetSessionOverride=() => _kit.Session;
				_kit.TakeRequests();
				UserSettings.SendWaiting();
				Assert.AreEqual(2,_kit.GetBody()["Items"]!.AsArray().Count);
				UserOdPrefs.Insert(Make(UserOdFkeyType.AutoNoteExpandedCats,"3"));
				Assert.AreEqual(2,_kit.ListPauses.Last().TotalSeconds);
			}
			finally {
				UserSettings.ActionLogOverride=null;
			}
		}

		[TestMethod]
		public void TheTimer_SendsWhatWaits() {
			UserSettings.ActionScheduleOverride=null;
			UserOdPrefs.Insert(Make(UserOdFkeyType.TaskCollapse,"1"));
			Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => _kit.Server.GetRequests().Count>0,TimeSpan.FromSeconds(20)));
		}

		///<summary>Signing off waits a limited time. What comes of the request later is the former user's alone: the next one's list, rows and timer stay as they are.</summary>
		[TestMethod]
		public void ALateAnswer_OfTheUserBefore_TouchesNothingOfTheNextOnes() {
			using System.Threading.ManualResetEventSlim manualResetEventSlim=new System.Threading.ManualResetEventSlim();
			foreach(FakeSetupListsApi.Refusal refusal in new[] { new FakeSetupListsApi.Refusal(400,"validation_failed","No."),new FakeSetupListsApi.Refusal(429,"too_many_requests","Later.") }) {
				manualResetEventSlim.Reset();
				Userod userod=Security.CurUser;
				UserOdPrefs.Insert(Make(UserOdFkeyType.TaskCollapse,"1"));
				_kit.Api.ActionBeforeWrite=() => {
					manualResetEventSlim.Wait(TimeSpan.FromSeconds(30));
					_kit.Api.RefusalNext=refusal;
				};
				UserSettings.EndSignIn();
				Security.CurUser=new Userod { UserNum=8,UserName="Next" };
				UserOdPrefs.Insert(Make(UserOdFkeyType.TaskCollapse,"0",userNum:8));
				int countPauses=_kit.ListPauses.Count;
				_kit.TakeRequests();
				manualResetEventSlim.Set();
				System.Threading.Thread.Sleep(500);//for the late answer
				_kit.AssertRequests();
				Assert.AreEqual(countPauses,_kit.ListPauses.Count);
				List<UserOdPref> listUserOdPrefs=new List<UserOdPref>();
				UserSettings.ApplyWaiting(listUserOdPrefs);
				Assert.AreEqual((8L,"0"),(listUserOdPrefs.Single().UserNum,listUserOdPrefs.Single().ValueString));
				UserSettings.SendWaiting();
				_kit.AssertBody("{'Items':[{'FkeyType':'TaskCollapse','Fkey':0,'ClinicNum':null,'ValueString':'0'}]}");
				_kit.AssertRequests(PATH);
				Security.CurUser=userod;
			}
		}

		///<summary>Who tells the other computers of users and permissions is another matter than a column's width that went in the background.</summary>
		[TestMethod]
		public void SettingsInTheBackground_SayNothingAboutWhoSignals() {
			SecurityCalls.NoteDirectWrite();
			UserOdPrefs.Insert(Make(UserOdFkeyType.TaskCollapse,"1"));
			UserSettings.SendWaiting();
			_kit.AssertRequests(PATH);
			Assert.IsFalse(SecurityCalls.IsSignalSentByApi(),"The program wrote users itself, and has not told them yet.");
		}

		///<summary>Changed as a user logged off, after their session had ended: it is not sent once somebody else is signed in, for the API would save it as that user's.</summary>
		[TestMethod]
		public void WhatWaitsOfTheUserBefore_IsNeverSentForTheNextOne() {
			Userod userod=Security.CurUser;
			try {
				UserOdPrefs.Insert(Make(UserOdFkeyType.TaskCollapse,"1"));
				foreach(Userod? userodNext in new[] { null,new Userod { UserNum=8,UserName="Next" } }) {
					Security.CurUser=userodNext;
					UserSettings.SendWaiting();
					_kit.AssertRequests();
				}
				UserSettings.EndSignIn();//of the next one
				_kit.AssertRequests();
			}
			finally {
				Security.CurUser=userod;
			}
		}

		[TestMethod]
		public void SigningOff_SendsWhatWaits() {
			UserOdPrefs.Insert(Make(UserOdFkeyType.TaskCollapse,"1"));
			UserSettings.EndSignIn();
			_kit.AssertRequests(PATH);
		}

		[TestMethod]
		public void AnotherUsersSettings_AreNeverSavedFromHere() {
			Assert.ThrowsExactly<InvalidOperationException>(() => UserOdPrefs.Insert(Make(UserOdFkeyType.LogOffTimerOverride,"5",userNum:8)));
			Assert.ThrowsExactly<InvalidOperationException>(() => UserOdPrefs.DeleteForValueString(0,UserOdFkeyType.WikiHomePage,"Home"));
			UserSettings.SendWaiting();
			_kit.AssertRequests();
		}

		[TestMethod]
		public void AVendorsAccount_IsSavedWithAnAnswer_AndARefusalIsThrown() {
			Dictionary<UserSettingKey,string> dictSettings=new Dictionary<UserSettingKey,string> { [new UserSettingKey(UserOdFkeyType.ProgramUserName,70,0)]="sam",
				[new UserSettingKey(UserOdFkeyType.ProgramPassword,70,0)]="encrypted-text" };
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(400,"validation_failed","No.");
			Assert.ThrowsExactly<ApiException>(() => UserSettings.SaveNow(dictSettings));
			Assert.AreEqual(0,GetShown().Length);
			UserSettings.SaveNow(dictSettings);
			Assert.AreEqual("",_kit.Server.GetRequests().Last().GetHeader("Openpms-Background"));
			Assert.AreEqual(2,GetShown().Length);
			Assert.IsFalse(_kit.GetLog().Contains("encrypted-text"));
		}

		///<summary>With the area off the API is never asked; the writer goes to the database, which this suite does not have.</summary>
		[TestMethod]
		public void TheAreaOff_NothingIsAskedOfTheApi() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.IsFalse(SecurityCalls.IsOn());
			Assert.IsFalse(SecurityCalls.IsSignalSentByApi());
			SecurityCalls.CheckDirect("A writer");
			PasswordSaves.KeepRenewal(ME,Authentication.GenerateLoginDetailsSHA512("Synthetic-1"));
			PasswordSaves.SendRenewal(ME);
			_kit.AssertRequests();
		}

		[TestMethod]
		public void EClinicalWorks_KeepsThePasswords_AndOnlyThoseSavesStayDirect() {
			Assert.IsTrue(SecurityCalls.IsOnForPasswords());
			SecurityKit.SetEClinicalWorks(isOn:true);
			Assert.IsFalse(SecurityCalls.IsOnForPasswords());
			Assert.IsTrue(SecurityCalls.IsOn());
		}
	}
}

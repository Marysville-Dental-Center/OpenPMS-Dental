// RD-1, L2 (docs/specs/api-reads.md, section 3.3): the lists in memory while they are read through the OpenPMS API: every class's cache is filled from there and never from the database, a whole start is
// one call, a refresh names the versions held, and whatever is missing is an error and not an empty list. Without the service and without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ListsInMemoryTests {
		private ListsStandIn _standIn=new ListsStandIn();
		private ListsInMemory _lists=null!;

		[TestInitialize]
		public void Initialize() {
			Security.CurUser=null;//one that another class's test left would be looked for in the empty list of users
			_standIn=ListsStandIn.MakeWithAll();
			_lists=_standIn.SwitchOn();
		}

		[TestCleanup]
		public void Cleanup() {
			ListsStandIn.SwitchOff();
		}

		private static Site MakeSite(long siteNum,string description) {
			return new Site { SiteNum=siteNum,Description=description };
		}

		private static string GetSites() {
			return string.Join(",",Sites.GetDeepCopy().Select(x => x.Description));
		}

		///<summary>How many rows the class's cache has after its table was asked for, as whoever reads a cache does first.</summary>
		private static int GetCount(string name,bool doRefresh) {
			GetTable(name,doRefresh);
			return ((IRowsCache)ListsStandIn.GetCache(name)).GetRowsKept().Count;
		}

		private static DataTable GetTable(string name,bool doRefresh) {
			try {
				return (DataTable)ListsStandIn.GetClass(name).GetMethod("GetTableFromCache",new[] { typeof(bool) })!.Invoke(null,new object[] { doRefresh })!;
			}
			catch(TargetInvocationException ex) {
				System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException!).Throw();
				throw;
			}
		}

		[TestMethod]
		public void EveryList_IsFilledFromTheApi_ByItsOwnClass() {
			string[] arrayNames=ListsStandIn.GetNamesAll().Where(x => x!=nameof(WikiPages)).ToArray();
			Assert.IsTrue(arrayNames.Length>110,arrayNames.Length.ToString());
			foreach(string name in arrayNames) {
				TableBase row=(TableBase)Activator.CreateInstance(ListsStandIn.GetTypeRow(ListsStandIn.GetCache(name)))!;
				foreach(FieldInfo fieldInfo in TableColumns.GetFields(row.GetType()).Where(x => x.FieldType==typeof(string) && !x.IsLiteral && !x.IsInitOnly)) {
					fieldInfo.SetValue(row,"1");
				}
				_standIn.Set(name,row);
				int countCalls=_standIn.CountCalls;
				Assert.AreEqual(1,GetCount(name,doRefresh:false),name);
				CollectionAssert.AreEquivalent(ListsInMemory.GetListNames(name).ToArray(),_standIn.ListCalls.Last().Keys.ToArray(),name);
				Assert.AreEqual(countCalls+1,_standIn.CountCalls,name);
				Assert.AreEqual(1,GetCount(name,doRefresh:false),name);
				Assert.AreEqual(countCalls+1,_standIn.CountCalls,name+" is in memory now.");
				_standIn.Set(name);
				Assert.AreEqual(0,GetCount(name,doRefresh:true),name);
				Assert.AreEqual(countCalls+2,_standIn.CountCalls,name);
			}
			_standIn.Set(nameof(WikiPages),new WikiPage { PageTitle="_Master",PageContent="frame" });
			Assert.AreEqual("frame",WikiPages.WikiPageMaster.PageContent);
			_standIn.Set(nameof(WikiPages),new WikiPage { PageTitle="_Master",PageContent="another" });
			WikiPages.RefreshCache();
			Assert.AreEqual("another",WikiPages.WikiPageMaster.PageContent);
		}

		///<summary>Without a database this process could not read one of them there.</summary>
		[TestMethod]
		public void SwitchedOff_NothingIsAsked_AndTheDatabaseIsMeant() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			foreach(string name in new[] { nameof(Sites),nameof(Defs),nameof(Prefs) }) {
				Assert.Throws<Exception>(() => GetTable(name,doRefresh:false),name);//no database: none was named, or the one of an earlier test, which is gone
			}
			Sites.ClearCache();
			Assert.AreEqual(DataConnectionBase.DataConnection.HasDatabaseConnection,Cache.HasSource());
			Assert.AreEqual(0,_standIn.CountCalls);
			Assert.AreEqual(0,_standIn.ListFills.Count);
		}

		///<summary>GetValues asked the database each time, for the CRM and the dictation. There is none here.</summary>
		[TestMethod]
		public void SettingsOfTheProgram_ComeFromTheListInMemory() {
			_standIn.Set(nameof(ForkSettings),new ForkSetting { ForkSettingNum=1,SettingKey="CrmRefreshSeconds",SettingValue="90" },new ForkSetting { ForkSettingNum=2,SettingKey="DictationHoldToTalk7",SettingValue="1" });
			Assert.AreEqual(90,OpenPmsDentalBusiness.Api.Comm.CrmRefreshSetting.Read().Seconds);
			int countCalls=_standIn.CountCalls;
			Assert.IsTrue(OpenPmsDentalBusiness.Api.Speech.DictationComputerSettings.GetIsHoldToTalk(7));
			Assert.IsFalse(OpenPmsDentalBusiness.Api.Speech.DictationComputerSettings.GetIsHoldToTalk(8));
			Assert.AreEqual("90",ForkSettings.GetValue("CRMREFRESHSECONDS"),"The key's letter case does not count.");
			Assert.AreEqual(countCalls,_standIn.CountCalls);
		}

		///<summary>The list tells no number of a row. Two settings asked for together were put in the order of their numbers, and a stored one that was saved again took its number over: both ended with an error.</summary>
		[TestMethod]
		public void TwoSettingsTogether_AndOneThatIsSavedAgain_NeedNoNumberOfTheirRows() {
			//As the rows are read from the answer: the stand-in itself hands a row on with all that it has
			ForkSetting Read(string key,string value) => (ForkSetting)ApiRowValues.FromRead(ApiReferenceLists.Get(nameof(ForkSettings)).Table,new JsonObject { ["SettingKey"]=key,["SettingValue"]=value },
				ApiOperations.GetReferenceData.OperationId);
			_standIn.Set(nameof(ForkSettings),Read("CrmRefreshSeconds","90"),Read("CrmPollActiveMinutes","15"));
			Assert.Throws<ColumnNotKnownException>(() => Read("CrmRefreshSeconds","90").ForkSettingNum);
			CollectionAssert.AreEquivalent(new[] { "CrmRefreshSeconds=90","CrmPollActiveMinutes=15" },
				ForkSettings.GetValues(new[] { "CrmRefreshSeconds","CrmPollActiveMinutes","CrmOfNobody" }).Select(x => x.Key+"="+x.Value).ToArray());
			typeof(ForkSettings).GetMethod("TakeSaved",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { new List<ForkSetting> { new ForkSetting { SettingKey="CrmRefreshSeconds",SettingValue="45" } } });
			Assert.AreEqual("45",ForkSettings.GetValue("CrmRefreshSeconds"));
			Assert.AreEqual("15",ForkSettings.GetValue("CrmPollActiveMinutes"));
		}

		///<summary>The budget of the start (docs/specs/api-reads.md, 15.2): one call in place of a question for each list.</summary>
		[TestMethod]
		public void TheStart_IsOneCall_AndNoListIsMadeIntoRowsBeforeItIsUsed() {
			_standIn.Set("Sites",MakeSite(1,"North"));
			_lists.Load(_lists.Kinds.Keys,isAgain:false,isBackground:false);
			Assert.AreEqual(1,_standIn.CountCalls);
			Assert.AreEqual(_lists.Kinds.Count,_standIn.ListCalls[0].Count);
			Assert.AreEqual(0,_standIn.ListFills.Count,"Nobody looked at one yet.");
			foreach(string name in ListsStandIn.GetNamesAll().Where(x => x!=nameof(WikiPages))) {//also the program's own settings, after the preferences
				GetTable(name,doRefresh:false);
			}
			Assert.AreEqual("North",GetSites());
			Assert.AreEqual(1,_standIn.CountCalls);
		}

		[TestMethod]
		public void Refresh_OfSeveralTypes_IsOneCall_WithTheVersionsHeld() {
			_standIn.Set("Sites",MakeSite(1,"North"));
			Assert.AreEqual("North",GetSites());
			_standIn.Set("Sites",MakeSite(1,"North"),MakeSite(2,"South"));
			string versionDefs=_standIn.GetVersion("Defs");
			GetTable("Defs",doRefresh:false);
			_standIn.ListCalls.Clear();
			Cache.Refresh(InvalidType.Sites,InvalidType.Defs,InvalidType.Prefs,InvalidType.LimitedBetaFeature);
			Assert.AreEqual(1,_standIn.CountCalls);
			CollectionAssert.AreEquivalent(new[] { "Sites","Defs","Prefs","PrefsOfJobs","ForkSettings" },_standIn.ListCalls[0].Keys.ToArray());
			Assert.AreEqual(versionDefs,_standIn.ListCalls[0]["Defs"]);
			Assert.AreEqual("",_standIn.ListCalls[0]["ForkSettings"]);
			Assert.AreEqual("North,South",GetSites());
			Assert.AreEqual(1,_standIn.CountCalls);
		}

		[TestMethod]
		public void Refresh_OfEverything_IsOneCall() {
			_standIn.Set("Sites",MakeSite(1,"North"));
			GetSites();
			_standIn.ListCalls.Clear();
			Cache.Refresh(InvalidType.AllLocal);
			Assert.AreEqual(1,_standIn.CountCalls);
			CollectionAssert.IsSubsetOf(new[] { "Sites","WikiPages","ZipCodes","UserOdPrefs","PrefsOfJobs" },_standIn.ListCalls[0].Keys.ToArray());
			Assert.IsFalse(_standIn.ListCalls[0].Keys.Any(x => new[] { "LimitedBetaFeatures","UserQueries","ApiSubscriptions","ClinicErxs" }.Contains(x)));
			Assert.AreEqual("North",GetSites());
		}

		///<summary>A list that somebody changed in memory and refreshes is as the API has it, also when that did not change.</summary>
		[TestMethod]
		public void Refresh_FillsACacheInUse_AlsoWhenTheListIsTheSame() {
			_standIn.Set("Prefs",new Pref { PrefNum=1,PrefName="PracticeTitle",ValueString="Example Dental" });
			Assert.AreEqual("Example Dental",PrefC.GetString(PrefName.PracticeTitle));
			Prefs.UpdateValueForKey(new Pref { PrefNum=1,PrefName="PracticeTitle",ValueString="not saved" });
			Assert.AreEqual("not saved",PrefC.GetString(PrefName.PracticeTitle));
			Cache.Refresh(InvalidType.Prefs);
			Assert.AreEqual("Example Dental",PrefC.GetString(PrefName.PracticeTitle));
		}

		[TestMethod]
		public void ThePreferences_AreTwoLists_AlwaysTogether() {
			_standIn.Set("Prefs",new Pref { PrefNum=1,PrefName="PracticeTitle",ValueString="Example Dental" });
			_standIn.Set("PrefsOfJobs",new Pref { PrefNum=2,PrefName="DateLastAging",ValueString="2026-01-05" });
			Assert.AreEqual("Example Dental",PrefC.GetString(PrefName.PracticeTitle));
			_standIn.Set("PrefsOfJobs",new Pref { PrefNum=2,PrefName="DateLastAging",ValueString="2026-01-06" });
			IReadOnlyList<ListChanged> listChanged=_lists.Load(new[] { "PrefsOfJobs" },isAgain:false,isBackground:true);
			CollectionAssert.AreEqual(new[] { "PrefsOfJobs" },listChanged.Select(x => x.Name).ToArray());
			Assert.AreEqual("2026-01-06",PrefC.GetString(PrefName.DateLastAging));
			Assert.AreEqual("Example Dental",PrefC.GetString(PrefName.PracticeTitle));
			Assert.IsTrue(_standIn.ListFills.All(x => x.Contains("Prefs")==x.Contains("PrefsOfJobs")));
		}

		///<summary>What used to go around the memory, because another computer or a job may have written it: the events keep the lists as new, and there is no database here to ask.</summary>
		[TestMethod]
		public void APreferenceThatMustBeNew_ComesFromTheLists() {
			_standIn.Set("Prefs",new Pref { PrefNum=1,PrefName="ReportsShowPatNum",ValueString="1" });
			_standIn.Set("PrefsOfJobs",new Pref { PrefNum=2,PrefName="ClaimReportReceiveLastDateTime",ValueString="2026-01-05 08:00:00" });
			Assert.IsTrue(Prefs.GetBoolNoCache(PrefName.ReportsShowPatNum));
			Assert.IsFalse(Prefs.GetBoolNoCache(PrefName.EasyNoClinics),"without a row");
			Assert.AreEqual("",PrefC.GetStringNoCache(PrefName.DateLastAging));
			Assert.AreEqual("2026-01-05 08:00:00",PrefC.GetStringNoCache(PrefName.ClaimReportReceiveLastDateTime));
			_standIn.Set("PrefsOfJobs",new Pref { PrefNum=2,PrefName="ClaimReportReceiveLastDateTime",ValueString="2026-01-05 09:00:00" });
			_lists.Load(new[] { "PrefsOfJobs" },isAgain:false,isBackground:true);
			Assert.AreEqual("2026-01-05 09:00:00",PrefC.GetStringNoCache(PrefName.ClaimReportReceiveLastDateTime));
		}

		[TestMethod]
		public void ACacheThatWasCleared_IsAskedForAgain_UsedOrNot() {
			_standIn.Set("Sites",MakeSite(1,"North"));
			_lists.Load(new[] { "Sites" },isAgain:false,isBackground:false);
			_standIn.Set("Sites",MakeSite(1,"South"));
			Cache.ClearCaches(InvalidType.Sites);//never used yet
			Assert.AreEqual("South",GetSites());
			Assert.AreEqual(2,_standIn.CountCalls);
			_standIn.Set("Sites",MakeSite(1,"West"));
			Assert.AreEqual("South",GetSites(),"Nobody said so.");
			Sites.ClearCache();
			Assert.AreEqual("West",GetSites());
			Assert.AreEqual(3,_standIn.CountCalls);
			Sites.ClearCache();
			string version=_standIn.GetVersion("Sites");
			Assert.AreEqual("West",GetSites());
			Assert.AreEqual(version,_standIn.ListCalls.Last()["Sites"],"The rows are here still: they need not come again.");
		}

		[TestMethod]
		public void AnApiThatCannotBeUsed_LeavesTheListAsItWas_AndIsNoEmptyList() {
			_standIn.Set("Sites",MakeSite(1,"North"));
			Assert.AreEqual("North",GetSites());
			_standIn.FuncAnswer=x => throw new ApiException("getReferenceData",0,"","","No connection could be made.");
			Assert.ThrowsExactly<ApiException>(() => Cache.Refresh(InvalidType.Sites));
			Assert.AreEqual("North",GetSites());
			Assert.ThrowsExactly<ApiException>(() => Defs.GetDeepCopy());
			Assert.ThrowsExactly<ApiException>(() => Defs.GetDeepCopy(),"Not taken for filled.");
			_standIn.FuncAnswer=null;
			Assert.AreEqual(0,Defs.GetDeepCopy().Values.Sum(x => x.Count));
		}

		[TestMethod]
		public void AListThatIsMissingInTheAnswer_IsAnError() {
			_standIn.FuncAnswer=x => new ReferenceDataAnswer(x.AsOf,x.Lists.Where(y => y.Name!="Defs").ToList());
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => _lists.Load(new[] { "Sites","Defs" },isAgain:false,isBackground:false));
			Assert.AreEqual("invalid_answer",apiException.Code);
			StringAssert.Contains(apiException.Message,"Defs");
			Assert.AreEqual(0,_lists.GetNamesHeld().Count,"An answer that is broken is taken as a whole or not at all.");
		}

		[TestMethod]
		public void AVersionConfirmedThatIsNotHere_IsAskedForOnceMore_ThenAnError() {
			int countBroken=1;
			_standIn.Set("Sites",MakeSite(1,"North"));
			_standIn.FuncAnswer=x => countBroken-->0 ? new ReferenceDataAnswer(x.AsOf,x.Lists.Select(y => new ReferenceDataList(y.Name,y.Version,null)).ToList()) : x;
			Assert.AreEqual("North",GetSites());
			Assert.AreEqual(2,_standIn.CountCalls);
			Assert.AreEqual("",_standIn.ListCalls[1]["Sites"]);
			countBroken=2;
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => Defs.GetDeepCopy()).Code);
		}

		///<summary>Rows that can't be read are an error each time, and the cache is not taken for filled.</summary>
		[TestMethod]
		public void AListThatCannotBeFilled_IsAnError_UntilItCan() {
			_standIn.Set("Sites",MakeSite(1,"North"));
			_standIn.ActionFill=x => throw new ApiException("getReferenceData",200,"invalid_answer","","Without a field.");
			Assert.ThrowsExactly<ApiException>(() => GetSites());
			Assert.ThrowsExactly<ApiException>(() => GetSites());
			_standIn.ActionFill=null;
			Assert.AreEqual("North",GetSites());
			//Also when it was in use: what it showed before is old, and nobody would come back to it.
			_standIn.Set("Sites",MakeSite(1,"South"));
			_standIn.ActionFill=x => throw new ApiException("getReferenceData",200,"invalid_answer","","Without a field.");
			Assert.ThrowsExactly<ApiException>(() => _lists.Load(new[] { "Sites" },isAgain:false,isBackground:true));
			Assert.ThrowsExactly<ApiException>(() => GetSites());
			_standIn.ActionFill=null;
			Assert.AreEqual("South",GetSites());
		}

		[TestMethod]
		public void AnAnswerToTheUserBefore_IsNotTaken() {
			Assert.AreEqual(0,GetCount("GroupPermissions",doRefresh:false));
			_standIn.Set("GroupPermissions",new GroupPermission { GroupPermNum=1,UserGroupNum=1,PermType=EnumPermType.Setup });
			_standIn.FuncAnswer=x => {
				ApiLists.ForgetUser();
				return x;
			};
			_lists.Load(new[] { "GroupPermissions","Sites" },isAgain:false,isBackground:true);
			CollectionAssert.AreEqual(new[] { "Sites" },_lists.GetNamesHeld());
		}

		[TestMethod]
		public void AnAnswerThatIsOlderThanWhatIsHeld_IsNotTaken() {
			_standIn.Set("Sites",MakeSite(1,"North"));
			Assert.AreEqual("North",GetSites());
			using ManualResetEventSlim manualResetEventSlimRead=new ManualResetEventSlim();
			using ManualResetEventSlim manualResetEventSlimGo=new ManualResetEventSlim();
			_standIn.Set("Sites",MakeSite(1,"South"));
			int countSlow=1;
			_standIn.FuncAnswer=x => {
				if(Interlocked.Decrement(ref countSlow)==0) {
					manualResetEventSlimRead.Set();
					manualResetEventSlimGo.Wait(TimeSpan.FromSeconds(30));
				}
				return x;
			};
			Task task=Task.Run(() => Cache.Refresh(InvalidType.Sites));
			Assert.IsTrue(manualResetEventSlimRead.Wait(TimeSpan.FromSeconds(30)));
			_standIn.Set("Sites",MakeSite(1,"West"));
			Cache.Refresh(InvalidType.Sites);
			Assert.AreEqual("West",GetSites());
			manualResetEventSlimGo.Set();
			Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(30)));
			Assert.AreEqual("West",GetSites());
			//After the database was restored: another series, whose numbers may be lower.
			_standIn.Series="series2";
			_standIn.Num=1;
			_standIn.Set("Sites",MakeSite(1,"East"));
			Cache.Refresh(InvalidType.Sites);
			Assert.AreEqual("East",GetSites());
			Assert.AreEqual(new ApiAsOf("series2",2),_lists.GetAsOf("Sites"));
		}

		///<summary>While a cache is filled, the list changes: the newer one is in it in the end, whoever was last.</summary>
		[TestMethod]
		public void AListThatChangesWhileItsCacheIsFilled_IsNotLost() {
			_standIn.Set("Sites",MakeSite(1,"North"));
			int countFills=0;
			_standIn.ActionFill=x => {
				if(++countFills==1) {
					_standIn.Set("Sites",MakeSite(1,"South"));
					Task.Run(() => _lists.Load(new[] { "Sites" },isAgain:false,isBackground:true)).Wait(TimeSpan.FromSeconds(30));
				}
			};
			Assert.AreEqual("South",GetSites());
		}

		[TestMethod]
		public void ManyThreads_TheLastStateIsShown() {
			Random random=new Random(20261227);
			for(int round=0;round<20;round++) {
				Sites.ClearCache();
				Task[] arrayTasks=Enumerable.Range(0,8).Select(i => {
					int seed=random.Next();
					return Task.Run(() => {
						Random randomTask=new Random(seed);
						for(int j=0;j<40;j++) {
							switch(randomTask.Next(5)) {
								case 0:
									_standIn.Set("Sites",MakeSite(1,i+"."+j));
									break;
								case 1:
									Cache.Refresh(InvalidType.Sites,InvalidType.Defs);
									break;
								case 2:
									_lists.Load(new[] { "Sites","ZipCodes" },isAgain:false,isBackground:true);
									break;
								case 3:
									_lists.NoteCleared("Sites");
									break;
								default:
									Assert.IsTrue(GetCount("Sites",doRefresh:true)<=1);
									break;
							}
						}
					});
				}).ToArray();
				Assert.IsTrue(Task.WaitAll(arrayTasks,TimeSpan.FromSeconds(60)));
				_standIn.Set("Sites",MakeSite(1,"last"));
				GetTable("Sites",doRefresh:true);
				Assert.AreEqual("last",GetSites());
			}
		}

		[TestMethod]
		public void AnotherUser_NothingStaysOfWhatDependedOnTheOneBefore() {
			_standIn.Set("Sites",MakeSite(1,"North"));
			_standIn.Set("GroupPermissions",new GroupPermission { GroupPermNum=1,UserGroupNum=1,PermType=EnumPermType.Setup });
			GetSites();
			Assert.AreEqual(1,GetCount("GroupPermissions",doRefresh:false));
			//An answer to the user before that comes after the change.
			_standIn.FuncAnswer=x => {
				ApiLists.ForgetUser();
				ApiLists.ClearCachesOfUser();
				_standIn.FuncAnswer=null;
				_standIn.Set("GroupPermissions");
				return x;
			};
			_standIn.ListCalls.Clear();
			Cache.Refresh(InvalidType.Security,InvalidType.Sites);
			Assert.AreEqual(0,GetCount("GroupPermissions",doRefresh:false));
			Assert.AreEqual("",_standIn.ListCalls.Last()["GroupPermissions"],"The former user's version is not named.");
			Assert.AreEqual("North",GetSites());
			Assert.AreEqual(2,_standIn.CountCalls,"What everybody has was not asked for again.");
		}

		[TestMethod]
		public void UsersThatMayNotBeKeptYet_AreAskedForWhenTheyMay() {
			_standIn.Set("Userods",new Userod { UserNum=1,UserName="Pat Example" });
			Userods.SetIsCacheAllowed(false);
			try {
				Cache.Refresh(InvalidType.Security);
				Assert.ThrowsExactly<ApplicationException>(() => Userods.GetDeepCopy());
			}
			finally {
				Userods.SetIsCacheAllowed(true);
			}
			Assert.AreEqual(1,Userods.GetDeepCopy().Count);
		}

		///<summary>The copy on this computer (L3) is used for what the API confirms, and gets what came.</summary>
		[TestMethod]
		public void TheKeptCopy_SavesTheRows_AtTheNextStart() {
			string folder=Path.Combine(Path.GetTempPath(),"opms-lists-"+Guid.NewGuid().ToString("N"));
			try {
				ReferenceDataStore MakeStore() => new ReferenceDataStore(folder,"api.example.com:8443","build",x => x,x => x);
				_standIn.Set("Sites",MakeSite(1,"North"));
				_standIn.Set("ZipCodes",new ZipCode { ZipCodeNum=1,City="Example" });
				_lists=_standIn.SwitchOn(MakeStore());
				_lists.Load(new[] { "Sites","ZipCodes","Providers" },isAgain:false,isBackground:false);
				Assert.IsTrue(SpinWait.SpinUntil(() => MakeStore().Read().Versions.Count==2,TimeSpan.FromSeconds(30)),"Written in the background; providers never are.");
				_lists=_standIn.SwitchOn(MakeStore());
				_standIn.Set("ZipCodes",new ZipCode { ZipCodeNum=1,City="Changed" });
				_standIn.ListCalls.Clear();
				bool isSitesSent=true;
				_standIn.FuncAnswer=x => {
					isSitesSent=x.Lists.Single(y => y.Name=="Sites").Rows!=null;
					return x;
				};
				_lists.Load(new[] { "Sites","ZipCodes","Providers" },isAgain:false,isBackground:false);
				_standIn.FuncAnswer=null;
				Assert.IsFalse(isSitesSent);
				Assert.AreEqual("",_standIn.ListCalls[0]["Providers"]);
				Assert.AreEqual("North",GetSites());
				Assert.AreEqual("Changed",ZipCodes.GetDeepCopy().Single().City);
				Assert.AreEqual(1,_standIn.CountCalls);
			}
			finally {
				if(Directory.Exists(folder)) {
					Directory.Delete(folder,recursive:true);
				}
			}
		}

		///<summary>Those the API has no list for stay where they are; a refresh makes them be read anew at their next use.</summary>
		[TestMethod]
		public void AListThatTheApiHasNot_IsNotAskedForThere() {
			object cache=ListsStandIn.GetCache("ClinicErxs");
			cache.GetType().GetMethod("FillCacheFromTable")!.Invoke(cache,new object[] { GetEmptyTable("ClinicErx") });
			Assert.AreEqual(0,GetTable("ClinicErxs",doRefresh:false).Rows.Count);
			Cache.Refresh(InvalidType.ClinicErxs);
			Assert.Throws<Exception>(() => GetTable("ClinicErxs",doRefresh:false));//asked of the database, and there is none
			Assert.AreEqual(0,_standIn.CountCalls);
		}

		private static DataTable GetEmptyTable(string className) {
			Type type=typeof(Cache).Assembly.GetType("OpenPmsDentalBusiness."+className)!;
			MethodInfo methodInfo=typeof(Cache).Assembly.GetType("OpenPmsDentalBusiness.Crud."+className+"Crud")!.GetMethod("ListToTable")!;
			return (DataTable)methodInfo.Invoke(null,new object[] { Activator.CreateInstance(typeof(List<>).MakeGenericType(type))!,className })!;
		}
	}

	///<summary>CacheLists says again what Cache.cs does line by line; these hold the two together.</summary>
	[TestClass]
	public class CacheListsTests {
		private static string ReadMethod(string start,string end) {
			string text=File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"OpenPmsDentalBusiness","Cache","Cache.cs")).Replace("\r","");
			int index=text.IndexOf(start,StringComparison.Ordinal);
			text=text.Substring(index,text.IndexOf(end,index,StringComparison.Ordinal)-index);
			return string.Join("\n",text.Split('\n').Where(x => !x.TrimStart().StartsWith("//",StringComparison.Ordinal)));
		}

		private static string Describe(string method,string call) {
			return string.Join("\n",Regex.Matches(method,@"if\(listITypes\.Contains\(InvalidType\.(\w+)\)(.*?)\n\t\t\t\}",RegexOptions.Singleline)
				.Select(x => x.Groups[1].Value+": "+string.Join(",",Regex.Matches(x.Groups[2].Value,call).Select(y => y.Groups[1].Value).OrderBy(y => y,StringComparer.Ordinal)))
				.Where(x => !x.EndsWith(": ",StringComparison.Ordinal)).OrderBy(x => x,StringComparer.Ordinal));
		}

		private static string DescribeCacheLists() {
			return string.Join("\n",CacheLists.ByType.Select(x => x.Key+": "+string.Join(",",x.Value.OrderBy(y => y,StringComparer.Ordinal))).OrderBy(x => x,StringComparer.Ordinal));
		}

		[TestMethod]
		public void ByType_IsWhatARefreshFromTheDatabaseReads() {
			Assert.AreEqual(Describe(ReadMethod("public static DataSet GetCacheDs(bool","return ds;"),@"ds\.Tables\.Add\((\w+)\.(?:GetTableFromCache|RefreshCache)\("),DescribeCacheLists());
		}

		[TestMethod]
		public void LimitedBetaFeatures_IsReadByNoRefresh() {
			Assert.IsFalse(CacheLists.GetNames(new[] { InvalidType.AllLocal }).Contains(nameof(LimitedBetaFeatures)));
			Assert.AreEqual(0,CacheLists.GetNames(new[] { InvalidType.LimitedBetaFeature }).Count);
			StringAssert.Contains(ReadMethod("public static DataSet GetCacheDs(bool","return ds;"),"LimitedBetaFeatures.ClearCache();");
		}

		[TestMethod]
		public void GetNames_EachOnce() {
			List<string> listNames=CacheLists.GetNames(new[] { InvalidType.AllLocal,InvalidType.Defs });
			Assert.AreEqual(listNames.Distinct().Count(),listNames.Count);
			CollectionAssert.AreEqual(new[] { "Providers","Clinics" },CacheLists.GetNames(new[] { InvalidType.Providers,InvalidType.Providers,InvalidType.Schedules }));
		}
	}
}

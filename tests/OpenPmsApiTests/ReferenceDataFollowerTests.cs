// RD-1, L4 (docs/specs/api-reads.md, sections 3.3 and 15.2): the lists in memory follow the events: which list an event asks for again, how few calls many events cost, that nothing is lost while the
// lists are loaded, and what the open screens are told. Without the service: the events come from FollowedEventsApi, the lists from ListsStandIn. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class ReferenceDataFollowerTests {
		private const long USER=5;

		private sealed class Screens:IApiEventFollower {
			public readonly List<ApiEventNews> ListNews=new List<ApiEventNews>();

			public ApiAsOf? Shows => null;

			public ApiAsOf? MustHave => null;

			public void Hear(ApiEventNews apiEventNews) {
				lock(ListNews) {
					ListNews.Add(apiEventNews);
				}
			}

			public int CountRights {
				get {
					lock(ListNews) {
						return ListNews.Count(x => x.Kind==ApiEventNewsKind.Rights);
					}
				}
			}

			///<summary>The names of each time, in order.</summary>
			public List<string> GetPreferences() {
				lock(ListNews) {
					return ListNews.Where(x => x.Kind==ApiEventNewsKind.Preferences).Select(x => string.Join(",",x.Preferences.OrderBy(y => y,StringComparer.Ordinal))).ToList();
				}
			}
		}

		private sealed class Listener:IApiEventFollower {
			private readonly Action<ApiEventNews> _action;

			public Listener(Action<ApiEventNews> action) {
				_action=action;
			}

			public ApiAsOf? Shows => null;

			public ApiAsOf? MustHave => null;

			public void Hear(ApiEventNews apiEventNews) {
				_action(apiEventNews);
			}
		}

		private sealed class Rig:IDisposable {
			public readonly TimersClock Clock=new TimersClock();
			public readonly ListsStandIn StandIn=new ListsStandIn();
			public readonly ListsInMemory Lists;
			public readonly ApiEventStream Stream;
			public readonly ReferenceDataFollower Follower;
			public readonly Screens Screens=new Screens();
			public readonly List<string> ListLog=new List<string>();

			public Rig() {
				StandIn.Add("Defs",false,"definition.*");
				StandIn.Add("Sites",false,"site.*");
				StandIn.Add("Clinics",false,"clinic.*","preference.updated");
				StandIn.Add("ClinicPrefs",false,"clinicpref.*");
				StandIn.Add("Prefs",false,"preference.*");
				StandIn.Add("PrefsOfJobs",false,"preference.*");
				StandIn.Add("GroupPermissions",true,"referencedata.grouppermissions.changed");
				StandIn.Add("ProgramProperties",true,"referencedata.programproperties.changed");
				StandIn.Add("UserGroupAttaches",false,"userod.*","usergroup.*");
				StandIn.Add("UserClinics",false,"userclinic.*");
				StandIn.Add("Userods",false,"userod.*");
				StandIn.Num=100;
				Lists=StandIn.SwitchOn();
				Stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),Clock,isPosition:true,Log);
				Stream.History.NotePosition(new ApiEventPosition("series1",100,DateTimeOffset.UnixEpoch),out _);
				Stream.Follow(Screens);
				Follower=new ReferenceDataFollower(Lists,Stream,() => USER,Clock,Log);
			}

			private void Log(string line) {
				lock(ListLog) {
					ListLog.Add(line);
				}
			}

			///<summary>Everything is loaded, at a time when a next call may be made.</summary>
			public Rig Open() {
				Follower.Start();
				Lists.Load(StandIn.Kinds.Keys,isAgain:false,isBackground:false);
				StandIn.ListCalls.Clear();
				Clock.Advance(TimeSpan.FromSeconds(10));
				return this;
			}

			///<summary>A change of the list with its event.</summary>
			public void Change(string type,string name,params TableBase[] arrayRows) {
				StandIn.Set(name,arrayRows);
				Happens(StandIn.Num,type);
			}

			public void Happens(long num,string type,string series="series1") {
				ApiEvent apiEvent=new ApiEvent { EventNum=num,Type=type };
				Stream.History.Add(apiEvent,out _);
				Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,series));
			}

			public void Hear(ApiEventNews apiEventNews) {
				Follower.Hear(apiEventNews);
			}

			public string[] GetCall(int index) {
				return StandIn.ListCalls[index].Keys.OrderBy(x => x,StringComparer.Ordinal).ToArray();
			}

			///<summary>Exactly so many calls, also after the time for another.</summary>
			public void WaitForCalls(int count) {
				WaitUntil(() => StandIn.CountCalls>=count,"call "+count);
				Thread.Sleep(30);
				Assert.AreEqual(count,StandIn.CountCalls);
			}

			public void Dispose() {
				Follower.Dispose();
				Stream.Dispose();
				ListsStandIn.SwitchOff();
			}
		}

		private static void WaitUntil(Func<bool> func,string what) {
			Assert.IsTrue(SpinWait.SpinUntil(func,TimeSpan.FromSeconds(10)),"Waited for "+what+".");
		}

		private static Site MakeSite(string description) {
			return new Site { SiteNum=1,Description=description };
		}

		private static Pref MakePref(string name,string value) {
			return new Pref { PrefNum=1,PrefName=name,ValueString=value };
		}

		private static string GetSite() {
			return string.Join(",",Sites.GetDeepCopy().Select(x => x.Description));
		}

		[TestMethod]
		public void AnEvent_AsksForItsListsOnly_WithTheVersionHeld() {
			using Rig rig=new Rig();
			rig.StandIn.Set("Sites",MakeSite("North"));
			rig.Open();
			Assert.AreEqual("North",GetSite());
			string version=rig.StandIn.GetVersion("Sites");
			rig.Change("site.updated","Sites",MakeSite("South"));
			WaitUntil(() => GetSite()=="South","South");
			rig.WaitForCalls(1);
			CollectionAssert.AreEqual(new[] { "Sites" },rig.GetCall(0));
			Assert.AreEqual(version,rig.StandIn.ListCalls[0]["Sites"]);
			rig.Clock.Advance(TimeSpan.FromSeconds(5));
			rig.Happens(rig.StandIn.Num,"site.updated");//in it already
			rig.Happens(rig.StandIn.Num+1,"appointment.updated");//of no list
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForCalls(1);
		}

		///<summary>The budget of the row L4.</summary>
		[TestMethod]
		public void AHundredChangesInASecond_AreTwoCalls() {
			using Rig rig=new Rig().Open();
			for(int i=0;i<100;i++) {
				rig.Change("definition.updated","Defs",new Def { DefNum=1,ItemName="Example "+i });
				if(i==0) {
					rig.WaitForCalls(1);//the first at once
				}
				rig.Clock.Advance(TimeSpan.FromMilliseconds(9.9));
			}
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForCalls(2);
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForCalls(2);
			Assert.AreEqual("Example 99",Defs.GetDeepCopy().Values.SelectMany(x => x).Single().ItemName);
		}

		[TestMethod]
		public void SeveralLists_AreOneCall() {
			using Rig rig=new Rig().Open();
			rig.Change("site.updated","Sites",MakeSite("South"));
			rig.WaitForCalls(1);
			rig.Change("site.updated","Sites",MakeSite("West"));
			rig.Change("definition.created","Defs",new Def { DefNum=1 });
			rig.Change("clinicpref.updated","ClinicPrefs");
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForCalls(2);
			CollectionAssert.AreEqual(new[] { "ClinicPrefs","Defs","Sites" },rig.GetCall(1));
		}

		///<summary>The list was read before the change, its event comes while the answer is under way, or before it.</summary>
		[TestMethod]
		public void AnEventWhileTheListsAreLoaded_IsNotLost() {
			using Rig rig=new Rig();
			rig.StandIn.Set("Sites",MakeSite("North"));
			rig.Follower.Start();
			rig.StandIn.FuncAnswer=x => {
				rig.StandIn.FuncAnswer=null;
				rig.Change("site.updated","Sites",MakeSite("South"));
				return x;
			};
			rig.Lists.Load(rig.StandIn.Kinds.Keys,isAgain:false,isBackground:false);
			WaitUntil(() => GetSite()=="South","South");
			rig.WaitForCalls(2);
			CollectionAssert.AreEqual(new[] { "Sites" },rig.GetCall(1));
		}

		///<summary>An event before the lists are asked for is in the answer; and a list that nobody has asked for yet costs nothing.</summary>
		[TestMethod]
		public void AnEventBeforeTheListsAreAskedFor_CostsNothing() {
			using Rig rig=new Rig();
			rig.Follower.Start();
			rig.Change("site.updated","Sites",MakeSite("South"));
			rig.Clock.Advance(TimeSpan.FromSeconds(10));
			rig.WaitForCalls(0);
			Assert.AreEqual("South",GetSite());
			rig.Clock.Advance(TimeSpan.FromSeconds(10));
			rig.WaitForCalls(1);
		}

		///<summary>The whole way: a real stream from its beginning to its end.</summary>
		[TestMethod]
		public void WithTheStreamOfASignIn_UntilItEnds() {
			using Rig rig=new Rig();
			rig.Follower.Dispose();
			FollowedEventsApi followedEventsApi=new FollowedEventsApi(TimeProvider.System) { Series="series1",Num=100 };
			ApiEventStream apiEventStream=new ApiEventStream(followedEventsApi.OpenAsync,TimeProvider.System,isPosition:true,x => { });
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			ApiLists.FollowIfOn(apiEventStream,() => USER,TimeProvider.System);
			Assert.AreEqual(0,apiEventStream.CountFollowers,"Off, nothing follows.");
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
			ApiLists.FollowIfOn(apiEventStream,() => USER,TimeProvider.System);
			Assert.AreEqual(1,apiEventStream.CountFollowers);
			apiEventStream.Start(() => true);
			WaitUntil(() => followedEventsApi.GetOpened().Count==1,"the stream");
			rig.StandIn.Set("Sites",MakeSite("North"));
			followedEventsApi.Num=rig.StandIn.Num;
			Assert.AreEqual("North",GetSite());
			rig.StandIn.Set("Sites",MakeSite("South"));
			followedEventsApi.Change("site.updated");
			WaitUntil(() => GetSite()=="South","South");
			int count=rig.StandIn.CountCalls;
			apiEventStream.Dispose();
			Assert.AreEqual(0,apiEventStream.CountFollowers);
			rig.StandIn.Set("Sites",MakeSite("West"));
			followedEventsApi.Change("site.updated");
			Thread.Sleep(1200);
			Assert.AreEqual(count,rig.StandIn.CountCalls);
		}

		///<summary>The lists were loaded before the stream was open: whatever happened between is not known.</summary>
		[TestMethod]
		public void ListsFromBeforeTheStream_AreAskedForOnce() {
			using Rig rig=new Rig();
			rig.StandIn.Num=90;
			rig.Lists.Load(new[] { "Sites","Defs" },isAgain:false,isBackground:false);
			rig.StandIn.Num=100;
			rig.Follower.Start();
			rig.WaitForCalls(2);
			CollectionAssert.AreEqual(new[] { "Defs","Sites" },rig.GetCall(1));
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForCalls(2);
			//The same when the stream goes on from a later number (Gap).
			rig.StandIn.Num=200;
			rig.Stream.History.Clear();
			rig.Stream.History.NotePosition(new ApiEventPosition("series1",200,DateTimeOffset.UnixEpoch),out _);
			rig.Hear(new ApiEventNews(ApiEventNewsKind.Gap,series:"series1"));
			rig.WaitForCalls(3);
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForCalls(3);
		}

		[TestMethod]
		public void EventsLost_OrAnotherSeries_AllListsHeldAreAskedForOnce() {
			using Rig rig=new Rig().Open();
			rig.Change("site.updated","Sites",MakeSite("North"));
			rig.WaitForCalls(1);
			rig.StandIn.ListCalls.Clear();
			rig.Clock.Advance(TimeSpan.FromSeconds(5));
			rig.Hear(new ApiEventNews(ApiEventNewsKind.Lost));
			rig.WaitForCalls(1);
			Assert.AreEqual(rig.StandIn.Kinds.Count,rig.GetCall(0).Length);
			Assert.IsTrue(rig.StandIn.ListCalls[0].Values.All(x => x!=""),"With their versions: what did not change does not come again.");
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForCalls(1);
			rig.StandIn.Series="series2";
			rig.StandIn.Num=3;
			rig.StandIn.Set("Sites",MakeSite("East"));
			rig.Hear(new ApiEventNews(ApiEventNewsKind.SeriesNew,series:"series2"));
			WaitUntil(() => GetSite()=="East","East");
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForCalls(2);
			rig.StandIn.Set("Sites",MakeSite("West"));
			rig.Happens(rig.StandIn.Num,"site.updated","series2");
			WaitUntil(() => GetSite()=="West","West");
		}

		[TestMethod]
		public void SomethingUnknownChanged_AsksForTheListsItMayBe() {
			using Rig rig=new Rig().Open();
			rig.StandIn.Num=150;
			ApiEvent apiEvent=new ApiEvent { EventNum=150,Type=ApiChangedBy.TypeChangesUnknown,Types=new[] { "site.updated","patient.*" } };
			rig.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"series1"));
			rig.WaitForCalls(1);
			CollectionAssert.AreEqual(new[] { "Sites" },rig.GetCall(0));
			rig.StandIn.Num=151;
			rig.Clock.Advance(TimeSpan.FromSeconds(2));
			rig.Hear(new ApiEventNews(ApiEventNewsKind.Event,new ApiEvent { EventNum=151,Type=ApiChangedBy.TypeChangesUnknown },"series1"));
			rig.WaitForCalls(2);
			Assert.AreEqual(rig.StandIn.Kinds.Count,rig.GetCall(1).Length);
		}

		[TestMethod]
		public void AnApiThatFails_IsAskedLessAndLess_AndAtOnceWhenTheStreamIsOpenAgain() {
			using Rig rig=new Rig().Open();
			rig.StandIn.FuncAnswer=x => throw new ApiException("getReferenceData",503,"unavailable","","Not now.");
			rig.Change("site.updated","Sites",MakeSite("South"));
			rig.WaitForCalls(1);
			foreach((double seconds,int calls) in new[] { (0.9,1),(0.2,2),(1.8,2),(0.3,3),(4.7,3),(0.3,4) }) {
				rig.Clock.Advance(TimeSpan.FromSeconds(seconds));
				rig.WaitForCalls(calls);
			}
			StringAssert.Contains(rig.ListLog.Last(),"503");
			Assert.IsFalse(rig.ListLog.Last().Contains("Not now."),"A message can quote a value.");
			rig.StandIn.FuncAnswer=null;
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForCalls(4);
			rig.Hear(new ApiEventNews(ApiEventNewsKind.Connected));
			WaitUntil(() => GetSite()=="South","South");
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForCalls(5);
		}

		///<summary>An answer that is older than the event is no answer to it; it is not asked for every second.</summary>
		[TestMethod]
		public void AnAnswerThatIsBehindTheEvent_IsAskedForAgain_LessAndLess() {
			using Rig rig=new Rig().Open();
			rig.Happens(500,"site.updated");
			rig.WaitForCalls(1);
			rig.Clock.Advance(TimeSpan.FromSeconds(1.1));
			rig.WaitForCalls(2);
			rig.Clock.Advance(TimeSpan.FromSeconds(1.5));
			rig.WaitForCalls(2);
			rig.StandIn.Num=500;
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForCalls(3);
			rig.Clock.Advance(TimeSpan.FromSeconds(120));
			rig.WaitForCalls(3);
		}

		[TestMethod]
		public void OneCallAtATime_AndWhatIsLostMeanwhileIsAskedForAfterIt() {
			using Rig rig=new Rig().Open();
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			rig.StandIn.FuncAnswer=x => {
				manualResetEventSlim.Wait(TimeSpan.FromSeconds(10));
				return x;
			};
			rig.Hear(new ApiEventNews(ApiEventNewsKind.Lost));
			rig.WaitForCalls(1);
			rig.Clock.Advance(TimeSpan.FromSeconds(5));
			rig.Hear(new ApiEventNews(ApiEventNewsKind.Lost));
			rig.WaitForCalls(1);
			manualResetEventSlim.Set();
			rig.WaitForCalls(2);
			Assert.AreEqual(rig.StandIn.Kinds.Count,rig.GetCall(1).Length);
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForCalls(2);
		}

		[TestMethod]
		public void WhileNobodyUsesTheComputer_NothingIsAsked() {
			using Rig rig=new Rig().Open();
			bool isActive=false;
			rig.Stream.Start(() => Volatile.Read(ref isActive));
			rig.Change("site.updated","Sites",MakeSite("South"));
			rig.Clock.Advance(TimeSpan.FromMinutes(10));
			rig.WaitForCalls(0);
			Volatile.Write(ref isActive,true);
			rig.Hear(new ApiEventNews(ApiEventNewsKind.UserBack));
			WaitUntil(() => GetSite()=="South","South");
			rig.WaitForCalls(1);
		}

		[TestMethod]
		public void PreferencesThatChanged_AreToldByName_WhoeverReadThem() {
			using Rig rig=new Rig();
			rig.StandIn.Set("Prefs",MakePref("PracticeTitle","Example Dental"),MakePref("ShowFeatureEhr","0"),MakePref("Gone","1"));
			rig.StandIn.Set("PrefsOfJobs",MakePref("DateLastAging","2026-01-05"));
			rig.Open();
			Assert.AreEqual(0,rig.Screens.GetPreferences().Count,"Held for the first time: no screen showed another value.");
			rig.Change("preference.updated","Prefs",MakePref("PracticeTitle","Another"),MakePref("ShowFeatureEhr","0"),MakePref("IsNew","1"));
			WaitUntil(() => rig.Screens.GetPreferences().Count==1,"the names");
			Assert.AreEqual("Gone,IsNew,PracticeTitle",rig.Screens.GetPreferences()[0]);
			CollectionAssert.AreEqual(new[] { "Clinics","Prefs","PrefsOfJobs" },rig.GetCall(0));
			//A refresh on this computer comes before the event, whose lists then have not changed.
			rig.StandIn.Set("PrefsOfJobs",MakePref("DateLastAging","2026-01-06"));
			Cache.Refresh(InvalidType.Prefs);
			CollectionAssert.AreEqual(new[] { "Gone,IsNew,PracticeTitle","DateLastAging" },rig.Screens.GetPreferences());
			rig.Clock.Advance(TimeSpan.FromSeconds(5));
			rig.Happens(rig.StandIn.Num,"preference.updated");
			rig.Clock.Advance(TimeSpan.FromSeconds(5));
			Assert.AreEqual(2,rig.Screens.GetPreferences().Count);
			//What one clinic has instead.
			rig.Change("clinicpref.created","ClinicPrefs",new ClinicPref { ClinicPrefNum=1,ClinicNum=2,PrefName=PrefName.PracticeTitle,ValueString="North" });
			WaitUntil(() => rig.Screens.GetPreferences().Count==3,"the clinic's");
			Assert.AreEqual("PracticeTitle",rig.Screens.GetPreferences()[2]);
			Assert.AreEqual(0,rig.Screens.CountRights);
		}

		[TestMethod]
		public void TheUsersRightsChanged_TheListsOfTheUserAreReadAgain_ThenTheScreens() {
			using Rig rig=new Rig();
			rig.StandIn.Set("UserGroupAttaches",new UserGroupAttach { UserGroupAttachNum=1,UserNum=USER,UserGroupNum=1 });
			rig.StandIn.Set("Userods",new Userod { UserNum=USER,UserName="Pat Example" },new Userod { UserNum=6,UserName="Lee Example" });
			rig.Open();
			//Another user's group: no matter here.
			rig.Change("userod.updated","UserGroupAttaches",new UserGroupAttach { UserGroupAttachNum=1,UserNum=USER,UserGroupNum=1 },new UserGroupAttach { UserGroupAttachNum=2,UserNum=6,UserGroupNum=2 });
			rig.WaitForCalls(1);
			CollectionAssert.AreEqual(new[] { "UserGroupAttaches","Userods" },rig.GetCall(0));
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForCalls(1);
			Assert.AreEqual(0,rig.Screens.CountRights);
			//The signed-in user's: no event says that the list of permissions is another one now.
			rig.StandIn.Set("GroupPermissions",new GroupPermission { GroupPermNum=1,UserGroupNum=2,PermType=EnumPermType.Setup });
			rig.Change("userod.updated","UserGroupAttaches",new UserGroupAttach { UserGroupAttachNum=1,UserNum=USER,UserGroupNum=2 });
			rig.WaitForCalls(2);
			Assert.AreEqual(0,rig.Screens.CountRights,"Not before the lists are here.");
			int countAtRights=-1;
			rig.Stream.Follow(new Listener(x => {
				if(x.Kind==ApiEventNewsKind.Rights) {
					countAtRights=GroupPermissions.GetWhere(y => true).Count;
				}
			}));
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForCalls(3);
			CollectionAssert.AreEqual(new[] { "GroupPermissions","ProgramProperties" },rig.GetCall(2));
			WaitUntil(() => rig.Screens.CountRights==1,"the screens told");
			WaitUntil(() => countAtRights>=0,"the listener told");
			Assert.AreEqual(1,countAtRights,"The new permissions are in the cache when the screens are told.");
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForCalls(3);
			Assert.AreEqual(1,rig.Screens.CountRights,"Once for one change.");
		}

		///<summary>A permission of one of the user's groups; and the API does not answer when the rest is read again.</summary>
		[TestMethod]
		public void APermissionChanged_TheScreensAreTold_WhenTheListsCouldBeRead() {
			using Rig rig=new Rig().Open();
			int countCalls=0;
			rig.StandIn.FuncAnswer=x => ++countCalls==2 ? throw new ApiException("getReferenceData",503,"unavailable","","Not now.") : x;
			rig.Change("referencedata.grouppermissions.changed","GroupPermissions",new GroupPermission { GroupPermNum=1,UserGroupNum=2,PermType=EnumPermType.Setup });
			rig.WaitForCalls(1);
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForCalls(2);
			Assert.AreEqual(0,rig.Screens.CountRights);
			rig.Clock.Advance(TimeSpan.FromSeconds(1.5));
			rig.WaitForCalls(3);
			WaitUntil(() => rig.Screens.CountRights==1,"the screens told");
		}
	}
}

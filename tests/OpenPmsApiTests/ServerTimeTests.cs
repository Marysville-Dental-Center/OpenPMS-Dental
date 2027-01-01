// READS-RD9 (docs/port-notes/READS-RD9.md, section 1): the server's time in place of the database's: from every answer, gone on by the running time; and the
// server's day, by which the date limits go. Against the fake API; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ServerTimeTests {
		private static readonly DateTimeOffset _noon=new DateTimeOffset(2031,6,15,19,0,0,TimeSpan.Zero);//noon of the practice
		private readonly TimersClock _timersClock=new TimersClock();
		private ApiServerClock _apiServerClock=null!;
		private int _countAsked;

		[TestInitialize]
		public void TestInitialize() {
			_apiServerClock=new ApiServerClock(_timersClock);
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			ServerNow.Override=(_apiServerClock,() => {
				_countAsked++;
				return _noon.AddMilliseconds(250);
			});
		}

		[TestCleanup]
		public void TestCleanup() {
			ServerNow.Override=null;
			ServerNow.OverrideDatabase=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
		}

		[TestMethod]
		public void TheClock_GoesOnByTheRunningTime_AndASlowAnswerDoesNotSetItBack() {
			Assert.IsNull(_apiServerClock.GetNow());
			_apiServerClock.Note(_noon);
			_timersClock.Advance(TimeSpan.FromMinutes(3));
			Assert.AreEqual(_noon.AddMinutes(3),_apiServerClock.GetNow());
			_apiServerClock.Note(_noon.AddMinutes(1));//two minutes on its way
			Assert.AreEqual(_noon.AddMinutes(3),_apiServerClock.GetNow());
			_apiServerClock.Note(_noon.AddMinutes(4));
			Assert.AreEqual(_noon.AddMinutes(4),_apiServerClock.GetNow());
			_timersClock.Advance(ApiServerClock.AgeMax);
			_apiServerClock.Note(_noon);//the server's clock was corrected
			Assert.AreEqual(_noon,_apiServerClock.GetNow());
		}

		[TestMethod]
		public void AnAnswer_SaysItInItsHeaderAndItsBody_AReplayedOneOnlyInItsHeader() {
			_apiServerClock.NoteAnswer(null,new JsonObject { ["Items"]=new JsonArray() },isReplayed:false);
			_apiServerClock.NoteAnswer(null,new SystemBackupStatus { ServerDateTime=_noon },isReplayed:true);
			Assert.IsNull(_apiServerClock.GetNow());
			_apiServerClock.NoteAnswer(_noon,null,isReplayed:false);
			Assert.AreEqual(_noon,_apiServerClock.GetNow());
			_apiServerClock.NoteAnswer(_noon,JsonNode.Parse("{\"ServerDateTime\":\"2031-06-15T19:00:00.400Z\"}"),isReplayed:false);
			Assert.AreEqual(_noon.AddMilliseconds(400),_apiServerClock.GetNow());
			_apiServerClock.NoteAnswer(null,new SystemBackupStatus { ServerDateTime=_noon.AddSeconds(1) },isReplayed:false);
			Assert.AreEqual(_noon.AddSeconds(1),_apiServerClock.GetNow());
		}

		///<summary>Through the transport: whatever is asked, its answer sets the clock.</summary>
		[TestMethod]
		public void EveryCall_SetsTheClock() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			FakeSetupListsApi fakeSetupListsApi=new FakeSetupListsApi();
			fakeApiServer.SetupLists=fakeSetupListsApi;
			fakeSetupListsApi.Serve(ApiOperations.GetServerInfo,call => new JsonObject { ["ServerDateTime"]="2031-06-15T19:00:00Z" });
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>(),apiServerClock:_apiServerClock);
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			apiSession.Send<JsonObject>(new ApiCall(ApiOperations.GetServerInfo));
			Assert.AreEqual(_noon,_apiServerClock.GetNow());
		}

		[TestMethod]
		public void TheDatabasesTime_IsTheServers_AskedOnlyWhileNothingIsKnown() {
			Assert.AreEqual(new DateTime(2031,6,15,12,0,0),MiscData.GetNowDateTime());
			_timersClock.Advance(TimeSpan.FromHours(1));
			Assert.AreEqual(new DateTime(2031,6,15,13,0,0),MiscData.GetNowDateTime(),"On the practice's clock, to the second");
			Assert.AreEqual(1,_countAsked);
			TimeSpan timeSpan=MiscData.GetNowDateTimeWithMilli()-new DateTime(2031,6,15,12,0,0,250);
			Assert.IsTrue(timeSpan>=TimeSpan.Zero && timeSpan<TimeSpan.FromSeconds(5),timeSpan.ToString());
			Assert.AreEqual(2,_countAsked);
			ServerNow.Override=(new ApiServerClock(_timersClock),() => throw new ApiConfigurationException("Away."));
			Assert.Throws<ApiException>(() => MiscData.GetNowDateTime(),"Nothing takes its place.");
		}

		///<summary>After the computer slept the running time says nothing, and the server may be away: a punch has its time all the same, by this computer's clock.</summary>
		[TestMethod]
		public void AfterTheComputerSlept_APunchHasItsTime_WithoutAsking() {
			using PrefsFilled prefsFilled=new PrefsFilled();
			_apiServerClock.Note(_noon);
			_timersClock.Advance(TimeSpan.FromHours(14));
			ServerNow.ComputerWoke();
			Assert.IsNull(_apiServerClock.GetNow());
			Assert.AreEqual(new DateTime(2031,6,16,2,0,0),ClockEvents.GetNowForPunch());
			Assert.AreEqual(0,_countAsked);
			_apiServerClock.Note(_noon.AddHours(15));
			Assert.AreEqual(new DateTime(2031,6,16,3,0,0),ClockEvents.GetNowForPunch(),"What the server said comes first.");
		}

		///<summary>The first look at a date limit after the computer slept asked the server on the window's thread, and said that it is away while it was not reached yet.</summary>
		[TestMethod]
		public void AfterTheComputerSlept_ADateLimit_IsKnownWithoutAsking() {
			using SecurityKit securityKit=new SecurityKit();
			SetLock(days:3);
			SecurityKit.SetGrants(new GroupPermission { GroupPermNum=1,UserGroupNum=SecurityKit.GroupMine,PermType=EnumPermType.AdjustmentEdit,NewerDays=9 });
			_apiServerClock.Note(_noon);
			_timersClock.Advance(TimeSpan.FromHours(14));//past the practice's midnight
			ServerNow.ComputerWoke();
			Assert.IsTrue(Security.IsAuthorized(EnumPermType.AdjustmentEdit,new DateTime(2031,6,14),suppressMessage:true));
			Assert.IsFalse(Security.IsAuthorized(EnumPermType.AdjustmentEdit,new DateTime(2031,6,13),suppressMessage:true));
			Assert.AreEqual(0,_countAsked);
		}

		///<summary>Without the API: a window that looks at the limits hundreds of times asks the database once, and again after ten minutes or when the computer slept.</summary>
		[TestMethod]
		public void WithoutTheApi_TheDatabaseIsAskedOnce_ForManyLooks() {
			ServerNow.Override=null;
			using SecurityKit securityKit=new SecurityKit();
			int countTrips=0;
			DateTime dateTimeDatabase=new DateTime(2031,6,15,23,55,0);
			ServerNow.OverrideDatabase=(_apiServerClock,() => {
				countTrips++;
				return dateTimeDatabase;
			});
			SecurityKit.SetGrants(new GroupPermission { GroupPermNum=1,UserGroupNum=SecurityKit.GroupMine,PermType=EnumPermType.AdjustmentEdit,NewerDays=9 });
			SetLock(days:3);
			bool IsAuthorized(DateTime date) => Security.IsAuthorized(EnumPermType.AdjustmentEdit,date,suppressMessage:true);
			for(int i=0;i<300;i++) {
				Assert.IsTrue(IsAuthorized(new DateTime(2031,6,13)));
				Assert.IsFalse(IsAuthorized(new DateTime(2031,6,12)));
			}
			Assert.AreEqual(1,countTrips);
			_timersClock.Advance(TimeSpan.FromMinutes(6));
			Assert.IsFalse(IsAuthorized(new DateTime(2031,6,13)),"Past midnight, without another question");
			Assert.AreEqual(1,countTrips);
			_timersClock.Advance(TimeSpan.FromMinutes(5));
			dateTimeDatabase=new DateTime(2031,6,16,0,6,0);
			Assert.IsFalse(IsAuthorized(new DateTime(2031,6,13)));
			Assert.AreEqual(2,countTrips,"After ten minutes");
			ServerNow.ComputerWoke();
			dateTimeDatabase=new DateTime(2031,6,17,8,0,0);
			Assert.IsFalse(IsAuthorized(new DateTime(2031,6,14)));
			Assert.AreEqual(3,countTrips,"The computer slept");
		}

		///<summary>All that the lock goes by; the kit puts it back.</summary>
		private static void SetLock(int days) {
			SecurityKit.SetPref(PrefName.SecurityLockDate,"");
			SecurityKit.SetPref(PrefName.SecurityLockDays,days.ToString(System.Globalization.CultureInfo.InvariantCulture));
			SecurityKit.SetPref(PrefName.SecurityLockIncludesAdmin,"1");
		}

		///<summary>A lock that another test left is no part of this one, and this one leaves none.</summary>
		[TestMethod]
		public void TheLock_IsPutBack() {
			using PrefsFilled prefsFilled=new PrefsFilled();
			string valueWas=PrefC.GetRawFilled(nameof(PrefName.SecurityLockDays),"");
			using(SecurityKit securityKit=new SecurityKit()) {
				SetLock(days:3);
				SetLock(days:4);
				Assert.AreEqual("4",PrefC.GetRawFilled(nameof(PrefName.SecurityLockDays),""));
			}
			Assert.AreEqual(valueWas,PrefC.GetRawFilled(nameof(PrefName.SecurityLockDays),""));
		}

		///<summary>The permission's days and the lock's go by the server's date, here one that is years from today.</summary>
		[TestMethod]
		public void TheDateLimits_GoByTheServersDay() {
			using SecurityKit securityKit=new SecurityKit();
			SetLock(days:0);//whatever a test before this one left
			_apiServerClock.Note(_noon);
			SecurityKit.SetGrants(new GroupPermission { GroupPermNum=1,UserGroupNum=SecurityKit.GroupMine,PermType=EnumPermType.AdjustmentEdit,NewerDays=5 });
			bool IsAuthorized(DateTime date) => Security.IsAuthorized(EnumPermType.AdjustmentEdit,date,suppressMessage:true);
			Assert.IsTrue(IsAuthorized(new DateTime(2031,6,12)));
			Assert.IsFalse(IsAuthorized(new DateTime(2031,6,8)));
			Assert.IsFalse(IsAuthorized(DateTime.Today),"Long ago for the server");
			SetLock(days:3);
			Assert.IsTrue(IsAuthorized(new DateTime(2031,6,13)));
			Assert.IsFalse(IsAuthorized(new DateTime(2031,6,12)));
			Assert.IsTrue(Security.IsGlobalDateLock(EnumPermType.AdjustmentEdit,DateTime.Today,suppressMsgBox:true));
			_timersClock.Advance(TimeSpan.FromHours(13));//past the practice's midnight, with no answer meanwhile
			Assert.IsFalse(IsAuthorized(new DateTime(2031,6,13)));
		}
	}
}

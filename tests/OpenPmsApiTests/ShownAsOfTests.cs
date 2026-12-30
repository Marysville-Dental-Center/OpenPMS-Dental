// READS-ASOF (docs/port-notes/READS-ASOF.md; docs/specs/api-reads.md, section 6.1): "What you see is as of 10:42 AM": until when a screen is known to be right, when the line across the main window says so and
// when no longer, and that all seven modules are asked. Without a window; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class ShownAsOfTests {
		private static readonly DateTimeOffset _dateTimeRight=new DateTimeOffset(2026,12,11,10,42,0,TimeSpan.Zero);

		///<summary>An open screen on a stream that is open, the watch of the main window, and a clock that the test moves.</summary>
		private sealed class Rig:IDisposable {
			public readonly TimersClock Clock=new TimersClock();
			public readonly FollowedEventsApi Api;
			public readonly ApiEventStream Stream;
			public readonly ApiStreamWatch Watch;
			public readonly ApiScreenRefresh<string> Screen;
			public int CountChanged;
			public int CountReadsFailed;
			public volatile bool IsReadDown;
			private int _seconds;

			public Rig() {
				Api=new FollowedEventsApi(Clock) { Num=100 };
				Stream=new ApiEventStream(Api.OpenAsync,Clock,true,x => { });
				Watch=new ApiStreamWatch(Stream,Clock,() => Interlocked.Increment(ref CountChanged));
				Stream.Start(() => true);
				WaitUntil(() => Stream.IsConnected,"open");
				Screen=new ApiScreenRefresh<string>(new ApiScreenDescription("a screen",new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"patient.*") }),new ApiScreenScope(),TimeZoneInfo.Utc),
					ReadAsync,x => { },x => x(),Stream,Clock,x => { });
				Screen.Start();
				WaitUntil(() => Screen.ShownAsOf!=null && !Screen.Freshness.IsOutOfDate,"the first answer");
			}

			private async System.Threading.Tasks.Task<ApiScreenAnswer<string>?> ReadAsync(ApiScreenQuestion apiScreenQuestion,CancellationToken cancellationToken) {
				await Task.Yield();
				if(IsReadDown) {
					Interlocked.Increment(ref CountReadsFailed);
					throw new ApiException("getExample",503,"","","Not now.");
				}
				return new ApiScreenAnswer<string>(new ApiAsOf(Api.Series,Api.Num),"at "+Api.Num,new long[] { 7 });
			}

			public DateTimeOffset AsOf => Screen.ShownAsOf!.Value.DateTime;

			public (string Text,bool HasRefresh) Notice => Watch.GetNotice(new[] { Screen.ShownAsOf!.Value });

			///<summary>A second passes, with the stream's sign of life every fifth while it is open.</summary>
			public void PassASecond() {
				Clock.Advance(TimeSpan.FromSeconds(1));
				if(++_seconds%5==0 && !Api.IsAway) {
					Api.SendPosition();
				}
				Thread.Sleep(10);
			}

			public void PassUntil(Func<bool> func,string what) {
				for(int i=0;i<200 && !func();i++) {
					PassASecond();
				}
				Assert.IsTrue(func(),"Not within 200 seconds: "+what);
			}

			public void Dispose() {
				Screen.Dispose();
				Watch.Dispose();
				Stream.Dispose();
			}
		}

		private static void WaitUntil(Func<bool> func,string what) {
			ApiEventsFollowedTests.WaitUntil(func,what);
		}

		private static string Plain(string text) {
			return text.Replace('\u202F',' ');
		}

		#region Until when
		[TestMethod]
		public void AScreen_IsRight_UntilTheLastSignOfLife_AndNoLongerThanSomethingIsMissing() {
			TimersClock timersClock=new TimersClock();
			ApiFreshness apiFreshness=new ApiFreshness(timersClock);
			ApiAsOf At(long num) {
				return new ApiAsOf("s1",num);
			}
			Assert.IsNull(apiFreshness.ShownAsOf);
			apiFreshness.Take(apiFreshness.TryBeginRead()!,At(100),() => { });
			DateTimeOffset dateTimeShown=timersClock.GetLocalNow();
			Assert.AreEqual(dateTimeShown,apiFreshness.ShownAsOf!.Value.DateTime);
			timersClock.Advance(TimeSpan.FromMinutes(42));
			Assert.AreEqual(dateTimeShown,apiFreshness.ShownAsOf.Value.DateTime);
			apiFreshness.NoteUpToNow();
			DateTimeOffset dateTimeRight=timersClock.GetLocalNow();
			Assert.AreEqual(dateTimeRight,apiFreshness.ShownAsOf.Value.DateTime,"Nothing was missing, so what was read 42 minutes ago is right now.");
			//Something changed, and it cannot be read
			apiFreshness.NoteEvent(At(101));
			timersClock.Advance(TimeSpan.FromSeconds(5));
			apiFreshness.NoteUpToNow();
			Assert.AreEqual(dateTimeRight,apiFreshness.ShownAsOf.Value.DateTime);
			apiFreshness.ReadFailed(apiFreshness.TryBeginRead()!);
			Assert.IsFalse(apiFreshness.ShownAsOf.Value.IsUnanswered,"One question that failed is told nobody.");
			timersClock.Advance(ApiStreamWatch.TellAfter);
			Assert.IsTrue(apiFreshness.ShownAsOf.Value.IsUnanswered);
			Assert.AreEqual(dateTimeRight,apiFreshness.ShownAsOf.Value.DateTime);
			//"Unchanged" is an answer too
			apiFreshness.TakeUnchanged(apiFreshness.TryBeginRead()!,At(101));
			Assert.AreEqual(timersClock.GetLocalNow(),apiFreshness.ShownAsOf.Value.DateTime);
			Assert.IsFalse(apiFreshness.ShownAsOf.Value.IsUnanswered);
		}

		[TestMethod]
		public void WhileTheApiIsAway_TheLineSaysUntilWhen_AndGoesWithTheFirstAnswer() {
			using Rig rig=new Rig();
			Assert.AreEqual(("",false),rig.Notice);
			rig.Clock.Advance(TimeSpan.FromSeconds(5));
			DateTimeOffset dateTimeRight=rig.Clock.GetLocalNow();
			rig.Api.SendPosition();
			WaitUntil(() => rig.AsOf==dateTimeRight,"the sign of life");
			rig.IsReadDown=true;
			rig.Api.IsAway=true;
			rig.Api.End(isError:true);
			rig.PassUntil(() => rig.Notice.Text!="","said");
			Assert.AreEqual((ApiStreamWatch.GetNoticeLostAsOf(dateTimeRight,rig.Clock.GetLocalNow()),true),rig.Notice);
			//Refresh brings nothing, and what is shown is no older for it
			rig.Screen.Refresh();
			rig.PassUntil(() => rig.Screen.ShownAsOf!.Value.IsUnanswered,"asked in vain");
			Assert.AreEqual((ApiStreamWatch.GetNoticeLostAsOf(dateTimeRight,rig.Clock.GetLocalNow()),true),rig.Notice);
			int countChanged=Volatile.Read(ref rig.CountChanged);
			rig.IsReadDown=false;
			rig.Api.IsAway=false;
			rig.PassUntil(() => rig.Notice.Text=="","gone");
			Assert.IsTrue(rig.AsOf>dateTimeRight);
			Assert.IsTrue(Volatile.Read(ref rig.CountChanged)>countChanged,"The window is told.");
		}

		///<summary>Only the stream is lost, and Refresh brings the screen: it is right until then.</summary>
		[TestMethod]
		public void AnAnswerWhileTheStreamIsAway_MovesTheTime_AndTheWindowIsTold() {
			using Rig rig=new Rig();
			rig.Api.IsAway=true;
			rig.Api.End(isError:true);
			rig.PassUntil(() => rig.Notice.Text!="","said");
			int countChanged=Volatile.Read(ref rig.CountChanged);
			DateTimeOffset dateTimeBefore=rig.AsOf;
			rig.Screen.Refresh();
			WaitUntil(() => rig.AsOf>dateTimeBefore,"the answer");
			WaitUntil(() => Volatile.Read(ref rig.CountChanged)>countChanged,"told");
			Assert.AreEqual(ApiStreamWatch.GetNoticeLostAsOf(rig.Clock.GetLocalNow(),rig.Clock.GetLocalNow()),rig.Notice.Text);
		}

		///<summary>The stream is open and says that something changed, but the screen cannot be read.</summary>
		[TestMethod]
		public void AScreenThatCannotBeRead_IsSaid_ButNotOneQuestionThatFailed() {
			using Rig rig=new Rig();
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.IsReadDown=true;
			rig.Api.Change("patient.updated",patNum:7);
			WaitUntil(() => Volatile.Read(ref rig.CountReadsFailed)==1,"one that failed");
			rig.IsReadDown=false;
			for(int i=0;i<10;i++) {
				rig.PassASecond();
				Assert.AreEqual("",rig.Notice.Text);
			}
			Assert.AreEqual(0,Volatile.Read(ref rig.CountChanged));
			DateTimeOffset dateTimeRight=rig.AsOf;
			rig.IsReadDown=true;
			rig.Api.Change("patient.updated",patNum:7);
			rig.PassUntil(() => rig.Notice.Text!="","said");
			Assert.IsTrue(rig.Stream.IsConnected);
			Assert.AreEqual((ApiStreamWatch.GetNoticeUnanswered(rig.AsOf,rig.Clock.GetLocalNow()),true),rig.Notice);
			Assert.IsTrue(rig.AsOf-dateTimeRight<=TimeSpan.FromSeconds(5),"No later than the change.");
			rig.PassUntil(() => Volatile.Read(ref rig.CountChanged)>0,"told, with the next question that fails");
			Assert.AreEqual(1,Volatile.Read(ref rig.CountChanged));
			rig.IsReadDown=false;
			rig.PassUntil(() => rig.Notice.Text=="","gone");
			WaitUntil(() => Volatile.Read(ref rig.CountChanged)==2,"told that it is gone");
			//Closed, or another patient: the line speaks of it no longer
			rig.IsReadDown=true;
			rig.Api.Change("patient.updated",patNum:7);
			rig.PassUntil(() => Volatile.Read(ref rig.CountChanged)==3,"said again");
			rig.Screen.Dispose();
			Assert.AreEqual(4,Volatile.Read(ref rig.CountChanged));
		}
		#endregion Until when

		#region The words
		[TestMethod]
		public void TheWords_HaveTheTime_AndTheDayWhenItIsNotTodays() {
			CultureInfo cultureInfoWas=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=new CultureInfo("en-US");
			try {
				Assert.AreEqual("What you see is as of 10:42 AM. Changes made on other computers since then may not show by themselves. Open PMS is reconnecting.",
					Plain(ApiStreamWatch.GetNoticeLostAsOf(_dateTimeRight,_dateTimeRight.AddHours(1))));
				Assert.AreEqual("What you see is as of 10:42 AM. It could not be read again since. Open PMS keeps trying.",Plain(ApiStreamWatch.GetNoticeUnanswered(_dateTimeRight,_dateTimeRight.AddHours(1))));
				StringAssert.StartsWith(Plain(ApiStreamWatch.GetNoticeLostAsOf(_dateTimeRight,_dateTimeRight.AddDays(1))),"What you see is as of 12/11/2026 10:42 AM.");
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfoWas;
			}
		}

		///<summary>Two modules can be on the screen: the line has the oldest of those that it speaks of. A session that has ended says only that.</summary>
		[TestMethod]
		public void OfTwoModules_TheOldestCounts_AndAnEndedSessionSaysOnlyThat() {
			TimersClock timersClock=new TimersClock();
			DateTimeOffset dateTimeNow=timersClock.GetLocalNow();
			ApiShownAsOf[] arrayShown=new[] { new ApiShownAsOf(dateTimeNow.AddMinutes(-3),false),new ApiShownAsOf(dateTimeNow.AddMinutes(-1),true),new ApiShownAsOf(dateTimeNow.AddMinutes(-2),true) };
			using ApiEventStream apiEventStream=new ApiEventStream((x,cancellationToken) => throw new ApiException("streamEvents",401,"session_ended","",ApiSession.MessageEnded),timersClock,isPosition:true,x => { });
			ApiStreamWatch apiStreamWatch=new ApiStreamWatch(apiEventStream,timersClock,() => { });
			Assert.AreEqual(("",false),apiStreamWatch.GetNotice(new[] { arrayShown[0] }));
			Assert.AreEqual((ApiStreamWatch.GetNoticeUnanswered(dateTimeNow.AddMinutes(-2),dateTimeNow),true),apiStreamWatch.GetNotice(arrayShown));
			apiEventStream.Start(() => true);
			WaitUntil(() => apiStreamWatch.Line==ApiSession.MessageEnded,"ended");
			Assert.AreEqual((ApiSession.MessageEnded,false),apiStreamWatch.GetNotice(arrayShown));
			apiStreamWatch.Dispose();
			Assert.AreEqual(("",false),apiStreamWatch.GetNotice(arrayShown),"after the log-off");
		}
		#endregion The words

		#region The modules
		///<summary>All seven, by the main window's own code; it says nothing when it has no watch, as in a build that reads nothing through the API.</summary>
		[TestMethod]
		public void TheMainWindow_AsksAllSevenModules_AndAgainWhenAnotherIsShown() {
			string events=File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"OpenPmsDental","Main Modules","FormOpenDentalEvents.cs"));
			foreach(Type type in new[] { typeof(ControlAppt),typeof(ControlFamily),typeof(ControlAccount),typeof(ControlTreat),typeof(ControlChart),typeof(ControlImages),typeof(ControlManage) }) {
				string field="c"+type.Name.Substring(1);
				Assert.AreEqual(typeof(ApiShownAsOf?),type.GetProperty("ShownAsOf")?.PropertyType,type.Name);
				StringAssert.Contains(events,field+".Visible ? "+field+".ShownAsOf : null",type.Name);
			}
			StringAssert.Contains(events,"_apiStreamWatch?.GetNotice(GetModulesAsOf())??(\"\",false)");
			string main=File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"OpenPmsDental","Main Modules","FormOpenDental.cs"));
			int indexSelected=main.IndexOf("private void SetModuleSelected(bool menuBarClicked){",StringComparison.Ordinal);
			StringAssert.Contains(main.Substring(indexSelected,main.IndexOf("private void SetModuleSelectedCore",StringComparison.Ordinal)-indexSelected),"ShowNoticeLineOfModule();");
		}

		///<summary>Manage refreshes its employees after each punch, which works while the API is away.</summary>
		[TestMethod]
		public void Manage_KeepsItsEmployees_WhenTheyCannotBeReadAgain() {
			ListsStandIn listsStandIn=ListsStandIn.MakeWithAll();
			listsStandIn.Set(nameof(Employees),new Employee { EmployeeNum=1,FName="Sample",LName="Example",ClockStatus="Working" });
			ControlManage controlManage=(ControlManage)RuntimeHelpers.GetUninitializedObject(typeof(ControlManage));
			MethodInfo methodInfoRefresh=typeof(ControlManage).GetMethod("RefreshEmployees",BindingFlags.Instance|BindingFlags.NonPublic)!;
			listsStandIn.SwitchOn();
			try {
				methodInfoRefresh.Invoke(controlManage,null);
				DateTimeOffset dateTimeRight=controlManage.ShownAsOf!.Value.DateTime;
				Assert.AreEqual(1,Employees.GetDeepCopy(true).Count);
				listsStandIn.FuncAnswer=x => throw new ApiException("getReferenceData",503,"","","Not now.");
				methodInfoRefresh.Invoke(controlManage,null);
				Assert.AreEqual("Working",Employees.GetDeepCopy(true)[0].ClockStatus);
				Assert.AreEqual(dateTimeRight,controlManage.ShownAsOf!.Value.DateTime);
			}
			finally {
				ListsStandIn.SwitchOff();
				GC.SuppressFinalize(controlManage);//it never was a control
			}
			Assert.IsNull(controlManage.ShownAsOf,"read from the database");
		}
		#endregion The modules
	}
}

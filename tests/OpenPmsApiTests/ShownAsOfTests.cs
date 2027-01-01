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
			public volatile bool IsReadHeld;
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
				while(IsReadHeld) {
					await Task.Delay(5,cancellationToken);
				}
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

		///<summary>An outage of eight seconds: the first question failed after four, the next one was still waiting, and the line was drawn because the stream was back. The screen had told nobody, so nobody heard of its
		///answer, and the line stayed.</summary>
		[TestMethod]
		public void TheLine_DrawnForAnotherReason_GoesWithTheAnswerToo() {
			using Rig rig=new Rig();
			rig.Clock.Advance(TimeSpan.FromSeconds(1));//an event asks again no sooner after the question before
			rig.IsReadDown=true;
			rig.Api.Change("patient.updated",patNum:7);
			WaitUntil(() => Volatile.Read(ref rig.CountReadsFailed)==1,"one that failed");
			rig.IsReadHeld=true;
			rig.IsReadDown=false;
			for(int i=0;i<7;i++) {
				rig.PassASecond();
			}
			Assert.AreEqual(0,Volatile.Read(ref rig.CountChanged),"The screen has told nothing.");
			Assert.AreEqual((ApiStreamWatch.GetNoticeUnanswered(rig.AsOf,rig.Clock.GetLocalNow()),true),rig.Notice,"Whoever asks is given it.");
			rig.IsReadHeld=false;
			WaitUntil(() => Volatile.Read(ref rig.CountChanged)==1,"told that it is gone");
			Assert.AreEqual(("",false),rig.Notice);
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
		///<summary>A window beside the module saves, and the service goes away before the module is read: the old rows stood there without a word for five seconds, and what was saved could be entered once more.</summary>
		[TestMethod]
		public void ASaveOfThisComputer_ThatIsNotShown_IsSaidAtOnceWhenTheReadingFails_AndGoesWithTheAnswer() {
			using Rig rig=new Rig();
			rig.IsReadDown=true;
			ApiSaveScope.NoteSaved(rig.Screen,true);
			WaitUntil(() => Volatile.Read(ref rig.CountReadsFailed)>0 && rig.Notice.Text!="","said without any time passing");
			Assert.AreEqual((ApiStreamWatch.GetNoticeOwnSave(),true),rig.Notice);
			WaitUntil(() => Volatile.Read(ref rig.CountChanged)==1,"the window is told");
			rig.Api.IsAway=true;
			rig.Api.End(isError:true);
			for(int i=0;i<8;i++) {
				rig.PassASecond();
			}
			Assert.AreEqual(ApiStreamWatch.GetNoticeOwnSave(),rig.Notice.Text,"Also once the stream is known to be lost: this is what matters most.");
			rig.IsReadDown=false;
			rig.Api.IsAway=false;
			rig.PassUntil(() => rig.Notice.Text=="","gone");
			Assert.IsFalse(rig.Screen.ShownAsOf!.Value.IsOwnSaveMissing);
		}

		///<summary>Edit Claim after Cancel, or Lab Case and Perio at any time: they may have saved. The module is asked, but nobody reads that something is stored, for perhaps nothing is.</summary>
		[TestMethod]
		public void AWindowThatMayHaveSaved_IsAskedFor_ButNothingIsSaidOfASave() {
			using Rig rig=new Rig();
			rig.IsReadDown=true;
			ApiSaveScope.NoteSaved(rig.Screen,false);
			Assert.IsFalse(rig.Screen.Freshness.IsOutOfDate);
			ApiSaveScope.NoteSaved(rig.Screen,null);
			WaitUntil(() => Volatile.Read(ref rig.CountReadsFailed)>0,"asked for at once");
			for(int i=0;i<3;i++) {
				rig.PassASecond();
			}
			Assert.IsFalse(rig.Screen.ShownAsOf!.Value.IsOwnSaveMissing);
			Assert.AreNotEqual(ApiStreamWatch.GetNoticeOwnSave(),rig.Notice.Text);
		}

		///<summary>An answer in the usual time says nothing, and the module is asked for without an event. One that takes longer is said after a while.</summary>
		[TestMethod]
		public void ASaveOfThisComputer_IsAskedForAtOnce_AndSaidOnlyWhenTheAnswerTakesLonger() {
			TimersClock timersClock=new TimersClock();
			ApiFreshness apiFreshness=new ApiFreshness(timersClock);
			ApiAsOf At(long num) {
				return new ApiAsOf("s1",num);
			}
			apiFreshness.Take(apiFreshness.TryBeginRead()!,At(100),() => { });
			ApiFreshnessCall callBefore=apiFreshness.BeginSave(isScreenNamed:false);
			apiFreshness.SaveAnswered(callBefore,null);
			ApiFreshnessCall? call=apiFreshness.TryBeginRead();
			Assert.IsNotNull(call,"At once, and without an event.");
			Assert.IsFalse(apiFreshness.ShownAsOf!.Value.IsOwnSaveMissing);
			timersClock.Advance(ApiStreamWatch.TellOwnSaveAfter);
			Assert.IsTrue(apiFreshness.ShownAsOf.Value.IsOwnSaveMissing);
			Assert.IsFalse(apiFreshness.ShownAsOf.Value.IsUnanswered);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,apiFreshness.Take(call!,At(100),() => { }));
			Assert.IsFalse(apiFreshness.ShownAsOf.Value.IsOwnSaveMissing);
			//An OK with several saves: the last one asks, and the time begins with it
			ApiFreshnessCall callFirst=apiFreshness.BeginSave(isScreenNamed:true);
			ApiFreshnessCall callLast=apiFreshness.BeginSave(isScreenNamed:true);
			apiFreshness.SaveDone(callFirst,null,isScreenHere:false);
			timersClock.Advance(TimeSpan.FromSeconds(30));
			Assert.IsFalse(apiFreshness.ShownAsOf.Value.IsOwnSaveMissing);
			apiFreshness.SaveAnswered(callFirst,null);
			apiFreshness.SaveAnswered(callLast,null);
			Assert.IsFalse(apiFreshness.ShownAsOf.Value.IsOwnSaveMissing);
			timersClock.Advance(ApiStreamWatch.TellOwnSaveAfter);
			Assert.IsTrue(apiFreshness.ShownAsOf.Value.IsOwnSaveMissing);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,apiFreshness.Take(apiFreshness.TryBeginRead()!,At(100),() => { }));
			Assert.IsFalse(apiFreshness.ShownAsOf.Value.IsOwnSaveMissing);
			//Its answer is here, and only the drawing waits, for example under a dialog
			ApiFreshnessCall callHere=apiFreshness.BeginSave(isScreenNamed:true);
			apiFreshness.SaveDone(callHere,At(101),isScreenHere:true);
			timersClock.Advance(TimeSpan.FromSeconds(30));
			Assert.IsFalse(apiFreshness.ShownAsOf.Value.IsOwnSaveMissing);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,apiFreshness.SaveBrought(callHere,At(101),At(101),() => { }));
			Assert.IsFalse(apiFreshness.IsOutOfDate);
		}

		///<summary>Edit an appointment beside the program, go to another module, save, come back: nothing was asked for the hidden schedule, and its time begins when it is seen again.</summary>
		[TestMethod]
		public void AHiddenModule_ThatIsShownAgain_SaysNothingOfASaveBeforeItHadItsTime() {
			using Rig rig=new Rig();
			rig.Screen.IsPaused=true;
			ApiSaveScope.NoteSaved(rig.Screen,true);
			for(int i=0;i<5;i++) {
				rig.PassASecond();
			}
			rig.IsReadHeld=true;
			rig.Screen.IsPaused=false;
			Assert.IsFalse(rig.Screen.ShownAsOf!.Value.IsOwnSaveMissing);
			int countChanged=Volatile.Read(ref rig.CountChanged);
			for(int i=0;i<3;i++) {
				rig.PassASecond();
			}
			Assert.IsTrue(rig.Screen.ShownAsOf!.Value.IsOwnSaveMissing);
			WaitUntil(() => Volatile.Read(ref rig.CountChanged)>countChanged,"the window is told");
			rig.IsReadHeld=false;
			WaitUntil(() => !rig.Screen.ShownAsOf!.Value.IsOwnSaveMissing,"gone with the answer");
		}

		///<summary>Edit Claim closes with OK as well when somebody else had deleted the claim: "Nothing was saved, and the window closes."</summary>
		[TestMethod]
		public void EditClaim_ThatClosesBecauseTheClaimIsGone_HasNotSaved() {
			FormClaimEdit formClaimEdit=(FormClaimEdit)RuntimeHelpers.GetUninitializedObject(typeof(FormClaimEdit));
			GC.SuppressFinalize(formClaimEdit);//it never was a window
			Assert.IsFalse(formClaimEdit.IsSavedAtClosing);
			formClaimEdit.DialogResult=System.Windows.Forms.DialogResult.OK;
			Assert.IsTrue(formClaimEdit.IsSavedAtClosing);
			typeof(FormClaimEdit).GetField("_isClaimGone",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(formClaimEdit,true);
			Assert.IsFalse(formClaimEdit.IsSavedAtClosing);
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
		///<summary>The windows beside a module tell it what they have saved. A new way to open one that forgets it is found here.</summary>
		[TestMethod]
		public void EveryModule_HearsOfWhatTheWindowsBesideItHaveSaved() {
			string Read(string name) => File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"OpenPmsDental","Main Modules",name));
			foreach((string name,string field) in new[] { ("ControlAccount.cs","_apiScreenAccount"),("ControlChart.cs","_apiScreenChart"),("ControlFamily.cs","_apiScreenFamily"),("ControlTreat.cs","_apiScreenTreat"),("ControlAppt.cs","_appointmentPeriodScreen") }) {
				StringAssert.Contains(Read(name),"ApiSaveScope.NoteSaved("+field+"?.Saved,isSaved);",name);
			}
			foreach(string name in new[] { "ControlAccount.cs","ControlAccount.ServiceDateView.cs","ControlChart.cs","ControlChart.Reads.cs","ControlChart.SchedulingReleases.cs","ControlFamily.cs" }) {
				Assert.IsFalse(Read(name).Contains("isSaved => RefreshIfShowing(patNumShown)",StringComparison.Ordinal),name);
			}
		}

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

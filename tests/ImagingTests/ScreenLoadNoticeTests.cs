// READS-S1 and READS-S2 (docs/specs/api-reads.md, section 5.3): what stands in the place of a window's content while its answer is on the way. No window, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingTests {
	[TestClass]
	public class ScreenLoadNoticeTests {
		///<summary>Timers that end when the test says so; what they post waits in Posted until the test runs it, as in a window that is busy.</summary>
		private sealed class Timers:TimeProvider {
			public readonly List<OneTimer> ListTimers=new List<OneTimer>();

			public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan dueTime,TimeSpan period) {
				OneTimer oneTimer=new OneTimer { Callback=callback,State=state,Due=dueTime };
				ListTimers.Add(oneTimer);
				return oneTimer;
			}
		}

		private sealed class OneTimer:ITimer {
			public TimerCallback Callback=null!;
			public object? State;
			public TimeSpan Due;
			public bool IsStopped;

			public bool Change(TimeSpan dueTime,TimeSpan period) => throw new NotSupportedException();

			public void End() => Callback(State);

			public void Dispose() => IsStopped=true;

			public System.Threading.Tasks.ValueTask DisposeAsync() => throw new NotSupportedException();
		}

		private sealed class Screen {
			public readonly Timers Timers_=new Timers();
			public readonly List<Action> ListPosted=new List<Action>();
			public readonly List<string> ListShown=new List<string>();
			public readonly ScreenLoadNotice Notice;

			public Screen(TimeSpan? delay=null) {
				Notice=new ScreenLoadNotice(Timers_,ListPosted.Add,(kind,text) => ListShown.Add(kind+(text=="" ? "" : ": "+text)),delay:delay);
			}

			public string Shown => string.Join(", ",ListShown);

			public void RunPosted() {
				ListPosted.ForEach(x => x());
				ListPosted.Clear();
			}
		}

		[TestMethod]
		public void AnAnswerInTheUsualTime_ChangesNothingButTheClicks() {
			Screen screen=new Screen();
			Assert.IsFalse(screen.Notice.IsContentOld);
			screen.Notice.Tell(ScreenLoadState.Loading);
			Assert.IsTrue(screen.Notice.IsContentOld,"The old content stays drawn, and takes no click.");
			Assert.AreEqual(ScreenLoadNotice.DelayDefault,screen.Timers_.ListTimers.Single().Due);
			screen.Notice.Tell(ScreenLoadState.Shown);
			Assert.IsFalse(screen.Notice.IsContentOld);
			Assert.IsTrue(screen.Timers_.ListTimers.Single().IsStopped);
			Assert.AreEqual("Waiting, None",screen.Shown);
		}

		[TestMethod]
		public void ALateAnswer_TheContentGoes_AndTheTextComes() {
			Screen screen=new Screen(TimeSpan.FromSeconds(1));
			screen.Notice.Tell(ScreenLoadState.Loading);
			Assert.AreEqual(TimeSpan.FromSeconds(1),screen.Timers_.ListTimers.Single().Due);
			screen.Timers_.ListTimers[0].End();
			Assert.AreEqual("Waiting",screen.Shown,"Only on the window's thread.");
			screen.RunPosted();
			screen.Notice.Tell(ScreenLoadState.Loading);//asked again: the text stays
			screen.Notice.Tell(ScreenLoadState.Shown);
			Assert.AreEqual("Waiting, Loading: Loading..., None",screen.Shown);
		}

		[TestMethod]
		public void AnotherQuestionWithoutAnAnswer_DoesNotBeginTheTimeAnew() {
			Screen screen=new Screen();
			screen.Notice.Tell(ScreenLoadState.Loading);
			screen.Notice.Tell(ScreenLoadState.Loading);
			screen.Notice.Tell(ScreenLoadState.Loading);
			Assert.AreEqual(1,screen.Timers_.ListTimers.Count);
			Assert.AreEqual("Waiting",screen.Shown);
		}

		[TestMethod]
		public void ATimerThatEndedForAnEarlierWait_SaysNothingForTheNext() {
			Screen screen=new Screen();
			screen.Notice.Tell(ScreenLoadState.Loading);
			screen.Timers_.ListTimers[0].End();//posted, and the window is busy with the answer
			screen.Notice.Tell(ScreenLoadState.Shown);
			screen.Notice.Tell(ScreenLoadState.Loading);
			screen.RunPosted();
			Assert.AreEqual("Waiting, None, Waiting",screen.Shown,"The second question has only begun.");
			screen.Timers_.ListTimers[1].End();
			screen.RunPosted();
			Assert.AreEqual(ScreenLoadNoticeKind.Loading,screen.Notice.Kind);
		}

		[TestMethod]
		public void NoAnswer_SaysWhy_AndTheNextTryDoesNotShowTheOldContent() {
			Screen screen=new Screen();
			screen.Notice.Tell(ScreenLoadState.Loading);
			screen.Notice.Tell(ScreenLoadState.Failed,"No answer.");
			screen.Notice.Tell(ScreenLoadState.Loading);
			screen.Notice.Tell(ScreenLoadState.Shown);
			Assert.AreEqual("Waiting, Failed: No answer., Loading: Loading..., None",screen.Shown);
		}

		[TestMethod]
		public void AClosedWindow_IsToldNothing() {
			Screen screen=new Screen();
			screen.Notice.Tell(ScreenLoadState.Loading);
			screen.Timers_.ListTimers[0].End();
			screen.Notice.Dispose();
			screen.RunPosted();
			screen.Notice.Tell(ScreenLoadState.Failed,"No answer.");
			Assert.AreEqual("Waiting",screen.Shown);
			Timers timers=new Timers();
			using ScreenLoadNotice screenLoadNotice=new ScreenLoadNotice(timers,x => throw new ObjectDisposedException("window"),(kind,text) => { });
			screenLoadNotice.Tell(ScreenLoadState.Loading);
			timers.ListTimers[0].End();//does not throw on the timer's thread, which would end the program
		}
	}
}

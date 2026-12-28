// API-READS, S1 and S2 (docs/specs/api-reads.md, section 5.3; docs/port-notes/READS-S2.md): what a window shows in the place of its content while its answer is on the way, and when there is none. The same in
// every window that loads in the background. Without a window, so it can be tested: ScreenLoader's actionStateChanged tells it the state, and it tells the window what to do.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;

namespace CodeBase {
	public enum ScreenLoadNoticeKind {
		///<summary>The content is that of what was asked for.</summary>
		None,
		///<summary>The answer is on its way: what was there stays drawn and takes no click, so that an answer in the usual time does not flicker.</summary>
		Waiting,
		///<summary>It takes longer: the content goes, and the text stands in its place.</summary>
		Loading,
		///<summary>There is no answer: the content goes, and the text says why.</summary>
		Failed
	}

	///<summary>For one window. All methods are called on the window's thread, and it calls the window there.</summary>
	public sealed class ScreenLoadNotice:IDisposable {
		///<summary>Longer than an answer takes on a cable or on Wi-Fi, and shorter than somebody needs to read the old content for the new.</summary>
		public static readonly TimeSpan DelayDefault=TimeSpan.FromMilliseconds(150);
		private readonly Action<Action> _actionInvoke;
		private readonly Action<ScreenLoadNoticeKind,string> _actionShow;
		private readonly TimeSpan _timeSpanDelay;
		private readonly string _textLoading;
		private readonly TimeProvider _timeProvider;
		///<summary>One for each wait, with the wait's number.</summary>
		private ITimer? _timer;
		///<summary>Counts the waits, so that a timer that ended for an earlier one is not taken for this one's.</summary>
		private int _countWaits;
		private bool _isDisposed;

		///<param name="actionInvoke">Control.BeginInvoke: from the timer's thread to the window's.</param>
		///<param name="actionShow">Gets each change, with the text for Loading and Failed (else "").</param>
		///<param name="textLoading">Translated by the caller.</param>
		///<param name="delay">How long the old content stays while the answer is on its way. Longer for a window that asks again with each letter. Null: DelayDefault.</param>
		public ScreenLoadNotice(TimeProvider timeProvider,Action<Action> actionInvoke,Action<ScreenLoadNoticeKind,string> actionShow,string textLoading="Loading...",TimeSpan? delay=null) {
			_actionInvoke=actionInvoke;
			_actionShow=actionShow;
			_timeSpanDelay=delay??DelayDefault;
			_textLoading=textLoading;
			_timeProvider=timeProvider;
		}

		public ScreenLoadNoticeKind Kind { get; private set; }

		///<summary>The content takes no click: it is not that of what was asked for.</summary>
		public bool IsContentOld => Kind!=ScreenLoadNoticeKind.None;

		///<summary>Of ScreenLoader. textFailed: for Failed, translated.</summary>
		public void Tell(ScreenLoadState screenLoadState,string textFailed="") {
			switch(screenLoadState) {
				case ScreenLoadState.Loading:
					Wait();
					break;
				case ScreenLoadState.Failed:
					Fail(textFailed);
					break;
				default:
					End();
					break;
			}
		}

		///<summary>Another question while the one before has no answer yet does not begin the time anew: it runs from the first, also while somebody types on.</summary>
		private void Wait() {
			if(_isDisposed || Kind==ScreenLoadNoticeKind.Waiting || Kind==ScreenLoadNoticeKind.Loading) {
				return;
			}
			_countWaits++;
			if(Kind==ScreenLoadNoticeKind.Failed) {//nothing is there that could stay
				Show(ScreenLoadNoticeKind.Loading,_textLoading);
				return;
			}
			Show(ScreenLoadNoticeKind.Waiting,"");
			_timer=_timeProvider.CreateTimer(x => DelayEnded((int)x!),_countWaits,_timeSpanDelay,Timeout.InfiniteTimeSpan);
		}

		private void Fail(string text) {
			if(!_isDisposed) {
				StopTimer();
				Show(ScreenLoadNoticeKind.Failed,text);
			}
		}

		private void End() {
			if(!_isDisposed && Kind!=ScreenLoadNoticeKind.None) {
				StopTimer();
				Show(ScreenLoadNoticeKind.None,"");
			}
		}

		private void StopTimer() {
			_timer?.Dispose();
			_timer=null;
		}

		///<summary>On the timer's thread.</summary>
		private void DelayEnded(int countWaits) {
			try {
				_actionInvoke(() => {
					if(!_isDisposed && countWaits==_countWaits && Kind==ScreenLoadNoticeKind.Waiting) {
						Show(ScreenLoadNoticeKind.Loading,_textLoading);
					}
				});
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ArgumentException) {//the window has closed (ObjectDisposedException, InvalidAsynchronousStateException): nothing to tell
				return;
			}
		}

		private void Show(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			Kind=screenLoadNoticeKind;
			_actionShow(screenLoadNoticeKind,text);
		}

		///<summary>The window closes: it is told nothing any more.</summary>
		public void Dispose() {
			_isDisposed=true;
			StopTimer();
		}
	}
}

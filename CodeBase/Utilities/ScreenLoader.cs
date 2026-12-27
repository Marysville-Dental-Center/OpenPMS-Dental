// RD-0, G11 (docs/specs/api-reads.md, section 5.3): a screen's answer, asked for in the background and shown on the window's thread. The idea of PictureLoader, for one answer. Without a window, so it can be tested.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBase {
	///<summary>What a screen shows of the answer it asked for. Save is only for Shown.</summary>
	public enum ScreenLoadState {
		///<summary>Nothing was asked for, or it was given up.</summary>
		Empty,
		///<summary>Asked for. The screen has its frame and no data of this patient yet.</summary>
		Loading,
		///<summary>The answer is on the screen. It stays Shown while a Reload is under way.</summary>
		Shown,
		///<summary>There is no answer to show, and the window was told why.</summary>
		Failed,
	}

	///<summary>Asks for the answer that fills one screen and hands it over on the window's thread. One object for one screen: a new Start (another patient), Cancel or Dispose (the window
	///closes) gives up what was asked for before, and nothing of it is handed over afterwards, because both happen on the window's thread. No call waits: the window opens with its frame, its
	///Save button follows IsShown. All methods are called on the window's thread only.</summary>
	public sealed class ScreenLoader<T>:IDisposable {
		private readonly SynchronizationContext _synchronizationContext;
		private readonly Action<ScreenLoadState>? _actionStateChanged;
		private readonly bool _isOneAtATime;
		private Run? _run;
		///<summary>Of the last Start or Reload: ends when its call has ended, also one that was given up. Never fails.</summary>
		private Task _taskLast=Task.CompletedTask;
		///<summary>Counts what the window did (Start, Reload, Cancel, Dispose), to know whether it did something while it took an answer.</summary>
		private int _countSteps;
		private bool _isDisposed;

		///<summary>What one Start or Reload began.</summary>
		private sealed class Run {
			public Func<CancellationToken,Task<T>> FuncLoad=null!;
			public Action<T> ActionShow=null!;
			public Action<Exception> ActionFailed=null!;
			public readonly CancellationTokenSource CancellationTokenSource_=new CancellationTokenSource();
		}

		///<param name="synchronizationContext">Of the window's thread.</param>
		///<param name="actionStateChanged">Gets each new state, on the window's thread: the one place where Save and what tells that the screen is loading are set. Loading comes before Start
		///returns; Shown after the answer was shown.</param>
		///<param name="isOneAtATime">For a search that asks again with each letter: a call begins only when the one before, given up, has ended, and only for the last letter. Not for a change of
		///patient, which waits for nothing.</param>
		public ScreenLoader(SynchronizationContext synchronizationContext,Action<ScreenLoadState>? actionStateChanged=null,bool isOneAtATime=false) {
			_synchronizationContext=synchronizationContext??throw new ArgumentNullException(nameof(synchronizationContext));
			_actionStateChanged=actionStateChanged;
			_isOneAtATime=isOneAtATime;
		}

		public ScreenLoadState State { get; private set; }

		///<summary>The answer is on the screen: what is there may be saved.</summary>
		public bool IsShown => State==ScreenLoadState.Shown;

		///<summary>An answer is still to come, that of a Reload too.</summary>
		public bool IsLoading => _run!=null;

		///<summary>For another patient, or the first time: what is on the screen is no longer valid, and Save is off until actionShow has the answer. funcLoad runs in the background as a whole,
		///also what it does before its first await. Exactly one of actionShow and actionFailed comes, on the window's thread; neither after a new Start, Cancel or Dispose. A call that ran out of
		///time by itself is a failure like any other.</summary>
		public void Start(Func<CancellationToken,Task<T>> funcLoad,Action<T> actionShow,Action<Exception> actionFailed) {
			if(_isDisposed) {
				return;
			}
			Begin(funcLoad,actionShow,actionFailed);
			SetState(ScreenLoadState.Loading);
		}

		///<summary>For the patient on the screen, after something changed elsewhere: the screen and its Save stay as they are until the answer is there, and also when none comes (actionFailed is
		///told). Whether the answer may replace what somebody typed is for actionShow to decide. With nothing on the screen yet it is a Start.</summary>
		public void Reload(Func<CancellationToken,Task<T>> funcLoad,Action<T> actionShow,Action<Exception> actionFailed) {
			if(!IsShown) {//closed too
				Start(funcLoad,actionShow,actionFailed);
				return;
			}
			Begin(funcLoad,actionShow,actionFailed);
		}

		///<summary>Gives up what is under way. A screen that was only being reloaded stays as it is.</summary>
		public void Cancel() {
			_countSteps++;
			GiveUp();
			if(State==ScreenLoadState.Loading) {
				SetState(ScreenLoadState.Empty);
			}
		}

		///<summary>The window closes: nothing is called any more, no state either. A Start or Reload that comes after it (an event for a window just closed) does nothing.</summary>
		public void Dispose() {
			_countSteps++;
			_isDisposed=true;
			GiveUp();
			State=ScreenLoadState.Empty;
		}

		private void Begin(Func<CancellationToken,Task<T>> funcLoad,Action<T> actionShow,Action<Exception> actionFailed) {
			Run run=new Run {
				FuncLoad=funcLoad??throw new ArgumentNullException(nameof(funcLoad)),
				ActionShow=actionShow??throw new ArgumentNullException(nameof(actionShow)),
				ActionFailed=actionFailed??throw new ArgumentNullException(nameof(actionFailed)),
			};
			Task taskBefore=_taskLast;
			_countSteps++;
			GiveUp();
			_run=run;
			_taskLast=Task.Run(() => Load(run,_isOneAtATime ? taskBefore : Task.CompletedTask));
		}

		private void GiveUp() {
			if(_run==null) {
				return;
			}
			_=_run.CancellationTokenSource_.CancelAsync();//what a call does when it is given up is not done on the window's thread
			_run=null;
		}

		private void SetState(ScreenLoadState screenLoadState) {
			if(State==screenLoadState) {
				return;
			}
			State=screenLoadState;
			_actionStateChanged?.Invoke(screenLoadState);
		}

		///<summary>In the background. Never fails: why there is no answer is handed over.</summary>
		private async Task Load(Run run,Task taskBefore) {
			CancellationToken cancellationToken=run.CancellationTokenSource_.Token;
			await taskBefore.ConfigureAwait(false);
			if(cancellationToken.IsCancellationRequested) {
				return;//another letter was typed meanwhile
			}
			T answer=default!;
			Exception? exception=null;
			try {
				answer=await run.FuncLoad(cancellationToken).ConfigureAwait(false);
			}
			catch(Exception ex) {//whatever it is, the window is told; a call that was given up fails too, and that is told nobody
				exception=ex;
			}
			try {
				_synchronizationContext.Post(_ => HandOver(run,answer,exception),null);
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ArgumentException) {//the window's thread has ended (InvalidAsynchronousStateException)
				(answer as IDisposable)?.Dispose();
			}
		}

		///<summary>The window's thread.</summary>
		private void HandOver(Run run,T answer,Exception? exception) {
			if(run!=_run) {
				(answer as IDisposable)?.Dispose();
				return;
			}
			_run=null;
			int countSteps=_countSteps;
			bool isShown=false;
			try {
				if(exception==null) {
					run.ActionShow(answer);
					isShown=true;
				}
				else {
					run.ActionFailed(exception);
				}
			}
			finally {//an answer that could not be drawn is no screen to save
				if(countSteps==_countSteps) {//else the window went on to something new, or closed, while it took the answer
					if(isShown) {
						SetState(ScreenLoadState.Shown);
					}
					else if(exception==null || State!=ScreenLoadState.Shown) {
						SetState(ScreenLoadState.Failed);
					}
				}
			}
		}
	}
}

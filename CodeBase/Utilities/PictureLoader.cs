// SPEED step 3 (docs/specs/speed.md, section 4): pictures loaded in the background, several at once, and handed over on the window's thread. Without a window, so it can be tested.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBase {
	///<summary>Loads the pictures of one place on the screen (a mount, a list) on background threads and hands each over on the window's thread. One object for one place: a new Start, Cancel
	///or Dispose gives up what is still loading, and nothing of it is handed over afterwards, because both happen on the window's thread. A picture is disposed here until it is handed over;
	///then it belongs to the one who took it. Start, Cancel and Dispose are called on the window's thread only.</summary>
	public sealed class PictureLoader<T>:IDisposable where T:class {
		///<summary>As many at once as the computer has processor cores, at most four: more would only take memory.</summary>
		public static readonly int CountAtOnceMax=Math.Max(1,Math.Min(4,Environment.ProcessorCount));
		private readonly SynchronizationContext _synchronizationContext;
		private Run _run;

		///<summary>What one Start began.</summary>
		private sealed class Run {
			public IReadOnlyList<Func<CancellationToken,T>> ListLoads;
			public Action<int,T,Exception> ActionLoaded;
			public Action ActionDone;
			public CancellationTokenSource CancellationTokenSource_;
			///<summary>The next to load, taken by the background threads.</summary>
			public int IdxNext;
			///<summary>Not handed over yet; the window's thread only.</summary>
			public int CountLeft;
		}

		///<param name="synchronizationContext">Of the window's thread.</param>
		public PictureLoader(SynchronizationContext synchronizationContext) {
			_synchronizationContext=synchronizationContext??throw new ArgumentNullException(nameof(synchronizationContext));
		}

		///<summary>Some pictures are still to come.</summary>
		public bool IsLoading => _run!=null;

		///<summary>Loads in the order of the list, several at once. actionLoaded gets each picture's place in the list, and the picture (null: there is none) or why it could not be loaded; in
		///the order they are ready. actionDone comes once, after the last. With an empty list it comes at once. Neither comes after a new Start, Cancel or Dispose.</summary>
		public void Start(IReadOnlyList<Func<CancellationToken,T>> listLoads,Action<int,T,Exception> actionLoaded,Action actionDone=null) {
			Cancel();
			if(listLoads.Count==0) {
				actionDone?.Invoke();
				return;
			}
			Run run=new Run { ListLoads=listLoads,ActionLoaded=actionLoaded,ActionDone=actionDone,CancellationTokenSource_=new CancellationTokenSource(),CountLeft=listLoads.Count };
			_run=run;
			for(int i=0;i<Math.Min(CountAtOnceMax,listLoads.Count);i++) {
				_=Task.Run(() => Load(run));
			}
		}

		public void Cancel() {
			_run?.CancellationTokenSource_.Cancel();
			_run=null;
		}

		public void Dispose() {
			Cancel();
		}

		///<summary>A background thread: one picture after the other, until none is left or the run was given up.</summary>
		private void Load(Run run) {
			CancellationToken cancellationToken=run.CancellationTokenSource_.Token;
			while(!cancellationToken.IsCancellationRequested) {
				int idx=Interlocked.Increment(ref run.IdxNext)-1;
				if(idx>=run.ListLoads.Count) {
					return;
				}
				T picture=null;
				Exception exception=null;
				try {
					picture=run.ListLoads[idx](cancellationToken);
				}
				catch(Exception ex) {//whatever a broken file does stops this picture only; the window is told
					exception=ex;
				}
				try {
					_synchronizationContext.Post(_ => HandOver(run,idx,picture,exception),null);
				}
				catch(Exception ex) when(ex is InvalidOperationException || ex is ArgumentException) {//the window's thread has ended (InvalidAsynchronousStateException)
					(picture as IDisposable)?.Dispose();
					return;
				}
			}
		}

		///<summary>The window's thread.</summary>
		private void HandOver(Run run,int idx,T picture,Exception exception) {
			if(run!=_run) {
				(picture as IDisposable)?.Dispose();
				return;
			}
			run.CountLeft--;
			bool isLast=run.CountLeft==0;
			try {
				run.ActionLoaded(idx,picture,exception);
			}
			finally {
				if(isLast && run==_run) {//actionLoaded may have begun something new
					_run=null;
					run.ActionDone?.Invoke();
				}
			}
		}
	}
}

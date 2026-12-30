// READS-RD6 (docs/port-notes/READS-RD6.md, part 1): an open screen whose answer comes in pages, without its window: a long account, a long list. The newest part is drawn at once, and the older ones are read
// after that and put with it. Everything else (the session, when it asks again, the states) is that of every screen: ApiScreen.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>An answer whose older rows come in further pages.</summary>
	public interface IApiPagedData<TQuestion> {
		///<summary>What is shown is the newest part.</summary>
		bool IsOlderLeft { get; }
		TQuestion MakeQuestionForOlder();
		///<summary>Puts what is older with the rest. The caller has seen to it that both answers are of the same state. Throws ApiException for one that cannot be used.</summary>
		void AddOlder(TQuestion questionOlder,JsonObject jsonObject);
	}

	///<summary>All methods are called on the window's thread, and it calls the window there.</summary>
	public class ApiPagedScreen<TQuestion,TData>:IDisposable where TQuestion:class,IApiScreenAsked where TData:class,IApiPagedData<TQuestion> {
		///<summary>Until it is looked again whether an older page belongs to what is shown, when the events up to it have not come yet.</summary>
		private static readonly TimeSpan _timeSpanEvents=TimeSpan.FromSeconds(1);
		///<summary>Until an older page that did not come is asked for again.</summary>
		private static readonly TimeSpan _timeSpanAgain=TimeSpan.FromSeconds(5);
		private readonly ApiScreenSurroundings _apiScreenSurroundings;
		private readonly ApiScreen<TQuestion,TData> _apiScreen;
		private readonly string _name;
		private readonly Action<TData> _actionOlder;
		private readonly Action<ScreenLoadState,Exception?> _actionState;
		///<summary>They wait for all pages.</summary>
		private readonly List<Action> _listFollowers=new List<Action>();
		///<summary>Whose older rows are being read, or are all here.</summary>
		private TData? _data;
		private CancellationTokenSource? _cancellationTokenSource;
		private ITimer? _timer;
		private bool _isDisposed;

		///<param name="name">For the log: the screen's name, never data.</param>
		///<param name="funcRead">As of ApiScreen, for the first page.</param>
		///<param name="actionDraw">Draws an answer, which may be the newest part (IsOlderLeft).</param>
		///<param name="actionOlder">Everything older was put with what is drawn.</param>
		///<param name="actionState">As of ApiScreen.</param>
		public ApiPagedScreen(ApiScreenSurroundings apiScreenSurroundings,string name,Func<TQuestion,JsonObject,TData> funcRead,Action<TData> actionDraw,Action<TData> actionOlder,
			Action<ScreenLoadState,Exception?> actionState)
		{
			_name=name;
			_apiScreenSurroundings=apiScreenSurroundings;
			_actionOlder=actionOlder;
			_actionState=actionState;
			_apiScreen=new ApiScreen<TQuestion,TData>(apiScreenSurroundings,name,funcRead,actionDraw,StateChanged);
		}

		public ScreenLoadState State => _apiScreen.State;

		///<summary>The answer that is drawn; null while it is that of another question.</summary>
		public TData? Shown => _apiScreen.Shown;

		///<summary>As of ApiScreen.</summary>
		public ApiShownAsOf? ShownAsOf => _apiScreen.ShownAsOf;

		///<summary>Null before the first, and after Leave.</summary>
		public TQuestion? Question => _apiScreen.Question;

		///<summary>For ApiSaveScope.For: the saves made from the screen bring it with their answer. Null before the session is open.</summary>
		public IApiSavedScreen? Saved => _apiScreen.Saved;

		///<summary>Somebody else signed in since: what the window still shows is not for them.</summary>
		public bool IsOfAnotherSignIn => _apiScreen.IsOfAnotherSignIn;

		///<summary>Shows what the question asks. The same question as before costs no call unless something changed meanwhile; isAnew (Refresh) asks in any case.</summary>
		public void Ask(TQuestion question,bool isAnew=false) {
			if(!question.Equals(Question) || IsOfAnotherSignIn) {
				_listFollowers.Clear();//they waited for another
			}
			_apiScreen.Ask(question,isAnew);
		}

		///<summary>Does it once what was asked for is shown, never before this returns. Dropped when something else is asked for meanwhile.</summary>
		public void WhenShown(Action action) {
			_apiScreen.WhenShown(action);
		}

		///<summary>Does it once everything is here, the older pages too, never before this returns: for what means all rows. Dropped when something else is asked for meanwhile.</summary>
		public void WhenAllHere(Action action) {
			if(_isDisposed || Question==null) {
				return;
			}
			_listFollowers.Add(action);
			_apiScreenSurroundings.ActionInvoke(RunFollowers);
		}

		///<summary>Nobody sees the screen now, or it shows nothing: it asks nothing until the next Ask, which is an opening again.</summary>
		public void Leave() {
			_apiScreen.Leave();
			_listFollowers.Clear();
			EndOlder();
		}

		private void RunFollowers() {
			while(!_isDisposed && _listFollowers.Count>0 && State==ScreenLoadState.Shown && !Shown!.IsOlderLeft) {//what one does may ask for something else
				Action action=_listFollowers[0];
				_listFollowers.RemoveAt(0);
				action();
			}
		}

		private void StateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			_actionState(screenLoadState,exception);
			if(Shown==_data) {
				return;
			}
			EndOlder();
			_data=Shown;
			if(_data==null) {
				return;
			}
			if(!_data.IsOlderLeft) {
				_apiScreenSurroundings.ActionInvoke(RunFollowers);
				return;
			}
			_cancellationTokenSource=new CancellationTokenSource();
			ReadOlder(_data,_cancellationTokenSource.Token);
		}

		#region The older pages
		private void ReadOlder(TData data,CancellationToken cancellationToken) {
			TQuestion questionOlder=data.MakeQuestionForOlder();
			System.Threading.Tasks.Task.Run(async () => {
				ApiScreenAnswer<JsonObject>? apiScreenAnswer=null;
				try {
					ApiCall apiCall=questionOlder.MakeCall();
					apiCall.IsBackground=true;//the screen was opened already
					apiScreenAnswer=await ApiScreenReads.ReadAsync(apiCall,new ApiScreenQuestion(false,ApiScreenWhy.ByItself),x => x,cancellationToken).ConfigureAwait(false);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					if(!cancellationToken.IsCancellationRequested) {
						ApiLog.Write(_name+": an older page was not read: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
					}
				}
				Invoke(() => TakeOlder(data,questionOlder,apiScreenAnswer,cancellationToken),cancellationToken);
			});
		}

		private void TakeOlder(TData data,TQuestion questionOlder,ApiScreenAnswer<JsonObject>? apiScreenAnswer,CancellationToken cancellationToken) {
			if(apiScreenAnswer==null) {
				StartTimer(_timeSpanAgain,() => ReadOlder(data,cancellationToken),cancellationToken);
				return;
			}
			bool? isOfSameState=_apiScreen.IsOfSameState(apiScreenAnswer.AsOf);
			if(isOfSameState==null) {
				StartTimer(_timeSpanEvents,() => TakeOlder(data,questionOlder,apiScreenAnswer,cancellationToken),cancellationToken);
				return;
			}
			if(isOfSameState==false) {
				_apiScreen.ReadFromStart();
				//When the newest page is the same as before, nothing is drawn, and the older ones are still missing.
				StartTimer(_timeSpanAgain,() => ReadOlder(data,cancellationToken),cancellationToken);
				return;
			}
			try {
				data.AddOlder(questionOlder,apiScreenAnswer.Body!);
			}
			catch(ApiException ex) {
				ApiLog.Write(_name+": an older page cannot be used: "+ex.ToLogLine());
				return;//the same answer would come again; what needs everything goes on waiting
			}
			if(apiScreenAnswer.PatNums!=null) {
				_apiScreen.AddPatients(apiScreenAnswer.PatNums);
			}
			if(data.IsOlderLeft) {
				ReadOlder(data,cancellationToken);
				return;
			}
			_actionOlder(data);
			RunFollowers();
		}

		///<summary>From any thread, to the window's, unless what is shown has changed meanwhile.</summary>
		private void Invoke(Action action,CancellationToken cancellationToken) {
			try {
				_apiScreenSurroundings.ActionInvoke(() => {
					if(!cancellationToken.IsCancellationRequested) {
						action();
					}
				});
			}
			catch(Exception ex) when(ex is InvalidOperationException) {//ObjectDisposedException too
				ApiLog.Write(_name+" was closed before its older pages came.");
			}
		}

		private void StartTimer(TimeSpan timeSpan,Action action,CancellationToken cancellationToken) {
			StopTimer();
			_timer=_apiScreenSurroundings.TimeProvider_.CreateTimer(x => Invoke(action,cancellationToken),null,timeSpan,Timeout.InfiniteTimeSpan);
		}

		private void StopTimer() {
			_timer?.Dispose();
			_timer=null;
		}

		private void EndOlder() {
			StopTimer();
			_cancellationTokenSource?.Cancel();
			_cancellationTokenSource=null;
			_data=null;
		}
		#endregion The older pages

		public void Dispose() {
			_isDisposed=true;
			Leave();
			_apiScreen.Dispose();
		}
	}
}

// READS-RD6 (docs/port-notes/READS-RD6.md, part 1): the open Account, without its window. A long account comes in pages: the newest entries are drawn at once, and the older ones are read after that and put
// before them. Everything else (the session, when it asks again, the states) is that of every screen: ApiScreen.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.AccountArea {
	///<summary>All methods are called on the window's thread, and it calls the window there.</summary>
	public sealed class AccountModuleScreen:IDisposable {
		private const string NAME="The Account module";
		///<summary>Until it is looked again whether an older page belongs to what is shown, when the events up to it have not come yet.</summary>
		private static readonly TimeSpan _timeSpanEvents=TimeSpan.FromSeconds(1);
		///<summary>Until an older page that did not come is asked for again.</summary>
		private static readonly TimeSpan _timeSpanAgain=TimeSpan.FromSeconds(5);
		private readonly ApiScreenSurroundings _apiScreenSurroundings;
		private readonly ApiScreen<AccountModuleQuestion,AccountModuleData> _apiScreen;
		private readonly Action<AccountModuleData> _actionOlder;
		private readonly Action<ScreenLoadState,Exception?> _actionState;
		///<summary>They wait for every entry.</summary>
		private readonly List<Action> _listFollowers=new List<Action>();
		///<summary>Whose older entries are being read, or are all here.</summary>
		private AccountModuleData? _accountModuleData;
		private CancellationTokenSource? _cancellationTokenSource;
		private ITimer? _timer;
		private bool _isDisposed;

		///<param name="actionDraw">Draws an answer, which may be the newest part of a long account (AccountModuleData.IsOlderLeft).</param>
		///<param name="actionOlder">Every older entry, and every older row of the communication log, was put before those that are drawn.</param>
		///<param name="actionState">As of ApiScreen.</param>
		public AccountModuleScreen(ApiScreenSurroundings apiScreenSurroundings,Action<AccountModuleData> actionDraw,Action<AccountModuleData> actionOlder,Action<ScreenLoadState,Exception?> actionState) {
			_apiScreenSurroundings=apiScreenSurroundings;
			_actionOlder=actionOlder;
			_actionState=actionState;
			_apiScreen=new ApiScreen<AccountModuleQuestion,AccountModuleData>(apiScreenSurroundings,NAME,(x,y) => new AccountModuleData(x,y),actionDraw,StateChanged);
		}

		public ScreenLoadState State => _apiScreen.State;

		///<summary>The answer that is drawn; null while it is that of another question.</summary>
		public AccountModuleData? Shown => _apiScreen.Shown;

		///<summary>Null before the first, and after Leave.</summary>
		public AccountModuleQuestion? Question => _apiScreen.Question;

		///<summary>For ApiSaveScope.For: the saves made from the module bring the account with their answer. Null before the session is open.</summary>
		public IApiSavedScreen? Saved => _apiScreen.Saved;

		///<summary>Somebody else signed in since: what the window still shows is not for them.</summary>
		public bool IsOfAnotherSignIn => _apiScreen.IsOfAnotherSignIn;

		///<summary>Shows what the question asks. The same question as before costs no call unless something changed meanwhile; isAnew (Refresh) asks in any case.</summary>
		public void Ask(AccountModuleQuestion accountModuleQuestion,bool isAnew=false) {
			if(!accountModuleQuestion.Equals(Question) || IsOfAnotherSignIn) {
				_listFollowers.Clear();//they waited for another
			}
			_apiScreen.Ask(accountModuleQuestion,isAnew);
		}

		///<summary>Does it once what was asked for is shown, never before this returns. Dropped when something else is asked for meanwhile.</summary>
		public void WhenShown(Action action) {
			_apiScreen.WhenShown(action);
		}

		///<summary>Does it once every entry is here, the older ones too, never before this returns: for what means all entries of the account. Dropped when something else is asked for meanwhile.</summary>
		public void WhenAllHere(Action action) {
			if(_isDisposed || Question==null) {
				return;
			}
			_listFollowers.Add(action);
			_apiScreenSurroundings.ActionInvoke(RunFollowers);
		}

		///<summary>Nobody sees the module now, or it shows nobody: it asks nothing until the next Ask, which is an opening again.</summary>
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
			if(Shown==_accountModuleData) {
				return;
			}
			EndOlder();
			_accountModuleData=Shown;
			if(_accountModuleData==null) {
				return;
			}
			if(!_accountModuleData.IsOlderLeft) {
				_apiScreenSurroundings.ActionInvoke(RunFollowers);
				return;
			}
			_cancellationTokenSource=new CancellationTokenSource();
			ReadOlder(_accountModuleData,_cancellationTokenSource.Token);
		}

		#region The older entries
		private void ReadOlder(AccountModuleData accountModuleData,CancellationToken cancellationToken) {
			AccountModuleQuestion questionOlder=accountModuleData.MakeQuestionForOlder();
			System.Threading.Tasks.Task.Run(async () => {
				ApiScreenAnswer<JsonObject>? apiScreenAnswer=null;
				try {
					ApiCall apiCall=questionOlder.MakeCall();
					apiCall.IsBackground=true;//the account was opened already
					apiScreenAnswer=await ApiScreenReads.ReadAsync(apiCall,new ApiScreenQuestion(false,ApiScreenWhy.ByItself),x => x,cancellationToken).ConfigureAwait(false);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					if(!cancellationToken.IsCancellationRequested) {
						ApiLog.Write(NAME+": the older entries were not read: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
					}
				}
				Invoke(() => TakeOlder(accountModuleData,questionOlder,apiScreenAnswer,cancellationToken),cancellationToken);
			});
		}

		private void TakeOlder(AccountModuleData accountModuleData,AccountModuleQuestion questionOlder,ApiScreenAnswer<JsonObject>? apiScreenAnswer,CancellationToken cancellationToken) {
			if(apiScreenAnswer==null) {
				StartTimer(_timeSpanAgain,() => ReadOlder(accountModuleData,cancellationToken),cancellationToken);
				return;
			}
			bool? isOfSameState=_apiScreen.IsOfSameState(apiScreenAnswer.AsOf);
			if(isOfSameState==null) {
				StartTimer(_timeSpanEvents,() => TakeOlder(accountModuleData,questionOlder,apiScreenAnswer,cancellationToken),cancellationToken);
				return;
			}
			if(isOfSameState==false) {
				_apiScreen.ReadFromStart();
				//When the newest entries are the same as before, nothing is drawn, and the older ones are still missing.
				StartTimer(_timeSpanAgain,() => ReadOlder(accountModuleData,cancellationToken),cancellationToken);
				return;
			}
			try {
				accountModuleData.AddOlder(questionOlder,apiScreenAnswer.Body!);
			}
			catch(ApiException ex) {
				ApiLog.Write(NAME+": the older entries cannot be used: "+ex.ToLogLine());
				return;//the same answer would come again; what needs every entry goes on waiting
			}
			if(accountModuleData.IsOlderLeft) {
				ReadOlder(accountModuleData,cancellationToken);
				return;
			}
			_actionOlder(accountModuleData);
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
				ApiLog.Write(NAME+" was closed before its older entries came.");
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
			_accountModuleData=null;
		}
		#endregion The older entries

		public void Dispose() {
			_isDisposed=true;
			Leave();
			_apiScreen.Dispose();
		}
	}
}

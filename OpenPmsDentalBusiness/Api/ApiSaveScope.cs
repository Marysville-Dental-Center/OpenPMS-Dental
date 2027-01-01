// API-READS, piece G12 (docs/specs/api-reads.md, sections 4.1 and 4.2; docs/port-notes/READS-G.md): a save names the screen it was made from, and its answer fills it. Whoever opens a window or saves
// says for which open screen (ApiSaveScope.For); ApiSession then does the rest for every save made meanwhile, whichever class of an area sends it, so no save's code knows of screens.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	///<summary>An open screen that hears of the saves made for it: ApiScreenRefresh. Each may be called from any thread, and none waits for the thread that draws.</summary>
	public interface IApiSavedScreen {
		///<summary>As the header of a save by this operation names it; null when no header can.</summary>
		ApiNamedScreen? GetNamed(ApiOperation apiOperationSave);
		///<summary>Before a save is sent. isScreenNamed: its answer, or that of a later save of the same OK, is to bring the screen.</summary>
		ApiFreshnessCall BeginSave(bool isScreenNamed);
		///<summary>The save was answered, and a later one of the same OK brings the screen. It ends with SaveAnswered.</summary>
		void SaveDone(ApiFreshnessCall call,ApiAsOf? asOf);
		///<summary>The save was answered. apiNamedScreenAnswer: what became of the screen; null when this save did not name it.</summary>
		void SaveAnswered(ApiFreshnessCall call,ApiAsOf? asOf,ApiNamedScreenAnswer? apiNamedScreenAnswer);
		///<summary>The save was refused. isOutcomeUnknown: what is stored may not be what the screen shows, because nobody knows whether the save was done, or because it was refused for somebody
		///else's change.</summary>
		void SaveFailed(ApiFreshnessCall call,bool isOutcomeUnknown);
	}

	///<summary>While it is not disposed, every save sent from here on, also in the background (Task.Run) and in a dialog shown meanwhile, tells the open screen. Several may lie in each other: the innermost
	///screen that a save can answer with is named, and the others are told that they must have the save.
	///<para>A dialog over a screen: using(ApiSaveScope.For(screen)) { dialog.ShowDialog(); }</para>
	///<para>A window that is not modal is given the screen and does this around its own save.</para>
	///<para>One OK that is several saves: using(ApiSaveScope scope=ApiSaveScope.Several()) { ...; scope.Last(); ...the last save }. The screen comes once, with the last.</para></summary>
	public sealed class ApiSaveScope:IDisposable {
		private static readonly AsyncLocal<ApiSaveScope?> _asyncLocalScope=new AsyncLocal<ApiSaveScope?>();
		private readonly ApiSaveScope? _apiSaveScopeOuter;
		///<summary>Null: several saves of one OK.</summary>
		private readonly IApiSavedScreen? _apiSavedScreen;
		private readonly object _lock=new object();
		///<summary>Of several: the saves whose screen comes with the last one.</summary>
		private readonly List<(IApiSavedScreen screen,ApiFreshnessCall call)> _listWaiting=new List<(IApiSavedScreen screen,ApiFreshnessCall call)>();
		private bool _isLast;
		private bool _isDisposed;

		private ApiSaveScope(IApiSavedScreen? apiSavedScreen) {
			_apiSavedScreen=apiSavedScreen;
			_apiSaveScopeOuter=_asyncLocalScope.Value;
			_asyncLocalScope.Value=this;
		}

		///<summary>The saves made until it is disposed are of this open screen. Null, for a window that has none, does nothing.</summary>
		public static ApiSaveScope? For(IApiSavedScreen? apiSavedScreen) {
			return apiSavedScreen==null ? null : new ApiSaveScope(apiSavedScreen);
		}

		///<summary>The innermost open screen of that kind for which saves are made here now; null when there is none.</summary>
		public static T? GetScreen<T>() where T:class,IApiSavedScreen {
			for(ApiSaveScope? apiSaveScope=_asyncLocalScope.Value;apiSaveScope!=null;apiSaveScope=apiSaveScope._apiSaveScopeOuter) {
				if(apiSaveScope._apiSavedScreen is T screen && !apiSaveScope.IsEnded()) {
					return screen;
				}
			}
			return null;
		}

		///<summary>The saves made until it is disposed are of one OK. Before the last of them, Last; without it the screen is asked for once at the end.</summary>
		public static ApiSaveScope Several() {
			return new ApiSaveScope(null);
		}

		///<summary>The open screens that a save made here would tell, the innermost first: for a save that is sent later, with RunFor.</summary>
		public static IReadOnlyList<IApiSavedScreen> GetScreens() {
			List<IApiSavedScreen> listScreens=new List<IApiSavedScreen>();
			for(ApiSaveScope? apiSaveScope=_asyncLocalScope.Value;apiSaveScope!=null;apiSaveScope=apiSaveScope._apiSaveScopeOuter) {
				if(apiSaveScope._apiSavedScreen!=null && !apiSaveScope.IsEnded() && !listScreens.Contains(apiSaveScope._apiSavedScreen)) {
					listScreens.Add(apiSaveScope._apiSavedScreen);
				}
			}
			return listScreens;
		}

		///<summary>Does it as if it were done where GetScreens gave these screens, the innermost first, and for no others.</summary>
		public static void RunFor(IReadOnlyList<IApiSavedScreen> listScreens,Action action) {
			ApiSaveScope? apiSaveScopeBefore=_asyncLocalScope.Value;
			_asyncLocalScope.Value=null;
			Stack<ApiSaveScope> stackScopes=new Stack<ApiSaveScope>();
			try {
				foreach(IApiSavedScreen apiSavedScreen in listScreens.Reverse()) {
					stackScopes.Push(new ApiSaveScope(apiSavedScreen));
				}
				action();
			}
			finally {
				while(stackScopes.Count>0) {
					stackScopes.Pop().Dispose();
				}
				_asyncLocalScope.Value=apiSaveScopeBefore;
			}
		}

		///<summary>A window that stands beside its module has saved. The module's scope ended when the window had opened, so the save told it nothing: it is asked for now, and nothing older than the save is drawn any
		///more. The save's event would come a little later, and not at all while the service is away. Null, before the module is shown, does nothing.</summary>
		///<param name="isSaved">Null: perhaps, for the window doesn't tell. It is asked for too, but nobody is told that something is stored (ApiShownAsOf.IsOwnSaveMissing). False: nothing to ask for.</param>
		public static void NoteSaved(IApiSavedScreen? apiSavedScreen,bool? isSaved) {
			if(apiSavedScreen==null || isSaved==false) {
				return;
			}
			Tell(() => {
				ApiFreshnessCall call=apiSavedScreen.BeginSave(isScreenNamed:false);
				if(isSaved==null) {
					apiSavedScreen.SaveFailed(call,isOutcomeUnknown:true);
					return;
				}
				apiSavedScreen.SaveAnswered(call,null,null);
			});
		}

		///<summary>Of several: the next save is the last one.</summary>
		public void Last() {
			if(_apiSavedScreen!=null) {
				throw new InvalidOperationException("Only one of several saves is the last.");
			}
			lock(_lock) {
				_isLast=true;
			}
		}

		///<summary>What was begun in it and is still running in the background no longer belongs to it.</summary>
		public void Dispose() {
			(IApiSavedScreen screen,ApiFreshnessCall call)[] arrayWaiting;
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				_isDisposed=true;
				arrayWaiting=_listWaiting.ToArray();
				_listWaiting.Clear();
			}
			if(_asyncLocalScope.Value==this) {
				_asyncLocalScope.Value=_apiSaveScopeOuter;
			}
			foreach((IApiSavedScreen screen,ApiFreshnessCall call) in arrayWaiting) {
				Tell(() => screen.SaveAnswered(call,null,null));//its number was told with SaveDone
			}
		}

		///<summary>Of several: whether a later save brings the screen; it is then told at the end.</summary>
		private bool TryWait(IApiSavedScreen apiSavedScreen,ApiFreshnessCall call) {
			lock(_lock) {
				if(_isDisposed) {
					return false;
				}
				_listWaiting.Add((apiSavedScreen,call));
				return true;
			}
		}

		private bool IsBeforeLast() {
			lock(_lock) {
				return _apiSavedScreen==null && !_isLast && !_isDisposed;
			}
		}

		private bool IsEnded() {
			lock(_lock) {
				return _isDisposed;
			}
		}

		///<summary>Nothing that goes wrong with a screen may fail a save that is done.</summary>
		private static void Tell(Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("A save could not tell its screen: "+ex.GetType().Name);
			}
		}

		///<summary>For ApiSession, before a call is sent: names the screen in it. Null: it is no save, or of no open screen. What the program sends by itself is of none.</summary>
		internal static Notice? Begin(ApiCall apiCall) {
			ApiSaveScope? apiSaveScope=_asyncLocalScope.Value;
			if(apiSaveScope==null || apiCall.IsBackground || !apiCall.Operation.IsSave) {
				return null;
			}
			List<IApiSavedScreen> listScreens=new List<IApiSavedScreen>();
			ApiSaveScope? apiSaveScopeSeveral=null;
			for(;apiSaveScope!=null;apiSaveScope=apiSaveScope._apiSaveScopeOuter) {
				if(apiSaveScope._apiSavedScreen!=null && !apiSaveScope.IsEnded() && !listScreens.Contains(apiSaveScope._apiSavedScreen)) {
					listScreens.Add(apiSaveScope._apiSavedScreen);
				}
				if(apiSaveScope.IsBeforeLast()) {
					apiSaveScopeSeveral=apiSaveScope;//the outermost one decides
				}
			}
			return listScreens.Count==0 ? null : new Notice(apiCall,listScreens,apiSaveScopeSeveral);
		}

		///<summary>Tests set their own.</summary>
		public static Func<TimeSpan,System.Threading.Tasks.Task> FuncWait { get; set; }=System.Threading.Tasks.Task.Delay;

		///<summary>The server finishes by itself a save of money that was cut off, in about a minute, and the split of a claim in two: the open screens are asked for again then, whether or not an event
		///told of it. A screen that was closed meanwhile asks nothing.</summary>
		private static async System.Threading.Tasks.Task AskAgainWhenFinished(List<IApiSavedScreen> listScreens) {
			for(int i=0;i<2;i++) {
				await FuncWait(TimeSpan.FromSeconds(75)).ConfigureAwait(false);
				foreach(IApiSavedScreen apiSavedScreen in listScreens) {
					Tell(() => apiSavedScreen.SaveFailed(apiSavedScreen.BeginSave(false),isOutcomeUnknown:true));
				}
			}
		}

		///<summary>One save on its way, and the screens that hear of it.</summary>
		internal sealed class Notice {
			private readonly ApiCall _apiCall;
			private readonly ApiSaveScope? _apiSaveScopeSeveral;
			private readonly IApiSavedScreen? _apiSavedScreenNamed;
			private readonly List<(IApiSavedScreen screen,ApiFreshnessCall call)> _listCalls=new List<(IApiSavedScreen screen,ApiFreshnessCall call)>();

			internal Notice(ApiCall apiCall,List<IApiSavedScreen> listScreens,ApiSaveScope? apiSaveScopeSeveral) {
				_apiCall=apiCall;
				_apiSaveScopeSeveral=apiSaveScopeSeveral;
				if(apiSaveScopeSeveral==null && apiCall.Screen==null) {
					foreach(IApiSavedScreen apiSavedScreen in listScreens) {
						ApiNamedScreen? apiNamedScreen=apiSavedScreen.GetNamed(apiCall.Operation);
						if(apiNamedScreen!=null && !apiNamedScreen.IsTooLong && apiCall.Operation.Screens.Contains(apiNamedScreen.Operation.OperationId)) {
							_apiSavedScreenNamed=apiSavedScreen;
							apiCall.Screen=apiNamedScreen;
							break;
						}
					}
				}
				foreach(IApiSavedScreen apiSavedScreen in listScreens) {
					Tell(() => _listCalls.Add((apiSavedScreen,apiSavedScreen.BeginSave(apiSaveScopeSeveral!=null || apiSavedScreen==_apiSavedScreenNamed))));
				}
			}

			internal void Answered(ApiAsOf? asOf,ApiNamedScreenAnswer? apiNamedScreenAnswer) {
				TakeNameBack();
				foreach((IApiSavedScreen screen,ApiFreshnessCall call) in _listCalls) {
					Tell(() => {
						if(_apiSaveScopeSeveral==null) {
							screen.SaveAnswered(call,asOf,screen==_apiSavedScreenNamed ? apiNamedScreenAnswer : null);
							return;
						}
						screen.SaveDone(call,asOf);
						if(!_apiSaveScopeSeveral.TryWait(screen,call)) {
							screen.SaveAnswered(call,asOf,null);
						}
					});
				}
			}

			internal void Failed(Exception exception) {
				TakeNameBack();
				bool isOutcomeUnknown=exception is OperationCanceledException || exception is ApiPreconditionFailedException || (exception is ApiException apiException && (apiException.IsMaybeDone || apiException.Code=="idempotency_in_progress"));
				foreach((IApiSavedScreen screen,ApiFreshnessCall call) in _listCalls) {
					Tell(() => screen.SaveFailed(call,isOutcomeUnknown));
				}
				if(exception is ApiException apiExceptionMoney && (Ledger.MoneySaves.IsMaybeUnfinished(apiExceptionMoney) || Ledger.MoneySaves.IsAnotherUnfinished(apiExceptionMoney.Status,apiExceptionMoney.Code))) {
					_=AskAgainWhenFinished(_listCalls.Select(x => x.screen).ToList());
				}
			}

			///<summary>The caller may send the same call again, perhaps for another screen.</summary>
			private void TakeNameBack() {
				if(_apiSavedScreenNamed!=null) {
					_apiCall.Screen=null;
				}
			}
		}
	}
}

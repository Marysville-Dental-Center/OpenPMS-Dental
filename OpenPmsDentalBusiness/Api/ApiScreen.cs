// API-READS, piece S3 (docs/specs/api-reads.md, section 15; docs/port-notes/READS-S3.md): one open screen that is one question: a patient's module, a list. It is told what to show and never waits; the window
// draws what it gets. The whole chain of the background reads is in it: the session, ApiScreenRefresh (events, saves, the version) and ApiSaveScope through Saved. The schedule, whose pinboard is part of
// the question, has its own (AppointmentPeriodScreen).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using CodeBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>What a screen asks. Two are equal when they ask the same.</summary>
	public interface IApiScreenAsked {
		ApiCall MakeCall();
		///<summary>As a save names it, so that its answer brings the screen. Null when no header holds it.</summary>
		ApiNamedScreen? ToNamed();
		///<summary>What events are compared with.</summary>
		ApiScreenScope ToScope();
		///<summary>Whether it asks for another part or view of the same record, whose opening is written down already: the API then writes no second one.</summary>
		bool IsSameOpening(IApiScreenAsked apiScreenAskedBefore) => false;
		///<summary>What the window saves before it is asked, for the first time; its answer brings the screen when it can. Null for nearly every window.</summary>
		ApiFirstSave? FirstSave => null;
	}

	///<summary>A list whose answer comes in pages (Offset, Next, Items): all of them are asked for before it is drawn, so that whoever chooses all rows or prints has them all.</summary>
	public interface IApiListAsked:IApiScreenAsked {
		///<summary>Only the first page is asked for: the list is shown up to its Limit until somebody wants all of it.</summary>
		bool IsFirstPageOnly => false;
	}

	///<summary>All methods are called on the window's thread, and it calls the window there. TData: an answer, made into what the window draws.</summary>
	public sealed class ApiScreen<TQuestion,TData>:IDisposable where TQuestion:class,IApiScreenAsked where TData:class {
		private readonly ApiScreenSurroundings _surroundings;
		private readonly ApiScreenSession _apiScreenSession;
		private readonly string _name;
		private readonly Func<TQuestion,JsonObject,TData> _funcRead;
		private readonly Action<TData> _actionDraw;
		private readonly Action<ScreenLoadState,Exception?> _actionState;
		private readonly Action<bool>? _actionChanged;
		private readonly List<Action> _listFollowers=new List<Action>();
		///<summary>They wait for an answer that has all that is known to be missing.</summary>
		private readonly List<Action> _listFollowersOfCurrent=new List<Action>();
		private ApiScreenRefresh<TData>? _apiScreenRefresh;
		///<summary>An answer to this question has come: a later one is no second opening of what it shows.</summary>
		private volatile bool _isOpened;
		private bool _isDisposed;

		///<param name="name">For the log: the screen's name, never data.</param>
		///<param name="funcRead">Makes of the answer what the window draws, off its thread. Throws ApiException for one that cannot be used.</param>
		///<param name="actionDraw">It must not save or wait for a thread: what comes after the drawing goes through WhenShown.</param>
		///<param name="actionState">Gets each new state after the drawing, and for Failed why. Failed only when nothing of the question is shown; what is shown stays.</param>
		///<param name="actionChanged">For a list that staff work through, which never fills by itself (ApiScreenRefresh): gets true when something in it changed, false when it is drawn anew.</param>
		public ApiScreen(ApiScreenSurroundings apiScreenSurroundings,string name,Func<TQuestion,JsonObject,TData> funcRead,Action<TData> actionDraw,Action<ScreenLoadState,Exception?> actionState,
			Action<bool>? actionChanged=null)
		{
			_surroundings=apiScreenSurroundings;
			_name=name;
			_funcRead=funcRead;
			_actionDraw=actionDraw;
			_actionState=actionState;
			_actionChanged=actionChanged;
			_apiScreenSession=new ApiScreenSession(apiScreenSurroundings,name,BeginRefresh,x => SetState(ScreenLoadState.Failed,x),() => Question!=null && _apiScreenRefresh==null);
		}

		public ScreenLoadState State { get; private set; }

		///<summary>The answer that is drawn; null while it is that of another question.</summary>
		public TData? Shown { get; private set; }

		///<summary>Until when what is shown is known to be right; null while nothing of the question is shown.</summary>
		public ApiShownAsOf? ShownAsOf => State==ScreenLoadState.Shown ? _apiScreenRefresh?.ShownAsOf : null;

		///<summary>Null before the first, and after Leave.</summary>
		public TQuestion? Question { get; private set; }

		///<summary>For ApiSaveScope.For: the saves made from the screen bring it with their answer. Null before the session is open.</summary>
		public IApiSavedScreen? Saved => _apiScreenRefresh;

		///<summary>Somebody else signed in since: what the window still shows is not for them.</summary>
		public bool IsOfAnotherSignIn => _apiScreenSession.IsOfAnotherSignIn;

		///<summary>Shows what the question asks. The same question as before costs no call unless something changed meanwhile; isAnew (Refresh) asks in any case. Another one gives up what was asked before.</summary>
		public void Ask(TQuestion question,bool isAnew=false) {
			if(_isDisposed) {
				return;
			}
			if(IsOfAnotherSignIn) {
				Leave();
				_apiScreenSession.End();
			}
			if(!question.Equals(Question)) {
				EndRefresh();
				_listFollowers.Clear();//they waited for another
				_isOpened=_isOpened && Question!=null && question.IsSameOpening(Question);
				_listFollowersOfCurrent.Clear();
				Question=question;
				SetState(ScreenLoadState.Loading,null);
				_apiScreenSession.Open();
				return;
			}
			if(isAnew && State==ScreenLoadState.Failed) {
				SetState(ScreenLoadState.Loading,null);
			}
			if(_apiScreenRefresh==null) {//the session is being opened, or could not be
				_apiScreenSession.Open();
			}
			else if(isAnew) {
				_apiScreenRefresh.Refresh();
			}
			else {
				_apiScreenRefresh.Check();
			}
		}

		///<summary>Does it once what was asked for is shown, never before this returns. Dropped when something else is asked for meanwhile.</summary>
		public void WhenShown(Action action) {
			if(_isDisposed || Question==null) {
				return;
			}
			_listFollowers.Add(action);
			if(State==ScreenLoadState.Shown) {
				_surroundings.ActionInvoke(RunFollowers);//after what a save brought, which is on its way to the window already
			}
		}

		///<summary>What is shown has all that this computer knows of: no event and no save says that something changed since.</summary>
		public bool IsCurrent => State==ScreenLoadState.Shown && _apiScreenRefresh?.Freshness.IsOutOfDate==false;

		///<summary>As WhenShown, but when a save or an event says that what is shown has changed, only once the answer with the change is shown. When there is none to be had, with what is shown.</summary>
		public void WhenCurrent(Action action) {
			WhenShown(() => {
				if(IsCurrent) {
					action();
					return;
				}
				_listFollowersOfCurrent.Add(action);
			});
		}

		///<summary>An answer was drawn or said that nothing changed; isFailed: there was none.</summary>
		private void Answered(ApiScreenRefresh<TData>? apiScreenRefresh,bool isFailed=false) {
			if(apiScreenRefresh==null || apiScreenRefresh!=_apiScreenRefresh || State!=ScreenLoadState.Shown || _listFollowersOfCurrent.Count==0 || !(isFailed || IsCurrent)) {
				return;
			}
			_listFollowers.AddRange(_listFollowersOfCurrent);
			_listFollowersOfCurrent.Clear();
			_surroundings.ActionInvoke(RunFollowers);
		}

		///<summary>Nobody sees the screen now, or it shows nothing: it asks nothing until the next Ask, which is an opening again.</summary>
		public void Leave() {
			EndRefresh();
			_listFollowers.Clear();
			_listFollowersOfCurrent.Clear();
			Question=null;
			Shown=null;
			State=ScreenLoadState.Loading;
		}

		///<summary>For a screen that comes in pages: whether a further page belongs to what is shown. Null: not known yet, as the events up to there have not come.</summary>
		public bool? IsOfSameState(ApiAsOf apiAsOf) {
			return _apiScreenRefresh==null ? (bool?)false : _apiScreenRefresh.IsSameState(apiAsOf);
		}

		///<summary>What is shown and its further pages do not belong together: from the start, by itself. What is shown stays meanwhile.</summary>
		public void ReadFromStart() {
			_apiScreenRefresh?.Freshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
			_apiScreenRefresh?.Check();
		}

		///<summary>A further page shows these patients too: their events concern the screen from now on. When something of theirs changes, the whole is asked for, as the version of the first page says nothing
		///of the others.</summary>
		public void AddPatients(IReadOnlyCollection<long> patNums) {
			_apiScreenRefresh?.AddPatients(patNums);
		}

		private void BeginRefresh() {
			TQuestion? question=Question;
			if(question==null || _apiScreenRefresh!=null) {
				return;
			}
			ApiScreenRefresh<TData>? apiScreenRefresh=null;
			apiScreenRefresh=new ApiScreenRefresh<TData>(new ApiScreenDescription(_name,question.MakeCall().Operation.ChangedBy!,question.ToScope(),_surroundings.FuncGetTimeZone()),
				async (apiScreenQuestion,cancellationToken) => {
					ApiScreenAnswer<TData>? apiScreenAnswer=SaveFirst(question);
					if(apiScreenAnswer!=null) {
						return apiScreenAnswer;
					}
					ApiCall apiCall=question.MakeCall();
					apiCall.IsBackground=apiScreenQuestion.Why==ApiScreenWhy.ByItself;
					apiCall.IsReread|=_isOpened;
					return await ApiScreenReads.ReadAsync(apiCall,apiScreenQuestion,x => _funcRead(question,x),cancellationToken,question is IApiListAsked { IsFirstPageOnly: false } ? question.MakeCall : (Func<ApiCall>?)null).ConfigureAwait(false);
				},
				x => Draw(apiScreenRefresh!,x),
				_surroundings.ActionInvoke,_apiScreenSession.Stream!,_surroundings.TimeProvider_,
				apiScreenInSaves:new ApiScreenInSaves<TData>(question.ToNamed(),x => ApiScreenReads.ReadSaved(x,y => _funcRead(question,y))),
				actionFailed:x => Failed(apiScreenRefresh!,x),actionAnswered:() => Answered(apiScreenRefresh),actionChanged:_actionChanged==null ? (Action<bool>?)null : x => Changed(apiScreenRefresh!,x));
			_apiScreenRefresh=apiScreenRefresh;
			apiScreenRefresh.Start();
		}

		///<summary>Off the window's thread. Null: the screen is still to be asked for.</summary>
		private ApiScreenAnswer<TData>? SaveFirst(TQuestion question) {
			ApiNamedScreenAnswer? apiNamedScreenAnswer=question.FirstSave?.Run(question.ToNamed());
			if(apiNamedScreenAnswer?.Outcome!=ApiNamedScreenOutcome.There) {
				return null;
			}
			try {
				return ApiScreenReads.ReadSaved(apiNamedScreenAnswer,x => _funcRead(question,x));
			}
			catch(ApiException ex) {
				ApiLog.Write(_name+": what the first save brought cannot be used: "+ex.ToLogLine());
				return null;
			}
		}

		private void Draw(ApiScreenRefresh<TData> apiScreenRefresh,TData data) {
			if(apiScreenRefresh!=_apiScreenRefresh || IsOfAnotherSignIn) {
				return;
			}
			_isOpened=true;
			Shown=data;
			try {
				_actionDraw(data);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//half a drawing is not left without a word
				SetState(ScreenLoadState.Failed,ex);
				throw;//for the log
			}
			SetState(ScreenLoadState.Shown,null);
			if(_listFollowers.Count>0) {
				_surroundings.ActionInvoke(RunFollowers);
			}
		}

		private void Failed(ApiScreenRefresh<TData> apiScreenRefresh,Exception? exception) {
			if(apiScreenRefresh==_apiScreenRefresh && State!=ScreenLoadState.Shown) {
				SetState(ScreenLoadState.Failed,exception);
			}
			Answered(apiScreenRefresh,isFailed:true);
		}

		private void Changed(ApiScreenRefresh<TData> apiScreenRefresh,bool isChanged) {
			if(apiScreenRefresh==_apiScreenRefresh && !IsOfAnotherSignIn) {
				_actionChanged!(isChanged);
			}
		}

		private void RunFollowers() {
			while(!_isDisposed && State==ScreenLoadState.Shown && _listFollowers.Count>0) {//what one does may ask for something else
				Action action=_listFollowers[0];
				_listFollowers.RemoveAt(0);
				action();
			}
		}

		private void SetState(ScreenLoadState screenLoadState,Exception? exception) {
			if(screenLoadState!=ScreenLoadState.Shown) {
				Shown=null;
			}
			State=screenLoadState;
			_actionState(screenLoadState,exception);
		}

		private void EndRefresh() {
			_apiScreenRefresh?.Dispose();
			_apiScreenRefresh=null;
		}

		public void Dispose() {
			_isDisposed=true;
			Leave();
			_apiScreenSession.Dispose();
		}
	}
}

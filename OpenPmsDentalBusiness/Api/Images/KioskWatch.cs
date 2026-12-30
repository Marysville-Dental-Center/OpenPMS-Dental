// READS-FORMS (docs/port-notes/READS-FORMS.md, section 7): what a kiosk and the kiosk manager have in common: they show what the API says, again after each event that concerns them, and never keep the window
// waiting. While no events come, or the last answer didn't, Check asks again. Kept out of the windows so that it can be tested without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>All methods are called on the window's thread, and it calls the window there.</summary>
	public sealed class KioskWatch<TData>:IDisposable where TData:class {
		private readonly Func<TData?> _funcRead;
		private readonly Action<TData?> _actionShow;
		private readonly Action<bool> _actionConnected;
		private readonly Func<ApiEvent,bool> _funcIsConcerned;
		private readonly ApiEventRefresh<int,Answer> _apiEventRefresh;
		private readonly ApiEventStream? _apiEventStream;
		private readonly List<ApiEventSubscription> _listApiEventSubscriptions;
		private bool _isAnswered;
		private int _numAsked;
		///<summary>Answers to earlier questions are old: something was changed here since.</summary>
		private int _numFirstWanted;
		private bool _isDisposed;

		private sealed class Answer {
			public TData? Data;
			public bool IsRead;
		}

		///<param name="name">For the log: the window's name, never data.</param>
		///<param name="funcRead">Off the window's thread. Null is an answer too (a kiosk that was removed).</param>
		///<param name="actionConnected">After each answer, and after each one that didn't come.</param>
		///<param name="arrayPatterns">The events, of which funcIsConcerned says whether they concern the window.</param>
		public KioskWatch(string name,ApiEventStream? apiEventStream,Func<TData?> funcRead,Action<TData?> actionShow,Action<bool> actionConnected,Func<ApiEvent,bool> funcIsConcerned,Action<Action> actionInvoke,
			params string[] arrayPatterns)
		{
			_apiEventStream=apiEventStream;
			_funcRead=funcRead;
			_actionShow=actionShow;
			_actionConnected=actionConnected;
			_funcIsConcerned=funcIsConcerned;
			_apiEventRefresh=new ApiEventRefresh<int,Answer>(name,_ => Read(name),Show,actionInvoke);
			_listApiEventSubscriptions=apiEventStream==null ? new List<ApiEventSubscription>()
				: arrayPatterns.Select(x => apiEventStream.Subscribe(x,Hear,Request,actionInvoke,isRereadOnConnect:true)).ToList();
		}

		///<summary>Asks now, or once more after the call that is on its way.</summary>
		public void Request() {
			if(!_isDisposed) {
				_apiEventRefresh.Request(++_numAsked);
			}
		}

		///<summary>After a change made here: an answer that was on its way before it is not shown any more.</summary>
		public void RequestAfterChange() {
			_numFirstWanted=_numAsked+1;
			Request();
		}

		///<summary>For a timer: asks only when nobody else would.</summary>
		public void Check() {
			if(!_isAnswered || _apiEventStream==null || !_apiEventStream.IsConnected) {
				Request();
			}
		}

		internal void Hear(IReadOnlyList<ApiEvent> listApiEvents) {
			if(listApiEvents.Any(_funcIsConcerned)) {
				Request();
			}
		}

		private Answer Read(string name) {
			try {
				return new Answer { Data=_funcRead(),IsRead=true };
			}
			catch(ApiException ex) {
				ApiLog.Write(name+": no answer: "+ex.Code+" "+ex.Status);
				return new Answer();
			}
		}

		private void Show(int numAsked,Answer answer) {
			if(_isDisposed || numAsked<_numFirstWanted) {
				return;
			}
			_isAnswered=answer.IsRead;
			_actionConnected(answer.IsRead);
			if(answer.IsRead) {
				_actionShow(answer.Data);
			}
		}

		public void Dispose() {
			_isDisposed=true;
			_listApiEventSubscriptions.ForEach(x => x.Dispose());
			_apiEventRefresh.Dispose();
		}
	}
}

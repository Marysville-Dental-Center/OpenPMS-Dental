// CRM-1c: the inbox count read again after every action (docs/specs/crm.md, section 12.16; owner, 2026-12-02), out of the windows and tested
// without one. The count is the OpenPMS API's (countCommInbox), never worked out locally. Rapid actions are coalesced: while a read is on its way,
// any number of actions add one read after it. Each read, the poll's too, takes a ticket, and an answer is shown only when no later read's answer
// was shown already, so a poll sent before an action and answered after the action's read never brings the old count back. The read and the
// threads are passed in: the program reads on a background thread and shows the answer on the UI thread; the tests run them as they choose.
// Used on one thread (the UI thread); no static mutable state.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api.Comm {
	///<summary>The inbox count after every action (crm.md 12.16). One per sign-in (CrmHost makes it with the sign-in's CRM). Every public member is called
	///on the UI thread.</summary>
	public sealed class CrmCountRefresh {
		private readonly Func<CountCommInboxResponse> _funcRead;
		private readonly Action<Action> _actionRunInBackground;
		private readonly Action<Action> _actionOnUiThread;
		private readonly Action<CountCommInboxResponse> _actionShow;
		private readonly Action<ApiException> _actionFailed;
		private bool _isReading;
		private bool _isPending;
		private long _ticketLast;
		private long _ticketShown;

		///<summary>funcRead: countCommInbox (run by actionRunInBackground, off the UI thread). actionOnUiThread: runs its action on the UI thread (and may
		///drop it after a log off). actionShow: shows a count (the badge and the Inbox tab). actionFailed: a read after an action failed.</summary>
		public CrmCountRefresh(Func<CountCommInboxResponse> funcRead,Action<Action> actionRunInBackground,Action<Action> actionOnUiThread,
			Action<CountCommInboxResponse> actionShow,Action<ApiException> actionFailed)
		{
			_funcRead=funcRead;
			_actionRunInBackground=actionRunInBackground;
			_actionOnUiThread=actionOnUiThread;
			_actionShow=actionShow;
			_actionFailed=actionFailed;
		}

		///<summary>Whether a read after an action is on its way.</summary>
		public bool IsReading {
			get {
				return _isReading;
			}
		}

		///<summary>How many reads have started (the poll's and the actions'), for the tests.</summary>
		public long CountReadsStarted {
			get {
				return _ticketLast;
			}
		}

		///<summary>An action succeeded: reads the count now, or, while a read is on its way, once more after it (however many actions come meanwhile).
		///</summary>
		public void RequestAfterAction() {
			if(_isReading) {
				_isPending=true;
				return;
			}
			StartRead();
		}

		///<summary>A read starts that is not an action's (the poll's, which reads the count with the status): its ticket, for IsNewest.</summary>
		public long BeginRead() {
			_ticketLast++;
			return _ticketLast;
		}

		///<summary>A read's answer came: true when it is to be shown, that is when no read started after it has been shown already; it is then the count
		///shown.</summary>
		public bool IsNewest(long ticket) {
			if(ticket<=_ticketShown) {
				return false;
			}
			_ticketShown=ticket;
			return true;
		}

		private void StartRead() {
			_isReading=true;
			_isPending=false;
			long ticket=BeginRead();
			_actionRunInBackground(() => {
				CountCommInboxResponse? countCommInboxResponse=null;
				ApiException? apiException=null;
				try {
					countCommInboxResponse=_funcRead();
				}
				catch(ApiException ex) {
					apiException=ex;
				}
				_actionOnUiThread(() => EndRead(ticket,countCommInboxResponse,apiException));
			});
		}

		private void EndRead(long ticket,CountCommInboxResponse? countCommInboxResponse,ApiException? apiException) {
			_isReading=false;
			if(countCommInboxResponse!=null && IsNewest(ticket)) {
				_actionShow(countCommInboxResponse);
			}
			if(apiException!=null) {
				_actionFailed(apiException);
			}
			if(_isPending) {
				StartRead();
			}
		}
	}
}

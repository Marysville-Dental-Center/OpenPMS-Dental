// READS-SIGNALS (docs/port-notes/READS-SIGNALS.md): the main window's part of what the OpenPMS API's events tell in place of the refresh signals: every window that listens to signals gets them, and the
// lights of the messages follow. Nothing of it runs while the lists are read from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		private EventSignals? _eventSignals;
		///<summary>When the newest message was sent that this computer has shown: a click on a light acknowledges none that came later.</summary>
		private DateTime _dateTimeSigMessageShown;

		private void StartEventSignals(ApiEventStream apiEventStream) {
			ListsInMemory? listsInMemory=EventSignals.IsOn() ? ApiLists.GetIfOn() : null;
			if(listsInMemory==null) {
				return;
			}
			_eventSignals=new EventSignals(listsInMemory,apiEventStream,TimeProvider.System,x => x==null ? SigMessages.RefreshCurrentButState() : SigMessages.GetSigMessages(x.ToList()),
				listSignalods => InvokeIfOpen(() => ProcessEventSignals(listSignalods)),(listSigMessages,isAll) => InvokeIfOpen(() => ShowSigMessages(listSigMessages,isAll)));
			_eventSignals.Start();
		}

		private void EndEventSignals() {
			_eventSignals?.Dispose();
			_eventSignals=null;
		}

		///<summary>As SignalsTick does with those of the database; the lists are here already.</summary>
		private void ProcessEventSignals(List<Signalod> listSignalods) {
			if(!Security.IsUserLoggedIn) {
				return;
			}
			if(listSignalods.Exists(x => x.IType==InvalidType.Security)) {
				ODException.SwallowAndLogAnyException("Events, the signed-in user",Security.SyncCurUser);
			}
			foreach(FormODBase formODBase in FormODBase.ListODFormsSubscribed.ToList()) {
				try {
					formODBase.ProcessSignals(listSignalods);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("Events: "+formODBase.GetType().Name+" could not show a change: "+ex.GetType().Name);
				}
			}
		}

		///<summary>isAll: all that are not acknowledged, after changes that were not told one by one; no sound is played for them.</summary>
		private void ShowSigMessages(List<SigMessage> listSigMessages,bool isAll) {
			if(!Security.IsUserLoggedIn) {
				return;
			}
			if(isAll) {
				controlManage.RefreshMessages();//also what was acknowledged meanwhile
				FillSignalButtonsAnew(listSigMessages);
				return;
			}
			controlManage.LogMsgs(listSigMessages);
			FillSignalButtons(listSigMessages);
			BeginPlaySoundsThread(listSigMessages);
		}

		///<summary>Up to when a click on a light acknowledges.</summary>
		private DateTime GetDateTimeSigMessagesShown() {
			return EventSignals.IsOn() ? _dateTimeSigMessageShown : Signalods.DateTRegularPrioritySignalLastRefreshed;
		}

		///<summary>Reads the lists of these types again on this computer.</summary>
		private void RefreshCaches(bool doRefreshServerCache,InvalidType[] arrayITypes) {
			if(_eventSignals==null) {
				Cache.Refresh(doRefreshServerCache,arrayITypes);
				return;
			}
			_eventSignals.RunOwn(() => Cache.Refresh(doRefreshServerCache,arrayITypes));
		}
	}
}

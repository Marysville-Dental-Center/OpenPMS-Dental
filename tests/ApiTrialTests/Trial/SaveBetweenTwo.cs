// Two people at once, one's save between two steps of the other's window (docs/specs/api-trial.md, 4.8).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;

namespace ApiTrialTests {
	///<summary>One of the two people of a pair (TrialRace.SavedBefore), each in a process of its own. The first one's save waits until the second one asks for a named operation; the second one's question
	///waits until that save is answered. No chance and no pause decides what comes first.</summary>
	internal sealed class SaveBetweenTwo:IDisposable {
		///<summary>Long enough for a window to open and be filled in on a busy computer, and shorter than the program waits for an answer.</summary>
		private static readonly TimeSpan _limitUsual=TimeSpan.FromSeconds(20);
		private const string NOT_TAKEN="The first one's save was not taken.";
		private readonly EventWaitHandle _eventAsked;
		private readonly EventWaitHandle _eventSaved;
		private readonly bool _isFirst;
		private readonly string _operationIdSave;
		private readonly string _operationIdBefore;
		private readonly int _timesAsked;
		private readonly TimeSpan _limit;
		private readonly object _lock=new object();
		private int _countAsked;
		private bool _isWaited;
		private bool _isNextSeen;
		private string _notMetWait="";

		///<summary>operationIdSave: this person's own, of TrialRace.MeetAt.</summary>
		public SaveBetweenTwo(string name,bool isFirst,string operationIdSave,string operationIdBefore,int timesAsked,TimeSpan? limit=null) {
			_eventAsked=new EventWaitHandle(false,EventResetMode.ManualReset,name+"-asked");
			_eventSaved=new EventWaitHandle(false,EventResetMode.ManualReset,name+"-saved");
			_isFirst=isFirst;
			_operationIdSave=operationIdSave;
			_operationIdBefore=operationIdBefore;
			_timesAsked=timesAsked;
			_limit=limit??_limitUsual;
			NotMet=isFirst ? "The first one's save \""+operationIdSave+"\" was not sent." : "\""+operationIdBefore+"\" was not asked "+timesAsked+" times.";
		}

		///<summary>"" when the two met as the pair wants it.</summary>
		public string NotMet { get; private set; }

		///<summary>Before a request goes out.</summary>
		public void Wait(string operationId) {
			lock(_lock) {
				if(_isWaited) {
					if(!_isFirst && !_isNextSeen) {
						_isNextSeen=true;
						if(operationId==_operationIdSave) {
							NotMet=_notMetWait;
						}
						else {
							NotMet="After \""+_operationIdBefore+"\" came \""+operationId+"\", not \""+_operationIdSave+"\": the save stood at another place.";
						}
					}
					return;
				}
				if(_isFirst) {
					if(operationId!=_operationIdSave) {
						return;
					}
				}
				else if(operationId!=_operationIdBefore || ++_countAsked<_timesAsked) {
					return;
				}
				_isWaited=true;
			}
			if(_isFirst) {
				NotMet=_eventAsked.WaitOne(_limit) ? NOT_TAKEN : "The second one did not ask in time.";
				return;
			}
			_eventAsked.Set();
			_notMetWait=_eventSaved.WaitOne(_limit) ? "" : "The first one did not save in time.";
			NotMet="After \""+_operationIdBefore+"\" came nothing.";
		}

		///<summary>After the answer. A save that was refused is none.</summary>
		public void SetAnswered(string operationId,bool isSuccess) {
			if(!_isFirst || !_isWaited || operationId!=_operationIdSave || !isSuccess) {
				return;
			}
			if(NotMet==NOT_TAKEN) {
				NotMet="";
			}
			_eventSaved.Set();
		}

		public void Dispose() {
			_eventAsked.Dispose();
			_eventSaved.Dispose();
		}
	}
}

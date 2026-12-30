// READS-SIGNALS (docs/port-notes/READS-SIGNALS.md): what the refresh signals of the database told this program, told by the OpenPMS API's events while everything is read through it: a list in memory that
// came anew, appointments and schedules, e-mails, the kiosk, and the messages behind the lights. The windows that listen get the same signals as before, which no longer come from a table; none is written.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	using Task=System.Threading.Tasks.Task;

	///<summary>One for each sign-in's event stream. Tells on a thread of its own, one time after the other; what comes meanwhile is told together.</summary>
	public sealed class EventSignals:IApiEventFollower,IDisposable {
		///<summary>How often the messages are asked for while the stream is not open. A shutdown is told by the heartbeat then, and everything else shows when the stream is back.</summary>
		public static readonly TimeSpan GapWithoutStream=TimeSpan.FromMinutes(1);
		private const string RESOURCE_MESSAGES="sigmessage.";
		private static readonly (string family,InvalidType invalidType)[] _arrayFamilies=new[] {
			("appointment.",InvalidType.Appointment),("schedule.",InvalidType.Schedules),("scheduleop.",InvalidType.Schedules),("emailmessage.",InvalidType.EmailMessages),
			("frontdesk.kiosk.",InvalidType.Kiosk) };
		private readonly object _lock=new object();
		private readonly ListsInMemory _listsInMemory;
		private readonly ApiEventStream _apiEventStream;
		private readonly TimeProvider _timeProvider;
		private readonly Func<IReadOnlyList<long>?,List<SigMessage>> _funcReadMessages;
		private readonly Action<List<Signalod>> _actionSignals;
		private readonly Action<List<SigMessage>,bool> _actionMessages;
		private readonly Action<string> _actionLog;
		///<summary>Under _lock, as all below.</summary>
		private readonly List<Signalod> _listWaiting=new List<Signalod>();
		private readonly HashSet<long> _hashSetMessageNums=new HashSet<long>();
		private bool _isAllMessages;
		private bool _isTelling;
		private bool _isDisposed;
		private long? _timestampMessages;
		///<summary>Messages were told that could not be read.</summary>
		private bool _isMessagesOwed;
		///<summary>The thread that reads lists for a change that this program made itself: whoever made it draws.</summary>
		private int _threadIdOwn;

		///<param name="funcReadMessages">These messages; null: all that are not acknowledged.</param>
		///<param name="actionMessages">The messages, and whether they are all that are not acknowledged.</param>
		public EventSignals(ListsInMemory listsInMemory,ApiEventStream apiEventStream,TimeProvider timeProvider,Func<IReadOnlyList<long>?,List<SigMessage>> funcReadMessages,
			Action<List<Signalod>> actionSignals,Action<List<SigMessage>,bool> actionMessages,Action<string>? actionLog=null)
		{
			_listsInMemory=listsInMemory;
			_apiEventStream=apiEventStream;
			_timeProvider=timeProvider;
			_funcReadMessages=funcReadMessages;
			_actionSignals=actionSignals;
			_actionMessages=actionMessages;
			_actionLog=actionLog??ApiLog.Write;
		}

		///<summary>Whether changes are told by events and no longer by the table of signals: the areas are read through the API all together, and the lists with them.</summary>
		public static bool IsOn() {
			return ApiLists.IsOn();
		}

		public ApiAsOf? Shows => null;

		public ApiAsOf? MustHave => null;

		public void Start() {
			_listsInMemory.Changed+=ListsInMemory_Changed;
			_apiEventStream.Follow(this);
		}

		///<summary>On the stream's thread.</summary>
		public void Hear(ApiEventNews apiEventNews) {
			switch(apiEventNews.Kind) {
				case ApiEventNewsKind.Event:
					ApiEvent apiEvent=apiEventNews.Event!;
					if(apiEvent.Type.StartsWith(RESOURCE_MESSAGES,StringComparison.Ordinal)) {
						Note(null,apiEvent.Key,isAllMessages:apiEvent.Key==null);
						return;
					}
					Signalod? signalod=FromEvent(apiEvent);
					if(signalod!=null) {
						Note(new[] { signalod },null,isAllMessages:false);
					}
					return;
				case ApiEventNewsKind.Lost:
				case ApiEventNewsKind.SeriesNew:
					Note(_arrayFamilies.Select(x => x.invalidType).Distinct().Select(x => new Signalod { IType=x }).ToArray(),null,isAllMessages:true);
					return;
			}
		}

		///<summary>What the event is as a signal; null when no window listens to it as one. Of an appointment the patient is told, as far as the event names one.</summary>
		public static Signalod? FromEvent(ApiEvent apiEvent) {
			(string family,InvalidType invalidType)=_arrayFamilies.FirstOrDefault(x => apiEvent.Type.StartsWith(x.family,StringComparison.Ordinal));
			if(family==null) {
				return null;
			}
			Signalod signalod=new Signalod { IType=invalidType };
			if(invalidType==InvalidType.Appointment && apiEvent.PatNum!=null) {
				signalod.FKeyType=KeyType.PatNum;
				signalod.FKey=apiEvent.PatNum.Value;
			}
			return signalod;
		}

		///<summary>The signals of lists that came anew.</summary>
		public static List<Signalod> FromLists(IEnumerable<string> listNames) {
			HashSet<string> hashSetNames=new HashSet<string>(listNames.Select(ListsInMemory.GetCacheName),StringComparer.Ordinal);
			return CacheLists.ByType.Where(x => x.Value.Any(hashSetNames.Contains)).Select(x => new Signalod { IType=x.Key }).ToList();
		}

		private void ListsInMemory_Changed(IReadOnlyList<ListChanged> listListsChanged) {
			if(Volatile.Read(ref _threadIdOwn)==Environment.CurrentManagedThreadId) {
				return;
			}
			List<Signalod> listSignalods=FromLists(listListsChanged.Where(x => x.Before!=null).Select(x => x.Name));
			if(listSignalods.Count>0) {
				Note(listSignalods,null,isAllMessages:false);
			}
		}

		///<summary>Runs what reads lists again after a save of this program: those are not told, as the caller draws them itself.</summary>
		public void RunOwn(Action action) {
			int threadIdBefore=Interlocked.Exchange(ref _threadIdOwn,Environment.CurrentManagedThreadId);
			try {
				action();
			}
			finally {
				Volatile.Write(ref _threadIdOwn,threadIdBefore);
			}
		}

		///<summary>Now and then, on any thread: while the stream is not open, or when a message could not be read, the lights that somebody waits for are asked for all the same.</summary>
		public void Tick() {
			if(!_apiEventStream.IsUserActive) {
				return;
			}
			lock(_lock) {
				if(_apiEventStream.IsConnected && !_isMessagesOwed) {
					return;
				}
				if(_timestampMessages!=null && _timeProvider.GetElapsedTime(_timestampMessages.Value)<GapWithoutStream) {
					return;
				}
			}
			Note(null,null,isAllMessages:true);
		}

		private void Note(IReadOnlyCollection<Signalod>? collectionSignalods,long? sigMessageNum,bool isAllMessages) {
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				foreach(Signalod signalod in collectionSignalods??Array.Empty<Signalod>()) {
					if(!_listWaiting.Exists(x => x.IType==signalod.IType && x.FKeyType==signalod.FKeyType && x.FKey==signalod.FKey)) {
						_listWaiting.Add(signalod);
					}
				}
				if(sigMessageNum!=null) {
					_hashSetMessageNums.Add(sigMessageNum.Value);
				}
				if(isAllMessages) {
					_isAllMessages=true;
					_timestampMessages=_timeProvider.GetTimestamp();
				}
				if(_isTelling) {
					return;
				}
				_isTelling=true;
			}
			Task.Run(Tell);
		}

		private void Tell() {
			while(true) {
				List<Signalod> listSignalods;
				List<long> listMessageNums;
				bool isAllMessages;
				lock(_lock) {
					listSignalods=_listWaiting.ToList();
					listMessageNums=_hashSetMessageNums.ToList();
					isAllMessages=_isAllMessages;
					if(_isDisposed || (listSignalods.Count==0 && listMessageNums.Count==0 && !isAllMessages)) {
						_isTelling=false;
						return;
					}
					_listWaiting.Clear();
					_hashSetMessageNums.Clear();
					_isAllMessages=false;
					_isMessagesOwed&=!isAllMessages;
				}
				if(listSignalods.Count>0) {
					Run("signals",() => _actionSignals(listSignalods));
				}
				//The numbers beside all: one that was acknowledged is not among all, and its light goes off.
				bool isDone=(listMessageNums.Count==0 || Run("messages",() => _actionMessages(_funcReadMessages(listMessageNums),false)))
					& (!isAllMessages || Run("messages",() => _actionMessages(_funcReadMessages(null),true)));
				if(!isDone) {
					lock(_lock) {
						_isMessagesOwed=true;
					}
				}
			}
		}

		private bool Run(string name,Action action) {
			try {
				action();
				return true;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_actionLog("Events: the "+name+" could not be told: "+((ex as ApiException)?.ToLogLine()??ex.GetType().Name));
				return false;
			}
		}

		///<summary>The sign-in ends: nothing more is told.</summary>
		public void Dispose() {
			lock(_lock) {
				_isDisposed=true;
				_listWaiting.Clear();
				_hashSetMessageNums.Clear();
			}
			_apiEventStream.Unfollow(this);
			_listsInMemory.Changed-=ListsInMemory_Changed;
		}
	}
}

// RD-1, L4 (docs/specs/api-reads.md, sections 3.3, 4.3 and 15.2): the lists in memory follow the events. An event says which lists may have changed (Events in the specification's table of lists), not
// what changed: those lists are asked for again with the versions held, several together and at most one call a second, whatever number of events came. What an event does not tell is found by comparing
// a list with the one before it: which preferences have another value, and that the signed-in user's permissions or clinics changed; the open screens are told of both.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	///<summary>One for each sign-in's event stream. Start it before the lists are asked for: a change while they are loaded is then not lost, since each list says of which moment it is. Its reads run in
	///the background; what a list changed is told to the screens on the thread that read it.</summary>
	public sealed class ReferenceDataFollower:IApiEventFollower,IDisposable {
		///<summary>From the beginning of one call to the beginning of the next.</summary>
		public static readonly TimeSpan Gap=ApiFreshness.GapForEvents;
		///<summary>After calls that failed, or that were answered with less than an event had told.</summary>
		private static readonly TimeSpan[] _arrayWaits=new[] { 1,2,5,10,30,60 }.Select(x => TimeSpan.FromSeconds(x)).ToArray();
		private static readonly TimeSpan _timeSpanInactiveCheck=TimeSpan.FromSeconds(5);
		private static readonly ApiScreenScope _apiScreenScopeAll=new ApiScreenScope();
		private readonly object _lock=new object();
		private readonly ListsInMemory _listsInMemory;
		private readonly ApiEventStream _apiEventStream;
		private readonly Func<long> _funcGetUserNum;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		private readonly IReadOnlyDictionary<string,ApiChangedBy> _dictChangedBy;
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		private readonly CancellationToken _cancellationToken;
		private readonly ITimer _timer;
		///<summary>By the name of the list, the last event that concerns it. Under _lock, as all below.</summary>
		private readonly Dictionary<string,ApiAsOf> _dictMustHave=new Dictionary<string,ApiAsOf>(StringComparer.Ordinal);
		///<summary>The lists to ask for whatever their numbers say, each with the count of when that was said.</summary>
		private readonly Dictionary<string,long> _dictForced=new Dictionary<string,long>(StringComparer.Ordinal);
		private long _countForced;
		private long? _timestampBegun;
		private int _countWaits;
		private bool _isReading;
		private bool _isRightsToTell;
		///<summary>The thread that reads the lists of the user again because the rights changed: what it finds is that same change.</summary>
		private int _threadIdRights;
		private bool _isDisposed;

		public ReferenceDataFollower(ListsInMemory listsInMemory,ApiEventStream apiEventStream,Func<long> funcGetUserNum,TimeProvider timeProvider,Action<string>? actionLog=null) {
			_listsInMemory=listsInMemory;
			_apiEventStream=apiEventStream;
			_funcGetUserNum=funcGetUserNum;
			_timeProvider=timeProvider;
			_actionLog=actionLog??ApiLog.Write;
			_cancellationToken=_cancellationTokenSource.Token;
			_dictChangedBy=listsInMemory.Kinds.Values.ToDictionary(x => x.Name,x => new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.All,x.Events.ToArray()) }),StringComparer.Ordinal);
			_timer=timeProvider.CreateTimer(x => Check(),null,Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
		}

		///<summary>None: every event is noted for its lists when it comes, so the stream need not keep it for them.</summary>
		public ApiAsOf? Shows => null;

		public ApiAsOf? MustHave => null;

		public void Start() {
			_listsInMemory.Changed+=ListsInMemory_Changed;
			_listsInMemory.Taken+=Check;
			_apiEventStream.Follow(this);
			Judge();
			Check();
		}

		///<summary>On the stream's thread.</summary>
		public void Hear(ApiEventNews apiEventNews) {
			switch(apiEventNews.Kind) {
				case ApiEventNewsKind.Event:
					NoteEvent(apiEventNews.Event!,apiEventNews.Series);
					break;
				case ApiEventNewsKind.Gap:
					Judge();
					break;
				case ApiEventNewsKind.Lost:
				case ApiEventNewsKind.SeriesNew:
					Force(_dictChangedBy.Keys);
					break;
				case ApiEventNewsKind.Connected:
					lock(_lock) {
						_countWaits=0;
					}
					break;
				case ApiEventNewsKind.UserBack:
					break;//nothing was asked meanwhile
				default:
					return;
			}
			Check();
		}

		private void NoteEvent(ApiEvent apiEvent,string series) {
			List<string> listNames=_dictChangedBy.Where(x => x.Value.IsConcerned(apiEvent,_apiScreenScopeAll)).Select(x => x.Key).ToList();
			if(series=="") {
				Force(listNames);//no number to compare
				return;
			}
			lock(_lock) {
				foreach(string listName in listNames) {
					if(!_dictMustHave.TryGetValue(listName,out ApiAsOf asOf) || asOf.Series!=series || asOf.Num<apiEvent.EventNum) {
						_dictMustHave[listName]=new ApiAsOf(series,apiEvent.EventNum);
					}
				}
			}
		}

		///<summary>The stream follows the events from some number on: a list from before it may miss something.</summary>
		private void Judge() {
			foreach(string listName in _dictChangedBy.Keys) {
				ApiAsOf? asOf=_listsInMemory.GetAsOf(listName);
				ApiAsOf? asOfMust=asOf==null ? null : _apiEventStream.History.GetMustHave(asOf.Value,x => _dictChangedBy[listName].IsConcerned(x,_apiScreenScopeAll));
				if(asOfMust==null) {
					continue;
				}
				lock(_lock) {
					if(!_dictMustHave.TryGetValue(listName,out ApiAsOf asOfNoted) || asOfNoted.Series!=asOfMust.Value.Series || asOfNoted.Num<asOfMust.Value.Num) {
						_dictMustHave[listName]=asOfMust.Value;
					}
				}
			}
		}

		private void Force(IEnumerable<string> listNames) {
			lock(_lock) {
				_countForced++;
				foreach(string listName in listNames) {
					_dictForced[listName]=_countForced;
				}
			}
		}

		///<summary>Under _lock. A list that is not held is asked for when it is first used, and is new then.</summary>
		private bool IsToAsk(string listName) {
			ApiAsOf? asOf=_listsInMemory.GetAsOf(listName);
			if(asOf==null) {
				return false;
			}
			//A number of another series says nothing; that the series is new is told by itself (SeriesNew).
			return _dictForced.ContainsKey(listName) || IsBehind(asOf.Value,_dictMustHave.TryGetValue(listName,out ApiAsOf asOfMust) ? asOfMust : (ApiAsOf?)null);
		}

		private static bool IsBehind(ApiAsOf asOf,ApiAsOf? asOfMust) {
			return asOfMust!=null && asOfMust.Value.Series==asOf.Series && asOfMust.Value.Num>asOf.Num;
		}

		///<summary>Asks when a list is out of date and the time has come, else sets the timer. Sends nothing on the caller's thread.</summary>
		private void Check() {
			List<string> listNames;
			long countForced;
			Dictionary<string,ApiAsOf> dictMustHave;
			bool isForRights;
			lock(_lock) {
				if(_isDisposed || _isReading) {
					return;
				}
				listNames=_dictChangedBy.Keys.Where(IsToAsk).ToList();
				isForRights=_isRightsToTell;
				if(listNames.Count==0 && !isForRights) {
					return;
				}
				if(!_apiEventStream.IsUserActive) {//while nobody uses the computer no question is sent
					SetTimer(_timeSpanInactiveCheck);
					return;
				}
				TimeSpan timeSpanWait=_countWaits==0 ? Gap : _arrayWaits[Math.Min(_countWaits,_arrayWaits.Length)-1];
				if(_timestampBegun!=null && _timeProvider.GetElapsedTime(_timestampBegun.Value)<timeSpanWait) {
					SetTimer(timeSpanWait-_timeProvider.GetElapsedTime(_timestampBegun.Value));
					return;
				}
				_timestampBegun=_timeProvider.GetTimestamp();
				_isReading=true;
				_isRightsToTell=false;
				countForced=_countForced;
				dictMustHave=new Dictionary<string,ApiAsOf>(_dictMustHave,StringComparer.Ordinal);
			}
			System.Threading.Tasks.Task.Run(() => Read(listNames,countForced,dictMustHave,isForRights));
		}

		private void Read(List<string> listNames,long countForced,Dictionary<string,ApiAsOf> dictMustHave,bool isForRights) {
			bool isDone=false;
			try {
				if(isForRights) {
					Volatile.Write(ref _threadIdRights,Environment.CurrentManagedThreadId);
				}
				if(listNames.Count>0) {
					_listsInMemory.Load(listNames,isAgain:false,isBackground:true,_cancellationToken);
				}
				isDone=true;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				if(!_cancellationToken.IsCancellationRequested) {
					_actionLog("Events: the lists in memory could not be read again: "+ex.GetType().Name+(ex is ApiException apiException ? " "+apiException.Status+" "+apiException.Code : ""));
				}
			}
			finally {
				if(isForRights) {
					Volatile.Write(ref _threadIdRights,0);
				}
			}
			lock(_lock) {
				_isReading=false;
				if(isDone) {
					foreach(string listName in listNames.Where(x => _dictForced.TryGetValue(x,out long count) && count<=countForced).ToList()) {
						_dictForced.Remove(listName);
					}
				}
				bool isBehind=listNames.Any(x => _listsInMemory.GetAsOf(x) is ApiAsOf asOf && IsBehind(asOf,dictMustHave.TryGetValue(x,out ApiAsOf asOfMust) ? asOfMust : (ApiAsOf?)null));
				_countWaits=isDone && !isBehind ? 0 : _countWaits+1;
				_isRightsToTell|=isForRights && !isDone;
			}
			if(isForRights && isDone) {
				_apiEventStream.NoteRightsChanged();//now that this computer has the new rights too
			}
			Check();
		}

		///<summary>On the thread that read, whoever asked for it: the events, a refresh, a save.</summary>
		private void ListsInMemory_Changed(IReadOnlyList<ListChanged> listListsChanged) {
			List<ListChanged> listAgain=listListsChanged.Where(x => x.Before!=null).ToList();
			HashSet<string> hashSetNames=new HashSet<string>(listAgain.SelectMany(GetPreferencesChanged),StringComparer.Ordinal);
			if(hashSetNames.Count>0) {
				_apiEventStream.NotePreferencesChanged(hashSetNames);
			}
			long userNum=_funcGetUserNum();
			if(Volatile.Read(ref _threadIdRights)==Environment.CurrentManagedThreadId || !listAgain.Any(x => IsRightsChanged(x,userNum))) {
				return;
			}
			//What depends on the user is another answer now, although no event says so for each of them.
			Force(_listsInMemory.Kinds.Values.Where(x => x.IsPerUser).Select(x => x.Name));
			lock(_lock) {
				_isRightsToTell=true;
			}
			Check();
		}

		///<summary>The names of the preferences that have another value than before, are new or are gone. A clinic's own value counts for the preference: a screen names only that.</summary>
		private static IEnumerable<string> GetPreferencesChanged(ListChanged listChanged) {
			if(listChanged.Name!=ListsInMemory.PREFS && listChanged.Name!=ListsInMemory.PREFS_OF_JOBS && listChanged.Name!=nameof(ClinicPrefs)) {
				return Array.Empty<string>();
			}
			HashSet<(string,string,string?)> hashSetBefore=GetSettings(listChanged.Before!);
			hashSetBefore.SymmetricExceptWith(GetSettings(listChanged.Now));
			return hashSetBefore.Select(x => x.Item1);
		}

		private static HashSet<(string,string,string?)> GetSettings(ReferenceDataList referenceDataList) {
			return GetRows(referenceDataList).Select(x => (
				x.TryGetProperty(nameof(Pref.PrefName),out JsonElement jsonElementName) ? ReferenceDataLists.ToSettingName(jsonElementName) : "",
				x.TryGetProperty(nameof(ClinicPref.ClinicNum),out JsonElement jsonElementClinic) ? jsonElementClinic.ToString() : "",
				x.TryGetProperty(nameof(Pref.ValueString),out JsonElement jsonElementValue) ? jsonElementValue.ToString() : null)).ToHashSet();
		}

		///<summary>Whether the change is one of the signed-in user's permissions, groups or clinics. In doubt yes: the screens then ask once more.</summary>
		private static bool IsRightsChanged(ListChanged listChanged,long userNum) {
			switch(listChanged.Name) {
				case nameof(GroupPermissions)://the user's own groups, or all of them for an administrator
					return true;
				case nameof(UserGroupAttaches):
				case nameof(UserClinics):
				case nameof(Userods)://restricted to clinics or not
					return !GetRowsOfUser(listChanged.Before!,userNum).SetEquals(GetRowsOfUser(listChanged.Now,userNum));
				default:
					return false;
			}
		}

		private static HashSet<string> GetRowsOfUser(ReferenceDataList referenceDataList,long userNum) {
			return GetRows(referenceDataList).Where(x => x.TryGetProperty(nameof(Userod.UserNum),out JsonElement jsonElement) && jsonElement.ValueKind==JsonValueKind.Number
				&& jsonElement.TryGetInt64(out long userNumRow) && userNumRow==userNum).Select(x => x.GetRawText()).ToHashSet(StringComparer.Ordinal);
		}

		private static IEnumerable<JsonElement> GetRows(ReferenceDataList referenceDataList) {
			return referenceDataList.Rows!.Value.EnumerateArray().Where(x => x.ValueKind==JsonValueKind.Object);
		}

		///<summary>Under _lock.</summary>
		private void SetTimer(TimeSpan timeSpan) {
			long milliseconds=(timeSpan.Ticks+TimeSpan.TicksPerMillisecond-1)/TimeSpan.TicksPerMillisecond;//a timer counts whole ones: rounded up, not to go off too early
			_timer.Change(TimeSpan.FromTicks(Math.Max(1,milliseconds)*TimeSpan.TicksPerMillisecond),Timeout.InfiniteTimeSpan);
		}

		///<summary>The sign-in ends: nothing more is asked.</summary>
		public void Dispose() {
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				_isDisposed=true;
			}
			_apiEventStream.Unfollow(this);
			_listsInMemory.Changed-=ListsInMemory_Changed;
			_listsInMemory.Taken-=Check;
			_timer.Dispose();
			_cancellationTokenSource.Cancel();
			_cancellationTokenSource.Dispose();
		}
	}
}

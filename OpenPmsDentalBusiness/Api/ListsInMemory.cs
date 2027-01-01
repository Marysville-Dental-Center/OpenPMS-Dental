// RD-1, L2 (docs/specs/api-reads.md, sections 3.3 and 15.2): the lists in memory while they are read through the OpenPMS API. It asks for any number of lists in one call, naming the version it holds
// of each, and keeps every list as it came; a list is turned into rows when its cache is first used, so the start costs one call and not the work for lists that nobody looks at. The caches themselves
// stay as they are (CacheAbs): they only ask here instead of the database when they are filled.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	///<summary>A list that now has other rows than before.</summary>
	public sealed class ListChanged {
		public string Name { get; }
		///<summary>Null when the list is held for the first time.</summary>
		public ReferenceDataList? Before { get; }
		public ReferenceDataList Now { get; }

		public ListChanged(string name,ReferenceDataList? before,ReferenceDataList now) {
			Name=name;
			Before=before;
			Now=now;
		}
	}

	///<summary>For one program, like the caches. Any thread; the thread that asks waits for the answer, as it does for the database. A read that fails throws and leaves lists and caches as they were.</summary>
	public sealed class ListsInMemory {
		public const string PREFS="Prefs";
		public const string PREFS_OF_JOBS="PrefsOfJobs";
		///<summary>How often a cache is filled again because its list changed or was cleared while it was being filled. Only a guard against an endless loop: twice is rare.</summary>
		private const int COUNT_TRIES_MAX=100;
		private readonly IReferenceData _referenceData;
		private readonly Func<ReferenceDataStore?> _funcGetStore;
		private readonly object _lock=new object();
		///<summary>By the name of the list. Under _lock, as all below.</summary>
		private readonly Dictionary<string,Held> _dictHeld=new Dictionary<string,Held>(StringComparer.Ordinal);
		///<summary>By the name of the list, the order of the last time that its cache was cleared: it must have been asked for since.</summary>
		private readonly Dictionary<string,long> _dictCleared=new Dictionary<string,long>(StringComparer.Ordinal);
		///<summary>The caches that were filled here and not cleared since.</summary>
		private readonly HashSet<string> _hashSetFilled=new HashSet<string>(StringComparer.Ordinal);
		private ReferenceDataKept? _referenceDataKept;
		///<summary>Counts the calls and what happens between them.</summary>
		private long _order;
		///<summary>When the last user signed off.</summary>
		private long _orderUser;

		private sealed class Held {
			///<summary>With its rows, always.</summary>
			public ReferenceDataList List;
			public ApiAsOf AsOf;
			///<summary>Of the call whose answer said last that this is the list.</summary>
			public long Order;
			///<summary>Another number for other rows.</summary>
			public long Serial;

			public Held(ReferenceDataList list) {
				List=list;
			}
		}

		///<param name="funcGetStore">The kept copy on this computer (L3), asked for once, at the first read; null where there is none.</param>
		public ListsInMemory(IReferenceData referenceData,Func<ReferenceDataStore?> funcGetStore) {
			_referenceData=referenceData;
			_funcGetStore=funcGetStore;
		}

		///<summary>Lists have other rows than before, or are held for the first time: after their caches were filled, on the thread that read them, whoever asked.</summary>
		public event Action<IReadOnlyList<ListChanged>>? Changed;

		///<summary>An answer was taken.</summary>
		public event Action? Taken;

		///<summary>What the specification says of each list.</summary>
		public IReadOnlyDictionary<string,ReferenceDataKind> Kinds => _referenceData.Kinds;

		///<summary>Whether the class's cache is filled from here. The few that the API has no list for are not.</summary>
		public bool Has(string cacheName) {
			return _referenceData.Kinds.ContainsKey(cacheName);
		}

		///<summary>The lists that a class's cache is made of.</summary>
		public static IReadOnlyList<string> GetListNames(string cacheName) {
			return cacheName==PREFS ? new[] { PREFS,PREFS_OF_JOBS } : new[] { cacheName };
		}

		///<summary>The class whose cache a list is in.</summary>
		public static string GetCacheName(string listName) {
			return listName==PREFS_OF_JOBS ? PREFS : listName;
		}

		///<summary>Of which moment the list held here is; null when none is.</summary>
		public ApiAsOf? GetAsOf(string listName) {
			lock(_lock) {
				return _dictHeld.TryGetValue(listName,out Held? held) ? held.AsOf : (ApiAsOf?)null;
			}
		}

		///<summary>READS-L5: every class whose cache comes from the API.</summary>
		public List<string> GetCacheNames() {
			return _referenceData.Kinds.Keys.Select(GetCacheName).Distinct(StringComparer.Ordinal).ToList();
		}

		///<summary>The names of the lists held here.</summary>
		public List<string> GetNamesHeld() {
			lock(_lock) {
				return _dictHeld.Keys.ToList();
			}
		}

		///<summary>Fills the class's cache, which is empty or to be read anew (isAnew). Asks the API only when it must: for a list that is held and was not cleared since, the rows are here.</summary>
		public void Use(string cacheName,bool isAnew) {
			string[] arrayListNames=GetListNames(cacheName).ToArray();
			List<ListChanged> listChanged=new List<ListChanged>();
			try {
				for(int i=0;i<COUNT_TRIES_MAX;i++) {
					string[] arrayToAsk;
					lock(_lock) {
						arrayToAsk=isAnew ? arrayListNames : arrayListNames.Where(IsToAsk).ToArray();
					}
					if(arrayToAsk.Length>0) {
						listChanged.AddRange(Read(arrayToAsk,isBackground:false,CancellationToken.None));
					}
					if(Fill(new[] { cacheName })) {
						return;
					}
					isAnew=false;
				}
			}
			finally {
				Tell(listChanged);
			}
			throw new InvalidOperationException("The list "+cacheName+" kept changing while it was read.");
		}

		///<summary>One call for the lists of all these classes. A cache that is in use is filled at once, any other when it is first used. isAgain: a cache in use is filled also when its list did not change,
		///as somebody asked for that. Returns the lists that have other rows now.</summary>
		public IReadOnlyList<ListChanged> Load(IEnumerable<string> cacheNames,bool isAgain,bool isBackground,CancellationToken cancellationToken=default) {
			string[] arrayCacheNames=cacheNames.Where(Has).Select(GetCacheName).Distinct(StringComparer.Ordinal).ToArray();
			if(arrayCacheNames.Length==0) {
				return Array.Empty<ListChanged>();
			}
			List<ListChanged> listChanged=Read(arrayCacheNames.SelectMany(GetListNames).ToArray(),isBackground,cancellationToken);
			HashSet<string> hashSetToFill=new HashSet<string>(isAgain ? arrayCacheNames : listChanged.Select(x => GetCacheName(x.Name)),StringComparer.Ordinal);
			try {
				for(int i=0;i<COUNT_TRIES_MAX;i++) {
					lock(_lock) {
						hashSetToFill.IntersectWith(_hashSetFilled);
					}
					if(hashSetToFill.Count==0 || Fill(hashSetToFill)) {
						break;
					}
				}
			}
			finally {
				Tell(listChanged);//also when a cache could not be filled: its next use tries again
			}
			return listChanged;
		}

		///<summary>READS-L5: fills these caches, whatever they hold, from the lists that are here, and asks nothing. False when one of those is not here or was cleared since: nothing is certain then.</summary>
		public bool FillFromHeld(IReadOnlyCollection<string> cacheNames) {
			lock(_lock) {
				if(cacheNames.SelectMany(GetListNames).Any(IsToAsk)) {
					return false;
				}
			}
			for(int i=0;i<COUNT_TRIES_MAX;i++) {
				if(Fill(cacheNames)) {
					return true;
				}
			}
			return false;
		}

		private void Tell(IReadOnlyList<ListChanged> listChanged) {
			if(listChanged.Count>0) {
				Changed?.Invoke(listChanged);
			}
		}

		///<summary>The class's cache was cleared: what is held may be old, and the next use asks.</summary>
		public void NoteCleared(string cacheName) {
			lock(_lock) {
				_hashSetFilled.Remove(cacheName);
				foreach(string listName in GetListNames(cacheName)) {
					_dictCleared[listName]=++_order;
				}
			}
		}

		///<summary>Another user signs in: nothing is held any more of what depended on the one before, and an answer to them that is on its way is not taken.</summary>
		public void ForgetUser() {
			lock(_lock) {
				_orderUser=++_order;
				foreach(ReferenceDataKind referenceDataKind in _referenceData.Kinds.Values.Where(x => x.IsPerUser)) {
					_dictHeld.Remove(referenceDataKind.Name);
				}
			}
		}

		///<summary>The classes whose caches depend on the user.</summary>
		public List<string> GetCacheNamesOfUser() {
			return _referenceData.Kinds.Values.Where(x => x.IsPerUser).Select(x => GetCacheName(x.Name)).Distinct(StringComparer.Ordinal).ToList();
		}

		///<summary>Under _lock.</summary>
		private bool IsToAsk(string listName) {
			return !_dictHeld.TryGetValue(listName,out Held? held) || (_dictCleared.TryGetValue(listName,out long order) && order>held.Order);
		}

		///<summary>Turns the lists into rows and hands them to the caches. False when one of the lists changed or was cleared meanwhile, so that an older list may have come last.</summary>
		private bool Fill(IReadOnlyCollection<string> cacheNames) {
			Dictionary<string,(ReferenceDataList list,long serial)> dictLists=new Dictionary<string,(ReferenceDataList,long)>(StringComparer.Ordinal);
			lock(_lock) {
				foreach(string listName in cacheNames.SelectMany(GetListNames)) {
					if(!_dictHeld.TryGetValue(listName,out Held? held)) {
						return false;
					}
					dictLists[listName]=(held.List,held.Serial);
				}
				_hashSetFilled.UnionWith(cacheNames);//now, so that a change that comes meanwhile fills them too
			}
			bool isDone=false;
			try {
				_referenceData.Fill(dictLists.ToDictionary(x => x.Key,x => _referenceData.ToRows(x.Value.list),StringComparer.Ordinal));
				isDone=true;
			}
			finally {
				if(!isDone) {//Emptied, so that the next use asks again: a cache that kept its old rows would keep them until the list changes once more.
					foreach(string cacheName in cacheNames) {
						NoteCleared(cacheName);
						Cache.ClearCacheOf(cacheName);
					}
				}
			}
			lock(_lock) {
				return dictLists.All(x => _dictHeld.TryGetValue(x.Key,out Held? held) && held.Serial==x.Value.serial && !IsToAsk(x.Key));
			}
		}

		///<summary>One call, and a second one only for a list whose version the API confirms and that this computer has not.</summary>
		private List<ListChanged> Read(IReadOnlyCollection<string> listNames,bool isBackground,CancellationToken cancellationToken) {
			ReferenceDataKept referenceDataKept=GetKept();
			Dictionary<string,string> dictVersions=new Dictionary<string,string>(StringComparer.Ordinal);
			long order;
			lock(_lock) {
				order=++_order;
				foreach(string listName in listNames) {
					dictVersions[listName]=_dictHeld.TryGetValue(listName,out Held? held) ? held.List.Version
						: referenceDataKept.Versions.TryGetValue(listName,out string? version) ? version : "";
				}
			}
			List<ListChanged> listChanged=new List<ListChanged>();
			List<string> listNamesAgain=Take(_referenceData.Read(dictVersions,isBackground,cancellationToken),dictVersions.Keys,order,referenceDataKept,listChanged);
			if(listNamesAgain.Count>0) {
				lock(_lock) {
					order=++_order;
				}
				Dictionary<string,string> dictVersionsNone=listNamesAgain.ToDictionary(x => x,x => "",StringComparer.Ordinal);
				listNamesAgain=Take(_referenceData.Read(dictVersionsNone,isBackground,cancellationToken),listNamesAgain,order,ReferenceDataKept.Empty,listChanged);
				if(listNamesAgain.Count>0) {
					throw MakeInvalid(listNamesAgain);
				}
			}
			Taken?.Invoke();
			return listChanged;
		}

		///<summary>Keeps what the answer says. Returns the names of the lists that it confirms a version of which is not here.</summary>
		private List<string> Take(ReferenceDataAnswer answer,IReadOnlyCollection<string> listNamesAsked,long order,ReferenceDataKept referenceDataKept,List<ListChanged> listChanged) {
			string[] arrayMissing=listNamesAsked.Except(answer.Lists.Select(x => x.Name),StringComparer.Ordinal).ToArray();
			if(arrayMissing.Length>0) {
				throw MakeInvalid(arrayMissing);
			}
			ReferenceDataTaken referenceDataTaken=referenceDataKept.Take(answer.AsOf.Series,answer.Lists.Where(x => listNamesAsked.Contains(x.Name)).ToList());
			List<string> listNamesAgain=new List<string>();
			lock(_lock) {
				foreach(ReferenceDataList listAnswer in answer.Lists.Where(x => listNamesAsked.Contains(x.Name))) {
					if(order<_orderUser && _referenceData.Kinds[listAnswer.Name].IsPerUser) {
						continue;//of the user before
					}
					_dictHeld.TryGetValue(listAnswer.Name,out Held? held);
					bool isNewer=held==null || (held.AsOf.Series==answer.AsOf.Series ? answer.AsOf.Num>held.AsOf.Num || (answer.AsOf.Num==held.AsOf.Num && order>held.Order) : order>held.Order);
					if(!isNewer) {
						continue;//a call that began earlier and was answered later
					}
					if(held!=null && held.List.Version==listAnswer.Version) {
						held.AsOf=answer.AsOf;
						held.Order=Math.Max(order,held.Order);
						continue;
					}
					if(!referenceDataTaken.Lists.TryGetValue(listAnswer.Name,out ReferenceDataList? list)) {
						listNamesAgain.Add(listAnswer.Name);
						continue;
					}
					listChanged.Add(new ListChanged(list.Name,held?.List,list));
					_dictHeld[list.Name]=new Held(list) { AsOf=answer.AsOf,Order=held==null ? order : Math.Max(order,held.Order),Serial=++_order };
				}
			}
			Keep(referenceDataTaken);
			return listNamesAgain;
		}

		private static ApiException MakeInvalid(IEnumerable<string> listNames) {
			return new ApiException("getReferenceData",200,"invalid_answer","","The OpenPMS API's answer is without a list that was asked for: "+string.Join(", ",listNames)+".");
		}

		private ReferenceDataKept GetKept() {
			lock(_lock) {
				if(_referenceDataKept!=null) {
					return _referenceDataKept;
				}
			}
			ReferenceDataKept referenceDataKept=_funcGetStore()?.Read()??ReferenceDataKept.Empty;
			lock(_lock) {
				return _referenceDataKept??=referenceDataKept;
			}
		}

		///<summary>In the background: the disk is not waited for. Write never throws for the disk.</summary>
		private void Keep(ReferenceDataTaken referenceDataTaken) {
			if(referenceDataTaken.HasNews && _funcGetStore() is ReferenceDataStore referenceDataStore) {
				System.Threading.Tasks.Task.Run(() => referenceDataStore.Write(referenceDataTaken));
			}
		}
	}

	///<summary>The one ListsInMemory of the program, since its caches are one too.</summary>
	public static class ApiLists {
		private static readonly Lazy<ListsInMemory> _lazy=new Lazy<ListsInMemory>(Make);

		///<summary>Tests only: in place of the program's.</summary>
		public static ListsInMemory? ListsOverride { get; set; }

		///<summary>For a cache that is about to be filled: where its list comes from. Null while the lists are read from the database, as in this build (ApiRouting.IsReadRouted). Throws
		///ApiAreaUnavailableException when they are the API's and it can't be used.</summary>
		public static ListsInMemory? GetIfOn() {
			if(IsWithoutUser()) {
				return null;
			}
			if(!ApiRouting.IsReadRouted(ApiArea.ReferenceData)) {
				return null;
			}
			return ListsOverride??_lazy.Value;
		}

		///<summary>Whether a list can be read without a database.</summary>
		public static bool IsOn() {
			return ApiRouting.FuncIsReadRoutedOverride!=null ? ApiRouting.FuncIsReadRoutedOverride(ApiArea.ReferenceData) : ApiRouting.AreasReadInThisBuild.Contains(ApiArea.ReferenceData);
		}

		#region READS-L5: the sign-in
		private static readonly object _lock=new object();
		///<summary>The caches that were filled from the database while nobody was signed in.</summary>
		private static readonly HashSet<string> _hashSetWithoutUser=new HashSet<string>(StringComparer.Ordinal);
		private static System.Threading.Tasks.Task<string?>? _taskLoad;

		///<summary>READS-L5: nobody is signed in, so the API gives no lists. The little that the log-on window and what comes before it need is read from the database, as ever; it is replaced by the API's with
		///the sign-in (LoadForUserSoon). Until every client may ask the API for that before a session (docs/port-notes/READS-G.md).</summary>
		private static bool IsWithoutUser() {
			return ListsOverride==null && IsOn() && Security.CurUser==null && DataConnectionBase.DataConnection.HasDatabaseConnection;
		}

		///<summary>For a cache that is about to be filled from the database: remembered while nobody is signed in and the lists are the API's.</summary>
		internal static void NoteWithoutUser(string cacheName) {
			if(!IsWithoutUser()) {
				return;
			}
			lock(_lock) {
				_hashSetWithoutUser.Add(cacheName);
			}
		}

		///<summary>With the session of a user who signs in (ApiConnection.OpenSessionSoon): asks for all lists in the background, in one call with the versions that this computer has. The caches that
		///were filled before the sign-in go on until the lists are here. Nothing while the lists are read from the database. Never throws.</summary>
		public static void LoadForUserSoon() {
			if(!IsOn()) {
				return;
			}
			lock(_lock) {
				if(_taskLoad!=null && (!_taskLoad.IsCompleted || _taskLoad.GetAwaiter().GetResult()==null)) {
					return;//on their way, or here
				}
				_taskLoad=System.Threading.Tasks.Task.Run(LoadForUser);
			}
		}

		private static string? LoadForUser() {
			string? error=null;
			ListsInMemory? listsInMemory=null;
			try {
				listsInMemory=GetIfOn()??throw new InvalidOperationException("Nobody is signed in.");
				listsInMemory.Load(listsInMemory.GetCacheNames(),isAgain:false,isBackground:false);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The lists were not loaded at the sign-in: "+((ex as ApiException)?.ToLogLine()??ex.GetType().Name));
				error=ApiUserLockedException.Find(ex)?.MessageAtStart??ex.Message;
			}
			string[] arrayCacheNames;
			lock(_lock) {
				arrayCacheNames=_hashSetWithoutUser.ToArray();
				_hashSetWithoutUser.Clear();
			}
			string[] arrayOfApi=arrayCacheNames.Where(x => listsInMemory?.Has(x)==true).ToArray();
			bool isFilled=false;
			try {
				isFilled=error==null && arrayOfApi.Length>0 && listsInMemory!.FillFromHeld(arrayOfApi);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The lists read before the sign-in were not replaced: "+((ex as ApiException)?.ToLogLine()??ex.GetType().Name));
				error=ex.Message;
			}
			if(!isFilled) {
				foreach(string cacheName in arrayOfApi) {
					Cache.ClearCacheOf(cacheName);//its next use asks the API
				}
			}
			return error;
		}

		///<summary>Whether the last LoadForUserSoon has ended, well or not. True when there was none.</summary>
		public static bool IsLoadedForUser() {
			lock(_lock) {
				return _taskLoad==null || _taskLoad.IsCompleted;
			}
		}

		///<summary>Why the lists could not be loaded at the sign-in; null when they were, or none were asked for. isWait: waits for it, so not on the UI thread; else null also while they are on their way.</summary>
		public static string? GetErrorOfUser(bool isWait) {
			System.Threading.Tasks.Task<string?>? taskLoad;
			lock(_lock) {
				taskLoad=_taskLoad;
			}
			return taskLoad==null || (!isWait && !taskLoad.IsCompleted) ? null : taskLoad.GetAwaiter().GetResult();
		}
		#endregion READS-L5: the sign-in

		///<summary>A class's cache was cleared. Asks nothing and never throws.</summary>
		internal static void NoteCleared(string cacheName) {
			if(IsOn()) {
				GetMade()?.NoteCleared(cacheName);
			}
		}

		///<summary>Another user signs in, or nobody. ClearCachesOfUser belongs to it. Asks nothing and never throws.</summary>
		public static void ForgetUser() {
			if(IsOn()) {
				lock(_lock) {
					_taskLoad=null;
				}
				GetMade()?.ForgetUser();
			}
		}

		///<summary>Clears the caches that depend on the user. Waits for whoever reads them now, so the caller holds no lock.</summary>
		public static void ClearCachesOfUser() {
			if(IsOn()) {
				GetMade()?.GetCacheNamesOfUser().ForEach(Cache.ClearCacheOf);
			}
		}

		///<summary>For the event stream of a sign-in, when it is made: while the lists are the API's, they follow it until it ends. Asks nothing on this thread and never throws.</summary>
		public static void FollowIfOn(ApiEventStream apiEventStream,Func<long> funcGetUserNum,TimeProvider timeProvider) {
			if(!IsOn()) {
				return;
			}
			ReferenceDataFollower referenceDataFollower=new ReferenceDataFollower(ListsOverride??_lazy.Value,apiEventStream,funcGetUserNum,timeProvider);
			referenceDataFollower.Start();
			apiEventStream.EndTogether(referenceDataFollower);
		}

		private static ListsInMemory? GetMade() {
			return ListsOverride??(_lazy.IsValueCreated ? _lazy.Value : null);
		}

		private static ListsInMemory Make() {
			//One store for the whole run, since it lets one thread at a time at its file.
			Lazy<ReferenceDataStore?> lazyStore=new Lazy<ReferenceDataStore?>(() => ApiConnection.GetAddress()==null ? null : ReferenceDataStore.ForThisComputer(ApiConnection.GetAddressText()));
			return new ListsInMemory(new ReferenceData(ApiConnection.GetSession),() => lazyStore.Value);
		}
	}
}

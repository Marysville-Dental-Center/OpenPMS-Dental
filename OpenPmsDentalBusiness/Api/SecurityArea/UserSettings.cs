// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 3.6, 4.9 and 7.1): the signed-in user's own settings (userodpref) through the OpenPMS API's setUserOdPrefs. Most are saved by a
// click, a divider that is dragged, or signing in and off, so nothing waits for them: this computer has a change at once, and it is sent a moment later, together with the others.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	///<summary>Which setting: a user has one value for each. Immutable.</summary>
	public readonly struct UserSettingKey:IEquatable<UserSettingKey> {
		public UserOdFkeyType FkeyType { get; }
		public long Fkey { get; }
		public long ClinicNum { get; }

		public UserSettingKey(UserOdFkeyType fkeyType,long fkey,long clinicNum) {
			FkeyType=fkeyType;
			Fkey=fkey;
			ClinicNum=clinicNum;
		}

		public bool Equals(UserSettingKey other) {
			return FkeyType==other.FkeyType && Fkey==other.Fkey && ClinicNum==other.ClinicNum;
		}

		public override bool Equals(object? obj) {
			return obj is UserSettingKey userSettingKey && Equals(userSettingKey);
		}

		public override int GetHashCode() {
			return HashCode.Combine(FkeyType,Fkey,ClinicNum);
		}

		public static bool operator ==(UserSettingKey userSettingKey1,UserSettingKey userSettingKey2) {
			return userSettingKey1.Equals(userSettingKey2);
		}

		public static bool operator !=(UserSettingKey userSettingKey1,UserSettingKey userSettingKey2) {
			return !userSettingKey1.Equals(userSettingKey2);
		}

		public static UserSettingKey Of(UserOdPref userOdPref) {
			return new UserSettingKey(userOdPref.FkeyType,userOdPref.Fkey,userOdPref.ClinicNum);
		}
	}

	///<summary>Thread-safe: one lock around what waits; the network I/O runs outside it, one request at a time.</summary>
	public static class UserSettings {
		///<summary>How long after a change it is sent, so that what is changed together goes together.</summary>
		private static readonly TimeSpan _timeSpanTogether=TimeSpan.FromSeconds(2);
		///<summary>After a try without an answer.</summary>
		private static readonly TimeSpan _timeSpanRetry=TimeSpan.FromMinutes(1);
		///<summary>How long signing off waits for what is not sent yet: no longer than for the end of the session.</summary>
		public static readonly TimeSpan EndSignInLimit=TimeSpan.FromSeconds(3);
		///<summary>The pause after a try without an answer doubles up to this.</summary>
		private static readonly TimeSpan _timeSpanRetryMax=TimeSpan.FromMinutes(10);
		private const int _countPerRequest=200;
		///<summary>So many settings refused one by one, with none saved: the refusal is about all of them.</summary>
		private const int _countRefusedMax=10;
		private static readonly object _lock=new object();
		///<summary>What waits of the user who is signed in; null for nothing. One user signs in to a process at a time.</summary>
		private static Waiting? _waiting;
		private static long _version;
		///<summary>Rows that this program added and has not read again have a number of its own below 0; with it a window can change or delete its row all the same.</summary>
		private static readonly Dictionary<long,UserSettingKey> _dictKeysByNum=new Dictionary<long,UserSettingKey>();
		private static long _userOdPrefNumLast;
		private static Timer? _timer;

		///<summary>Tests only: is told that something waits, and how long until it is sent, in place of the timer.</summary>
		public static Action<TimeSpan>? ActionScheduleOverride { get; set; }
		///<summary>Tests only: takes the lines for the log.</summary>
		public static Action<string>? ActionLogOverride { get; set; }

		///<summary>A change that the API does not have yet.</summary>
		private sealed class WaitingItem {
			public UserSettingKey UserSettingKey;
			///<summary>Null for a setting that is deleted.</summary>
			public string? Value;
			///<summary>Says whether it changed again while it was sent.</summary>
			public long Version;
			///<summary>The two halves of a changed clinic or dashboard have the same one: they go in one request.</summary>
			public long Group;
		}

		///<summary>What waits of one sign-in. A request that ends after its user signed off has this object only, and never the next user's. Its fields under _lock.</summary>
		private sealed class Waiting {
			public readonly long UserNum;
			public long GenerationSignIn;
			public readonly Dictionary<UserSettingKey,WaitingItem> Dict=new Dictionary<UserSettingKey,WaitingItem>();
			///<summary>Held while a request is under way.</summary>
			public readonly object LockSend=new object();
			///<summary>The pause after the last try, which got no answer; zero when it got one. While it lasts the log has one line.</summary>
			public TimeSpan TimeSpanPause;

			public Waiting(long userNum) {
				UserNum=userNum;
			}
		}

		#region What the program's writers do
		///<summary>As Crud's Insert, for UserOdPrefs. The row gets a number.</summary>
		public static long Insert(UserOdPref userOdPref) {
			CheckOwn(userOdPref.UserNum);
			UserSettingKey userSettingKey=UserSettingKey.Of(userOdPref);
			Change(new Dictionary<UserSettingKey,string?> { [userSettingKey]=userOdPref.ValueString??"" });
			userOdPref.UserOdPrefNum=GetNum(userSettingKey);
			return userOdPref.UserOdPrefNum;
		}

		///<summary>As Crud's Update. userOdPrefOld: as it was; null when the caller does not say, which is the row with this number. True when something changed.</summary>
		public static bool Update(UserOdPref userOdPref,UserOdPref? userOdPrefOld) {
			CheckOwn(userOdPref.UserNum);
			UserSettingKey userSettingKey=UserSettingKey.Of(userOdPref);
			UserSettingKey? userSettingKeyOld=userOdPrefOld==null ? FindKey(userOdPref.UserOdPrefNum) : UserSettingKey.Of(userOdPrefOld);
			if(userOdPrefOld!=null && userSettingKeyOld==userSettingKey && (userOdPrefOld.ValueString??"")==(userOdPref.ValueString??"")) {
				return false;
			}
			Dictionary<UserSettingKey,string?> dictChanges=new Dictionary<UserSettingKey,string?>();
			if(userSettingKeyOld!=null && userSettingKeyOld!=userSettingKey) {
				dictChanges[userSettingKeyOld.Value]=null;//what it is about is the value of some kinds (the clinic last used, a dashboard): the former one goes in the same request
			}
			dictChanges[userSettingKey]=userOdPref.ValueString??"";
			Change(dictChanges,isTogether:true);
			return true;
		}

		///<summary>Nothing when there is no such row.</summary>
		public static void Delete(long userOdPrefNum) {
			UserSettingKey? userSettingKey=FindKey(userOdPrefNum);
			if(userSettingKey!=null) {
				Change(new Dictionary<UserSettingKey,string?> { [userSettingKey.Value]=null });
			}
		}

		///<summary>Every setting of the user that matches.</summary>
		public static void DeleteWhere(long userNum,Predicate<UserOdPref> match) {
			CheckOwn(userNum);
			Change(UserOdPrefs.GetWhere(x => x.UserNum==userNum && match(x)).Select(UserSettingKey.Of).Distinct().ToDictionary(x => x,x => (string?)null));
		}

		///<summary>As Crud's Sync: the rows as they are to be, and as they were. True when something changed.</summary>
		public static bool Sync(List<UserOdPref> listUserOdPrefsNew,List<UserOdPref> listUserOdPrefsOld) {
			foreach(long userNum in listUserOdPrefsNew.Concat(listUserOdPrefsOld).Select(x => x.UserNum).Distinct()) {
				CheckOwn(userNum);
			}
			Dictionary<UserSettingKey,string?> dictChanges=new Dictionary<UserSettingKey,string?>();
			foreach(UserOdPref userOdPref in listUserOdPrefsOld) {
				dictChanges[UserSettingKey.Of(userOdPref)]=null;
			}
			foreach(UserOdPref userOdPref in listUserOdPrefsNew) {
				dictChanges[UserSettingKey.Of(userOdPref)]=userOdPref.ValueString??"";
			}
			foreach(UserOdPref userOdPref in listUserOdPrefsOld) {
				if(dictChanges.TryGetValue(UserSettingKey.Of(userOdPref),out string? value) && value==(userOdPref.ValueString??"")) {
					dictChanges.Remove(UserSettingKey.Of(userOdPref));
				}
			}
			Change(dictChanges);
			return dictChanges.Count>0;
		}

		///<summary>Only the user's own settings are saved here. What an administrator sets of a user (the log-off time, the eRx IDs) is saved with the user.</summary>
		private static void CheckOwn(long userNum) {
			if(Security.CurUser==null || Security.CurUser.UserNum!=userNum || userNum==0) {
				throw new InvalidOperationException("Only the signed-in user's own settings are saved through setUserOdPrefs.");
			}
		}

		private static UserSettingKey? FindKey(long userOdPrefNum) {
			lock(_lock) {
				if(_dictKeysByNum.TryGetValue(userOdPrefNum,out UserSettingKey userSettingKey)) {
					return userSettingKey;
				}
			}
			UserOdPref? userOdPref=userOdPrefNum==0 ? null : UserOdPrefs.GetFirstOrDefault(x => x.UserOdPrefNum==userOdPrefNum);
			if(userOdPref==null) {
				return null;
			}
			CheckOwn(userOdPref.UserNum);
			return UserSettingKey.Of(userOdPref);
		}

		private static long GetNum(UserSettingKey userSettingKey) {
			long userNum=Security.CurUser.UserNum;
			return UserOdPrefs.GetFirstOrDefault(x => x.UserNum==userNum && UserSettingKey.Of(x)==userSettingKey)?.UserOdPrefNum??0;
		}
		#endregion What the program's writers do

		#region What waits
		///<summary>This computer has the changes now; they are sent a moment later.</summary>
		private static void Change(Dictionary<UserSettingKey,string?> dictChanges,bool isTogether=false) {
			if(dictChanges.Count==0) {
				return;
			}
			long userNum=Security.CurUser.UserNum;
			long generationSignIn=ApiConnection.GetGenerationSignIn();
			Waiting waiting;
			bool isPausing;
			lock(_lock) {
				if(_waiting==null || _waiting.UserNum!=userNum) {//else a sign-in that ended without its last request
					_waiting=new Waiting(userNum);
				}
				waiting=_waiting;
				if(waiting.GenerationSignIn!=generationSignIn) {
					waiting.GenerationSignIn=generationSignIn;
					waiting.TimeSpanPause=TimeSpan.Zero;
				}
				long group=++_version;
				if(isTogether && dictChanges.Keys.Where(waiting.Dict.ContainsKey).Select(x => waiting.Dict[x]).FirstOrDefault() is WaitingItem waitingItemFormer) {
					group=waitingItemFormer.Group;//the setting changed again: with its first half, which still waits
				}
				foreach(KeyValuePair<UserSettingKey,string?> pair in dictChanges) {
					long version=++_version;
					waiting.Dict[pair.Key]=new WaitingItem { UserSettingKey=pair.Key,Value=pair.Value,Version=version,Group=isTogether ? group : version };
				}
				isPausing=waiting.TimeSpanPause>TimeSpan.Zero;
			}
			UserOdPrefs.ChangeKept(listUserOdPrefs => Apply(listUserOdPrefs,userNum,dictChanges));
			if(!isPausing) {//else it goes with the next try
				Schedule(waiting,_timeSpanTogether);
			}
		}

		///<summary>For rows that were read from the database: what waits is put over them, so that a refresh takes nothing back that is on its way.</summary>
		public static void ApplyWaiting(List<UserOdPref> listUserOdPrefs) {
			Dictionary<UserSettingKey,string?> dictChanges;
			long userNum;
			lock(_lock) {
				if(_waiting==null || _waiting.Dict.Count==0) {
					return;
				}
				userNum=_waiting.UserNum;
				dictChanges=_waiting.Dict.ToDictionary(x => x.Key,x => x.Value.Value);
			}
			Apply(listUserOdPrefs,userNum,dictChanges);
		}

		///<summary>Rows that say the same as the first one of a setting go with it, as the API deletes them.</summary>
		private static void Apply(List<UserOdPref> listUserOdPrefs,long userNum,Dictionary<UserSettingKey,string?> dictChanges) {
			HashSet<UserSettingKey> hashSetDone=new HashSet<UserSettingKey>();
			for(int i=0;i<listUserOdPrefs.Count;i++) {
				UserOdPref userOdPref=listUserOdPrefs[i];
				if(userOdPref.UserNum!=userNum || !dictChanges.TryGetValue(UserSettingKey.Of(userOdPref),out string? value)) {
					continue;
				}
				if(value==null || !hashSetDone.Add(UserSettingKey.Of(userOdPref))) {
					listUserOdPrefs.RemoveAt(i--);
					continue;
				}
				listUserOdPrefs[i]=userOdPref.Clone();
				listUserOdPrefs[i].ValueString=value;
			}
			foreach(KeyValuePair<UserSettingKey,string?> pair in dictChanges.Where(x => x.Value!=null && !hashSetDone.Contains(x.Key))) {
				listUserOdPrefs.Add(new UserOdPref { UserOdPrefNum=GetNumOfAdded(pair.Key),UserNum=userNum,FkeyType=pair.Key.FkeyType,Fkey=pair.Key.Fkey,ClinicNum=pair.Key.ClinicNum,
					ValueString=pair.Value });
			}
		}

		private static long GetNumOfAdded(UserSettingKey userSettingKey) {
			lock(_lock) {
				foreach(KeyValuePair<long,UserSettingKey> pair in _dictKeysByNum) {
					if(pair.Value==userSettingKey) {
						return pair.Key;
					}
				}
				_dictKeysByNum[--_userOdPrefNumLast]=userSettingKey;
				return _userOdPrefNumLast;
			}
		}

		///<summary>Nothing when its sign-in has ended.</summary>
		private static void Schedule(Waiting waiting,TimeSpan timeSpan) {
			lock(_lock) {
				if(_waiting!=waiting) {
					return;
				}
				if(ActionScheduleOverride!=null) {
					ActionScheduleOverride(timeSpan);
					return;
				}
				_timer??=new Timer(x => SendWaiting());
				_timer.Change(timeSpan,Timeout.InfiniteTimeSpan);
			}
		}
		#endregion What waits

		#region Sending
		///<summary>Sends what waits. Never throws. What gets no answer waits on and is sent again; what is refused is given up, and this computer shows what is stored.</summary>
		public static void SendWaiting() {
			Waiting? waiting;
			lock(_lock) {
				waiting=_waiting;
			}
			if(waiting!=null) {
				SendWaiting(waiting);
			}
		}

		private static void SendWaiting(Waiting waiting) {
			bool isRefused=false;
			try {
				lock(waiting.LockSend) {
					while(true) {
						List<WaitingItem> listSending=TakeNext(waiting,out long generationSignIn);
						if(listSending.Count==0) {
							break;
						}
						int countRefused=0;
						bool isAnySaved=false;
						Send(waiting,generationSignIn,listSending,ref countRefused,ref isAnySaved);
						isRefused|=countRefused>0;
					}
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//not for good: Send gives up what is. On the timer's thread nothing may be thrown.
				TimeSpan timeSpanPause;
				bool isFirst;
				lock(_lock) {
					isFirst=waiting.TimeSpanPause==TimeSpan.Zero;
					timeSpanPause=isFirst ? _timeSpanRetry : TimeSpan.FromTicks(Math.Min(waiting.TimeSpanPause.Ticks*2,_timeSpanRetryMax.Ticks));
					waiting.TimeSpanPause=timeSpanPause;
				}
				if(isFirst) {
					(ActionLogOverride??ApiLog.Write)("MA-ROUTE-SECURITY: the settings of user "+waiting.UserNum+" are not saved yet; they are sent again: "+((ex as ApiException)?.ToLogLine()??ex.GetType().Name));
				}
				Schedule(waiting,timeSpanPause);
			}
			if(isRefused && IsCurrent(waiting)) {
				RefreshKept();
			}
		}

		private static bool IsCurrent(Waiting waiting) {
			lock(_lock) {
				return _waiting==waiting;
			}
		}

		///<summary>What goes in the next request; empty when nothing waits any more, or the sign-in ended.</summary>
		private static List<WaitingItem> TakeNext(Waiting waiting,out long generationSignIn) {
			lock(_lock) {
				generationSignIn=waiting.GenerationSignIn;
				if(_waiting!=waiting || (Security.CurUser?.UserNum??0)!=waiting.UserNum) {//changed as they logged off, after the session's end: a sign-in's number alone does not tell the next user from them
					return new List<WaitingItem>();
				}
				List<WaitingItem> listAll=waiting.Dict.Values.OrderBy(x => x.Group).ThenBy(x => x.Version).ToList();
				List<WaitingItem> listSending=listAll.Take(_countPerRequest).ToList();
				if(listAll.Count>_countPerRequest && listAll[_countPerRequest].Group==listSending[^1].Group && listSending[0].Group!=listSending[^1].Group) {
					long group=listSending[^1].Group;
					listSending.RemoveAll(x => x.Group==group);//its other half would be left behind
				}
				return listSending;
			}
		}

		///<summary>One request, and when it is refused for good, its halves, until only what is at fault is left, which is given up: the others are saved. Throws ApiException for what is to be
		///sent again.</summary>
		private static void Send(Waiting waiting,long generationSignIn,List<WaitingItem> listItems,ref int countRefused,ref bool isAnySaved) {
			ApiException? apiException=SendOne(waiting.UserNum,generationSignIn,listItems);
			if(apiException==null) {
				isAnySaved=true;
				Remove(waiting,listItems);
				return;
			}
			List<long> listGroups=listItems.Select(x => x.Group).Distinct().ToList();
			if(listGroups.Count==1 || (countRefused>=_countRefusedMax && !isAnySaved)) {
				countRefused++;
				(ActionLogOverride??ApiLog.Write)("MA-ROUTE-SECURITY: "+listItems.Count+" settings of user "+waiting.UserNum+" were not saved ("+string.Join(",",listItems.Select(x => x.UserSettingKey.FkeyType).Distinct())+"): "
					+apiException.ToLogLine());
				Remove(waiting,listItems);
				return;
			}
			HashSet<long> hashSetFirst=new HashSet<long>(listGroups.Take(listGroups.Count/2));
			Send(waiting,generationSignIn,listItems.FindAll(x => hashSetFirst.Contains(x.Group)),ref countRefused,ref isAnySaved);
			Send(waiting,generationSignIn,listItems.FindAll(x => !hashSetFirst.Contains(x.Group)),ref countRefused,ref isAnySaved);
		}

		///<summary>Null when it is saved, else why it is refused for good. Throws ApiException when no answer came, or one that is over in a moment.</summary>
		private static ApiException? SendOne(long userNum,long generationSignIn,List<WaitingItem> listItems) {
			SecurityCalls.CheckUsable();
			try {
				SecurityCalls.SendApart(() => GetSessionOf(userNum,generationSignIn),
					MakeCall(listItems.Select(x => (x.UserSettingKey,x.Value)),isBackground:true));
				return null;
			}
			catch(ApiException ex) when(SecurityCalls.IsRefusedForGood(ex)) {
				return ex;
			}
		}

		///<summary>The request does not say whose the settings are: the API saves them for the session's user.</summary>
		private static ApiSession GetSessionOf(long userNum,long generationSignIn) {
			if(ApiRows.FuncGetSessionOverride!=null) {
				return ApiRows.FuncGetSessionOverride();
			}
			ApiSession apiSession=ApiConnection.GetSession(generationSignIn);
			if(apiSession.UserNum!=userNum) {
				throw new ApiException(ApiOperations.SetUserOdPrefs.OperationId,0,"signed_out","",ApiSignInSession.MessageSignedOut);
			}
			return apiSession;
		}

		///<summary>What was sent, unless it changed again meanwhile.</summary>
		private static void Remove(Waiting waiting,List<WaitingItem> listItems) {
			lock(_lock) {
				waiting.TimeSpanPause=TimeSpan.Zero;
				foreach(WaitingItem waitingItem in listItems) {
					if(waiting.Dict.TryGetValue(waitingItem.UserSettingKey,out WaitingItem? waitingItemNow) && waitingItemNow.Version==waitingItem.Version) {
						waiting.Dict.Remove(waitingItem.UserSettingKey);
					}
				}
			}
		}

		private static ApiCall MakeCall(IEnumerable<(UserSettingKey userSettingKey,string? value)> enumerableItems,bool isBackground) {
			JsonArray jsonArray=new JsonArray();
			foreach((UserSettingKey userSettingKey,string? value) in enumerableItems) {
				jsonArray.Add(new JsonObject { [nameof(SetUserOdPrefsRequestItemsItem.FkeyType)]=userSettingKey.FkeyType.ToString(),
					[nameof(SetUserOdPrefsRequestItemsItem.Fkey)]=userSettingKey.Fkey,
					[nameof(SetUserOdPrefsRequestItemsItem.ClinicNum)]=SetupListCalls.ToKey(userSettingKey.ClinicNum),
					[nameof(SetUserOdPrefsRequestItemsItem.ValueString)]=value });
			}
			return new ApiCall(ApiOperations.SetUserOdPrefs) { Body=new JsonObject { [nameof(SetUserOdPrefsRequest.Items)]=jsonArray },IsBackground=isBackground };
		}

		private static void RefreshKept() {
			try {
				if(DataConnectionBase.DataConnection.HasDatabaseConnection) {
					UserOdPrefs.RefreshCache();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//a database message can quote values
				(ActionLogOverride??ApiLog.Write)("MA-ROUTE-SECURITY: the users' settings could not be read again: "+ex.GetType().Name);
			}
		}

		///<summary>For a window whose Save says when it failed (a user's account with a vendor): sends these at once and waits for the answer. Throws ApiException, with nothing saved.</summary>
		public static void SaveNow(IReadOnlyDictionary<UserSettingKey,string> dictSettings) {
			long userNum=Security.CurUser.UserNum;
			CheckOwn(userNum);
			SecurityCalls.CheckUsable();
			SecurityCalls.Send(() => ApiRows.FuncGetSessionOverride!=null ? ApiRows.FuncGetSessionOverride() : ApiConnection.GetSession(),
				MakeCall(dictSettings.Select(x => (x.Key,(string?)x.Value)),isBackground:false));
			UserOdPrefs.ChangeKept(listUserOdPrefs => Apply(listUserOdPrefs,userNum,dictSettings.ToDictionary(x => x.Key,x => (string?)x.Value)));
		}

		///<summary>Before the user's session ends: sends what still waits, no longer than EndSignInLimit; what does not get there is lost. Never throws.</summary>
		public static void EndSignIn() {
			Waiting? waiting;
			bool isWaiting;
			lock(_lock) {
				waiting=_waiting;
				isWaiting=waiting!=null && waiting.Dict.Count>0;
				_timer?.Change(Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
			}
			if(isWaiting && !(ApiRows.FuncGetSessionOverride==null && ApiConnection.FailFast.IsFailing())) {
				ApiWaitLimit.Wait(EndSignInLimit,x => System.Threading.Tasks.Task.Run(() => SendWaiting(waiting!)).Wait(x));
			}
			lock(_lock) {
				if(waiting!=null && waiting.Dict.Count>0) {
					(ActionLogOverride??ApiLog.Write)("MA-ROUTE-SECURITY: "+waiting.Dict.Count+" settings of user "+waiting.UserNum+" were not saved before the sign-in ended.");
				}
				_waiting=null;//a request still under way keeps what it has, and touches nothing of the next user's
				_timer?.Change(Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
				_dictKeysByNum.Clear();
			}
		}
		#endregion Sending
	}
}

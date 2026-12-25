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
		private const int _countPerRequest=200;
		private static readonly object _lock=new object();
		///<summary>Held while a request is under way.</summary>
		private static readonly object _lockSend=new object();
		///<summary>The user whose changes wait. One user signs in to a process at a time.</summary>
		private static long _userNum;
		private static long _generationSignIn;
		///<summary>The changes that the API does not have yet, a null value for a setting that is deleted; with a number that says whether it changed again while it was sent.</summary>
		private static readonly Dictionary<UserSettingKey,(string? value,long version)> _dictWaiting=new Dictionary<UserSettingKey,(string?,long)>();
		private static long _version;
		///<summary>Rows that this program added and has not read again have a number of its own below 0; with it a window can change or delete its row all the same.</summary>
		private static readonly Dictionary<long,UserSettingKey> _dictKeysByNum=new Dictionary<long,UserSettingKey>();
		private static long _userOdPrefNumLast;
		private static Timer? _timer;

		///<summary>Tests only: is told that something waits, in place of the timer.</summary>
		public static Action? ActionScheduleOverride { get; set; }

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
			Change(dictChanges);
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
		private static void Change(Dictionary<UserSettingKey,string?> dictChanges) {
			if(dictChanges.Count==0) {
				return;
			}
			long userNum=Security.CurUser.UserNum;
			lock(_lock) {
				if(_userNum!=userNum) {
					_dictWaiting.Clear();//a sign-in that ended without its last request
					_userNum=userNum;
				}
				_generationSignIn=ApiConnection.GetGenerationSignIn();
				foreach(KeyValuePair<UserSettingKey,string?> pair in dictChanges) {
					_dictWaiting[pair.Key]=(pair.Value,++_version);
				}
			}
			UserOdPrefs.ChangeKept(listUserOdPrefs => Apply(listUserOdPrefs,userNum,dictChanges));
			Schedule(_timeSpanTogether);
		}

		///<summary>For rows that were read from the database: what waits is put over them, so that a refresh takes nothing back that is on its way.</summary>
		public static void ApplyWaiting(List<UserOdPref> listUserOdPrefs) {
			Dictionary<UserSettingKey,string?> dictChanges;
			long userNum;
			lock(_lock) {
				if(_dictWaiting.Count==0) {
					return;
				}
				userNum=_userNum;
				dictChanges=_dictWaiting.ToDictionary(x => x.Key,x => x.Value.value);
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

		private static void Schedule(TimeSpan timeSpan) {
			if(ActionScheduleOverride!=null) {
				ActionScheduleOverride();
				return;
			}
			lock(_lock) {
				_timer??=new Timer(x => SendWaiting());
				_timer.Change(timeSpan,Timeout.InfiniteTimeSpan);
			}
		}
		#endregion What waits

		#region Sending
		///<summary>Sends what waits. Never throws. What gets no answer waits on and is sent again; what is refused is given up, and this computer shows what is stored.</summary>
		public static void SendWaiting() {
			try {
				lock(_lockSend) {
					while(SendSome()) {
					}
				}
			}
			catch(ApiException ex) when(ex.Status==0 || ex.Status>=500 || ex.Status==401 || ex.Code=="record_busy") {
				ApiLog.Write("MA-ROUTE-SECURITY: a user's settings are not saved yet: "+ex.ToLogLine());
				if(ApiConnection.GetGenerationSignIn()==_generationSignIn) {
					Schedule(_timeSpanRetry);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("MA-ROUTE-SECURITY: a user's settings were not saved: "+((ex as ApiException)?.ToLogLine()??ex.GetType().Name));
				lock(_lock) {
					_dictWaiting.Clear();
				}
				RefreshKept();
			}
		}

		///<summary>One request. False when nothing waits any more. Throws ApiException.</summary>
		private static bool SendSome() {
			List<KeyValuePair<UserSettingKey,(string? value,long version)>> listSending;
			long generationSignIn;
			lock(_lock) {
				if(_dictWaiting.Count==0) {
					return false;
				}
				generationSignIn=_generationSignIn;
				//The two halves of a changed clinic or dashboard have numbers next to each other, so they go in one request.
				listSending=_dictWaiting.OrderBy(x => x.Value.version).Take(_countPerRequest).ToList();
				if(_dictWaiting.Count>_countPerRequest && listSending[^1].Value.value==null) {
					listSending.RemoveAt(listSending.Count-1);//its new value would be left behind
				}
			}
			SecurityCalls.CheckUsable();
			SecurityCalls.Send(() => ApiRows.FuncGetSessionOverride!=null ? ApiRows.FuncGetSessionOverride() : ApiConnection.GetSession(generationSignIn),MakeCall(listSending.Select(x => (x.Key,x.Value.value)),isBackground:true));
			lock(_lock) {
				foreach(KeyValuePair<UserSettingKey,(string? value,long version)> pair in listSending) {
					if(_dictWaiting.TryGetValue(pair.Key,out (string? value,long version) waiting) && waiting.version==pair.Value.version) {
						_dictWaiting.Remove(pair.Key);
					}
				}
			}
			return true;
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
				ApiLog.Write("MA-ROUTE-SECURITY: the users' settings could not be read again: "+ex.GetType().Name);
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
			bool isWaiting;
			lock(_lock) {
				isWaiting=_dictWaiting.Count>0;
				_timer?.Change(Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
			}
			if(isWaiting && !(ApiRows.FuncGetSessionOverride==null && ApiConnection.FailFast.IsFailing())) {
				System.Threading.Tasks.Task.Run(SendWaiting).Wait(EndSignInLimit);
			}
			lock(_lock) {
				if(_dictWaiting.Count>0) {
					ApiLog.Write("MA-ROUTE-SECURITY: "+_dictWaiting.Count+" settings of user "+_userNum+" were not saved before the sign-in ended.");
				}
				_dictWaiting.Clear();
				_dictKeysByNum.Clear();
			}
		}
		#endregion Sending
	}
}

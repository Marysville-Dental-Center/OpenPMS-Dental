// The program's own settings table (docs/specs/fork-settings-table.md, packages FORKSET and FORKSET-2): the settings of the program that Open Dental
// does not have, kept in the fork table forksetting instead of rows of the program's own in Open Dental's preference table: the CRM's refresh
// settings (FORKSET) and the settings listed in ForkSettingKeys (FORKSET-2), read through the cache of the preferences' group.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using CodeBase;
using DataConnectionBase;
using MySqlConnector;

namespace OpenPmsDentalBusiness {
	///<summary>The program's settings (forksetting): one row per key, written only by Save, which checks the permission the settings need, writes
	///the security-log entry and signals InvalidType.Prefs. Save and the direct reads run with parameters on a connection of their own. The owner
	///of each key applies its default and its bounds to what it reads (null or missing: no row).
	///<para>Reads: GetCachedOrDefault reads the cache, which holds the whole table and belongs to the preferences' group in Cache.cs (filled,
	///refreshed and cleared with InvalidType.Prefs, so a preference signal reloads it on every workstation and on the Middle Tier server). It is
	///the program's established cache mechanism, used because five settings are read on hot paths (every patient change, every chart paint, every
	///signal check, every recall sync and every procedure completion; FORKSET-2). GetValue and GetValues read the database directly (the CRM,
	///which reads at each refresh), or the cache where the lists in memory come from the OpenPMS API: an event brings each change there.</para></summary>
	public class ForkSettings {
		///<summary>The longest key this class writes (the column holds 255).</summary>
		public const int KEY_LENGTH_MAX=64;
		///<summary>The longest value this class writes.</summary>
		public const int VALUE_LENGTH_MAX=4000;
		///<summary>The most keys one save or one read may name.</summary>
		public const int PAIRS_MAX=20;
		///<summary>How the log entry shows a key that had no row.</summary>
		public const string TEXT_NONE="(none)";
		///<summary>MySQL's error number for a table that does not exist.</summary>
		private const int MYSQL_ERROR_NO_SUCH_TABLE=1146;
		///<summary>MySQL's error number for a duplicate unique key.</summary>
		private const int MYSQL_ERROR_DUPLICATE_KEY=1062;

		#region CachePattern
		///<summary>The whole table by key (without case, as the column compares keys).</summary>
		private class ForkSettingCache:CacheDictAbs<ForkSetting,string,ForkSetting> {
			protected override List<ForkSetting> GetCacheFromDb() {
				try {
					return Crud.ForkSettingCrud.SelectMany("SELECT * FROM forksetting ORDER BY ForkSettingNum");
				}
				catch(Exception ex) when(IsNoSuchTable(ex)) {
					//A database from before step 2026112911: the preferences are filled before the migration runs (startup, the version guard), and the
					//adoption tools fill them on Open Dental databases. No table means no settings: every owner reads its default.
					ODException.SwallowAnyException(() => Logger.WriteLine("The forksetting table does not exist yet; the program's settings read as their "
						+"defaults until the fork migration creates it.","ForkSettings"));
					return new List<ForkSetting>();
				}
			}
			protected override List<ForkSetting> TableToList(DataTable table) {
				return Crud.ForkSettingCrud.TableToList(table);
			}
			protected override ForkSetting Copy(ForkSetting forkSetting) {
				return forkSetting.Copy();
			}
			protected override DataTable DictToTable(Dictionary<string,ForkSetting> dictForkSettings) {
				return Crud.ForkSettingCrud.ListToTable(dictForkSettings.Values.OrderBy(x => x.ForkSettingNum).ToList(),"ForkSetting");
			}
			protected override void FillCacheIfNeeded() {
				ForkSettings.GetTableFromCache(false);
			}
			protected override string GetDictKey(ForkSetting forkSetting) {
				return forkSetting.SettingKey;
			}
			protected override ForkSetting GetDictValue(ForkSetting forkSetting) {
				return forkSetting;
			}
			protected override ForkSetting CopyDictValue(ForkSetting forkSetting) {
				return forkSetting.Copy();
			}
			protected override Dictionary<string,ForkSetting> GetDictFromList(List<ForkSetting> listForkSettings) {
				Dictionary<string,ForkSetting> dict=new Dictionary<string,ForkSetting>(StringComparer.OrdinalIgnoreCase);
				foreach(ForkSetting forkSetting in listForkSettings) {
					dict[forkSetting.SettingKey]=forkSetting;//The unique key allows one row per key, without case.
				}
				return dict;
			}
		}

		///<summary>The cache of the table, as every cached table has one (Prefs, Defs, ...).</summary>
		private static ForkSettingCache _forkSettingCache=new ForkSettingCache();

		///<summary>The table from the cache, filled from the database when doRefreshCache or not filled yet (on a Middle Tier client from the
		///server). Cache.GetCacheDs calls it with the preferences.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_forkSettingCache.FillCacheFromTable(table);
				return table;
			}
			return _forkSettingCache.GetTableFromCache(doRefreshCache);
		}

		///<summary>Fills the cache with the table (Cache.FillCache, with the preferences).</summary>
		public static void FillCacheFromTable(DataTable table) {
			_forkSettingCache.FillCacheFromTable(table);
		}

		public static void ClearCache() {
			_forkSettingCache.ClearCache();
		}

		public static bool DictIsNull() {
			return _forkSettingCache.DictIsNull();
		}

		///<summary>The cached value of the key, or defaultValue when it has no row. Fills the cache the first time when nothing filled it yet and
		///there is a database (or a Middle Tier server) to fill it from. Never throws, so it is safe on any thread and in any code path (the tooth
		///chart reads it on every paint): a cache that cannot be filled reads as defaultValue, and the exception's type goes to the log (a
		///database message can quote values).</summary>
		public static string? GetCachedOrDefault(string key,string? defaultValue) {
			return TryGetCached(key,out string? value) ? value??defaultValue : defaultValue;
		}

		///<summary>READS-SETUP: false for a setting that came without its value: reading it is an error then, never an empty value.</summary>
		public static bool IsValueKnown(string key) {
			try {
				TryGetCached(key,out string? _);
				return true;
			}
			catch(ColumnNotKnownException) {
				return false;
			}
		}

		///<summary>GetCachedOrDefault for a setting whose default is not safe when the table could not be read: false then (logged by the exception's type). True with null: the key has no row, or
		///there is no database yet. The value is the last one read: a refresh that fails leaves the cache as it was. Never throws, but for a setting that came without its value (ColumnNotKnownException).</summary>
		public static bool TryGetCached(string key,out string? value) {
			value=null;
			try {
				if(_forkSettingCache.DictIsNull()) {
					if(RemotingClient.MiddleTierRole!=MiddleTierRole.ClientMT && !Cache.HasSource()) {
						return true;
					}
					GetTableFromCache(false);
				}
				if(_forkSettingCache.GetContainsKey(key)) {
					value=_forkSettingCache.GetOne(key).SettingValue;
				}
				return true;
			}
			catch(Exception ex) when(!(ex is ColumnNotKnownException)) {
				ODException.SwallowAnyException(() => Logger.WriteLine("Reading the program's setting "+key+" from the cache failed: "+ex.GetType().Name,
					"ForkSettings"));
				return false;
			}
		}

		///<summary>Puts the saved values of the changed keys into this process's cache, when it is filled (a cache that is not filled yet reads them
		///when it fills).</summary>
		private static void UpdateCache(List<ForkSetting> listSettings,List<string> listKeysChanged) {
			if(_forkSettingCache.DictIsNull() || listKeysChanged==null) {
				return;
			}
			foreach(ForkSetting forkSetting in listSettings.Where(x => listKeysChanged.Contains(x.SettingKey,StringComparer.OrdinalIgnoreCase))) {
				ForkSetting forkSettingCached=new ForkSetting { SettingKey=forkSetting.SettingKey,SettingValue=forkSetting.SettingValue,DateTEdit=DateTime.Now };
				if(_forkSettingCache.GetContainsKey(forkSetting.SettingKey)) {
					ForkSetting forkSettingOld=_forkSettingCache.GetOne(forkSetting.SettingKey);
					if(!forkSettingOld.IsColumnNotKnown(nameof(ForkSetting.ForkSettingNum))) {//as the list from the OpenPMS API has it
						forkSettingCached.ForkSettingNum=forkSettingOld.ForkSettingNum;
					}
					forkSettingCached.SettingKey=forkSettingOld.SettingKey;
				}
				_forkSettingCache.SetValueForKey(forkSettingCached.SettingKey,forkSettingCached);
			}
		}

		///<summary>MA-ROUTE-PREFS: these were saved through the OpenPMS API with a window's preferences.</summary>
		internal static void TakeSaved(List<ForkSetting> listSettings) {
			UpdateCache(listSettings,listSettings.Select(x => x.SettingKey).ToList());
		}

		///<summary>True when the exception, or one inside it, is MySQL's "table does not exist".</summary>
		public static bool IsNoSuchTable(Exception? ex) {
			for(Exception? exCur=ex;exCur!=null;exCur=exCur.InnerException) {
				if(exCur is MySqlException mySqlException && mySqlException.Number==MYSQL_ERROR_NO_SUCH_TABLE) {
					return true;
				}
			}
			return false;
		}
		#endregion CachePattern

		#region Get Methods
		///<summary>The stored value of the key, or null when it has no row. Throws ApplicationException for a key that is not valid (GetKeyProblem).</summary>
		public static string? GetValue(string key) {
			Meth.NoCheckMiddleTierRole();
			Dictionary<string,string> dictValues=GetValues(new List<string> { key });
			if(dictValues.TryGetValue(key,out string? value)) {
				return value;
			}
			return null;
		}

		///<summary>The stored values of the keys that have a row, by key (without case, as the column compares them). One query, or none (the class).</summary>
		public static Dictionary<string,string> GetValues(IReadOnlyCollection<string> keys) {
			Meth.NoCheckMiddleTierRole();
			Dictionary<string,string> dictValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
			foreach(ForkSetting forkSetting in GetRows(keys.ToList())) {
				dictValues[forkSetting.SettingKey]=forkSetting.SettingValue;
			}
			return dictValues;
		}

		///<summary>The rows of the keys, in the order they were added, or from the list in memory in the order of the keys. Throws ApplicationException for a key that is not valid or more than PAIRS_MAX
		///keys.</summary>
		public static List<ForkSetting> GetRows(List<string> listKeys) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ForkSetting>>(MethodBase.GetCurrentMethod(),listKeys);
			}
			List<string> listKeysValid=ValidateKeys(listKeys);
			if(listKeysValid.Count==0) {
				return new List<ForkSetting>();
			}
			if(Api.ApiRouting.IsReadInThisBuild(Api.ApiArea.ReferenceData)) {//READS-SIGNALS: the list in memory follows every change
				if(_forkSettingCache.DictIsNull()) {
					GetTableFromCache(false);
				}
				return listKeysValid.Where(x => _forkSettingCache.GetContainsKey(x)).Select(x => _forkSettingCache.GetOne(x)).ToList();//in the order of the keys: that list doesn't tell the rows' numbers
			}
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				return SelectRows(mySqlConnection,listKeysValid);
			}
		}
		#endregion Get Methods

		#region Modification Methods
		///<summary>Saves the settings (each SettingKey with its SettingValue; their other fields are ignored) and returns the keys whose value changed.
		///Writes only those (ordinal: a change of case is a change), each with the database server's time, and, when any changed, one security-log
		///entry under permType (GetLogText: a key of ForkSettingKeys by its display name and its values as a person reads them, or "changed" for one
		///whose values are not logged; another key with its stored values after logPrefix, which it needs), puts the new values into the cache of
		///the process that saved (on a Middle Tier client also the client's) and signals InvalidType.Prefs so every other workstation reloads them.
		///Throws an ApplicationException, changing nothing, when the user does not have permType (checked here, so the rule holds through the
		///Middle Tier) or the list is not valid (ValidatePairs). A key saved at the same time by another computer cannot get two rows (the unique
		///key); the last save wins.</summary>
		public static List<string> Save(List<ForkSetting> listSettings,EnumPermType permType,string logPrefix) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				List<string> listKeysChangedMT=Meth.GetObject<List<string>>(MethodBase.GetCurrentMethod(),listSettings,permType,logPrefix);
				UpdateCache(listSettings,listKeysChangedMT);
				return listKeysChangedMT;
			}
			//Security.CurUser gets set on MT by the DtoProcessor so it matches the user from the client WS.
			if(!Security.IsAuthorized(permType,true)) {
				throw new ApplicationException(Lans.g("ForkSettings","Only a user with this permission can save these settings:")+" "
					+GroupPermissions.GetDesc(permType));
			}
			List<ForkSetting> listNew=ValidatePairs(listSettings);
			if(string.IsNullOrWhiteSpace(logPrefix) && listNew.Any(x => ForkSettingKeys.Find(x.SettingKey)==null)) {
				throw new ApplicationException("A save of the program's settings needs its security-log text.");
			}
			if(Api.PreferencesArea.PreferenceSave.IsCollecting) {//MA-ROUTE-PREFS: with the preferences of the same window, as one save
				return Api.PreferencesArea.PreferenceSave.CollectProgramSettings(listNew,logPrefix);
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {//The API checks each setting, writes the log line and signals the other computers.
				List<string> listKeysSaved=Api.SetupLists.ProgramSettingsSave.Save(listNew,x => IsValueKnown(x) && TryGetCached(x,out string? value) ? (true,value) : (false,null),logPrefix);
				UpdateCache(listNew,listKeysSaved);
				return listKeysSaved;
			}
			List<ForkSettingChange> listChanges;
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				Dictionary<string,ForkSetting> dictOld=new Dictionary<string,ForkSetting>(StringComparer.OrdinalIgnoreCase);
				foreach(ForkSetting forkSettingOld in SelectRows(mySqlConnection,listNew.Select(x => x.SettingKey).ToList())) {
					dictOld[forkSettingOld.SettingKey]=forkSettingOld;
				}
				listChanges=GetChanges(dictOld,listNew);
				foreach(ForkSettingChange forkSettingChange in listChanges) {
					using(MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit) "
						+"VALUES (@key,@value,NOW()) ON DUPLICATE KEY UPDATE SettingKey=VALUES(SettingKey),SettingValue=VALUES(SettingValue),DateTEdit=NOW()",
						mySqlConnection))
					{
						mySqlCommand.Parameters.Add(new MySqlParameter("@key",forkSettingChange.Key));
						mySqlCommand.Parameters.Add(new MySqlParameter("@value",forkSettingChange.ValueNew));
						mySqlCommand.ExecuteNonQuery();
					}
				}
			}
			List<string> listKeysChanged=listChanges.Select(x => x.Key).ToList();
			if(listChanges.Count>0) {
				SecurityLogs.MakeLogEntry(permType,0,GetLogText(logPrefix,listChanges));
				UpdateCache(listNew,listKeysChanged);
				Api.PreferencesArea.PreferenceSave.NoteDirectWrite();
				Signalods.SetInvalid(InvalidType.Prefs);
			}
			return listKeysChanged;
		}

		///<summary>PREDET-CATCHUP (docs/specs/catch-up-program.md, section 4): a compare-and-set of one row, for a lease (PredetCatchUpLease), not a
		///setting: writes valueNew only when the row still holds valueOld exactly (null: only when the key has no row; a row made at the same time
		///by another computer wins through the unique key) and says whether it wrote. No permission, no security-log entry, no cache update and no
		///signal: the row is read directly (GetValue). Throws ApplicationException for a key or value that is not valid.</summary>
		public static bool UpdateValueIfUnchanged(string key,string? valueOld,string valueNew) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),key,valueOld,valueNew);
			}
			string problem=GetKeyProblem(key);
			if(problem=="") {
				problem=GetValueProblem(key,valueNew);
			}
			if(problem!="") {
				throw new ApplicationException(problem);
			}
			if(Api.SetupLists.ProgramSettingsSave.IsOwnSetting(key)) {
				return SaveOwnByApi(key,valueOld,valueNew);
			}
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				if(valueOld==null) {
					using(MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit) VALUES (@key,@value,NOW())",
						mySqlConnection))
					{
						mySqlCommand.Parameters.Add(new MySqlParameter("@key",key));
						mySqlCommand.Parameters.Add(new MySqlParameter("@value",valueNew));
						try {
							return mySqlCommand.ExecuteNonQuery()>0;
						}
						catch(MySqlException ex) when(ex.Number==MYSQL_ERROR_DUPLICATE_KEY) {
							return false;//Another computer made the row first.
						}
					}
				}
				//BINARY: the column's collation ignores letter case; the comparison must be exact.
				using(MySqlCommand mySqlCommand=new MySqlCommand("UPDATE forksetting SET SettingValue=@value,DateTEdit=NOW() "
					+"WHERE SettingKey=@key AND BINARY SettingValue=BINARY @valueOld",mySqlConnection))
				{
					mySqlCommand.Parameters.Add(new MySqlParameter("@key",key));
					mySqlCommand.Parameters.Add(new MySqlParameter("@value",valueNew));
					mySqlCommand.Parameters.Add(new MySqlParameter("@valueOld",valueOld));
					return mySqlCommand.ExecuteNonQuery()>0;
				}
			}
		}

		///<summary>As UpdateValueIfUnchanged, for a key of ProgramSettingsSave's own settings: the signed-in user's, never a lease. With the setup lists saved through the OpenPMS API nothing is written here.</summary>
		public static bool UpdateOwnValueIfUnchanged(string key,string? valueOld,string valueNew) {
			Meth.NoCheckMiddleTierRole();
			return Api.SetupLists.SetupListsApi.IsOn() ? SaveOwnByApi(key,valueOld,valueNew) : UpdateValueIfUnchanged(key,valueOld,valueNew);
		}

		private static bool SaveOwnByApi(string key,string? valueOld,string valueNew) {
			bool isSaved=Api.SetupLists.ProgramSettingsSave.SaveOwn(key,valueOld,valueNew);
			if(isSaved) {
				UpdateCache(new List<ForkSetting> { new ForkSetting { SettingKey=key,SettingValue=valueNew } },new List<string> { key });
			}
			else if(Api.ApiRouting.IsReadInThisBuild(Api.ApiArea.ReferenceData)) {
				GetTableFromCache(true);//the value of another computer, which GetValue gives next
			}
			return isSaved;
		}
		#endregion Modification Methods

		#region Rules (no database)
		///<summary>Why the key cannot be used, or "" when it can: 1 to KEY_LENGTH_MAX ASCII letters and digits, starting with a capital letter.</summary>
		public static string GetKeyProblem(string? key) {
			if(string.IsNullOrEmpty(key)) {
				return "A setting key is empty.";
			}
			if(key.Length>KEY_LENGTH_MAX) {
				return "The setting key "+key.Substring(0,KEY_LENGTH_MAX)+"... is longer than "+KEY_LENGTH_MAX+" characters.";
			}
			if(key[0]<'A' || key[0]>'Z' || key.Any(x => !((x>='A' && x<='Z') || (x>='a' && x<='z') || (x>='0' && x<='9')))) {
				return "A setting key has letters and digits only and starts with a capital letter.";
			}
			return "";
		}

		///<summary>Why the value cannot be saved under key, or "" when it can: at most VALUE_LENGTH_MAX characters (a key of ForkSettingKeys: its own
		///limit, in characters or UTF-8 bytes), and no control character but tab.</summary>
		public static string GetValueProblem(string key,string? value) {
			if(value==null) {
				return "The setting "+key+" has no value.";
			}
			ForkSettingKey? forkSettingKey=ForkSettingKeys.Find(key);
			if(forkSettingKey!=null && forkSettingKey.IsLengthInBytes) {
				if(Encoding.UTF8.GetByteCount(value)>forkSettingKey.ValueLengthMax) {
					return "The value of the setting "+key+" is longer than "+forkSettingKey.ValueLengthMax+" bytes.";
				}
			}
			else {
				int lengthMax=forkSettingKey?.ValueLengthMax??VALUE_LENGTH_MAX;
				if(value.Length>lengthMax) {
					return "The value of the setting "+key+" is longer than "+lengthMax+" characters.";
				}
			}
			if(value.Any(x => char.IsControl(x) && x!='\t')) {
				return "The value of the setting "+key+" has a control character.";
			}
			return "";
		}

		///<summary>The settings to write, as given, or an ApplicationException naming the first problem: none, more than PAIRS_MAX, a key used twice
		///(without case), a key or a value that is not valid.</summary>
		public static List<ForkSetting> ValidatePairs(List<ForkSetting>? listSettings) {
			List<ForkSetting> listNew=new List<ForkSetting>();
			HashSet<string> hashSetKeys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach(ForkSetting? forkSetting in listSettings??new List<ForkSetting>()) {
				if(forkSetting==null) {
					throw new ApplicationException("A setting to save is missing.");
				}
				string problem=GetKeyProblem(forkSetting.SettingKey);
				if(problem=="") {
					problem=GetValueProblem(forkSetting.SettingKey,forkSetting.SettingValue);
				}
				if(problem!="") {
					throw new ApplicationException(problem);
				}
				if(!hashSetKeys.Add(forkSetting.SettingKey)) {
					throw new ApplicationException("The setting "+forkSetting.SettingKey+" is listed twice.");
				}
				listNew.Add(new ForkSetting { SettingKey=forkSetting.SettingKey,SettingValue=forkSetting.SettingValue });
			}
			if(listNew.Count==0) {
				throw new ApplicationException("No setting to save.");
			}
			if(listNew.Count>PAIRS_MAX) {
				throw new ApplicationException("At most "+PAIRS_MAX+" settings are saved at once.");
			}
			return listNew;
		}

		///<summary>The settings of listNew whose value differs (ordinal) from the stored one, or that have no row, in listNew's order.</summary>
		public static List<ForkSettingChange> GetChanges(IReadOnlyDictionary<string,ForkSetting> dictOld,List<ForkSetting> listNew) {
			List<ForkSettingChange> listChanges=new List<ForkSettingChange>();
			foreach(ForkSetting forkSettingNew in listNew) {
				string? valueOld=null;
				if(dictOld.TryGetValue(forkSettingNew.SettingKey,out ForkSetting? forkSettingOld)) {
					valueOld=forkSettingOld.SettingValue;
				}
				if(valueOld!=null && string.Equals(valueOld,forkSettingNew.SettingValue,StringComparison.Ordinal)) {
					continue;
				}
				listChanges.Add(new ForkSettingChange(forkSettingNew.SettingKey,valueOld,forkSettingNew.SettingValue));
			}
			return listChanges;
		}

		///<summary>The security-log text of a save: logPrefix (when given) and each change, separated by "; ". A key of ForkSettingKeys shows its
		///display name and its values as a person reads them ("Patient selected audit: Off to On", "Inventory expiry alert: 30 days to 45 days"), or
		///"changed" when its values are not logged ("DentalXChange partner service ID: changed"); another key its stored values ("CRM settings:
		///CrmRefreshSeconds 60 to 90; CrmPollActiveMinutes (none) to 20").</summary>
		public static string GetLogText(string? logPrefix,IEnumerable<ForkSettingChange> changes) {
			StringBuilder stringBuilder=new StringBuilder();
			if(!string.IsNullOrWhiteSpace(logPrefix)) {
				stringBuilder.Append(logPrefix.Trim()).Append(": ");
			}
			stringBuilder.Append(string.Join("; ",changes.Select(x => GetChangeText(x))));
			return stringBuilder.ToString();
		}

		///<summary>One change as GetLogText shows it.</summary>
		public static string GetChangeText(ForkSettingChange change) {
			ForkSettingKey? forkSettingKey=ForkSettingKeys.Find(change.Key);
			if(forkSettingKey==null) {
				return change.Key+" "+(change.ValueOld??TEXT_NONE)+" to "+change.ValueNew;
			}
			if(forkSettingKey.FuncFormat==null) {
				return forkSettingKey.DisplayName+": changed";
			}
			string textOld=forkSettingKey.FuncFormat(change.ValueOld);
			string textNew=forkSettingKey.FuncFormat(change.ValueNew);
			if(textOld==textNew) {
				return forkSettingKey.DisplayName+": "+textNew;//A missing row written with the value it already read as ("Inventory tracking: Off").
			}
			return forkSettingKey.DisplayName+": "+textOld+" to "+textNew;
		}

		///<summary>The keys, as given, or an ApplicationException for a key that is not valid or more than PAIRS_MAX keys.</summary>
		private static List<string> ValidateKeys(List<string>? listKeys) {
			List<string> listValid=(listKeys??new List<string>()).ToList();
			if(listValid.Count>PAIRS_MAX) {
				throw new ApplicationException("At most "+PAIRS_MAX+" settings are read at once.");
			}
			foreach(string key in listValid) {
				string problem=GetKeyProblem(key);
				if(problem!="") {
					throw new ApplicationException(problem);
				}
			}
			return listValid.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}
		#endregion Rules (no database)

		#region Helpers
		///<summary>A connection of its own to the database this program uses.</summary>
		private static MySqlConnection OpenConnection() {
			MySqlConnection mySqlConnection=DbConnectionSecurity.NewMySqlConnection(DataConnection.GetCurrentConnectionString());
			try {
				mySqlConnection.Open();
			}
			catch(Exception) {
				mySqlConnection.Dispose();
				throw;
			}
			return mySqlConnection;
		}

		private static List<ForkSetting> SelectRows(MySqlConnection mySqlConnection,List<string> listKeys) {
			List<string> listParameterNames=listKeys.Select((x,i) => "@key"+i.ToString(CultureInfo.InvariantCulture)).ToList();
			using(MySqlCommand mySqlCommand=new MySqlCommand("SELECT * FROM forksetting WHERE SettingKey IN ("+string.Join(",",listParameterNames)+") "
				+"ORDER BY ForkSettingNum",mySqlConnection))
			{
				for(int i=0;i<listKeys.Count;i++) {
					mySqlCommand.Parameters.Add(new MySqlParameter(listParameterNames[i],listKeys[i]));
				}
				using(MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader())
				using(DataTable table=new DataTable()) {
					table.Load(mySqlDataReader);
					return Crud.ForkSettingCrud.TableToList(table);
				}
			}
		}
		#endregion Helpers
	}

	///<summary>One setting a save changes: its key, the stored value (null: no row) and the new value.</summary>
	public sealed class ForkSettingChange {
		public string Key { get; }
		public string? ValueOld { get; }
		public string ValueNew { get; }

		public ForkSettingChange(string key,string? valueOld,string valueNew) {
			Key=key;
			ValueOld=valueOld;
			ValueNew=valueNew;
		}
	}
}

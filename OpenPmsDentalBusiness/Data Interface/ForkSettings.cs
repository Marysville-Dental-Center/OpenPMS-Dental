// The program's own settings table (docs/specs/fork-settings-table.md, package FORKSET): the settings of the program that Open Dental does not have,
// kept in the fork table forksetting instead of rows of the program's own in Open Dental's preference table. The CRM's refresh settings are the
// first (CrmRefreshSetting); the other Fork* preference rows move here over time (the roadmap).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using DataConnectionBase;
using MySqlConnector;

namespace OpenPmsDentalBusiness {
	///<summary>The program's settings (forksetting): one row per key, written only by Save, which checks the permission the settings need and writes
	///the security-log entry. Every statement runs with parameters on a connection of its own. The owner of each key applies its default and its
	///bounds to what GetValue and GetValues return (null or missing: no row). Not cached: each reader reads when it needs the value (the CRM once
	///per refresh), so a save counts on every workstation from its next read, and nothing has to be signalled.</summary>
	public class ForkSettings {
		///<summary>The longest key this class writes (the column holds 255).</summary>
		public const int KEY_LENGTH_MAX=64;
		///<summary>The longest value this class writes.</summary>
		public const int VALUE_LENGTH_MAX=4000;
		///<summary>The most keys one save or one read may name.</summary>
		public const int PAIRS_MAX=20;
		///<summary>How the log entry shows a key that had no row.</summary>
		public const string TEXT_NONE="(none)";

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

		///<summary>The stored values of the keys that have a row, by key (without case, as the column compares them). One query.</summary>
		public static Dictionary<string,string> GetValues(IReadOnlyCollection<string> keys) {
			Meth.NoCheckMiddleTierRole();
			Dictionary<string,string> dictValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
			foreach(ForkSetting forkSetting in GetRows(keys.ToList())) {
				dictValues[forkSetting.SettingKey]=forkSetting.SettingValue;
			}
			return dictValues;
		}

		///<summary>The rows of the keys, in the order they were added. Throws ApplicationException for a key that is not valid or more than PAIRS_MAX
		///keys.</summary>
		public static List<ForkSetting> GetRows(List<string> listKeys) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ForkSetting>>(MethodBase.GetCurrentMethod(),listKeys);
			}
			List<string> listKeysValid=ValidateKeys(listKeys);
			if(listKeysValid.Count==0) {
				return new List<ForkSetting>();
			}
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				return SelectRows(mySqlConnection,listKeysValid);
			}
		}
		#endregion Get Methods

		#region Modification Methods
		///<summary>Saves the settings (each SettingKey with its SettingValue; their other fields are ignored) and returns the keys whose value changed.
		///Writes only those (ordinal: a change of case is a change), each with the database server's time, and, when any changed, one security-log
		///entry under permType: logPrefix, then each changed key with its old and new value (GetLogText). Throws an ApplicationException, changing
		///nothing, when the user does not have permType (checked here, so the rule holds through the Middle Tier) or the list is not valid
		///(ValidatePairs). A key saved at the same time by another computer cannot get two rows (the unique key); the last save wins.</summary>
		public static List<string> Save(List<ForkSetting> listSettings,EnumPermType permType,string logPrefix) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<string>>(MethodBase.GetCurrentMethod(),listSettings,permType,logPrefix);
			}
			//Security.CurUser gets set on MT by the DtoProcessor so it matches the user from the client WS.
			if(!Security.IsAuthorized(permType,true)) {
				throw new ApplicationException(Lans.g("ForkSettings","Only a user with this permission can save these settings:")+" "
					+GroupPermissions.GetDesc(permType));
			}
			if(string.IsNullOrWhiteSpace(logPrefix)) {
				throw new ApplicationException("A save of the program's settings needs its security-log text.");
			}
			List<ForkSetting> listNew=ValidatePairs(listSettings);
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
			if(listChanges.Count>0) {
				SecurityLogs.MakeLogEntry(permType,0,GetLogText(logPrefix,listChanges));
			}
			return listChanges.Select(x => x.Key).ToList();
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

		///<summary>Why the value cannot be saved under key, or "" when it can: at most VALUE_LENGTH_MAX characters, and no control character but tab.
		///</summary>
		public static string GetValueProblem(string key,string? value) {
			if(value==null) {
				return "The setting "+key+" has no value.";
			}
			if(value.Length>VALUE_LENGTH_MAX) {
				return "The value of the setting "+key+" is longer than "+VALUE_LENGTH_MAX+" characters.";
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

		///<summary>"CRM settings: CrmRefreshSeconds 60 to 90; CrmPollActiveMinutes (none) to 20".</summary>
		public static string GetLogText(string logPrefix,IEnumerable<ForkSettingChange> changes) {
			StringBuilder stringBuilder=new StringBuilder(logPrefix.Trim()).Append(": ");
			stringBuilder.Append(string.Join("; ",changes.Select(x => x.Key+" "+(x.ValueOld??TEXT_NONE)+" to "+x.ValueNew)));
			return stringBuilder.ToString();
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

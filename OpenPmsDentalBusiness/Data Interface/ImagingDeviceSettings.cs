// A sensor's driver settings saved per device in the database (docs/specs/sensor-settings-per-device.md, package DEVSET): the rows of one imaging
// device's shared capture settings, read by every computer and written by a Setup save of Capture settings.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DataConnectionBase;
using MySqlConnector;

namespace OpenPmsDentalBusiness {
	///<summary>The shared capture settings of each imaging device (imagingdevicesetting). Every statement runs with parameters on a connection of its
	///own. A save (Save) holds the named lock opms_imagingdevicesetting_N for the device while it checks that the rows are still the ones the
	///saving computer loaded, writes the value rows, the row Stored last, and the Setup security-log entry the capture session checks the rows
	///against. MyISAM has no transactions: a save cut off part-way leaves rows that no longer match the latest entry, which the capture session
	///refuses and Capture settings repairs. What the rows mean is ImagingCapture's (DeviceSettingsState); this class only stores them. Not cached:
	///every capture session reads its device's rows.</summary>
	public class ImagingDeviceSettings {
		///<summary>The key of the row that marks a device whose settings moved to the database.</summary>
		public const string KEY_STORED="Stored";
		///<summary>The key of the row that lists the `Source.*` keys that stay per computer, separated by '|'.</summary>
		public const string KEY_PER_COMPUTER_KEYS="PerComputerKeys";
		///<summary>How long a save waits for another computer's save of the same device (GET_LOCK).</summary>
		public const int LOCK_TIMEOUT_SECONDS=10;
		///<summary>The most rows one device may have: the three image keys, the driver's settings (at most 100) and the two marker rows, with room.</summary>
		public const int ROWS_MAX=200;
		///<summary>The longest key: the column's length.</summary>
		public const int KEY_LENGTH_MAX=255;
		///<summary>The longest value this class writes (a `Source.*` value is far shorter; TwainSourceSettings.TextBytesMax bounds them all).</summary>
		public const int VALUE_LENGTH_MAX=4000;
		public const string TEXT_CHANGED="Another computer changed these settings; reopen Capture settings.";
		public const string TEXT_LOCKED="Another computer is saving the capture settings of this device; try again.";

		#region Get Methods
		///<summary>The rows of the device, in the order they were added. Empty when it has none.</summary>
		public static List<ImagingDeviceSetting> GetForDevice(long imagingDeviceNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ImagingDeviceSetting>>(MethodBase.GetCurrentMethod(),imagingDeviceNum);
			}
			if(Api.ImagesArea.ImageFiles.IsOn) {//READS-IMAGES
				return Api.SetupLists.ImagingDeviceSettingsSave.GetForDevice(imagingDeviceNum);
			}
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				return SelectForDevice(mySqlConnection,imagingDeviceNum);
			}
		}

		///<summary>A text that changes whenever one of the rows changes: their numbers, keys, values and edit times in order. A save compares the
		///signature of the rows it loaded with the one of the rows in the database under the lock.</summary>
		public static string GetSignature(IEnumerable<ImagingDeviceSetting>? listSettings) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(ImagingDeviceSetting setting in (listSettings??Enumerable.Empty<ImagingDeviceSetting>()).Where(x => x!=null)
				.OrderBy(x => x.ImagingDeviceSettingNum))
			{
				stringBuilder.Append(setting.ImagingDeviceSettingNum.ToString(CultureInfo.InvariantCulture)).Append('\n')
					.Append(setting.SettingKey??"").Append('\n')
					.Append(setting.SettingValue??"").Append('\n')
					.Append(setting.DateTEdit.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)).Append('\n');
			}
			using(SHA256 sha256=SHA256.Create()) {
				byte[] arrayHash=sha256.ComputeHash(Encoding.UTF8.GetBytes(stringBuilder.ToString()));
				return string.Concat(arrayHash.Select(x => x.ToString("x2",CultureInfo.InvariantCulture)));
			}
		}
		#endregion Get Methods

		#region Modification Methods
		///<summary>Replaces the device's rows with listSettings (key and value of each; their other fields are ignored) and writes the Setup
		///security-log entry logText (FKey the ImagingDeviceNum), under the device's named lock: a row whose key is not in the list is deleted, a
		///changed value is updated, a new key inserted, each with the database server's time, and the row Stored (when the list has it) is written
		///last, always with a new time, so that every save changes the signature. signatureLoaded: GetSignature of the rows the caller loaded.
		///Throws an ApplicationException, changing nothing, when the user does not have Setup (checked here, so the rule holds through the Middle
		///Tier), another computer holds the lock for more than LOCK_TIMEOUT_SECONDS, the rows changed since they were loaded, or the list is not
		///valid (a key used twice, ignoring case; too many rows; a key or value too long).</summary>
		public static void Save(long imagingDeviceNum,string signatureLoaded,List<ImagingDeviceSetting> listSettings,string logText) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),imagingDeviceNum,signatureLoaded,listSettings,logText);
				return;
			}
			//Security.CurUser gets set on MT by the DtoProcessor so it matches the user from the client WS.
			if(!Security.IsAuthorized(EnumPermType.Setup,true)) {
				throw new ApplicationException(Lans.g("ImagingDeviceSettings","Only a user with Setup can save the capture settings of an imaging device."));
			}
			List<ImagingDeviceSetting> listNew=Validate(imagingDeviceNum,listSettings,logText);
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.ImagingDeviceSettingsSave.Save(imagingDeviceNum,signatureLoaded??"",listNew,logText);
				return;
			}
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				string lockName=GetLockName(imagingDeviceNum);
				object? lockResult=ExecuteScalar(mySqlConnection,"SELECT GET_LOCK(@lockName,@timeout)",
					new MySqlParameter("@lockName",lockName),new MySqlParameter("@timeout",LOCK_TIMEOUT_SECONDS));
				if(lockResult==null || lockResult==DBNull.Value || Convert.ToInt64(lockResult,CultureInfo.InvariantCulture)!=1) {
					throw new ApplicationException(Lans.g("ImagingDeviceSettings",TEXT_LOCKED));
				}
				try {
					SaveLocked(mySqlConnection,imagingDeviceNum,signatureLoaded??"",listNew,logText);
				}
				finally {
					ExecuteScalar(mySqlConnection,"SELECT RELEASE_LOCK(@lockName)",new MySqlParameter("@lockName",lockName));
				}
			}
		}

		///<summary>Deletes every row of the device (ImagingDevices.Delete calls it when the device is deleted).</summary>
		public static void DeleteForDevice(long imagingDeviceNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),imagingDeviceNum);
				return;
			}
			Api.SetupLists.SetupListsApi.CheckNotRouted("imagingdevicesetting");
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				ExecuteNonQuery(mySqlConnection,"DELETE FROM imagingdevicesetting WHERE ImagingDeviceNum=@imagingDeviceNum",
					new MySqlParameter("@imagingDeviceNum",imagingDeviceNum));
			}
		}
		#endregion Modification Methods

		#region Helpers
		///<summary>"opms_imagingdevicesetting_12".</summary>
		public static string GetLockName(long imagingDeviceNum) {
			return "opms_imagingdevicesetting_"+imagingDeviceNum.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>Under the lock: the signature check, the writes in order, Stored last, then the security-log entry.</summary>
		private static void SaveLocked(MySqlConnection mySqlConnection,long imagingDeviceNum,string signatureLoaded,List<ImagingDeviceSetting> listNew,
			string logText)
		{
			List<ImagingDeviceSetting> listOld=SelectForDevice(mySqlConnection,imagingDeviceNum);
			if(!string.Equals(GetSignature(listOld),signatureLoaded,StringComparison.Ordinal)) {
				throw new ApplicationException(Lans.g("ImagingDeviceSettings",TEXT_CHANGED));
			}
			DateTime dateTimeNow=Convert.ToDateTime(ExecuteScalar(mySqlConnection,"SELECT NOW()"),CultureInfo.InvariantCulture);
			Dictionary<string,ImagingDeviceSetting> dictOld=new Dictionary<string,ImagingDeviceSetting>(StringComparer.OrdinalIgnoreCase);
			foreach(ImagingDeviceSetting settingOld in listOld) {
				dictOld[settingOld.SettingKey??""]=settingOld;
			}
			HashSet<string> hashSetKeysNew=new HashSet<string>(listNew.Select(x => x.SettingKey),StringComparer.OrdinalIgnoreCase);
			foreach(ImagingDeviceSetting settingOld in listOld.Where(x => !hashSetKeysNew.Contains(x.SettingKey??""))) {
				ExecuteNonQuery(mySqlConnection,"DELETE FROM imagingdevicesetting WHERE ImagingDeviceSettingNum=@num",
					new MySqlParameter("@num",settingOld.ImagingDeviceSettingNum));
			}
			//The value rows first, Stored last: a save cut off before Stored leaves a device whose rows the latest entry does not cover.
			List<ImagingDeviceSetting> listOrdered=listNew.Where(x => !IsStoredKey(x.SettingKey)).Concat(listNew.Where(x => IsStoredKey(x.SettingKey))).ToList();
			foreach(ImagingDeviceSetting settingNew in listOrdered) {
				ImagingDeviceSetting? settingOld;
				if(dictOld.TryGetValue(settingNew.SettingKey,out settingOld)) {
					if(settingOld.SettingValue==settingNew.SettingValue && settingOld.SettingKey==settingNew.SettingKey && !IsStoredKey(settingNew.SettingKey)) {
						continue;
					}
					ExecuteNonQuery(mySqlConnection,"UPDATE imagingdevicesetting SET SettingKey=@key,SettingValue=@value,DateTEdit=@dateTEdit "
						+"WHERE ImagingDeviceSettingNum=@num",
						new MySqlParameter("@key",settingNew.SettingKey),new MySqlParameter("@value",settingNew.SettingValue),
						new MySqlParameter("@dateTEdit",dateTimeNow),new MySqlParameter("@num",settingOld.ImagingDeviceSettingNum));
					continue;
				}
				ExecuteNonQuery(mySqlConnection,"INSERT INTO imagingdevicesetting (ImagingDeviceNum,SettingKey,SettingValue,DateTEdit) "
					+"VALUES (@imagingDeviceNum,@key,@value,@dateTEdit)",
					new MySqlParameter("@imagingDeviceNum",imagingDeviceNum),new MySqlParameter("@key",settingNew.SettingKey),
					new MySqlParameter("@value",settingNew.SettingValue),new MySqlParameter("@dateTEdit",dateTimeNow));
			}
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,logText,imagingDeviceNum,DateTime.MinValue);
		}

		private static bool IsStoredKey(string? key) {
			return string.Equals(key,KEY_STORED,StringComparison.OrdinalIgnoreCase);
		}

		///<summary>The rows to write, trimmed, or an ApplicationException.</summary>
		private static List<ImagingDeviceSetting> Validate(long imagingDeviceNum,List<ImagingDeviceSetting>? listSettings,string? logText) {
			if(imagingDeviceNum<=0) {
				throw new ApplicationException("An imaging device must be saved before its capture settings.");
			}
			if(string.IsNullOrWhiteSpace(logText)) {
				throw new ApplicationException("A save of the capture settings of an imaging device needs its security-log entry.");
			}
			List<ImagingDeviceSetting> listNew=new List<ImagingDeviceSetting>();
			HashSet<string> hashSetKeys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach(ImagingDeviceSetting? setting in listSettings??new List<ImagingDeviceSetting>()) {
				if(setting==null) {
					continue;
				}
				string key=(setting.SettingKey??"").Trim();
				string value=(setting.SettingValue??"").Trim();
				if(key=="" || key.Length>KEY_LENGTH_MAX) {
					throw new ApplicationException("A capture setting key is empty or longer than "+KEY_LENGTH_MAX+" characters.");
				}
				if(value.Length>VALUE_LENGTH_MAX) {
					throw new ApplicationException("The value of the capture setting "+key+" is longer than "+VALUE_LENGTH_MAX+" characters.");
				}
				if(!hashSetKeys.Add(key)) {
					throw new ApplicationException("The capture setting "+key+" is listed twice.");
				}
				listNew.Add(new ImagingDeviceSetting { ImagingDeviceNum=imagingDeviceNum,SettingKey=key,SettingValue=value });
			}
			if(listNew.Count>ROWS_MAX) {
				throw new ApplicationException("An imaging device has at most "+ROWS_MAX+" capture settings.");
			}
			return listNew;
		}

		///<summary>A connection of its own to the database this program uses, so the named lock stays with it from GET_LOCK to RELEASE_LOCK.</summary>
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

		private static List<ImagingDeviceSetting> SelectForDevice(MySqlConnection mySqlConnection,long imagingDeviceNum) {
			using(MySqlCommand mySqlCommand=new MySqlCommand("SELECT * FROM imagingdevicesetting WHERE ImagingDeviceNum=@imagingDeviceNum "
				+"ORDER BY ImagingDeviceSettingNum",mySqlConnection))
			{
				mySqlCommand.Parameters.Add(new MySqlParameter("@imagingDeviceNum",imagingDeviceNum));
				using(MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader())
				using(DataTable table=new DataTable()) {
					table.Load(mySqlDataReader);
					return Crud.ImagingDeviceSettingCrud.TableToList(table);
				}
			}
		}

		private static object? ExecuteScalar(MySqlConnection mySqlConnection,string command,params MySqlParameter[] arrayParameters) {
			using(MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection)) {
				mySqlCommand.Parameters.AddRange(arrayParameters);
				return mySqlCommand.ExecuteScalar();
			}
		}

		private static int ExecuteNonQuery(MySqlConnection mySqlConnection,string command,params MySqlParameter[] arrayParameters) {
			using(MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection)) {
				mySqlCommand.Parameters.AddRange(arrayParameters);
				return mySqlCommand.ExecuteNonQuery();
			}
		}
		#endregion Helpers
	}
}

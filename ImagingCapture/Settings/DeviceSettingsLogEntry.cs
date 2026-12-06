// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Settings {
	///<summary>DEVSET (docs/specs/sensor-settings-per-device.md, "Integrity checks"): a save of a device's shared capture settings in the database,
	///stored as the LogText of a Setup security-log entry with PatNum 0 and FKey=ImagingDeviceNum, with its own prefix. It has the hash of the
	///saved values (DeviceSettingsHash), the computer that saved, and the saved values themselves, so the keys that differ can be shown later.
	///Every computer checks the database's values against the device's latest entry, whatever computer wrote it (DeviceSettingsView). Pairs are
	///separated by "; " and escaped as CaptureVerificationRecord escapes them:
	///  Capture device settings saved (capture-device-settings/1): Device=12; DeviceDescription=..; Computer=..; DeviceSettingsHash=..;
	///  PreviousDeviceSettingsHash=..; Date=2026-11-29T09:15:00; Note=..; Changed=Bits|Source.Sensor.XRaySource; PerComputerKeys=Source.Sensor.UsbDevice;
	///  Value.Bits=16; Value.Source.Sensor.XRaySource=Wall</summary>
	public sealed class DeviceSettingsLogEntry {
		public const string FormatName=ImagingCapture.Settings.DeviceSettingsHash.FormatName;
		///<summary>Every entry's LogText starts with this.</summary>
		public const string LogPrefix="Capture device settings saved ("+FormatName+"): ";
		private const string PrefixValue="Value.";

		public long ImagingDeviceNum { get; set; }
		public string DeviceDescription { get; set; }="";
		///<summary>The computer that saved (ODEnvironment.MachineName). Not compared: the values are the device's.</summary>
		public string ComputerName { get; set; }="";
		///<summary>DeviceSettingsHash of the saved values: 64 lowercase hex digits.</summary>
		public string DeviceSettingsHash { get; set; }="";
		///<summary>The hash of the values before the save, or "" when the device was not stored.</summary>
		public string PreviousDeviceSettingsHash { get; set; }="";
		public DateTime DateTimeSaved { get; set; }
		public string Note { get; set; }="";
		///<summary>The keys whose shared value changed in this save, and PerComputerKeys when a tick changed.</summary>
		public List<string> ListChangedKeys { get; set; }=new List<string>();
		///<summary>The `Source.*` keys whose tick is off.</summary>
		public List<string> ListPerComputerKeys { get; set; }=new List<string>();
		///<summary>The saved shared values with a value, by key.</summary>
		public Dictionary<string,string> DictValues { get; set; }=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);

		///<summary>The saved value of key, or "" when the entry has none.</summary>
		public string GetValue(string key) {
			string value;
			return DictValues.TryGetValue((key??"").Trim(),out value) ? value : "";
		}

		public string ToLogText() {
			List<KeyValuePair<string,string>> listPairs=new List<KeyValuePair<string,string>>();
			void Add(string key,string value) {
				listPairs.Add(new KeyValuePair<string,string>(key,value??""));
			}
			Add("Device",ImagingDeviceNum.ToString(CultureInfo.InvariantCulture));
			Add("DeviceDescription",DeviceDescription);
			Add("Computer",ComputerName);
			Add("DeviceSettingsHash",DeviceSettingsHash);
			Add("PreviousDeviceSettingsHash",PreviousDeviceSettingsHash);
			Add("Date",DateTimeSaved.ToString("yyyy-MM-ddTHH:mm:ss",CultureInfo.InvariantCulture));
			Add("Note",Note);
			Add("Changed",string.Join("|",ListChangedKeys));
			Add("PerComputerKeys",string.Join("|",ListPerComputerKeys));
			foreach(KeyValuePair<string,string> pair in DictValues.OrderBy(x => DeviceSettingsKeys.IsFixedKey(x.Key) ? 0 : 1)
				.ThenBy(x => x.Key,StringComparer.OrdinalIgnoreCase))
			{
				Add(PrefixValue+pair.Key,pair.Value);
			}
			return LogPrefix+string.Join("; ",listPairs.Select(x => x.Key+"="+CaptureVerificationRecord.Escape(x.Value)));
		}

		///<summary>Reads an entry from a security-log text that starts with LogPrefix. False for any other text, or one without its device and hash.</summary>
		public static bool TryParse(string logText,out DeviceSettingsLogEntry entry) {
			entry=null;
			if(logText==null || !logText.StartsWith(LogPrefix,StringComparison.Ordinal)) {
				return false;
			}
			List<KeyValuePair<string,string>> listPairs=new List<KeyValuePair<string,string>>();
			Dictionary<string,string> dictPairs=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
			foreach(string part in logText.Substring(LogPrefix.Length).Split(';')) {
				int idx=part.IndexOf('=');
				if(idx<=0) {
					continue;
				}
				string key=part.Substring(0,idx).Trim();
				string value=CaptureVerificationRecord.Unescape(part.Substring(idx+1)).Trim();
				listPairs.Add(new KeyValuePair<string,string>(key,value));
				dictPairs[key]=value;
			}
			long imagingDeviceNum;
			if(!long.TryParse(Get(dictPairs,"Device"),NumberStyles.Integer,CultureInfo.InvariantCulture,out imagingDeviceNum) || imagingDeviceNum<=0) {
				return false;
			}
			DeviceSettingsLogEntry entryRead=new DeviceSettingsLogEntry {
				ImagingDeviceNum=imagingDeviceNum,
				DeviceDescription=Get(dictPairs,"DeviceDescription"),
				ComputerName=Get(dictPairs,"Computer"),
				DeviceSettingsHash=Get(dictPairs,"DeviceSettingsHash").ToLowerInvariant(),
				PreviousDeviceSettingsHash=Get(dictPairs,"PreviousDeviceSettingsHash").ToLowerInvariant(),
				Note=Get(dictPairs,"Note"),
				ListChangedKeys=Split(Get(dictPairs,"Changed")),
				ListPerComputerKeys=Split(Get(dictPairs,"PerComputerKeys")),
			};
			if(entryRead.DeviceSettingsHash.Length!=64) {
				return false;
			}
			DateTime dateTime;
			if(DateTime.TryParseExact(Get(dictPairs,"Date"),"yyyy-MM-ddTHH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out dateTime)) {
				entryRead.DateTimeSaved=dateTime;
			}
			foreach(KeyValuePair<string,string> pair in listPairs) {
				if(pair.Key.StartsWith(PrefixValue,StringComparison.OrdinalIgnoreCase) && pair.Key.Length>PrefixValue.Length && pair.Value!="") {
					entryRead.DictValues[pair.Key.Substring(PrefixValue.Length)]=pair.Value;
				}
			}
			entry=entryRead;
			return true;
		}

		///<summary>The latest entry for imagingDeviceNum among listSecurityLogs, by LogDateTime and then SecurityLogNum, made on any computer; null
		///when there is none.</summary>
		public static DeviceSettingsLogEntry FindLatest(IEnumerable<SecurityLog> listSecurityLogs,long imagingDeviceNum) {
			DeviceSettingsLogEntry entryLatest=null;
			SecurityLog securityLogLatest=null;
			foreach(SecurityLog securityLog in (listSecurityLogs??Enumerable.Empty<SecurityLog>()).Where(x => x!=null)) {
				DeviceSettingsLogEntry entry;
				if(!TryParse(securityLog.LogText,out entry) || entry.ImagingDeviceNum!=imagingDeviceNum) {
					continue;
				}
				if(securityLogLatest!=null && (securityLog.LogDateTime<securityLogLatest.LogDateTime
					|| (securityLog.LogDateTime==securityLogLatest.LogDateTime && securityLog.SecurityLogNum<securityLogLatest.SecurityLogNum)))
				{
					continue;
				}
				securityLogLatest=securityLog;
				entryLatest=entry;
			}
			return entryLatest;
		}

		private static List<string> Split(string text) {
			return (text??"").Split(new[] { '|' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x!="").ToList();
		}

		private static string Get(Dictionary<string,string> dictPairs,string key) {
			string value;
			return dictPairs.TryGetValue(key,out value) ? (value??"") : "";
		}
	}
}

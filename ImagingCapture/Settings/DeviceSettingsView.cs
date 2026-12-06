// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Config;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Settings {
	///<summary>How a device's shared capture settings in the database stand on this computer.</summary>
	public enum DeviceSettingsStatus {
		///<summary>The device has not moved (no Stored row): everything comes from this computer's capture.ini, as before DEVSET.</summary>
		NotStored,
		///<summary>Stored, and the database's values are the ones of the device's latest DeviceSettingsLogEntry.</summary>
		Verified,
		///<summary>Stored, and the database's values differ from the latest entry, or there is none: rows changed outside the program, or a save
		///cut off part-way. The session does not use them; a Setup save in Capture settings repairs it.</summary>
		ChangedOutside,
		///<summary>A row is not valid (DeviceSettingsState.Error): none of the device's values is used.</summary>
		Invalid,
		///<summary>The rows or the security log could not be read.</summary>
		Unknown,
	}

	///<summary>DEVSET (docs/specs/sensor-settings-per-device.md, "Reading: the effective settings"): a device's settings as every reader uses them on
	///this computer. Effective is an in-memory copy of capture.ini with no file path (a stray Save cannot write it): when the device is stored,
	///its Bits, ByteOrder16 and Polarity and every `Source.*` key that is shared come from the database, the file's values of those keys being
	///ignored even where the database has none (which then means the key's default), and the per-computer `Source.*` keys come from the file. A
	///`Source.*` key is per computer when it is in PerComputerKeys, or when the database has no value or tick for it yet and it looks like a
	///hardware identifier (DeviceSettingsKeys.IsSharedByDefault). A computer whose capture.ini has no SettingsCap cannot send `Source.*` values:
	///it still uses the shared image keys, and not the shared driver values (IsSourceSettingsUnused). When the device is not stored, Effective is
	///the file as it is.
	///
	///The gated-settings check of this computer (CaptureSettingsCheck) stays on the file alone. Status says whether the database's values are the
	///ones of the device's latest DeviceSettingsLogEntry; unless the device is NotStored or Verified (IsUsable), the session does not open the
	///source (Text).</summary>
	public sealed class DeviceSettingsView {
		///<summary>Design's sentence for values that differ from the latest entry, when no setting can be named (the rows have no entry).</summary>
		public const string TextChangedOutside="The driver settings of this device were changed outside Open PMS - Dental; review them in Setup.";
		///<summary>The part every changed-outside sentence has (GetTextChangedOutside).</summary>
		public const string TextChangedOutsideFragment="changed outside Open PMS - Dental; review";

		private DeviceSettingsView() {
		}

		public long ImagingDeviceNum { get; private set; }
		///<summary>This computer's capture.ini as loaded.</summary>
		public LocalCaptureConfig FileConfig { get; private set; }
		///<summary>The settings every reader uses (see the class summary). Never null.</summary>
		public LocalCaptureConfig Effective { get; private set; }
		public DeviceSettingsState State { get; private set; }
		public DeviceSettingsStatus Status { get; private set; }
		///<summary>DeviceSettingsHash of the database's values, or "" when not stored.</summary>
		public string CurrentHash { get; private set; }="";
		///<summary>The device's latest entry, on any computer, or null.</summary>
		public DeviceSettingsLogEntry LastSaved { get; private set; }
		///<summary>ChangedOutside: the keys whose database value differs from LastSaved (PerComputerKeys when a tick differs).</summary>
		public List<string> ListChangedKeys { get; private set; }=new List<string>();
		///<summary>Stored: the shared keys that still have a value in this computer's capture.ini, which is ignored (spec, "Leftovers").</summary>
		public List<string> ListLeftoverKeys { get; private set; }=new List<string>();
		///<summary>Stored, with shared `Source.*` values, and this computer's capture.ini has no SettingsCap: they are not sent here.</summary>
		public bool IsSourceSettingsUnused { get; private set; }
		///<summary>Unknown or Invalid: why.</summary>
		public string ErrorText { get; private set; }="";

		public bool IsStored => State!=null && State.IsStored;
		///<summary>The session may open the source with these settings: NotStored or Verified.</summary>
		public bool IsUsable => Status==DeviceSettingsStatus.NotStored || Status==DeviceSettingsStatus.Verified;
		///<summary>The hash a Test capture verification record names and is compared with (deviceSettingsHash=), or "" when the device is not stored.</summary>
		public string HashForRecord => Status==DeviceSettingsStatus.Verified ? CurrentHash : "";

		///<summary>Why the session does not open the source, or "" when IsUsable.</summary>
		public string Text {
			get {
				switch(Status) {
					case DeviceSettingsStatus.NotStored:
					case DeviceSettingsStatus.Verified:
						return "";
					case DeviceSettingsStatus.ChangedOutside:
						return GetTextChangedOutside(LastSaved==null ? new List<string>() : ListChangedKeys);
					case DeviceSettingsStatus.Invalid:
						return ErrorText+" Review the device's capture settings in Setup.";
					default:
						return "The driver settings of this device in the database could not be checked ("+ErrorText.Trim().TrimEnd('.')+"); review them "
							+"in Setup.";
				}
			}
		}

		///<summary>ChangedOutside, for Capture settings' notice: "Saving repairs it." when the sentence names one setting, "Saving repairs them."
		///otherwise.</summary>
		public string TextRepair => IsOneSetting(LastSaved==null ? new List<string>() : ListChangedKeys) ? "Saving repairs it." : "Saving repairs them.";

		///<summary>The sentence for shared settings that differ from the device's latest entry, naming them: "The shared setting
		///Source.Sensor.XRaySource of this device was changed outside Open PMS - Dental; review it in Setup.", the plural for several, "its
		///Shared ticks" for PerComputerKeys; TextChangedOutside when none can be named (Stored alone: rows without an entry).</summary>
		public static string GetTextChangedOutside(IEnumerable<string> listChangedKeys) {
			List<string> listKeys=GetSettingKeys(listChangedKeys);
			bool isTicks=(listChangedKeys??Enumerable.Empty<string>())
				.Any(x => string.Equals(x,ImagingDeviceSettings.KEY_PER_COMPUTER_KEYS,StringComparison.OrdinalIgnoreCase));
			if(listKeys.Count==0 && !isTicks) {
				return TextChangedOutside;
			}
			if(listKeys.Count==0) {
				return "The Shared ticks of this device were changed outside Open PMS - Dental; review them in Setup.";
			}
			if(listKeys.Count==1 && !isTicks) {
				return "The shared setting "+listKeys[0]+" of this device was changed outside Open PMS - Dental; review it in Setup.";
			}
			List<string> listParts=listKeys.ToList();
			if(isTicks) {
				listParts.Add("its Shared ticks");
			}
			return "The shared settings "+string.Join(", ",listParts.Take(listParts.Count-1))+" and "+listParts[listParts.Count-1]+" of this device "
				+"were changed outside Open PMS - Dental; review them in Setup.";
		}

		///<summary>The sentence of GetTextChangedOutside names exactly one setting.</summary>
		private static bool IsOneSetting(IEnumerable<string> listChangedKeys) {
			return GetSettingKeys(listChangedKeys).Count==1 && !(listChangedKeys??Enumerable.Empty<string>())
				.Any(x => string.Equals(x,ImagingDeviceSettings.KEY_PER_COMPUTER_KEYS,StringComparison.OrdinalIgnoreCase));
		}

		///<summary>The changed keys that are settings: not PerComputerKeys (the ticks) or Stored (rows without an entry).</summary>
		private static List<string> GetSettingKeys(IEnumerable<string> listChangedKeys) {
			return (listChangedKeys??Enumerable.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)
				&& !x.Equals(ImagingDeviceSettings.KEY_PER_COMPUTER_KEYS,StringComparison.OrdinalIgnoreCase)
				&& !x.Equals(ImagingDeviceSettings.KEY_STORED,StringComparison.OrdinalIgnoreCase)).ToList();
		}

		///<summary>The session log's line when the database wins over shared keys still in this computer's capture.ini, or "".</summary>
		public string LogNotice {
			get {
				if(!IsStored || ListLeftoverKeys.Count==0) {
					return "";
				}
				return "capture.ini still has driver settings for device "+ImagingDeviceNum.ToString(CultureInfo.InvariantCulture)
					+"; the database's are used ("+string.Join(", ",ListLeftoverKeys)+").";
			}
		}

		///<summary>The view of fileConfig for the device, with its rows read through store (null: no database, the device counts as not stored) and
		///checked against listSetupLogs (the device's Setup security-log entries; null when they could not be read). Never throws: a store that
		///fails gives Unknown with the file as the effective settings.</summary>
		public static DeviceSettingsView Load(LocalCaptureConfig fileConfig,long imagingDeviceNum,IDeviceSettingsStore store,IEnumerable<SecurityLog> listSetupLogs) {
			if(store==null) {
				return Build(fileConfig,imagingDeviceNum,DeviceSettingsState.Empty(imagingDeviceNum),listSetupLogs);
			}
			List<ImagingDeviceSetting> listRows;
			try {
				listRows=store.GetRows(imagingDeviceNum)??new List<ImagingDeviceSetting>();
			}
			catch(Exception ex) {
				DeviceSettingsView viewUnknown=Build(fileConfig,imagingDeviceNum,DeviceSettingsState.Empty(imagingDeviceNum),listSetupLogs);
				viewUnknown.Status=DeviceSettingsStatus.Unknown;
				viewUnknown.ErrorText="the database could not be read: "+ex.Message;
				return viewUnknown;
			}
			return Build(fileConfig,imagingDeviceNum,DeviceSettingsState.FromRows(imagingDeviceNum,listRows),listSetupLogs);
		}

		///<summary>The view of fileConfig and state. listSetupLogs null: the security log could not be read (Unknown for a stored device).</summary>
		public static DeviceSettingsView Build(LocalCaptureConfig fileConfig,long imagingDeviceNum,DeviceSettingsState state,IEnumerable<SecurityLog> listSetupLogs) {
			DeviceSettingsView view=new DeviceSettingsView {
				ImagingDeviceNum=imagingDeviceNum,
				FileConfig=fileConfig??LocalCaptureConfig.Load((string)null),
				State=state??DeviceSettingsState.Empty(imagingDeviceNum),
			};
			view.Effective=view.FileConfig.CreatePathlessCopy();
			if(view.State.Error!="") {
				view.Status=DeviceSettingsStatus.Invalid;
				view.ErrorText=view.State.Error;
				return view;
			}
			if(!view.State.IsStored) {
				view.Status=DeviceSettingsStatus.NotStored;
				return view;
			}
			view.CurrentHash=DeviceSettingsHash.Compute(view.State);
			view.BuildEffective();
			if(listSetupLogs==null) {
				view.Status=DeviceSettingsStatus.Unknown;
				view.ErrorText="the security log could not be read";
				return view;
			}
			view.LastSaved=DeviceSettingsLogEntry.FindLatest(listSetupLogs,imagingDeviceNum);
			if(view.LastSaved!=null && string.Equals(view.LastSaved.DeviceSettingsHash,view.CurrentHash,StringComparison.OrdinalIgnoreCase)) {
				view.Status=DeviceSettingsStatus.Verified;
				return view;
			}
			view.Status=DeviceSettingsStatus.ChangedOutside;
			view.ListChangedKeys=GetChangedKeys(view.LastSaved,view.State);
			return view;
		}

		///<summary>Whether the `Source.*` key is per computer for this device (see the class summary); fileValue is this computer's value of it.</summary>
		public static bool IsPerComputerKey(DeviceSettingsState state,string key,string fileValue) {
			if(!DeviceSettingsKeys.IsShareableSourceKey(key)) {
				return true;
			}
			if(state==null || !state.IsStored) {
				string reason;
				return !DeviceSettingsKeys.IsSharedByDefault(key,fileValue,out reason);
			}
			if(state.IsPerComputer(key)) {
				return true;
			}
			if(state.HasValue(key)) {
				return false;
			}
			string reasonRule;
			return !DeviceSettingsKeys.IsSharedByDefault(key,fileValue,out reasonRule);
		}

		///<summary>Effective for a stored device: the shared keys out of the file's copy, the database's values in.</summary>
		private void BuildEffective() {
			string section=LocalCaptureConfig.GetDeviceSection(ImagingDeviceNum);
			foreach(string key in DeviceSettingsKeys.ListFixedKeys) {
				if(FileConfig.GetString(section,key,"").Trim()!="") {
					ListLeftoverKeys.Add(key);
				}
				Effective.Remove(section,key);
			}
			foreach(string key in FileConfig.GetKeyNames(section).Where(x => TwainSourceSettings.IsSourceKey(x))) {
				string fileValue=FileConfig.GetString(section,key,"").Trim();
				if(IsPerComputerKey(State,key,fileValue)) {
					continue;
				}
				if(fileValue!="") {
					ListLeftoverKeys.Add(key.Trim());
				}
				Effective.Remove(section,key);
			}
			bool hasSettingsCap=FileConfig.GetString(section,GatedSettingsHash.KeySettingsCap,"").Trim()!="";
			foreach(KeyValuePair<string,string> pair in State.DictValues.OrderBy(x => x.Key,StringComparer.OrdinalIgnoreCase)) {
				if(DeviceSettingsKeys.IsFixedKey(pair.Key)) {
					Effective.Set(section,pair.Key,pair.Value);
					continue;
				}
				if(!hasSettingsCap) {
					IsSourceSettingsUnused=true;
					continue;
				}
				Effective.Set(section,pair.Key,pair.Value);
			}
		}

		///<summary>The keys whose value in state differs from entry's (every key the state has when there is no entry), then PerComputerKeys when
		///the per-computer keys differ.</summary>
		internal static List<string> GetChangedKeys(DeviceSettingsLogEntry entry,DeviceSettingsState state) {
			List<string> listKeys=new List<string>();
			IEnumerable<string> listAllKeys=DeviceSettingsKeys.ListFixedKeys.Concat(state.DictValues.Keys)
				.Concat(entry==null ? Enumerable.Empty<string>() : entry.DictValues.Keys).Distinct(StringComparer.OrdinalIgnoreCase);
			foreach(string key in listAllKeys) {
				string valueEntry=entry==null ? null : entry.GetValue(key);
				string valueState=state.GetValue(key);
				bool isDifferent=entry==null ? valueState!="" : (DeviceSettingsKeys.IsFixedKey(key)
					? GatedSettingsHash.NormalizeValue(key,valueEntry)!=GatedSettingsHash.NormalizeValue(key,valueState) : valueEntry!=valueState);
				if(isDifferent) {
					listKeys.Add(key);
				}
			}
			List<string> listPerComputerEntry=entry==null ? new List<string>() : entry.ListPerComputerKeys;
			if(!new HashSet<string>(listPerComputerEntry,StringComparer.OrdinalIgnoreCase).SetEquals(state.ListPerComputerKeys)) {
				listKeys.Add(ImagingDeviceSettings.KEY_PER_COMPUTER_KEYS);
			}
			if(entry==null && listKeys.Count==0) {
				listKeys.Add(ImagingDeviceSettings.KEY_STORED);
			}
			return listKeys;
		}
	}
}

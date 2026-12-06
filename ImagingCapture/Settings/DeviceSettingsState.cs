// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ImagingDeviceManager.Capture;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Settings {
	///<summary>DEVSET (docs/specs/sensor-settings-per-device.md): which keys of a device's [Device.N] section can be shared through the database, and
	///which of the sensor driver's `Source.*` keys start per computer.</summary>
	public static class DeviceSettingsKeys {
		///<summary>The image keys: they describe the image the sensor sends, the same on every computer, so they are always shared once the device is
		///stored (owner decision 2026-11-26).</summary>
		public static readonly ReadOnlyCollection<string> ListImageKeys=new ReadOnlyCollection<string>(new[] { "Bits","ByteOrder16","Polarity" });
		///<summary>Why a key starts unticked, for the row's help in Capture settings.</summary>
		public const string TextHardwareReason="looks like a hardware identifier, so it starts per computer";
		///<summary>The parts of a key's last part that mark a hardware binding (ignoring case).</summary>
		private static readonly string[] _arrayHardwareWords={ "Usb","Device","Port","Serial","Instance","Path","Address" };
		///<summary>`Source.` and a key the driver's description may name: Section.Key, letters and digits, each part starting with a letter, at most
		///32 each (SourceSettingsSchema's rule). Only such a key can be shared: nothing else can reach the database.</summary>
		private static readonly Regex _regexShareableSourceKey=new Regex(@"^Source\.[A-Za-z][A-Za-z0-9]{0,31}\.[A-Za-z][A-Za-z0-9]{0,31}$",
			RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);

		///<summary>IMG-DISP-2 (docs/specs/xray-display-rendering.md 4.1, owner 2026-12-02 Q2): the display image keys. They decide how the practice
		///files the device's X-rays, which must not depend on the computer, so they are shared like the image keys once the device is stored; unlike
		///them, each is in the device hash only when it is set, so the hash of every device that does not use them stays what it was.</summary>
		public static readonly ReadOnlyCollection<string> ListDisplayKeys=new ReadOnlyCollection<string>(new[] { KeyDisplayItem,KeyRawCategory });
		///<summary>The extended image information item of the source's display image (hex, the custom range 0x8000-0xFFFF); empty: off.</summary>
		public const string KeyDisplayItem="DisplayItem";
		///<summary>The image category (DefNum of DefCat.ImageCats) the 16-bit originals go to.</summary>
		public const string KeyRawCategory="RawCategory";
		///<summary>Every key that is always shared once the device is stored (the "all computers" rows): the image keys, then the display keys.</summary>
		public static readonly ReadOnlyCollection<string> ListFixedKeys=new ReadOnlyCollection<string>(ListImageKeys.Concat(ListDisplayKeys).ToList());

		///<summary>Bits, ByteOrder16 or Polarity (ignoring case).</summary>
		public static bool IsImageKey(string key) {
			return ListImageKeys.Contains((key??"").Trim(),StringComparer.OrdinalIgnoreCase);
		}

		///<summary>DisplayItem or RawCategory (ignoring case).</summary>
		public static bool IsDisplayKey(string key) {
			return ListDisplayKeys.Contains((key??"").Trim(),StringComparer.OrdinalIgnoreCase);
		}

		///<summary>An image key or a display key: always shared once the device is stored, with no "Shared" tick.</summary>
		public static bool IsFixedKey(string key) {
			return IsImageKey(key) || IsDisplayKey(key);
		}

		///<summary>A `Source.*` key that can have a "Shared" tick: `Source.Section.Key` with SourceSettingsSchema's characters. A key a hand edit gave
		///another form stays per computer.</summary>
		public static bool IsShareableSourceKey(string key) {
			return _regexShareableSourceKey.IsMatch((key??"").Trim());
		}

		///<summary>The first state of a key's "Shared" tick (spec, "Which keys start unticked"): false (per computer) with reason when its last part
		///contains Usb, Device, Port, Serial, Instance, Path or Address, ignoring case, or its value starts with USB\, PCI\, \\ (a network path) or a
		///drive letter and :\; otherwise true. Only the first state: the user's tick is what is stored.</summary>
		public static bool IsSharedByDefault(string key,string value,out string reason) {
			reason="";
			string keyTrimmed=(key??"").Trim();
			string lastPart=keyTrimmed.Substring(keyTrimmed.LastIndexOf('.')+1);
			string valueTrimmed=(value??"").Trim();
			bool isHardwareName=_arrayHardwareWords.Any(x => lastPart.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0);
			bool isHardwareValue=valueTrimmed.StartsWith(@"USB\",StringComparison.OrdinalIgnoreCase)
				|| valueTrimmed.StartsWith(@"PCI\",StringComparison.OrdinalIgnoreCase)
				|| valueTrimmed.StartsWith(@"\\",StringComparison.Ordinal)
				|| (valueTrimmed.Length>=3 && IsAsciiLetter(valueTrimmed[0]) && valueTrimmed[1]==':' && valueTrimmed[2]=='\\');
			if(isHardwareName || isHardwareValue) {
				reason=TextHardwareReason;
				return false;
			}
			return true;
		}

		private static bool IsAsciiLetter(char c) {
			return (c>='A' && c<='Z') || (c>='a' && c<='z');
		}
	}

	///<summary>DEVSET: a device's rows of imagingdevicesetting, read as untrusted text (spec, "Storage"): the image keys, the shared `Source.*` values,
	///PerComputerKeys and Stored. A row that is not valid refuses the device's values as a whole (Error, which the session shows and logs); without
	///Stored=1 the device has not moved, and every computer uses its own capture.ini as before.</summary>
	public sealed class DeviceSettingsState {
		private readonly Dictionary<string,string> _dictValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
		private readonly List<string> _listPerComputerKeys=new List<string>();

		private DeviceSettingsState(long imagingDeviceNum,List<ImagingDeviceSetting> listRows) {
			ImagingDeviceNum=imagingDeviceNum;
			ListRows=listRows;
		}

		public long ImagingDeviceNum { get; }
		///<summary>The rows as read, for the save's signature (ImagingDeviceSettings.GetSignature).</summary>
		public List<ImagingDeviceSetting> ListRows { get; }
		///<summary>The row Stored is 1 and every row is valid: the device's shared keys come from the database.</summary>
		public bool IsStored { get; private set; }
		///<summary>Why the rows cannot be used, one sentence, or "".</summary>
		public string Error { get; private set; }="";
		///<summary>The shared values with a value: image keys and `Source.*` keys, by key (ignoring case), trimmed.</summary>
		public IReadOnlyDictionary<string,string> DictValues => _dictValues;
		///<summary>The `Source.*` keys whose tick is off, as stored, ordinal ignoring case.</summary>
		public IReadOnlyList<string> ListPerComputerKeys => _listPerComputerKeys;
		public string Signature => ImagingDeviceSettings.GetSignature(ListRows);

		///<summary>The shared value of key, or "" (none: the key's default).</summary>
		public string GetValue(string key) {
			string value;
			return _dictValues.TryGetValue((key??"").Trim(),out value) ? value : "";
		}

		public bool HasValue(string key) {
			return _dictValues.ContainsKey((key??"").Trim());
		}

		public bool IsPerComputer(string key) {
			return _listPerComputerKeys.Contains((key??"").Trim(),StringComparer.OrdinalIgnoreCase);
		}

		///<summary>A device without rows: not stored.</summary>
		public static DeviceSettingsState Empty(long imagingDeviceNum) {
			return new DeviceSettingsState(imagingDeviceNum,new List<ImagingDeviceSetting>());
		}

		///<summary>The state of the device's rows. Never throws: a row that is not valid gives Error and IsStored false.</summary>
		public static DeviceSettingsState FromRows(long imagingDeviceNum,IEnumerable<ImagingDeviceSetting> listRowsIn) {
			List<ImagingDeviceSetting> listRows=(listRowsIn??Enumerable.Empty<ImagingDeviceSetting>()).Where(x => x!=null).ToList();
			DeviceSettingsState state=new DeviceSettingsState(imagingDeviceNum,listRows);
			string error=state.Read();
			if(error!="") {
				state._dictValues.Clear();
				state._listPerComputerKeys.Clear();
				state.IsStored=false;
				state.Error="The capture settings of device "+imagingDeviceNum.ToString(CultureInfo.InvariantCulture)+" in the database are not valid ("
					+error.TrimEnd('.')+"), so none of them is used.";
			}
			return state;
		}

		///<summary>Reads the rows; returns "" or the first problem.</summary>
		private string Read() {
			if(ListRows.Count>ImagingDeviceSettings.ROWS_MAX) {
				return "more than "+ImagingDeviceSettings.ROWS_MAX+" rows";
			}
			bool isStoredRow=false;
			int bytesSource=0;
			HashSet<string> hashSetKeys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach(ImagingDeviceSetting row in ListRows) {
				if(row.ImagingDeviceNum!=ImagingDeviceNum) {
					return "a row of another device";
				}
				string key=(row.SettingKey??"").Trim();
				string value=(row.SettingValue??"").Trim();
				if(!hashSetKeys.Add(key)) {
					return "the key "+Show(key)+" twice";
				}
				if(HasControlChar(value) || value.Length>ImagingDeviceSettings.VALUE_LENGTH_MAX) {
					return "the value of "+Show(key)+" has a control character or is too long";
				}
				if(key.Equals(ImagingDeviceSettings.KEY_STORED,StringComparison.OrdinalIgnoreCase)) {
					if(value!="1") {
						return "Stored is not 1";
					}
					isStoredRow=true;
					continue;
				}
				if(key.Equals(ImagingDeviceSettings.KEY_PER_COMPUTER_KEYS,StringComparison.OrdinalIgnoreCase)) {
					foreach(string keyPerComputer in value.Split(new[] { '|' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x!="")) {
						if(!DeviceSettingsKeys.IsShareableSourceKey(keyPerComputer)) {
							return "PerComputerKeys lists "+Show(keyPerComputer)+", which is not a sensor driver setting";
						}
						if(!_listPerComputerKeys.Contains(keyPerComputer,StringComparer.OrdinalIgnoreCase)) {
							_listPerComputerKeys.Add(keyPerComputer);
						}
					}
					continue;
				}
				if(DeviceSettingsKeys.IsFixedKey(key)) {
					string problem=GetImageValueProblem(key,value);
					if(problem!="") {
						return problem;
					}
				}
				else if(DeviceSettingsKeys.IsShareableSourceKey(key)) {
					if(value.IndexOf(';')>=0 || value.IndexOf('=')>=0) {
						return "the value of "+key+" has ';' or '='";
					}
					bytesSource+=Encoding.UTF8.GetByteCount(key.Substring(TwainSourceSettings.KeyPrefix.Length)+"="+value+";");
					if(bytesSource>TwainSourceSettings.TextBytesMax) {
						return "the driver settings are longer than the "+TwainSourceSettings.TextBytesMax+" bytes the driver takes";
					}
				}
				else {
					return "the key "+Show(key)+" is not a capture setting a device shares";
				}
				if(value!="") {
					_dictValues[key]=value;
				}
			}
			foreach(string keyPerComputer in _listPerComputerKeys) {
				if(_dictValues.ContainsKey(keyPerComputer)) {
					return keyPerComputer+" is both shared and per computer";
				}
			}
			_listPerComputerKeys.Sort(StringComparer.OrdinalIgnoreCase);
			IsStored=isStoredRow;
			return "";
		}

		///<summary>"" or why value is not a value of the image or display key (as TwainCaptureOptions reads them; "" is the key's default).</summary>
		internal static string GetImageValueProblem(string key,string value) {
			if(value=="") {
				return "";
			}
			if(key.Equals(DeviceSettingsKeys.KeyDisplayItem,StringComparison.OrdinalIgnoreCase)) {
				string reason;
				TwainCaptureOptions.ParseDisplayItem(value,out reason);
				return reason=="" ? "" : key+"="+value+" "+reason;
			}
			if(key.Equals(DeviceSettingsKeys.KeyRawCategory,StringComparison.OrdinalIgnoreCase)) {
				return ParseRawCategory(value)>0 ? "" : key+"="+value+" is not an image category number";
			}
			string[] arrayAllowed;
			if(key.Equals("Bits",StringComparison.OrdinalIgnoreCase)) {
				arrayAllowed=new[] { "16","14","8" };
			}
			else if(key.Equals("ByteOrder16",StringComparison.OrdinalIgnoreCase)) {
				arrayAllowed=Enum.GetNames(typeof(TwainByteOrder));
			}
			else {
				arrayAllowed=Enum.GetNames(typeof(TwainPolarity));
			}
			return arrayAllowed.Contains(value,StringComparer.OrdinalIgnoreCase) ? "" : key+"="+value+" is not one of "+string.Join(", ",arrayAllowed);
		}

		///<summary>A RawCategory value: a DefNum, digits only, above 0; 0 for anything else (off).</summary>
		public static long ParseRawCategory(string value) {
			string text=(value??"").Trim();
			long defNum;
			if(text=="" || text.Length>18 || !text.All(x => x>='0' && x<='9')
				|| !long.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out defNum) || defNum<=0)
			{
				return 0;
			}
			return defNum;
		}

		private static bool HasControlChar(string text) {
			return text.Any(x => char.IsControl(x));
		}

		///<summary>A key as the log shows it: at most 40 characters, control characters as '?'.</summary>
		private static string Show(string key) {
			string text=new string((key??"").Select(x => char.IsControl(x) ? '?' : x).ToArray());
			return text.Length>40 ? text.Substring(0,40)+"..." : text;
		}
	}

	///<summary>DEVSET: the SHA-256 of a device's shared values (spec, "Integrity checks"): the image keys with GatedSettingsHash's normalisation and
	///defaults, the shared `Source.*` values (keys in ordinal order ignoring case, lowercased; values as written) and PerComputerKeys, so moving a
	///key between shared and per computer is a logged change too. Every save that changes them writes a Setup security-log entry with it
	///(DeviceSettingsLogEntry), and every computer checks the database against the latest one (DeviceSettingsView).
	///  capture-device-settings/1
	///  Device=12
	///  Device.Bits=16
	///  Device.ByteOrder16=le
	///  Device.Polarity=
	///  Device.source.sensor.xraysource=Wall
	///  PerComputerKeys=source.sensor.usbdevice</summary>
	public static class DeviceSettingsHash {
		public const string FormatName="capture-device-settings/1";

		///<summary>The canonical text of the shared values dictValues (image and `Source.*` keys; others are skipped) and listPerComputerKeys.</summary>
		public static string GetCanonicalText(long imagingDeviceNum,IEnumerable<KeyValuePair<string,string>> listValues,IEnumerable<string> listPerComputerKeys) {
			if(imagingDeviceNum<=0) {
				throw new ArgumentOutOfRangeException(nameof(imagingDeviceNum),"An ImagingDeviceNum is positive.");
			}
			Dictionary<string,string> dictValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
			foreach(KeyValuePair<string,string> pair in listValues??Enumerable.Empty<KeyValuePair<string,string>>()) {
				dictValues[(pair.Key??"").Trim()]=(pair.Value??"").Trim();
			}
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append(FormatName).Append('\n');
			stringBuilder.Append("Device=").Append(imagingDeviceNum.ToString(CultureInfo.InvariantCulture)).Append('\n');
			foreach(string key in DeviceSettingsKeys.ListImageKeys) {
				string value;
				dictValues.TryGetValue(key,out value);
				stringBuilder.Append("Device.").Append(key).Append('=').Append(GatedSettingsHash.NormalizeValue(key,value??"")).Append('\n');
			}
			//IMG-DISP-2: the display keys only when set, so the hash of a device that does not use them is what it was (a test pins it).
			foreach(string key in DeviceSettingsKeys.ListDisplayKeys) {
				string value;
				dictValues.TryGetValue(key,out value);
				string valueNormalized=GatedSettingsHash.NormalizeValue(key,value??"");
				if(valueNormalized!="") {
					stringBuilder.Append("Device.").Append(key).Append('=').Append(valueNormalized).Append('\n');
				}
			}
			foreach(string key in dictValues.Keys.Where(x => DeviceSettingsKeys.IsShareableSourceKey(x) && dictValues[x]!="")
				.OrderBy(x => x,StringComparer.OrdinalIgnoreCase))
			{
				stringBuilder.Append("Device.").Append(key.ToLowerInvariant()).Append('=').Append(dictValues[key]).Append('\n');
			}
			List<string> listKeys=(listPerComputerKeys??Enumerable.Empty<string>()).Select(x => (x??"").Trim().ToLowerInvariant()).Where(x => x!="")
				.Distinct().OrderBy(x => x,StringComparer.Ordinal).ToList();
			stringBuilder.Append("PerComputerKeys=").Append(string.Join("|",listKeys)).Append('\n');
			return stringBuilder.ToString();
		}

		public static string Compute(long imagingDeviceNum,IEnumerable<KeyValuePair<string,string>> listValues,IEnumerable<string> listPerComputerKeys) {
			return GatedSettingsHash.ComputeFromCanonicalText(GetCanonicalText(imagingDeviceNum,listValues,listPerComputerKeys));
		}

		///<summary>The hash of the state's shared values; "" when the state is not stored.</summary>
		public static string Compute(DeviceSettingsState state) {
			if(state==null || !state.IsStored) {
				return "";
			}
			return Compute(state.ImagingDeviceNum,state.DictValues,state.ListPerComputerKeys);
		}
	}
}

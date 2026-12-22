// SCRIBE-1b (docs/specs/scribe-1-dictation.md, section 7; docs/port-notes/SCRIBE-1b.md): how a microphone or a button device is known again on every
// computer: by its Bluetooth address, else by its own USB serial number, else only by its model: vendor, product and name. Read from what Windows keeps of the device and the
// devices it hangs on. Every text here comes from a device: it is bounded and cleaned before it is used.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPmsDental {
	///<summary>One device of Windows' device tree, as Windows describes it; "" where it says nothing.</summary>
	public sealed class DictationDeviceNode {
		///<summary>"USB\VID_1234&amp;PID_5678\A1B2C3".</summary>
		public string InstanceId { get; set; }="";
		public string FriendlyName { get; set; }="";
		///<summary>The name the device itself gives (USB's product text).</summary>
		public string ReportedName { get; set; }="";
		///<summary>Windows' property of a paired Bluetooth device: 12 hexadecimal digits.</summary>
		public string BluetoothAddress { get; set; }="";
	}

	///<summary>What a device is known by.</summary>
	public sealed class DictationDeviceKey {
		public const int KeyLengthMax=100;
		public const int NameLengthMax=100;
		private const string PrefixName="name:";
		private const string NameUnknown="Unknown device";
		//The instance IDs' own patterns. The time-out bounds what a made-up ID can cost.
		private static readonly TimeSpan _timeSpanRegex=TimeSpan.FromMilliseconds(200);
		private static readonly Regex _regexUsb=new Regex(@"^USB\\VID_([0-9A-F]{4})&PID_([0-9A-F]{4})(&[^\\]*)?\\([^\\]+)$",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,_timeSpanRegex);
		///<summary>The address in a Bluetooth ID: "BTHENUM\DEV_001122AABBCC\...", "BTHENUM\{...}_VID&amp;...\7&amp;1a2b3c&amp;0&amp;001122AABBCC_C00000000",
		///"BTHLEDEVICE\{...}_DEV_VID&amp;..._001122aabbcc\...". The service's own number stands in braces, after a hyphen, and does not match.</summary>
		private static readonly Regex _regexBluetooth=new Regex(@"^BTH.*(?:[_&])([0-9A-F]{12})(?:_|\\|$)",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,_timeSpanRegex);
		private static readonly Regex _regexAddress=new Regex(@"^[0-9A-F]{12}$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,_timeSpanRegex);
		///<summary>The vendor and product in an ID of either kind: "USB\VID_1111&amp;PID_2222", "BTHENUM\{...}_VID&amp;00021111_PID&amp;2222",
		///"BTHLEDEVICE\{...}_DEV_VID&amp;021111_PID&amp;2222" (Bluetooth puts before the vendor who gave out its number).</summary>
		private static readonly Regex _regexModel=new Regex(@"[\\_]VID[_&](?:[0-9A-F]{2}|[0-9A-F]{4})?([0-9A-F]{4})[&_]PID[_&]([0-9A-F]{4})(?![0-9A-F])",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,_timeSpanRegex);
		///<summary>Windows numbers a second device of one model, "Microphone (2- USB Audio)", and differently on each computer.</summary>
		private static readonly Regex _regexCounter=new Regex(@"(^|\()\d{1,3}- ",RegexOptions.CultureInvariant,_timeSpanRegex);

		public string Key { get; }
		///<summary>False when the key is only the model, which every device of it shares.</summary>
		public bool IsKeyUnique { get; }
		public string Name { get; }

		private DictationDeviceKey(string key,bool isKeyUnique,string name) {
			Key=key;
			IsKeyUnique=isKeyUnique;
			Name=name;
		}

		///<summary>listNodes: the device, then what it hangs on, upwards. name: what Windows calls the device, or "" to take the device's own.
		///funcGetBluetoothName: the name a Bluetooth device was paired under, by its address. Null when nothing tells the device from any other: it has
		///no address, no serial number, no vendor and product, and no name.</summary>
		public static DictationDeviceKey? Get(IReadOnlyList<DictationDeviceNode> listNodes,string name,Func<string,string>? funcGetBluetoothName=null) {
			name=Clean(name,NameLengthMax);
			bool isBluetooth=false;
			string model="";
			for(int i=0;i<listNodes.Count;i++) {
				DictationDeviceNode dictationDeviceNode=listNodes[i];
				string address=GetBluetoothAddress(dictationDeviceNode);
				if(address!="") {
					name=name!="" ? name : Clean(funcGetBluetoothName?.Invoke(address),NameLengthMax);
					name=name!="" ? name : GetName(listNodes.Take(i+1).Reverse());
					return new DictationDeviceKey("bt:"+address,true,name!="" ? name : NameUnknown);
				}
				isBluetooth|=dictationDeviceNode.InstanceId.StartsWith("BTH",StringComparison.OrdinalIgnoreCase);
				Match match=_regexUsb.Match(dictationDeviceNode.InstanceId);
				if(match.Success && isBluetooth) {
					break;//the computer's own Bluetooth radio
				}
				model=model!="" ? model : GetModel(dictationDeviceNode.InstanceId);
				if(!match.Success) {
					continue;
				}
				if(match.Groups[3].Value.StartsWith("&MI_",StringComparison.OrdinalIgnoreCase)) {
					continue;//one function of the device; the device itself is next
				}
				name=name!="" ? name : GetName(listNodes.Take(i+1).Reverse());//the device's own first, never the hub's above it
				string serial=match.Groups[4].Value;
				if(IsRealSerial(serial)) {
					string key="usb:"+match.Groups[1].Value+":"+match.Groups[2].Value+":"+serial;
					if(key.Length<=KeyLengthMax) {
						return new DictationDeviceKey(key.ToLowerInvariant(),true,name!="" ? name : NameUnknown);
					}
				}
				break;//what comes above is the hub or the radio it hangs on, not the device
			}
			name=name!="" ? name : GetName(listNodes.Take(1));
			if(name=="") {
				if(model=="") {
					return null;
				}
				name=NameUnknown;
			}
			//With the vendor and product, so that another maker's device of the same name ("USB Keyboard") is not taken for this one.
			string prefix=PrefixName+model;
			return new DictationDeviceKey(prefix+Clean(_regexCounter.Replace(name,"$1"),KeyLengthMax-prefix.Length),false,name);
		}

		///<summary>"1111:2222:", lower case, or "" when the ID has no vendor and product, or none real.</summary>
		private static string GetModel(string instanceId) {
			Match match=_regexModel.Match(instanceId);
			if(!match.Success || match.Groups[1].Value=="0000") {
				return "";
			}
			return (match.Groups[1].Value+":"+match.Groups[2].Value+":").ToLowerInvariant();
		}

		///<summary>The address, 12 lower-case digits, or "" for none, or one no device has.</summary>
		private static string GetBluetoothAddress(DictationDeviceNode dictationDeviceNode) {
			string address=dictationDeviceNode.BluetoothAddress.Replace(":","");
			if(!_regexAddress.IsMatch(address)) {
				Match match=_regexBluetooth.Match(dictationDeviceNode.InstanceId);
				if(!match.Success) {
					return "";
				}
				address=match.Groups[1].Value;
			}
			if(address.All(x => x=='0') || address.All(x => x=='F' || x=='f')) {
				return "";
			}
			return address.ToLowerInvariant();
		}

		///<summary>False for the ID Windows makes up when a device gives no serial number (it has "&amp;" in it, and changes with the socket), and for the
		///fillers some makers leave in every device ("000000000000", "0123456789ABCDEF").</summary>
		private static bool IsRealSerial(string serial) {
			if(serial.Length<4 || serial.Any(x => x<=' ' || x>'~' || x=='&')) {
				return false;
			}
			if(serial.All(x => x==serial[0])) {
				return false;
			}
			const string digits="0123456789ABCDEF0123456789";
			return !digits.Contains(serial,StringComparison.OrdinalIgnoreCase) && !"12345678901234567890".Contains(serial,StringComparison.Ordinal);
		}

		private static string GetName(IEnumerable<DictationDeviceNode> nodes) {
			foreach(DictationDeviceNode dictationDeviceNode in nodes) {
				string name=Clean(dictationDeviceNode.ReportedName,NameLengthMax);
				name=name!="" ? name : Clean(dictationDeviceNode.FriendlyName,NameLengthMax);
				if(name!="") {
					return name;
				}
			}
			return "";
		}

		///<summary>A device's text for a screen or a key: at most lengthMax characters, without control and invisible formatting characters or half
		///characters, single spaces.</summary>
		public static string Clean(string? text,int lengthMax) {
			StringBuilder stringBuilder=new StringBuilder();
			if(text==null) {
				return "";
			}
			for(int i=0;i<text.Length && stringBuilder.Length<lengthMax;i++) {
				char c=text[i];
				if(char.IsHighSurrogate(c) && i+1<text.Length && char.IsLowSurrogate(text[i+1])) {
					if(stringBuilder.Length+2<=lengthMax && CharUnicodeInfo.GetUnicodeCategory(text,i)!=UnicodeCategory.Format) {
						stringBuilder.Append(c).Append(text[i+1]);
					}
					i++;
					continue;
				}
				if(char.IsWhiteSpace(c)) {
					if(stringBuilder.Length>0 && stringBuilder[stringBuilder.Length-1]!=' ') {
						stringBuilder.Append(' ');
					}
					continue;
				}
				UnicodeCategory unicodeCategory=char.GetUnicodeCategory(c);
				if(unicodeCategory!=UnicodeCategory.Control && unicodeCategory!=UnicodeCategory.Format && unicodeCategory!=UnicodeCategory.Surrogate
					&& unicodeCategory!=UnicodeCategory.PrivateUse && unicodeCategory!=UnicodeCategory.OtherNotAssigned)
				{
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString().TrimEnd();
		}

		///<summary>The device's instance ID in the path Windows gives of its interface, "\\?\HID#VID_1234&amp;PID_5678#7&amp;1a2b&amp;0&amp;0000#{...}": "" for
		///another form.</summary>
		public static string GetInstanceId(string interfacePath) {
			if(interfacePath.Length>1000 || (!interfacePath.StartsWith(@"\\?\",StringComparison.Ordinal) && !interfacePath.StartsWith(@"\??\",StringComparison.Ordinal))) {
				return "";
			}
			string path=interfacePath.Substring(4);
			int index=path.LastIndexOf("#{",StringComparison.Ordinal);
			if(index<=0 || path.Contains('\\')) {
				return "";
			}
			return path.Substring(0,index).Replace('#','\\');
		}
	}
}

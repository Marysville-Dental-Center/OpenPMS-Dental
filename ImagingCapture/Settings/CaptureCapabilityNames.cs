// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Config;

namespace ImagingCapture.Settings {
	///<summary>Readable names for the numbers in Capture settings (FB-1; IMG-CAPLABEL, docs/specs/capture-capability-labels.md): the custom
	///capabilities (rows of kind Capability, such as ContinuousCap=0x8001), the condition codes (CodeList, RefusedDisableCodes) and the image
	///information items (DisplayItem). The names are never in the code: each source numbers its own. They come, first, from the source itself
	///(the labels the session saves beside capture.ini, TwainCapabilityLabels; the names its settings description gives codes and items) and,
	///second, from capture.ini, one per line, name=number, for capabilities only (FB-1):
	///  [CapabilityNames]
	///  MYCAP_SETTINGS=0x8005
	///A source's name wins for the same number. Capture settings shows the name instead of the number, offers the named ones as a list, and
	///stores the hex number, so the gated settings hash and every reader of capture.ini are unchanged.</summary>
	public class CaptureCapabilityNames {
		public const string SectionCapabilityNames="CapabilityNames";

		private sealed class NameEntry {
			public CaptureSettingKind Kind;
			public int Number;
			public string Name;
			public string Help;
			public bool IsFromSource;
		}

		private readonly List<NameEntry> _listEntries=new List<NameEntry>();

		///<summary>No names: every value shows as written.</summary>
		public CaptureCapabilityNames() {
		}

		///<summary>The names of capture.ini [CapabilityNames] only. A line whose value is no capability number (hex, 0x0001-0xFFFF) or whose
		///name is not a plain word is skipped; for a number listed twice the first name wins.</summary>
		public static CaptureCapabilityNames Read(LocalCaptureConfig config) {
			CaptureCapabilityNames capabilityNames=new CaptureCapabilityNames();
			capabilityNames.AddConfigNames(config);
			return capabilityNames;
		}

		///<summary>The names for device imagingDeviceNum: the source's labels saved beside capture.ini (folderImaging; null: the folder of
		///config's primary file), the names its settings description (schema, may be null) gives condition codes and image information items,
		///then capture.ini [CapabilityNames].</summary>
		public static CaptureCapabilityNames Read(LocalCaptureConfig config,long imagingDeviceNum,SourceSettingsSchema schema,string folderImaging=null) {
			CaptureCapabilityNames capabilityNames=new CaptureCapabilityNames();
			string folder=folderImaging??(config?.PathPrimary==null ? null : Path.GetDirectoryName(config.PathPrimary));
			foreach(TwainCapabilityLabel label in TwainCapabilityLabels.Read(folder,imagingDeviceNum)) {
				capabilityNames.Add(CaptureSettingKind.Capability,label.Number,label.Label,label.Help,true);
			}
			if(schema!=null) {
				foreach(TwainCapabilityLabel label in schema.ListConditionCodeNames) {
					capabilityNames.Add(CaptureSettingKind.CodeList,label.Number,label.Label,"",true);
				}
				foreach(TwainCapabilityLabel label in schema.ListExtImageInfoNames) {
					capabilityNames.Add(CaptureSettingKind.DisplayItem,label.Number,label.Label,"",true);
				}
			}
			capabilityNames.AddConfigNames(config);
			return capabilityNames;
		}

		private void AddConfigNames(LocalCaptureConfig config) {
			if(config==null) {
				return;
			}
			foreach(string key in config.GetKeyNames(SectionCapabilityNames)) {
				string name=(key??"").Trim();
				int number;
				if(name=="" || !name.All(x => char.IsLetterOrDigit(x) || x=='_') || name.All(char.IsDigit)
					|| !TryParseHex(config.GetString(SectionCapabilityNames,key),out number) || number<=0 || number>ushort.MaxValue)
				{
					continue;
				}
				Add(CaptureSettingKind.Capability,number,name,"",false);
			}
		}

		///<summary>Adds a capability's name (tests, and capture.ini).</summary>
		public void Add(int number,string name) {
			Add(CaptureSettingKind.Capability,number,name,"",false);
		}

		///<summary>Adds a name of kind (Capability, CodeList or DisplayItem). A number or a name (any case) the kind already has is not added
		///again: the first wins, so the source's names, added first, win over capture.ini's.</summary>
		public void Add(CaptureSettingKind kind,int number,string name,string help,bool isFromSource) {
			if(string.IsNullOrWhiteSpace(name)
				|| _listEntries.Any(x => x.Kind==kind && (x.Number==number || string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase))))
			{
				return;
			}
			_listEntries.Add(new NameEntry { Kind=kind,Number=number,Name=name.Trim(),Help=help??"",IsFromSource=isFromSource });
		}

		///<summary>The number of capability names (the FB-1 meaning).</summary>
		public int Count => GetEntries(CaptureSettingKind.Capability).Count;

		///<summary>True when kind has at least one name.</summary>
		public bool HasNames(CaptureSettingKind kind) {
			return GetEntries(kind).Count>0;
		}

		///<summary>True for the kinds whose values can be named.</summary>
		public static bool IsNamedKind(CaptureSettingKind kind) {
			return kind==CaptureSettingKind.Capability || kind==CaptureSettingKind.CodeList || kind==CaptureSettingKind.DisplayItem;
		}

		private List<NameEntry> GetEntries(CaptureSettingKind kind) {
			return _listEntries.Where(x => x.Kind==kind).OrderBy(x => x.Number).ToList();
		}

		private NameEntry Find(CaptureSettingKind kind,int number) {
			return _listEntries.FirstOrDefault(x => x.Kind==kind && x.Number==number);
		}

		///<summary>The name of a capability number, or "" when it has none.</summary>
		public string GetName(int number) {
			return Find(CaptureSettingKind.Capability,number)?.Name??"";
		}

		///<summary>For the grid, a capability row: ToDisplay of kind Capability.</summary>
		public string ToDisplay(string text) {
			return ToDisplay(CaptureSettingKind.Capability,text);
		}

		///<summary>For the grid: each named number by its name ("Continuous mode"; a code list "Images pending | Closing"); a number without a
		///name as written, with "(unnamed)" once the kind has names, so it stands out; any other text as written (empty stays empty).</summary>
		public string ToDisplay(CaptureSettingKind kind,string text) {
			return Map(kind,text,true);
		}

		///<summary>For a capability row's value box: ToEditText of kind Capability.</summary>
		public string ToEditText(string text) {
			return ToEditText(CaptureSettingKind.Capability,text);
		}

		///<summary>For the value box: as ToDisplay, without "(unnamed)", so the text can be stored again as it stands.</summary>
		public string ToEditText(CaptureSettingKind kind,string text) {
			return Map(kind,text,false);
		}

		private string Map(CaptureSettingKind kind,string text,bool isMarkUnnamed) {
			if(!IsNamedKind(kind) || string.IsNullOrWhiteSpace(text)) {
				return text??"";
			}
			if(kind==CaptureSettingKind.CodeList) {
				string[] arrayParts=text.Split('|');
				return string.Join(" | ",arrayParts.Select(x => MapOne(kind,x.Trim(),isMarkUnnamed)));
			}
			return MapOne(kind,text,isMarkUnnamed);
		}

		private string MapOne(CaptureSettingKind kind,string text,bool isMarkUnnamed) {
			int number;
			if(!TryParseHex(text,out number)) {
				return text;
			}
			NameEntry entry=Find(kind,number);
			if(entry!=null) {
				return entry.Name;
			}
			return isMarkUnnamed && HasNames(kind) ? text.Trim()+" (unnamed)" : text;
		}

		///<summary>ToStored of kind Capability.</summary>
		public string ToStored(string text) {
			return ToStored(CaptureSettingKind.Capability,text);
		}

		///<summary>What is stored for what was typed or picked: a known name (any case, with or without a "(...)" after it) becomes its hex
		///number, each part of a code list separated by |; anything else is stored as typed and checked by the validator.</summary>
		public string ToStored(CaptureSettingKind kind,string text) {
			if(!IsNamedKind(kind) || text==null) {
				return text??"";
			}
			if(kind==CaptureSettingKind.CodeList) {
				if(text.Trim()=="") {
					return text;
				}
				return string.Join("|",text.Split('|').Select(x => StoreOne(kind,x.Trim())));
			}
			return StoreOne(kind,text);
		}

		private string StoreOne(CaptureSettingKind kind,string text) {
			string trimmed=(text??"").Trim();
			int idxParen=trimmed.IndexOf('(');
			string namePart=idxParen>0 ? trimmed.Substring(0,idxParen).Trim() : trimmed;
			//A label may hold parentheses itself ("Continuous mode (1.6)"): the whole text first, then the part before "(".
			NameEntry entry=_listEntries.FirstOrDefault(x => x.Kind==kind && string.Equals(x.Name,trimmed,StringComparison.OrdinalIgnoreCase))
				??_listEntries.FirstOrDefault(x => x.Kind==kind && string.Equals(x.Name,namePart,StringComparison.OrdinalIgnoreCase));
			if(entry!=null) {
				return ToHex(entry.Number);
			}
			return trimmed.EndsWith("(unnamed)",StringComparison.OrdinalIgnoreCase) ? namePart : text;
		}

		///<summary>The named values of kind for a list: (what is stored, what is shown), in number order. Empty when kind has no names.</summary>
		public List<KeyValuePair<string,string>> GetChoices(CaptureSettingKind kind) {
			return GetEntries(kind).Select(x => new KeyValuePair<string,string>(ToHex(x.Number),x.Name)).ToList();
		}

		///<summary>The help line of a capability row: GetHelp of kind Capability with no value.</summary>
		public string GetHelp() {
			return GetHelp(CaptureSettingKind.Capability,"");
		}

		///<summary>The help line for a row of kind with the value text: the source's help of the chosen capability with its number (for
		///support), or the names that can be typed, or how names appear.</summary>
		public string GetHelp(CaptureSettingKind kind,string text) {
			if(!IsNamedKind(kind)) {
				return "";
			}
			List<NameEntry> listEntries=GetEntries(kind);
			if(listEntries.Count==0) {
				if(kind==CaptureSettingKind.Capability) {
					return "Run Test capture once: a sensor driver that names its capabilities then shows them here by name. "
						+"Otherwise list names in capture.ini under ["+SectionCapabilityNames+"], one per line: NAME=0x8001.";
				}
				return "Run Test capture once: a sensor driver that names these numbers in its settings description then shows them here by name.";
			}
			int number;
			if(kind!=CaptureSettingKind.CodeList && TryParseHex(text,out number)) {
				NameEntry entry=Find(kind,number);
				if(entry!=null) {
					return entry.Name+(entry.Help=="" ? "" : ": "+entry.Help)+" ("+ToHex(entry.Number)+(entry.IsFromSource ? ", named by the sensor driver" : "")+").";
				}
			}
			string names=string.Join(", ",listEntries.Select(x => x.Name));
			return kind==CaptureSettingKind.CodeList ? "Type the names or numbers, separated by |: "+names+"."
				: "Pick one, or type its name or number: "+names+".";
		}

		private static string ToHex(int number) {
			return "0x"+number.ToString("X4",CultureInfo.InvariantCulture);
		}

		///<summary>The same rule as LocalCaptureConfig.TryParseHex.</summary>
		private static bool TryParseHex(string text,out int value) {
			value=0;
			if(text==null) {
				return false;
			}
			string digits=text.Trim();
			if(digits.StartsWith("0x",StringComparison.OrdinalIgnoreCase)) {
				digits=digits.Substring(2);
			}
			uint parsed;
			if(digits.Length==0 || !uint.TryParse(digits,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out parsed) || parsed>int.MaxValue) {
				return false;
			}
			value=(int)parsed;
			return true;
		}
	}
}

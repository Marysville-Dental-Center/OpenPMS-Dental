// The sending application the program's HL7 messages name (MSH-3 of the EHR messages, PID-3.4's assigning authority, the user of an SRR): Open PMS's
// name by default, a setting for an interface that expects another name. Package OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5; owner
// 2026-12-12, "Open PMS's name; CDAnet as is").
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.HL7 {
	///<summary>The name the program's HL7 messages give as their sending application, kept in the program's settings table (forksetting) and edited in
	///HL7 Defs (Setup, HL7). A missing, blank or unusable value is the default, Open PMS's name.</summary>
	public static class Hl7SendingApplication {
		///<summary>The key in forksetting.</summary>
		public const string KEY_NAME="Hl7SendingApplication";
		///<summary>Open PMS's name, the default.</summary>
		public const string DEFAULT_NAME="Open PMS";
		///<summary>The longest name: HL7's HD namespace ID (MSH-3.1, PID-3.4.1) is at most 20 characters.</summary>
		public const int LENGTH_MAX=20;
		///<summary>The characters HL7 uses as delimiters and escape (the program's messages use these five).</summary>
		private static readonly char[] _arrayDelimiters=new char[] { '|','^','~','\\','&' };

		///<summary>The saved name, or the default when there is none or it is not usable.</summary>
		public static string Get() {
			return GetFromValue(ForkSettings.GetCachedOrDefault(KEY_NAME,null));
		}

		///<summary>The name a stored value gives: the value trimmed, or the default when it is missing, blank or has a problem (GetProblem).</summary>
		public static string GetFromValue(string? value) {
			string name=(value??"").Trim();
			if(name=="" || GetProblem(name)!="") {
				return DEFAULT_NAME;
			}
			return name;
		}

		///<summary>Why name cannot be the sending application, or "" when it can: 1 to LENGTH_MAX printable characters, none of HL7's delimiters.
		///</summary>
		public static string GetProblem(string? name) {
			string nameTrim=(name??"").Trim();
			if(nameTrim=="") {
				return "Enter the sending application's name.";
			}
			if(nameTrim.Length>LENGTH_MAX) {
				return "The sending application's name is longer than "+LENGTH_MAX+" characters.";
			}
			if(nameTrim.Any(x => char.IsControl(x))) {
				return "The sending application's name has a character that is not printable.";
			}
			if(nameTrim.IndexOfAny(_arrayDelimiters)>=0) {
				return "The sending application's name may not have the characters | ^ ~ \\ &, which HL7 uses to separate fields.";
			}
			return "";
		}

		///<summary>Saves name (trimmed; the default when blank) under the Setup permission, with a security-log entry when it changed. Throws an
		///ApplicationException, saving nothing, when it has a problem or the user may not change setup.</summary>
		public static void Save(string? name) {
			string nameTrim=(name??"").Trim();
			if(nameTrim=="") {
				nameTrim=DEFAULT_NAME;
			}
			string problem=GetProblem(nameTrim);
			if(problem!="") {
				throw new ApplicationException(problem);
			}
			ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=KEY_NAME,SettingValue=nameTrim } },EnumPermType.Setup,
				"HL7 sending application");
		}
	}
}

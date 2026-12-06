// FB-2a (docs/specs/fb2-chart-notes-and-claims.md, sections 3.3 and 3.5): the two settings of the Chart - Procedures preferences page that
// shape chart notes, kept in the program's settings table (forksetting), each with today's behaviour of the design as its default.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>FB-2a's office-wide settings, read through the settings cache and saved with ForkSettings.Save (Setup; one security-log entry). A
	///database without the rows reads as the defaults. Never throws on read: the Chart reads them on every double-click and the Group Note window
	///on every open.</summary>
	public static class ChartNoteSettings {
		///<summary>"Double-click a procedure": 1 (default) types its note in its row of Progress Notes; 0 opens Procedure Info, as Open Dental.</summary>
		public const string KEY_DOUBLE_CLICK_EDITS_NOTE="ChartDoubleClickEditsNote";
		///<summary>"Group notes: show a second signature box": 0 (default) hides Open Dental 26.1's co-signer box; 1 shows it.</summary>
		public const string KEY_GROUP_NOTE_SECOND_SIGNATURE="GroupNoteShowSecondSignature";
		///<summary>The security log's name for these settings.</summary>
		public const string LOG_PREFIX="Chart - Procedures preferences";

		///<summary>True (the default) when a double-click on a procedure row opens its note for typing in the row.</summary>
		public static bool IsDoubleClickEditsNote() {
			return ReadBool(KEY_DOUBLE_CLICK_EDITS_NOTE,true);
		}

		///<summary>True when the Group Note window shows its second signature box. False by default (owner, 2026-12-02: only the doctor signs).</summary>
		public static bool IsGroupNoteSecondSignatureShown() {
			return ReadBool(KEY_GROUP_NOTE_SECOND_SIGNATURE,false);
		}

		///<summary>Saves both settings; writes only what changed (nothing over a missing row that equals the default). True when something changed.</summary>
		public static bool Save(bool isDoubleClickEditsNote,bool isGroupNoteSecondSignatureShown) {
			Meth.NoCheckMiddleTierRole();
			List<ForkSetting> listSettings=new List<ForkSetting>();
			if(IsDoubleClickEditsNote()!=isDoubleClickEditsNote) {
				listSettings.Add(new ForkSetting { SettingKey=KEY_DOUBLE_CLICK_EDITS_NOTE,SettingValue=POut.Bool(isDoubleClickEditsNote) });
			}
			if(IsGroupNoteSecondSignatureShown()!=isGroupNoteSecondSignatureShown) {
				listSettings.Add(new ForkSetting { SettingKey=KEY_GROUP_NOTE_SECOND_SIGNATURE,SettingValue=POut.Bool(isGroupNoteSecondSignatureShown) });
			}
			if(listSettings.Count==0) {
				return false;
			}
			return ForkSettings.Save(listSettings,EnumPermType.Setup,LOG_PREFIX).Count>0;
		}

		///<summary>The stored boolean, or the default for a missing or blank row or an unreadable cache.</summary>
		private static bool ReadBool(string key,bool isOnByDefault) {
			Meth.NoCheckMiddleTierRole();
			try {
				string? value=ForkSettings.GetCachedOrDefault(key,isOnByDefault ? "1" : "0");
				if(string.IsNullOrWhiteSpace(value)) {
					return isOnByDefault;
				}
				return PIn.Bool(value!.Trim());
			}
			catch(Exception ex) {
				ex.DoNothing();
				return isOnByDefault;
			}
		}
	}
}
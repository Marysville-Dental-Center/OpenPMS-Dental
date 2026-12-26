// PREDET-2 (docs/specs/predetermination-decision.md, sections 2 to 4): the program's two predetermination settings, kept in its settings table
// (forksetting): the practice's candidate codes and ranges (stored as carrier.PreAuthCodes is, checked by CarrierPreAuths.Check) and the quiet
// time after the provider's last decision before the program makes the preauthorization. Edited in Setup > Family / Insurance > Predeterminations.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using CodeBase;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDentalBusiness {
	///<summary>The two settings, read through the settings cache (a database without the rows reads as the defaults: no codes, 15 minutes) and
	///saved with ForkSettings.Save under Setup, one security-log entry.</summary>
	public static class PredetSettings {
		///<summary>The practice's candidate codes and ranges, as carrier.PreAuthCodes stores them ("D2740,D6010-D6199"). Empty by default.</summary>
		public const string KEY_CANDIDATE_CODES="PredetCandidateCodes";
		///<summary>Minutes after the provider's last decision for a patient before the program makes the preauthorization (1 to 240, default 15).
		///</summary>
		public const string KEY_QUIET_MINUTES="PredetQuietMinutes";
		public const string LOG_PREFIX="Predeterminations setup";

		///<summary>The practice's list, "" when none or unreadable. Never throws: the Treatment Plan module reads it on every fill.</summary>
		public static string GetCandidateCodes() {
			Meth.NoCheckMiddleTierRole();
			try {
				return ForkSettings.GetCachedOrDefault(KEY_CANDIDATE_CODES,"")??"";
			}
			catch(Exception ex) {
				ex.DoNothing();
				return "";
			}
		}

		///<summary>The quiet time in minutes, the default for a missing or unreadable value. Never throws.</summary>
		public static int GetQuietMinutes() {
			Meth.NoCheckMiddleTierRole();
			try {
				return PredetLogic.ParseQuietMinutes(ForkSettings.GetCachedOrDefault(KEY_QUIET_MINUTES,null));
			}
			catch(Exception ex) {
				ex.DoNothing();
				return PredetLogic.QUIET_MINUTES_DEFAULT;
			}
		}

		///<summary>Saves both (codes in their stored form, already checked); writes only what changed. True when something changed.</summary>
		public static bool Save(string candidateCodes,int quietMinutes) {
			Meth.NoCheckMiddleTierRole();
			List<ForkSetting> listSettings=new List<ForkSetting>();
			if(GetCandidateCodes()!=(candidateCodes??"")) {
				listSettings.Add(new ForkSetting { SettingKey=KEY_CANDIDATE_CODES,SettingValue=candidateCodes??"" });
			}
			if(GetQuietMinutes()!=quietMinutes) {
				listSettings.Add(new ForkSetting { SettingKey=KEY_QUIET_MINUTES,SettingValue=quietMinutes.ToString(CultureInfo.InvariantCulture) });
			}
			if(listSettings.Count==0) {
				return false;
			}
			return ForkSettings.Save(listSettings,EnumPermType.Setup,LOG_PREFIX).Count>0;
		}
	}
}

// The Perio Chart's readings are also saved while charting (owner, 2026-12-22; docs/specs/api-chart-clinical.md, 3.6): every so many seconds while something
// changed, so a computer that stops loses a minute of readings, not an exam. The number of seconds is a setting of the program's own (forksetting), edited in
// Perio Setup. The window asks IsDue once a second and saves; this only counts.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenPmsDentalBusiness {
	///<summary>Counts the time since the first reading that is not saved yet, for one Perio Chart window.</summary>
	public sealed class PerioAutoSave {
		public const string KEY_SECONDS="PerioAutoSaveSeconds";
		public const int SECONDS_DEFAULT=60;
		///<summary>Under this the window would be saving more than charting.</summary>
		public const int SECONDS_MIN=10;
		public const int SECONDS_MAX=3600;
		public const string LOG_PREFIX="Perio Setup";
		public static readonly string TextInvalid="Save readings every: enter a number of seconds from "+SECONDS_MIN+" to "+SECONDS_MAX+", or 0 for off.";
		private readonly TimeProvider _timeProvider;
		private long? _timestampChanged;

		public PerioAutoSave(TimeProvider timeProvider) {
			_timeProvider=timeProvider;
		}

		///<summary>True when readings have waited the setting's seconds, and every time it is asked after that until Restart.</summary>
		public bool IsDue(bool hasUnsavedReadings,int seconds) {
			if(seconds<=0 || !hasUnsavedReadings) {
				_timestampChanged=null;
				return false;
			}
			if(_timestampChanged==null) {
				_timestampChanged=_timeProvider.GetTimestamp();
				return false;
			}
			return _timeProvider.GetElapsedTime(_timestampChanged.Value)>=TimeSpan.FromSeconds(seconds);
		}

		///<summary>After a save, also one that failed: readings not saved wait as long again.</summary>
		public void Restart() {
			_timestampChanged=_timeProvider.GetTimestamp();
		}

		#region The setting
		///<summary>0 is off. From the cache of the preferences' group.</summary>
		public static int GetSeconds() {
			Meth.NoCheckMiddleTierRole();
			return ParseSeconds(ForkSettings.GetCachedOrDefault(KEY_SECONDS,null));
		}

		///<summary>The seconds of a stored value; the default when it is missing or not one the setting allows.</summary>
		public static int ParseSeconds(string? value) {
			return IsValid(value,CultureInfo.InvariantCulture,out int seconds) ? seconds : SECONDS_DEFAULT;
		}

		///<summary>What the user typed; false when it is not 0 or from SECONDS_MIN to SECONDS_MAX.</summary>
		public static bool TryParseTyped(string? text,out int seconds) {
			return IsValid(text,CultureInfo.CurrentCulture,out seconds);
		}

		private static bool IsValid(string? text,CultureInfo cultureInfo,out int seconds) {
			return int.TryParse((text??"").Trim(),NumberStyles.None,cultureInfo,out seconds) && (seconds==0 || (seconds>=SECONDS_MIN && seconds<=SECONDS_MAX));
		}

		///<summary>Saves the setting (Setup; one security-log entry). True when it changed.</summary>
		public static bool SaveSeconds(int seconds) {
			Meth.NoCheckMiddleTierRole();
			if(seconds!=0 && (seconds<SECONDS_MIN || seconds>SECONDS_MAX)) {
				throw new ArgumentOutOfRangeException(nameof(seconds));
			}
			if(GetSeconds()==seconds) {
				return false;
			}
			return ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=KEY_SECONDS,SettingValue=seconds.ToString(CultureInfo.InvariantCulture) } },
				EnumPermType.Setup,LOG_PREFIX).Count>0;
		}
		#endregion The setting
	}
}

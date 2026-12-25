// BUGS-TIME (docs/specs/api-accounting-time-supplies.md, section 9, 8, 9 and 30): hours typed in Edit Clock Event and Edit Time Adjustment.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>What the hours typed into the time card windows mean.</summary>
	public static class TypedHours {
		///<summary>What a clock event stores when overtime, Rate 2 or Rate 3 is not entered by hand.</summary>
		public static readonly TimeSpan TimeSpanNone=TimeSpan.FromHours(-1);

		///<summary>True when the overtime entered by hand is more than the time clocked with the adjustment entered by hand. All of it may be overtime.</summary>
		public static bool IsMoreThanClocked(TimeSpan timeSpanClocked,TimeSpan timeSpanAdjust,TimeSpan timeSpanOvertime) {
			Meth.NoCheckMiddleTierRole();
			return timeSpanClocked+timeSpanAdjust-timeSpanOvertime<TimeSpan.Zero;
		}

		///<summary>Rate 2 or Rate 3 hours entered by hand: "1:30", "1.5", or blank for none (TimeSpanNone). False when they cannot be read or are below 0
		///(-1 would be stored as none).</summary>
		public static bool TryParseRate(string text,out TimeSpan timeSpan) {
			Meth.NoCheckMiddleTierRole();
			timeSpan=TimeSpanNone;
			if(text=="") {
				return true;
			}
			if(text.Contains(':')) {
				try {
					timeSpan=ClockEvents.ParseHours(text);
				}
				catch(Exception) {//ParseHours has only this one for a text it does not take
					return false;
				}
				return timeSpan>=TimeSpan.Zero;
			}
			if(!double.TryParse(text,out double hours) || !(hours>=0 && hours<=800)) {//a TIME column ends at 838 hours
				return false;
			}
			timeSpan=ODTimeSpan.FromHours(hours);
			return true;
		}

		///<summary>No clock event has both Rate 2 and Rate 3 hours. So with one of them entered by hand the other is 0 by hand, also when its box was emptied: none (TimeSpanNone) would add
		///what Calc Daily works out.</summary>
		public static void KeepOneRate(ref TimeSpan timeSpanRate2,ref TimeSpan timeSpanRate3) {
			Meth.NoCheckMiddleTierRole();
			if(timeSpanRate2>TimeSpan.Zero && timeSpanRate3==TimeSpanNone) {
				timeSpanRate3=TimeSpan.Zero;
			}
			else if(timeSpanRate3>TimeSpan.Zero && timeSpanRate2==TimeSpanNone) {
				timeSpanRate2=TimeSpan.Zero;
			}
		}

		///<summary>The hours to save for a box: those stored when the text is still what the window shows for them (only minutes, or two decimals), else
		///those typed.</summary>
		public static TimeSpan KeepIfUnchanged(string text,TimeSpan timeSpanTyped,TimeSpan timeSpanStored) {
			Meth.NoCheckMiddleTierRole();
			return text==ClockEvents.Format(timeSpanStored) ? timeSpanStored : timeSpanTyped;
		}

		///<summary>The hours Edit Time Adjustment shows for an adjustment: overtime, paid time off, or regular hours.</summary>
		public static TimeSpan GetShown(TimeAdjust timeAdjust) {
			Meth.NoCheckMiddleTierRole();
			if(timeAdjust.OTimeHours!=TimeSpan.Zero) {
				return timeAdjust.OTimeHours;
			}
			return timeAdjust.PtoDefNum==0 ? timeAdjust.RegHours : timeAdjust.PtoHours;
		}
	}
}

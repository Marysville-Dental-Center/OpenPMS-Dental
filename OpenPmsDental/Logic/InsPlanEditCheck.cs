// FB-2d-2 (docs/specs/fb2d-windows-beside-the-program.md, sections 3 and 8): Insurance Plan's save-time check. A plan is shared by every
// subscriber and can be edited in two places at once (this window beside the program, the Insurance Plans list, another computer). The window
// keeps the plan's edit time stamp (SecDateTEdit, set by the database on every change) as it opened; on Save, a plan whose stamp moved was
// changed elsewhere meanwhile, and the save is refused with the reason, so neither edit is lost without the user knowing.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class InsPlanEditCheck {
		public const string TEXT_CHANGED="This insurance plan was changed in another window or on another computer after this window opened, so it was not "
			+"saved. Close this window and open the plan again to see the changes, then make your edits again.";

		///<summary>The plan's edit time stamp now, from the database; null when the plan does not exist (the window's own checks say so).</summary>
		public static DateTime? GetStampNow(long planNum) {
			if(planNum==0) {
				return null;
			}
			return InsPlans.GetPlan(planNum,new List<InsPlan>())?.SecDateTEdit;
		}

		///<summary>Null when the plan may be saved: it is as the window opened it, or it no longer exists (the window's own checks refuse that),
		///or the window did not keep a stamp. Else the reason the save is refused, translated by funcTranslate.</summary>
		public static string? GetRefusal(long planNum,DateTime? dateTStampAtOpen,Func<string,string> funcTranslate) {
			return dateTStampAtOpen==null ? null : GetRefusal(dateTStampAtOpen,GetStampNow(planNum),funcTranslate);
		}

		///<summary>The same with the stamp now, read already; null when the plan no longer exists.</summary>
		public static string? GetRefusal(DateTime? dateTStampAtOpen,DateTime? dateTStampNow,Func<string,string> funcTranslate) {
			if(dateTStampAtOpen==null || dateTStampNow==null || dateTStampNow.Value==dateTStampAtOpen.Value) {
				return null;
			}
			return funcTranslate(TEXT_CHANGED);
		}
	}
}

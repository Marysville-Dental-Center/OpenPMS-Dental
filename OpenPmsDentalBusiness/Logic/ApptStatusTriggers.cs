// BUGS-PREFERENCES (docs/port-notes/BUGS-PREFERENCES.md): the lists of appointment statuses that follow the three statuses for arrived, seated and
// dismissed (Preferences, Appointment - Appearance).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class ApptStatusTriggers {
		///<summary>A patient with one of the statuses in these lists gets no such message.</summary>
		private static readonly PrefName[] _arrayExcludeLists=new[] { PrefName.ApptConfirmExcludeEConfirm,PrefName.ApptConfirmExcludeESend,
			PrefName.ApptConfirmExcludeERemind,PrefName.ApptConfirmExcludeEThankYou,PrefName.ApptConfirmExcludeEclipboard,PrefName.ApptConfirmExcludeArrivalSend,
			PrefName.ApptConfirmExcludeArrivalResponse,PrefName.ApptConfirmExcludeNewPatThankYou };

		///<summary>Call after one of the three was changed to defNum: adds the new status to the lists, but the one for dismissed, which general
		///messages go to: that is taken out of their list. The arrived one is also added to ApptConfirmByodEnabled. Nothing is added for none (0). The
		///status that was the trigger before stays in the lists: a patient who has it still gets no reminder.</summary>
		public static void AddToLists(PrefName prefNameTrigger,long defNum) {
			Meth.NoCheckMiddleTierRole();
			if(defNum==0 || Api.PreferencesArea.PreferenceSave.IsApis(prefNameTrigger.ToString())) {//MA-ROUTE-PREFS: savePreferences adds it to the lists with the trigger
				return;
			}
			foreach(PrefName prefName in _arrayExcludeLists) {
				Prefs.UpdateString(prefName,Add(PrefC.GetString(prefName),defNum));
			}
			string generalMessage=PrefC.GetString(PrefName.ApptConfirmExcludeGeneralMessage);
			Prefs.UpdateString(PrefName.ApptConfirmExcludeGeneralMessage,defNum==PrefC.GetLong(PrefName.AppointmentTimeDismissedTrigger)
				? Remove(generalMessage,defNum) : Add(generalMessage,defNum));
			if(prefNameTrigger==PrefName.AppointmentTimeArrivedTrigger) {
				Prefs.UpdateString(PrefName.ApptConfirmByodEnabled,Add(PrefC.GetString(PrefName.ApptConfirmByodEnabled),defNum));
			}
		}

		///<summary>The list with the status, once.</summary>
		public static string Add(string defNums,long defNum) {
			Meth.NoCheckMiddleTierRole();
			return string.Join(",",Split(defNums).Union(new[] { POut.Long(defNum) }));
		}

		public static string Remove(string defNums,long defNum) {
			Meth.NoCheckMiddleTierRole();
			return string.Join(",",Split(defNums).Where(x => x!=POut.Long(defNum)));
		}

		///<summary>The statuses of a stored list. A 0, which older saves put in for "none", is left out.</summary>
		private static IEnumerable<string> Split(string defNums) {
			return (defNums??"").Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x!="" && x!="0");
		}
	}
}

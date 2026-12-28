// A blockout can be in several operatories, and the Appointments module may show only some of them. What deletes a blockout names the others and asks first (owner, 2026-12-27;
// docs/specs/api-appointments.md, 4.12): Delete, Cut, and a blockout that is dragged in its place. A paste, of one or of a day or a week, is refused for one that lies in the way there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class BlockoutsOutsideView {
		///<summary>The operatories of these blockouts that are not among those shown, by name, in the order of the schedule.</summary>
		public static List<string> GetOpNames(IEnumerable<Schedule> schedules,List<long> listOpNumsShown) {
			return schedules.SelectMany(x => x.Ops).Distinct().Where(x => !listOpNumsShown.Contains(x)).Select(x => Operatories.GetOperatory(x)).Where(x => x!=null)
				.OrderBy(x => x!.ItemOrder).Select(x => x!.OpName??"").ToList();
		}

		///<summary>What to ask before a blockout is deleted or cut that is also in these operatories (GetOpNames); null when there are none.</summary>
		public static string? GetDeleteQuestion(List<string> listOpNames,bool isCut,Func<string,string> funcTranslate) {
			if(listOpNames.Count==0) {
				return null;
			}
			return funcTranslate("This blockout is also in operatories that this view does not show:")+" "+string.Join(", ",listOpNames)+".\r\n"
				+funcTranslate(isCut ? "Cut takes it out of those too, and Paste puts it in one operatory only. Continue?" : "Delete takes it out of those too. Continue?");
		}

		///<summary>The question before the blockouts in the way are deleted, after the operatories outside the view that lose one too.</summary>
		public static string GetReplaceQuestion(string question,List<string> listOpNames,Func<string,string> funcTranslate) {
			return (listOpNames.Count==0 ? ""
				: funcTranslate("A blockout in the way is also in operatories that this view does not show:")+" "+string.Join(", ",listOpNames)+". "+funcTranslate("It is deleted there too.")+"\r\n\r\n")
				+funcTranslate(question);
		}

		///<summary>Why one blockout is not pasted in the place of others that are also in these operatories (GetOpNames); null when there are none.</summary>
		public static string? GetPasteOneRefusal(List<string> listOpNames,Func<string,string> funcTranslate) {
			if(listOpNames.Count==0) {
				return null;
			}
			return funcTranslate("A blockout in the way is also in operatories that this view does not show:")+" "+string.Join(", ",listOpNames)+". "+funcTranslate("Nothing was pasted.");
		}

		///<summary>Why a copied day or week is not pasted. listOpNames: the operatories of the overlap when the view shows none of them; empty when the user sees it on the schedule.</summary>
		public static string GetPasteRefusal(Schedule schedule,List<string> listOpNames,bool isReplacing) {
			string text=Lans.g("Schedule","A blockout overlaps with an existing blockout. Could not paste the blockout on")
				+" "+schedule.SchedDate.ToShortDateString()+" "+schedule.StartTime.ToShortTimeString()+". "+Lans.g("Schedule","Nothing was pasted.");
			if(listOpNames.Count>0) {
				text+=" "+Lans.g("Schedule","It is in an operatory that this view does not show:")+" "+string.Join(", ",listOpNames)
					+(isReplacing ? ". "+Lans.g("Schedule","Replace only deletes blockouts in the operatories of this view.") : "");
			}
			return text;
		}
	}
}

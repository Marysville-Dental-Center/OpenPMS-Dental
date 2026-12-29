// The Treatment Plan module's plan list (docs/specs/declined-treatment-plans.md; owner, 2026-12-11: each kind of data in its own column, not
// added under the heading). Open Dental's four columns (Date, Status, Heading, Signed), then the columns this patient's plans need: Declined and
// Chose when a plan was declined (TP-DECLINE), Resp Party when a plan names a responsible party (Open Dental showed it under the heading). A
// patient with neither sees Open Dental's list unchanged. The columns and cells are made here, out of the module, so they are testable without a
// window or a database; the module and its gallery fill the grid from them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;

namespace OpenPmsDentalBusiness {
	public static class TreatPlanListGrid {
		///<summary>Open Dental's columns: with no other column the list shows as before.</summary>
		public const int COUNT_OPEN_DENTAL_COLUMNS=4;

		///<summary>The columns of the plan list for these plans: Open Dental's four, then Declined and Chose when one is declined, then Resp Party
		///when one names a responsible party.</summary>
		public static List<GridColumn> GetColumns(IEnumerable<TreatPlan> listTreatPlans,IReadOnlyDictionary<long,TreatPlanDecline> dictDeclines) {
			List<GridColumn> listGridColumns=new List<GridColumn> {
				new GridColumn(Lans.g("TableTPList","Date"),70),
				new GridColumn(Lans.g("TableTPList","Status"),50),
				new GridColumn(Lans.g("TableTPList","Heading"),165),
				new GridColumn(Lans.g("TableTPList","Signed"),50,HorizontalAlignment.Center),
			};
			if(HasDeclines(listTreatPlans,dictDeclines)) {
				listGridColumns.Add(new GridColumn(Lans.g("TableTPList","Declined"),80));
				listGridColumns.Add(new GridColumn(Lans.g("TableTPList","Chose"),150));
			}
			if(listTreatPlans.Any(x => x.ResponsParty!=0)) {
				listGridColumns.Add(new GridColumn(Lans.g("TableTPList","Resp Party"),120));
			}
			return listGridColumns;
		}

		///<summary>The cells of one plan's row, for the columns GetColumns made for the same plans. funcGetResponsPartyName gives a patient's
		///name (last, first) from the PatNum, asked only for a plan with a responsible party.</summary>
		public static List<string> GetCells(TreatPlan treatPlan,IEnumerable<TreatPlan> listTreatPlans,IReadOnlyDictionary<long,TreatPlanDecline> dictDeclines,
			Func<long,string> funcGetResponsPartyName)
		{
			List<string> listCells=new List<string> {
				treatPlan.TPStatus==TreatPlanStatus.Saved ? treatPlan.DateTP.ToShortDateString() : "",
				treatPlan.TPStatus.ToString(),
				treatPlan.Heading,
				TreatPlanSigning.IsSignedByPatient(treatPlan) ? "X" : "",
			};
			if(HasDeclines(listTreatPlans,dictDeclines)) {
				if(dictDeclines.TryGetValue(treatPlan.TreatPlanNum,out TreatPlanDecline? treatPlanDecline)) {
					listCells.Add(treatPlanDecline.DateTDeclined.ToShortDateString());
					listCells.Add(TreatPlanDeclines.GetChosenHeading(treatPlanDecline,listTreatPlans));
				}
				else {
					listCells.Add("");
					listCells.Add("");
				}
			}
			if(listTreatPlans.Any(x => x.ResponsParty!=0)) {
				listCells.Add(treatPlan.ResponsParty==0 ? "" : funcGetResponsPartyName(treatPlan.ResponsParty));
			}
			return listCells;
		}

		///<summary>True when the list has more than Open Dental's columns: they do not fit beside its own, so the list scrolls sideways.</summary>
		public static bool NeedsHorizontalScroll(IReadOnlyCollection<GridColumn> listGridColumns) {
			return listGridColumns.Count>COUNT_OPEN_DENTAL_COLUMNS;
		}

		private static bool HasDeclines(IEnumerable<TreatPlan> listTreatPlans,IReadOnlyDictionary<long,TreatPlanDecline> dictDeclines) {
			return listTreatPlans.Any(x => dictDeclines.ContainsKey(x.TreatPlanNum));
		}
	}
}

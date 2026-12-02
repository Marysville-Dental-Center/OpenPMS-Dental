// UI-ORG-1 (docs/specs/ui-organization.md #23, U3 and U7; owner, 2026-12-02): the program's own reports listed in Reports > Standard beside Open Dental's.
// Open Dental's reports are rows of its displayreport table, which the program never adds to (CLAUDE.md, "Fork schema changes compose with Open
// Dental's"), so a fork report is an entry of the window's list made in code: it takes its alphabetical place among the list's reports and opens its
// own window. Today one: inventory tracking's Supply Usage, in Lists (Supply Inventory's Inventory > Usage Report stays as its shortcut).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	public static class ForkStandardReports {
		///<summary>Inventory tracking's usage report (docs/specs/inventory-tracking.md), as Reports > Standard lists it.</summary>
		public const string SupplyUsage="Supply Usage";

		///<summary>Where an entry goes in a list of report descriptions shown in their order: before the first one that sorts after it (ignoring case), or
		///at the end. Open Dental's own entries keep their order.</summary>
		public static int GetIndex(IList<string> listDescriptions,string description) {
			for(int i=0;i<listDescriptions.Count;i++) {
				if(string.Compare(listDescriptions[i],description,StringComparison.OrdinalIgnoreCase)>0) {
					return i;
				}
			}
			return listDescriptions.Count;
		}
	}
}

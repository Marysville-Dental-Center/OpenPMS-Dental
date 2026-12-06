// UI-ORG-1 (docs/specs/ui-organization.md #23, U3 and U7; owner, 2026-12-02): the program's own reports listed in Reports > Standard beside Open Dental's.
// Open Dental's reports are rows of its displayreport table, which the program never adds to (CLAUDE.md, "Fork schema changes compose with Open
// Dental's"), so a fork report is an entry of the window's list made in code: it takes its alphabetical place among the list's reports and opens its
// own window. Today one: inventory tracking's Supply Usage, in Lists (Supply Inventory's Inventory > Usage Report stays as its shortcut).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class ForkStandardReports {
		///<summary>Inventory tracking's usage report (docs/specs/inventory-tracking.md), as Reports > Standard lists it.</summary>
		public const string SupplyUsage="Supply Usage";
		///<summary>UNIQUE-EMAIL (docs/specs/unique-patient-email.md, section 3): every patient whose e-mail address another patient also has.</summary>
		public const string PatientsSharingEmail="Patients Sharing an E-mail Address";
		///<summary>The program's entries of Reports > Standard's Lists, in the order of their codes for MergeOrder.</summary>
		public static IReadOnlyList<string> ListListsEntries { get; }=new[] { SupplyUsage,PatientsSharingEmail };

		///<summary>The Lists in display order: an Open Dental entry by its index (0 and up), a program entry k of listEntries as ~k (negative). Each
		///program entry goes before the first Open Dental entry that sorts after it (GetIndex); program entries in the same place keep the order of
		///listEntries sorted by name. Open Dental's own entries keep their order.</summary>
		public static List<int> MergeOrder(IList<string> listDescriptions,IList<string> listEntries) {
			List<int> listEntryIndexes=Enumerable.Range(0,listEntries.Count)
				.OrderBy(x => listEntries[x],StringComparer.OrdinalIgnoreCase).ToList();
			List<int> listOrder=new List<int>();
			for(int i=0;i<=listDescriptions.Count;i++) {
				foreach(int k in listEntryIndexes.Where(x => GetIndex(listDescriptions,listEntries[x])==i)) {
					listOrder.Add(~k);
				}
				if(i<listDescriptions.Count) {
					listOrder.Add(i);
				}
			}
			return listOrder;
		}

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

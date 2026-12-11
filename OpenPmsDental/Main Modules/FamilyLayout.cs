// FB-3c (docs/specs/fb3-revisions.md, section 4): the Family module's widths, kept apart from the module so they are tested without a window or a
// database: Insurance Plans as wide as its plans (the label column and 170 px for each plan), and the Recall column that takes the rest of the
// Recall grid's width (Notes, or the last column when the office shows no Notes).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDental {
	public static class FamilyLayout {
		///<summary>The width of the label column and one plan's: an empty Insurance Plans grid is as wide as one with one plan.</summary>
		public const int WIDTH_INSURANCE_MINIMUM_96=150+170;
		///<summary>The grid's two borders.</summary>
		public const int WIDTH_BORDERS_96=2;

		///<summary>Insurance Plans' width at 96 dpi: its columns, at least WIDTH_INSURANCE_MINIMUM_96, and its vertical scroll bar.</summary>
		public static int GetInsuranceWidth96(IEnumerable<int> listColumnWidths96,int widthScrollBar96) {
			return Math.Max(WIDTH_INSURANCE_MINIMUM_96,listColumnWidths96.Sum())+widthScrollBar96+WIDTH_BORDERS_96;
		}

		///<summary>The index of the Recall column that takes the rest of the grid's width: the one named Notes (its internal name), else the last;
		///-1 when there are no columns.</summary>
		public static int GetRecallRestColumn(IList<string> listInternalNames) {
			for(int i=0;i<listInternalNames.Count;i++) {
				if(string.Equals(listInternalNames[i],"Notes",StringComparison.Ordinal)) {
					return i;
				}
			}
			return listInternalNames.Count-1;
		}
	}
}

// BUGS-INSURANCE (docs/port-notes/BUGS-INSURANCE.md): how a merge of insurance plans ended (InsPlans.Merge).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>How a merge of insurance plans ended (InsPlans.Merge).</summary>
	public class InsPlanMergeResult {
		///<summary>The plans merged into the kept one, in order.</summary>
		public List<long> ListPlanNumsMerged=new List<long>();
		///<summary>Why merged plans could not be deleted afterwards.</summary>
		public List<string> ListErrors=new List<string>();
		///<summary>The failure that stopped the merge before the last plan, or null.</summary>
		public Exception? ExceptionStopped;
	}
}

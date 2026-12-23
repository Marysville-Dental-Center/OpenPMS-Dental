// Provider setup's Reassign: which patients get another primary provider, and whom. Kept out of the window so it is testable without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class ProviderReassign {
		///<summary>Each patient's provider to change to: the one they saw most. listSeen: how many procedures each provider did for each patient, in any
		///order (Procedures.GetTablePatProvUsed); dictPriProvs: the primary provider each has now. Of providers seen equally often, the one the patient
		///has already stays, else the lowest ProvNum, so that the same patients always give the same answer. A patient who has the one they saw most is
		///left out, whoever they saw besides; so is one not in dictPriProvs.</summary>
		public static List<(long patNum,long provNum)> GetChanges(IEnumerable<(long patNum,long provNum,long count)> listSeen,Dictionary<long,long> dictPriProvs) {
			List<(long patNum,long provNum)> listChanges=new List<(long patNum,long provNum)>();
			foreach(IGrouping<long,(long patNum,long provNum,long count)> grouping in listSeen.GroupBy(x => x.patNum)) {
				if(!dictPriProvs.TryGetValue(grouping.Key,out long provNumNow)) {
					continue;
				}
				long countMost=grouping.Max(x => x.count);
				List<long> listProvNumsMost=grouping.Where(x => x.count==countMost).Select(x => x.provNum).ToList();
				if(!listProvNumsMost.Contains(provNumNow)) {
					listChanges.Add((grouping.Key,listProvNumsMost.Min()));
				}
			}
			return listChanges;
		}
	}
}

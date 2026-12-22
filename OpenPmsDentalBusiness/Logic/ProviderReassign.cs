// Provider setup's Reassign: which patients get another primary provider, and whom. Kept out of the window so it is testable without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	public static class ProviderReassign {
		///<summary>Each patient's provider to change to: the one they saw most. listSeen: the patients' providers, each patient's most seen first
		///(Procedures.GetTablePatProvUsed); dictPriProvs: the primary provider each has now. A patient who already has the one they saw most is left
		///out, whoever they saw besides; so is one not in dictPriProvs.</summary>
		public static List<(long patNum,long provNum)> GetChanges(IEnumerable<(long patNum,long provNum)> listSeen,Dictionary<long,long> dictPriProvs) {
			List<(long patNum,long provNum)> listChanges=new List<(long patNum,long provNum)>();
			HashSet<long> hashSetPatNumsDone=new HashSet<long>();
			foreach((long patNum,long provNum) in listSeen) {
				if(!hashSetPatNumsDone.Add(patNum)) {
					continue;//The first one is the provider seen most.
				}
				if(dictPriProvs.TryGetValue(patNum,out long provNumNow) && provNumNow!=provNum) {
					listChanges.Add((patNum,provNum));
				}
			}
			return listChanges;
		}
	}
}

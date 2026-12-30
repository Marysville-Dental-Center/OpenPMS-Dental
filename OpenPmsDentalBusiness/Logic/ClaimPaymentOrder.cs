// The order of the claims on an insurance payment, as the EOB has them (the Up and Down buttons of the Insurance Payment window).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class ClaimPaymentOrder {
		///<summary>The list with the selected ones one place up, or down. Several that stand together go together, and keep their order. Those that cannot move stay: the caller asks for none at the edge.</summary>
		public static List<T> Move<T>(IReadOnlyList<T> list,IEnumerable<int> listSelectedIndices,bool isUp) {
			List<T> listMoved=list.ToList();
			List<int> listIndices=listSelectedIndices.Distinct().OrderBy(x => isUp ? x : -x).ToList();
			foreach(int index in listIndices) {
				int indexNew=isUp ? index-1 : index+1;
				if(indexNew<0 || indexNew>=listMoved.Count) {
					continue;
				}
				(listMoved[index],listMoved[indexNew])=(listMoved[indexNew],listMoved[index]);
			}
			return listMoved;
		}
	}
}

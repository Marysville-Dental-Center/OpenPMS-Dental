// Lists that keep their rows' places (ItemOrder; docs/specs/api-setup-lists-2.md, section 9): places may have holes, or be the same twice, after a delete or a merge.
// Showing a list never writes them: a move, by someone who may, numbers the whole list.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class ListOrder {
		///<summary>The place of a new row, after every other, whatever holes there are.</summary>
		public static int GetNext(IEnumerable<int> enumerablePlaces) {
			long placeLast=enumerablePlaces.Select(x => (long)x).DefaultIfEmpty(-1).Max();
			return (int)Math.Min(int.MaxValue,placeLast+1);
		}

		///<summary>The rows in their new order, the one at index one place up or down.</summary>
		public static List<T> GetMoved<T>(IReadOnlyList<T> listRows,int index,bool isUp) {
			List<T> listMoved=new List<T>(listRows);
			listMoved.Reverse(isUp ? index-1 : index,2);
			return listMoved;
		}

		///<summary>Calls actionSave with the row and its place for each that is not in its place.</summary>
		public static void Number<T>(IReadOnlyList<T> listRows,Func<T,int> funcGetPlace,Action<T,int> actionSave) {
			for(int i=0;i<listRows.Count;i++) {
				if(funcGetPlace(listRows[i])!=i) {
					actionSave(listRows[i],i);
				}
			}
		}
	}
}

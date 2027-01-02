// Which before and after the Imaging module shows at its top by itself, and which wait to be looked at (docs/specs/share-images.md, section 4).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDental.ImageShares {
	public static class ReadyPicker {
		private static bool IsShared(Comparison comparison,IReadOnlyList<SharedImage> listShares) {
			return listShares.Any(x => x.ComparisonNum==comparison.ComparisonNum && !x.IsEnded);
		}

		///<summary>The views of the newest one that is ready and not shared; none when there is none. Those that a person made are found in the list: who made them knows of them.</summary>
		public static List<Comparison> GetReady(IReadOnlyList<Comparison> listComparisons,IReadOnlyList<SharedImage> listShares) {
			List<Comparison> listReady=listComparisons.Where(x => x.State==ComparisonState.Ready && !x.IsToLookAt && !IsShared(x,listShares)).ToList();
			Comparison? newest=listReady.OrderByDescending(x => x.After.DateCreated??DateTime.MinValue).ThenByDescending(x => x.ComparisonNum).FirstOrDefault();
			if(newest==null) {
				return new List<Comparison>();
			}
			return newest.SetNum==0 ? new List<Comparison> { newest } : listReady.Where(x => x.SetNum==newest.SetNum).ToList();
		}

		///<summary>Those that the server isn't sure of, the newest first.</summary>
		public static List<Comparison> GetToLookAt(IReadOnlyList<Comparison> listComparisons,IReadOnlyList<SharedImage> listShares) {
			return listComparisons.Where(x => x.IsToLookAt && !IsShared(x,listShares))
				.OrderByDescending(x => x.After.DateCreated??DateTime.MinValue).ThenByDescending(x => x.ComparisonNum).ToList();
		}
	}
}

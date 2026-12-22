// Provider setup's Reassign (docs/specs/api-patients.md, section 9, bug 31): the provider seen most, once for each patient. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class ProviderReassignTests {
		[TestMethod]
		public void GetChanges_TheProviderSeenMost_NeverTheSecondOne() {
			//Patient 1 has provider 10, seen most, and also saw 20: stays. Patient 2 has 10, saw 20 most. Patient 3 saw only 10. Patient 4 is not asked for.
			List<(long,long)> listSeen=new List<(long,long)> { (1,10),(1,20),(2,20),(2,10),(3,10),(4,20) };
			Dictionary<long,long> dictPriProvs=new Dictionary<long,long> { [1]=10,[2]=10,[3]=10 };
			List<(long patNum,long provNum)> listChanges=ProviderReassign.GetChanges(listSeen,dictPriProvs);
			Assert.AreEqual((2L,20L),listChanges.Single(),"Patient 1 already has the provider they saw most.");
		}
	}
}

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
			List<(long,long,long)> listSeen=new List<(long,long,long)> { (1,10,5),(1,20,4),(2,20,3),(2,10,1),(3,10,2),(4,20,1) };
			Dictionary<long,long> dictPriProvs=new Dictionary<long,long> { [1]=10,[2]=10,[3]=10 };
			List<(long patNum,long provNum)> listChanges=ProviderReassign.GetChanges(listSeen,dictPriProvs);
			Assert.AreEqual((2L,20L),listChanges.Single(),"Patient 1 already has the provider they saw most.");
		}

		[TestMethod]
		public void GetChanges_SeenEquallyOften_ThePresentProviderStays_ElseTheLowest_InAnyOrder() {
			//Patient 1 has 30, one of the two seen most: stays. Patient 2 has 40, seen less: gets the lowest of the two seen most.
			List<(long,long,long)> listSeen=new List<(long,long,long)> { (1,10,3),(1,30,3),(2,20,3),(2,40,1),(2,10,3) };
			Dictionary<long,long> dictPriProvs=new Dictionary<long,long> { [1]=30,[2]=40 };
			Assert.AreEqual((2L,10L),ProviderReassign.GetChanges(listSeen,dictPriProvs).Single());
			listSeen.Reverse();//the database gives equal counts in no fixed order
			Assert.AreEqual((2L,10L),ProviderReassign.GetChanges(listSeen,dictPriProvs).Single());
		}
	}
}

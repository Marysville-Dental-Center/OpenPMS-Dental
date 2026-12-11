// FB-3c (docs/specs/fb3-revisions.md, section 4): the Family module's widths without a window or a database: Insurance Plans as wide as its
// plans, and the Recall column that takes the rest of the width.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace FB2Tests {
	[TestClass]
	public class FamilyLayoutTests {
		[TestMethod]
		public void Insurance_TheLabelColumnAnd170PerPlan_AndItsScrollBar() {
			Assert.AreEqual(150+170+17+2,FamilyLayout.GetInsuranceWidth96(new[] { 150,170 },17),"one plan");
			Assert.AreEqual(150+170+170+17+2,FamilyLayout.GetInsuranceWidth96(new[] { 150,170,170 },17),"two plans");
			Assert.AreEqual(170+170+17+2,FamilyLayout.GetInsuranceWidth96(new[] { 170,170 },17),"a discount plan");
			Assert.AreEqual(150+170+17+2,FamilyLayout.GetInsuranceWidth96(new int[0],17),"no plan: as wide as one");
		}

		[TestMethod]
		public void Recall_NotesTakesTheRest_ElseTheLastColumn() {
			Assert.AreEqual(3,FamilyLayout.GetRecallRestColumn(new[] { "Type","Due Date","Sched Date","Notes" }));
			Assert.AreEqual(1,FamilyLayout.GetRecallRestColumn(new[] { "Type","Notes","Due Date" }));
			Assert.AreEqual(2,FamilyLayout.GetRecallRestColumn(new[] { "Type","Due Date","Sched Date" }));
			Assert.AreEqual(-1,FamilyLayout.GetRecallRestColumn(new string[0]));
		}
	}
}

// FB-3e (docs/specs/fb3-revisions.md, section 6): visits on procedure buttons. The rules (ProcButtonVisits) without a database: a typed visit,
// the patient's last visit, each code's visit matched to the codes a click adds, the priority positions after the last visit, the priorities to
// add. On the scratch database (Fb2Db): a button's visits written with its items and read back in its order, deleted with its items, and the
// missing priorities added at the end of the list. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace FB2Tests {
	[TestClass]
	public class ProcButtonVisitsRulesTests {
		[TestMethod]
		public void Visit_BlankIsNone_1To99_ElseRefused() {
			Assert.AreEqual(0,ProcButtonVisits.ParseVisit(""));
			Assert.AreEqual(0,ProcButtonVisits.ParseVisit("  "));
			Assert.AreEqual(1,ProcButtonVisits.ParseVisit("1"));
			Assert.AreEqual(99,ProcButtonVisits.ParseVisit(" 99 "));
			Assert.IsNull(ProcButtonVisits.ParseVisit("0"));
			Assert.IsNull(ProcButtonVisits.ParseVisit("100"));
			Assert.IsNull(ProcButtonVisits.ParseVisit("-1"));
			Assert.IsNull(ProcButtonVisits.ParseVisit("2a"));
		}

		[TestMethod]
		public void LastVisit_TheHighestPriorityPositionAmongThePlannedProcedures() {
			List<long> listPriorities=new List<long> { 101,102,103,104,105 };
			Assert.AreEqual(0,ProcButtonVisits.GetLastVisit(new long[0],listPriorities),"nothing planned");
			Assert.AreEqual(0,ProcButtonVisits.GetLastVisit(new long[] { 0,0 },listPriorities),"planned without a priority");
			Assert.AreEqual(4,ProcButtonVisits.GetLastVisit(new long[] { 101,104,102,0 },listPriorities),"an implant at visits 1 to 4");
			Assert.AreEqual(2,ProcButtonVisits.GetLastVisit(new long[] { 999,102 },listPriorities),"a hidden or deleted priority does not count");
		}

		[TestMethod]
		public void Visits_MatchedToTheCodesInOrder_ACodeTwiceTakesItsVisitsInTurn() {
			List<ProcButtonCodeVisit> listCodeVisits=new List<ProcButtonCodeVisit> {
				new ProcButtonCodeVisit { CodeNum=10,Visit=1 },new ProcButtonCodeVisit { CodeNum=11,Visit=0 },
				new ProcButtonCodeVisit { CodeNum=10,Visit=3 },new ProcButtonCodeVisit { CodeNum=12,Visit=2 } };
			CollectionAssert.AreEqual(new[] { 1,0,3,2 },ProcButtonVisits.MatchVisits(new long[] { 10,11,10,12 },listCodeVisits));
			CollectionAssert.AreEqual(new[] { 0 },ProcButtonVisits.MatchVisits(new long[] { 13 },listCodeVisits),"a code not on the button");
		}

		[TestMethod]
		public void Positions_AfterTheLastVisit_TheCrownAfterTheImplant() {
			//The owner's example: an implant at visits 1 to 4, then a crown button with visits 1 and 2 gets 5 and 6.
			CollectionAssert.AreEqual(new[] { 5,6 },ProcButtonVisits.GetPositions(4,new[] { 1,2 }));
			CollectionAssert.AreEqual(new[] { 1,0,2 },ProcButtonVisits.GetPositions(0,new[] { 1,0,2 }),"no visit: the Priority box");
		}

		[TestMethod]
		public void PrioritiesToAdd_NamedByTheirNumber_OnlyThoseMissing() {
			CollectionAssert.AreEqual(new[] { "6","7" },ProcButtonVisits.GetPrioritiesToAdd(5,7));
			Assert.AreEqual(0,ProcButtonVisits.GetPrioritiesToAdd(5,5).Count);
			Assert.AreEqual(0,ProcButtonVisits.GetPrioritiesToAdd(5,2).Count);
		}
	}

	[TestClass]
	public class ProcButtonVisitsDbTests {
		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
		}

		[TestMethod]
		public void Visits_WrittenWithTheItems_ReadInOrder_DeletedWithThem() {
			long codeNumA=ProcedureCodes.GetCodeNum("D0120");
			long codeNumB=ProcedureCodes.GetCodeNum("D1110");
			Assert.IsTrue(codeNumA>0 && codeNumB>0,"the seed has the codes");
			ProcButton procButton=new ProcButton { Description="FB3e visits",Category=Defs.GetDefsForCategory(DefCat.ProcButtonCats,true).First().DefNum };
			ProcButtons.Insert(procButton);
			List<ProcButtonItemVisit> listVisits=new List<ProcButtonItemVisit>();
			long[] arrayCodeNums={ codeNumB,codeNumA,codeNumB };
			int[] arrayVisits={ 2,0,1 };
			for(int i=0;i<arrayCodeNums.Length;i++) {
				ProcButtonItem procButtonItem=new ProcButtonItem { ProcButtonNum=procButton.ProcButtonNum,CodeNum=arrayCodeNums[i],ItemOrder=i+1 };
				ProcButtonItems.Insert(procButtonItem);
				listVisits.Add(new ProcButtonItemVisit { ProcButtonItemNum=procButtonItem.ProcButtonItemNum,Visit=arrayVisits[i] });
			}
			ProcButtonItemVisits.InsertMany(listVisits);
			List<ProcButtonCodeVisit> listCodeVisits=ProcButtonItemVisits.GetCodeVisitsForButton(procButton.ProcButtonNum);
			CollectionAssert.AreEqual(arrayCodeNums,listCodeVisits.Select(x => x.CodeNum).ToArray());
			CollectionAssert.AreEqual(arrayVisits,listCodeVisits.Select(x => x.Visit).ToArray());
			Assert.AreEqual("2",Fb2Db.Scalar("SELECT COUNT(*) FROM procbuttonitemvisit WHERE ProcButtonItemNum IN ("
				+string.Join(",",listVisits.Select(x => x.ProcButtonItemNum))+")"),"no row for a code without a visit");
			ProcButtonItems.DeleteAllForButton(procButton.ProcButtonNum);
			Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM procbuttonitemvisit WHERE ProcButtonItemNum IN ("
				+string.Join(",",listVisits.Select(x => x.ProcButtonItemNum))+")"),"deleted with the items");
			ProcButtons.Delete(procButton);
		}

		[TestMethod]
		public void Priorities_TheMissingOnesAddedAtTheEnd_NamedByTheirNumber() {
			int countBefore=Defs.GetDefsForCategory(DefCat.TxPriorities,true).Count;
			List<Def> listDefs=ProcButtonItemVisits.AddPrioritiesUpTo(countBefore+2);
			Assert.AreEqual(countBefore+2,listDefs.Count);
			Assert.AreEqual((countBefore+1).ToString(),listDefs[countBefore].ItemName);
			Assert.AreEqual((countBefore+2).ToString(),listDefs[countBefore+1].ItemName);
			Assert.AreEqual(countBefore+2,ProcButtonItemVisits.AddPrioritiesUpTo(countBefore+1).Count,"none added when the list is long enough");
		}
	}
}

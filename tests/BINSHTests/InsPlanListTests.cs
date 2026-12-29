// The In Net column of Lists, Insurance Plans (Open Dental 25.3): which plan types count as in network, and the PlanType and InNet columns of
// InsPlans.GetBigList against a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BINSHTests {
	[TestClass]
	public class InsPlanListTests {
		[TestMethod]
		public void IsInNetworkPlanType_PpoFlatCopayAndCapitation() {
			Assert.IsTrue(InsPlans.IsInNetworkPlanType("p"),"PPO percentage, and PPO fixed benefit (also p).");
			Assert.IsTrue(InsPlans.IsInNetworkPlanType("f"),"Medicaid or flat copay.");
			Assert.IsTrue(InsPlans.IsInNetworkPlanType("c"),"Capitation.");
			Assert.IsFalse(InsPlans.IsInNetworkPlanType(""),"Category percentage.");
			Assert.IsFalse(InsPlans.IsInNetworkPlanType(null));
			Assert.IsTrue(InsPlans.IsInNetworkPlanType("P"));
		}

		[TestMethod]
		public void GetBigList_HasPlanTypeAndInNet() {
			BinshDb.Begin();
			string carrierName="BINSH InNet "+Guid.NewGuid().ToString("N").Substring(0,8);
			Carrier carrier=CarrierT.CreateCarrier(carrierName);
			long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"binshinnet");
			InsPlan insPlanCat=InsPlanT.CreateInsPlan(carrier.CarrierNum,feeSched:0,groupNum:"CAT");
			InsPlan insPlanPpo=InsPlanT.CreateInsPlanPPO(carrier.CarrierNum,feeSchedNum);
			InsPlan insPlanFlat=InsPlanT.CreateInsPlanMediFlatCopay(carrier.CarrierNum,feeSchedNum);
			InsPlan insPlanCap=InsPlanT.CreateInsPlanCapitation(carrier.CarrierNum,feeSchedNum);
			DataTable table=InsPlans.GetBigList(false,"",carrierName,"","","","",true,true);
			Assert.IsTrue(table.Columns.Contains("PlanType"));
			Assert.IsTrue(table.Columns.Contains("InNet"));
			Assert.AreEqual(4,table.Rows.Count);
			string GetInNet(InsPlan insPlan) {
				return table.Select().Single(x => x["PlanNum"].ToString()==insPlan.PlanNum.ToString())["InNet"].ToString();
			}
			Assert.AreEqual("",GetInNet(insPlanCat));
			Assert.AreEqual("X",GetInNet(insPlanPpo));
			Assert.AreEqual("X",GetInNet(insPlanFlat));
			Assert.AreEqual("X",GetInNet(insPlanCap));
			Assert.AreEqual("p",table.Select().Single(x => x["PlanNum"].ToString()==insPlanPpo.PlanNum.ToString())["PlanType"].ToString());
		}

		///<summary>The first ones of the order that is asked for. Open Dental 24.3.63 took any 200 plans and sorted those, so with more plans the list began anywhere.</summary>
		[TestMethod]
		public void GetBigList_WithMoreThanTheLimit_HasTheFirstOnes() {
			BinshDb.Begin();
			string carrierName="BINSH Many "+Guid.NewGuid().ToString("N").Substring(0,8);
			Carrier carrier=CarrierT.CreateCarrier(carrierName);
			for(int i=InsPlans.BigListFirst+2;i>0;i--) {//the first of the order is stored last
				InsPlanT.CreateInsPlan(carrier.CarrierNum,feeSched:0,groupNum:i.ToString("000"));
			}
			foreach(bool isByEmployer in new[] { false,true }) {
				DataTable table=InsPlans.GetBigList(isByEmployer,"",carrierName,"","","","",false,false);
				Assert.AreEqual(InsPlans.BigListFirst,table.Rows.Count);
				CollectionAssert.AreEqual(Enumerable.Range(1,InsPlans.BigListFirst).Select(x => x.ToString("000")).ToList(),table.Select().Select(x => x["GroupNum"].ToString()).ToList());
				Assert.AreEqual(InsPlans.BigListFirst+2,InsPlans.GetBigList(isByEmployer,"",carrierName,"","","","",false,true).Rows.Count);
			}
		}

		///<summary>Open Dental 24.3.63 lost the carrier's name and electronic ID in the query: the two search boxes of Lists, Carriers changed nothing.</summary>
		[TestMethod]
		public void CarriersGetBigList_FindsByNameAndElectID() {
			BinshDb.Begin();
			string mark=Guid.NewGuid().ToString("N").Substring(0,8);
			Carrier carrierA=CarrierT.CreateCarrier("Example "+mark+" O'Brien",electID:"A"+mark);
			Carrier carrierB=CarrierT.CreateCarrier("Example "+mark+" Other",electID:"B"+mark);
			string Find(string carrierName,string electID) {
				DataTable table=Carriers.GetBigList(false,false,carrierName,"",electID);
				return string.Join(",",table.Select().Select(x => x["CarrierNum"].ToString()));
			}
			Assert.AreEqual(carrierA.CarrierNum+","+carrierB.CarrierNum,Find(mark,""));
			Assert.AreEqual(carrierA.CarrierNum.ToString(),Find(mark+" o'br",""));
			Assert.AreEqual(carrierB.CarrierNum.ToString(),Find("","b"+mark));
			Assert.AreEqual("",Find(mark+" O'Brien","B"+mark));
			CollectionAssert.IsSubsetOf(new[] { carrierA.CarrierNum.ToString(),carrierB.CarrierNum.ToString() },Find("","").Split(','));
		}
	}
}

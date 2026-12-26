// A payment plan whose procedure was deleted while an adjustment on it was left, in what the Payment window lists as owed. Scratch database, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace M2PAYWTests {
	[TestClass]
	public class PayPlanDeletedProcedureDbTests {
		[TestInitialize]
		public void TestInitialize() {
			PaywDb.Begin();
		}

		///<summary>The adjustment was taken for the procedure: a cast that failed with a dynamic plan, and with any other plan the plan's credit was taken from the adjustment.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void TheProcedureWasDeleted_AndAnAdjustmentOnItIsLeft_TheAdjustmentIsNotTakenForTheProcedure(bool isDynamic) {
			Patient patient=PaywDb.CreatePatient("PlanGone"+(isDynamic ? "D" : "P"));
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z9102",ProcStat.C,"",100,provNum:patient.PriProv);
			List<Procedure> listProcedures=new List<Procedure> { procedure };
			PayPlan payPlan=isDynamic
				? PayPlanT.CreateDynamicPaymentPlan(patient.PatNum,patient.PatNum,DateTime.Today,0,0,50,listProcedures,new List<Adjustment>(),PayPlanFrequency.Monthly,provNum:patient.PriProv)
				: PayPlanT.CreatePayPlanWithCredits(patient.PatNum,50,DateTime.Today,patient.PriProv,listProcedures);
			AdjustmentT.MakeAdjustment(patient.PatNum,30,procNum:procedure.ProcNum,provNum:patient.PriProv);
			DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+POut.Enum(ProcStat.D)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));

			List<AccountEntry> listAccountEntries=PaymentEdit.ConstructAndLinkChargeCredits(patient.PatNum).ListAccountEntries;

			AccountEntry accountEntryAdjustment=listAccountEntries.Single(x => x.GetType()==typeof(Adjustment));
			Assert.AreEqual(30m,accountEntryAdjustment.AmountEnd,"The plan takes nothing from the adjustment.");
			List<FauxAccountEntry> listFauxAccountEntries=listAccountEntries.Where(x => x.GetType()==typeof(FauxAccountEntry)).Cast<FauxAccountEntry>().ToList();
			Assert.IsTrue(listFauxAccountEntries.Any(x => x.PayPlanNum==payPlan.PayPlanNum),"The plan's charge is still owed.");
			Assert.IsTrue(listFauxAccountEntries.All(x => x.AccountEntryProc==null),"No entry stands for the deleted procedure.");
		}
	}
}

// PRIMARY-EOB (docs/specs/primary-eob-attach.md, section 1; docs/port-notes/PRIMARY-EOB.md): a secondary claim's primary claims' insurance payments
// with EOB scans, from the database (PrimaryEobs.GetPayments): a secondary with two primaries and three payments, one of them a bulk check that also
// pays another patient's claim; a payment with no scans and a primary of another procedure are left out. Synthetic patients, carriers and made-up
// procedure codes only, in this suite's scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using UnitTestsCore;

namespace BCLAIMTests {
	[TestClass]
	public class PrimaryEobPaymentsDbTests {
		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
		}

		[TestMethod]
		public void GetPayments_TwoPrimariesThreePayments_BulkCheckCounted_NoScansLeftOut() {
			ClaimScenario scenario=ClaimScenario.Create("Z9761");
			Procedure procedureSecond=ProcedureT.CreateProcedure(scenario.Patient_,"Z9762",ProcStat.C,"14",90,DateTime.Today.AddDays(-3));
			Procedure procedureOther=ProcedureT.CreateProcedure(scenario.Patient_,"Z9763",ProcStat.C,"30",60,DateTime.Today.AddDays(-3));
			InsPlan planSecondary=BClaimDb.CreatePlan("Synthetic Second Carrier "+BClaimDb.NewSuffix());
			long insSubNumSecondary=InsSubT.CreateInsSub(scenario.Patient_.PatNum,planSecondary.PlanNum).InsSubNum;
			//Two primaries, received and sent, each on one of the secondary's procedures; a third primary on another procedure.
			Claim claimPrimary1=BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,"P",EnumClaimMedType.Dental,"R",
				scenario.Procedure_.ProcDate);
			ClaimProc claimProcPrimary1=BClaimDb.CreateClaimProc(scenario.Procedure_,scenario.PlanDental,scenario.InsSubNumDental,claimPrimary1.ClaimNum,
				ClaimProcStatus.Received);
			Claim claimPrimary2=BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,"P",EnumClaimMedType.Dental,"S",
				procedureSecond.ProcDate);
			ClaimProc claimProcPrimary2=BClaimDb.CreateClaimProc(procedureSecond,scenario.PlanDental,scenario.InsSubNumDental,claimPrimary2.ClaimNum,
				ClaimProcStatus.Received);
			ClaimProc claimProcPrimary2Supplemental=BClaimDb.CreateClaimProc(procedureSecond,scenario.PlanDental,scenario.InsSubNumDental,
				claimPrimary2.ClaimNum,ClaimProcStatus.Supplemental);
			Claim claimPrimaryOther=BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,"P",EnumClaimMedType.Dental,"R",
				procedureOther.ProcDate);
			ClaimProc claimProcPrimaryOther=BClaimDb.CreateClaimProc(procedureOther,scenario.PlanDental,scenario.InsSubNumDental,claimPrimaryOther.ClaimNum,
				ClaimProcStatus.Received);
			Claim claimSecondary=BClaimDb.CreateClaim(scenario.Patient_,planSecondary,insSubNumSecondary,"S",EnumClaimMedType.Dental,"U",
				scenario.Procedure_.ProcDate);
			BClaimDb.CreateClaimProc(scenario.Procedure_,planSecondary,insSubNumSecondary,claimSecondary.ClaimNum,ClaimProcStatus.NotReceived);
			BClaimDb.CreateClaimProc(procedureSecond,planSecondary,insSubNumSecondary,claimSecondary.ClaimNum,ClaimProcStatus.NotReceived);
			//Another patient's claim on the bulk check.
			ClaimScenario scenarioOther=ClaimScenario.Create("Z9764");
			Claim claimOtherPatient=BClaimDb.CreateClaim(scenarioOther.Patient_,scenarioOther.PlanDental,scenarioOther.InsSubNumDental,"P",
				EnumClaimMedType.Dental,"R",scenarioOther.Procedure_.ProcDate);
			ClaimProc claimProcOtherPatient=BClaimDb.CreateClaimProc(scenarioOther.Procedure_,scenarioOther.PlanDental,scenarioOther.InsSubNumDental,
				claimOtherPatient.ClaimNum,ClaimProcStatus.Received);
			//The bulk check pays the first primary and the other patient; the second primary's check and its supplemental's check.
			ClaimPayment paymentBulk=ClaimPaymentT.CreateClaimPayment(new DateTime(2026,12,10),1284,"4417","","",scenario.CarrierNameDental,
				new DateTime(2026,12,10),0,0,0);
			ClaimPaymentT.AttachClaimProcsToClaimPayment(new List<ClaimProc> { claimProcPrimary1,claimProcOtherPatient },paymentBulk.ClaimPaymentNum);
			ClaimPayment paymentOne=ClaimPaymentT.CreateClaimPayment(new DateTime(2026,12,2),96,"77","","",scenario.CarrierNameDental,new DateTime(2026,12,2),0,0,0);
			ClaimPaymentT.AttachClaimProcsToClaimPayment(new List<ClaimProc> { claimProcPrimary2 },paymentOne.ClaimPaymentNum);
			ClaimPayment paymentNoScans=ClaimPaymentT.CreateClaimPayment(new DateTime(2026,12,12),10,"78","","",scenario.CarrierNameDental,
				new DateTime(2026,12,12),0,0,0);
			ClaimPaymentT.AttachClaimProcsToClaimPayment(new List<ClaimProc> { claimProcPrimary2Supplemental },paymentNoScans.ClaimPaymentNum);
			ClaimPayment paymentOther=ClaimPaymentT.CreateClaimPayment(new DateTime(2026,12,1),60,"79","","",scenario.CarrierNameDental,new DateTime(2026,12,1),0,0,0);
			ClaimPaymentT.AttachClaimProcsToClaimPayment(new List<ClaimProc> { claimProcPrimaryOther },paymentOther.ClaimPaymentNum);
			EobAttach eobBulk2=EobAttachT.CreateEobAttach(new DateTime(2026,12,11,9,5,0),paymentBulk.ClaimPaymentNum,"bulk_b_"+BClaimDb.NewSuffix()+".tif");
			EobAttach eobBulk1=EobAttachT.CreateEobAttach(new DateTime(2026,12,11,9,0,0),paymentBulk.ClaimPaymentNum,"bulk_a_"+BClaimDb.NewSuffix()+".pdf");
			EobAttach eobOne=EobAttachT.CreateEobAttach(new DateTime(2026,12,3),paymentOne.ClaimPaymentNum,"one_"+BClaimDb.NewSuffix()+".jpg");
			EobAttachT.CreateEobAttach(new DateTime(2026,12,2),paymentOther.ClaimPaymentNum,"other_"+BClaimDb.NewSuffix()+".jpg");
			List<PrimaryEobPayment> listPayments=PrimaryEobs.GetPayments(Claims.GetClaim(claimSecondary.ClaimNum));
			CollectionAssert.AreEqual(new[] { paymentOne.ClaimPaymentNum,paymentBulk.ClaimPaymentNum },listPayments.Select(x => x.ClaimPayment.ClaimPaymentNum).ToArray(),
				"by check date; the payment with no scans and the other procedure's payment left out");
			Assert.IsFalse(listPayments[0].IsBulkCheck);
			Assert.IsTrue(listPayments[1].IsBulkCheck);
			Assert.AreEqual(1,listPayments[1].CountOtherPatients);
			CollectionAssert.AreEqual(new[] { eobOne.EobAttachNum },listPayments[0].ListEobAttaches.Select(x => x.EobAttachNum).ToArray());
			CollectionAssert.AreEqual(new[] { eobBulk1.EobAttachNum,eobBulk2.EobAttachNum },listPayments[1].ListEobAttaches.Select(x => x.EobAttachNum).ToArray(),
				"in the order scanned");
			Assert.AreEqual("4417",listPayments[1].ClaimPayment.CheckNum);
			//Not a secondary: nothing.
			Assert.AreEqual(0,PrimaryEobs.GetPayments(Claims.GetClaim(claimPrimary1.ClaimNum)).Count);
		}
	}
}

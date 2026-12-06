// FB-2a.4: ClaimPayEntry keeps By Procedure's (FormClaimPayTotal's) behaviour. Each expected value is what the window's own code computed before
// the logic moved out of it. Synthetic amounts only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace FB2Tests {
	[TestClass]
	public class ClaimPayEntryTests {
		private CultureInfo _cultureOld=CultureInfo.CurrentCulture;

		[TestInitialize]
		public void SetUp() {
			_cultureOld=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			Fb2Db.Begin();//ProcFeeTotal reads the preferences
		}

		[TestCleanup]
		public void TearDown() {
			Thread.CurrentThread.CurrentCulture=_cultureOld;
		}

		private static Procedure Proc(long procNum,double fee) {
			return new Procedure { ProcNum=procNum,ProcFee=fee,UnitQty=1,BaseUnits=0 };
		}

		private static ClaimProc Cp(long claimProcNum,long procNum,ClaimProcStatus status=ClaimProcStatus.Received) {
			return new ClaimProc { ClaimProcNum=claimProcNum,ClaimNum=7,ProcNum=procNum,Status=status,FeeBilled=100,AllowedOverride=-1 };
		}

		private static ClaimPayEntryRow Row(string insPay,string writeOff,string deduct="0.00",string allowed="") {
			return new ClaimPayEntryRow { InsPay=insPay,WriteOff=writeOff,Deduct=deduct,Allowed=allowed };
		}

		[TestMethod]
		public void PatResp_IsFeeLessPaymentAndWriteOff_AndNoFeeForSupplemental() {
			List<Procedure> listProcedures=new List<Procedure> { Proc(1,120) };
			Assert.AreEqual(120-80-15,ClaimPayEntry.GetPatResp(Cp(1,1),Row("80.00","15.00"),listProcedures),0.001);
			Assert.AreEqual(0-10-0,ClaimPayEntry.GetPatResp(Cp(2,1,ClaimProcStatus.Supplemental),Row("10","0"),listProcedures),0.001);
			Assert.AreEqual(120,ClaimPayEntry.GetPatResp(Cp(1,1),Row("abc",""),listProcedures),0.001,"invalid text counts as 0, as the grid did");
		}

		[TestMethod]
		public void Totals_SumTheTypedValues() {
			List<Procedure> listProcedures=new List<Procedure> { Proc(1,120),Proc(2,80) };
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { Cp(1,1),Cp(2,2),Cp(3,2,ClaimProcStatus.Supplemental) };
			List<ClaimPayEntryRow> listRows=new List<ClaimPayEntryRow> { Row("80","20","10","95"),Row("50","5","",""),Row("5","-5") };
			ClaimPayEntryTotals totals=ClaimPayEntry.GetTotals(listClaimProcs,listRows,listProcedures,i => i);
			Assert.AreEqual(300,totals.ClaimFee,0.001);
			Assert.AreEqual(0+1+2,totals.LabFees,0.001);
			Assert.AreEqual(10,totals.DedApplied,0.001);
			Assert.AreEqual(95,totals.Allowed,0.001);
			Assert.AreEqual(135,totals.InsPayAmt,0.001);
			Assert.AreEqual(20,totals.WriteOff,0.001);
			Assert.AreEqual(200,totals.ProcFeeTotal,0.001,"the supplemental row adds no fee");
			Assert.AreEqual(200-20-135,totals.PatResp,0.001);
		}

		[TestMethod]
		public void RowsError_InvalidNumber() {
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { Cp(1,1) };
			StringAssert.Contains(ClaimPayEntry.GetRowsError(listClaimProcs,new List<ClaimPayEntryRow> { Row("1x","0") },i => 0),"0.00 form");
			StringAssert.Contains(ClaimPayEntry.GetRowsError(listClaimProcs,new List<ClaimPayEntryRow> { Row("1","0","","z") },i => 0),"0.00 form");
			Assert.AreEqual("",ClaimPayEntry.GetRowsError(listClaimProcs,new List<ClaimPayEntryRow> { Row("","","","") },i => 0),"blank cells are valid");
		}

		[TestMethod]
		public void RowsError_NegativeWriteOff_OnlyOnSupplemental_AndNotBelowZeroInTotal() {
			List<ClaimProc> listReceived=new List<ClaimProc> { Cp(1,1) };
			StringAssert.Contains(ClaimPayEntry.GetRowsError(listReceived,new List<ClaimPayEntryRow> { Row("0","-5") },i => 10),"Only supplemental");
			List<ClaimProc> listSupplemental=new List<ClaimProc> { Cp(2,1,ClaimProcStatus.Supplemental) };
			Assert.AreEqual("",ClaimPayEntry.GetRowsError(listSupplemental,new List<ClaimPayEntryRow> { Row("0","-5") },i => 10));
			string error=ClaimPayEntry.GetRowsError(listSupplemental,new List<ClaimPayEntryRow> { Row("0","-15") },i => 10);
			StringAssert.Contains(error,"negative");
			StringAssert.Contains(error," -10 ","at least the other write-off, negated, as By Procedure said");
		}

		[TestMethod]
		public void ApplyRows_WritesEachValue_BlankAllowedIsNoOverride_PayTrackingOnlyWhenShown() {
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { Cp(1,1),Cp(2,2) };
			listClaimProcs[0].ClaimPaymentTracking=44;
			listClaimProcs[1].ClaimPaymentTracking=44;
			List<ClaimPayEntryRow> listRows=new List<ClaimPayEntryRow> {
				new ClaimPayEntryRow { Deduct="5",Allowed="",InsPay="70.5",WriteOff="9",Remarks="r1" },
				new ClaimPayEntryRow { Deduct="",Allowed="88",InsPay="1",WriteOff="",Remarks="",PayTrackingDefNum=0 },
			};
			ClaimPayEntry.ApplyRows(listClaimProcs,listRows);
			Assert.AreEqual(5,listClaimProcs[0].DedApplied,0.001);
			Assert.AreEqual(-1,listClaimProcs[0].AllowedOverride,0.001);
			Assert.AreEqual(70.5,listClaimProcs[0].InsPayAmt,0.001);
			Assert.AreEqual(9,listClaimProcs[0].WriteOff,0.001);
			Assert.AreEqual("r1",listClaimProcs[0].Remarks);
			Assert.AreEqual(44,listClaimProcs[0].ClaimPaymentTracking,"column not shown: kept");
			Assert.AreEqual(88,listClaimProcs[1].AllowedOverride,0.001);
			Assert.AreEqual(0,listClaimProcs[1].ClaimPaymentTracking,"None chosen");
		}

		[TestMethod]
		public void Hypothetical_IsACopyWithTheTypedPaymentAndWriteOff() {
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { Cp(1,1) };
			List<ClaimProc> listHypothetical=ClaimPayEntry.GetHypothetical(listClaimProcs,new List<ClaimPayEntryRow> { Row("60","4") });
			Assert.AreEqual(60,listHypothetical[0].InsPayAmt,0.001);
			Assert.AreEqual(4,listHypothetical[0].WriteOff,0.001);
			Assert.AreEqual(0,listClaimProcs[0].InsPayAmt,0.001,"the claim procedure itself is unchanged");
		}

		[TestMethod]
		public void MoveDeductible_GathersEveryDeductibleOntoTheTargetRow() {
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { Cp(1,1),Cp(2,2),Cp(3,3) };
			listClaimProcs[0].DedApplied=25;
			listClaimProcs[0].InsPayEst=50;
			listClaimProcs[0].InsPayAmt=50;
			listClaimProcs[1].DedApplied=25;
			listClaimProcs[1].InsPayEst=40;
			listClaimProcs[1].InsPayAmt=40;
			listClaimProcs[2].InsPayEst=90;
			listClaimProcs[2].InsPayAmt=90;
			Assert.IsTrue(ClaimPayEntry.MoveDeductible(listClaimProcs,2));
			Assert.AreEqual(0,listClaimProcs[0].DedApplied,0.001);
			Assert.AreEqual(75,listClaimProcs[0].InsPayEst,0.001);
			Assert.AreEqual(75,listClaimProcs[0].InsPayAmt,0.001);
			Assert.AreEqual(65,listClaimProcs[1].InsPayAmt,0.001);
			Assert.AreEqual(50,listClaimProcs[2].DedApplied,0.001);
			Assert.AreEqual(40,listClaimProcs[2].InsPayEst,0.001);
			Assert.AreEqual(40,listClaimProcs[2].InsPayAmt,0.001);
		}

		[TestMethod]
		public void MoveDeductible_NoneToMove_ChangesNothing() {
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { Cp(1,1) };
			listClaimProcs[0].InsPayAmt=30;
			Assert.IsFalse(ClaimPayEntry.MoveDeductible(listClaimProcs,0));
			Assert.AreEqual(30,listClaimProcs[0].InsPayAmt,0.001);
		}

		[TestMethod]
		public void WriteOffUnpaid_IsFeeLessDeductibleAndPayment_LabsSkipped() {
			List<Procedure> listProcedures=new List<Procedure> { Proc(1,120),Proc(2,80),Proc(3,30) };
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { Cp(1,1),Cp(2,2),Cp(3,3) };
			listClaimProcs[0].DedApplied=10;
			listClaimProcs[0].InsPayAmt=70;
			listClaimProcs[1].InsPayAmt=100;//over the fee: By Procedure leaves the negative result
			listClaimProcs[2].WriteOff=3;
			ClaimPayEntry.WriteOffUnpaid(listClaimProcs,listProcedures,new List<Procedure> { listProcedures[2] });
			Assert.AreEqual(40,listClaimProcs[0].WriteOff,0.001);
			Assert.AreEqual(-20,listClaimProcs[1].WriteOff,0.001);
			Assert.AreEqual(3,listClaimProcs[2].WriteOff,0.001,"a lab row keeps its write-off");
		}

		[TestMethod]
		public void LabsTotalPayment_CapsAtTheBilledFee_AndPaysTheLabs() {
			Procedure procedureLab=Proc(2,30);
			procedureLab.ProcNumLab=1;
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { Cp(1,1),Cp(2,2) };
			listClaimProcs[0].InsPayAmt=110;//10 over the billed 100
			listClaimProcs[1].InsPayAmt=0;
			Claim claim=new Claim { ClaimNum=7,PatNum=3,ProvTreat=4,PlanNum=5,InsSubNum=6,ClinicNum=0,DateService=new DateTime(2026,1,5) };
			DateTime dateTimeNow=new DateTime(2026,2,3,10,0,0);
			ClaimProc? claimProcLabs=ClaimPayEntry.GetLabsTotalPayment(listClaimProcs,claim,new List<Procedure> { procedureLab },dateTimeNow);
			Assert.IsNotNull(claimProcLabs);
			Assert.AreEqual(100,listClaimProcs[0].InsPayAmt,0.001,"capped at the billed fee");
			Assert.AreEqual(10,claimProcLabs!.InsPayAmt,0.001);
			Assert.AreEqual(20,claimProcLabs.WriteOff,0.001);
			Assert.AreEqual(ClaimProcStatus.Received,claimProcLabs.Status);
			Assert.AreEqual(0,claimProcLabs.ProcNum);
			Assert.AreEqual(dateTimeNow.Date,claimProcLabs.DateCP);
			Assert.AreEqual(claim.DateService,claimProcLabs.ProcDate);
		}

		[TestMethod]
		public void LabsTotalPayment_NoLabs_IsNull() {
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { Cp(1,1) };
			listClaimProcs[0].InsPayAmt=50;
			Assert.IsNull(ClaimPayEntry.GetLabsTotalPayment(listClaimProcs,new Claim(),new List<Procedure>(),DateTime.Now));
		}

		[TestMethod]
		public void RowFromClaimProc_RoundTripsThroughApplyRows() {
			ClaimProc claimProc=Cp(1,1);
			claimProc.DedApplied=12.5;
			claimProc.AllowedOverride=-1;
			claimProc.InsPayAmt=33.25;
			claimProc.WriteOff=4;
			claimProc.Remarks="x";
			claimProc.ClaimPaymentTracking=9;
			ClaimPayEntryRow row=ClaimPayEntryRow.FromClaimProc(claimProc,isPayTrackingShown:true);
			Assert.AreEqual("12.50",row.Deduct);
			Assert.AreEqual("",row.Allowed);
			ClaimProc claimProcCopy=claimProc.Copy();
			ClaimPayEntry.ApplyRows(new List<ClaimProc> { claimProcCopy },new List<ClaimPayEntryRow> { row });
			Assert.AreEqual(claimProc.DedApplied,claimProcCopy.DedApplied,0.001);
			Assert.AreEqual(claimProc.InsPayAmt,claimProcCopy.InsPayAmt,0.001);
			Assert.AreEqual(claimProc.AllowedOverride,claimProcCopy.AllowedOverride,0.001);
			Assert.AreEqual(9,claimProcCopy.ClaimPaymentTracking);
		}
	}
}

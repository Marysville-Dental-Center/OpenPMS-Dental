// FB-2a.5: which of Edit Claim's cells can be typed into (docs/specs/fb2-chart-notes-and-claims.md, section 4.2, the table), and the staging
// rules. No database. Synthetic amounts only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace FB2Tests {
	[TestClass]
	public class ClaimPayCellTests {
		private static ClaimPayCellRights AllRights() {
			return new ClaimPayCellRights {
				ClaimType="P",
				ClaimStatus="S",
				CanEditSentClaim=true,
				CanCreatePayment=true,
				CanEditWriteOff=true,
				FuncCanEditReceived=x => true,
				FuncCanEditPayment=x => true,
			};
		}

		private static ClaimProc Row(ClaimProcStatus status,long procNum=5,long claimPaymentNum=0) {
			return new ClaimProc { ProcNum=procNum,Status=status,ClaimPaymentNum=claimPaymentNum,InsPayEst=80 };
		}

		[TestMethod]
		public void NotReceived_EveryCellEditable_WithInsPayCreate() {
			foreach(ClaimPayCell cell in Enum.GetValues(typeof(ClaimPayCell))) {
				Assert.AreEqual("",ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.NotReceived),cell,AllRights()),cell.ToString());
			}
			ClaimPayCellRights rights=AllRights();
			rights.CanCreatePayment=false;
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.NotReceived),ClaimPayCell.InsPay,rights),"Payment Create");
		}

		[TestMethod]
		public void WriteOff_NeedsWriteOffEdit() {
			ClaimPayCellRights rights=AllRights();
			rights.CanEditWriteOff=false;
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.NotReceived),ClaimPayCell.WriteOff,rights),"Write-off");
			Assert.AreEqual("",ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.NotReceived),ClaimPayCell.InsPay,rights));
		}

		[TestMethod]
		public void Received_And_Supplemental_NeedTheReceivedEditPermissions() {
			Assert.AreEqual("",ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.Received),ClaimPayCell.InsPay,AllRights()));
			Assert.AreEqual("",ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.Supplemental),ClaimPayCell.WriteOff,AllRights()));
			ClaimPayCellRights rights=AllRights();
			rights.FuncCanEditReceived=x => false;
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.Received),ClaimPayCell.InsPay,rights),"Received Edit");
			rights=AllRights();
			rights.FuncCanEditPayment=x => false;
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.Supplemental),ClaimPayCell.Deduct,rights),"Payment Edit");
		}

		[TestMethod]
		public void OnACheck_OnlyRemarksAndPayTracking_WithInsPayEdit() {
			ClaimProc claimProc=Row(ClaimProcStatus.Received,claimPaymentNum:9);
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(claimProc,ClaimPayCell.InsPay,AllRights()),"check");
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(claimProc,ClaimPayCell.WriteOff,AllRights()),"check");
			Assert.AreEqual("",ClaimPayEntry.GetCellRefusal(claimProc,ClaimPayCell.Remarks,AllRights()));
			Assert.AreEqual("",ClaimPayEntry.GetCellRefusal(claimProc,ClaimPayCell.PayTracking,AllRights()));
			ClaimPayCellRights rights=AllRights();
			rights.FuncCanEditPayment=x => false;
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(claimProc,ClaimPayCell.Remarks,rights),"Payment Edit");
		}

		[TestMethod]
		public void TotalPayment_Preauth_Capitation_HoldForInProcess_SentWithoutPermission_OrthoAuto_AreRefused() {
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.Received,procNum:0),ClaimPayCell.InsPay,AllRights()),"total payment");
			ClaimPayCellRights rights=AllRights();
			rights.ClaimType="PreAuth";
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.NotReceived),ClaimPayCell.InsPay,rights),"By Procedure");
			rights=AllRights();
			rights.ClaimType="Cap";
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.CapClaim),ClaimPayCell.InsPay,rights),"As Total");
			rights=AllRights();
			rights.ClaimStatus="I";
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.NotReceived),ClaimPayCell.InsPay,rights),"Hold for In Process");
			rights=AllRights();
			rights.CanEditSentClaim=false;
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.NotReceived),ClaimPayCell.InsPay,rights),"Claim Sent Edit");
			rights=AllRights();
			rights.FuncIsOrthoAutoConsolidated=x => true;
			StringAssert.Contains(ClaimPayEntry.GetCellRefusal(Row(ClaimProcStatus.NotReceived),ClaimPayCell.InsPay,rights),"banding");
		}

		[TestMethod]
		public void Staging_TakesNotReceivedProcedureRows_AsByProcedure() {
			Func<ClaimProc,bool> funcNoOrtho=x => false;
			Assert.IsTrue(ClaimPayEntry.IsStagedWithFirstEdit(Row(ClaimProcStatus.NotReceived),funcNoOrtho));
			Assert.IsFalse(ClaimPayEntry.IsStagedWithFirstEdit(Row(ClaimProcStatus.Received),funcNoOrtho));
			Assert.IsFalse(ClaimPayEntry.IsStagedWithFirstEdit(Row(ClaimProcStatus.NotReceived,procNum:0),funcNoOrtho));
			ClaimProc claimProcPendingSupplemental=Row(ClaimProcStatus.NotReceived);
			claimProcPendingSupplemental.IsOverpay=true;
			Assert.IsFalse(ClaimPayEntry.IsStagedWithFirstEdit(claimProcPendingSupplemental,funcNoOrtho));
			Assert.IsFalse(ClaimPayEntry.IsStagedWithFirstEdit(Row(ClaimProcStatus.NotReceived),x => true),"ortho auto rows excepted");
		}

		[TestMethod]
		public void StartingValues_AreByProceduresValues() {
			ClaimProc claimProc=Row(ClaimProcStatus.NotReceived);
			claimProc.PayPlanNum=3;
			DateTime dateTimeNow=new DateTime(2026,3,4,15,30,0);
			ClaimPayEntry.SetStartingValues(claimProc,dateTimeNow);
			Assert.AreEqual(ClaimProcStatus.Received,claimProc.Status);
			Assert.AreEqual(dateTimeNow,claimProc.DateEntry);
			Assert.AreEqual(new DateTime(2026,3,4),claimProc.DateCP);
			Assert.AreEqual(80,claimProc.InsPayAmt,0.001);
			Assert.AreEqual(0,claimProc.PayPlanNum);
		}

		[TestMethod]
		public void ApplyCell_And_IsPaymentChanged() {
			ClaimProc claimProcOld=Row(ClaimProcStatus.Received);
			claimProcOld.AllowedOverride=-1;
			ClaimProc claimProc=claimProcOld.Copy();
			Assert.IsFalse(ClaimPayEntry.IsPaymentChanged(claimProc,claimProcOld));
			ClaimPayEntry.ApplyCell(claimProc,ClaimPayCell.Allowed,"");
			Assert.AreEqual(-1,claimProc.AllowedOverride,0.001);
			Assert.IsFalse(ClaimPayEntry.IsPaymentChanged(claimProc,claimProcOld));
			ClaimPayEntry.ApplyCell(claimProc,ClaimPayCell.InsPay,"61.25");
			Assert.AreEqual(61.25,claimProc.InsPayAmt,0.001);
			Assert.IsTrue(ClaimPayEntry.IsPaymentChanged(claimProc,claimProcOld));
			ClaimPayEntry.ApplyCell(claimProc,ClaimPayCell.PayTracking,"",payTrackingDefNum:12);
			Assert.AreEqual(12,claimProc.ClaimPaymentTracking);
		}
	}
}

// Claim windows on what earlier versions, imports and other programs left: a claim whose patient does not exist any more, a check whose payment type does not, and the procedure that
// Ortho Auto Claims left without its claim. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class ClaimWindowsOldRowsTests {
		private const long PATNUM_GONE=987654321;
		private Patient _patient=null!;

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Where(x => x!=EnumPermType.None && x!=EnumPermType.AdjustmentTypeDeny && !GroupPermissions.IsReserved(x)).ToArray());
			_patient=BPayDb.CreatePatient("OldRow");
		}

		private Claim NewClaimWithoutPatient() {
			InsSub insSub=InsuranceT.AddInsurance(_patient,"Example Carrier").ListInsSubs[0];
			Claim claim=new Claim { PatNum=PATNUM_GONE,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus="W",DateService=DateTime.Today,
				ProvTreat=_patient.PriProv,ProvBill=_patient.PriProv,ClaimFee=20,ClaimForm=PrefC.GetLong(PrefName.DefaultClaimForm) };
			Claims.Insert(claim);
			return Claims.GetClaim(claim.ClaimNum);
		}

		///<summary>Send Claims lists such a claim; Edit Claim ended in an error.</summary>
		[TestMethod]
		public void EditClaim_ThePatientIsGone_SaysSoAndCloses() {
			Claim claim=NewClaimWithoutPatient();
			List<string> listMessages=LedgerWindowRig.Run(() => {
				using FormClaimEdit formClaimEdit=new FormClaimEdit(claim,Patients.GetPat(claim.PatNum),Patients.GetFamily(claim.PatNum));
				Assert.AreEqual(DialogResult.Cancel,formClaimEdit.ShowDialog());
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"The patient of this claim no longer exists.");
			Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
		}

		[TestMethod]
		public void PreviewAndPrint_ThePatientIsGone_SaysSo_AndNothingIsPrinted() {
			Claim claim=NewClaimWithoutPatient();
			bool isPrinted=true;
			List<string> listMessages=LedgerWindowRig.Run(() => {
				using(FormClaimPrint formClaimPrint=new FormClaimPrint { PatNum=claim.PatNum,ClaimNum=claim.ClaimNum }) {
					Assert.AreEqual(DialogResult.Cancel,formClaimPrint.ShowDialog());
				}
				using FormClaimPrint formClaimPrintNow=new FormClaimPrint { PatNum=claim.PatNum,ClaimNum=claim.ClaimNum };
				isPrinted=formClaimPrintNow.PrintImmediate("Example",PrintSituation.Claim,0);
			});
			Assert.IsFalse(isPrinted);
			Assert.AreEqual(2,listMessages.Count(x => x.Contains("The patient of this claim no longer exists.")),string.Join(" | ",listMessages));
		}

		///<summary>A check without claims whose payment type was removed: Save ended in an error.</summary>
		[TestMethod]
		public void EditInsurancePayment_ThePaymentTypeIsGone_SaveAsksForOne() {
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,DateIssued=DateTime.Today,CheckAmt=100,PayType=PATNUM_GONE,CarrierName="Example Carrier",CheckNum="",BankBranch="",Note="" };
			ClaimPayments.Insert(claimPayment);
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(ClaimPayments.GetOne(claimPayment.ClaimPaymentNum));
				LedgerWindowRig.WithOpen(formClaimPayEdit,() => LedgerWindowRig.Call(formClaimPayEdit,"butSave_Click"));
			},x => DialogResult.OK);
			Assert.IsTrue(listMessages.Any(x => x.Contains("The payment type of this insurance payment no longer exists.")),string.Join(" | ",listMessages));
		}

		///<summary>Without a claim it is used again, on a claim of this coverage the row is done, and one on another coverage's claim is that coverage's.</summary>
		[TestMethod]
		public void OrthoAutoClaims_GetEarlier_TheProcedureOfAnEarlierTry() {
			DateTime dateDue=DateTime.Today.AddDays(-3);
			InsSub insSub=InsuranceT.AddInsurance(_patient,"Example Carrier").ListInsSubs[0];
			Procedure procedure=BPayDb.CreateProcedure(_patient,ProcStat.C,0);
			DataCore.NonQ("UPDATE procedurelog SET ProcFee=0,ProcDate="+POut.Date(dateDue)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			OrthoAutoEarlier orthoAutoEarlier=OrthoAutoClaims.GetEarlier(_patient.PatNum,procedure.CodeNum,dateDue,insSub.InsSubNum);
			Assert.AreEqual(procedure.ProcNum,orthoAutoEarlier.Procedure?.ProcNum);
			Assert.IsFalse(orthoAutoEarlier.HasClaim);
			Assert.IsNull(OrthoAutoClaims.GetEarlier(_patient.PatNum,procedure.CodeNum,dateDue.AddDays(1),insSub.InsSubNum).Procedure,"Another month's.");
			Claim claim=new Claim { PatNum=_patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,ClaimType="P",ClaimStatus="W",DateService=dateDue,ProvTreat=_patient.PriProv,
				ProvBill=_patient.PriProv };
			Claims.Insert(claim);
			ClaimProcs.Insert(new ClaimProc { ClaimNum=claim.ClaimNum,ProcNum=procedure.ProcNum,PatNum=_patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,ProvNum=_patient.PriProv,
				Status=ClaimProcStatus.NotReceived,ProcDate=dateDue,DateCP=dateDue });
			Assert.IsTrue(OrthoAutoClaims.GetEarlier(_patient.PatNum,procedure.CodeNum,dateDue,insSub.InsSubNum).HasClaim);
			orthoAutoEarlier=OrthoAutoClaims.GetEarlier(_patient.PatNum,procedure.CodeNum,dateDue,insSub.InsSubNum+1);
			Assert.IsFalse(orthoAutoEarlier.HasClaim);
			Assert.IsNull(orthoAutoEarlier.Procedure);
			Assert.ThrowsExactly<ApplicationException>(() => OrthoAutoClaims.Remove(procedure));
		}

		///<summary>Canada's second claim is made by the program's own connection, and says so to the multiple-visit group of its procedure. With the procedures area on that stopped, though
		///the group itself does not change.</summary>
		[TestMethod]
		public void MultiVisitGroup_AClaimIsMade_TheProceduresAreaIsOn_NothingOfTheGroupIsWritten() {
			Procedure procedure=BPayDb.CreateProcedure(_patient,ProcStat.TP,20);
			ProcMultiVisits.CreateGroup(new List<Procedure> { procedure,BPayDb.CreateProcedure(_patient,ProcStat.TP,20) });
			ApiTestKit.MakeCertificates();
			try {
				using ProceduresApiKit proceduresApiKit=new ProceduresApiKit();
				ProcMultiVisits.UpdateGroupForProc(procedure.ProcNum,ProcStat.TP);
				Assert.ThrowsExactly<InvalidOperationException>(() => ProcMultiVisits.UpdateGroupForProc(procedure.ProcNum,ProcStat.C),"A changed status goes with the procedure's save.");
			}
			finally {
				ApiTestKit.AssemblyCleanup();
			}
		}

		private static long CountProcedures(long patNum) {
			return PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM procedurelog WHERE PatNum="+POut.Long(patNum)));
		}

		[TestMethod]
		public void OrthoAutoClaims_TheProcedureIsMadeAndRemoved_InTheDatabase() {
			long codeNum=BPayDb.CreateProcedure(_patient,ProcStat.C,0).CodeNum;
			long count=CountProcedures(_patient.PatNum);
			Procedure procedure=Procedures.CreateOrthoAutoProcsForPat(_patient.PatNum,codeNum,_patient.PriProv,0,DateTime.Today);
			Assert.AreEqual(count+1,CountProcedures(_patient.PatNum));
			OrthoAutoClaims.Remove(procedure);
			Assert.AreEqual(ProcStat.D,Procedures.GetOneProc(procedure.ProcNum,false).ProcStatus);
		}

		///<summary>With the procedures area on, both go through the API, and the program writes no procedure.</summary>
		[TestMethod]
		public void OrthoAutoClaims_TheProceduresAreaIsOn_TheProcedureIsMadeAndRemoved_ThroughTheApi() {
			long codeNum=BPayDb.CreateProcedure(_patient,ProcStat.C,0).CodeNum;
			long count=CountProcedures(_patient.PatNum);
			ApiTestKit.MakeCertificates();
			try {
				using ProceduresApiKit proceduresApiKit=new ProceduresApiKit();
				proceduresApiKit.ServeCreate();
				Procedure procedure=Procedures.CreateOrthoAutoProcsForPat(_patient.PatNum,codeNum,_patient.PriProv,0,DateTime.Today);
				Assert.IsTrue(procedure.ProcNum>0);
				Assert.AreEqual("OrthoAuto",(string?)proceduresApiKit.GetBody()["Source"]);
				OrthoAutoClaims.Remove(procedure);
				CollectionAssert.Contains(proceduresApiKit.TakeRequests(),"DELETE /procedurelogs/"+procedure.ProcNum);
			}
			finally {
				ApiTestKit.AssemblyCleanup();
			}
			Assert.AreEqual(count,CountProcedures(_patient.PatNum));
		}
	}
}

// Split Procs of the ERA payment window (FormEtrans835ClaimPay): refused while a picked procedure has a payment, as Split in Edit Claim is; and the totals of both claims are the sums of
// their rows, whether the window is then saved or closed without Save. The window is built in memory on a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using BERATests;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class EraSplitProcsDbTests {
		private const string REFUSED="All selected procedures must have zero insurance payment amounts.";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
		}

		///<summary>What is left of a claim after the split: its totals, and the sums of its rows as they are stored.</summary>
		private class ClaimTotals {
			public Claim Claim=new Claim();
			public List<ClaimProc> ListClaimProcs=new List<ClaimProc>();
			public double[] Totals => new[] { Claim.ClaimFee,Claim.DedApplied,Claim.InsPayEst,Claim.InsPayAmt,Claim.WriteOff };
			public double[] Sums => new[] { ListClaimProcs.Sum(x => x.FeeBilled),ListClaimProcs.Sum(x => x.DedApplied),ListClaimProcs.Sum(x => x.InsPayEst),ListClaimProcs.Sum(x => x.InsPayAmt),ListClaimProcs.Sum(x => x.WriteOff) };
		}

		private class SplitResult {
			public ClaimTotals First=new ClaimTotals();
			///<summary>Null when nothing was split off.</summary>
			public ClaimTotals? Second;
			public string Messages="";
			public string InsPayShown="";
		}

		private static ClaimTotals ReadTotals(long claimNum) {
			return new ClaimTotals { Claim=Claims.GetClaim(claimNum),ListClaimProcs=ClaimProcs.RefreshForClaim(claimNum) };
		}

		///<summary>A claim of two procedures of 100.00 each, and an ERA that pays 70.00 for each, with a deductible of 10.00 and a write-off of 20.00. The second procedure is picked in Split Procs, with
		///textInsPay typed into its Ins Pay ("" leaves the ERA's 70.00). Then the window is saved or closed without Save.
		///deductible, estimate, writeOff: what each row had as stored before, in the claim's totals too. isReceived: the claim was paid before, 10.00 for each, so that the ERA's rows are supplemental ones.
		///isServed: the window is the OpenPMS API's, which these tests do not have: whatever was sent would fail.</summary>
		private static SplitResult Split(string textInsPay,double deductible=0,double estimate=0,double writeOff=0,bool isReceived=false,bool isSaved=false,bool isServed=false) {
			long provNum=PrefC.GetLong(PrefName.PracticeDefaultProv);
			string unique=Guid.NewGuid().ToString("N").Substring(0,8);
			Patient patient=PatientT.CreatePatient(suffix:"Split",lName:"Sample",fName:"Jane",priProvNum:provNum);
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Example Carrier "+unique);
			List<Procedure> listProcedures=new[] { "Z7411","Z7412" }.Select(x => ProcedureT.CreateProcedure(patient,x,ProcStat.C,"",100,DateTime.Today.AddDays(-3),provNum:provNum)).ToList();
			Claim claim=ClaimT.CreateClaim(listProcedures,insuranceInfo,"P","SPL"+unique);
			double paid=isReceived ? 10 : 0;
			DataCore.NonQ("UPDATE claimproc SET FeeBilled=100,DedApplied="+POut.Double(deductible)+",InsPayEst="+POut.Double(estimate)+",WriteOff="+POut.Double(writeOff)+",InsPayAmt="+POut.Double(paid)
				+(isReceived ? ",Status="+POut.Int((int)ClaimProcStatus.Received)+",DateCP=CURDATE()" : "")+" WHERE ClaimNum="+POut.Long(claim.ClaimNum));
			DataCore.NonQ("UPDATE claim SET ClaimFee=200,DedApplied="+POut.Double(2*deductible)+",InsPayEst="+POut.Double(2*estimate)+",WriteOff="+POut.Double(2*writeOff)+",InsPayAmt="+POut.Double(2*paid)
				+",ClaimStatus='"+(isReceived ? "R" : "S")+"',DateSent=CURDATE() WHERE ClaimNum="+POut.Long(claim.ClaimNum));
			claim=Claims.GetClaim(claim.ClaimNum);
			(string,string,decimal)[] arrayAdjs=new[] { ("CO","45",20m),("PR","1",10m) };
			string text=Era835Builder.Build(claim.ClaimIdentifier,patient.LName,patient.FName,listProcedures[0].ProcDate,
				listProcedures.Select((x,i) => new Era835Line(i==0 ? "Z7411" : "Z7412",100,70,x.ProcNum,arrayAdjs)).ToList());
			Etrans etrans=EtransT.Insert835Etrans(text,DateTime.Now);
			X835 x835=EtransT.Construct835(etrans,text,new List<ODTuple<Patient,long>> { new ODTuple<Patient,long>(patient,claim.ClaimNum) },out List<Etrans835Attach> _);
			Family family=Patients.GetFamily(patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			//as EtransL.ImportEraClaimData opens the window
			List<ClaimProc> listClaimProcsBefore=ClaimProcs.RefreshForClaim(claim.ClaimNum);
			List<ClaimProc> listClaimProcs=listClaimProcsBefore.Select(x => x.Copy()).ToList();
			Assert.IsTrue(Etranss.TryImportEraClaimData(x835,x835.ListClaimsPaid[0],claim,patient,isAutomatic:false,listClaimProcs,0),"The ERA's amounts, as the window opens with them.");
			SplitResult splitResult=new SplitResult();
			bool isWindowSaved=false;
			List<string> listMessages=WindowRig.Run(() => {
				using FormEtrans835ClaimPay formEtrans835ClaimPay=new FormEtrans835ClaimPay(x835,x835.ListClaimsPaid[0],claim,patient,family,InsPlans.RefreshForSubList(listInsSubs),
					PatPlans.Refresh(patient.PatNum),listInsSubs,isSupplementalPay:isReceived) { ListClaimProcs=listClaimProcs };
				Assert.AreNotEqual(IntPtr.Zero,formEtrans835ClaimPay.Handle);
				WindowRig.Call(formEtrans835ClaimPay,"FormEtrans835ClaimPay_Load");
				GridOD gridOD=WindowRig.Get<GridOD>(formEtrans835ClaimPay,"gridPayments");
				ClaimProcStatus claimProcStatus=isReceived ? ClaimProcStatus.Supplemental : ClaimProcStatus.Received;
				GridRow gridRow=gridOD.ListGridRows.Single(x => ((ClaimProc)x.Tag).ProcNum==listProcedures[1].ProcNum && ((ClaimProc)x.Tag).Status==claimProcStatus);
				GridCell gridCellInsPay=gridRow.Cells[WindowRig.Get<int>(formEtrans835ClaimPay,"_idxInsPayEst")];
				Assert.AreEqual(70d,PIn.Double(gridCellInsPay.Text),"The ERA's payment.");
				Assert.AreEqual(10d,PIn.Double(gridRow.Cells[WindowRig.Get<int>(formEtrans835ClaimPay,"_idxDeduct")].Text),"The ERA's deductible.");
				Assert.AreEqual(isReceived ? 0d : 20d,PIn.Double(gridRow.Cells[WindowRig.Get<int>(formEtrans835ClaimPay,"_idxWriteoff")].Text),"The ERA's write-off, not posted with a supplemental payment.");
				if(textInsPay!="") {
					gridCellInsPay.Text=textInsPay;
				}
				gridRow.Cells[WindowRig.Get<int>(formEtrans835ClaimPay,"_idxSplit")].Text="X";
				if(isServed) {
					formEtrans835ClaimPay.EraClaimPayRouted=new EraClaimPayRouted { EtransNum=etrans.EtransNum,ClpSegmentIndex=x835.ListClaimsPaid[0].ClpSegmentIndex,ClaimNum=claim.ClaimNum };
				}
				WindowRig.Call(formEtrans835ClaimPay,"butSplitProcs_Click");
				splitResult.InsPayShown=gridCellInsPay.Text;
				if(isSaved) {
					WindowRig.Call(formEtrans835ClaimPay,"butSave_Click");
					isWindowSaved=formEtrans835ClaimPay.DialogResult==DialogResult.OK;
				}
			},form => {
				//a question of Save is answered Yes: it has no Cancel, so that closing it does nothing; a message closes
				System.Windows.Forms.Button? button=form.Controls.OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text.Replace("&","")=="Yes");
				button?.BeginInvoke(() => button.PerformClick());
				return button!=null;
			});
			splitResult.Messages=string.Join(" | ",listMessages);
			Assert.AreEqual(isSaved,isWindowSaved,splitResult.Messages);
			if(!isSaved) {
				ClaimProcs.DeleteMany(listClaimProcs.FindAll(x => !listClaimProcsBefore.Exists(y => y.ClaimProcNum==x.ClaimProcNum)));//as EtransL.ImportEraClaimData does then
			}
			splitResult.First=ReadTotals(claim.ClaimNum);
			splitResult.Second=Claims.Refresh(patient.PatNum).Where(x => x.ClaimNum!=claim.ClaimNum).Select(x => ReadTotals(x.ClaimNum)).SingleOrDefault();
			return splitResult;
		}

		///<summary>Each claim's totals are the sums of its own rows, and nothing is below zero.</summary>
		private static void AssertTotals(ClaimTotals? claimTotals,double fee,double deductible,double estimate,double paid,double writeOff) {
			Assert.IsNotNull(claimTotals);
			double[] arrayExpected=new[] { fee,deductible,estimate,paid,writeOff };
			string text="fee, deductible, estimate, paid, write-off: totals "+string.Join(", ",claimTotals!.Totals)+"; rows "+string.Join(", ",claimTotals.Sums);
			CollectionAssert.AreEqual(arrayExpected,claimTotals.Totals,text);
			CollectionAssert.AreEqual(arrayExpected,claimTotals.Sums,text);
		}

		///<summary>The claim was left with 70.00 less than nothing paid.</summary>
		[DataTestMethod]
		[DataRow("",false,DisplayName="The ERA's payment")]
		[DataRow("65",false,DisplayName="A payment typed over it")]
		[DataRow("65",true,DisplayName="A payment typed, with the claims area served: nothing is sent")]
		public void AProcedureWithAPayment_IsNotSplitOff_AndTheTypedAmountStays(string textInsPay,bool isServed) {
			SplitResult splitResult=Split(textInsPay,isServed:isServed);
			StringAssert.Contains(splitResult.Messages,REFUSED);
			Assert.IsNull(splitResult.Second,"No claim was split off.");
			Assert.AreEqual(2,splitResult.First.ListClaimProcs.Count);
			AssertTotals(splitResult.First,200,0,0,0,0);
			Assert.AreEqual(textInsPay=="" ? 70d : 65d,PIn.Double(splitResult.InsPayShown),"What was typed is still in the grid.");
		}

		///<summary>The claim was left with a deductible of -10.00 and a write-off of -20.00, or less than its rows have.</summary>
		[DataTestMethod]
		[DataRow(0d,0d,0d,DisplayName="Nothing stored before")]
		[DataRow(4d,66d,15d,DisplayName="Estimates stored before")]
		public void ASplit_ClosedWithoutSave_LeavesEachClaimTheSumsOfItsRows(double deductible,double estimate,double writeOff) {
			SplitResult splitResult=Split("0",deductible,estimate,writeOff);
			Assert.IsFalse(splitResult.Messages.Contains(REFUSED));
			AssertTotals(splitResult.First,100,deductible,estimate,0,writeOff);
			AssertTotals(splitResult.Second,100,deductible,estimate,0,writeOff);
		}

		///<summary>The first claim is paid by the ERA; the procedure split off waits with what was stored of it, as before the ERA.</summary>
		[DataTestMethod]
		[DataRow(0d,0d,0d,DisplayName="Nothing stored before")]
		[DataRow(4d,66d,15d,DisplayName="Estimates stored before")]
		public void ASplit_Saved_LeavesEachClaimTheSumsOfItsRows(double deductible,double estimate,double writeOff) {
			SplitResult splitResult=Split("0",deductible,estimate,writeOff,isSaved:true);
			AssertTotals(splitResult.First,100,10,estimate,70,20);
			AssertTotals(splitResult.Second,100,deductible,estimate,0,writeOff);
			Assert.AreEqual(ClaimProcStatus.NotReceived,splitResult.Second!.ListClaimProcs[0].Status);
		}

		///<summary>A supplemental row was added when the window opened: the first claim never had anything of it, and the fee is the first claim's.</summary>
		[DataTestMethod]
		[DataRow(false,DisplayName="Closed without Save")]
		[DataRow(true,DisplayName="Saved")]
		public void ASplitOfASupplementalRow_TakesNothingOffTheFirstClaim(bool isSaved) {
			SplitResult splitResult=Split("0",4,66,15,isReceived:true,isSaved:isSaved);
			if(isSaved) {//the paid procedure's supplemental row adds its payment and deductible
				AssertTotals(splitResult.First,200,18,132,90,30);
			}
			else {
				AssertTotals(splitResult.First,200,8,132,20,30);
			}
			AssertTotals(splitResult.Second,0,0,0,0,0);
		}

		///<summary>A total payment has its own refusal, and an estimate of a preauthorization is no payment.</summary>
		[TestMethod]
		public void OnlyAPaymentOfAProcedure_Counts() {
			Assert.IsFalse(Claims.HasPaymentToSplit(new List<ClaimProc> { new ClaimProc { ProcNum=0,InsPayAmt=50 },new ClaimProc { ProcNum=1,InsPayEst=50,WriteOff=10,DedApplied=5 } }));
			Assert.IsTrue(Claims.HasPaymentToSplit(new List<ClaimProc> { new ClaimProc { ProcNum=1 },new ClaimProc { ProcNum=2,InsPayAmt=-5 } }));
		}
	}
}

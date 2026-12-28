// An ERA of which a part is entered (docs/port-notes/B-ERA.md): the payment window leaves out the money of a line for a procedure on a claim that was split off, and the ERA is not finished before that
// money is entered somewhere, or the claim is detached. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using TwoEras=BERATests.EraSameTimeDbTests.TwoEras;

namespace BERATests {
	public partial class EraUnlinkedPaymentsDbTests {
		private const string _reasonPart="A part of this payment is entered. {0} of it is not, and may be for a procedure on a claim that was split off from this one. "
			+"Check both claims, and enter the rest by hand.";

		///<summary>The ERA pays 40.00 for the claim's procedure and 48.00 for the one that was split off in its window, and the window was saved unchanged.</summary>
		private static TwoEras CreatePartEntered(out Claim claimSplit) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,40,48);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			claimSplit=SplitOff(twoEras,1);
			Attach(twoEras,claimSplit.ClaimNum,0);
			EnterLoop(twoEras,0);
			return twoEras;
		}

		///<summary>As the payment window's Save with nothing changed.</summary>
		private static void EnterLoop(TwoEras twoEras,int loop) {
			X835 x835=twoEras.Load(1,out _);
			Claim claim=Claims.GetClaim(twoEras.Claim.ClaimNum);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(claim.ClaimNum);
			bool isSupplemental=claim.ClaimStatus=="R" || listClaimProcs.All(x => x.Status==ClaimProcStatus.Received || x.Status==ClaimProcStatus.Supplemental);
			Etranss.TryImportEraClaimData(x835,x835.ListClaimsPaid[loop],claim,twoEras.Patient,false,listClaimProcs,0);
			Etranss.ReceiveEraPayment(claim,x835.ListClaimsPaid[loop],listClaimProcs,true,isSupplemental);
		}

		///<summary>A further row typed on a claim.</summary>
		private static long TypeRow(Claim claim,double paid) {
			ClaimProc claimProc=ClaimProcs.RefreshForClaim(claim.ClaimNum).First().Copy();
			claimProc.ClaimProcNum=0;
			claimProc.Status=ClaimProcStatus.Supplemental;
			claimProc.InsPayAmt=paid;
			claimProc.Etrans835AttachNum=0;
			claimProc.ClaimPaymentNum=0;
			return ClaimProcs.Insert(claimProc);
		}

		///<summary>By the status in the lists and the Recd cell. Before, the ERA counted as entered as soon as the window was saved.</summary>
		[TestMethod]
		[DataRow("nothing more",X835Status.Unprocessed)]
		[DataRow("typed on the split-off claim",X835Status.NotFinalized)]
		[DataRow("typed there and given back",X835Status.NotFinalized)]
		[DataRow("typed there, the claim's own payment lowered",X835Status.NotFinalized)]
		[DataRow("on another claim",X835Status.Unprocessed)]
		[DataRow("on another claim, with the ERA's number",X835Status.NotFinalized)]
		[DataRow("the same procedure on the other insurance's claim",X835Status.Unprocessed)]
		[DataRow("the split-off claim deleted",X835Status.NotFinalized)]
		[DataRow("the procedure back on the claim",X835Status.Unprocessed)]
		[DataRow("detached",X835Status.FinalizedAllDetached)]
		public void PartOfAnEra_IsEnteredWhenTheRestIs(string way,X835Status expected) {
			TwoEras twoEras=CreatePartEntered(out Claim claimSplit);
			Assert.AreEqual(40,Claims.GetClaim(twoEras.Claim.ClaimNum).InsPayAmt,0.001);
			if(way.StartsWith("typed",StringComparison.Ordinal)) {
				ReceiveClaim(claimSplit,48);
			}
			if(way.EndsWith("given back",StringComparison.Ordinal)) {
				TypeRow(claimSplit,-48);
			}
			if(way.EndsWith("lowered",StringComparison.Ordinal)) {
				DataCore.NonQ("UPDATE claimproc SET InsPayAmt=35 WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			}
			if(way.StartsWith("on another claim",StringComparison.Ordinal) || way.StartsWith("the same procedure",StringComparison.Ordinal)) {
				Claim claimOther=Claims.InsertSplitClaim(Claims.GetClaim(claimSplit.ClaimNum),new List<ClaimProc>());
				ClaimProc claimProc=ClaimProcs.RefreshForClaim(claimSplit.ClaimNum).Single().Copy();
				claimProc.ClaimProcNum=0;
				claimProc.ClaimNum=claimOther.ClaimNum;
				claimProc.Status=ClaimProcStatus.Received;
				claimProc.InsPayAmt=48;
				claimProc.ClaimPaymentNum=way.EndsWith("the ERA's number",StringComparison.Ordinal) ? InsertPayment(" "+twoEras.Load(1,out _).TransRefNum.ToLowerInvariant()).ClaimPaymentNum
					: InsertPayment("SYNOTHER").ClaimPaymentNum;
				ClaimProcs.Insert(claimProc);
			}
			if(way.EndsWith("deleted",StringComparison.Ordinal)) {
				DataCore.NonQ("DELETE FROM claimproc WHERE ClaimNum="+POut.Long(claimSplit.ClaimNum));
				DataCore.NonQ("DELETE FROM claim WHERE ClaimNum="+POut.Long(claimSplit.ClaimNum));
			}
			if(way.EndsWith("back on the claim",StringComparison.Ordinal)) {
				DataCore.NonQ("UPDATE claimproc SET ClaimNum="+POut.Long(twoEras.Claim.ClaimNum)+" WHERE ClaimNum="+POut.Long(claimSplit.ClaimNum));
			}
			if(way=="detached") {
				Etrans835Attaches.DetachEraClaim(twoEras.Load(1,out _).ListClaimsPaid[0]);
			}
			Assert.AreEqual(expected,twoEras.Load(1,out _).GetStatus());
			if(way!="detached") {
				Assert.AreEqual(expected==X835Status.NotFinalized ? "entered" : way.EndsWith("back on the claim",StringComparison.Ordinal) ? "missing for certain" : "missing",SayLoops(twoEras));
			}
		}

		///<summary>It may be entered, so the ERA is not deleted, and nothing is posted: Auto Process says what is missing. The insurance payment can be made; the ERA is finished only with the rest.</summary>
		[TestMethod]
		public void PartOfAnEra_PostsNothing_AndIsNotFinalizedByItsPayment() {
			Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.FullyAutomatic);
			TwoEras twoEras=CreatePartEntered(out Claim claimSplit);
			string before=GetRows(twoEras);
			foreach(bool isFullyAutomatic in new[] { false,true }) {
				EraAutomationResult result=AutoProcess(twoEras,isFullyAutomatic);
				Assert.AreEqual("0, 0",result.CountClaimsProcessed+", "+result.CountClaimsAlreadyProcessed);
				StringAssert.Contains(result.ListClaimErrors.Single(),string.Format(_reasonPart,48.ToString("C")));
				Assert.IsFalse(result.ListClaimErrors.Single().Contains("may already include"),result.ListClaimErrors.Single());
				Assert.AreEqual(before,GetRows(twoEras));
			}
			Assert.AreNotEqual(X835Status.Unprocessed,GetStatusForDelete(twoEras,1));
			X835 x835=twoEras.Load(1,out _);
			List<Claim> listClaims=x835.GetClaimsForFinalization();
			Assert.IsTrue(Etranss.TryFinalizeBatchPayment(x835,listClaims,ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum),0));
			Assert.AreEqual(X835Status.Unprocessed,twoEras.Load(1,out _).GetStatus());
			ReceiveClaim(claimSplit,48);
			Assert.AreEqual(X835Status.Finalized,twoEras.Load(1,out _).GetStatus());
		}

		///<summary>The payer split the claim over two loops. The window was opened for one of them and enters both: all its rows have the link of that loop, and either loop counts by it.</summary>
		[TestMethod]
		[DataRow(0)]
		[DataRow(1)]
		public void ClaimInTwoLoops_PartEntered_IsKnownInBothLoops(int loopOpened) {
			TwoEras twoEras=CreateTwoLoops(true,40,48);
			Claim claimSplit=SplitOff(twoEras,1);
			Attach(twoEras,twoEras.Claim.ClaimNum,0);
			Attach(twoEras,twoEras.Claim.ClaimNum,1);
			Attach(twoEras,claimSplit.ClaimNum,loopOpened);
			EnterLoop(twoEras,loopOpened);
			X835 x835=twoEras.Load(1,out List<Etrans835Attach> listAttaches);
			ClaimProc claimProc=ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum).Single(x => x.ProcNum!=0);
			Assert.AreEqual(40,claimProc.InsPayAmt,0.001);
			Assert.AreEqual(x835.ListClaimsPaid[loopOpened].ClpSegmentIndex,listAttaches.Single(x => x.Etrans835AttachNum==claimProc.Etrans835AttachNum).ClpSegmentIndex);
			Assert.AreEqual("missing, missing",SayLoops(twoEras),GetRows(twoEras));
			Assert.AreEqual(X835Status.Unprocessed,x835.GetStatus());
			ReceiveClaim(claimSplit,48);
			Assert.AreEqual("entered, entered",SayLoops(twoEras));
		}

		///<summary>One ERA reverses the typed payment of 88.00 and pays it anew. The reversal has a CLP loop and a link of its own, is never entered together with the correction, and its rows do not count
		///for it; the payment that it took back does not either.</summary>
		[TestMethod]
		public void ReversalAndCorrectionInOneEra_AreToldApartByTheirLoop() {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,40,48);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			Claim claimSplit=SplitOff(twoEras,1);
			ReceiveClaim(twoEras.Claim,88);
			string file=GetFile(twoEras);
			int start=file.IndexOf("CLP*",StringComparison.Ordinal);
			int end=file.IndexOf("SE*",start,StringComparison.Ordinal);
			string loop=file.Substring(start,end-start);
			string[] arrayClp=loop.Substring(0,loop.IndexOf('~')).Split('*');
			//The payer reverses the whole payment on the claim's own procedure.
			string reversal="CLP*"+arrayClp[1]+"*22*-60*-88*0*"+arrayClp[6]+"*"+arrayClp[7]+"R*"+arrayClp[8]+loop.Substring(loop.IndexOf('~'),loop.IndexOf("SVC*",StringComparison.Ordinal)-loop.IndexOf('~'))
				+"SVC*AD:Z0120*-60*-88**1~REF*6R*p"+twoEras.ListProcs[0].ProcNum+"~";
			SetFile(twoEras,"'"+POut.String(file.Substring(0,start)+reversal+file.Substring(start))+"'");
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[1]));
			Attach(twoEras,twoEras.Claim.ClaimNum,0);
			Attach(twoEras,twoEras.Claim.ClaimNum,1);
			Attach(twoEras,claimSplit.ClaimNum,1);
			X835 x835=twoEras.Load(1,out _);
			Assert.AreEqual("True False, False False",string.Join(", ",x835.ListClaimsPaid.Select(x => x.IsReversal+" "+x.IsSplitClaim)));
			EnterLoop(twoEras,1);
			StringAssert.EndsWith(SayLoops(twoEras),"entered","The typed payment counts until it is taken back, and the reversal keeps the ERA open.");
			Assert.AreNotEqual(X835Status.NotFinalized,twoEras.Load(1,out _).GetStatus());
			EnterLoop(twoEras,0);
			Assert.AreEqual(2,ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum).Select(x => x.Etrans835AttachNum).Where(x => x!=0).Distinct().Count(),GetRows(twoEras));
			Assert.AreEqual("entered, missing",SayLoops(twoEras),GetRows(twoEras));
			ReceiveClaim(claimSplit,48);
			Assert.AreEqual("entered, entered",SayLoops(twoEras));
		}
	}
}

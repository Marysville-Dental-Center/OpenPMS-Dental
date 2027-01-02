// By number (docs/port-notes/B-ERA.md, "An ERA whose payment no row shows"): an ERA claim counts as entered only when the claim's rows, typed by hand,
// show its check number or its amount. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using TwoEras=BERATests.EraSameTimeDbTests.TwoEras;

namespace BERATests {
	[TestClass]
	public partial class EraUnlinkedPaymentsDbTests {
		[TestInitialize]
		public void Init() {
			EraDb.Begin();
			Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.SemiAutomatic);
			Prefs.UpdateString(PrefName.EraNoAutoProcessCarcCodes,"");
			EraAutoSplit.SetEnabled(false);
		}

		///<summary>A claim whose payment of 48.00 and 20.00 was typed by hand, and one ERA that pays the given amounts.</summary>
		private static TwoEras CreateTyped(bool hasProcNums,decimal paidFirst,decimal paidSecond) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,hasProcNums,paidFirst,paidSecond);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			EraSameTimeDbTests.TypeByHand(twoEras);
			return twoEras;
		}

		private static bool IsEntered(TwoEras twoEras,int era,out X835 x835) {
			x835=twoEras.Load(era,out List<Etrans835Attach> listAttaches);
			return x835.ListClaimsPaid[0].IsProcessed(Hx835_ShortClaimProc.RefreshForClaims(new List<long> { twoEras.Claim.ClaimNum }),listAttaches);
		}

		private static void AddRow(TwoEras twoEras,ClaimProcStatus status,int proc,double paid) {
			ClaimProc claimProc=ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum).First(x => x.ProcNum==twoEras.ListProcs[Math.Max(proc,0)].ProcNum).Copy();
			claimProc.ClaimProcNum=0;
			claimProc.Status=status;
			claimProc.InsPayAmt=paid;
			claimProc.WriteOff=0;
			if(proc<0) {
				claimProc.ProcNum=0;
				claimProc.CodeSent="";
			}
			ClaimProcs.Insert(claimProc);
		}

		private static void PutInCheck(TwoEras twoEras,string checkNum) {
			long claimPaymentNum=ClaimPayments.Insert(new ClaimPayment { CheckNum=checkNum,CheckAmt=68,CheckDate=DateTime.Today });
			DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum="+POut.Long(claimPaymentNum)+" WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
		}

		///<summary>Each case with procedure numbers and with codes only. The window and the report show IsProcessed, the lists of ERAs GetStatus.</summary>
		[TestMethod]
		[DataRow(true,48,20,true)]//the payment that was typed
		[DataRow(true,40,20,false)]//another amount
		[DataRow(true,5,3,false)]//a second payment
		[DataRow(false,48,20,true)]
		[DataRow(false,40,20,false)]
		[DataRow(false,5,3,false)]
		public void OneEra_AfterAPaymentTypedByHand_IsEnteredOnlyWhenItsAmountIsThere(bool hasProcNums,int paidFirst,int paidSecond,bool isEntered) {
			TwoEras twoEras=CreateTyped(hasProcNums,paidFirst,paidSecond);
			Assert.AreEqual(isEntered,IsEntered(twoEras,1,out X835 x835));
			Assert.AreEqual(isEntered ? X835Status.NotFinalized : X835Status.Unprocessed,x835.GetStatus());
			string posted=EraSameTimeDbTests.Post(twoEras,1);
			StringAssert.StartsWith(posted,"posting ERA 2: entered 0 ");
			Assert.AreEqual(!isEntered,posted.Contains("may already include this one"),posted);
			Assert.IsFalse(posted.Contains("already marked received"),posted);
			Assert.AreEqual(68,Claims.GetClaim(twoEras.Claim.ClaimNum).InsPayAmt,0.001);
		}

		///<summary>The first payment typed by hand, and both ERAs come: the first is entered, the second is not and is never posted by itself.</summary>
		[TestMethod]
		[DataRow(true,true)]
		[DataRow(true,false)]
		[DataRow(false,true)]
		[DataRow(false,false)]
		public void SecondEra_AfterAFirstPaymentTypedByHand_IsNotEntered(bool hasProcNums,bool isSameTime) {
			TwoEras twoEras=EraSameTimeDbTests.Create(isSameTime,hasProcNums);
			EraSameTimeDbTests.TypeByHand(twoEras);
			Assert.IsTrue(IsEntered(twoEras,0,out _));
			Assert.IsFalse(IsEntered(twoEras,1,out X835 x835));
			Assert.AreEqual(X835Status.Unprocessed,x835.GetStatus());
			string posted=EraSameTimeDbTests.Post(twoEras,1);
			StringAssert.StartsWith(posted,"posting ERA 2: entered 0 ");
			StringAssert.Contains(posted,"may already include this one");
			//Entered as a supplemental payment by hand, without an ERA's link, it is found.
			AddRow(twoEras,ClaimProcStatus.Supplemental,0,5);
			AddRow(twoEras,ClaimProcStatus.Supplemental,1,3);
			Assert.IsTrue(IsEntered(twoEras,1,out _));
		}

		private static X835Status GetStatusForDelete(TwoEras twoEras,int era) {
			X835 x835=twoEras.Load(era,out _);
			x835.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
			return x835.GetStatusForDelete(x835.GetClaimDataList(x835.RefreshClaims().Select(x => new Hx835_ShortClaim(x)).ToList()),listClaimProcs,listAttaches);
		}

		///<summary>EtransL.TryDeleteEra deletes only an ERA that is Unprocessed here, or whose claims are all detached.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void Delete_IsRefusedWhileAPaymentTypedByHandMayBeTheErasOwn(bool hasProcNums) {
			TwoEras twoEras=CreateTyped(hasProcNums,5,3);
			Assert.IsFalse(IsEntered(twoEras,1,out X835 x835));
			Assert.AreEqual(X835Status.Unprocessed,x835.GetStatus());
			Assert.AreEqual(X835Status.NotFinalized,GetStatusForDelete(twoEras,1),"Another amount, as before the rule by number.");
			PutInCheck(twoEras,"OTHER");
			Assert.AreEqual(X835Status.Finalized,GetStatusForDelete(twoEras,1));
			//Two ERAs of one file: by the codes alone, the second one matched the received rows until it was a supplemental payment.
			twoEras=EraSameTimeDbTests.Create(true,hasProcNums);
			EraSameTimeDbTests.TypeByHand(twoEras);
			Assert.AreEqual(X835Status.Unprocessed,twoEras.Load(1,out _).GetStatus());
			Assert.AreEqual(X835Status.NotFinalized,GetStatusForDelete(twoEras,1));
		}

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void Delete_IsAllowedForAnErasPaymentThatIsNowhere(bool hasProcNums) {
			foreach(bool isSameTime in new[] { false,true }) {
				CheckDeleteAllowed(EraSameTimeDbTests.Create(isSameTime,hasProcNums));
			}
		}

		private static void CheckDeleteAllowed(TwoEras twoEras) {
			Assert.AreEqual(X835Status.Unprocessed,GetStatusForDelete(twoEras,0),"nothing entered");
			Assert.AreEqual(X835Status.Unprocessed,GetStatusForDelete(twoEras,1));
			EraSameTimeDbTests.Post(twoEras,0);
			Assert.AreEqual(X835Status.Finalized,GetStatusForDelete(twoEras,0));
			Assert.AreEqual(X835Status.Unprocessed,GetStatusForDelete(twoEras,1),"The claim's rows are from the first ERA.");
		}

		///<summary>Rows typed by hand that pay nothing: the ERA counted as entered, and is still not posted by itself.</summary>
		[TestMethod]
		public void SecondEra_AfterRowsThatPayNothing_IsLeftToStaff() {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true);
			EraSameTimeDbTests.TypeByHand(twoEras);
			DataCore.NonQ("UPDATE claimproc SET InsPayAmt=0,WriteOff=0,DedApplied=FeeBilled WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			Assert.IsFalse(IsEntered(twoEras,1,out _));
			string posted=EraSameTimeDbTests.Post(twoEras,1);
			StringAssert.StartsWith(posted,"posting ERA 2: entered 0 ");
			StringAssert.Contains(posted,"may already include this one");
			Assert.AreEqual(2,ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum).Count);
		}

		///<summary>What staff do when the payment that was typed is the ERA's after all, by the methods that the windows save with: Edit Insurance Payment, Edit Claim, and Detach Claim in the
		///ERA window. The status is the one that the list of ERAs shows after the ERA window is closed.</summary>
		[TestMethod]
		[DataRow("check number")]
		[DataRow("amounts")]
		[DataRow("detach")]
		public void TypedPaymentThatIsRight_IsSettledByStaff(string way) {
			foreach(bool hasProcNums in new[] { true,false }) {
				TwoEras twoEras=CreateTyped(hasProcNums,40,20);
				ClaimPayment claimPayment=new ClaimPayment { CheckNum="",CheckAmt=68,CheckDate=DateTime.Today };
				ClaimPayments.Insert(claimPayment);
				foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum)) {
					claimProc.ClaimPaymentNum=claimPayment.ClaimPaymentNum;
					ClaimProcs.Update(claimProc);
				}
				X835 x835=twoEras.Load(1,out _);
				Assert.AreEqual(X835Status.Unprocessed,GetStatusInList(x835));
				switch(way) {
					case "check number":
						claimPayment=ClaimPayments.GetOne(claimPayment.ClaimPaymentNum);
						claimPayment.CheckNum=x835.TransRefNum;
						ClaimPayments.Update(claimPayment);
						break;
					case "amounts":
						ClaimProc claimProcFirst=ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum).First(x => x.ProcNum==twoEras.ListProcs[0].ProcNum);
						claimProcFirst.InsPayAmt=40;
						ClaimProcs.Update(claimProcFirst);
						break;
					default:
						Etrans835Attaches.DetachEraClaim(x835.ListClaimsPaid[0]);
						break;
				}
				Assert.AreEqual(way=="detach" ? X835Status.FinalizedAllDetached : X835Status.Finalized,GetStatusInList(twoEras.Load(1,out _)),"With the procedures' numbers: "+hasProcNums);
			}
		}

		///<summary>The payment of a claim that was typed by hand, without a check number, and the claim's ERA stored as Unprocessed.</summary>
		private static TwoEras CreateTypedInPayment(ClaimPayment claimPayment) {
			TwoEras twoEras=CreateTyped(true,40,20);
			if(claimPayment!=null) {
				Assert.AreEqual(2L,ClaimProcs.AttachToPayment(twoEras.Claim.ClaimNum,claimPayment.ClaimPaymentNum,DateTime.Today,1));
			}
			Assert.AreEqual(X835Status.Unprocessed,GetStatusInList(twoEras.Load(1,out _)));
			return twoEras;
		}

		private static ClaimPayment InsertPayment(string checkNum="") {
			ClaimPayment claimPayment=new ClaimPayment { CheckNum=checkNum,CheckAmt=68,CheckDate=DateTime.Today };
			ClaimPayments.Insert(claimPayment);
			return claimPayment;
		}

		private static void SetFile(TwoEras twoEras,string sqlMessageText) {
			DataCore.NonQ("UPDATE etransmessagetext INNER JOIN etrans ON etrans.EtransMessageTextNum=etransmessagetext.EtransMessageTextNum "
				+"SET MessageText="+sqlMessageText+" WHERE etrans.EtransNum="+POut.Long(twoEras.ArrayEtransNums[1]));
		}

		private static X835Status GetStoredStatus(TwoEras twoEras) {
			return Etrans835s.GetByEtransNums(twoEras.ArrayEtransNums[1]).Single().Status;
		}

		private static void SaveCheckNum(ClaimPayment claimPayment,string checkNum) {
			claimPayment=ClaimPayments.GetOne(claimPayment.ClaimPaymentNum);
			claimPayment.CheckNum=checkNum;
			ClaimPayments.Update(claimPayment);
		}

		///<summary>Without opening the ERA again. Of a number that is longer than the payment holds, the start is enough.</summary>
		[TestMethod]
		public void CheckNumberEnteredLater_SettlesTheStoredStatus() {
			foreach(bool isLong in new[] { false,true }) {
				ClaimPayment claimPayment=InsertPayment();
				TwoEras twoEras=CreateTypedInPayment(claimPayment);
				if(isLong) {
					SetFile(twoEras,"REPLACE(MessageText,'SYNCHK','SYNCHK01234567890123456789')");
					Assert.AreEqual(X835Status.Unprocessed,GetStatusInList(twoEras.Load(1,out _)));
				}
				string transRefNum=twoEras.Load(1,out _).TransRefNum;
				Assert.AreEqual(isLong,transRefNum.Length>25);
				SaveCheckNum(claimPayment,"SYNOTHER");
				Assert.AreEqual(X835Status.Unprocessed,GetStoredStatus(twoEras),"another number");
				SaveCheckNum(claimPayment,isLong ? transRefNum.Substring(0,25) : " "+transRefNum.ToLowerInvariant());
				Assert.AreEqual(X835Status.Finalized,GetStoredStatus(twoEras));
			}
		}

		///<summary>With automatic deposits the save reads the payment another way.</summary>
		[TestMethod]
		public void CheckNumberOfAPaymentOnADeposit_SettlesTheStoredStatus() {
			Prefs.UpdateBool(PrefName.ShowAutoDeposit,true);
			try {
				ClaimPayment claimPayment=InsertPayment();
				TwoEras twoEras=CreateTypedInPayment(claimPayment);
				claimPayment.DepositNum=Deposits.Insert(new Deposit { Amount=68,DateDeposit=DateTime.Today });
				ClaimPayments.Update(claimPayment);
				string transRefNum=twoEras.Load(1,out _).TransRefNum;
				SaveCheckNum(claimPayment,transRefNum);
				Assert.AreEqual(X835Status.Finalized,GetStoredStatus(twoEras));
				DataCore.NonQ("UPDATE etrans835 SET Status="+POut.Int((int)X835Status.Unprocessed)+" WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[1]));
				SaveCheckNum(claimPayment,transRefNum);
				Assert.AreEqual(X835Status.Unprocessed,GetStoredStatus(twoEras),"The same number was saved again.");
			}
			finally {
				Prefs.UpdateBool(PrefName.ShowAutoDeposit,false);
			}
		}

		///<summary>A save that leaves the number as it is does not look for ERAs, and an ERA that is finalized stays as it is stored.</summary>
		[TestMethod]
		public void SameCheckNumber_AndFinalizedEra_AreLeftAlone() {
			ClaimPayment claimPayment=InsertPayment();
			TwoEras twoEras=CreateTypedInPayment(claimPayment);
			string transRefNum=twoEras.Load(1,out _).TransRefNum;
			SaveCheckNum(claimPayment,transRefNum);
			DataCore.NonQ("UPDATE etrans835 SET Status="+POut.Int((int)X835Status.Unprocessed)+" WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[1]));
			SaveCheckNum(claimPayment,transRefNum);
			Assert.AreEqual(X835Status.Unprocessed,GetStoredStatus(twoEras),"The same number was saved again.");
			SaveCheckNum(claimPayment,"SYNOTHER");
			DataCore.NonQ("UPDATE etrans835 SET Status="+POut.Int((int)X835Status.FinalizedSomeDetached)+" WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[1]));
			SaveCheckNum(claimPayment,transRefNum);
			Assert.AreEqual(X835Status.FinalizedSomeDetached,GetStoredStatus(twoEras));
		}

		///<summary>One check in two files: both ERAs, of two claims in one insurance payment. A file that cannot be read stops neither the save nor the other ERA.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void TwoErasWithTheSameNumber(bool isFirstUnreadable) {
			ClaimPayment claimPayment=InsertPayment();
			TwoEras first=CreateTypedInPayment(claimPayment);
			TwoEras second=CreateTypedInPayment(claimPayment);
			string transRefNum=first.Load(1,out _).TransRefNum;
			SetFile(second,"REPLACE(MessageText,'"+POut.String(second.Load(1,out _).TransRefNum)+"','"+POut.String(transRefNum)+"')");
			Assert.AreEqual(transRefNum,second.Load(1,out _).TransRefNum);
			Assert.AreEqual(X835Status.Unprocessed,GetStatusInList(second.Load(1,out _)));
			if(isFirstUnreadable) {
				SetFile(first,"''");
			}
			SaveCheckNum(claimPayment,transRefNum);
			Assert.AreEqual(transRefNum,ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).CheckNum);
			Assert.AreEqual(isFirstUnreadable ? X835Status.Unprocessed : X835Status.Finalized,GetStoredStatus(first));
			Assert.AreEqual(X835Status.Finalized,GetStoredStatus(second));
		}

		///<summary>The batch window: the payment has its number before it has claims.</summary>
		[TestMethod]
		public void ClaimsAttachedAfterTheNumber_SettleTheStoredStatus() {
			TwoEras twoEras=CreateTypedInPayment(null);
			ClaimPayment claimPayment=InsertPayment(twoEras.Load(1,out _).TransRefNum);
			Etrans835s.UpdateStatusesForPayment(claimPayment.ClaimPaymentNum,claimPayment.CheckNum);
			Assert.AreEqual(X835Status.Unprocessed,GetStoredStatus(twoEras),"No claim is in the payment yet.");
			ClaimProcs.AttachToPayment(twoEras.Claim.ClaimNum,claimPayment.ClaimPaymentNum,DateTime.Today,1);
			Etrans835s.UpdateStatusesForPayment(claimPayment.ClaimPaymentNum,claimPayment.CheckNum);
			Assert.AreEqual(X835Status.Finalized,GetStoredStatus(twoEras));
		}

		///<summary>What was settled by the number only is open again when the number, the claim or the payment goes: a finalized status would hide money that nobody entered.</summary>
		[TestMethod]
		[DataRow("another number")]
		[DataRow("no number")]
		[DataRow("detached")]
		[DataRow("deleted")]
		public void NumberThatIsGone_OpensTheEraAgain(string way) {
			ClaimPayment claimPayment=InsertPayment();
			TwoEras twoEras=CreateTypedInPayment(claimPayment);
			SaveCheckNum(claimPayment,twoEras.Load(1,out _).TransRefNum);
			Assert.AreEqual(X835Status.Finalized,GetStoredStatus(twoEras));
			claimPayment=ClaimPayments.GetOne(claimPayment.ClaimPaymentNum);
			switch(way) {
				case "detached":
					List<long> listClaimNums=new List<long> { twoEras.Claim.ClaimNum };
					ClaimProcs.DetachFromPayment(listClaimNums,claimPayment.ClaimPaymentNum);
					Etrans835s.UpdateStatusesForDetached(listClaimNums,claimPayment.CheckNum);
					break;
				case "deleted":
					ClaimPayments.Delete(claimPayment);
					break;
				default:
					SaveCheckNum(claimPayment,way=="no number" ? "" : "SYNOTHER");
					break;
			}
			Assert.AreEqual(X835Status.Unprocessed,GetStoredStatus(twoEras));
			Assert.AreEqual(X835Status.Unprocessed,GetStatusInList(twoEras.Load(1,out _)),"as when the window is closed");
		}

		///<summary>An ERA that was entered itself stays entered when its claim is detached; only its payment is not finalized any more.</summary>
		[TestMethod]
		public void PaymentOfAnEnteredEra_Deleted_IsNotFinalized() {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true);
			EraSameTimeDbTests.Post(twoEras,0);
			EraSameTimeDbTests.Post(twoEras,1);
			ClaimPayment claimPayment=InsertPayment(twoEras.Load(1,out _).TransRefNum);
			DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)+" WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			Assert.AreEqual(X835Status.Finalized,GetStatusInList(twoEras.Load(1,out _)));
			ClaimPayments.Delete(ClaimPayments.GetOne(claimPayment.ClaimPaymentNum));
			Assert.AreEqual(X835Status.NotFinalized,GetStoredStatus(twoEras));
		}

		///<summary>Finalize Payment in the ERA window, when the typed payment is in no insurance payment yet.</summary>
		[TestMethod]
		public void FinalizePayment_SettlesTheStoredStatus() {
			TwoEras twoEras=CreateTypedInPayment(null);
			Assert.IsTrue(Etranss.TryFinalizeBatchPayment(twoEras.Load(1,out _),new List<Claim> { Claims.GetClaim(twoEras.Claim.ClaimNum) },ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum),0));
			Assert.AreEqual(X835Status.Finalized,GetStoredStatus(twoEras));
		}

		///<summary>Batch once more: every row is on a payment, so another one would be empty.</summary>
		[TestMethod]
		public void FinalizePayment_OfAFinalizedEra_MakesNoEmptyPayment() {
			TwoEras twoEras=CreateTypedInPayment(null);
			List<Claim> listClaims=new List<Claim> { Claims.GetClaim(twoEras.Claim.ClaimNum) };
			Assert.IsFalse(Etranss.IsFinalizedAlready(ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum)));
			Assert.IsTrue(Etranss.TryFinalizeBatchPayment(twoEras.Load(1,out _),listClaims,ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum),0));
			string count=DataCore.GetScalar("SELECT COUNT(*) FROM claimpayment");
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum);
			Assert.IsTrue(Etranss.IsFinalizedAlready(listClaimProcs));
			Assert.IsFalse(Etranss.TryFinalizeBatchPayment(twoEras.Load(1,out _),listClaims,listClaimProcs,0));
			Assert.AreEqual(count,DataCore.GetScalar("SELECT COUNT(*) FROM claimpayment"));
			listClaimProcs[0].ClaimPaymentNum=0;//a payment was added since: it is still to be finalized
			Assert.IsFalse(Etranss.IsFinalizedAlready(listClaimProcs));
		}

		private static X835Status GetStatusInList(X835 x835) {
			Etrans835 etrans835=Etrans835s.GetByEtransNums(x835.EtransSource.EtransNum).FirstOrDefault()??new Etrans835 { EtransNum=x835.EtransSource.EtransNum };
			Etrans835s.Upsert(etrans835,x835);
			return Etrans835s.GetByEtransNums(x835.EtransSource.EtransNum).Single().Status;
		}

		///<summary>One row with the same amount says something only when it can hold the whole payment.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void AmountOfOneRow_CountsOnlyForTheOneProcedurePaid_OrAByTotalRow(bool hasProcNums) {
			Assert.IsFalse(IsEntered(CreateTyped(hasProcNums,20,0),1,out _),"20.00 for Z0120, the row of Z0220 has 20.00");
			Assert.IsTrue(IsEntered(CreateTyped(hasProcNums,0,20),1,out _),"20.00 for Z0220, its row has 20.00");
			Assert.IsFalse(IsEntered(CreateTyped(hasProcNums,28,20),1,out _),"48.00 for both, the row of Z0120 has 48.00");
			TwoEras twoEras=CreateTyped(hasProcNums,5,3);
			AddRow(twoEras,ClaimProcStatus.Received,-1,8);
			Assert.IsTrue(IsEntered(twoEras,1,out _),"8.00 for both, a By Total row has 8.00");
		}

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void CheckNumber_TellsThePayment_UnlessLessWasTyped(bool hasProcNums) {
			TwoEras twoEras=CreateTyped(hasProcNums,40,20);
			PutInCheck(twoEras,"");
			Assert.IsFalse(IsEntered(twoEras,1,out X835 x835));
			Assert.AreEqual("SYNCHK2N",x835.TransRefNum.Substring(0,8));
			PutInCheck(twoEras,"OTHER");
			Assert.IsFalse(IsEntered(twoEras,1,out _));
			PutInCheck(twoEras," "+x835.TransRefNum.ToLowerInvariant()+" ");
			Assert.IsTrue(IsEntered(twoEras,1,out _),"48.00 was typed where the ERA pays 40.00: nothing is missing.");
			//The ERA pays 80.00, of which 68.00 was typed: it counted as entered, and nobody was told of the 12.00.
			TwoEras twoErasLess=CreateTyped(hasProcNums,55,25);
			PutInCheck(twoErasLess,twoErasLess.Load(1,out _).TransRefNum);
			Assert.IsFalse(IsEntered(twoErasLess,1,out x835));
			Assert.AreEqual(X835Status.Unprocessed,x835.GetStatus());
			Assert.AreEqual(X835Status.Finalized,GetStatusForDelete(twoErasLess,1),"It may not be deleted: it is the paper of that payment.");
			AddRow(twoErasLess,ClaimProcStatus.Supplemental,0,12);
			//On the day on which the ERA came: lines without a procedure number are compared with supplemental rows alone then (HasPreviousSupplemental), and the sum says that nothing is missing.
			Assert.IsTrue(IsEntered(twoErasLess,1,out _),"The rest was entered in the claim.");
			Assert.IsFalse(EraPaymentLookups.IsSameCheckNum("",""));
			Assert.IsFalse(EraPaymentLookups.IsSameCheckNum(" "," "));
			Assert.IsTrue(EraPaymentLookups.IsSameCheckNum("1234567890123456789012345","123456789012345678901234567890"),"An insurance payment holds 25 characters.");
			Assert.IsFalse(EraPaymentLookups.IsSameCheckNum("12345","123456"));
		}

		///<summary>The claim, of 48.00 for Z0120 and 20.00 for Z0220, comes back in two CLP loops, one for each procedure. paidLoops: what the payer pays in them.</summary>
		private static TwoEras CreateTwoLoops(bool hasProcNums,params decimal[] paidLoops) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,hasProcNums,paidLoops[0],paidLoops[1]);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			string text=GetFile(twoEras);
			int indexClp=text.IndexOf("CLP*",StringComparison.Ordinal);
			int indexSvcFirst=text.IndexOf("SVC*",StringComparison.Ordinal);
			int indexSvcSecond=text.IndexOf("SVC*",indexSvcFirst+1,StringComparison.Ordinal);
			string clp=text.Substring(indexClp,indexSvcFirst-indexClp);
			string GetClp(int i) => System.Text.RegularExpressions.Regex.Replace(clp,@"^(CLP\*[^*]*\*[^*]*\*)[^*]*\*[^*]*",x => x.Groups[1].Value+(i==0 ? "60" : "40")
				+"*"+paidLoops[i].ToString("0.##",System.Globalization.CultureInfo.InvariantCulture));
			text=text.Substring(0,indexClp)+GetClp(0)+text.Substring(indexSvcFirst,indexSvcSecond-indexSvcFirst)+GetClp(1)+text.Substring(indexSvcSecond);
			SetFile(twoEras,"'"+POut.String(text)+"'");
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[1]));
			X835 x835=twoEras.Load(1,out _);
			Assert.AreEqual(2,x835.ListClaimsPaid.Count);
			CollectionAssert.AreEqual(paidLoops,x835.ListClaimsPaid.Select(x => x.InsPaid).ToArray());
			Assert.IsTrue(x835.ListClaimsPaid.All(x => x.IsSplitClaim && x.ListProcs.Count==1));
			return twoEras;
		}

		private static string GetFile(TwoEras twoEras) {
			return EtransMessageTexts.GetMessageText(Etranss.GetEtrans(twoEras.ArrayEtransNums[1]).EtransMessageTextNum).Replace("\r","").Replace("\n","");
		}

		private static void Attach(TwoEras twoEras,long claimNum,int loop) {
			X835 x835=twoEras.Load(1,out _);
			Claims.InsertEraSplitAttach(claimNum,x835.EtransSource.EtransNum,x835.ListClaimsPaid[loop].ClpSegmentIndex);
		}

		private static Claim SplitOff(TwoEras twoEras,int proc) {
			return Claims.InsertSplitClaim(Claims.GetClaim(twoEras.Claim.ClaimNum),
				ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum).FindAll(x => x.ProcNum==twoEras.ListProcs[proc].ProcNum));
		}

		///<summary>IsProcessed and MayBeProcessed of each CLP loop.</summary>
		private static string SayLoops(TwoEras twoEras) {
			X835 x835=twoEras.Load(1,out _);
			x835.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
			return string.Join(", ",x835.ListClaimsPaid.Select(x => (x.IsProcessed(listClaimProcs,listAttaches) ? "entered" : "missing")
				+(x.MayBeProcessed(listClaimProcs,listAttaches) ? "" : " for certain")));
		}

		///<summary>The payment typed by hand on two claims: one procedure was split off in the ERA payment window of either loop, or the second loop is attached to a claim of its own. The loops are
		///entered together, so the money of both is compared with the rows on the claims of both.</summary>
		[TestMethod]
		[DataRow("Z0120 split off from the second loop",true)]
		[DataRow("Z0120 split off from the second loop",false)]
		[DataRow("Z0220 split off from the second loop",true)]
		[DataRow("Z0220 split off from the second loop",false)]
		[DataRow("Z0220 split off from the first loop",true)]
		[DataRow("Z0220 split off from the first loop",false)]
		[DataRow("second loop on another claim",true)]
		[DataRow("second loop on another claim",false)]
		public void ClaimInTwoLoops_TypedOnTwoClaims(string way,bool hasProcNums) {
			foreach(bool isTypedAmount in new[] { true,false }) {
				TwoEras twoEras=CreateTwoLoops(hasProcNums,isTypedAmount ? 48 : 30,20);
				Attach(twoEras,twoEras.Claim.ClaimNum,0);
				if(way!="second loop on another claim") {
					Attach(twoEras,twoEras.Claim.ClaimNum,1);
				}
				Claim claimSplit=SplitOff(twoEras,way.StartsWith("Z0120",StringComparison.Ordinal) ? 0 : 1);
				Attach(twoEras,claimSplit.ClaimNum,way.EndsWith("first loop",StringComparison.Ordinal) ? 0 : 1);
				foreach(long claimNum in new[] { twoEras.Claim.ClaimNum,claimSplit.ClaimNum }) {
					foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(claimNum)) {
						bool isFirst=claimProc.ProcNum==twoEras.ListProcs[0].ProcNum;
						claimProc.Status=ClaimProcStatus.Received;
						claimProc.InsPayAmt=isFirst ? 48 : 20;
						claimProc.WriteOff=isFirst ? 12 : 20;
						ClaimProcs.Update(claimProc);
					}
				}
				Assert.AreEqual(isTypedAmount ? "entered, entered" : "missing, missing",SayLoops(twoEras),"typed amount: "+isTypedAmount);
			}
		}

		///<summary>The payer split the claim into two loops, for two procedures with the same code and fee. Only the second line has a number, that of the first procedure, which the line without one took.
		///</summary>
		[TestMethod]
		public void ClaimInTwoLoops_ALineWithoutANumber_IsNotForAProcedureThatAnotherNames() {
			TwoEras twoEras=CreateTwoLoops(true,48,20);
			DataCore.NonQ("UPDATE claimproc SET CodeSent='Z0120',FeeBilled=60 WHERE ProcNum="+POut.Long(twoEras.ListProcs[1].ProcNum));
			SetFile(twoEras,"'"+POut.String(GetFile(twoEras).Replace("REF*6R*p"+twoEras.ListProcs[0].ProcNum+"~","").Replace("REF*6R*p"+twoEras.ListProcs[1].ProcNum+"~","REF*6R*p"+twoEras.ListProcs[0].ProcNum+"~")
				.Replace("Z0220*40*20","Z0120*60*20"))+"'");
			Attach(twoEras,twoEras.Claim.ClaimNum,0);
			Attach(twoEras,twoEras.Claim.ClaimNum,1);
			EraAutomationResult result=AutoProcess(twoEras,false);
			Assert.AreEqual(1,result.CountClaimsProcessed,string.Join("\r\n",result.ListClaimErrors));
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum);
			Assert.AreEqual(20,listClaimProcs.Single(x => x.ProcNum==twoEras.ListProcs[0].ProcNum).InsPayAmt,0.001);
			Assert.AreEqual(48,listClaimProcs.Single(x => x.ProcNum==twoEras.ListProcs[1].ProcNum).InsPayAmt,0.001);
		}

		///<summary>The rows of the ERA payment window for the second ERA, and which lines have none.</summary>
		private static string GetWindowRows(TwoEras twoEras,out List<ClaimProc> listClaimProcs) {
			X835 x835=twoEras.Load(1,out _);
			listClaimProcs=ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum);
			List<EraLineWithoutRow> listEraLinesWithoutRow=new List<EraLineWithoutRow>();
			Etranss.TryImportEraClaimData(x835,x835.ListClaimsPaid[0],Claims.GetClaim(twoEras.Claim.ClaimNum),twoEras.Patient,false,listClaimProcs,0,listEraLinesWithoutRow:listEraLinesWithoutRow);
			return string.Join(", ",listClaimProcs.OrderBy(x => x.ProcNum).ThenBy(x => x.Status).Select(x => (x.ProcNum==0 ? "total" : x.ProcNum==twoEras.ListProcs[0].ProcNum ? "first" : "second")
					+" "+x.Status+" "+x.InsPayAmt.ToString("0")))
				+string.Concat(listEraLinesWithoutRow.Select(x => " | "+x.ProcCode+" "+x.Fee.ToString("0")+" "+x.InsPaid.ToString("0")+" "+x.Why));
		}

		private static void MakeAlike(TwoEras twoEras) {
			DataCore.NonQ("UPDATE claimproc SET CodeSent='Z0120',FeeBilled=60 WHERE ProcNum="+POut.Long(twoEras.ListProcs[1].ProcNum));
		}

		private static void ReceiveFirst(TwoEras twoEras,double paid) {
			DataCore.NonQ("UPDATE claimproc SET Status="+POut.Int((int)ClaimProcStatus.Received)+",InsPayAmt="+POut.Double(paid)+",WriteOff=12 WHERE ProcNum="+POut.Long(twoEras.ListProcs[0].ProcNum));
		}

		///<summary>Two procedures alike. The first one's payment of 48.00 was typed, the second one waits, and the ERA's line has the number of the first. The window opened with the line's payment on
		///the second, and automatic processing posted it there.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void LineOfAProcedureReceivedAlready_IsNotPutOnTheLikeOneThatWaits(bool hasBothLines) {
			Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.FullyAutomatic);
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,48,20);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			MakeAlike(twoEras);
			ReceiveFirst(twoEras,48);
			if(hasBothLines) {
				SetFile(twoEras,"REPLACE(MessageText,'Z0220*40*20','Z0120*60*20')");
			}
			else {
				CutToFirstLine(twoEras,48);
			}
			string before=GetRows(twoEras);
			foreach(bool isFullyAutomatic in new[] { false,true }) {
				Assert.AreEqual(0,AutoProcess(twoEras,isFullyAutomatic).CountClaimsProcessed);
				Assert.AreEqual(before,GetRows(twoEras));
			}
			Assert.AreEqual("first Received 48, second Received "+(hasBothLines ? "20" : "0")+" | Z0120 60 48 Received",GetWindowRows(twoEras,out _));
		}

		///<summary>The line has the number of the procedure that was split off, in the payment window of this ERA or of the earlier one. With the number of the procedure on the claim, a further
		///payment is a supplemental one, as before.</summary>
		[TestMethod]
		[DataRow(true,true)]
		[DataRow(true,false)]
		[DataRow(false,true)]
		public void LineOfAProcedureSplitOff_IsNotPutOnTheLikeOneOfTheClaim(bool isSupplemental,bool isSplitInThisEra) {
			TwoEras twoEras=CreateSameCodeSplitOff(5,isSupplemental,isSplitInThisEra,out _,hasProcNums:true);
			string file=GetFile(twoEras);
			SetFile(twoEras,"'"+POut.String(file.Replace("REF*6R*p"+twoEras.ListProcs[0].ProcNum,"REF*6R*p"+twoEras.ListProcs[1].ProcNum))+"'");
			Assert.AreEqual((isSupplemental ? "first Received 48, first Supplemental 0" : "first Received 0")+" | Z0120 60 5 OnSplitOffClaim",GetWindowRows(twoEras,out _));
			if(isSupplemental) {
				DataCore.NonQ("DELETE FROM claimproc WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum)+" AND Status="+POut.Int((int)ClaimProcStatus.Supplemental));//as the window's Cancel
			}
			SetFile(twoEras,"'"+POut.String(file)+"'");
			Assert.AreEqual(isSupplemental ? "first Received 48, first Supplemental 5" : "first Received 5",GetWindowRows(twoEras,out _));
		}

		///<summary>A line without a number fits a procedure on the claim and one that was split off, or only the latter. Or nothing.</summary>
		[TestMethod]
		public void LineWithoutANumber_SaysWhyItHasNoRow() {
			TwoEras twoEras=CreateSameCodeSplitOff(48,false,true,out _);
			Assert.AreEqual("first Received 0 | Z0120 60 48 Unclear",GetWindowRows(twoEras,out _));
			DataCore.NonQ("UPDATE claimproc SET CodeSent='Z0999' WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			Assert.AreEqual("first Received 0 | Z0120 60 48 OnSplitOffClaim",GetWindowRows(twoEras,out _));
			twoEras=EraSameTimeDbTests.Create(false,false,48,20);
			DataCore.NonQ("UPDATE claimproc SET CodeSent='Z0999' WHERE ProcNum="+POut.Long(twoEras.ListProcs[1].ProcNum));
			Assert.AreEqual("total Received 20, first Received 48, second Received 0 | Z0220 40 20 NoProcedure",GetWindowRows(twoEras,out _));
		}

		///<summary>The payer split the claim into two loops. The first procedure's 30.00 was typed: the line's 48.00 was put in its place.</summary>
		[TestMethod]
		public void ClaimInTwoLoops_AProcedureReceivedAlready_KeepsItsPayment() {
			TwoEras twoEras=CreateTwoLoops(true,48,20);
			Attach(twoEras,twoEras.Claim.ClaimNum,0);
			Attach(twoEras,twoEras.Claim.ClaimNum,1);
			ReceiveFirst(twoEras,30);
			Assert.AreEqual("first Received 30, second Received 20 | Z0120 60 48 Received",GetWindowRows(twoEras,out _));
		}

		///<summary>The payer split the claim into two loops and paid one procedure in two lines. Its row was counted twice and lost the payment, which became a total payment.</summary>
		[TestMethod]
		public void ClaimInTwoLoops_TwoLinesOfOneProcedure_AreAddedUpInItsRow() {
			TwoEras twoEras=CreateTwoLoops(true,48,20);
			string file=GetFile(twoEras);
			int start=file.IndexOf("SVC*",StringComparison.Ordinal);
			string line=file.Substring(start,file.IndexOf("CLP*",start,StringComparison.Ordinal)-start);
			Assert.IsTrue(line.Contains("Z0120*60*48") && line.Contains("CAS*CO*45*12~"),line);
			SetFile(twoEras,"'"+POut.String(file.Replace(line,line.Replace("Z0120*60*48","Z0120*30*23").Replace("CAS*CO*45*12~","CAS*CO*45*6~CAS*PR*1*1~")
				+line.Replace("Z0120*60*48","Z0120*30*25").Replace("CAS*CO*45*12~","CAS*CO*45*3~CAS*PR*1*2~")))+"'");
			Attach(twoEras,twoEras.Claim.ClaimNum,0);
			Attach(twoEras,twoEras.Claim.ClaimNum,1);
			Assert.AreEqual("first Received 48, second Received 20",GetWindowRows(twoEras,out List<ClaimProc> listClaimProcs).Replace("total Received 0, ",""));
			ClaimProc claimProc=listClaimProcs.Single(x => x.ProcNum==twoEras.ListProcs[0].ProcNum);
			Assert.AreEqual("3, 51",claimProc.DedApplied+", "+claimProc.AllowedOverride);
			Assert.AreEqual("45,1",claimProc.ClaimAdjReasonCodes);
			string[] arrayRemarks=claimProc.Remarks.Split(new[] { "\r\n" },StringSplitOptions.None);
			Assert.AreEqual(2,arrayRemarks.Length,"Each once: "+claimProc.Remarks);
			CollectionAssert.AllItemsAreUnique(arrayRemarks);
		}

		///<summary>The window names three lines and counts the others.</summary>
		[TestMethod]
		public void TheWindowsText_NamesThreeLines() {
			EraLineWithoutRow make(int fee) => new EraLineWithoutRow { ProcCode="Z0120",Fee=fee,InsPaid=10,Why=EnumEraLineWithoutRow.NoProcedure };
			Assert.AreEqual("",EraLinesWithoutRow.GetText("",new List<EraLineWithoutRow>(),10,0,0));
			string[] arrayLines=EraLinesWithoutRow.GetText("",Enumerable.Range(1,5).Select(make).ToList(),70,20,40).Split(new[] { "\r\n" },StringSplitOptions.None);
			Assert.AreEqual(5,arrayLines.Length);
			Assert.AreEqual("Not in a procedure's row: Z0120, fee 3.00, paid 10.00. Reason: no procedure of this claim fits it.",arrayLines[2]);
			Assert.AreEqual("And 2 more, marked in the list of the ERA's procedures above.",arrayLines[3]);
			Assert.AreEqual("The ERA paid 70.00 on the claim. Entered below from this ERA: 60.00, of it 40.00 in the Total Payment row. 10.00 of this ERA is not entered yet: check where it belongs.",arrayLines[4]);
		}

		///<summary>The earlier ERA is attached to the claim, which was received by it, and not to the claim that was split off. The received rows of the first are the earlier ERA's payment, those of
		///the other are this one's.</summary>
		[TestMethod]
		[DataRow("both",5,"entered, entered","entered, entered")]
		[DataRow("the 5.00 missing",5,"missing, missing","missing for certain, missing")]
		[DataRow("the 20.00 missing",5,"missing, missing for certain","missing, missing for certain")]
		[DataRow("the earlier payment again, missing",48,"missing, missing","missing, missing")]//the sum is there, and it may be the earlier ERA's: staff look
		public void ClaimInTwoLoops_EarlierEraOfOneOfTheClaims(string way,int paidFirst,string expected,string expectedCodesOnly) {
			foreach(bool hasProcNums in new[] { true,false }) {
				TwoEras twoEras=CreateTwoLoops(hasProcNums,paidFirst,20);
				Attach(twoEras,twoEras.Claim.ClaimNum,0);
				Claim claimSplit=SplitOff(twoEras,1);
				Attach(twoEras,claimSplit.ClaimNum,1);
				AttachEarlierEra(twoEras,twoEras.Claim.ClaimNum);
				Receive(twoEras.Claim.ClaimNum,48,12);
				if(way!="the 20.00 missing") {
					Receive(claimSplit.ClaimNum,20,20);
				}
				if(way=="both" || way=="the 20.00 missing") {
					AddRow(twoEras,ClaimProcStatus.Supplemental,0,5);
				}
				//With codes only, a loop whose claim has an earlier ERA is matched to supplemental rows alone.
				Assert.AreEqual(hasProcNums ? expected : expectedCodesOnly,SayLoops(twoEras),"procedure numbers: "+hasProcNums);
			}
		}

		///<summary>The ERA pays 3.00 and 2.00 in two lines of one procedure, on a claim that has an earlier ERA and another supplemental payment. The other procedure was split off in the payment window of
		///this ERA or of the earlier one and has its 20.00, in the same insurance payment as the 3.00 and 2.00 or in another one.</summary>
		[TestMethod]
		[DataRow(true,true)]
		[DataRow(true,false)]
		[DataRow(false,true)]
		[DataRow(false,false)]
		public void SupplementalPayment_BesideAReceivedRowOnAClaimSplitOff(bool isSplitInThisEra,bool isSamePayment) {
			foreach(bool isTyped in new[] { true,false }) {
				TwoEras twoEras=EraSameTimeDbTests.Create(false,true,3,2);
				SetFile(twoEras,"REPLACE(REPLACE(MessageText,'Z0220','Z0120'),'REF*6R*p"+POut.Long(twoEras.ListProcs[1].ProcNum)+"','REF*6R*p"+POut.Long(twoEras.ListProcs[0].ProcNum)+"')");
				Assert.IsTrue(twoEras.Load(1,out _).ListClaimsPaid[0].ListProcs.All(x => x.ProcNum==twoEras.ListProcs[0].ProcNum));
				Claim claimSplit=SplitOff(twoEras,1);
				if(isSplitInThisEra) {
					Attach(twoEras,claimSplit.ClaimNum,0);
				}
				else {
					AttachEarlierEra(twoEras,claimSplit.ClaimNum);
				}
				Receive(twoEras.Claim.ClaimNum,48,12);
				Receive(claimSplit.ClaimNum,20,20);
				AddRow(twoEras,ClaimProcStatus.Supplemental,0,7);
				DataCore.NonQ("UPDATE claimproc SET WriteOff=1 WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum)+" AND InsPayAmt=7");//a payment that was entered, whichever line it is matched to
				PutInCheck(twoEras,"OTHER");
				if(isTyped) {
					AddRow(twoEras,ClaimProcStatus.Supplemental,0,3);
					AddRow(twoEras,ClaimProcStatus.Supplemental,0,2);
				}
				long claimPaymentNum=ClaimPayments.Insert(new ClaimPayment { CheckNum="",CheckAmt=25,CheckDate=DateTime.Today });
				DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum="+POut.Long(claimPaymentNum)+" WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum)+" AND InsPayAmt IN (2,3)");
				if(!isSamePayment) {
					claimPaymentNum=ClaimPayments.Insert(new ClaimPayment { CheckNum="THIRD",CheckAmt=20,CheckDate=DateTime.Today });
				}
				DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum="+POut.Long(claimPaymentNum)+" WHERE ClaimNum="+POut.Long(claimSplit.ClaimNum));
				Assert.AreEqual(isTyped ? "entered" : "missing",SayLoops(twoEras),"typed: "+isTyped);
			}
		}

		///<summary>A claim that was split off in the ERA payment window is new, so an earlier ERA of the original claim did not pay it; one that is attached to it did.</summary>
		[TestMethod]
		public void SplitOffClaim_HasNoEarlierEraButItsOwn() {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,5,20);
			Claim claimSplit=SplitOff(twoEras,1);
			Attach(twoEras,claimSplit.ClaimNum,0);
			Receive(twoEras.Claim.ClaimNum,48,12);
			Receive(claimSplit.ClaimNum,20,20);
			Assert.AreEqual("missing",SayLoops(twoEras),"The 5.00 are in no row.");
			AddRow(twoEras,ClaimProcStatus.Supplemental,0,5);
			Assert.AreEqual("entered",SayLoops(twoEras));
			AttachEarlierEra(twoEras,claimSplit.ClaimNum);
			Assert.AreEqual("missing",SayLoops(twoEras),"The 20.00 are the earlier ERA's.");
		}

		///<summary>Only the claim that was split off has an earlier ERA, which paid its 20.00: those of this ERA are in no row, though 5.00 and 20.00 are what it pays.</summary>
		[TestMethod]
		public void SplitOffClaim_PaidByAnEarlierEra() {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,5,20);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			Claim claimSplit=SplitOff(twoEras,1);
			Attach(twoEras,claimSplit.ClaimNum,0);
			Receive(twoEras.Claim.ClaimNum,5,12);
			Receive(claimSplit.ClaimNum,20,20);
			Assert.AreEqual("entered",SayLoops(twoEras));
			AttachEarlierEra(twoEras,claimSplit.ClaimNum);
			Assert.AreEqual("missing",SayLoops(twoEras));
			//With its link they are the earlier ERA's for certain.
			DataCore.NonQ("UPDATE claimproc SET Etrans835AttachNum=(SELECT Etrans835AttachNum FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0])
				+" AND ClaimNum="+POut.Long(claimSplit.ClaimNum)+") WHERE ClaimNum="+POut.Long(claimSplit.ClaimNum));
			StringAssert.StartsWith(SayLoops(twoEras),"missing");
		}

		///<summary>The same where the claim's own 5.00 have this ERA's check number: that says nothing of the 20.00 on the claim that was split off, whatever their write-offs.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void SplitOffClaim_PaidByAnEarlierEra_BesideThisErasCheckNumber(bool hasWriteOffs) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,5,20);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			Claim claimSplit=SplitOff(twoEras,1);
			Attach(twoEras,claimSplit.ClaimNum,0);
			Receive(twoEras.Claim.ClaimNum,5,hasWriteOffs ? 12 : 0);
			Receive(claimSplit.ClaimNum,20,hasWriteOffs ? 20 : 0);
			PutInCheck(twoEras,twoEras.Load(1,out _).TransRefNum);//the claim's own row alone
			decimal GetOnNoClaim() {
				X835 x835=twoEras.Load(1,out List<Etrans835Attach> listAttaches);
				return EraTypedBefore.ReadOnNoClaim(x835,x835.ListClaimsPaid,listAttaches).Values.SingleOrDefault();
			}
			Assert.AreEqual("entered",SayLoops(twoEras));
			Assert.AreEqual(0m,GetOnNoClaim());
			AttachEarlierEra(twoEras,claimSplit.ClaimNum);
			Assert.AreEqual("missing",SayLoops(twoEras));
			Assert.AreEqual(20m,GetOnNoClaim());
		}

		///<summary>The other way round: the claim was split off in the earlier ERA's payment window, and its 20.00 were entered from the later ERA, which is matched with that claim alone. They are not the earlier ERA's, which pays 48.00 and
		///20.00. Typed there, without another ERA, they are.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void SplitOffClaim_EnteredFromTheLaterEra_IsNotInTheEarlierOnesSum(bool hasWriteOffs) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,0,20);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[1]));
			Claim claimSplit=SplitOff(twoEras,1);
			AttachEarlierEra(twoEras,claimSplit.ClaimNum);
			Receive(twoEras.Claim.ClaimNum,48,hasWriteOffs ? 12 : 0);
			Receive(claimSplit.ClaimNum,20,hasWriteOffs ? 20 : 0);
			bool IsEarlierEntered() {
				X835 x835=twoEras.Load(0,out _);
				x835.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
				return x835.ListClaimsPaid[0].IsProcessed(listClaimProcs,listAttaches);
			}
			Assert.IsTrue(IsEarlierEntered());
			Attach(twoEras,claimSplit.ClaimNum,0);
			DataCore.NonQ("UPDATE claimproc SET Etrans835AttachNum=(SELECT Etrans835AttachNum FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[1])
				+" AND ClaimNum="+POut.Long(claimSplit.ClaimNum)+") WHERE ClaimNum="+POut.Long(claimSplit.ClaimNum));
			Assert.IsFalse(IsEarlierEntered());
		}

		///<summary>An ERA that came later is matched with the claim that was split off, and nobody entered it. The 20.00 there were typed before and are this ERA's, unless a part has this ERA's check number: then the rest is not in them. The
		///later ERA, which pays 20.00 on that claim, never counts as entered by them: staff are asked when they open it.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void SplitOffClaim_MatchedWithALaterEra(bool hasWriteOffs) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,0,20);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[1]));
			Claim claimSplit=SplitOff(twoEras,1);
			AttachEarlierEra(twoEras,claimSplit.ClaimNum);//split off in the earlier ERA's window, which is "this" one here
			Receive(twoEras.Claim.ClaimNum,48,hasWriteOffs ? 12 : 0);
			Receive(claimSplit.ClaimNum,20,hasWriteOffs ? 20 : 0);
			Attach(twoEras,claimSplit.ClaimNum,0);
			bool IsEraEntered(int era) {
				X835 x835=twoEras.Load(era,out _);
				if(era==1) {
					Assert.AreEqual(claimSplit.ClaimNum,x835.ListClaimsPaid[0].ClaimNum);
				}
				x835.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
				return x835.ListClaimsPaid[0].IsProcessed(listClaimProcs,listAttaches);
			}
			Assert.IsTrue(IsEraEntered(0));
			Assert.IsFalse(IsEraEntered(1),"The later ERA must not take them for its own.");
			PutInCheck(twoEras,twoEras.Load(0,out _).TransRefNum);//the 48.00 alone
			Assert.IsFalse(IsEraEntered(0));
			Assert.IsFalse(IsEraEntered(1));
		}

		///<summary>A row that was entered from the earlier ERA goes to a new claim with its link, as a split in Edit Claim does it, while that ERA stays matched with the old claim. The new claim is matched with the later ERA alone: its 20.00 are
		///not that one's. They are when both ERAs are the same payment received twice, and when the earlier ERA was deleted, as nothing says then whose they are.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void SplitOffClaim_ARowThatMovedWithItsLink_IsTheOtherErasStill(bool hasWriteOffs) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,0,20);
			Receive(twoEras.Claim.ClaimNum,48,hasWriteOffs ? 12 : 0);
			DataCore.NonQ("UPDATE claimproc SET InsPayAmt=20,WriteOff="+(hasWriteOffs ? "20" : "0")+" WHERE ProcNum="+POut.Long(twoEras.ListProcs[1].ProcNum));
			DataCore.NonQ("UPDATE claimproc SET Etrans835AttachNum=(SELECT Etrans835AttachNum FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0])
				+") WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			Claim claimSplit=SplitOff(twoEras,1);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[1]));
			Attach(twoEras,claimSplit.ClaimNum,0);
			ClaimProc claimProcMoved=ClaimProcs.RefreshForClaim(claimSplit.ClaimNum).Single();
			Assert.AreNotEqual(0L,claimProcMoved.Etrans835AttachNum,"The row took its link along.");
			X835 x835Later=null;
			bool IsLaterEntered() {
				x835Later=twoEras.Load(1,out _);
				x835Later.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
				Assert.AreEqual(claimSplit.ClaimNum,x835Later.ListClaimsPaid[0].ClaimNum);
				Assert.IsFalse(listAttaches.Any(x => x.Etrans835AttachNum==claimProcMoved.Etrans835AttachNum),"The match is not among those of the new claim.");
				return x835Later.ListClaimsPaid[0].IsProcessed(listClaimProcs,listAttaches);
			}
			Assert.IsFalse(IsLaterEntered());
			Etrans835s.Insert(new Etrans835 { EtransNum=twoEras.ArrayEtransNums[0],TransRefNum=x835Later.TransRefNum,PayerName=x835Later.PayerName,ControlId="",PaymentMethodCode="",PatientName="" });
			Assert.IsTrue(IsLaterEntered(),"The same payment received twice.");
			DataCore.NonQ("UPDATE etrans835 SET PayerName='ANOTHER PAYER' WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			Assert.IsFalse(IsLaterEntered());
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			Assert.IsTrue(IsLaterEntered(),"The earlier ERA was deleted.");
		}

		private static void AttachEarlierEra(TwoEras twoEras,long claimNum) {
			X835 x835=twoEras.Load(0,out _);
			Claims.InsertEraSplitAttach(claimNum,x835.EtransSource.EtransNum,x835.ListClaimsPaid[0].ClpSegmentIndex);
		}

		private static void Receive(long claimNum,double paid,double writeOff) {
			DataCore.NonQ("UPDATE claimproc SET Status="+POut.Int((int)ClaimProcStatus.Received)+",InsPayAmt="+POut.Double(paid)+",WriteOff="+POut.Double(writeOff)
				+" WHERE ClaimNum="+POut.Long(claimNum));
		}

		///<summary>The second loop's claim is not received: its procedure has no payment, so neither loop counts as entered by the rows of the other.</summary>
		[TestMethod]
		public void ClaimInTwoLoops_OneOfThemNotTyped() {
			TwoEras twoEras=CreateTwoLoops(true,48,20);
			Attach(twoEras,twoEras.Claim.ClaimNum,0);
			Claim claimSplit=SplitOff(twoEras,1);
			Attach(twoEras,claimSplit.ClaimNum,1);
			DataCore.NonQ("UPDATE claimproc SET Status="+POut.Int((int)ClaimProcStatus.Received)+",InsPayAmt=48,WriteOff=12 WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			Assert.AreEqual("missing, missing for certain",SayLoops(twoEras));
		}

		///<summary>The only procedure that the ERA pays was split off and waits on the new claim: no row holds the payment. An ERA that pays nothing is done with, as before.</summary>
		[TestMethod]
		public void OnlyARowThatWaits_IsNoPayment() {
			foreach(bool isPaid in new[] { true,false }) {
				TwoEras twoEras=CreateTwoLoops(true,isPaid ? 48 : 0,20);
				Attach(twoEras,twoEras.Claim.ClaimNum,0);
				X835 x835=twoEras.Load(1,out _);
				Etrans835Attaches.DetachEraClaim(x835.ListClaimsPaid[1]);
				Claim claimSplit=SplitOff(twoEras,0);
				Attach(twoEras,claimSplit.ClaimNum,0);
				Assert.IsTrue(ClaimProcs.RefreshForClaim(claimSplit.ClaimNum).All(x => x.Status==ClaimProcStatus.NotReceived));
				StringAssert.StartsWith(SayLoops(twoEras),isPaid ? "missing" : "entered");
			}
		}

		///<summary>The ERA's payment was typed and is in no insurance payment yet. Another payment of the claim, on a check with another number, does not finalize the ERA.</summary>
		[TestMethod]
		public void AnotherChecksPayment_DoesNotFinalizeTheEra() {
			TwoEras twoEras=CreateTyped(true,48,20);
			AddRow(twoEras,ClaimProcStatus.Supplemental,0,5);
			ClaimProc claimProcOther=ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum).Single(x => x.InsPayAmt==5);
			DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum="+POut.Long(InsertPayment("OTHER").ClaimPaymentNum)+" WHERE ClaimProcNum="+POut.Long(claimProcOther.ClaimProcNum));
			Assert.IsTrue(IsEntered(twoEras,1,out X835 x835),"68.00 was typed, and the ERA pays 68.00.");
			Assert.AreEqual(X835Status.NotFinalized,x835.GetStatus());
			DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum="+POut.Long(InsertPayment(x835.TransRefNum).ClaimPaymentNum)+" WHERE ClaimPaymentNum=0 AND ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			Assert.AreEqual(X835Status.Finalized,twoEras.Load(1,out _).GetStatus());
		}

		///<summary>An older ERA is matched with the claim and no row names it, as before the link. With the ERA's own check number the typed payment is this ERA's all the same, and without one staff look.</summary>
		[TestMethod]
		[DataRow(true,false)]
		[DataRow(true,true)]
		[DataRow(false,false)]
		[DataRow(false,true)]
		public void ItsOwnCheckNumber_CountsBesideAnOlderEra(bool hasProcNums,bool isWithoutWriteOffs) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,hasProcNums,48,20);
			EraSameTimeDbTests.TypeByHand(twoEras);
			if(isWithoutWriteOffs) {//and divided otherwise
				DataCore.NonQ("UPDATE claimproc SET WriteOff=0,InsPayAmt=34 WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			}
			Assert.IsFalse(IsEntered(twoEras,1,out X835 x835),"It may be the older ERA's payment.");
			PutInCheck(twoEras,x835.TransRefNum);
			Assert.IsTrue(IsEntered(twoEras,1,out _));
			PutInCheck(twoEras,"OTHER");
			Assert.IsFalse(IsEntered(twoEras,1,out _));
		}

		///<summary>The older ERA's file was not complete. It is no earlier payment while nothing was entered from it.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void AnOlderEraWhoseFileWasNotComplete_IsNoEarlierPayment(bool hasProcNums) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,hasProcNums,48,20);
			EraSameTimeDbTests.TypeByHand(twoEras);
			Assert.IsFalse(IsEntered(twoEras,1,out _),"It may be the older ERA's payment.");
			DataCore.NonQ("UPDATE etrans SET Note='Received twice. "+Etranss.NOTE_FILE_INCOMPLETE+"' WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			Assert.IsTrue(IsEntered(twoEras,1,out X835 x835));
			Assert.IsFalse(x835.ListClaimsPaid[0].GetIsSupplemental(Etrans835Attaches.GetForEtransNumOrClaimNums(false,twoEras.ArrayEtransNums[1],twoEras.Claim.ClaimNum),
				Hx835_ShortClaimProc.RefreshForClaims(new List<long> { twoEras.Claim.ClaimNum })));
			DataCore.NonQ("UPDATE claimproc SET Etrans835AttachNum=(SELECT Etrans835AttachNum FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0])
				+" AND ClaimNum="+POut.Long(twoEras.Claim.ClaimNum)+") WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			Assert.IsFalse(IsEntered(twoEras,1,out _),"Entered from the older one.");
		}

		///<summary>The same payment received twice stays entered.</summary>
		[TestMethod]
		public void EarlierEraWithTheSameCheck_IsTheSamePayment() {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,48,20);
			EraSameTimeDbTests.TypeByHand(twoEras);
			Assert.IsFalse(IsEntered(twoEras,1,out X835 x835),"another check");
			Etrans835s.Insert(new Etrans835 { EtransNum=twoEras.ArrayEtransNums[0],TransRefNum=x835.TransRefNum,PayerName=x835.PayerName,ControlId="",PaymentMethodCode="",PatientName="" });
			Assert.IsTrue(IsEntered(twoEras,1,out _));
		}

		///<summary>The record of the earlier ERA holds 60 characters of the payer's name.</summary>
		[TestMethod]
		public void EarlierEraWithTheSameCheck_LongNameOfThePayer() {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,48,20);
			EraSameTimeDbTests.TypeByHand(twoEras);
			string payerName="SYNTHETIC TEST PAYER "+new string('N',50);
			SetFile(twoEras,"REPLACE(MessageText,'SYNTHETIC TEST PAYER','"+payerName+"')");
			X835 x835=twoEras.Load(1,out _);
			Assert.AreEqual(payerName,x835.PayerName);
			Etrans835s.Insert(new Etrans835 { EtransNum=twoEras.ArrayEtransNums[0],TransRefNum=x835.TransRefNum,PayerName=payerName.Substring(0,60),ControlId="",PaymentMethodCode="",PatientName="" });
			Assert.IsTrue(IsEntered(twoEras,1,out _));
			DataCore.NonQ("UPDATE etrans835 SET PayerName='SYNTHETIC TEST PAYER' WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			Assert.IsFalse(IsEntered(twoEras,1,out _),"another payer");
		}

		[TestMethod]
		public void ZeroPayment_AndEntriesFromTheEra_StayAsTheyWere() {
			Assert.IsTrue(IsEntered(CreateTyped(true,0,0),1,out _));
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true);
			EraSameTimeDbTests.Post(twoEras,0);
			EraSameTimeDbTests.Post(twoEras,1);
			DataCore.NonQ("UPDATE claimproc SET InsPayAmt=InsPayAmt+1 WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));//corrected by hand afterwards
			Assert.IsTrue(IsEntered(twoEras,0,out _));
			Assert.IsTrue(IsEntered(twoEras,1,out _));
		}

		///<summary>An ERA of two years ago is asked as any other (the program was updated since), and nothing is posted for it: neither Auto Process nor the fully automatic processing enters
		///anything or makes an insurance payment, whether the payment in the claim is another one, an earlier ERA is attached, or the paid procedure waits, or has another payment, on a claim
		///that was split off. The same reason is given each time.</summary>
		[TestMethod]
		[DataRow("another payment")]
		[DataRow("an earlier ERA")]
		[DataRow("an earlier ERA of the same amount")]//its money, typed by hand and in no insurance payment, is not this ERA's
		[DataRow("a procedure that waits")]
		[DataRow("the only procedure waits, the claim is not received")]
		[DataRow("the only procedure has another payment, the claim is not received")]
		public void OldEra_IsNotEntered_AndPostsNothingByItself(string way) {
			DataCore.NonQ("INSERT INTO updatehistory (DateTimeUpdated,ProgramVersion,Signature) VALUES (NOW(),'0.6','')");
			try {
				Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.FullyAutomatic);
				foreach(bool hasProcNums in new[] { true,false }) {
					foreach(bool isFullyAutomatic in new[] { true,false }) {
						string text=way+", numbers "+hasProcNums+", fully automatic "+isFullyAutomatic;
						TwoEras twoEras;
						if(way.StartsWith("an earlier ERA",StringComparison.Ordinal)) {
							twoEras=way=="an earlier ERA" ? EraSameTimeDbTests.Create(false,hasProcNums,5,3) : EraSameTimeDbTests.Create(false,hasProcNums,48,20);
							EraSameTimeDbTests.TypeByHand(twoEras);
						}
						else {
							twoEras=CreateTyped(hasProcNums,48,way=="another payment" ? 3 : 20);
						}
						bool isOnlyOne=way.StartsWith("the only",StringComparison.Ordinal);
						if(isOnlyOne) {
							CutToFirstLine(twoEras,48);
						}
						if(isOnlyOne || way=="a procedure that waits") {
							Claim claimSplit=SplitOff(twoEras,0);
							Attach(twoEras,claimSplit.ClaimNum,0);
							string claimNums=POut.Long(claimSplit.ClaimNum)+(isOnlyOne ? ","+POut.Long(twoEras.Claim.ClaimNum) : "");
							DataCore.NonQ("UPDATE claimproc SET Status=0,InsPayAmt=0,WriteOff=0 WHERE ClaimNum IN ("+claimNums+")");
							DataCore.NonQ("UPDATE claim SET ClaimStatus='S',InsPayAmt=0,WriteOff=0 WHERE ClaimNum IN ("+claimNums+")");
							if(way.Contains("another payment",StringComparison.Ordinal)) {
								DataCore.NonQ("UPDATE claimproc SET Status=1,InsPayAmt=5 WHERE ClaimNum="+POut.Long(claimSplit.ClaimNum));
								DataCore.NonQ("UPDATE claim SET ClaimStatus='R',InsPayAmt=5 WHERE ClaimNum="+POut.Long(claimSplit.ClaimNum));
							}
						}
						DataCore.NonQ("UPDATE etrans SET DateTimeTrans=DateTimeTrans-INTERVAL 2 YEAR WHERE EtransNum IN ("+string.Join(",",twoEras.ArrayEtransNums)+")");
						X835 x835=twoEras.Load(1,out _);
						Assert.IsTrue(x835.EtransSource.DateTimeTrans<DateTime.Today.AddYears(-1));
						Assert.AreEqual(isOnlyOne ? 1 : 2,x835.ListClaimsPaid.Single().ListProcs.Count);
						string before=GetRows(twoEras);
						x835=twoEras.Load(1,out List<Etrans835Attach> listAttaches);
						EraAutomationResult result=Etranss.TryAutoProcessEraEob(x835,listAttaches,isFullyAutomatic);
						Assert.AreEqual(0,result.CountClaimsProcessed,text);
						Assert.IsFalse(result.IsPaymentFinalized,text);
						Assert.AreEqual(before,GetRows(twoEras),text);
						StringAssert.Contains(result.ListClaimErrors.Single(),way.StartsWith("the only procedure has",StringComparison.Ordinal) ? _reasonSplitOff : "A payment on the claim was not entered from an ERA",text);
						Assert.IsFalse(result.ListClaimErrors.Single().Contains("already marked received",StringComparison.Ordinal),text);
						Assert.AreEqual(X835Status.Unprocessed,twoEras.Load(1,out _).GetStatus(),text);
					}
				}
			}
			finally {
				DataCore.NonQ("DELETE FROM updatehistory WHERE ProgramVersion='0.6'");
			}
		}

		private const string _reasonSplitOff="A payment on a claim that was split off from this one was not entered from an ERA, and may already include this one. Check both claims.";

		///<summary>The second ERA has the line of the first procedure alone.</summary>
		private static void CutToFirstLine(TwoEras twoEras,int paid) {
			string file=GetFile(twoEras);
			int indexSvcSecond=file.LastIndexOf("SVC*",StringComparison.Ordinal);
			file=file.Substring(0,indexSvcSecond)+file.Substring(file.IndexOf("SE*",indexSvcSecond,StringComparison.Ordinal));
			file=System.Text.RegularExpressions.Regex.Replace(file,@"(CLP\*[^*]*\*[^*]*\*)[^*]*\*[^*]*",x => x.Groups[1].Value+"60*"+paid);
			SetFile(twoEras,"'"+POut.String(file)+"'");
		}

		///<summary>Both procedures have the same code and the same fee, and the second one was split off, in the payment window of the second ERA or of the first one. The second ERA has one line of
		///this code and fee, without a procedure number unless hasProcNums, so it fits the procedure that is left on the claim too. When it is a supplemental payment, that procedure was paid by the first ERA.</summary>
		private static TwoEras CreateSameCodeSplitOff(int paid,bool isSupplemental,bool isSplitInThisEra,out Claim claimSplit,bool hasProcNums=false) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,hasProcNums,paid,20);
			CutToFirstLine(twoEras,paid);
			DataCore.NonQ("UPDATE claimproc SET CodeSent='Z0120',FeeBilled=60 WHERE ProcNum="+POut.Long(twoEras.ListProcs[1].ProcNum));
			claimSplit=SplitOff(twoEras,1);
			if(isSplitInThisEra) {
				Attach(twoEras,claimSplit.ClaimNum,0);
			}
			else {
				AttachEarlierEra(twoEras,claimSplit.ClaimNum);
			}
			if(isSupplemental) {
				Receive(twoEras.Claim.ClaimNum,48,12);
				DataCore.NonQ("UPDATE claimproc SET Etrans835AttachNum=(SELECT Etrans835AttachNum FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0])
					+" AND ClaimNum="+POut.Long(twoEras.Claim.ClaimNum)+") WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
				DataCore.NonQ("UPDATE claim SET ClaimStatus='R',InsPayAmt=48,WriteOff=12 WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			}
			else {
				DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			}
			return twoEras;
		}

		private static void ReceiveClaim(Claim claim,double paid) {
			Receive(claim.ClaimNum,paid,0);
			DataCore.NonQ("UPDATE claim SET ClaimStatus='R',InsPayAmt="+POut.Double(paid)+" WHERE ClaimNum="+POut.Long(claim.ClaimNum));
		}

		private static EraAutomationResult AutoProcess(TwoEras twoEras,bool isFullyAutomatic) {
			X835 x835=twoEras.Load(1,out List<Etrans835Attach> listAttaches);
			return Etranss.TryAutoProcessEraEob(x835,listAttaches,isFullyAutomatic);
		}

		///<summary>The payment was typed on the claim that was split off, with the ERA's amount or with another one. The ERA was posted once more, to the procedure that is left on the claim.</summary>
		[TestMethod]
		[DataRow(false,true,48,false)]
		[DataRow(false,true,48,true)]
		[DataRow(false,true,40,false)]
		[DataRow(false,true,40,true)]
		[DataRow(true,true,48,false)]
		[DataRow(true,true,48,true)]
		[DataRow(true,true,40,false)]
		[DataRow(true,true,40,true)]
		[DataRow(true,false,48,false)]
		[DataRow(true,false,48,true)]
		[DataRow(true,false,40,false)]
		[DataRow(true,false,40,true)]
		public void PaymentTypedOnTheClaimSplitOff_IsNotPostedAgain(bool isSupplemental,bool isSplitInThisEra,int typed,bool isFullyAutomatic) {
			Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.FullyAutomatic);
			TwoEras twoEras=CreateSameCodeSplitOff(48,isSupplemental,isSplitInThisEra,out Claim claimSplit);
			ReceiveClaim(claimSplit,typed);
			string before=GetRows(twoEras);
			EraAutomationResult result=AutoProcess(twoEras,isFullyAutomatic);
			Assert.AreEqual(before,GetRows(twoEras));
			Assert.AreEqual(0,result.CountClaimsProcessed);
			Assert.AreEqual(0,result.CountClaimsAlreadyProcessed);
			Assert.IsFalse(result.IsPaymentFinalized);
			StringAssert.Contains(result.ListClaimErrors.Single(),_reasonSplitOff);
			Assert.AreEqual(1,result.ListClaimErrors.Single().Split("may already include").Length-1,"One reason is enough.");
			//With 48.00 typed beside the earlier ERA's own rows, the sum is this ERA's payment: it counts as entered, and staff finalize it.
			Assert.AreEqual(isSupplemental && isSplitInThisEra && typed==48 ? X835Status.NotFinalized : X835Status.Unprocessed,twoEras.Load(1,out _).GetStatus());
		}

		private const string _reasonLine="The payment may be for a procedure that is on a claim that was split off from this one. Check both claims, and enter the payment from the ERA by hand on the one that it is for.";

		///<summary>The payment of another ERA, of 48.00.</summary>
		private static void ReceiveClaimFromEra(Claim claim) {
			ReceiveClaim(claim,48);
			DataCore.NonQ("UPDATE claimproc INNER JOIN etrans835attach ON etrans835attach.ClaimNum=claimproc.ClaimNum SET claimproc.Etrans835AttachNum=etrans835attach.Etrans835AttachNum "
				+"WHERE claimproc.ClaimNum="+POut.Long(claim.ClaimNum));
		}

		///<summary>What was entered from an ERA on the claim that was split off is known, and a claim that was split off and waits has no payment. With the number of the procedure that is left on the
		///claim the ERA's line is certain, and neither holds it back.</summary>
		[TestMethod]
		[DataRow(false,false)]
		[DataRow(false,true)]
		[DataRow(true,false)]
		[DataRow(true,true)]
		public void LineWithTheNumberOfTheClaimsProcedure_IsPosted(bool isSplitOffPaid,bool isFullyAutomatic) {
			Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.FullyAutomatic);
			TwoEras twoEras=CreateSameCodeSplitOff(5,true,false,out Claim claimSplit,hasProcNums:true);
			if(isSplitOffPaid) {
				ReceiveClaimFromEra(claimSplit);
			}
			EraAutomationResult result=AutoProcess(twoEras,isFullyAutomatic);
			Assert.AreEqual(1,result.CountClaimsProcessed,string.Join("\r\n",result.ListClaimErrors));
			Assert.AreEqual(53,Claims.GetClaim(twoEras.Claim.ClaimNum).InsPayAmt,0.001);
			Assert.AreEqual(isSplitOffPaid ? 48 : 0,Claims.GetClaim(claimSplit.ClaimNum).InsPayAmt,0.001);
		}

		///<summary>A further payment whose line has the code and the fee of both procedures and no number, or the number of the one that was split off. It was posted to the procedure that is left on the
		///claim, although it may be, or is, for the other claim.</summary>
		[TestMethod]
		[DataRow(false,false,true)]
		[DataRow(false,false,false)]
		[DataRow(false,true,false)]
		[DataRow(true,false,true)]
		[DataRow(true,false,false)]
		[DataRow(true,true,false)]
		public void LineThatMayBeForTheClaimSplitOff_IsLeftToStaff(bool hasNumberOfSplitOff,bool isSplitOffPaid,bool isSplitInThisEra) {
			Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.FullyAutomatic);
			foreach(bool isFullyAutomatic in new[] { false,true }) {
				TwoEras twoEras=CreateSameCodeSplitOff(5,true,isSplitInThisEra,out Claim claimSplit,hasNumberOfSplitOff);
				if(hasNumberOfSplitOff) {
					SetFile(twoEras,"REPLACE(MessageText,'REF*6R*p"+POut.Long(twoEras.ListProcs[0].ProcNum)+"','REF*6R*p"+POut.Long(twoEras.ListProcs[1].ProcNum)+"')");
					Assert.AreEqual(twoEras.ListProcs[1].ProcNum,twoEras.Load(1,out _).ListClaimsPaid.Single().ListProcs.Single().ProcNum);
				}
				if(isSplitOffPaid) {
					ReceiveClaimFromEra(claimSplit);
				}
				string before=GetRows(twoEras);
				EraAutomationResult result=AutoProcess(twoEras,isFullyAutomatic);
				Assert.AreEqual(before,GetRows(twoEras));
				Assert.AreEqual("0, 0",result.CountClaimsProcessed+", "+result.CountClaimsAlreadyProcessed);
				Assert.IsFalse(result.IsPaymentFinalized);
				StringAssert.Contains(result.ListClaimErrors.Single(),_reasonLine);
			}
		}

		///<summary>A reversal of the first payment, with the fee and the amounts below zero.</summary>
		[TestMethod]
		public void Reversal_ThatMayBeForTheClaimSplitOff_IsLeftToStaff() {
			TwoEras twoEras=CreateSameCodeSplitOff(48,true,false,out Claim claimSplit);
			ReceiveClaimFromEra(claimSplit);
			string file=GetFile(twoEras);
			file=System.Text.RegularExpressions.Regex.Replace(file,@"(CLP\*[^*]*\*)[^*]*\*60\*48",x => x.Groups[1].Value+"22*-60*-48").Replace("Z0120*60*48","Z0120*-60*-48").Replace("CAS*CO*45*12","CAS*CO*45*-12");
			SetFile(twoEras,"'"+POut.String(file)+"'");
			Hx835_Claim hx835_Claim=twoEras.Load(1,out _).ListClaimsPaid.Single();
			Assert.IsTrue(hx835_Claim.IsReversal);
			Assert.AreEqual("-60, -48",hx835_Claim.ListProcs.Single().ProcFee.ToString("0")+", "+hx835_Claim.ListProcs.Single().InsPaid.ToString("0"));
			string before=GetRows(twoEras);
			EraAutomationResult result=AutoProcess(twoEras,false);
			Assert.AreEqual(before,GetRows(twoEras));
			Assert.AreEqual(0,result.CountClaimsProcessed);
			StringAssert.Contains(result.ListClaimErrors.Single(),_reasonLine);
		}

		///<summary>The ERA pays the claim that was split off in a loop of its own, so a line without a number in the first one is for the first claim. The number of the other claim's procedure still
		///leaves it to staff.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void ClaimSplitOff_PaidInItsOwnLoop_HoldsNothingBack(bool hasNumberOfSplitOff) {
			TwoEras twoEras=CreateSameCodeSplitOff(5,true,false,out Claim claimSplit,hasNumberOfSplitOff);
			ReceiveClaimFromEra(claimSplit);
			string file=GetFile(twoEras);
			int start=file.IndexOf("CLP*",StringComparison.Ordinal);
			int end=file.IndexOf("SE*",start,StringComparison.Ordinal);
			string loop=file.Substring(start,end-start);
			if(hasNumberOfSplitOff) {//in both loops
				loop=loop.Replace("REF*6R*p"+twoEras.ListProcs[0].ProcNum,"REF*6R*p"+twoEras.ListProcs[1].ProcNum);
			}
			string loopSplit=System.Text.RegularExpressions.Regex.Replace(loop,@"^CLP\*[^*]*\*","CLP*SPLITOFF1*");
			SetFile(twoEras,"'"+POut.String(file.Substring(0,start)+loop+loopSplit+file.Substring(end))+"'");
			Assert.AreEqual(2,twoEras.Load(1,out _).ListClaimsPaid.Count);
			Attach(twoEras,claimSplit.ClaimNum,1);
			Etrans etrans=Etranss.GetEtrans(twoEras.ArrayEtransNums[1]);
			List<Etrans835Attach> listAttaches=Etrans835Attaches.GetForEtransNumOrClaimNums(false,etrans.EtransNum,twoEras.Claim.ClaimNum,claimSplit.ClaimNum);
			X835 x835=new X835(etrans,EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum),etrans.TranSetId835,listAttaches);
			CollectionAssert.AreEqual(new[] { twoEras.Claim.ClaimNum,claimSplit.ClaimNum },x835.ListClaimsPaid.Select(x => x.ClaimNum).ToList());
			EraAutomationResult result=Etranss.TryAutoProcessEraEob(x835,listAttaches,isFullyAutomatic:false);
			Assert.AreEqual(hasNumberOfSplitOff ? 1 : 2,result.CountClaimsProcessed,string.Join("\r\n",result.ListClaimErrors));
			Assert.AreEqual(hasNumberOfSplitOff ? 48 : 53,Claims.GetClaim(twoEras.Claim.ClaimNum).InsPayAmt,0.001);
			Assert.AreEqual(53,Claims.GetClaim(claimSplit.ClaimNum).InsPayAmt,0.001);
			if(hasNumberOfSplitOff) {
				StringAssert.Contains(result.ListClaimErrors.Single(),_reasonLine);
			}
		}

		///<summary>The claim is not received yet. A line for the procedure that was split off is not put onto the one that is left on the claim, also when it pays nothing.</summary>
		[TestMethod]
		[DataRow(48,false)]
		[DataRow(48,true)]
		[DataRow(0,false)]
		[DataRow(0,true)]
		public void OpenClaim_LineThatMayBeForTheClaimSplitOff_IsLeftToStaff(int paid,bool hasNumberOfSplitOff) {
			Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.FullyAutomatic);
			foreach(bool isFullyAutomatic in new[] { false,true }) {
				TwoEras twoEras=CreateSameCodeSplitOff(paid,false,true,out Claim claimSplit,hasNumberOfSplitOff);
				if(hasNumberOfSplitOff) {
					SetFile(twoEras,"REPLACE(MessageText,'REF*6R*p"+POut.Long(twoEras.ListProcs[0].ProcNum)+"','REF*6R*p"+POut.Long(twoEras.ListProcs[1].ProcNum)+"')");
				}
				string before=GetRows(twoEras);
				EraAutomationResult result=AutoProcess(twoEras,isFullyAutomatic);
				Assert.AreEqual(before,GetRows(twoEras));
				Assert.AreEqual(0,result.CountClaimsProcessed);
				if(paid==0 && hasNumberOfSplitOff) {
					Assert.AreEqual(1,result.CountClaimsAlreadyProcessed,"Nothing is to be entered: the line is for the other claim, and pays nothing.");
					continue;
				}
				StringAssert.Contains(result.ListClaimErrors.Single(),_reasonLine);
			}
		}

		///<summary>A row on the claim that was split off does not make an open claim count as entered when the ERA's line fits the claim's own procedure as well, whether it waits or has the ERA's
		///amount, also when the ERA pays nothing. With the claim received, the amounts decide.</summary>
		[TestMethod]
		[DataRow(48)]
		[DataRow(0)]
		public void OpenClaim_IsNotEnteredByARowOnTheClaimSplitOff(int paid) {
			Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.FullyAutomatic);
			TwoEras twoEras=CreateSameCodeSplitOff(paid,false,true,out Claim claimSplit);
			Assert.AreEqual("missing",SayLoops(twoEras),"The row waits.");
			string before=GetRows(twoEras);
			EraAutomationResult result=AutoProcess(twoEras,true);
			Assert.AreEqual(before,GetRows(twoEras));
			Assert.AreEqual("0, 0, 1",result.CountClaimsProcessed+", "+result.CountClaimsAlreadyProcessed+", "+result.ListClaimErrors.Count);
			ReceiveClaim(claimSplit,paid);
			Assert.AreEqual("missing",SayLoops(twoEras));
			ReceiveClaim(twoEras.Claim,20);
			Assert.AreEqual("entered",SayLoops(twoEras));
			Assert.AreEqual(X835Status.NotFinalized,twoEras.Load(1,out _).GetStatus());
		}

		///<summary>The claims of the patient, their rows and insurance payments.</summary>
		private static string GetRows(TwoEras twoEras) {
			return DataCore.GetTable("SELECT claim.ClaimNum,ClaimStatus,claim.InsPayAmt,ClaimProcNum,ProcNum,claimproc.Status,claimproc.InsPayAmt AS Paid,claimproc.WriteOff,claimproc.ClaimPaymentNum,Etrans835AttachNum "
				+"FROM claim INNER JOIN claimproc ON claimproc.ClaimNum=claim.ClaimNum WHERE claim.PatNum="+POut.Long(twoEras.Patient.PatNum)+" ORDER BY ClaimProcNum")
				.Select().Select(x => string.Join(" ",x.ItemArray)).Aggregate("",(x,y) => x+y+"\r\n");
		}

		///<summary>What has to be read is read once for all claims of the ERA. Also when the amounts are there: on a check with another number they are another payment.</summary>
		[TestMethod]
		public void ManyClaims_AreReadOnce() {
			X835 x835=LoadMany(3,5,3,"TYPED",out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
			Assert.AreEqual(0,x835.ListClaimsPaid.Count(x => x.IsProcessed(listClaimProcs,listAttaches)));
			Assert.AreEqual(1,x835.PaymentLookups.CountReads,"the insurance payments");
			x835=LoadMany(3,48,20,"TYPED",out listAttaches,out listClaimProcs);
			Assert.AreEqual(0,x835.ListClaimsPaid.Count(x => x.IsProcessed(listClaimProcs,listAttaches)));
			Assert.AreEqual(1,x835.PaymentLookups.CountReads);
			x835=LoadMany(3,48,20,"",out listAttaches,out listClaimProcs);
			Assert.AreEqual(3,x835.ListClaimsPaid.Count(x => x.IsProcessed(listClaimProcs,listAttaches)));
			Assert.AreEqual(1,x835.PaymentLookups.CountReads);
		}

		///<summary>One ERA for several claims whose payments were typed by hand and put in a check.</summary>
		private static X835 LoadMany(int count,decimal paidFirst,decimal paidSecond,string checkNum,out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs) {
			List<TwoEras> listTwoEras=new List<TwoEras>();
			List<string> listLoops=new List<string>();
			string textFirst="";
			for(int i=0;i<count;i++) {
				TwoEras twoEras=CreateTyped(true,paidFirst,paidSecond);
				PutInCheck(twoEras,checkNum=="" ? "" : checkNum+i);
				listTwoEras.Add(twoEras);
				string text=EtransMessageTexts.GetMessageText(Etranss.GetEtrans(twoEras.ArrayEtransNums[1]).EtransMessageTextNum);
				int start=text.IndexOf("CLP*",StringComparison.Ordinal);
				int end=text.IndexOf("SE*",start,StringComparison.Ordinal);
				listLoops.Add(text.Substring(start,end-start));
				textFirst=text.Substring(0,start)+"{0}"+text.Substring(end);
			}
			string textAll=textFirst.Replace("{0}",string.Concat(listLoops));
			DataCore.NonQ("DELETE FROM etrans835attach");
			Etrans etrans=UnitTestsCore.EtransT.Insert835Etrans(textAll,DateTime.Today);
			X835 x835=new X835(etrans,textAll,etrans.TranSetId835,new List<Etrans835Attach>());
			for(int i=0;i<count;i++) {
				Etrans835Attaches.Insert(new Etrans835Attach { EtransNum=etrans.EtransNum,ClaimNum=listTwoEras[i].Claim.ClaimNum,ClpSegmentIndex=x835.ListClaimsPaid[i].ClpSegmentIndex,DateTimeEntry=DateTime.Now });
			}
			listAttaches=Etrans835Attaches.GetForEtransNumOrClaimNums(false,etrans.EtransNum,listTwoEras.Select(x => x.Claim.ClaimNum).ToArray());
			x835=new X835(etrans,textAll,etrans.TranSetId835,listAttaches);
			listClaimProcs=Hx835_ShortClaimProc.RefreshForClaims(listTwoEras.Select(x => x.Claim.ClaimNum).ToList());
			return x835;
		}
	}
}

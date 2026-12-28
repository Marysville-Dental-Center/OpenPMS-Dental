// Two ERAs of one file: they have the same time of import (etrans.DateTimeTrans), and can pay one claim. What staff get when both are entered, by the posting and by the ERA payment window's rows,
// must be the same as for two ERAs that came one after the other. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BERATests {
	[TestClass]
	public class EraSameTimeDbTests {
		private static readonly DateTime _dateService=new DateTime(2026,9,1);
		private static int _countCases;

		[TestInitialize]
		public void Init() {
			EraDb.Begin();
			Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.SemiAutomatic);
			Prefs.UpdateString(PrefName.EraNoAutoProcessCarcCodes,"");
			EraAutoSplit.SetEnabled(false);
		}

		internal sealed class TwoEras {
			public Patient Patient;
			public List<Procedure> ListProcs;
			public Claim Claim;
			public long[] ArrayEtransNums;

			public X835 Load(int era,out List<Etrans835Attach> listAttaches) {
				Etrans etrans=Etranss.GetEtrans(ArrayEtransNums[era]);
				listAttaches=Etrans835Attaches.GetForEtransNumOrClaimNums(false,new List<long>(ArrayEtransNums),Claim.ClaimNum);
				return new X835(etrans,EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum),etrans.TranSetId835,listAttaches);
			}
		}

		internal static TwoEras Create(bool isSameTime,bool hasProcNums,decimal paidFirst=5,decimal paidSecond=3) {
			_countCases++;
			string suffix="ST"+_countCases.ToString(CultureInfo.InvariantCulture);
			TwoEras twoEras=new TwoEras { Patient=PatientT.CreatePatient(suffix,lName:"Beratwo",fName:"Synth") };
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(twoEras.Patient,"Synthetic Payer "+suffix);
			twoEras.ListProcs=new[] { ("Z0120",60d),("Z0220",40d) }.Select(x => ProcedureT.CreateProcedure(twoEras.Patient,x.Item1,ProcStat.C,"",x.Item2,_dateService)).ToList();
			Claim claim=ClaimT.CreateClaim(twoEras.ListProcs,insuranceInfo,"P","BERAT"+suffix);
			foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(claim.ClaimNum)) {
				claimProc.FeeBilled=twoEras.ListProcs.First(x => x.ProcNum==claimProc.ProcNum).ProcFee;
				ClaimProcs.Update(claimProc);
			}
			claim.ClaimFee=100;
			claim.ClaimStatus="S";
			Claims.Update(claim);
			twoEras.Claim=Claims.GetClaim(claim.ClaimNum);
			long first=AddEra(twoEras,"1",hasProcNums,48,20);
			long second=AddEra(twoEras,"2",hasProcNums,paidFirst,paidSecond);
			DataCore.NonQ("UPDATE etrans SET DateTimeTrans=CURDATE() WHERE EtransNum="+POut.Long(first));
			DataCore.NonQ("UPDATE etrans SET DateTimeTrans=CURDATE()+INTERVAL "+(isSameTime ? "0" : "1")+" SECOND WHERE EtransNum="+POut.Long(second));
			twoEras.ArrayEtransNums=new[] { first,second };
			return twoEras;
		}

		internal static long AddEra(TwoEras twoEras,string check,bool hasProcNums,decimal paidFirst,decimal paidSecond) {
			long GetProcNum(int i) => hasProcNums ? twoEras.ListProcs[i].ProcNum : 0;
			string text=Era835Builder.Build(twoEras.Claim.ClaimIdentifier,twoEras.Patient.LName,twoEras.Patient.FName,_dateService,new List<Era835Line> {
				new Era835Line("Z0120",60,paidFirst,GetProcNum(0),("CO","45",60-paidFirst)),
				new Era835Line("Z0220",40,paidSecond,GetProcNum(1),("CO","45",40-paidSecond)),
			}).Replace("TRN*1*SYNCHK","TRN*1*SYNCHK"+check+"N");
			Etrans etrans=EtransT.Insert835Etrans(text,DateTime.Today);
			EtransT.Construct835(etrans,text,new List<ODTuple<Patient,long>> { new ODTuple<Patient,long>(twoEras.Patient,twoEras.Claim.ClaimNum) },out _);
			return etrans.EtransNum;
		}

		///<summary>What the ERA window and ERAs Automatically Processed show of each ERA, and the claim with its rows.</summary>
		private static string Say(TwoEras twoEras) {
			List<string> listLines=new List<string>();
			for(int i=0;i<twoEras.ArrayEtransNums.Length;i++) {
				X835 x835=twoEras.Load(i,out List<Etrans835Attach> listAttaches);
				List<Hx835_ShortClaimProc> listShort=ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum).Select(x => new Hx835_ShortClaimProc(x)).ToList();
				listLines.Add("ERA "+(i+1)+": "+x835.GetStatus()+(x835.ListClaimsPaid[0].IsProcessed(listShort,listAttaches) ? ", entered" : ", not entered")
					+(x835.ListClaimsPaid[0].GetIsSupplemental(listAttaches,listShort) ? ", supplemental" : ""));
			}
			Claim claim=Claims.GetClaim(twoEras.Claim.ClaimNum);
			string Text(double amount) => amount.ToString("0.00",CultureInfo.InvariantCulture);
			listLines.Add("claim "+claim.ClaimStatus+" paid "+Text(claim.InsPayAmt)+" write-off "+Text(claim.WriteOff));
			foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(claim.ClaimNum).OrderBy(x => x.Status).ThenBy(x => x.CodeSent,StringComparer.Ordinal)) {
				listLines.Add("  row "+(claimProc.ProcNum==0 ? "total" : claimProc.CodeSent)+" "+claimProc.Status+" paid "+Text(claimProc.InsPayAmt)+" write-off "+Text(claimProc.WriteOff)+" deductible "+Text(claimProc.DedApplied));
			}
			return string.Join("\r\n",listLines)+"\r\n";
		}

		internal static string Post(TwoEras twoEras,int era) {
			X835 x835=twoEras.Load(era,out List<Etrans835Attach> listAttaches);
			EraAutomationResult result=Etranss.TryAutoProcessEraEob(x835,listAttaches,isFullyAutomatic:false);
			return "posting ERA "+(era+1)+": entered "+result.CountClaimsProcessed+" "+string.Join(" | ",result.ListClaimErrors.Select(x => x.Substring(x.IndexOf("Errors For Claim:",StringComparison.Ordinal)).Replace("\r\n"," ")))+"\r\n";
		}

		///<summary>As EtransL.ImportEraClaimData and the window's Save with nothing changed.</summary>
		private static string Enter(TwoEras twoEras,int era) {
			X835 x835=twoEras.Load(era,out _);
			Claim claim=Claims.GetClaim(twoEras.Claim.ClaimNum);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(claim.ClaimNum);
			bool isSupplemental=claim.ClaimStatus=="R" || listClaimProcs.All(x => x.Status==ClaimProcStatus.Received || x.Status==ClaimProcStatus.Supplemental);
			Etranss.TryImportEraClaimData(x835,x835.ListClaimsPaid[0],claim,twoEras.Patient,false,listClaimProcs,0);
			Etranss.ReceiveEraPayment(claim,x835.ListClaimsPaid[0],listClaimProcs,true,isSupplemental);
			return "window ERA "+(era+1)+(isSupplemental ? " asks about a supplemental payment" : "")+"\r\n";
		}

		internal static void TypeByHand(TwoEras twoEras,double moreFirst=0,double moreSecond=0) {
			foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum)) {
				bool isFirst=claimProc.ProcNum==twoEras.ListProcs[0].ProcNum;
				claimProc.Status=ClaimProcStatus.Received;
				claimProc.InsPayAmt=isFirst ? 48+moreFirst : 20+moreSecond;
				claimProc.WriteOff=isFirst ? 12 : 20;
				claimProc.DateCP=DateTime.Today;
				ClaimProcs.Update(claimProc);
			}
			Claim claim=Claims.GetClaim(twoEras.Claim.ClaimNum);
			claim.ClaimStatus="R";
			claim.InsPayAmt=68+moreFirst+moreSecond;
			claim.WriteOff=32;
			Claims.Update(claim);
		}

		private static string GetOutcome(bool isSameTime,bool hasProcNums,string way) {
			TwoEras twoEras=Create(isSameTime,hasProcNums);
			bool isPosting=way.EndsWith("posting",StringComparison.Ordinal);
			int first=way.StartsWith("second first",StringComparison.Ordinal) ? 1 : 0;
			string outcome="";
			if(way.StartsWith("by hand",StringComparison.Ordinal)) {
				TypeByHand(twoEras);
			}
			else {
				outcome+=isPosting ? Post(twoEras,first) : Enter(twoEras,first);
			}
			outcome+=Say(twoEras)+(isPosting ? Post(twoEras,1-first) : Enter(twoEras,1-first))+Say(twoEras);
			return outcome;
		}

		[TestMethod]
		[DataRow("posting")]
		[DataRow("window")]
		[DataRow("by hand, posting")]
		[DataRow("by hand, window")]
		[DataRow("second first, posting")]
		[DataRow("second first, window")]
		public void TwoErasOfOneFile_AreAsTwoThatCameOneAfterTheOther(string way) {
			foreach(bool hasProcNums in new[] { true,false }) {
				Assert.AreEqual(GetOutcome(false,hasProcNums,way),GetOutcome(true,hasProcNums,way),"With the procedures' numbers: "+hasProcNums);
			}
		}

		///<summary>The first payment was typed in Edit Claim: the ERA with the second one counted as entered, and nobody was told of its 8.00. What was typed may hold it already, so only staff
		///enter it.</summary>
		[TestMethod]
		public void SecondEraOfOneFile_IsNotEntered_WhenTheFirstPaymentWasTypedByHand_AndIsLeftToStaff() {
			TwoEras twoEras=Create(true,false);
			TypeByHand(twoEras);
			StringAssert.Contains(Say(twoEras),"ERA 1: NotFinalized, entered\r\nERA 2: Unprocessed, not entered, supplemental\r\n");
			string posted=Post(twoEras,1);
			StringAssert.StartsWith(posted,"posting ERA 2: entered 0 ");
			StringAssert.Contains(posted,"may already include this one");
			StringAssert.Contains(Say(twoEras),"claim R paid 68.00 write-off 32.00");
			Enter(twoEras,1);
			StringAssert.Contains(Say(twoEras),"claim R paid 76.00 write-off 32.00");
		}

		///<summary>Two ERAs that came a second apart, both payments typed by hand in one row: the posting added the second one once more, 76.00 and then 84.00.</summary>
		[TestMethod]
		public void PaymentTypedByHand_ThatHoldsBothErasAlready_IsNotPostedTwice() {
			foreach(bool isSameTime in new[] { false,true }) {
				TwoEras twoEras=Create(isSameTime,false);
				TypeByHand(twoEras,5,3);
				Assert.IsTrue(Say(twoEras).Contains("claim R paid 76.00"));
				StringAssert.Contains(Post(twoEras,1),"may already include this one");
				StringAssert.Contains(Say(twoEras),"claim R paid 76.00");
			}
		}

		///<summary>The payment typed by hand was 0.00, since all went to the deductible: the posting added the ERA that came later as a supplemental payment, with a deductible once more. Rows with
		///no amount at all hold no payment, and the ERA is posted.</summary>
		[TestMethod]
		public void PaymentTypedByHand_WithADeductibleOnly_IsNotPostedTwice() {
			foreach(bool isSameTime in new[] { false,true }) {
				TwoEras twoEras=Create(isSameTime,false);
				TypeByHand(twoEras);
				SetAmounts(twoEras,0,60);
				StringAssert.Contains(Post(twoEras,1),"may already include this one");
				Assert.IsFalse(Say(twoEras).Contains("Supplemental"));
				SetAmounts(twoEras,0,0);
				Assert.AreEqual("posting ERA 2: entered 1 \r\n",Post(twoEras,1));
			}
		}

		///<summary>Of all rows of the claim, without a write-off.</summary>
		private static void SetAmounts(TwoEras twoEras,double paid,double deductible) {
			foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum)) {
				claimProc.InsPayAmt=paid;
				claimProc.WriteOff=0;
				claimProc.DedApplied=deductible;
				ClaimProcs.Update(claimProc);
			}
		}

		///<summary>The posting left the second one to staff: "The ERA should be providing the initial payment".</summary>
		[TestMethod]
		public void SecondEraOfOneFile_IsPosted_AsASupplementalPayment() {
			TwoEras twoEras=Create(true,true);
			Post(twoEras,0);
			Assert.AreEqual("posting ERA 2: entered 1 \r\n",Post(twoEras,1));
			string outcome=Say(twoEras);
			StringAssert.Contains(outcome,"claim R paid 76.00 write-off 32.00");
			StringAssert.Contains(outcome,"row Z0120 Supplemental paid 5.00 write-off 0.00");
			StringAssert.Contains(outcome,"row Z0220 Supplemental paid 3.00 write-off 0.00");
		}
	}
}

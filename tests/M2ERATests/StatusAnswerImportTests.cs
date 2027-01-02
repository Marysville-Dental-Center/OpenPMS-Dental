// What the import (Etranss.ProcessIncomingReport) makes of a payer's status answers (277) and of acknowledgments (997, 999), on the M2-ERA scratch database: each answer counts for the claim it
// is about, whatever else is in the file. Several claims with one identifier, several transaction sets, pending claims and days that are none. Synthetic data only (made-up Z codes, payer, patients).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2ERATests {
	[TestClass]
	public class StatusAnswerImportTests {
		private const long CLEARINGHOUSENUM=277001;
		private const string DAY="20260901";//of PayerClaimNumber277Tests.CreateSentClaim
		private static int _batchNumberLast=700;

		[TestInitialize]
		public void TestInitialize() {
			EraDb.Begin();
		}

		#region 277
		[TestMethod]
		public void TwoClaimsWithOneIdentifier_EachGetsItsOwnStatus() {
			Claim claim1=CreateClaim(100,"SYNSAME1");
			Claim claim2=CreateClaim(50,"SYNSAME1");
			long etransNum1=AddSent(claim1);
			long etransNum2=AddSent(claim2);
			Import(Make277(Set277(Status("SYNSAME1","A2","100.00"),Status("SYNSAME1","A7","50.00"))));
			Assert.AreEqual("A",GetAck(etransNum1));
			Assert.AreEqual("R",GetAck(etransNum2));
		}

		[TestMethod]
		public void OneClaimTwice_TheLaterStatusCounts() {
			Claim claimOther=CreateClaim(70);
			Claim claim=CreateClaim(150);
			long etransNumOther=AddSent(claimOther);
			long etransNum=AddSent(claim);
			Import(Make277(Set277(Status(claimOther.ClaimIdentifier,"A2","70.00"),Status(claim.ClaimIdentifier,"A3","150.00"),Status(claim.ClaimIdentifier,"A2","150.00"))));
			Assert.AreEqual("A",GetAck(etransNum));
			Assert.AreEqual("A",GetAck(etransNumOther));
			Import(Make277(Set277(Status(claim.ClaimIdentifier,"A2","150.00"),Status(claim.ClaimIdentifier,"A3","150.00"))));
			Assert.AreEqual("R",GetAck(etransNum));
		}

		[TestMethod]
		public void AClaimThatThePayerSplit_IsFoundByTheSumOfItsParts_WhenTheyAgree() {
			Claim claim=CreateClaim(150);
			long etransNum=AddSent(claim);
			Import(Make277(Set277(Status(claim.ClaimIdentifier,"A5","60.00"),Status(claim.ClaimIdentifier,"A5","90.00"))));
			Assert.AreEqual("A",GetAck(etransNum));
			Claim claimMixed=CreateClaim(150);
			long etransNumMixed=AddSent(claimMixed);
			Import(Make277(Set277(Status(claimMixed.ClaimIdentifier,"A2","60.00"),Status(claimMixed.ClaimIdentifier,"A7","90.00"))));
			Assert.AreEqual("",GetAck(etransNumMixed),"One part accepted, one rejected: no status of the whole claim.");
		}

		[TestMethod]
		public void EveryTransactionSet_Group_AndInterchange_IsRead() {
			List<Claim> listClaims=new List<Claim> { CreateClaim(81),CreateClaim(82),CreateClaim(83),CreateClaim(84) };
			List<long> listEtransNums=listClaims.Select(AddSent).ToList();
			string[] arraySets=listClaims.Select(x => Set277(Status(x.ClaimIdentifier,"A2",x.ClaimFee.ToString("0.00",CultureInfo.InvariantCulture)))).ToArray();
			Import(Interchange(Group("HN",arraySets[0],arraySets[1])+Group("HN",arraySets[2]))+Interchange(Group("HN",arraySets[3])));
			CollectionAssert.AreEqual(new[] { "A","A","A","A" },listEtransNums.Select(GetAck).ToArray());
			Assert.AreEqual(EtransType.StatusNotify_277,GetLastImported().Etype);
		}

		[TestMethod]
		public void APendingClaim_KeepsTheStatusItHas() {
			Claim claimAccepted=CreateClaim(91);
			Claim claimRejected=CreateClaim(92);
			Claim claimNone=CreateClaim(93);
			long etransNumAccepted=AddSent(claimAccepted);
			long etransNumRejected=AddSent(claimRejected);
			long etransNumNone=AddSent(claimNone);
			Import(Make277(Set277(Status(claimAccepted.ClaimIdentifier,"A2","91.00"),Status(claimRejected.ClaimIdentifier,"A7","92.00"))));
			long etransNumFirst=GetLastImported().EtransNum;
			Import(Make277(Set277(Status(claimAccepted.ClaimIdentifier,"P1","91.00"),Status(claimRejected.ClaimIdentifier,"P3","92.00"),Status(claimNone.ClaimIdentifier,"P1","93.00"))));
			Assert.AreEqual("A",GetAck(etransNumAccepted));
			Assert.AreEqual("R",GetAck(etransNumRejected));
			Assert.AreEqual(etransNumFirst,Etranss.GetEtrans(etransNumAccepted).AckEtransNum,"The answer that the status is from.");
			Assert.AreEqual("",GetAck(etransNumNone),"No status is made of it.");
			Assert.AreEqual(GetLastImported().EtransNum,Etranss.GetEtrans(etransNumNone).AckEtransNum,"But the answer is there to open.");
		}

		[TestMethod]
		public void AnAcceptedClaim_ThatIsPendingInTheSameFile_IsAccepted() {
			Claim claim=CreateClaim(94);
			long etransNum=AddSent(claim);
			Import(Make277(Set277(Status(claim.ClaimIdentifier,"A2","94.00"),Status(claim.ClaimIdentifier,"P1","94.00"))));
			Assert.AreEqual("A",GetAck(etransNum));
		}

		[TestMethod]
		public void ADayThatIsNone_KeepsNothingElseOfTheFileBack() {
			foreach(string dtp in new[] { "D8*20261301","D8*2026","D8*","RD8*20260901-20260931","RD8*99999999-20260903","D8*SYNTHETIC" }) {
				Claim claimNoDay=CreateClaim(61);
				Claim claim=CreateClaim(62);
				long etransNumNoDay=AddSent(claimNoDay);
				long etransNum=AddSent(claim);
				int countBefore=CountImported();
				Import(Make277(Set277(Status(claimNoDay.ClaimIdentifier,"A2","61.00",dtp:dtp),Status(claim.ClaimIdentifier,"A2","62.00"))));
				Assert.AreEqual("A",GetAck(etransNum),dtp);
				Assert.AreEqual("",GetAck(etransNumNoDay),"Not found without its day: "+dtp);
				Assert.AreEqual(countBefore+1,CountImported(),dtp);
			}
		}

		[TestMethod]
		public void TheFirstClaim_IsReadWithoutTheTotalsBeforeIt() {
			Claim claim1=CreateClaim(63);
			Claim claim2=CreateClaim(64);
			long etransNum1=AddSent(claim1);
			long etransNum2=AddSent(claim2);
			Import(Make277(Set277(Status(claim1.ClaimIdentifier,"A2","63.00"),Status(claim2.ClaimIdentifier,"A2","64.00")).Replace(TOTALS,"")));
			Assert.AreEqual("A",GetAck(etransNum2));
			Assert.AreEqual("A",GetAck(etransNum1));
		}

		///<summary>A claim of 157.00 was sent and then split: it has 50.00 now. The answer names it and has the 157.00, which another claim of the day has too. That one got the status. An identifier that is nobody's still finds it.</summary>
		[TestMethod]
		public void AnAnswerAboutAClaimThatWasSplit_IsNotForAnotherOfTheSameTotal() {
			Claim claim=CreateClaim(50);
			Claim claimOther=CreateClaim(157);
			DataCore.NonQ("UPDATE patient SET LName='SAMPLETON',FName='PAT' WHERE PatNum="+POut.Long(claimOther.PatNum));
			DataCore.NonQ("UPDATE inssub SET SubscriberID='SYN0009' WHERE InsSubNum="+POut.Long(claimOther.InsSubNum));
			DataCore.NonQ("UPDATE claim SET PatNum="+POut.Long(claimOther.PatNum)+",InsSubNum="+POut.Long(claimOther.InsSubNum)+",PlanNum="+POut.Long(claimOther.PlanNum)+" WHERE ClaimNum="+POut.Long(claim.ClaimNum));
			long etransNum=AddSent(claim);
			long etransNumOther=AddSent(claimOther);
			Import(Make277(Set277(Status(claim.ClaimIdentifier,"A7","157.00"))));
			Assert.AreEqual("",GetAck(etransNumOther));
			Assert.AreEqual("",GetAck(etransNum));
			Import(Make277(Set277(Status("SYNNOBODY","A7","157.00"))));
			Assert.AreEqual("R",GetAck(etransNumOther));
		}
		#endregion 277

		#region 997, 999
		[TestMethod]
		public void EveryAcknowledgmentOfAFile_CountsForItsBatch() {
			foreach(string transactionId in new[] { "997","999" }) {
				int batchNumber1=++_batchNumberLast;
				int batchNumber2=++_batchNumberLast;
				int batchNumber3=++_batchNumberLast;
				long etransNum1=AddSent(CreateClaim(41),batchNumber1,1);
				long etransNum2=AddSent(CreateClaim(42),batchNumber2,1);
				long etransNum3=AddSent(CreateClaim(43),batchNumber3,1);
				Import(Interchange(Group("FA",SetAck(transactionId,batchNumber1,"A",(1,"A")),SetAck(transactionId,batchNumber2,"R",(1,"R")))+Group("FA",SetAck(transactionId,batchNumber3,"A",(1,"A")))));
				CollectionAssert.AreEqual(new[] { "A","R","A" },new[] { GetAck(etransNum1),GetAck(etransNum2),GetAck(etransNum3) },transactionId);
				Assert.AreEqual(transactionId=="997" ? EtransType.Acknowledge_997 : EtransType.Acknowledge_999,GetLastImported().Etype);
			}
		}

		[TestMethod]
		public void TwoAcknowledgmentsOfOneBatch_EachCountsForItsOwnTransactions() {
			int batchNumber=++_batchNumberLast;
			long etransNum1=AddSent(CreateClaim(41),batchNumber,1);
			long etransNum2=AddSent(CreateClaim(42),batchNumber,2);
			Import(Interchange(Group("FA",SetAck("999",batchNumber,"A",(1,"A")),SetAck("999",batchNumber,"R",(2,"R")))));
			Assert.AreEqual("A",GetAck(etransNum1));
			Assert.AreEqual("R",GetAck(etransNum2));
		}

		[TestMethod]
		public void ATransactionWithoutAResult_TakesNoneOfTheNext() {
			foreach(string transactionId in new[] { "997","999" }) {
				int batchNumber=++_batchNumberLast;
				long etransNum1=AddSent(CreateClaim(41),batchNumber,1);
				long etransNum2=AddSent(CreateClaim(42),batchNumber,2);
				Import(Interchange(Group("FA",SetAck(transactionId,batchNumber,"P",(1,null),(2,"R")))));
				Assert.AreEqual("",GetAck(etransNum1),transactionId);
				Assert.AreEqual("R",GetAck(etransNum2),transactionId);
			}
		}

		[TestMethod]
		public void AResultThatIsNone_IsNoRejection() {
			foreach(string transactionId in new[] { "997","999" }) {
				int batchNumber=++_batchNumberLast;
				long etransNum=AddSent(CreateClaim(41),batchNumber,1);
				Import(Interchange(Group("FA",SetAck(transactionId,batchNumber,"",(1,"")))));
				Assert.AreEqual("",GetAck(etransNum),transactionId);
			}
		}

		[TestMethod]
		public void AnAcknowledgmentWithoutABatchNumber_ChangesNoClaim() {
			long etransNum=AddSent(CreateClaim(41),0,0);
			Import(Interchange(Group("FA",SetAck("999",0,"R",(1,"R")).Replace("AK1*HC*0*","AK1*HC*SYN*"))));
			Assert.AreEqual("",GetAck(etransNum));
			Assert.AreEqual(0,Etranss.GetEtrans(etransNum).AckEtransNum);
		}

		[TestMethod]
		public void AGroupWithoutATransactionSet_IsFiledAsAReport() {
			Import(Interchange(Group("FA")));
			Assert.AreEqual(EtransType.TextReport,GetLastImported().Etype);
			Import(Interchange(Group("HN")));
			Assert.AreEqual(EtransType.TextReport,GetLastImported().Etype);
		}
		#endregion 997, 999

		#region The practice
		private static Claim CreateClaim(double fee,string claimIdentifier=null) {
			Claim claim=PayerClaimNumber277Tests.CreateSentClaim(("Z0120",fee));
			if(claimIdentifier!=null) {
				claim.ClaimIdentifier=claimIdentifier;
				Claims.Update(claim);
			}
			return claim;
		}

		private static long AddSent(Claim claim) {
			return AddSent(claim,0,0);
		}

		private static long AddSent(Claim claim,int batchNumber,int transSetNum) {
			return Etranss.Insert(new Etrans { Etype=EtransType.ClaimSent,ClaimNum=claim.ClaimNum,PatNum=claim.PatNum,ClearingHouseNum=CLEARINGHOUSENUM,BatchNumber=batchNumber,TransSetNum=transSetNum,
				DateTimeTrans=DateTime.Now,AckCode="",Note="",TranSetId835="",CarrierNameRaw="",PatientNameRaw="" });
		}

		private static string GetAck(long etransNum) {
			return Etranss.GetEtrans(etransNum).AckCode;
		}

		private static void Import(string text) {
			Etranss.ProcessIncomingReport(DateTime.Now,CLEARINGHOUSENUM,text,0);
		}

		private static Etrans GetLastImported() {
			return OpenPmsDentalBusiness.Crud.EtransCrud.SelectMany("SELECT * FROM etrans WHERE ClearingHouseNum="+POut.Long(CLEARINGHOUSENUM)+" AND ClaimNum=0 ORDER BY EtransNum").Last();
		}

		private static int CountImported() {
			return OpenPmsDentalBusiness.Crud.EtransCrud.SelectMany("SELECT * FROM etrans WHERE ClearingHouseNum="+POut.Long(CLEARINGHOUSENUM)+" AND ClaimNum=0").Count;
		}
		#endregion The practice

		#region X12
		internal const string TOTALS="QTY*90*1~QTY*AA*0~AMT*YU*1~AMT*YY*0~";

		internal static string Interchange(string groups) {
			return "ISA*00*"+new string(' ',10)+"*00*"+new string(' ',10)+"*ZZ*"+"EXAMPLEPAYER".PadRight(15)+"*ZZ*"+"EXAMPLEOFFICE".PadRight(15)+"*261210*1200*^*00501*000000277*0*T*:~"
				+groups+"IEA*1*000000277~";
		}

		internal static string Group(string functionalId,params string[] arraySets) {
			return "GS*"+functionalId+"*EXAMPLEPAYER*EXAMPLEOFFICE*20261210*1200*277*X*005010X214~"+string.Concat(arraySets)+"GE*"+arraySets.Length+"*277~";
		}

		internal static string Make277(string set) {
			return Interchange(Group("HN",set));
		}

		///<summary>A 277CA (005010X214) with the given claims, without its count of segments, which nobody reads.</summary>
		internal static string Set277(params string[] arrayStatuses) {
			return "ST*277*0001*005010X214~BHT*0085*08*SYN277CA*20261210*1200*TH~"
				+"HL*1**20*1~NM1*PR*2*EXAMPLE DENTAL PLAN*****PI*EX001~TRN*1*SYN277TRN~DTP*050*D8*20261210~DTP*009*D8*20261210~"
				+"HL*2*1*21*1~NM1*41*2*EXAMPLE DENTAL OFFICE*****46*EX0001~TRN*2*SYNBATCH~STC*A1:19*20261210*WQ*1~"+TOTALS
				+"HL*3*2*19*1~NM1*85*2*EXAMPLE DENTAL OFFICE*****XX*1234567893~"+string.Concat(arrayStatuses)+"SE*9*0001~";
		}

		internal static string Status(string claimIdentifier,string category,string fee,string dtp="D8*"+DAY,string lName="SAMPLETON") {
			return "HL*4*3*PT~NM1*QC*1*"+lName+"*PAT****MI*SYN0009~TRN*2*"+claimIdentifier+"~STC*"+category+":20*20261210*WQ*"+fee+"~DTP*472*"+dtp+"~";
		}

		///<summary>A 997 or 999 of one batch. A transaction whose code is null has no segment with a result.</summary>
		internal static string SetAck(string transactionId,int batchNumber,string code,params (int TransNum,string Code)[] arrayTrans) {
			return "ST*"+transactionId+"*0001~AK1*HC*"+batchNumber+"*005010X224A2~"
				+string.Concat(arrayTrans.Select(x => "AK2*837*"+x.TransNum.ToString("0000",CultureInfo.InvariantCulture)+"~"+(x.Code==null ? "" : (transactionId=="997" ? "AK5*" : "IK5*")+x.Code+"~")))
				+"AK9*"+code+"*1*1*1~SE*6*0001~";
		}
		#endregion X12
	}
}

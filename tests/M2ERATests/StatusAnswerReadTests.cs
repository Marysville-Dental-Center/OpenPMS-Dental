// The readers of a payer's status answers (X277) and of acknowledgments (X12Acknowledgment), without a database. Synthetic X12 only (StatusAnswerImportTests makes it).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using static M2ERATests.StatusAnswerImportTests;

namespace M2ERATests {
	[TestClass]
	public class StatusAnswerReadTests {
		[TestMethod]
		public void EachAnswer_IsReadByItsPlace() {
			X277 x277=new X277(Make277(Set277(Status("SYNSAME","A2","100.00",lName:"FIRST"),Status("SYNSAME","A7","50.00",dtp:"RD8*20260902-20260903",lName:"SECOND"))));
			CollectionAssert.AreEqual(new[] { "SYNSAME","SYNSAME" },x277.GetClaimTrackingNumbers());
			CollectionAssert.AreEqual(new[] { "FIRST","A","100.00" },new[] { 0,3,9 }.Select(x => x277.GetClaimInfo(0)[x]).ToArray());
			CollectionAssert.AreEqual(new[] { "SECOND","R","50.00" },new[] { 0,3,9 }.Select(x => x277.GetClaimInfo(1)[x]).ToArray());
			Assert.AreEqual(50m,x277.GetClaimAmount(1));
			x277.GetClaimDates(1,out DateTime dateStart,out DateTime dateEnd);
			Assert.AreEqual((new DateTime(2026,9,2),new DateTime(2026,9,3)),(dateStart,dateEnd));
		}

		[TestMethod]
		public void AServiceLine_IsNotTheClaims() {
			string status="HL*4*3*PT~NM1*QC*1*SAMPLETON*PAT****MI*SYN0009~TRN*2*SYNC1~STC*A2:20*20261210*WQ*80.00~REF*1K*SYNPAYER1~SVC*AD:Z0120*80.00~STC*A7:21*20261210*U*80.00~REF*1K*SYNLINE~DTP*472*D8*20260905~"
				+"TRN*2*SYNC2~DTP*472*D8*20260901~";
			X277 x277=new X277(Make277(Set277(status)));
			CollectionAssert.AreEqual(new[] { "SYNC1","SYNC2" },x277.GetClaimTrackingNumbers());
			CollectionAssert.AreEqual(new[] { "A","SYNPAYER1","" },new[] { 3,4,6 }.Select(x => x277.GetClaimInfo(0)[x]).ToArray());
			CollectionAssert.AreEqual(new[] { "SAMPLETON","","" },new[] { 0,3,9 }.Select(x => x277.GetClaimInfo(1)[x]).ToArray(),"An answer without a status has none.");
			Assert.AreEqual("",x277.GetStatusShown(1));
		}

		[TestMethod]
		public void TheStatusShown_IsWhatThePayerSaid() {
			string[] arrayCodes={ "A2","A3","A7","F1","F2","P0","P5","Z9","" };
			X277 x277=new X277(Make277(Set277(arrayCodes.Select(x => Status("SYNC1",x,"1.00")).ToArray())));
			CollectionAssert.AreEqual(new[] { "Accepted","Rejected","Rejected","Accepted","Denied","Pending","Pending","Z9","" },arrayCodes.Select((x,i) => x277.GetStatusShown(i)).ToArray());
			Assert.AreEqual("A",x277.GetClaimInfo(4)[3],"A denied claim is stored and counted as accepted.");
		}

		[TestMethod]
		public void ADayThatIsNone_IsShownAsItCame_AndIsNoDay() {
			X277 x277=new X277(Make277(Set277(Status("SYNC1","A2","1.00",dtp:"RD8*20260901-20260931"),Status("SYNC1","A2","1.00",dtp:"D8*2026"))).Replace("DTP*050*D8*20261210","DTP*050*D8*20261310"));
			CollectionAssert.AreEqual(new[] { new DateTime(2026,9,1).ToShortDateString(),"20260931" },new[] { 6,7 }.Select(x => x277.GetClaimInfo(0)[x]).ToArray());
			Assert.AreEqual("2026",x277.GetClaimInfo(1)[6]);
			for(int i=0;i<2;i++) {
				x277.GetClaimDates(i,out DateTime dateStart,out DateTime dateEnd);
				Assert.AreEqual((DateTime.MinValue,DateTime.MinValue),(dateStart,dateEnd));
			}
			Assert.AreEqual("20261310",x277.GetInformationSourceReceiptDateShown());
			Assert.AreEqual(new DateTime(2026,12,10).ToShortDateString(),x277.GetInformationSourceProcessDateShown());
		}

		[TestMethod]
		public void SeveralTransactionSets_AreOneAnswer() {
			string set1=Set277(Status("SYNC1","A2","1.00"));
			string set2=Set277(Status("SYNC2","A2","1.00")).Replace("NM1*PR*2*EXAMPLE DENTAL PLAN","NM1*AY*2*SAMPLE CLEARINGHOUSE").Replace("QTY*90*1","QTY*90*4").Replace("AMT*YU*1","AMT*YU*2.50").Replace("DTP*050*D8*20261210","DTP*050*D8*20261211");
			X277 x277=new X277(Interchange(Group("HN",set1,set2)+Group("HN",set1)));
			CollectionAssert.AreEqual(new[] { "SYNC1","SYNC2","SYNC1" },x277.GetClaimTrackingNumbers());
			Assert.AreEqual("Payor EXAMPLE DENTAL PLAN, Clearinghouse SAMPLE CLEARINGHOUSE",x277.GetInformationSources());
			Assert.AreEqual("Several",x277.GetInformationSourceReceiptDateShown());
			Assert.AreEqual(6,x277.GetQuantityAccepted());
			Assert.AreEqual(4.5,x277.GetAmountAccepted());
			StringAssert.Contains(x277.GetHumanReadable(),"SAMPLETON");
		}

		[TestMethod]
		public void OnlyAFileOfClaimStatuses_IsA277() {
			string set=Set277(Status("SYNC1","A2","1.00"));
			Assert.IsTrue(X277.Is277(new X12object(Interchange(Group("HN",set)+Group("HN",set)))));
			Assert.IsFalse(X277.Is277(new X12object(Interchange(Group("HN",set)+Group("FA",SetAck("999",1,"A",(1,"A")))))));
			Assert.IsFalse(X277.Is277(new X12object(Interchange(Group("HN")))));
			Assert.ThrowsExactly<ApplicationException>(() => new X277(Interchange(Group("HN"))),"Nothing in it is no answer.");
		}

		[TestMethod]
		public void AcknowledgmentsOfOneBatch_HaveACodeForIt_OnlyWhenTheyAgree() {
			List<X12Acknowledgment> listAcknowledgments=new X999(Interchange(Group("FA",SetAck("999",5,"A",(1,"A"),(3,"A")),SetAck("999",6,"E",(1,"E")),SetAck("999",5,"R",(2,"X"),(3,"R")),SetAck("999",6,"A",(2,"A")))))
				.GetAcknowledgments();
			CollectionAssert.AreEqual(new[] { (5,""),(6,"A") },listAcknowledgments.Select(x => (x.BatchNumber,x.BatchAckCode)).ToArray());
			CollectionAssert.AreEquivalent(new[] { (1,"A"),(2,"R"),(3,"") },listAcknowledgments[0].DictAckCodes.Select(x => (x.Key,x.Value)).ToArray(),"Transaction 3 is said to be both.");
		}
	}
}

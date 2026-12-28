#nullable enable
// What X835 cannot read is said and never 0 or gone without a word (EraNotRead), segments are taken in any order, and each payment of a file with repeated numbers, several groups or several
// interchanges is found (EraTransactions). Synthetic messages, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BERATests {
	[TestClass]
	public class EraNotReadTests {
		private const string BY_HAND_CLAIM=" Check the claim by hand.";
		private const string BY_HAND_ERA=" Check the ERA by hand; nothing of it is processed automatically.";
		private static readonly string[] _arrayHead=new[] { "BPR*I*50*C*CHK************20261020","TRN*1*SYNTRACE*1999999999","N1*PR*SYNTHETIC TEST PAYER*XV*SYN01","N1*PE*SYNTHETIC DENTAL OFFICE*XX*1999999999","LX*1" };
		private static readonly string[] _arrayClaim=new[] { "CLP*1001*1*60*50*0*12*PCN1001*11","NM1*QC*1*TESTPERSON*PAT****MI*SYNSUB1","SVC*AD:D1110*60*50**1","DTM*472*20261005","CAS*CO*45*10" };

		///<summary>ISA to IEA with one group of the payments, each with its ST02 and its segments.</summary>
		internal static string Interchange(string groupKind,params (string Number,string[] Segments)[] arrayPayments) {
			string isa="ISA*00*"+"".PadRight(10)+"*00*"+"".PadRight(10)+"*ZZ*"+"SYNTHPAYER".PadRight(15)+"*ZZ*"+"SYNTHOFFICE".PadRight(15)+"*261020*1200*^*00501*000000001*0*T*:";
			return isa+"~"+Group(groupKind,arrayPayments)+"IEA*1*000000001~";
		}

		internal static string Group(string groupKind,params (string Number,string[] Segments)[] arrayPayments) {
			return "GS*"+groupKind+"*SYNTHPAYER*SYNTHOFFICE*20261020*1200*1*X*005010X221A1~"
				+string.Concat(arrayPayments.Select(x => "ST*835*"+x.Number+"~"+string.Join("~",x.Segments)+"~SE*"+(x.Segments.Length+2)+"*"+x.Number+"~"))+"GE*"+arrayPayments.Length+"*1~";
		}

		private static X835 Read(string message,string tranSetId) {
			//attached to a claim each, so that no database is asked
			List<Etrans835Attach> listAttaches=Enumerable.Range(0,message.Count(x => x=='~')).Select(x => new Etrans835Attach { EtransNum=1,ClaimNum=1,ClpSegmentIndex=x }).ToList();
			return new X835(new Etrans { EtransNum=1 },message,tranSetId,listAttaches);
		}

		private static X835 Read(params string[] arraySegments) {
			return Read(Interchange("HP",("0001",arraySegments)),"0001");
		}

		///<summary>The head and the claim, with segments replaced.</summary>
		internal static X835 ReadWith(params (string Old,string New)[] arrayChanges) {
			return Read(_arrayHead.Concat(_arrayClaim).Select(x => arrayChanges.Where(y => y.Old==x).Select(y => y.New).DefaultIfEmpty(x).First()).Where(x => x!="").ToArray());
		}

		[TestMethod]
		public void Amounts() {
			foreach((string text,decimal amount) in new[] { ("",0m),("  ",0m),("80",80m),("-80.50",-80.5m),("+80.5",80.5m),("-.5",-.5m),(" 20.125 ",20.125m),("0080.5",80.5m),("80.",80m),("5-",-5m) }) {
				Assert.IsTrue(EraNotRead.TryReadAmount(text,out decimal read),text);
				Assert.AreEqual(amount,read,text);
			}
			foreach(string text in new[] { "8O","80,50","1,000.00","1.2.3","--5","-5-","5 0","$5","1E2",".","-","(5)","99999999999999999999999999999999" }) {
				Assert.IsFalse(EraNotRead.TryReadAmount(text,out decimal read),text);
				Assert.AreEqual(0m,read,text);
			}
		}

		[TestMethod]
		public void Dates() {
			foreach((string text,DateTime date) in new[] { ("",DateTime.MinValue),("00000000",DateTime.MinValue),("0",DateTime.MinValue),("00010101",DateTime.MinValue),("20261005",new DateTime(2026,10,5)),
				(" 20261005 ",new DateTime(2026,10,5)),("18800101",new DateTime(1880,1,1)) })
			{
				Assert.IsTrue(EraNotRead.TryReadDate(text,out DateTime read),text);
				Assert.AreEqual(date,read,text);
			}
			foreach(string text in new[] { "20261340","20260230","202610","261005","18790101","99991231","2026-10-5","NONE" }) {
				Assert.IsFalse(EraNotRead.TryReadDate(text,out DateTime read),text);
				Assert.AreEqual(DateTime.MinValue,read,text);
			}
		}

		[TestMethod]
		public void InTheClaim_IsSaidAtTheClaim_AndTheRestIsRead() {
			foreach((string segment,string segmentNew,string place,string text,string words) in new[] {
				(_arrayClaim[0],"CLP*1001*1*6O*50*0*12*PCN1001*11","CLP03","6O","An amount of this claim can't be read: \"6O\"."),
				(_arrayClaim[0],"CLP*1001*1*60*5,0*0*12*PCN1001*11","CLP04","5,0","An amount of this claim can't be read: \"5,0\"."),
				(_arrayClaim[0],"CLP*1001*1*60*50*O*12*PCN1001*11","CLP05","O","An amount of this claim can't be read: \"O\"."),
				(_arrayClaim[1],_arrayClaim[1]+"~CAS*OA*23*1O~MOA**1O*MA01","CAS03","1O","An amount of this claim can't be read: \"1O\"."),
				(_arrayClaim[1],_arrayClaim[1]+"~MOA*O.5","MOA01","O.5","An amount of this claim can't be read: \"O.5\"."),
				(_arrayClaim[1],_arrayClaim[1]+"~MIA*1*2O","MIA02","2O","An amount of this claim can't be read: \"2O\"."),
				(_arrayClaim[1],_arrayClaim[1]+"~AMT*AU*1OO","AMT02","1OO","An amount of this claim can't be read: \"1OO\"."),
				(_arrayClaim[1],_arrayClaim[1]+"~DTM*050*20261340","DTM02","20261340","A date of this claim can't be read: \"20261340\"."),
				(_arrayClaim[1],_arrayClaim[1]+"~DTM*232*202610","DTM02","202610","A date of this claim can't be read: \"202610\"."),
				(_arrayClaim[2],"SVC*AD:D1110*6O*50**1","SVC02","6O","An amount for D1110 can't be read: \"6O\"."),
				(_arrayClaim[2],"SVC*AD:D1110*60*8O.00**1","SVC03","8O.00","An amount for D1110 can't be read: \"8O.00\"."),
				(_arrayClaim[3],"DTM*472*20261340","DTM02","20261340","A date for D1110 can't be read: \"20261340\"."),
				(_arrayClaim[4],"CAS*CO*45*1O","CAS03","1O","An amount for D1110 can't be read: \"1O\"."),
			})
			{
				X835 x835=ReadWith((segment,segmentNew));
				Hx835_Claim claim=x835.ListClaimsPaid.Single();
				EraNotRead eraNotRead=claim.ListNotRead[0];
				Assert.AreEqual(place,eraNotRead.Place);
				Assert.AreEqual(text,eraNotRead.Text,place);
				Assert.AreEqual(words+BY_HAND_CLAIM,eraNotRead.GetWords());
				Assert.AreEqual(EnumEraNotReadLeaves.Claim,eraNotRead.Leaves);
				Assert.AreEqual(claim.ClpSegmentIndex,eraNotRead.ClpSegmentIndex);
				Assert.AreEqual(words.Contains("D1110"),eraNotRead.SvcSegmentIndex!=null);
				Assert.AreEqual(0,x835.ListNotRead.Count);
				Assert.AreEqual("",EraNotRead.GetReasonNotProcessed(x835));
				StringAssert.Contains(EraNotRead.GetReasonNotProcessed(claim),eraNotRead.GetWords());
				StringAssert.Contains(EraNotRead.GetTextEra(x835),"PAT TESTPERSON: "+eraNotRead.GetWords());
				StringAssert.Contains(EraNotRead.GetTextClaims(x835.ListClaimsPaid),eraNotRead.GetWords());
				Assert.AreEqual("D1110",claim.ListProcs.Single().ProcCodeBilled);
				Assert.AreEqual(50m,x835.InsPaid);
			}
		}

		[TestMethod]
		public void ALineWithADateThatIsNone_DoesNotGetTheClaims() {
			Hx835_Claim claim=ReadWith((_arrayClaim[1],_arrayClaim[1]+"~DTM*232*20261001~DTM*233*20261031"),(_arrayClaim[3],"DTM*472*20261340")).ListClaimsPaid.Single();
			Assert.AreEqual(DateTime.MinValue,claim.ListProcs[0].DateServiceStart);
			Assert.AreEqual(DateTime.MinValue,claim.ListProcs[0].DateServiceEnd);
			Assert.AreEqual(new DateTime(2026,10,1),claim.DateServiceStart);
		}

		[TestMethod]
		public void AnAmountThatIsShownOnly_IsReadAsItStands_AndShownEmpty() {
			Hx835_Claim claim=ReadWith((_arrayClaim[1],_arrayClaim[1]+"~MOA*O.5*1O~AMT*AU*1OO")).ListClaimsPaid.Single();
			CollectionAssert.AreEqual(new[] { "O.5","1O" },claim.ListAdjudicationInfo.Select(x => x.FieldValue).ToArray());
			Assert.AreEqual("1OO",claim.ListSupplementalInfo.Single().FieldValue);
			Assert.IsTrue(claim.ListAdjudicationInfo.Concat(claim.ListSupplementalInfo).All(x => x.GetValueShown()==""));
			claim=ReadWith((_arrayClaim[1],_arrayClaim[1]+"~MOA*0.5*10~AMT*AU*100")).ListClaimsPaid.Single();
			Assert.AreEqual("50.0%,10.00,100.00",string.Join(",",claim.ListAdjudicationInfo.Concat(claim.ListSupplementalInfo).Select(x => x.GetValueShown())));
		}

		[TestMethod]
		public void InThePayment_IsSaidAtTheEra_AndNothingIsProcessed() {
			foreach((string segment,string segmentNew,string place,string words) in new[] {
				(_arrayHead[0],"BPR*I*5O*C*CHK************20261020","BPR02","The amount of this payment can't be read: \"5O\"."),
				(_arrayHead[0],"BPR*I**C*CHK************20261020","BPR02","This ERA doesn't say how much was paid."),
				(_arrayHead[0],"","BPR02","This ERA doesn't say how much was paid."),
				(_arrayHead[0],"BPR*I*50*C*CHK************20261340","BPR16","The date of this payment can't be read: \"20261340\"."),
				(_arrayHead[1],"TRN*1**1999999999","TRN02","This ERA has no check number."),
				(_arrayHead[1],"","TRN02","This ERA has no check number."),
				(_arrayClaim[4],_arrayClaim[4]+"~PLB*1999999999*20261231*WO:SYNREF1*5*L6:SYNREF2*1.O","PLB06","The amount of a provider adjustment can't be read: \"1.O\"."),
				(_arrayClaim[4],_arrayClaim[4]+"~PLB*1999999999*20261331*WO:SYNREF1*5","PLB02","The date of a provider adjustment can't be read: \"20261331\"."),
				(_arrayHead[3],_arrayHead[3]+"~K3*SYNTHETIC NOTE","K3","This ERA has a part that Open PMS doesn't know (K3)."),
				(_arrayClaim[4],_arrayClaim[4]+"~PLB*1999999999*20261231*WO:SYNREF1*5~K3*SYNTHETIC NOTE","K3","This ERA has a part that Open PMS doesn't know (K3)."),
			})
			{
				X835 x835=ReadWith((segment,segmentNew));
				EraNotRead eraNotRead=x835.ListNotRead.Single();
				Assert.AreEqual(place,eraNotRead.Place);
				Assert.AreEqual(words+BY_HAND_ERA,eraNotRead.GetWords());
				Assert.AreEqual(EnumEraNotReadLeaves.Era,eraNotRead.Leaves);
				Assert.IsNull(eraNotRead.ClpSegmentIndex);
				Hx835_Claim claim=x835.ListClaimsPaid.Single();
				Assert.AreEqual(0,claim.ListNotRead.Count,place);
				Assert.AreEqual(eraNotRead.GetWords(),EraNotRead.GetReasonNotProcessed(claim));
				Assert.AreEqual(eraNotRead.GetWords(),EraNotRead.GetTextEra(x835));
				Assert.AreEqual(50m,claim.InsPaid);
				Assert.AreEqual(1,claim.ListProcs.Count);
			}
		}

		[TestMethod]
		public void ACodeWithoutItsType_IsRead_AndKeepsNothingFromBeingProcessed() {
			Hx835_Claim claim=ReadWith((_arrayClaim[2],"SVC*D1110*60*50**1")).ListClaimsPaid.Single();
			Assert.AreEqual("D1110",claim.ListProcs.Single().ProcCodeBilled);
			Assert.AreEqual(50m,claim.ListProcs.Single().InsPaid);
			Assert.AreEqual("SVC01",claim.ListNotRead.Single().Place);
			Assert.AreEqual("D1110 stands without its code type; it was read as the procedure code.",claim.ListNotRead.Single().GetWords());
			Assert.AreEqual(EnumEraNotReadLeaves.Nothing,claim.ListNotRead.Single().Leaves);
			Assert.AreEqual("",EraNotRead.GetReasonNotProcessed(claim));
		}

		[TestMethod]
		public void ManySentences_AreCutAfterTheFourthLine() {
			X835 x835=ReadWith((_arrayClaim[0],"CLP*1001*1*6O*5O*O*12*PCN1001*11"),(_arrayClaim[2],"SVC*AD:D1110*7O*8O**1"));
			string[] arrayLines=EraNotRead.GetTextClaims(x835.ListClaimsPaid).Split(new[] { "\r\n" },StringSplitOptions.None);
			Assert.AreEqual(4,arrayLines.Length);
			Assert.AreEqual("And 2 more.",arrayLines[3]);
		}

		///<summary>The claim's segments in every place but the guide's: nothing behind them is lost, and nothing is said.</summary>
		[TestMethod]
		public void SegmentsOutOfTheirOrder_CostNothing() {
			string[] arrayOther=new[] { "CAS*CO*45*10","NM1*QC*1*TESTPERSON*PAT****MI*SYNSUB1","NM1*IL*1*TESTPERSON*SUB****MI*SYNSUB1","MOA***MA15","REF*EA*SYNREC1","DTM*232*20261001","DTM*233*20261002","DTM*050*20261015",
				"PER*CX**TE*5035550101","AMT*AU*60","QTY*CA*1" };
			string[] arrayLines=new[] { "SVC*AD:D1110*30*25**1","LQ*HE*N130","CAS*CO*45*5","AMT*B6*30","REF*6R*p7","DTM*472*20261005","SVC*AD:D0120*30*25**1","DTM*472*20261006" };
			for(int i=0;i<arrayOther.Length;i++) {
				string[] arrayRotated=arrayOther.Skip(i).Concat(arrayOther.Take(i)).ToArray();
				X835 x835=Read(_arrayHead.Concat(new[] { "CLP*1001*1*60*50*0*12*PCN1001*11" }).Concat(i%2==0 ? arrayRotated : arrayRotated.Reverse()).Concat(arrayLines).Concat(_arrayClaim).ToArray());
				Assert.AreEqual(2,x835.ListClaimsPaid.Count);
				Hx835_Claim claim=x835.ListClaimsPaid[0];
				Assert.AreEqual(0,claim.ListNotRead.Count+x835.ListNotRead.Count,arrayRotated[0]);
				Assert.AreEqual(1,claim.ListClaimAdjustments.Count);
				Assert.AreEqual("PAT",claim.PatientName.Fname);
				Assert.AreEqual("SUB",claim.SubscriberName.Fname);
				Assert.AreEqual(1,claim.ListAdjudicationInfo.Count);
				Assert.IsTrue(claim.IsSplitClaim || claim.ListAdjudicationInfo[0].FieldValueRaw=="MA15");
				Assert.AreEqual(new DateTime(2026,10,1),claim.DateServiceStart);
				Assert.AreEqual(new DateTime(2026,10,6),claim.DateServiceEnd);
				Assert.AreEqual(new DateTime(2026,10,15),claim.DatePayerReceived);
				Assert.AreEqual(1,claim.ListSupplementalInfo.Count);
				Assert.AreEqual("D1110 25 7,D0120 25 0",string.Join(",",claim.ListProcs.Select(x => x.ProcCodeBilled+" "+x.InsPaid+" "+x.ProcNum)));
				Assert.AreEqual(1,claim.ListProcs[0].ListRemarks.Count);
				Assert.AreEqual(5m,claim.ListProcs[0].WriteoffAmt);
				Assert.AreEqual(new DateTime(2026,10,5),claim.ListProcs[0].DateServiceStart);
			}
		}

		[TestMethod]
		public void ASegmentAheadOfTheFirstClaim_CostsNothingOfThePayment() {
			string[] arrayHead=new[] { _arrayHead[0],_arrayHead[1],"DTM*405*20261020",_arrayHead[2],"N3*1 TEST WAY","N4*TESTVILLE*OR*97000","PER*BL*HELP DESK*TE*5035550100",_arrayHead[3] };
			for(int i=0;i<=arrayHead.Length;i++) {
				X835 x835=Read(arrayHead.Take(i).Concat(new[] { "NTE*ADD*SYNTHETIC NOTE" }).Concat(arrayHead.Skip(i)).Concat(_arrayClaim).ToArray());
				Assert.AreEqual("NTE",string.Join(",",x835.ListNotRead.Select(x => x.Place)),i.ToString());
				Assert.AreEqual("50 SYNTRACE SYNTHETIC TEST PAYER 1 TEST WAY TESTVILLE OR 97000 5035550100 SYNTHETIC DENTAL OFFICE",string.Join(" ",x835.InsPaid,x835.TransRefNum,x835.PayerName,x835.PayerAddress,
					x835.PayerCity,x835.PayerState,x835.PayerZip,x835.PayerContactInfoBL,x835.PayeeName));
				Assert.AreEqual(1,x835.ListClaimsPaid.Count);
			}
			//Of what can be there once the first counts, and a contact behind the payee is not the payer's.
			X835 x835Twice=Read(arrayHead.Concat(new[] { "N1*PR*OTHER PAYER","TRN*1*OTHER","BPR*I*7*C*CHK" }).Concat(_arrayClaim).ToArray());
			Assert.AreEqual("N1,TRN,BPR",string.Join(",",x835Twice.ListNotRead.Select(x => x.Place)));
			Assert.AreEqual("50 SYNTRACE SYNTHETIC TEST PAYER",x835Twice.InsPaid+" "+x835Twice.TransRefNum+" "+x835Twice.PayerName);
			X835 x835Payee=Read(arrayHead.Concat(new[] { "PER*BL*OTHER*TE*5035550199" }).Concat(_arrayClaim).ToArray());
			Assert.AreEqual("PER",x835Payee.ListNotRead.Single().Place);
			Assert.AreEqual("5035550100",x835Payee.PayerContactInfoBL);
		}

		[TestMethod]
		public void AClaimBehindAProviderAdjustment_IsRead() {
			X835 x835=Read(_arrayHead.Concat(_arrayClaim).Concat(new[] { "PLB*1999999999*20261231*WO:SYNREF1*5","K3*SYNTHETIC NOTE","LX*2" }).Concat(_arrayClaim.Select(x => x.Replace("CLP*1001","CLP*1002")))
				.Concat(new[] { "PLB*1999999999*20261231*WO:SYNREF2*6" }).ToArray());
			Assert.AreEqual("1001 1,1002 1",string.Join(",",x835.ListClaimsPaid.Select(x => x.ClaimTrackingNumber+" "+x.ListProcs.Count)));
			Assert.AreEqual("SYNREF1 5,SYNREF2 6",string.Join(",",x835.ListProvAdjustments.Select(x => x.RefIdentification+" "+x.AdjAmt)));
			Assert.AreEqual("K3",x835.ListNotRead.Single().Place);
			Assert.AreEqual(0,x835.ListClaimsPaid.Sum(x => x.ListNotRead.Count));
		}

		[TestMethod]
		public void ASegmentThatIsNotExpected_CostsNoLineBehindIt() {
			foreach(string segment in new[] { _arrayClaim[0],_arrayClaim[1],_arrayClaim[2],_arrayClaim[3] }) {
				X835 x835=Read(_arrayHead.Concat(_arrayClaim.SelectMany(x => x==segment ? new[] { x,"K3*SYNTHETIC NOTE" } : new[] { x })).Concat(new[] { "SVC*AD:D0120*30*25**1","DTM*472*20261006" }).ToArray());
				Hx835_Claim claim=x835.ListClaimsPaid.Single();
				Assert.AreEqual("PAT",claim.PatientName.Fname);
				Assert.AreEqual("D1110,D0120",string.Join(",",claim.ListProcs.Select(x => x.ProcCodeBilled)));
				Assert.AreEqual(new DateTime(2026,10,5),claim.ListProcs[0].DateServiceStart);
				Assert.AreEqual(10m,claim.ListProcs[0].WriteoffAmt);
				Assert.AreEqual("This claim has a part that Open PMS doesn't know (K3)."+BY_HAND_CLAIM,claim.ListNotRead.Single().GetWords(),segment);
				Assert.AreEqual(0,x835.ListNotRead.Count);
			}
		}

		///<summary>Our number of the line comes back from the payer. One that is none kept the ERA from opening; the procedure is found without it.</summary>
		[TestMethod]
		public void ALineNumberThatIsNone_IsLeftOut() {
			foreach((string number,string numbers) in new[] { ("p50","50 0 0 0"),("P50","50 0 0 0"),("x53/1/61","53 1 61 0"),("y53/2/61","53 2 0 61"),("p5O","0 0 0 0"),("x53/1/6I","0 0 0 0"),("x53/I/61","0 0 0 0"),
				("x53/1","0 0 0 0"),("p99999999999999999999","0 0 0 0"),("p","0 0 0 0"),("12","0 0 0 0") })
			{
				Hx835_Claim claim=ReadWith((_arrayClaim[4],_arrayClaim[4]+"~REF*6R*"+number)).ListClaimsPaid.Single();
				Hx835_Proc proc=claim.ListProcs.Single();
				Assert.AreEqual(numbers,proc.ProcNum+" "+proc.PlanOrdinal+" "+proc.PlanNum+" "+proc.PartialPlanNum,number);
				Assert.AreEqual(50m,proc.InsPaid);
				Assert.AreEqual(0,claim.ListNotRead.Count);
			}
		}

		///<summary>The adjustment is there, with its amount as it stands, so its reason is not lost.</summary>
		[TestMethod]
		public void AnAdjustmentWithAnAmountThatIsNone_StaysInTheList() {
			Hx835_Claim claim=ReadWith((_arrayClaim[4],"CAS*CO*45*1O**96*5*2*0**97*")).ListClaimsPaid.Single();
			Assert.AreEqual("CO45 ,CO96 5.00",string.Join(",",claim.ListProcs.Single().ListProcAdjustments.Select(x => x.AdjCode+x.ReasonCode+" "+x.GetAmountShown())));
			Assert.AreEqual("-5.00",claim.ListProcs.Single().ListProcAdjustments[1].GetAmountShown(isNegative:true));
			Assert.AreEqual(5m,claim.WriteoffAmt);
		}

		[TestMethod]
		public void WhatCanBeInAClaimOnce_IsNotExpectedASecondTime() {
			foreach((string first,string second) in new[] { (_arrayClaim[1],"NM1*QC*1*OTHERPERSON*SAM****MI*SYNSUB2"),("NM1*IL*1*TESTPERSON*SUB****MI*SYNSUB1","NM1*IL*1*OTHERPERSON*SAM****MI*SYNSUB2"),
				("NM1*82*1*TESTDOCTOR*ANN****XX*1999999999","NM1*82*1*TESTDOCTOR*BEN****XX*1999999999"),("MOA***MA01","MOA***MA02"),("MIA*1*2","MIA*1*3") })
			{
				Hx835_Claim claim=Read(_arrayHead.Concat(new[] { _arrayClaim[0],first,second }).Concat(_arrayClaim.Skip(first==_arrayClaim[1] ? 2 : 1)).ToArray()).ListClaimsPaid.Single();
				Assert.AreEqual(first.Substring(0,3),claim.ListNotRead.Single().Place);
				Assert.AreEqual(EnumEraNotReadLeaves.Claim,claim.ListNotRead.Single().Leaves);
				Assert.AreEqual("PAT",claim.PatientName.Fname);
				Assert.AreNotEqual("SAM",claim.SubscriberName.Fname);
				Assert.IsFalse(claim.ListAdjudicationInfo.Any(x => x.FieldValueRaw=="MA02" || x.FieldValueRaw=="3"));
				Assert.AreEqual(1,claim.ListProcs.Count);
			}
		}

		///<summary>What stands where a segment's name belongs can be a patient's name: it is not repeated.</summary>
		[TestMethod]
		public void APartWithoutASegmentsName_IsSaidWithoutIt() {
			foreach(string segment in new[] { "SAMPLE JANE","jd*1","NOTE*1" }) {
				Hx835_Claim claim=ReadWith((_arrayClaim[1],_arrayClaim[1]+"~"+segment)).ListClaimsPaid.Single();
				Assert.AreEqual("",claim.ListNotRead.Single().Place);
				Assert.AreEqual("This claim has a part that Open PMS doesn't know."+BY_HAND_CLAIM,claim.ListNotRead.Single().GetWords());
			}
			X835 x835=ReadWith((_arrayHead[3],_arrayHead[3]+"~SAMPLE JANE"));
			Assert.AreEqual("This ERA has a part that Open PMS doesn't know."+BY_HAND_ERA,x835.ListNotRead.Single().GetWords());
		}

		///<summary>The report ERAs Automatically Processed, with Show $0 Payments off. An amount that can't be read is stored as 0.</summary>
		[TestMethod]
		public void AnEraWhoseAmountCannotBeRead_IsNoZeroPayment() {
			foreach((string amount,bool isHidden) in new[] { ("BPR*I*0*C*CHK",true),("BPR*I*5O*C*CHK",false),("BPR*I**C*CHK",false) }) {
				string message=Interchange("HP",("0001",_arrayHead.Concat(_arrayClaim).ToArray()),("0002",new[] { amount }.Concat(_arrayHead.Skip(1)).Concat(_arrayClaim).ToArray()));
				Assert.AreEqual(isHidden,Etrans835s.IsHiddenForAutoProcessedReport(new Etrans835 { InsPaid=0 },message,"0002",doShowPreAuths:true,doShowZeroPayments:false),amount);
				Assert.IsFalse(Etrans835s.IsHiddenForAutoProcessedReport(new Etrans835 { InsPaid=0 },message,"0002",doShowPreAuths:true,doShowZeroPayments:true));
			}
		}

		#region Which payment of the file
		private static (string,string[]) Payment(string number,string trace) {
			return (number,_arrayHead.Concat(_arrayClaim).Select(x => x.Replace("SYNTRACE",trace)).ToArray());
		}

		[TestMethod]
		public void PaymentsWithTheSameNumber_AreEachFound() {
			string message=Interchange("HP",Payment("0001","A"),Payment("0002","B"),Payment("0002","C"),Payment("0004","D"),Payment("0002","E"));
			List<string> listIds=new X12object(message).GetTranSetIds();
			CollectionAssert.AreEqual(new[] { "0001","0002","0002 (2)","0004","0002 (3)" },listIds);
			Assert.AreEqual("ABCDE",string.Concat(listIds.Select(x => Read(message,x).TransRefNum)));
			Assert.AreEqual("0002",Read(message,"0002 (2)").ControlId);
			Assert.AreEqual("A",Read(message,"").TransRefNum);//a row of 14.2 and older
			Assert.AreEqual(5,listIds.Select(x => Read(message,x).ListClaimsPaid.Single().ClpSegmentIndex).Distinct().Count());
		}

		[TestMethod]
		public void PaymentsOfSeveralGroupsAndInterchanges_AreFound() {
			string message=Interchange("HP",Payment("0001","A")).Replace("IEA*",Group("HP",Payment("0001","B"))+"IEA*")+Interchange("HP",Payment("0001","C"),Payment("0002","D"));
			X12object x12object=new X12object(message);
			Assert.IsTrue(X835.Is835(x12object));
			CollectionAssert.AreEqual(new[] { "0001","0001 (2)","0001 (3)","0002" },x12object.GetTranSetIds());
			Assert.AreEqual("ABCD",string.Concat(x12object.GetTranSetIds().Select(x => Read(message,x).TransRefNum)));
			//a group that is no 835 is not one of them
			message=Interchange("FA",("0001",new[] { "AK1*HC*1" }))+Interchange("HP",Payment("0001","A"));
			Assert.IsTrue(X835.Is835(new X12object(message)));
			CollectionAssert.AreEqual(new[] { "0001" },new X12object(message).GetTranSetIds());
			Assert.IsFalse(X835.Is835(new X12object(Interchange("FA",("0001",new[] { "AK1*HC*1" })))));
		}

		///<summary>Each interchange names its own separators in ISA.</summary>
		[TestMethod]
		public void AnInterchangeWithOtherSeparators_IsRead() {
			string messageSecond=Interchange("HP",Payment("0001","B"),Payment("0002","C")).Replace('*','|').Replace('~','!').Replace(':','>');
			string message=Interchange("HP",Payment("0001","A"))+messageSecond+Interchange("HP",Payment("0003","D"));
			X12object x12object=new X12object(message);
			CollectionAssert.AreEqual(new[] { "0001","0001 (2)","0002","0003" },x12object.GetTranSetIds());
			foreach(string tranSetId in x12object.GetTranSetIds()) {
				X835 x835=Read(message,tranSetId);
				Assert.AreEqual("",EraNotRead.GetReasonNotProcessed(x835.ListClaimsPaid.Single()),tranSetId);
				Assert.AreEqual("D1110",x835.ListClaimsPaid.Single().ListProcs.Single().ProcCodeBilled);
				Assert.AreEqual(50m,x835.InsPaid);
			}
			Assert.AreEqual("ABCD",string.Concat(x12object.GetTranSetIds().Select(x => Read(message,x).TransRefNum)));
			CollectionAssert.AreEqual(Enumerable.Range(0,x12object.Segments.Count).ToList(),x12object.Segments.Select(x => x.SegmentIndex).ToList());
		}

		[TestMethod]
		public void WhichOfThePaymentsWithTheSameNumber_ForRowsOfBeforeTheCount() {
			List<Etrans> Rows(params (long,string)[] arrayRows) => arrayRows.Select(x => new Etrans { EtransNum=x.Item1,TranSetId835=x.Item2 }).ToList();
			List<Etrans> listRows=Rows((9,"0004"),(8,"0002"),(7,"0002"),(6,"0001"));
			Assert.AreEqual(0,EraTransactions.GetNth("0002",2,7,listRows,isRandomKeys:false));
			Assert.AreEqual(1,EraTransactions.GetNth("0002",2,8,listRows,isRandomKeys:false));
			Assert.AreEqual(-1,EraTransactions.GetNth("0002",2,8,listRows,isRandomKeys:true));
			Assert.AreEqual(-1,EraTransactions.GetNth("0002",3,8,listRows,isRandomKeys:false),"One row was deleted.");
			//stored with the count
			Assert.AreEqual(0,EraTransactions.GetNth("0002",2,7,Rows((7,"0002"),(8,"0002 (2)")),isRandomKeys:true));
			Assert.AreEqual("This file has 2 payments with the same number, and it can't be told which of them this is. Compare the amount and the check number.",EraTransactions.GetTextCannotTell(2));
		}
		#endregion Which payment of the file

		[TestMethod]
		public void AProviderAdjustment_IsShownWithoutWhatCannotBeRead() {
			X835 x835=Read(_arrayHead.Concat(_arrayClaim).Concat(new[] { "PLB*1999999999*20261331*WO:SYNREF1*5*L6:SYNREF2*1.O","PLB*1999999999**WO:SYNREF3*7","PLB*1999999999*20261231*WO:SYNREF4*8" }).ToArray());
			CollectionAssert.AreEqual(new[] { " 5.00"," "," 7.00",new DateTime(2026,12,31).ToShortDateString()+" 8.00" },
				x835.ListProvAdjustments.Select(x => x.GetFiscalPeriodShown()+" "+x.GetAmountShown()).ToArray());
		}
	}
}

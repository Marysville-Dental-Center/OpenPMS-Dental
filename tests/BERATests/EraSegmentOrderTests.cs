#nullable enable
// Which segments X835 takes for what: a payer that leaves out its address, several provider adjustments in one PLB, the date of receipt, the
// provider of a group of claims, a segment that is not expected. Synthetic messages, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BERATests {
	[TestClass]
	public class EraSegmentOrderTests {
		private static readonly string[] _arrayPayment=new[] { "BPR*I*100*C*CHK************20261020","TRN*1*SYNTRACE*1999999999","DTM*405*20261020" };
		private static readonly string[] _arrayPayer=new[] { "N1*PR*SYNTHETIC TEST PAYER*XV*SYN01","N3*1 TEST WAY*SUITE 2","N4*TESTVILLE*OR*97000" };
		private const string PAYEE="N1*PE*SYNTHETIC DENTAL OFFICE*XX*1999999999";

		private static string[] Claim(string number,params string[] arrayDates) {
			return new[] { "CLP*"+number+"*1*60*50*0*12*PCN"+number+"*11","NM1*QC*1*TESTPERSON*PAT****MI*SYNSUB1" }.Concat(arrayDates).Concat(new[] { "SVC*AD:Z0120*60*50**1","DTM*472*20261005" }).ToArray();
		}

		private static X835 Read(params string[][] arrayParts) {
			string isa="ISA*00*"+"".PadRight(10)+"*00*"+"".PadRight(10)+"*ZZ*"+"SYNTHPAYER".PadRight(15)+"*ZZ*"+"SYNTHOFFICE".PadRight(15)+"*261020*1200*^*00501*000000001*0*T*:";
			List<string> listSegments=arrayParts.SelectMany(x => x).ToList();
			string message=string.Join("~",new[] { isa,"GS*HP*SYNTHPAYER*SYNTHOFFICE*20261020*1200*1*X*005010X221A1","ST*835*0001" }.Concat(listSegments)
				.Concat(new[] { "SE*"+(listSegments.Count+2)+"*0001","GE*1*1","IEA*1*000000001" }))+"~";
			//attached to a claim each, so that no database is asked
			List<Etrans835Attach> listAttaches=Enumerable.Range(0,listSegments.Count+6).Select(x => new Etrans835Attach { EtransNum=1,ClaimNum=1,ClpSegmentIndex=x }).ToList();
			return new X835(new Etrans { EtransNum=1 },message,"0001",listAttaches);
		}

		private static string PayerOf(X835 x835) {
			return string.Join("|",x835.PayerName,x835.PayerId,x835.PayerAddress,x835.PayerCity,x835.PayerState,x835.PayerZip);
		}

		private static string PayeeOf(X835 x835) {
			return string.Join("|",x835.PayeeName,x835.PayeeIdType,x835.PayeeId);
		}

		private static string ClaimsOf(X835 x835) {
			return string.Join(",",x835.ListClaimsPaid.Select(x => x.ClaimTrackingNumber));
		}

		[TestMethod]
		public void Payer_WithItsAddress() {
			X835 x835=Read(_arrayPayment,_arrayPayer,new[] { "REF*2U*SYN02","PER*BL**TE*5035550100",PAYEE,"N3*2 OTHER WAY","N4*OTHERVILLE*WA*98000","REF*PQ*SYNPAYEE","LX*1" },Claim("1001"));
			Assert.AreEqual("SYNTHETIC TEST PAYER|SYN01|1 TEST WAY SUITE 2|TESTVILLE|OR|97000",PayerOf(x835));
			Assert.AreEqual("5035550100",x835.PayerContactInfoBL);
			Assert.AreEqual("SYNTHETIC DENTAL OFFICE|NPI|1999999999",PayeeOf(x835));
			Assert.AreEqual("1001",ClaimsOf(x835));
		}

		[TestMethod]
		public void Payer_WithoutAddress_DoesNotTakeThePayeesOrTheClaims() {
			X835 x835=Read(_arrayPayment,new[] { _arrayPayer[0],PAYEE,"N3*2 OTHER WAY","N4*OTHERVILLE*WA*98000","LX*1" },Claim("1001"),Claim("1002"));
			Assert.AreEqual("SYNTHETIC TEST PAYER|SYN01||||",PayerOf(x835));
			Assert.AreEqual("SYNTHETIC DENTAL OFFICE|NPI|1999999999",PayeeOf(x835));
			Assert.AreEqual("1001,1002",ClaimsOf(x835));
			//no address on either side: the segments behind it are LX and the first claim's CLP
			x835=Read(_arrayPayment,new[] { _arrayPayer[0],"LX*1" },Claim("1001"),Claim("1002"));
			Assert.AreEqual("SYNTHETIC TEST PAYER|SYN01||||",PayerOf(x835));
			Assert.AreEqual("1001,1002",ClaimsOf(x835));
		}

		[TestMethod]
		public void Payer_WithAPartOfItsAddress_KeepsItsContact() {
			X835 x835=Read(_arrayPayment,new[] { _arrayPayer[0],_arrayPayer[2],"REF*2U*SYN02","PER*BL**TE*5035550100",PAYEE,"LX*1" },Claim("1001"));
			Assert.AreEqual("SYNTHETIC TEST PAYER|SYN01||TESTVILLE|OR|97000",PayerOf(x835));
			Assert.AreEqual("5035550100",x835.PayerContactInfoBL);
			x835=Read(_arrayPayment,new[] { _arrayPayer[0],_arrayPayer[1],PAYEE,"LX*1" },Claim("1001"));
			Assert.AreEqual("SYNTHETIC TEST PAYER|SYN01|1 TEST WAY SUITE 2|||",PayerOf(x835));
			Assert.AreEqual("SYNTHETIC DENTAL OFFICE|NPI|1999999999",PayeeOf(x835));
		}

		[TestMethod]
		public void NoPayerAndNoTrace_AreEmpty_AndNothingElseIsTakenForThem() {
			X835 x835=Read(new[] { _arrayPayment[0],PAYEE,"N3*2 OTHER WAY","N4*OTHERVILLE*WA*98000","LX*1" },Claim("1001"));
			Assert.AreEqual("",x835.TransRefNum);
			Assert.AreEqual("|||||",PayerOf(x835));
			Assert.AreEqual("SYNTHETIC DENTAL OFFICE|NPI|1999999999",PayeeOf(x835));
			Assert.AreEqual("1001",ClaimsOf(x835));
		}

		[TestMethod]
		public void ProviderAdjustments_EachHasItsOwnReference() {
			X835 x835=Read(_arrayPayment,_arrayPayer,new[] { PAYEE,"LX*1" },Claim("1001"),new[] { "PLB*1999999999*20261231*WO:SYNREF1*25*L6:SYNREF2*-1*72*4" });
			CollectionAssert.AreEqual(new[] { "WO SYNREF1 25","L6 SYNREF2 -1","72  4" },x835.ListProvAdjustments.Select(x => FormattableString.Invariant($"{x.ReasonCode} {x.RefIdentification} {x.AdjAmt}")).ToArray());
		}

		[TestMethod]
		public void Contact_AnExtensionBelongsToTheNumberBeforeIt() {
			foreach((string numbers,string expected) in new[] { ("TE*5035550100*EX*12*TE*5035550101","5035550100 x12 or 5035550101"),("TE*5035550100*TE*5035550101*EX*12","5035550100 or 5035550101 x12"),
				("TE*5035550100*EM*help@example.com","5035550100 or help@example.com"),("TE*5035550100","5035550100") })
			{
				Assert.AreEqual(expected,Read(_arrayPayment,_arrayPayer,new[] { "PER*BL**"+numbers,PAYEE,"LX*1" },Claim("1001")).PayerContactInfoBL);
			}
		}

		[TestMethod]
		public void LineOfOneDay_DoesNotEndWithTheClaim() {
			Hx835_Claim claim=Read(_arrayPayment,_arrayPayer,new[] { PAYEE,"LX*1" },Claim("1001","DTM*232*20261001","DTM*233*20261031")).ListClaimsPaid.Single();
			Assert.AreEqual(new DateTime(2026,10,5),claim.ListProcs[0].DateServiceStart);
			Assert.AreEqual(new DateTime(2026,10,5),claim.ListProcs[0].DateServiceEnd);
			Assert.AreEqual(new DateTime(2026,10,31),claim.DateServiceEnd);
		}

		[TestMethod]
		public void DateOfReceipt_IsRead_WhereverItStandsAmongTheDates() {
			DateTime dateReceived=new DateTime(2026,10,15);
			foreach(string[] arrayDates in new[] { new[] { "DTM*050*20261015" },new[] { "DTM*232*20261001","DTM*233*20261002","DTM*050*20261015" },new[] { "DTM*050*20261015","DTM*232*20261001","DTM*233*20261002" },
				new[] { "DTM*036*20261231","DTM*050*20261015" } })
			{
				Hx835_Claim claim=Read(_arrayPayment,_arrayPayer,new[] { PAYEE,"LX*1" },Claim("1001",arrayDates)).ListClaimsPaid.Single();
				Assert.AreEqual(dateReceived,claim.DatePayerReceived,string.Join("~",arrayDates));
				Assert.AreEqual(1,claim.ListProcs.Count);
				Assert.AreEqual(new DateTime(2026,10,5),claim.DateServiceEnd);
				Assert.AreEqual(arrayDates.Length>2 ? new DateTime(2026,10,1) : new DateTime(2026,10,5),claim.DateServiceStart);
			}
		}

		[TestMethod]
		public void DateOfReceipt_ThatIsNone_StaysEmpty_AndTheEraOpens() {
			foreach(string date in new[] { "00000000","20261315","2026","","18000101" }) {
				Assert.AreEqual(DateTime.MinValue,Read(_arrayPayment,_arrayPayer,new[] { PAYEE,"LX*1" },Claim("1001","DTM*050*"+date)).ListClaimsPaid.Single().DatePayerReceived,date);
			}
		}

		[TestMethod]
		public void Provider_IsThatOfItsGroup_ForAllClaimsOfTheGroup() {
			X835 x835=Read(_arrayPayment,_arrayPayer,new[] { PAYEE,"LX*1","TS3*1777777777*11*20261231*2*120" },Claim("1001"),Claim("1002"),new[] { "LX*2" },Claim("1003"),
				new[] { "LX*3","TS3*1888888888*11*20261231*1*60" },Claim("1004"));
			CollectionAssert.AreEqual(new[] { "1777777777","1777777777","","1888888888" },x835.ListClaimsPaid.Select(x => x.Npi).ToArray());
		}

		[TestMethod]
		public void UnexpectedSegment_WhatStandsBehindItIsRead_AndItsClaimIsMarked() {
			X835 x835=Read(_arrayPayment,_arrayPayer,new[] { PAYEE,"LX*1" },Claim("1001"),new[] { "K3*SYNTHETIC NOTE" },Claim("1002"),new[] { "LX*2" },Claim("1003"),
				new[] { "PLB*1999999999*20261231*WO:SYNREF1*5","K3*SYNTHETIC NOTE","PLB*1999999999*20261231*WO:SYNREF2*6" });
			Assert.AreEqual("1001,1002,1003",ClaimsOf(x835));
			CollectionAssert.AreEqual(new[] { 1,0,0 },x835.ListClaimsPaid.Select(x => x.ListNotRead.Count).ToArray());
			Assert.AreEqual(1,x835.ListNotRead.Count,"The one between the provider adjustments.");
			CollectionAssert.AreEqual(new[] { "SYNREF1","SYNREF2" },x835.ListProvAdjustments.Select(x => x.RefIdentification).ToArray());
		}

		[TestMethod]
		public void UnexpectedSegment_BeforeTheFirstClaim_MarksTheEra() {
			X835 x835=Read(_arrayPayment,_arrayPayer,new[] { PAYEE,"K3*SYNTHETIC NOTE","LX*1" },Claim("1001"),Claim("1002"));
			Assert.AreEqual("1001,1002",ClaimsOf(x835));
			Assert.AreEqual("K3",x835.ListNotRead.Single().Place);
			Assert.IsTrue(x835.ListClaimsPaid.All(x => EraNotRead.GetReasonNotProcessed(x)!=""));
		}
	}
}

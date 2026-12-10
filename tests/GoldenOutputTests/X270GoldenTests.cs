// CH-270 (docs/specs/clearinghouse-followups.md, section 8; docs/port-notes/CH-270.md): the 270 eligibility inquiry the program writes. For the
// OpenPMS API connection it is 5010 (005010X279A1), compared byte for byte with the texts below, written from the segment structure (a subscriber
// and a dependent request, the envelope as CH-API sets it: ZZ / OPENPMSAPI). Every other connection keeps the 4010 270, compared with the fixtures
// recorded from the program before the change (dates, times and batch numbers as tokens). The fixture database's practice, provider, carrier,
// plan and subscriber; the dependent is made up here. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace GoldenOutputTests {
	[TestClass]
	public class X270GoldenTests {
		private const int BATCH_NUM=7;
		private static readonly DateTime _dateTimeNow=new DateTime(2026,12,10,9,30,15);

		[TestInitialize]
		public void TestInitialize() {
			GoldenDb.Begin();
		}

		///<summary>The fixture claim's patient, plan, subscription, carrier and billing provider: the subscriber's own request.</summary>
		private sealed class Request {
			public Carrier Carrier=null!;
			public Provider ProvBill=null!;
			public InsPlan InsPlan=null!;
			public InsSub InsSub=null!;
			public Patient Subscriber=null!;
		}

		private static Request GetRequest() {
			Claim claim=Claims.GetClaim(GoldenData.ClaimNum);
			Request request=new Request();
			request.InsPlan=InsPlans.GetPlan(claim.PlanNum,new List<InsPlan>());
			request.InsSub=InsSubs.GetSub(claim.InsSubNum,null);
			request.Carrier=Carriers.GetCarrier(request.InsPlan.CarrierNum);
			request.Subscriber=Patients.GetPat(claim.PatNum);
			request.ProvBill=Providers.GetProv(Providers.GetBillingProvNum(request.Subscriber.PriProv,request.Subscriber.ClinicNum));
			return request;
		}

		///<summary>A made-up dependent of the subscriber (not in the database: the writer reads only its name and birth date).</summary>
		private static Patient GetDependent() {
			return new Patient { PatNum=987654,LName="Goldtest",FName="Cora",MiddleI="J",Birthdate=new DateTime(2016,7,4) };
		}

		///<summary>The fixture's 5010 clearinghouse as the OpenPMS API connection, with the receiver CH-API fills in (ZZ / OPENPMSAPI).</summary>
		private static Clearinghouse GetApiClearinghouse() {
			Clearinghouse clearinghouseClin=Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(GoldenData.ClearinghouseNum5010),0).Copy();
			clearinghouseClin.CommBridge=EclaimsCommBridge.OpenPmsApi;
			clearinghouseClin.ISA07=OpenPmsApiClearinghouse.ReceiverQualifier;
			clearinghouseClin.ISA08=OpenPmsApiClearinghouse.ReceiverId;
			clearinghouseClin.GS03=OpenPmsApiClearinghouse.ReceiverId;
			return clearinghouseClin;
		}

		private static string Generate5010(Request request,Patient patForRequest) {
			Clearinghouse clearinghouseClin=GetApiClearinghouse();
			X12Sender sender=X12Sender.GetSender(clearinghouseClin,0);
			return X270.GenerateMessageText5010(clearinghouseClin,request.Carrier,request.ProvBill,null,request.InsPlan,request.Subscriber,request.InsSub,
				patForRequest,sender,BATCH_NUM,_dateTimeNow);
		}

		private static string Lines(params string[] arrayLines) {
			return string.Concat(arrayLines.Select(x => x+"\r\n"));
		}

		///<summary>The 270's date, time and control numbers as tokens: ISA09, ISA10, ISA13, GS04, GS05, GS06, BHT04, BHT05, the DTP's date (307 in
		///4010, 291 in 5010), TRN02 in 5010 (the batch number), GE02 and IEA02. Nothing else changes.</summary>
		public static string Normalise(string x12) {
			string[] arrayLines=x12.Split(new[] { "\r\n" },StringSplitOptions.None);
			for(int i=0;i<arrayLines.Length;i++) {
				string[] arrayElements=arrayLines[i].TrimEnd('~').Split('*');
				switch(arrayElements[0]) {
					case "ISA":
						arrayElements[9]="@ISA09@";
						arrayElements[10]="@ISA10@";
						arrayElements[13]="@ISA13@";
						break;
					case "GS":
						arrayElements[4]="@GS04@";
						arrayElements[5]="@GS05@";
						arrayElements[6]="@GS06@";
						break;
					case "BHT":
						arrayElements[4]="@BHT04@";
						arrayElements[5]="@BHT05@";
						break;
					case "DTP":
						arrayElements[3]="@DTP03@";
						break;
					case "TRN":
						if(x12.Contains("005010X279A1")) {
							arrayElements[2]="@TRN02@";
						}
						break;
					case "GE":
						arrayElements[2]="@GE02@";
						break;
					case "IEA":
						arrayElements[2]="@IEA02@";
						break;
					default:
						continue;
				}
				arrayLines[i]=string.Join("*",arrayElements)+(arrayLines[i].EndsWith("~") ? "~" : "");
			}
			return string.Join("\r\n",arrayLines);
		}

		private static readonly string _expected5010Subscriber=Lines(
			"ISA*00*          *00*          *ZZ*991234567      *ZZ*OPENPMSAPI     *261210*0930*^*00501*000000007*0*T*:~",
			"GS*HS*991234567*OPENPMSAPI*20261210*0930*7*X*005010X279A1~",
			"ST*270*0001*005010X279A1~",
			"BHT*0022*13*0001*20261210*093015~",
			"HL*1**20*1~",
			"NM1*PR*2*SYNTHETIC MUTUAL DENTAL*****PI*ZZ123~",
			"HL*2*1*21*1~",
			"NM1*1P*1*GOLDSMITH*GRACE*R***XX*1234567893~",
			"REF*TJ*123456789~",
			"N3*100 EXAMPLE WAY*SUITE 2~",
			"N4*EXAMPLETON*OR*97000~",
			"PRV*PE*PXC*1223G0001X~",
			"HL*3*2*22*0~",
			"TRN*1*7*1123456789~",
			"NM1*IL*1*GOLDTEST*AVA*Q***MI*SUB0001~",
			"REF*6P*GRP100~",
			"DMG*D8*19800203~",
			"DTP*291*D8*20261210~",
			"EQ*35~",
			"SE*18*0001~",
			"GE*1*7~",
			"IEA*1*000000007~");

		private static readonly string _expected5010Dependent=Lines(
			"ISA*00*          *00*          *ZZ*991234567      *ZZ*OPENPMSAPI     *261210*0930*^*00501*000000007*0*T*:~",
			"GS*HS*991234567*OPENPMSAPI*20261210*0930*7*X*005010X279A1~",
			"ST*270*0001*005010X279A1~",
			"BHT*0022*13*0001*20261210*093015~",
			"HL*1**20*1~",
			"NM1*PR*2*SYNTHETIC MUTUAL DENTAL*****PI*ZZ123~",
			"HL*2*1*21*1~",
			"NM1*1P*1*GOLDSMITH*GRACE*R***XX*1234567893~",
			"REF*TJ*123456789~",
			"N3*100 EXAMPLE WAY*SUITE 2~",
			"N4*EXAMPLETON*OR*97000~",
			"PRV*PE*PXC*1223G0001X~",
			"HL*3*2*22*1~",
			"NM1*IL*1*GOLDTEST*AVA*Q***MI*SUB0001~",
			"REF*6P*GRP100~",
			"DMG*D8*19800203~",
			"HL*4*3*23*0~",
			"TRN*1*7*1123456789~",
			"NM1*03*1*GOLDTEST*CORA*J~",
			"DMG*D8*20160704~",
			"DTP*291*D8*20261210~",
			"EQ*35~",
			"SE*21*0001~",
			"GE*1*7~",
			"IEA*1*000000007~");

		[TestMethod]
		public void X270_5010_Subscriber_ByteForByte() {
			Request request=GetRequest();
			Assert.AreEqual(_expected5010Subscriber,Generate5010(request,request.Subscriber));
		}

		[TestMethod]
		public void X270_5010_Dependent_ByteForByte() {
			Request request=GetRequest();
			Assert.AreEqual(_expected5010Dependent,Generate5010(request,GetDependent()));
		}

		///<summary>A plan without a group number (Medicaid) has no REF*6P; a provider that is not a person has no first or middle name; a middle
		///name left empty is not written as an empty element at the end of the dependent's name.</summary>
		[TestMethod]
		public void X270_5010_NoGroupNumber_OrganisationProvider_NoMiddleName() {
			Request request=GetRequest();
			request.InsPlan=request.InsPlan.Copy();
			request.InsPlan.GroupNum="";
			request.ProvBill=request.ProvBill.Copy();
			request.ProvBill.IsNotPerson=true;
			request.ProvBill.LName="Golden Synthetic Dental Group";
			Patient patientDependent=GetDependent();
			patientDependent.MiddleI="";
			List<string> listLines=Generate5010(request,patientDependent).Split(new[] { "\r\n" },StringSplitOptions.RemoveEmptyEntries).ToList();
			Assert.IsFalse(listLines.Any(x => x.StartsWith("REF*6P*")),"No group number.");
			Assert.AreEqual("NM1*1P*2*GOLDEN SYNTHETIC DENTAL GROUP*****XX*1234567893~",listLines.Single(x => x.StartsWith("NM1*1P*")));
			Assert.AreEqual("NM1*03*1*GOLDTEST*CORA~",listLines.Single(x => x.StartsWith("NM1*03*")));
			Assert.AreEqual("SE*20*0001~",listLines.Single(x => x.StartsWith("SE*")));
		}

		///<summary>The connection chooses the writer: GenerateMessageText (as x270Controller calls it) writes 5010 for the OpenPMS API, with a batch
		///number taken from the clearinghouse in GS06 (which a late 271 is matched by), and 4010 for any other connection.</summary>
		[TestMethod]
		public void GenerateMessageText_TheConnectionChoosesTheVersion() {
			Request request=GetRequest();
			Clearinghouse clearinghouseApi=GetApiClearinghouse();
			string x270Api=X270.GenerateMessageText(clearinghouseApi,request.Carrier,request.ProvBill,null,request.InsPlan,request.Subscriber,
				request.InsSub,request.Subscriber);
			Assert.AreEqual(Normalise(_expected5010Subscriber),Normalise(x270Api));
			int? groupControlNumber=OpenPmsApiClearinghouse.GetGroupControlNumber(x270Api);
			Assert.IsNotNull(groupControlNumber);
			Assert.IsTrue(x270Api.Contains("*"+groupControlNumber.Value.ToString().PadLeft(9,'0')+"*0*T*:~"),"ISA13 is the batch number.");
			Assert.IsTrue(x270Api.Contains("TRN*1*"+groupControlNumber.Value+"*"),"The trace is the batch number.");
			foreach(EclaimsCommBridge commBridge in new[] { EclaimsCommBridge.None,EclaimsCommBridge.ClaimConnect,EclaimsCommBridge.EDS,
				EclaimsCommBridge.WebMD })
			{
				Clearinghouse clearinghouseOther=clearinghouseApi.Copy();
				clearinghouseOther.CommBridge=commBridge;
				string x270Other=X270.GenerateMessageText(clearinghouseOther,request.Carrier,request.ProvBill,null,request.InsPlan,request.Subscriber,
					request.InsSub,request.Subscriber);
				StringAssert.Contains(x270Other,"*U*00401*",commBridge.ToString());
				StringAssert.Contains(x270Other,"*X*004010X092~",commBridge.ToString());
				Assert.IsFalse(x270Other.Contains("005010"),commBridge.ToString());
			}
		}

		///<summary>Other connections: the 4010 270 as before (the fixtures were recorded from the program before CH-270).</summary>
		[TestMethod]
		public void X270_4010_Subscriber_Unchanged() {
			Request request=GetRequest();
			Clearinghouse clearinghouseClin=Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(GoldenData.ClearinghouseNum4010),0);
			string x270=X270.GenerateMessageText(clearinghouseClin,request.Carrier,request.ProvBill,null,request.InsPlan,request.Subscriber,request.InsSub,
				request.Subscriber);
			Golden.AssertText("x270-4010-subscriber.txt",Normalise(x270));
		}

		[TestMethod]
		public void X270_4010_Dependent_Unchanged() {
			Request request=GetRequest();
			Clearinghouse clearinghouseClin=Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(GoldenData.ClearinghouseNum4010),0);
			string x270=X270.GenerateMessageText(clearinghouseClin,request.Carrier,request.ProvBill,null,request.InsPlan,request.Subscriber,request.InsSub,
				GetDependent());
			Golden.AssertText("x270-4010-dependent.txt",Normalise(x270));
		}

		///<summary>The 5010 interchange header is the 837 5010's, moved into X12Generator: the same text for the same clearinghouse and batch.</summary>
		[TestMethod]
		public void GetISA5010_IsThe837Header() {
			Clearinghouse clearinghouseClin=Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(GoldenData.ClearinghouseNum5010),0);
			X12Sender sender=X12Sender.GetSender(clearinghouseClin,0);
			string isa=X12Generator.GetISA5010(clearinghouseClin,sender,BATCH_NUM,_dateTimeNow,"*",":","~\r\n");
			string fixture=Golden.ReadFixtureText("x837-5010-dental.txt");
			string isaFixture=fixture.Substring(0,fixture.IndexOf("~",StringComparison.Ordinal));
			Assert.AreEqual(isaFixture.Replace("@ISA09@","261210").Replace("@ISA10@","0930"),isa);
		}
	}
}

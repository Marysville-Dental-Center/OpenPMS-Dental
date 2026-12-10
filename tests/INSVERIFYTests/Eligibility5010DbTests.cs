// CH-270 (docs/specs/clearinghouse-followups.md, section 8; docs/port-notes/CH-270.md): the eligibility answer (271) in 5010 as the OpenPMS API
// writes it (it answers in the request's version, its own envelope values swapped back): X271 reads it as it reads a 4010 271, an EB segment
// whose service type repeats (5010's repetition separator, ISA11) read as one EB per service type; and an answer that came late is matched to the
// 5010 270 by the 270's batch number (GS06) and saved as its answer, as for 4010. Synthetic rows and transactions only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace INSVERIFYTests {
	[TestClass]
	public class Eligibility5010DbTests {
		[TestInitialize]
		public void TestInitialize() {
			InsvDb.Begin();
		}

		private static string Lines(params string[] arrayLines) {
			return string.Concat(arrayLines.Select(x => x+"\r\n"));
		}

		///<summary>The subscriber's benefits: active coverage for two service types in one EB (30^35), a deductible, co-insurance for two service
		///types in one EB (23^24) and an annual maximum, with the plan's begin date before them.</summary>
		private static string Get271_5010(int groupControlNumber) {
			string gcn=groupControlNumber.ToString();
			return Lines(
				"ISA*00*          *00*          *ZZ*OPENPMSAPI     *ZZ*991234567      *261210*0931*^*00501*"+gcn.PadLeft(9,'0')+"*0*T*:~",
				"GS*HB*OPENPMSAPI*991234567*20261210*0931*"+gcn+"*X*005010X279A1~",
				"ST*271*0001*005010X279A1~",
				"BHT*0022*11*0001*20261210*093105~",
				"HL*1**20*1~",
				"NM1*PR*2*SYNTHETIC MUTUAL DENTAL*****PI*ZZ123~",
				"HL*2*1*21*1~",
				"NM1*1P*1*GOLDSMITH*GRACE*R***XX*1234567893~",
				"HL*3*2*22*0~",
				"TRN*2*"+gcn+"*1123456789~",
				"NM1*IL*1*GOLDTEST*AVA*Q***MI*SUB0001~",
				"REF*6P*GRP100*SYNTHETIC EMPLOYERS GROUP~",
				"N3*1 EXAMPLE STREET~",
				"N4*EXAMPLETON*OR*97001~",
				"DMG*D8*19800203*F~",
				"DTP*346*D8*20260101~",
				"EB*1*IND*30^35~",
				"EB*C*IND*35***23*50~",
				"EB*A*IND*23^24***27**0.2~",
				"EB*F*IND*35***23*1500~",
				"SE*19*0001~",
				"GE*1*"+gcn+"~",
				"IEA*1*"+gcn.PadLeft(9,'0')+"~");
		}

		///<summary>The same benefits as a 4010 271 writes them: one service type per EB.</summary>
		private static string Get271_4010() {
			return Lines(
				"ISA*00*          *00*          *ZZ*OPENPMSAPI     *ZZ*991234567      *261210*0931*U*00401*000000042*0*T*:~",
				"GS*HB*OPENPMSAPI*991234567*20261210*0931*42*X*004010X092A1~",
				"ST*271*0001~",
				"BHT*0022*11*0001*20261210*093105~",
				"HL*1**20*1~",
				"NM1*PR*2*SYNTHETIC MUTUAL DENTAL*****PI*ZZ123~",
				"HL*2*1*21*1~",
				"NM1*1P*1*GOLDSMITH*GRACE*R***XX*1234567893~",
				"HL*3*2*22*0~",
				"TRN*2*42*1123456789~",
				"NM1*IL*1*GOLDTEST*AVA*Q***MI*SUB0001~",
				"REF*6P*GRP100*SYNTHETIC EMPLOYERS GROUP~",
				"N3*1 EXAMPLE STREET~",
				"N4*EXAMPLETON*OR*97001~",
				"DMG*D8*19800203*F~",
				"DTP*346*D8*20260101~",
				"EB*1*IND*30~",
				"EB*1*IND*35~",
				"EB*C*IND*35***23*50~",
				"EB*A*IND*23***27**0.2~",
				"EB*A*IND*24***27**0.2~",
				"EB*F*IND*35***23*1500~",
				"SE*21*0001~",
				"GE*1*42~",
				"IEA*1*000000042~");
		}

		[TestMethod]
		public void X271_5010_ReadAsThe4010_RepeatedServiceTypesSplit() {
			X12object x12object=new X12object(Get271_5010(42));
			Assert.IsTrue(x12object.Is271());
			Assert.IsTrue(x12object.IsFormat5010());
			Assert.AreEqual("^",x12object.Separators.Repetition);
			Assert.AreEqual("",new X12object(Get271_4010()).Separators.Repetition,"4010's ISA11 is the standards identifier U.");
			X271 x271=new X271(Get271_5010(42));
			X271 x271Old=new X271(Get271_4010());
			Assert.AreEqual("",x271.GetProcessingError());
			Assert.AreEqual("GRP100",x271.GetGroupNum());
			Assert.AreEqual("346",x271.GetListDtpSubscriber().Single().Segment.Get(1));
			foreach(bool isInNetwork in new[] { true,false }) {
				List<EB271> listEbs=x271.GetListEB(isInNetwork,false);
				List<EB271> listEbsOld=x271Old.GetListEB(isInNetwork,false);
				CollectionAssert.AreEqual(new[] { "30","35","35","23","24","35" },listEbs.Select(x => x.Segment.Get(3)).ToList());
				Assert.AreEqual(listEbsOld.Count,listEbs.Count);
				for(int i=0;i<listEbs.Count;i++) {
					Assert.AreEqual(listEbsOld[i].Segment.ToString(),listEbs[i].Segment.ToString(),"EB "+i);
					Assert.AreEqual(listEbsOld[i].Benefitt==null,listEbs[i].Benefitt==null,"EB "+i);
					if(listEbs[i].Benefitt!=null) {
						Benefit benefit=listEbs[i].Benefitt;
						Benefit benefitOld=listEbsOld[i].Benefitt;
						Assert.AreEqual(benefitOld.BenefitType,benefit.BenefitType,"EB "+i);
						Assert.AreEqual(benefitOld.CovCatNum,benefit.CovCatNum,"EB "+i);
						Assert.AreEqual(benefitOld.Percent,benefit.Percent,"EB "+i);
						Assert.AreEqual(benefitOld.MonetaryAmt,benefit.MonetaryAmt,"EB "+i);
						Assert.AreEqual(benefitOld.TimePeriod,benefit.TimePeriod,"EB "+i);
						Assert.AreEqual(benefitOld.CoverageLevel,benefit.CoverageLevel,"EB "+i);
					}
				}
			}
			//The second service type of a repeated EB03 keeps the segment's other elements (the co-insurance's 0.2 in EB08).
			Assert.AreEqual("0.2",x271.GetListEB(true,false).Single(x => x.Segment.Get(3)=="24").Segment.Get(8));
		}

		[TestMethod]
		public void X271_5010_Rejection_ReadFromItsAaa() {
			string x271Text=Get271_5010(42).Replace("DTP*346*D8*20260101~\r\n","AAA*Y**75*C~\r\n");
			Assert.AreEqual("Subscriber/Insured Not Found, Please Correct and Resubmit",new X271(x271Text).GetProcessingError());
		}

		///<summary>The 270 in 5010 keeps its batch number in GS06; the answer that came later finds the waiting 270 by it and is saved as its answer
		///(OpenPmsApiClearinghouse.AttachLate271's steps, without the API).</summary>
		[TestMethod]
		public void Late271_5010_FoundByTheBatchNumber_SavedAsTheAnswer() {
			Clearinghouse clearinghouse=new Clearinghouse { Description="Example OpenPMS API",CommBridge=EclaimsCommBridge.OpenPmsApi,
				Eformat=ElectronicClaimFormat.x837D_5010_dental,ISA05="ZZ",ISA07="ZZ",ISA08="OPENPMSAPI",GS03="OPENPMSAPI",ISA15="T",
				SenderTIN="991234567",SenderName="Example Billing",SenderTelephone="5035550199" };
			Clearinghouses.Insert(clearinghouse);
			clearinghouse.HqClearinghouseNum=clearinghouse.ClearinghouseNum;
			Clearinghouses.Update(clearinghouse);
			Carrier carrier=new Carrier { CarrierName="Synthetic Mutual Dental",ElectID="ZZ123" };
			Provider provider=new Provider { LName="Goldsmith",FName="Grace",MI="R",SSN="123456789",UsingTIN=true,NationalProvID="1234567893",
				TaxonomyCodeOverride="1223G0001X" };
			InsPlan insPlan=new InsPlan { GroupNum="GRP100" };
			Patient patient=new Patient { PatNum=1,LName="Goldtest",FName="Ava",MiddleI="Q",Birthdate=new DateTime(1980,2,3) };
			InsSub insSub=new InsSub { Subscriber=1,SubscriberID="SUB0001" };
			const int batchNumber=8042;
			string x270=X270.GenerateMessageText5010(clearinghouse,carrier,provider,null,insPlan,patient,insSub,patient,
				X12Sender.GetSender(clearinghouse,0),batchNumber,new DateTime(2026,12,10,9,30,0));
			Assert.AreEqual(batchNumber,OpenPmsApiClearinghouse.GetGroupControlNumber(x270));
			Etrans etrans270=new Etrans { DateTimeTrans=DateTime.Now,ClearingHouseNum=clearinghouse.ClearinghouseNum,
				Etype=EtransType.BenefitInquiry270,BatchNumber=batchNumber,Note=OpenPmsApiClearinghouse.MessagePending };
			Etranss.Insert(etrans270);
			Etrans? etransWaiting=OpenPmsApiClearinghouse.GetWaiting270(clearinghouse.ClearinghouseNum,
				OpenPmsApiClearinghouse.GetGroupControlNumber(x270)!.Value);
			Assert.AreEqual(etrans270.EtransNum,etransWaiting?.EtransNum);
			Etrans? etransAnswered=x270Controller.ProcessResponse(etransWaiting!,clearinghouse,Get271_5010(batchNumber),null,out string error);
			Assert.AreEqual("",error);
			Assert.IsNotNull(etransAnswered);
			Assert.AreEqual("Normal 271 response.",etransAnswered.Note);
			Etrans etrans271=Etranss.GetEtrans(etransAnswered.AckEtransNum);
			Assert.AreEqual(EtransType.BenefitResponse271,etrans271.Etype);
			Assert.IsNull(OpenPmsApiClearinghouse.GetWaiting270(clearinghouse.ClearinghouseNum,batchNumber),"Answered: no longer waiting.");
		}
	}
}

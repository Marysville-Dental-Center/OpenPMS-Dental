// The payer's claim control number saved on the claim (claim.OrigRefNum; docs/specs/payer-claim-number.md): the rule
// (PayerClaimNumbers.GetToSave) without a database; and on the M2-ERA scratch database the 277 import (Etranss.ProcessIncomingReport), matched by
// claim identifier and by patient and member number, and an ERA claim's CLP07 once it is attached (Etrans835Attaches.CreateForClaim). Only an empty
// OrigRefNum is filled. Synthetic data only (made-up Z codes, payer, patients and numbers).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace M2ERATests {
	[TestClass]
	public class PayerClaimNumber277Tests {
		private static readonly DateTime _dateService=new DateTime(2026,9,1);
		private static int _countCases=0;

		///<summary>One claim status of a 277: TRN02, the charge, STC01, REF*1K ("": none) and the patient (NM1*QC) with the member number.</summary>
		private class Status277 {
			public string Trn;
			public double Fee;
			public string Stc01="A2:20";
			public string Ref1K="";
			public string LName="MREF";
			public string FName="SYNTH";
			public string MemberId="SYN0001";
		}

		[TestMethod]
		public void GetForEditClaimSave_KeepsAnImportsNumber_OnlyWhenTheWindowShowedNone() {
			Assert.AreEqual("SYN26123400001X",PayerClaimNumbers.GetForEditClaimSave("","","SYN26123400001X"),"Filled by an import while the window was open.");
			Assert.AreEqual("",PayerClaimNumbers.GetForEditClaimSave("","SYN26123400001X","SYN26123400001X"),"Cleared by the person: saved cleared.");
			Assert.AreEqual("SYN-TYPED",PayerClaimNumbers.GetForEditClaimSave("SYN-TYPED","","SYN26123400001X"),"Typed by the person: saved as typed.");
			Assert.AreEqual("",PayerClaimNumbers.GetForEditClaimSave("","",""),"None anywhere.");
		}

		[TestMethod]
		public void GetToSave_AcceptedOrPending_SavesTheTrimmedNumber() {
			Assert.AreEqual("SYN26123400001X",PayerClaimNumbers.GetToSave("A"," SYN26123400001X ",out string reason));
			Assert.AreEqual("",reason);
			Assert.AreEqual("SYN-1/2.3 A",PayerClaimNumbers.GetToSave("","SYN-1/2.3 A",out reason),"A pending status or an ERA saves it too.");
			Assert.AreEqual("",reason);
		}

		[TestMethod]
		public void GetToSave_RejectedOrMissing_SavesNothing() {
			Assert.AreEqual("",PayerClaimNumbers.GetToSave("R","SYN26123400001X",out string reason));
			Assert.AreEqual("",reason,"A rejection is not a refusal: nothing is logged.");
			Assert.AreEqual("",PayerClaimNumbers.GetToSave("A","",out reason));
			Assert.AreEqual("",reason);
			Assert.AreEqual("",PayerClaimNumbers.GetToSave("A",null,out reason));
			Assert.AreEqual("",reason);
		}

		[TestMethod]
		public void GetToSave_TooLongOrOddCharacters_IsRefusedWithAReason() {
			Assert.AreEqual("",PayerClaimNumbers.GetToSave("A",new string('9',PayerClaimNumbers.MaxLength+1),out string reason));
			StringAssert.Contains(reason,"longer than 50");
			Assert.AreEqual(new string('9',50),PayerClaimNumbers.GetToSave("A",new string('9',50),out reason));
			foreach(string bad in new[] { "SYN*1","SYN~1","SYN:1","SYN'1","SYN\r1","SYNé1" }) {
				Assert.AreEqual("",PayerClaimNumbers.GetToSave("A",bad,out reason),bad);
				StringAssert.Contains(reason,"a character other than");
			}
		}

		[TestMethod]
		public void Parse_The277_GivesTheNumberTheAckAndThePatient() {
			X277 x277=new X277(Build277(new Status277 { Trn="SYNCLAIM1",Fee=150,Ref1K="SYN26123400001X",LName="DOE",FName="SAMPLE" },
				new Status277 { Trn="SYNCLAIM2",Fee=75,Stc01="A7:21",Ref1K="SYN26123400002X" }));
			CollectionAssert.AreEqual(new[] { "SYNCLAIM1","SYNCLAIM2" },x277.GetClaimTrackingNumbers());
			string[] arrayInfo1=x277.GetClaimInfo("SYNCLAIM1");
			Assert.AreEqual("DOE",arrayInfo1[0],"Last name first.");
			Assert.AreEqual("SAMPLE",arrayInfo1[1]);
			Assert.AreEqual("A",arrayInfo1[3]);
			Assert.AreEqual("SYN26123400001X",arrayInfo1[4]);
			string[] arrayInfo2=x277.GetClaimInfo("SYNCLAIM2");
			Assert.AreEqual("R",arrayInfo2[3]);
			Assert.AreEqual("SYN26123400002X",arrayInfo2[4]);
		}

		///<summary>A 277 as a window may get it, with dates masked (MessageTextShown): it opens and shows them as they stand, and no date is made of them.</summary>
		[TestMethod]
		public void Parse_The277_ShowsAMaskedDateAsItStands() {
			string text=Build277(new Status277 { Trn="SYNCLAIM1",Fee=150 });
			string[] arrayInfo=new X277(text).GetClaimInfo("SYNCLAIM1");
			Assert.AreEqual(_dateService.ToShortDateString(),arrayInfo[6]);
			X277 x277Masked=new X277(System.Text.RegularExpressions.Regex.Replace(text,"(?<=\\*D8\\*)[0-9]{8}","xxxxxxxx"));
			arrayInfo=x277Masked.GetClaimInfo("SYNCLAIM1");
			Assert.AreEqual("xxxxxxxx",arrayInfo[6]);
			Assert.AreEqual("xxxxxxxx",arrayInfo[7]);
			Assert.AreEqual("xxxxxxxx",x277Masked.GetInformationSourceReceiptDateShown());
			Assert.AreEqual("xxxxxxxx",x277Masked.GetInformationSourceProcessDateShown());
			Assert.AreEqual(DateTime.MinValue,x277Masked.GetInformationSourceReceiptDate());
			X277 x277Range=new X277(System.Text.RegularExpressions.Regex.Replace(text,"DTP\\*472\\*D8\\*[0-9]{8}","DTP*472*RD8*xxxxxxxx-20260903"));
			arrayInfo=x277Range.GetClaimInfo("SYNCLAIM1");
			Assert.AreEqual("xxxxxxxx",arrayInfo[6]);
			Assert.AreEqual(new DateTime(2026,9,3).ToShortDateString(),arrayInfo[7]);
			Assert.AreEqual(DateTime.MinValue,X12Parse.ToDate("xxxxxxxx"),"A 271's date too.");
			Assert.AreEqual(new DateTime(2026,9,3),X12Parse.ToDate("20260903"));
		}

		[TestMethod]
		public void Import_Accepted277_FillsTheEmptyNumber_AndALaterDifferentNumberIsNotTaken() {
			EraDb.Begin();
			Claim claim=CreateSentClaim(("Z0120",100),("Z0220",50));
			Import277(new Status277 { Trn=claim.ClaimIdentifier,Fee=150,Ref1K="SYN26123400001X" });
			Assert.AreEqual("SYN26123400001X",Claims.GetClaim(claim.ClaimNum).OrigRefNum);
			Assert.AreEqual(ClaimCorrectionType.Original,Claims.GetClaim(claim.ClaimNum).CorrectionType,"Only the number is set.");
			Import277(new Status277 { Trn=claim.ClaimIdentifier,Fee=150,Ref1K="SYN26123400009X" });
			Assert.AreEqual("SYN26123400001X",Claims.GetClaim(claim.ClaimNum).OrigRefNum,"A number the claim has is never replaced.");
		}

		[TestMethod]
		public void Import_Rejected277OrOddNumber_SavesNothing_AndATypedNumberIsKept() {
			EraDb.Begin();
			Claim claim=CreateSentClaim(("Z0120",80));
			Import277(new Status277 { Trn=claim.ClaimIdentifier,Fee=80,Stc01="A7:21",Ref1K="SYN26123400003X" });
			Assert.AreEqual("",Claims.GetClaim(claim.ClaimNum).OrigRefNum,"A rejected claim saves nothing.");
			Import277(new Status277 { Trn=claim.ClaimIdentifier,Fee=80,Ref1K="SYN'1 OR 1=1" });
			Assert.AreEqual("",Claims.GetClaim(claim.ClaimNum).OrigRefNum,"A number with characters the program does not take is refused.");
			Import277(new Status277 { Trn=claim.ClaimIdentifier,Fee=80 });
			Assert.AreEqual("",Claims.GetClaim(claim.ClaimNum).OrigRefNum,"A 277 without REF*1K saves nothing.");
			claim.OrigRefNum="SYNTYPED1";
			Claims.Update(claim);
			Import277(new Status277 { Trn=claim.ClaimIdentifier,Fee=80,Ref1K="SYN26123400004X" });
			Assert.AreEqual("SYNTYPED1",Claims.GetClaim(claim.ClaimNum).OrigRefNum,"A number staff typed is kept.");
		}

		[TestMethod]
		public void Import_TwoClaimsInOne277_EachGetsItsOwnNumber_AndAnUnmatchedStatusIsSkipped() {
			EraDb.Begin();
			Claim claim1=CreateSentClaim(("Z0120",60));
			Claim claim2=CreateSentClaim(("Z0220",70));
			Import277(new Status277 { Trn=claim1.ClaimIdentifier,Fee=60,Ref1K="SYN26123400011X" },
				new Status277 { Trn=claim2.ClaimIdentifier,Fee=70,Ref1K="SYN26123400012X" },
				new Status277 { Trn="SYNNOCLAIM",Fee=999,Ref1K="SYN26123400013X" });
			Assert.AreEqual("SYN26123400011X",Claims.GetClaim(claim1.ClaimNum).OrigRefNum);
			Assert.AreEqual("SYN26123400012X",Claims.GetClaim(claim2.ClaimNum).OrigRefNum);
		}

		[TestMethod]
		public void Import_277MatchedByPatientAndMemberNumber_FillsTheNumber() {
			EraDb.Begin();
			Claim claim=CreateSentClaim(("Z0120",90));
			Patient patient=Patients.GetPat(claim.PatNum);
			InsSub insSub=InsSubs.GetOne(claim.InsSubNum);
			insSub.SubscriberID="SYNM"+claim.ClaimNum;
			InsSubs.Update(insSub);
			//TRN02 is the payer's own number, not the claim's identifier: the claim is found by its patient, member number, date and charge.
			Import277(new Status277 { Trn="SYN26123400021X",Fee=90,Ref1K="SYN26123400021X",LName=patient.LName.ToUpperInvariant(),
				FName=patient.FName.ToUpperInvariant(),MemberId=insSub.SubscriberID });
			Assert.AreEqual("SYN26123400021X",Claims.GetClaim(claim.ClaimNum).OrigRefNum);
		}

		[TestMethod]
		public void EraClaimAttached_FillsTheEmptyNumberFromClp07_AndKeepsOneTheClaimHas() {
			EraDb.Begin();
			Claim claim1=CreateSentClaim(("Z0120",40));
			Claim claim2=CreateSentClaim(("Z0220",45));
			claim2.OrigRefNum="SYNTYPED2";
			Claims.Update(claim2);
			X835 x835=Import835(Era835Builder.Build("SYNTRN"+claim1.ClaimNum,ClpFor(claim1,"SYN26123400031X"),ClpFor(claim2,"SYN26123400032X")));
			Etrans835Attaches.CreateForClaim(x835,x835.ListClaimsPaid[0],claim1.ClaimNum,isNewAttachNeeded:true,new List<Etrans835Attach>());
			Etrans835Attaches.CreateForClaim(x835,x835.ListClaimsPaid[1],claim2.ClaimNum,isNewAttachNeeded:true,new List<Etrans835Attach>());
			Assert.AreEqual("SYN26123400031X",Claims.GetClaim(claim1.ClaimNum).OrigRefNum);
			Assert.AreEqual("SYNTYPED2",Claims.GetClaim(claim2.ClaimNum).OrigRefNum,"A number staff typed is kept.");
		}

		[TestMethod]
		public void SelectPatient_ByClaimNumber_FindsThePatientByThePayersNumberOrTheClaimIdentifier() {
			EraDb.Begin();
			Claim claim=CreateSentClaim(("Z0120",55));
			Claim claimOther=CreateSentClaim(("Z0220",65));
			claim.OrigRefNum="SYNPAYER4711X";
			Claims.Update(claim);
			Patient patient=Patients.GetPat(claim.PatNum);
			CollectionAssert.AreEqual(new[] { claim.PatNum },SearchByClaimNumber("SYNPAYER4711X"),"The payer's claim number.");
			CollectionAssert.AreEqual(new[] { claim.PatNum },SearchByClaimNumber("  synpayer4711x "),"Any letter case, spaces around it.");
			CollectionAssert.AreEqual(new[] { claimOther.PatNum },SearchByClaimNumber(claimOther.ClaimIdentifier),"The claim identifier.");
			CollectionAssert.AreEqual(new[] { claim.PatNum },SearchByClaimNumber("SYNPAYER4711X",patient.LName),"Combined with Last Name.");
			Assert.AreEqual(0,SearchByClaimNumber("SYNPAYER4711X","Nobody").Count,"Combined with a Last Name that does not match.");
			Assert.AreEqual(0,SearchByClaimNumber("SYNPAYER47").Count,"Not by part of a number.");
			Assert.AreEqual(0,SearchByClaimNumber("SYNNOSUCH1").Count);
			Assert.AreEqual(0,SearchByClaimNumber("SYN' OR '1'='1").Count,"A quote finds nothing and breaks nothing.");
		}

		[TestMethod]
		public void SelectPatient_ClaimNumberIsPartOfTheSearchArguments() {
			PtTableSearchParams paramsA=new PtTableSearchParams(false,"Sample","","","",false,"","","","","",0,false,false,DateTime.MinValue,0,"","","","","",
				"","");
			PtTableSearchParams paramsB=paramsA.Copy();
			Assert.AreEqual(paramsA,paramsB);
			paramsB.SetClaimNumber(" SYN1 ");
			Assert.AreEqual("SYN1",paramsB.ClaimNumber);
			Assert.AreNotEqual(paramsA,paramsB,"A changed claim number searches again.");
		}

		private static List<long> SearchByClaimNumber(string claimNumber,string lName="") {
			PtTableSearchParams ptTableSearchParams=new PtTableSearchParams(false,lName,"","","",false,"","","","","",0,false,false,DateTime.MinValue,0,
				"","","","","","","");
			ptTableSearchParams.SetClaimNumber(claimNumber);
			return Patients.GetPtDataTable(ptTableSearchParams).Select().Select(x => PIn.Long(x["PatNum"].ToString())).ToList();
		}

		private static void Import277(params Status277[] arrayStatuses) {
			Etranss.ProcessIncomingReport(DateTime.Now,0,Build277(arrayStatuses),0);
		}

		private static X835 Import835(string text) {
			Etrans etrans=Etranss.CreateEtrans(DateTime.Now,0,text,0);
			etrans.Etype=EtransType.ERA_835;
			etrans.TranSetId835="0001";
			Etranss.Insert(etrans);
			return new X835(etrans,text,etrans.TranSetId835,new List<Etrans835Attach>());
		}

		private static EraClp ClpFor(Claim claim,string payerControlNumber) {
			Patient patient=Patients.GetPat(claim.PatNum);
			EraClp eraClp=new EraClp() { ClaimIdentifier=claim.ClaimIdentifier,LName=patient.LName,FName=patient.FName,PayerControlNumber=payerControlNumber,
				DateService=_dateService };
			foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(claim.ClaimNum).FindAll(x => x.ProcNum!=0)) {
				Procedure procedure=Procedures.GetOneProc(claimProc.ProcNum,false);
				decimal fee=(decimal)procedure.ProcFee;
				eraClp.ListLines.Add(new EraLine(ProcedureCodes.GetStringProcCode(procedure.CodeNum),fee,fee,procedure.ProcNum,0));
			}
			return eraClp;
		}

		///<summary>A patient with primary insurance and a sent claim for the given completed procedures (made-up Z codes).</summary>
		private static Claim CreateSentClaim(params (string Code,double Fee)[] arrayProcs) {
			_countCases++;
			string suffix=new string((char)('A'+(_countCases%26)),1)+new string((char)('A'+(_countCases/26%26)),1);
			Patient patient=PatientT.CreatePatient(suffix,lName:"Mref"+suffix,fName:"Synth");
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Synthetic Payer 277 "+suffix);
			List<Procedure> listProcs=arrayProcs.Select(x => ProcedureT.CreateProcedure(patient,x.Code,ProcStat.C,"",x.Fee,_dateService)).ToList();
			Claim claim=ClaimT.CreateClaim(listProcs,insuranceInfo,"P","MREF"+_countCases+suffix);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(claim.ClaimNum);
			foreach(ClaimProc claimProc in listClaimProcs) {
				claimProc.FeeBilled=listProcs.First(x => x.ProcNum==claimProc.ProcNum).ProcFee;
				ClaimProcs.Update(claimProc);
			}
			claim.ClaimFee=listClaimProcs.Sum(x => x.FeeBilled);
			claim.ClaimStatus="S";
			claim.DateService=_dateService;
			claim.ClaimIdentifier="SYNC"+claim.ClaimNum;
			claim.OrigRefNum="";
			Claims.Update(claim);
			return Claims.GetClaim(claim.ClaimNum);
		}

		///<summary>A 277CA (005010X214) with the given claim statuses, shaped as the specification's example 1, with synthetic names.</summary>
		private static string Build277(params Status277[] arrayStatuses) {
			string isa="ISA*00*"+new string(' ',10)+"*00*"+new string(' ',10)+"*ZZ*"+"EXAMPLEPAYER".PadRight(15)+"*ZZ*"+"EXAMPLEOFFICE".PadRight(15)
				+"*261210*1200*^*00501*000000277*0*T*:~";
			string dateService=_dateService.ToString("yyyyMMdd",CultureInfo.InvariantCulture);
			string body="BHT*0085*08*SYN277CA*20261210*1200*TH~"
				+"HL*1**20*1~NM1*PR*2*EXAMPLE DENTAL PLAN*****PI*EX001~TRN*1*SYN277TRN~DTP*050*D8*20261210~DTP*009*D8*20261210~"
				+"HL*2*1*21*1~NM1*41*2*EXAMPLE DENTAL OFFICE*****46*EX0001~TRN*2*SYNBATCH~STC*A1:19*20261210*WQ*1~"
				+"QTY*90*1~QTY*AA*0~AMT*YU*1~AMT*YY*0~"
				+"HL*3*2*19*1~NM1*85*2*EXAMPLE DENTAL OFFICE*****XX*1234567893~";
			int hl=4;
			foreach(Status277 status in arrayStatuses) {
				string fee=status.Fee.ToString("0.00",CultureInfo.InvariantCulture);
				body+="HL*"+hl+"*3*PT~NM1*QC*1*"+status.LName+"*"+status.FName+"****MI*"+status.MemberId+"~TRN*2*"+status.Trn+"~"
					+"STC*"+status.Stc01+"*20261210*WQ*"+fee+"~"
					+(status.Ref1K=="" ? "" : "REF*1K*"+status.Ref1K+"~")
					+"DTP*472*D8*"+dateService+"~";
				hl++;
			}
			int countSegments=body.Count(x => x=='~')+2;
			return isa+"GS*HN*EXAMPLEPAYER*EXAMPLEOFFICE*20261210*1200*277*X*005010X214~ST*277*0001*005010X214~"+body
				+"SE*"+countSegments+"*0001~GE*1*277~IEA*1*000000277~";
		}
	}
}

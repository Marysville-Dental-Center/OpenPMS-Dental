// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, section 6): one ERA that the OpenPMS API has read: the windows show the same of it as of the message itself, also of what cannot be read;
// what is entered is the API's word; and what is refused. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using Etrans835Attach=OpenPmsDentalBusiness.Etrans835Attach;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EraEditReadTests {
		private static readonly EraQuestion _question=new EraQuestion(31);
		private PrefsFilled _prefsFilled=null!;

		[TestInitialize]
		public void TestInitialize() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
			_prefsFilled=new PrefsFilled();
		}

		[TestCleanup]
		public void TestCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_prefsFilled.Dispose();
		}

		private static void AssertSame(string message,string what="") {
			EraRig.B835 b835=EraRig.Read(message);
			EraRead eraRead=new EraRead(_question,EraRig.MakeAnswer(b835));
			CollectionAssert.AreEqual(EraRig.Show(b835.X835),EraRig.Show(eraRead.X835!),what+"\r\n"+string.Join("\r\n",EraRig.Show(b835.X835).Zip(EraRig.Show(eraRead.X835!),(x,y) => x==y ? "" : x+"\r\n"+y)
				.Where(x => x!="")));
		}

		[TestMethod]
		public void TheWindowsShowTheSame() {
			AssertSame(EraRig.MESSAGE);
			List<string> listLines=EraRig.Show(EraRig.Read(EraRig.MESSAGE).X835);
			//The ERA 4, the adjustments of the provider 2, four claims 8, their five lines 10, adjustments 9 (one of 0 is not shown), amounts and remarks 3
			Assert.AreEqual(36,listLines.Count,"The message has everything that is compared:\r\n"+string.Join("\r\n",listLines));
		}

		[TestMethod]
		public void WhatCannotBeRead_IsShownEmpty_TheSameWay() {
			foreach((string text,string textBad) in new[] { ("BPR*I*250.5*","BPR*I*2S0.5*"),("CLP*55/1*1*300*150*50*","CLP*55/1*1*3O0*150*50*"),("CLP*55/1*1*300*150*50*","CLP*55/1*1*300*1,50*50*"),
				("SVC*AD:D0120*100*80*","SVC*AD:D0120*100*8O*"),("CAS*CO*45*10~","CAS*CO*45*1O~"),("AMT*AU*200~","AMT*AU*2OO~"),("PLB*1999999999*20261231*WO:REF-9*30*","PLB*1999999999*20261231*WO:REF-9*3O*"),
				("BPR*I*250.5*C*ACH*CCP*01*888999777*DA*24681012*1935665544**01*111333555*DA*144449876*20261121~","BPR*I*250.5*C*ACH*CCP*01*888999777*DA*24681012*1935665544**01*111333555*DA*144449876*2O261121~"),
				("DTM*050*20261110~","DTM*050*2O261110~"),("SVC*AD:D0120*100*80*","SVC*D0120*100*80*"),("PER*CX","XYZ*CX") })
			{
				StringAssert.Contains(EraRig.MESSAGE,text);
				AssertSame(EraRig.MESSAGE.Replace(text,textBad),textBad);
			}
		}

		[TestMethod]
		public void WhatIsEntered_IsTheApisWord() {
			JsonObject jsonObject=EraRig.MakeAnswer(EraRig.Read(EraRig.MESSAGE));
			JsonObject Claim(int index) => jsonObject["Message"]!["Claims"]![index]!.AsObject();
			Claim(0)["IsEntered"]=true;
			Claim(1)["NotEnteredPaid"]=18;
			Claim(1)["IsSupplemental"]=true;
			Claim(2)["MatchKind"]="Detached";
			Claim(2)["Claim"]=null;
			Claim(2)["DoNamesDiffer"]=null;
			Claim(3)["MayBeEntered"]=true;
			Claim(3)["DoNamesDiffer"]=true;
			X835 x835=new EraRead(_question,jsonObject).X835!;
			List<Hx835_ShortClaimProc> listClaimProcs=new List<Hx835_ShortClaimProc>();
			List<Etrans835Attach> listAttaches=new List<Etrans835Attach>();
			List<Hx835_Claim> listClaims=x835.ListClaimsPaid;
			CollectionAssert.AreEqual(new[] { true,false,false,false },listClaims.Select(x => x.IsProcessed(listClaimProcs,listAttaches)).ToList());
			CollectionAssert.AreEqual(new[] { true,true,false,true },listClaims.Select(x => x.MayBeProcessed(listClaimProcs,listAttaches)).ToList());
			CollectionAssert.AreEqual(new[] { true,true,false,false },listClaims.Select(x => EraClaimProcLinks.IsEnteredFromEraClaim(x,listClaimProcs,listAttaches)).ToList(),
				"A part is entered: the claim is opened, not the payment.");
			Assert.IsTrue(listClaims[1].GetIsSupplemental(listAttaches,listClaimProcs) && !listClaims[0].GetIsSupplemental(listAttaches,listClaimProcs));
			EraMissing eraMissing=EraAmountMissing.Get(listClaims[1],listClaimProcs,listAttaches);
			Assert.AreEqual((18m,false,true),(eraMissing.Amount,eraMissing.IsNotRead,eraMissing.IsOpen));
			CollectionAssert.AreEqual(new[] { EraClaimStatus.Attached,EraClaimStatus.Attached,EraClaimStatus.ManuallyDetached,EraClaimStatus.Attached },listClaims.Select(x => x.ClaimStatus).ToList());
			Assert.AreEqual((7L,"Exampleton","Sample Dental Plan","S"),(listClaims[0].StateOfApi.Claim!.PatNum,listClaims[0].StateOfApi.Patient!.LName,listClaims[0].StateOfApi.CarrierName,
				listClaims[0].StateOfApi.Claim!.ClaimStatus));
			Assert.IsTrue(listClaims[3].StateOfApi.DoNamesDiffer && !listClaims[2].StateOfApi.DoNamesDiffer);
			//Matched with a claim that is gone: another one can be picked, and it counts as open.
			Claim(0)["Claim"]=null;
			Assert.AreEqual(EraClaimStatus.NotMatched,new EraRead(_question,jsonObject).X835!.ListClaimsPaid[0].ClaimStatus);
			//How much is missing cannot be told.
			Claim(1)["NotEnteredPaid"]=0;
			Claim(1)["UnknownAmounts"]=new JsonArray("NotEnteredPaid");
			Assert.IsTrue(new EraRead(_question,jsonObject).X835!.ListClaimsPaid[1].StateOfApi.Missing.IsNotRead);
		}

		///<summary>Finalize Payment asks by it (EraTypedBefore.GetQuestionFinalize). An answer without a summary says nothing.</summary>
		[TestMethod]
		[DataRow("Finalized",true)]
		[DataRow("FinalizedSomeDetached",true)]
		[DataRow("NotFinalized",false)]
		[DataRow("Partial",false)]
		[DataRow("",false)]
		public void WhetherTheEraCountsAsFinalized_IsTheStatusOfItsSummary(string status,bool isFinalized) {
			JsonObject jsonObject=EraRig.MakeAnswer(EraRig.Read(EraRig.MESSAGE));
			jsonObject["Summary"]=status=="" ? null : new JsonObject { ["Status"]=status };
			Assert.AreEqual(isFinalized,new EraRead(_question,jsonObject).IsFinalized);
		}

		///<summary>The rows of the window stand for the claims of the first answer: a later one changes their match and state, and nothing else.</summary>
		[TestMethod]
		public void ALaterAnswer_IsTakenOver() {
			JsonObject jsonObject=EraRig.MakeAnswer(EraRig.Read(EraRig.MESSAGE));
			X835 x835=new EraRead(_question,jsonObject).X835!;
			Hx835_Claim hx835_Claim=x835.ListClaimsPaid[0];
			jsonObject["Message"]!["Claims"]![0]!["IsEntered"]=true;
			jsonObject["Message"]!["Claims"]![0]!["Claim"]!["ClaimNum"]=99;
			Assert.IsTrue(x835.TryTakeOver(new EraRead(_question,jsonObject).X835!));
			Assert.AreSame(hx835_Claim,x835.ListClaimsPaid[0]);
			Assert.IsTrue(hx835_Claim.StateOfApi.IsEntered);
			Assert.AreEqual(99L,hx835_Claim.ClaimNum);
			jsonObject["Message"]!["Claims"]!.AsArray().RemoveAt(3);
			Assert.IsFalse(x835.TryTakeOver(new EraRead(_question,jsonObject).X835!));
		}

		[TestMethod]
		public void AProcedure_IsNamedWithoutTheDatabase() {
			JsonObject jsonObject=EraRig.MakeAnswer(EraRig.Read(EraRig.MESSAGE));
			Hx835_Proc hx835_Proc=new EraRead(_question,jsonObject).X835!.ListClaimsPaid[0].ListProcs[0];
			Assert.AreEqual((901L,"3",new DateTime(2026,11,1)),(hx835_Proc.ProcNum,hx835_Proc.ProcedureOfApi.ToothNum,hx835_Proc.ProcedureOfApi.ProcDate));
			jsonObject["Message"]!["Claims"]![0]!["Procedures"]![0]!["Procedure"]=null;
			Dictionary<long,long> dictPatNums=new Dictionary<long,long>();
			Assert.AreEqual("a deleted procedure",Hx835_Proc.GetProcedureTexts(new EraRead(_question,jsonObject).X835!.ListClaimsPaid[0].ListProcs,dictPatNums)[901]);
			Assert.AreEqual(7L,dictPatNums[901]);
		}

		[TestMethod]
		public void TheClaimsToMatchWith() {
			JsonObject MakeAnswer(long? patNum) => new JsonObject { ["PatNum"]=patNum,["People"]=new JsonArray(new JsonObject { ["PatNum"]=7,["LName"]="Exampleton",["FName"]="Pat",["MiddleI"]="",["Preferred"]="" }),
				["Claims"]=new JsonArray(new JsonObject { ["ClaimNum"]=81,["PatNum"]=7,["PlanNum"]=71,["ClaimFee"]=300.5,["ClaimStatus"]="S",["ClaimType"]="P",["ClinicNum"]=null,["DateService"]="2026-11-01",
					["CarrierName"]="Sample Dental Plan",["Ordinal"]=2,["IsLikely"]=true,["IsSameFee"]=true,["IsSameDate"]=null,["IsSamePlan"]=null,["Procedures"]=new JsonArray(
						new JsonObject { ["ClaimProcNum"]=701,["ProcNum"]=901,["CodeSent"]="D0120",["FeeBilled"]=100,["Status"]="NotReceived",["SegmentIndex"]=null }) }) };
			EraClaimChoicesRead eraClaimChoicesRead=new EraClaimChoicesRead(MakeAnswer(7));
			OpenPmsDentalBusiness.Claim claim=eraClaimChoicesRead.ListClaims.Single();
			Assert.AreEqual((81L,7L,71L,300.5,"S",0L,new DateTime(2026,11,1)),(claim.ClaimNum,claim.PatNum,claim.PlanNum,claim.ClaimFee,claim.ClaimStatus,claim.ClinicNum,claim.DateService));
			Assert.AreEqual(("Sample Dental Plan",2,"Exampleton"),(eraClaimChoicesRead.GetCarrierName(81),eraClaimChoicesRead.GetOrdinal(81),eraClaimChoicesRead.Patient!.LName));
			OpenPmsDentalBusiness.ClaimProc claimProc=eraClaimChoicesRead.GetClaimProcs(81).Single();
			Assert.AreEqual((701L,901L,"D0120",100d,ClaimProcStatus.NotReceived),(claimProc.ClaimProcNum,claimProc.ProcNum,claimProc.CodeSent,claimProc.FeeBilled,claimProc.Status));
			JsonObject jsonObjectNobody=MakeAnswer(null);
			jsonObjectNobody["Claims"]=new JsonArray();
			Assert.IsNull(new EraClaimChoicesRead(jsonObjectNobody).Patient);
			Assert.ThrowsExactly<ApiException>(() => new EraClaimChoicesRead(MakeAnswer(8)),"A patient without a name.");
		}

		[TestMethod]
		public void AMessageWithSeveralPayments_HasChoices() {
			JsonObject jsonObject=EraRig.MakeAnswer(EraRig.Read(EraRig.MESSAGE));
			jsonObject["Message"]=null;
			Assert.ThrowsExactly<ApiException>(() => new EraRead(_question,jsonObject),"Neither a payment nor a choice.");
			jsonObject["Choices"]=new JsonArray(new JsonObject { ["TransactionSet"]="0002 (2)",["PayerName"]="Sample",["PayeeName"]="",["Amount"]=5,["IsCredit"]=true,["TraceNumber"]="T",["Patients"]=new JsonArray(),
				["UnknownAmounts"]=new JsonArray() });
			jsonObject["ChoicesWords"]="Synthetic words.";
			EraRead eraRead=new EraRead(_question,jsonObject);
			Assert.IsNull(eraRead.X835);
			Assert.AreEqual(("0002 (2)","Synthetic words."),(eraRead.ListChoices.Single().TransactionSet,eraRead.ChoicesWords));
		}

		///<summary>One print, one line: the API's when it says so, else the program's. Never asked for beside a save.</summary>
		[TestMethod]
		public void APrint_IsEnteredOnce() {
			JsonObject jsonObject=EraRig.MakeAnswer(EraRig.Read(EraRig.MESSAGE));
			EraQuestion eraQuestionPrint=new EraQuestion(31,isForPrint:true);
			Assert.IsFalse(new EraRead(eraQuestionPrint,jsonObject).X835!.IsPrintEntered,"An API that does not say it.");
			jsonObject["PrintEntered"]=false;
			Assert.IsFalse(new EraRead(eraQuestionPrint,jsonObject).X835!.IsPrintEntered);
			jsonObject["PrintEntered"]=true;
			X835 x835=new EraRead(eraQuestionPrint,jsonObject).X835!;
			Assert.IsTrue(x835.IsPrintEntered && x835.Copy().IsPrintEntered);
			Assert.IsFalse(new EraRead(_question,jsonObject).X835!.IsPrintEntered,"Not read for a print.");
			Assert.IsNull(eraQuestionPrint.ToNamed());
			foreach((string folder,string file) in new[] { ("Forms","FormEtrans835Edit.cs"),("Forms","FormEtrans835ClaimEdit.cs"),("Logic","EtransL.cs") }) {
				string source=ClaimsReviewFailureTests.ReadSource("OpenPmsDental",folder,file);
				Assert.IsTrue(source.Contains("SheetPrinting.PrintEra(sheet,x835") && !source.Contains("SheetPrinting.Print(sheet"),file);
			}
		}

		[TestMethod]
		public void TheQuestion_AndWhatIsMissing() {
			string Ask(EraQuestion eraQuestion) => eraQuestion.MakeCall().PathValues!["EtransNum"]+"?"+string.Join("&",eraQuestion.MakeCall().Query!.Select(x => x.Key+"="+x.Value));
			Assert.AreEqual("31?",Ask(_question));
			Assert.AreEqual("31?TransactionSet=0002 (2)&FindFor=4,9&Parts=Sums",Ask(new EraQuestion(31,"0002 (2)",hasSums:true,listFindFor:new[] { 9,4,4 })));
			Assert.AreEqual("31?Parts=Print",Ask(new EraQuestion(31,isForPrint:true)));
			Assert.AreEqual(new EraQuestion(31,"0001"),new EraQuestion(31,"0001"));
			Assert.AreNotEqual(new EraQuestion(31,"0001"),_question);
			foreach(string member in new[] { "Etrans","Choices","Message","People","DeleteRefusal","ChoicesWords" }) {
				JsonObject jsonObject=EraRig.MakeAnswer(EraRig.Read(EraRig.MESSAGE));
				jsonObject.Remove(member);
				Assert.ThrowsExactly<ApiException>(() => new EraRead(_question,jsonObject),member);
			}
			JsonObject jsonObjectSums=EraRig.MakeAnswer(EraRig.Read(EraRig.MESSAGE));
			Assert.ThrowsExactly<ApiException>(() => new EraRead(new EraQuestion(31,hasSums:true),jsonObjectSums),"Asked for the sums, and there are none.");
			Assert.ThrowsExactly<ApiException>(() => new EraRead(new EraQuestion(32),jsonObjectSums),"Another ERA.");
		}
	}
}

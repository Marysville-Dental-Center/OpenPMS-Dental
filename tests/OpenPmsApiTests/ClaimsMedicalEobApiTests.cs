// CLAIMS-MOVE-6 follow-up (docs/specs/claims-move-program.md, section 8, G18 and G26): the medical EOB questions receiveEraClaim and
// createClaimsFromProcedures with Step Others ask (medical_eob.{ClaimNum}, medical_eob_files.{ClaimNum}), answered as MedicalEobL asks them; a file
// the program's picker chose copied into the claim attachment folder and its row made through createClaimAttach after the write; Step Others'
// next insurance Print answer printed by the program. On the fake API and a temporary folder; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsMedicalEobApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private string _dirTemp="";
		private string _dirAttach="";
		private string _fileEob="";
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			_dirTemp=Path.Combine(Path.GetTempPath(),"opms-medeob-"+Guid.NewGuid().ToString("N"));
			_dirAttach=Path.Combine(_dirTemp,"EmailAttachments");
			Directory.CreateDirectory(_dirAttach);
			_fileEob=Path.Combine(_dirTemp,"eob-synthetic.pdf");
			File.WriteAllText(_fileEob,"synthetic EOB");
			B.ClaimsMedicalEob.FuncGetAttachPathOverride=() => _dirAttach;
			B.ClaimsAreaRouted.FuncReadClaimOverride=claimNum => new B.Claim { ClaimNum=claimNum,PatNum=5,ClaimStatus="H" };
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsMedicalEob.FuncGetAttachPathOverride=null;
			B.ClaimsAreaRouted.FuncReadClaimOverride=null;
			B.ClaimsNextInsurance.ActionPrintProgram=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
			if(Directory.Exists(_dirTemp)) {
				Directory.Delete(_dirTemp,recursive:true);
			}
		}

		private static ProblemQuestion YesNoQuestion(string code,string text) {
			return new ProblemQuestion { Code=code,Text=text,Choices=new List<ProblemQuestionChoicesItem> {
				new ProblemQuestionChoicesItem { Label="Yes",Value="Yes" },new ProblemQuestionChoicesItem { Label="No",Value="No" } } };
		}

		private B.EraClaimPayRouted MakeEraClaimPay() {
			Fake.AnswerJson("previewEraClaim",new EraClaimPreview { IsSupplemental=false,Rows=new List<EraClaimPreviewRowsItem> {
				new EraClaimPreviewRowsItem { RowKey="row-702",ClaimProcNum=702,ProcNum=502,Status="NotReceived",InsPayAmt=40 } } });
			B.Claim claim=new B.Claim { ClaimNum=81,PatNum=5,PlanNum=11,InsSubNum=12,ProvTreat=3,ClaimStatus="S",MedType=B.EnumClaimMedType.Medical };
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=702,ClaimNum=81,ProcNum=502,
				Status=B.ClaimProcStatus.NotReceived,PlanNum=11 } };
			return B.ClaimsPaymentRouted.PreviewEraClaim(41,7,claim,listClaimProcs,x => null,out _)!;
		}

		///<summary>An asker as MedicalEobL makes it, with the boxes' answers given in order and every box and pick recorded.</summary>
		private B.MedicalEobAsking MakeAsking(Queue<bool> queueYes,List<string> listAsked,bool isAtoZUsed=true,string? filePicked=null,
			Func<ApiQuestion,string?>? funcAskOther=null)
		{
			return new B.MedicalEobAsking(funcAskOther??(x => { listAsked.Add("other:"+x.Code); return null; }),
				text => { listAsked.Add("box:"+text); return queueYes.Dequeue(); },
				() => isAtoZUsed,
				() => listAsked.Add("no A to Z"),
				() => { listAsked.Add("pick"); return filePicked; });
		}

		private static ApiQuestion Asked(string code) {
			return new ApiQuestion(code,"",new List<(string label,string value)> { ("Yes","Yes"),("No","No") });
		}

		[TestMethod]
		public void GetClaimNum_OnlyTheTwoCodesWithAClaim() {
			Assert.AreEqual(90L,B.ClaimsMedicalEob.GetClaimNum(Asked("medical_eob.90"),B.ClaimsMedicalEob.CodePrefixMedicalEob));
			Assert.AreEqual(90L,B.ClaimsMedicalEob.GetClaimNum(Asked("medical_eob_files.90"),B.ClaimsMedicalEob.CodePrefixMedicalEobFiles));
			Assert.AreEqual(0L,B.ClaimsMedicalEob.GetClaimNum(Asked("medical_eob_files.90"),B.ClaimsMedicalEob.CodePrefixMedicalEob));
			Assert.AreEqual(0L,B.ClaimsMedicalEob.GetClaimNum(Asked("medical_eob.x"),B.ClaimsMedicalEob.CodePrefixMedicalEob));
			Assert.AreEqual(0L,B.ClaimsMedicalEob.GetClaimNum(Asked("save_allowed_fees"),B.ClaimsMedicalEob.CodePrefixMedicalEob));
		}

		[TestMethod]
		public void ReceiveEraClaim_YesThenNoToTheFiles_TheFilePicked_AttachedAfterTheSave() {
			B.EraClaimPayRouted eraClaimPayRouted=MakeEraClaimPay();
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("medical_eob.90",
				"Attach the medical EOB to the primary dental claim? Date of service: 11/2/2026"));
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("medical_eob_files.90",
				"The medical claim's payment has this many EOB files: 1 Attach them? Choose No to pick a file instead."));
			Fake.Answer("receiveEraClaim",call => new FakeAnswer { Status=204,Body="" });
			Fake.AnswerJson("createClaimAttach",new ClaimAttach { ClaimAttachNum=5,ClaimNum=90 });
			List<string> listAsked=new List<string>();
			B.MedicalEobAsking medicalEobAsking=MakeAsking(new Queue<bool>(new[] { true,false }),listAsked,filePicked:_fileEob);
			Assert.IsTrue(B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,false,medicalEobAsking.Ask,out string errorText));
			Assert.AreEqual("",errorText);
			CollectionAssert.AreEqual(new[] { "box:Attach the medical EOB to the primary dental claim? Date of service: 11/2/2026",
				"box:The medical claim's payment has this many EOB files: 1 Attach them? Choose No to pick a file instead.","pick" },listAsked);
			JsonNode bodyLast=Fake.Calls.Last(x => x.OperationId=="receiveEraClaim").BodyJson!;
			Assert.AreEqual("Yes",(string)bodyLast["Payment"]!["Answers"]!["medical_eob.90"]!);
			Assert.AreEqual("No",(string)bodyLast["Payment"]!["Answers"]!["medical_eob_files.90"]!);
			Assert.AreEqual(0,Fake.Calls.Count(x => x.OperationId=="createClaimAttach"),"Nothing attached before the save succeeded.");
			B.ClaimsMedicalEob.AttachPicked(medicalEobAsking,ex => Assert.Fail(ex.Message));
			FakeClaimsApi.Call callAttach=Fake.Calls.Single(x => x.OperationId=="createClaimAttach");
			Assert.AreEqual("/claimattaches",callAttach.Path);
			Assert.AreEqual(90L,(long)callAttach.BodyJson!["ClaimNum"]!);
			Assert.AreEqual("MedicalEOB_eob-synthetic.pdf",(string)callAttach.BodyJson!["DisplayedFileName"]!);
			Assert.AreEqual(true,(bool)callAttach.BodyJson!["MedicalEob"]!,"The claim's EoB flag and the ClaimEdit log by the API (G26).");
			string actualFileName=(string)callAttach.BodyJson!["ActualFileName"]!;
			StringAssert.EndsWith(actualFileName,".pdf");
			Assert.IsTrue(File.Exists(Path.Combine(_dirAttach,actualFileName)),"The file copied into the claim attachment folder by the program.");
		}

		[TestMethod]
		public void ReceiveEraClaim_YesWithNoFilesQuestion_PicksAfterwards_NoToTheNextClaim() {
			B.EraClaimPayRouted eraClaimPayRouted=MakeEraClaimPay();
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("medical_eob.90","First claim?"));
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("medical_eob.91","Second claim?"));
			Fake.Answer("receiveEraClaim",call => new FakeAnswer { Status=204,Body="" });
			Fake.AnswerJson("createClaimAttach",new ClaimAttach { ClaimAttachNum=5,ClaimNum=90 });
			List<string> listAsked=new List<string>();
			B.MedicalEobAsking medicalEobAsking=MakeAsking(new Queue<bool>(new[] { true,true }),listAsked,filePicked:_fileEob);
			Assert.IsTrue(B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,false,medicalEobAsking.Ask,out _));
			CollectionAssert.AreEqual(new[] { "box:First claim?","pick","box:Second claim?" },listAsked,
				"No files question after the first Yes: its file is picked before the next claim is asked about, as the program does.");
			B.ClaimsMedicalEob.AttachPicked(medicalEobAsking,ex => Assert.Fail(ex.Message));
			CollectionAssert.AreEqual(new[] { "box:First claim?","pick","box:Second claim?","pick" },listAsked,"The last Yes picks after the save.");
			CollectionAssert.AreEqual(new[] { 90L,91L },Fake.Calls.Where(x => x.OperationId=="createClaimAttach")
				.Select(x => (long)x.BodyJson!["ClaimNum"]!).ToArray());
		}

		[TestMethod]
		public void ReceiveEraClaim_NoAtoZ_TheProgramsMessage_NoAnswered_TheOthersNotAsked() {
			B.EraClaimPayRouted eraClaimPayRouted=MakeEraClaimPay();
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("medical_eob.90","First claim?"));
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("medical_eob.91","Second claim?"));
			Fake.Answer("receiveEraClaim",call => new FakeAnswer { Status=204,Body="" });
			List<string> listAsked=new List<string>();
			B.MedicalEobAsking medicalEobAsking=MakeAsking(new Queue<bool>(new[] { true }),listAsked,isAtoZUsed:false);
			Assert.IsTrue(B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,false,medicalEobAsking.Ask,out _));
			B.ClaimsMedicalEob.AttachPicked(medicalEobAsking,ex => Assert.Fail(ex.Message));
			CollectionAssert.AreEqual(new[] { "box:First claim?","no A to Z" },listAsked);
			JsonNode bodyLast=Fake.Calls.Last(x => x.OperationId=="receiveEraClaim").BodyJson!;
			Assert.AreEqual("No",(string)bodyLast["Payment"]!["Answers"]!["medical_eob.90"]!);
			Assert.AreEqual("No",(string)bodyLast["Payment"]!["Answers"]!["medical_eob.91"]!);
			Assert.AreEqual(0,Fake.Calls.Count(x => x.OperationId=="createClaimAttach"));
		}

		[TestMethod]
		public void ReceiveEraClaim_Refused_NothingAttached_OtherQuestionsPassedOn() {
			B.EraClaimPayRouted eraClaimPayRouted=MakeEraClaimPay();
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("medical_eob_files.90","Attach them?"));
			Fake.AnswerProblem("receiveEraClaim",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("save_allowed_fees","Save the allowed amounts?"));
			List<string> listAsked=new List<string>();
			B.MedicalEobAsking medicalEobAsking=MakeAsking(new Queue<bool>(new[] { false }),listAsked,filePicked:_fileEob);
			Assert.IsFalse(B.ClaimsPaymentRouted.ReceiveEraClaim(eraClaimPayRouted,eraClaimPayRouted.ListClaimProcs,false,medicalEobAsking.Ask,out string errorText));
			Assert.AreEqual("",errorText,"Cancelled by the other question's asker.");
			CollectionAssert.AreEqual(new[] { "box:Attach them?","pick","other:save_allowed_fees" },listAsked);
			Assert.AreEqual(1,medicalEobAsking.ListPicked.Count,"Picked, but the caller attaches only after a save.");
			Assert.AreEqual(0,Fake.Calls.Count(x => x.OperationId=="createClaimAttach"));
		}

		[TestMethod]
		public void AttachFileRouted_Refused_TheCopyRemoved_TheApisWords() {
			Fake.AnswerProblem("createClaimAttach",422,"unprocessable","The claim has been deleted by another user.");
			ODException ex=Assert.ThrowsExactly<ODException>(() => B.ClaimsMedicalEob.AttachFileRouted(90,_fileEob,"MedicalEOB_eob-synthetic.pdf"));
			Assert.AreEqual("The claim has been deleted by another user.\r\n"+FakeClaimsApi.DetailUnnamed,ex.Message);
			Assert.AreEqual(0,Directory.GetFiles(_dirAttach).Length,"The copied file removed again.");
			Assert.ThrowsExactly<ODException>(() => B.ClaimsMedicalEob.AttachFileRouted(90,Path.Combine(_dirTemp,"missing.pdf"),""));
		}

		[TestMethod]
		public void CreateClaimsAsking_StepOthers_MedicalEobAndPrint_PrintedAfterTheClaimsAreMade() {
			CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest=ApiClaims.SetStepOthers(
				ApiClaims.MakeCreateRequest(5,new long[] { 502 },"P",0,0,null,ApiClaims.SourceAccount),81);
			Fake.AnswerProblem("createClaimsFromProcedures",409,ApiClaims.CodeQuestion,"Question",YesNoQuestion("medical_eob.90","Attach?"));
			Fake.AnswerProblem("createClaimsFromProcedures",409,ApiClaims.CodeQuestion,"Question",new ProblemQuestion { Code="primary_claims",
				Text="There is at least one unsent primary claim for the received procedures.",
				Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Label="Print",Value="Print" },
					new ProblemQuestionChoicesItem { Label="Do nothing",Value="DoNothing" } },ClaimNums=new List<long> { 90 } });
			Fake.AnswerJson("createClaimsFromProcedures",new ClaimCreateResult { Claims=new List<Claim> { new Claim { ClaimNum=92 } } });
			List<string> listAsked=new List<string>();
			B.MedicalEobAsking medicalEobAsking=MakeAsking(new Queue<bool>(new[] { false }),listAsked,funcAskOther:x => { listAsked.Add("other:"+x.Code); return "Print"; });
			List<long> listPrinted=new List<long>();
			B.ClaimsRoutedCreate claimsRoutedCreate=B.ClaimsAreaRouted.CreateClaimsAsking(createClaimsFromProceduresRequest,medicalEobAsking.Ask,
				x => listPrinted.AddRange(x));
			Assert.AreEqual("",claimsRoutedCreate.ErrorText);
			Assert.IsFalse(claimsRoutedCreate.IsCancelled);
			CollectionAssert.AreEqual(new[] { "box:Attach?","other:primary_claims" },listAsked);
			CollectionAssert.AreEqual(new[] { 90L },listPrinted);
			JsonNode bodyLast=Fake.Calls.Last().BodyJson!;
			Assert.AreEqual("Others",(string)bodyLast["Step"]!);
			Assert.AreEqual("No",(string)bodyLast["Answers"]!["medical_eob.90"]!);
			Assert.AreEqual("Print",(string)bodyLast["Answers"]!["primary_claims"]!);
		}

		[TestMethod]
		public void CreateClaimsAsking_Refused_NothingPrinted() {
			CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest=ApiClaims.SetStepOthers(
				ApiClaims.MakeCreateRequest(5,new long[] { 502 },"P",0,0,null,ApiClaims.SourceAccount),81);
			Fake.AnswerProblem("createClaimsFromProcedures",409,ApiClaims.CodeQuestion,"Question",new ProblemQuestion { Code="next_insurance_claims",
				Text="There is at least one unsent claim for the next insurance on the received procedures.",
				Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Label="Print",Value="Print" } },ClaimNums=new List<long> { 90 } });
			Fake.AnswerProblem("createClaimsFromProcedures",422,ApiClaims.CodeClaimNotMade,"The claim was not made.");
			List<long> listPrinted=new List<long>();
			B.ClaimsRoutedCreate claimsRoutedCreate=B.ClaimsAreaRouted.CreateClaimsAsking(createClaimsFromProceduresRequest,x => "Print",
				x => listPrinted.AddRange(x));
			Assert.AreNotEqual("",claimsRoutedCreate.ErrorText);
			Assert.AreEqual(0,listPrinted.Count);
		}
	}
}

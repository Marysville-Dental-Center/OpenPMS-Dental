// CLAIMS-MOVE-7 (docs/specs/claims-move-program.md, sections 4.3, 4.5 and 6): Edit Claim's, the Claim Procedure window's and the insurance
// payment windows' writes with the claims area served by the OpenPMS API: the claim's whole row through saveClaimEdit (a blank date as null, the
// attachments with their kinds, the codes, the claim procedures, the columns ClaimUpdate does not carry beside it, Recalculate only when asked:
// G20), the question loop; splitClaim with the claims in memory as InsertSplitClaim leaves them; saveClaimProc and deleteClaimProc; the claim payments
// (createClaimPayment, updateClaimPayment, deleteClaimPayment) in the program's exception contract; the batch window's attach, detach and row
// order inside ClaimProcs; a tracking entry's edit. Each write on a row carries the ETag its get answered. On the fake API; no database (the
// database suites run the program's own code with the switch false). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsEditApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isServed;
		private readonly Dictionary<long,B.Claim> _dictClaimsDb=new Dictionary<long,B.Claim>();
		private readonly List<B.ClaimProc> _listClaimProcsDb=new List<B.ClaimProc>();
		private FakeClaimsApi Fake => _server.Claims!;

		private PrefsFilled _prefsFilled=null!;

		[TestInitialize]
		public void TestInitialize() {
			_prefsFilled=new PrefsFilled();
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			_isServed=true;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isServed;
			B.ClaimsAreaRouted.FuncReadClaimOverride=claimNum => _dictClaimsDb.TryGetValue(claimNum,out B.Claim? claim) ? claim : null;
			B.ClaimsEditRouted.FuncReadClaimProcsOverride=claimNum => _listClaimProcsDb.FindAll(x => x.ClaimNum==claimNum);
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsEditRouted.FuncReadClaimProcsOverride=null;
			B.ClaimsAreaRouted.FuncReadClaimOverride=null;
			B.ClaimsNextInsurance.ActionPrintProgram=null;
			B.ClaimsNextInsurance.ActionSendProgram=null;
			ApiClaims.FuncIsSendingTheApisOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
			_prefsFilled.Dispose();
		}

		private static B.Claim MakeClaim() {
			B.Claim claim=new B.Claim { ClaimNum=81,PatNum=12,ClaimStatus="W",ClaimType="P",DateService=new DateTime(2026,11,2),DateReceived=DateTime.MinValue,
				PlanNum=5,InsSubNum=6,ProvTreat=3,ProvBill=3,ClinicNum=2,PlaceService=B.PlaceOfService.Office,PatRelat=B.Relat.Self,EmployRelated=B.YN.No,
				ClaimNote="Synthetic note",CorrectionType=B.ClaimCorrectionType.Original,ClaimIdentifier="12/81",OrigRefNum="",AttachedImages=1,ClaimFee=150 };
			claim.Attachments=new List<B.ClaimAttach> { new B.ClaimAttach { ActualFileName="xray-01.jpg",DisplayedFileName="Synthetic xray" } };
			return claim;
		}

		private static string? Ask(ApiQuestion apiQuestion) {
			return apiQuestion.Choices[0].value;
		}

		private static ProblemQuestion SecondaryQuestion() {
			return new ProblemQuestion { Code="send_secondary",Text="Send the secondary claim now?",
				Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Label="Yes",Value="yes" },
					new ProblemQuestionChoicesItem { Label="No",Value="no" } } };
		}

		#region Edit Claim
		[TestMethod]
		public void SaveClaim_Served_SaveClaimEditWithTheETag_TheWholeRowAttachmentsCodesAndRows() {
			B.Claim claim=MakeClaim();
			_dictClaimsDb[81]=claim.Copy();
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"5\"");
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			List<B.ClaimValCodeLog> listValCodes=new List<B.ClaimValCodeLog> { new B.ClaimValCodeLog { ClaimNum=81,ValCode="A1",ValAmount=12.5 } };
			B.ClaimCondCodeLog claimCondCodeLog=new B.ClaimCondCodeLog { ClaimNum=81,Code0="07" };
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=7,ClaimNum=81,Status=B.ClaimProcStatus.Received,
				DateCP=new DateTime(2026,12,16),InsPayAmt=80,ClinicNum=2 } };
			Dictionary<string,B.ImageType> dictKinds=new Dictionary<string,B.ImageType> { { "xray-01.jpg",B.ImageType.Radiograph } };
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,listValCodes,claimCondCodeLog,listClaimProcs,dictKinds,Ask,out string errorText),errorText);
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("saveClaimEdit",call.OperationId);
			Assert.AreEqual("/claims/81/Save",call.Path);
			Assert.AreEqual("\"5\"",call.IfMatch);
			JsonObject jsonObjectClaim=call.BodyJson!["Claim"]!.AsObject();
			Assert.AreEqual("W",(string)jsonObjectClaim["ClaimStatus"]!);
			Assert.AreEqual("2026-11-02",(string)jsonObjectClaim["DateService"]!);
			Assert.IsTrue(jsonObjectClaim.ContainsKey("DateReceived") && jsonObjectClaim["DateReceived"]==null,"A blank date is sent as null, which clears it.");
			Assert.AreEqual("Office",(string)jsonObjectClaim["PlaceService"]!);
			Assert.AreEqual("Self",(string)jsonObjectClaim["PatRelat"]!);
			Assert.IsFalse(jsonObjectClaim.ContainsKey("ClaimFee"),"The totals are the API's.");
			Assert.IsFalse(jsonObjectClaim.ContainsKey("CorrectionType"),"Not in ClaimUpdate (gap G20).");
			JsonObject jsonObjectAttach=call.BodyJson!["Attachments"]![0]!.AsObject();
			Assert.AreEqual("xray-01.jpg",(string)jsonObjectAttach["ActualFileName"]!);
			Assert.AreEqual("Radiograph",(string)jsonObjectAttach["ImgType"]!);
			Assert.AreEqual("A1",(string)call.BodyJson!["ValueCodes"]![0]!["ValCode"]!);
			Assert.AreEqual("07",(string)call.BodyJson!["ConditionCodes"]!["Code0"]!);
			Assert.AreEqual("",(string)call.BodyJson!["ConditionCodes"]!["Code10"]!);
			JsonObject jsonObjectRow=call.BodyJson!["ClaimProcs"]![0]!.AsObject();
			Assert.AreEqual(7L,(long)jsonObjectRow["ClaimProcNum"]!);
			Assert.AreEqual("Received",(string)jsonObjectRow["Status"]!);
			Assert.AreEqual("2026-12-16",(string)jsonObjectRow["DateCP"]!);
			Assert.AreEqual(81L,claim.Attachments[0].ClaimNum,"The attachments take the claim's number, as Claims.Update sets it.");
		}

		[TestMethod]
		public void SaveClaim_NoCodesGiven_LeftOut_AttachmentsAlwaysSent() {
			B.Claim claim=MakeClaim();
			claim.Attachments.Clear();
			_dictClaimsDb[81]=claim.Copy();
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,Ask,out _));
			JsonNode body=Fake.Calls.Last().BodyJson!;
			Assert.IsFalse(body.AsObject().ContainsKey("ValueCodes"));
			Assert.IsFalse(body.AsObject().ContainsKey("ConditionCodes"));
			Assert.IsFalse(body.AsObject().ContainsKey("ClaimProcs"));
			Assert.AreEqual(0,body["Attachments"]!.AsArray().Count,"Every attachment is written again, so none means none (Claims.Update).");
			Assert.IsFalse(body.AsObject().ContainsKey("IsNew"));
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,Ask,out _,isNew:true));
			Assert.IsTrue((bool)Fake.Calls.Last().BodyJson!["IsNew"]!,"OK on a new claim: the API logs New claim created (G14).");
		}

		private bool SaveSeen(B.Claim claim,B.ClaimSeen claimSeen,out string errorText) {
			return B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,Ask,out errorText,out _,claimSeen:claimSeen);
		}

		[TestMethod]
		public void SaveClaim_ChangedMeanwhileByOtherWork_NotTouchedInTheWindow_IsKept_AtTheNextSaveToo() {
			B.Claim claim=MakeClaim();
			B.ClaimSeen claimSeen=new B.ClaimSeen(claim);
			_dictClaimsDb[81]=claim.Copy();
			_dictClaimsDb[81].ClaimStatus="S";//the sending job, while the window was open
			_dictClaimsDb[81].DateSent=new DateTime(2026,12,22);
			_dictClaimsDb[81].OrigRefNum="PAYER-0001";//a report
			claim.ClaimNote="Typed in the window";
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"6\"");
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			Assert.IsTrue(SaveSeen(claim,claimSeen,out string errorText),errorText);
			JsonObject body=Fake.Calls.Last().BodyJson!.AsObject();
			Assert.AreEqual("\"6\"",Fake.Calls.Last().IfMatch);
			Assert.AreEqual("S",(string)body["Claim"]!["ClaimStatus"]!);
			Assert.AreEqual("2026-12-22",(string)body["Claim"]!["DateSent"]!);
			Assert.AreEqual("PAYER-0001",(string)body["OrigRefNum"]!);
			Assert.AreEqual("Typed in the window",(string)body["Claim"]!["ClaimNote"]!);
			Assert.AreEqual("S",claim.ClaimStatus,"What follows the save in the window goes by the status stored.");
			//The window's boxes still show W and no date: its next save must not write them either.
			claim.ClaimStatus="W";
			claim.DateSent=DateTime.MinValue;
			claim.OrigRefNum="";
			_dictClaimsDb[81].ClaimNote="Typed in the window";
			Assert.IsTrue(SaveSeen(claim,claimSeen,out errorText),errorText);
			body=Fake.Calls.Last().BodyJson!.AsObject();
			Assert.AreEqual("S",(string)body["Claim"]!["ClaimStatus"]!);
			Assert.AreEqual("PAYER-0001",(string)body["OrigRefNum"]!);
		}

		[TestMethod]
		public void SaveClaim_ChangedMeanwhileAndInTheWindow_RefusedByName_NothingSent_TheWindowsClaimAsItWas() {
			B.Claim claim=MakeClaim();
			B.ClaimSeen claimSeen=new B.ClaimSeen(claim);
			_dictClaimsDb[81]=claim.Copy();
			_dictClaimsDb[81].ClaimStatus="R";
			_dictClaimsDb[81].DateReceived=new DateTime(2026,12,22);
			claim.ClaimStatus="S";
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"6\"");
			Assert.IsFalse(SaveSeen(claim,claimSeen,out string errorText));
			StringAssert.Contains(errorText,"Claim Status");
			Assert.IsFalse(errorText.Contains("Date Received"),"Not changed in the window: no reason to refuse.");
			Assert.IsFalse(Fake.Calls.Any(x => x.OperationId=="saveClaimEdit"));
			Assert.AreEqual("S",claim.ClaimStatus);
			Assert.AreEqual(DateTime.MinValue,claim.DateReceived,"A refused save changes nothing in the window.");
			claim.ClaimStatus="R";//the same as stored now: nothing to refuse
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			Assert.IsTrue(SaveSeen(claim,claimSeen,out errorText),errorText);
		}

		[TestMethod]
		public void SaveClaim_ChangedByTheWindowsOwnPayment_TheWindowDecides_WhatChangedBeforeThePaymentIsStillKept() {
			B.Claim claim=MakeClaim();
			B.ClaimSeen claimSeen=new B.ClaimSeen(claim);
			B.Claim claimDb=claim.Copy();
			_dictClaimsDb[81]=claimDb;
			claimDb.OrigRefNum="PAYER-0001";//other work, before the payment
			claimSeen.BeforeOwnWrite(claimDb.Copy());
			claimDb.ClaimStatus="R";//the payment
			claimDb.DateReceived=new DateTime(2026,12,22);
			claimSeen.AfterOwnWrite(claimDb.Copy());
			claim.ClaimStatus="S";
			claim.DateReceived=new DateTime(2026,12,21);
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"6\"");
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			Assert.IsTrue(SaveSeen(claim,claimSeen,out string errorText),errorText);
			JsonObject body=Fake.Calls.Last().BodyJson!.AsObject();
			Assert.AreEqual("S",(string)body["Claim"]!["ClaimStatus"]!);
			Assert.AreEqual("2026-12-21",(string)body["Claim"]!["DateReceived"]!);
			Assert.AreEqual("PAYER-0001",(string)body["OrigRefNum"]!);
		}

		///<summary>Two people paid the same claim: the second one's payment was refused, and that window took what the first one had just saved as its own work. Its Save set the claim back to
		///sent, though both rows were paid.</summary>
		[TestMethod]
		public void SaveClaim_AfterTheWindowsOwnPaymentWasRefused_WhatSomebodyElseSavedDuringItStays() {
			B.Claim claim=MakeClaim();
			claim.ClaimStatus="S";
			B.ClaimSeen claimSeen=new B.ClaimSeen(claim);
			_dictClaimsDb[81]=claim.Copy();
			Fake.Answer("receiveClaimPayment",call => {
				_dictClaimsDb[81].ClaimStatus="R";//the other person's Save lands while this one's payment is on its way
				_dictClaimsDb[81].DateReceived=new DateTime(2026,12,22);
				return FakeClaimsApi.Problem(412,"etag_mismatch","The claim changed.",null);
			});
			Assert.IsFalse(claimSeen.OwnWrite(() => _dictClaimsDb[81].Copy(),
				() => B.ClaimsPaymentRouted.ReceiveClaimPayment(81,new ClaimPaymentEntry { Mode="ByProcedure" },question => null,out string _)));
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"6\"");
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			Assert.IsTrue(SaveSeen(claim,claimSeen,out string errorText),errorText);
			JsonObject body=Fake.Calls.Last().BodyJson!.AsObject();
			Assert.AreEqual("R",(string)body["Claim"]!["ClaimStatus"]!);
			Assert.AreEqual("2026-12-22",(string)body["Claim"]!["DateReceived"]!);
		}

		///<summary>Somebody saves the claim between the moment in which the window looks at it for its payment and the one in which the payment takes the claim's version. The payment is done, and
		///the window took the other one's note and status for its own work: its Save wrote the values over them that it had shown.</summary>
		[TestMethod]
		public void SaveClaim_WhatSomebodyElseSavedRightBeforeTheWindowsOwnPayment_Stays() {
			B.Claim claim=MakeClaim();
			claim.PreAuthString="";//as it is read from the database
			B.ClaimSeen claimSeen=new B.ClaimSeen(claim);
			_dictClaimsDb[81]=claim.Copy();
			Fake.Answer("getClaim",call => {
				_dictClaimsDb[81].ClaimNote="First";
				_dictClaimsDb[81].PreAuthString="PRE-0001";
				return FakeClaimsApi.Json(200,new Claim { ClaimNum=81 },"\"6\"");
			});
			Fake.Answer("receiveClaimPayment",call => {
				_dictClaimsDb[81].ClaimStatus="R";
				return FakeClaimsApi.Json(200,new Claim { ClaimNum=81 },"\"7\"");
			});
			Assert.IsTrue(claimSeen.OwnWrite(() => _dictClaimsDb[81].Copy(),
				() => B.ClaimsPaymentRouted.ReceiveClaimPayment(81,new ClaimPaymentEntry { Mode="ByProcedure" },question => null,out string _,() => claimSeen.BeforeOwnWrite(_dictClaimsDb[81].Copy()))));
			claim.ClaimStatus="R";//as the window reads it after its payment
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			Assert.IsTrue(SaveSeen(claim,claimSeen,out string errorText),errorText);
			JsonObject body=Fake.Calls.Last().BodyJson!.AsObject();
			Assert.AreEqual("First",(string)body["Claim"]!["ClaimNote"]!);
			Assert.AreEqual("PRE-0001",(string)body["Claim"]!["PreAuthString"]!);
		}

		///<summary>The same, right after the payment and before the window looks at the claim again.</summary>
		[TestMethod]
		public void SaveClaim_ANoteThatSomebodyElseSavedRightAfterTheWindowsOwnPayment_Stays() {
			B.Claim claim=MakeClaim();
			B.ClaimSeen claimSeen=new B.ClaimSeen(claim);
			_dictClaimsDb[81]=claim.Copy();
			Assert.IsTrue(claimSeen.OwnWrite(() => _dictClaimsDb[81].Copy(),() => {
				_dictClaimsDb[81].ClaimStatus="R";
				_dictClaimsDb[81].ClaimNote="First";
				return true;
			}));
			claim.ClaimStatus="R";
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"6\"");
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			Assert.IsTrue(SaveSeen(claim,claimSeen,out string errorText),errorText);
			Assert.AreEqual("First",(string)Fake.Calls.Last().BodyJson!["Claim"]!["ClaimNote"]!);
		}

		///<summary>Two people split the same claim: both windows had saved the crown's Initial, the first one's split took the crown off and set the claim back to No. The second one had seen No when
		///the window opened, so its Save took it for known and wrote Initial over it: a claim with only a filling was marked as a prosthesis.</summary>
		[TestMethod]
		public void SaveClaim_SomebodyElsePutBackAValueTheWindowHadSeenBeforeItsOwnSave_ItStays() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"6\"");
			Fake.Answer("saveClaimEdit",call => {
				_dictClaimsDb[81].IsProsthesis=(string)call.BodyJson!["Claim"]!["IsProsthesis"]!;
				return FakeClaimsApi.Json(200,new Claim { ClaimNum=81 });
			});
			foreach(bool isFirstToSave in new[] { true,false }) {
				B.Claim claim=MakeClaim();
				claim.IsProsthesis="N";
				B.ClaimSeen claimSeen=new B.ClaimSeen(claim);
				_dictClaimsDb[81]=claim.Copy();
				if(!isFirstToSave) {
					_dictClaimsDb[81].IsProsthesis="I";//the other window's first save
				}
				claim.IsProsthesis="I";
				Assert.IsTrue(SaveSeen(claim,claimSeen,out string errorText),errorText);
				_dictClaimsDb[81].IsProsthesis="N";//the other window, after its split
				claim.IsProsthesis="I";
				claim.ClaimNote="Typed after the split was refused";
				Assert.IsTrue(SaveSeen(claim,claimSeen,out errorText),errorText);
				JsonObject body=Fake.Calls.Last().BodyJson!.AsObject();
				Assert.AreEqual("N",(string)body["Claim"]!["IsProsthesis"]!,"This window saved first: "+isFirstToSave);
				Assert.AreEqual("Typed after the split was refused",(string)body["Claim"]!["ClaimNote"]!);
			}
		}

		[TestMethod]
		public void ClaimSeen_EveryColumnItKeepsIsAFieldOfTheClaim() {
			B.Claim claim=MakeClaim();
			foreach(string column in B.ClaimsEditRouted.MakeClaimUpdateJson(claim).Select(x => x.Key)
				.Concat(new[] { "CorrectionType","ClaimIdentifier","OrigRefNum","AttachedImages","AttachedModels" }))
			{
				Assert.IsNotNull(typeof(B.Claim).GetField(column),column);
			}
		}

		[TestMethod]
		public void SaveClaim_TheColumnsClaimUpdateDoesNotCarry_BesideIt_RecalculateOnlyWhenAsked() {
			B.Claim claim=MakeClaim();
			claim.CorrectionType=B.ClaimCorrectionType.Replacement;
			claim.OrigRefNum="PAYER-0001";
			claim.AttachedModels=2;
			_dictClaimsDb[81]=MakeClaim();//The database's row differs: sent all the same (G20), as Claims.Update writes the whole row.
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,Ask,out string errorText),errorText);
			JsonObject body=Fake.Calls.Last().BodyJson!.AsObject();
			Assert.AreEqual("Replacement",(string)body["CorrectionType"]!);
			Assert.AreEqual("12/81",(string)body["ClaimIdentifier"]!);
			Assert.AreEqual("PAYER-0001",(string)body["OrigRefNum"]!);
			Assert.AreEqual(1,(int)body["AttachedImages"]!);
			Assert.AreEqual(2,(int)body["AttachedModels"]!);
			Assert.IsFalse(body.ContainsKey("Recalculate"),"OK's save does not run Claims.CalculateAndUpdate, as ClaimEdit.UpdateClaim does not.");
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,Ask,out _,isRecalculate:true));
			Assert.IsTrue((bool)Fake.Calls.Last().BodyJson!["Recalculate"]!,"Recalculate and the next insurance's claims.");
		}

		[TestMethod]
		public void SaveClaim_Recalculate_DroppedPlan_RefusedInTheProgramsWords() {
			_dictClaimsDb[81]=MakeClaim();
			Fake.AnswerProblem("saveClaimEdit",422,"plan_dropped","You cannot recalculate estimates for an insurance plan that has been dropped.");
			Assert.IsFalse(B.ClaimsEditRouted.SaveClaim(MakeClaim(),null,null,null,null,Ask,out string errorText,isRecalculate:true));
			Assert.AreEqual("You cannot recalculate estimates for an insurance plan that has been dropped.\r\n"+FakeClaimsApi.DetailUnnamed,errorText);
		}

		///<summary>Empty, the save fills the identifier in. One that the answer was without is not empty: it is left out, and the stored one stays.</summary>
		[TestMethod]
		public void TheIdentifier_IsSentEmpty_ButNotWhenItWasNotTold() {
			ApiRowTable apiRowTable=ApiRowTables.Get<B.Claim>();
			B.Claim claimFull=(B.Claim)ApiRowTableTests.MakeFull(apiRowTable,1);
			claimFull.ClaimIdentifier="";
			Assert.AreEqual("",(string?)B.ClaimsEditRouted.MakeClaimEditSaveJson(claimFull,null,null,null,null)["ClaimIdentifier"]);
			claimFull.ClaimIdentifier="EX-20150302-77";
			System.Text.Json.Nodes.JsonObject jsonObject=ApiRowValues.ToJson(apiRowTable,claimFull);
			jsonObject.Remove("ClaimIdentifier");
			B.Claim claim=(B.Claim)ApiRowValues.FromRead(apiRowTable,jsonObject,"getClaimEdit");
			Assert.IsFalse(B.ClaimsEditRouted.MakeClaimEditSaveJson(claim.Copy(),null,null,null,null).ContainsKey("ClaimIdentifier"));
			claim.ClaimIdentifier="TYPED";
			Assert.AreEqual("TYPED",(string?)B.ClaimsEditRouted.MakeClaimEditSaveJson(claim,null,null,null,null)["ClaimIdentifier"]);
		}

		[TestMethod]
		public void SaveClaim_400_EachFieldErrorKeepsItsCode() {
			//0.5.1: a 400 validation_failed on Edit Claim's save; the field errors keep the API's codes (a code not of a-z0-9_ is dropped).
			List<FieldError> listFieldErrors=new List<FieldError> {
				new FieldError { Field="Claim.ReferringProv",Code="invalid_key",Message="a key, or null" },
				new FieldError { Field="Claim.ClinicNum",Code="Not A Code!",Message="" },
			};
			Fake.Answer("saveClaimEdit",call => FakeClaimsApi.Problem(400,"validation_failed","The request is not valid",null,null,listFieldErrors));
			ApiException ex=Assert.ThrowsExactly<ApiException>(
				() => ApiClaims.SaveClaimEdit(81,B.ClaimsEditRouted.MakeClaimEditSaveJson(MakeClaim(),null,null,null,null),Ask,null));
			Assert.AreEqual(2,ex.FieldErrors.Count);
			Assert.AreEqual("Claim.ReferringProv",ex.FieldErrors[0].Field);
			Assert.AreEqual("a key, or null",ex.FieldErrors[0].Message);
			Assert.AreEqual("invalid_key",ex.FieldErrors[0].Code);
			Assert.AreEqual("",ex.FieldErrors[1].Code);
			StringAssert.Contains(ex.ToLogLine()," fields=Claim.ReferringProv:invalid_key,Claim.ClinicNum (","The log names each field with its code when it has one.");
			Assert.IsFalse(ex.ToLogLine().Contains("a key, or null"),"Never a field error's message.");
		}

		///<summary>CLICKS: the row and the check of a claim that waits to be sent come with its save, when the server can. What it left out is asked for as before.</summary>
		[TestMethod]
		public void SaveClaim_ThatWaitsToBeSent_BringsItsRowAndItsCheck() {
			B.Claim claim=MakeClaim();
			_dictClaimsDb[81]=claim.Copy();
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"6\"");
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			ClaimValidation? validation=new ClaimValidation { ClaimNum=81,MissingData=new List<string> { "Patient City" },Findings=new List<ClaimFinding> { new ClaimFinding { Kind="Other",Text="Patient City" } } };
			string result="There";
			List<string> listHeaders=new List<string>();
			_server.FuncScreen=(header,recordedRequest,answer) => {
				listHeaders.Add(Uri.UnescapeDataString(header));
				JsonObject jsonNodeItem=ScreenPractice.ToNode(new ClaimToSend {//with its members that are null, as the API sends them: the client wants each of them
					ClaimNum=81,PatNum=12,PatName="Sample, Anna",ClaimStatus="W",MedType="Dental",NoSendElect="SendElect",
					CanSendElect=true,Ordinal=1,ClinicNum=2,SecDateTEdit=new DateTimeOffset(new DateTime(2026,11,5,9,0,0)),Validation=validation });
				return new JsonObject { ["Operation"]="getClaimsToSend",["Result"]=result,["AsOf"]="s1.5",["Body"]=result=="There" ? new JsonObject { ["Items"]=new JsonArray(jsonNodeItem) } : null }.ToJsonString();
			};
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
			ApiClaims.FuncIsSendingTheApisOverride=() => true;
			bool isServed=true;
			ApiClaims.FuncIsToSendValidationServedOverride=() => isServed;
			try {
				OpenPmsDentalBusiness.Api.ClaimsArea.ClaimToSendOfSave Save() {
					OpenPmsDentalBusiness.Api.ClaimsArea.ClaimToSendOfSave claimToSendOfSave=new OpenPmsDentalBusiness.Api.ClaimsArea.ClaimToSendOfSave();
					Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,Ask,out string errorText,out _,claimToSendOfSave:claimToSendOfSave),errorText);
					return claimToSendOfSave;
				}
				B.ClaimSendQueueItem item=Save().Item!;
				Assert.AreEqual("getClaimsToSend?ClaimNums=81&Parts=Validation",listHeaders.Single());
				Assert.AreEqual((81L,"W",2L,true),(item.ClaimNum,item.ClaimStatus,item.ClinicNum,item.CanSendElect));
				int countCalls=Fake.Calls.Count;
				Assert.IsTrue(B.ClaimsSendRouted.CheckOne(item));
				Assert.AreEqual("Patient City",item.MissingData);
				Assert.AreEqual(countCalls,Fake.Calls.Count,"The check came with the save.");
				Assert.IsNull(item.ClaimValidationOfRow,"Taken once: the next check asks.");
				validation=null;//not waiting, not allowed, or it took too long
				Assert.IsNull(Save().Item!.ClaimValidationOfRow);
				result="LeftOut";
				Assert.IsNull(Save().Item);
				isServed=false;//a server that knows the header and not Parts would refuse the save
				int countHeaders=listHeaders.Count;
				Assert.IsNull(Save().Item);
				Assert.AreEqual(countHeaders,listHeaders.Count);
			}
			finally {
				ApiClaims.FuncIsToSendValidationServedOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		[TestMethod]
		public void SaveClaim_AQuestion_AskedAndTheSameRequestSentAgainWithTheAnswer() {
			B.Claim claim=MakeClaim();
			_dictClaimsDb[81]=claim.Copy();
			Fake.Answer("saveClaimEdit",call => FakeClaimsApi.Problem(409,ApiClaims.CodeQuestion,"A question.",SecondaryQuestion()));
			Fake.Answer("saveClaimEdit",call => FakeClaimsApi.Json(200,new Claim { ClaimNum=81 }));
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,Ask,out _));
			List<FakeClaimsApi.Call> listSaves=Fake.Calls.FindAll(x => x.OperationId=="saveClaimEdit");
			Assert.AreEqual(2,listSaves.Count);
			Assert.IsNull(listSaves[0].BodyJson!["Answers"]);
			Assert.AreEqual("yes",(string)listSaves[1].BodyJson!["Answers"]!["send_secondary"]!);
			Assert.AreEqual(listSaves[0].BodyJson!["Claim"]!.ToJsonString(),listSaves[1].BodyJson!["Claim"]!.ToJsonString());
		}

		private static ProblemQuestion NextInsuranceQuestion(params long[] arrayClaimNums) {
			return new ProblemQuestion { Code=B.ClaimsNextInsurance.CodeNextInsuranceClaims,Text="There is at least one unsent claim for the next insurance on the received procedures.",
				Choices=new[] { B.ClaimsNextInsurance.ChoiceWaitingToSend,B.ClaimsNextInsurance.ChoiceSend,B.ClaimsNextInsurance.ChoicePrint,B.ClaimsNextInsurance.ChoiceDoNothing }
					.Select(x => new ProblemQuestionChoicesItem { Label=x,Value=x }).ToList(),
				ClaimNums=arrayClaimNums.ToList() };
		}

		///<summary>A claim set to Sent that the API receives as no payment: the next insurance's claims are asked about before anything is written, and printed, or sent while the program sends,
		///once the claim is saved and the window has written its own part.</summary>
		[TestMethod]
		[DataRow("Print",true,"window,print 91 92")]
		[DataRow("Send",true,"window,send 91 92")]
		[DataRow("Send",false,"window")]//the API sends them itself
		[DataRow("WaitingToSend",true,"window")]
		[DataRow("DoNothing",true,"window")]
		public void SaveClaim_NextInsurancesClaims_AskedAndTheAnswerCarriedOutAfterTheSave(string answer,bool isProgramSending,string done) {
			B.Claim claim=MakeClaim();
			claim.ClaimStatus="S";
			_dictClaimsDb[81]=claim.Copy();
			ApiClaims.FuncIsSendingTheApisOverride=() => !isProgramSending;
			Fake.AnswerProblem("saveClaimEdit",409,ApiClaims.CodeQuestion,"A question.",NextInsuranceQuestion(91,92));
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			List<string> listDone=new List<string>();
			int CountSaves() => Fake.Calls.Count(x => x.OperationId=="saveClaimEdit");
			B.ClaimsNextInsurance.ActionPrintProgram=x => listDone.Add("print "+string.Join(" ",x));
			B.ClaimsNextInsurance.ActionSendProgram=x => listDone.Add("send "+string.Join(" ",x));
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => answer,out string errorText,out _,actionSaved:() => {
				Assert.AreEqual(2,CountSaves());
				listDone.Add("window");
			}),errorText);
			Assert.AreEqual(done,string.Join(",",listDone));
			Assert.AreEqual(answer,(string)Fake.Calls.Last(x => x.OperationId=="saveClaimEdit").BodyJson!["Answers"]![B.ClaimsNextInsurance.CodeNextInsuranceClaims]!);
		}

		///<summary>An API that does not ask (the one before) saves as it did, and nothing is printed.</summary>
		[TestMethod]
		public void SaveClaim_NextInsurancesClaims_NotAsked_SavedAsBefore() {
			B.Claim claim=MakeClaim();
			claim.ClaimStatus="S";
			_dictClaimsDb[81]=claim.Copy();
			B.ClaimsNextInsurance.ActionPrintProgram=x => Assert.Fail("Nothing printed.");
			int countSaved=0;
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => { Assert.Fail("Nothing asked."); return null; },out _,out _,actionSaved:() => countSaved++));
			Assert.AreEqual(1,countSaved);
		}

		[TestMethod]
		public void SaveClaim_NextInsurancesClaims_Cancelled_NothingSavedOrCarriedOut() {
			B.Claim claim=MakeClaim();
			claim.ClaimStatus="S";
			_dictClaimsDb[81]=claim.Copy();
			B.ClaimsNextInsurance.ActionPrintProgram=x => Assert.Fail("Nothing printed.");
			int countSaved=0;
			Fake.AnswerProblem("saveClaimEdit",409,ApiClaims.CodeQuestion,"A question.",NextInsuranceQuestion(91));
			Assert.IsFalse(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out string errorText,out _,actionSaved:() => countSaved++));
			Assert.AreEqual("",errorText);
			Assert.AreEqual(0,countSaved);
		}

		[TestMethod]
		public void SaveClaim_QuestionCancelled_FalseWithoutText_AndRefusalInTheApisWords() {
			B.Claim claim=MakeClaim();
			_dictClaimsDb[81]=claim.Copy();
			//The fake answers in the order set; the last one set answers every later request.
			Fake.Answer("saveClaimEdit",call => FakeClaimsApi.Problem(409,ApiClaims.CodeQuestion,"A question.",SecondaryQuestion()));
			Fake.Answer("saveClaimEdit",call => FakeClaimsApi.Problem(422,"unprocessable","You need Claim Sent Edit for this sent claim.",null));
			Assert.IsFalse(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,apiQuestion => null,out string errorText));
			Assert.AreEqual("",errorText);
			Assert.AreEqual(0,claim.Attachments[0].ClaimNum,"Nothing saved.");
			Assert.IsFalse(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,Ask,out errorText));
			Assert.AreEqual("You need Claim Sent Edit for this sent claim.\r\n"+FakeClaimsApi.DetailUnnamed,errorText);
		}

		[TestMethod]
		public void SplitClaim_Served_TheNewClaimReadBack_TheClaimsInMemoryAsInsertSplitClaimLeavesThem() {
			B.Claim claim=MakeClaim();
			B.Claim claimDb=claim.Copy();
			claimDb.ClaimFee=100;
			claimDb.InsPayEst=60;
			_dictClaimsDb[81]=claimDb;
			_dictClaimsDb[82]=new B.Claim { ClaimNum=82,PatNum=12,ClaimStatus="W",ClaimFee=50 };
			Fake.AnswerJson("splitClaim",new ClaimSplitResult { Claim=new Claim { ClaimNum=81 },NewClaim=new Claim { ClaimNum=82 } });
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=8,ProcNum=30,ClaimNum=81,PayPlanNum=4 },
				new B.ClaimProc { ClaimProcNum=9,ProcNum=30,ClaimNum=81 } };
			B.Claim? claimNew=B.ClaimsEditRouted.SplitClaim(claim,listClaimProcs,out string errorText);
			Assert.IsNotNull(claimNew,errorText);
			Assert.AreEqual(82L,claimNew.ClaimNum);
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("/claims/81/Split",call.Path);
			Assert.AreEqual(1,call.BodyJson!["ProcNums"]!.AsArray().Count,"Each procedure once.");
			Assert.AreEqual(100.0,claim.ClaimFee);
			Assert.AreEqual(60.0,claim.InsPayEst);
			Assert.IsTrue(listClaimProcs.All(x => x.ClaimNum==82 && x.PayPlanNum==0));
		}

		[TestMethod]
		public void SplitClaim_Refused_NullInTheApisWords_NothingMoved() {
			B.Claim claim=MakeClaim();
			Fake.AnswerProblem("splitClaim",409,"conflict","A procedure with a payment cannot be split off.");
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=8,ProcNum=30,ClaimNum=81 } };
			Assert.IsNull(B.ClaimsEditRouted.SplitClaim(claim,listClaimProcs,out string errorText));
			Assert.AreEqual("A procedure with a payment cannot be split off.\r\n"+FakeClaimsApi.DetailUnnamed,errorText);
			Assert.AreEqual(81L,listClaimProcs[0].ClaimNum);
		}
		#endregion Edit Claim

		#region Claim procedures
		[TestMethod]
		public void SaveClaimProc_WithTheETag_TheWholeRow_BlankDatesNull() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=7 },"\"3\"");
			Fake.AnswerJson("saveClaimProc",new ClaimProc { ClaimProcNum=7 });
			B.ClaimProc claimProc=new B.ClaimProc { ClaimProcNum=7,ClaimNum=81,Status=B.ClaimProcStatus.NotReceived,ProvNum=3,FeeBilled=150,
				Remarks="Synthetic remark",ProcDate=new DateTime(2026,11,2),DateCP=DateTime.MinValue,ClaimPaymentTracking=11 };
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaimProc(claimProc,out string errorText),errorText);
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("/claimprocs/7/Save",call.Path);
			Assert.AreEqual("\"3\"",call.IfMatch);
			Assert.AreEqual("NotReceived",(string)call.BodyJson!["Status"]!);
			Assert.AreEqual(150m,(decimal)call.BodyJson!["FeeBilled"]!);
			Assert.AreEqual(11L,(long)call.BodyJson!["ClaimPaymentTracking"]!);
			Assert.IsTrue(call.BodyJson!.AsObject().ContainsKey("DateCP") && call.BodyJson!["DateCP"]==null);
		}

		[TestMethod]
		public void DeleteClaimProc_WithTheETag_RefusalInTheApisWords() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=7 },"\"4\"");
			Fake.AnswerProblem("deleteClaimProc",409,"conflict","This claim procedure is attached to an insurance payment.");
			Assert.IsFalse(B.ClaimsEditRouted.DeleteClaimProc(new B.ClaimProc { ClaimProcNum=7 },out string errorText));
			Assert.AreEqual("This claim procedure is attached to an insurance payment.\r\n"+FakeClaimsApi.DetailUnnamed,errorText);
			Assert.AreEqual("\"4\"",Fake.Calls.Last().IfMatch);
			Assert.AreEqual("/claimprocs/7",Fake.Calls.Last().Path);
		}
		#endregion Claim procedures

		#region Insurance payments
		[TestMethod]
		public void ClaimPaymentInsert_Served_CreateClaimPayment_TheNumberAndTheApisColumns() {
			Fake.AnswerJson("createClaimPayment",new ClaimPayment { ClaimPaymentNum=90,IsPartial=true,SecUserNumEntry=7 });
			B.ClaimPayment claimPayment=new B.ClaimPayment { CheckDate=new DateTime(2026,12,16),CheckAmt=80,CarrierName="Synthetic Dental Co",ClinicNum=2,
				DateIssued=DateTime.MinValue,DepositNum=0 };
			Assert.AreEqual(90L,B.ClaimPaymentsRouted.Insert(claimPayment));
			Assert.AreEqual(90L,claimPayment.ClaimPaymentNum);
			Assert.IsTrue(claimPayment.IsPartial);
			Assert.AreEqual(7L,claimPayment.SecUserNumEntry);
			JsonObject body=Fake.Calls.Single().BodyJson!.AsObject();
			Assert.AreEqual(80m,(decimal)body["CheckAmt"]!);
			Assert.AreEqual("2026-12-16",(string)body["CheckDate"]!);
			Assert.IsFalse(body.ContainsKey("DepositNum"),"No deposit: left out (CLAIMS-MOVE-13, S7: the create takes one when set).");
			Assert.IsFalse(body.ContainsKey("IsPartial"));
		}

		///<summary>READS-SETUP: staff saved although required fields were empty: said once with the save, whose line it is, so the window writes its own only where it was not said.</summary>
		[TestMethod]
		public void ClaimPayment_SavedWithRequiredFieldsMissing_IsSaidWithTheSave_AndTheWindowWritesNoLineBeside() {
			const string MEMBER=nameof(ClaimPaymentToUpdate.SavedWithRequiredFieldsMissing);
			Fake.AnswerJson("createClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90 },"\"6\"");
			Fake.AnswerJson("updateClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
			foreach(bool isMissing in new[] { true,false }) {
				B.ClaimPayment claimPayment=new B.ClaimPayment { CheckDate=new DateTime(2026,12,16),CheckAmt=80 };
				B.ClaimPaymentsRouted.Insert(claimPayment,isWithFieldsMissing:isMissing);
				Assert.AreEqual(isMissing,Fake.Calls.Last().BodyJson!.AsObject().ContainsKey(MEMBER));
				B.ClaimPaymentsRouted.Update(claimPayment,isWithFieldsMissing:isMissing);
				Assert.AreEqual(isMissing,Fake.Calls.Last().BodyJson!.AsObject().ContainsKey(MEMBER));
			}
			string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormClaimPayEdit.cs");
			StringAssert.Contains(source,"bool isMissingToldToApi=isSavedWithFieldsMissing && isLogTheApis && OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailMembers.AreTaken();");
			StringAssert.Contains(source,"if(isSavedWithFieldsMissing && !isMissingToldToApi) {");
			Assert.AreEqual(2,source.Split("Saved claim payment with required fields missing.").Length,"One line of its own.");
		}

		[TestMethod]
		public void ClaimPaymentUpdate_TheDepositAlways_IsPartialNever() {
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90 },"\"6\"");
			Fake.AnswerJson("updateClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
			B.ClaimPayment claimPayment=new B.ClaimPayment { ClaimPaymentNum=90,CheckDate=new DateTime(2026,12,16),CheckAmt=80,DepositNum=33,IsPartial=false };
			B.ClaimPaymentsRouted.Update(claimPayment,isDepNew:true);
			JsonObject body=Fake.Calls.Last().BodyJson!.AsObject();
			Assert.AreEqual(33L,(long)body["DepositNum"]!,"Edit Deposit's save (G21).");
			Assert.IsFalse(body.ContainsKey("IsPartial"),"Not set by this window: the API keeps it.");
		}

		///<summary>The API lets whoever may only enter insurance payments finish one, but asks Insurance Payment Edit as soon as anything else would change: a card number in the note of an earlier version
		///is masked by the program with every other save, which the API would take for a change.</summary>
		[TestMethod]
		public void ClaimPaymentFinish_SendsNothingElse_AndARefusedOneIsPartialStill() {
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90 },"\"6\"");
			Fake.Answer("updateClaimPayment",call => FakeClaimsApi.Problem(422,"amounts_differ","The payment is not finished",null));
			Fake.Answer("updateClaimPayment",call => FakeClaimsApi.Json(200,new ClaimPayment { ClaimPaymentNum=90,IsPartial=false }));
			B.ClaimPayment claimPayment=new B.ClaimPayment { ClaimPaymentNum=90,CheckDate=new DateTime(2026,12,16),CheckAmt=80,DepositNum=33,IsPartial=true,
				Note="Card 4111 1111 1111 1111" };
			Assert.ThrowsExactly<ApplicationException>(() => B.ClaimPaymentsRouted.Finish(claimPayment));
			Assert.IsTrue(claimPayment.IsPartial);
			B.ClaimPaymentsRouted.Finish(claimPayment);
			Assert.IsFalse(claimPayment.IsPartial);
			Assert.AreEqual("{\"IsPartial\":false}",Fake.Calls.Last().BodyJson!.ToJsonString());
			Assert.AreEqual("\"6\"",Fake.Calls.Last().IfMatch);
		}

		///<summary>MA-ROUTE-FORMS: a new payment that is cancelled takes its EOBs along in one request, once images are routed too. (Until then the program deletes them first: EobAmendmentFilesDbTests.)</summary>
		[TestMethod]
		public void ClaimPaymentCancelled_TakesItsEobsAlong_AndAFileInUseSaysSo() {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims || x==ApiArea.Images;
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90 },"\"8\"");
			Fake.Answer("deleteClaimPayment",call => FakeClaimsApi.Problem(409,"file_in_use","The file cannot be deleted",null,"It is open somewhere. Close it and try again."));
			Fake.Answer("deleteClaimPayment",call => FakeClaimsApi.Json(200,new { }));
			ApplicationException applicationException=Assert.ThrowsExactly<ApplicationException>(() => B.ClaimPaymentsRouted.DeleteCancelled(new B.ClaimPayment { ClaimPaymentNum=90 }));
			Assert.AreEqual("The file cannot be deleted\r\nIt is open somewhere. Close it and try again.",applicationException.Message);
			B.ClaimPaymentsRouted.DeleteCancelled(new B.ClaimPayment { ClaimPaymentNum=90 });
			Assert.AreEqual("?DeleteEobs=true \"8\"",Fake.Calls.Last().Query+" "+Fake.Calls.Last().IfMatch);
			B.ClaimPaymentsRouted.Delete(new B.ClaimPayment { ClaimPaymentNum=90 });
			Assert.AreEqual("",Fake.Calls.Last().Query,"one that stays, deleted later, does not take them along");
		}

		///<summary>After the hours the server refuses with "because EOBs are attached", though the EOBs were to go with the payment: staff were not told that it is too late, nor what to do.</summary>
		[TestMethod]
		[DataRow(24,"for 24 hours after it was entered, or as long as the user who entered it stays signed in.")]
		[DataRow(1,"for 1 hour after it was entered, or as long as the user who entered it stays signed in.")]
		[DataRow(0,"only as long as the user who entered it stays signed in.")]
		[DataRow(null,"only for some time after it was entered.")]
		public void ClaimPaymentCancelled_AfterTheHours_SaysThatTheTimeHasPassed(int? hours,string howLong) {
			const string TITLE="The insurance payment cannot be deleted";
			const string DETAIL="Not allowed to delete this payment because EOBs are attached.";
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims || x==ApiArea.Images;
			if(hours!=null) {
				_server.Settings.AddEntry(new SystemSetting { Part="Workflow",Group="",Key="Workflow.ClaimPayments.CancelHours",Label="Synthetic label",Type="Integer",Kind="Setting" },hours.Value);
			}
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90,IsPartial=true },"\"8\"");
			Fake.AnswerProblem("deleteClaimPayment",409,"claimpayment_delete_refused",TITLE,detail:DETAIL);
			string GetMessage(Action action) => Assert.ThrowsExactly<ApplicationException>(action).Message;
			Assert.AreEqual("The time in which this payment could be deleted together with its EOBs has passed. That is possible "+howLong+"\r\nNothing was deleted. Delete its EOBs first, then the payment.",
				GetMessage(() => B.ClaimPaymentsRouted.DeleteCancelled(new B.ClaimPayment { ClaimPaymentNum=90 })));
			//Where the EOBs were not to go with it, they are the reason.
			Assert.AreEqual(TITLE+"\r\n"+DETAIL,GetMessage(() => B.ClaimPaymentsRouted.Delete(new B.ClaimPayment { ClaimPaymentNum=90 })));
			//Finished meanwhile: no longer a new payment, however long ago it was entered.
			Fake.ForgetAnswers("getClaimPayment");
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90,IsPartial=false },"\"9\"");
			Assert.AreEqual(TITLE+"\r\n"+DETAIL,GetMessage(() => B.ClaimPaymentsRouted.DeleteCancelled(new B.ClaimPayment { ClaimPaymentNum=90 })));
			//Another reason of the same refusal stays as the server says it.
			Fake.ForgetAnswers("deleteClaimPayment");
			Fake.AnswerProblem("deleteClaimPayment",409,"claimpayment_delete_refused",TITLE,detail:"Not allowed to delete a payment attached to a deposit.");
			Assert.AreEqual(TITLE+"\r\nNot allowed to delete a payment attached to a deposit.",GetMessage(() => B.ClaimPaymentsRouted.DeleteCancelled(new B.ClaimPayment { ClaimPaymentNum=90 })));
		}

		[TestMethod]
		public void DetachFromDeposit_Served_DepositNumZero_OnlyThePaymentsStillOnThatDeposit() {
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90 },"\"6\"");
			Fake.AnswerJson("updateClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
			Dictionary<long,B.ClaimPayment> dictDb=new Dictionary<long,B.ClaimPayment> {
				{ 90,new B.ClaimPayment { ClaimPaymentNum=90,CheckAmt=80,DepositNum=33 } },
				{ 91,new B.ClaimPayment { ClaimPaymentNum=91,CheckAmt=40,DepositNum=34 } } };
			B.ClaimPaymentsRouted.DetachFromDeposit(33,new List<long> { 90,91,92,90 },x => dictDb.TryGetValue(x,out B.ClaimPayment? c) ? c : null);
			List<FakeClaimsApi.Call> listUpdates=Fake.Calls.Where(x => x.OperationId=="updateClaimPayment").ToList();
			Assert.AreEqual(1,listUpdates.Count);
			Assert.AreEqual("/claimpayments/90",listUpdates[0].Path);
			Assert.AreEqual(0L,(long)listUpdates[0].BodyJson!["DepositNum"]!);
			Assert.AreEqual("?Context=DepositEdit",listUpdates[0].Query,"CLAIMS-MOVE-13 (S8): Deposit Slips only, as Edit Deposit checks it.");
			Assert.AreEqual(1,listUpdates[0].BodyJson!.AsObject().Count,"DepositNum alone.");
		}

		[TestMethod]
		public void ClaimPaymentUpdate_Served_WithTheETag_IsPartialAsTheApiAnswers_RefusalAsTheProgramsException() {
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90 },"\"6\"");
			Fake.Answer("updateClaimPayment",call => FakeClaimsApi.Json(200,new ClaimPayment { ClaimPaymentNum=90,IsPartial=false }));
			Fake.Answer("updateClaimPayment",call => FakeClaimsApi.Problem(422,"unprocessable","Not allowed to change the amount on checks attached to deposits.",null));
			B.ClaimPayment claimPayment=new B.ClaimPayment { ClaimPaymentNum=90,CheckDate=new DateTime(2026,12,16),CheckAmt=80,IsPartial=true };
			B.ClaimPaymentsRouted.Update(claimPayment);
			Assert.AreEqual("\"6\"",Fake.Calls.Last().IfMatch);
			Assert.AreEqual("/claimpayments/90",Fake.Calls.Last().Path);
			Assert.IsFalse(claimPayment.IsPartial);
			ApplicationException applicationException=Assert.ThrowsExactly<ApplicationException>(() => B.ClaimPaymentsRouted.Update(claimPayment));
			Assert.AreEqual("Not allowed to change the amount on checks attached to deposits.\r\n"+FakeClaimsApi.DetailUnnamed,applicationException.Message);
		}

		[TestMethod]
		public void ClaimPaymentDelete_Served_WithTheETag_GoneIsQuiet_RefusalAsTheProgramsException() {
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90 },"\"8\"");
			Fake.Answer("deleteClaimPayment",call => FakeClaimsApi.Json(200,new { }));
			Fake.Answer("deleteClaimPayment",call => FakeClaimsApi.Problem(404,"not_found","No such insurance payment.",null));
			Fake.Answer("deleteClaimPayment",call => FakeClaimsApi.Problem(409,"conflict","Not allowed to delete this payment because EOBs are attached.",null));
			B.ClaimPaymentsRouted.Delete(new B.ClaimPayment { ClaimPaymentNum=90 });
			Assert.AreEqual("\"8\"",Fake.Calls.Last().IfMatch);
			B.ClaimPaymentsRouted.Delete(new B.ClaimPayment { ClaimPaymentNum=90 });
			ApplicationException applicationException=Assert.ThrowsExactly<ApplicationException>(() => B.ClaimPaymentsRouted.Delete(new B.ClaimPayment { ClaimPaymentNum=90 }));
			Assert.AreEqual("Not allowed to delete this payment because EOBs are attached.\r\n"+FakeClaimsApi.DetailUnnamed,applicationException.Message);
		}

		///<summary>The version of a delete was read just before it, so whatever somebody else had changed since the window showed the payment went with it: every claim is taken off, also one that was put on meanwhile.</summary>
		[TestMethod]
		[DataRow("Nothing","")]
		[DataRow("The amount","Amount: now 95, in this window 80")]
		[DataRow("A claim was put on it","Claims on it: now 2 (")]
		[DataRow("A claim was taken off","Claims on it: now 0 (")]
		[DataRow("A claim is another one","Claims on it: now 1 (")]
		[DataRow("A claim is paid otherwise","Claims on it: now 1 (")]
		[DataRow("Finished","It is finished now.")]
		[DataRow("Gone meanwhile","")]
		public void ClaimPaymentDeleteShown_ChangedMeanwhile_DeletesNothing_AndSaysWhat(string what,string textExpected) {
			B.ClaimPayment claimPaymentShown=new B.ClaimPayment { ClaimPaymentNum=90,CheckDate=new DateTime(2026,12,16),CheckAmt=80,CheckNum="1044",Note="",IsPartial=true };
			List<B.ClaimPaySplit> listShown=new List<B.ClaimPaySplit> { new B.ClaimPaySplit { ClaimNum=81,InsPayAmt=80 } };
			List<B.ClaimPaySplit>? listNow=new List<B.ClaimPaySplit> { new B.ClaimPaySplit { ClaimNum=81,InsPayAmt=80 } };
			ClaimPayment claimPaymentStored=new ClaimPayment { ClaimPaymentNum=90,CheckDate=new DateOnly(2026,12,16),CheckAmt=80,CheckNum="1044",IsPartial=true };
			switch(what) {
				case "The amount":
					claimPaymentStored.CheckAmt=95;
					break;
				case "A claim was put on it":
					listNow.Add(new B.ClaimPaySplit { ClaimNum=82,InsPayAmt=15 });
					break;
				case "A claim was taken off":
					listNow.Clear();
					break;
				case "A claim is another one":
					listNow[0].ClaimNum=82;
					break;
				case "A claim is paid otherwise":
					listNow[0].InsPayAmt=70;
					break;
				case "Finished":
					claimPaymentStored.IsPartial=false;
					break;
				case "Gone meanwhile":
					listNow=null;
					break;
			}
			Fake.AnswerJson("getClaimPayment",claimPaymentStored,"\"8\"");
			Fake.Answer("deleteClaimPayment",call => FakeClaimsApi.Json(200,new { }));
			void Delete() => B.ClaimPaymentsRouted.DeleteShown(claimPaymentShown,listShown,x => listNow);
			if(textExpected=="") {
				Delete();
				Assert.AreEqual("\"8\"",Fake.Calls.Single(x => x.OperationId=="deleteClaimPayment").IfMatch,"The version that was compared.");
				return;
			}
			ApplicationException applicationException=Assert.ThrowsExactly<ApplicationException>(Delete);
			StringAssert.StartsWith(applicationException.Message,"Somebody else changed this insurance payment meanwhile, so it was not deleted.");
			StringAssert.Contains(applicationException.Message,textExpected);
			Assert.IsInstanceOfType(applicationException.InnerException,typeof(ApiPreconditionFailedException),"The window reads it again.");
			Assert.AreEqual(0,Fake.Calls.Count(x => x.OperationId=="deleteClaimPayment"));
		}

		///<summary>The answer to a delete got lost: pressed again, it is done, and nobody is told of somebody else's change.</summary>
		[TestMethod]
		public void ClaimPaymentDeleteShown_AgainAfterALostAnswer_IsQuiet() {
			Fake.Answer("getClaimPayment",call => FakeClaimsApi.Json(200,new ClaimPayment { ClaimPaymentNum=90 },"\"8\""));
			Fake.Answer("getClaimPayment",call => FakeClaimsApi.Problem(404,"not_found","No such insurance payment.",null));
			Fake.Answer("deleteClaimPayment",call => new FakeAnswer { IsAbort=true });
			B.ClaimPayment claimPaymentShown=new B.ClaimPayment { ClaimPaymentNum=90 };
			Assert.ThrowsExactly<ApplicationException>(() => B.ClaimPaymentsRouted.DeleteShown(claimPaymentShown,new List<B.ClaimPaySplit>(),x => new List<B.ClaimPaySplit>()));
			B.ClaimPaymentsRouted.DeleteShown(claimPaymentShown,new List<B.ClaimPaySplit>(),x => null);
		}

		[TestMethod]
		public void PaymentWindowsLog_TheApisOnlyWhileServed() {
			Assert.IsTrue(B.ClaimPaymentsRouted.IsLogTheApis());
			_isServed=false;
			Assert.IsFalse(B.ClaimPaymentsRouted.IsLogTheApis());
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		[TestMethod]
		public void AttachToPayment_Served_AttachWithTheETag_ThenTheClaimsRow_TheCountOnThePayment() {
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90 },"\"2\"");
			Fake.Answer("attachClaimsToClaimPayment",call => {
				_listClaimProcsDb.Add(new B.ClaimProc { ClaimProcNum=7,ClaimNum=81,ClaimPaymentNum=90 });
				_listClaimProcsDb.Add(new B.ClaimProc { ClaimProcNum=8,ClaimNum=81,ClaimPaymentNum=90 });
				return FakeClaimsApi.Json(200,new ClaimPayment { ClaimPaymentNum=90 });
			});
			Fake.AnswerJson("setClaimPaymentRowOrder",new { });
			Assert.AreEqual(2L,B.ClaimProcs.AttachToPayment(81,90,new DateTime(2026,12,16),3));
			FakeClaimsApi.Call callAttach=Fake.Calls.Single(x => x.OperationId=="attachClaimsToClaimPayment");
			Assert.AreEqual("/claimpayments/90/Attach",callAttach.Path);
			Assert.AreEqual("\"2\"",callAttach.IfMatch);
			Assert.AreEqual(81L,(long)callAttach.BodyJson!["ClaimNums"]![0]!);
			JsonNode rows=Fake.Calls.Single(x => x.OperationId=="setClaimPaymentRowOrder").BodyJson!["Rows"]!;
			Assert.AreEqual(81L,(long)rows[0]!["ClaimNum"]!);
			Assert.AreEqual(3,(int)rows[0]!["PaymentRow"]!);
		}

		[TestMethod]
		public void AttachToPayment_NothingAttachedOrRefused_ZeroAndNoRow() {
			Fake.AnswerJson("attachClaimsToClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
			Fake.AnswerProblem("attachClaimsToClaimPayment",409,"conflict","The claim has nothing received to attach.");
			Assert.AreEqual(0L,B.ClaimProcs.AttachToPayment(81,90,new DateTime(2026,12,16),3));
			Assert.AreEqual(0L,B.ClaimProcs.AttachToPayment(81,90,new DateTime(2026,12,16),3));
			Assert.AreEqual(2,Fake.Calls.Count(x => x.OperationId=="attachClaimsToClaimPayment"));
			Assert.IsFalse(Fake.Calls.Any(x => x.OperationId=="setClaimPaymentRowOrder"));
		}

		///<summary>READS-REPORTS: however many claims are attached, one call attaches them and one gives their order, after those that are there; one with nothing to attach is left out.</summary>
		[TestMethod]
		public void AttachClaimsInOne_OneCallForAll_AndOneForTheOrder() {
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90 },"\"2\"");
			Fake.AnswerJson("attachClaimsToClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
			Fake.AnswerJson("setClaimPaymentRowOrder",new { });
			CollectionAssert.AreEqual(new long[] { 83,81 },B.ClaimsEditRouted.AttachClaimsInOne(90,new long[] { 83,82,81 },4,() => new long[] { 70,81,83 }));
			Assert.AreEqual("83,82,81",string.Join(",",Fake.Calls.Single(x => x.OperationId=="attachClaimsToClaimPayment").BodyJson!["ClaimNums"]!.AsArray()));
			Assert.AreEqual("83:4,81:5",string.Join(",",Fake.Calls.Single(x => x.OperationId=="setClaimPaymentRowOrder").BodyJson!["Rows"]!.AsArray().Select(x => x!["ClaimNum"]+":"+x["PaymentRow"])));
			//nothing attached: no order
			Assert.AreEqual(0,B.ClaimsEditRouted.AttachClaimsInOne(90,new long[] { 82 },4,() => new long[] { 70 }).Count);
			Assert.AreEqual(1,Fake.Calls.Count(x => x.OperationId=="setClaimPaymentRowOrder"));
			Fake.AnswerProblem("attachClaimsToClaimPayment",409,"conflict","The payment is on a deposit.");//the call after the next
			//attached, but what is on the payment has no answer: no claim is said to have nothing
			CollectionAssert.AreEqual(new long[] { 82 },B.ClaimsEditRouted.AttachClaimsInOne(90,new long[] { 82 },4,() => throw new ApiException("getClaimPaymentEdit",0,"","","No answer.")));
			//refused: told, never taken for "nothing to attach"
			Assert.ThrowsExactly<ApiException>(() => B.ClaimsEditRouted.AttachClaimsInOne(90,new long[] { 82 },4,() => throw new InvalidOperationException("not read")));
		}

		///<summary>READS-REPORTS: the API masks a changed note by the numbers that it knows as the payment's own. Nothing is looked up for it here (this class has no database).</summary>
		[TestMethod]
		public void ANoteWithACardNumber_IsMaskedByTheApi_WhenTheClaimsAreReadThere() {
			const string note="Paid by 4111 1111 1111 1111";
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
			try {
				Assert.AreEqual(note,(string)B.ClaimsEditRouted.MakeClaimPaymentJson(new B.ClaimPayment { ClaimPaymentNum=90,Note=note },isUpdate:true)["Note"]!);
				StringAssert.EndsWith((string)B.ClaimsEditRouted.MakeClaimPaymentJson(new B.ClaimPayment { Note=note })["Note"]!,"1111");
				Assert.AreNotEqual(note,(string)B.ClaimsEditRouted.MakeClaimPaymentJson(new B.ClaimPayment { Note=note })["Note"]!,"a new payment has no numbers of its own to look up");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		[TestMethod]
		public void DetachAndRowOrder_Served_OneCallEach() {
			Fake.AnswerJson("detachClaimsFromClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
			Fake.AnswerJson("setClaimPaymentRowOrder",new { });
			B.ClaimProcs.DetachFromPayment(new List<long> { 81,82 },90);
			Assert.AreEqual("/claimpayments/90/Detach",Fake.Calls.Last().Path);
			Assert.AreEqual(2,Fake.Calls.Last().BodyJson!["ClaimNums"]!.AsArray().Count);
			B.ClaimProcs.SetPaymentRow(new List<long> { 81,82 },90,new List<int> { 2,1 });
			JsonNode rows=Fake.Calls.Last().BodyJson!["Rows"]!;
			Assert.AreEqual(2,rows.AsArray().Count);
			Assert.AreEqual(82L,(long)rows[1]!["ClaimNum"]!);
			Assert.AreEqual(1,(int)rows[1]!["PaymentRow"]!);
			B.ClaimProcs.SetPaymentRow(83,90,4);
			Assert.AreEqual(4,(int)Fake.Calls.Last().BodyJson!["Rows"]![0]!["PaymentRow"]!);
			B.ClaimProcs.DetachFromPayment(new List<long>(),90);
			Assert.AreEqual(4,Fake.Calls.Count,"An empty list sends nothing, as the program's returns early.");
		}
		#endregion Insurance payments

		[TestMethod]
		public void UpdateClaimTracking_WithTheETag_TheEntryInMemory() {
			Fake.AnswerJson("getClaimTracking",new ClaimTracking { ClaimTrackingNum=55 },"\"9\"");
			Fake.AnswerJson("updateClaimTracking",new ClaimTracking { ClaimTrackingNum=55 });
			B.ClaimTracking claimTracking=new B.ClaimTracking { ClaimTrackingNum=55,ClaimNum=81,TrackingDefNum=20,Note="Old" };
			B.ClaimsEditRouted.UpdateClaimTracking(claimTracking,"Synthetic follow-up",20,31,7);
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("/claimtrackings/55",call.Path);
			Assert.AreEqual("\"9\"",call.IfMatch);
			Assert.AreEqual("Synthetic follow-up",(string)call.BodyJson!["Note"]!);
			Assert.AreEqual(31L,(long)call.BodyJson!["TrackingErrorDefNum"]!);
			Assert.AreEqual(7L,(long)call.BodyJson!["UserNum"]!);
			Assert.AreEqual(20L,(long)call.BodyJson!["TrackingDefNum"]!,"Always sent: the API sets the claim's custom tracking with it (G24).");
			Assert.AreEqual("Synthetic follow-up",claimTracking.Note);
			Assert.AreEqual(31L,claimTracking.TrackingErrorDefNum);
		}
	}
}

// CLAIMS-MOVE-4 (docs/specs/claims-move-program.md, sections 3, 4.2 and 6): making claims with the claims area served by the OpenPMS API: the
// request createClaimsFromProcedures gets from the program's choices, the question loop (a 409 question asked, the same request sent again with the
// answer; Cancel sends nothing more), the claims read back, the program's words of a claim not made shown while every other detail stays out,
// and Edit Claim's Cancel of a new claim through cancelNewClaim with the ETag getClaim read. On the fake API (FakeClaimsApi); no database: the
// read-back goes through ClaimsAreaRouted's test hook. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsCreateApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private Dictionary<long,B.Claim> _dictClaimsDb=null!;
		///<summary>From the answer to a question on.</summary>
		private int _countToLose;
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			_dictClaimsDb=new Dictionary<long,B.Claim>();
			B.ClaimsAreaRouted.FuncReadClaimOverride=claimNum => _dictClaimsDb.TryGetValue(claimNum,out B.Claim? claim) ? claim : null;
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsAreaRouted.FuncReadClaimOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private static ProblemQuestion ZeroFeeQuestion() {
			return new ProblemQuestion { Code="zero_fee_procedure",Text="You are about to make a primary claim that will include a $0 procedure.  Continue?",
				Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Label="OK",Value="continue" },
					new ProblemQuestionChoicesItem { Label="Cancel",Value="cancel" } } };
		}

		private static ClaimCreateResult Result(params long[] arrayClaimNums) {
			return new ClaimCreateResult { Claims=arrayClaimNums.Select(x => new Claim { ClaimNum=x }).ToList() };
		}

		///<summary>READS-SETUP: what the provider ticked is said with the claim that is made of it, whose line it is then; the program writes its own only for a server that doesn't take it.</summary>
		[TestMethod]
		public void TickedByTheProvider_IsSaidWithTheClaim_OrTheProgramWritesTheLine() {
			CreateClaimsFromProceduresRequest MakeRequest() => ApiClaims.MakeCreateRequest(7,new long[] { 31 },"PreAuth",61,62,"Self",ApiClaims.SourceTreatPlan);
			string ToText(CreateClaimsFromProceduresRequest request) => System.Text.Json.JsonSerializer.Serialize(request,ApiJson.Options);
			CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest=MakeRequest();
			Assert.IsFalse(ToText(createClaimsFromProceduresRequest).Contains("IsTickedByProvider"),"Of the button nothing is said.");
			try {
				OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailMembers.FuncAreTakenOverride=() => false;
				Assert.IsFalse(ApiClaims.SetTickedByProvider(createClaimsFromProceduresRequest));
				Assert.IsFalse(ToText(createClaimsFromProceduresRequest).Contains("IsTickedByProvider"));
				OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailMembers.FuncAreTakenOverride=() => true;
				Assert.IsTrue(ApiClaims.SetTickedByProvider(createClaimsFromProceduresRequest));
				StringAssert.Contains(ToText(createClaimsFromProceduresRequest),"\"IsTickedByProvider\":true");
			}
			finally {
				OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailMembers.FuncAreTakenOverride=null;
			}
			string source=ApiAreaTests.ReadSource("OpenPmsDentalBusiness","Data Interface","PredetPreAuths.cs").Replace("\r","");
			StringAssert.Contains(source,"if(!preAuthClaimResult.IsTickedToldToApi) {\n\t\t\t\t\t\tSecurityLogs.MakeLogEntry(EnumPermType.ClaimEdit,patNum,\"Predetermination made by");
		}

		///<summary>A preauthorization that the program sends by itself: the claim identifier that Edit Claim's Save would put there is stored with that save's operation, and nothing else of the
		///claim with it. One that the claim has stays. A refused save leaves it without one, and the check before the send says so.</summary>
		[TestMethod]
		public void FillClaimIdentifier_OnlyWhereThereIsNone_AndOnlyThat() {
			using PrefsFilled prefsFilled=new PrefsFilled();
			B.Pref prefBefore=B.Prefs.GetOne(nameof(B.PrefName.ClaimIdPrefix));
			B.Providers.FillCacheFromTable(B.Crud.ProviderCrud.ListToTable(new List<B.Provider>(),"Provider"));
			try {
				B.Prefs.UpdateValueForKey(new B.Pref { PrefNum=prefBefore.PrefNum,PrefName=prefBefore.PrefName,ValueString="[PatNum]/" });
				B.Patient patient=new B.Patient { PatNum=7,LName="Sample",FName="Robin" };
				B.Claim claim=new B.Claim { ClaimNum=81,PatNum=7,ClaimStatus="W",ClaimType="PreAuth",ClaimIdentifier="TYPED" };
				B.PreAuthClaims.FillClaimIdentifier(claim,patient);
				Assert.AreEqual(("TYPED",0),(claim.ClaimIdentifier,Fake.Calls.Count),"It has one.");
				claim.ClaimIdentifier="";
				Fake.AnswerProblem("saveClaimEdit",403,"forbidden","Not allowed.");
				B.PreAuthClaims.FillClaimIdentifier(claim,patient);
				Assert.AreEqual("",claim.ClaimIdentifier,"Refused: not stored.");
				Fake.ForgetAnswers("saveClaimEdit");
				Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"5\"");
				Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
				B.PreAuthClaims.FillClaimIdentifier(claim,patient);
				Assert.AreEqual("7/81",claim.ClaimIdentifier);
				FakeClaimsApi.Call call=Fake.Calls.Last();
				Assert.AreEqual(("saveClaimEdit","/claims/81/Save","\"5\""),(call.OperationId,call.Path,call.IfMatch));
				Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse("{\"Claim\":{\"ClaimType\":\"PreAuth\"},\"ClaimIdentifier\":\"7/81\"}"),call.BodyJson),call.Body);
			}
			finally {
				B.Prefs.UpdateValueForKey(prefBefore);
				B.Providers.ClearCache();
			}
		}

		[TestMethod]
		public void MakeCreateRequest_TheProgramsChoices_OtherWithItsPlan_TheRestWithout() {
			CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest=ApiClaims.MakeCreateRequest(7,new long[] { 31,0,32,31 },"Other",61,62,
				"Spouse",ApiClaims.SourceAccount);
			CollectionAssert.AreEqual(new long[] { 31,32 },createClaimsFromProceduresRequest.ProcNums);
			Assert.AreEqual(61L,createClaimsFromProceduresRequest.PlanNum);
			Assert.AreEqual(62L,createClaimsFromProceduresRequest.InsSubNum);
			Assert.AreEqual("Spouse",createClaimsFromProceduresRequest.PatRelat);
			createClaimsFromProceduresRequest=ApiClaims.MakeCreateRequest(7,new long[] { 31 },"P",0,0,null,ApiClaims.SourceProcNotBilled);
			Assert.IsNull(createClaimsFromProceduresRequest.PlanNum);
			Assert.IsNull(createClaimsFromProceduresRequest.InsSubNum);
			Assert.IsNull(createClaimsFromProceduresRequest.PatRelat);
			Assert.AreEqual("ProcNotBilled",createClaimsFromProceduresRequest.Source);
		}

		[TestMethod]
		public void CreateClaims_Question_AskedThenTheSameRequestWithTheAnswer_ClaimsReadBack() {
			Fake.AnswerProblem("createClaimsFromProcedures",409,ApiClaims.CodeQuestion,"A question.",ZeroFeeQuestion());
			Fake.AnswerJson("createClaimsFromProcedures",new ClaimCreateResult { Claims=Result(81,82).Claims,Messages=new List<string> { "Excluded: D0120." } });
			_dictClaimsDb[81]=new B.Claim { ClaimNum=81,ClaimStatus="W" };
			_dictClaimsDb[82]=new B.Claim { ClaimNum=82,ClaimStatus="H" };
			List<ApiQuestion> listAsked=new List<ApiQuestion>();
			B.ClaimsRoutedCreate claimsRoutedCreate=B.ClaimsAreaRouted.CreateClaims(ApiClaims.MakeCreateRequest(7,new long[] { 31,32 },"P",0,0,null,
				ApiClaims.SourceAccount),x => { listAsked.Add(x); return ApiClaims.GetChoiceValue(x,"OK"); });
			Assert.AreEqual("zero_fee_procedure",listAsked.Single().Code);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			Assert.AreEqual(2,listCalls.Count);
			JsonNode bodyFirst=listCalls[0].BodyJson!;
			Assert.AreEqual(7L,(long)bodyFirst["PatNum"]!);
			Assert.AreEqual("P",(string)bodyFirst["ClaimType"]!);
			Assert.AreEqual("Account",(string)bodyFirst["Source"]!);
			Assert.IsNull(bodyFirst["Answers"],"No answers before the first question.");
			Assert.AreEqual("continue",(string)listCalls[1].BodyJson!["Answers"]!["zero_fee_procedure"]!);
			Assert.AreEqual(bodyFirst["ProcNums"]!.ToJsonString(),listCalls[1].BodyJson!["ProcNums"]!.ToJsonString(),"The same request again.");
			CollectionAssert.AreEqual(new long[] { 81,82 },claimsRoutedCreate.ListClaims.Select(x => x.ClaimNum).ToList(),"Read back, in the API's order.");
			CollectionAssert.AreEqual(new[] { "Excluded: D0120." },claimsRoutedCreate.ListMessages);
			Assert.IsFalse(claimsRoutedCreate.IsCancelled);
			Assert.AreEqual("",claimsRoutedCreate.ErrorText);
		}

		///<summary>PreAuthorization pressed again after a lost answer, also when the API asked something first: the claim that was made then opens, and there is no second one. After an answer it is another one.</summary>
		[TestMethod]
		public void CreateClaims_PressedAgainAfterALostAnswer_AnswersTheClaimThatWasMade() {
			_server.IsReplaying=true;
			foreach(bool isAsked in new[] { false,true }) {
				int countMade=0;
				Fake.Answer("createClaimsFromProcedures",call => {
					if(isAsked && call.BodyJson!["Answers"]==null) {
						return FakeClaimsApi.Problem(409,ApiClaims.CodeQuestion,"A question.",ZeroFeeQuestion());
					}
					countMade++;
					_dictClaimsDb[90+countMade]=new B.Claim { ClaimNum=90+countMade,ClaimStatus="W" };
					return FakeClaimsApi.Json(200,Result(90+countMade));
				});
				B.ClaimsRoutedCreate Press() => B.ClaimsAreaRouted.CreateClaims(ApiClaims.MakeCreateRequest(7,new long[] { 31 },"PreAuth",61,62,"Self",ApiClaims.SourceTreatPlan),
					x => {
						_server.CountAnswersToLose=_countToLose;
						return ApiClaims.GetChoiceValue(x,"OK");
					});
				_countToLose=10;//the transport's own tries too
				_server.CountAnswersToLose=isAsked ? 0 : _countToLose;
				Assert.AreNotEqual("",Press().ErrorText);
				_server.CountAnswersToLose=_countToLose=0;
				Assert.AreEqual(1,countMade);
				Assert.AreEqual(91L,Press().ListClaims.Single().ClaimNum,"Asked: "+isAsked);
				Assert.AreEqual(1,countMade,"Asked: "+isAsked);
				Assert.AreEqual(92L,Press().ListClaims.Single().ClaimNum);
				Fake.ForgetAnswers("createClaimsFromProcedures");
			}
		}

		///<summary>New Claim got no answer, staff find its claim and delete it, here or on another computer, and press New Claim again: a claim is made, and opens.</summary>
		[TestMethod]
		public void CreateClaims_TheFirstClaimDeletedInBetween_IsMadeAnew() {
			_server.IsReplaying=true;
			int countMade=0;
			HashSet<long> hashSetStored=new HashSet<long>();
			Fake.Answer("createClaimsFromProcedures",call => {
				countMade++;
				hashSetStored.Add(90+countMade);
				_dictClaimsDb[90+countMade]=new B.Claim { ClaimNum=90+countMade,ClaimStatus="W" };
				return FakeClaimsApi.Json(200,Result(90+countMade));
			});
			Fake.Answer("getClaim",call => {
				long claimNum=long.Parse(call.Path.Split('/').Last(),System.Globalization.CultureInfo.InvariantCulture);
				return hashSetStored.Contains(claimNum) ? FakeClaimsApi.Json(200,new Claim { ClaimNum=claimNum },"\"1\"") : FakeClaimsApi.Problem(404,"not_found","No such claim.",null);
			});
			Fake.Answer("deleteClaimWithProcedures",call => {
				hashSetStored.Clear();
				_dictClaimsDb.Clear();
				return new FakeAnswer { Status=204,Body="" };
			});
			B.ClaimsRoutedCreate Press() => B.ClaimsAreaRouted.CreateClaims(ApiClaims.MakeCreateRequest(7,new long[] { 31 },"P",0,0,null,ApiClaims.SourceAccount),x => null);
			foreach(bool isHere in new[] { true,false }) {
				int countBefore=countMade;
				_server.CountAnswersToLose=10;//the transport's own tries too
				Assert.AreNotEqual("",Press().ErrorText);
				_server.CountAnswersToLose=0;
				Assert.AreEqual(countBefore+1,countMade);
				if(isHere) {
					ApiClaims.DeleteClaimWithProcedures(90+countMade);
				}
				else {
					hashSetStored.Clear();
					_dictClaimsDb.Clear();
				}
				Assert.AreEqual(90L+countBefore+2,Press().ListClaims.Single().ClaimNum,"Here: "+isHere);
				Assert.AreEqual(countBefore+2,countMade,"Here: "+isHere);
			}
		}

		///<summary>While the API only asks something about one save, another one gets no answer: it is still known, and pressed again it is there once.</summary>
		[TestMethod]
		public void AnotherSaveWithoutAnAnswer_WhileAQuestionIsOnItsWay_IsStillKnown() {
			_server.IsReplaying=true;
			int countAttached=0;
			void Attach() => ApiClaims.CreateClaimAttach(81,"claim.pdf","claim.pdf");
			Fake.Answer("createClaimAttach",call => {
				countAttached++;
				return FakeClaimsApi.Json(200,new ClaimAttach { ClaimAttachNum=countAttached });
			});
			Fake.Answer("createClaimsFromProcedures",call => {
				_server.CountAnswersToLose=10;
				Assert.ThrowsExactly<ApiUnavailableException>(Attach);
				_server.CountAnswersToLose=0;
				return FakeClaimsApi.Problem(409,ApiClaims.CodeQuestion,"A question.",ZeroFeeQuestion());
			});
			Assert.IsTrue(B.ClaimsAreaRouted.CreateClaims(ApiClaims.MakeCreateRequest(7,new long[] { 31 },"P",0,0,null,ApiClaims.SourceAccount),x => null).IsCancelled);
			Attach();
			Assert.AreEqual(1,countAttached);
		}

		[TestMethod]
		public void CreateClaims_TertiaryRefusedAfterTheSecondary_ClaimsReadBackAndTheRefusalApart() {
			//CLAIMS-MOVE-13 follow-up (Q3, 15880a3): a 200 with the claims made and the refusal in ErrorText and ErrorTitle, not in Messages.
			Fake.AnswerJson("createClaimsFromProcedures",new ClaimCreateResult { Claims=Result(83).Claims,Messages=new List<string> { "Excluded: D0120." },
				ErrorText="The tertiary plan does not cover these procedures.",ErrorTitle="Tertiary Claim Error" });
			_dictClaimsDb[83]=new B.Claim { ClaimNum=83,ClaimStatus="H" };
			B.ClaimsRoutedCreate claimsRoutedCreate=B.ClaimsAreaRouted.CreateClaims(ApiClaims.MakeCreateRequest(7,new long[] { 31 },"P",0,0,null,
				ApiClaims.SourceAccount),x => null);
			CollectionAssert.AreEqual(new long[] { 83 },claimsRoutedCreate.ListClaims.Select(x => x.ClaimNum).ToList(),"The secondary stays made.");
			CollectionAssert.AreEqual(new[] { "Excluded: D0120." },claimsRoutedCreate.ListMessages,"The refusal is not a notice.");
			Assert.AreEqual("",claimsRoutedCreate.ErrorText,"The call itself was not refused.");
			Assert.AreEqual("The tertiary plan does not cover these procedures.",claimsRoutedCreate.PartialErrorText);
			Assert.AreEqual("Tertiary Claim Error",claimsRoutedCreate.PartialErrorTitle);
		}

		[TestMethod]
		public void CreateClaims_NothingRefused_NoPartialError() {
			Fake.AnswerJson("createClaimsFromProcedures",new ClaimCreateResult { Claims=Result(84).Claims });
			_dictClaimsDb[84]=new B.Claim { ClaimNum=84,ClaimStatus="W" };
			B.ClaimsRoutedCreate claimsRoutedCreate=B.ClaimsAreaRouted.CreateClaims(ApiClaims.MakeCreateRequest(7,new long[] { 31 },"P",0,0,null,
				ApiClaims.SourceAccount),x => null);
			Assert.AreEqual("",claimsRoutedCreate.PartialErrorText);
			Assert.AreEqual("",claimsRoutedCreate.PartialErrorTitle);
		}

		[TestMethod]
		public void CreateClaims_QuestionCancelled_NothingMoreSent() {
			Fake.AnswerProblem("createClaimsFromProcedures",409,ApiClaims.CodeQuestion,"A question.",ZeroFeeQuestion());
			B.ClaimsRoutedCreate claimsRoutedCreate=B.ClaimsAreaRouted.CreateClaims(ApiClaims.MakeCreateRequest(7,new long[] { 31 },"P",0,0,null,null),
				x => ApiClaims.GetChoiceValue(x,"Cancel"));
			Assert.IsTrue(claimsRoutedCreate.IsCancelled);
			Assert.AreEqual(1,Fake.Calls.Count);
			Assert.AreEqual(0,claimsRoutedCreate.ListClaims.Count);
		}

		[TestMethod]
		public void CreateClaims_QuestionAskedAgainAfterItsAnswer_IsARefusalNotALoop() {
			Fake.AnswerProblem("createClaimsFromProcedures",409,ApiClaims.CodeQuestion,"A question.",ZeroFeeQuestion());
			B.ClaimsRoutedCreate claimsRoutedCreate=B.ClaimsAreaRouted.CreateClaims(ApiClaims.MakeCreateRequest(7,new long[] { 31 },"P",0,0,null,null),
				x => ApiClaims.GetChoiceValue(x,"OK"));
			Assert.AreEqual(2,Fake.Calls.Count);
			Assert.AreEqual("A question.\r\n"+FakeClaimsApi.DetailUnnamed,claimsRoutedCreate.ErrorText);
		}

		[TestMethod]
		public void CreateClaims_Refused_ShowsTheProgramsWords() {
			Fake.AnswerProblem("createClaimsFromProcedures",422,ApiClaims.CodeClaimNotMade,"The claim was not made.",null,
				"No primary claim will be created due to all procedures being marked as NoBillIns.");
			B.ClaimsRoutedCreate claimsRoutedCreate=B.ClaimsAreaRouted.CreateClaims(ApiClaims.MakeCreateRequest(7,new long[] { 31 },"P",0,0,null,null),
				x => null);
			Assert.AreEqual("The claim was not made.\r\nNo primary claim will be created due to all procedures being marked as NoBillIns.",
				claimsRoutedCreate.ErrorText);
			_server.Claims=new FakeClaimsApi();//The first answer would stay the fake's last.
			Fake.AnswerProblem("createClaimsFromProcedures",422,"preauth","Not allowed.",null,"A preauthorization has no payment.");
			claimsRoutedCreate=B.ClaimsAreaRouted.CreateClaims(ApiClaims.MakeCreateRequest(7,new long[] { 31 },"P",0,0,null,null),x => null);
			Assert.AreEqual("Not allowed.\r\nA preauthorization has no payment.",claimsRoutedCreate.ErrorText,"Any other refusal says why too.");
		}

		[TestMethod]
		public void ConfirmAsker_YesIsTheFirstChoice_NoCancels() {
			ApiQuestion apiQuestion=new ApiQuestion("zero_fee_procedure","Continue?",new List<(string,string)> { ("OK","continue"),("Cancel","cancel") });
			List<string> listShown=new List<string>();
			Assert.AreEqual("continue",ApiClaims.MakeConfirmAsker(x => { listShown.Add(x); return true; })(apiQuestion));
			Assert.IsNull(ApiClaims.MakeConfirmAsker(x => false)(apiQuestion));
			CollectionAssert.AreEqual(new[] { "Continue?" },listShown,"The program's confirmation shows the API's words.");
		}

		[TestMethod]
		public void QuestionButtons_ByTheChoicesLabels() {
			Assert.AreEqual(ApiQuestionButtons.OkCancel,ApiClaims.GetQuestionButtons(new ApiQuestion("a","t",new List<(string,string)> { ("OK","1"),("Cancel","2") })));
			Assert.AreEqual(ApiQuestionButtons.YesNo,ApiClaims.GetQuestionButtons(new ApiQuestion("a","t",new List<(string,string)> { ("No","n"),("Yes","y") })));
			Assert.AreEqual(ApiQuestionButtons.YesNoCancel,ApiClaims.GetQuestionButtons(new ApiQuestion("a","t",
				new List<(string,string)> { ("Yes","y"),("No","n"),("Cancel","c") })));
			ApiQuestion apiQuestionOther=new ApiQuestion("a","t",new List<(string,string)> { ("Primary","p"),("Secondary","s") });
			Assert.AreEqual(ApiQuestionButtons.Other,ApiClaims.GetQuestionButtons(apiQuestionOther));
			Assert.AreEqual("s",ApiClaims.GetChoiceValue(apiQuestionOther,"secondary"));
			Assert.IsNull(ApiClaims.GetChoiceValue(apiQuestionOther,"Cancel"),"Cancel stops; nothing is sent.");
		}

		[TestMethod]
		public void StepLead_NewClaimPicksMedical_PrimaryMenuTheDentalPrimary_ThenOthersWithTheLeadClaim() {
			Fake.AnswerJson("createClaimsFromProcedures",Result(81));
			Fake.AnswerJson("createClaimsFromProcedures",Result(82,83));
			_dictClaimsDb[81]=new B.Claim { ClaimNum=81,ClaimStatus="W" };
			_dictClaimsDb[82]=new B.Claim { ClaimNum=82,ClaimStatus="H" };
			_dictClaimsDb[83]=new B.Claim { ClaimNum=83,ClaimStatus="U" };
			CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest=ApiClaims.SetStepLead(ApiClaims.MakeCreateRequest(7,new long[] { 31,32 },"P",
				0,0,null,ApiClaims.SourceAccount),isPrimaryMenu:false);
			B.ClaimsRoutedCreate claimsRoutedCreateLead=B.ClaimsAreaRouted.CreateClaims(createClaimsFromProceduresRequest,x => null);
			CollectionAssert.AreEqual(new long[] { 81 },claimsRoutedCreateLead.ListClaims.Select(x => x.ClaimNum).ToList());
			B.ClaimsRoutedCreate claimsRoutedCreateOthers=B.ClaimsAreaRouted.CreateClaims(ApiClaims.SetStepOthers(createClaimsFromProceduresRequest,81),x => null);
			CollectionAssert.AreEqual(new long[] { 82,83 },claimsRoutedCreateOthers.ListClaims.Select(x => x.ClaimNum).ToList());
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			Assert.AreEqual("Lead",(string)listCalls[0].BodyJson!["Step"]!);
			Assert.IsNull(listCalls[0].BodyJson!["PickMedicalClaim"],"New Claim: the API picks the medical claim as the program does (its default).");
			Assert.IsNull(listCalls[0].BodyJson!["LeadClaimNum"]);
			Assert.AreEqual("Others",(string)listCalls[1].BodyJson!["Step"]!);
			Assert.AreEqual(81L,(long)listCalls[1].BodyJson!["LeadClaimNum"]!);
			Assert.AreEqual(listCalls[0].BodyJson!["ProcNums"]!.ToJsonString(),listCalls[1].BodyJson!["ProcNums"]!.ToJsonString(),"The same procedures.");
			CreateClaimsFromProceduresRequest createClaimsFromProceduresRequestMenu=ApiClaims.SetStepLead(ApiClaims.MakeCreateRequest(7,new long[] { 31 },"P",
				0,0,null,ApiClaims.SourceAccount),isPrimaryMenu:true);
			Assert.AreEqual(false,createClaimsFromProceduresRequestMenu.PickMedicalClaim,"The Primary menu item makes the dental primary only.");
			Assert.AreEqual("Lead",createClaimsFromProceduresRequestMenu.Step);
		}

		[TestMethod]
		public void StepOthers_AnswersOfTheLeadCallAreNotCarried() {
			Fake.AnswerProblem("createClaimsFromProcedures",409,ApiClaims.CodeQuestion,"A question.",ZeroFeeQuestion());
			Fake.AnswerJson("createClaimsFromProcedures",Result(81));
			_dictClaimsDb[81]=new B.Claim { ClaimNum=81,ClaimStatus="W" };
			CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest=ApiClaims.SetStepLead(ApiClaims.MakeCreateRequest(7,new long[] { 31 },"P",
				0,0,null,ApiClaims.SourceAccount),isPrimaryMenu:false);
			B.ClaimsAreaRouted.CreateClaims(createClaimsFromProceduresRequest,x => ApiClaims.GetChoiceValue(x,"OK"));
			Assert.IsNotNull(createClaimsFromProceduresRequest.Answers);
			Assert.IsNull(ApiClaims.SetStepOthers(createClaimsFromProceduresRequest,81).Answers,"Others asks its own questions.");
		}

		[TestMethod]
		public void StepLead_PrimaryMenuWithoutADentalPlan_ClaimNotMadeInTheProgramsWords() {
			Fake.AnswerProblem("createClaimsFromProcedures",422,ApiClaims.CodeClaimNotMade,"The claim was not made.",null,
				"The patient does not have any dental insurance plans.");
			B.ClaimsRoutedCreate claimsRoutedCreate=B.ClaimsAreaRouted.CreateClaims(ApiClaims.SetStepLead(ApiClaims.MakeCreateRequest(7,new long[] { 31 },
				"P",0,0,null,ApiClaims.SourceAccount),isPrimaryMenu:true),x => null);
			Assert.AreEqual("The claim was not made.\r\nThe patient does not have any dental insurance plans.",claimsRoutedCreate.ErrorText);
			Assert.AreEqual(0,claimsRoutedCreate.ListClaims.Count);
		}

		[TestMethod]
		public void CancelNewClaim_GetClaimThenCancelNewWithItsETag() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"7\"");
			Fake.AnswerJson("cancelNewClaim",new { });
			ApiClaims.CancelNewClaim(81);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			CollectionAssert.AreEqual(new[] { "getClaim","cancelNewClaim" },listCalls.Select(x => x.OperationId).ToList());
			Assert.AreEqual("/claims/81/CancelNew",listCalls[1].Path);
			Assert.AreEqual("\"7\"",listCalls[1].IfMatch);
		}

		[TestMethod]
		public void CancelNewClaim_PaymentEntered_ComesBackInTheApisWords() {
			Fake.AnswerProblem("cancelNewClaim",409,"payment_entered","Not allowed to cancel because an insurance payment was entered.");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ApiClaims.CancelNewClaim(81));
			Assert.AreEqual("payment_entered",ex.Code);
			Assert.AreEqual("Not allowed to cancel because an insurance payment was entered.\r\n"+FakeClaimsApi.DetailUnnamed,B.ClaimsAreaRouted.GetUserText(ex));
		}

		[TestMethod]
		public void Refusal_WithReferences_NamesTheClaim_KeepsTheNumberForSupport() {
			//NAMES (docs/specs/record-names.md, section 8): Problem.references, checked: an unknown kind and words not in the text are left out.
			Fake.Answer("cancelNewClaim",call => {
				FakeAnswer fakeAnswer=FakeClaimsApi.Problem(409,"payment_entered","Not allowed to cancel claim 81: an insurance payment was entered.",null);
				JsonNode problem=JsonNode.Parse(fakeAnswer.Body)!;
				problem["references"]=JsonNode.Parse("[{\"kind\":\"Claim\",\"num\":81,\"text\":\"claim 81\"},{\"kind\":\"Spaceship\",\"num\":3,\"text\":\"claim 81\"},"
					+"{\"kind\":\"Claim\",\"num\":82,\"text\":\"claim 82\"}]");
				fakeAnswer.Body=problem.ToJsonString();
				return fakeAnswer;
			});
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ApiClaims.CancelNewClaim(81));
			Assert.AreEqual(1,ex.References.Count);
			StringAssert.Contains(ex.ToLogLine(),"payment_entered");
			Assert.IsFalse(ex.ToLogLine().Contains("Sampleton"),"the log keeps numbers only");
			B.RecordNameBook recordNameBook=new B.RecordNameBook();
			recordNameBook.Add(B.RecordNames.GetClaimName(new B.ClaimNameFacts { ClaimNum=81,PatNum=7,PatientName="Sampleton, Alex",DateService=new DateTime(2026,6,10),
				ClaimType="P",CarrierName="Example Dental Benefits",ClaimFee=412,ClaimStatus="S",DateSent=new DateTime(2026,6,12) }));
			string text=B.ClaimsAreaRouted.GetUserText(ex,x => recordNameBook);
			StringAssert.StartsWith(text,"Not allowed to cancel the claim of Sampleton, Alex, ");
			StringAssert.EndsWith(text,"Numbers: claim 81.");
		}

		[TestMethod]
		public void Refusal_NotValid_SaysWhatIsNotValid_InWords_TheLogNamesTheFieldsOnly() {
			//FB-4h (docs/specs/fb4-revisions.md, section 11; owner, 2026-12-19: Edit Claim's "The request is not valid" needs more)
			List<FieldError> listFieldErrors=new List<FieldError>();
			listFieldErrors.Add(new FieldError { Field="Procedures[0].Procedure.AptNum",Message="a key, or null" });
			listFieldErrors.Add(new FieldError { Field="Claim.DateService",Message="a date" });
			for(int i=0;i<5;i++) {
				listFieldErrors.Add(new FieldError { Field="ClaimProcs["+i+"].InsPayAmt",Message="Synthetic reason that may quote 12.50" });
			}
			Fake.Answer("cancelNewClaim",call => FakeClaimsApi.Problem(400,"validation_failed","The request is not valid",null,
				listFieldErrors:listFieldErrors));
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ApiClaims.CancelNewClaim(81));
			string text=B.ClaimsAreaRouted.GetUserText(ex,x => new B.RecordNameBook());
			StringAssert.StartsWith(text,"The request is not valid\r\n"+FakeClaimsApi.DetailUnnamed+"\r\nWhat was not valid:\r\n");
			StringAssert.Contains(text,"- Procedure 1 > Procedure > Appointment number: a key, or null");
			StringAssert.Contains(text,"- Claim > Date service: a date");
			StringAssert.Contains(text,"- Claim proc 1 > Ins pay amt: ");
			StringAssert.EndsWith(text,"and 2 more");
			string logLine=ex.ToLogLine();
			StringAssert.Contains(logLine,"fields=Procedures[0].Procedure.AptNum,Claim.DateService,ClaimProcs[0].InsPayAmt");
			Assert.IsFalse(logLine.Contains("a key, or null") || logLine.Contains("12.50"),"the log names the fields, never the API's reasons");
		}

		[TestMethod]
		public void Refusal_TheApisNames_InTheMessageBox_NeverInTheLogOrTheException() {
			//NAMES-API (docs/specs/record-names.md, section 8): Problem.references[].name shown in place of the words, without reading the database;
			//the log line, the plain text and an exception's message (a crash report writes it) keep numbers only.
			const string nameClaim="the claim of Sampleton, Alex, 06/10/2026, Example Dental Benefits (primary), $412.00, Sent 06/12/2026";
			Fake.Answer("cancelNewClaim",call => {
				FakeAnswer fakeAnswer=FakeClaimsApi.Problem(409,"payment_entered","Not allowed to cancel claim 81: an insurance payment was entered.",null);
				JsonNode problem=JsonNode.Parse(fakeAnswer.Body)!;
				problem["references"]=JsonNode.Parse("[{\"kind\":\"Claim\",\"num\":81,\"text\":\"claim 81\",\"name\":\""+nameClaim+"\"}]");
				fakeAnswer.Body=problem.ToJsonString();
				return fakeAnswer;
			});
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ApiClaims.CancelNewClaim(81));
			Assert.AreEqual(nameClaim,ex.References.Single().Name);
			string text=B.ClaimsAreaRouted.GetUserText(ex,x => {
				Assert.Fail("a record the API named is not read from the database");
				return B.RecordNameBook.Empty;
			});
			Assert.AreEqual("Not allowed to cancel "+nameClaim+": an insurance payment was entered.\r\n"+FakeClaimsApi.DetailUnnamed+"\r\nNumbers: claim 81.",text);
			Assert.AreEqual("Not allowed to cancel claim 81: an insurance payment was entered.\r\n"+FakeClaimsApi.DetailUnnamed,B.ClaimsAreaRouted.GetPlainText(ex));
			Assert.IsFalse(ex.ToLogLine().Contains("Sampleton"),"the log line keeps numbers only");
			Assert.IsFalse(ex.Message.Contains("Sampleton"));
			ApplicationException exRefused=B.ClaimsOutsideRouted.Refused("cancelNewClaim","claim 81",ex,"Prefix: ");
			Assert.AreEqual("Prefix: Not allowed to cancel claim 81: an insurance payment was entered.\r\n"+FakeClaimsApi.DetailUnnamed,exRefused.Message,"an exception's message: numbers only");
			Assert.IsFalse(exRefused.ToString().Contains("Sampleton"),"nor anything a crash report writes of it");
			Assert.AreEqual("Prefix: "+text,((B.ClaimsAreaFailedException)exRefused).GetUserText(),"the message box names the claim");
		}

		[TestMethod]
		public void Refusal_AWithheldName_TheClaimByItsKindAlone_NeverReadFromTheDatabase() {
			//NAMES-WITHHELD (docs/specs/record-names.md, section 8): Problem.references[].withheld, the name left out on purpose (a clinic the user is
			//restricted from, a permission): the message box shows the record by its kind, and the program reads no name of its own.
			Fake.Answer("cancelNewClaim",call => {
				FakeAnswer fakeAnswer=FakeClaimsApi.Problem(409,"payment_entered","Not allowed to cancel claim 81: an insurance payment was entered.",null);
				JsonNode problem=JsonNode.Parse(fakeAnswer.Body)!;
				problem["references"]=JsonNode.Parse("[{\"kind\":\"Claim\",\"num\":81,\"text\":\"claim 81\",\"withheld\":true}]");
				fakeAnswer.Body=problem.ToJsonString();
				return fakeAnswer;
			});
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ApiClaims.CancelNewClaim(81));
			Assert.IsTrue(ex.References.Single().IsWithheld);
			string text=B.ClaimsAreaRouted.GetUserText(ex,x => {
				Assert.Fail("a withheld record is not read from the database");
				return B.RecordNameBook.Empty;
			});
			Assert.AreEqual("Not allowed to cancel the claim: an insurance payment was entered.\r\n"+FakeClaimsApi.DetailUnnamed+"\r\nNumbers: claim 81.",text);
			Assert.AreEqual("Not allowed to cancel claim 81: an insurance payment was entered.\r\n"+FakeClaimsApi.DetailUnnamed,B.ClaimsAreaRouted.GetPlainText(ex));
		}
	}
}

// CLAIMS-MOVE-6 (docs/specs/claims-move-program.md, section 4.6): the ERA windows' writers with the claims area served by the OpenPMS API, at the
// program's own write points: a claim of the ERA matched (Etrans835Attaches.CreateForClaim: attachEraClaim) or unmatched (DetachEraClaim:
// detachEraClaim), the ERA claim in memory as the program leaves it; the claim picked by hand (its identifier with attachEraClaim, G16); a note
// and the ERA window's close (updateEtransNote with the transaction's ETag); an ERA deleted (deleteEra); the missing summaries
// (addMissingEraSummaries); Auto Process (autoProcessEra, G19); Batch (finalizeEraPayment with Partial, finalizeClaimPaymentDates, G17). On the
// fake API; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using ApiFieldsChangedException=OpenPmsDentalBusiness.Api.Rows.ApiFieldsChangedException;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsEraApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isServed;
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			_isServed=true;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isServed;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private static B.Hx835_Claim MakeEraClaim(int clpSegmentIndex,long claimNum,bool isAttached) {
			B.X835 x835=new B.X835 { EtransSource=new B.Etrans { EtransNum=41 } };
			return new B.Hx835_Claim { Era=x835,ClpSegmentIndex=clpSegmentIndex,ClaimNum=claimNum,IsAttachedToClaim=isAttached };
		}

		[TestMethod]
		public void CreateForClaim_Served_AttachEraClaim_TheEraClaimMatchedInMemory() {
			Fake.AnswerJson("attachEraClaim",new { });
			B.Hx835_Claim hx835_Claim=MakeEraClaim(7,0,false);
			B.Etrans835Attaches.CreateForClaim(hx835_Claim.Era,hx835_Claim,81,true,new List<B.Etrans835Attach>());
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("/etranss/41/AttachClaim",call.Path);
			Assert.AreEqual(7,(int)call.BodyJson!["ClpSegmentIndex"]!);
			Assert.AreEqual(81L,(long)call.BodyJson!["ClaimNum"]!);
			Assert.AreEqual(81L,hx835_Claim.ClaimNum);
			Assert.IsTrue(hx835_Claim.IsAttachedToClaim);
		}

		[TestMethod]
		public void CreateForClaim_AlreadyMatchedAndNotForced_NoCall() {
			B.Hx835_Claim hx835_Claim=MakeEraClaim(7,81,true);
			List<B.Etrans835Attach> listEtrans835Attaches=new List<B.Etrans835Attach> { new B.Etrans835Attach { EtransNum=41,ClpSegmentIndex=7,ClaimNum=81 } };
			B.Etrans835Attaches.CreateForClaim(hx835_Claim.Era,hx835_Claim,81,false,listEtrans835Attaches);
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		///<summary>The window whose ERA the API has read has no attaches of its own (its list is empty), and the API says that the claim is matched. Matched again, a claim that was split off in the payment window would lose
		///its place on the ERA, and its payment would be shown as a total payment of the claim that it left.</summary>
		[TestMethod]
		public void CreateForClaim_TheApiSaysThatItIsMatched_NoCall_UnlessItIsForAnotherClaimOrPicked() {
			using PrefsFilled prefsFilled=new PrefsFilled();
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
			try {
				Fake.AnswerJson("attachEraClaim",new { });
				JsonObject jsonObject=EraRig.MakeAnswer(EraRig.Read(EraRig.MESSAGE));
				jsonObject["Message"]!["Claims"]![1]!["MatchKind"]="Found";
				B.X835 x835=new B.Api.ClaimsArea.EraRead(new B.Api.ClaimsArea.EraQuestion(31),jsonObject).X835!;
				List<B.Etrans835Attach> listEtrans835Attaches=new List<B.Etrans835Attach>();
				void Match(B.Hx835_Claim hx835_Claim,long claimNum) => B.Etrans835Attaches.CreateForClaim(x835,hx835_Claim,claimNum,!hx835_Claim.IsAttachedToClaim,listEtrans835Attaches);//as the window does
				B.Hx835_Claim hx835_ClaimMatched=x835.ListClaimsPaid[0];
				long claimNumMatched=hx835_ClaimMatched.ClaimNum;
				Assert.IsTrue(hx835_ClaimMatched.IsAttachedToClaim && claimNumMatched>0);
				Match(hx835_ClaimMatched,claimNumMatched);
				Assert.AreEqual(0,Fake.Calls.Count,"The claims that were split off would lose their place on the ERA.");
				B.Hx835_Claim hx835_ClaimFound=x835.ListClaimsPaid[1];//by its number only: the first opening matches it, and the second one not again
				Assert.IsFalse(hx835_ClaimFound.IsAttachedToClaim);
				long claimNumFound=hx835_ClaimFound.StateOfApi.Claim!.ClaimNum;
				Match(hx835_ClaimFound,claimNumFound);
				Match(hx835_ClaimFound,claimNumFound);
				Assert.AreEqual(1,Fake.Calls.Count);
				B.Etrans835Attaches.CreateForClaim(x835,hx835_ClaimMatched,claimNumMatched,true,listEtrans835Attaches);//picked by a person
				Match(hx835_ClaimMatched,claimNumMatched+500);//another claim than the one that the API knows
				Assert.AreEqual(3,Fake.Calls.Count);
			}
			finally {
				PracticeClock.FuncGetPracticeTimeOverride=null;
			}
		}

		[TestMethod]
		public void DetachEraClaim_Served_DetachEraClaim_TheEraClaimAsTheProgramLeavesIt() {
			Fake.AnswerJson("detachEraClaim",new { });
			B.Hx835_Claim hx835_Claim=MakeEraClaim(3,81,true);
			B.Etrans835Attaches.DetachEraClaim(hx835_Claim);
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("/etranss/41/DetachClaim",call.Path);
			Assert.AreEqual(3,(int)call.BodyJson!["ClpSegmentIndex"]!);
			Assert.AreEqual(0L,hx835_Claim.ClaimNum);
			Assert.IsTrue(hx835_Claim.IsAttachedToClaim,"A detached ERA claim counts as attached to claim 0, as the program's row says.");
		}

		[TestMethod]
		public void UpdateClaimIdentifier_Served_WritesNothing_TheIdentifierGoesWithTheMatch() {
			B.Claims.UpdateClaimIdentifier(81,"TRACK0001");//No database in this test: a write would throw.
			Assert.AreEqual(0,Fake.Calls.Count);
			Fake.AnswerJson("attachEraClaim",new { });
			B.Hx835_Claim hx835_Claim=MakeEraClaim(7,0,false);
			B.Etrans835Attaches.CreateForClaim(hx835_Claim.Era,hx835_Claim,81,true,new List<B.Etrans835Attach>(),
				claimIdentifierPicked:B.ClaimsEraRouted.GetClaimIdentifierPicked("TRACK0001"));
			Assert.AreEqual("TRACK0001",(string)Fake.Calls.Single().BodyJson!["ClaimIdentifier"]!);
		}

		[TestMethod]
		public void ClaimIdentifierPicked_TheTrackingNumber_NotEmptyOrZero() {
			Assert.AreEqual("TRACK0001",B.ClaimsEraRouted.GetClaimIdentifierPicked("TRACK0001"));
			Assert.IsNull(B.ClaimsEraRouted.GetClaimIdentifierPicked("0"));
			Assert.IsNull(B.ClaimsEraRouted.GetClaimIdentifierPicked(""));
			Fake.AnswerJson("attachEraClaim",new { });
			B.Hx835_Claim hx835_Claim=MakeEraClaim(7,0,false);
			B.Etrans835Attaches.CreateForClaim(hx835_Claim.Era,hx835_Claim,81,true,new List<B.Etrans835Attach>());
			Assert.IsNull(Fake.Calls.Single().BodyJson!["ClaimIdentifier"],"A match not picked by hand sends none.");
		}

		[TestMethod]
		public void AutoProcess_UnsavedNoteFirst_ThenAutoProcessEra_TheAnswerAsTheProgramsResult() {
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41,Note="Stored." },"\"6\"");
			Fake.AnswerJson("updateEtransNote",new Etrans { EtransNum=41 });
			Fake.AnswerJson("autoProcessEra",new AutoProcessEraResponse { Posted=new List<long> { 81,82 },Status="Partial",Note="Automatic processing attempted.",
				Left=new List<AutoProcessEraResponseLeftItem> { new AutoProcessEraResponseLeftItem { ClpSegmentIndex=3,Reason="Claim 83: no match." } } });
			AutoProcessEraResponse autoProcessEraResponse=B.ClaimsEraRouted.AutoProcess(41,"Typed in the window.",Begun("Stored."));
			CollectionAssert.AreEqual(new[] { "getEtrans","updateEtransNote","autoProcessEra" },Fake.Calls.Select(x => x.OperationId).ToList());
			Assert.AreEqual("Typed in the window.",(string)Fake.Calls[1].BodyJson!["Note"]!);
			Assert.AreEqual("/etranss/41/AutoProcess",Fake.Calls[2].Path);
			B.EraAutomationResult eraAutomationResult=B.ClaimsEraRouted.MakeAutomationResult(autoProcessEraResponse,null);
			Assert.AreEqual(2,eraAutomationResult.CountClaimsProcessed);
			Assert.IsFalse(eraAutomationResult.IsPaymentFinalized);
			CollectionAssert.AreEqual(new[] { "Claim 83: no match." },eraAutomationResult.ListClaimErrors);
			Assert.AreEqual(B.X835Status.Partial,B.ClaimsEraRouted.GetStatus(autoProcessEraResponse,eraAutomationResult));
			_server.Claims=new FakeClaimsApi();
			Fake.AnswerJson("autoProcessEra",new AutoProcessEraResponse { Posted=new List<long> { 81 },ClaimPaymentNum=91,Status="Finalized" });
			autoProcessEraResponse=B.ClaimsEraRouted.AutoProcess(41,"Same.",Begun("Same."));
			Assert.AreEqual(1,Fake.Calls.Count,"A note already saved is not sent again.");
			eraAutomationResult=B.ClaimsEraRouted.MakeAutomationResult(autoProcessEraResponse,null);
			Assert.IsTrue(eraAutomationResult.IsPaymentFinalized);
			Assert.AreEqual(B.X835Status.Finalized,B.ClaimsEraRouted.GetStatus(autoProcessEraResponse,eraAutomationResult));
		}

		///<summary>The message after Auto Process said why a claim was not entered, but not whose claim it was.</summary>
		[TestMethod]
		public void AutoProcess_ClaimsThatWereLeft_HaveThePatientsNames_AsInTheProgram() {
			const string REASON="The claim is held.\r\n";
			B.X835 x835=MakeEraClaim(3,0,false).Era;
			typeof(B.X835).GetField("_listClaimsPaid",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(x835,new List<B.Hx835_Claim> {
				new B.Hx835_Claim { Era=x835,ClpSegmentIndex=3,PatientName=new B.Hx835_Name { Fname="CHRIS",Mname="",Lname="EXAMPLE",Suffix="",SubscriberId="" } } });
			AutoProcessEraResponse autoProcessEraResponse=new AutoProcessEraResponse { Status="Unprocessed",Left=new List<AutoProcessEraResponseLeftItem> {
				new AutoProcessEraResponseLeftItem { ClpSegmentIndex=3,Reason="Claims could not be matched to payments." },
				new AutoProcessEraResponseLeftItem { ClpSegmentIndex=9,ClaimNum=81,Reason=REASON } } };
			B.EraAutomationResult eraAutomationResult=B.ClaimsEraRouted.MakeAutomationResult(autoProcessEraResponse,x835,"",
				x => x==81 ? new B.Patient { FName="Robin",LName="Example" } : null);
			CollectionAssert.AreEqual(new[] { "CHRIS EXAMPLE" },eraAutomationResult.ListPatNamesWithoutClaimMatch);
			CollectionAssert.AreEqual(new[] { "Robin Example\r\nErrors For Claim:\r\n"+REASON },eraAutomationResult.ListClaimErrors);
			Assert.IsFalse(eraAutomationResult.AreAllClaimsReceived());
			string message=B.EraAutomationResult.CreateMessage(new List<B.EraAutomationResult> { eraAutomationResult },isForSingleEra:true);
			StringAssert.Contains(message,"CHRIS EXAMPLE");
			StringAssert.Contains(message,"Robin Example");
		}

		///<summary>The message after Auto Process did not say that a claim was split by itself: the API says it only in the note.</summary>
		[TestMethod]
		public void AutoProcess_ClaimsSplitByThemselves_AreInTheMessage_WithoutThoseOfAnEarlierRun() {
			const string SPLIT="Auto split: Robin Example, the claim of 06/10/2026, Example Dental Plan (primary): D2740 moved to a new unsent claim (CO-97 on procedure D2740).";
			const string BEFORE="Automatic processing attempted on 6/1/2026\r\nAuto split: Chris Example, the claim of 06/01/2026: D0120 moved to a new unsent claim (CO-97 on procedure D0120).";
			foreach(string before in new[] { "",BEFORE }) {
				B.EraAutomationResult eraAutomationResult=B.ClaimsEraRouted.MakeAutomationResult(new AutoProcessEraResponse { Posted=new List<long> { 81 },Status="Partial",
					Note="Automatically received on 6/12/2026\r\n"+SPLIT+(before=="" ? "" : "\r\n"+before) },null,before);
				CollectionAssert.AreEqual(new[] { SPLIT },eraAutomationResult.ListAutoSplitNotes);
				StringAssert.Contains(B.EraAutomationResult.CreateMessage(new List<B.EraAutomationResult> { eraAutomationResult },true),"Claims Split Automatically: 1\r\n"+SPLIT);
			}
			Assert.AreEqual(0,B.ClaimsEraRouted.MakeAutomationResult(new AutoProcessEraResponse(),null,"Typed.").ListAutoSplitNotes.Count);
		}

		///<summary>After Delete the window said "Not found", since its close saved the note of the ERA that it had just deleted.</summary>
		[TestMethod]
		public void EraWindow_Wiring_ADeletedEraIsNotSavedAtTheClose() {
			string source=ClaimsReviewFailureTests.ReadSource("OpenPmsDental","Forms","FormEtrans835Edit.cs");
			ClaimsReviewFailureTests.AssertBefore(ClaimsReviewFailureTests.MethodBody(source,"private void butDelete_Click("),"EtransL.TryDeleteEra(","_isEraDeleted=true;");
			ClaimsReviewFailureTests.AssertBefore(ClaimsReviewFailureTests.MethodBody(source,"private void FormEtrans835Edit_FormClosing("),"if(_isEraDeleted || _x835==null) {","if(CloseRouted(out bool isRefused)) {");
		}

		[TestMethod]
		public void AutoProcess_Refused_InTheProgramsWords() {
			Fake.AnswerProblem("autoProcessEra",409,"era_not_processable","Only ERAs with a status of Unprocessed, Partial, or NotFinalized can be processed automatically.");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => B.ClaimsEraRouted.AutoProcess(41,"",Begun("")));
			Assert.AreEqual("Only ERAs with a status of Unprocessed, Partial, or NotFinalized can be processed automatically.\r\n"+FakeClaimsApi.DetailUnnamed,B.ClaimsAreaRouted.GetUserText(ex));
		}

		private static ProblemQuestion DetachPreauthsQuestion() {
			return new ProblemQuestion { Code="detach_era_preauths",Text="There are preauths that have not been attached to an internal claim or have not been "
				+"detached from the ERA.  Would you like to automatically detach and ignore these preauths?",
				Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Label="Yes",Value="Yes" },
					new ProblemQuestionChoicesItem { Label="No",Value="No" } } };
		}

		[TestMethod]
		public void FinalizeBatchPartial_QuestionThenPartialPayment_ReadBack() {
			Fake.AnswerProblem("finalizeEraPayment",409,ApiClaims.CodeQuestion,"A question.",DetachPreauthsQuestion());
			Fake.AnswerJson("finalizeEraPayment",new FinalizeEraPaymentResponse { ClaimPaymentNum=91 });
			List<string> listAsked=new List<string>();
			B.ClaimPayment? claimPayment=B.ClaimsEraRouted.FinalizeBatchPartial(41,x => { listAsked.Add(x.Code); return ApiClaims.GetChoiceValue(x,"Yes"); },
				claimPaymentNum => new B.ClaimPayment { ClaimPaymentNum=claimPaymentNum,IsPartial=true },out string errorText);
			Assert.AreEqual(91L,claimPayment!.ClaimPaymentNum);
			Assert.AreEqual("",errorText);
			CollectionAssert.AreEqual(new[] { "detach_era_preauths" },listAsked);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			Assert.AreEqual("/etranss/41/Finalize",listCalls[0].Path);
			Assert.IsTrue((bool)listCalls[0].BodyJson!["Partial"]!);
			Assert.AreEqual("Yes",(string)listCalls[1].BodyJson!["Answers"]!["detach_era_preauths"]!);
		}

		[TestMethod]
		public void FinalizeBatchPartial_NoIsCancelled_NothingShown_ARefusalInTheApisWords() {
			Fake.AnswerProblem("finalizeEraPayment",409,B.ClaimsEraRouted.CodeCancelled,"Cancelled.");
			Assert.IsNull(B.ClaimsEraRouted.FinalizeBatchPartial(41,x => "No",x => null,out string errorText));
			Assert.AreEqual("",errorText);
			_server.Claims=new FakeClaimsApi();
			Fake.AnswerProblem("finalizeEraPayment",409,"era_claims_not_received","One or more claims are not received.");
			Assert.IsNull(B.ClaimsEraRouted.FinalizeBatchPartial(41,x => null,x => null,out errorText));
			Assert.AreEqual("One or more claims are not received.\r\n"+FakeClaimsApi.DetailUnnamed,errorText);
		}

		[TestMethod]
		public void DateInsFinalizedHelper_Served_FinalizeClaimPaymentDates() {
			Fake.AnswerJson("finalizeClaimPaymentDates",new { });
			B.ClaimProcs.DateInsFinalizedHelper(91,DateTime.Today,81);
			B.ClaimProcs.DateInsFinalizedHelper(92,DateTime.Today);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			Assert.AreEqual("/claimpayments/91/FinalizeDates",listCalls[0].Path);
			Assert.AreEqual(81L,(long)listCalls[0].BodyJson!["OnlyClaimNum"]!);
			Assert.IsNull(listCalls[1].BodyJson!["OnlyClaimNum"]);
		}

		///<summary>Alone, without a note: a server without the feature refuses the member, so it goes only where the ERA was answered with it.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void SetEraFinished_SendsNothingElse(bool isFinished) {
			Fake.AnswerJson("updateEtransNote",new Etrans { EtransNum=41 });
			OpenPmsDentalBusiness.Api.ClaimsArea.TypedPayments.FuncIsServedOverride=() => true;
			try {
				ApiClaims.SetEraFinished(41,isFinished);
			}
			finally {
				OpenPmsDentalBusiness.Api.ClaimsArea.TypedPayments.FuncIsServedOverride=null;
			}
			Assert.AreEqual("{\"EraFinished\":"+(isFinished ? "true" : "false")+"}",Fake.Calls.Single().Body);
		}

		[TestMethod]
		public void SettleEraClaim_SendsTheClaimAndWhatWasSeen_OrTheClaimAlone() {
			Fake.AnswerJson("updateEtransNote",new Etrans { EtransNum=41 });
			OpenPmsDentalBusiness.Api.ClaimsArea.EnteredShort.FuncIsServedOverride=() => true;
			try {
				ApiClaims.SettleEraClaim(41,55,33.6m);
				ApiClaims.SettleEraClaim(41,55,null);
			}
			finally {
				OpenPmsDentalBusiness.Api.ClaimsArea.EnteredShort.FuncIsServedOverride=null;
			}
			CollectionAssert.AreEqual(new[] { "{\"ClaimsSettled\":[{\"ClaimNum\":55,\"Missing\":33.6}]}","{\"ClaimsSettled\":[{\"ClaimNum\":55}]}" },Fake.Calls.Select(x => x.Body).ToArray());
		}

		[TestMethod]
		public void SaveNote_EraWindowClosed_UpdateEtransNoteWithTheETag() {
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41 },"\"6\"");
			Fake.AnswerJson("updateEtransNote",new Etrans { EtransNum=41 });
			Assert.IsTrue(B.ClaimsEraRouted.SaveNote(new B.Etrans { EtransNum=41,Note="Checked." },isEraWindowClosed:true));
			Assert.IsTrue(B.ClaimsEraRouted.SaveNote(new B.Etrans { EtransNum=41,Note="Printed" },isEraWindowClosed:false));
			List<FakeClaimsApi.Call> listCalls=Fake.Calls.Where(x => x.OperationId=="updateEtransNote").ToList();
			Assert.AreEqual("/etranss/41/Note",listCalls[0].Path);
			Assert.AreEqual("\"6\"",listCalls[0].IfMatch);
			Assert.AreEqual("Checked.",(string)listCalls[0].BodyJson!["Note"]!);
			Assert.IsTrue((bool)listCalls[0].BodyJson!["EraWindowClosed"]!);
			Assert.IsNull(listCalls[1].BodyJson!["EraWindowClosed"],"A note alone: left out.");
		}

		///<summary>The window always sent its note as it closed, with a version read just then: an old note was written over a colleague's.</summary>
		[TestMethod]
		public void EraWindowCloses_ItsNoteGoesOnlyWhenItWasChangedThere() {
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41,Note="Of a colleague." },"\"6\"");
			Fake.AnswerJson("updateEtransNote",new Etrans { EtransNum=41 });
			B.EraNoteBegun eraNoteBegun=Begun("Loaded.");
			Assert.IsTrue(B.ClaimsEraRouted.CloseEraWindow(41,null,eraNoteBegun));
			CollectionAssert.AreEqual(new[] { "getEtrans","updateEtransNote" },Fake.Calls.Select(x => x.OperationId).ToArray());
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("Of a colleague.",(string)call.BodyJson!["Note"]!,"As it is stored, not as the window has it.");
			Assert.IsTrue((bool)call.BodyJson!["EraWindowClosed"]!);
			Assert.AreEqual("\"6\"",call.IfMatch);
			//Changed by both
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => B.ClaimsEraRouted.CloseEraWindow(41,"Typed.",eraNoteBegun));
			Assert.AreEqual("Of a colleague.",(string)ex.Stored.Single().Value!);
			Assert.AreEqual("getEtrans",Fake.Calls.Last().OperationId,"Nothing was sent.");
			ex.Accept();
			Assert.IsTrue(B.ClaimsEraRouted.CloseEraWindow(41,"Typed.",eraNoteBegun));
			call=Fake.Calls.Last();
			Assert.AreEqual("Typed.",(string)call.BodyJson!["Note"]!);
			Assert.AreEqual("\"6\"",call.IfMatch);
			Assert.IsFalse(eraNoteBegun.IsChanged("Typed."));
			//The same text with other line ends is no change of a colleague's
			_server.Claims=new FakeClaimsApi();
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41,Note="One.\nTwo." },"\"7\"");
			Fake.AnswerJson("updateEtransNote",new Etrans { EtransNum=41 });
			Assert.IsTrue(B.ClaimsEraRouted.CloseEraWindow(41,"Three.",Begun("One.\r\nTwo.")));
			Assert.AreEqual("Three.",(string)Fake.Calls.Last().BodyJson!["Note"]!);
			_isServed=false;
			Assert.IsFalse(B.ClaimsEraRouted.CloseEraWindow(41,"Typed.",Begun("")));
		}

		private static B.EraNoteBegun Begun(string note) {
			B.EraNoteBegun eraNoteBegun=new B.EraNoteBegun();
			eraNoteBegun.Take(note);
			return eraNoteBegun;
		}

		///<summary>Stored, though no answer came: the next note goes over it without a question, and one that is put back as it was is sent too.</summary>
		[TestMethod]
		public void EraNote_ThatWasSentWithoutAnAnswer_IsNoColleagues() {
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41,Note="Loaded." },"\"6\"");
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41,Note="First." },"\"7\"");
			Fake.AnswerProblem("updateEtransNote",503,"","Not now.");
			Fake.AnswerJson("updateEtransNote",new Etrans { EtransNum=41 });
			B.EraNoteBegun eraNoteBegun=Begun("Loaded.");
			Assert.Throws<ApiException>(() => B.ClaimsEraRouted.CloseEraWindow(41,"First.",eraNoteBegun));
			Assert.IsTrue(eraNoteBegun.IsChanged("Loaded."),"Put back, it is to be sent, or the first one stays.");
			Assert.IsTrue(B.ClaimsEraRouted.CloseEraWindow(41,"First, and more.",eraNoteBegun));
			Assert.AreEqual("First, and more.",(string)Fake.Calls.Last().BodyJson!["Note"]!);
			Assert.IsFalse(eraNoteBegun.IsOwn("First."),"Saved: from now on that would be somebody else's.");
		}

		///<summary>A colleague saves between the window's two requests: read and sent once again, with theirs. A second time the refusal is told.</summary>
		[TestMethod]
		public void EraWindowCloses_TheNoteChangesInBetween_ReadAndSentOnceAgain() {
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41,Note="First." },"\"6\"");
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41,Note="Of a colleague." },"\"7\"");
			Fake.Answer("updateEtransNote",call => call.IfMatch=="\"7\"" ? FakeClaimsApi.Json(200,new Etrans { EtransNum=41 }) : FakeClaimsApi.Problem(412,"precondition_failed","Changed",null));
			Assert.IsTrue(B.ClaimsEraRouted.CloseEraWindow(41,null,Begun("Loaded.")));
			CollectionAssert.AreEqual(new[] { "getEtrans","updateEtransNote","getEtrans","updateEtransNote" },Fake.Calls.Select(x => x.OperationId).ToArray());
			Assert.AreEqual("Of a colleague.",(string)Fake.Calls.Last().BodyJson!["Note"]!);
			_server.Claims=new FakeClaimsApi();
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41,Note="First." },"\"6\"");
			Fake.AnswerProblem("updateEtransNote",412,"precondition_failed","Changed");
			Assert.Throws<ApiPreconditionFailedException>(() => B.ClaimsEraRouted.CloseEraWindow(41,null,Begun("Loaded.")));
			Assert.AreEqual(4,Fake.Calls.Count);
		}

		[TestMethod]
		public void SaveNote_NotServed_FalseAndNoCall() {
			_isServed=false;
			Assert.IsFalse(B.ClaimsEraRouted.SaveNote(new B.Etrans { EtransNum=41 },isEraWindowClosed:true));
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		[TestMethod]
		public void DeleteEra_WithTheETag_RefusalInTheApisWords() {
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41 },"\"2\"");
			Fake.AnswerProblem("deleteEra",409,ApiClaims.CodeEraHasReceivedClaims,"You cannot delete an ERA with received claims attached.");
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => ApiClaims.DeleteEra(41));
			Assert.AreEqual(ApiClaims.CodeEraHasReceivedClaims,apiException.Code);
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("/etranss/41/DeleteEra",call.Path);
			Assert.AreEqual("\"2\"",call.IfMatch);
		}

		[TestMethod]
		public void AddMissingSummaries_Served_TheRangeAsDates_RefusalOnlyLogged() {
			Fake.AnswerJson("addMissingEraSummaries",new AddMissingEraSummariesResponse { SummariesMade=2 });
			Assert.IsTrue(B.ClaimsEraRouted.AddMissingSummaries(new DateTime(2026,11,1),new DateTime(2026,11,30,23,59,59)));
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("2026-11-01",(string)call.BodyJson!["DateFrom"]!);
			Assert.AreEqual("2026-11-30",(string)call.BodyJson!["DateTo"]!);
			_server.Claims=new FakeClaimsApi();
			Fake.AnswerProblem("addMissingEraSummaries",409,"claims_owned_by_program","The program owns the claims area.");
			Assert.IsTrue(B.ClaimsEraRouted.AddMissingSummaries(new DateTime(2026,11,1),DateTime.MaxValue));
		}
	}
}

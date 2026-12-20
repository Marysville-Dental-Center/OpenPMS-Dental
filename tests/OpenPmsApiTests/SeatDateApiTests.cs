// SEAT-DATE-1 and SEAT-DATE-2 (docs/specs/seat-date-claims.md, sections 2 to 5, 7 and 9): a prosthetic claim the OpenPMS API keeps until its seat.
// The feature check (ClaimSeatDate on /claims, with its operations); the calls (listClaimSeatHolds' query, releaseClaimSeatHold's and
// waitClaimSeatHold's bodies, each with the claim's ETag); Edit Claim's save answering its ETag for the call after it; the held claims of a creation;
// New Claim's claims opened in turn (Cancel cancels one only, the first saved leads); the strip's lines, the released line, Date on Seat's list;
// the status lock (a waiting claim saved with its stored status, a held secondary's H; the fake refusing another, 409 claim_seat_held);
// Claims to Send's Waiting for Seat rows (the patient from the References, named, withheld or missing); the refusals in the API's words
// (claim_seat_held with the claims by name, 412). On the fake API; no database. Synthetic data only.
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
	public class SeatDateApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private readonly Dictionary<long,B.Claim> _dictClaimsDb=new Dictionary<long,B.Claim>();
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			B.ClaimsAreaRouted.FuncReadClaimOverride=claimNum => _dictClaimsDb.TryGetValue(claimNum,out B.Claim? claim) ? claim : null;
			B.ClaimsEditRouted.FuncReadClaimProcsOverride=claimNum => new List<B.ClaimProc>();
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsEditRouted.FuncReadClaimProcsOverride=null;
			B.ClaimsAreaRouted.FuncReadClaimOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			ApiClaims.FuncIsSeatDateServedOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private static string Same(string text) {
			return text;
		}

		private static SystemCapabilities Capabilities(bool isFeatureListed,params string[] arrayExcept) {
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			SystemPart systemPart=new SystemPart { Name="insurance",Enabled=true };
			List<string> listFeatures=new List<string> { ApiClaims.FeatureClaimsArea };
			if(isFeatureListed) {
				listFeatures.Add(ApiClaims.FeatureClaimSeatDate);
			}
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=ApiClaims.ResourcePath,Since="1.0",
				Operations=ApiClaims.OperationIds.Concat(ApiClaims.OperationIdsSeatDate).Distinct().Except(arrayExcept).ToList(),Features=listFeatures });
			systemCapabilities.Parts.Add(systemPart);
			return systemCapabilities;
		}

		private static ClaimSeatHold Hold(string state="Waiting") {
			return new ClaimSeatHold { HoldNum=5,State=state,Group="Bridges",PrepDate=new DateOnly(2026,12,1),ProcNums=new List<long> { 41,42,43 },
				SeatCodes=new List<string> { "N4118","N4119" } };
		}

		///<summary>A procedure without its constructor (it reads a preference; no database here).</summary>
		private sealed class ProcInit {
			public long ProcNum;
			public long CodeNum;
			public long ProvNum;
			public string ToothNum="";
			public string ToothRange="";
			public B.ProcStat ProcStatus=B.ProcStat.TP;
			public DateTime ProcDate;
		}

		private static B.Procedure Proc(ProcInit procInit) {
			B.Procedure procedure=(B.Procedure)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(B.Procedure));
			procedure.ProcNum=procInit.ProcNum;
			procedure.CodeNum=procInit.CodeNum;
			procedure.ProvNum=procInit.ProvNum;
			procedure.ToothNum=procInit.ToothNum;
			procedure.ToothRange=procInit.ToothRange;
			procedure.ProcStatus=procInit.ProcStatus;
			procedure.ProcDate=procInit.ProcDate;
			return procedure;
		}

		private static List<B.Procedure> Bridge() {
			return new List<B.Procedure> {
				Proc(new ProcInit { ProcNum=41,ToothNum="4",ToothRange="" }),
				Proc(new ProcInit { ProcNum=42,ToothNum="5",ToothRange="" }),
				Proc(new ProcInit { ProcNum=43,ToothNum="6",ToothRange="" }) };
		}

		private static string ShortDate(int year,int month,int day) {
			return new DateTime(year,month,day).ToShortDateString();
		}

		#region The feature
		[TestMethod]
		public void Served_OnlyWithTheFeatureAndItsOperations_AtASupportedVersion() {
			Assert.IsTrue(ApiClaims.IsSeatDateServed(Capabilities(true)));
			Assert.IsFalse(ApiClaims.IsSeatDateServed(Capabilities(false)),"No ClaimSeatDate: nothing shows (section 7).");
			Assert.IsFalse(ApiClaims.IsSeatDateServed(Capabilities(true,"releaseClaimSeatHold")));
			Assert.IsFalse(ApiClaims.IsSeatDateServed(null));
			SystemCapabilities systemCapabilitiesV2=Capabilities(true);
			systemCapabilitiesV2.ApiVersion="2.0";
			Assert.IsFalse(ApiClaims.IsSeatDateServed(systemCapabilitiesV2));
			foreach(string operationId in ApiClaims.OperationIdsSeatDate) {
				Assert.IsTrue(ApiOperations.All.Any(x => x.OperationId==operationId),"Generated: "+operationId);
			}
		}

		[TestMethod]
		public void ServedKept_TheClaimsAreaFirst() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.IsFalse(ApiClaims.IsSeatDateServedKept(),"The claims area not the API's here: no seat-date part.");
			ApiClaims.FuncIsSeatDateServedOverride=() => true;
			Assert.IsTrue(ApiClaims.IsSeatDateServedKept());
		}
		#endregion The feature

		#region The calls
		[TestMethod]
		public void ListClaimSeatHolds_StateAndClinic_TheItems() {
			Fake.AnswerJson("listClaimSeatHolds",new ClaimSeatHoldList { Items=new List<ClaimSeatHoldListItem> {
				new ClaimSeatHoldListItem { ClaimNum=81,PatNum=12,ClinicNum=2,Hold=Hold(),Alert=ApiClaims.SeatAlertNotBooked } } });
			List<ClaimSeatHoldListItem> listItems=ApiClaims.ListClaimSeatHolds(ApiClaims.SeatHoldWaiting,2);
			Assert.AreEqual(81,listItems.Single().ClaimNum);
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("/claims/SeatHolds",call.Path);
			StringAssert.Contains(call.Query,"State=Waiting");
			StringAssert.Contains(call.Query,"ClinicNum=2");
			ApiClaims.ListClaimSeatHolds();
			Assert.IsFalse(Fake.Calls.Last().Query.Contains("ClinicNum"),"Every clinic the user sees.");
		}

		[TestMethod]
		public void ReleaseClaimSeatHold_OnSeatWithTheProcedure_OnPrepDateWithout_EachWithTheETag() {
			Fake.AnswerJson("releaseClaimSeatHold",new ClaimSeatHoldReleaseResult { Claims=new List<Claim> { new Claim { ClaimNum=81 } } },"\"8\"");
			ClaimSeatHoldReleaseResult claimSeatHoldReleaseResult=ApiClaims.ReleaseClaimSeatHold(81,"\"7\"",ApiClaims.ReleaseOnSeat,55);
			Assert.AreEqual(81,claimSeatHoldReleaseResult.Claims.Single().ClaimNum);
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("/claims/81/ReleaseSeatHold",call.Path);
			Assert.AreEqual("\"7\"",call.IfMatch);
			Assert.AreEqual("Seat",(string)call.BodyJson!["On"]!);
			Assert.AreEqual(55L,(long)call.BodyJson!["SeatProcNum"]!);
			ApiClaims.ReleaseClaimSeatHold(81,"\"8\"",ApiClaims.ReleaseOnPrepDate,55);
			JsonNode body=Fake.Calls.Last().BodyJson!;
			Assert.AreEqual("PrepDate",(string)body["On"]!);
			Assert.IsNull(body["SeatProcNum"],"The preparation date takes no seat procedure.");
			Assert.IsNull(body["ProcNums"],"Every procedure of the hold.");
		}

		[TestMethod]
		public void WaitClaimSeatHold_WithTheETag_NoBody() {
			Fake.AnswerJson("waitClaimSeatHold",new Claim { ClaimNum=81 },"\"9\"");
			ApiResponse<Claim> apiResponse=ApiClaims.WaitClaimSeatHold(81,"\"7\"");
			Assert.AreEqual("\"9\"",apiResponse.ETag);
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("/claims/81/WaitForSeat",call.Path);
			Assert.AreEqual("\"7\"",call.IfMatch);
			Assert.AreEqual("",call.Body);
		}

		[TestMethod]
		public void SaveClaim_AnswersTheSavesETag_ForTheSeatCallAfterIt() {
			//section 9: the window saves first (the stored status kept), then calls with the ETag that save answered
			B.Claim claim=new B.Claim { ClaimNum=81,PatNum=12,ClaimStatus="U",ClaimType="P",DateService=new DateTime(2026,12,1),PlanNum=5,InsSubNum=6,
				ProvTreat=3,ProvBill=3,ClaimIdentifier="12/81",OrigRefNum="" };
			_dictClaimsDb[81]=claim.Copy();
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"5\"");
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 },"\"6\"");
			Fake.AnswerJson("waitClaimSeatHold",new Claim { ClaimNum=81 },"\"7\"");
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out string errorText,out string eTagSaved));
			Assert.AreEqual("",errorText);
			Assert.AreEqual("\"6\"",eTagSaved);
			B.SeatHoldCallResult seatHoldCallResult=B.ClaimsSeatDate.KeepWaiting(81,eTagSaved);
			Assert.IsTrue(seatHoldCallResult.IsDone);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			CollectionAssert.AreEqual(new[] { "getClaim","saveClaimEdit","waitClaimSeatHold" },listCalls.Select(x => x.OperationId).ToList());
			Assert.AreEqual("\"5\"",listCalls[1].IfMatch);
			Assert.AreEqual("\"6\"",listCalls[2].IfMatch,"The call carries the save's ETag, not a read after it.");
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out _),"The overload without the ETag stays.");
		}

		[TestMethod]
		public void CallFromList_ReadsTheETagThenCalls() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"11\"");
			Fake.AnswerJson("releaseClaimSeatHold",new ClaimSeatHoldReleaseResult());
			Assert.IsTrue(B.ClaimsSeatDate.CallFromList(81,ApiClaims.ReleaseOnPrepDate).IsDone);
			Assert.AreEqual("\"11\"",Fake.Calls.Single(x => x.OperationId=="releaseClaimSeatHold").IfMatch);
			Fake.AnswerJson("waitClaimSeatHold",new Claim { ClaimNum=81 });
			Assert.IsTrue(B.ClaimsSeatDate.CallFromList(81,null).IsDone,"null: Keep Waiting.");
			Assert.AreEqual("waitClaimSeatHold",Fake.Calls.Last().OperationId);
		}

		[TestMethod]
		public void Refusals_InTheApisWords_412AsEveryClaimsWrite() {
			Fake.AnswerProblem("waitClaimSeatHold",409,ApiClaims.CodeClaimNotHeld,"This claim no longer waits for its seat.",detail:"");
			B.SeatHoldCallResult seatHoldCallResult=B.ClaimsSeatDate.KeepWaiting(81,"\"7\"");
			Assert.IsFalse(seatHoldCallResult.IsDone);
			StringAssert.StartsWith(seatHoldCallResult.ErrorText,"This claim no longer waits for its seat.");
			Fake.Answer("releaseClaimSeatHold",x => FakeClaimsApi.Problem(412,"precondition_failed","Changed.",null));
			seatHoldCallResult=B.ClaimsSeatDate.Release(81,"\"7\"",ApiClaims.ReleaseOnSeat,55);
			Assert.AreEqual(ApiPreconditionFailedException.GetUserMessage("claim"),seatHoldCallResult.ErrorText);
			Assert.AreEqual("This claim was changed on another computer. Close it and open it again to see the change.",seatHoldCallResult.ErrorText);
		}

		[TestMethod]
		public void ClaimSeatHeld_TheClaimsByName_TheNumbersAfter() {
			//section 5: sendClaims, resendClaim, markClaimsPrinted and markClaimSent refuse a waiting claim, naming it
			Fake.Answer("waitClaimSeatHold",x => new FakeAnswer { Status=409,ContentType="application/problem+json",
				Body=System.Text.Json.JsonSerializer.Serialize(new Problem { Type="https://api.example.com/problems/claim_seat_held",Status=409,
					Code=ApiClaims.CodeClaimSeatHeld,Title="claim 81 waits for its seat.",Detail="",Instance="req-409",
					References=new List<ProblemReferencesItem> { new ProblemReferencesItem { Kind="Claim",Num=81,Text="claim 81",
						Name="the claim of Sampleton, Alex, 12/1/2026" } } },ApiJson.Options) });
			ApiException? apiException=null;
			try {
				ApiClaims.WaitClaimSeatHold(81,"\"7\"");
			}
			catch(ApiException ex) {
				apiException=ex;
			}
			Assert.IsNotNull(apiException);
			Assert.AreEqual(ApiClaims.CodeClaimSeatHeld,apiException.Code);
			string text=B.ClaimsSeatDate.GetRefusalText(apiException,x => {
				Assert.Fail("A claim the API named is not read.");
				return B.RecordNameBook.Empty;
			});
			StringAssert.Contains(text,"Sampleton, Alex");
			StringAssert.Contains(text,"81");
		}
		#endregion The calls

		#region The status lock
		[TestMethod]
		public void StatusStored_TheApisRead_ElseTheWindows_AnUnknownLetterRefused() {
			Assert.AreEqual("H",B.ClaimsSeatDate.GetStatusStored("H","U"),"getClaim's status with the hold wins.");
			Assert.AreEqual("U",B.ClaimsSeatDate.GetStatusStored("","U"),"An answer without one: the window's read.");
			Assert.AreEqual("H",B.ClaimsSeatDate.GetStatusStored("X\r\n","H"),"Not one of the program's statuses: untrusted input, refused.");
			Assert.AreEqual("",B.ClaimsSeatDate.GetStatusStored(null,null));
			Assert.AreEqual("W",B.ClaimsSeatDate.GetStatusToSave("W",null),"Not waiting: the window's own status.");
			Assert.AreEqual("H",B.ClaimsSeatDate.GetStatusToSave("U","H"),"Waiting: the stored status, whatever the list shows.");
		}

		[TestMethod]
		public void ReadHold_TheClaimsStoredStatusWithTheHold() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=82,ClaimStatus="H",SeatHold=Hold() },"\"5\"");
			B.SeatHoldRead seatHoldRead=B.ClaimsSeatDate.ReadHold(82);
			Assert.AreEqual(5,seatHoldRead.Hold?.HoldNum);
			Assert.AreEqual("H",seatHoldRead.ClaimStatus);
		}

		[TestMethod]
		public void HeldSecondary_EachButtonSavesH_TheApiNeverRefusesTheSave() {
			//OpenPMS-Dental-API 909310e: a waiting claim keeps its stored status, H for a secondary behind the primary; any other is 409 claim_seat_held
			string claimStatusLocked=B.ClaimsSeatDate.GetStatusStored("H","H");
			Fake.AnswerSaveClaimEditWaiting(83,"H","\"6\"");
			Fake.AnswerJson("waitClaimSeatHold",new Claim { ClaimNum=83 },"\"7\"");
			Fake.AnswerJson("releaseClaimSeatHold",new ClaimSeatHoldReleaseResult { Claims=new List<Claim> { new Claim { ClaimNum=83 } } },"\"7\"");
			List<Func<string,B.SeatHoldCallResult>> listButtons=new List<Func<string,B.SeatHoldCallResult>> {
				eTag => B.ClaimsSeatDate.KeepWaiting(83,eTag),//Keep Waiting
				eTag => B.ClaimsSeatDate.Release(83,eTag,ApiClaims.ReleaseOnPrepDate),//Send on Prep Date
				eTag => B.ClaimsSeatDate.Release(83,eTag,ApiClaims.ReleaseOnSeat,55) };//Date on Seat...
			foreach(Func<string,B.SeatHoldCallResult> funcButton in listButtons) {
				//the list may show anything (an old lock's Unsent); the save sends the stored status, as UpdateClaim's Seat_KeepStoredStatus does
				B.Claim claim=new B.Claim { ClaimNum=83,PatNum=12,ClaimStatus="U",ClaimType="S",DateService=new DateTime(2026,12,1),PlanNum=7,InsSubNum=8,
					ProvTreat=3,ProvBill=3,ClaimIdentifier="12/83",OrigRefNum="" };
				claim.ClaimStatus=B.ClaimsSeatDate.GetStatusToSave(claim.ClaimStatus,claimStatusLocked);
				_dictClaimsDb[83]=claim.Copy();
				Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out string errorText,out string eTagSaved),errorText);
				Assert.AreEqual("\"6\"",eTagSaved);
				Assert.IsTrue(funcButton(eTagSaved).IsDone);
			}
			List<FakeClaimsApi.Call> listSaves=Fake.Calls.Where(x => x.OperationId=="saveClaimEdit").ToList();
			Assert.AreEqual(3,listSaves.Count);
			foreach(FakeClaimsApi.Call call in listSaves) {
				Assert.AreEqual("H",(string?)call.BodyJson!["Claim"]!["ClaimStatus"],"Each button saves the held secondary as H.");
			}
			Assert.AreEqual(2,Fake.Calls.Count(x => x.OperationId=="releaseClaimSeatHold"));
			Assert.AreEqual(1,Fake.Calls.Count(x => x.OperationId=="waitClaimSeatHold"));
		}

		[TestMethod]
		public void WaitingClaim_AnotherStatus_RefusedAsTheApiDoes_409ClaimSeatHeld() {
			//the fake refuses as the API does; the program never sends it (the test above), but a refusal is shown in the API's words.
			//The fake answers in the order set: the held secondary's save first, then the primary's.
			Fake.AnswerSaveClaimEditWaiting(83,"H","\"6\"");
			Fake.AnswerSaveClaimEditWaiting(84,"U","\"6\"");
			B.Claim claim=new B.Claim { ClaimNum=83,PatNum=12,ClaimStatus="U",ClaimType="S",DateService=new DateTime(2026,12,1),PlanNum=7,InsSubNum=8,
				ProvTreat=3,ProvBill=3,ClaimIdentifier="12/83",OrigRefNum="" };
			_dictClaimsDb[83]=claim.Copy();
			Assert.IsFalse(B.ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out string errorText,out string eTagSaved));
			Assert.AreEqual("",eTagSaved,"Nothing saved: no call after it.");
			StringAssert.Contains(errorText,"waits for its seat");
			B.Claim claimPrimary=claim.Copy();
			claimPrimary.ClaimNum=84;
			claimPrimary.ClaimType="P";
			claimPrimary.ClaimStatus=B.ClaimsSeatDate.GetStatusToSave("W",B.ClaimsSeatDate.GetStatusStored("U","U"));
			_dictClaimsDb[84]=claimPrimary.Copy();
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(claimPrimary,null,null,null,null,x => null,out errorText,out _),"The primary keeps U.");
		}
		#endregion The status lock

		#region New Claim
		[TestMethod]
		public void CreateClaims_TheHeldClaimsNamed_InTheAnswersOrder() {
			Fake.AnswerJson("createClaimsFromProcedures",new ClaimCreateResult { Claims=new List<Claim> { new Claim { ClaimNum=81 },new Claim { ClaimNum=82 } },
				SeatHeldClaimNums=new List<long> { 82,99 } });
			_dictClaimsDb[81]=new B.Claim { ClaimNum=81,ClaimStatus="W" };
			_dictClaimsDb[82]=new B.Claim { ClaimNum=82,ClaimStatus="U" };
			B.ClaimsRoutedCreate claimsRoutedCreate=B.ClaimsAreaRouted.CreateClaims(ApiClaims.MakeCreateRequest(12,new long[] { 31,41,42,43 },"P",0,0,null,
				ApiClaims.SourceAccount),x => null);
			CollectionAssert.AreEqual(new long[] { 81,82 },claimsRoutedCreate.ListClaims.Select(x => x.ClaimNum).ToList(),"Both, in the answer's order.");
			CollectionAssert.AreEqual(new long[] { 82 },claimsRoutedCreate.ListSeatHeldClaimNums,"Only a claim the answer made.");
		}

		[TestMethod]
		public void EditInTurn_EachOpened_CancelCancelsOneOnly_TheFirstSavedLeads() {
			List<B.Claim> listClaims=new List<B.Claim> { new B.Claim { ClaimNum=81 },new B.Claim { ClaimNum=82 },new B.Claim { ClaimNum=83 } };
			List<long> listOpened=new List<long>();
			B.Claim? claimLead=B.ClaimsSeatDate.EditInTurn(listClaims,x => { listOpened.Add(x.ClaimNum); return x.ClaimNum!=81; });
			CollectionAssert.AreEqual(new long[] { 81,82,83 },listOpened,"The next one still opens after a Cancel.");
			Assert.AreEqual(82,claimLead?.ClaimNum,"The first claim saved takes the unearned payment and leads Step Others.");
			Assert.IsNull(B.ClaimsSeatDate.EditInTurn(listClaims,x => false),"None saved: no Others call.");
			Assert.AreEqual(81,B.ClaimsSeatDate.EditInTurn(listClaims,x => true)?.ClaimNum);
		}
		#endregion New Claim

		#region The strip
		[TestMethod]
		public void Strip_Waiting_TwoLines_TheTeethAsTheGridShowsThem() {
			B.SeatHoldStrip seatHoldStrip=B.ClaimsSeatDate.GetStrip(Hold(),82,new List<long> { 41,42,43 },Bridge(),B.ToothNumberingNomenclature.Universal,
				x => "",Same);
			Assert.AreEqual(B.SeatHoldShown.Waiting,seatHoldStrip.Shown);
			Assert.AreEqual("Waiting for the seat: Bridges, N4118, N4119 on 4-6, prepared "+ShortDate(2026,12,1)+"; no seat booked.",seatHoldStrip.Line1);
			Assert.AreEqual("It is sent by itself once the seat code is completed.",seatHoldStrip.Line2);
			CollectionAssert.AreEqual(new[] { "N4118","N4119" },seatHoldStrip.ListSeatCodes);
			ClaimSeatHold claimSeatHold=Hold();
			claimSeatHold.SeatBooked=new ClaimSeatHoldSeatBooked { AptNum=9,AptDateTime=new DateTimeOffset(new DateTime(2026,12,22,10,0,0,DateTimeKind.Local)) };
			StringAssert.EndsWith(B.ClaimsSeatDate.GetStrip(claimSeatHold,82,null,Bridge(),B.ToothNumberingNomenclature.Universal,x => "",Same).Line1,
				"; seat booked "+ShortDate(2026,12,22)+".");
		}

		[TestMethod]
		public void Strip_AProcedureWithNoTooth_AllTeeth_TheCodesCapped() {
			ClaimSeatHold claimSeatHold=Hold();
			claimSeatHold.Group=null;
			claimSeatHold.SeatCodes=new List<string> { "N4118","N4119","N4120","N4121","N4122","N4123" };
			string line=B.ClaimsSeatDate.GetStrip(claimSeatHold,82,null,new List<B.Procedure> { Proc(new ProcInit { ProcNum=41,ToothNum="",ToothRange="" }) },
				B.ToothNumberingNomenclature.Universal,x => "",Same).Line1;
			StringAssert.StartsWith(line,"Waiting for the seat: N4118, N4119, N4120, N4121 and 2 more on all teeth, prepared ");
		}

		[TestMethod]
		public void Strip_NoneWithoutAHold_OrForAClaimNotHeld() {
			Assert.AreEqual(B.SeatHoldShown.None,B.ClaimsSeatDate.GetStrip(null,82,null,Bridge(),B.ToothNumberingNomenclature.Universal,x => "",Same).Shown);
			Assert.AreEqual(B.SeatHoldShown.None,B.ClaimsSeatDate.GetStrip(Hold(),81,new List<long> { 31 },Bridge(),B.ToothNumberingNomenclature.Universal,
				x => "",Same).Shown,"The other procedures' claim of the same answer shows no strip.");
		}

		[TestMethod]
		public void Strip_Released_OneLine_OnTheSeat_OrOnThePrepDateByTheUser() {
			ClaimSeatHold claimSeatHold=Hold(ApiClaims.SeatHoldReleased);
			claimSeatHold.Released=new List<ClaimSeatHoldReleasedItem> { new ClaimSeatHoldReleasedItem { On=ApiClaims.ReleaseOnSeat,ProcNums=new List<long> { 41,42,43 },
				SeatProcNum=55,SeatDate=new DateOnly(2026,12,22),ClaimNums=new List<long> { 82 },DateTimeReleased=DateTimeOffset.Now } };
			B.SeatHoldStrip seatHoldStrip=B.ClaimsSeatDate.GetStrip(claimSeatHold,82,null,Bridge(),B.ToothNumberingNomenclature.Universal,x => "",Same);
			Assert.AreEqual(B.SeatHoldShown.Released,seatHoldStrip.Shown);
			Assert.AreEqual("Dated on the seat "+ShortDate(2026,12,22)+" (prepared "+ShortDate(2026,12,1)+").",seatHoldStrip.Line1);
			Assert.AreEqual("",seatHoldStrip.Line2);
			claimSeatHold.Released[0].On=ApiClaims.ReleaseOnPrepDate;
			claimSeatHold.Released[0].SeatDate=null;
			claimSeatHold.Released[0].UserNum=4;
			Assert.AreEqual("Sent on the preparation date "+ShortDate(2026,12,1)+", released by Example User.",
				B.ClaimsSeatDate.GetStrip(claimSeatHold,82,null,Bridge(),B.ToothNumberingNomenclature.Universal,x => x==4 ? "Example User" : "",Same).Line1);
			claimSeatHold.Released[0].ClaimNums=new List<long> { 83 };
			Assert.AreEqual(B.SeatHoldShown.None,B.ClaimsSeatDate.GetStrip(claimSeatHold,82,null,Bridge(),B.ToothNumberingNomenclature.Universal,x => "",
				Same).Shown,"A release that does not name the claim.");
			claimSeatHold.Released[0].ClaimNums=new List<long> { 82 };
			claimSeatHold.Released[0].On=ApiClaims.ReleaseOnClaimGone;
			Assert.AreEqual(B.SeatHoldShown.None,B.ClaimsSeatDate.GetStrip(claimSeatHold,82,null,Bridge(),B.ToothNumberingNomenclature.Universal,x => "",
				Same).Shown);
		}

		[TestMethod]
		public void DateOnSeat_TheCompletedSeatProcedures_NewestFirst_OrWhyNone() {
			Dictionary<long,string> dictCodes=new Dictionary<long,string> { [1]="N4118",[2]="N4106",[3]="n4119" };
			List<B.Procedure> listProcedures=new List<B.Procedure> {
				Proc(new ProcInit { ProcNum=55,CodeNum=1,ProcStatus=B.ProcStat.C,ProcDate=new DateTime(2026,12,10),ToothNum="4",ToothRange="",ProvNum=3 }),
				Proc(new ProcInit { ProcNum=56,CodeNum=3,ProcStatus=B.ProcStat.C,ProcDate=new DateTime(2026,12,22),ToothNum="",ToothRange="4,5,6",ProvNum=3 }),
				Proc(new ProcInit { ProcNum=57,CodeNum=1,ProcStatus=B.ProcStat.TP,ProcDate=new DateTime(2026,12,23),ToothNum="4",ToothRange="",ProvNum=3 }),
				Proc(new ProcInit { ProcNum=58,CodeNum=2,ProcStatus=B.ProcStat.C,ProcDate=new DateTime(2026,12,23),ToothNum="4",ToothRange="",ProvNum=3 }) };
			List<B.SeatProcedureRow> listRows=B.ClaimsSeatDate.GetSeatProcedures(listProcedures,new[] { "N4118","N4119" },x => dictCodes[x],x => "DOC1",
				B.ToothNumberingNomenclature.Universal,Same);
			CollectionAssert.AreEqual(new long[] { 56,55 },listRows.Select(x => x.ProcNum).ToList(),"Completed, with a seat code, newest first.");
			Assert.AreEqual("4-6",listRows[0].Teeth);
			Assert.AreEqual("DOC1",listRows[0].Provider);
			Assert.AreEqual("No seat procedure of N4118, N4119 is completed for this patient. Complete the seat code in the Chart first.",
				B.ClaimsSeatDate.GetNoSeatProcedureText(new[] { "N4118","N4119" },Same));
		}
		#endregion The strip

		#region Claims to Send
		[TestMethod]
		public void WaitingForSeat_Rows_NameWhatSeatDaysAlert() {
			ClaimSeatHold claimSeatHoldBooked=Hold();
			claimSeatHoldBooked.HoldNum=6;
			claimSeatHoldBooked.WaitFrom=new DateOnly(2026,12,15);
			claimSeatHoldBooked.SeatBooked=new ClaimSeatHoldSeatBooked { AptNum=9,AptDateTime=new DateTimeOffset(new DateTime(2026,12,22,10,0,0,DateTimeKind.Local)) };
			List<ClaimSeatHoldListItem> listItems=new List<ClaimSeatHoldListItem> {
				new ClaimSeatHoldListItem { ClaimNum=82,PatNum=12,Hold=Hold(),Alert=ApiClaims.SeatAlertNotBooked },
				new ClaimSeatHoldListItem { ClaimNum=84,PatNum=13,Hold=claimSeatHoldBooked },
				new ClaimSeatHoldListItem { ClaimNum=85,PatNum=14,Hold=Hold(ApiClaims.SeatHoldReleased) } };
			List<long> listPatNumsRead=new List<long>();
			List<B.SeatHoldRow> listRows=B.ClaimsSeatDate.GetRows(listItems,x => { listPatNumsRead.AddRange(x);
					return new Dictionary<long,string> { [12]="Sampleton, Alex",[13]="Example, Jordan" }; },
				x => Bridge(),new DateTime(2026,12,20),B.ToothNumberingNomenclature.Universal,Same);
			Assert.AreEqual(2,listRows.Count,"Only the holds waiting.");
			CollectionAssert.AreEquivalent(new long[] { 12,13 },listPatNumsRead);
			Assert.AreEqual("Sampleton, Alex",listRows[0].PatientName);
			Assert.AreEqual(new DateTime(2026,12,1),listRows[0].DatePrepared);
			Assert.AreEqual("Bridges, 4-6",listRows[0].What);
			Assert.AreEqual("not booked",listRows[0].SeatBooked);
			Assert.AreEqual(19,listRows[0].DaysWaiting,"From the preparation when it was never kept waiting.");
			Assert.AreEqual("No seat booked",listRows[0].Alert);
			Assert.AreEqual(ShortDate(2026,12,22),listRows[1].SeatBooked);
			Assert.AreEqual(5,listRows[1].DaysWaiting,"Today minus WaitFrom.");
			Assert.AreEqual("",listRows[1].Alert);
			Assert.AreEqual("Seat appointment missed",B.ClaimsSeatDate.GetAlertTitle(ApiClaims.SeatAlertSeatMissed,Same));
		}

		[TestMethod]
		public void WaitingForSeat_PatientFromTheReferences_NamedWithheldOrMissing() {
			//OpenPMS-Dental-API 909310e: each item names its patient and claim in References; the practice database only for an older API's items
			static ApiRecordReference Patient(long patNum,string? name,bool? withheld=null) {
				return new ApiRecordReference { Kind="Patient",Num=patNum,Text="patient "+patNum,Name=name,Withheld=withheld };
			}
			List<ClaimSeatHoldListItem> listItems=new List<ClaimSeatHoldListItem> {
				new ClaimSeatHoldListItem { ClaimNum=1082,PatNum=2041,Hold=Hold(),References=new List<ApiRecordReference> { Patient(2041,"Sampleton, 'Al' Alex J"),
					new ApiRecordReference { Kind="Claim",Num=1082,Text="claim 1082",Name="the claim of Sampleton, Alex, 12/1/2026" } } },
				new ClaimSeatHoldListItem { ClaimNum=1084,PatNum=2042,Hold=Hold(),References=new List<ApiRecordReference> { Patient(2042,"Never, Shown",true) } },
				new ClaimSeatHoldListItem { ClaimNum=1086,PatNum=2043,Hold=Hold() },
				new ClaimSeatHoldListItem { ClaimNum=1088,PatNum=2044,Hold=Hold(),References=new List<ApiRecordReference> { Patient(2044,null) } },
				new ClaimSeatHoldListItem { ClaimNum=1090,PatNum=2045,Hold=Hold(),References=new List<ApiRecordReference> { Patient(2045,"Example,\r\nBroken") } } };
			List<long> listPatNumsRead=new List<long>();
			List<B.SeatHoldRow> listRows=B.ClaimsSeatDate.GetRows(listItems,x => {
					listPatNumsRead.AddRange(x);
					return x.ToDictionary(y => y,y => "Program, Name "+y);
				},x => Bridge(),new DateTime(2026,12,20),B.ToothNumberingNomenclature.Universal,Same);
			Assert.AreEqual("Sampleton, 'Al' Alex J",listRows[0].PatientName,"The API's name, as it gives it.");
			Assert.AreEqual("the patient",listRows[1].PatientName,"Withheld: the record by its kind alone, as a withheld reference elsewhere.");
			Assert.AreEqual("Program, Name 2043",listRows[2].PatientName,"No References (an older API): the program's name.");
			Assert.AreEqual("Program, Name 2044",listRows[3].PatientName,"Neither named nor withheld: the program names it.");
			Assert.AreEqual("Program, Name 2045",listRows[4].PatientName,"A name with a line break is refused whole.");
			CollectionAssert.AreEquivalent(new long[] { 2043,2044,2045 },listPatNumsRead,"The named and the withheld patients are not read.");
			Assert.IsNull(B.ClaimsSeatDate.GetPatientNameFromApi(listItems[2]));
		}

		[TestMethod]
		public void WaitingForSeat_IsTheFourthView() {
			Assert.AreEqual(3,(int)B.Eclaims.ClaimsToSendView.WaitingForSeat,"In the order of the Show box.");
		}
		#endregion Claims to Send
	}
}

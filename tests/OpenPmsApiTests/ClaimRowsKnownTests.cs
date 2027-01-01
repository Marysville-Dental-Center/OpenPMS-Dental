// Edit Claim's save and the rows of the claim (ClaimRowsKnown; docs/specs/claims-move-program.md, "The claim changed meanwhile"): a payment that arrived while the window was open, its own or somebody else's, is
// not written over by the rows as the window read them, and what the window wrote itself is not taken for somebody else's. On the fake API; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimRowsKnownTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		///<summary>As the server has them: a claim of two procedures, the first paid.</summary>
		private readonly List<B.ClaimProc> _listStored=new List<B.ClaimProc>();
		private int _second;
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			B.ClaimsAreaRouted.FuncReadClaimOverride=x => new B.Claim { ClaimNum=x };
			B.ClaimsEditRouted.FuncReadClaimProcsOverride=x => ReadStored();
			Store(701,B.ClaimProcStatus.Received,300);
			Store(702,B.ClaimProcStatus.NotReceived,0);
			Fake.Answer("getClaim",call => FakeClaimsApi.Json(200,new Claim { ClaimNum=81 },"\"5\""));
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 },"\"6\"");
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsEditRouted.FuncReadClaimProcsOverride=null;
			B.ClaimsAreaRouted.FuncReadClaimOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private List<B.ClaimProc> ReadStored() {
			return _listStored.Select(x => x.Copy()).ToList();
		}

		private void Store(long claimProcNum,B.ClaimProcStatus claimProcStatus,double insPayAmt) {
			_listStored.RemoveAll(x => x.ClaimProcNum==claimProcNum);
			_listStored.Add(new B.ClaimProc { ClaimProcNum=claimProcNum,ClaimNum=81,ProcNum=claimProcNum-200,Status=claimProcStatus,InsPayAmt=insPayAmt,
				SecDateTEdit=new DateTime(2026,12,16,9,30,0).AddSeconds(++_second) });
		}

		private bool Save(B.ClaimRowsKnown claimRowsKnown,List<B.ClaimProc>? listClaimProcs,out string errorText) {
			B.Claim claim=new B.Claim { ClaimNum=81 };
			return B.ClaimsEditRouted.SaveClaim(claim,null,null,listClaimProcs,null,x => null,out errorText,out _,claimSeen:new B.ClaimSeen(claim),claimRowsKnown:claimRowsKnown);
		}

		private int CountSaves() {
			return Fake.Calls.Count(x => x.OperationId=="saveClaimEdit");
		}

		///<summary>The crown was paid 500.00 while the window showed it as waiting, and Mark All Received wrote it back to 0.00: the save goes with the claim's newest version, which says nothing of the rows.</summary>
		[TestMethod]
		public void APaymentArrivedMeanwhile_MarkAllReceived_WritesNothing_UntilItWasRead() {
			B.ClaimRowsKnown claimRowsKnown=new B.ClaimRowsKnown();
			List<B.ClaimProc> listShown=ReadStored();
			claimRowsKnown.Read(listShown);
			Store(702,B.ClaimProcStatus.Received,500);
			B.ClaimProc claimProcMarked=listShown.Single(x => x.ClaimProcNum==702);
			claimProcMarked.Status=B.ClaimProcStatus.Received;
			for(int i=0;i<2;i++) {//also when it is pressed again
				Assert.IsFalse(Save(claimRowsKnown,new List<B.ClaimProc> { claimProcMarked },out string errorText));
				Assert.IsTrue(claimRowsKnown.IsSaveRefused);
				StringAssert.StartsWith(errorText,"This claim was changed after this window read it, for example by a payment that arrived, so nothing was saved.");
				StringAssert.Contains(errorText,"what you typed is still there");
			}
			Assert.AreEqual(0,CountSaves());
			claimRowsKnown.Read(ReadStored());
			Assert.IsTrue(Save(claimRowsKnown,null,out string errorTextAfter),errorTextAfter);
			Assert.IsFalse(claimRowsKnown.IsSaveRefused);
			Assert.AreEqual(1,CountSaves());
		}

		[TestMethod]
		[DataRow("A new row, as a payment by total")]
		[DataRow("A row is gone")]
		[DataRow("A row is another")]
		[DataRow("Nothing")]
		public void WhateverChangedInTheRows_IsSeen(string what) {
			B.ClaimRowsKnown claimRowsKnown=new B.ClaimRowsKnown();
			claimRowsKnown.Read(ReadStored());
			switch(what) {
				case "A new row, as a payment by total":
					Store(703,B.ClaimProcStatus.Received,80);
					break;
				case "A row is gone":
					_listStored.RemoveAt(0);
					break;
				case "A row is another":
					Store(701,B.ClaimProcStatus.Received,310);
					break;
			}
			Assert.AreEqual(what=="Nothing",Save(claimRowsKnown,null,out _));
			Assert.AreEqual(what=="Nothing" ? 1 : 0,CountSaves());
		}

		///<summary>Changed between the program's look and the save: the API refuses it, by the claim's version or by a row's time, and staff read the same.</summary>
		[TestMethod]
		[DataRow(412,"precondition_failed")]
		[DataRow(409,"row_changed")]
		public void TheApiRefusesIt_IsSaidTheSame_AndIsNotRepeated(int status,string code) {
			Fake.AnswerProblem("saveClaimEdit",status,code,"Changed");
			Fake.AnswerProblem("saveClaimEdit",status,code,"Changed");
			B.ClaimRowsKnown claimRowsKnown=new B.ClaimRowsKnown();
			claimRowsKnown.Read(ReadStored());
			Assert.IsTrue(Save(claimRowsKnown,null,out _),"The stand-in answers in turn: the first of the setup.");
			Assert.IsFalse(Save(claimRowsKnown,ReadStored(),out string errorText));
			Assert.IsTrue(claimRowsKnown.IsSaveRefused);
			StringAssert.Contains(errorText,"so nothing was saved.");
			Assert.AreEqual(2,CountSaves());
		}

		///<summary>Each row goes with the time that the window read, so that the API finds a change between the program's look and the save.</summary>
		[TestMethod]
		public void TheRowsGoWithTheTimesThatTheWindowRead() {
			B.ClaimRowsKnown claimRowsKnown=new B.ClaimRowsKnown();
			claimRowsKnown.Read(ReadStored());
			Assert.IsTrue(Save(claimRowsKnown,ReadStored(),out string errorText),errorText);
			foreach(B.ClaimProc claimProc in _listStored) {
				string time=(string)Fake.Calls.Last(x => x.OperationId=="saveClaimEdit").BodyJson!["ClaimProcs"]!.AsArray().Single(x => ((long)x!["ClaimProcNum"]!)==claimProc.ClaimProcNum)!["SecDateTEdit"]!;
				Assert.AreEqual(claimProc.SecDateTEdit,PracticeClock.FromApi(DateTimeOffset.Parse(time,System.Globalization.CultureInfo.InvariantCulture)));
			}
		}

		///<summary>The window's own payment, split or save makes, changes and removes rows: its next save goes. What somebody else had changed before it is still unknown.</summary>
		[TestMethod]
		public void TheWindowsOwnWrites_AreKnown_AndNobodyElses() {
			B.ClaimRowsKnown claimRowsKnown=new B.ClaimRowsKnown();
			List<B.ClaimProc> listShown=ReadStored();
			claimRowsKnown.Read(listShown);
			bool Write(Action action,bool isDone=true) => B.ClaimProcsSeen.OwnWrite(listShown,ReadStored,() => {
				action();
				return isDone;
			},claimRowsKnown:claimRowsKnown);
			Assert.IsTrue(Write(() => {
				Store(702,B.ClaimProcStatus.Received,500);
				Store(703,B.ClaimProcStatus.Received,20);
				_listStored.RemoveAll(x => x.ClaimProcNum==701);
			}));
			Assert.IsFalse(claimRowsKnown.IsChanged(ReadStored()),"The window's own.");
			Assert.IsTrue(Save(claimRowsKnown,null,out string errorText),errorText);
			//A payment without an answer may be there, and nobody knows whose it is.
			Assert.IsFalse(Write(() => Store(702,B.ClaimProcStatus.Received,510),isDone:false));
			Assert.IsTrue(claimRowsKnown.IsChanged(ReadStored()));
			claimRowsKnown.Read(ReadStored());
			//Somebody else changed one row, and then the window wrote another.
			Store(703,B.ClaimProcStatus.Received,25);
			Assert.IsTrue(Write(() => Store(702,B.ClaimProcStatus.Received,520)));
			Assert.IsTrue(claimRowsKnown.IsChanged(ReadStored()));
			Assert.IsFalse(Save(claimRowsKnown,null,out _));
			//Somebody else changed the row that the window then wrote too.
			claimRowsKnown.Read(ReadStored());
			Store(702,B.ClaimProcStatus.Received,530);
			Assert.IsTrue(Write(() => Store(702,B.ClaimProcStatus.Received,540)));
			Assert.IsTrue(claimRowsKnown.IsChanged(ReadStored()));
		}

		///<summary>Which changes of the claim stop which payment.</summary>
		[TestMethod]
		[DataRow("By Procedure, another row changed","ByProcedure",false)]
		[DataRow("By Procedure, its row was paid","ByProcedure",true)]
		[DataRow("Supplemental, another row changed","Supplemental",true)]
		[DataRow("By Total, another row changed","ByTotal",true)]
		[DataRow("Pay in Place, a new payment beside a row that waits","InPlace",false)]
		[DataRow("Pay in Place, a new payment beside a correction","InPlace",true)]
		public void OnlyWhatThePaymentCanMeet_StopsIt(string what,string mode,bool isStopped) {
			B.ClaimRowsKnown claimRowsKnown=new B.ClaimRowsKnown();
			claimRowsKnown.Read(ReadStored());
			ClaimPaymentEntry claimPaymentEntry=new ClaimPaymentEntry { Mode=mode,Procedures=new List<ClaimPaymentEntryProceduresItem> {
				new ClaimPaymentEntryProceduresItem { ClaimProcNum=mode=="ByTotal" ? 0 : what.EndsWith("correction",StringComparison.Ordinal) ? 701 : 702,InsPayAmt=80 } } };
			B.ClaimsPaymentRouted.CheckRows(claimPaymentEntry,claimRowsKnown,ReadStored());
			if(what.Contains("its row was paid",StringComparison.Ordinal)) {
				Store(702,B.ClaimProcStatus.Received,500);
			}
			else if(mode=="InPlace") {
				Store(703,B.ClaimProcStatus.Supplemental,50);
			}
			else {
				Store(701,B.ClaimProcStatus.Received,310);
			}
			void Check() => B.ClaimsPaymentRouted.CheckRows(claimPaymentEntry,claimRowsKnown,ReadStored());
			if(isStopped) {
				Assert.ThrowsExactly<ApiPreconditionFailedException>(Check);
				claimRowsKnown.Read(ReadStored());
			}
			Check();
		}

		///<summary>By Total split over the procedures writes theirs: Yes to "another payment" would only be refused.</summary>
		[TestMethod]
		public void OnlyANewRow_CanBeAnotherPayment() {
			Assert.IsTrue(B.ClaimsPaymentRouted.IsNewPayment(new ClaimPaymentEntry { Mode="ByTotal",Procedures=new List<ClaimPaymentEntryProceduresItem> { new ClaimPaymentEntryProceduresItem { NewRow="Total" } } }));
			Assert.IsFalse(B.ClaimsPaymentRouted.IsNewPayment(new ClaimPaymentEntry { Mode="ByTotal",Procedures=new List<ClaimPaymentEntryProceduresItem> { new ClaimPaymentEntryProceduresItem { ClaimProcNum=702 } } }));
			Assert.IsFalse(B.ClaimsPaymentRouted.IsNewPayment(B.ClaimsPaymentRouted.MakeByTotalWithoutTotalRow()));
		}

		///<summary>The claim's clinic went into its rows with a save, and the window stayed open: it had their new times with the old clinic, so that Edit Claim Procedure, opened from it, wrote the old one back.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void AfterTheWindowsOwnSave_TheRowsHaveTheValuesOfTheirNewTimes(bool isReadLater) {
			B.ClaimRowsKnown claimRowsKnown=new B.ClaimRowsKnown();
			List<B.ClaimProc> listShown=ReadStored();
			claimRowsKnown.Read(listShown);
			B.ClaimProc claimProcShown=listShown.Single(x => x.ClaimProcNum==702);
			claimProcShown.DoDelete=true;
			Action? actionLater=null;
			void Write(bool isDone) => B.ClaimProcsSeen.OwnWrite(listShown,ReadStored,() => {
				Store(702,B.ClaimProcStatus.NotReceived,0);
				_listStored.Single(x => x.ClaimProcNum==702).ClinicNum=5;
				return isDone;
			},() => isReadLater,x => actionLater=x,claimRowsKnown);
			Write(isDone:true);
			if(isReadLater) {
				Assert.AreEqual(0L,claimProcShown.ClinicNum);
				actionLater!();
			}
			B.ClaimProc claimProcStored=_listStored.Single(x => x.ClaimProcNum==702);
			Assert.AreEqual(claimProcStored.SecDateTEdit,claimProcShown.SecDateTEdit);
			Assert.AreEqual(5L,claimProcShown.ClinicNum);
			Assert.IsTrue(claimProcShown.DoDelete,"Only the program's.");
			Assert.IsTrue(claimRowsKnown.IsShownOlder,"The window draws them again.");
			//Refused, or without an answer: nobody knows whose change it was, so it is not taken over.
			claimProcShown.ClinicNum=2;
			Write(isDone:false);
			Assert.AreEqual(2L,claimProcShown.ClinicNum);
			Assert.AreEqual(DateTime.MinValue,claimProcShown.SecDateTEdit);
		}

		///<summary>Edit Claim's Delete saves first and asks then: what is changed while its questions stand was deleted without a word, for example a claim that was sent meanwhile.</summary>
		[TestMethod]
		[DataRow("Nothing","")]
		[DataRow("Sent","Claim Status")]
		[DataRow("The note","Claim Note")]
		[DataRow("A break in the note","")]
		[DataRow("A row","its procedures and payments")]
		[DataRow("Gone","")]
		public void DeletingAClaim_ChangedWhileTheQuestionStood_IsRefused(string what,string textExpected) {
			B.Claim claim=new B.Claim { ClaimNum=81,ClaimStatus="W",ClaimNote="Synthetic\r\nnote" };
			B.ClaimSeen claimSeen=new B.ClaimSeen(claim);
			B.ClaimRowsKnown claimRowsKnown=new B.ClaimRowsKnown();
			claimRowsKnown.Read(ReadStored());
			B.Claim? claimNow=claim.Copy();
			switch(what) {
				case "Sent":
					claimNow.ClaimStatus="S";
					break;
				case "The note":
					claimNow.ClaimNote="Synthetic other note";
					break;
				case "A break in the note":
					claimNow.ClaimNote="Synthetic\nnote ";
					break;
				case "A row":
					Store(702,B.ClaimProcStatus.Received,0);
					break;
				case "Gone":
					claimNow=null;
					break;
			}
			bool isToDelete=B.ClaimsLeftoversRouted.CheckBeforeDelete(81,claimSeen,claimRowsKnown,() => claimNow,ReadStored,out string eTag,out string errorText);
			Assert.AreEqual(textExpected=="",isToDelete,errorText);
			if(textExpected!="") {
				StringAssert.StartsWith(errorText,"This claim was changed meanwhile");
				StringAssert.Contains(errorText,textExpected);
				return;
			}
			Fake.Answer("deleteClaimWithProcedures",call => new FakeAnswer { Status=204,Body="" });
			Assert.IsTrue(B.ClaimsLeftoversRouted.DeleteClaim(81,out errorText,eTagRead:eTag),errorText);
			Assert.AreEqual("\"5\"",Fake.Calls.Last().IfMatch);
			Assert.AreEqual(1,Fake.Calls.Count(x => x.OperationId=="getClaim"),"The version that was compared, and no other.");
		}

		///<summary>Delete's own save keeps a status that somebody else gave the claim meanwhile, and says nothing: such a claim is not deleted as if it had been seen. One that the window gave it itself is known.</summary>
		[TestMethod]
		public void AStatusThatTheWindowNeverShowed_IsNotKnown_ItsOwnIs() {
			B.Claim claim=new B.Claim { ClaimNum=81,ClaimStatus="W" };
			B.ClaimSeen claimSeen=new B.ClaimSeen(claim);
			B.Claim claimNow=claim.Copy();
			Assert.IsTrue(claimSeen.IsStatusKnown(claimNow));
			claimNow.ClaimStatus="S";
			B.Claim claimShown=claim.Copy();
			Assert.AreEqual(0,claimSeen.Merge(claim,claimNow).Count);
			claimSeen.Saved(claimShown,claim);
			Assert.AreEqual("S",claim.ClaimStatus);
			Assert.IsFalse(claimSeen.IsStatusKnown(claimNow));
			claim.ClaimStatus="H";
			claimSeen.Saved(claim,claim);
			Assert.IsTrue(claimSeen.IsStatusKnown(claim));
		}

		///<summary>A window that closes with its save reads the rows only when it stays open after all.</summary>
		[TestMethod]
		public void ASaveThatClosesTheWindow_StaysOpen_TheRowsAreKnown() {
			B.ClaimRowsKnown claimRowsKnown=new B.ClaimRowsKnown();
			List<B.ClaimProc> listShown=ReadStored();
			claimRowsKnown.Read(listShown);
			Action? actionLater=null;
			Assert.IsTrue(B.ClaimProcsSeen.OwnWrite(listShown,ReadStored,() => {
				Store(702,B.ClaimProcStatus.Received,0);
				return true;
			},() => true,x => actionLater=x,claimRowsKnown));
			actionLater!();
			Assert.IsFalse(claimRowsKnown.IsChanged(ReadStored()));
		}

		///<summary>The question after By Procedure marks each row at once: one that is received by then keeps its payment.</summary>
		[TestMethod]
		public void MarkAllReceivedAtOnce_LeavesARowThatIsNotWaiting() {
			Fake.Answer("getClaimProc",call => FakeClaimsApi.Json(200,new ClaimProc { ClaimProcNum=702,Status="Received",InsPayAmt=500 },"\"8\""));
			Fake.Answer("getClaimProc",call => FakeClaimsApi.Json(200,new ClaimProc { ClaimProcNum=702,Status="NotReceived" },"\"8\""));
			Fake.AnswerJson("updateClaimProc",new ClaimProc { ClaimProcNum=702 });
			ClaimProcUpdate claimProcUpdate=new ClaimProcUpdate { Status="Received" };
			Assert.IsTrue(B.ClaimsEditRouted.UpdateClaimProcFields(702,claimProcUpdate,ApiClaims.ContextMarkAllReceived,out string errorText),errorText);
			Assert.AreEqual(0,Fake.Calls.Count(x => x.OperationId=="updateClaimProc"));
			Assert.IsTrue(B.ClaimsEditRouted.UpdateClaimProcFields(702,claimProcUpdate,ApiClaims.ContextMarkAllReceived,out errorText),errorText);
			Assert.AreEqual(1,Fake.Calls.Count(x => x.OperationId=="updateClaimProc"));
		}
	}
}

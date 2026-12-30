// READS-RD6 (docs/specs/api-reads.md, sections 1.1, 4 and 15; docs/port-notes/READS-RD6.md, part 1): the open Account against the stand-in, with the program's own transport, saves and freshness: what each
// thing that staff do costs in calls, and how the older entries of a long account come. Without a window and without a database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountArea;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AccountModuleScreenTests {
		private AccountRig _rig=null!;

		[TestInitialize]
		public void TestInitialize() {
			_rig=new AccountRig();
		}

		[TestCleanup]
		public void TestCleanup() {
			_rig.Dispose();
		}

		private void AssertAsked(params string[] arrayAsked) {
			CollectionAssert.AreEqual(arrayAsked,_rig.GetAsked(),string.Join(" | ",_rig.GetAsked()));
		}

		private void AssertCharges(params string[] arrayCharges) {
			CollectionAssert.AreEqual(arrayCharges,_rig.GetCharges(),string.Join(" | ",_rig.GetCharges()));
		}

		#region Patients
		[TestMethod]
		public void APatient_IsOneCall_AndTheSameAgain_None() {
			_rig.Practice.Add(5,10,20);
			_rig.Practice.Add(6,30);
			_rig.Screen.Ask(new AccountModuleQuestion(5));
			Assert.AreEqual(ScreenLoadState.Loading,_rig.Screen.State);
			Assert.IsNull(_rig.Screen.Shown);
			_rig.Settle();
			CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading,ScreenLoadState.Shown },_rig.ListStates,_rig.ExceptionFailed?.ToString()??"");
			AssertAsked("5");//by a person: an opening of the record
			Assert.AreEqual(1,_rig.ListDrawn.Count);
			Assert.AreEqual(0,_rig.ListOlder.Count);
			AssertCharges("10","20");
			_rig.Forget();
			_rig.Screen.Ask(new AccountModuleQuestion(5));
			_rig.Settle();
			AssertAsked();
			//Refresh asks once more for what is open already
			_rig.Screen.Ask(new AccountModuleQuestion(5),isAnew:true);
			Assert.AreEqual(ScreenLoadState.Shown,_rig.Screen.State,"What is shown stays meanwhile.");
			_rig.Settle();
			_rig.Screen.Ask(new AccountModuleQuestion(6));
			_rig.Settle();
			_rig.Screen.Ask(new AccountModuleQuestion(5));
			_rig.Settle();
			AssertAsked("5 reread","6","5");
		}

		///<summary>The budget: a save made in the Account is one call, and the account is right after it.</summary>
		[TestMethod]
		public void ASave_BringsTheAccount() {
			_rig.Practice.Add(5,10);
			_rig.Open(5);
			_rig.Kit.Api.Serve(ApiOperations.IssueNextPayPlanCharge,_ => {
				_rig.Practice.Add(5,7);
				_rig.Practice.Change();
				return new JsonObject();
			},_ => null!);//its version is in no document of the stand-in
			int countAtFollower=0;
			using(ApiSaveScope.For(_rig.Screen.Saved)) {
				AppointmentCalls.Send<JsonObject>(new ApiCall(ApiOperations.IssueNextPayPlanCharge) { PathValues=new Dictionary<string,long> { ["PayPlanNum"]=3 },IfMatch="\"1\"",Body=new JsonObject() });
			}
			_rig.Screen.WhenAllHere(() => countAtFollower=_rig.GetCharges().Length);//the handler's next line, before its thread can draw
			Assert.AreEqual(0,_rig.ListDrawn.Count,"Drawn by the window's own thread only.");
			_rig.Settle();
			Assert.AreEqual(1,_rig.Kit.Server.GetRequests().Count,"The save alone.");
			AssertCharges("10","7");
			Assert.AreEqual(2,countAtFollower);
		}
		#endregion Patients

		#region A long account
		[TestMethod]
		public void OlderEntries_ComeByThemselves_AfterTheNewestAreDrawn() {
			_rig.Practice.CountInPage=2;
			_rig.Practice.Add(5,1,2,3,4,5);
			List<string> listDone=new List<string>();
			_rig.Screen.Ask(new AccountModuleQuestion(5));
			_rig.Screen.WhenAllHere(() => listDone.Add("all "+string.Join(",",_rig.GetCharges())));
			_rig.Screen.WhenShown(() => listDone.Add("shown "+string.Join(",",_rig.GetCharges())));
			_rig.SettleAll();
			AssertAsked("5","5?EntriesBefore=2026-01-04 true","5?EntriesBefore=2026-01-02 true");
			Assert.AreEqual(1,_rig.ListDrawn.Count);
			Assert.AreSame(_rig.ListDrawn[0],_rig.ListOlder.Single(),"The grid is filled once more, not for each page.");
			CollectionAssert.AreEqual(new[] { "shown 4,5","all 1,2,3,4,5" },listDone);
			//What is here stays whole, and what needs it does not wait
			_rig.Forget();
			_rig.Screen.WhenAllHere(() => listDone.Add("again"));
			Assert.AreEqual(2,listDone.Count,"Never before the caller has gone on.");
			_rig.Settle(1);
			Assert.AreEqual("again",listDone.Last());
			AssertAsked();
		}

		///<summary>Two pages of different states would show an entry twice, or not at all.</summary>
		[TestMethod]
		public void OlderEntries_OfAnotherState_AreNotPutBefore_AndTheAccountIsReadFromTheStart() {
			_rig.Practice.CountInPage=2;
			_rig.Practice.Add(5,1,2,3);
			long num=0;
			_rig.ActionWhenDrawn=() => {
				_rig.Practice.Add(5,4);//somebody enters something between the two answers
				num=_rig.Practice.Change();
			};
			_rig.Screen.Ask(new AccountModuleQuestion(5));
			_rig.Settle(3);
			Assert.AreEqual(0,_rig.ListOlder.Count,"The events up to the page are not here, so nobody knows whether it fits.");
			AssertCharges("2","3");
			_rig.Happens(num,patNum:5);
			_rig.SettleAll();
			AssertCharges("1","2","3","4");
			Assert.AreEqual(1,_rig.ListOlder.Count);
		}

		[TestMethod]
		public void AChangeOfAnotherPatient_BetweenTwoPages_SaysNothingAboutThem() {
			_rig.Practice.CountInPage=2;
			_rig.Practice.Add(5,1,2,3);
			long num=0;
			_rig.ActionWhenDrawn=() => num=_rig.Practice.Change();
			_rig.Screen.Ask(new AccountModuleQuestion(5));
			_rig.Settle(3);
			_rig.Happens(num,patNum:99);
			_rig.SettleAll();
			AssertCharges("1","2","3");
			AssertAsked("5","5?EntriesBefore=2026-01-02 true");//neither page twice
		}

		///<summary>The change concerns the account and leaves its newest entries as they are: the API says "unchanged", and the older ones still come.</summary>
		[TestMethod]
		public void AChangeThatLeavesTheNewestEntries_DoesNotLeaveTheOlderOnesOut() {
			_rig.Practice.CountInPage=2;
			_rig.Practice.Add(5,1,2,3);
			long num=0;
			_rig.ActionWhenDrawn=() => num=_rig.Practice.Change();
			_rig.Screen.Ask(new AccountModuleQuestion(5));
			_rig.Settle(3);
			_rig.Happens(num,patNum:5);
			_rig.SettleAll(20);
			AssertCharges("1","2","3");
			Assert.AreEqual(1,_rig.ListDrawn.Count);
			Assert.AreEqual(1,_rig.ListOlder.Count);
		}

		[TestMethod]
		public void OlderEntries_ThatDoNotCome_AreAskedForAgain_AndWhatIsHereStays() {
			_rig.Practice.CountInPage=1;
			_rig.Practice.Add(5,1,2);
			_rig.ActionWhenDrawn=() => _rig.Practice.IsDown=true;
			int countDone=0;
			_rig.Screen.Ask(new AccountModuleQuestion(5));
			_rig.Screen.WhenAllHere(() => countDone++);
			_rig.Settle(3);
			Assert.AreEqual(ScreenLoadState.Shown,_rig.Screen.State);
			AssertCharges("2");
			Assert.AreEqual(0,countDone);
			_rig.Practice.IsDown=false;
			_rig.SettleAll(60);
			AssertCharges("1","2");
			Assert.AreEqual(1,countDone);
		}

		[TestMethod]
		public void AnotherPatientChosen_WhileTheOlderEntriesCome_GivesThemUp() {
			_rig.Practice.CountInPage=1;
			_rig.Practice.Add(5,1,2);
			_rig.Practice.Add(6,9);
			using ManualResetEventSlim holdReads=new ManualResetEventSlim();
			_rig.ActionWhenDrawn=() => _rig.Practice.HoldReads=holdReads;
			int countDone=0;
			_rig.Screen.Ask(new AccountModuleQuestion(5));
			_rig.Screen.WhenAllHere(() => countDone++);
			ApiEventsFollowedTests.WaitUntil(() => {
				_rig.RunWindow();
				return _rig.GetAsked().Count==2;
			},"the question for the older entries");
			_rig.Screen.Ask(new AccountModuleQuestion(6));
			_rig.Practice.HoldReads=null;
			holdReads.Set();
			_rig.Settle();
			AssertCharges("9");
			Assert.AreEqual(0,_rig.ListOlder.Count);
			Assert.AreEqual(0,countDone);
			_rig.Forget();
			_rig.Screen.Leave();
			Assert.IsNull(_rig.Screen.Shown);
			_rig.Settle();
			AssertAsked();
		}

		[TestMethod]
		public void WhatWaitsForEveryEntry_IsNotForTheNextUser() {
			_rig.Practice.Add(5,10);
			_rig.Open(5);
			int countDone=0;
			_rig.Screen.WhenAllHere(() => countDone++);
			_rig.SignIn=2;
			_rig.Screen.Ask(new AccountModuleQuestion(5));
			Assert.IsNull(_rig.Screen.Shown);
			_rig.Settle();
			AssertAsked("5");//an opening by the next person
			Assert.AreEqual(0,countDone);
		}
		#endregion A long account
	}
}

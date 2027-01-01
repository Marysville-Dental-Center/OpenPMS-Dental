// API-READS, piece L5 (docs/specs/api-reads.md, section 15.2): the lists with the sign-in (ApiLists): asked for once and all together in the background, again after a failure and for the next user,
// and the caches that were filled before anybody was signed in give way to them. Without the service and without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiListsSignInTests {
		private ListsStandIn _standIn=new ListsStandIn();
		private ListsInMemory _lists=null!;

		[TestInitialize]
		public void Initialize() {
			_standIn=ListsStandIn.MakeWithAll();
			_lists=_standIn.SwitchOn();
			ApiLists.ForgetUser();
		}

		[TestCleanup]
		public void Cleanup() {
			ApiLists.GetErrorOfUser(isWait:true);
			ApiLists.ForgetUser();
			ListsStandIn.SwitchOff();
		}

		private static Site MakeSite(string description) {
			return new Site { SiteNum=1,Description=description };
		}

		private static string GetSites() {
			return string.Join(",",Sites.GetDeepCopy().Select(x => x.Description));
		}

		[TestMethod]
		public void AllLists_InOneCall_InTheBackground() {
			_standIn.Set("Sites",MakeSite("North"));
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			_standIn.FuncAnswer=x => {
				manualResetEventSlim.Wait(TimeSpan.FromSeconds(20));
				return x;
			};
			Assert.IsTrue(ApiLists.IsLoadedForUser(),"Nobody asked yet.");
			ApiLists.LoadForUserSoon();
			ApiLists.LoadForUserSoon();//the session was asked for by two
			Assert.IsFalse(ApiLists.IsLoadedForUser());
			Assert.IsNull(ApiLists.GetErrorOfUser(isWait:false),"on their way");
			manualResetEventSlim.Set();
			Assert.IsNull(ApiLists.GetErrorOfUser(isWait:true));
			Assert.IsTrue(ApiLists.IsLoadedForUser());
			ApiLists.LoadForUserSoon();
			Assert.AreEqual("North",GetSites());
			Assert.AreEqual(1,_standIn.CountCalls);
			CollectionAssert.AreEquivalent(_lists.Kinds.Keys.ToArray(),_standIn.ListCalls[0].Keys.ToArray());
		}

		[TestMethod]
		public void AFailure_IsSaid_AndTheNextTryLoadsThem() {
			_standIn.FuncAnswer=x => throw new InvalidOperationException("synthetic");
			ApiLists.LoadForUserSoon();
			Assert.AreEqual("synthetic",ApiLists.GetErrorOfUser(isWait:true));
			Assert.IsTrue(ApiLists.IsLoadedForUser(),"It has ended.");
			_standIn.FuncAnswer=null;
			ApiLists.LoadForUserSoon();
			Assert.IsNull(ApiLists.GetErrorOfUser(isWait:true));
			Assert.AreEqual(2,_standIn.CountCalls);
		}

		///<summary>A locked user at the start reads the start's own words, however the exception comes: from the call, or as the reason why the lists cannot be read.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void ALockedUser_IsToldInTheStartsWords(bool isOfArea) {
			ApiUserLockedException apiUserLockedException=new ApiUserLockedException(new DateTimeOffset(2026,3,4,10,45,0,TimeSpan.Zero));
			Exception exception=isOfArea ? ApiAreaUnavailableException.MakeNotAnswering(ApiArea.ReferenceData,"api.example.com:8443",apiUserLockedException) : (Exception)apiUserLockedException;
			_standIn.FuncAnswer=x => throw exception;
			ApiLists.LoadForUserSoon();
			Assert.AreEqual(apiUserLockedException.MessageAtStart,ApiLists.GetErrorOfUser(isWait:true));
		}

		[TestMethod]
		public void TheNextUser_AsksAgain_WithTheVersionsHeld() {
			ApiLists.LoadForUserSoon();
			Assert.IsNull(ApiLists.GetErrorOfUser(isWait:true));
			ApiLists.ForgetUser();
			ApiLists.LoadForUserSoon();
			Assert.IsNull(ApiLists.GetErrorOfUser(isWait:true));
			Assert.AreEqual(2,_standIn.CountCalls);
			Assert.AreEqual(_standIn.GetVersion("Sites"),_standIn.ListCalls[1]["Sites"]);
		}

		///<summary>What was read from the database before the sign-in is gone with it, also when the lists did not come: it is asked for again and not taken for the API's.</summary>
		[TestMethod]
		public void ACacheFilledBeforeTheSignIn_GivesWay() {
			HashSet<string> hashSetWithoutUser=(HashSet<string>)typeof(ApiLists).GetField("_hashSetWithoutUser",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
			foreach(bool isFailure in new[] { false,true }) {
				ApiLists.ForgetUser();
				_standIn.Fill(new Dictionary<string,IReadOnlyList<TableBase>> { ["Sites"]=new List<TableBase> { MakeSite("of the database") } });
				hashSetWithoutUser.Add(nameof(Sites));//as NoteWithoutUser does with a database and without a user
				_standIn.Set("Sites",MakeSite("of the API"));
				_standIn.FuncAnswer=isFailure ? new Func<ReferenceDataAnswer,ReferenceDataAnswer>(x => throw new InvalidOperationException("synthetic")) : null;
				ApiLists.LoadForUserSoon();
				Assert.AreEqual(isFailure,ApiLists.GetErrorOfUser(isWait:true)!=null);
				Assert.AreEqual(0,hashSetWithoutUser.Count);
				_standIn.FuncAnswer=null;
				int countCalls=_standIn.CountCalls;
				Assert.AreEqual("of the API",GetSites());
				Assert.AreEqual(isFailure ? countCalls+1 : countCalls,_standIn.CountCalls,"The lists that have just come are not asked for again.");
			}
		}

		[TestMethod]
		public void SwitchedOff_NothingIsAsked() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiLists.LoadForUserSoon();
			Assert.IsTrue(ApiLists.IsLoadedForUser());
			Assert.IsNull(ApiLists.GetErrorOfUser(isWait:true));
			Assert.AreEqual(0,_standIn.CountCalls);
		}
	}
}

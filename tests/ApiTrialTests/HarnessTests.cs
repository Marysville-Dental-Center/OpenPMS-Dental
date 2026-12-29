// The harness by itself: direct against direct on two scratch databases (docs/specs/api-trial.md, section 9). MadeUpDifferencesTests has what it must find.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class HarnessTests {
		public const string VARIABLE_DIRECT="OPMS_API_TRIAL_DIRECT";
		private static ScratchPair? _scratchPair;
		private static string _made="";
		public TestContext TestContext { get; set; }=null!;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			if(ScratchPair.GetSkipReason()==null) {
				Stopwatch stopwatch=Stopwatch.StartNew();
				_scratchPair=new ScratchPair();
				_made="Both databases made in "+GetSeconds(stopwatch);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			_scratchPair?.Dispose();
		}

		private static ScratchPair GetPair() {
			if(_scratchPair==null) {
				Assert.Inconclusive("API trial: NOT RUN. "+ScratchPair.GetSkipReason());
			}
			return _scratchPair!;
		}

		private static string GetSeconds(Stopwatch stopwatch) {
			return stopwatch.Elapsed.TotalSeconds.ToString("0.0",CultureInfo.InvariantCulture)+" s";
		}

		public static IEnumerable<object[]> GetAreas() {
			return Actions.ActionLists.Areas.Where(x => x!=Actions.ActionLists.HARNESS).Select(x => new object[] { x });
		}

		///<summary>The harness's own few actions, by the program itself on both sides: two processes, windows, a refusal, two at once.</summary>
		[TestMethod]
		public void TheHarness_DirectAgainstDirect() {
			RunDirectAgainstDirect(Actions.ActionLists.HARNESS);
		}

		///<summary>Every action of the areas, by the program itself on both sides. What differs is the time of the write, a random value or a key that Columns.tsv does not know
		///yet, or a fault of the action (a random name, a fixed date). It takes a second and a half for each action, so it runs only when it is asked for (VARIABLE_DIRECT).</summary>
		[TestMethod]
		[TestCategory("ApiTrialDirect")]
		[DynamicData(nameof(GetAreas))]
		public void Areas_DirectAgainstDirect(string area) {
			string areas=Environment.GetEnvironmentVariable(VARIABLE_DIRECT)??"";
			if(areas!="all" && !areas.Split(',').Contains(area)) {
				Assert.Inconclusive("API trial, "+area+": NOT RUN. "+VARIABLE_DIRECT+" names the areas to run, or all.");
			}
			RunDirectAgainstDirect(area);
		}

		private void RunDirectAgainstDirect(string area) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			using TrialRun trialRun=new TrialRun(GetPair(),area,new AllowedList());
			trialRun.Result.Starts.Insert(0,_made);
			if(area!=Actions.ActionLists.HARNESS) {
				trialRun.Words=Environment.GetEnvironmentVariable(RoutedTests.VARIABLE_ACTION)??"";
				if(int.TryParse(Environment.GetEnvironmentVariable(RoutedTests.VARIABLE_MINUTES),out int minutes)) {
					trialRun.Limit=DateTime.Now.AddMinutes(minutes);
				}
			}
			try {
				trialRun.RunArea(Actions.HarnessActions.ARRANGE_FAILS,Actions.HarnessActions.TWO_AT_ONCE_ONE_LOST);
			}
			catch(Exception ex) {
				trialRun.Result.Problems.Add("the run did not come to its end: "+ex.GetType().Name+": "+ex.Message);
				TestContext.WriteLine("Written to "+trialRun.Result.Write()+" after "+GetSeconds(stopwatch));//what is known so far
				throw;
			}
			TestContext.WriteLine(trialRun.Result.ToString());
			TestContext.WriteLine("Written to "+trialRun.Result.Write()+" after "+GetSeconds(stopwatch));
			Assert.IsTrue(trialRun.Result.IsGood,trialRun.Result.ToString());
			if(trialRun.Words!="") {
				Assert.Inconclusive("API trial, "+area+": only the actions with \""+trialRun.Words+"\" were run, without a difference.");
			}
		}

		///<summary>No run begins on a database that could reach the outside.</summary>
		[TestMethod]
		public void AStartWithALinkToTheOutside_IsRefused() {
			ScratchPair scratchPair=GetPair();
			void SetEnabled(int enabled) {
				using MySqlConnection mySqlConnection=scratchPair.AddressB.Open();
				using MySqlCommand mySqlCommand=new MySqlCommand("UPDATE program SET Enabled="+enabled+" WHERE ProgName='eRx'",mySqlConnection);
				Assert.AreEqual(1,mySqlCommand.ExecuteNonQuery());
			}
			SetEnabled(1);
			try {
				StringAssert.Contains(Assert.ThrowsExactly<TrialRefusedException>(() => new TrialRun(scratchPair,Actions.ActionLists.HARNESS,new AllowedList())).Message,"program link: eRx");
			}
			finally {
				SetEnabled(0);
			}
		}

		///<summary>What two people do at once must end as one after the other.</summary>
		[TestMethod]
		public void AnActionThatIsLost_AmongTwoAtOnce_IsFound() {
			using TrialRun trialRun=new TrialRun(GetPair(),Actions.ActionLists.HARNESS,new AllowedList());
			ActionResult actionResult=trialRun.Run(Actions.ActionLists.FindRace(Actions.ActionLists.HARNESS,Actions.HarnessActions.TWO_AT_ONCE_ONE_LOST));
			CollectionAssert.AreEquivalent(new[] { "Said said.","Said said.1","Added procedurelog." },actionResult.DifferencesNotAllowed.Select(x => x.Kind+" "+x.Table+"."+x.Column).ToArray(),
				actionResult.ToString());
			StringAssert.Contains(actionResult.DifferencesNotAllowed.Single(x => x.Column=="1").ValueB,"Procedures: 1");
		}

		///<summary>An action that cannot be arranged is reported, the next one runs, and what the failed one had written is put back.</summary>
		[TestMethod]
		public void AnActionThatCannotBeArranged_IsReported_AndTheNextStartsClean() {
			ScratchPair scratchPair=GetPair();
			string ReadDescriptions() {
				using MySqlConnection mySqlConnection=scratchPair.AddressA.Open();
				using MySqlCommand mySqlCommand=new MySqlCommand("SELECT COUNT(*) FROM stateabbr WHERE Description='Elsewhere'",mySqlConnection);
				return Convert.ToString(mySqlCommand.ExecuteScalar(),CultureInfo.InvariantCulture)!;
			}
			using TrialRun trialRun=new TrialRun(scratchPair,Actions.ActionLists.HARNESS,new AllowedList());
			ActionResult actionResult=trialRun.Run(Actions.ActionLists.Find(Actions.ActionLists.HARNESS,Actions.HarnessActions.ARRANGE_FAILS),"",0);
			StringAssert.Contains(actionResult.DifferencesNotAllowed.Single().ToString(),"did not come to its end");
			StringAssert.Contains(actionResult.ToString(),"No such row.");
			Assert.AreEqual("0",ReadDescriptions());
			actionResult=trialRun.Run(Actions.ActionLists.Find(Actions.ActionLists.HARNESS,Actions.HarnessActions.PATIENT_CHANGED),"",0);
			Assert.AreEqual(0,actionResult.DifferencesNotAllowed.Count,actionResult.ToString());
			Assert.IsFalse(trialRun.Result.IsGood);
		}

		///<summary>What a job writes after the answer turns up while the next action is about to begin. It is reported for the one before, and the next one starts clean.</summary>
		[TestMethod]
		public void RowsWrittenLate_AreTheActionsBefore() {
			ScratchPair scratchPair=GetPair();
			using TrialRun trialRun=new TrialRun(scratchPair,Actions.ActionLists.HARNESS,new AllowedList());
			TrialAction trialAction=Actions.ActionLists.Find(Actions.ActionLists.HARNESS,Actions.HarnessActions.PATIENT_CHANGED);
			ActionResult actionResultFirst=trialRun.Run(trialAction,"",0);
			Assert.AreEqual(0,actionResultFirst.DifferencesNotAllowed.Count,actionResultFirst.ToString());
			using(MySqlConnection mySqlConnection=scratchPair.AddressB.Open()) {
				using MySqlCommand mySqlCommand=new MySqlCommand("UPDATE stateabbr SET Description='Elsewhere' LIMIT 1",mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			}
			ActionResult actionResultSecond=trialRun.Run(trialAction,"",0);
			Assert.AreEqual(1,actionResultFirst.DifferencesNotAllowed.Count,actionResultFirst.ToString());
			StringAssert.Contains(actionResultFirst.DifferencesNotAllowed[0].ToString(),"Value stateabbr.Description");
			StringAssert.Contains(actionResultFirst.DifferencesNotAllowed[0].Hint,"written after the action was done");
			Assert.AreEqual(0,actionResultSecond.DifferencesNotAllowed.Count,actionResultSecond.ToString());
		}
	}
}

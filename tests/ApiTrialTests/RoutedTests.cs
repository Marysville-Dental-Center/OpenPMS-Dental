// The trial itself: the actions of each area direct on database A and through the OpenPMS API on database B (docs/specs/api-trial.md). It runs when OPMS_API_TRIAL names the settings
// file of the service's kit; README.md says how.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class RoutedTests {
		///<summary>The areas to run, comma-separated; not set, all of them.</summary>
		public const string VARIABLE_AREAS="OPMS_API_TRIAL_AREAS";
		///<summary>Only the actions with these words in their names: to look at one again. Such a run never counts as a pass.</summary>
		public const string VARIABLE_ACTION="OPMS_API_TRIAL_ACTION";
		///<summary>How long the actions of one area may take; 60 minutes when it is not set. Each call to a side's process has its own limit (SideProcess).</summary>
		public const string VARIABLE_MINUTES="OPMS_API_TRIAL_MINUTES";
		///<summary>How often each pair of two people at once runs; once when it is not set.</summary>
		public const string VARIABLE_ROUNDS="OPMS_API_TRIAL_ROUNDS";
		///<summary>How many milliseconds the first save of the one goes out after the other's (below 0: before), comma-separated, one after the other by round; for pairs that meet at an operation (TrialRace.MeetAt). Not set: -60 to 60.</summary>
		public const string VARIABLE_APART="OPMS_API_TRIAL_APART";
		///<summary>A user of the start (TrialUser.All) who does everything.</summary>
		public const string VARIABLE_USER="OPMS_API_TRIAL_USER";
		///<summary>1: a run of refusals (RefusalRun) instead, as VARIABLE_USER, trial.allbutnamed when it is not set.</summary>
		public const string VARIABLE_REFUSALS="OPMS_API_TRIAL_REFUSALS";
		///<summary>1: a run of saves at once (TogetherRun) instead, each action as its own user.</summary>
		public const string VARIABLE_TOGETHER="OPMS_API_TRIAL_TOGETHER";
		public TestContext TestContext { get; set; }=null!;

		[TestMethod]
		[TestCategory("ApiTrialRouted")]
		[DynamicData(nameof(HarnessTests.GetAreas),typeof(HarnessTests))]
		public void Areas_ThroughTheApi(string area) {
			string areas=Environment.GetEnvironmentVariable(VARIABLE_AREAS)??"";
			if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_FILE)) || (areas!="" && !areas.Split(',').Contains(area))) {
				Assert.Inconclusive("API trial, "+area+": NOT RUN. "+TrialSettings.VARIABLE_FILE+" names the settings file of the service's kit, "+VARIABLE_AREAS+" the areas.");
			}
			Stopwatch stopwatch=Stopwatch.StartNew();
			using KitPair kitPair=new KitPair(TrialSettings.ReadFromVariable()!);
			KnownFaults knownFaults=KnownFaults.Read(Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_SERVICE)??"",Environment.GetEnvironmentVariable(KnownFaults.VARIABLE_PRIVATE)??"");
			DateTime dateTimeLimit=DateTime.Now.AddMinutes(int.TryParse(Environment.GetEnvironmentVariable(VARIABLE_MINUTES),out int minutes) ? minutes : 60);
			if(Environment.GetEnvironmentVariable(VARIABLE_REFUSALS)=="1") {
				RunRefusals(kitPair,area,knownFaults,dateTimeLimit);
				return;
			}
			if(Environment.GetEnvironmentVariable(VARIABLE_TOGETHER)=="1") {
				RunTogether(kitPair,area,dateTimeLimit);
				return;
			}
			using TrialRun trialRun=new TrialRun(kitPair,area,ReadAllowed(area),knownFaults);
			if(trialRun.NotServed!="") {
				trialRun.Result.NotRunBecause=trialRun.NotServed;
				trialRun.Result.Write();
				Assert.Inconclusive("API trial, "+area+": NOT RUN. "+trialRun.NotServed);
			}
			trialRun.Limit=dateTimeLimit;
			trialRun.Words=Environment.GetEnvironmentVariable(VARIABLE_ACTION)??"";
			trialRun.Rounds=int.TryParse(Environment.GetEnvironmentVariable(VARIABLE_ROUNDS),out int rounds) ? Math.Max(1,rounds) : 1;
			trialRun.ApartMs=(Environment.GetEnvironmentVariable(VARIABLE_APART)??"").Split(',',StringSplitOptions.RemoveEmptyEntries).Select(x => int.Parse(x,CultureInfo.InvariantCulture)).ToArray();
			trialRun.UserAsked=Environment.GetEnvironmentVariable(VARIABLE_USER)??"";
			trialRun.RunArea();
			TestContext.WriteLine(trialRun.Result.ToString());
			TestContext.WriteLine("Written to "+trialRun.Result.Write()+" after "+stopwatch.Elapsed.TotalSeconds.ToString("0",CultureInfo.InvariantCulture)+" s");
			Assert.IsTrue(trialRun.Result.IsGood,trialRun.Result.ToString());
			if(trialRun.Words!="") {
				Assert.Inconclusive("API trial, "+area+": only the actions with \""+trialRun.Words+"\" were run, without a difference.");
			}
		}

		///<summary>What it finds is only in the result's file: nothing of it is said here.</summary>
		public const string VARIABLE_BY_HAND="OPMS_API_TRIAL_BY_HAND";

		private void RunRefusals(KitPair kitPair,string area,KnownFaults knownFaults,DateTime dateTimeLimit) {
			string user=Environment.GetEnvironmentVariable(VARIABLE_USER)??"";
			using RefusalRun refusalRun=new RefusalRun(kitPair,area,user=="" ? TrialUser.AllButNamed : user,knownFaults) { Limit=dateTimeLimit,Words=Environment.GetEnvironmentVariable(VARIABLE_ACTION)??"" };
			string pathByHand=Environment.GetEnvironmentVariable(VARIABLE_BY_HAND)??"";
			if(pathByHand!="") {
				refusalRun.ByHand=RefusalByHand.Read(pathByHand);
			}
			if(refusalRun.Result.NotRunBecause=="") {
				refusalRun.RunArea();
			}
			TestContext.WriteLine("Written to "+refusalRun.Result.Write());
			Assert.IsTrue(refusalRun.Result.IsGood,"API trial, "+area+", refusals: NOT GOOD, see the result's file.");
		}

		private void RunTogether(KitPair kitPair,string area,DateTime dateTimeLimit) {
			using TogetherRun togetherRun=new TogetherRun(kitPair,area) { Limit=dateTimeLimit,Words=Environment.GetEnvironmentVariable(VARIABLE_ACTION)??"" };
			if(togetherRun.Result.NotRunBecause=="") {
				togetherRun.RunArea();
			}
			TestContext.WriteLine("Written to "+togetherRun.Result.Write());
			Assert.IsTrue(togetherRun.Result.IsGood,togetherRun.Result.ToString());
		}

		private static AllowedList ReadAllowed(string area) {
			string path=Path.Combine(RepoFile.Find("tests","ApiTrialTests","Allowed"),area+".tsv");
			return File.Exists(path) ? AllowedList.Read(path) : new AllowedList();
		}
	}
}

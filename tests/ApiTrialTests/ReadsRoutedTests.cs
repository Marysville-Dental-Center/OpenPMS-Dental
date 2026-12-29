// READS-G10: the reads through the service of the kit (README.md, "Reads"). It runs when OPMS_API_TRIAL names the kit's settings file and OPMS_API_TRIAL_READS the reads.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.IO;
using ApiTrialTests.Reads;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class ReadsRoutedTests {
		///<summary>"all", or words in the names of the reads, separated by ";;": such a run never counts as a pass.</summary>
		public const string VARIABLE_READS="OPMS_API_TRIAL_READS";
		///<summary>"1": as in a practice without clinics (ReadRun.IsWithoutClinics).</summary>
		public const string VARIABLE_WITHOUT_CLINICS="OPMS_API_TRIAL_WITHOUT_CLINICS";
		public TestContext TestContext { get; set; }=null!;

		///<summary>The lists in memory while the event stream runs: with VARIABLE_READS "stream", or "all".</summary>
		[TestMethod]
		[TestCategory("ApiTrialRouted")]
		public void TheLists_FollowTheEventStream() {
			string words=Environment.GetEnvironmentVariable(VARIABLE_READS)??"";
			if((words!="stream" && words!="all") || string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_FILE))) {
				Assert.Inconclusive("API trial, Reads, the event stream: NOT RUN. It needs "+TrialSettings.VARIABLE_FILE+", and "+VARIABLE_READS+" with \"stream\" or \"all\".");
			}
			using KitPair kitPair=new KitPair(TrialSettings.ReadFromVariable()!);
			FollowAnswer followAnswer=ReadRun.Follow(kitPair.AddressB);
			TestContext.WriteLine(followAnswer.ToString());
			TestContext.WriteLine("Written to "+followAnswer.Write(isAlone:words=="stream"));
			Assert.AreEqual(0,followAnswer.Problems.Count,followAnswer.ToString());
		}

		///<summary>With VARIABLE_READS "parts": the time of three reads on six ways, from the program's read down to a client inside the service's machine.</summary>
		[TestMethod]
		[TestCategory("ApiTrialRouted")]
		public void Reads_WhereTheTimeGoes() {
			if(Environment.GetEnvironmentVariable(VARIABLE_READS)!="parts" || string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_FILE))) {
				Assert.Inconclusive("API trial, Reads, where the time goes: NOT RUN. It needs "+TrialSettings.VARIABLE_FILE+", and "+VARIABLE_READS+" with \"parts\".");
			}
			using KitPair kitPair=new KitPair(TrialSettings.ReadFromVariable()!);
			string text=ReadRun.RunParts(kitPair.AddressB,ReadRun.NamesOfParts);
			string path=Path.Combine(TrialResult.GetFolder(),"Reads-routed.txt");
			File.WriteAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"\r\n"+text+"\r\n");
			TestContext.WriteLine(text);
			TestContext.WriteLine("Written to "+path);
		}

		[TestMethod]
		[TestCategory("ApiTrialRouted")]
		public void Reads_ThroughTheApi() {
			string words=Environment.GetEnvironmentVariable(VARIABLE_READS)??"";
			if(words=="" || words=="stream" || words=="parts" || string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_FILE))) {
				Assert.Inconclusive("API trial, Reads: NOT RUN. "+TrialSettings.VARIABLE_FILE+" names the settings file of the service's kit, "+VARIABLE_READS+" the reads, or all.");
			}
			using KitPair kitPair=new KitPair(TrialSettings.ReadFromVariable()!);
			using ReadRun readRun=new ReadRun(kitPair.AddressB,isRouted:true,ReadsTests.FolderAllowed+"|"+ReadsTests.FolderAllowedService,
				Path.Combine(RepoFile.Find("tests","ApiTrialTests","KnownFaults"),"Reads",(Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_SERVICE)??"no build")+".tsv"));
			readRun.Words=words=="all" ? "" : words;
			readRun.IsWithoutClinics=Environment.GetEnvironmentVariable(VARIABLE_WITHOUT_CLINICS)=="1";
			readRun.UserAsked=Environment.GetEnvironmentVariable(RoutedTests.VARIABLE_USER)??"";
			readRun.Limit=DateTime.Now.AddMinutes(int.TryParse(Environment.GetEnvironmentVariable(RoutedTests.VARIABLE_MINUTES),NumberStyles.None,CultureInfo.InvariantCulture,out int minutes) ? minutes : 60);
			readRun.Run();
			TestContext.WriteLine(readRun.ToString());
			TestContext.WriteLine("Written to "+readRun.Write());
			Assert.IsTrue(readRun.IsGood,readRun.ToString());
			if(readRun.Words!="") {
				Assert.Inconclusive("API trial, Reads: only the reads with \""+readRun.Words+"\" were run, without a difference.");
			}
		}
	}
}

// The complete run (docs/specs/complete-run.md): every window of the program with every area on, against the service of the kit. It runs when OPMS_API_TRIAL names the kit's settings file and
// OPMS_API_TRIAL_AREAS is Windows (tools/ApiTrial/Run-ApiTrial.ps1 -Areas Windows).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using ApiTrialTests.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class WindowsRoutedTests {
		public const string AREA="Windows";
		///<summary>"1": as the release without a database (WindowRun.IsWithoutDatabase).</summary>
		public const string VARIABLE_WITHOUT_DATABASE="OPMS_API_TRIAL_WITHOUT_DATABASE";
		public TestContext TestContext { get; set; }=null!;

		[TestMethod]
		[TestCategory("ApiTrialRouted")]
		public void Windows_ThroughTheApi() {
			if(Environment.GetEnvironmentVariable(RoutedTests.VARIABLE_AREAS)!=AREA || string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_FILE))) {
				Assert.Inconclusive("API trial, Windows: NOT RUN. It needs "+TrialSettings.VARIABLE_FILE+", and "+RoutedTests.VARIABLE_AREAS+" with \""+AREA+"\".");
			}
			string pathSettings=Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_FILE)!;
			using KitPair kitPair=new KitPair(TrialSettings.ReadFile(pathSettings));
			int minutes=int.TryParse(Environment.GetEnvironmentVariable(RoutedTests.VARIABLE_MINUTES),NumberStyles.None,CultureInfo.InvariantCulture,out int minutesAsked) ? minutesAsked : 60;
			WindowRun windowRun=new WindowRun(kitPair.AddressB,pathSettings,TrialResult.GetFolder(),DateTime.Now.AddMinutes(minutes)) {
				Words=Environment.GetEnvironmentVariable(RoutedTests.VARIABLE_ACTION)??"" };
			windowRun.IsWithoutDatabase=Environment.GetEnvironmentVariable(VARIABLE_WITHOUT_DATABASE)=="1";
			string userName=Environment.GetEnvironmentVariable(RoutedTests.VARIABLE_USER)??"";
			if(userName!="") {
				windowRun.UserName=userName;
			}
			windowRun.Run();
			TestContext.WriteLine("Written to "+windowRun.Write());
			Assert.IsTrue(windowRun.IsGood,windowRun.ToString());
		}
	}

	///<summary>The run itself, without a service: the program on a scratch database.</summary>
	[TestClass]
	[DoNotParallelize]
	public class WindowRunTests {
		///<summary>What of the main window is pressed instead, separated by ";;": for whoever works on the run.</summary>
		public const string VARIABLE_WORDS="OPMS_API_TRIAL_WINDOWS";
		public TestContext TestContext { get; set; }=null!;

		[TestMethod]
		public void TheProgram_StartsAndOpensAWindow_AndASecondRunGoesOnAfterIt() {
			if(ScratchPair.GetSkipReason() is string reason) {
				Assert.Inconclusive("API trial, Windows: NOT RUN. "+reason);
			}
			string words=Environment.GetEnvironmentVariable(VARIABLE_WORDS)??"";
			string folder=words=="" ? Path.Combine(Path.GetTempPath(),"opms-api-trial-windows-"+Guid.NewGuid().ToString("N")) : TrialResult.GetFolder();
			using ScratchPair scratchPair=new ScratchPair();
			try {
				WindowRun windowRun=new WindowRun(scratchPair.AddressB,"",folder,DateTime.Now.AddMinutes(words!="" && int.TryParse(Environment.GetEnvironmentVariable(RoutedTests.VARIABLE_MINUTES),out int minutes) ? minutes : 8)) { Words=words=="" ? "menu:Help > About" : words };
				windowRun.Run();
				TestContext.WriteLine(windowRun+"\r\n"+windowRun.Write());
				Assert.AreEqual("",windowRun.Ended);
				if(words!="") {
					return;
				}
				WindowRow windowRow=windowRun.Rows.Single(x => x.Name=="FormAbout");
				Assert.AreEqual(1,windowRow.CountOpened);
				Assert.AreEqual("",string.Join("; ",windowRow.ErrorsOpening));
				Assert.IsTrue(windowRow.MsShown>0);
				Assert.IsTrue(windowRow.CountPressed>0,"its own buttons are pressed");
				Assert.AreEqual(WindowVerdict.NotReached,windowRun.Rows.Single(x => x.Name=="FormPatientEdit").Verdict);
				int countPresses=new CrawlJournal(folder).Lines.Count(x => x.Kind==CrawlLineKind.PressEnds);
				WindowRun windowRunSecond=new WindowRun(scratchPair.AddressB,"",folder,DateTime.Now.AddMinutes(4)) { Words="menu:Help > About" };
				windowRunSecond.Run();
				Assert.AreEqual(countPresses,new CrawlJournal(folder).Lines.Count(x => x.Kind==CrawlLineKind.PressEnds),"nothing is pressed twice");
			}
			finally {
				if(words=="" && Directory.Exists(folder)) {
					Directory.Delete(folder,recursive:true);
				}
			}
		}

		[TestMethod]
		public void WhatIsNotPressed_IsKnownByItsWords() {
			System.Collections.Generic.List<NotPressed> listNotPressed=NotPressed.ReadFile(RepoFile.Find("tests","ApiTrialTests","Windows","notpressed.tsv"));
			string GetWhy(string key,string text) => NotPressed.GetWhy(listNotPressed,"FormMadeUp",new Clickable { Key=key,Text=text });
			foreach((string key,string text) in new[] { ("butPrint","Print"),("butDelete","Delete"),("butSend","Send"),("ToolBarMain:Email","Send Email"),("menu:File > Log Off","Log Off"),("butCharge","Charge") }) {
				Assert.AreNotEqual("",GetWhy(key,text),key);
			}
			Assert.AreEqual("",NotPressed.GetWhy(listNotPressed,"FormOpenDental",new Clickable { Key="ControlManage/butSendClaims",Text="Send Claims" }),"it only opens a window");
			foreach((string key,string text) in new[] { ("butOK","OK"),("butAdd","Add"),("menu:Setup > Definitions","Definitions"),("menu:Setup > Printers","Printers"),("ToolBarMain:Recall","Recall"),
				("module:Account","") }) {
				Assert.AreEqual("",GetWhy(key,text),key);
			}
		}
	}
}

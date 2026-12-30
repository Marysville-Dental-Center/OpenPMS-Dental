// The complete run (docs/specs/complete-run.md): every window of the program with every area on, against the service of the kit. It runs when OPMS_API_TRIAL names the kit's settings file and
// OPMS_API_TRIAL_AREAS is Windows (tools/ApiTrial/Run-ApiTrial.ps1 -Areas Windows).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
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
		///<summary>The clicks that staff do most instead (ClickRun): tools/ApiTrial/Run-ApiTrial.ps1 -Areas Clicks.</summary>
		public const string AREA_CLICKS="Clicks";
		///<summary>"1": as the release without a database (WindowRun.IsWithoutDatabase).</summary>
		public const string VARIABLE_WITHOUT_DATABASE="OPMS_API_TRIAL_WITHOUT_DATABASE";
		public TestContext TestContext { get; set; }=null!;

		[TestMethod]
		[TestCategory("ApiTrialRouted")]
		public void Windows_ThroughTheApi() {
			Run(AREA,windowRun => {
				windowRun.Run();
				TestContext.WriteLine("Written to "+windowRun.Write());
				Assert.IsTrue(windowRun.IsGood,windowRun.ToString());
			});
		}

		[TestMethod]
		[TestCategory("ApiTrialRouted")]
		public void Clicks_ThroughTheApi() {
			Run(AREA_CLICKS,windowRun => {
				ClickTable clickTable=windowRun.RunClicks();
				TestContext.WriteLine("Written to "+clickTable.Write(TrialResult.GetFolder(),windowRun.UserName));
				Assert.IsTrue(clickTable.IsGood,clickTable.ToString());
			});
		}

		private static void Run(string area,Action<WindowRun> action) {
			if(Environment.GetEnvironmentVariable(RoutedTests.VARIABLE_AREAS)!=area || string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_FILE))) {
				Assert.Inconclusive("API trial, "+area+": NOT RUN. It needs "+TrialSettings.VARIABLE_FILE+", and "+RoutedTests.VARIABLE_AREAS+" with \""+area+"\".");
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
			action(windowRun);
		}
	}

	///<summary>What the table makes of the clicks.</summary>
	[TestClass]
	public class ClickTableTests {
		private static SentTime Sent(double msStart,double msEnd,bool isWaiting=false,bool isByItself=false) {
			return new SentTime { Operation="getSample",Status=200,MsStart=msStart,MsEnd=msEnd,IsWindowWaiting=isWaiting,IsByItself=isByItself };
		}

		[TestMethod]
		public void TheLongestChain_IsOfRequestsThatWaitedForOneAnother() {
			Assert.AreEqual(0,ClickResult.CountChain(new List<SentTime>()));
			Assert.AreEqual(1,ClickResult.CountChain(new List<SentTime> { Sent(0,10),Sent(1,9),Sent(2,30) }),"side by side");
			Assert.AreEqual(3,ClickResult.CountChain(new List<SentTime> { Sent(21,30),Sent(0,10),Sent(11,20),Sent(5,40) }));
		}

		[TestMethod]
		public void ANumberThatIsNotAsCounted_IsNamed_AndTheFirstTimeIsNotCounted() {
			string path=Path.Combine(Path.GetTempPath(),"opms-clicks-"+Guid.NewGuid().ToString("N")+".tsv");
			File.WriteAllText(path,"# Sample\nA click\t1\t1\t0\nAnother\t\t\t\n");
			try {
				List<ClickResult> listClickResults=new[] { 900d,20,30,10,50,40 }.Select((x,i) => new ClickResult { Click="A click",Round=i,MsDone=x,
					Requests={ Sent(0,4),Sent(5,9,isWaiting:true),Sent(0,1,isByItself:true) } }).ToList();
				ClickTable clickTable=new ClickTable(ClickCounted.ReadFile(path),listClickResults,"");
				ClickRow clickRow=clickTable.Rows[0];
				Assert.AreEqual("2 2 1",clickRow.Requests+" "+clickRow.Chain+" "+clickRow.Waited);
				Assert.AreEqual("requests, one after another, the window waits",clickRow.Differs);
				Assert.AreEqual((30d,50d,900d),(clickRow.MsMedian,clickRow.MsSlowest,clickRow.First!.MsDone));
				Assert.IsFalse(clickTable.IsGood,"one click was not done");
				StringAssert.Contains(clickTable.ToString(),"1 of 2 measured, 1 not as counted");
			}
			finally {
				File.Delete(path);
			}
		}

		[TestMethod]
		public void TheCountedClicks_BeginWithTheStart_AndEachStandsOnce() {
			List<ClickCounted> listClickCounteds=ClickCounted.ReadFile(RepoFile.Find("tests","ApiTrialTests","Windows","clicks.tsv"));
			Assert.AreEqual(listClickCounteds.Count,listClickCounteds.Select(x => x.Click).Distinct().Count());
			Assert.AreEqual(ClickRun.CLICK_START,listClickCounteds[0].Click);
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
		public void WindowsThatNothingOpens_AreMadeAndShownWithTheRowsTheyNeed() {
			if(ScratchPair.GetSkipReason() is string reason) {
				Assert.Inconclusive("API trial, Windows: NOT RUN. "+reason);
			}
			string folder=Path.Combine(Path.GetTempPath(),"opms-api-trial-windows-"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			string pathDirect=Path.Combine(folder,"direct.txt");
			File.WriteAllLines(pathDirect,new[] { "FormTaskHist","FormPatFieldDateEdit","FrmCrmAddContact","FormOfNobody" });
			string? before=Environment.GetEnvironmentVariable(WindowRun.VARIABLE_DIRECT);
			try {
				Environment.SetEnvironmentVariable(WindowRun.VARIABLE_DIRECT,pathDirect);
				using ScratchPair scratchPair=new ScratchPair();
				WindowRun windowRun=new WindowRun(scratchPair.AddressB,"",folder,DateTime.Now.AddMinutes(4));
				windowRun.Run();
				TestContext.WriteLine(windowRun.ToString());
				Assert.AreEqual("",windowRun.Ended);
				System.Collections.Generic.List<CrawlLine> listLines=new CrawlJournal(folder).Lines.Where(x => x.Window==DirectOpen.WINDOW).ToList();
				foreach(string name in new[] { "FormTaskHist","FormPatFieldDateEdit" }) {
					Assert.AreEqual(name,listLines.Single(x => x.Key==name && x.Kind==CrawlLineKind.PressEnds).Opened);
				}
				StringAssert.Contains(listLines.Single(x => x.Key=="FrmCrmAddContact").Why,"CrmUi");
				Assert.AreEqual("there is no such window",listLines.Single(x => x.Key=="FormOfNobody").Why);
				Assert.IsFalse(new CrawlJournal(folder).Lines.Any(x => x.IsSave),"nothing is saved in them");
			}
			finally {
				Environment.SetEnvironmentVariable(WindowRun.VARIABLE_DIRECT,before);
				Directory.Delete(folder,recursive:true);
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

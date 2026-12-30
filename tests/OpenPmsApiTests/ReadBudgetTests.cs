// READS-G, piece G9 (docs/specs/api-reads.md, sections 1.1 and 15.1): a screen with one call too many fails, in every run; a screen that is too slow
// fails where times are taken (OPMS_PERF, a quiet computer).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using DataConnectionBase;
using MySqlConnector;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ReadBudgetTests {
		private static readonly Regex _regexTimes=new Regex(@"(\d+) / (\d+)",RegexOptions.CultureInvariant);

		///<summary>The design's table and ReadBudgets.tsv: the same screens, calls and times.</summary>
		[TestMethod]
		public void Budgets_AreThoseOfTheDesign() {
			List<string> listLines=File.ReadAllLines(Path.Combine(ApiAreaTests.FindRepoRoot(),"docs","specs","api-reads.md")).ToList();
			int row=listLines.FindIndex(x => x.StartsWith("| Screen | Trips today |",StringComparison.Ordinal));
			Assert.IsTrue(row>=0,"The table of section 1.1 is not found.");
			List<ReadBudget> listExpected=new List<ReadBudget>();
			foreach(string line in listLines.Skip(row+2).TakeWhile(x => x.StartsWith("|",StringComparison.Ordinal))) {
				string[] arrayCells=line.Split('|').Select(x => x.Trim()).ToArray();//[0] is before the first bar
				string calls=arrayCells[4];
				string budget=arrayCells[5];
				Match match=_regexTimes.Match(budget);
				(double? cable,double? wifi) ms=match.Success ? ((double?)double.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture),(double?)double.Parse(match.Groups[2].Value,CultureInfo.InvariantCulture))
					: budget.Contains("as Edit Appointment",StringComparison.Ordinal) ? listExpected.Where(x => x.Screen=="Edit Appointment opens").Select(x => (x.MsCable,x.MsWifi)).Single() : ((double?)null,(double?)null);
				listExpected.Add(new ReadBudget(arrayCells[1],int.Parse(Regex.Match(calls,"^[0-9]+").Value,CultureInfo.InvariantCulture),ms.cable,ms.wifi,calls.Contains("then the",StringComparison.Ordinal)));
			}
			Assert.AreEqual(string.Join("\n",listExpected),string.Join("\n",ReadBudget.ReadAll()));
		}

		///<summary>Every screen built so far, in every run: a count does not depend on how busy the computer is.</summary>
		[TestMethod]
		public void EveryScreen_StaysWithinItsCalls() {
			Dictionary<string,ReadBudget> dictBudgets=ReadBudget.ReadAll().ToDictionary(x => x.Screen);
			List<string> listProblems=new List<string>();
			foreach(ReadScreen readScreen in ReadScreen.All) {
				listProblems.Add(dictBudgets.TryGetValue(readScreen.Screen,out ReadBudget? readBudget) ? readScreen.CheckCalls(readBudget) : readScreen.Screen+" has no budget in ReadBudgets.tsv.");
			}
			listProblems.RemoveAll(x => x=="");
			Assert.AreEqual(0,listProblems.Count,string.Join("\n",listProblems));
			Assert.AreEqual(ReadScreen.All.Count,ReadScreen.All.Select(x => x.Screen).Distinct().Count(),"Each screen once.");
		}

		[TestMethod]
		public void AMadeUpScreen_WithOneCallTooMany_Fails() {
			ReadBudget readBudget=new ReadBudget("A made-up screen",1,50,100,hasPicturesAfter:false);
			Assert.AreEqual("",MakeScreen(1).CheckCalls(readBudget));
			Assert.AreEqual("A made-up screen: calls 2, budget 1: GET /api/v1/test/items/1, GET /api/v1/test/items/2",MakeScreen(2).CheckCalls(readBudget));
			ReadBudget readBudgetNone=new ReadBudget("A made-up screen",0,50,100,hasPicturesAfter:false);
			//A save that brought the screen: any question after it is too many.
			Assert.AreEqual("A made-up screen: calls 1, budget 0: GET /api/v1/test/items/1",MakeScreen(1).CheckCalls(readBudgetNone));
			Assert.AreEqual("",MakeScreen(0).CheckCalls(readBudgetNone));
		}

		///<summary>The pictures come one by one after the screen, and only a screen whose budget says so has them.</summary>
		[TestMethod]
		public void PicturesAfterTheScreen_AreCountedApart() {
			ReadBudget readBudget=new ReadBudget("A made-up screen",1,30,60,hasPicturesAfter:true);
			Assert.AreEqual("",MakeScreen(4,x => !x.PathAndQuery.EndsWith("/1",StringComparison.Ordinal)).CheckCalls(readBudget));
			Assert.AreNotEqual("",MakeScreen(4).CheckCalls(readBudget));
			Assert.AreNotEqual("",MakeScreen(4,x => !x.PathAndQuery.EndsWith("/1",StringComparison.Ordinal)).CheckCalls(new ReadBudget("A made-up screen",1,30,60,hasPicturesAfter:false)));
		}

		[TestMethod]
		public void AScreenThatIsTooSlow_Fails_AlsoWithinItsBudget_WhenTheDirectReadIsFaster() {
			ReadBudget readBudget=new ReadBudget("A made-up screen",1,50,100,hasPicturesAfter:false);
			Assert.AreEqual("",readBudget.CheckTime(0.3,50,60));
			Assert.AreEqual("",readBudget.CheckTime(3,100,99.5),"Half a millisecond is chance.");
			Assert.AreEqual("A made-up screen, 0.3 ms added: 51.0 ms, its budget is 50.",readBudget.CheckTime(0.3,51,60));
			Assert.AreEqual("A made-up screen, 3 ms added: 101.0 ms, its budget is 100.",readBudget.CheckTime(3,101,200));
			Assert.AreEqual("A made-up screen, 3 ms added: 90.0 ms, the direct read took 80.0.",readBudget.CheckTime(3,90,80));
			Assert.AreEqual("",readBudget.CheckTime(10,900,1000),"No budget there: only never slower.");
			Assert.AreEqual("A made-up screen, 10 ms added: 900.0 ms, the direct read took 800.0.",readBudget.CheckTime(10,900,800));
			Assert.AreEqual("",new ReadBudget("A made-up screen",1,null,null,hasPicturesAfter:false).CheckTime(0.3,900,1000),"Without figures: only never slower.");
		}

		///<summary>The relay adds its time to each trip, and to nothing else.</summary>
		[TestMethod]
		public void TheRelay_AddsItsTimeToEachTrip() {
			using ReadRig readRig=new ReadRig();
			ReadScreen readScreen=MakeScreen(3);
			readRig.SetLatency(40);
			System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
			readScreen.Read(readRig);
			Assert.IsTrue(stopwatch.Elapsed.TotalMilliseconds>=120,"Three calls, one after the other: "+stopwatch.Elapsed);
		}

		///<summary>Opt-in (OPMS_PERF=1, OPMS_PERF_OUT): every screen built so far, through the API and with today's direct read, in the same run and with the same latency. Before the first
		///screen a made-up one stands in: one call beside five questions to this computer's MariaDB (SELECT 1, no database is made).</summary>
		[TestMethod]
		public void MeasureScreens() {
			string folder=Environment.GetEnvironmentVariable("OPMS_PERF_OUT")??"";
			if(Environment.GetEnvironmentVariable("OPMS_PERF")!="1" || folder=="") {
				Assert.Inconclusive("Measurements are opt-in: set OPMS_PERF=1 and OPMS_PERF_OUT to a folder for the results.");
			}
			Dictionary<string,ReadBudget> dictBudgets=ReadBudget.ReadAll().ToDictionary(x => x.Screen);
			ReadBudget readBudgetMadeUp=new ReadBudget("A made-up screen",1,50,100,hasPicturesAfter:false);
			dictBudgets.Add(readBudgetMadeUp.Screen,readBudgetMadeUp);
			StringBuilder stringBuilder=new StringBuilder("latencyMs\tscreen\tapiMs\tdirectMs\tproblem\r\n");
			List<string> listProblems=new List<string>();
			//One that is to ask nothing has no time to measure, and a 0 would read as one. Before the rig below: each has the program's connection to itself.
			List<ReadScreen> listAskingNothing=ReadScreen.All.Where(x => dictBudgets[x.Screen].Calls==0 && x.IsSave==null).ToList();
			foreach(ReadScreen readScreen in listAskingNothing) {
				string asked=readScreen.CheckCalls(dictBudgets[readScreen.Screen]);
				stringBuilder.Append("\t"+readScreen.Screen+"\t\t\t"+(asked=="" ? "asks nothing, so there is no time to measure" : asked)+"\r\n");
				if(asked!="") {
					listProblems.Add(asked);
				}
			}
			using ReadRig readRig=new ReadRig(isWithDatabase:true);
			using MySqlConnection mySqlConnection=new MySqlConnection(DevDbTls.Apply("Server=127.0.0.1;Port="+readRig.Database.Split(':')[1]+";User ID=root;Password=;Connection Timeout=15"));
			mySqlConnection.Open();
			foreach(ReadScreen readScreen in ReadScreen.All.Count>0 ? ReadScreen.All.Except(listAskingNothing) : new[] { MakeScreen(1,null,_ => Ask(mySqlConnection,5)) }) {
				foreach(double latency in new[] { 0,ReadBudget.LATENCY_CABLE,ReadBudget.LATENCY_WIFI,10 }) {
					double msApi;
					double msDirect;
					try {
						(msApi,msDirect)=readScreen.Measure(readRig,latency);
					}
					catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the other screens' times are worth having all the same
						listProblems.Add(readScreen.Screen+" could not be measured: "+ex);
						stringBuilder.Append(string.Join("\t",new object[] { latency,readScreen.Screen,"","","could not be measured: "+ex.GetType().Name+": "+ex.Message.Replace("\r","").Replace("\n"," ").Replace("\t"," ") }
							.Select(x => Convert.ToString(x,CultureInfo.InvariantCulture)))+"\r\n");
						break;
					}
					string problem=dictBudgets[readScreen.Screen].CheckTime(latency,msApi,readScreen.IsFileOnThisComputer ? double.MaxValue : msDirect);
					stringBuilder.Append(string.Join("\t",new object[] { latency,readScreen.Screen,Math.Round(msApi,2),Math.Round(msDirect,2),problem }.Select(x => Convert.ToString(x,CultureInfo.InvariantCulture)))+"\r\n");
					if(problem!="") {
						listProblems.Add(problem);
					}
				}
			}
			Directory.CreateDirectory(folder);
			File.WriteAllText(Path.Combine(folder,"read-budgets.tsv"),stringBuilder.ToString());
			Assert.AreEqual(0,listProblems.Count,string.Join("\n",listProblems));
		}

		private static void Ask(MySqlConnection mySqlConnection,int count) {
			for(int i=0;i<count;i++) {
				using MySqlCommand mySqlCommand=new MySqlCommand("SELECT 1",mySqlConnection);
				mySqlCommand.ExecuteScalar();
			}
		}

		private static ReadScreen MakeScreen(int countCalls,Func<RecordedRequest,bool>? isPicture=null,Action<ReadRig>? readDirect=null) {
			return new ReadScreen("A made-up screen",readRig => {
				for(int i=1;i<=countCalls;i++) {
					readRig.Session.Send<TestItem>(new ApiCall(TestOperations.GetItem) { PathValues=new Dictionary<string,long> { ["ItemNum"]=i } });
				}
			},readDirect??(_ => { })) { IsPicture=isPicture };
		}
	}
}

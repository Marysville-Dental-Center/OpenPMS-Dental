// BCBSGA-CUT (docs/specs/remove-bcbs-georgia-dialup.md; owner, 2026-11-28: "Cut it"): the BCBS Georgia dial-up path is removed.
// TerminalConnector (the modem on System.IO.Ports.SerialPort, BIN-B), its interface, the BCBSGA comm bridge code and the terminal window are
// gone. A clearinghouse whose Comm Bridge is still BCBSGA loads and saves, sends nothing and says why; EclaimsCommBridge.BCBSGA keeps its
// number, because clearinghouse.CommBridge stores it. System.IO.Ports stays referenced, for Topaz serial pads.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BINBTests {
	[TestClass]
	public class DialupTerminalRemovedTests {
		[TestMethod]
		public void CommBridgeNumbers_Stay() {
			//The enum is implicitly numbered and the clearinghouse and electid rows store the number.
			Assert.AreEqual(2,(int)EclaimsCommBridge.BCBSGA);
			Assert.AreEqual("BCBSGA",((EclaimsCommBridge)2).ToString());
			Assert.AreEqual(1,(int)EclaimsCommBridge.WebMD);
			Assert.AreEqual(3,(int)EclaimsCommBridge.Renaissance);
			Assert.AreEqual(22,(int)EclaimsCommBridge.VyneDental);
			Assert.IsNotNull(typeof(Clearinghouse).GetProperty("ModemPort"),"clearinghouse.ModemPort stays (Open Dental's column).");//a property over its field, as the lists in memory can leave it out (READS-L1)
		}

		[TestMethod]
		public void DialupFiles_AreGone() {
			string root=TestPaths.RepoRoot;
			foreach(string relative in new[] { @"OpenPmsDentalBusiness\Eclaims\TerminalConnector.cs",@"OpenPmsDentalBusiness\Eclaims\ITerminalConnector.cs",
				@"OpenPmsDentalBusiness\Eclaims\BCBSGA.cs",@"OpenPmsDentalBusiness\Eclaims\Rs232.cs",@"OpenPmsDental\Forms\FormTerminalConnection.cs",
				@"OpenPmsDental\Forms\FormTerminalConnection.designer.cs",@"OpenPmsDental\Forms\FormTerminalConnection.resx",
				@"tools\UiFit\hand\FormTerminalConnection.py" })
			{
				Assert.IsFalse(File.Exists(Path.Combine(root,relative)),"Still in the repository: "+relative);
			}
			Assert.IsFalse(TestPaths.ReadSource("OpenPmsDental","OpenPmsDental.csproj").Contains("FormTerminalConnection"));
			Assembly assembly=typeof(Clearinghouse).Assembly;
			Assert.IsNull(assembly.GetType("OpenPmsDentalBusiness.Eclaims.TerminalConnector"));
			Assert.IsNull(assembly.GetType("OpenPmsDentalBusiness.Eclaims.ITerminalConnector"));
			Assert.IsNull(assembly.GetType("OpenPmsDentalBusiness.Eclaims.BCBSGA"));
		}

		///<summary>The guard: no source file of the product projects names the terminal, its window or a serial port. FormTerminal (the
		///patient kiosk) is unrelated, so the window's name is matched as a whole word.</summary>
		[TestMethod]
		public void NoProductSource_NamesTheDialupOrASerialPort() {
			Regex regex=new Regex(@"\b(TerminalConnector|ITerminalConnector|FormTerminalConnection|SerialPort|BCBSGA\.(Launch|Retrieve))\b");
			List<string> listHits=new List<string>();
			foreach(string project in new[] { "OpenPmsDental","OpenPmsDentalBusiness","WpfControlsOD","CodeBase" }) {
				foreach(string path in TestPaths.GetFiles(Path.Combine(TestPaths.RepoRoot,project),".cs",".csproj",".resx")) {
					string[] arrayLines=File.ReadAllLines(path);
					for(int i=0;i<arrayLines.Length;i++) {
						if(regex.IsMatch(arrayLines[i])) {
							listHits.Add(path.Substring(TestPaths.RepoRoot.Length+1)+":"+(i+1));
						}
					}
				}
			}
			Assert.AreEqual(0,listHits.Count,"The dial-up path is back: "+string.Join(", ",listHits.Take(20)));
		}

		[TestMethod]
		public void SendBatch_TakesNoTerminal_AndRefusesBcbsgaFirst() {
			//PREDET-2: SendBatch has a second overload (where its messages go, and whether the program sends by itself); neither takes a terminal.
			List<MethodInfo> listMethodInfos=typeof(OpenPmsDentalBusiness.Eclaims.Eclaims).GetMethods().Where(x => x.Name=="SendBatch").ToList();
			Assert.AreEqual(2,listMethodInfos.Count);
			Assert.IsFalse(listMethodInfos.Any(x => x.GetParameters().Any(y => y.ParameterType.Name.Contains("Terminal"))),"SendBatch no longer takes a terminal.");
			string source=TestPaths.ReadSource("OpenPmsDentalBusiness","Eclaims","Eclaims.cs");
			int indexSendBatch=source.IndexOf("public static bool SendBatch(");//LEGACY-SEND: it says whether the claims went
			int indexRefuse=source.IndexOf("if(clearinghouseClin.CommBridge==EclaimsCommBridge.BCBSGA) {",indexSendBatch);
			int indexSender=source.IndexOf("x837Controller.CanMakeSender(",indexSendBatch);
			int indexBatchNumber=source.IndexOf("Clearinghouses.GetNextBatchNumber(clearinghouseClin)",indexSendBatch);
			Assert.IsTrue(indexSendBatch>0 && indexRefuse>indexSendBatch && indexRefuse<indexSender && indexSender<indexBatchNumber,
				"A BCBSGA clearinghouse is refused before the sender check, the batch number and the claim file; its claims stay unsent.");
			string refusal=source.Substring(indexRefuse,indexSender-indexRefuse);
			//PREDET-2: the refusal goes to actionShow, which Send Claims' overload makes a message box.
			StringAssert.Contains(refusal,"actionShow(Lans.g(\"Eclaims\",\"The claims were not sent.\")+\"\\r\\n\"+Lans.g(\"Eclaims\",BCBSGA_NOT_AVAILABLE_MESSAGE));");
			StringAssert.Contains(source,"x => MessageBox.Show(x),false,claimLaunchReport);");
			StringAssert.Contains(refusal,"return false;");//PREDET-2: SendBatch tells its caller whether the batch went
			Assert.IsFalse(source.Contains("BCBSGA.Launch"));
			StringAssert.Contains(OpenPmsDentalBusiness.Eclaims.Eclaims.BCBSGA_NOT_AVAILABLE_MESSAGE,"was removed from Open PMS - Dental.");
			StringAssert.Contains(OpenPmsDentalBusiness.Eclaims.Eclaims.BCBSGA_NOT_AVAILABLE_MESSAGE,"Choose another Comm Bridge");
			foreach(string relative in new[] { @"OpenPmsDental\Forms\FormClaimEdit.cs",@"OpenPmsDental\Logic\ClaimL.cs" }) {
				string caller=TestPaths.ReadSource(relative);
				StringAssert.Matches(caller,new System.Text.RegularExpressions.Regex(@"FormClaimPrint\.FillRenaissance(,claimLaunchReport)?\);//this also calls SetClaimSentOrPrinted"),relative);
			}
		}

		[TestMethod]
		public void ReportRetrieval_DoesNotDial_AndIsQuietWhenAutomatic() {
			string source=TestPaths.ReadSource("OpenPmsDentalBusiness","Data Interface","Clearinghouses.cs");
			Assert.IsFalse(source.Contains("BCBSGA.Retrieve") || source.Contains("new TerminalConnector()"));
			//RetrieveReports: Get Reports gives the message, the automatic mode returns nothing (Claim Reports shows any message).
			int indexRetrieve=source.IndexOf("private static string RetrieveReports(");
			int indexBranch=source.IndexOf("else if(clearinghouseClin.CommBridge==EclaimsCommBridge.BCBSGA) {",indexRetrieve);
			Assert.IsTrue(indexRetrieve>0 && indexBranch>indexRetrieve);
			string branch=source.Substring(indexBranch,source.IndexOf("else if(",indexBranch+10)-indexBranch);
			int indexQuiet=branch.IndexOf("if(isAutomaticMode) {");
			int indexMessage=branch.IndexOf("Eclaims.Eclaims.BCBSGA_NOT_AVAILABLE_MESSAGE");
			Assert.IsTrue(indexQuiet>0 && indexMessage>indexQuiet,"automatic first, then the message");
			StringAssert.Contains(branch.Substring(indexQuiet,indexMessage-indexQuiet),"return \"\";");
			//The automatic helper's BCBSGA branch only dialed: it does nothing now.
			int indexHelper=source.IndexOf("private static void RetrieveReportsAutomaticHelper(");
			int indexHelperBranch=source.IndexOf("else if(clearinghouseHq.CommBridge==EclaimsCommBridge.BCBSGA) {",indexHelper);
			Assert.IsTrue(indexHelper>0 && indexHelperBranch>indexHelper);
			string helperBranch=source.Substring(indexHelperBranch,source.IndexOf("else if(",indexHelperBranch+10)-indexHelperBranch);
			Assert.IsFalse(helperBranch.Contains("("+"clearinghouseClin"),"The automatic branch calls nothing.");
		}

		[TestMethod]
		public void ClearinghouseWindow_SaysTheDialupIsRemoved() {
			string source=TestPaths.ReadSource("OpenPmsDental","Forms","FormClearinghouseEdit.cs");
			int indexHandler=source.IndexOf("private void comboCommBridge_SelectionChangeCommitted(");
			int indexMessage=source.IndexOf("OpenPmsDentalBusiness.Eclaims.Eclaims.BCBSGA_NOT_AVAILABLE_MESSAGE",indexHandler);
			Assert.IsTrue(indexHandler>0 && indexMessage>indexHandler && indexMessage<source.IndexOf("FillListBoxEraBehavior();",indexHandler));
			//The list keeps every name, by value (CH-API: OpenPmsApi is 111, so positions are not the stored numbers), OpenPMS API first
			//(GetCommBridgeOrder, which ClearinghouseApiTests holds to every name of the enum).
			StringAssert.Contains(source,"foreach(EclaimsCommBridge commBridge in OpenPmsApiClearinghouse.GetCommBridgeOrder()) {");
			StringAssert.Contains(source,"comboCommBridge.SetSelectedEnum(ClearinghouseCur.CommBridge);");
			Assert.IsFalse(source.Contains("(EclaimsCommBridge)comboCommBridge.SelectedIndex"),"The selection is read by value.");
		}

		[TestMethod]
		public void SystemIoPorts_StaysForTopaz() {
			string project=TestPaths.ReadSource("OpenPmsDentalBusiness","OpenPmsDentalBusiness.csproj");
			StringAssert.Contains(project,"<PackageReference Include=\"System.IO.Ports\" />","Topaz serial pads need System.IO.Ports in the program folder.");
			int indexReference=project.IndexOf("<PackageReference Include=\"System.IO.Ports\" />");
			string before=project.Substring(Math.Max(0,indexReference-500),Math.Min(500,indexReference));
			StringAssert.Contains(before,"Topaz");
			Assert.IsFalse(before.Contains("TerminalConnector"));
			StringAssert.Contains(TestPaths.ReadSource("Directory.Packages.props"),"<PackageVersion Include=\"System.IO.Ports\"");
		}
	}
}

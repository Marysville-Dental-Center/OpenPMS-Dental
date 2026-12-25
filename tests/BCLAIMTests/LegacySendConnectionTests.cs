// LEGACY-SEND, slice LS-0 (docs/port-notes/LEGACY-LS0.md): the program's own claim connections. A send takes only its own batch's file along; a failure
// before the hand-over is "not sent" and leaves no file that could go later; a failure after it is "not known", never "not sent" and never "sent"; and a
// report is never lost because another one failed. No database and no network: folders of this run and stand-ins (LegacySendKit). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using Shared.Tests;
using Task=System.Threading.Tasks.Task;

namespace BCLAIMTests {
	[TestClass]
	public class LegacySendConnectionTests {
		private LegacySendKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			_kit=new LegacySendKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			SoapCaller.HttpHandlerForTests=null;
			_kit.Dispose();
		}

		#region The export folder
		[TestMethod]
		public void SetAsideEarlier_OnlyOldClaimFiles_KeptUnderAFreeName() {
			_kit.WriteBatch(6,"old six",60);
			_kit.WriteBatch(6,"older six",600,_kit.NotSentPath);
			_kit.WriteBatch(7,"own",60);
			_kit.WriteBatch(8,"another computer's",1);
			File.WriteAllText(Path.Combine(_kit.ExportPath,"readme.txt"),"not ours");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			List<string> listLeft=ClaimExportFolder.SetAsideEarlier(_kit.ExportPath,"claims7.txt",false,claimLaunchReport,DateTime.Now);
			CollectionAssert.AreEqual(new[] { "claims8.txt" },listLeft,"Written a minute ago: another computer is sending it.");
			CollectionAssert.AreEqual(new[] { "claims7.txt","claims8.txt","readme.txt" },LegacySendKit.GetNames(_kit.ExportPath));
			CollectionAssert.AreEqual(new[] { "claims6.txt","claims6_2.txt" },LegacySendKit.GetNames(_kit.NotSentPath));
			Assert.AreEqual("older six",File.ReadAllText(Path.Combine(_kit.NotSentPath,"claims6.txt")),"Nothing set aside before is overwritten.");
			StringAssert.Contains(claimLaunchReport.Notice,"claims6.txt");
			StringAssert.Contains(claimLaunchReport.Notice,_kit.NotSentPath);
		}

		[TestMethod]
		public void IsNotReached_OnlyWhatTheReceiverCannotHave() {
			foreach(WebExceptionStatus status in new[] { WebExceptionStatus.NameResolutionFailure,WebExceptionStatus.ConnectFailure,WebExceptionStatus.TrustFailure }) {
				Assert.IsTrue(ClaimHandOver.IsNotReached(new WebException("x",status)),status.ToString());
			}
			foreach(WebExceptionStatus status in new[] { WebExceptionStatus.Timeout,WebExceptionStatus.ReceiveFailure,WebExceptionStatus.ConnectionClosed,
				WebExceptionStatus.ProtocolError,WebExceptionStatus.UnknownError })
			{
				Assert.IsFalse(ClaimHandOver.IsNotReached(new WebException("x",status)),status.ToString());
			}
			Assert.IsTrue(ClaimHandOver.IsNotReached(new WebException("x",new HttpRequestException(HttpRequestError.ConnectionError,"x"))));
			Assert.IsFalse(ClaimHandOver.IsNotReached(new WebException("x",new HttpRequestException(HttpRequestError.ResponseEnded,"x"))));
			Assert.IsFalse(ClaimHandOver.IsNotReached(new IOException("x")));
		}
		#endregion The export folder

		#region MercuryDE and Denti-Cal
		private const string MERCURY_IN="/Testing/In/837D/";
		private const string MERCURY_OUT="/Testing/Out/997/";
		private const string DENTICAL_IN="/dcaprod_synlogin_in/";
		private const string DENTICAL_OUT="/dcaprod_synlogin_out/";

		private bool Launch(EclaimsCommBridge eclaimsCommBridge,FakeSftp fakeSftp,int batchNum,ClaimLaunchReport claimLaunchReport) {
			ClaimHandOver.FuncSftpForTests=(host,port) => fakeSftp;
			Clearinghouse clearinghouse=_kit.NewClearinghouse(eclaimsCommBridge);
			return IsSent(eclaimsCommBridge==EclaimsCommBridge.MercuryDE ? MercuryDE.Launch(clearinghouse,batchNum,claimLaunchReport:claimLaunchReport)
				: DentiCal.Launch(clearinghouse,batchNum,claimLaunchReport:claimLaunchReport),claimLaunchReport);
		}

		///<summary>LS-4: every connection answers with one of three results, and it is the one the report says.</summary>
		private bool IsSent(ClaimLaunchResult claimLaunchResult,ClaimLaunchReport claimLaunchReport) {
			Assert.AreEqual(claimLaunchReport.IsUnconfirmed ? ClaimSendOutcome.NotKnown : claimLaunchResult.IsSent ? ClaimSendOutcome.Sent : ClaimSendOutcome.NotSent,claimLaunchResult.Outcome);
			_reason=claimLaunchResult.Reason;
			return claimLaunchResult.IsSent;
		}

		private string _reason="";

		///<summary>Bug 1: a failed batch's file stayed in the folder, its claims stayed Waiting to Send, and the next send uploaded both files.</summary>
		[TestMethod]
		[DataRow(EclaimsCommBridge.MercuryDE,MERCURY_IN)]
		[DataRow(EclaimsCommBridge.DentiCal,DENTICAL_IN)]
		public void Sftp_AFailedBatchNeverGoesWithTheNextOne(EclaimsCommBridge eclaimsCommBridge,string folderIn) {
			FakeSftp fakeSftp=new FakeSftp { ActionBefore=(step,path) => {
				if(step=="connect") {
					throw new IOException("No route to the synthetic host.");
				}
			} };
			_kit.WriteBatch(7,"claim A");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(Launch(eclaimsCommBridge,fakeSftp,7,claimLaunchReport));
			Assert.IsFalse(claimLaunchReport.IsUnconfirmed,"Never connected: the claims are simply not sent.");
			CollectionAssert.AreEqual(new string[0],LegacySendKit.GetNames(_kit.ExportPath),"Its file is gone, so nothing sends it later.");
			//Sent again with a new batch.
			fakeSftp.ActionBefore=null;
			_kit.WriteBatch(8,"claim A again");
			Assert.IsTrue(Launch(eclaimsCommBridge,fakeSftp,8,new ClaimLaunchReport()));
			CollectionAssert.AreEqual(new[] { "claim A again" },fakeSftp.GetTexts(folderIn),"Once.");
			CollectionAssert.AreEqual(new string[0],LegacySendKit.GetNames(_kit.ExportPath));
		}

		///<summary>Bug 1: files an earlier release (or a stop) left behind.</summary>
		[TestMethod]
		[DataRow(EclaimsCommBridge.MercuryDE,MERCURY_IN)]
		[DataRow(EclaimsCommBridge.DentiCal,DENTICAL_IN)]
		public void Sftp_ALeftoverFileIsMovedAside_NotSent(EclaimsCommBridge eclaimsCommBridge,string folderIn) {
			FakeSftp fakeSftp=new FakeSftp();
			_kit.WriteBatch(6,"claim of last week",60*24*7);
			_kit.WriteBatch(7,"claim B");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsTrue(Launch(eclaimsCommBridge,fakeSftp,7,claimLaunchReport));
			CollectionAssert.AreEqual(new[] { "claim B" },fakeSftp.GetTexts(folderIn));
			CollectionAssert.AreEqual(new[] { "claims6.txt" },LegacySendKit.GetNames(_kit.NotSentPath));
			StringAssert.Contains(claimLaunchReport.Notice,"claims6.txt");
		}

		[TestMethod]
		[DataRow(EclaimsCommBridge.MercuryDE,MERCURY_IN)]
		[DataRow(EclaimsCommBridge.DentiCal,DENTICAL_IN)]
		public void Sftp_FailuresOnBothSidesOfTheHandOver(EclaimsCommBridge eclaimsCommBridge,string folderIn) {
			//The upload to the temporary name fails: the server takes nothing from there.
			_kit.WriteBatch(7,"claim C");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(Launch(eclaimsCommBridge,new FakeSftp { ActionAfter=(step,path) => ThrowAt(step,"upload") },7,claimLaunchReport));
			Assert.IsFalse(claimLaunchReport.IsUnconfirmed);
			//The rename was done and its answer lost.
			_kit.WriteBatch(8,"claim C");
			claimLaunchReport=new ClaimLaunchReport();
			FakeSftp fakeSftp=new FakeSftp { ActionAfter=(step,path) => ThrowAt(step,"rename") };
			Assert.IsFalse(Launch(eclaimsCommBridge,fakeSftp,8,claimLaunchReport));
			Assert.IsTrue(claimLaunchReport.IsUnconfirmed,"The server has it, and the program cannot know.");
			Assert.AreEqual(1,fakeSftp.GetTexts(folderIn).Count);
			CollectionAssert.AreEqual(new string[0],LegacySendKit.GetNames(_kit.ExportPath));
			//The batch's file is not there (Use Claim Export Path off): nothing was uploaded and the claims were marked sent.
			claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(Launch(eclaimsCommBridge,new FakeSftp(),9,claimLaunchReport));
			Assert.IsFalse(claimLaunchReport.IsUnconfirmed);
		}

		private static void ThrowAt(string step,string stepFails) {
			if(step==stepFails) {
				throw new IOException("The connection was lost.");
			}
		}

		///<summary>Bug 10: a report whose download failed was moved to the server's archive all the same, so it was never fetched.</summary>
		[TestMethod]
		public void Mercury_AReportThatFailsToDownload_StaysForTheNextTime() {
			FakeSftp fakeSftp=new FakeSftp { ActionBefore=(step,path) => {
				if(step=="download" && path.EndsWith("one.txt",StringComparison.Ordinal)) {
					throw new IOException("Cut off.");
				}
			} };
			fakeSftp.DictFiles[MERCURY_OUT+"one.txt"]=Encoding.ASCII.GetBytes("report one");
			fakeSftp.DictFiles[MERCURY_OUT+"two.txt"]=Encoding.ASCII.GetBytes("report two");
			Assert.IsFalse(Launch(EclaimsCommBridge.MercuryDE,fakeSftp,0,new ClaimLaunchReport()));
			CollectionAssert.AreEqual(new[] { "report one" },fakeSftp.GetTexts(MERCURY_OUT));
			CollectionAssert.AreEqual(new[] { "report two" },fakeSftp.GetTexts(MERCURY_OUT+"Archive/"));
			fakeSftp.ActionBefore=null;
			Assert.IsTrue(Launch(EclaimsCommBridge.MercuryDE,fakeSftp,0,new ClaimLaunchReport()));
			CollectionAssert.AreEqual(new[] { "one.txt","two.txt" },LegacySendKit.GetNames(_kit.ResponsePath));
			Assert.AreEqual(0,fakeSftp.GetTexts(MERCURY_OUT).Count);
		}

		///<summary>After one failed download Denti-Cal's later reports were fetched but left on the server, so they were imported a second time.</summary>
		[TestMethod]
		public void DentiCal_OnlyTheReportThatFailed_StaysOnTheServer() {
			FakeSftp fakeSftp=new FakeSftp { ActionBefore=(step,path) => {
				if(step=="download" && path.EndsWith("one.txt",StringComparison.Ordinal)) {
					throw new IOException("Cut off.");
				}
			} };
			fakeSftp.DictFiles[DENTICAL_OUT+"one.txt"]=Encoding.ASCII.GetBytes("report one");
			fakeSftp.DictFiles[DENTICAL_OUT+"two.txt"]=Encoding.ASCII.GetBytes("report two");
			Assert.IsFalse(Launch(EclaimsCommBridge.DentiCal,fakeSftp,0,new ClaimLaunchReport()));
			CollectionAssert.AreEqual(new[] { "report one" },fakeSftp.GetTexts(DENTICAL_OUT));
			CollectionAssert.AreEqual(new[] { "two.txt" },LegacySendKit.GetNames(_kit.ResponsePath));
		}
		#endregion MercuryDE and Denti-Cal

		#region WebMD
		private bool LaunchWebMD(int batchNum,Func<int> funcRun,ClaimLaunchReport claimLaunchReport) {
			Clearinghouse clearinghouse=_kit.NewClearinghouse(EclaimsCommBridge.WebMD);
			clearinghouse.ClientProgram=Path.Combine(_kit.Folder,"synthetic client.exe");
			File.WriteAllText(clearinghouse.ClientProgram,"never started");
			WebMD.FuncRunForTests=x => {
				StringAssert.StartsWith(x.Arguments,"\""+_kit.ExportPath+"\\*.*\" \""+_kit.ResponsePath+"\" 316 synlogin ","The arguments are as they always were.");
				return funcRun();
			};
			return IsSent(WebMD.Launch(clearinghouse,batchNum,claimLaunchReport:claimLaunchReport),claimLaunchReport);
		}

		///<summary>Bug 3: the exit code was never read.</summary>
		[TestMethod]
		public void WebMD_AnExitCodeOtherThanZero_IsNotKnown_AndNothingStaysToGoLater() {
			_kit.WriteBatch(7,"claim D");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(LaunchWebMD(7,() => 3,claimLaunchReport));
			Assert.IsTrue(claimLaunchReport.IsUnconfirmed);
			StringAssert.Contains(_reason,"ended with the code 3");
			CollectionAssert.AreEqual(new string[0],LegacySendKit.GetNames(_kit.ExportPath));
			//It ends well.
			_kit.WriteBatch(8,"claim D");
			claimLaunchReport=new ClaimLaunchReport();
			Assert.IsTrue(LaunchWebMD(8,() => 0,claimLaunchReport));
			Assert.IsFalse(claimLaunchReport.IsUnconfirmed);
			CollectionAssert.AreEqual(new string[0],LegacySendKit.GetNames(_kit.ExportPath));
		}

		///<summary>Bug 3: an error while cleaning up after the upload said "Error sending", and the claims were sent again.</summary>
		[TestMethod]
		public void WebMD_AnErrorAfterAGoodEnd_LeavesTheBatchSent() {
			_kit.WriteBatch(7,"claim E");
			File.WriteAllText(Path.Combine(_kit.ResponsePath,"mail.dat"),"a new report");
			File.WriteAllText(Path.Combine(_kit.ResponsePath,"mail.dat.txt"),"an old one of that name, so the rename fails");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsTrue(LaunchWebMD(7,() => 0,claimLaunchReport));
			Assert.IsFalse(claimLaunchReport.IsUnconfirmed);
		}

		///<summary>Bug 1's rule: its program takes every file of the folder, for a retrieval too.</summary>
		[TestMethod]
		public void WebMD_FindsOnlyItsOwnBatchInTheFolder() {
			_kit.WriteBatch(6,"claim of yesterday",60*24);
			_kit.WriteBatch(7,"claim F");
			List<string> listSeen=new List<string>();
			Assert.IsTrue(LaunchWebMD(7,() => {
				listSeen=LegacySendKit.GetNames(_kit.ExportPath);
				return 0;
			},new ClaimLaunchReport()));
			CollectionAssert.AreEqual(new[] { "claims7.txt" },listSeen);
			//A retrieval sends nothing.
			_kit.WriteBatch(9,"claim of yesterday",60*24);
			Assert.IsTrue(LaunchWebMD(0,() => {
				listSeen=LegacySendKit.GetNames(_kit.ExportPath);
				return 1;
			},new ClaimLaunchReport()));
			CollectionAssert.AreEqual(new string[0],listSeen);
			//Another computer is sending: its batch would go twice, so nothing is started.
			_kit.WriteBatch(10,"another computer's");
			_kit.WriteBatch(11,"claim G");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(LaunchWebMD(11,() => throw new AssertFailedException("started"),claimLaunchReport));
			StringAssert.Contains(_reason,"claims10.txt");
			CollectionAssert.AreEqual(new[] { "claims10.txt" },LegacySendKit.GetNames(_kit.ExportPath));
			Assert.IsTrue(claimLaunchReport.IsUnconfirmed,"Its program does not hold the folder (an older version), so it may have taken this batch's file too.");
			//The file is gone before it was uploaded: somebody took it.
			File.Delete(Path.Combine(_kit.ExportPath,"claims10.txt"));
			claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(LaunchWebMD(12,() => throw new AssertFailedException("started"),claimLaunchReport));
			Assert.IsTrue(claimLaunchReport.IsUnconfirmed);
		}

		private Clearinghouse NewWebMD() {
			Clearinghouse clearinghouse=_kit.NewClearinghouse(EclaimsCommBridge.WebMD);
			clearinghouse.ClientProgram=Path.Combine(_kit.Folder,"synthetic client.exe");
			File.WriteAllText(clearinghouse.ClientProgram,"never started");
			return clearinghouse;
		}

		///<summary>Two computers with one export folder: from before the first one's file is written until its upload ended, the second writes nothing there and uploads nothing.</summary>
		[TestMethod]
		public void WebMD_TwoComputers_OneFolder_NeverSendEachOthersFiles() {
			Clearinghouse clearinghouse=NewWebMD();
			ClaimLaunchReport claimLaunchReport1=new ClaimLaunchReport();
			ClaimLaunchReport claimLaunchReport2=new ClaimLaunchReport();
			Assert.IsTrue(WebMD.TakeFolder(clearinghouse,claimLaunchReport1,out string errorMessage));
			Assert.IsFalse(WebMD.TakeFolder(clearinghouse,claimLaunchReport2,out errorMessage),"Before its file is there, too.");
			StringAssert.StartsWith(errorMessage,"Another computer is sending claims");
			_kit.WriteBatch(7,"claim H");
			List<string> listSeen=new List<string>();
			WebMD.FuncRunForTests=x => {
				Assert.IsFalse(WebMD.TakeFolder(clearinghouse,claimLaunchReport2,out string errorMessageMeanwhile));
				WebMD.FuncRunForTests=y => throw new AssertFailedException("A retrieval would have sent the batch again.");
				Assert.IsFalse(IsSent(WebMD.Launch(clearinghouse,0,claimLaunchReport:claimLaunchReport2),claimLaunchReport2));
				listSeen=LegacySendKit.GetNames(_kit.ExportPath);
				return 0;
			};
			Assert.IsTrue(IsSent(WebMD.Launch(clearinghouse,7,claimLaunchReport:claimLaunchReport1),claimLaunchReport1));
			CollectionAssert.AreEqual(new[] { "claims7.txt" },listSeen);
			//The first is done: the second may.
			Assert.IsTrue(WebMD.TakeFolder(clearinghouse,claimLaunchReport2,out errorMessage));
			claimLaunchReport2.ReleaseFolder();
			//Another batch's file that is there already: refused before anything is written, so certainly not sent.
			_kit.WriteBatch(8,"an older version's");
			Assert.IsFalse(WebMD.TakeFolder(clearinghouse,claimLaunchReport2,out errorMessage));
			StringAssert.Contains(errorMessage,"claims8.txt");
			Assert.IsFalse(claimLaunchReport2.IsUnconfirmed);
			claimLaunchReport2.ReleaseFolder();
		}
		#endregion WebMD

		#region EDS and Emdeon Medical
		///<summary>An answer that was lost or cannot be read said "Error sending", and the claims were sent again.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Eds_WhatTheAnswerSays(bool isMedical) {
			Clearinghouse clearinghouse=_kit.NewClearinghouse(isMedical ? EclaimsCommBridge.EdsMedical : EclaimsCommBridge.EDS);
			string sent="";
			(bool isSent,bool isUnconfirmed) Send(Func<string> funcAnswer) {
				ClaimHandOver.FuncPostForTests=(url,contentType,arrayBytes) => {
					Assert.AreEqual("https://web2.edsedi.com/eds/Transmit_Request",url);
					Assert.AreEqual("text/xml",contentType);
					sent=Encoding.ASCII.GetString(arrayBytes);
					return funcAnswer();
				};
				ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
				bool isSent=IsSent(isMedical ? EdsMedical.Launch(clearinghouse,"ISA*SYNTHETIC~\r\nIEA~",claimLaunchReport:claimLaunchReport)
					: EDS.Launch(clearinghouse,"ISA*SYNTHETIC~\r\nIEA~",claimLaunchReport:claimLaunchReport),claimLaunchReport);
				return (isSent,claimLaunchReport.IsUnconfirmed);
			}
			Assert.AreEqual((true,false),Send(() => "<content><body>ok</body></content>"));
			StringAssert.Contains(sent,"<data><![CDATA[ISA*SYNTHETIC~IEA~]]></data>");
			Assert.AreEqual((false,false),Send(() => "<content><error><code>12</code><description>Synthetic refusal</description></error></content>"));
			StringAssert.Contains(_reason,"12 - Synthetic refusal");
			Assert.AreEqual((false,false),Send(() => throw new WebException("no such host",WebExceptionStatus.NameResolutionFailure)));
			Assert.AreEqual((false,true),Send(() => throw new WebException("timed out",WebExceptionStatus.Timeout)));
			Assert.AreEqual((false,true),Send(() => "<html>gateway error"));
		}

		private class FakeHandler:HttpMessageHandler {
			public Func<HttpResponseMessage> FuncAnswer=() => throw new HttpRequestException("Test: no answer.");

			protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				return Task.FromResult(FuncAnswer());
			}
		}

		[TestMethod]
		public void EmdeonMedical_WhatTheAnswerSays() {
			FakeHandler fakeHandler=new FakeHandler();
			SoapCaller.HttpHandlerForTests=fakeHandler;
			(bool isSent,bool isUnconfirmed) Send(Func<HttpResponseMessage> funcAnswer) {
				fakeHandler.FuncAnswer=funcAnswer;
				_kit.WriteBatch(7,"claim H");
				ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
				bool isSent=IsSent(EmdeonMedical.Launch(_kit.NewClearinghouse(EclaimsCommBridge.EmdeonMedical),7,EnumClaimMedType.Medical,claimLaunchReport:claimLaunchReport),
					claimLaunchReport);
				CollectionAssert.AreEqual(new string[0],LegacySendKit.GetNames(_kit.ExportPath));
				return (isSent,claimLaunchReport.IsUnconfirmed);
			}
			HttpResponseMessage Answer(int errorCode) => new HttpResponseMessage(HttpStatusCode.OK) { Content=new StringContent(
				"<soap:Envelope xmlns:soap=\"http://schemas.xmlsoap.org/soap/envelope/\"><soap:Body><PutFileExtResponse xmlns=\""+ItsSoapClient.Namespace+"\">"
				+"<PutFileExtResult><ErrorCode>"+errorCode+"</ErrorCode><Response>Synthetic</Response></PutFileExtResult></PutFileExtResponse></soap:Body></soap:Envelope>",
				Encoding.UTF8,"text/xml") };
			Assert.AreEqual((true,false),Send(() => Answer(0)),_reason);
			Assert.AreEqual((false,false),Send(() => Answer(5)));
			Assert.AreEqual((false,false),Send(() => throw new HttpRequestException(HttpRequestError.ConnectionError,"refused")));
			Assert.AreEqual((false,true),Send(() => throw new HttpRequestException(HttpRequestError.ResponseEnded,"cut off")));
			Assert.AreEqual((false,true),Send(() => throw new TaskCanceledException("timed out")));
		}
		#endregion EDS and Emdeon Medical

		#region Files for a client program
		///<summary>Lantek and Vyne Dental: their program did not start, the claims stayed Waiting to Send and the file stayed for the program's next start.</summary>
		[TestMethod]
		public void ClientProgramThatDoesNotStart_LeavesNoFileBehind() {
			foreach(EclaimsCommBridge eclaimsCommBridge in new[] { EclaimsCommBridge.Lantek,EclaimsCommBridge.VyneDental }) {
				_kit.WriteBatch(7,"claim I");
				Clearinghouse clearinghouse=_kit.NewClearinghouse(eclaimsCommBridge);
				clearinghouse.ClientProgram=Path.Combine(_kit.Folder,"missing.exe");//Windows refuses to start it, without a window
				ClaimLaunchResult Launch7() => eclaimsCommBridge==EclaimsCommBridge.Lantek ? Lantek.Launch(clearinghouse,7) : VyneDental.Launch(clearinghouse,7);
				Assert.AreEqual(ClaimSendOutcome.NotSent,Launch7().Outcome);
				CollectionAssert.AreEqual(new string[0],LegacySendKit.GetNames(_kit.ExportPath),eclaimsCommBridge.ToString());
				//Bug 37: it was running already and took the file. "Error sending" was said, and the claims were sent again.
				Assert.AreEqual(ClaimSendOutcome.NotKnown,Launch7().Outcome,eclaimsCommBridge.ToString());
				clearinghouse.IsClaimExportAllowed=false;//no file was ever written
				Assert.AreEqual(ClaimSendOutcome.NotSent,Launch7().Outcome,eclaimsCommBridge.ToString());
			}
		}

		///<summary>These count as sent once their file is there, whether their program starts or not, as before.</summary>
		[TestMethod]
		public void ClientProgramThatDoesNotStart_TheFileIsThere_CountsAsSent() {
			Clearinghouse clearinghouse=_kit.NewClearinghouse(EclaimsCommBridge.RECS);
			clearinghouse.ClientProgram=Path.Combine(_kit.Folder,"missing.exe");
			foreach(ClaimLaunchResult claimLaunchResult in new[] { RECS.Launch(clearinghouse,7),Inmediata.Launch(clearinghouse,7),AOS.Launch(clearinghouse,7),ClaimX.Launch(clearinghouse,7) }) {
				Assert.AreEqual((ClaimSendOutcome.Sent,ClaimHandedOver.FileWritten),(claimLaunchResult.Outcome,claimLaunchResult.HandedOver));
				Assert.AreNotEqual("",claimLaunchResult.Reason);
			}
			Assert.AreEqual(ClaimHandedOver.FileWritten,NHS.Launch(clearinghouse,7).HandedOver);
		}

		///<summary>Bug 9: a claim whose file could not be saved showed a message and counted as sent.</summary>
		[TestMethod]
		public void Renaissance_AFileThatCannotBeSaved_IsNotSent() {
			Clearinghouse clearinghouse=_kit.NewClearinghouse(EclaimsCommBridge.Renaissance);
			clearinghouse.Eformat=ElectronicClaimFormat.Renaissance;
			clearinghouse.ExportPath=_kit.ExportPath+"\\";
			List<ClaimSendQueueItem> listClaimSendQueueItems=new List<ClaimSendQueueItem> { new ClaimSendQueueItem { ClaimNum=1 },new ClaimSendQueueItem { ClaimNum=2 } };
			string[][] Fill(long claimNum,long patNum,List<ClaimFormItem> listItems) => new[] { new[] { "","claim "+claimNum } };
			Assert.AreEqual("Sent",Renaissance.SendBatch(clearinghouse,listClaimSendQueueItems,7,new FieldNamesStub(),Fill,new ClaimLaunchReport(),out string errorMessage));
			CollectionAssert.AreEqual(new[] { "C007C001.rss","C007C002.rss" },LegacySendKit.GetNames(_kit.ExportPath));
			Assert.AreEqual("001:claim 1\r\n",File.ReadAllText(Path.Combine(_kit.ExportPath,"C007C001.rss")));
			//The second claim's file cannot be written: the first one's is taken back, so neither goes without the program saying so.
			string[][] FillFailing(long claimNum,long patNum,List<ClaimFormItem> listItems) {
				if(claimNum==2) {
					clearinghouse.ExportPath=Path.Combine(_kit.Folder,"gone")+"\\";
				}
				return Fill(claimNum,patNum,listItems);
			}
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.AreEqual("",Renaissance.SendBatch(clearinghouse,listClaimSendQueueItems,8,new FieldNamesStub(),FillFailing,claimLaunchReport,out errorMessage));
			Assert.IsFalse(claimLaunchReport.IsUnconfirmed);
			StringAssert.Contains(errorMessage,"is invalid");
			CollectionAssert.AreEqual(new[] { "C007C001.rss","C007C002.rss" },LegacySendKit.GetNames(_kit.ExportPath));
			//Renaissance's program had taken the first one already.
			clearinghouse.ExportPath=_kit.ExportPath+"\\";
			string[][] FillTaken(long claimNum,long patNum,List<ClaimFormItem> listItems) {
				if(claimNum==2) {
					File.Delete(Path.Combine(_kit.ExportPath,"C009C001.rss"));
				}
				return FillFailing(claimNum,patNum,listItems);
			}
			claimLaunchReport=new ClaimLaunchReport();
			Assert.AreEqual("",Renaissance.SendBatch(clearinghouse,listClaimSendQueueItems,9,new FieldNamesStub(),FillTaken,claimLaunchReport,out errorMessage));
			Assert.IsTrue(claimLaunchReport.IsUnconfirmed);
			Assert.AreEqual((ClaimSendOutcome.NotKnown,ClaimSendOutcome.NotSent),(claimLaunchReport.DictOutcomes[1],claimLaunchReport.DictOutcomes[2]),"LS-4: by claim.");
		}

		///<summary>The files of a batch that failed half way are taken back: one was taken by Renaissance's program already, one is open there at this moment. Both may go; the others did not.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Renaissance_OneFileTaken_AnotherLocked_AreBothNotKnown(bool isApiKeeping) {
			Clearinghouse clearinghouse=_kit.NewClearinghouse(EclaimsCommBridge.Renaissance);
			clearinghouse.Eformat=ElectronicClaimFormat.Renaissance;
			clearinghouse.ExportPath=_kit.ExportPath+"\\";
			clearinghouse.HqClearinghouseNum=3;
			FileStream? fileStream=null;
			string[][] Fill(long claimNum,long patNum,List<ClaimFormItem> listItems) {
				if(claimNum==4) {
					File.Delete(Path.Combine(_kit.ExportPath,"C041C001.rss"));
					fileStream=new FileStream(Path.Combine(_kit.ExportPath,"C041C002.rss"),FileMode.Open,FileAccess.Read,FileShare.Read);
					clearinghouse.ExportPath=Path.Combine(_kit.Folder,"gone")+"\\";
				}
				return new[] { new[] { "","claim "+claimNum } };
			}
			List<ClaimSendQueueItem> listClaimSendQueueItems=new long[] { 1,2,3,4 }.Select(x => new ClaimSendQueueItem { ClaimNum=x,ClaimStatus="W" }).ToList();
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			if(isApiKeeping) {
				FakeLegacySendApi fakeLegacySendApi=new FakeLegacySendApi(TimeProvider.System);
				LegacySendJournal legacySendJournal=new LegacySendJournal(Path.Combine(_kit.Folder,"ClaimSends"),"api.example.com:8443",TimeProvider.System,x => { });
				Assert.IsFalse(new LegacySender(fakeLegacySendApi,legacySendJournal,new LegacyConnectionBatch(clearinghouse,listClaimSendQueueItems,EnumClaimMedType.Dental,new FieldNamesStub(),Fill,true),
					TimeProvider.System,clearinghouse,listClaimSendQueueItems,claimLaunchReport,x => { },"WORKSTATION-1",7).Run());
				CollectionAssert.AreEqual(new[] { "Unknown","Unknown","NotSent","NotSent" },fakeLegacySendApi.ListSends.Single().Answer.Claims.Select(x => x.State).ToList());
			}
			else {
				Assert.AreEqual("",Renaissance.SendBatch(clearinghouse,listClaimSendQueueItems,41,new FieldNamesStub(),Fill,claimLaunchReport,out string errorMessage));
			}
			fileStream!.Dispose();
			Assert.IsTrue(claimLaunchReport.IsUnconfirmed);
			CollectionAssert.AreEqual(new[] { ClaimSendOutcome.NotKnown,ClaimSendOutcome.NotKnown,ClaimSendOutcome.NotSent,ClaimSendOutcome.NotSent },
				new long[] { 1,2,3,4 }.Select(x => claimLaunchReport.DictOutcomes[x]).ToList());
			StringAssert.Contains(claimLaunchReport.Notice,"C041C002.rss");
			CollectionAssert.AreEqual(new[] { "C041C002.rss" },LegacySendKit.GetNames(_kit.ExportPath));
		}
		#endregion Files for a client program
	}

	///<summary>The claim form window's list of field names, empty.</summary>
	public class FieldNamesStub:IFormClaimFormItemEdit {
		public string[] FieldNames { get; set; }=new string[0];

		public void FillFieldNames() {
		}
	}
}

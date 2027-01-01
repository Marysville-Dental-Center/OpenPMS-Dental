// PUBLIC-INSTALL (docs/specs/public-install.md, section 4): OpenPmsDental.exe /check-start: what it answers, and the program itself, started as a script starts it, with nothing handed in.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class StartCheckTests {
		///<summary>No certificate has it.</summary>
		private const string THUMBPRINT="00112233445566778899AABBCCDDEEFF00112233";
		private string _folder="";

		[TestInitialize]
		public void SetUp() {
			_folder=Path.Combine(Path.GetTempPath(),"opms-start-check-"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void CleanUp() {
			Directory.Delete(_folder,recursive:true);
		}

		[TestMethod]
		public void EachOutcome_HasItsExitCode_AndItsLine() {
			string path=Path.Combine(_folder,"answer.txt");
			foreach((StartOutcome startOutcome,int exitCode) in new[] { (StartOutcome.GoOn,0),(StartOutcome.Update,0),(StartOutcome.NoAddress,2),(StartOutcome.NoAnswer,3),(StartOutcome.Wait,4),(StartOutcome.Refused,5) }) {
				File.Delete(path);
				Assert.AreEqual(exitCode,StartCheck.Run(new[] { StartCheck.SWITCH,"/log="+path },() => new StartAnswer(startOutcome,"Two\r\nlines")),startOutcome.ToString());
				string[] arrayLines=File.ReadAllLines(path);
				Assert.AreEqual(1,arrayLines.Length);
				Assert.AreEqual(exitCode!=0,arrayLines[0]=="Two lines",startOutcome.ToString());
			}
			Assert.AreEqual(3,StartCheck.Run(new[] { StartCheck.SWITCH },() => throw new InvalidOperationException("not shown")),"What would end the start is an answer too.");
			Assert.AreEqual(1,StartCheck.Run(new[] { StartCheck.SWITCH,"/other" },() => throw new InvalidOperationException()));
			Assert.IsTrue(StartCheck.IsAsked(new[] { "/CHECK-START" }));
			Assert.IsFalse(StartCheck.IsAsked(new[] { "UserName=x",StartCheck.SWITCH }) || StartCheck.IsAsked(Array.Empty<string>()));
		}

		///<summary>A program that ends before it gets to the question says so, and not with 0.</summary>
		[TestMethod]
		public void AProgramThatCannotBegin_IsNoGoodAnswer() {
			string path=Path.Combine(_folder,"answer.txt");
			Assert.AreEqual(StartCheck.EXIT_BROKEN,StartCheck.TellBroken(new[] { StartCheck.SWITCH,"/log="+path },new InvalidOperationException("not shown")));
			Assert.AreEqual("The program cannot begin on this computer: InvalidOperationException.",File.ReadAllText(path).Trim());
			string source=File.ReadAllText(Path.Combine(FolderProgram,"..","..","Main Modules","ProgramEntry.cs"));
			StringAssert.Matches(source,new System.Text.RegularExpressions.Regex(@"catch\(Exception e\) \{\s*if\(OpenPmsDentalBusiness\.Api\.StartCheck\.IsAsked\(args\)\) \{[^\r\n]*\s*Environment\.Exit\(OpenPmsDentalBusiness\.Api\.StartCheck\.TellBroken\(args,e\)\);\s*\}\s*FriendlyException"));
		}

		///<summary>The server lets the program go on, and what the log-on window needs can still be refused: the start asks for both.</summary>
		[TestMethod]
		public void TheNamesOfTheSignIn_AreAskedForToo() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			bool isRefused=false;
			OpenPmsDentalBusiness.IForkMigrationRunner runner=OpenPmsDentalBusiness.ForkMigrationHandOff.Runner;
			fakeApiServer.ProgramStatus=new SystemProgramStatus { DataBaseVersion="99.0.0.0",ProgramVersion="99.0.0.0",SchemaLevel=runner.LatestLevel,SchemaCompat="25.3.48",
				AdoptedFrom="source=25.3.48.0;started=2026-10-19T00:00:00Z;adopted=2026-10-19T00:01:00Z",MigrationsApplied=runner.GetLevels(),UpdateServerName="",UpdateComputerName="",ServerDateTime=DateTimeOffset.UtcNow };
			fakeApiServer.FuncRaw=recordedRequest => {
				if(recordedRequest.PathAndQuery.EndsWith("/auth/signinscreen")) {
					return isRefused ? new FakeRawAnswer { Status=503 } : new FakeRawAnswer { Body=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new AuthSignInScreen(),ApiJson.Options) };
				}
				return null;
			};
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new System.Collections.Generic.List<string>());
			ApiTransport? apiTransportBefore=ApiConnection.TransportOverride;
			Func<OpenPmsDentalBusiness.ISignInSource>? funcBefore=OpenPmsDentalBusiness.SignInSource.FuncSourceOverride;
			ApiConnection.TransportOverride=apiTransport;
			OpenPmsDentalBusiness.SignInSource.FuncSourceOverride=() => new SignInFromApi(() => apiTransport);
			try {
				StartAnswer startAnswer=StartCheck.AskThisComputer("Open PMS - Dental");
				Assert.AreEqual(StartOutcome.GoOn,startAnswer.Outcome,startAnswer.Message);
				isRefused=true;
				startAnswer=StartCheck.AskThisComputer("Open PMS - Dental");
				Assert.AreEqual(StartOutcome.NoAnswer,startAnswer.Outcome);
				Assert.AreNotEqual("",startAnswer.Message);
			}
			finally {
				ApiConnection.TransportOverride=apiTransportBefore;
				OpenPmsDentalBusiness.SignInSource.FuncSourceOverride=funcBefore;
			}
		}

		///<summary>The program, with the settings as the connection settings tool leaves them: it has to look for the certificate that they name. The tool's own test doesn't show that.</summary>
		[TestMethod]
		public void TheProgramItself_FindsItsOwnSettings() {
			string folderProgram=FolderProgram;
			string pathConfig=DbConnectionConfig.GetConfigPath(folderProgram);
			byte[]? arrayBytesBefore=File.Exists(pathConfig) ? File.ReadAllBytes(pathConfig) : null;
			try {
				File.Delete(pathConfig);
				(int exitCode,string line)=Start(folderProgram);
				Assert.AreEqual(StartCheck.EXIT_NO_ADDRESS,exitCode,line);
				string pathCa=Path.Combine(_folder,"office-ca.pem");
				File.WriteAllText(pathCa,ApiTestKit.Pki.Ca.ExportCertificatePem());
				new DbConnectionConfig { ClientCertThumbprint=THUMBPRINT,SslCa=pathCa }.SaveFile(pathConfig);
				ApiConnectionConfig.SaveAddress(pathConfig,"127.0.0.1:1");
				(exitCode,line)=Start(folderProgram);
				Assert.AreEqual(StartCheck.EXIT_NO_ANSWER,exitCode,line);
				StringAssert.Contains(line,THUMBPRINT);
			}
			finally {
				if(arrayBytesBefore==null) {
					File.Delete(pathConfig);
				}
				else {
					File.WriteAllBytes(pathConfig,arrayBytesBefore);
				}
			}
		}

		///<summary>The program's own output: only there is the runtime that it starts with. The tests' folder has the program without it.</summary>
		private static string FolderProgram {
			get {
				DirectoryInfo? directoryInfo=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
				string configuration=directoryInfo.Name;//tests/OpenPmsApiTests/bin/Debug
				while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,"NOTICE"))) {
					directoryInfo=directoryInfo.Parent;
				}
				string folder=Path.Combine(directoryInfo!.FullName,"OpenPmsDental","bin",configuration);
				Assert.IsTrue(File.Exists(Path.Combine(folder,"hostpolicy.dll")),"The program is built with its runtime: "+folder);
				return folder;
			}
		}

		private (int exitCode,string line) Start(string folderProgram) {
			string pathLog=Path.Combine(_folder,"answer-"+Guid.NewGuid().ToString("N")+".txt");
			using Process process=Process.Start(new ProcessStartInfo(Path.Combine(folderProgram,ProgramNames.ExeFileName),StartCheck.SWITCH+" /log=\""+pathLog+"\"") { UseShellExecute=false })!;
			if(!process.WaitForExit(120000)) {
				process.Kill();
				Assert.Fail("The program did not end: it shows a window.");
			}
			return (process.ExitCode,File.Exists(pathLog) ? File.ReadAllText(pathLog) : "");
		}
	}
}

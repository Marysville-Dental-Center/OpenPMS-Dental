// Source checks of the updater and the signer (UPDATE-SVC, docs/specs/update-service.md section 10): the updater starts a process only through
// sc.exe's registrar and the launcher seam, CreateProcessAsUser only with the caller's duplicated token, writes under Updater\ only in its install
// step, reads the release key row only in its trust step, takes no key from the pipe or the command line; the elevated programs ask for
// administrator rights; the program pins the attestation action and the workflows grant its permissions on the build job only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UpdaterServiceTests {
	[TestClass]
	public class SourceChecksTests {
		///<summary>A failed install step of the updater was only logged: the setup and the update looked successful while the service was stopped. Both say it now, but not for a program folder outside
		///Program Files, which has no updater service, and the setup not when it runs silently.</summary>
		[TestMethod]
		public void AFailedInstallStep_IsSaid_ByTheSetupAndByTheCopier() {
			string iss=TestPaths.ReadSource("installer","OpenPmsDental.iss").Replace("\r\n","\n");
			int index=iss.IndexOf("procedure InstallUpdaterService;",StringComparison.Ordinal);
			string procedure=iss.Substring(index,iss.IndexOf("\nend;\n",index,StringComparison.Ordinal)-index);
			StringAssert.Contains(procedure,"if (ResultCode <> UpdaterNotUnderProgramFiles) and not WizardSilent then");
			StringAssert.Contains(procedure,"Its updater service could not be renewed");
			StringAssert.Contains(iss,"UpdaterNotUnderProgramFiles = "+OpenPmsDentalUpdater.UpdaterSetup.EXIT_NOT_UNDER_PROGRAM_FILES+";");
			string copier=TestPaths.ReadSource("UpdateFileCopier","FormMain.cs");
			StringAssert.Contains(copier,"UPDATER_NOT_UNDER_PROGRAM_FILES="+OpenPmsDentalUpdater.UpdaterSetup.EXIT_NOT_UNDER_PROGRAM_FILES+";");
			StringAssert.Contains(copier,"process.ExitCode!=0 && process.ExitCode!=UPDATER_NOT_UNDER_PROGRAM_FILES");
			StringAssert.Contains(copier,"MessageBox.Show(this,_updaterProblem");
			StringAssert.Contains(copier,"reason=\"its install step did not start\";");//it said "code 0"
		}

		private static readonly string[] _arrayUpdaterFiles={ "Program.cs","UpdateRunner.cs","UpdaterSetup.cs","UpdaterSupport.cs","WindowsParts.cs" };

		private static string Updater(string fileName) {
			return TestPaths.ReadSource("OpenPmsDentalUpdater",fileName);
		}

		///<summary>The text of a class or method body, from its declaration to the next declaration at the same indentation.</summary>
		private static string Block(string source,string declaration) {
			int start=source.IndexOf(declaration,StringComparison.Ordinal);
			Assert.IsTrue(start>=0,declaration);
			int lineStart=source.LastIndexOf('\n',start)+1;
			string indent=source.Substring(lineStart,start-lineStart);
			int end=source.IndexOf("\n"+indent+"}",start,StringComparison.Ordinal);
			return source.Substring(start,end-start);
		}

		///<summary>The key row's Computer and the manifest's PublishedBy are this computer's own name (ReleaseKeys.GetThisComputerName), never
		///ODEnvironment.MachineName, the Remote Desktop client's name (v0.4: a key made over Remote Desktop never signed).</summary>
		[TestMethod]
		public void ReleaseKeyAndPublish_RecordThisComputersName_NotTheRemoteDesktopClients() {
			string updateSetup=TestPaths.ReadSource("OpenPmsDental","Forms","FormUpdateSetup.cs");
			string prefL=TestPaths.ReadSource("OpenPmsDental","Logic","PrefL.cs");
			string[] arrayCalls={
				Regex.Match(updateSetup,@"ReleaseKeys\.PublishKey\([^;]*;").Value,
				Regex.Match(prefL,@"ForkReleases\.ReplaceUnreadableRelease\([^,]*,[^,]*,[^,]*,").Value,
				Regex.Match(prefL,@"ForkReleases\.Publish\([^;]*;").Value,
			};
			foreach(string call in arrayCalls) {
				Assert.AreNotEqual("",call,"Each call is found.");
				StringAssert.Contains(call,"ReleaseKeys.GetThisComputerName()",call);
				Assert.IsFalse(call.Contains("ODEnvironment.MachineName"),call);
			}
			string releaseKeysCode=string.Join("\n",TestPaths.ReadSource("OpenPmsDentalBusiness","Misc","ForkRelease","ReleaseKeys.cs").Split('\n')
				.Where(x => !x.TrimStart().StartsWith("//",StringComparison.Ordinal)));
			Assert.IsFalse(releaseKeysCode.Contains("ODEnvironment.MachineName"),"ReleaseKeys.cs, outside its comments.");
		}

		[TestMethod]
		public void Updater_StartsProcessesOnlyThroughItsSeams() {
			foreach(string fileName in _arrayUpdaterFiles) {
				string source=Updater(fileName);
				int countNew=Regex.Matches(source,@"new Process\(\)").Count;
				int countStart=Regex.Matches(source,@"Process\.Start\(").Count;
				Assert.AreEqual(0,countStart,fileName+": no Process.Start.");
				Assert.AreEqual(fileName=="UpdaterSetup.cs" ? 1 : 0,countNew,fileName+": a process only for sc.exe.");
			}
			StringAssert.Contains(Block(Updater("UpdaterSetup.cs"),"private void RunSc("),"Environment.SystemDirectory,\"sc.exe\"");
			Assert.AreEqual(1,Regex.Matches(string.Concat(_arrayUpdaterFiles.Select(Updater)),@"CreateProcessAsUserW\(safeAccessTokenHandle").Count,
				"CreateProcessAsUser once, in the launcher, with the caller's token.");
			string launcher=Block(Updater("WindowsParts.cs"),"public class UserProcessLauncher");
			StringAssert.Contains(launcher,"updateCaller.Token is not SafeAccessTokenHandle");
			StringAssert.Contains(Block(Updater("WindowsParts.cs"),"private UpdateCaller GetCaller("),"DuplicateTokenEx(");
		}

		[TestMethod]
		public void Updater_WritesUnderUpdaterOnlyInInstall_AndReadsTheKeyRowOnlyInTrust() {
			foreach(string fileName in _arrayUpdaterFiles) {
				string source=Updater(fileName);
				int countKeyRow=Regex.Matches(source,@"ForkReleasePartTypeNumber\.ReleaseKey\b").Count;
				Assert.AreEqual(fileName=="UpdaterSetup.cs" ? 1 : 0,countKeyRow,fileName+": the key row is read by the trust step only.");
				int countSetTrusted=Regex.Matches(source,@"\.SetTrustedKey\(").Count;
				Assert.AreEqual(fileName=="UpdaterSetup.cs" ? 1 : 0,countSetTrusted,fileName+": the trusted key is written by the trust step only.");
			}
			StringAssert.Contains(Block(Updater("UpdaterSetup.cs"),"public static int Trust("),"ForkReleasePartTypeNumber.ReleaseKey");
			StringAssert.Contains(Block(Updater("UpdaterSetup.cs"),"public static int Trust("),"if(!funcAsk(");
			//Only Install names the updater's folder for writing; the service's own code never does.
			foreach(string fileName in new[] { "UpdateRunner.cs","WindowsParts.cs" }) {
				Assert.IsFalse(Updater(fileName).Contains("UpdaterFolderName"),fileName);
			}
			//The pipe's request is one of two words; nothing from it reaches a path or the trusted key.
			string pipe=Block(Updater("WindowsParts.cs"),"public void Run()");
			StringAssert.Contains(pipe,"SignerProtocol.ReadLine(namedPipeServerStream,UpdaterCodes.MAX_REQUEST_BYTES)");
			StringAssert.Contains(pipe,"throw new InvalidDataException(\"Not a request.\")");
			//The service's verbs: exactly one argument, and nothing else is accepted.
			string program=Updater("Program.cs");
			StringAssert.Contains(program,"string verb=arrayArgs.Length==1 ? arrayArgs[0] : \"\";");
			CollectionAssert.AreEquivalent(new[] { "install","install-quiet","trust","uninstall","service" },
				Regex.Matches(program,"case \"([a-z-]+)\":").Select(x => x.Groups[1].Value).ToArray());
		}

		[TestMethod]
		public void ElevatedPrograms_AskForAdministratorRights() {
			foreach(string folder in new[] { "OpenPmsDentalUpdater","OpenPmsDentalReleaseSigner" }) {
				StringAssert.Contains(TestPaths.ReadSource(folder,"Properties","app.manifest"),"level=\"requireAdministrator\"",folder);
			}
		}

		[TestMethod]
		public void Workflows_AttestWithThePinnedAction_AndGrantItsPermissionsOnTheBuildJobOnly() {
			string release=TestPaths.ReadSource(".github","workflows","release-build.yml").Replace("\r\n","\n");
			StringAssert.Contains(release,"uses: actions/attest@1e69f48acb82d1966a394da916b4c1698aa569d6 # v4.2.2");
			Assert.IsTrue(Regex.IsMatch(release,@"\npermissions:\n  contents: read\n"),"The workflow's own permissions stay contents: read.");
			string build=release.Substring(release.IndexOf("\n  build:\n",StringComparison.Ordinal));
			StringAssert.Contains(build,"    permissions:\n      contents: read\n      id-token: write\n      attestations: write\n");
			Assert.AreEqual(1,Regex.Matches(release,"id-token: write").Count);
			foreach(string subject in new[] { "OpenPmsDental-*-Setup.exe","OpenPmsDental-*-source.zip","SHA256SUMS.txt" }) {
				StringAssert.Contains(build.Substring(build.IndexOf("actions/attest@",StringComparison.Ordinal)),subject);
			}
			int indexAttest=release.IndexOf("actions/attest@",StringComparison.Ordinal);
			Assert.IsTrue(indexAttest>release.IndexOf("tools\\Build-Release.ps1 -OutDir",StringComparison.Ordinal),"After the build.");
			Assert.IsTrue(indexAttest<release.IndexOf("actions/upload-artifact@",StringComparison.Ordinal),"Before the uploads.");
			string nightly=TestPaths.ReadSource(".github","workflows","nightly.yml").Replace("\r\n","\n");
			string nightlyBuild=nightly.Substring(nightly.IndexOf("\n  build:\n",StringComparison.Ordinal));
			StringAssert.Contains(nightlyBuild,"    permissions:\n      contents: read\n      id-token: write\n      attestations: write\n");
			Assert.IsTrue(Regex.IsMatch(nightly,@"\npermissions:\n  contents: read\n"));
			//Every action is pinned by a full commit SHA with its version beside it.
			foreach(Match match in Regex.Matches(release+nightly,@"uses: ([^\s]+)")) {
				string uses=match.Groups[1].Value;
				if(uses.StartsWith("./",StringComparison.Ordinal)) {
					continue;
				}
				Assert.IsTrue(Regex.IsMatch(uses,"@[0-9a-f]{40}$"),uses);
			}
		}
	}
}

// The updater's number (docs/port-notes/UPDATE-SVC.md): two releases with the same number are installed by the updater service, without an administrator, although the updater's assembly has other bytes in each.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalUpdater;

namespace UpdaterServiceTests {
	[TestClass]
	public class UpdaterNumberTests {
		private const string DEPS="{ \"runtimeTarget\": { \"name\": \".NETCoreApp,Version=v10.0/win-x64\" }, \"targets\": { \".NETCoreApp,Version=v10.0/win-x64\": {"
			+" \"OpenPmsDentalUpdater/1.0.0\": { \"runtime\": { \"OpenPmsDentalUpdater.dll\": {} } } } } }";

		private class Registrar:IServiceRegistrar {
			public bool IsRegistered() {
				return true;
			}
			public void Stop() {
			}
			public void Register(string pathExe) {
			}
			public void Start() {
			}
			public void SetStartManual() {
			}
			public void Delete() {
			}
			public string GetPathExe() {
				return "";
			}
		}

		private class Probe:IUpdaterProbe {
			public UpdaterServiceInfo GetService() {
				return new UpdaterServiceInfo { IsInstalled=true,IsRunning=true,ProcessId=1234 };
			}
			public string GetTrustedFingerprint() {
				return "";
			}
			public UpdaterAnswer? Send(string request) {
				return UpdaterAnswer.Parse("ok idle");
			}
		}

		///<summary>The updater's files as a release has them: its version number is in the assembly and in the apphost.</summary>
		private static string WriteRelease(string folder,string releaseVersion,string? number) {
			Directory.CreateDirectory(folder);
			File.WriteAllText(Path.Combine(folder,"OpenPmsDentalUpdater.exe"),"apphost of release "+releaseVersion);
			File.WriteAllText(Path.Combine(folder,"OpenPmsDentalUpdater.dll"),"updater of release "+releaseVersion);
			File.WriteAllText(Path.Combine(folder,"OpenPmsDentalUpdater.runtimeconfig.json"),"{}");
			File.WriteAllText(Path.Combine(folder,"OpenPmsDentalUpdater.deps.json"),DEPS);
			if(number!=null) {
				File.WriteAllText(Path.Combine(folder,ForkReleases.UPDATER_NUMBER_FILE_NAME),number+"\n");
			}
			return folder;
		}

		private static ReleaseManifest MakeManifest(string folder,string releaseVersion) {
			ReleaseManifest releaseManifest=new ReleaseManifest { ReleaseVersion=releaseVersion,BuildId=releaseVersion };
			foreach(string path in Directory.GetFiles(folder)) {
				releaseManifest.ListFiles.Add(new ReleaseManifestFile { RelativePath=Path.GetFileName(path),Size=new FileInfo(path).Length,Sha256=ReleaseManifest.ComputeSha256File(path) });
			}
			return releaseManifest;
		}

		///<summary>The pull as PrefL.PullThroughUpdater asks for it.</summary>
		private static UpdaterPullOutcome Pull(ReleaseManifest releaseManifest,string folderUpdater) {
			return UpdaterPull.Run(new Probe(),true,UpdaterPull.IsUpdaterChanged(releaseManifest,folderUpdater),null,() => UpdaterAnswer.Installing(),x => Assert.Fail(x),() => {
				Assert.Fail("No administrator.");
				return false;
			}).Outcome;
		}

		///<summary>Every release with a new version number went to the copier, with an administrator at every computer, as the version number is in the updater's own files.</summary>
		[TestMethod]
		public void TheNextRelease_WithTheSameNumber_IsInstalledByTheService_AndNotByTheCopier() {
			string folderRoot=TestPaths.NewTempFolder("updaternumber");
			try {
				string folderProgram=WriteRelease(Path.Combine(folderRoot,"Program Files","Open PMS - Dental"),"1.0","1");
				string folderUpdater=Path.Combine(folderProgram,"Updater");
				Assert.AreEqual(UpdaterSetup.EXIT_OK,UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),new Registrar(),x => { },() => UpdaterSetup.EXIT_OK));
				Assert.AreEqual("1\n",File.ReadAllText(Path.Combine(folderUpdater,ForkReleases.UPDATER_NUMBER_FILE_NAME)),"The install step takes the number along.");
				ReleaseManifest releaseManifestNext=MakeManifest(WriteRelease(Path.Combine(folderRoot,"next"),"1.1","1"),"1.1");
				Assert.IsTrue(ReleaseManifest.VerifyFile(folderUpdater,releaseManifestNext.ListFiles.Single(x => x.RelativePath=="OpenPmsDentalUpdater.dll"),"File").Count>0,"Its assembly is another one.");
				Assert.AreEqual(UpdaterPullOutcome.Installing,Pull(releaseManifestNext,folderUpdater));
				ReleaseManifest releaseManifestNewUpdater=MakeManifest(WriteRelease(Path.Combine(folderRoot,"newupdater"),"1.2","2"),"1.2");
				Assert.AreEqual(UpdaterPullOutcome.UseCopier,Pull(releaseManifestNewUpdater,folderUpdater),"Another number: the copier, whose end runs the install step.");
				File.Delete(Path.Combine(folderUpdater,ForkReleases.UPDATER_NUMBER_FILE_NAME));
				Assert.AreEqual(UpdaterPullOutcome.UseCopier,Pull(releaseManifestNext,folderUpdater),"An updater from before the number.");
				ReleaseManifest releaseManifestOld=MakeManifest(WriteRelease(Path.Combine(folderRoot,"old"),"1.0","1"),"1.0");
				releaseManifestOld.ListFiles.RemoveAll(x => x.RelativePath==ForkReleases.UPDATER_NUMBER_FILE_NAME);
				Assert.AreEqual(UpdaterPullOutcome.Installing,Pull(releaseManifestOld,folderUpdater),"A release without a number is compared by its files, as before.");
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}

		///<summary>Reminds whoever changes the updater to decide about its number. Comments don't count. When this fails, either the computers need the change: raise the number in
		///OpenPmsDentalUpdater.number.txt, and the next release asks for an administrator once at each computer. Or they don't: leave the number. In both cases write the rows of the message into
		///Data\updater-sources.tsv.</summary>
		[TestMethod]
		public void AChangeOfTheUpdater_IsDecidedAbout() {
			string path=Path.Combine(TestPaths.RepoRoot,"tests","UpdaterServiceTests","Data","updater-sources.tsv");
			List<string> listExpected=File.ReadAllLines(path).Where(x => x!="" && !x.StartsWith("#",StringComparison.Ordinal)).ToList();
			string number=TestPaths.ReadSource("OpenPmsDentalUpdater",ForkReleases.UPDATER_NUMBER_FILE_NAME);
			StringAssert.Matches(number,new System.Text.RegularExpressions.Regex("^[1-9][0-9]*\n$"),"The number and one line end.");
			List<string> listActual=new List<string> { "number\t"+number.Trim() };
			IEnumerable<string> listPaths=Directory.GetFiles(Path.Combine(TestPaths.RepoRoot,"OpenPmsDentalUpdater"),"*.cs").Select(x => "OpenPmsDentalUpdater/"+Path.GetFileName(x))
				.Concat(new[] { "ApiReleaseSource","ForkReleaseCore","PrivateFolder","ReleaseInstaller","ReleaseManifest","ReleaseSignature" }.Select(x => "OpenPmsDentalBusiness/Misc/ForkRelease/"+x+".cs"));
			foreach(string relative in listPaths.OrderBy(x => x,StringComparer.Ordinal)) {
				listActual.Add(relative+"\t"+HashLines(TestPaths.ReadSource(relative.Split('/'))));
			}
			Assert.AreEqual(string.Join("\n",listExpected),string.Join("\n",listActual),"The updater changed. Does a computer need the new one? Then raise its number; the rows, in both cases:\r\n"+string.Join("\r\n",listActual));
		}

		///<summary>SHA-256 over the lines without their indentation, empty lines and lines that are a comment.</summary>
		private static string HashLines(string source) {
			string code=string.Join("\n",source.Split('\n').Select(x => x.Trim()).Where(x => x!="" && !x.StartsWith("//",StringComparison.Ordinal)));
			return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code))).ToLowerInvariant();
		}
	}
}

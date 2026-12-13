// The updater service's checks before an update (UPDATE-SVC, docs/specs/update-service.md section 6.3), in their order, on a test release
// signed with a test key in temporary folders: accepted and installed, and refused with each code. The trust is OfficeKeyTrust over a trusted
// key in memory; the processes, the services and the restart are recorders.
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
	public class UpdateRunnerTests {
		private static readonly UpdateCaller _updateCaller=new UpdateCaller { ProcessId=4242,SessionId=2 };

		private static string Prepare(TestRelease testRelease,out PreparedUpdate? preparedUpdate,UpdateCaller? updateCaller=null,
			IReleaseTrust? releaseTrust=null,bool hasDatabase=true)
		{
			UpdaterAnswer updaterAnswer=testRelease.NewRunner(releaseTrust,hasDatabase).Prepare(updateCaller??_updateCaller,out preparedUpdate);
			return updaterAnswer.Format();
		}

		[TestMethod]
		public void SignedNewerRelease_IsCheckedInstalled_AndTheProgramStartsAgainInTheCallersSession() {
			using TestRelease testRelease=new TestRelease("accepted");
			UpdateRunner updateRunner=testRelease.NewRunner();
			UpdaterAnswer updaterAnswer=updateRunner.Prepare(_updateCaller,out PreparedUpdate? preparedUpdate);
			Assert.AreEqual("ok installing",updaterAnswer.Format(),string.Join("\r\n",testRelease.ListLog));
			Assert.IsNotNull(preparedUpdate);
			Assert.AreEqual("ok installing",updateRunner.Status().Format(),"Busy until the install ends.");
			Assert.AreEqual("refused busy",updateRunner.Prepare(_updateCaller,out _).Format(),"One request at a time.");
			ReleaseInstallOutcome releaseInstallOutcome=updateRunner.Install(preparedUpdate!,_updateCaller);
			Assert.AreEqual(ReleaseInstallOutcome.Installed,releaseInstallOutcome);
			Assert.AreEqual("synthetic program new",File.ReadAllText(Path.Combine(testRelease.FolderProgram,"OpenPmsDental.dll")));
			Assert.AreEqual(testRelease.Manifest.BuildId,ForkReleases.ComputeBuildId(testRelease.FolderProgram));
			CollectionAssert.AreEqual(new[] { "wait 4242","end session 2" },testRelease.Inspector.ListCalls);
			CollectionAssert.AreEqual(new[] { "2 "+Path.Combine(testRelease.FolderProgram,"OpenPmsDental.exe") },testRelease.Launcher.ListLaunched);
			Assert.IsFalse(Directory.Exists(preparedUpdate!.FolderDownload),"The download is deleted.");
			Assert.AreEqual("ok idle",updateRunner.Status().Format());
		}

		[TestMethod]
		public void NoTrustedKey_IsRefused() {
			using TestRelease testRelease=new TestRelease("notrust");
			testRelease.TrustedKeyStore.Clear();
			UpdateRunner updateRunner=testRelease.NewRunner();
			Assert.AreEqual("refused no-trusted-key",updateRunner.Prepare(_updateCaller,out PreparedUpdate? preparedUpdate).Format());
			Assert.IsNull(preparedUpdate);
			Assert.AreEqual("ok last-failed no-trusted-key",updateRunner.Status().Format(),"Status tells the last refusal.");
		}

		[TestMethod]
		public void Unsigned_StaleSignature_OtherKey_AndChangedManifest_AreRefused() {
			using TestRelease testRelease=new TestRelease("signature");
			//No signature row.
			testRelease.Database.DictParts.Remove(ForkReleasePartTypeNumber.ProgramManifestSignature);
			Assert.AreEqual("refused not-signed",Prepare(testRelease,out _));
			//A signature row of another manifest (stale: an older publish left it).
			testRelease.Sign(testRelease.Key);
			string signatureRow=testRelease.Database.DictParts[ForkReleasePartTypeNumber.ProgramManifestSignature];
			testRelease.Publish(new ReleaseIdentity { ReleaseVersion="0.4",BuildId=testRelease.Manifest.BuildId,BuildUtc=testRelease.Manifest.BuildUtc.AddMinutes(1),
				Runtime=ReleaseRuntime.GetRunning() });
			testRelease.Database.DictParts[ForkReleasePartTypeNumber.ProgramManifestSignature]=signatureRow;
			Assert.AreEqual("refused not-signed",Prepare(testRelease,out _));
			//Signed with another key.
			using(ECDsa ecdsaOther=ECDsa.Create(ECCurve.NamedCurves.nistP256)) {
				testRelease.Sign(ecdsaOther);
			}
			Assert.AreEqual("refused other-key",Prepare(testRelease,out _));
			//The trusted key's fingerprint, but the manifest changed after signing (one byte).
			testRelease.Sign(testRelease.Key);
			byte[] arrayChanged=testRelease.ManifestBytes.ToArray();
			int index=Encoding.UTF8.GetString(arrayChanged).IndexOf("PublishedBy=SERVER1",StringComparison.Ordinal);
			Assert.IsTrue(index>0);
			arrayChanged[index+"PublishedBy=SERVER".Length]=(byte)'2';
			testRelease.Database.DictParts[ForkReleasePartTypeNumber.ProgramManifest]=Convert.ToBase64String(arrayChanged);
			Assert.AreEqual("refused not-signed",Prepare(testRelease,out _),"The signature row names the manifest's SHA-256: a changed manifest has none.");
		}

		[TestMethod]
		public void WrongSignature_ForTheTrustedKeyAndManifest_IsRefused() {
			using TestRelease testRelease=new TestRelease("wrongsig");
			byte[] arraySignature=new byte[ReleaseSigning.SIGNATURE_BYTES];
			new Random(7).NextBytes(arraySignature);
			string row=ReleaseSignatureRow.Create(testRelease.ManifestBytes,arraySignature,testRelease.Key.ExportSubjectPublicKeyInfo()).Serialize();
			testRelease.Database.DictParts[ForkReleasePartTypeNumber.ProgramManifestSignature]=ReleaseSigning.EncodeRow(row);
			Assert.AreEqual("refused wrong-signature",Prepare(testRelease,out _));
		}

		[TestMethod]
		public void OlderEqualOrUnknownOrderBuilds_AreRefused_WithASignatureThatVerifies() {
			//Older: a database writer replays an older signed release.
			using(TestRelease testRelease=new TestRelease("older",versionInstalled:"0.4",versionPublished:"0.3.1")) {
				Assert.AreEqual("refused not-newer",Prepare(testRelease,out _));
			}
			//The same release version and no way to order the builds: never installed without an administrator.
			using(TestRelease testRelease=new TestRelease("unknownorder",versionInstalled:"0.4",versionPublished:"0.4")) {
				testRelease.Installed.BuildUtc=DateTime.MinValue;
				Assert.AreEqual("refused not-newer",Prepare(testRelease,out _));
			}
			//The installed build itself.
			using(TestRelease testRelease=new TestRelease("same")) {
				testRelease.Installed.BuildId=testRelease.Manifest.BuildId;
				Assert.AreEqual("refused nothing-to-update",Prepare(testRelease,out _));
			}
		}

		[TestMethod]
		public void KnownNewer_IsIndependentOfTheTrust() {
			//The known-newer rule is the runner's, not the trust's: a trust that accepts everything still gets not-newer for an older build.
			using TestRelease testRelease=new TestRelease("trustany",versionInstalled:"0.4",versionPublished:"0.3.1");
			Assert.AreEqual("refused not-newer",Prepare(testRelease,out _,releaseTrust:new AcceptAllTrust()));
		}

		[TestMethod]
		public void PublishInProgress_NoDatabase_NothingPublished_AndSessionZero_AreRefused() {
			using TestRelease testRelease=new TestRelease("busy");
			testRelease.Database.DictPrefs[UpdateRunner.PREF_UPDATE_IN_PROGRESS]="SERVER1";
			Assert.AreEqual("refused busy",Prepare(testRelease,out _));
			testRelease.Database.DictPrefs.Clear();
			Assert.AreEqual("refused no-database",Prepare(testRelease,out _,hasDatabase:false));
			Assert.AreEqual("refused other-session",Prepare(testRelease,out _,updateCaller:new UpdateCaller { ProcessId=1,SessionId=0 }),
				"Session 0 (a service) is never a caller.");
			testRelease.Database.DictParts.Remove(ForkReleasePartTypeNumber.ProgramManifest);
			Assert.AreEqual("refused nothing-to-update",Prepare(testRelease,out _));
		}

		[TestMethod]
		public void APathUnderTheUpdatersFolder_IsRefused() {
			//A release never lists one (GetReleaseFiles); a database writer's manifest could, signed by a key the updater trusts.
			using TestRelease testRelease=new TestRelease("updaterpath");
			testRelease.Manifest.ListFiles.Add(new ReleaseManifestFile { RelativePath=@"Updater\OpenPmsDentalUpdater.dll",Size=1,Sha256=new string('a',64) });
			testRelease.ManifestBytes=Encoding.UTF8.GetBytes(testRelease.Manifest.Serialize());
			testRelease.Database.DictParts[ForkReleasePartTypeNumber.ProgramManifest]=Convert.ToBase64String(testRelease.ManifestBytes);
			testRelease.Sign(testRelease.Key);
			Assert.AreEqual("refused updater-path",Prepare(testRelease,out _));
		}

		[TestMethod]
		public void AChangedArchive_IsRefused_AndNothingIsWritten() {
			using TestRelease testRelease=new TestRelease("archive");
			byte[] arrayArchive=testRelease.Archive.ToArray();
			arrayArchive[arrayArchive.Length/2]^=0x5A;
			testRelease.Database.DictSegments[ForkReleasePartTypeNumber.ProgramSegment]=new List<string> { Convert.ToBase64String(arrayArchive) };
			Assert.AreEqual("refused check-failed",Prepare(testRelease,out _));
			Assert.AreEqual("synthetic program installed",File.ReadAllText(Path.Combine(testRelease.FolderProgram,"OpenPmsDental.dll")));
			Assert.AreEqual(0,Directory.GetDirectories(testRelease.FolderTemp).Length,"The download is deleted.");
		}

		[TestMethod]
		public void AManifestRowChangedDuringTheDownload_IsRefusedAsBusy() {
			using TestRelease testRelease=new TestRelease("changed");
			string manifestOther=Convert.ToBase64String(Encoding.UTF8.GetBytes(testRelease.Manifest.Serialize().Replace("SERVER1","SERVER2")));
			testRelease.Database.ActionAfterFirstManifestRead=() => testRelease.Database.DictParts[ForkReleasePartTypeNumber.ProgramManifest]=manifestOther;
			Assert.AreEqual("refused busy",Prepare(testRelease,out _));
		}

		[TestMethod]
		public void AnotherService_OrAnotherSession_IsRefused() {
			using TestRelease testRelease=new TestRelease("others");
			testRelease.Inspector.IsOtherService=true;
			Assert.AreEqual("refused other-service",Prepare(testRelease,out _));
			testRelease.Inspector.IsOtherService=false;
			testRelease.Inspector.IsOtherSession=true;
			Assert.AreEqual("refused other-session",Prepare(testRelease,out _));
			Assert.AreEqual(0,testRelease.Launcher.ListLaunched.Count,"Nothing is started after a refusal.");
		}

		[TestMethod]
		public void AReparsePointInTheProgramFolder_IsRefused() {
			using TestRelease testRelease=new TestRelease("reparse");
			string folderTarget=Path.Combine(testRelease.FolderRoot,"elsewhere");
			Directory.CreateDirectory(folderTarget);
			string folderLink=Path.Combine(testRelease.FolderProgram,"Helper32");
			try {
				Directory.CreateSymbolicLink(folderLink,folderTarget);
			}
			catch(IOException ex) {
				Assert.Inconclusive("A directory link could not be made here (developer mode or the privilege is needed): "+ex.Message);
			}
			catch(UnauthorizedAccessException ex) {
				Assert.Inconclusive("A directory link could not be made here (developer mode or the privilege is needed): "+ex.Message);
			}
			Assert.AreEqual("refused check-failed",Prepare(testRelease,out _));
		}

		[TestMethod]
		public void AnInstallThatCannotCopy_EndsWithCopyFailed_AndTheProgramStartsAgain() {
			using TestRelease testRelease=new TestRelease("copyfail");
			UpdateRunner updateRunner=testRelease.NewRunner();
			Assert.AreEqual("ok installing",updateRunner.Prepare(_updateCaller,out PreparedUpdate? preparedUpdate).Format());
			//A file of the download changed after its check: the installer verifies it again and copies nothing.
			File.WriteAllText(Path.Combine(preparedUpdate!.FolderDownload,"OpenPmsDental.dll"),"changed after the check");
			Assert.AreEqual(ReleaseInstallOutcome.VerifyFailed,updateRunner.Install(preparedUpdate,_updateCaller));
			Assert.AreEqual("synthetic program installed",File.ReadAllText(Path.Combine(testRelease.FolderProgram,"OpenPmsDental.dll")));
			Assert.AreEqual("ok last-failed check-failed",updateRunner.Status().Format());
			Assert.AreEqual(1,testRelease.Launcher.ListLaunched.Count,"The program starts again either way.");
		}

		private class AcceptAllTrust:IReleaseTrust {
			public string Name {
				get { return "accept-all"; }
			}

			public IReadOnlyList<string> RefusalCodes {
				get { return new string[0]; }
			}

			public ReleaseTrustResult CheckManifest(byte[] arrayManifest,string? signatureRowText) {
				return ReleaseTrustResult.Trusted();
			}

			public ReleaseTrustResult CheckFiles(string folder,ReleaseManifest releaseManifest) {
				return ReleaseTrustResult.Trusted();
			}

			public string Describe() {
				return "";
			}
		}
	}
}

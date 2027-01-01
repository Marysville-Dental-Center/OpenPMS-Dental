// UPDATE-API (docs/specs/update-through-api.md, section 5): on a computer that trusts a release key, only what that key signed is installed, as since version 1.0.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalUpdater;

namespace UpdaterServiceTests {
	[TestClass]
	public class SignedReleasesOnlyTests {
		private const string PROGRAM="OpenPmsDentalBusiness.dll";

		[TestInitialize]
		public void TestInitialize() {
			SignedReleasesOnly.FuncIsOnOverride=() => true;
		}

		[TestCleanup]
		public void TestCleanup() {
			SignedReleasesOnly.FuncIsOnOverride=null;
			SignedReleasesOnly.NoteRefused("");
		}

		private static string? GetSignature(TestRelease testRelease) {
			return ReleaseSigning.DecodeRow(testRelease.Database.GetPartBase64(ForkReleasePartTypeNumber.ProgramManifestSignature));
		}

		[TestMethod]
		public void InThisBuild_NobodyInstallsWhatIsNotSigned() {
			SignedReleasesOnly.FuncIsOnOverride=null;
			using TestRelease testRelease=new TestRelease("signedonly-build");
			Assert.AreEqual(UpdaterCodes.NOT_SIGNED,SignedReleasesOnly.GetRefusal(testRelease.TrustedKeyStore.GetTrustedKey(),true,testRelease.ManifestBytes,null));
		}

		///<summary>The way of before, which a test can still choose.</summary>
		[TestMethod]
		public void SwitchedOff_AnAdministratorMayStillInstall() {
			SignedReleasesOnly.FuncIsOnOverride=() => false;
			using TestRelease testRelease=new TestRelease("signedonly-off");
			Assert.AreEqual("",SignedReleasesOnly.GetRefusal(testRelease.TrustedKeyStore.GetTrustedKey(),true,testRelease.ManifestBytes,null));
			Assert.AreEqual("",SignedReleasesOnly.CheckInCopier(testRelease.ManifestBytes,testRelease.FolderBuild,testRelease.FolderProgram,testRelease.TrustedKeyStore.GetTrustedKey()));
			SignedReleasesOnly.NoteRefused("abc");
			Assert.IsFalse(SignedReleasesOnly.IsRefused("abc"));
		}

		[TestMethod]
		public void WhatIsRefused_AndWhatIsNot() {
			using TestRelease testRelease=new TestRelease("signedonly");
			byte[] arrayKey=testRelease.TrustedKeyStore.GetTrustedKey()!;
			byte[] arrayManifest=testRelease.ManifestBytes;
			Assert.AreEqual("",SignedReleasesOnly.GetRefusal(arrayKey,true,arrayManifest,GetSignature(testRelease)));
			Assert.AreEqual(UpdaterCodes.NOT_SIGNED,SignedReleasesOnly.GetRefusal(arrayKey,true,arrayManifest,null));
			Assert.AreEqual(UpdaterCodes.NOT_SIGNED,SignedReleasesOnly.GetRefusal(arrayKey,false,arrayManifest,null),"A key that was trusted counts, also when none is published any more.");
			using(ECDsa ecdsaOther=ECDsa.Create(ECCurve.NamedCurves.nistP256)) {
				testRelease.Sign(ecdsaOther);
			}
			Assert.AreEqual(UpdaterCodes.OTHER_KEY,SignedReleasesOnly.GetRefusal(arrayKey,true,arrayManifest,GetSignature(testRelease)));
			Assert.AreEqual(UpdaterCodes.NO_TRUSTED_KEY,SignedReleasesOnly.GetRefusal(null,true,arrayManifest,GetSignature(testRelease)),"A key is published, and nobody has confirmed it here.");
			Assert.AreEqual("",SignedReleasesOnly.GetRefusal(null,false,arrayManifest,null),"A practice without a key: an administrator installs, as today.");
			foreach(string code in new[] { UpdaterCodes.NOT_SIGNED,UpdaterCodes.WRONG_SIGNATURE,UpdaterCodes.OTHER_KEY,UpdaterCodes.NO_TRUSTED_KEY }) {
				string message=SignedReleasesOnly.GetMessage(code,"0.7","0.6.1");
				StringAssert.Contains(message,"Release 0.7".Substring(8));
				StringAssert.Contains(message,"The program goes on in release 0.6.1.");
				Assert.IsFalse(message.Contains("try again",StringComparison.OrdinalIgnoreCase),message);
			}
		}

		[TestMethod]
		public void TheElevatedCopier_ChecksByItself() {
			using TestRelease testRelease=new TestRelease("signedonly-copier");
			byte[] arrayKey=testRelease.TrustedKeyStore.GetTrustedKey()!;
			string folderDownload=Path.Combine(testRelease.FolderRoot,"ForkRelease");
			ReleaseDownloadResult releaseDownloadResult=ForkReleases.DownloadAndVerify(new UpdaterRowSource(testRelease.Database,testRelease.Database.GetPartBase64(ForkReleasePartTypeNumber.ProgramManifest)!),
				folderDownload,testRelease.Installed,testRelease.FolderProgram);
			Assert.IsTrue(releaseDownloadResult.IsOk,string.Join("\r\n",releaseDownloadResult.ListProblems));
			File.Copy(typeof(SignedReleasesOnly).Assembly.Location,Path.Combine(testRelease.FolderProgram,PROGRAM),true);
			ReleaseInstallResult Install() {
				return new ReleaseInstaller(folderDownload,testRelease.FolderProgram,Path.Combine(testRelease.FolderTemp,"copier")) {
					FuncCheckManifest=x => SignedReleasesOnly.CheckInCopier(x,folderDownload,testRelease.FolderProgram,arrayKey) }.Install();
			}
			SignedReleasesOnly.HandOver(folderDownload,null);
			ReleaseInstallResult releaseInstallResult=Install();
			Assert.AreEqual(ReleaseInstallOutcome.VerifyFailed,releaseInstallResult.Outcome);
			Assert.AreEqual(UpdaterCodes.NOT_SIGNED,releaseInstallResult.Error);
			Assert.AreEqual("synthetic program installed",File.ReadAllText(Path.Combine(testRelease.FolderProgram,"OpenPmsDental.dll")),"Nothing was copied.");
			SignedReleasesOnly.HandOver(folderDownload,GetSignature(testRelease));
			Assert.AreEqual(ReleaseInstallOutcome.Installed,Install().Outcome,"The bytes that lie in the download are those that were signed.");
			Assert.AreEqual("synthetic program new",File.ReadAllText(Path.Combine(testRelease.FolderProgram,"OpenPmsDental.dll")));
		}

		///<summary>The release that brings the switch comes to a computer through the program before it, which hands no signature over.</summary>
		[TestMethod]
		public void AnOlderProgram_IsReplaced_ThoughItHandsNothingOver() {
			using TestRelease testRelease=new TestRelease("signedonly-older");
			byte[] arrayKey=testRelease.TrustedKeyStore.GetTrustedKey()!;
			string folderDownload=Path.Combine(testRelease.FolderRoot,"ForkRelease");
			Assert.IsFalse(SignedReleasesOnly.IsHandingOver(testRelease.FolderProgram));
			Assert.AreEqual("",SignedReleasesOnly.CheckInCopier(testRelease.ManifestBytes,folderDownload,testRelease.FolderProgram,arrayKey));
			File.Copy(typeof(TestRelease).Assembly.Location,Path.Combine(testRelease.FolderProgram,PROGRAM),true);
			Assert.IsFalse(SignedReleasesOnly.IsHandingOver(testRelease.FolderProgram),"A program without the mark.");
			File.Copy(typeof(SignedReleasesOnly).Assembly.Location,Path.Combine(testRelease.FolderProgram,PROGRAM),true);
			Assert.IsTrue(SignedReleasesOnly.IsHandingOver(testRelease.FolderProgram),"The program of this release has the mark.");
			Assert.AreEqual(UpdaterCodes.NOT_SIGNED,SignedReleasesOnly.CheckInCopier(testRelease.ManifestBytes,folderDownload,testRelease.FolderProgram,arrayKey));
		}

		///<summary>A computer that comes back from a pause closes the program for a new release, but not for one that it may not install.</summary>
		[TestMethod]
		public void ARunningProgram_GoesOn_WhileTheRefusedReleaseIsPublished() {
			ReleaseIdentity releaseIdentityRunning=new ReleaseIdentity { ReleaseVersion="0.6",BuildId=new string('a',64),BuildUtc=new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc) };
			ReleaseIdentity releaseIdentityNew=new ReleaseIdentity { ReleaseVersion="0.7",BuildId=new string('b',64),BuildUtc=new DateTime(2026,12,20,0,0,0,DateTimeKind.Utc) };
			ForkDbState forkDbState=GetState(releaseIdentityNew);
			RunningProgramCheck Judge() => RunningProgramCheck.Judge(new RunningProgramFacts { State=forkDbState,FuncGetManifest=x => new ReleaseManifest { ReleaseVersion=x.ReleaseVersion,BuildId=x.BuildId,
				BuildUtc=releaseIdentityNew.BuildUtc } },releaseIdentityRunning,"Open PMS");
			RunningProgramCheck runningProgramCheck=Judge();
			Assert.IsTrue(runningProgramCheck.IsNewBuildPublished,runningProgramCheck.Message);
			Assert.AreEqual(releaseIdentityNew.BuildId,runningProgramCheck.BuildIdPublished);
			SignedReleasesOnly.NoteRefused(releaseIdentityNew.BuildId);
			Assert.IsTrue(Judge().CanGoOn);
			SignedReleasesOnly.NoteRefused(new string('c',64));
			Assert.IsFalse(Judge().CanGoOn,"Another one was refused: this one is asked about.");
		}

		private static ForkDbState GetState(ReleaseIdentity releaseIdentityPublished) {
			IForkMigrationRunner runner=ForkMigrationHandOff.Runner;
			return OpenPmsDentalBusiness.Api.ProgramGate.GetState(new OpenPmsDentalBusiness.Api.SystemProgramStatus { DataBaseVersion="99.0.0.0",ProgramVersion="99.0.0.0",SchemaLevel=runner.LatestLevel,
				SchemaCompat="25.3.48",AdoptedFrom="source=25.3.48.0;started=2026-10-19T00:00:00Z;adopted=2026-10-19T00:01:00Z",MigrationsApplied=runner.GetLevels(),
				ReleaseVersion=releaseIdentityPublished.ReleaseVersion,BuildId=releaseIdentityPublished.BuildId });
		}

		[TestMethod]
		public void Publishing_WithoutTheKey_IsRefused_InPlaceOfAWarning() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			ReleaseKeyRow releaseKeyRow=ReleaseKeyRow.Create(ecdsa.ExportSubjectPublicKeyInfo(),ReleaseKeyProvider.Software,"SERVER1",new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc));
			Assert.AreEqual("",ReleaseKeys.GetUnsignedRefusal(null,x => false),"No key: published unsigned, as today.");
			Assert.AreEqual("",ReleaseKeys.GetUnsignedRefusal(releaseKeyRow,x => x=="SERVER1"));
			string refusal=ReleaseKeys.GetUnsignedRefusal(releaseKeyRow,x => false);
			StringAssert.Contains(refusal,"Publish it on SERVER1.");
			StringAssert.Contains(refusal,"It was not published.");
		}
	}
}

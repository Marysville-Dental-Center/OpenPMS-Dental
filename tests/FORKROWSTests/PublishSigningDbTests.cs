// UPDATE-SVC (docs/specs/update-service.md sections 4 and 5) on FORK-ROWS' scratch database: the release key row and the signature row in
// forkreleasepart (types 5 and 4), and a publish that signs with the key of this computer, publishes unsigned without a key, refuses to publish
// when signing fails, and writes no signature to documentmisc. A key in memory signs; no signer helper, no elevation. Synthetic files only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace FORKROWSTests {
	[TestClass]
	public class PublishSigningDbTests {
		private readonly List<string> _listFolders=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			ForkRowsDb.Begin();
			ForkRowsDb.Execute("DELETE FROM forkreleasepart");
			ForkRowsDb.Execute("DELETE FROM documentmisc WHERE DocMiscType IN (100,101,102,103)");
			SignedReleasesOnly.FuncTrustedKeyOverride=() => null;//whatever key an administrator confirmed on the computer of the tests
		}

		[TestCleanup]
		public void TestCleanup() {
			SignedReleasesOnly.FuncTrustedKeyOverride=null;
			SignedReleasesOnly.FuncIsOnOverride=null;
			foreach(string folder in _listFolders) {
				try {
					Directory.Delete(folder,true);
				}
				catch(IOException) {
					//Left in the temp folder.
				}
			}
		}

		private string NewFolder() {
			string folder=Path.Combine(Path.GetTempPath(),"forkrows_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			_listFolders.Add(folder);
			File.WriteAllText(Path.Combine(folder,"OpenPmsDental.exe"),"synthetic program "+Guid.NewGuid());
			File.WriteAllText(Path.Combine(folder,"UpdateFileCopier.exe"),"synthetic copier");
			return folder;
		}

		private static ReleaseIdentity Identity(string folder) {
			return new ReleaseIdentity { ReleaseVersion="0.0",BuildId=ForkReleases.ComputeBuildId(folder) };
		}

		private static ReleasePublishSigner Signer(ECDsa ecdsa,bool isThisComputer=true) {
			return new ReleasePublishSigner {
				FuncSign=(arrayManifest,shortFingerprint) => {
					Assert.AreEqual(ReleaseSigning.ShortFingerprint(ReleaseSigning.ComputeFingerprint(ecdsa.ExportSubjectPublicKeyInfo())),shortFingerprint);
					return ReleaseSignResult.Signed(ReleaseSigning.SignManifest(ecdsa,arrayManifest),ecdsa.ExportSubjectPublicKeyInfo());
				},
				FuncIsThisComputer=x => isThisComputer && x=="SERVER1",
			};
		}

		private static void PublishKeyRow(ECDsa ecdsa) {
			ReleaseKeyRow releaseKeyRow=ReleaseKeyRow.Create(ecdsa.ExportSubjectPublicKeyInfo(),ReleaseKeyProvider.Platform,"SERVER1",
				new DateTime(2026,12,13,18,4,11,DateTimeKind.Utc));
			ForkReleaseParts.ReplaceReleaseKey(ReleaseSigning.EncodeRow(releaseKeyRow.Serialize()));
		}

		[TestMethod]
		public void ReleaseKeyRow_IsOneRowOfType5_ReplacedInPlace() {
			Assert.IsNull(ReleaseKeys.GetPublishedKeyRow());
			using ECDsa ecdsa1=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			using ECDsa ecdsa2=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			PublishKeyRow(ecdsa1);
			PublishKeyRow(ecdsa2);
			Assert.AreEqual("1",ForkRowsDb.Scalar("SELECT COUNT(*) FROM forkreleasepart WHERE PartType=5"));
			Assert.AreEqual(ForkReleaseParts.FILE_NAME_RELEASE_KEY,ForkRowsDb.Scalar("SELECT FileName FROM forkreleasepart WHERE PartType=5"));
			Assert.AreEqual(ReleaseSigning.ComputeFingerprint(ecdsa2.ExportSubjectPublicKeyInfo()),ReleaseKeys.GetPublishedKeyRow()!.Fingerprint);
			Assert.AreEqual("0",ForkRowsDb.Scalar("SELECT COUNT(*) FROM documentmisc WHERE DocMiscType IN (100,101,102,103)"),"The key is never in documentmisc.");
		}

		///<summary>UPDATE-API, section 5: the published signature lies beside the download for the elevated copier. Once only signed releases are installed, one that this computer may not install is not
		///even downloaded.</summary>
		[TestMethod]
		public void Download_HandsTheSignatureOver_AndARefusedReleaseIsNotDownloaded() {
			string folder=NewFolder();
			string folderDownload=Path.Combine(NewFolder(),"ForkRelease");
			string pathSignature=SignedReleasesOnly.GetPathSignature(folderDownload);
			try {
				ForkReleases.Publish(folder,Identity(folder),"SERVER1",new DateTime(2026,12,13,9,30,0,DateTimeKind.Utc));
				SignedReleasesOnly.FuncIsOnOverride=() => true;
				ReleaseDownloadResult releaseDownloadResult=ForkReleases.DownloadAndVerify(folderDownload);
				Assert.IsTrue(releaseDownloadResult.IsOk,"A practice without a key goes on as before. "+string.Join(" ",releaseDownloadResult.ListProblems));
				Assert.IsFalse(File.Exists(pathSignature));
				SignedReleasesOnly.FuncIsOnOverride=() => false;
				using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
				PublishKeyRow(ecdsa);
				ForkReleases.Publish(folder,Identity(folder),"SERVER1",new DateTime(2026,12,13,9,40,0,DateTimeKind.Utc),Signer(ecdsa));
				Assert.IsTrue(ForkReleases.DownloadAndVerify(folderDownload).IsOk);
				Assert.AreEqual(ReleaseSigning.DecodeRow(ForkReleaseParts.GetSingle(ForkReleasePartType.ProgramManifestSignature)!.RawBase64),File.ReadAllText(pathSignature));
				Directory.Delete(folderDownload,true);
				SignedReleasesOnly.FuncIsOnOverride=() => true;
				releaseDownloadResult=ForkReleases.DownloadAndVerify(folderDownload);
				Assert.AreEqual(UpdaterCodes.NO_TRUSTED_KEY,releaseDownloadResult.CodeRefused);
				Assert.IsFalse(releaseDownloadResult.IsOk);
				Assert.IsFalse(Directory.Exists(folderDownload),"Nothing was downloaded.");
			}
			finally {
				SignedReleasesOnly.FuncIsOnOverride=null;
				File.Delete(pathSignature);
			}
		}

		[TestMethod]
		public void Publish_WithTheKeyOfThisComputer_WritesASignatureOfTheManifestRow() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			PublishKeyRow(ecdsa);
			string folder=NewFolder();
			ReleaseManifest releaseManifest=ForkReleases.Publish(folder,Identity(folder),"SERVER1",new DateTime(2026,12,13,9,30,0,DateTimeKind.Utc),Signer(ecdsa));
			Assert.IsTrue(releaseManifest.IsSigned);
			ForkReleasePart forkReleasePartManifest=ForkReleaseParts.GetManifest(isRuntime:false)!;
			ForkReleasePart forkReleasePartSignature=ForkReleaseParts.GetSingle(ForkReleasePartType.ProgramManifestSignature)!;
			Assert.AreEqual(ForkReleaseParts.FILE_NAME_PROGRAM_SIGNATURE,forkReleasePartSignature.FileName);
			byte[] arrayManifest=Convert.FromBase64String(forkReleasePartManifest.RawBase64);
			Assert.AreEqual(PublishedSignatureState.SignedWithPublishedKey,
				ReleaseKeys.GetPublishedSignatureState(arrayManifest,ReleaseSigning.DecodeRow(forkReleasePartSignature.RawBase64),ReleaseKeys.GetPublishedKeyRow()));
			Assert.IsTrue(forkReleasePartSignature.ForkReleasePartNum<forkReleasePartManifest.ForkReleasePartNum,
				"The signature row is written before the manifest row, so a reader never finds a new manifest beside an old signature.");
			Assert.AreEqual("0",ForkRowsDb.Scalar("SELECT COUNT(*) FROM documentmisc WHERE FileName='"+ForkReleaseParts.FILE_NAME_PROGRAM_SIGNATURE+"'"),
				"Releases before UPDATE-SVC get no signature.");
			Assert.AreEqual("1",ForkRowsDb.Scalar("SELECT COUNT(*) FROM forkreleasepart WHERE PartType=4"));
		}

		[TestMethod]
		public void Publish_WithoutAKey_IsUnsigned_AndRemovesAnOldSignature() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			PublishKeyRow(ecdsa);
			string folder=NewFolder();
			ForkReleases.Publish(folder,Identity(folder),"SERVER1",new DateTime(2026,12,13,9,30,0,DateTimeKind.Utc),Signer(ecdsa));
			Assert.AreEqual("1",ForkRowsDb.Scalar("SELECT COUNT(*) FROM forkreleasepart WHERE PartType=4"));
			ForkRowsDb.Execute("DELETE FROM forkreleasepart WHERE PartType=5");
			string folder2=NewFolder();
			ReleaseManifest releaseManifest=ForkReleases.Publish(folder2,Identity(folder2),"SERVER1",new DateTime(2026,12,13,10,0,0,DateTimeKind.Utc),
				Signer(ecdsa));
			Assert.IsFalse(releaseManifest.IsSigned);
			Assert.AreEqual("0",ForkRowsDb.Scalar("SELECT COUNT(*) FROM forkreleasepart WHERE PartType=4"),"No old signature beside a new manifest.");
		}

		///<summary>With signed releases only, as in this build, nobody is asked: a release that this computer can't sign isn't published.</summary>
		[TestMethod]
		public void Publish_WhenSigningFails_PublishesNothing_AgreedOnlyWhileUnsignedOnesGoIn() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			PublishKeyRow(ecdsa);
			string folderOld=NewFolder();
			ForkReleases.Publish(folderOld,Identity(folderOld),"SERVER1",new DateTime(2026,12,13,9,30,0,DateTimeKind.Utc),Signer(ecdsa));
			string partsBefore=ForkRowsDb.Scalar("SELECT GROUP_CONCAT(ForkReleasePartNum,':',PartType,':',MD5(RawBase64) ORDER BY ForkReleasePartNum) FROM forkreleasepart");
			string folder=NewFolder();
			ReleasePublishSigner releasePublishSignerFailing=new ReleasePublishSigner {
				FuncSign=(x,y) => ReleaseSignResult.Failed("The administrator prompt was cancelled."),
				FuncIsThisComputer=x => x=="SERVER1",
				FuncConfirmUnsigned=null,//A silent run.
			};
			Assert.ThrowsExactly<ReleaseSigningException>(() => ForkReleases.Publish(folder,Identity(folder),"SERVER1",DateTime.UtcNow,releasePublishSignerFailing));
			Assert.AreEqual(partsBefore,ForkRowsDb.Scalar("SELECT GROUP_CONCAT(ForkReleasePartNum,':',PartType,':',MD5(RawBase64) ORDER BY ForkReleasePartNum) "
				+"FROM forkreleasepart"),"Nothing was replaced.");
			List<string> listQuestions=new List<string>();
			releasePublishSignerFailing.FuncConfirmUnsigned=question => { listQuestions.Add(question); return true; };
			Assert.ThrowsExactly<ReleaseSigningException>(() => ForkReleases.Publish(folder,Identity(folder),"SERVER1",DateTime.UtcNow,releasePublishSignerFailing));
			Assert.ThrowsExactly<ReleaseSigningException>(() => ForkReleases.Publish(folder,Identity(folder),"WORKSTATION2",DateTime.UtcNow,Signer(ecdsa,isThisComputer:false)),
				"Another computer holds the key.");
			Assert.AreEqual(0,listQuestions.Count);
			Assert.AreEqual(partsBefore,ForkRowsDb.Scalar("SELECT GROUP_CONCAT(ForkReleasePartNum,':',PartType,':',MD5(RawBase64) ORDER BY ForkReleasePartNum) "
				+"FROM forkreleasepart"),"Nothing was replaced.");
			SignedReleasesOnly.FuncIsOnOverride=() => false;
			ReleaseManifest releaseManifest=ForkReleases.Publish(folder,Identity(folder),"SERVER1",DateTime.UtcNow,releasePublishSignerFailing);
			Assert.IsFalse(releaseManifest.IsSigned);
			Assert.AreEqual(1,listQuestions.Count);
			Assert.AreEqual("0",ForkRowsDb.Scalar("SELECT COUNT(*) FROM forkreleasepart WHERE PartType=4"));
			//Another computer holds the key: unsigned, without asking (the warning came before).
			string folder3=NewFolder();
			ReleaseManifest releaseManifestOther=ForkReleases.Publish(folder3,Identity(folder3),"WORKSTATION2",DateTime.UtcNow,Signer(ecdsa,isThisComputer:false));
			Assert.IsFalse(releaseManifestOther.IsSigned);
		}
	}
}

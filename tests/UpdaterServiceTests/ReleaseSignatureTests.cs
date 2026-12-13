// The signature of a release manifest and its rows (UPDATE-SVC, docs/specs/update-service.md sections 4.4, 5.3 to 5.5): sign and verify, the
// checks of a signature row (one changed byte, a changed signature, the wrong key, no row, a stale row, no domain prefix), the refusals of
// both row formats, the fingerprint's forms, and the publish question's warning where this computer cannot sign. Keys in memory only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace UpdaterServiceTests {
	[TestClass]
	public class ReleaseSignatureTests {
		private static readonly byte[] _arrayManifest=Encoding.UTF8.GetBytes("Format=1\nProduct=OpenPmsDental\nReleaseVersion=0.4\nBuildId=5c2e9b17d3f0\n");

		private static string SignatureRow(ECDsa ecdsa,byte[] arrayManifest) {
			return ReleaseSignatureRow.Create(arrayManifest,ReleaseSigning.SignManifest(ecdsa,arrayManifest),ecdsa.ExportSubjectPublicKeyInfo()).Serialize();
		}

		[TestMethod]
		public void Check_OkOnlyForTheSameBytes_TheSameKey_AndAValidSignature() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			using ECDsa ecdsaOther=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			byte[] arrayKey=ecdsa.ExportSubjectPublicKeyInfo();
			string row=SignatureRow(ecdsa,_arrayManifest);
			Assert.AreEqual(ReleaseSignatureCheck.Ok,ReleaseSigning.Check(arrayKey,_arrayManifest,row));
			byte[] arrayChanged=(byte[])_arrayManifest.Clone();
			arrayChanged[arrayChanged.Length-2]^=1;
			Assert.AreEqual(ReleaseSignatureCheck.NotSigned,ReleaseSigning.Check(arrayKey,arrayChanged,row),"A stale row (another manifest's hash).");
			Assert.AreEqual(ReleaseSignatureCheck.NotSigned,ReleaseSigning.Check(arrayKey,_arrayManifest,null));
			Assert.AreEqual(ReleaseSignatureCheck.NotSigned,ReleaseSigning.Check(arrayKey,_arrayManifest,"Format=1\n"));
			Assert.AreEqual(ReleaseSignatureCheck.OtherKey,ReleaseSigning.Check(ecdsaOther.ExportSubjectPublicKeyInfo(),_arrayManifest,row));
			//The row names the trusted key and this manifest, but the signature is changed, or was made over the changed bytes.
			ReleaseSignatureRow releaseSignatureRow=ReleaseSignatureRow.Parse(row);
			releaseSignatureRow.Signature[5]^=1;
			Assert.AreEqual(ReleaseSignatureCheck.WrongSignature,ReleaseSigning.Check(arrayKey,_arrayManifest,releaseSignatureRow.Serialize()));
			ReleaseSignatureRow releaseSignatureRowSwapped=ReleaseSignatureRow.Create(_arrayManifest,ReleaseSigning.SignManifest(ecdsa,arrayChanged),arrayKey);
			Assert.AreEqual(ReleaseSignatureCheck.WrongSignature,ReleaseSigning.Check(arrayKey,_arrayManifest,releaseSignatureRowSwapped.Serialize()));
			//A signature over the bare bytes, without the domain prefix, never verifies.
			byte[] arrayBare=ecdsa.SignData(_arrayManifest,HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
			Assert.IsFalse(ReleaseSigning.VerifyManifest(arrayKey,_arrayManifest,arrayBare));
			Assert.IsTrue(ReleaseSigning.VerifyManifest(arrayKey,_arrayManifest,ReleaseSigning.SignManifest(ecdsa,_arrayManifest)));
			StringAssert.StartsWith(Encoding.UTF8.GetString(ReleaseSigning.BuildSignedMessage(_arrayManifest)),"Open PMS - Dental release manifest 1\n");
			Assert.AreEqual(64,ReleaseSigning.SignManifest(ecdsa,_arrayManifest).Length,"IEEE P1363: r then s.");
		}

		[TestMethod]
		public void VerifyManifest_IsFalseForAnyMalformedInput() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			byte[] arraySignature=ReleaseSigning.SignManifest(ecdsa,_arrayManifest);
			Assert.IsFalse(ReleaseSigning.VerifyManifest(new byte[] { 1,2,3 },_arrayManifest,arraySignature));
			Assert.IsFalse(ReleaseSigning.VerifyManifest(ecdsa.ExportSubjectPublicKeyInfo(),_arrayManifest,new byte[63]));
			Assert.IsFalse(ReleaseSigning.VerifyManifest(ecdsa.ExportSubjectPublicKeyInfo(),_arrayManifest,new byte[0]));
			using ECDsa ecdsa384=ECDsa.Create(ECCurve.NamedCurves.nistP384);
			Assert.ThrowsExactly<CryptographicException>(() => ReleaseSigning.ImportPublicKey(ecdsa384.ExportSubjectPublicKeyInfo()),"Only P-256.");
		}

		[TestMethod]
		public void Rows_RefuseBadBase64_WrongLengths_UnknownAndRepeatedKeys() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			string row=SignatureRow(ecdsa,_arrayManifest);
			Assert.IsNotNull(ReleaseSignatureRow.TryParse(row));
			foreach(string bad in new[] {
				row.Replace("Format=1","Format=2"),
				row.Replace("Algorithm=ECDSA-P256-SHA256","Algorithm=RSA"),
				row+"Extra=1\n",
				row+"Format=1\n",
				row.Replace("Signature=","Signature=!!"),
				row.Replace("Signature=","Signature=AAAA"),
				row.Replace("KeyFingerprint=","KeyFingerprint=x"),
				"",
				new string('#',ReleaseSigning.MAX_ROW_CHARS+1),
			}) {
				Assert.IsNull(ReleaseSignatureRow.TryParse(bad),bad.Length>200 ? "long" : bad);
			}
			ReleaseKeyRow releaseKeyRow=ReleaseKeyRow.Create(ecdsa.ExportSubjectPublicKeyInfo(),ReleaseKeyProvider.Software,"SERVER1",
				new DateTime(2026,12,13,18,4,11,DateTimeKind.Utc));
			string keyRow=releaseKeyRow.Serialize();
			ReleaseKeyRow? releaseKeyRowParsed=ReleaseKeyRow.TryParse(keyRow);
			Assert.IsNotNull(releaseKeyRowParsed);
			Assert.AreEqual(releaseKeyRow.Fingerprint,releaseKeyRowParsed!.Fingerprint);
			Assert.AreEqual("SERVER1",releaseKeyRowParsed.Computer);
			Assert.AreEqual(ReleaseKeyProvider.Software,releaseKeyRowParsed.Provider);
			using ECDsa ecdsaOther=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			string otherFingerprint=ReleaseSigning.ComputeFingerprint(ecdsaOther.ExportSubjectPublicKeyInfo());
			Assert.IsNull(ReleaseKeyRow.TryParse(keyRow.Replace(releaseKeyRow.Fingerprint,otherFingerprint)),"The fingerprint must be the key's.");
			Assert.IsNull(ReleaseKeyRow.TryParse(keyRow+"Computer=OTHER\n"));
			Assert.IsNull(ReleaseSigning.DecodeRow("not base64!"));
			Assert.IsNull(ReleaseSigning.DecodeRow(Convert.ToBase64String(new byte[] { 0xff,0xfe,0xfd })),"Not UTF-8.");
			Assert.AreEqual(keyRow,ReleaseSigning.DecodeRow(ReleaseSigning.EncodeRow(keyRow)));
		}

		[TestMethod]
		public void Fingerprint_IsTheSha256OfTheKey_InGroupsOfFour_AndItsShortForm() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			byte[] arrayKey=ecdsa.ExportSubjectPublicKeyInfo();
			string fingerprint=ReleaseSigning.ComputeFingerprint(arrayKey);
			Assert.AreEqual(Convert.ToHexString(SHA256.HashData(arrayKey)).ToLowerInvariant(),fingerprint);
			string formatted=ReleaseSigning.FormatFingerprint(fingerprint);
			Assert.AreEqual(8,formatted.Split(' ').Length,"Eight groups of four: the first 32 hex digits people compare.");
			Assert.AreEqual(formatted.ToUpperInvariant(),formatted);
			Assert.AreEqual(fingerprint.Substring(0,32),ReleaseSigning.ShortFingerprint(fingerprint));
			Assert.IsTrue(SignerProtocol.IsShortFingerprint(ReleaseSigning.ShortFingerprint(fingerprint)));
		}

		[TestMethod]
		public void PublishWarning_OnlyWhereAnotherComputerHoldsTheKey() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			ReleaseKeyRow releaseKeyRow=ReleaseKeyRow.Create(ecdsa.ExportSubjectPublicKeyInfo(),ReleaseKeyProvider.Platform,"SERVER1",
				new DateTime(2026,12,13,18,4,11,DateTimeKind.Utc));
			Func<string,bool> funcOnServer=x => x=="SERVER1";
			Func<string,bool> funcOnWorkstation=x => x=="WORKSTATION2";
			Assert.AreEqual(ReleaseSigningPlan.NoKey,ReleaseKeys.GetSigningPlan(null,funcOnServer));
			Assert.AreEqual(ReleaseSigningPlan.ThisComputer,ReleaseKeys.GetSigningPlan(releaseKeyRow,funcOnServer));
			Assert.AreEqual(ReleaseSigningPlan.OtherComputer,ReleaseKeys.GetSigningPlan(releaseKeyRow,funcOnWorkstation));
			Assert.AreEqual("",ReleaseKeys.GetUnsignedWarning(null,funcOnWorkstation));
			Assert.AreEqual("",ReleaseKeys.GetUnsignedWarning(releaseKeyRow,funcOnServer));
			string warning=ReleaseKeys.GetUnsignedWarning(releaseKeyRow,funcOnWorkstation);
			StringAssert.Contains(warning,ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint));
			StringAssert.Contains(warning,"on SERVER1");
			Assert.AreEqual("",ReleaseKeys.GetAttestationReminder(null));
			StringAssert.Contains(ReleaseKeys.GetAttestationReminder(releaseKeyRow),"gh attestation verify");
			StringAssert.Contains(ReleaseKeys.GetUnsignedQuestion("the administrator prompt was cancelled"),"Publish it without a signature?");
		}
	}
}

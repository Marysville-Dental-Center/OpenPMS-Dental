// The office's release key and the signature of a published release manifest (UPDATE-SVC, docs/specs/update-service.md sections 4 to 6): the
// rows' formats, the fingerprint, signing and checking, and the one trust the updater service uses (IReleaseTrust, section 6.8).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace OpenPmsDentalBusiness {
	///<summary>The result of checking a manifest's signature row against a public key.</summary>
	public enum ReleaseSignatureCheck {
		///<summary>Signed with the key, and the signature verifies over the manifest's bytes.</summary>
		Ok,
		///<summary>No signature row, an unreadable one, or one made for another manifest (a stale row).</summary>
		NotSigned,
		///<summary>Signed with a key of another fingerprint.</summary>
		OtherKey,
		///<summary>The key's fingerprint, but the signature does not verify over these bytes.</summary>
		WrongSignature,
	}

	///<summary>Signing and checking a release manifest with the office's release key: ECDSA P-256 with SHA-256, the signature in IEEE P1363 form (r
	///then s, 64 bytes), over a domain prefix and the manifest's bytes as published (design section 5.3).</summary>
	public static class ReleaseSigning {
		public const int FORMAT=1;
		public const string ALGORITHM="ECDSA-P256-SHA256";
		///<summary>Prefixed to the manifest's bytes before signing, so the signature never stands in for one of another kind.</summary>
		public const string MANIFEST_DOMAIN="Open PMS - Dental release manifest 1\n";
		///<summary>The OID of the NIST P-256 curve.</summary>
		public const string P256_OID="1.2.840.10045.3.1.7";
		///<summary>The file name of the signature row (ForkReleasePartType.ProgramManifestSignature).</summary>
		public const string SIGNATURE_FILE_NAME="ForkRelease.manifest.sig";
		///<summary>The file name of the public key row (ForkReleasePartType.ReleaseKey).</summary>
		public const string KEY_FILE_NAME="ReleaseKey.txt";
		///<summary>The longest row text either row may have; anything longer is refused unread.</summary>
		public const int MAX_ROW_CHARS=8192;
		///<summary>A P-256 SubjectPublicKeyInfo is 91 bytes; anything far from that is refused.</summary>
		public const int MAX_PUBLIC_KEY_BYTES=200;
		public const int SIGNATURE_BYTES=64;

		///<summary>The key's fingerprint: lower-case hex SHA-256 of its SubjectPublicKeyInfo (64 digits).</summary>
		public static string ComputeFingerprint(byte[] arrayPublicKey) {
			return ReleaseManifest.ComputeSha256(arrayPublicKey);
		}

		///<summary>What people compare: the first 128 bits of the fingerprint as 32 upper-case hex digits in eight groups of four, for example
		///"3F2A 91C0 7B1E 44D2 0C9A E851 6F07 B3D8". "" for a value that is not hex of at least 32 digits.</summary>
		public static string FormatFingerprint(string fingerprint) {
			if(fingerprint==null || fingerprint.Length<32 || !fingerprint.All(x => Uri.IsHexDigit(x))) {
				return "";
			}
			string value=fingerprint.Substring(0,32).ToUpperInvariant();
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=0;i<32;i+=4) {
				if(i>0) {
					stringBuilder.Append(' ');
				}
				stringBuilder.Append(value,i,4);
			}
			return stringBuilder.ToString();
		}

		///<summary>The fingerprint as the signer's command line takes it: the first 32 hex digits, lower case.</summary>
		public static string ShortFingerprint(string fingerprint) {
			return fingerprint==null || fingerprint.Length<32 ? "" : fingerprint.Substring(0,32).ToLowerInvariant();
		}

		///<summary>The bytes that are signed: the domain prefix, then the manifest's bytes.</summary>
		public static byte[] BuildSignedMessage(byte[] arrayManifest) {
			byte[] arrayPrefix=Encoding.UTF8.GetBytes(MANIFEST_DOMAIN);
			byte[] arrayMessage=new byte[arrayPrefix.Length+arrayManifest.Length];
			Buffer.BlockCopy(arrayPrefix,0,arrayMessage,0,arrayPrefix.Length);
			Buffer.BlockCopy(arrayManifest,0,arrayMessage,arrayPrefix.Length,arrayManifest.Length);
			return arrayMessage;
		}

		///<summary>Signs the manifest's bytes with the key (tests pass a key made in memory; the signer helper a CNG key).</summary>
		public static byte[] SignManifest(ECDsa ecdsa,byte[] arrayManifest) {
			return ecdsa.SignData(BuildSignedMessage(arrayManifest),HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
		}

		///<summary>An ECDSA key from a P-256 SubjectPublicKeyInfo. Throws CryptographicException for anything else (another curve, another
		///algorithm, trailing bytes).</summary>
		public static ECDsa ImportPublicKey(byte[] arrayPublicKey) {
			if(arrayPublicKey==null || arrayPublicKey.Length==0 || arrayPublicKey.Length>MAX_PUBLIC_KEY_BYTES) {
				throw new CryptographicException("The release key has the wrong length.");
			}
			ECDsa ecdsa=ECDsa.Create();
			try {
				ecdsa.ImportSubjectPublicKeyInfo(arrayPublicKey,out int bytesRead);
				if(bytesRead!=arrayPublicKey.Length) {
					throw new CryptographicException("The release key has trailing bytes.");
				}
				ECParameters ecParameters=ecdsa.ExportParameters(includePrivateParameters:false);
				if(ecParameters.Curve.Oid?.Value!=P256_OID && ecParameters.Curve.Oid?.FriendlyName!="nistP256" && ecParameters.Curve.Oid?.FriendlyName!="ECDSA_P256") {
					throw new CryptographicException("The release key is not on the P-256 curve.");
				}
				return ecdsa;
			}
			catch {
				ecdsa.Dispose();
				throw;
			}
		}

		///<summary>True when the signature verifies over the manifest's bytes with the public key. False for any malformed input.</summary>
		public static bool VerifyManifest(byte[] arrayPublicKey,byte[] arrayManifest,byte[] arraySignature) {
			if(arraySignature==null || arraySignature.Length!=SIGNATURE_BYTES || arrayManifest==null) {
				return false;
			}
			try {
				using ECDsa ecdsa=ImportPublicKey(arrayPublicKey);
				return ecdsa.VerifyData(BuildSignedMessage(arrayManifest),arraySignature,HashAlgorithmName.SHA256,
					DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
			}
			catch(CryptographicException) {
				return false;
			}
		}

		///<summary>Checks the signature row (its text, null when there is none) of the manifest's bytes against the trusted public key: NotSigned
		///for no row, an unreadable one or one of another manifest; OtherKey for another fingerprint; WrongSignature when it does not verify.
		///</summary>
		public static ReleaseSignatureCheck Check(byte[] arrayTrustedKey,byte[] arrayManifest,string? signatureRowText) {
			ReleaseSignatureRow? releaseSignatureRow=ReleaseSignatureRow.TryParse(signatureRowText);
			if(releaseSignatureRow==null || releaseSignatureRow.ManifestSha256!=ReleaseManifest.ComputeSha256(arrayManifest)) {
				return ReleaseSignatureCheck.NotSigned;
			}
			if(releaseSignatureRow.KeyFingerprint!=ComputeFingerprint(arrayTrustedKey)) {
				return ReleaseSignatureCheck.OtherKey;
			}
			if(!VerifyManifest(arrayTrustedKey,arrayManifest,releaseSignatureRow.Signature)) {
				return ReleaseSignatureCheck.WrongSignature;
			}
			return ReleaseSignatureCheck.Ok;
		}

		///<summary>Parses "Key=Value" lines (a '#' starts a comment): each key at most once, only the allowed keys, every required key, a value of
		///one line. Throws FormatException.</summary>
		internal static Dictionary<string,string> ParseLines(string text,string what,string[] arrayAllowed,string[] arrayRequired) {
			if(text==null || text.Length>MAX_ROW_CHARS) {
				throw new FormatException("The "+what+" is empty or too long.");
			}
			Dictionary<string,string> dictValues=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(string lineRaw in text.Replace("\r\n","\n").Split('\n')) {
				string line=lineRaw.Trim();
				if(line=="" || line.StartsWith("#",StringComparison.Ordinal)) {
					continue;
				}
				int indexEquals=line.IndexOf('=');
				if(indexEquals<=0) {
					throw new FormatException("Bad "+what+" line.");
				}
				string key=line.Substring(0,indexEquals);
				if(!arrayAllowed.Contains(key,StringComparer.Ordinal)) {
					throw new FormatException("Unknown "+what+" key: "+key);
				}
				if(dictValues.ContainsKey(key)) {
					throw new FormatException("The "+what+" has "+key+" twice.");
				}
				dictValues[key]=line.Substring(indexEquals+1);
			}
			foreach(string key in arrayRequired) {
				if(!dictValues.ContainsKey(key)) {
					throw new FormatException("The "+what+" has no "+key+" line.");
				}
			}
			if(dictValues["Format"]!=FORMAT.ToString(CultureInfo.InvariantCulture)) {
				throw new FormatException("Unknown "+what+" format.");
			}
			if(dictValues.TryGetValue("Algorithm",out string? algorithm) && algorithm!=ALGORITHM) {
				throw new FormatException("Unknown "+what+" algorithm.");
			}
			return dictValues;
		}

		internal static byte[] ParseBase64(string value,string what,int maxBytes) {
			try {
				byte[] arrayBytes=Convert.FromBase64String(value);
				if(arrayBytes.Length==0 || arrayBytes.Length>maxBytes) {
					throw new FormatException("The "+what+" has the wrong length.");
				}
				return arrayBytes;
			}
			catch(FormatException) {
				throw new FormatException("The "+what+" is not base64.");
			}
		}

		internal static string ParseSha256(string value,string what) {
			if(!ReleaseManifest.IsSha256Hex(value)) {
				throw new FormatException("The "+what+" is not a SHA-256.");
			}
			return value.ToLowerInvariant();
		}

		///<summary>A row's text from its RawBase64, or null when it is not base64 of UTF-8 text of a sensible length.</summary>
		public static string? DecodeRow(string? rawBase64) {
			if(string.IsNullOrEmpty(rawBase64) || rawBase64!.Length>MAX_ROW_CHARS*2) {
				return null;
			}
			try {
				return new UTF8Encoding(false,true).GetString(Convert.FromBase64String(rawBase64));
			}
			catch(Exception ex) when(ex is FormatException || ex is ArgumentException) {
				return null;
			}
		}

		///<summary>A row's RawBase64 from its text.</summary>
		public static string EncodeRow(string text) {
			return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
		}
	}

	///<summary>The signature row of the published manifest (ForkReleasePartType.ProgramManifestSignature, design section 5.4): Format, Algorithm,
	///KeyFingerprint, ManifestSha256 and Signature.</summary>
	public class ReleaseSignatureRow {
		///<summary>Lower-case hex SHA-256 of the signing key's SubjectPublicKeyInfo.</summary>
		public string KeyFingerprint="";
		///<summary>Lower-case hex SHA-256 of the manifest's bytes. Only tells a stale row from a wrong one; the signature decides.</summary>
		public string ManifestSha256="";
		public byte[] Signature=new byte[0];

		public static ReleaseSignatureRow Create(byte[] arrayManifest,byte[] arraySignature,byte[] arrayPublicKey) {
			ReleaseSignatureRow releaseSignatureRow=new ReleaseSignatureRow();
			releaseSignatureRow.KeyFingerprint=ReleaseSigning.ComputeFingerprint(arrayPublicKey);
			releaseSignatureRow.ManifestSha256=ReleaseManifest.ComputeSha256(arrayManifest);
			releaseSignatureRow.Signature=arraySignature;
			return releaseSignatureRow;
		}

		public string Serialize() {
			return "# Signature of the published release manifest, made with the office's release key.\n"
				+"Format="+ReleaseSigning.FORMAT.ToString(CultureInfo.InvariantCulture)+"\n"
				+"Algorithm="+ReleaseSigning.ALGORITHM+"\n"
				+"KeyFingerprint="+KeyFingerprint+"\n"
				+"ManifestSha256="+ManifestSha256+"\n"
				+"Signature="+Convert.ToBase64String(Signature)+"\n";
		}

		///<summary>Parses the row's text. Throws FormatException for anything malformed.</summary>
		public static ReleaseSignatureRow Parse(string text) {
			Dictionary<string,string> dictValues=ReleaseSigning.ParseLines(text,"release signature",
				new[] { "Format","Algorithm","KeyFingerprint","ManifestSha256","Signature" },
				new[] { "Format","Algorithm","KeyFingerprint","ManifestSha256","Signature" });
			ReleaseSignatureRow releaseSignatureRow=new ReleaseSignatureRow();
			releaseSignatureRow.KeyFingerprint=ReleaseSigning.ParseSha256(dictValues["KeyFingerprint"],"key fingerprint");
			releaseSignatureRow.ManifestSha256=ReleaseSigning.ParseSha256(dictValues["ManifestSha256"],"manifest hash");
			releaseSignatureRow.Signature=ReleaseSigning.ParseBase64(dictValues["Signature"],"signature",ReleaseSigning.SIGNATURE_BYTES);
			if(releaseSignatureRow.Signature.Length!=ReleaseSigning.SIGNATURE_BYTES) {
				throw new FormatException("The signature has the wrong length.");
			}
			return releaseSignatureRow;
		}

		///<summary>Parse, or null for no text or anything malformed.</summary>
		public static ReleaseSignatureRow? TryParse(string? text) {
			if(text==null) {
				return null;
			}
			try {
				return Parse(text);
			}
			catch(FormatException) {
				return null;
			}
		}
	}

	///<summary>Where the office's release key is kept on the update server (design section 4.2).</summary>
	public enum ReleaseKeyProvider {
		///<summary>The Microsoft Platform Crypto Provider: the TPM.</summary>
		Platform,
		///<summary>The Microsoft Software Key Storage Provider, a non-exportable machine key.</summary>
		Software,
	}

	///<summary>The public part of the office's release key as published (ForkReleasePartType.ReleaseKey, design section 4.4): Format, Algorithm,
	///PublicKey (SubjectPublicKeyInfo), Fingerprint (its SHA-256), Provider, Computer and CreatedUtc.</summary>
	public class ReleaseKeyRow {
		public byte[] PublicKey=new byte[0];
		///<summary>Lower-case hex SHA-256 of PublicKey.</summary>
		public string Fingerprint="";
		public ReleaseKeyProvider Provider;
		///<summary>The computer the key was made on: the update server that holds it.</summary>
		public string Computer="";
		public DateTime CreatedUtc;

		public static ReleaseKeyRow Create(byte[] arrayPublicKey,ReleaseKeyProvider releaseKeyProvider,string computer,DateTime dateTimeUtc) {
			ReleaseKeyRow releaseKeyRow=new ReleaseKeyRow();
			releaseKeyRow.PublicKey=arrayPublicKey;
			releaseKeyRow.Fingerprint=ReleaseSigning.ComputeFingerprint(arrayPublicKey);
			releaseKeyRow.Provider=releaseKeyProvider;
			releaseKeyRow.Computer=ReleaseManifest.Clean(computer);
			releaseKeyRow.CreatedUtc=new DateTime(dateTimeUtc.Year,dateTimeUtc.Month,dateTimeUtc.Day,dateTimeUtc.Hour,dateTimeUtc.Minute,dateTimeUtc.Second,
				DateTimeKind.Utc);
			return releaseKeyRow;
		}

		public string Serialize() {
			return "# The office's release key: its public part. Only the update server holds the private key.\n"
				+"Format="+ReleaseSigning.FORMAT.ToString(CultureInfo.InvariantCulture)+"\n"
				+"Algorithm="+ReleaseSigning.ALGORITHM+"\n"
				+"PublicKey="+Convert.ToBase64String(PublicKey)+"\n"
				+"Fingerprint="+Fingerprint+"\n"
				+"Provider="+Provider+"\n"
				+"Computer="+ReleaseManifest.Clean(Computer)+"\n"
				+"CreatedUtc="+CreatedUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture)+"\n";
		}

		///<summary>Parses the row's text. Throws FormatException for anything malformed: a public key that is not P-256, a fingerprint that is not
		///its SHA-256, an unknown provider, a bad time, a computer name with characters a computer name never has.</summary>
		public static ReleaseKeyRow Parse(string text) {
			string[] arrayKeys=new[] { "Format","Algorithm","PublicKey","Fingerprint","Provider","Computer","CreatedUtc" };
			Dictionary<string,string> dictValues=ReleaseSigning.ParseLines(text,"release key",arrayKeys,arrayKeys);
			ReleaseKeyRow releaseKeyRow=new ReleaseKeyRow();
			releaseKeyRow.PublicKey=ReleaseSigning.ParseBase64(dictValues["PublicKey"],"release key",ReleaseSigning.MAX_PUBLIC_KEY_BYTES);
			try {
				using ECDsa ecdsa=ReleaseSigning.ImportPublicKey(releaseKeyRow.PublicKey);
			}
			catch(CryptographicException ex) {
				throw new FormatException(ex.Message);
			}
			releaseKeyRow.Fingerprint=ReleaseSigning.ParseSha256(dictValues["Fingerprint"],"key fingerprint");
			if(releaseKeyRow.Fingerprint!=ReleaseSigning.ComputeFingerprint(releaseKeyRow.PublicKey)) {
				throw new FormatException("The release key's fingerprint is not the SHA-256 of its public key.");
			}
			if(!Enum.TryParse(dictValues["Provider"],ignoreCase:false,out ReleaseKeyProvider releaseKeyProvider)
				|| !Enum.IsDefined(typeof(ReleaseKeyProvider),releaseKeyProvider) || dictValues["Provider"].Any(x => char.IsDigit(x)))
			{
				throw new FormatException("Unknown release key provider.");
			}
			releaseKeyRow.Provider=releaseKeyProvider;
			string computer=dictValues["Computer"];
			if(computer.Length==0 || computer.Length>255 || computer.Any(x => !(char.IsLetterOrDigit(x) || x=='-' || x=='_' || x=='.'))) {
				throw new FormatException("Bad computer name in the release key.");
			}
			releaseKeyRow.Computer=computer;
			if(!DateTime.TryParseExact(dictValues["CreatedUtc"],"yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture,
				DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out DateTime dateTimeCreated))
			{
				throw new FormatException("Bad creation time in the release key.");
			}
			releaseKeyRow.CreatedUtc=dateTimeCreated;
			return releaseKeyRow;
		}

		///<summary>Parse, or null for no text or anything malformed.</summary>
		public static ReleaseKeyRow? TryParse(string? text) {
			if(text==null) {
				return null;
			}
			try {
				return Parse(text);
			}
			catch(FormatException) {
				return null;
			}
		}
	}

	///<summary>What a trust answered: trusted, or the refusal code (UpdaterCodes) and a detail for the log (no value from the database).</summary>
	public class ReleaseTrustResult {
		public bool IsTrusted;
		public string RefusalCode="";
		public string Detail="";

		public static ReleaseTrustResult Trusted() {
			return new ReleaseTrustResult { IsTrusted=true };
		}

		public static ReleaseTrustResult Refused(string refusalCode,string detail) {
			return new ReleaseTrustResult { RefusalCode=refusalCode,Detail=detail };
		}
	}

	///<summary>Whose releases the updater service installs (design section 6.8). Everything that decides it is behind this interface, so the
	///project's code signature (section 12, not built) changes only the trust; the service's other checks, the known-newer rule among them, do not
	///depend on it.</summary>
	public interface IReleaseTrust {
		///<summary>A short name for the log ("office-key").</summary>
		string Name { get; }
		///<summary>The refusal codes this trust may answer; each is one of UpdaterCodes.</summary>
		IReadOnlyList<string> RefusalCodes { get; }
		///<summary>Before anything is downloaded: the manifest's bytes as published and the signature row's text (null when none).</summary>
		ReleaseTrustResult CheckManifest(byte[] arrayManifest,string? signatureRowText);
		///<summary>After the download and the manifest's hash checks: the downloaded folder.</summary>
		ReleaseTrustResult CheckFiles(string folder,ReleaseManifest releaseManifest);
		///<summary>What Help > Update shows of it, "" when it trusts nothing.</summary>
		string Describe();
	}

	///<summary>Where the updater keeps the one public key it trusts (design section 6.2): the registry on a workstation
	///(RegistryTrustedKeyStore), a file or memory in the tests.</summary>
	public interface ITrustedKeyStore {
		///<summary>The trusted key's SubjectPublicKeyInfo, null when none is trusted (or the value is unreadable).</summary>
		byte[]? GetTrustedKey();
		///<summary>Replaces the one trusted key. Only the elevated trust step calls it.</summary>
		void SetTrustedKey(byte[] arrayPublicKey);
		///<summary>Forgets the trusted key (the uninstaller).</summary>
		void Clear();
	}

	///<summary>The office's release key as the updater's trust (the owner, 2026-12-13: "Office key + attestations", "Exactly one key"): a release is
	///trusted when its manifest's signature row verifies with the one key in the trusted-key store.</summary>
	public class OfficeKeyTrust:IReleaseTrust {
		public const string NAME="office-key";
		private readonly ITrustedKeyStore _trustedKeyStore;

		public OfficeKeyTrust(ITrustedKeyStore trustedKeyStore) {
			_trustedKeyStore=trustedKeyStore;
		}

		public string Name {
			get { return NAME; }
		}

		public IReadOnlyList<string> RefusalCodes {
			get { return new[] { UpdaterCodes.NO_TRUSTED_KEY,UpdaterCodes.NOT_SIGNED,UpdaterCodes.OTHER_KEY,UpdaterCodes.WRONG_SIGNATURE }; }
		}

		public ReleaseTrustResult CheckManifest(byte[] arrayManifest,string? signatureRowText) {
			byte[]? arrayTrustedKey=_trustedKeyStore.GetTrustedKey();
			if(arrayTrustedKey==null) {
				return ReleaseTrustResult.Refused(UpdaterCodes.NO_TRUSTED_KEY,"This computer's updater trusts no release key.");
			}
			switch(ReleaseSigning.Check(arrayTrustedKey,arrayManifest,signatureRowText)) {
				case ReleaseSignatureCheck.Ok:
					return ReleaseTrustResult.Trusted();
				case ReleaseSignatureCheck.OtherKey:
					return ReleaseTrustResult.Refused(UpdaterCodes.OTHER_KEY,"The release is signed with another key.");
				case ReleaseSignatureCheck.WrongSignature:
					return ReleaseTrustResult.Refused(UpdaterCodes.WRONG_SIGNATURE,"The release's signature does not verify.");
				default:
					return ReleaseTrustResult.Refused(UpdaterCodes.NOT_SIGNED,"The release is not signed.");
			}
		}

		///<summary>Nothing more: the signed manifest names every file's SHA-256, which the download checked.</summary>
		public ReleaseTrustResult CheckFiles(string folder,ReleaseManifest releaseManifest) {
			return ReleaseTrustResult.Trusted();
		}

		public string Describe() {
			byte[]? arrayTrustedKey=_trustedKeyStore.GetTrustedKey();
			return arrayTrustedKey==null ? "" : ReleaseSigning.FormatFingerprint(ReleaseSigning.ComputeFingerprint(arrayTrustedKey));
		}
	}

	///<summary>A trusted-key store in memory (tests, and the trust step before it writes the registry).</summary>
	public class MemoryTrustedKeyStore:ITrustedKeyStore {
		private byte[]? _arrayKey;

		public byte[]? GetTrustedKey() {
			return _arrayKey;
		}

		public void SetTrustedKey(byte[] arrayPublicKey) {
			_arrayKey=arrayPublicKey;
		}

		public void Clear() {
			_arrayKey=null;
		}
	}

	///<summary>The answers of the updater service's pipe (docs/specs/update-service.md section 6.5): the fixed list of refusal codes and states.
	///Nothing else ever crosses the pipe.</summary>
	public static class UpdaterCodes {
		public const string BUSY="busy";
		public const string NO_TRUSTED_KEY="no-trusted-key";
		public const string NOT_SIGNED="not-signed";
		public const string OTHER_KEY="other-key";
		public const string WRONG_SIGNATURE="wrong-signature";
		public const string NOT_NEWER="not-newer";
		public const string NOTHING_TO_UPDATE="nothing-to-update";
		public const string DOWNLOAD_FAILED="download-failed";
		public const string CHECK_FAILED="check-failed";
		public const string UPDATER_PATH="updater-path";
		public const string OTHER_SERVICE="other-service";
		public const string OTHER_SESSION="other-session";
		public const string NOT_UNDER_PROGRAM_FILES="not-under-program-files";
		public const string NO_DATABASE="no-database";
		public const string COPY_FAILED="copy-failed";
		///<summary>The service's own codes; a trust adds its RefusalCodes (IReleaseTrust).</summary>
		public static readonly IReadOnlyList<string> ListServiceCodes=new[] { BUSY,NOT_NEWER,NOTHING_TO_UPDATE,DOWNLOAD_FAILED,CHECK_FAILED,UPDATER_PATH,
			OTHER_SERVICE,OTHER_SESSION,NOT_UNDER_PROGRAM_FILES,NO_DATABASE,COPY_FAILED };
		///<summary>Every code the pipe may answer: the service's and the office key trust's.</summary>
		public static readonly IReadOnlyList<string> ListAllCodes=ListServiceCodes.Concat(new[] { NO_TRUSTED_KEY,NOT_SIGNED,OTHER_KEY,WRONG_SIGNATURE })
			.ToArray();
		public const string STATE_IDLE="idle";
		public const string STATE_INSTALLING="installing";
		public const string STATE_LAST_FAILED="last-failed";
		public const string REQUEST_UPDATE="update";
		public const string REQUEST_STATUS="status";
		public const int MAX_REQUEST_BYTES=16;

		public static bool IsCode(string? code) {
			return code!=null && ListAllCodes.Contains(code,StringComparer.Ordinal);
		}
	}

	///<summary>One answer of the updater service's pipe (design section 6.5): "ok idle", "ok last-failed CODE", "ok installing" or "refused CODE".
	///</summary>
	public class UpdaterAnswer {
		public bool IsOk;
		///<summary>For ok: idle, last-failed or installing.</summary>
		public string State="";
		///<summary>For refused and last-failed: one of UpdaterCodes.</summary>
		public string Code="";

		public static UpdaterAnswer Idle() {
			return new UpdaterAnswer { IsOk=true,State=UpdaterCodes.STATE_IDLE };
		}

		public static UpdaterAnswer Installing() {
			return new UpdaterAnswer { IsOk=true,State=UpdaterCodes.STATE_INSTALLING };
		}

		public static UpdaterAnswer LastFailed(string code) {
			return new UpdaterAnswer { IsOk=true,State=UpdaterCodes.STATE_LAST_FAILED,Code=code };
		}

		public static UpdaterAnswer Refused(string code) {
			return new UpdaterAnswer { Code=code };
		}

		public string Format() {
			if(!IsOk) {
				return "refused "+Code;
			}
			return State==UpdaterCodes.STATE_LAST_FAILED ? "ok "+State+" "+Code : "ok "+State;
		}

		///<summary>Parses one answer line; null for anything not in the fixed list.</summary>
		public static UpdaterAnswer? Parse(string? line) {
			if(line==null || line.Length>64) {
				return null;
			}
			string[] arrayParts=line.Trim().Split(' ');
			if(arrayParts.Length==2 && arrayParts[0]=="ok" && (arrayParts[1]==UpdaterCodes.STATE_IDLE || arrayParts[1]==UpdaterCodes.STATE_INSTALLING)) {
				return new UpdaterAnswer { IsOk=true,State=arrayParts[1] };
			}
			if(arrayParts.Length==3 && arrayParts[0]=="ok" && arrayParts[1]==UpdaterCodes.STATE_LAST_FAILED && UpdaterCodes.IsCode(arrayParts[2])) {
				return LastFailed(arrayParts[2]);
			}
			if(arrayParts.Length==2 && arrayParts[0]=="refused" && UpdaterCodes.IsCode(arrayParts[1])) {
				return Refused(arrayParts[1]);
			}
			return null;
		}
	}

	///<summary>The signer helper's command line, pipe and answers (design section 5.3), shared by the helper and the program.</summary>
	public static class SignerProtocol {
		public const string VERB_CREATE="create";
		public const string VERB_REPLACE="replace";
		public const string VERB_SIGN="sign";
		public const string PIPE_PREFIX="OpenPmsDentalSigner-";
		///<summary>The largest request the helper reads: a manifest is about 100 KB.</summary>
		public const int MAX_REQUEST_BYTES=4*1024*1024;
		public const int MAX_ANSWER_CHARS=4096;
		//The helper's refusal codes.
		public const string REFUSED_COMMAND_LINE="command-line";
		public const string REFUSED_PIPE="pipe";
		public const string REFUSED_NOT_UNDER_PROGRAM_FILES="not-under-program-files";
		public const string REFUSED_NOT_A_MANIFEST="not-a-manifest";
		public const string REFUSED_FILE_MISMATCH="file-mismatch";
		public const string REFUSED_UPDATER_PATH="updater-path";
		public const string REFUSED_NO_KEY="no-key";
		public const string REFUSED_OTHER_KEY="other-key";
		public const string REFUSED_CREATE_FAILED="create-failed";
		public const string REFUSED_SIGN_FAILED="sign-failed";

		///<summary>A new random pipe name: the prefix and 32 lower-case hex digits.</summary>
		public static string NewPipeName() {
			return PIPE_PREFIX+Guid.NewGuid().ToString("N");
		}

		public static bool IsPipeName(string? value) {
			return value!=null && value.Length==PIPE_PREFIX.Length+32 && value.StartsWith(PIPE_PREFIX,StringComparison.Ordinal)
				&& value.Substring(PIPE_PREFIX.Length).All(x => (x>='0' && x<='9') || (x>='a' && x<='f'));
		}

		public static bool IsShortFingerprint(string? value) {
			return value!=null && value.Length==32 && value.All(x => (x>='0' && x<='9') || (x>='a' && x<='f'));
		}

		///<summary>Checks the helper's arguments: create or replace with a pipe name; sign with a pipe name and a fingerprint. Null when valid,
		///else the refusal code.</summary>
		public static string? CheckArguments(IReadOnlyList<string> listArgs) {
			if(listArgs.Count<2 || !IsPipeName(listArgs[1])) {
				return REFUSED_COMMAND_LINE;
			}
			if((listArgs[0]==VERB_CREATE || listArgs[0]==VERB_REPLACE) && listArgs.Count==2) {
				return null;
			}
			if(listArgs[0]==VERB_SIGN && listArgs.Count==3 && IsShortFingerprint(listArgs[2])) {
				return null;
			}
			return REFUSED_COMMAND_LINE;
		}

		///<summary>Writes a request: its length as four bytes (little-endian), then the bytes.</summary>
		public static void WriteRequest(System.IO.Stream stream,byte[] arrayRequest) {
			byte[] arrayLength=BitConverter.GetBytes(arrayRequest.Length);
			if(!BitConverter.IsLittleEndian) {
				Array.Reverse(arrayLength);
			}
			stream.Write(arrayLength,0,4);
			stream.Write(arrayRequest,0,arrayRequest.Length);
			stream.Flush();
		}

		///<summary>Reads a request written by WriteRequest. Throws InvalidDataException for a length over MAX_REQUEST_BYTES or a short read.</summary>
		public static byte[] ReadRequest(System.IO.Stream stream) {
			byte[] arrayLength=ReadExactly(stream,4);
			if(!BitConverter.IsLittleEndian) {
				Array.Reverse(arrayLength);
			}
			int length=BitConverter.ToInt32(arrayLength,0);
			if(length<0 || length>MAX_REQUEST_BYTES) {
				throw new System.IO.InvalidDataException("The request is too long.");
			}
			return ReadExactly(stream,length);
		}

		private static byte[] ReadExactly(System.IO.Stream stream,int count) {
			byte[] arrayBytes=new byte[count];
			int offset=0;
			while(offset<count) {
				int read=stream.Read(arrayBytes,offset,count-offset);
				if(read<=0) {
					throw new System.IO.InvalidDataException("The request ended early.");
				}
				offset+=read;
			}
			return arrayBytes;
		}

		///<summary>Reads one ASCII line of at most maxChars characters (the answers of both pipes). Throws InvalidDataException when longer or not
		///printable ASCII.</summary>
		public static string ReadLine(System.IO.Stream stream,int maxChars) {
			StringBuilder stringBuilder=new StringBuilder();
			while(true) {
				int value=stream.ReadByte();
				if(value<0 || value=='\n') {
					return stringBuilder.ToString().TrimEnd('\r');
				}
				if(stringBuilder.Length>=maxChars || ((value<0x20 || value>0x7e) && value!='\r')) {
					throw new System.IO.InvalidDataException("The answer is not one short line of text.");
				}
				stringBuilder.Append((char)value);
			}
		}

		public static void WriteLine(System.IO.Stream stream,string line) {
			byte[] arrayBytes=Encoding.ASCII.GetBytes(line+"\n");
			stream.Write(arrayBytes,0,arrayBytes.Length);
			stream.Flush();
		}
	}
}

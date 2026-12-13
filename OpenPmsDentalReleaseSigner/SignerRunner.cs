// What the signer helper does for one request, and the checks before it signs (UPDATE-SVC, docs/specs/update-service.md section 5.3).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalReleaseSigner {
	public static class SignerChecks {
		///<summary>Null when the folder is under folderProgramFiles with no reparse point on the way (ProgramFolderRules); else the refusal code.
		///</summary>
		public static string? CheckProgramFolder(string folder,string folderProgramFiles) {
			return ProgramFolderRules.IsUnderProgramFiles(folder,folderProgramFiles) ? null : SignerProtocol.REFUSED_NOT_UNDER_PROGRAM_FILES;
		}

		///<summary>Null when the bytes are a UTF-8 release manifest of our product, no path is under the updater's folder, and every File and
		///RuntimeFile line names a file in the folder with exactly that size and SHA-256; else the refusal code.</summary>
		public static string? CheckManifest(byte[] arrayManifest,string folder) {
			ReleaseManifest releaseManifest;
			try {
				releaseManifest=ReleaseManifest.Parse(new UTF8Encoding(false,true).GetString(arrayManifest));
			}
			catch(Exception ex) when(ex is FormatException || ex is ArgumentException || ex is DecoderFallbackException) {
				return SignerProtocol.REFUSED_NOT_A_MANIFEST;
			}
			if(!releaseManifest.IsOurProduct()) {
				return SignerProtocol.REFUSED_NOT_A_MANIFEST;
			}
			List<ReleaseManifestFile> listFiles=releaseManifest.ListFiles.ToList();
			if(releaseManifest.RuntimePart!=null) {
				listFiles.AddRange(releaseManifest.RuntimePart.ListFiles);
			}
			if(listFiles.Any(x => ProgramFolderRules.IsUnderUpdaterFolder(x.RelativePath))) {
				return SignerProtocol.REFUSED_UPDATER_PATH;
			}
			foreach(ReleaseManifestFile releaseManifestFile in listFiles) {
				if(ReleaseManifest.VerifyFile(folder,releaseManifestFile,"File").Count>0) {
					return SignerProtocol.REFUSED_FILE_MISMATCH;
				}
			}
			return null;
		}
	}

	///<summary>Answers one request of the program: create, replace or sign.</summary>
	public class SignerRunner {
		private readonly IReleaseKeyStore _releaseKeyStore;
		private readonly string _folderProgram;
		private readonly string _folderProgramFiles;
		private readonly Action<string> _actionLog;

		public SignerRunner(IReleaseKeyStore releaseKeyStore,string folderProgram,string folderProgramFiles,Action<string> actionLog) {
			_releaseKeyStore=releaseKeyStore;
			_folderProgram=folderProgram;
			_folderProgramFiles=folderProgramFiles;
			_actionLog=actionLog;
		}

		///<summary>The answer line for the verb (create, replace or sign), the fingerprint (sign) and the request (sign: the manifest's bytes).
		///</summary>
		public string Handle(string verb,string shortFingerprint,byte[] arrayRequest) {
			string? refusalFolder=SignerChecks.CheckProgramFolder(_folderProgram,_folderProgramFiles);
			if(refusalFolder!=null) {
				return Refuse(verb,refusalFolder);
			}
			try {
				switch(verb) {
					case SignerProtocol.VERB_CREATE:
					case SignerProtocol.VERB_REPLACE:
						return HandleCreate(verb);
					case SignerProtocol.VERB_SIGN:
						return HandleSign(shortFingerprint,arrayRequest);
					default:
						return Refuse(verb,SignerProtocol.REFUSED_COMMAND_LINE);
				}
			}
			catch(CryptographicException ex) {
				_actionLog(verb+": the key store failed: "+ex.Message);
				return Refuse(verb,verb==SignerProtocol.VERB_SIGN ? SignerProtocol.REFUSED_SIGN_FAILED : SignerProtocol.REFUSED_CREATE_FAILED);
			}
		}

		private string HandleCreate(string verb) {
			ReleaseKeyInfo? releaseKeyInfo=_releaseKeyStore.Open();
			if(verb==SignerProtocol.VERB_CREATE && releaseKeyInfo!=null) {
				//A restored database gets its key back without a new one.
				_actionLog("create: the key exists; fingerprint "+ReleaseSigning.FormatFingerprint(ReleaseSigning.ComputeFingerprint(releaseKeyInfo.PublicKey)));
				return "ok "+releaseKeyInfo.Provider+" "+Convert.ToBase64String(releaseKeyInfo.PublicKey);
			}
			if(releaseKeyInfo!=null) {
				_releaseKeyStore.Delete();
			}
			releaseKeyInfo=_releaseKeyStore.Create();
			_actionLog(verb+": key made ("+releaseKeyInfo.Provider+"); fingerprint "
				+ReleaseSigning.FormatFingerprint(ReleaseSigning.ComputeFingerprint(releaseKeyInfo.PublicKey)));
			return "ok "+releaseKeyInfo.Provider+" "+Convert.ToBase64String(releaseKeyInfo.PublicKey);
		}

		private string HandleSign(string shortFingerprint,byte[] arrayManifest) {
			string? refusalManifest=SignerChecks.CheckManifest(arrayManifest,_folderProgram);
			if(refusalManifest!=null) {
				return Refuse(SignerProtocol.VERB_SIGN,refusalManifest);
			}
			ReleaseKeyInfo? releaseKeyInfo=_releaseKeyStore.Open();
			if(releaseKeyInfo==null) {
				return Refuse(SignerProtocol.VERB_SIGN,SignerProtocol.REFUSED_NO_KEY);
			}
			string fingerprint=ReleaseSigning.ComputeFingerprint(releaseKeyInfo.PublicKey);
			if(ReleaseSigning.ShortFingerprint(fingerprint)!=shortFingerprint) {
				return Refuse(SignerProtocol.VERB_SIGN,SignerProtocol.REFUSED_OTHER_KEY);
			}
			byte[] arraySignature=_releaseKeyStore.SignManifest(arrayManifest);
			ReleaseManifest releaseManifest=ReleaseManifest.Parse(Encoding.UTF8.GetString(arrayManifest));
			_actionLog("sign: release "+releaseManifest.ReleaseVersion+", build "+releaseManifest.BuildId+", key "+ReleaseSigning.FormatFingerprint(fingerprint)
				+": signed");
			return "ok "+Convert.ToBase64String(arraySignature)+" "+Convert.ToBase64String(releaseKeyInfo.PublicKey);
		}

		private string Refuse(string verb,string code) {
			_actionLog(verb+": refused "+code);
			return "refused "+code;
		}
	}
}

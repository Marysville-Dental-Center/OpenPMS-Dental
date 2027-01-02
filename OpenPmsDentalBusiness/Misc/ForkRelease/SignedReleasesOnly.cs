// UPDATE-API (docs/specs/update-through-api.md, section 5): on a computer that trusts a release key, a release that this key did not sign is not installed, by nobody. Until the switch is on, an
// administrator may install it with the copier, as since UPDATE-SVC. Linked into UpdateFileCopier too, which runs as an administrator and checks by itself; depends on ReleaseSignature.cs only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using Microsoft.Win32;

[assembly:AssemblyMetadata(OpenPmsDentalBusiness.SignedReleasesOnly.METADATA_KEY,"true")]

namespace OpenPmsDentalBusiness {
	public static class SignedReleasesOnly {
		///<summary>In the program's assemblies from this release on: the program hands the published signature to the copier (GetPathSignature). A copier that replaces an older program gets none, and
		///can't tell an unsigned release from one whose signature nobody handed over.</summary>
		public const string METADATA_KEY="HandsOverReleaseSignature";
		private const string KEY_PATH=@"SOFTWARE\OpenPMS-Dental\Updater";
		private static volatile string _buildIdRefused="";

		///<summary>Tests only.</summary>
		public static Func<bool>? FuncIsOnOverride;
		///<summary>Tests only: the key that this computer trusts, in place of the one that an administrator confirmed on it.</summary>
		internal static Func<byte[]?>? FuncTrustedKeyOverride;

		///<summary>On in this build (UPDATE-API, section 6).</summary>
		public static bool IsOn {
			get { return FuncIsOnOverride?.Invoke()??true; }
		}

		#region The release that was refused
		///<summary>From now on this program goes on in its own release while that one is published, as after a start without an update (RunningProgramCheck). A newer publish is asked about again.</summary>
		public static void NoteRefused(string buildId) {
			_buildIdRefused=buildId;
		}

		public static bool IsRefused(string? buildId) {
			return IsOn && !string.IsNullOrEmpty(buildId) && string.Equals(_buildIdRefused,buildId,StringComparison.OrdinalIgnoreCase);
		}
		#endregion The release that was refused

		#region The check
		///<summary>The code of UpdaterCodes for which this release is not installed here, "" when it may be. arrayTrustedKey: null when this computer trusts none; then the release goes in with an
		///administrator while the practice has no key (isKeyPublished), and is not installed before somebody has confirmed the one that it has.</summary>
		public static string GetRefusal(byte[]? arrayTrustedKey,bool isKeyPublished,byte[] arrayManifest,string? signatureRowText) {
			if(!IsOn) {
				return "";
			}
			if(arrayTrustedKey==null) {
				return isKeyPublished ? UpdaterCodes.NO_TRUSTED_KEY : "";
			}
			switch(ReleaseSigning.Check(arrayTrustedKey,arrayManifest,signatureRowText)) {
				case ReleaseSignatureCheck.Ok:
					return "";
				case ReleaseSignatureCheck.OtherKey:
					return UpdaterCodes.OTHER_KEY;
				case ReleaseSignatureCheck.WrongSignature:
					return UpdaterCodes.WRONG_SIGNATURE;
				default:
					return UpdaterCodes.NOT_SIGNED;
			}
		}

		///<summary>What happened, that the program goes on, and who can help.</summary>
		public static string GetMessage(string code,string releasePublished,string releaseRunning) {
			string line;
			string help;
			switch(code) {
				case UpdaterCodes.NO_TRUSTED_KEY:
				case UpdaterCodes.OTHER_KEY:
					line="Release "+releasePublished+" is signed with a release key that this computer does not trust yet, so it was not installed.";
					help="An administrator of this computer can confirm the key in Help > Update, after comparing it with the one in Update Setup on the update server.";
					break;
				case UpdaterCodes.WRONG_SIGNATURE:
					line="The signature of release "+releasePublished+" does not match it, so it was not installed. It may have been changed after it was published.";
					help="Tell whoever publishes the practice's releases. They can publish it again on the update server.";
					break;
				default:
					line="Release "+releasePublished+" is not signed with the practice's release key, so it was not installed.";
					help="Whoever publishes the practice's releases can sign it on the update server.";
					break;
			}
			return line+"\r\n\r\nThe program goes on in release "+releaseRunning+".\r\n\r\n"+help;
		}

		///<summary>The key that an administrator confirmed on this computer (RegistryTrustedKeyStore of the updater); null when there is none or it can't be read.</summary>
		public static byte[]? ReadTrustedKey() {
			if(FuncTrustedKeyOverride!=null) {
				return FuncTrustedKeyOverride();
			}
			try {
				using RegistryKey registryKeyBase=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64);
				using RegistryKey? registryKey=registryKeyBase.OpenSubKey(KEY_PATH,writable:false);
				byte[]? arrayKey=registryKey?.GetValue("TrustedReleaseKey") as byte[];
				if(arrayKey==null || arrayKey.Length==0 || arrayKey.Length>ReleaseSigning.MAX_PUBLIC_KEY_BYTES) {
					return null;
				}
				return registryKey!.GetValue("TrustedFingerprint") as string==ReleaseSigning.ComputeFingerprint(arrayKey) ? arrayKey : null;
			}
			catch(Exception ex) when(ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException) {
				return null;
			}
		}
		#endregion The check

		#region From the program to the copier
		///<summary>Beside the folder of the download, not in it: the copier of an older release takes a file more in the folder for a fault.</summary>
		public static string GetPathSignature(string folderDownload) {
			return folderDownload.TrimEnd('\\')+".sig";
		}

		///<summary>signatureRowText: null for a release without a signature; a file from before is deleted then.</summary>
		public static void HandOver(string folderDownload,string? signatureRowText) {
			string path=GetPathSignature(folderDownload);
			if(signatureRowText==null) {
				File.Delete(path);
				return;
			}
			File.WriteAllText(path,signatureRowText,new UTF8Encoding(false));
		}

		///<summary>The copier's own check of the release that it is about to copy, "" when it may. arrayManifest: the bytes of the copy that nobody else can change any more.</summary>
		public static string CheckInCopier(byte[] arrayManifest,string folderDownload,string folderProgram,byte[]? arrayTrustedKey) {
			if(!IsOn || arrayTrustedKey==null) {
				return "";
			}
			string path=GetPathSignature(folderDownload);
			string? signatureRowText=null;
			try {
				if(File.Exists(path) && new FileInfo(path).Length<64*1024) {
					signatureRowText=File.ReadAllText(path);
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				//as without one
			}
			if(signatureRowText==null && !IsHandingOver(folderProgram)) {
				return "";//the program that is replaced is older; the release that brings the switch comes this way
			}
			return GetRefusal(arrayTrustedKey,isKeyPublished:true,arrayManifest,signatureRowText);
		}

		///<summary>Whether the program in the folder is one that hands the signature over.</summary>
		public static bool IsHandingOver(string folderProgram) {
			string path=Path.Combine(folderProgram,"OpenPmsDentalBusiness.dll");
			try {
				if(!File.Exists(path)) {
					return false;
				}
				using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
				using PEReader peReader=new PEReader(fileStream);
				if(!peReader.HasMetadata) {
					return false;
				}
				MetadataReader metadataReader=peReader.GetMetadataReader();
				foreach(CustomAttributeHandle customAttributeHandle in metadataReader.GetAssemblyDefinition().GetCustomAttributes()) {
					//A custom attribute's value begins with 0x0001 and then has its texts, each with its length: the key is found as it stands there.
					BlobReader blobReader=metadataReader.GetBlobReader(metadataReader.GetCustomAttribute(customAttributeHandle).Value);
					if(blobReader.Length>2 && blobReader.ReadUInt16()==1 && blobReader.TryReadSerializedString(out string? text) && text==METADATA_KEY) {
						return true;
					}
				}
				return false;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is BadImageFormatException) {
				return false;
			}
		}
		#endregion From the program to the copier
	}

	internal static class BlobReaderExtensions {
		///<summary>False when no text stands here: another attribute's value, a number for example.</summary>
		public static bool TryReadSerializedString(this ref BlobReader blobReader,out string? text) {
			try {
				text=blobReader.ReadSerializedString();
				return true;
			}
			catch(BadImageFormatException) {
				text=null;
				return false;
			}
		}
	}
}

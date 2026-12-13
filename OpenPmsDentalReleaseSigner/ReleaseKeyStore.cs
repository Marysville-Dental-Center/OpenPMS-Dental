// The office's release key in this computer's key store (UPDATE-SVC, docs/specs/update-service.md sections 4.2 and 4.3).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Security.AccessControl;
using System.Security.Cryptography;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalReleaseSigner {
	///<summary>The key's public part and the provider that holds it.</summary>
	public class ReleaseKeyInfo {
		public byte[] PublicKey=new byte[0];
		public ReleaseKeyProvider Provider;
	}

	///<summary>The one release key: the machine key store (CngReleaseKeyStore), or a key in memory in the tests.</summary>
	public interface IReleaseKeyStore {
		///<summary>The key, or null when none exists.</summary>
		ReleaseKeyInfo? Open();
		///<summary>Makes the key. Throws CryptographicException when no provider makes it with its properties.</summary>
		ReleaseKeyInfo Create();
		///<summary>Deletes the key wherever it is.</summary>
		void Delete();
		///<summary>Signs the manifest's bytes (ReleaseSigning.SignManifest) with the key. Throws CryptographicException when there is none.</summary>
		byte[] SignManifest(byte[] arrayManifest);
	}

	///<summary>The key in CNG: ECDSA P-256, a machine key named KEY_NAME, export policy none, an access list of SYSTEM and Administrators only, in the
	///TPM (Microsoft Platform Crypto Provider) when it makes such a key, else in the Microsoft Software Key Storage Provider. Both properties are
	///read back after creation; a provider that did not keep them gets its key deleted and the next one is tried.</summary>
	public class CngReleaseKeyStore:IReleaseKeyStore {
		public const string KEY_NAME="OpenPmsDental-ReleaseKey";
		///<summary>NCRYPT_SECURITY_DESCR_PROPERTY.</summary>
		private const string SECURITY_DESCR_PROPERTY="Security Descr";
		///<summary>DACL_SECURITY_INFORMATION, given with the property.</summary>
		private const CngPropertyOptions DACL_SECURITY_INFORMATION=(CngPropertyOptions)4;
		///<summary>SYSTEM and BUILTIN\Administrators full access, protected from inheritance, no one else.</summary>
		public const string KEY_SDDL="D:P(A;;GA;;;SY)(A;;GA;;;BA)";
		private readonly string _keyName;
		private readonly bool _isMachineKey;
		private readonly IReadOnlyList<(CngProvider provider,ReleaseKeyProvider kind)> _listProviders;
		private readonly string _sddl;

		///<summary>The office's key: KEY_NAME, a machine key, the TPM then the software provider.</summary>
		public CngReleaseKeyStore():this(KEY_NAME,isMachineKey:true,new[] { (CngProvider.MicrosoftPlatformCryptoProvider,ReleaseKeyProvider.Platform),
			(CngProvider.MicrosoftSoftwareKeyStorageProvider,ReleaseKeyProvider.Software) },KEY_SDDL)
		{
		}

		///<summary>The tests: a user key of their own name in the software provider, which they delete, with an access list that also lets the
		///test's user open it (sddl).</summary>
		public CngReleaseKeyStore(string keyName,bool isMachineKey,IReadOnlyList<(CngProvider provider,ReleaseKeyProvider kind)> listProviders,
			string sddl)
		{
			_keyName=keyName;
			_isMachineKey=isMachineKey;
			_listProviders=listProviders;
			_sddl=sddl;
		}

		private CngKeyOpenOptions OpenOptions {
			get { return _isMachineKey ? CngKeyOpenOptions.MachineKey : CngKeyOpenOptions.None; }
		}

		///<summary>The creation parameters of the key in the provider (ReleaseKeyStoreTests reads them).</summary>
		public CngKeyCreationParameters GetCreationParameters(CngProvider cngProvider) {
			CngKeyCreationParameters cngKeyCreationParameters=new CngKeyCreationParameters();
			cngKeyCreationParameters.Provider=cngProvider;
			cngKeyCreationParameters.KeyCreationOptions=_isMachineKey ? CngKeyCreationOptions.MachineKey : CngKeyCreationOptions.None;
			cngKeyCreationParameters.ExportPolicy=CngExportPolicies.None;
			cngKeyCreationParameters.KeyUsage=CngKeyUsages.Signing;
			byte[] arraySecurityDescriptor=GetSecurityDescriptor(_sddl);
			cngKeyCreationParameters.Parameters.Add(new CngProperty(SECURITY_DESCR_PROPERTY,arraySecurityDescriptor,
				CngPropertyOptions.Persist|DACL_SECURITY_INFORMATION));
			return cngKeyCreationParameters;
		}

		public static byte[] GetSecurityDescriptor(string sddl) {
			RawSecurityDescriptor rawSecurityDescriptor=new RawSecurityDescriptor(sddl);
			byte[] arrayBytes=new byte[rawSecurityDescriptor.BinaryLength];
			rawSecurityDescriptor.GetBinaryForm(arrayBytes,0);
			return arrayBytes;
		}

		public ReleaseKeyInfo? Open() {
			foreach((CngProvider provider,ReleaseKeyProvider kind) in _listProviders) {
				if(!Exists(provider)) {
					continue;
				}
				using CngKey cngKey=CngKey.Open(_keyName,provider,OpenOptions);
				using ECDsaCng ecdsaCng=new ECDsaCng(cngKey);
				return new ReleaseKeyInfo { PublicKey=ecdsaCng.ExportSubjectPublicKeyInfo(),Provider=kind };
			}
			return null;
		}

		private bool Exists(CngProvider cngProvider) {
			try {
				return CngKey.Exists(_keyName,cngProvider,OpenOptions);
			}
			catch(CryptographicException) {
				return false;//The provider is not on this computer (no TPM).
			}
		}

		public ReleaseKeyInfo Create() {
			List<string> listReasons=new List<string>();
			foreach((CngProvider provider,ReleaseKeyProvider kind) in _listProviders) {
				CngKey? cngKey=null;
				try {
					cngKey=CngKey.Create(CngAlgorithm.ECDsaP256,_keyName,GetCreationParameters(provider));
					string problem=CheckKept(cngKey,_sddl);
					if(problem!="") {
						listReasons.Add(kind+": "+problem);
						cngKey.Delete();//Delete disposes the key.
						cngKey=null;
						continue;
					}
					using ECDsaCng ecdsaCng=new ECDsaCng(cngKey);
					return new ReleaseKeyInfo { PublicKey=ecdsaCng.ExportSubjectPublicKeyInfo(),Provider=kind };
				}
				catch(CryptographicException ex) {
					listReasons.Add(kind+": "+ex.Message);
				}
				finally {
					cngKey?.Dispose();
				}
			}
			throw new CryptographicException("No key storage provider made the release key: "+string.Join("; ",listReasons));
		}

		///<summary>"" when the key kept export policy none and the access list (sddl: SYSTEM and Administrators); else what it did not keep.
		///</summary>
		public static string CheckKept(CngKey cngKey,string sddl) {
			if(cngKey.ExportPolicy!=CngExportPolicies.None) {
				return "the key can be exported";
			}
			byte[]? arrayDescriptor=cngKey.GetProperty(SECURITY_DESCR_PROPERTY,DACL_SECURITY_INFORMATION).GetValue();
			if(arrayDescriptor==null) {
				return "the key has no access list";
			}
			RawSecurityDescriptor rawSecurityDescriptor=new RawSecurityDescriptor(arrayDescriptor,0);
			RawSecurityDescriptor rawSecurityDescriptorWanted=new RawSecurityDescriptor(sddl);
			if(rawSecurityDescriptor.DiscretionaryAcl==null || rawSecurityDescriptor.DiscretionaryAcl.Count!=rawSecurityDescriptorWanted.DiscretionaryAcl!.Count) {
				return "the key's access list is not SYSTEM and Administrators";
			}
			for(int i=0;i<rawSecurityDescriptor.DiscretionaryAcl.Count;i++) {
				if(!(rawSecurityDescriptor.DiscretionaryAcl[i] is CommonAce commonAce)
					|| !(rawSecurityDescriptorWanted.DiscretionaryAcl[i] is CommonAce commonAceWanted)
					|| commonAce.AceQualifier!=AceQualifier.AccessAllowed || commonAce.SecurityIdentifier!=commonAceWanted.SecurityIdentifier)
				{
					return "the key's access list is not SYSTEM and Administrators";
				}
			}
			return "";
		}

		public void Delete() {
			foreach((CngProvider provider,ReleaseKeyProvider kind) in _listProviders) {
				if(!Exists(provider)) {
					continue;
				}
				CngKey cngKey=CngKey.Open(_keyName,provider,OpenOptions);
				cngKey.Delete();
			}
		}

		public byte[] SignManifest(byte[] arrayManifest) {
			foreach((CngProvider provider,ReleaseKeyProvider kind) in _listProviders) {
				if(!Exists(provider)) {
					continue;
				}
				using CngKey cngKey=CngKey.Open(_keyName,provider,OpenOptions);
				using ECDsaCng ecdsaCng=new ECDsaCng(cngKey);
				return ReleaseSigning.SignManifest(ecdsaCng,arrayManifest);
			}
			throw new CryptographicException("This computer has no release key.");
		}
	}

	///<summary>A key in memory (the tests).</summary>
	public class MemoryReleaseKeyStore:IReleaseKeyStore {
		private ECDsa? _ecdsa;

		public ReleaseKeyInfo? Open() {
			return _ecdsa==null ? null : new ReleaseKeyInfo { PublicKey=_ecdsa.ExportSubjectPublicKeyInfo(),Provider=ReleaseKeyProvider.Software };
		}

		public ReleaseKeyInfo Create() {
			_ecdsa?.Dispose();
			_ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			return Open()!;
		}

		public void Delete() {
			_ecdsa?.Dispose();
			_ecdsa=null;
		}

		public byte[] SignManifest(byte[] arrayManifest) {
			if(_ecdsa==null) {
				throw new CryptographicException("This computer has no release key.");
			}
			return ReleaseSigning.SignManifest(_ecdsa,arrayManifest);
		}
	}
}

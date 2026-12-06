// The office CA certificate file: checked, then copied as PEM into the program folder, where SslCa points.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPmsDentalDbSettings {
	///<summary>The office CA certificate (owner decision Q5): the server's certificate must chain to it. A PEM file (one or more CERTIFICATE
	///blocks, as the server guide's openssl commands write it) or one DER certificate. Every certificate must be a CA when it says what it is
	///(basic constraints). The tool keeps its own copy (DbConnectionConfig.GetOfficeCaCopyPath, in the program folder, protected: WriteCopy), so
	///the connection never depends on the file the administrator picked, which may be on a removable drive or a share.</summary>
	public static class OfficeCaFile {
		private static readonly Regex _regexPemCertificate=new Regex(
			@"-----BEGIN CERTIFICATE-----\s*(?<base64>[A-Za-z0-9+/=\s]+?)\s*-----END CERTIFICATE-----",RegexOptions.CultureInvariant);

		///<summary>The certificates of the file. Throws DbSettingsException (exit code 2) when it is missing, is not a certificate file, or holds
		///a certificate that is not a CA.</summary>
		public static List<X509Certificate2> Load(string path) {
			byte[] arrayBytes;
			try {
				if(!File.Exists(path)) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_VALUE,"The office CA certificate file "+path+" does not exist.");
				}
				arrayBytes=File.ReadAllBytes(path);
			}
			catch(IOException ex) {
				throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_VALUE,"The office CA certificate file "+path+" cannot be read: "+ex.Message);
			}
			catch(UnauthorizedAccessException ex) {
				throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_VALUE,"The office CA certificate file "+path+" cannot be read: "+ex.Message);
			}
			List<X509Certificate2> listCertificates=new List<X509Certificate2>();
			string text=Encoding.ASCII.GetString(arrayBytes);
			MatchCollection matchCollection=_regexPemCertificate.Matches(text);
			try {
				//X509CertificateLoader.LoadCertificate (one DER or PEM certificate) replaces the byte constructor of X509Certificate2 on .NET
				//(SYSLIB0057).
				if(matchCollection.Count>0) {
					foreach(Match match in matchCollection) {
						listCertificates.Add(X509CertificateLoader.LoadCertificate(Convert.FromBase64String(match.Groups["base64"].Value)));
					}
				}
				else {
					//The byte constructor of net48 loaded a .pfx without a password, key included, and the private key check below refused it.
					//LoadCertificate throws on any PKCS#12 blob, so the .pfx is recognized here to keep that message.
					if(X509Certificate2.GetCertContentType(arrayBytes)==X509ContentType.Pkcs12) {
						throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_VALUE,"The office CA certificate file "+path+" holds a private key "
							+"(a .pfx). Give only the certificate (ca.pem), never the CA's key.");
					}
					listCertificates.Add(X509CertificateLoader.LoadCertificate(arrayBytes));//DER
				}
			}
			//ArgumentException: GetCertContentType on an empty file (net48's byte constructor threw it too); it gets the same message.
			catch(Exception ex) when(ex is CryptographicException || ex is FormatException || ex is ArgumentException) {
				throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_VALUE,"The office CA certificate file "+path+" is not a certificate file "
					+"(PEM or DER).");
			}
			foreach(X509Certificate2 x509Certificate2 in listCertificates) {
				if(x509Certificate2.HasPrivateKey) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_VALUE,"The office CA certificate file "+path+" holds a private key. Give "
						+"only the certificate (ca.pem), never the CA's key.");
				}
				X509BasicConstraintsExtension x509BasicConstraintsExtension=x509Certificate2.Extensions.OfType<X509BasicConstraintsExtension>()
					.FirstOrDefault();
				if(x509BasicConstraintsExtension!=null && !x509BasicConstraintsExtension.CertificateAuthority) {
					throw new DbSettingsException(DbSettingsRunner.EXIT_BAD_VALUE,"The office CA certificate file "+path+" holds a certificate that is "
						+"not a certificate authority ("+x509Certificate2.Subject+"). Give the office CA certificate, not the server's.");
				}
			}
			return listCertificates;
		}

		///<summary>The certificates as PEM text, in order.</summary>
		public static string ToPem(List<X509Certificate2> listCertificates) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(X509Certificate2 x509Certificate2 in listCertificates) {
				stringBuilder.Append("-----BEGIN CERTIFICATE-----\n");
				stringBuilder.Append(Convert.ToBase64String(x509Certificate2.RawData,Base64FormattingOptions.InsertLineBreaks).Replace("\r\n","\n"));
				stringBuilder.Append("\n-----END CERTIFICATE-----\n");
			}
			return stringBuilder.ToString();
		}

		///<summary>Writes the certificates as PEM to pathCopy (DbConnectionConfig.GetOfficeCaCopyPath: the ConnectionSettings folder of the program
		///folder), replacing an earlier copy. Every user of the computer verifies the server against this file, so only an administrator may
		///change it (docs/specs/db-connection-security.md section 4.4): the folder and the file get a protected DACL (SYSTEM and Administrators
		///full control, Users read, nothing inherited, owner Administrators), and an existing folder or file that is a link (a reparse point) or
		///belongs to anyone but an administrator is refused (DbSettingsException, exit code 3) before anything is written. Throws IOException or
		///UnauthorizedAccessException.</summary>
		public static void WriteCopy(List<X509Certificate2> listCertificates,string pathCopy) {
			WriteProtectedFile(pathCopy,new UTF8Encoding(false).GetBytes(ToPem(listCertificates)),"the office CA certificate");
		}

		///<summary>Writes bytes to path in the ConnectionSettings folder, replacing an earlier file, with the protection of the office CA copy
		///(WriteCopy): the folder and the file get the protected DACL, and an existing folder or file that is a link or belongs to anyone but an
		///administrator is refused (DbSettingsException, exit code 3) before anything is written. what names the file in messages. Throws
		///IOException or UnauthorizedAccessException.</summary>
		public static void WriteProtectedFile(string path,byte[] arrayBytes,string what) {
			string folder=Path.GetDirectoryName(Path.GetFullPath(path));
			string pathTemp=path+".new";
			if(Directory.Exists(folder) || File.Exists(folder)) {
				CheckExisting(folder,true,what);
				new DirectoryInfo(folder).SetAccessControl(GetFolderSecurity());
			}
			else {
				new DirectoryInfo(folder).Create(GetFolderSecurity());
			}
			foreach(string pathExisting in new[] { path,pathTemp }) {
				if(File.Exists(pathExisting) || Directory.Exists(pathExisting)) {
					CheckExisting(pathExisting,false,what);
				}
			}
			if(File.Exists(pathTemp)) {
				File.Delete(pathTemp);
			}
			//A new file with its own protected security from the start, never one a user may have made (FileMode.CreateNew). On .NET the
			//FileStream constructor with a FileSecurity is gone; FileSystemAclExtensions.Create opens the file the same way, with the same rights,
			//sharing, options and security.
			using(FileStream fileStream=FileSystemAclExtensions.Create(new FileInfo(pathTemp),FileMode.CreateNew,FileSystemRights.Write,FileShare.None,4096,FileOptions.WriteThrough,
				GetFileSecurity()))
			{
				fileStream.Write(arrayBytes,0,arrayBytes.Length);
			}
			if(File.Exists(path)) {
				File.Replace(pathTemp,path,null);
			}
			else {
				File.Move(pathTemp,path);
			}
			//File.Replace keeps the replaced file's DACL, so the result always gets the protected one again.
			new FileInfo(path).SetAccessControl(GetFileSecurity());
		}

		///<summary>Throws DbSettingsException (exit code 3) when path is a link (a reparse point: a junction or a symbolic link), is a file where a
		///folder is expected or the other way round, or belongs to anyone but BUILTIN\Administrators, SYSTEM, TrustedInstaller or the account the
		///tool runs as (the elevated administrator). A standard user who made the folder or the file first must never own what the computer
		///trusts. what names the file in messages.</summary>
		public static void CheckExisting(string path,bool isFolderExpected,string what="the office CA certificate") {
			FileAttributes fileAttributes=File.GetAttributes(path);
			if((fileAttributes & FileAttributes.ReparsePoint)!=0) {
				throw new DbSettingsException(DbSettingsRunner.EXIT_WRITE_FAILED,path+" is a link (a junction or a symbolic link), so "+what
					+" is not written there. Delete it, then save again.");
			}
			bool isFolder=(fileAttributes & FileAttributes.Directory)!=0;
			if(isFolder!=isFolderExpected) {
				throw new DbSettingsException(DbSettingsRunner.EXIT_WRITE_FAILED,path+" is a "+(isFolder ? "folder" : "file")+", not the "
					+(isFolderExpected ? "folder" : "file")+" of "+what+". Delete it, then save again.");
			}
			SecurityIdentifier securityIdentifierOwner;
			if(isFolder) {
				securityIdentifierOwner=(SecurityIdentifier)new DirectoryInfo(path).GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
			}
			else {
				securityIdentifierOwner=(SecurityIdentifier)new FileInfo(path).GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
			}
			if(!IsTrustedOwner(securityIdentifierOwner)) {
				throw new DbSettingsException(DbSettingsRunner.EXIT_WRITE_FAILED,path+" belongs to "+GetAccountName(securityIdentifierOwner)+", not to an "
					+"administrator, so "+what+" is not written there. Delete it, then save again.");
			}
		}

		///<summary>True for an owner an administrator's file may have: BUILTIN\Administrators, SYSTEM, TrustedInstaller, or the account this
		///process runs as (the tool's manifest makes that an elevated administrator).</summary>
		private static bool IsTrustedOwner(SecurityIdentifier securityIdentifier) {
			if(securityIdentifier==null) {
				return false;
			}
			if(securityIdentifier.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid) || securityIdentifier.IsWellKnown(WellKnownSidType.LocalSystemSid)
				|| securityIdentifier.Value==SID_TRUSTED_INSTALLER)
			{
				return true;
			}
			using(WindowsIdentity windowsIdentity=WindowsIdentity.GetCurrent()) {
				return securityIdentifier.Equals(windowsIdentity.User);
			}
		}

		private static string GetAccountName(SecurityIdentifier securityIdentifier) {
			if(securityIdentifier==null) {
				return "nobody";
			}
			try {
				return securityIdentifier.Translate(typeof(NTAccount)).Value;
			}
			catch(SystemException) {//IdentityNotMappedException, or no domain controller to ask
				return securityIdentifier.Value;
			}
		}

		///<summary>NT SERVICE\TrustedInstaller, which owns what Windows installs.</summary>
		private const string SID_TRUSTED_INSTALLER="S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";

		///<summary>True when this process runs with administrator rights (an elevated token), as the tool's manifest asks.</summary>
		public static bool IsElevated() {
			using(WindowsIdentity windowsIdentity=WindowsIdentity.GetCurrent()) {
				return new WindowsPrincipal(windowsIdentity).IsInRole(WindowsBuiltInRole.Administrator);
			}
		}

		///<summary>The protected DACL of the folder: SYSTEM and Administrators full control, Users read and execute, all inherited by its files;
		///nothing from the program folder. Owner Administrators when this process is elevated. Not elevated (only the tests run the tool's code
		///that way) the account this process runs as gets full control too, since it is not an administrator then.</summary>
		public static DirectorySecurity GetFolderSecurity() {
			DirectorySecurity directorySecurity=new DirectorySecurity();
			directorySecurity.SetAccessRuleProtection(true,false);
			InheritanceFlags inheritanceFlags=InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit;
			directorySecurity.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),
				FileSystemRights.FullControl,inheritanceFlags,PropagationFlags.None,AccessControlType.Allow));
			directorySecurity.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),
				FileSystemRights.FullControl,inheritanceFlags,PropagationFlags.None,AccessControlType.Allow));
			directorySecurity.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid,null),
				FileSystemRights.ReadAndExecute,inheritanceFlags,PropagationFlags.None,AccessControlType.Allow));
			if(IsElevated()) {
				directorySecurity.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null));
			}
			else {
				using(WindowsIdentity windowsIdentity=WindowsIdentity.GetCurrent()) {
					directorySecurity.AddAccessRule(new FileSystemAccessRule(windowsIdentity.User,FileSystemRights.FullControl,inheritanceFlags,
						PropagationFlags.None,AccessControlType.Allow));
				}
			}
			return directorySecurity;
		}

		///<summary>The protected DACL of the office CA file: SYSTEM and Administrators full control, Users read; nothing inherited. Owner and
		///the not-elevated case as GetFolderSecurity.</summary>
		public static FileSecurity GetFileSecurity() {
			FileSecurity fileSecurity=new FileSecurity();
			fileSecurity.SetAccessRuleProtection(true,false);
			fileSecurity.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),FileSystemRights.FullControl,
				AccessControlType.Allow));
			fileSecurity.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),
				FileSystemRights.FullControl,AccessControlType.Allow));
			fileSecurity.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid,null),FileSystemRights.Read,
				AccessControlType.Allow));
			if(IsElevated()) {
				fileSecurity.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null));
			}
			else {
				using(WindowsIdentity windowsIdentity=WindowsIdentity.GetCurrent()) {
					fileSecurity.AddAccessRule(new FileSystemAccessRule(windowsIdentity.User,FileSystemRights.FullControl,AccessControlType.Allow));
				}
			}
			return fileSecurity;
		}

		///<summary>"subject, expires yyyy-MM-dd" of the first certificate, for the window.</summary>
		public static string Describe(List<X509Certificate2> listCertificates) {
			if(listCertificates.Count==0) {
				return "";
			}
			return listCertificates[0].Subject+", expires "+listCertificates[0].NotAfter.ToString("yyyy-MM-dd");
		}
	}
}

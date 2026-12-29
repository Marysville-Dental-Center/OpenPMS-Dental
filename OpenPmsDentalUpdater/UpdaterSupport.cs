// The updater's log, its database rows, the key it trusts and the identity of the installed build (UPDATE-SVC, docs/specs/update-service.md
// sections 6.1, 6.2 and 6.7).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using CodeBase;
using DataConnectionBase;
using Microsoft.Win32;
using MySqlConnector;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalUpdater {
	///<summary>The updater's log, %ProgramData%\OpenPMS-Dental\Logger\Updater\updater.log: IDs, release numbers and codes only. The Logger folder is
	///open to the Users group (UPDATE-CHECK section 7), so the service writes only into an Updater sub folder that is no reparse point and is owned
	///by SYSTEM or the Administrators (the install step makes it so, with Users read only); otherwise it does not write a file at all, so a user
	///can never point a file the service writes somewhere else.</summary>
	public class UpdaterLog {
		private readonly string _folder;
		private readonly object _lock=new object();

		public UpdaterLog(string folder) {
			_folder=folder;
		}

		public static string GetDefaultFolder() {
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),ProgramNames.ProgramDataFolderName,"Logger","Updater");
		}

		public void Write(string text) {
			lock(_lock) {
				try {
					if(!IsSafeFolder(_folder)) {
						return;
					}
					File.AppendAllText(Path.Combine(_folder,"updater.log"),DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture)
						+" "+text+Environment.NewLine);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					//No log; the pipe's answer still says what happened.
				}
			}
		}

		///<summary>True when the folder exists, is no reparse point and its owner is SYSTEM or the Administrators group.</summary>
		public static bool IsSafeFolder(string folder) {
			DirectoryInfo directoryInfo=new DirectoryInfo(folder);
			if(!directoryInfo.Exists || directoryInfo.Attributes.HasFlag(FileAttributes.ReparsePoint)) {
				return false;
			}
			IdentityReference? identityReference=directoryInfo.GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
			return identityReference is SecurityIdentifier securityIdentifier
				&& (securityIdentifier.IsWellKnown(WellKnownSidType.LocalSystemSid) || securityIdentifier.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid));
		}

		///<summary>Makes the folder (the install step, as an administrator): SYSTEM and Administrators full, Users read, protected from inheritance,
		///owned by the Administrators. Nothing is changed through a junction or link: a folder that is a reparse point is left alone.</summary>
		public static void EnsureFolder(string folder) {
			string? parent=Path.GetDirectoryName(folder);
			if(parent!=null) {
				Directory.CreateDirectory(parent);
			}
			DirectoryInfo directoryInfo=new DirectoryInfo(folder);
			if(directoryInfo.Exists && directoryInfo.Attributes.HasFlag(FileAttributes.ReparsePoint)) {
				return;
			}
			DirectorySecurity directorySecurity=new DirectorySecurity();
			directorySecurity.SetAccessRuleProtection(isProtected:true,preserveInheritance:false);
			directorySecurity.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null));
			InheritanceFlags inheritanceFlags=InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit;
			directorySecurity.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),FileSystemRights.FullControl,
				inheritanceFlags,PropagationFlags.None,AccessControlType.Allow));
			directorySecurity.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),
				FileSystemRights.FullControl,inheritanceFlags,PropagationFlags.None,AccessControlType.Allow));
			directorySecurity.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid,null),
				FileSystemRights.ReadAndExecute,inheritanceFlags,PropagationFlags.None,AccessControlType.Allow));
			if(!directoryInfo.Exists) {
				directoryInfo.Create(directorySecurity);
				return;
			}
			directoryInfo.SetAccessControl(directorySecurity);
		}
	}

	///<summary>The folder the service works in: downloads, the files kept while the program folder is changed, and the marker that names them (UPDATE-API, docs/specs/update-through-api.md, section 4).
	///What lies there is copied with the system's rights, so only the system and the administrators may write to it. The rights are set and looked at at each start.</summary>
	public static class WorkFolder {
		public const string MARKER_FILE_NAME="update-in-progress.txt";
		///<summary>ReleaseInstaller's folder in it, and that of the kept files.</summary>
		public const string INSTALL_FOLDER_NAME="install";

		public static string GetPathMarker(string folderWork) {
			return Path.Combine(folderWork,MARKER_FILE_NAME);
		}

		public static string GetFolderKept(string folderWork) {
			return Path.Combine(folderWork,INSTALL_FOLDER_NAME,"local");
		}

		///<summary>Makes the folder when it is missing, with its rights: the system and the administrators full, nobody else, nothing inherited. One that is there is not taken over: IsPrivate judges it.</summary>
		public static void EnsureNew(string folder) {
			DirectoryInfo directoryInfo=new DirectoryInfo(folder);
			if(directoryInfo.Exists) {
				return;
			}
			DirectorySecurity directorySecurity=new DirectorySecurity();
			directorySecurity.SetAccessRuleProtection(isProtected:true,preserveInheritance:false);
			directorySecurity.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null));
			foreach(WellKnownSidType wellKnownSidType in new[] { WellKnownSidType.LocalSystemSid,WellKnownSidType.BuiltinAdministratorsSid }) {
				directorySecurity.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(wellKnownSidType,null),FileSystemRights.FullControl,
					InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
			}
			directoryInfo.Create(directorySecurity);
		}

		///<summary>"" when only the system and the administrators can write to the folder and no part of its path is a link or a junction; else what is wrong.</summary>
		public static string GetProblem(string folder) {
			for(DirectoryInfo? directoryInfo=new DirectoryInfo(Path.GetFullPath(folder));directoryInfo!=null;directoryInfo=directoryInfo.Parent) {
				if(!directoryInfo.Exists) {
					return "missing";
				}
				if(directoryInfo.Attributes.HasFlag(FileAttributes.ReparsePoint)) {
					return "a link in its path";
				}
			}
			return GetProblem(new DirectoryInfo(folder).GetAccessControl(AccessControlSections.Owner|AccessControlSections.Access));
		}

		///<summary>By its owner and its rights alone.</summary>
		public static string GetProblem(DirectorySecurity directorySecurity) {
			if(!IsTrusted(directorySecurity.GetOwner(typeof(SecurityIdentifier)))) {
				return "another owner";
			}
			const FileSystemRights WRITES=FileSystemRights.WriteData|FileSystemRights.AppendData|FileSystemRights.WriteAttributes|FileSystemRights.WriteExtendedAttributes
				|FileSystemRights.Delete|FileSystemRights.DeleteSubdirectoriesAndFiles|FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership;
			const int GENERIC_WRITE_OR_ALL=0x40000000|0x10000000;
			foreach(FileSystemAccessRule fileSystemAccessRule in directorySecurity.GetAccessRules(true,true,typeof(SecurityIdentifier))) {
				if(fileSystemAccessRule.AccessControlType==AccessControlType.Allow && !IsTrusted(fileSystemAccessRule.IdentityReference)
					&& ((fileSystemAccessRule.FileSystemRights&WRITES)!=0 || ((int)fileSystemAccessRule.FileSystemRights&GENERIC_WRITE_OR_ALL)!=0))
				{
					return "others may write";
				}
			}
			return "";
		}

		private static bool IsTrusted(IdentityReference? identityReference) {
			return identityReference is SecurityIdentifier securityIdentifier
				&& (securityIdentifier.IsWellKnown(WellKnownSidType.LocalSystemSid) || securityIdentifier.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)
				|| securityIdentifier.IsWellKnown(WellKnownSidType.CreatorOwnerSid));
		}

		///<summary>What the service does with the folder when it starts, before anything else. First an update that was cut off is put back from it; only then it is emptied. False when it can't be used: a
		///folder that others may write to is left as it is, and so is one whose update could not be put back. Then no update is made. actionMake, funcGetProblem: EnsureNew and GetProblem, or the tests' own.</summary>
		public static bool Begin(string folderProgram,string folderWork,Action<string> actionMake,Func<string,string> funcGetProblem,Action<string> actionLog) {
			try {
				actionMake(folderWork);
				string problem=funcGetProblem(folderWork);
				if(problem!="") {
					actionLog("start: the service's folder is not used, and nothing in it is touched: "+problem);
					return false;
				}
				if(InterruptedInstall.PutBack(GetPathMarker(folderWork),folderProgram,GetFolderKept(folderWork),actionLog)==InterruptedInstallState.Failed) {
					return false;
				}
				ReleaseInstaller.DeleteRenamedLeftovers(folderProgram);
				Directory.Delete(folderWork,true);
				actionMake(folderWork);
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException) {
				actionLog("start: the service's folder could not be made ready ("+ex.GetType().Name+")");
				return false;
			}
		}
	}

	///<summary>The rows and preferences the updater reads: the program's own database, MySqlUpdaterDatabase; memory in the tests.</summary>
	public interface IUpdaterDatabase {
		///<summary>The newest row of the part type (a manifest, the signature, the key), its RawBase64; null when there is none.</summary>
		string? GetPartBase64(ForkReleasePartTypeNumber partType);
		///<summary>Every row of the segment type, in segment order.</summary>
		List<string> GetSegmentsBase64(ForkReleasePartTypeNumber partType);
		///<summary>A preference's value, "" when it has none.</summary>
		string GetPref(string prefName);
		///<summary>Whether the release of this manifest is still the published one, asked again. False, or ReleaseReplacedException from a source that is read anew at once.</summary>
		bool IsStillPublished(string manifestBase64);
	}

	///<summary>The values of ForkReleasePartType (OpenPmsDentalBusiness\TableTypes\ForkReleasePart.cs), which the updater does not reference.
	///UpdaterServiceTests checks that they are the same.</summary>
	public enum ForkReleasePartTypeNumber {
		ProgramManifest=0,
		ProgramSegment=1,
		RuntimeManifest=2,
		RuntimeSegment=3,
		ProgramManifestSignature=4,
		ReleaseKey=5,
	}

	///<summary>The database FreeDentalConfig.xml of the program folder names, with the program's own reader and connection builder
	///(DbConnectionConfig, DataConnection.BuildSimpleConnectionString): the MachineSecret password or the computer's client certificate, both
	///readable by LocalSystem (docs/admin/db-connection-security.md). Every value goes in as a parameter.</summary>
	public class MySqlUpdaterDatabase:IUpdaterDatabase {
		private readonly string _connectionString;

		public MySqlUpdaterDatabase(string connectionString) {
			_connectionString=connectionString;
		}

		///<summary>The database of the program folder's FreeDentalConfig.xml; null with the reason when it cannot be read.</summary>
		public static MySqlUpdaterDatabase? FromProgramFolder(string folderProgram,out string error) {
			error="";
			try {
				DbConnectionConfig? dbConnectionConfig=DbConnectionConfig.ReadFile(DbConnectionConfig.GetConfigPath(folderProgram));
				if(dbConnectionConfig==null) {
					error="no connection settings";
					return null;
				}
				dbConnectionConfig.ThrowIfRefused();
				string password=dbConnectionConfig.GetPassword();
				return new MySqlUpdaterDatabase(DataConnection.BuildSimpleConnectionString(DatabaseType.MySql,dbConnectionConfig.ServerName,
					dbConnectionConfig.Database,dbConnectionConfig.User,password,dbConnectionConfig.SslCa,dbConnectionConfig.ClientCertThumbprint));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is System.Xml.XmlException
				|| ex is InvalidOperationException || ex is ApplicationException || ex is System.Security.Cryptography.CryptographicException)
			{
				error="the connection settings could not be read ("+ex.GetType().Name+")";
				return null;
			}
		}

		public string? GetPartBase64(ForkReleasePartTypeNumber partType) {
			using MySqlConnection mySqlConnection=new MySqlConnection(_connectionString);
			mySqlConnection.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT RawBase64 FROM forkreleasepart WHERE PartType=@PartType "
				+"ORDER BY ForkReleasePartNum DESC LIMIT 1",mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@PartType",(int)partType);
			object? value=mySqlCommand.ExecuteScalar();
			return value==null || value is DBNull ? null : Convert.ToString(value,CultureInfo.InvariantCulture)??"";
		}

		public List<string> GetSegmentsBase64(ForkReleasePartTypeNumber partType) {
			List<string> listSegments=new List<string>();
			using MySqlConnection mySqlConnection=new MySqlConnection(_connectionString);
			mySqlConnection.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT RawBase64 FROM forkreleasepart WHERE PartType=@PartType "
				+"ORDER BY FileName,ForkReleasePartNum",mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@PartType",(int)partType);
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			while(mySqlDataReader.Read()) {
				listSegments.Add(mySqlDataReader.IsDBNull(0) ? "" : mySqlDataReader.GetString(0));
			}
			return listSegments;
		}

		public bool IsStillPublished(string manifestBase64) {
			return GetPartBase64(ForkReleasePartTypeNumber.ProgramManifest)==manifestBase64;
		}

		public string GetPref(string prefName) {
			using MySqlConnection mySqlConnection=new MySqlConnection(_connectionString);
			mySqlConnection.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT ValueString FROM preference WHERE PrefName=@PrefName",mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@PrefName",prefName);
			object? value=mySqlCommand.ExecuteScalar();
			return value==null || value is DBNull ? "" : Convert.ToString(value,CultureInfo.InvariantCulture)??"";
		}
	}

	///<summary>The published release as the download reads it: the program part's manifest pinned to the bytes whose signature was checked, the
	///rest from the database (each checked against the signed manifest: the runtime part's row and both archives by their SHA-256).</summary>
	public class UpdaterRowSource:IReleaseRowSource {
		private readonly IUpdaterDatabase _updaterDatabase;
		private readonly string _programManifestBase64;

		public UpdaterRowSource(IUpdaterDatabase updaterDatabase,string programManifestBase64) {
			_updaterDatabase=updaterDatabase;
			_programManifestBase64=programManifestBase64;
		}

		public string? GetManifestBase64(bool isRuntime) {
			return isRuntime ? _updaterDatabase.GetPartBase64(ForkReleasePartTypeNumber.RuntimeManifest) : _programManifestBase64;
		}

		public List<string> GetSegmentsBase64(bool isRuntime) {
			return _updaterDatabase.GetSegmentsBase64(isRuntime ? ForkReleasePartTypeNumber.RuntimeSegment : ForkReleasePartTypeNumber.ProgramSegment);
		}
	}

	///<summary>The one key the updater trusts, in HKLM\SOFTWARE\OpenPMS-Dental\Updater (design section 6.2): written only by the elevated trust
	///step, with the key's access list set explicitly and protected from inheritance (SYSTEM and Administrators full, Users read).</summary>
	public class RegistryTrustedKeyStore:ITrustedKeyStore {
		public const string KEY_PATH=@"SOFTWARE\OpenPMS-Dental\Updater";
		public const string VALUE_TRUSTED_KEY="TrustedReleaseKey";
		public const string VALUE_TRUSTED_FINGERPRINT="TrustedFingerprint";
		public const string VALUE_TRUSTED_UTC="TrustedUtc";

		public byte[]? GetTrustedKey() {
			try {
				using RegistryKey registryKeyBase=OpenMachineBase();
				using RegistryKey? registryKey=registryKeyBase.OpenSubKey(KEY_PATH,writable:false);
				if(registryKey?.GetValue(VALUE_TRUSTED_KEY) is not byte[] arrayKey || arrayKey.Length==0 || arrayKey.Length>ReleaseSigning.MAX_PUBLIC_KEY_BYTES) {
					return null;
				}
				//The fingerprint beside it must be the key's: a value changed by itself is not trusted.
				string fingerprint=registryKey.GetValue(VALUE_TRUSTED_FINGERPRINT) as string??"";
				return fingerprint==ReleaseSigning.ComputeFingerprint(arrayKey) ? arrayKey : null;
			}
			catch(Exception ex) when(ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException) {
				return null;
			}
		}

		public void SetTrustedKey(byte[] arrayPublicKey) {
			using RegistryKey registryKeyBase=OpenMachineBase();
			using RegistryKey registryKey=registryKeyBase.CreateSubKey(KEY_PATH,writable:true);
			RegistrySecurity registrySecurity=new RegistrySecurity();
			registrySecurity.SetAccessRuleProtection(isProtected:true,preserveInheritance:false);
			registrySecurity.AddAccessRule(new RegistryAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),RegistryRights.FullControl,
				InheritanceFlags.ContainerInherit,PropagationFlags.None,AccessControlType.Allow));
			registrySecurity.AddAccessRule(new RegistryAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),
				RegistryRights.FullControl,InheritanceFlags.ContainerInherit,PropagationFlags.None,AccessControlType.Allow));
			registrySecurity.AddAccessRule(new RegistryAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid,null),RegistryRights.ReadKey,
				InheritanceFlags.ContainerInherit,PropagationFlags.None,AccessControlType.Allow));
			registryKey.SetAccessControl(registrySecurity);
			registryKey.SetValue(VALUE_TRUSTED_KEY,arrayPublicKey,RegistryValueKind.Binary);
			registryKey.SetValue(VALUE_TRUSTED_FINGERPRINT,ReleaseSigning.ComputeFingerprint(arrayPublicKey),RegistryValueKind.String);
			registryKey.SetValue(VALUE_TRUSTED_UTC,DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture),RegistryValueKind.String);
		}

		///<summary>HKLM in its 64-bit view, named explicitly (S3a-12): the program, the updater and the setup are 64-bit.</summary>
		private static RegistryKey OpenMachineBase() {
			return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64);
		}

		public void Clear() {
			try {
				using RegistryKey registryKeyBase=OpenMachineBase();
				registryKeyBase.DeleteSubKeyTree(KEY_PATH,throwOnMissingSubKey:false);
			}
			catch(Exception ex) when(ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException) {
				//The uninstaller goes on; the key is read only by this service.
			}
		}
	}

	///<summary>The build installed in the program folder, read without loading it: the release version (AssemblyInformationalVersion) and build
	///time (the ForkBuildUtc metadata) of OpenPmsDental.dll, the build id over the folder's own assemblies (ForkReleases.ComputeBuildId), and the
	///runtime this updater runs on (the folder's: install copies it from there).</summary>
	public static class InstalledBuild {
		public static ReleaseIdentity Read(string folderProgram) {
			ReleaseIdentity releaseIdentity=new ReleaseIdentity();
			releaseIdentity.ReleaseVersion="0.0";
			releaseIdentity.BuildId=ForkReleases.ComputeBuildId(folderProgram);
			releaseIdentity.Runtime=ReleaseRuntime.GetRunning();
			string path=Path.Combine(folderProgram,ProgramNames.ProcessName+".dll");
			if(!File.Exists(path)) {
				return releaseIdentity;
			}
			try {
				ReadAttributes(path,releaseIdentity);
			}
			catch(BadImageFormatException) {
				//Not an assembly: the version stays unknown ("0.0"), so no release is known to be newer than... it is older than any.
			}
			return releaseIdentity;
		}

		private static void ReadAttributes(string path,ReleaseIdentity releaseIdentity) {
			using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
			using PEReader peReader=new PEReader(fileStream);
			if(!peReader.HasMetadata) {
				return;
			}
			MetadataReader metadataReader=peReader.GetMetadataReader();
			foreach(CustomAttributeHandle customAttributeHandle in metadataReader.GetAssemblyDefinition().GetCustomAttributes()) {
				CustomAttribute customAttribute=metadataReader.GetCustomAttribute(customAttributeHandle);
				string typeName=GetAttributeTypeName(metadataReader,customAttribute);
				if(typeName!="System.Reflection.AssemblyInformationalVersionAttribute" && typeName!="System.Reflection.AssemblyMetadataAttribute") {
					continue;
				}
				CustomAttributeValue<string> customAttributeValue=customAttribute.DecodeValue(new StringTypeProvider());
				if(typeName=="System.Reflection.AssemblyInformationalVersionAttribute" && customAttributeValue.FixedArguments.Length==1
					&& customAttributeValue.FixedArguments[0].Value is string version && version.Trim()!="")
				{
					releaseIdentity.ReleaseVersion=version.Trim();
				}
				if(typeName=="System.Reflection.AssemblyMetadataAttribute" && customAttributeValue.FixedArguments.Length==2
					&& customAttributeValue.FixedArguments[0].Value as string==ForkReleases.BUILD_UTC_METADATA_KEY)
				{
					releaseIdentity.BuildUtc=ForkReleases.ParseBuildUtc(customAttributeValue.FixedArguments[1].Value as string);
				}
			}
		}

		private static string GetAttributeTypeName(MetadataReader metadataReader,CustomAttribute customAttribute) {
			if(customAttribute.Constructor.Kind==HandleKind.MemberReference) {
				MemberReference memberReference=metadataReader.GetMemberReference((MemberReferenceHandle)customAttribute.Constructor);
				if(memberReference.Parent.Kind==HandleKind.TypeReference) {
					TypeReference typeReference=metadataReader.GetTypeReference((TypeReferenceHandle)memberReference.Parent);
					return metadataReader.GetString(typeReference.Namespace)+"."+metadataReader.GetString(typeReference.Name);
				}
			}
			return "";
		}

		///<summary>Decodes the string arguments of the two attributes; any other type is named only.</summary>
		private class StringTypeProvider:ICustomAttributeTypeProvider<string> {
			public string GetPrimitiveType(PrimitiveTypeCode typeCode) {
				return typeCode.ToString();
			}

			public string GetSystemType() {
				return "System.Type";
			}

			public string GetSZArrayType(string elementType) {
				return elementType+"[]";
			}

			public string GetTypeFromDefinition(MetadataReader reader,TypeDefinitionHandle handle,byte rawTypeKind) {
				return "";
			}

			public string GetTypeFromReference(MetadataReader reader,TypeReferenceHandle handle,byte rawTypeKind) {
				return "";
			}

			public string GetTypeFromSerializedName(string name) {
				return name;
			}

			public PrimitiveTypeCode GetUnderlyingEnumType(string type) {
				throw new BadImageFormatException("Unexpected enum argument.");
			}

			public bool IsSystemType(string type) {
				return type=="System.Type";
			}
		}
	}
}

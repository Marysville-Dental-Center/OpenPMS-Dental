// MOVE-PRACTICE (docs/specs/move-an-existing-practice.md, section 4.3): the connection that a version before 1.0 had to the practice's own database, kept for the way back.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalDbSettings {
	///<summary>Before a save takes the old database connection out of the settings (/keepold, which only setup and connect.cmd give), what the version before needs to work again is copied into a folder that only
	///administrators can read: the settings file, which can hold a password, the office CA and the record of the certificate that the tool imported. That certificate stays in the computer's store meanwhile.
	///connect.cmd /back puts all of it back. It goes after 30 days or with the next release, whichever is first (/forgetold, which the updater service asks for once a day); uninstalling the program deletes it at once.
	///No message and no log holds anything of the content.</summary>
	public static class OldConnection {
		public const int DAYS_KEPT=30;
		///<summary>In the folder of the office CA copy, in the program folder, where nobody but an administrator can make it first.</summary>
		public const string FOLDER_NAME=ProgramNames.OldConnectionFolderName;
		///<summary>Written last: without it the copy is not complete, and the settings are as they were. Two lines, the time and this tool's release.</summary>
		public const string NOTE_FILE_NAME="kept.txt";
		private const string WHAT="the old connection";
		///<summary>The tests only.</summary>
		internal static TimeProvider TimeProviderForTests;
		internal static Func<string> FuncGetReleaseForTests;

		public static string GetFolder(string caCopyPath) {
			return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(caCopyPath)),FOLDER_NAME);
		}

		public static bool IsKept(string caCopyPath) {
			return File.Exists(Path.Combine(GetFolder(caCopyPath),NOTE_FILE_NAME));
		}

		private static DateTime GetNowUtc() {
			return (TimeProviderForTests??TimeProvider.System).GetUtcNow().UtcDateTime;
		}

		private static string GetRelease() {
			return FuncGetReleaseForTests?.Invoke()??(typeof(OldConnection).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion??"").Split('+')[0];
		}

		///<summary>Copies what is there now. An earlier copy is of an earlier change, and is replaced. Throws DbSettingsException (exit code 3): then the save must not go on, or there would be no way back.</summary>
		public static void Keep(string configPath,string caCopyPath) {
			string folder=GetFolder(caCopyPath);
			try {
				Delete(caCopyPath);
				string folderParent=Path.GetDirectoryName(folder);
				if(Directory.Exists(folderParent)) {
					OfficeCaFile.CheckExisting(folderParent,true,WHAT);
				}
				else {
					new DirectoryInfo(folderParent).Create(OfficeCaFile.GetFolderSecurity());
				}
				new DirectoryInfo(folder).Create(GetFolderSecurity());
				Write(folder,ProgramNames.ConfigFileName,File.ReadAllBytes(configPath));
				foreach(string path in new[] { caCopyPath,ImportedCertificateRecord.GetPath(caCopyPath) }) {
					if(File.Exists(path)) {
						Write(folder,Path.GetFileName(path),File.ReadAllBytes(path));
					}
				}
				Write(folder,NOTE_FILE_NAME,Encoding.ASCII.GetBytes("KeptAtUtc="+GetNowUtc().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture)+"\r\nKeptBy="+GetRelease()+"\r\n"));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException) {
				throw new DbSettingsException(DbSettingsRunner.EXIT_WRITE_FAILED,"The old database connection could not be kept for going back ("+ex.GetType().Name+"), so nothing was changed.");
			}
		}

		///<summary>A new file that only administrators can read from the start: nothing of it is ever there with other rights.</summary>
		private static void Write(string folder,string fileName,byte[] arrayBytes) {
			FileSecurity fileSecurity=new FileSecurity();
			fileSecurity.SetAccessRuleProtection(true,false);
			foreach(SecurityIdentifier securityIdentifier in GetReaders()) {
				fileSecurity.AddAccessRule(new FileSystemAccessRule(securityIdentifier,FileSystemRights.FullControl,AccessControlType.Allow));
			}
			using(FileStream fileStream=FileSystemAclExtensions.Create(new FileInfo(Path.Combine(folder,fileName)),FileMode.CreateNew,FileSystemRights.Write,FileShare.None,4096,FileOptions.WriteThrough,fileSecurity)) {
				fileStream.Write(arrayBytes,0,arrayBytes.Length);
			}
		}

		private static DirectorySecurity GetFolderSecurity() {
			DirectorySecurity directorySecurity=new DirectorySecurity();
			directorySecurity.SetAccessRuleProtection(true,false);
			foreach(SecurityIdentifier securityIdentifier in GetReaders()) {
				directorySecurity.AddAccessRule(new FileSystemAccessRule(securityIdentifier,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
			}
			return directorySecurity;
		}

		///<summary>SYSTEM and Administrators. Not elevated, which only the tests are, the account that they run as too.</summary>
		private static List<SecurityIdentifier> GetReaders() {
			List<SecurityIdentifier> listReaders=new List<SecurityIdentifier> { new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null) };
			if(!OfficeCaFile.IsElevated()) {
				using(WindowsIdentity windowsIdentity=WindowsIdentity.GetCurrent()) {
					listReaders.Add(windowsIdentity.User);
				}
			}
			return listReaders;
		}

		///<summary>The note goes first: a copy that is half deleted is none.</summary>
		private static void Delete(string caCopyPath) {
			string folder=GetFolder(caCopyPath);
			if(!Directory.Exists(folder)) {
				return;
			}
			OfficeCaFile.CheckExisting(folder,true,WHAT);
			File.Delete(Path.Combine(folder,NOTE_FILE_NAME));
			Directory.Delete(folder,true);
		}

		///<summary>After a save that failed: the copy goes when the settings still have the connection themselves. When they were saved after all, it stays. Never throws.</summary>
		public static void DiscardUnlessSaved(string configPath,string caCopyPath) {
			if(!DbSettingsRunner.HasDatabase(configPath)) {
				return;
			}
			try {
				Delete(caCopyPath);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is DbSettingsException) {
				ex.DoNothing();//it is for administrators only, and the next save replaces it
			}
		}

		///<summary>Until when the copy of this moment stays, for the message of the save.</summary>
		public static string GetTextKept() {
			return " It was kept for going back (connect.cmd /back), readable by administrators only, until "+GetNowUtc().ToLocalTime().AddDays(DAYS_KEPT).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" or the next release.";
		}

		///<summary>"" while the copy has to stay, else why it goes. A copy without a note, or with one that can't be read, goes: nobody could say when else.</summary>
		private static string GetReasonDue(string folder) {
			string pathNote=Path.Combine(folder,NOTE_FILE_NAME);
			string[] arrayLines=File.Exists(pathNote) ? File.ReadAllLines(pathNote) : new string[0];
			string GetValue(string name) {
				return arrayLines.FirstOrDefault(x => x.StartsWith(name+"=",StringComparison.Ordinal))?.Substring(name.Length+1)??"";
			}
			if(!DateTime.TryParseExact(GetValue("KeptAtUtc"),"yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out DateTime dateTimeKept)) {
				return "it was not complete";
			}
			double days=(GetNowUtc()-dateTimeKept).TotalDays;
			if(days>=DAYS_KEPT || days<-1) {//a clock that was wrong keeps nothing for years
				return DAYS_KEPT+" days are over";
			}
			return GetValue("KeptBy")==GetRelease() ? "" : "the next release is here";
		}

		///<summary>/forgetold: deletes the copy when its time is over, and with it the certificate of the version before, if this tool imported it and nothing uses it. Never throws.</summary>
		public static DbSettingsResult ForgetWhenDue(string configPath,string caCopyPath) {
			string folder=GetFolder(caCopyPath);
			try {
				if(!Directory.Exists(folder)) {
					return new DbSettingsResult(DbSettingsRunner.EXIT_OK,"No old connection is kept here.");
				}
				OfficeCaFile.CheckExisting(folder,true,WHAT);
				string reason=GetReasonDue(folder);
				if(reason=="") {
					return new DbSettingsResult(DbSettingsRunner.EXIT_OK,"The old connection stays for now.");
				}
				ImportedCertificate importedCertificate=ImportedCertificateRecord.ReadRecord(Path.Combine(folder,ProgramNames.ImportedClientCertFileName));
				string warning="";
				if(importedCertificate!=null && importedCertificate.Thumbprint!=DbConnectionConfig.NormalizeThumbprint(DbSettingsRunner.ReadCurrent(configPath).ClientCertThumbprint)) {
					warning=ClientCertificateStore.RemoveImported(importedCertificate);
				}
				Delete(caCopyPath);
				return new DbSettingsResult(DbSettingsRunner.EXIT_OK,("The old connection was deleted: "+reason+". "+warning).Trim());
			}
			catch(DbSettingsException ex) {
				return new DbSettingsResult(ex.ExitCode,ex.Message);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return new DbSettingsResult(DbSettingsRunner.EXIT_WRITE_FAILED,"The old connection could not be deleted ("+ex.GetType().Name+"). It is tried again tomorrow.");
			}
		}

		///<summary>/goback, the first step of connect.cmd /back, before this version is uninstalled: takes the certificate by which the new server knows this computer out of the store, if this tool imported it. The script
		///puts the copy back after the version before is installed. Nothing is changed when there is no complete copy (EXIT_REFUSED). Can be run again.</summary>
		public static DbSettingsResult BeginGoingBack(string caCopyPath) {
			string folder=GetFolder(caCopyPath);
			try {
				if(!IsKept(caCopyPath)) {
					return new DbSettingsResult(DbSettingsRunner.EXIT_REFUSED,"No old connection is kept on this computer. Nothing was changed.");
				}
				OfficeCaFile.CheckExisting(folder,true,WHAT);
				string pathRecord=ImportedCertificateRecord.GetPath(caCopyPath);
				ImportedCertificate importedCertificate=ImportedCertificateRecord.ReadRecord(pathRecord);
				string thumbprintOld=DbConnectionConfig.NormalizeThumbprint(DbSettingsRunner.ReadCurrent(Path.Combine(folder,ProgramNames.ConfigFileName)).ClientCertThumbprint);
				string warning="";
				if(importedCertificate!=null && importedCertificate.Thumbprint!=thumbprintOld) {
					warning=ClientCertificateStore.RemoveImported(importedCertificate);
					ImportedCertificateRecord.Write(pathRecord,(ImportedCertificate)null);
				}
				return new DbSettingsResult(DbSettingsRunner.EXIT_OK,("This computer is ready to go back. "+warning).Trim());
			}
			catch(DbSettingsException ex) {
				return new DbSettingsResult(ex.ExitCode,ex.Message);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is CryptographicException || ex is InvalidOperationException) {
				return new DbSettingsResult(DbSettingsRunner.EXIT_WRITE_FAILED,"Going back could not begin ("+ex.GetType().Name+").");
			}
		}
	}
}

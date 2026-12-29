// UPDATE-API (docs/specs/update-through-api.md, sections 4 and 5): a folder that only the system and the administrators can write to. What the updater service and the elevated copier take from there
// goes into the program folder with their rights. Linked into both; depends on .NET only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace OpenPmsDentalBusiness {
	public static class PrivateFolder {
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
	}
}

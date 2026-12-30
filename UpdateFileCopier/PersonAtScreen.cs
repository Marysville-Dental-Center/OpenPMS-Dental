// Who sits at the computer while an update is installed (docs/port-notes/UPDATE-SVC.md): the copier runs as the administrator who allowed it, and that need not be the person who works there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace UpdateFileCopier {
	///<summary>The Windows account of the session that this process runs in, beside the account it runs under. With an administrator's password typed at Windows' question the two differ; then a program that this
	///process starts runs as the administrator, and Open PMS signs in whoever Windows says it is.</summary>
	public static class PersonAtScreen {
		private const int WTS_CURRENT_SESSION=-1;
		private const int WTS_USER_NAME=5;
		private const int WTS_DOMAIN_NAME=7;

		///<summary>True only when it is certain that this process runs under the account of the person at the screen.</summary>
		public static bool IsThisProcess() {
			using WindowsIdentity windowsIdentity=WindowsIdentity.GetCurrent();
			return IsSame(GetAccountOfSession(),windowsIdentity.Name);
		}

		///<summary>Two accounts as DOMAIN\user. False when one of them is not known whole.</summary>
		public static bool IsSame(string accountOfSession,string accountOfProcess) {
			return IsWhole(accountOfSession) && IsWhole(accountOfProcess) && string.Equals(accountOfSession,accountOfProcess,StringComparison.OrdinalIgnoreCase);
		}

		///<summary>DOMAIN\user, or "" when Windows does not say it or nobody is signed in to the session.</summary>
		public static string GetAccountOfSession() {
			string userName=GetText(WTS_USER_NAME);
			string domainName=GetText(WTS_DOMAIN_NAME);
			return userName=="" || domainName=="" ? "" : domainName+"\\"+userName;
		}

		private static bool IsWhole(string account) {
			int indexSlash=(account??"").IndexOf('\\');
			return indexSlash>0 && indexSlash<account!.Length-1;
		}

		private static string GetText(int infoClass) {
			if(!WTSQuerySessionInformationW(IntPtr.Zero,WTS_CURRENT_SESSION,infoClass,out IntPtr buffer,out int _)) {
				return "";
			}
			try {
				return Marshal.PtrToStringUni(buffer)??"";
			}
			finally {
				WTSFreeMemory(buffer);
			}
		}

		[DllImport("wtsapi32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
		private static extern bool WTSQuerySessionInformationW(IntPtr hServer,int sessionId,int infoClass,out IntPtr buffer,out int bytesReturned);

		[DllImport("wtsapi32.dll")]
		private static extern void WTSFreeMemory(IntPtr memory);
	}
}

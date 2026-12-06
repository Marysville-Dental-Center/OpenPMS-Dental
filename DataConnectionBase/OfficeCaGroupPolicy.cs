// CA-GPO (docs/specs/office-ca-from-group-policy.md): the office CA of a computer with no CA file set is the root certificates Group Policy
// put in its Trusted Root Certification Authorities, read from the Group Policy store of the computer's root store alone (never the merged
// root store, whose roots Windows ships and anyone may add), read-only, each time a check needs them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace DataConnectionBase {
	///<summary>The root certificates Group Policy gives this computer (CA-GPO). The office CA when no CA file (SslCa) is set.</summary>
	public static class OfficeCaGroupPolicy {
		///<summary>Why there is no office CA at all, for the refusals of the database rule, the server check and the OpenPMS API.</summary>
		public const string MESSAGE_NONE="This computer has no office CA: no CA file is set (SslCa), and Group Policy has put no root certificate in "
			+"its Trusted Root Certification Authorities.";
		///<summary>The office CA's source in messages, where a file's path would be.</summary>
		public const string SOURCE_TEXT="the root certificates from Group Policy";
		///<summary>The tests only: what ReadRoots returns instead of the computer's Group Policy store (a new list each call: the caller disposes
		///it). Null in the program. A test that sets it sets it back to null.</summary>
		internal static Func<List<X509Certificate2>> FuncRootsForTests;

		private const int CERT_STORE_PROV_SYSTEM_W=10;
		private const int CERT_SYSTEM_STORE_LOCAL_MACHINE_GROUP_POLICY=8<<16;
		private const int CERT_STORE_OPEN_EXISTING_FLAG=0x4000;
		private const int CERT_STORE_READONLY_FLAG=0x8000;
		private const int ERROR_FILE_NOT_FOUND=2;

		///<summary>The root certificates of the Group Policy store of this computer's Trusted Root Certification Authorities: a new list, empty when
		///Group Policy put none there (also when its store does not exist), the caller disposes them. problem is "" or why the store could not be
		///read (then the list is empty).</summary>
		public static List<X509Certificate2> ReadRoots(out string problem) {
			problem="";
			if(FuncRootsForTests!=null) {
				return FuncRootsForTests();
			}
			List<X509Certificate2> listRoots=new List<X509Certificate2>();
			IntPtr hStore=CertOpenStore((IntPtr)CERT_STORE_PROV_SYSTEM_W,0,IntPtr.Zero,
				CERT_SYSTEM_STORE_LOCAL_MACHINE_GROUP_POLICY|CERT_STORE_OPEN_EXISTING_FLAG|CERT_STORE_READONLY_FLAG,"Root");
			if(hStore==IntPtr.Zero) {
				int error=Marshal.GetLastWin32Error();
				if(error!=ERROR_FILE_NOT_FOUND) {
					problem="the Group Policy root certificates of this computer cannot be read ("+new Win32Exception(error).Message+")";
				}
				return listRoots;
			}
			try {
				//X509Store(IntPtr) duplicates the handle, so this method's own handle is closed below either way.
				using(X509Store x509Store=new X509Store(hStore)) {
					X509Certificate2Collection x509Certificate2Collection=x509Store.Certificates;
					foreach(X509Certificate2 x509Certificate2 in x509Certificate2Collection) {
						using(x509Certificate2) {
							//A copy of the bytes alone, so nothing of the store's context outlives this method.
							listRoots.Add(X509CertificateLoader.LoadCertificate(x509Certificate2.RawData));
						}
					}
				}
			}
			catch(CryptographicException ex) {
				foreach(X509Certificate2 x509Certificate2 in listRoots) {
					x509Certificate2.Dispose();
				}
				listRoots.Clear();
				problem="the Group Policy root certificates of this computer cannot be read ("+ex.Message+")";
			}
			finally {
				CertCloseStore(hStore,0);
			}
			return listRoots;
		}

		///<summary>Whether Group Policy gives this computer at least one root certificate.</summary>
		public static bool HasRoots() {
			List<X509Certificate2> listRoots=ReadRoots(out string problem);
			bool hasRoots=listRoots.Count>0;
			foreach(X509Certificate2 x509Certificate2 in listRoots) {
				x509Certificate2.Dispose();
			}
			return hasRoots;
		}

		///<summary>"<subject> (<thumbprint>)" of the first root, with "and N more" for the others; "" for none. For the settings tool's line and the
		///connection test.</summary>
		public static string Describe(List<X509Certificate2> listRoots) {
			if(listRoots==null || listRoots.Count==0) {
				return "";
			}
			X509Certificate2 x509Certificate2First=listRoots.OrderBy(x => x.Subject,StringComparer.Ordinal).ThenBy(x => x.Thumbprint,StringComparer.Ordinal).First();
			string text=x509Certificate2First.Subject+" ("+x509Certificate2First.Thumbprint+")";
			if(listRoots.Count>1) {
				text+=" and "+(listRoots.Count-1).ToString(System.Globalization.CultureInfo.InvariantCulture)+" more";
			}
			return text;
		}

		[DllImport("crypt32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
		private static extern IntPtr CertOpenStore(IntPtr lpszStoreProvider,int dwEncodingType,IntPtr hCryptProv,int dwFlags,string pvPara);

		[DllImport("crypt32.dll",SetLastError=true)]
		private static extern bool CertCloseStore(IntPtr hCertStore,int dwFlags);
	}
}

// PUBLIC-INSTALL (docs/specs/public-install.md, section 3): /connect: a computer is connected with the practice's server from the folder that the server made for the workstations.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using DataConnectionBase;

namespace OpenPmsDentalDbSettings {
	///<summary>The files of the folder are tried first, before anything is saved: a folder that is old, of another practice, or whose server is away must not disconnect a computer that works. (The other silent
	///switches save the certificates first, as they are for a computer that has none, DbSettingsApi.ApplyAll.)</summary>
	public static class ConnectRun {
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(30);

		///<summary>Whether the server is healthy, and whether it knows the certificate as the program's: Test API alone doesn't ask the second.</summary>
		public static ApiConnectionTestResult Ask(string address,X509Certificate2 x509Certificate2,X509Certificate2Collection x509Certificate2CollectionCa) {
			ApiConnectionTestResult apiConnectionTestResult=ApiConnectionTest.Test(address,x509Certificate2,x509Certificate2CollectionCa,TimeProvider.System,_timeout);
			return apiConnectionTestResult.IsOk ? ApiConnectionTest.AskProgramStatus(address,x509Certificate2,x509Certificate2CollectionCa,TimeProvider.System,_timeout) : apiConnectionTestResult;
		}

		///<summary>dbSettingsRequest: address, CA file, .pfx and its password. isOther: also away from the server of another authority. funcAsk: Ask; funcTest: DbSettingsApi.Test, with what was saved. Exit codes: 0,
		///EXIT_KEY_UNREADABLE, or, with nothing changed, EXIT_BAD_VALUE, EXIT_TEST_FAILED, EXIT_OTHER_SERVER; what a save can end with (DbSettingsRunner.Apply) is as there.</summary>
		public static DbSettingsResult Run(DbSettingsRequest dbSettingsRequest,bool isOther,string configPath,string caCopyPath,
			Func<string,X509Certificate2,X509Certificate2Collection,ApiConnectionTestResult> funcAsk,Func<string,string,string,ApiConnectionTestResult> funcTest)
		{
			try {
				X509Certificate2Collection x509Certificate2CollectionCa=ApiTls.LoadOfficeCa(dbSettingsRequest.CaFile,out string problem);
				if(x509Certificate2CollectionCa==null) {
					return new DbSettingsResult(DbSettingsRunner.EXIT_BAD_VALUE,problem+" Nothing was changed.");
				}
				string addressOther=isOther ? "" : GetAddressOfAnotherAuthority(configPath,x509Certificate2CollectionCa);
				if(addressOther!="") {
					return new DbSettingsResult(DbSettingsRunner.EXIT_OTHER_SERVER,"This computer is connected with "+addressOther+", whose authority is another one than that of this folder: it is another practice's, or the practice's "
						+"server was set up anew. Nothing was changed.");
				}
				using(X509Certificate2 x509Certificate2=ClientCertificateStore.LoadPfxForAsking(dbSettingsRequest.PfxFile,dbSettingsRequest.PfxPassword??"")) {
					ApiConnectionTestResult apiConnectionTestResult=funcAsk(dbSettingsRequest.ApiAddress,x509Certificate2,x509Certificate2CollectionCa);
					if(!apiConnectionTestResult.IsOk) {
						return new DbSettingsResult(DbSettingsRunner.EXIT_TEST_FAILED,apiConnectionTestResult.GetText()+" Nothing was changed.");
					}
				}
			}
			catch(DbSettingsException ex) {
				return new DbSettingsResult(ex.ExitCode,ex.Message+" Nothing was changed.");
			}
			DbSettingsResult dbSettingsResult=DbSettingsApi.ApplyAll(dbSettingsRequest,configPath,caCopyPath,isTest:true,funcTest);
			if(dbSettingsResult.ExitCode==DbSettingsRunner.EXIT_OK && dbSettingsResult.IsKeyUnreadable) {
				dbSettingsResult.ExitCode=DbSettingsRunner.EXIT_KEY_UNREADABLE;
			}
			return dbSettingsResult;
		}

		///<summary>The address in the settings, when the computer has a connection whose office CA has no certificate in common with these; "" else. A connection whose CA can't be read doesn't work, so it holds nothing
		///up.</summary>
		private static string GetAddressOfAnotherAuthority(string configPath,X509Certificate2Collection x509Certificate2CollectionCa) {
			string address=DbSettingsApi.ReadAddress(configPath,out _);
			if(address=="") {
				return "";
			}
			X509Certificate2Collection x509Certificate2CollectionStored=ApiTls.LoadOfficeCa(DbSettingsRunner.ReadCurrent(configPath).SslCa,out _);
			if(x509Certificate2CollectionStored==null || x509Certificate2CollectionStored.Cast<X509Certificate2>().Any(x => x509Certificate2CollectionCa.Cast<X509Certificate2>().Any(y => x.RawData.SequenceEqual(y.RawData)))) {
				return "";
			}
			return address;
		}
	}
}

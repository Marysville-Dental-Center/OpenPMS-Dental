// The connection settings tool's OpenPMS API section, without its window: the address it shows, this computer's certificate by its SHA-256
// fingerprint, Test and saving the address. Package API-0b (docs/specs/openpms-api-mode.md, section 3.9).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Xml;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalDbSettings {
	///<summary>The logic of the window's OpenPMS API section (FormDbSettings shows it). The address is kept in FreeDentalConfig.xml beside the database
	///connection (ApiConnectionConfig); the API uses the database's client certificate and office CA, which the rest of the window manages; Test runs
	///before anyone signs in to the program (ApiConnectionTest); a change takes effect when the program is started again.</summary>
	public static class DbSettingsApi {
		///<summary>The address the section opens with: the switches' (/apiaddress=, "" for /apioff) or the file's. "" with the reason in problem when
		///the file cannot be read (Save then writes the address anew).</summary>
		public static string GetAddressToShow(DbSettingsRequest dbSettingsRequest,string configPath,out string problem) {
			problem="";
			string addressFile=ReadAddress(configPath,out problem);
			if(dbSettingsRequest!=null && dbSettingsRequest.ApiAddress!=null) {
				return dbSettingsRequest.ApiAddress;
			}
			return addressFile;
		}

		///<summary>The address in the file at configPath, as stored; "" when there is none, or with the reason in problem when the file cannot be read.
		///</summary>
		public static string ReadAddress(string configPath,out string problem) {
			problem="";
			try {
				return ApiConnectionConfig.ReadAddressFromFile(configPath);
			}
			catch(Exception ex) when(ex is XmlException || ex is IOException || ex is UnauthorizedAccessException) {
				problem="The OpenPMS API address cannot be read from "+ProgramNames.ConfigFileName+": "+ex.Message;
				return "";
			}
		}

		///<summary>What the section shows for this computer's certificate: "SHA-256 " and the fingerprint in groups of eight (the API registers it as the
		///office's workstation client), or why there is none. isFound says which. Password mode has no client certificate, which the API needs.</summary>
		public static string GetCertificateText(string thumbprint,bool isCertificateMode,out bool isFound) {
			isFound=false;
			if(!isCertificateMode) {
				return "None: the OpenPMS API needs the client certificate (Client credential above), not a database password.";
			}
			string sha256=ApiTls.GetSha256(thumbprint,out string problem);
			if(sha256=="") {
				return problem;
			}
			isFound=true;
			return "SHA-256 "+ApiTls.GroupHex(sha256);
		}

		///<summary>Why the address typed cannot be saved, or "" when it can ("" turns the API off).</summary>
		public static string GetAddressProblem(string addressTyped) {
			if(string.IsNullOrWhiteSpace(addressTyped)) {
				return "";
			}
			return ApiConnectionConfig.GetAddressProblem(addressTyped,out _,out _);
		}

		///<summary>Whether the address typed differs from the one in the file (both normalized; "" for none). The address typed must have no problem.
		///</summary>
		public static bool IsChanged(string addressTyped,string addressFile) {
			return Normalize(addressTyped)!=Normalize(addressFile);
		}

		private static string Normalize(string address) {
			if(string.IsNullOrWhiteSpace(address) || ApiConnectionConfig.GetAddressProblem(address,out _,out _)!="") {
				return (address??"").Trim();
			}
			return ApiConnectionConfig.Normalize(address);
		}

		///<summary>Saves the address typed when it differs from the file's (DbSettingsRunner.ApplyApiAddress: only that element, the atomic replace, the
		///file's rights reset); null when there is nothing to save.</summary>
		public static DbSettingsResult SaveAddress(string addressTyped,string configPath) {
			string addressFile=ReadAddress(configPath,out _);
			if(!IsChanged(addressTyped,addressFile)) {
				return null;
			}
			string addressNormal=string.IsNullOrWhiteSpace(addressTyped) ? "" : ApiConnectionConfig.Normalize(addressTyped);
			DbSettingsResult dbSettingsResult=DbSettingsRunner.ApplyApiAddress(addressNormal,configPath);
			if(dbSettingsResult.ExitCode==DbSettingsRunner.EXIT_OK) {
				dbSettingsResult.Message+=" It takes effect when Open PMS is started again.";
			}
			return dbSettingsResult;
		}

		///<summary>UPDATE-API (docs/specs/update-through-api.md, section 6): /silent /apiaddress= /test, as setup asks for an address: saved only when the server answers there and both certificates fit, with
		///the client certificate and the office CA that the file at configPath names. funcTest: Test (the tests give their own).</summary>
		public static DbSettingsResult TestAndSave(string address,string configPath,Func<string,string,string,ApiConnectionTestResult> funcTest) {
			DbConnectionConfig dbConnectionConfig;
			try {
				dbConnectionConfig=DbSettingsRunner.ReadCurrent(configPath);
			}
			catch(DbSettingsException ex) {
				return new DbSettingsResult(ex.ExitCode,ex.Message);
			}
			ApiConnectionTestResult apiConnectionTestResult=funcTest(address,dbConnectionConfig.ClientCertThumbprint,dbConnectionConfig.SslCa);
			if(!apiConnectionTestResult.IsOk) {
				return new DbSettingsResult(DbSettingsRunner.EXIT_TEST_FAILED,"The OpenPMS API address "+address+" was not saved. "+apiConnectionTestResult.GetText());
			}
			return DbSettingsRunner.ApplyApiAddress(address,configPath);
		}

		///<summary>Test (ApiConnectionTest.TestThisComputer): the address typed, the certificate by thumbprint, the office CA file at officeCaPath.</summary>
		public static ApiConnectionTestResult Test(string addressTyped,string thumbprint,string officeCaPath) {
			if(string.IsNullOrWhiteSpace(addressTyped)) {
				ApiConnectionTestResult apiConnectionTestResult=new ApiConnectionTestResult();
				apiConnectionTestResult.ListLines.Add("No OpenPMS API address: type the server's name to test it. Empty turns the API off.");
				return apiConnectionTestResult;
			}
			return ApiConnectionTest.TestThisComputer(addressTyped,thumbprint,officeCaPath);
		}
	}
}

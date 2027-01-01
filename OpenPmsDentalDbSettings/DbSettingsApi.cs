// The connection settings tool's OpenPMS API section, without its window: the address it shows, this computer's certificate by its SHA-256
// fingerprint, Test and saving the address. Package API-0b (docs/specs/openpms-api-mode.md, section 3.9).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography.X509Certificates;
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

		///<summary>NO-DB-PAGES (docs/specs/connection-settings-without-database.md, section 2), /check: whether the file at configPath has what the program needs to reach the OpenPMS API: an address, a
		///client certificate that is in the computer's store with its key, and an office CA that can be read. Nothing is asked over the network. 0, or 5 with all that is missing.</summary>
		public static DbSettingsResult Check(string configPath) {
			if(!File.Exists(configPath)) {
				return new DbSettingsResult(DbSettingsRunner.EXIT_REFUSED,ProgramNames.ConfigFileName+" is missing, so this computer does not know where the OpenPMS API is.");
			}
			DbConnectionConfig dbConnectionConfig;
			try {
				dbConnectionConfig=DbSettingsRunner.ReadCurrent(configPath);
			}
			catch(DbSettingsException ex) {
				return new DbSettingsResult(DbSettingsRunner.EXIT_REFUSED,ex.Message);
			}
			List<string> listMissing=new List<string>();
			string address=ReadAddress(configPath,out string problem);
			if(problem=="") {
				problem=address=="" ? "There is no address of the OpenPMS API." : GetAddressProblem(address);
			}
			listMissing.Add(problem);
			using(X509Certificate2 x509Certificate2=ApiTls.FindClientCertificate(dbConnectionConfig.ClientCertThumbprint,out problem)) {
				listMissing.Add(x509Certificate2==null ? problem : "");
			}
			listMissing.Add(ApiTls.LoadOfficeCa(dbConnectionConfig.SslCa,out problem)==null ? problem : "");
			listMissing.RemoveAll(x => x=="");
			if(listMissing.Count>0) {
				return new DbSettingsResult(DbSettingsRunner.EXIT_REFUSED,string.Join(" ",listMissing));
			}
			return new DbSettingsResult(DbSettingsRunner.EXIT_OK,"The settings have the OpenPMS API at "+address+", this computer's certificate and the office CA.");
		}

		///<summary>NO-DB-PAGES: /silent with the certificates, and with an address too when one is given. The certificates are saved first, as the test uses them; with /test the address is saved only when the
		///server answers there, and without an address the saved one is tested. funcTest: Test (the tests give their own).</summary>
		public static DbSettingsResult ApplyAll(DbSettingsRequest dbSettingsRequest,string configPath,string caCopyPath,bool isTest,Func<string,string,string,ApiConnectionTestResult> funcTest) {
			DbSettingsResult dbSettingsResult=DbSettingsRunner.Apply(dbSettingsRequest,configPath,caCopyPath);
			string address=string.IsNullOrEmpty(dbSettingsRequest.ApiAddress) ? "" : dbSettingsRequest.ApiAddress;
			if(dbSettingsResult.ExitCode!=DbSettingsRunner.EXIT_OK || (address=="" && !isTest)) {
				return dbSettingsResult;
			}
			DbSettingsResult dbSettingsResultApi;
			if(address=="") {
				dbSettingsResultApi=TestSaved(configPath,funcTest);
			}
			else {
				dbSettingsResultApi=isTest ? TestAndSave(address,configPath,funcTest) : DbSettingsRunner.ApplyApiAddress(address,configPath);
			}
			return new DbSettingsResult(dbSettingsResultApi.ExitCode,dbSettingsResult.Message+" "+dbSettingsResultApi.Message) { IsKeyUnreadable=dbSettingsResult.IsKeyUnreadable };
		}

		///<summary>NO-DB-PAGES: the test with what the file at configPath names: exit code 0, or 4 with the reason.</summary>
		public static DbSettingsResult TestSaved(string configPath,Func<string,string,string,ApiConnectionTestResult> funcTest) {
			DbConnectionConfig dbConnectionConfig;
			try {
				dbConnectionConfig=DbSettingsRunner.ReadCurrent(configPath);
			}
			catch(DbSettingsException ex) {
				return new DbSettingsResult(ex.ExitCode,ex.Message);
			}
			ApiConnectionTestResult apiConnectionTestResult=funcTest(ReadAddress(configPath,out _),dbConnectionConfig.ClientCertThumbprint,dbConnectionConfig.SslCa);
			return new DbSettingsResult(apiConnectionTestResult.IsOk ? DbSettingsRunner.EXIT_OK : DbSettingsRunner.EXIT_TEST_FAILED,apiConnectionTestResult.GetText());
		}

		///<summary>Test (ApiConnectionTest.TestThisComputer): the address typed, the certificate by thumbprint, the office CA file at officeCaPath.</summary>
		public static ApiConnectionTestResult Test(string addressTyped,string thumbprint,string officeCaPath) {
			if(string.IsNullOrWhiteSpace(addressTyped)) {
				ApiConnectionTestResult apiConnectionTestResult=new ApiConnectionTestResult();
				apiConnectionTestResult.ListLines.Add("No OpenPMS API address: type the server's name to test it.");
				return apiConnectionTestResult;
			}
			return ApiConnectionTest.TestThisComputer(addressTyped,thumbprint,officeCaPath);
		}
	}
}

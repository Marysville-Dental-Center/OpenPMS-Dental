// API-0: the connection settings tool's /apiaddress= and /apioff (docs/specs/openpms-api-mode.md, section 3.4): saved alone, silently, changing only
// the OpenPmsApi element of FreeDentalConfig.xml. API-0b (section 3.9): with /log too, and without /silent they fill the window's OpenPMS API
// section. Fictional server names; temporary files only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalDbSettings;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class ApiAddressSwitchTests {
		[TestMethod]
		public void Switches_ApiAddressAndApiOff_AloneWithSilent_OrInTheWindow() {
			DbSettingsArgs dbSettingsArgs=DbSettingsArgs.Parse(new[] { "/silent","/apiaddress=PMS.example.com:8443" });
			Assert.AreEqual("pms.example.com:8443",dbSettingsArgs.ApiAddress);
			Assert.IsFalse(dbSettingsArgs.HasChanges,"Not a change of the database settings.");
			Assert.IsTrue(DbSettingsArgs.Parse(new[] { "/silent","/apioff" }).IsApiOff);
			Assert.IsTrue(DbSettingsArgs.Parse(new[] { "/silent","/apiaddress=pms.example.com","/test" }).IsTest,"UPDATE-API: saved only after a test.");
			//API-0b: setup's silent run logs its result (/log); the window opens with the address, beside the database switches.
			Assert.AreEqual("C:\\temp\\x.log",DbSettingsArgs.Parse(new[] { "/silent","/apiaddress=pms.example.com","/log=C:\\temp\\x.log" }).LogFile);
			DbSettingsArgs dbSettingsArgsWindow=DbSettingsArgs.Parse(new[] { "/server=db.example.com","/database=opendental","/user=opms_app",
				"/apiaddress=PMS.example.com:8443" });
			Assert.IsFalse(dbSettingsArgsWindow.IsSilent);
			DbSettingsRequest dbSettingsRequest=DbSettingsRunner.RequestFromArgs(dbSettingsArgsWindow,null);
			Assert.AreEqual("pms.example.com:8443",dbSettingsRequest.ApiAddress,"The window opens with it.");
			Assert.AreEqual("db.example.com",dbSettingsRequest.Server);
			Assert.AreEqual("",DbSettingsRunner.RequestFromArgs(DbSettingsArgs.Parse(new[] { "/apioff" }),null).ApiAddress,"/apioff: none.");
			Assert.IsNull(DbSettingsRunner.RequestFromArgs(DbSettingsArgs.Parse(new[] { "/server=db.example.com" }),null).ApiAddress,"The file's.");
			foreach(string[] arrayArgs in new[] {
				new[] { "/silent","/apiaddress=pms.example.com","/server=db.example.com" },
				new[] { "/silent","/apiaddress=pms.example.com","/secretsfile=C:\\temp\\s.txt" },
				new[] { "/silent","/apiaddress=pms.example.com","/apioff" },
				new[] { "/apiaddress=pms.example.com","/apioff" },
				new[] { "/silent","/apioff","/test" },
				new[] { "/check","/apioff" },
			})
			{
				DbSettingsException dbSettingsException=Assert.ThrowsExactly<DbSettingsException>(() => DbSettingsArgs.Parse(arrayArgs),string.Join(" ",arrayArgs));
				Assert.AreEqual(DbSettingsRunner.EXIT_BAD_ARGS,dbSettingsException.ExitCode);
			}
			DbSettingsException dbSettingsExceptionValue=Assert.ThrowsExactly<DbSettingsException>(
				() => DbSettingsArgs.Parse(new[] { "/silent","/apiaddress=https://pms.example.com" }));
			Assert.AreEqual(DbSettingsRunner.EXIT_BAD_VALUE,dbSettingsExceptionValue.ExitCode);
			StringAssert.Contains(DbSettingsArgs.Usage(),"/apiaddress=");
		}

		///<summary>UPDATE-API (docs/specs/update-through-api.md, section 6): the address that setup asked for is saved only when the server answered there, tested with what the settings name.</summary>
		[TestMethod]
		public void TestAndSave_SavesOnlyWhatAnswers() {
			string folder=Path.Combine(Path.GetTempPath(),"ApiAddressSwitchTests_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			try {
				string path=Path.Combine(folder,"FreeDentalConfig.xml");
				string textBefore="<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<ConnectionSettings>\r\n  <DatabaseConnection>\r\n    <ComputerName>db.example.com</ComputerName>\r\n"
					+"    <Database>opendental</Database>\r\n    <SslCa>C:\\ca.pem</SslCa>\r\n    <ClientCertThumbprint>"+new string('A',40)+"</ClientCertThumbprint>\r\n  </DatabaseConnection>\r\n</ConnectionSettings>\r\n";
				File.WriteAllText(path,textBefore);
				string asked="";
				ApiConnectionTestResult Answer(bool isOk,string address,string thumbprint,string ca) {
					asked=address+" "+thumbprint+" "+ca;
					return new ApiConnectionTestResult { IsOk=isOk,ListLines={ "No answer." } };
				}
				DbSettingsResult dbSettingsResult=DbSettingsApi.TestAndSave("pms.example.com",path,(a,t,c) => Answer(false,a,t,c));
				Assert.AreEqual(DbSettingsRunner.EXIT_TEST_FAILED,dbSettingsResult.ExitCode);
				Assert.AreEqual("The OpenPMS API address pms.example.com was not saved. No answer.",dbSettingsResult.Message);
				Assert.AreEqual("pms.example.com "+new string('A',40)+" C:\\ca.pem",asked);
				Assert.AreEqual(textBefore,File.ReadAllText(path));
				Assert.AreEqual(DbSettingsRunner.EXIT_OK,DbSettingsApi.TestAndSave("pms.example.com",path,(a,t,c) => Answer(true,a,t,c)).ExitCode);
				Assert.AreEqual("pms.example.com",ApiConnectionConfig.ReadAddressFromFile(path));
			}
			finally {
				Directory.Delete(folder,true);
			}
		}

		[TestMethod]
		public void ApplyApiAddress_ChangesOnlyTheElement() {
			string folder=Path.Combine(Path.GetTempPath(),"ApiAddressSwitchTests_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			try {
				string path=Path.Combine(folder,"FreeDentalConfig.xml");
				string textBefore="<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<ConnectionSettings>\r\n  <ConnectionString>Server=localhost;Database=opendental</ConnectionString>"
					+"\r\n  <DatabaseConnection>\r\n    <ComputerName>db.example.com</ComputerName>\r\n    <Database>opendental</Database>\r\n  </DatabaseConnection>\r\n"
					+"</ConnectionSettings>\r\n";
				File.WriteAllText(path,textBefore);
				DbSettingsResult dbSettingsResult=DbSettingsRunner.ApplyApiAddress("pms.example.com:8443",path);
				Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
				Assert.AreEqual("pms.example.com:8443",ApiConnectionConfig.ReadAddressFromFile(path));
				string textAfter=File.ReadAllText(path);
				StringAssert.Contains(textAfter,"<ConnectionString>Server=localhost;Database=opendental</ConnectionString>",
					"Unlike a save of the database settings, the connection string stays.");
				Assert.AreEqual("db.example.com",DbConnectionConfig.ReadFile(path).ServerName);
				Assert.AreEqual(DbSettingsRunner.EXIT_OK,DbSettingsRunner.ApplyApiAddress("",path).ExitCode);
				Assert.AreEqual("",ApiConnectionConfig.ReadAddressFromFile(path));
				Assert.AreEqual(DbSettingsRunner.EXIT_BAD_VALUE,DbSettingsRunner.ApplyApiAddress("pms example",path).ExitCode);
			}
			finally {
				Directory.Delete(folder,true);
			}
		}
	}
}

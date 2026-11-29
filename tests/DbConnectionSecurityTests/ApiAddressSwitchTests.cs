// API-0: the connection settings tool's /apiaddress= and /apioff (docs/specs/openpms-api-mode.md, section 3.4): saved alone, silently, without /log,
// changing only the OpenPmsApi element of FreeDentalConfig.xml. Fictional server names; temporary files only.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
using System;
using System.IO;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalDbSettings;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class ApiAddressSwitchTests {
		[TestMethod]
		public void Switches_ApiAddressAndApiOff_GoWithSilentOnly() {
			DbSettingsArgs dbSettingsArgs=DbSettingsArgs.Parse(new[] { "/silent","/apiaddress=PMS.example.com:8443" });
			Assert.AreEqual("pms.example.com:8443",dbSettingsArgs.ApiAddress);
			Assert.IsFalse(dbSettingsArgs.HasChanges,"Not a change of the database settings.");
			Assert.IsTrue(DbSettingsArgs.Parse(new[] { "/silent","/apioff" }).IsApiOff);
			foreach(string[] arrayArgs in new[] {
				new[] { "/apiaddress=pms.example.com" },
				new[] { "/silent","/apiaddress=pms.example.com","/server=db.example.com" },
				new[] { "/silent","/apiaddress=pms.example.com","/log=C:\\temp\\x.log" },
				new[] { "/silent","/apiaddress=pms.example.com","/apioff" },
				new[] { "/silent","/apioff","/test" },
				new[] { "/apioff" },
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

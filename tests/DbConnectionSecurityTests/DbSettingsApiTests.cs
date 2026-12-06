// API-0b: the connection settings tool's OpenPMS API section without its window (DbSettingsApi, docs/specs/openpms-api-mode.md section 3.9): the
// address it opens with, the certificate text, the address check, and Save, which writes the address only when it changed and keeps it when the
// database settings are saved (an upgrade keeps an existing address). Fictional server names; temporary files only; no certificate store.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalDbSettings;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class DbSettingsApiTests {
		private static string MakeFolder() {
			string folder=Path.Combine(Path.GetTempPath(),"DbSettingsApiTests_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			return folder;
		}

		[TestMethod]
		public void AddressToShow_TheSwitchesThenTheFile() {
			string folder=MakeFolder();
			try {
				string path=Path.Combine(folder,"FreeDentalConfig.xml");
				Assert.AreEqual("",DbSettingsApi.GetAddressToShow(new DbSettingsRequest(),path,out string problemNone));
				Assert.AreEqual("",problemNone,"No file: no address, no problem.");
				ApiConnectionConfig.SaveAddress(path,"pms.example.com:8443");
				Assert.AreEqual("pms.example.com:8443",DbSettingsApi.GetAddressToShow(new DbSettingsRequest(),path,out _));
				Assert.AreEqual("api.example.com",DbSettingsApi.GetAddressToShow(new DbSettingsRequest() { ApiAddress="api.example.com" },path,out _));
				Assert.AreEqual("",DbSettingsApi.GetAddressToShow(new DbSettingsRequest() { ApiAddress="" },path,out _),"/apioff");
				File.WriteAllText(path,"not xml");
				Assert.AreEqual("",DbSettingsApi.GetAddressToShow(new DbSettingsRequest(),path,out string problemBad));
				StringAssert.Contains(problemBad,"cannot be read");
			}
			finally {
				Directory.Delete(folder,true);
			}
		}

		[TestMethod]
		public void CertificateText_PasswordModeHasNone_NoThumbprintSaysWhy() {
			Assert.AreEqual("None: the OpenPMS API needs the client certificate (Client credential above), not a database password.",
				DbSettingsApi.GetCertificateText("0123456789ABCDEF0123456789ABCDEF01234567",false,out bool isFoundPassword));
			Assert.IsFalse(isFoundPassword);
			StringAssert.Contains(DbSettingsApi.GetCertificateText("",true,out bool isFoundNone),"ClientCertThumbprint");
			Assert.IsFalse(isFoundNone);
		}

		[TestMethod]
		public void AddressCheck_AndWhetherItChanged() {
			Assert.AreEqual("",DbSettingsApi.GetAddressProblem(""),"Empty turns the API off.");
			Assert.AreEqual("",DbSettingsApi.GetAddressProblem("pms.example.com:8443"));
			StringAssert.Contains(DbSettingsApi.GetAddressProblem("https://pms.example.com"),"no https://");
			StringAssert.Contains(DbSettingsApi.GetAddressProblem("pms.example.com:70000"),"port");
			Assert.IsFalse(DbSettingsApi.IsChanged("PMS.example.com:443","pms.example.com"),"Compared as stored.");
			Assert.IsTrue(DbSettingsApi.IsChanged("","pms.example.com"));
			Assert.IsTrue(DbSettingsApi.IsChanged("pms.example.com:8443","pms.example.com"));
			Assert.IsFalse(DbSettingsApi.IsChanged(" ",""));
			StringAssert.Contains(DbSettingsApi.Test(" ","","").GetText(),"No OpenPMS API address");
		}

		[TestMethod]
		public void Save_OnlyWhenChanged_AndTheDatabaseSaveKeepsTheAddress() {
			string folder=MakeFolder();
			try {
				string path=Path.Combine(folder,"FreeDentalConfig.xml");
				string caCopy=Path.Combine(folder,"OfficeCA.pem");
				DbSettingsResult dbSettingsResultDb=DbSettingsRunner.Apply(new DbSettingsRequest() { Server="localhost",Database="opendental",User="opms_app",
					Auth=DbSettingsAuth.Password,DbPassword="" },path,caCopy);
				Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResultDb.ExitCode,dbSettingsResultDb.Message);
				DbSettingsResult dbSettingsResult=DbSettingsApi.SaveAddress("PMS.example.com:8443",path);
				Assert.IsNotNull(dbSettingsResult);
				Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
				Assert.AreEqual("Saved the OpenPMS API address pms.example.com:8443. It takes effect when Open PMS is started again.",dbSettingsResult.Message);
				Assert.AreEqual("pms.example.com:8443",ApiConnectionConfig.ReadAddressFromFile(path));
				DateTime dateTimeWritten=File.GetLastWriteTimeUtc(path);
				Assert.IsNull(DbSettingsApi.SaveAddress("pms.example.com:8443",path),"Unchanged: nothing to save.");
				Assert.AreEqual(dateTimeWritten,File.GetLastWriteTimeUtc(path));
				//A later save of the database settings (the window's Save, setup's upgrade with security switches) keeps the address.
				dbSettingsResultDb=DbSettingsRunner.Apply(new DbSettingsRequest() { User="opms_other",Auth=DbSettingsAuth.Password,DbPassword="" },path,caCopy);
				Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResultDb.ExitCode,dbSettingsResultDb.Message);
				Assert.AreEqual("opms_other",DbConnectionConfig.ReadFile(path).User);
				Assert.AreEqual("pms.example.com:8443",ApiConnectionConfig.ReadAddressFromFile(path),"The database save keeps the OpenPmsApi element.");
				DbSettingsResult dbSettingsResultOff=DbSettingsApi.SaveAddress("",path);
				Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResultOff.ExitCode,dbSettingsResultOff.Message);
				Assert.AreEqual("",ApiConnectionConfig.ReadAddressFromFile(path),"Empty turns the API off.");
				Assert.AreEqual("localhost",DbConnectionConfig.ReadFile(path).ServerName);
			}
			finally {
				Directory.Delete(folder,true);
			}
		}
	}
}

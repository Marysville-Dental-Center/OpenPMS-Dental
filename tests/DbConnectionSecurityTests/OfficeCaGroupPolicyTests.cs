// CA-GPO (docs/specs/office-ca-from-group-policy.md): with no CA file set, the office CA is the root certificates Group Policy gives the
// computer. The tests replace the computer's Group Policy store (OfficeCaGroupPolicy.FuncRootsForTests): every test of this assembly starts
// with none (TestAssembly.AssemblyInitialize), so no result depends on the computer the tests run on; these give synthetic roots. One test
// reads the computer's real store and checks only that it can be read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalDbSettings;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class OfficeCaGroupPolicyTests {
		private const string HOST="db.example.test";
		private TestCertificateAuthority _caOffice;
		private string _folder;

		[TestInitialize]
		public void SetUp() {
			_caOffice=TestCertificateAuthority.CreateRoot("CN=Synthetic Office CA "+Guid.NewGuid().ToString("N"));
			_folder=TestHelpers.NewTempFolder();
		}

		[TestCleanup]
		public void CleanUp() {
			TestAssembly.SetGroupPolicyRoots();
			_caOffice?.Dispose();
			TestHelpers.DeleteFolder(_folder);
		}

		private void SetOfficeCaInGroupPolicy() {
			TestAssembly.SetGroupPolicyRoots(_caOffice.GetPublic());
		}

		private static List<string> GetMissing(string sslCa,string officeCaPath,bool hasRoots) {
			return DbConnectionSecurity.GetMissing(HOST,MySqlConnectionProtocol.Sockets,MySqlSslMode.VerifyFull,sslCa,MySqlCertificateStoreLocation.None,"",
				hasPassword:true,officeCaPath:officeCaPath,hasGroupPolicyRoots:() => hasRoots);
		}

		#region The rule
		[TestMethod]
		public void Rule_NoCaFile_PassesWithAGroupPolicyRoot_RefusedWithout() {
			CollectionAssert.AreEqual(new string[0],GetMissing("","",hasRoots:true),"No file: the Group Policy roots are the office CA.");
			CollectionAssert.AreEqual(new[] { "the office CA (a CA file, SslCa, or a root certificate from Group Policy)" },GetMissing("","",hasRoots:false));
		}

		[TestMethod]
		public void Rule_ThisComputersCaFile_NeverFallsBackToGroupPolicy() {
			string pathCa=_caOffice.WritePem(_folder,"office-ca.pem");
			CollectionAssert.AreEqual(new[] { "this computer's office CA certificate file (SslCa="+pathCa+", now none)" },
				GetMissing("",pathCa,hasRoots:true));
			CollectionAssert.AreEqual(new string[0],GetMissing(pathCa,pathCa,hasRoots:false),"With its file, as before.");
		}

		[TestMethod]
		public void Rule_TheProgramsString_ReadsTheGroupPolicyStore() {
			string connectionString="Server="+HOST+";Database=opendental;User ID=opmsd;Password=synthetic;SslMode=VerifyFull";
			CollectionAssert.Contains(DbConnectionSecurity.GetMissing(connectionString),
				"the office CA (a CA file, SslCa, or a root certificate from Group Policy)");
			SetOfficeCaInGroupPolicy();
			CollectionAssert.AreEqual(new string[0],DbConnectionSecurity.GetMissing(connectionString));
		}
		#endregion The rule

		#region The driver string and the server check
		[TestMethod]
		public void DriverString_NoCaFile_IsCheckedByTheProgram_WithTheGroupPolicyRoots() {
			string connectionString="Server="+HOST+";Database=opendental;User ID=opmsd;Password=synthetic;SslMode=VerifyFull;Connection Timeout="
				+(20+DateTime.Now.Ticks%9).ToString(System.Globalization.CultureInfo.InvariantCulture);
			string driverString=DbConnectionSecurity.GetDriverConnectionString(connectionString,out OfficeCaServerVerifier verifier);
			MySqlConnectionStringBuilder builder=new MySqlConnectionStringBuilder(driverString);
			Assert.AreEqual(MySqlSslMode.Required,builder.SslMode,"The driver never applies its own Windows-trust check.");
			Assert.AreEqual("",builder.SslCa);
			Assert.IsNotNull(verifier,"The program checks the server itself.");
			Assert.AreEqual("",verifier.CaPath);
			Assert.IsTrue(verifier.IsHostNameChecked);
			Assert.AreEqual(OfficeCaGroupPolicy.SOURCE_TEXT,verifier.CaSourceText);
		}

		[TestMethod]
		public void Verifier_GroupPolicyRoot_AcceptsItsServer_RefusesAnotherCas() {
			SetOfficeCaInGroupPolicy();
			OfficeCaServerVerifier verifier=new OfficeCaServerVerifier("",HOST,isHostNameChecked:true);
			X509Certificate2 certificate=_caOffice.Issue("CN="+HOST,new[] { HOST },null);
			Assert.AreEqual("",verifier.GetRefusal(certificate,new X509Certificate2[0]));
			using(TestCertificateAuthority caOther=TestCertificateAuthority.CreateRoot("CN=Synthetic Other CA "+Guid.NewGuid().ToString("N"))) {
				X509Certificate2 certificateOther=caOther.Issue("CN="+HOST,new[] { HOST },null);
				string refusal=verifier.GetRefusal(certificateOther,new[] { caOther.GetPublic() });
				StringAssert.Contains(refusal,"does not chain to the office CA (the root certificates from Group Policy)");
			}
		}

		[TestMethod]
		public void Verifier_NoCaFile_NoGroupPolicyRoot_Refused() {
			OfficeCaServerVerifier verifier=new OfficeCaServerVerifier("",HOST,isHostNameChecked:true);
			X509Certificate2 certificate=_caOffice.Issue("CN="+HOST,new[] { HOST },null);
			Assert.AreEqual(OfficeCaGroupPolicy.MESSAGE_NONE,verifier.GetRefusal(certificate,new X509Certificate2[0]));
		}
		#endregion The driver string and the server check

		#region The OpenPMS API
		[TestMethod]
		public void ApiOfficeCa_NoFile_IsTheGroupPolicyRoots() {
			X509Certificate2Collection x509Certificate2Collection=ApiTls.LoadOfficeCa("",out string problem);
			Assert.IsNull(x509Certificate2Collection);
			Assert.AreEqual(OfficeCaGroupPolicy.MESSAGE_NONE,problem);
			SetOfficeCaInGroupPolicy();
			x509Certificate2Collection=ApiTls.LoadOfficeCa("",out problem);
			Assert.AreEqual("",problem);
			Assert.AreEqual(1,x509Certificate2Collection.Count);
			Assert.AreEqual(_caOffice.Certificate.Thumbprint,x509Certificate2Collection[0].Thumbprint);
		}
		#endregion The OpenPMS API

		#region The settings tool
		[TestMethod]
		public void ToolSwitch_CaGroupPolicy() {
			DbSettingsArgs dbSettingsArgs=DbSettingsArgs.Parse(new[] { "/ca=GroupPolicy" });
			Assert.IsTrue(dbSettingsArgs.IsCaGroupPolicy);
			Assert.IsNull(dbSettingsArgs.CaFile);
			Assert.IsTrue(dbSettingsArgs.HasChanges);
			Assert.IsFalse(DbSettingsArgs.Parse(new[] { "/ca=office-ca.pem" }).IsCaGroupPolicy);
		}

		[TestMethod]
		public void ToolSave_NoCaFile_WithAGroupPolicyRoot_RefusedWithout() {
			string config=TestHelpers.WriteConfig(_folder,"ComputerName","localhost","Database","opendental","User","root","Password","");
			string caCopy=DbConnectionConfig.GetOfficeCaCopyPath(Path.Combine(_folder,"program"));
			DbSettingsRequest dbSettingsRequest=new DbSettingsRequest() { Server=HOST,Database="opendental",User="opmsd",Auth=DbSettingsAuth.Password,
				DbPassword=TestHelpers.SECRET };
			DbSettingsResult dbSettingsResult=DbSettingsRunner.Apply(dbSettingsRequest,config,caCopy);
			Assert.AreEqual(DbSettingsRunner.EXIT_REFUSED,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			StringAssert.Contains(dbSettingsResult.Message,"or a root certificate that Group Policy puts in this computer's Trusted Root Certification Authorities");
			SetOfficeCaInGroupPolicy();
			dbSettingsResult=DbSettingsRunner.Apply(dbSettingsRequest,config,caCopy);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.AreEqual("",DbConnectionConfig.ReadFile(config).SslCa);
			Assert.IsFalse(File.Exists(caCopy),"No file was given, so none is copied.");
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,DbSettingsRunner.Check(config).ExitCode,"It passes the rule as the program applies it.");
		}

		[TestMethod]
		public void ToolSave_UseGroupPolicy_RemovesTheCaFile() {
			string config=TestHelpers.WriteConfig(_folder,"ComputerName","localhost","Database","opendental","User","root","Password","");
			string caCopy=DbConnectionConfig.GetOfficeCaCopyPath(Path.Combine(_folder,"program"));
			DbSettingsResult dbSettingsResult=DbSettingsRunner.Apply(new DbSettingsRequest() { Server=HOST,Database="opendental",User="opmsd",
				CaFile=_caOffice.WritePem(_folder,"picked-ca.pem"),Auth=DbSettingsAuth.Password,DbPassword=TestHelpers.SECRET },config,caCopy);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.AreEqual(caCopy,DbConnectionConfig.ReadFile(config).SslCa);
			//Without a Group Policy root, Use Group Policy is refused and the file stays.
			dbSettingsResult=DbSettingsRunner.Apply(new DbSettingsRequest() { IsCaGroupPolicy=true },config,caCopy);
			Assert.AreEqual(DbSettingsRunner.EXIT_REFUSED,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.AreEqual(caCopy,DbConnectionConfig.ReadFile(config).SslCa);
			SetOfficeCaInGroupPolicy();
			dbSettingsResult=DbSettingsRunner.Apply(new DbSettingsRequest() { IsCaGroupPolicy=true },config,caCopy);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.AreEqual("",DbConnectionConfig.ReadFile(config).SslCa);
			Assert.AreEqual(TestHelpers.SECRET,DbConnectionConfig.ReadFile(config).GetPassword(),"The rest of the settings stay.");
		}
		#endregion The settings tool

		[TestMethod]
		public void TheComputersGroupPolicyStore_CanBeRead() {
			TestAssembly.UseTheComputersGroupPolicyStore();
			List<X509Certificate2> listRoots=OfficeCaGroupPolicy.ReadRoots(out string problem);
			Assert.AreEqual("",problem,"The store opens read-only (or does not exist, which is no roots).");
			Assert.IsTrue(listRoots.All(x => x.RawData.Length>0));
			foreach(X509Certificate2 x509Certificate2 in listRoots) {
				x509Certificate2.Dispose();
			}
		}

		[TestMethod]
		public void Describe_FirstRootAndHowManyMore() {
			Assert.AreEqual("",OfficeCaGroupPolicy.Describe(new List<X509Certificate2>()));
			using(TestCertificateAuthority caOther=TestCertificateAuthority.CreateRoot("CN=Synthetic Z CA "+Guid.NewGuid().ToString("N"))) {
				string text=OfficeCaGroupPolicy.Describe(new List<X509Certificate2> { caOther.GetPublic(),_caOffice.GetPublic() });
				StringAssert.StartsWith(text,_caOffice.Certificate.Subject+" ("+_caOffice.Certificate.Thumbprint+")");
				StringAssert.EndsWith(text," and 1 more");
			}
		}
	}
}

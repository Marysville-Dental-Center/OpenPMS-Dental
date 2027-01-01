// NO-DB-PAGES (docs/specs/connection-settings-without-database.md): the connection settings of a computer that works through the OpenPMS API only: a save takes the old database connection out of the
// file and keeps the certificates, the switches of the database are refused, and /check looks for the address, the certificate and the office CA. Throwaway certificates in a store of the test's own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalDbSettings;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class NoDatabaseSettingsTests {
		private const string ADDRESS="pms.example.com:8443";
		private string _folder;

		[TestInitialize]
		public void SetUp() {
			_folder=TestHelpers.NewTempFolder();
		}

		[TestCleanup]
		public void CleanUp() {
			ClientCertificateStore.ActionAfterKeysStoredForTests=null;
			ClientCertificateStore.StoreNameForTests=null;
			TestHelpers.DeleteFolder(_folder);
			ClientCertificateTestStore.AssertCleanedUp();
		}

		private static ApiConnectionTestResult Answer(bool isOk) {
			return new ApiConnectionTestResult { IsOk=isOk,ListLines={ isOk ? "The OpenPMS API answers." : "No answer." } };
		}

		#region Saving
		///<summary>Server, database, user and the password in each of its forms go, and so does a connection string; the certificates, the address and what else stands in the file stay.</summary>
		[TestMethod]
		public void Save_TakesTheDatabaseOut_AndKeepsTheCertificates() {
			string caCopy=DbConnectionConfig.GetOfficeCaCopyPath(Path.Combine(_folder,"program"));
			string config=TestHelpers.WriteConfig(_folder,"ComputerName",TestHelpers.NETWORK_HOST,"Database","opendental","User","opmsd","Password",TestHelpers.SECRET,"MySQLPassHash",TestHelpers.SECRET);
			File.WriteAllText(config,File.ReadAllText(config).Replace("<DatabaseConnection>","<ConnectionString>Server=localhost;Password="+TestHelpers.SECRET+"</ConnectionString><DatabaseConnection>"));
			ApiConnectionConfig.SaveAddress(config,ADDRESS);
			Assert.IsTrue(DbSettingsRunner.HasDatabase(config));
			using ClientCertificateTestStore clientCertificateTestStore=new ClientCertificateTestStore();
			string pathPfx=clientCertificateTestStore.WritePfx(_folder,TestKeyKind.CngRsa,out string thumbprint);
			ClientCertificateStore.ActionAfterKeysStoredForTests=x => clientCertificateTestStore.TrackKeys(x);
			ClientCertificateStore.StoreNameForTests=clientCertificateTestStore.Name;
			DbSettingsResult dbSettingsResult=DbSettingsRunner.Apply(new DbSettingsRequest() { IsDatabaseRemoved=true,CaFile=TestHelpers.WriteCaPem(_folder,"picked-ca.pem"),PfxFile=pathPfx,
				PfxPassword=clientCertificateTestStore.Password },config,caCopy);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			StringAssert.Contains(dbSettingsResult.Message,"The old database connection was taken out of");
			string text=File.ReadAllText(config);
			foreach(string gone in new[] { TestHelpers.SECRET,TestHelpers.NETWORK_HOST,"opmsd","ConnectionString>","MySQLPassDpapi" }) {
				Assert.IsFalse(text.Contains(gone),gone);
			}
			DbConnectionConfig dbConnectionConfig=DbConnectionConfig.ReadFile(config);
			Assert.AreEqual("",dbConnectionConfig.ServerName+dbConnectionConfig.Database+dbConnectionConfig.User);
			Assert.AreEqual(thumbprint,dbConnectionConfig.ClientCertThumbprint);
			Assert.AreEqual(caCopy,dbConnectionConfig.SslCa);
			Assert.AreEqual(ADDRESS,ApiConnectionConfig.ReadAddressFromFile(config));
			StringAssert.Contains(text,"<CompName>SYNTHETIC-PC</CompName>");
			Assert.IsFalse(DbSettingsRunner.HasDatabase(config));
			//Again, as /removedatabase of the next setup: nothing is given, everything stays, and it says nothing of a database.
			dbSettingsResult=DbSettingsRunner.Apply(DbSettingsRunner.RequestFromArgs(DbSettingsArgs.Parse(new[] { "/silent","/removedatabase" }),null),config,caCopy);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.AreEqual("Saved this computer's certificate and the office CA for the OpenPMS API.",dbSettingsResult.Message);
			Assert.AreEqual(thumbprint,DbConnectionConfig.ReadFile(config).ClientCertThumbprint);
		}

		///<summary>A computer that used the database's password has no certificate: nothing is saved, and the message says what to do.</summary>
		[TestMethod]
		public void Save_WithoutACertificateOrAnOfficeCa_ChangesNothing() {
			string config=TestHelpers.WriteConfig(_folder,"ComputerName","localhost","Database","opendental","User","root","Password","");
			string before=File.ReadAllText(config);
			string caCopy=Path.Combine(_folder,"ca-copy.pem");
			foreach(bool isWindow in new[] { true,false }) {
				DbSettingsResult dbSettingsResult=DbSettingsRunner.Apply(new DbSettingsRequest() { IsDatabaseRemoved=true,IsWindow=isWindow,CaFile=TestHelpers.WriteCaPem(_folder) },config,caCopy);
				Assert.AreEqual(DbSettingsRunner.EXIT_BAD_VALUE,dbSettingsResult.ExitCode);
				StringAssert.Contains(dbSettingsResult.Message,isWindow ? "Import .pfx..." : "/pfx=");
				Assert.IsFalse(dbSettingsResult.Message.Contains("password",StringComparison.OrdinalIgnoreCase),dbSettingsResult.Message);
			}
			DbSettingsResult dbSettingsResultCa=DbSettingsRunner.Apply(new DbSettingsRequest() { IsDatabaseRemoved=true,CaFile=Path.Combine(_folder,"missing.pem") },config,caCopy);
			Assert.AreEqual(DbSettingsRunner.EXIT_BAD_VALUE,dbSettingsResultCa.ExitCode);
			Assert.AreEqual(before,File.ReadAllText(config));
			Assert.IsFalse(File.Exists(caCopy));
		}

		///<summary>The certificates first, as the test uses them; the address only when the server answers.</summary>
		[TestMethod]
		public void SilentRun_SavesTheAddress_OnlyWhenTheServerAnswers() {
			string caCopy=DbConnectionConfig.GetOfficeCaCopyPath(Path.Combine(_folder,"program"));
			string config=TestHelpers.WriteConfig(_folder,"ComputerName","localhost","Database","opendental","User","root","Password","");
			using ClientCertificateTestStore clientCertificateTestStore=new ClientCertificateTestStore();
			string pathPfx=clientCertificateTestStore.WritePfx(_folder,TestKeyKind.CngRsa,out string thumbprint);
			ClientCertificateStore.ActionAfterKeysStoredForTests=x => clientCertificateTestStore.TrackKeys(x);
			ClientCertificateStore.StoreNameForTests=clientCertificateTestStore.Name;
			DbSettingsArgs dbSettingsArgs=DbSettingsArgs.Parse(new[] { "/silent","/test","/apiaddress="+ADDRESS,"/ca="+TestHelpers.WriteCaPem(_folder),"/pfx="+pathPfx,"/secretsfile=C:\\temp\\s.txt" });
			DbSettingsRequest dbSettingsRequest=DbSettingsRunner.RequestFromArgs(dbSettingsArgs,DbSettingsSecrets.Parse("PfxPassword="+clientCertificateTestStore.Password+"\nDbPassword=no longer used"));
			string asked="";
			DbSettingsResult Run(bool isOk) => DbSettingsApi.ApplyAll(dbSettingsRequest,config,caCopy,dbSettingsArgs.IsTest,(address,thumbprintAsked,ca) => {
				asked=address+" "+thumbprintAsked+" "+ca;
				return Answer(isOk);
			});
			DbSettingsResult dbSettingsResult=Run(false);
			Assert.AreEqual(DbSettingsRunner.EXIT_TEST_FAILED,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.AreEqual(ADDRESS+" "+thumbprint+" "+caCopy,asked);
			Assert.AreEqual("",ApiConnectionConfig.ReadAddressFromFile(config));
			Assert.AreEqual(thumbprint,DbConnectionConfig.ReadFile(config).ClientCertThumbprint,"The certificate is saved: the next try needs only the address.");
			dbSettingsResult=Run(true);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.AreEqual(ADDRESS,ApiConnectionConfig.ReadAddressFromFile(config));
		}
		#endregion Saving

		#region Switches
		[TestMethod]
		public void Switches_OfTheDatabase_AreRefused_WithWhatTakesTheirPlace() {
			foreach(string name in new[] { "/server=db.example.com","/database=opendental","/user=opmsd","/auth=password" }) {
				string problem=DbSettingsArgs.Parse(new[] { name }).GetDatabaseSwitchProblem();
				StringAssert.Contains(problem,"The switch "+name.Split('=')[0]+"= is no longer used");
				StringAssert.Contains(problem,"/apiaddress=");
			}
			foreach(string[] arrayArgs in new[] { new string[0],new[] { "/pfx=a.pfx" },new[] { "/auth=certificate" },new[] { "/silent","/removedatabase" },new[] { "/check" } }) {
				Assert.AreEqual("",DbSettingsArgs.Parse(arrayArgs).GetDatabaseSwitchProblem(),string.Join(" ",arrayArgs));
			}
			string usage=DbSettingsArgs.Usage();
			Assert.IsFalse(new[] { "/server","/database=","/user","DbPassword" }.Any(x => usage.Contains(x)),usage);
			StringAssert.Contains(usage,"/removedatabase");
		}

		[TestMethod]
		public void Switches_AddressAndCertificate_InOneSilentRun() {
			DbSettingsArgs dbSettingsArgs=DbSettingsArgs.Parse(new[] { "/silent","/apiaddress="+ADDRESS,"/ca=grouppolicy","/pfx=a.pfx","/prompt","/removedatabase" });
			Assert.IsTrue(dbSettingsArgs.HasChanges && dbSettingsArgs.IsCaGroupPolicy && dbSettingsArgs.IsDatabaseRemoved);
			DbSettingsRequest dbSettingsRequest=DbSettingsRunner.RequestFromArgs(dbSettingsArgs,null);
			Assert.IsTrue(dbSettingsRequest.IsDatabaseRemoved);
			Assert.AreEqual(ADDRESS,dbSettingsRequest.ApiAddress);
			Assert.IsFalse(DbSettingsArgs.Parse(new[] { "/silent","/apiaddress="+ADDRESS }).HasChanges,"The address alone changes nothing else.");
			foreach(string[] arrayArgs in new[] { new[] { "/silent","/apioff","/pfx=a.pfx" },new[] { "/silent","/apiaddress="+ADDRESS,"/prompt" },new[] { "/check","/removedatabase" },
				new[] { "/silent","/apiaddress="+ADDRESS,"/pfx=a.pfx","/thumbprint=0123456789ABCDEF0123456789ABCDEF01234567" } })
			{
				DbSettingsException dbSettingsException=Assert.ThrowsExactly<DbSettingsException>(() => DbSettingsArgs.Parse(arrayArgs),string.Join(" ",arrayArgs));
				Assert.AreEqual(DbSettingsRunner.EXIT_BAD_ARGS,dbSettingsException.ExitCode);
			}
		}
		#endregion Switches

		#region /check
		///<summary>All that is missing at once. A computer's store is not touched: a certificate that is nowhere is missing.</summary>
		[TestMethod]
		public void Check_NamesAllThatIsMissing() {
			DbSettingsResult dbSettingsResult=DbSettingsApi.Check(Path.Combine(_folder,"none.xml"));
			Assert.AreEqual(DbSettingsRunner.EXIT_REFUSED,dbSettingsResult.ExitCode);
			StringAssert.Contains(dbSettingsResult.Message,"is missing");
			string config=TestHelpers.WriteConfig(_folder,"ComputerName","localhost","Database","opendental","User","root","Password","","SslCa",Path.Combine(_folder,"gone.pem"));
			dbSettingsResult=DbSettingsApi.Check(config);
			Assert.AreEqual(DbSettingsRunner.EXIT_REFUSED,dbSettingsResult.ExitCode);
			StringAssert.Contains(dbSettingsResult.Message,"There is no address of the OpenPMS API.");
			StringAssert.Contains(dbSettingsResult.Message,"This computer has no client certificate");
			StringAssert.Contains(dbSettingsResult.Message,"gone.pem does not exist");
			ApiConnectionConfig.SaveAddress(config,ADDRESS);
			dbSettingsResult=DbSettingsApi.Check(config);
			Assert.IsFalse(dbSettingsResult.Message.Contains("There is no address"),dbSettingsResult.Message);
			Assert.AreEqual(DbSettingsRunner.EXIT_REFUSED,dbSettingsResult.ExitCode);
		}
		#endregion /check
	}
}

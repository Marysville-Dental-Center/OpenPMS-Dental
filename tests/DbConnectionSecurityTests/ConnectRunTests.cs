// PUBLIC-INSTALL (docs/specs/public-install.md, section 3): /connect (ConnectRun): the server is asked with the folder's own files before anything is saved. The tests' own certificate store and files; no server, no
// certificate store of the computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalDbSettings;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class ConnectRunTests {
		private const string ADDRESS="pms.example.com:8443";
		private const string ADDRESS_OLD="old.example.com";
		private string _folder="";
		private string _config="";
		private string _caCopy="";
		private ClientCertificateTestStore _store=null!;
		private string _pfx="";
		private string _thumbprint="";
		private readonly List<string> _listAsked=new List<string>();
		private bool _isServerGood=true;

		[TestInitialize]
		public void SetUp() {
			_folder=TestHelpers.NewTempFolder();
			_config=Path.Combine(_folder,"FreeDentalConfig.xml");
			_caCopy=DbConnectionConfig.GetOfficeCaCopyPath(Path.Combine(_folder,"program"));
			_store=new ClientCertificateTestStore();
			_pfx=_store.WritePfx(_folder,TestKeyKind.CngRsa,out _thumbprint);
			ClientCertificateStore.ActionAfterKeysStoredForTests=x => _store.TrackKeys(x);
			ClientCertificateStore.StoreNameForTests=_store.Name;
		}

		[TestCleanup]
		public void CleanUp() {
			ClientCertificateStore.ActionAfterKeysStoredForTests=null;
			ClientCertificateStore.ActionInsteadOfUsersReadGrantForTests=null;
			ClientCertificateStore.StoreNameForTests=null;
			_store.Dispose();
			ClientCertificateTestStore.AssertCleanedUp();
			TestHelpers.DeleteFolder(_folder);
		}

		private string WriteCa(string name) {
			using TestCertificateAuthority testCertificateAuthority=TestCertificateAuthority.CreateRoot("CN="+name);
			return testCertificateAuthority.WritePem(_folder,name+".pem");
		}

		///<summary>A computer that is connected: its address, certificate and office CA.</summary>
		private byte[] WriteConnected(string pathCa) {
			Directory.CreateDirectory(Path.GetDirectoryName(_caCopy)!);
			File.Copy(pathCa,_caCopy,true);
			new DbConnectionConfig { ClientCertThumbprint="00112233445566778899AABBCCDDEEFF00112233",SslCa=_caCopy }.SaveFile(_config);
			ApiConnectionConfig.SaveAddress(_config,ADDRESS_OLD);
			return File.ReadAllBytes(_config);
		}

		private DbSettingsResult Connect(string pathCa,bool isOther=false,string? password=null) {
			DbSettingsArgs dbSettingsArgs=DbSettingsArgs.Parse(new[] { "/silent",isOther ? "/connectother" : "/connect","/apiaddress="+ADDRESS,"/ca="+pathCa,"/pfx="+_pfx,"/secretsfile=x" });
			DbSettingsRequest dbSettingsRequest=DbSettingsRunner.RequestFromArgs(dbSettingsArgs,DbSettingsSecrets.Parse("PfxPassword="+(password??_store.Password)));
			return ConnectRun.Run(dbSettingsRequest,dbSettingsArgs.IsConnectOther,_config,_caCopy,(address,x509Certificate2,x509Certificate2CollectionCa) => {
				_listAsked.Add(address+" "+x509Certificate2.Thumbprint+" "+x509Certificate2CollectionCa.Count);
				return Answer(_isServerGood);
			},(address,thumbprint,ca) => Answer(true));
		}

		private static ApiConnectionTestResult Answer(bool isGood) {
			ApiConnectionTestResult apiConnectionTestResult=new ApiConnectionTestResult { IsOk=isGood };
			apiConnectionTestResult.ListLines.Add(isGood ? "The server answers." : "The server refused.");
			return apiConnectionTestResult;
		}

		[TestMethod]
		public void ANewComputer_IsConnected() {
			DbSettingsResult dbSettingsResult=Connect(WriteCa("office"));
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			CollectionAssert.AreEqual(new[] { ADDRESS+" "+_thumbprint+" 1" },_listAsked);
			Assert.AreEqual(ADDRESS,ApiConnectionConfig.ReadAddressFromFile(_config));
			Assert.AreEqual(_thumbprint,DbConnectionConfig.ReadFile(_config).ClientCertThumbprint);
			Assert.IsTrue(File.Exists(_caCopy));
		}

		///<summary>An old folder, or the right one while the server is away: a computer that works goes on working.</summary>
		[TestMethod]
		public void AServerThatIsNotRight_LeavesAConnectedComputerAsItWas() {
			string pathCa=WriteCa("office");
			byte[] arrayBytesConfig=WriteConnected(pathCa);
			byte[] arrayBytesCa=File.ReadAllBytes(_caCopy);
			_isServerGood=false;
			DbSettingsResult dbSettingsResult=Connect(pathCa);
			Assert.AreEqual(DbSettingsRunner.EXIT_TEST_FAILED,dbSettingsResult.ExitCode);
			Assert.AreEqual("The server refused. Nothing was changed.",dbSettingsResult.Message);
			dbSettingsResult=Connect(pathCa,password:"wrong");
			Assert.AreEqual(DbSettingsRunner.EXIT_BAD_VALUE,dbSettingsResult.ExitCode);
			StringAssert.EndsWith(dbSettingsResult.Message,"Nothing was changed.");
			CollectionAssert.AreEqual(arrayBytesConfig,File.ReadAllBytes(_config));
			CollectionAssert.AreEqual(arrayBytesCa,File.ReadAllBytes(_caCopy));
			Assert.IsFalse(IsInStore(),"No certificate was imported.");
		}

		private bool IsInStore() {
			using System.Security.Cryptography.X509Certificates.X509Store x509Store=new System.Security.Cryptography.X509Certificates.X509Store(_store.Name,System.Security.Cryptography.X509Certificates.StoreLocation.CurrentUser);
			x509Store.Open(System.Security.Cryptography.X509Certificates.OpenFlags.ReadOnly);
			return x509Store.Certificates.Cast<System.Security.Cryptography.X509Certificates.X509Certificate2>().Any(x => x.Thumbprint==_thumbprint);
		}

		///<summary>A folder of another practice, whose own server answers well. Nobody is moved there by mistake.</summary>
		[TestMethod]
		public void AnotherAuthority_IsRefused_UnlessItIsMeant() {
			byte[] arrayBytesConfig=WriteConnected(WriteCa("office"));
			string pathCaOther=WriteCa("other");
			DbSettingsResult dbSettingsResult=Connect(pathCaOther);
			Assert.AreEqual(DbSettingsRunner.EXIT_OTHER_SERVER,dbSettingsResult.ExitCode);
			StringAssert.Contains(dbSettingsResult.Message,ADDRESS_OLD);
			Assert.AreEqual(0,_listAsked.Count);
			CollectionAssert.AreEqual(arrayBytesConfig,File.ReadAllBytes(_config));
			dbSettingsResult=Connect(pathCaOther,isOther:true);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.AreEqual(ADDRESS,ApiConnectionConfig.ReadAddressFromFile(_config));
		}

		///<summary>The same authority with a new certificate or a new address: the practice's own renewal.</summary>
		[TestMethod]
		public void TheSameAuthority_IsRenewed() {
			string pathCa=WriteCa("office");
			WriteConnected(pathCa);
			DbSettingsResult dbSettingsResult=Connect(pathCa);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.AreEqual(ADDRESS,ApiConnectionConfig.ReadAddressFromFile(_config));
			Assert.AreEqual(_thumbprint,DbConnectionConfig.ReadFile(_config).ClientCertThumbprint);
		}

		///<summary>The people who work at the computer could not use the certificate: an exit code of its own, also when it was in the store already. What else the tool has to say, here that it could not write its record,
		///concerns nobody but the administrator.</summary>
		[TestMethod]
		public void OnlyAKeyThatUsersCannotRead_IsNoSuccess() {
			string pathCa=WriteCa("office");
			ClientCertificateStore.ActionInsteadOfUsersReadGrantForTests=x => throw new InvalidOperationException("No right to do that.");
			DbSettingsResult dbSettingsResult=Connect(pathCa);
			Assert.AreEqual(DbSettingsRunner.EXIT_KEY_UNREADABLE,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			StringAssert.Contains(dbSettingsResult.Message,"No right to do that.");
			dbSettingsResult=Connect(pathCa);
			Assert.AreEqual(DbSettingsRunner.EXIT_KEY_UNREADABLE,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			ClientCertificateStore.ActionInsteadOfUsersReadGrantForTests=x => { };
			string pathRecord=ImportedCertificateRecord.GetPath(_caCopy);
			File.Delete(pathRecord);
			Directory.CreateDirectory(pathRecord);//no file can be written there
			dbSettingsResult=Connect(pathCa);
			Assert.AreEqual(DbSettingsRunner.EXIT_OK,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			StringAssert.Contains(dbSettingsResult.Message,"could not record which client certificate");
		}

		[TestMethod]
		public void Switches_NeedTheWholeFolder() {
			string[] arrayWhole={ "/silent","/connect","/apiaddress="+ADDRESS,"/ca=a","/pfx=b","/secretsfile=c" };
			Assert.IsTrue(DbSettingsArgs.Parse(arrayWhole).IsConnect);
			for(int i=0;i<arrayWhole.Length;i++) {
				if(i==1) {
					continue;
				}
				Assert.AreEqual(DbSettingsRunner.EXIT_BAD_ARGS,Assert.ThrowsExactly<DbSettingsException>(() => DbSettingsArgs.Parse(arrayWhole.Where((x,j) => j!=i).ToArray())).ExitCode,arrayWhole[i]);
			}
			foreach(string more in new[] { "/test","/prompt","/check","/removedatabase" }) {
				Assert.ThrowsExactly<DbSettingsException>(() => DbSettingsArgs.Parse(arrayWhole.Append(more).ToArray()),more);
			}
		}
	}
}

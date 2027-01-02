// PUBLIC-INSTALL (docs/specs/public-install.md, section 1): the setup's question before it changes a file (OpenPmsDentalDbSettings.exe /replaces=, ReplaceCheck), against a small server of its own with the test certificates. No setup
// runs here, nothing is installed and the computer's certificate store is not read. Fictional servers on the loopback.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDentalDbSettings;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class ReplaceCheckTests {
		private const string LEVEL="2026123001";
		private const string THUMBPRINT="00112233445566778899AABBCCDDEEFF00112233";
		private string _folder="";
		private static TestPki _testPki=null!;
		private StatusServer _server=null!;
		///<summary>What the server says; null: 403, it does not know the computer.</summary>
		private string? _status="{}";
		private string? _installed="0.5.3";

		///<summary>Answers every GET with the status and text given, over TLS 1.3, to whoever shows a certificate of the CA.</summary>
		private sealed class StatusServer:IDisposable {
			private readonly TcpListener _tcpListener=new TcpListener(IPAddress.Loopback,0);
			private readonly X509Certificate2 _x509Certificate2;
			private readonly X509Certificate2 _x509Certificate2Ca;
			private readonly Func<string?> _funcAnswer;
			private readonly List<string> _listRequests=new List<string>();
			public readonly string Address;

			public StatusServer(X509Certificate2 x509Certificate2,X509Certificate2 x509Certificate2Ca,Func<string?> funcAnswer) {
				_x509Certificate2=x509Certificate2;
				_x509Certificate2Ca=x509Certificate2Ca;
				_funcAnswer=funcAnswer;
				_tcpListener.Start();
				Address="127.0.0.1:"+((IPEndPoint)_tcpListener.LocalEndpoint).Port;
				System.Threading.Thread thread=new System.Threading.Thread(Listen) { IsBackground=true };
				thread.Start();
			}

			///<summary>"GET path thumbprint" of each request.</summary>
			public string[] GetRequests() {
				lock(_listRequests) {
					return _listRequests.ToArray();
				}
			}

			private void Listen() {
				while(true) {
					try {
						using TcpClient tcpClient=_tcpListener.AcceptTcpClient();
						using SslStream sslStream=new SslStream(tcpClient.GetStream(),false,(sender,x509Certificate,x509Chain,sslPolicyErrors) => x509Certificate!=null && x509Certificate.Issuer==_x509Certificate2Ca.Subject);
						sslStream.AuthenticateAsServer(_x509Certificate2,clientCertificateRequired:true,SslProtocols.Tls13,checkCertificateRevocation:false);
						StreamReader streamReader=new StreamReader(sslStream,Encoding.ASCII);
						string line=streamReader.ReadLine()??"";
						if(line=="") {
							continue;
						}
						while(!string.IsNullOrEmpty(streamReader.ReadLine())) { }
						lock(_listRequests) {
							_listRequests.Add(line.Replace(" HTTP/1.1","")+" "+((X509Certificate2)sslStream.RemoteCertificate!).Thumbprint);
						}
						string? answer=_funcAnswer();
						byte[] arrayBody=Encoding.UTF8.GetBytes(answer??"{\"code\":\"client_not_registered\"}");
						sslStream.Write(Encoding.ASCII.GetBytes("HTTP/1.1 "+(answer==null ? "403 Forbidden" : "200 OK")+"\r\nContent-Type: application/json\r\nContent-Length: "+arrayBody.Length+"\r\nConnection: close\r\n\r\n"));
						sslStream.Write(arrayBody);
						sslStream.Flush();
						sslStream.ShutdownAsync().Wait(2000);
					}
					catch(Exception ex) when(ex is IOException || ex is AuthenticationException) {
						//the client did not accept the server's certificate
					}
					catch(Exception ex) when(ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException) {
						return;//Dispose
					}
				}
			}

			public void Dispose() {
				_tcpListener.Stop();
			}
		}

		[ClassInitialize]
		public static void MakeCertificates(TestContext testContext) {
			_testPki=new TestPki();
		}

		[ClassCleanup]
		public static void DropCertificates() {
			_testPki.Dispose();
		}

		[TestInitialize]
		public void SetUp() {
			_folder=Path.Combine(Path.GetTempPath(),"opms replace check "+Guid.NewGuid().ToString("N"));//blanks, as in Program Files
			Directory.CreateDirectory(_folder);
			File.WriteAllText(Path.Combine(_folder,"ca.pem"),_testPki.Ca.ExportCertificatePem());
			File.WriteAllBytes(Path.Combine(_folder,"client.pfx"),_testPki.ClientPfx);
			File.WriteAllText(Path.Combine(_folder,"secrets.txt"),"PfxPassword="+TestPki.PfxPassword);
			_server=new StatusServer(_testPki.Server,_testPki.Ca,() => _status);
			ReplaceCheck.FuncGetInstalledForTests=x => _installed!;
			ReplaceCheck.FuncFindCertificateForTests=x => {
				Assert.AreEqual(THUMBPRINT,x);
				return X509CertificateLoader.LoadPkcs12(_testPki.ClientPfx,TestPki.PfxPassword,X509KeyStorageFlags.UserKeySet);
			};
		}

		[TestCleanup]
		public void CleanUp() {
			ReplaceCheck.FuncGetInstalledForTests=null;
			ReplaceCheck.FuncFindCertificateForTests=null;
			_server.Dispose();
			Directory.Delete(_folder,true);
		}

		private static string Status(string release="0.5.3",string level=LEVEL,string computer="",bool isFailed=false) {
			return "{\"SchemaLevel\":\""+level+"\",\"ReleaseVersion\":"+(release=="" ? "null" : "\""+release+"\"")+",\"BuildId\":\"aa\",\"UpdateComputerName\":\""+computer+"\",\"IsUpdateFailed\":"+(isFailed ? "true" : "false")
				+",\"ReleaseManifest\":\""+new string('x',200000)+"\"}";//as large as a real one: the list of the release's files
		}

		///<summary>The settings of the installed version, as it left them.</summary>
		private void WriteSettings(string thumbprint=THUMBPRINT,string address="") {
			string path=DbConnectionConfig.GetConfigPath(_folder);
			File.Delete(path);
			new DbConnectionConfig { ServerName="db.example.com",Database="opendental",User="example",ClientCertThumbprint=thumbprint,SslCa=Path.Combine(_folder,"ca.pem") }.SaveFile(path);
			if(address!="") {
				ApiConnectionConfig.SaveAddress(path,address);
			}
		}

		private DbSettingsResult Ask(params string[] arrayArgs) {
			return ReplaceCheck.Run(DbSettingsArgs.Parse(new[] { "/replaces="+_folder,"/level="+LEVEL }.Concat(arrayArgs).ToArray()),x => throw new InvalidOperationException("nobody is asked"));
		}

		private static void AssertStops(string reason,DbSettingsResult dbSettingsResult) {
			Assert.AreEqual(DbSettingsRunner.EXIT_NOT_REPLACED,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			StringAssert.StartsWith(dbSettingsResult.Message,"Nothing was changed on this computer.");
			StringAssert.Contains(dbSettingsResult.Message,reason);
			StringAssert.Contains(dbSettingsResult.Message,"Stay with version 0.5: it goes on working as before");
			Assert.IsFalse(dbSettingsResult.Message.Contains(TestPki.PfxPassword));
		}

		[TestMethod]
		public void ANewComputer_AndAVersionFrom1On_AreNotAsked() {
			_installed=null;
			Assert.AreEqual(0,Ask().ExitCode);
			foreach(string installed in new[] { "1.0","1.0.1","1.0.2","1.0.3","1.0.4","1.0.5","1.1","1.0+0123456789","2.3.4" }) {
				_installed=installed;
				Assert.AreEqual(0,Ask("/apiaddress="+_server.Address).ExitCode,installed+": a repair, and the server may be away");
			}
			Assert.AreEqual(0,_server.GetRequests().Length);
		}

		[TestMethod]
		public void AnEarlierVersion_WithThePracticesServer_GoesOn() {
			WriteSettings(address:_server.Address);
			_status=Status();
			DbSettingsResult dbSettingsResult=Ask();
			Assert.AreEqual(0,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.AreEqual("GET /api/v1/programstatus "+_testPki.Client.Thumbprint,_server.GetRequests().Single(),"one question, by the certificate alone");
			//The practice has published this release or a later one meanwhile, and its database is further on.
			_status=Status("1.0.1",level:"2027010101");
			Assert.AreEqual(0,Ask().ExitCode);
		}

		///<summary>What is typed or given on setup's command line counts, for a computer that had only a password.</summary>
		[TestMethod]
		public void AnEarlierVersion_WithoutACertificate_TakesTheFileThatIsGiven() {
			WriteSettings(thumbprint:"");
			_status=Status();
			AssertStops("This computer has no certificate yet",Ask("/apiaddress="+_server.Address));
			string[] arrayFiles={ "/apiaddress="+_server.Address,"/ca="+Path.Combine(_folder,"ca.pem"),"/pfx="+Path.Combine(_folder,"client.pfx") };
			Assert.AreEqual(0,Ask(arrayFiles.Append("/secretsfile="+Path.Combine(_folder,"secrets.txt")).ToArray()).ExitCode);
			string asked="";
			DbSettingsResult dbSettingsResult=ReplaceCheck.Run(DbSettingsArgs.Parse(new[] { "/replaces="+_folder,"/level="+LEVEL,"/prompt" }.Concat(arrayFiles).ToArray()),x => {
				asked=x;
				return TestPki.PfxPassword;
			});
			Assert.AreEqual(0,dbSettingsResult.ExitCode,dbSettingsResult.Message);
			Assert.AreEqual("client.pfx",asked);
			AssertStops("password",Ask(arrayFiles));
			//A file without a client certificate is refused, and it is said why.
			File.WriteAllBytes(Path.Combine(_folder,"ca.pfx"),_testPki.Ca.Export(X509ContentType.Pfx,TestPki.PfxPassword));
			AssertStops("holds no client certificate",Ask("/apiaddress="+_server.Address,"/ca="+Path.Combine(_folder,"ca.pem"),"/pfx="+Path.Combine(_folder,"ca.pfx"),"/secretsfile="+Path.Combine(_folder,"secrets.txt")));
		}

		[TestMethod]
		public void AnEarlierVersion_WithoutAServer_Stops() {
			WriteSettings();
			AssertStops("No server is named",Ask());
			AssertStops("Open PMS 0.5.3 is installed here",Ask());
			_installed="";
			AssertStops("Open PMS of an unknown version is installed here",Ask());
			_installed="0.5.3";
			string address=_server.Address;
			_server.Dispose();
			AssertStops(address,Ask("/apiaddress="+address));
			File.Delete(DbConnectionConfig.GetConfigPath(_folder));
			AssertStops("No server is named",Ask());
		}

		[TestMethod]
		public void AServerThatDoesNotServeThisPractice_Stops() {
			WriteSettings(address:_server.Address);
			_status=null;
			AssertStops("does not know this computer",Ask());
			_status=Status(level:"2026121651");
			AssertStops("has not brought the practice's database to this version yet",Ask());
			_status=Status("");
			AssertStops("does not have the database that this computer works with",Ask());
			_status=Status("0.5.2");
			AssertStops("does not have the database that this computer works with",Ask());
			_status=Status(computer:"SERVER-1");
			AssertStops("is running, or was broken off",Ask());
			_status=Status(isFailed:true);
			AssertStops("is running, or was broken off",Ask());
			foreach(string status in new[] { "{\"Hello\":1}","<html>","[]","" }) {
				_status=status;
				AssertStops("is not an OpenPMS API server for this version",Ask());
			}
		}

		[TestMethod]
		public void AServerOfAnotherAuthority_Stops_AndLearnsNothing() {
			using StatusServer statusServer=new StatusServer(_testPki.ServerOtherCa,_testPki.Ca,() => Status());
			WriteSettings(address:statusServer.Address);
			AssertStops("is not issued by the office CA",Ask());
			Assert.AreEqual(0,statusServer.GetRequests().Length);
		}

		///<summary>The installed version is read from the program in the folder.</summary>
		[TestMethod]
		public void TheProgramsOwnVersionCounts() {
			ReplaceCheck.FuncGetInstalledForTests=null;
			Assert.AreEqual("No version is installed in this folder.",Ask().Message);
			File.Copy(typeof(ReplaceCheck).Assembly.Location,Path.Combine(_folder,"OpenPmsDental.exe"));//this release: every program of it says the same version
			StringAssert.Contains(Ask().Message,"works through the OpenPMS API too");
			Assert.AreEqual(new Version(0,5,3),ReplaceCheck.ParseRelease("0.5.3+abc"));
			Assert.IsNull(ReplaceCheck.ParseRelease("x")??ReplaceCheck.ParseRelease(null)??ReplaceCheck.ParseRelease("7"));
		}

		[TestMethod]
		public void Switches_GoTogether_AndChangeNothing() {
			foreach(string[] arrayArgs in new[] { new[] { "/replaces=x" },new[] { "/level="+LEVEL },new[] { "/replaces=x","/level=1" },new[] { "/replaces=x","/level="+LEVEL,"/silent" },
				new[] { "/replaces=x","/level="+LEVEL,"/removedatabase" },new[] { "/replaces=x","/level="+LEVEL,"/server=db" } })
			{
				Assert.AreEqual(DbSettingsRunner.EXIT_BAD_ARGS,Assert.ThrowsExactly<DbSettingsException>(() => DbSettingsArgs.Parse(arrayArgs)).ExitCode,string.Join(" ",arrayArgs));
			}
			WriteSettings(address:_server.Address);
			_status=Status();
			byte[] arrayBytes=File.ReadAllBytes(DbConnectionConfig.GetConfigPath(_folder));
			string[] arrayFiles=Directory.GetFiles(_folder);
			Ask();
			CollectionAssert.AreEqual(arrayBytes,File.ReadAllBytes(DbConnectionConfig.GetConfigPath(_folder)));
			CollectionAssert.AreEqual(arrayFiles,Directory.GetFiles(_folder));
		}
	}
}

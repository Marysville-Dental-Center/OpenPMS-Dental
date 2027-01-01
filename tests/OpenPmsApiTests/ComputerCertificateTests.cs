// The client certificate and the office CA of a computer whose program starts without a database (StartWithoutDatabase): nothing but its settings file names them, and the connection to the OpenPMS API
// reads them there (ApiHttp.ReadCertificateSettings). The other tests hand the program a transport of their own, so this is the one place that goes the way of a practice's computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ComputerCertificateTests {
		///<summary>No certificate has it.</summary>
		private const string THUMBPRINT="00112233445566778899AABBCCDDEEFF00112233";
		private string _folder="";
		private string _pathOfProgram="";
		private byte[]? _arrayBytesBefore;
		private string _thumbprintBefore="";
		private string _officeCaPathBefore="";

		[TestInitialize]
		public void SetUp() {
			_folder=Path.Combine(Path.GetTempPath(),"opms-computer-certificate-"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
			_pathOfProgram=DbConnectionConfig.GetConfigPath(System.Windows.Forms.Application.StartupPath);
			_arrayBytesBefore=File.Exists(_pathOfProgram) ? File.ReadAllBytes(_pathOfProgram) : null;
			_thumbprintBefore=DataConnection.ClientCertificateThumbprint;
			_officeCaPathBefore=DataConnection.OfficeCaPath;
			DataConnection.ClientCertificateThumbprint="";//as in a program that has never connected to a database
			DataConnection.OfficeCaPath="";
		}

		[TestCleanup]
		public void CleanUp() {
			DataConnection.ClientCertificateThumbprint=_thumbprintBefore;
			DataConnection.OfficeCaPath=_officeCaPathBefore;
			if(_arrayBytesBefore==null) {
				File.Delete(_pathOfProgram);
			}
			else {
				File.WriteAllBytes(_pathOfProgram,_arrayBytesBefore);
			}
			Directory.Delete(_folder,recursive:true);
		}

		///<summary>The settings as the connection settings tool leaves them: the certificates, and no database.</summary>
		private static void WriteSettings(string path,string thumbprint,string officeCaPath) {
			DbConnectionConfig dbConnectionConfig=new DbConnectionConfig { ClientCertThumbprint=thumbprint,SslCa=officeCaPath };
			File.Delete(path);
			dbConnectionConfig.SaveFile(path);
		}

		private string MakeOfficeCa() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			CertificateRequest certificateRequest=new CertificateRequest("CN=Test office CA",ecdsa,HashAlgorithmName.SHA256);
			certificateRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true,false,0,true));
			using X509Certificate2 x509Certificate2=certificateRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddDays(1));
			string path=Path.Combine(_folder,"office-ca.pem");
			File.WriteAllText(path,x509Certificate2.ExportCertificatePem());
			return path;
		}

		///<summary>The settings name a certificate that is nowhere: the message names it.</summary>
		[TestMethod]
		public void Start_WithoutDatabase_TakesTheCertificateOfTheSettingsFile() {
			WriteSettings(_pathOfProgram,THUMBPRINT,MakeOfficeCa());
			ApiAddress apiAddress=ApiAddress.TryParse("localhost:1",out _)!;
			ApiConfigurationException apiConfigurationException=Assert.ThrowsExactly<ApiConfigurationException>(() => ApiHttp.CreateTransportForThisComputer(apiAddress,TimeProvider.System));
			StringAssert.Contains(apiConfigurationException.Message,THUMBPRINT,"the certificate that the settings name is the one looked for");
		}

		[TestMethod]
		public void ReadCertificateSettings_TakesBothOfTheFile_OrOfTheConnection() {
			string path=Path.Combine(_folder,ProgramNames.ConfigFileName);
			WriteSettings(path,THUMBPRINT,@"C:\office-ca.pem");
			ApiHttp.ReadCertificateSettings(path,"","",out string thumbprint,out string officeCaPath);
			Assert.AreEqual(THUMBPRINT,thumbprint);
			Assert.AreEqual(@"C:\office-ca.pem",officeCaPath);
			ApiHttp.ReadCertificateSettings(path,"AA","",out thumbprint,out officeCaPath);
			Assert.AreEqual("AA",thumbprint);
			Assert.AreEqual("",officeCaPath,"a connection's own two belong together");
		}

		[TestMethod]
		public void ReadCertificateSettings_WithoutFileOrWithOneThatCannotBeRead() {
			string path=Path.Combine(_folder,ProgramNames.ConfigFileName);
			ApiHttp.ReadCertificateSettings(path,"","",out string thumbprint,out string officeCaPath);
			Assert.AreEqual("",thumbprint+officeCaPath);
			File.WriteAllText(path,"<ConnectionSettings>");
			ApiConfigurationException apiConfigurationException=Assert.ThrowsExactly<ApiConfigurationException>(() => ApiHttp.ReadCertificateSettings(path,"","",out _,out _));
			StringAssert.Contains(apiConfigurationException.Message,ProgramNames.ConfigFileName);
		}
	}
}

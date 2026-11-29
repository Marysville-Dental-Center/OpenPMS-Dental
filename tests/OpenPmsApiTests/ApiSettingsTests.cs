// API-0: the address rules, the OpenPmsApi element of FreeDentalConfig.xml, the generated file's pin, routing (no area), saving the address
// through the connection settings tool, and the operation table (docs/specs/openpms-api-mode.md, sections 3.1, 3.2, 3.4 and 3.11).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiSettingsTests {
		[TestMethod]
		public void Address_Rules() {
			foreach(string good in new[] { "pms.example.com","PMS.Example.com:8443","127.0.0.1:9443","api-1.example.com","localhost" }) {
				Assert.AreEqual("",ApiConnectionConfig.GetAddressProblem(good,out _,out _),good);
			}
			foreach(string bad in new[] { "","https://pms.example.com","pms.example.com/api","pms.example.com:0","pms.example.com:65536","pms.example.com:",
				"pms.example.com:80a","-pms.example.com","pms-.example.com","pms..example.com","pms example.com","user@pms.example.com","[::1]:443",
				"pms.exämple.com",new string('a',64)+".example.com",string.Join(".",Enumerable.Repeat("abcdefghi",30)) })
			{
				Assert.AreNotEqual("",ApiConnectionConfig.GetAddressProblem(bad,out _,out _),bad);
			}
			Assert.AreEqual("pms.example.com",ApiConnectionConfig.Normalize(" PMS.example.com:443 "));
			Assert.AreEqual("pms.example.com:8443",ApiConnectionConfig.Normalize("pms.example.com:8443"));
			ApiAddress apiAddress=ApiAddress.Parse("pms.example.com:8443");
			Assert.AreEqual("https://pms.example.com:8443/api/v1/",apiAddress.BaseUri.ToString());
			Assert.IsTrue(apiAddress.IsOwnUri(new Uri("https://pms.example.com:8443/api/v1/health")));
			Assert.IsFalse(apiAddress.IsOwnUri(new Uri("https://other.example.com:8443/api/v1/health")),"Another host.");
			Assert.IsFalse(apiAddress.IsOwnUri(new Uri("http://pms.example.com:8443/api/v1/health")),"Not HTTPS.");
			Assert.IsFalse(apiAddress.IsOwnUri(new Uri("https://pms.example.com:9443/api/v1/health")),"Another port.");
			Assert.IsFalse(apiAddress.IsOwnUri(new Uri("https://pms.example.com:8443/other")),"Outside the base path.");
		}

		[TestMethod]
		public void ConfigElement_IsReadAndWritten_KeepingTheRestOfTheFile() {
			string folder=Path.Combine(Path.GetTempPath(),"OpenPmsApiTests_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			try {
				string path=Path.Combine(folder,"FreeDentalConfig.xml");
				Assert.AreEqual("",ApiConnectionConfig.ReadAddressFromFile(path),"No file: off.");
				File.WriteAllText(path,"<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<ConnectionSettings>\r\n  <DatabaseConnection>\r\n    <ComputerName>db.example.com"
					+"</ComputerName>\r\n    <Database>opendental</Database>\r\n    <User>opms</User>\r\n    <ClientCertThumbprint>0123456789ABCDEF0123456789ABCDEF01234567"
					+"</ClientCertThumbprint>\r\n  </DatabaseConnection>\r\n  <DatabaseType>MySql</DatabaseType>\r\n</ConnectionSettings>\r\n");
				Assert.AreEqual("",ApiConnectionConfig.ReadAddressFromFile(path),"No element: off.");
				ApiConnectionConfig.SaveAddress(path,"PMS.example.com:8443");
				Assert.AreEqual("pms.example.com:8443",ApiConnectionConfig.ReadAddressFromFile(path));
				DbConnectionConfig? dbConnectionConfig=DbConnectionConfig.ReadFile(path);
				Assert.IsNotNull(dbConnectionConfig);
				Assert.AreEqual("db.example.com",dbConnectionConfig!.ServerName,"The database connection is kept.");
				Assert.AreEqual("0123456789ABCDEF0123456789ABCDEF01234567",dbConnectionConfig.ClientCertThumbprint);
				StringAssert.Contains(File.ReadAllText(path),"<DatabaseType>MySql</DatabaseType>");
				ApiConnectionConfig.SaveAddress(path,"pms.example.com");
				Assert.AreEqual("pms.example.com",ApiConnectionConfig.ReadAddressFromFile(path));
				Assert.AreEqual(1,CountOccurrences(File.ReadAllText(path),"<OpenPmsApi>"),"One element.");
				ApiConnectionConfig.SaveAddress(path,"");
				Assert.AreEqual("",ApiConnectionConfig.ReadAddressFromFile(path));
				Assert.IsFalse(File.ReadAllText(path).Contains("OpenPmsApi"),"An empty address removes the element.");
				Assert.ThrowsExactly<ArgumentException>(() => ApiConnectionConfig.SaveAddress(path,"https://pms.example.com"));
				//The file is read without DTDs.
				File.WriteAllText(path,"<?xml version=\"1.0\"?><!DOCTYPE x [<!ENTITY e \"pms.example.com\">]><ConnectionSettings><OpenPmsApi><Address>&e;</Address>"
					+"</OpenPmsApi></ConnectionSettings>");
				Assert.ThrowsExactly<XmlException>(() => ApiConnectionConfig.ReadAddressFromFile(path));
			}
			finally {
				Directory.Delete(folder,true);
			}
		}

		private static int CountOccurrences(string text,string part) {
			int count=0;
			for(int i=text.IndexOf(part,StringComparison.Ordinal);i>=0;i=text.IndexOf(part,i+1,StringComparison.Ordinal)) {
				count++;
			}
			return count;
		}

		[TestMethod]
		public void Routing_NoAreaInThisBuild_IsRoutedFalse() {
			Assert.AreEqual(0,Enum.GetValues(typeof(ApiArea)).Length,"API-0 has no area.");
			Assert.AreEqual(0,ApiRouting.AreasInThisBuild.Count);
			Assert.IsFalse(ApiRouting.IsRouted((ApiArea)0));
			Assert.IsFalse(ApiRouting.IsRouted((ApiArea)1));
			Assert.AreEqual(0,ApiRouting.GetAreasServed(FakeApiServer.MakeCapabilities()).Count);
			Assert.IsTrue(ApiRouting.IsApiVersionSupported("1.0"));
			Assert.IsTrue(ApiRouting.IsApiVersionSupported("1.3"));
			Assert.IsFalse(ApiRouting.IsApiVersionSupported("2.0"));
			Assert.IsFalse(ApiRouting.IsApiVersionSupported(""));
		}

		///<summary>The repository's root, found from the test's folder (the folder that holds tools/api-client).</summary>
		private static string FindRoot() {
			for(DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);directoryInfo!=null;directoryInfo=directoryInfo.Parent) {
				if(Directory.Exists(Path.Combine(directoryInfo.FullName,"tools","api-client"))) {
					return directoryInfo.FullName;
				}
			}
			throw new AssertInconclusiveException("The repository's tools/api-client folder is not above the test's folder.");
		}

		[TestMethod]
		public void GeneratedFile_MatchesThePinAndTheOperationList() {
			string root=FindRoot();
			Dictionary<string,string> dictPin=File.ReadAllLines(Path.Combine(root,"tools","api-client","spec-pin.txt"))
				.Where(x => x.Trim()!="" && !x.TrimStart().StartsWith("#",StringComparison.Ordinal))
				.ToDictionary(x => x.Substring(0,x.IndexOf('=')).Trim(),x => x.Substring(x.IndexOf('=')+1).Trim());
			Assert.AreEqual(dictPin["commit"],ApiSpecPin.Commit);
			Assert.AreEqual(dictPin["version"],ApiSpecPin.Version);
			Assert.AreEqual(dictPin["bundle-sha256"],ApiSpecPin.BundleSha256);
			List<string> listOperations=File.ReadAllLines(Path.Combine(root,"tools","api-client","operations.txt"))
				.Select(x => x.Split('#')[0].Trim()).Where(x => x!="").ToList();
			CollectionAssert.AreEqual(listOperations,ApiOperations.All.Select(x => x.OperationId).ToList());
			string textGenerated=File.ReadAllText(Path.Combine(root,"OpenPmsDentalBusiness","Api","Generated","ApiModels.g.cs"));
			StringAssert.Contains(textGenerated,"commit "+dictPin["commit"]);
			StringAssert.Contains(textGenerated,"GPL-3.0-only");
		}

		[TestMethod]
		public void OperationTable_AsTheSpecificationSays() {
			Assert.IsFalse(ApiOperations.GetHealth.NeedsToken,"getHealth needs only the client certificate.");
			Assert.IsFalse(ApiOperations.CreateAuthSession.NeedsToken);
			Assert.IsFalse(ApiOperations.RefreshAuthSession.NeedsToken);
			Assert.IsTrue(ApiOperations.GetCapabilities.NeedsToken);
			Assert.IsTrue(ApiOperations.SignOutAuthSession.NeedsToken);
			Assert.IsTrue(ApiOperations.CreateAuthSession.TakesIdempotencyKey);
			Assert.IsFalse(ApiOperations.RevokeAuthSession.RequiresIfMatch,"revokeAuthSession is x-no-if-match.");
			Assert.AreEqual("auth/sessions/12",ApiOperations.RevokeAuthSession.GetRelativePath(new Dictionary<string,long> { { "SessionNum",12 } }));
			Assert.ThrowsExactly<ArgumentException>(() => ApiOperations.RevokeAuthSession.GetRelativePath());
			Assert.ThrowsExactly<ArgumentException>(() => ApiOperations.GetHealth.GetRelativePath(new Dictionary<string,long> { { "SessionNum",12 } }));
			Assert.IsTrue(typeof(CreateAuthSessionRequest).GetProperties().All(x => x.Name.IndexOf("Password",StringComparison.OrdinalIgnoreCase)<0),
				"The session request has no field for a password.");
		}

		[TestMethod]
		public void ETags_AreBounded_AndCleared() {
			ApiETags apiETags=new ApiETags();
			for(int i=0;i<ApiETags.MaxCount+5;i++) {
				apiETags.Remember("/test/items/"+i,"\"v1\"");
			}
			Assert.AreEqual(ApiETags.MaxCount,apiETags.Count);
			Assert.AreEqual("",apiETags.Get("/test/items/0"),"The oldest is forgotten first.");
			Assert.AreEqual("\"v1\"",apiETags.Get("/test/items/"+(ApiETags.MaxCount+4)));
			apiETags.Remember("/test/items/5","\"v2\"");
			apiETags.Forget("/test/items/5");
			Assert.AreEqual("",apiETags.Get("/test/items/5"));
			apiETags.Clear();
			Assert.AreEqual(0,apiETags.Count);
		}

		[TestMethod]
		public void AddressSaver_RunsTheToolAsAdministrator_AndSaysWhatHappened() {
			string folder=Path.Combine(Path.GetTempPath(),"OpenPmsApiTests_saver");
			ProcessStartInfo? processStartInfoSeen=null;
			string message=ApiAddressSaver.Save("PMS.example.com:8443",folder,processStartInfo => { processStartInfoSeen=processStartInfo; return 0; },out bool isSaved);
			Assert.IsTrue(isSaved);
			StringAssert.Contains(message,"pms.example.com:8443");
			Assert.IsNotNull(processStartInfoSeen);
			Assert.AreEqual(Path.Combine(folder,"OpenPmsDentalDbSettings.exe"),processStartInfoSeen!.FileName,"By its full path in the program folder.");
			Assert.AreEqual("runas",processStartInfoSeen.Verb);
			Assert.IsTrue(processStartInfoSeen.UseShellExecute);
			Assert.AreEqual("/silent /apiaddress=pms.example.com:8443",processStartInfoSeen.Arguments);
			Assert.IsFalse(processStartInfoSeen.Arguments.Contains("/log"),"Never /log: the elevated tool would append to a path a user chose.");
			Assert.AreEqual("/silent /apioff",ApiAddressSaver.GetArguments(""));
			string messageCancelled=ApiAddressSaver.Save("pms.example.com",folder,processStartInfo => throw new Win32Exception(ApiAddressSaver.ErrorCancelled),
				out bool isSavedCancelled);
			Assert.IsFalse(isSavedCancelled);
			StringAssert.Contains(messageCancelled,"cancelled");
			ApiAddressSaver.Save("pms.example.com",folder,processStartInfo => 3,out bool isSavedFailed);
			Assert.IsFalse(isSavedFailed);
			string messageBad=ApiAddressSaver.Save("https://pms.example.com",folder,processStartInfo => throw new AssertFailedException("not started"),out _);
			StringAssert.Contains(messageBad,"no https://");
		}

		[TestMethod]
		public void ForbiddenMessage_ByCodeAndPermission() {
			ApiOperation apiOperation=new ApiOperation("x","GET","/x","1.0",true,false,false,"SecurityAdmin,Setup",null,typeof(TestItem));
			//CRM-1 (crm.md 11.6, review finding 10): the permissions by their display names, as people read them.
			Assert.AreEqual("Not authorized for "+ApiTransportTestAccess.GetPermissionNames("SecurityAdmin,Setup")+".",
				ApiTransportTestAccess.GetForbiddenMessage(apiOperation,"not_granted","Not permitted."));
			Assert.IsFalse(ApiTransportTestAccess.GetPermissionNames("SecurityAdmin,Setup").Contains("SecurityAdmin"),"Not the enum name.");
			ApiOperation apiOperationNone=new ApiOperation("x","GET","/x","1.0",true,false,false,"",null,typeof(TestItem));
			Assert.AreEqual("Not permitted.",ApiTransportTestAccess.GetForbiddenMessage(apiOperationNone,"not_granted","Not permitted."));
			StringAssert.Contains(ApiTransportTestAccess.GetForbiddenMessage(apiOperation,"client_not_trusted_for_users",""),"SHA-256");
		}
	}

	///<summary>The transport's internal message rules, through reflection (OpenPmsDentalBusiness gives this assembly no internals).</summary>
	internal static class ApiTransportTestAccess {
		public static string GetForbiddenMessage(ApiOperation apiOperation,string code,string title) {
			System.Reflection.MethodInfo methodInfo=typeof(ApiTransport).GetMethod("GetForbiddenMessage",System.Reflection.BindingFlags.Static
				|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)!;
			return (string)methodInfo.Invoke(null,new object[] { apiOperation,code,title })!;
		}

		///<summary>CRM-1: an x-permission list by the permissions' display names.</summary>
		public static string GetPermissionNames(string permission) {
			System.Reflection.MethodInfo methodInfo=typeof(ApiTransport).GetMethod("GetPermissionNames",System.Reflection.BindingFlags.Static
				|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)!;
			return (string)methodInfo.Invoke(null,new object[] { permission })!;
		}
	}
}

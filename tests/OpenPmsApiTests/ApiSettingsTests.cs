// API-0: the address rules, the OpenPmsApi element of FreeDentalConfig.xml, the generated file's pin, routing (no area) and the operation table
// (docs/specs/openpms-api-mode.md, sections 3.1, 3.2, 3.4 and 3.11); API-0b (section 3.9): Help > About's summary and the fingerprint.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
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
		public void Routing_TheAreasOfThisBuild_RoutedWithoutASwitch_NotServedByTheFake() {
			//MAINT-API-1: the first area; OS-EMAIL: e-mail and the chart's communication opt-outs; SP-RECALL: recalls; SP-STMT: the statements area and
			//Merge Patients.
			ApiArea[] arrayAreas=new[] { ApiArea.Maintenance,ApiArea.Email,ApiArea.CommOptOut,ApiArea.Recalls,ApiArea.Statements,ApiArea.PatientMerge };
			//CLAIMS-MOVE: the claims area is an area of the enum but not of AreasInThisBuild: the one area with a setting (Legacy Open Dental claims,
			//owner, 2026-12-16), decided by ApiClaims.IsClaimsAreaServed.
			//API-ROWS, MA-ROUTE-3: the setup lists, procedures, patients, appointments and insurance setup are known to the routing, and switched off in the tests, which begin with the areas as they were before version 1.0.
			CollectionAssert.AreEqual(arrayAreas.Append(ApiArea.Claims).Append(ApiArea.SetupLists).Append(ApiArea.Procedures)
				.Append(ApiArea.Patients)
				.Append(ApiArea.Appointments).Append(ApiArea.InsuranceSetup).Append(ApiArea.TreatmentPlans).Append(ApiArea.Clinical)
				.Append(ApiArea.TasksCommlog).Append(ApiArea.Images).Append(ApiArea.TimeClock).Append(ApiArea.Supplies).Append(ApiArea.Accounting).Append(ApiArea.Preferences).Append(ApiArea.Ledger)
				.Append(ApiArea.Security).Append(ApiArea.ReferenceData).Append(ApiArea.Reports).ToArray(),Enum.GetValues(typeof(ApiArea)));
			CollectionAssert.AreEqual(arrayAreas,ApiRouting.AreasInThisBuild.ToList());
			//MAINT-API-2 (owner, 2026-12-05): routed with its release, no switch; a test process has no API address, so maintenance is unavailable,
			//never direct.
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NO_ADDRESS,
				Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Maintenance)).Code);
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
			StringAssert.Contains(textGenerated,"AGPL-3.0-or-later");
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

		///<summary>API-0b: Help > About's OpenPMS API box: nothing without a session's capabilities; with them, the implementation and version, the
		///specification's version, the practice time zone and the areas (none in this build), the server's texts bounded and without control
		///characters.</summary>
		[TestMethod]
		public void AboutSummary_NothingWithoutASession_ElseTheServersDetailsCleaned() {
			Assert.AreEqual(0,ApiAboutSummary.GetLines(null).Count);
			Assert.AreEqual(0,ApiAboutSummary.GetLinesForThisSession().Count,"No session is open in a test process: About shows nothing.");
			Assert.IsNull(ApiConnection.GetCapabilities());
			SystemCapabilities systemCapabilities=new SystemCapabilities { Implementation="Example\u0007 API",Version="1.0.0-draft",ApiVersion="1.0",
				TimeZone="America/Los_Angeles\r\nX" };
			List<string> listLines=ApiAboutSummary.GetLines(systemCapabilities);
			CollectionAssert.AreEqual(new[] { "Server: Example API 1.0.0-draft","Specification version: 1.0","Practice time zone: America/Los_AngelesX",
				"Areas of this version that use the API: none served." },listLines);
			systemCapabilities.Implementation=new string('x',500);
			Assert.AreEqual("Server: ".Length+100+" 1.0.0-draft".Length,ApiAboutSummary.GetLines(systemCapabilities)[0].Length,"Bounded.");
		}

		///<summary>API-0b: the fingerprint as the connection settings tool shows it (ApiTls), and no certificate without a thumbprint.</summary>
		[TestMethod]
		public void Fingerprint_Sha256InGroupsOfEight_AndTheReasonWithoutOne() {
			Assert.AreEqual("01234567 89abcdef 01",ApiTls.GroupHex("0123456789abcdef01"));
			string sha256=ApiTls.GetSha256(ApiTestKit.Pki.Client);
			Assert.AreEqual(64,sha256.Length);
			Assert.AreEqual(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(ApiTestKit.Pki.Client.RawData)).ToLowerInvariant(),sha256);
			Assert.AreEqual("",ApiTls.GetSha256("",out string problem));
			StringAssert.Contains(problem,"ClientCertThumbprint");
			ApiConfigurationException apiConfigurationException=Assert.ThrowsExactly<ApiConfigurationException>(() => ApiClientCertificate.FindInLocalMachine(""));
			StringAssert.Contains(apiConfigurationException.Message,"connection settings tool");
			Assert.ThrowsExactly<ApiConfigurationException>(() => ApiServerCertificateValidator.LoadOfficeCa(""));
			Assert.ThrowsExactly<ApiConfigurationException>(() => ApiServerCertificateValidator.LoadOfficeCa(Path.Combine(Path.GetTempPath(),"no-such-ca-"+Guid.NewGuid().ToString("N")+".pem")));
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

		private static string GetForbidden(ApiOperation apiOperation,string code,string members,string detail="") {
			byte[] arrayAnswer=System.Text.Encoding.UTF8.GetBytes("{\"code\":\""+code+"\""+members+"}");
			(System.Collections.Generic.List<string> listPermissions,bool isDateLimit)=ApiTransportTestAccess.GetPermissionsRefused(arrayAnswer);
			return ApiTransportTestAccess.GetForbiddenMessage(apiOperation,code,"Not permitted",detail,listPermissions,isDateLimit || code=="date_limit");
		}

		///<summary>The refusal names the permissions itself, any one of which would have been enough: those are shown, not the operation's. The member is untrusted: what isn't the exact name of a
		///permission is left out, only the first few are looked at, and with none that is known the message is as without it.</summary>
		[TestMethod]
		public void ForbiddenMessage_NamesThePermissionsOfTheRefusal() {
			ApiOperation apiOperation=new ApiOperation("x","POST","/x","1.0",true,true,false,"AdjustmentCreate,PaymentCreate",null,typeof(TestItem));
			ApiOperation apiOperationNone=new ApiOperation("x","POST","/x","1.0",true,true,false,"",null,typeof(TestItem));
			string named(string permission) => "Not authorized for "+ApiTransportTestAccess.GetPermissionNames(permission)+".";
			Assert.AreEqual(named("DepositSlips"),GetForbidden(apiOperation,"not_granted",",\"Permissions\":[\"DepositSlips\"]"));
			Assert.AreEqual(named("ImageCreate,ImageEdit"),GetForbidden(apiOperationNone,"not_granted",",\"Permissions\":[\"ImageCreate\",\"ImageEdit\",\"ImageCreate\"]"));
			Assert.AreEqual(named("ImageEdit"),GetForbidden(apiOperation,"not_granted",
				",\"Permissions\":[\"NewerThanThisBuild\",\"<b>ImageEdit</b>\",\"imageedit\",\"44\",\"None\",\"ImageCreate,Setup\",44,null,\"ImageEdit\"]"),"Only exact names.");
			string named20=string.Join(",",System.Linq.Enumerable.Repeat("\"Unknown\"",20));
			foreach(string members in new[] { "",",\"Permissions\":[]",",\"Permissions\":null",",\"Permissions\":\"DepositSlips\"",",\"Permissions\":[\"NewerThanThisBuild\"]",",\"Permissions\":["+named20+",\"DepositSlips\"]" }) {
				Assert.AreEqual(named("AdjustmentCreate,PaymentCreate"),GetForbidden(apiOperation,"not_granted",members),members);
				Assert.AreEqual("Not permitted.\r\nWhy.",GetForbidden(apiOperationNone,"not_granted",members,"Why."),members);
			}
			Assert.AreEqual(0,ApiTransportTestAccess.GetPermissionsRefused(System.Text.Encoding.UTF8.GetBytes("<html>")).listPermissions.Count,"No problem details.");
		}

		///<summary>A permission limited by date, by the code or by the member. A code that says more than "not granted" keeps the title before the permission, unless the title has its internal name. Where
		///the refusal names none, no permission would have been enough: the operation's is not named, because it would be the wrong advice.</summary>
		[TestMethod]
		public void ForbiddenMessage_ByTheMember_WhateverTheCode() {
			ApiOperation apiOperation=new ApiOperation("x","POST","/x","1.0",true,true,false,"PaymentCreate",null,typeof(TestItem));
			string edit="Not authorized for "+ApiTransportTestAccess.GetPermissionNames("PaymentEdit")+".";
			const string PERMISSIONS=",\"Permissions\":[\"PaymentEdit\"]";
			Assert.AreEqual(edit+" Date limitation.",GetForbidden(apiOperation,"date_limit",PERMISSIONS+",\"DateLimit\":\"2026-12-01\"","PaymentEdit reaches back to 2026-12-01."));
			Assert.AreEqual(edit+" Date limitation.",GetForbidden(apiOperation,"not_granted",PERMISSIONS+",\"DateLimit\":\"2026-12-01\""));
			foreach(string dateLimit in new[] { "null","true","\"soon\"","20261201" }) {
				Assert.AreEqual(edit,GetForbidden(apiOperation,"not_granted",PERMISSIONS+",\"DateLimit\":"+dateLimit),dateLimit);
			}
			foreach(string code in new[] { "fee_not_granted","permission_denied","destination_change_needs_permission","a_code_of_later" }) {
				Assert.AreEqual("Not permitted.\r\n"+edit,GetForbidden(apiOperation,code,PERMISSIONS,"Why."),code);
			}
			Assert.AreEqual(edit,ApiTransportTestAccess.GetForbiddenMessage(apiOperation,"permission_denied","This needs PaymentEdit","",new System.Collections.Generic.List<string> { "PaymentEdit" }),"Not the internal name.");
			foreach(string code in new[] { "clinic_restricted","not_yours","patient_scope","date_limit","fee_not_granted" }) {
				Assert.AreEqual("Not permitted.\r\nWhy.",GetForbidden(apiOperation,code,"","Why."),code);
				Assert.AreEqual("Not permitted",GetForbidden(apiOperation,code,""),code);
			}
			StringAssert.Contains(GetForbidden(apiOperation,"client_not_trusted_for_users",PERMISSIONS),"SHA-256");
			Assert.AreEqual("This user has no password yet and cannot log on with a badge. Ask your security admin for a password.",GetForbidden(apiOperation,"badge_needs_password","","Why."),"As the log-on window.");
			StringAssert.StartsWith(OpenPmsDentalBusiness.UserLogOn.GetTextBadgeNeedsWindowsAccount(),"A badge works only for a user who is linked to a Windows account");
		}
	}

	///<summary>The transport's internal message rules, through reflection (OpenPmsDentalBusiness gives this assembly no internals).</summary>
	internal static class ApiTransportTestAccess {
		public static string GetForbiddenMessage(ApiOperation apiOperation,string code,string title,string detail="",System.Collections.Generic.List<string>? listPermissions=null,
			bool isDateLimit=false)
		{
			System.Reflection.MethodInfo methodInfo=typeof(ApiTransport).GetMethod("GetForbiddenMessage",System.Reflection.BindingFlags.Static
				|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)!;
			return (string)methodInfo.Invoke(null,new object?[] { apiOperation,code,title,detail,listPermissions,isDateLimit })!;
		}

		public static (System.Collections.Generic.List<string> listPermissions,bool isDateLimit) GetPermissionsRefused(byte[] arrayAnswer) {
			System.Reflection.MethodInfo methodInfo=typeof(ApiTransport).GetMethod("GetPermissionsRefused",System.Reflection.BindingFlags.Static
				|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)!;
			return ((System.Collections.Generic.List<string>,bool))methodInfo.Invoke(null,new object[] { arrayAnswer })!;
		}

		///<summary>CRM-1: an x-permission list by the permissions' display names.</summary>
		public static string GetPermissionNames(string permission) {
			System.Reflection.MethodInfo methodInfo=typeof(ApiTransport).GetMethod("GetPermissionNames",System.Reflection.BindingFlags.Static
				|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)!;
			return (string)methodInfo.Invoke(null,new object[] { permission })!;
		}
	}
}

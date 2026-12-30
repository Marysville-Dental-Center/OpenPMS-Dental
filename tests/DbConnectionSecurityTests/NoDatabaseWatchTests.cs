// The watch over what the program still asks the database in a test (tools/NoDatabaseWatch/README.md): who asked, by the stack, and whether an area that is off explains it. The last test uses the local
// test server, a scratch database test_dbsec_*.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Threading;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using NoDatabaseWatch;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace DbConnectionSecurityTests {
	[TestClass]
	[DoNotParallelize]//the switches are the process's
	public class NoDatabaseWatchTests {
		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
		}

		private static MethodBase Method(Type type,string name) {
			return type.GetMethods(BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).First(x => x.Name==name);
		}

		///<summary>Asks about two areas before its end, one of them by a method that passes the question on.</summary>
		private static int DirectWay() {
			if(ApiRouting.IsReadRouted(ApiArea.Claims)) {
				return 1;
			}
			return IsSavedByApi() ? 2 : 3;
		}

		private static bool IsSavedByApi() {
			return ApiRouting.IsRouted(ApiArea.Ledger);
		}

		[TestMethod]
		public void AreasThatAreOff_BeforeThePlace_AreNamed() {
			MethodBase methodBase=Method(typeof(NoDatabaseWatchTests),nameof(DirectWay));
			//Its own assembly is a test's, whose methods are read like the program's here.
			List<(int offset,int area,bool isRead)> listFound=RoutingQuestions.Find(methodBase,0);
			Assert.AreEqual("Claims True, Ledger False",string.Join(", ",listFound.Select(x => (ApiArea)x.area+" "+x.isRead)));
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.AreEqual("Claims read, Ledger saved",string.Join(", ",RoutingQuestions.GetAreasOff(methodBase,-1)));
			Assert.AreEqual("Claims read",string.Join(", ",RoutingQuestions.GetAreasOff(methodBase,listFound[1].offset)),"What comes behind the place does not count.");
			Assert.AreEqual("",string.Join(", ",RoutingQuestions.GetAreasOff(methodBase,0)));
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
			Assert.AreEqual("Ledger saved",string.Join(", ",RoutingQuestions.GetAreasOff(methodBase,-1)));
		}

		///<summary>The innermost method first, as on a stack.</summary>
		[TestMethod]
		public void WhoAsked_ByTheStack() {
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			ApiRouting.FuncIsRoutedOverride=x => true;
			(MethodBase?,int) driver=(Method(typeof(MySqlCommand),nameof(MySqlCommand.ExecuteNonQuery)),0);
			(MethodBase?,int) connection=(Method(typeof(DataConnection),nameof(DataConnection.GetTable)),0);
			(MethodBase?,int) reader=(Method(typeof(Patients),nameof(Patients.GetPat)),0);
			(MethodBase?,int) caller=(Method(typeof(Patients),nameof(Patients.GetNameFL)),0);
			(MethodBase?,int) test=(Method(typeof(NoDatabaseWatchTests),nameof(DirectWay)),0);
			(MethodBase?,int) unknown=(null,-1);
			Assert.IsNull(DatabaseQuestion.Judge(new[] { driver,connection,test }),"A test's own command.");
			DatabaseQuestion question=DatabaseQuestion.Judge(new[] { driver,connection,reader,test,caller })!;
			Assert.AreEqual((QuestionKind.Test,"Patients.GetPat","NoDatabaseWatchTests.DirectWay"),(question.Kind,question.AskedBy,question.Test));
			question=DatabaseQuestion.Judge(new[] { driver,connection,unknown,reader,reader,caller })!;
			Assert.AreEqual((QuestionKind.Thread,"Patients.GetPat","Patients.GetPat < Patients.GetNameFL"),(question.Kind,question.AskedBy,question.Way));
			Assert.IsTrue(question.IsOfProgram);
			Assert.IsNull(DatabaseQuestion.OfApiCall(new System.Diagnostics.StackTrace(false)),"A test's own call of the API");
		}

		///<summary>A list in memory is filled from the database behind CacheAbs.FillFromApi, which asks whether the lists are the API's.</summary>
		[TestMethod]
		public void AListInMemory_IsExplainedByItsArea() {
			Type typeCache=typeof(Patients).Assembly.GetTypes().First(x => x.Name=="CacheAbs`1").MakeGenericType(typeof(Site));
			MethodBase methodBase=Method(typeCache,"GetTableFromCache");
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
			Assert.AreEqual("ReferenceData read",string.Join(", ",RoutingQuestions.GetAreasOff(methodBase,-1)));
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			Assert.AreEqual("",string.Join(", ",RoutingQuestions.GetAreasOff(methodBase,-1)));
		}

		[TestMethod]
		public void Assemblies_AreToldApart() {
			foreach((string name,Origin origin) in new[] { ("OpenPmsDental",Origin.Window),("WpfControlsOD",Origin.Window),("OpenPmsDentalBusiness",Origin.Program),("DataConnectionBase",Origin.Program),
				("System.Windows.Forms",Origin.Framework),("PresentationFramework",Origin.Framework),("MySqlConnector",Origin.Framework),("Microsoft.VisualStudio.TestPlatform.ObjectModel",Origin.Framework),
				("OpenPmsApiTests",Origin.Other),("ApiTrialTests",Origin.Other) })
			{
				Assert.AreEqual(origin,KnownProgram.GetOrigin(name),name);
			}
			//Every assembly of the program that has windows is known: one that is not would count as a test's.
			string root=FindRoot();
			foreach(string pathProject in Directory.GetFiles(root,"*.csproj",SearchOption.AllDirectories).Where(x => File.ReadAllText(x).Contains("OpenPmsDentalBusiness.csproj"))) {
				string pathRelative=Path.GetRelativePath(root,pathProject).Replace('\\','/');
				string folder=pathRelative.Split('/')[0];
				if(folder=="OpenPmsDental" || folder=="WpfControlsOD" || folder=="OpenPmsDentalGraph" || folder=="ImagingCapture") {
					Match match=Regex.Match(File.ReadAllText(pathProject),"<AssemblyName>(.+?)</AssemblyName>");
					Assert.AreEqual(Origin.Window,KnownProgram.GetOrigin(match.Success ? match.Groups[1].Value : Path.GetFileNameWithoutExtension(pathProject)),pathRelative);
				}
			}
		}

		[TestMethod]
		public void TheList_HasTheTablesAndNoValue() {
			Assert.AreEqual("SELECT patient, claim",StatementText.Shorten("SELECT LName FROM patient,claim WHERE LName='Example'"));
			Assert.AreEqual("UPDATE patient",StatementText.Shorten(" update patient SET LName='Example'"));
			Assert.AreEqual("",StatementText.Shorten(null));
		}

		///<summary>From the driver to the file: a method of the program that a test calls, while nothing is read through the API and while everything is.</summary>
		[TestMethod]
		public void ACommand_IsInTheFile_OnlyWhileSomethingIsReadThroughTheApi() {
			string folder=Path.Combine(Path.GetTempPath(),"test_nodb_"+Guid.NewGuid().ToString("N"));
			string dbName="test_dbsec_"+Guid.NewGuid().ToString("N").Substring(0,12);
			using MySqlConnection mySqlConnection=DbConnectionSecurity.NewMySqlConnection(
				DataConnection.BuildSimpleConnectionString(DatabaseType.MySql,"127.0.0.1:3306","","root","",DevDbTls.GetSslCa("127.0.0.1:3306")));
			mySqlConnection.Open();
			void Exec(string command) {
				using MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			}
			Exec("CREATE DATABASE `"+dbName+"`");
			try {
				Exec("CREATE TABLE `"+dbName+"`.site (SiteNum BIGINT)");
				RunOnThread(() => {
					new DataConnection().SetDbT("127.0.0.1:3306",dbName,"root","","","",DatabaseType.MySql,skipValidation:true,DevDbTls.GetSslCa("127.0.0.1:3306"));
					using(IDisposable watch=Watch.Start(folder,isStopping:false)) {
						DataCore.GetTable("SELECT * FROM site");
						Assert.AreEqual("",ReplicationServers.KeyInUse("site","SiteNum",5) ? "in use" : "");
						Assert.IsFalse(Directory.Exists(folder),"Nothing is read through the API.");
						ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
						DataCore.GetTable("SELECT * FROM site");
						Assert.IsFalse(Directory.Exists(folder),"The test's own command.");
						ReplicationServers.KeyInUse("site","SiteNum",5);
						ReplicationServers.KeyInUse("site","SiteNum",6);
					}
					ReplicationServers.KeyInUse("site","SiteNum",7);
				});
				string[] arrayLines=File.ReadAllLines(Directory.GetFiles(folder).Single());
				Assert.AreEqual(2,arrayLines.Length,string.Join("\n",arrayLines));
				Assert.AreEqual("Test,,ReplicationServers.KeyInUse,SELECT site,",string.Join(",",arrayLines[1].Split('\t').Take(5)));
			}
			finally {
				Exec("DROP DATABASE IF EXISTS `"+dbName+"`");
				if(Directory.Exists(folder)) {
					Directory.Delete(folder,recursive:true);
				}
			}
		}

		///<summary>With a connection of its own, which ends with the thread: the process's stays as the other tests have it.</summary>
		private static void RunOnThread(Action action) {
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			Thread thread=new Thread(() => {
				try {
					action();
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
				}
			});
			thread.Start();
			thread.Join();
			exceptionDispatchInfo?.Throw();
		}

		private static string FindRoot() {
			DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,"OpenDental.sln"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return directoryInfo?.FullName??throw new InvalidOperationException("The repository root was not found.");
		}
	}
}

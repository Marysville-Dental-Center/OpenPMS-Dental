// The fill command: the same practice in a new database of this program (db/init/new-database.sql), for the start of the API trial (tools/ApiTrial/README.md). One scratch database
// (synth_test_*) on the local server, dropped afterwards; inconclusive without a server.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SyntheticData.Infrastructure;

namespace SyntheticData.Tests {
	[TestClass]
	public class FillTests {
		private static readonly string _database="synth_test_"+DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+System.Diagnostics.Process.GetCurrentProcess().Id+"_"+new Random().Next(1000,10000)+"_new";
		private static readonly ServerSettings _server=new ServerSettings();

		[TestInitialize]
		public void TestInitialize() {
			if(!Db.CanConnect(_server,out string error)) {
				Assert.Inconclusive("No local MariaDB/MySQL server: "+error);
			}
		}

		[TestCleanup]
		public void TestCleanup() {
			if(Db.CanConnect(_server,out _)) {
				using(Db db=Db.Open(_server)) {
					db.Execute("DROP DATABASE IF EXISTS `"+_database+"`");
				}
			}
		}

		private static string FindRepoFile(string path) {
			for(DirectoryInfo directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);directoryInfo!=null;directoryInfo=directoryInfo.Parent) {
				if(File.Exists(Path.Combine(directoryInfo.FullName,path))) {
					return Path.Combine(directoryInfo.FullName,path);
				}
			}
			throw new FileNotFoundException(path);
		}

		private static int Fill() {
			return Program.Main(new[] { "fill","--database",_database,"--families","40","--as-of","2026-12-01" });
		}

		[TestMethod]
		public void Fill_WritesIntoANewDatabase_Once_AndKeepsItsVersion() {
			using(Db db=Db.Open(_server)) {
				Assert.AreEqual(Program.ExitRefused,Fill(),"The database is not there.");
				db.Execute("CREATE DATABASE `"+_database+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
				db.Use(_database);
				db.Execute("CREATE TABLE preference (PrefNum bigint,PrefName varchar(255),ValueString text)");
				db.Execute("CREATE TABLE patient (PatNum bigint)");
				Assert.AreEqual(Program.ExitRefused,Fill(),"It is not a new database of this program.");
				db.Execute("DROP TABLE preference,patient");
				foreach(string statement in File.ReadAllText(FindRepoFile(@"db\init\new-database.sql"),new UTF8Encoding(false)).Replace("\r\n","\n").Split(new[] { ";\n" },StringSplitOptions.None)) {
					if(statement.Trim()!="") {
						db.Execute(statement);
					}
				}
				string sqlPrefs="SELECT GROUP_CONCAT(PrefName,'=',ValueString ORDER BY PrefName) FROM preference WHERE PrefName IN ('DataBaseVersion','ProgramVersion','ForkSchemaLevel','ForkAdoptedFrom')";
				string prefs=Convert.ToString(db.Scalar(sqlPrefs));
				long countCodes=db.ScalarLong("SELECT COUNT(*) FROM procedurecode");
				Assert.AreEqual(Program.ExitOk,Fill());
				Assert.AreEqual(prefs,Convert.ToString(db.Scalar(sqlPrefs)));
				Assert.IsTrue(db.ScalarLong("SELECT COUNT(*) FROM patient")>40);
				Assert.IsTrue(db.ScalarLong("SELECT COUNT(*) FROM claim")>10);
				Assert.IsTrue(db.ScalarLong("SELECT COUNT(*) FROM procedurecode")>countCodes,"The codes of the new database stay beside the invented ones.");
				Assert.AreEqual(0L,db.ScalarLong("SELECT COUNT(*) FROM appointment a LEFT JOIN patient p ON p.PatNum=a.PatNum WHERE p.PatNum IS NULL"));
				Assert.AreEqual(Program.ExitRefused,Fill(),"It has patients now.");
			}
		}
	}
}

// One database for all classes of a process that ask for one (GroupNoteTests/ScratchDb.cs, IsKept), and the split of the suite into processes (TestParts.txt, tools/Invoke-TestSuite.ps1).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public static partial class ApiTestKit {
		static partial void StartMore() {
			//The stand-in fills in what an entry of new procedures leaves out (NewProcedureDefaults); NewProcedureDefaultsTests has the API that does not.
			OpenPmsDentalBusiness.Api.Procs.ProcedureSaves.FuncIsDefaultsServedOverride=() => true;
			//Each window with a text box for notes looks for abbreviations; the tests of windows without a database would find these lists only if another class had read them before.
			QuickPasteCats.FillCacheFromTable(OpenPmsDentalBusiness.Crud.QuickPasteCatCrud.ListToTable(new List<QuickPasteCat>(),"QuickPasteCat"));
			QuickPasteNotes.FillCacheFromTable(OpenPmsDentalBusiness.Crud.QuickPasteNoteCrud.ListToTable(new List<QuickPasteNote>(),"QuickPasteNote"));
			if(ScratchDb.GetSkipReason()!=null) {
				return;
			}
			ScratchDb.ConnectToNone();
			ScratchDb.IsKept=true;
			ListAtEnd.Add(ScratchDb.DropKept);
		}
	}

	[TestClass]
	public class KeptDatabaseTests {
		///<summary>What a class leaves behind, the next one does not find: rows, columns, tables, and the next number of a new row.</summary>
		[TestMethod]
		public void TheNextClass_FindsADatabaseAsNew() {
			if(ScratchDb.GetSkipReason()!=null) {
				Assert.Inconclusive(ScratchDb.GetSkipReason());
			}
			string nameFirst=ScratchDb.NewName();
			string nameSecond=ScratchDb.NewName();
			try {
				ScratchDb.Create(nameFirst);
				string database=ScratchDb.GetDatabase(nameFirst);
				string Read(string command) => DataCore.GetScalar(command);
				string countPrefs=Read("SELECT COUNT(*) FROM preference");
				string sqlLetter=DataCore.GetTable("SHOW CREATE TABLE letter").Rows[0][1].ToString()!;
				string countTables=Read("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()");
				DataCore.NonQ("DELETE FROM preference WHERE PrefName='PracticeTitle'");
				DataCore.NonQ("ALTER TABLE letter ADD COLUMN MadeByATest int NOT NULL");
				DataCore.NonQ("INSERT INTO task (Descript) VALUES ('made by a test')");
				DataCore.NonQ("DELETE FROM task WHERE Descript='made by a test'");
				DataCore.NonQ("DROP TABLE zipcode");
				DataCore.NonQ("CREATE TABLE madebyatest (Num bigint PRIMARY KEY)");
				ScratchDb.Drop(nameFirst);
				Assert.ThrowsExactly<MySqlConnector.MySqlException>(() => Read("SELECT 1"),"Dropped: nobody reaches it by the connection of before");
				ScratchDb.Create(nameSecond);
				Assert.AreEqual(database,ScratchDb.GetDatabase(nameSecond),"It is the same one");
				Assert.AreEqual(database,Read("SELECT DATABASE()"));
				Assert.AreEqual(countPrefs,Read("SELECT COUNT(*) FROM preference"));
				Assert.AreEqual(sqlLetter,DataCore.GetTable("SHOW CREATE TABLE letter").Rows[0][1].ToString());
				Assert.AreEqual(countTables,Read("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()"));
				Assert.IsFalse(DataCore.GetTable("SHOW CREATE TABLE task").Rows[0][1].ToString()!.Contains("AUTO_INCREMENT="),"The next task gets the first number");
			}
			finally {
				ScratchDb.Drop(nameFirst);
				ScratchDb.Drop(nameSecond);
			}
		}

		///<summary>ScratchDb.Connect knows it; a connection of one's own has to ask, or the server says "Unknown database".</summary>
		[TestMethod]
		public void AConnectionOfItsOwn_AsksForTheDatabasesName() {
			string folder=Path.Combine(ApiAreaTests.FindRepoRoot(),"tests","OpenPmsApiTests");
			List<string> listLines=Directory.GetFiles(folder,"*.cs").SelectMany(path => File.ReadLines(path).Where(x => Regex.IsMatch(x,@"\bSetDb\([^,]+,\s*_?dbName\b")).Select(x => Path.GetFileName(path)+": "+x.Trim())).ToList();
			Assert.AreEqual("",string.Join("\r\n",listLines),"ScratchDb.GetDatabase(dbName) instead of dbName: the classes of a process share one database");
		}

		///<summary>A class that is not named runs in the last process. One that is named and is not there any more is left over from a new name: its tests run, but in the last process.</summary>
		[TestMethod]
		public void TestParts_NamesClassesThatThereAre_EachOnce() {
			HashSet<string> hashSetClasses=new HashSet<string>(typeof(KeptDatabaseTests).Assembly.GetTypes().Where(x => x.IsDefined(typeof(TestClassAttribute),false)).Select(x => x.FullName!),StringComparer.Ordinal);
			string[] arrayNames=File.ReadLines(Path.Combine(ApiAreaTests.FindRepoRoot(),"tests","OpenPmsApiTests","TestParts.txt")).Where(x => !x.StartsWith("#",StringComparison.Ordinal) && x!="").Select(x => x.Split(' ')[1]).ToArray();
			Assert.IsTrue(arrayNames.Length>0);
			Assert.AreEqual("",string.Join(", ",arrayNames.Where(x => !hashSetClasses.Contains(x))),"Not there: take them out of TestParts.txt, or give them their new name");
			Assert.AreEqual("",string.Join(", ",arrayNames.GroupBy(x => x).Where(x => x.Count()>1).Select(x => x.Key)),"Twice in TestParts.txt");
		}
	}
}

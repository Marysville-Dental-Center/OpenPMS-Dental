// READS-G8 (docs/specs/api-reads.md, sections 5.3, 10 and 15.1): the two lists of reads that only get shorter. DirectReaders.tsv: every question the program still asks the database, by
// table. UiThreadReads.tsv: every window that still waits for a read, with the number of reading methods it calls. A new one fails; one that is gone must leave its list.
// Source scan only: no database, no build output.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class DirectReaderTests {
		///<summary>Set to 1 to write both lists anew from the source.</summary>
		private const string ENV_WRITE="OPMS_WRITE_DIRECT_READERS";
		private const string HINT="When reads went or moved on purpose, write the lists anew with "+ENV_WRITE+"=1 and look at the difference (docs/port-notes/READS-G6-G8.md).";
		///<summary>SQL that reads a table whose name is only known at run time.</summary>
		private const string TABLE_DYNAMIC="(name at run time)";
		private static readonly string[] _arrayFoldersUi=new[] { "OpenPmsDental","WpfControlsOD","OpenPmsDentalGraph","ImagingCapture","RdlViewer","RdlDesign" };
		private static readonly string[] _arrayFolders=new[] { "OpenPmsDentalBusiness","CodeBase","DataConnectionBase","OpenPmsDentalStorage","OpenPmsDentalUpdater","OpenPmsDentalDbSettings","RdlEngine" }
			.Concat(_arrayFoldersUi).ToArray();
		private static readonly Regex _regexCrud=new Regex(@"\b(\w+Crud)\.(?:SelectOne|SelectMany)\w*\s*\(",RegexOptions.Compiled);
		///<summary>FROM and JOIN with the tables after them, in capitals as nearly all of the program's SQL.</summary>
		private static readonly Regex _regexSql=new Regex(@"(?<!\bDELETE\s+)\b(?:FROM|JOIN)\s+\(?\s*`?([a-z_]\w*)`?((?:\s+(?:AS\s+)?\w+)?(?:\s*,\s*`?[a-z_]\w*`?(?:\s+(?:AS\s+)?\w+)?)*)",RegexOptions.Compiled);
		///<summary>SELECT * from x: a few old texts. After SELECT in the same text only, as "from" is a word of messages too.</summary>
		private static readonly Regex _regexSqlSmall=new Regex(@"\bSELECT\b[^""]*?\bfrom\s+`?([a-z_]\w*)",RegexOptions.Compiled);
		private static readonly Regex _regexSqlNext=new Regex(@",\s*`?([a-z_]\w*)",RegexOptions.Compiled);
		private static readonly Regex _regexSqlDynamic=new Regex(@"(?<!\bDELETE\s+)\b(?:FROM|JOIN)\s+`?(?:""\s*\+|\{)",RegexOptions.Compiled);
		private static readonly Regex _regexCommentLine=new Regex(@"^\s*//.*$",RegexOptions.Compiled|RegexOptions.Multiline);

		///<summary>RD-9: a source of answers that is asked through its interface; the reads of the one that asks the database are its methods'.</summary>
		private static readonly Regex _regexSignInSource=new Regex(@"\b(?:_?signInSource|SignInSource\.Get\(\))\.",RegexOptions.Compiled);

		private class Reads {
			public int Crud;
			public int Sql;
			public SortedSet<string> SetFiles=new SortedSet<string>(StringComparer.Ordinal);
		}

		[TestMethod]
		public void DirectReads_AreExactlyThoseOfTheList_WhichOnlyGetsShorter() {
			SortedDictionary<string,Reads> dictReads=Scan(FixtureFolder.RepoRoot());
			Check("DirectReaders.tsv",dictReads.ToDictionary(x => x.Key,x => new[] { x.Value.Crud,x.Value.Sql }),new[] { "generated reader calls","SQL reads" },
				x => string.Join(", ",dictReads[x].SetFiles.Take(12)),"a new direct read. New reads go through the OpenPMS API");
		}

		[TestMethod]
		public void WindowsThatWait_AreExactlyThoseOfTheList_WhichOnlyGetsShorter() {
			List<SourceMethod> listMethods=new List<SourceMethod>();
			foreach((string path,string text) in ReadFiles(FixtureFolder.RepoRoot())) {
				listMethods.AddRange(SourceMethods.Read(_regexSignInSource.Replace(text,"SignInFromDatabase."),_arrayFoldersUi.Contains(path.Split('/')[0])));
			}
			Assert.IsTrue(listMethods.Count>30000,"The program's methods were not found: "+listMethods.Count);
			SortedDictionary<string,SortedSet<string>> dictWindows=SourceMethods.FindReadsThatWait(listMethods);
			Check("UiThreadReads.tsv",dictWindows.ToDictionary(x => x.Key,x => new[] { x.Value.Count }),new[] { "reading methods" },x => string.Join(", ",dictWindows[x]),
				"a new window that waits for a read. Load it in the background");
		}

		///<summary>Compares what the source has now with a list: name, then one number for each of arrayWhat.</summary>
		private static void Check(string file,Dictionary<string,int[]> dictNow,string[] arrayWhat,Func<string,string> funcDetail,string textNew) {
			string pathList=Path.Combine(FixtureFolder.RepoRoot(),"tests","ProjectFileTests",file);
			string[] arrayLines=File.ReadAllLines(pathList);
			if(Environment.GetEnvironmentVariable(ENV_WRITE)=="1") {
				IEnumerable<string> enumerableRows=dictNow.Select(x => x.Key+"\t"+string.Join("\t",x.Value)).OrderBy(x => x,StringComparer.Ordinal);
				File.WriteAllText(pathList,string.Join("\r\n",arrayLines.TakeWhile(x => x!="" && x[0]=='#').Concat(enumerableRows))+"\r\n",new UTF8Encoding(false));
				Assert.Inconclusive(file+" written anew: "+dictNow.Count+" rows.");
			}
			List<string> listProblems=Compare(dictNow,arrayLines.Where(x => x!="" && x[0]!='#').Select(x => x.Split('\t'))
				.ToDictionary(x => x[0],x => x.Skip(1).Select(int.Parse).ToArray(),StringComparer.Ordinal),arrayWhat,funcDetail,textNew);
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems),HINT);
		}

		private static List<string> Compare(Dictionary<string,int[]> dictNow,Dictionary<string,int[]> dictList,string[] arrayWhat,Func<string,string> funcDetail,string textNew) {
			List<string> listProblems=new List<string>();
			foreach(string name in dictNow.Keys.OrderBy(x => x,StringComparer.Ordinal)) {
				if(!dictList.TryGetValue(name,out int[] arrayOld)) {
					listProblems.Add(name+": "+textNew+" ("+funcDetail(name)+").");
					continue;
				}
				for(int i=0;i<arrayWhat.Length;i++) {
					if(dictNow[name][i]>arrayOld[i]) {
						listProblems.Add(name+": "+dictNow[name][i]+" "+arrayWhat[i]+", the list has "+arrayOld[i]+": "+textNew+" ("+funcDetail(name)+").");
					}
					else if(dictNow[name][i]<arrayOld[i]) {
						listProblems.Add(name+": "+dictNow[name][i]+" "+arrayWhat[i]+", the list has "+arrayOld[i]+": make the list shorter.");
					}
				}
			}
			listProblems.AddRange(dictList.Keys.Where(x => !dictNow.ContainsKey(x)).Select(x => x+": not in the source any more; take its row out of the list."));
			return listProblems;
		}

		[TestMethod]
		public void AMadeUpNewRead_IsFound() {
			Dictionary<string,string> dictCrud=new Dictionary<string,string>(StringComparer.Ordinal) { ["SiteCrud"]="site" };
			HashSet<string> hashSetTables=new HashSet<string>(StringComparer.Ordinal) { "site","patient","zipcode","document","claim" };
			string Found(string source) {
				SortedDictionary<string,Reads> dictReads=new SortedDictionary<string,Reads>(StringComparer.Ordinal);
				ScanText(source,"A.cs",dictCrud,hashSetTables,dictReads);
				return string.Join("; ",dictReads.Select(x => x.Key+" "+x.Value.Crud+"+"+x.Value.Sql));
			}
			Assert.AreEqual("site 2+1",Found("return Crud.SiteCrud.SelectMany(\"SELECT * FROM site\"); Crud.SiteCrud.SelectOne(1);"));
			Assert.AreEqual("claim 0+1; document 0+1; patient 0+1",Found("s=\"SELECT 1 FROM patient p,document AS d WHERE 1\"\r\n+\" LEFT JOIN claim ON 1\";"));
			Assert.AreEqual("patient 0+1",Found("s=\"SELECT * from patient ORDER BY LName\";"));
			Assert.AreEqual("(name at run time) 0+2",Found("s=\"SELECT * FROM \"+tableName; s=$\"SELECT * FROM {tableName}\";"));
			Assert.AreEqual("patient 0+1",Found("s=\"DELETE FROM site WHERE SiteNum IN (SELECT SiteNum FROM patient)\";"));
			Assert.AreEqual("",Found("\t//s=\"SELECT * FROM site\";\r\nCrud.SiteCrud.Insert(site); s=\"UPDATE site SET a=1\"; s=\"Removed from patient\"; s=\"SELECT 1 FROM tempsite\";"));
			//The list: a new one, one more, one less, one that is gone.
			Dictionary<string,int[]> Counts(params (string name,int count)[] array) => array.ToDictionary(x => x.name,x => new[] { x.count });
			CollectionAssert.AreEqual(new[] {
				"a: new (detail).",
				"b: 3 reads, the list has 2: new (detail).",
				"c: 1 reads, the list has 2: make the list shorter.",
				"d: not in the source any more; take its row out of the list.",
			},Compare(Counts(("a",1),("b",3),("c",1),("e",5)),Counts(("b",2),("c",2),("d",1),("e",5)),new[] { "reads" },x => "detail","new"));
		}

		[TestMethod]
		public void AMadeUpWindowThatWaits_IsFound() {
			const string BUSINESS=@"namespace A {
				public class Patients {
					///<summary>GetPat(</summary>
					public static Patient GetPat(long patNum) { return Crud.PatientCrud.SelectOne(patNum); }
					public static string GetName(long patNum) { return GetPat(patNum).LName+""; { ""; }
					public static string GetNothing() => ""Db.GetTable("";
					public static int Count => Db.GetInt(""SELECT 1"");
					public static void Update(Patient patient) { GetPat(1); Crud.PatientCrud.Update(patient); }
					public static void UpdateAll() { Update(null); GetName(1); }
				}
				public class Sites {
					private class SiteCache:CacheListAbs<Site> { protected override List<Site> GetCacheFromDb() { return Crud.SiteCrud.SelectMany(""""); } }
					public static Site GetFirst() { return _siteCache.GetFirst(); }
				}
			}";
			List<SourceMethod> listBusiness=SourceMethods.Read(BUSINESS,false);
			Assert.AreEqual("Patients.GetPat Patients.GetName Patients.GetNothing Patients.Count Patients.Update Patients.UpdateAll SiteCache.GetCacheFromDb Sites.GetFirst",
				string.Join(" ",listBusiness.Select(x => x.FullName)));
			string Waits(string source) {
				return string.Join("; ",SourceMethods.FindReadsThatWait(listBusiness.Concat(SourceMethods.Read(source,true)).ToList()).Select(x => x.Key+": "+string.Join(" ",x.Value)));
			}
			Assert.AreEqual("FormA: Patients.GetName Patients.GetPat",Waits("class FormA { void Load() { Patients.GetPat(1); Patients.GetPat(2); } void B() { if(a) { b=Patients.GetName(1); } } }"));
			Assert.AreEqual("FormA: SQL in Load",Waits("class FormA { void Load() { Db.GetTable(command); } }"));
			Assert.AreEqual("",Waits("class FormA { void Load() { Sites.GetFirst(); Patients.GetNothing(); /*Patients.GetPat(1);*/ s=\"Patients.GetPat(\"; } }"),"A list in memory, a comment, a text.");
			Assert.AreEqual("",Waits("class FormA { void Save() { Patients.Update(p); Patients.UpdateAll(); } }"),"A save, whatever it reads.");
			Assert.AreEqual("FormA: Patients.GetName",Waits("class FormA { async void Load() { p=await Task.Run(() => Patients.GetPat(Get(1))); s=Patients.GetName(1); } }"),"In the background.");
			Assert.AreEqual("FormA: Patients.GetPat",Waits("class FormA { string X => $\"{Patients.GetPat(1).LName+\"}\"} {{\"; string Y { get { return Patients.GetPat(1).FName; } } }"));
			Assert.AreEqual("Sites.GetSite Sites.GetNames Sites.GetLast",string.Join(" ",SourceMethods.Read("class Sites {\r\n\t#region Rules (no database)\r\n\tstatic Site GetSite() { return null; }\r\n\t#endregion Rules (no database)\r\n"
				+"\t#region Other class (names)\r\n\tstatic string GetNames() { return \"\"; }\r\n\t#endregion\r\n\t/*\r\n\t#region Old\r\n\tstatic string GetOld() { return \"\"; }\r\n\t#endregion*/\r\n\tstatic int GetLast() { return 1; }\r\n}",false).Select(x => x.FullName)),"The words of a region are no code.");
		}

		private static IEnumerable<(string path,string text)> ReadFiles(string root) {
			foreach(string folder in _arrayFolders) {
				foreach(string path in Directory.GetFiles(Path.Combine(root,folder),"*.cs",SearchOption.AllDirectories)) {
					string pathRelative=path.Substring(root.Length+1).Replace('\\','/');
					//The generated readers themselves, the conversions of old databases, and the fork's schema steps.
					if(!Regex.IsMatch(pathRelative,@"/(Crud|bin|obj|ForkMigrations)/|/Api/Generated/|/ConvertDatabases[^/]*\.cs$")) {
						yield return (pathRelative,File.ReadAllText(path));
					}
				}
			}
		}

		private static SortedDictionary<string,Reads> Scan(string root) {
			Dictionary<string,string> dictCrud=DirectWriterTests.ReadCrudTables(root);
			HashSet<string> hashSetTables=new HashSet<string>(Regex.Matches(File.ReadAllText(Path.Combine(root,"db","init","new-database.sql")),@"CREATE TABLE (?:IF NOT EXISTS )?`?(\w+)")
				.Cast<Match>().Select(x => x.Groups[1].Value),StringComparer.Ordinal);
			Assert.IsTrue(hashSetTables.Count>450,"The tables were not found: "+hashSetTables.Count);
			SortedDictionary<string,Reads> dictReads=new SortedDictionary<string,Reads>(StringComparer.Ordinal);
			foreach((string path,string text) in ReadFiles(root)) {
				ScanText(text,path,dictCrud,hashSetTables,dictReads);
			}
			return dictReads;
		}

		private static void ScanText(string text,string pathRelative,Dictionary<string,string> dictCrud,HashSet<string> hashSetTables,SortedDictionary<string,Reads> dictReads) {
			text=_regexCommentLine.Replace(text,"");
			foreach(Match match in _regexCrud.Matches(text)) {
				if(dictCrud.TryGetValue(match.Groups[1].Value,out string table)) {
					Get(dictReads,table,pathRelative).Crud++;
				}
			}
			IEnumerable<string> enumerableNames=_regexSql.Matches(text).Cast<Match>()
				.SelectMany(x => new[] { x.Groups[1].Value }.Concat(_regexSqlNext.Matches(x.Groups[2].Value).Cast<Match>().Select(y => y.Groups[1].Value)))
				.Concat(_regexSqlSmall.Matches(text).Cast<Match>().Select(x => x.Groups[1].Value));
			foreach(string table in enumerableNames.Where(x => hashSetTables.Contains(x))) {
				Get(dictReads,table,pathRelative).Sql++;
			}
			foreach(Match match in _regexSqlDynamic.Matches(text)) {
				Get(dictReads,TABLE_DYNAMIC,pathRelative).Sql++;
			}
		}

		private static Reads Get(SortedDictionary<string,Reads> dictReads,string table,string pathRelative) {
			if(!dictReads.TryGetValue(table,out Reads reads)) {
				reads=new Reads();
				dictReads[table]=reads;
			}
			reads.SetFiles.Add(pathRelative);
			return reads;
		}
	}
}

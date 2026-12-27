// F0-1 of the migration to the OpenPMS API (docs/specs/api-migration.md, section 4): the list of every direct database write the program still makes,
// by table and track, held in DirectWriters.tsv. A new direct write fails; one that is gone must leave the list, so the list only gets shorter.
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
	public class DirectWriterTests {
		///<summary>Set to 1 to write DirectWriters.tsv anew from the source (a table that is new in it gets the track "?", which the test refuses).</summary>
		private const string ENV_WRITE="OPMS_WRITE_DIRECT_WRITERS";
		///<summary>SQL that writes a table whose name is only known at run time.</summary>
		private const string TABLE_DYNAMIC="(name at run time)";
		///<summary>The tracks of docs/specs/api-migration.md, section 5; "routed": the area is the API's already (its direct code stays for the tests, and for
		///claims for Legacy Open Dental claims); "none": a removed feature's table, or the tools' own, which no area takes.</summary>
		private static readonly string[] _arrayTracks=new[] { "M-A","M-B","M-C","M-D","M-E","M-F","M-G","M-H","M-I","M-J","M-K","M-L","routed","none" };
		private static readonly string[] _arrayFolders=new[] { "OpenPmsDentalBusiness","OpenPmsDental","WpfControlsOD","CentralManager","OpenPmsDentalServer",
			"CodeBase","DataConnectionBase" };
		private static readonly Regex _regexCrud=new Regex(@"\b(\w+Crud)\.(?:Insert|Update|Delete|Sync|Upsert)\w*\(",RegexOptions.Compiled);
		private static readonly Regex _regexSql=new Regex(@"\b(?:INSERT\s+(?:IGNORE\s+)?INTO|REPLACE\s+INTO|DELETE\s+(?:\w+\s+)?FROM|UPDATE)\s+`?([a-z_]\w+)",RegexOptions.Compiled);
		private static readonly Regex _regexSqlDynamic=new Regex(@"\b(?:INSERT\s+(?:IGNORE\s+)?INTO|REPLACE\s+INTO|DELETE\s+FROM|UPDATE)\s+`?""\s*\+",RegexOptions.Compiled);
		private static readonly Regex _regexCommentLine=new Regex(@"^\s*//.*$",RegexOptions.Compiled|RegexOptions.Multiline);

		private class Writes {
			public int Crud;
			public int Sql;
			public SortedSet<string> SetFiles=new SortedSet<string>(StringComparer.Ordinal);
		}

		[TestMethod]
		public void DirectWrites_AreExactlyThoseOfTheList_WhichOnlyGetsShorter() {
			string pathList=Path.Combine(FixtureFolder.RepoRoot(),"tests","ProjectFileTests","DirectWriters.tsv");
			SortedDictionary<string,Writes> dictWrites=Scan(FixtureFolder.RepoRoot());
			Dictionary<string,string[]> dictList=File.ReadAllLines(pathList).Where(x => x!="" && x[0]!='#').Select(x => x.Split('\t'))
				.ToDictionary(x => x[1],x => x,StringComparer.Ordinal);
			if(Environment.GetEnvironmentVariable(ENV_WRITE)=="1") {
				List<string> listHeader=File.ReadAllLines(pathList).TakeWhile(x => x!="" && x[0]=='#').ToList();
				List<string> listRows=dictWrites.Select(x => (dictList.ContainsKey(x.Key) ? dictList[x.Key][0] : "?")+"\t"+x.Key+"\t"+x.Value.Crud+"\t"+x.Value.Sql)
					.OrderBy(x => x,StringComparer.Ordinal).ToList();
				File.WriteAllText(pathList,string.Join("\r\n",listHeader.Concat(listRows))+"\r\n",new UTF8Encoding(false));
				Assert.Inconclusive("DirectWriters.tsv written anew: "+listRows.Count+" tables.");
			}
			List<string> listProblems=new List<string>();
			foreach(KeyValuePair<string,Writes> pair in dictWrites) {
				string files=string.Join(", ",pair.Value.SetFiles);
				if(!dictList.ContainsKey(pair.Key)) {
					listProblems.Add(pair.Key+": a new direct write ("+files+"). New writes go through the OpenPMS API.");
					continue;
				}
				string[] arrayRow=dictList[pair.Key];
				Compare(listProblems,pair.Key,"generated writer calls",int.Parse(arrayRow[2]),pair.Value.Crud,files);
				Compare(listProblems,pair.Key,"SQL writes",int.Parse(arrayRow[3]),pair.Value.Sql,files);
			}
			listProblems.AddRange(dictList.Keys.Where(x => !dictWrites.ContainsKey(x)).Select(x => x+": no direct write any more; take its row out of the list."));
			listProblems.AddRange(dictList.Values.Where(x => !_arrayTracks.Contains(x[0])).Select(x => x[1]+": no such track: "+x[0]));
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems),"docs/specs/api-migration.md, section 4 (F0-1). When writes were removed or moved to another file "
				+"on purpose, write the list anew with "+ENV_WRITE+"=1 and look at the difference.");
		}

		private static void Compare(List<string> listProblems,string table,string what,int countList,int countNow,string files) {
			if(countNow>countList) {
				listProblems.Add(table+": "+countNow+" "+what+", the list has "+countList+" ("+files+"). New writes go through the OpenPMS API.");
			}
			if(countNow<countList) {
				listProblems.Add(table+": "+countNow+" "+what+", the list has "+countList+": make the list shorter.");
			}
		}

		[TestMethod]
		public void Scan_FindsEachKindOfWrite_AndLeavesCommentsAndTextAlone() {
			Dictionary<string,string> dictCrud=new Dictionary<string,string>(StringComparer.Ordinal) { ["SiteCrud"]="site" };
			HashSet<string> hashSetTables=new HashSet<string>(StringComparer.Ordinal) { "site","patient","zipcode","document" };
			SortedDictionary<string,Writes> dictWrites=new SortedDictionary<string,Writes>(StringComparer.Ordinal);
			ScanText("Crud.SiteCrud.Insert(site);\r\n\t//Crud.SiteCrud.Delete(1);\r\nstring s=\"UPDATE patient SET FName=''\";\r\ns=\"DELETE FROM zipcode WHERE 1\";\r\n"
				+"s=\"INSERT INTO document (DocNum) VALUES(1)\";\r\ns=\"Update patient information\";\r\ns=\"DELETE FROM \"+tableName;\r\ns=\"SELECT * FROM site\";",
				"A.cs",dictCrud,hashSetTables,dictWrites);
			Assert.AreEqual("(name at run time) 0+1; document 0+1; patient 0+1; site 1+0; zipcode 0+1",
				string.Join("; ",dictWrites.Select(x => x.Key+" "+x.Value.Crud+"+"+x.Value.Sql)));
		}

		///<summary>The table of each generated class, by the class's name.</summary>
		internal static Dictionary<string,string> ReadCrudTables(string root) {
			Dictionary<string,string> dictCrud=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(string path in Directory.GetFiles(Path.Combine(root,"OpenPmsDentalBusiness","Crud"),"*.cs",SearchOption.AllDirectories)) {
				string text=File.ReadAllText(path);
				Match matchClass=Regex.Match(text,@"class (\w+Crud)\b");
				Match matchTable=Regex.Match(text,@"(?:INSERT INTO|DELETE FROM|UPDATE) `?(\w+)");
				if(matchClass.Success && matchTable.Success) {
					dictCrud[matchClass.Groups[1].Value]=matchTable.Groups[1].Value.ToLowerInvariant();
				}
			}
			Assert.IsTrue(dictCrud.Count>400,"The generated writers were not found: "+dictCrud.Count);
			return dictCrud;
		}

		private static SortedDictionary<string,Writes> Scan(string root) {
			Dictionary<string,string> dictCrud=ReadCrudTables(root);
			HashSet<string> hashSetTables=new HashSet<string>(dictCrud.Values,StringComparer.Ordinal);
			SortedDictionary<string,Writes> dictWrites=new SortedDictionary<string,Writes>(StringComparer.Ordinal);
			foreach(string folder in _arrayFolders) {
				foreach(string path in Directory.GetFiles(Path.Combine(root,folder),"*.cs",SearchOption.AllDirectories)) {
					string pathRelative=path.Substring(root.Length+1).Replace('\\','/');
					//The generated writers themselves, the conversions of old databases, and the fork's schema steps are not the program's daily writes.
					if(Regex.IsMatch(pathRelative,@"/(Crud|bin|obj|ForkMigrations)/|/ConvertDatabases[^/]*\.cs$")) {
						continue;
					}
					ScanText(File.ReadAllText(path),pathRelative,dictCrud,hashSetTables,dictWrites);
				}
			}
			return dictWrites;
		}

		private static void ScanText(string text,string pathRelative,Dictionary<string,string> dictCrud,HashSet<string> hashSetTables,SortedDictionary<string,Writes> dictWrites) {
			text=_regexCommentLine.Replace(text,"");
			foreach(Match match in _regexCrud.Matches(text)) {
				if(dictCrud.TryGetValue(match.Groups[1].Value,out string table)) {
					Get(dictWrites,table,pathRelative).Crud++;
				}
			}
			foreach(Match match in _regexSql.Matches(text)) {
				string table=match.Groups[1].Value.ToLowerInvariant();
				if(hashSetTables.Contains(table)) {
					Get(dictWrites,table,pathRelative).Sql++;
				}
			}
			foreach(Match match in _regexSqlDynamic.Matches(text)) {
				Get(dictWrites,TABLE_DYNAMIC,pathRelative).Sql++;
			}
		}

		private static Writes Get(SortedDictionary<string,Writes> dictWrites,string table,string pathRelative) {
			if(!dictWrites.TryGetValue(table,out Writes writes)) {
				writes=new Writes();
				dictWrites[table]=writes;
			}
			writes.SetFiles.Add(pathRelative);
			return writes;
		}
	}
}

// On a database server that tells upper and lower case apart (MariaDB on Linux as it is installed), "FROM Cvx" finds no table cvx, and an alias or a table's
// name before a column in another case is an unknown table. So every SQL text names its tables and aliases as they are.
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
	///<summary>What it cannot see: a name put together at run time (a variable, a class's name; those were looked at by hand), a table that only the program's own
	///code makes, a fragment without any SQL word in capitals or a comparison, and a wrong name in a query a practice wrote itself.</summary>
	[TestClass]
	public class SqlTableCaseTests {
		///<summary>Between two statements of the source.</summary>
		private const char CHAR_END='\0';
		///<summary>In the place of a value or a name the source puts in.</summary>
		private const char CHAR_HOLE='\x01';
		///<summary>How far from a prefix its table or alias is looked for: a query put together in one method.</summary>
		private const int DISTANCE_NEAR=6000;
		///<summary>Not shipped, or not the program's own source.</summary>
		private static readonly string[] _arrayFoldersSkipped=new[] { "docs","tests","site","third-party","packages","UnitTests","UnitTestsCore","PluginExample","xCrudGenerator" };
		private static readonly HashSet<string> _hashSetKeywords=new HashSet<string>(("where on set left inner right cross outer order group limit natural using and or values "
			+"select from union having force use ignore as straight_join for join into update in is not exists between like when then else end").Split(' '),StringComparer.OrdinalIgnoreCase);
		private static readonly Regex _regexTable=new Regex(@"\b(FROM|JOIN|INTO|UPDATE|TABLE|EXISTS)\s+\(?\s*`?([A-Za-z_]\w*)`?(?![\w.])",RegexOptions.IgnoreCase);
		private static readonly Regex _regexAlias=new Regex(@"\G\s+(?:AS\s+)?`?([A-Za-z_]\w*)",RegexOptions.IgnoreCase);
		private static readonly Regex _regexNextTable=new Regex(@"\G\s*(?:(?:AS\s+)?`?([A-Za-z_]\w*)`?\s*)?,\s*`?([A-Za-z_]\w*)`?(?![\w.(])",RegexOptions.IgnoreCase);
		private static readonly Regex _regexAliasOfSelect=new Regex(@"\)\s*(?:AS\s+)?`?([A-Za-z_]\w*)",RegexOptions.IgnoreCase);
		///<summary>FROM (SELECT ...) tbl1, patient WHERE.</summary>
		private static readonly Regex _regexTableAfterSelect=new Regex(@"\)\s*(?:AS\s+)?`?\w+`?\s*,\s*`?([A-Za-z_]\w*)`?(?:\s+(?:AS\s+)?\w+)?\s+(?:WHERE|INNER|LEFT|JOIN|GROUP|ORDER)\b",
			RegexOptions.IgnoreCase);
		private static readonly Regex _regexPrefix=new Regex("(?<![\\w.'@/\\\\`])`?([A-Za-z_]\\w*)`?\\.(?=[`A-Za-z_*\\x01])");
		///<summary>An alias that ends in a number of its own, medicationpat"+i: where it is given, and before a column.</summary>
		private static readonly Regex _regexAliasNumbered=new Regex("\\bAS\\s+`?([A-Za-z_]\\w*)\\x01",RegexOptions.IgnoreCase);
		private static readonly Regex _regexPrefixNumbered=new Regex("(?<![\\w.'@/\\\\`\\x01])`?([A-Za-z_]\\w*)\\x01`?\\.(?=[`A-Za-z_*])");
		private static readonly Regex _regexSql=new Regex(@"\b(SELECT|FROM|JOIN|WHERE|SET|INTO|UPDATE|DELETE|AND|OR|ORDER BY|GROUP BY)\b|\w\.`?\w+`?\s*(?:=|!=|<|>)");
		private static readonly Regex _regexQuery=new Regex(@"\b(SELECT|WHERE)\b");
		private static readonly Regex _regexCreateTable=new Regex(@"CREATE TABLE (?:IF NOT EXISTS )?`?([A-Za-z_]\w*)",RegexOptions.IgnoreCase);
		private static readonly Regex _regexStringStart=new Regex("\\G(\\$@|@\\$|\\$|@)?\"");

		[TestMethod]
		public void SqlTexts_NameTablesAndAliases_InTheirOwnCase() {
			string root=FixtureFolder.RepoRoot();
			HashSet<string> hashSetTables=GetTables(root);
			List<string> listProblems=new List<string>();
			int countFiles=0;
			foreach(string folder in Directory.GetDirectories(root)) {
				string name=Path.GetFileName(folder);
				if(name.StartsWith(".") || _arrayFoldersSkipped.Contains(name)) {
					continue;
				}
				foreach(string path in Directory.GetFiles(folder,"*.*",SearchOption.AllDirectories)) {
					string pathRelative=path.Substring(root.Length+1).Replace('\\','/');
					bool isSql=path.EndsWith(".sql",StringComparison.OrdinalIgnoreCase);
					if((!isSql && !path.EndsWith(".cs",StringComparison.OrdinalIgnoreCase)) || Regex.IsMatch(pathRelative,"/(bin|obj)/") || pathRelative=="db/init/new-database.sql") {
						continue;
					}
					countFiles++;
					listProblems.AddRange(Find(File.ReadAllText(path),isSql,hashSetTables).Select(x => pathRelative+x));
				}
			}
			Assert.IsTrue(countFiles>3000,"The program's source was not found: "+countFiles+" files.");
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems),"A database server that tells upper and lower case apart does not find these.");
		}

		[TestMethod]
		public void Find_SeesTablesListsPrefixesAndAliases_AndLeavesCommentsMessagesAndCodeAlone() {
			HashSet<string> hashSetTables=new HashSet<string>(StringComparer.Ordinal) { "patient","cvx","payment","fee","claim" };
			string Problems(string source) {
				return string.Join("; ",Find(source,false,hashSetTables).Select(x => x.Substring(x.IndexOf(' ')+1)));
			}
			Assert.AreEqual("Cvx is cvx",Problems("s=\"SELECT * FROM Cvx WHERE CvxCode='\"+code+\"'\";"));
			Assert.AreEqual("Cvx is cvx",Problems("s=@\"SELECT 1 WHERE 2 IN (\r\n\tSELECT CvxNum from `Cvx`)\";"));
			Assert.AreEqual("Payment is payment",Problems("s=\"SELECT 1 \"\r\n\t+\"FROM patient pt, \"\r\n\t+\"Payment as py\";"));
			Assert.AreEqual("Patient is patient",Problems("s=$\"DELETE FROM Patient WHERE PatNum={patNum}\";"));
			Assert.AreEqual("Patient is patient",Problems("s=\"SELECT patient.PatNum FROM patient ORDER BY Patient.LName\";"));
			Assert.AreEqual("feeClinic is feeclinic",Problems("s=\"LEFT JOIN fee feeclinic ON feeclinic.CodeNum=1 \"; s+=\"AND feeClinic.ClinicNum=2\";"));
			Assert.AreEqual("Lab is lab",Problems("s=\"SELECT Lab.PatNum FROM (SELECT PatNum FROM claim) lab\";"));
			Assert.AreEqual("Patient is patient",Problems("s=\"SELECT 1 FROM (SELECT PatNum FROM claim) as tbl1, Patient \\nWHERE 1=1\";"));
			Assert.AreEqual("Patient is patient",Problems("s+=\"Patient.PatNum = \"+patNum;"));
			Assert.AreEqual("Pay is pay",Problems("from+=\",payment AS pay\"+i; where+=\"AND pay\"+i+\".PatNum=1 AND Pay\"+i+\".PayNum=2\";"));
			Assert.AreEqual("",Problems("//s=\"SELECT * FROM Cvx\";\r\n/* s=\"SELECT * FROM Cvx\"; */ char c='\"'; s=\"SELECT * FROM cvx Cvx WHERE Cvx.CvxNum=1\";"));
			Assert.AreEqual("",Problems("s=\"Claim printed from Claim Edit window. In use by Patient.\"; s=\"Patient.ini\"; Patient.PatNum=1; s=\"SELECT CONCAT(patient.LName) Patient FROM patient\";"));
		}

		///<summary>The tables of a new database, and those the fork's schema steps make.</summary>
		private static HashSet<string> GetTables(string root) {
			HashSet<string> hashSetTables=new HashSet<string>(StringComparer.Ordinal);
			List<string> listPaths=new List<string> { Path.Combine(root,"db","init","new-database.sql") };
			listPaths.AddRange(Directory.GetFiles(Path.Combine(root,"OpenPmsDentalBusiness","Misc","ForkMigrations"),"*.*",SearchOption.AllDirectories)
				.Where(x => x.EndsWith(".sql",StringComparison.OrdinalIgnoreCase)));
			foreach(string path in listPaths) {
				hashSetTables.UnionWith(_regexCreateTable.Matches(File.ReadAllText(path)).Cast<Match>().Select(x => x.Groups[1].Value));
			}
			Assert.IsTrue(hashSetTables.Count>400,"The tables were not found: "+hashSetTables.Count);
			//Otherwise two of them could differ by case alone, and nothing here would hold.
			Assert.AreEqual("",string.Join(", ",hashSetTables.Where(x => x!=x.ToLowerInvariant())),"Every table has a name in lower case.");
			return hashSetTables;
		}

		///<summary>Each wrong name as "(line) Wrong is right".</summary>
		private static List<string> Find(string source,bool isSql,HashSet<string> hashSetTables) {
			List<int> listPositions=new List<int>();
			string text=isSql ? source : GetTexts(source,listPositions);
			List<Tuple<int,string>> listDeclared=new List<Tuple<int,string>>();
			SortedDictionary<int,string> dictProblems=new SortedDictionary<int,string>();
			List<Tuple<int,string>> listParts=new List<Tuple<int,string>>();
			foreach(Match match in Regex.Matches(text,"[^\\0]+")) {
				if(_regexSql.IsMatch(match.Value)) {
					listParts.Add(Tuple.Create(match.Index,match.Value));
				}
			}
			foreach(Tuple<int,string> part in listParts) {
				bool isQuery=_regexQuery.IsMatch(part.Item2);
				foreach(Match match in _regexTable.Matches(part.Item2)) {
					string keyword=match.Groups[1].Value;
					if(keyword!=keyword.ToUpperInvariant() && !isQuery) {
						continue;//A message: "printed from Claim Edit window".
					}
					Group group=match.Groups[2];
					int end=match.Index+match.Length;
					while(!_hashSetKeywords.Contains(group.Value)) {
						listDeclared.Add(Tuple.Create(part.Item1+group.Index,group.Value));
						if(!hashSetTables.Contains(group.Value) && hashSetTables.Contains(group.Value.ToLowerInvariant())) {
							dictProblems[part.Item1+group.Index]=group.Value+" is "+group.Value.ToLowerInvariant();
						}
						if(!Regex.IsMatch(keyword,"^(FROM|JOIN|UPDATE)$",RegexOptions.IgnoreCase)) {
							break;
						}
						Match matchAlias=_regexAlias.Match(part.Item2,end);
						if(matchAlias.Success && !_hashSetKeywords.Contains(matchAlias.Groups[1].Value)) {
							listDeclared.Add(Tuple.Create(part.Item1+matchAlias.Groups[1].Index,matchAlias.Groups[1].Value));
						}
						Match matchNext=_regexNextTable.Match(part.Item2,end);
						if(!matchNext.Success || _hashSetKeywords.Contains(matchNext.Groups[1].Value)) {
							break;
						}
						group=matchNext.Groups[2];
						end=matchNext.Index+matchNext.Length;
					}
				}
				foreach(Group group in _regexTableAfterSelect.Matches(part.Item2).Cast<Match>().Select(x => x.Groups[1])) {
					listDeclared.Add(Tuple.Create(part.Item1+group.Index,group.Value));
					if(!hashSetTables.Contains(group.Value) && hashSetTables.Contains(group.Value.ToLowerInvariant())) {
						dictProblems[part.Item1+group.Index]=group.Value+" is "+group.Value.ToLowerInvariant();
					}
				}
				listDeclared.AddRange(_regexAliasOfSelect.Matches(part.Item2).Cast<Match>().Select(x => x.Groups[1]).Where(x => !_hashSetKeywords.Contains(x.Value))
					.Select(x => Tuple.Create(part.Item1+x.Index,x.Value)));
			}
			foreach(Tuple<int,string> part in listParts) {
				foreach(Match match in _regexPrefix.Matches(part.Item2)) {
					string name=match.Groups[1].Value;
					int index=part.Item1+match.Groups[1].Index;
					if(hashSetTables.Contains(name)) {
						continue;
					}
					List<string> listNear=listDeclared.Where(x => Math.Abs(x.Item1-index)<DISTANCE_NEAR && string.Equals(x.Item2,name,StringComparison.OrdinalIgnoreCase))
						.Select(x => x.Item2).ToList();
					if(listNear.Contains(name)) {
						continue;
					}
					if(hashSetTables.Contains(name.ToLowerInvariant())) {
						dictProblems[index]=name+" is "+name.ToLowerInvariant();
					}
					else if(listNear.Count>0) {
						dictProblems[index]=name+" is "+listNear[0];
					}
				}
			}
			List<string> listNumbered=_regexAliasNumbered.Matches(text).Cast<Match>().Select(x => x.Groups[1].Value).ToList();
			foreach(Tuple<int,string> part in listParts) {
				foreach(Group group in _regexPrefixNumbered.Matches(part.Item2).Cast<Match>().Select(x => x.Groups[1])) {
					string right=listNumbered.Contains(group.Value) ? null : listNumbered.Find(x => string.Equals(x,group.Value,StringComparison.OrdinalIgnoreCase));
					if(right!=null) {
						dictProblems[part.Item1+group.Index]=group.Value+" is "+right;
					}
				}
			}
			return dictProblems.Select(x => "("+(source.Take(isSql ? x.Key : listPositions[x.Key]).Count(y => y=='\n')+1)+") "+x.Value).ToList();
		}

		///<summary>The texts of the source without its comments and code, those of one statement joined; listPositions gets the place of each character in the source.</summary>
		private static string GetTexts(string source,List<int> listPositions) {
			StringBuilder stringBuilder=new StringBuilder();
			void Add(char c,int position) {
				stringBuilder.Append(c);
				listPositions.Add(position);
			}
			int i=0;
			while(i<source.Length) {
				char c=source[i];
				if(string.CompareOrdinal(source,i,"//",0,2)==0) {
					int end=source.IndexOf('\n',i);
					i=end<0 ? source.Length : end;
					continue;
				}
				if(string.CompareOrdinal(source,i,"/*",0,2)==0) {
					int end=source.IndexOf("*/",i+2,StringComparison.Ordinal);
					i=end<0 ? source.Length : end+2;
					continue;
				}
				if(c=='\'') {
					i++;
					while(i<source.Length && source[i]!='\'' && source[i]!='\n') {
						i+=source[i]=='\\' ? 2 : 1;
					}
					i++;
					continue;
				}
				Match match=c=='"' || c=='@' || c=='$' ? _regexStringStart.Match(source,i) : Match.Empty;
				if(!match.Success) {
					char last=stringBuilder.Length==0 ? CHAR_END : stringBuilder[stringBuilder.Length-1];
					if(c==';' || c=='{' || c=='}') {
						if(last!=CHAR_END) {
							Add(CHAR_END,i);
						}
					}
					else if(c!='+' && !char.IsWhiteSpace(c) && last!=CHAR_END && last!=CHAR_HOLE) {
						Add(CHAR_HOLE,i);
					}
					i++;
					continue;
				}
				bool isVerbatim=match.Value.Contains("@");
				bool isInterpolated=match.Value.Contains("$");
				i+=match.Length;
				while(i<source.Length) {
					c=source[i];
					char next=i+1<source.Length ? source[i+1] : '\0';
					if(isInterpolated && c=='{' && next!='{') {
						Add(CHAR_HOLE,i);
						int depth=0;
						do {
							depth+=source[i]=='{' ? 1 : source[i]=='}' ? -1 : 0;
							i++;
						} while(i<source.Length && depth>0);
						continue;
					}
					if((isInterpolated && c=='{') || (isVerbatim && c=='"' && next=='"')) {
						Add(c,i);
						i+=2;
						continue;
					}
					if(!isVerbatim && c=='\\') {
						Add(next=='r' || next=='n' || next=='t' ? ' ' : next,i);
						i+=2;
						continue;
					}
					if(c=='"' || (!isVerbatim && c=='\n')) {
						break;
					}
					Add(c,i);
					i++;
				}
				i++;
			}
			return stringBuilder.ToString();
		}
	}
}

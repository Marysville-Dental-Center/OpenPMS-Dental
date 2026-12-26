// The number of a new row goes into the row's own key: x.Key=Crud.XCrud.Insert(x), and x.Key=Meth.GetLong(...) in X's Insert. EhrLabSpecimens put it into the number of the lab order the specimen
// belongs to, and ChildParentLinks into the number of the adult. Source scan only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class InsertKeyTests {
		private static readonly Regex _regexComment=new Regex(@"^[ \t]*(?:/\*.*?\*/|//[^\n]*)",RegexOptions.Compiled|RegexOptions.Singleline|RegexOptions.Multiline);
		private static readonly Regex _regexCrud=new Regex(@"\b\w+(?:\[\w+\])?\.(?<column>\w+)\s*=\s*(?:OpenPmsDentalBusiness\.)?Crud\.(?<table>\w+)Crud\.Insert(?:NoCache)?\(",RegexOptions.Compiled);
		///<summary>An Insert of one row, up to its closing brace.</summary>
		private static readonly Regex _regexInsert=new Regex(@"\n\t\tpublic static \w+ \w*Insert\w*\((?<table>\w+) (?<row>\w+)[^)]*\)\s*\{(?<body>.*?)\n\t\t\}",RegexOptions.Compiled|RegexOptions.Singleline);

		///<summary>Each table's key, from its Crud class.</summary>
		private static Dictionary<string,string> GetKeys(string root) {
			Dictionary<string,string> dictKeys=new Dictionary<string,string>();
			foreach(string path in Directory.GetFiles(Path.Combine(root,"OpenPmsDentalBusiness","Crud"),"*Crud.cs",SearchOption.AllDirectories)) {
				Match match=Regex.Match(File.ReadAllText(path),@"\w+\.(\w+)\s*=\s*Db\.NonQ\(");
				if(match.Success) {
					dictKeys[Path.GetFileName(path).Replace("Crud.cs","")]=match.Groups[1].Value;
				}
			}
			return dictKeys;
		}

		///<summary>The places where the number of a new row goes into another column than its key; countChecked: the places looked at.</summary>
		private static List<string> GetProblems(string text,Dictionary<string,string> dictKeys,ref int countChecked) {
			List<string> listProblems=new List<string>();
			text=_regexComment.Replace(text.Replace("\r",""),"");
			List<(string table,string column,string line)> listPlaces=_regexCrud.Matches(text).Select(x => (x.Groups["table"].Value,x.Groups["column"].Value,x.Value)).ToList();
			foreach(Match match in _regexInsert.Matches(text)) {
				listPlaces.AddRange(Regex.Matches(match.Groups["body"].Value,@"\b"+match.Groups["row"].Value+@"\.(\w+)\s*=\s*Meth\.GetLong\(").Select(x => (match.Groups["table"].Value,x.Groups[1].Value,x.Value)));
			}
			foreach((string table,string column,string line) in listPlaces) {
				if(!dictKeys.TryGetValue(table,out string key)) {
					continue;
				}
				countChecked++;
				if(column!=key) {
					listProblems.Add(line+": the key of "+table+" is "+key);
				}
			}
			return listProblems;
		}

		[TestMethod]
		public void TheNumberOfANewRow_GoesIntoItsKey() {
			string root=FixtureFolder.RepoRoot();
			Dictionary<string,string> dictKeys=GetKeys(root);
			Assert.IsTrue(dictKeys.Count>400,"The keys are read from the Crud classes: "+dictKeys.Count);
			List<string> listProblems=new List<string>();
			int countChecked=0;
			foreach(string path in Directory.GetFiles(Path.Combine(root,"OpenPmsDentalBusiness","Data Interface"),"*.cs",SearchOption.AllDirectories)) {
				string name=Path.GetFileName(path);
				foreach(string problem in GetProblems(File.ReadAllText(path),dictKeys,ref countChecked)) {
					if(name=="GroupPermissions.cs" && problem.StartsWith("groupPermission.GroupPermNum=Crud.ForkGroupPermissionCrud.",StringComparison.Ordinal)) {
						continue;//a permission of the program's own, kept in its own table and handed out as a GroupPermission
					}
					listProblems.Add(name+": "+problem);
				}
			}
			Assert.IsTrue(countChecked>300,"The scan finds the places: "+countChecked);
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
		}

		[TestMethod]
		public void TheScan_FindsTheFault() {
			Dictionary<string,string> dictKeys=new Dictionary<string,string> { { "EhrLabSpecimen","EhrLabSpecimenNum" },{ "ChildParentLink","ChildParentLinkNum" } };
			int countChecked=0;
			foreach(string column in new[] { "EhrLabNum","EhrLabSpecimenNum" }) {
				Assert.AreEqual(column=="EhrLabNum" ? 1 : 0,GetProblems("\t\t\tehrLabSpecimen."+column+"=Crud.EhrLabSpecimenCrud.Insert(ehrLabSpecimen);\r\n",dictKeys,ref countChecked).Count,column);
			}
			foreach(string column in new[] { "ChildParentNum","ChildParentLinkNum" }) {
				string text="\r\n\t\tpublic static long Insert(ChildParentLink childParentLink){\r\n\t\t\tif(true){\r\n\t\t\t\tchildParentLink."+column+"=Meth.GetLong(MethodBase.GetCurrentMethod(),childParentLink);\r\n"
					+"\t\t\t}\r\n\t\t}\r\n";
				Assert.AreEqual(column=="ChildParentNum" ? 1 : 0,GetProblems(text,dictKeys,ref countChecked).Count,column);
				Assert.AreEqual(0,GetProblems("\t\t/*"+text+"\t\t*/\r\n",dictKeys,ref countChecked).Count,"A comment.");
			}
			Assert.AreEqual(4,countChecked);
		}
	}
}

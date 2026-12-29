// What no source of the program may have: the name of somebody's server in a path, a search text that goes into a query as it was typed, and another window's text for the audit trail.
// Source scan only: no database, no build output.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class SourceTextTests {
		///<summary>Not shipped, or not the program's own source.</summary>
		private static readonly string[] _arrayFoldersSkipped=new[] { "docs","tests","site","third-party","packages","UnitTests","UnitTestsCore","PluginExample","xCrudGenerator" };
		///<summary>A text that begins with two backslashes and a name, verbatim or not; two hexadecimal digits after \\x are a byte.</summary>
		private static readonly Regex _regexServer=new Regex(@"@""\\\\(?!x[0-9A-Fa-f]{2}\\)[A-Za-z][\w.-]*\\|(?<!@)""\\\\\\\\[A-Za-z][\w.-]*\\\\");
		///<summary>LIKE '%"+text.ToUpper()+"%': the program's own search texts go through POut.</summary>
		private static readonly Regex _regexSearch=new Regex(@"LIKE '%""\s*\+\s*(?!POut\b)\w+\.\w+\(\)");

		[TestMethod]
		public void NoSource_NamesAServer_OrSearchesForATextAsTyped() {
			string root=FixtureFolder.RepoRoot();
			List<string> listProblems=new List<string>();
			int countFiles=0;
			foreach(string folder in Directory.GetDirectories(root).Where(x => !Path.GetFileName(x).StartsWith(".") && !_arrayFoldersSkipped.Contains(Path.GetFileName(x)))) {
				foreach(string path in Directory.EnumerateFiles(folder,"*.cs",SearchOption.AllDirectories).Where(x => !Regex.IsMatch(x,@"[\\/](obj|bin)[\\/]"))) {
					countFiles++;
					string[] arrayLines=File.ReadAllLines(path);
					for(int i=0;i<arrayLines.Length;i++) {
						if(!arrayLines[i].TrimStart().StartsWith("//",StringComparison.Ordinal) && IsProblem(arrayLines[i])) {
							listProblems.Add(Path.GetFileName(path)+" ("+(i+1)+")");
						}
					}
				}
			}
			Assert.IsTrue(countFiles>3000,"The program's source was not found: "+countFiles+" files.");
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
		}

		[TestMethod]
		public void IsProblem_SeesBoth_AndLeavesTheRestAlone() {
			Assert.IsTrue(IsProblem("path=@\"\\\\server.example\\share\\a.txt\";"));
			Assert.IsTrue(IsProblem("path=\"\\\\\\\\server\\\\share\";"));
			Assert.IsFalse(IsProblem("path=@\"\\\\\"+server+@\"\\share\";"));
			Assert.IsFalse(IsProblem("text=@\"\\xEF\\xBF\";"));
			Assert.IsTrue(IsProblem("+\"WHERE Name LIKE '%\"+name.ToUpper()+\"%'\";"));
			Assert.IsFalse(IsProblem("+\"WHERE Name LIKE '%\"+POut.String(name.ToUpper())+\"%'\";"));
		}

		///<summary>A window made from another one's copy also copied its line for the audit trail: a text that names what was printed belongs to one window.</summary>
		[TestMethod]
		public void WhatThePrintingLineSays_BelongsToOneWindow() {
			string folder=Path.Combine(FixtureFolder.RepoRoot(),"OpenPmsDental");
			var listPrints=Directory.EnumerateFiles(folder,"*.cs",SearchOption.AllDirectories).Where(x => !Regex.IsMatch(x,@"[\\/](obj|bin)[\\/]"))
				.SelectMany(x => Regex.Matches(File.ReadAllText(x),@"(?:TryPrintOrDebug\w+\(\s*\w+,\s*Lan\.g\(this,|SetPrinter\(\w+,[^,]+,[^,]+,)""([^""]*printed)""").Select(y => new { File=Path.GetFileName(x),Text=y.Groups[1].Value })).ToList();
			Assert.IsTrue(listPrints.Count>30,"The windows that print were not found: "+listPrints.Count);
			Assert.AreEqual("",string.Join(Environment.NewLine,listPrints.GroupBy(x => x.Text).Where(x => x.Select(y => y.File).Distinct().Count()>1).Select(x => x.Key+": "+string.Join(", ",x.Select(y => y.File).Distinct()))));
			foreach((string file,string text) in new[] { ("FormPayPlanCredits.cs","Payment plan credits printed"),("FormRpInsPayPlansPastDue.cs","Past due insurance payment plans report printed"),
				("ControlTreat.cs","Treatment plan printed") })
			{
				Assert.IsTrue(listPrints.Any(x => x.File==file && x.Text==text),file+": "+string.Join(", ",listPrints.Where(x => x.File==file).Select(x => x.Text)));
			}
		}

		private static bool IsProblem(string line) {
			return _regexServer.IsMatch(line) || _regexSearch.IsMatch(line);
		}
	}
}

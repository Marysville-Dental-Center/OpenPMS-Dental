// A user's stored password hash goes to the database and to the OpenPMS API's own save of it, never into a text that a window shows, copies or sends.
// Source scan only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class PasswordHashOutputTests {
		private static readonly string[] _arrayFolders=new[] { "OpenPmsDental","WpfControlsOD","CentralManager" };
		///<summary>Text written, joined or shown with a password hash in it.</summary>
		private static readonly Regex _regexOutput=new Regex(@"(?:Write\w*|Append\w*|Show|SetText|SetClipboard)\([^;\r\n]*\bPasswordHash\b|\.Text\s*\+?=[^;\r\n]*\bPasswordHash\b");

		[TestMethod]
		public void NoWindow_WritesAPasswordHashIntoAText() {
			Assert.IsTrue(_regexOutput.IsMatch("xmlWriter.WriteString(Security.CurUser.PasswordHash);"));
			Assert.IsFalse(_regexOutput.IsMatch("if(string.IsNullOrEmpty(userod.PasswordHash)) {"));
			string root=FixtureFolder.RepoRoot();
			List<string> listProblems=new List<string>();
			int countFiles=0;
			foreach(string folder in _arrayFolders) {
				foreach(string path in Directory.GetFiles(Path.Combine(root,folder),"*.cs",SearchOption.AllDirectories)) {
					string pathRelative=path.Substring(root.Length+1).Replace('\\','/');
					if(pathRelative.Contains("/obj/") || pathRelative.Contains("/bin/")) {
						continue;
					}
					countFiles++;
					listProblems.AddRange(_regexOutput.Matches(File.ReadAllText(path)).Cast<Match>().Select(x => pathRelative+": "+x.Value));
				}
			}
			Assert.IsTrue(countFiles>1000,"The windows' files were not found: "+countFiles);
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
		}
	}
}

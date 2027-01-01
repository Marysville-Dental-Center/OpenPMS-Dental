// WIKI-REMOVE (docs/specs/wiki-removal.md): the wiki left the program, and its code too. No file of it comes back, nothing asks for what it stored, and a link to a page is text. Read from the source,
// without a window and a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class WikiGoneTests {
		private static readonly Regex _regexComment=new Regex(@"^\s*//[^\n]*$|^\s*/\*.*?\*/",RegexOptions.Multiline|RegexOptions.Singleline);

		///<summary>Every source file of the program but the steps of old versions, without its comments.</summary>
		private static IEnumerable<(string name,string text)> ReadProgram() {
			string root=FixtureFolder.RepoRoot();
			string separator=Path.DirectorySeparatorChar.ToString();
			return new[] { "OpenPmsDental","WpfControlsOD","OpenPmsDentalBusiness","CentralManager","CodeBase" }.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))
				.Where(x => !x.Contains(separator+"obj"+separator) && !x.Contains(separator+"bin"+separator)).Select(x => (Path.GetFileName(x),x))
				.Where(x => !x.Item1.StartsWith("ConvertDatabases",StringComparison.Ordinal)).Select(x => (x.Item1,_regexComment.Replace(File.ReadAllText(x.Item2),"")));
		}

		///<summary>FrmWikiTableHeaders is the e-mail editor's: the headings of a table.</summary>
		[TestMethod]
		public void NoFileOfTheWiki_AndNothingReadsItsTables() {
			List<string> listFound=new List<string>();
			int count=0;
			foreach((string name,string text) in ReadProgram()) {
				count++;
				if(name.Contains("Wiki",StringComparison.Ordinal) && !name.StartsWith("FrmWikiTableHeaders",StringComparison.Ordinal)) {
					listFound.Add(name);
				}
				listFound.AddRange(Regex.Matches(text,@"(?i)\b(?:FROM|INTO|UPDATE|JOIN|TABLE)\s+`?wiki\w*|\bInvalidType\.Wiki\b").Select(x => name+": "+x.Value));
			}
			Assert.IsTrue(count>2000,"The program's files were not found: "+count);
			Assert.AreEqual("",string.Join(Environment.NewLine,listFound),"The wiki is no longer in the program.");
		}

		///<summary>[[Page]] in a task, a commlog or a note is text: the menus offer no link for it.</summary>
		[TestMethod]
		public void ALinkToAPage_IsTextInTheMenus() {
			List<(string name,string text)> listMenus=ReadProgram().Where(x => x.name=="PopupHelper.cs" || x.name=="PopupHelper2.cs").ToList();
			Assert.AreEqual(2,listMenus.Count);
			foreach((string name,string text) in listMenus) {
				Assert.IsFalse(text.Contains(@"\[\[",StringComparison.Ordinal) || text.Contains("Wiki",StringComparison.Ordinal),name);
				StringAssert.Contains(text,"GetURLsFromText",name);
			}
		}
	}
}

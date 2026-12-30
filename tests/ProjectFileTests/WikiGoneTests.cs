// WIKI-REMOVE (docs/specs/wiki-removal.md): the wiki left the program. No way leads to its windows, and nothing asks for what it stored; the pages and lists stay in the database as they are. Read from the
// source, without a window and a database. When the wiki's own files are deleted, this test goes with them.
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
		///<summary>A window of the wiki. FrmWikiTableHeaders is the e-mail editor's too.</summary>
		private static readonly Regex _regexWindow=new Regex(@"\b(?:new\s+|EnumFormName\.)((?:Form|Frm)Wiki(?!TableHeaders)\w*)");
		///<summary>What reads or writes the wiki's tables.</summary>
		private static readonly Regex _regexData=new Regex(@"\b(?:WikiPages|WikiPageHists|WikiLists|WikiListHists|WikiListHeaderWidths|WikiPageCrud|WikiPageHistCrud|WikiListHistCrud|WikiListHeaderWidthCrud)\.\w+|\bInvalidType\.Wiki\b");
		///<summary>They write the text of e-mails too, and ask for the wiki's only without isEmail; and a constant.</summary>
		private static readonly string[] _arrayOfTexts={ "MarkupEdit.cs","MarkupL.cs","StoredFiles.cs","DbHelper.cs" };

		///<summary>Every source file of the program but the wiki's own and the steps of old versions, without its comments.</summary>
		private static IEnumerable<(string name,string text)> ReadOthers() {
			string root=FixtureFolder.RepoRoot();
			string separator=Path.DirectorySeparatorChar.ToString();
			return new[] { "OpenPmsDental","WpfControlsOD","OpenPmsDentalBusiness","CentralManager" }.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))
				.Where(x => !x.Contains(separator+"obj"+separator) && !x.Contains(separator+"bin"+separator)).Select(x => (Path.GetFileName(x),x))
				.Where(x => !x.Item1.Contains("Wiki",StringComparison.Ordinal) && !x.Item1.StartsWith("ConvertDatabases",StringComparison.Ordinal))
				.Select(x => (x.Item1,_regexComment.Replace(File.ReadAllText(x.Item2),"")));
		}

		[TestMethod]
		public void NoOtherFile_OpensAWindowOfTheWiki_OrAsksForItsData() {
			List<string> listFound=new List<string>();
			int count=0;
			foreach((string name,string text) in ReadOthers()) {
				count++;
				listFound.AddRange(_regexWindow.Matches(text).Select(x => name+": "+x.Value));
				if(!_arrayOfTexts.Contains(name)) {
					listFound.AddRange(_regexData.Matches(text).Select(x => name+": "+x.Value));
				}
			}
			Assert.IsTrue(count>2000,"The program's files were not found: "+count);
			Assert.AreEqual("",string.Join(Environment.NewLine,listFound),"The wiki is no longer in the program.");
		}

		///<summary>The text of e-mails and of the wiki has one translator: without isEmail it asks for pages and their pictures.</summary>
		[TestMethod]
		public void TheTextOfAnEMail_IsTranslatedAndCheckedAsOne() {
			List<string> listFound=new List<string>();
			int count=0;
			foreach((string name,string text) in ReadOthers().Where(x => x.name!="MarkupEdit.cs" && x.name!="MarkupL.cs")) {
				foreach(Match match in Regex.Matches(text,@"\b(?:TranslateToXhtml|ValidateMarkup|GetImageFolders)\([^;]*;")) {
					count++;
					if(!match.Value.Contains("isEmail:true",StringComparison.Ordinal) && !Regex.IsMatch(match.Value,@",(?:true|false),false,true\)")) {//by name, or in its place
						listFound.Add(name+": "+match.Value);
					}
				}
			}
			Assert.IsTrue(count>=8,"The calls were not found: "+count);
			Assert.AreEqual("",string.Join(Environment.NewLine,listFound));
		}

		///<summary>[[Page]] in a task, a commlog or a note is text: the menus offer no link for it.</summary>
		[TestMethod]
		public void ALinkToAPage_IsTextInTheMenus() {
			foreach((string name,string text) in ReadOthers().Where(x => x.name=="PopupHelper.cs" || x.name=="PopupHelper2.cs")) {
				Assert.IsFalse(text.Contains(@"\[\[",StringComparison.Ordinal) || text.Contains("Wiki",StringComparison.Ordinal),name);
				StringAssert.Contains(text,"GetURLsFromText",name);
			}
		}
	}
}

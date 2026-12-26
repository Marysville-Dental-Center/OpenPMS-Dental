// Each menu path "Setup > ..." in the how-to guides (docs/how-to) names menu items that exist: the Setup menu as FormOpenDentalMenus lays it out,
// and Setup > Preferences' pages as FormPreferences lists them. A path is checked until it reaches an item that opens a window; what follows
// is inside that window (a tab, a button, a list entry) and is not checked. A guide that sent staff to Setup > Email > Email Addresses (the
// menu is Setup > Manage > E-mail) fails here. SETUP-MENU (docs/specs/setup-menu.md): the same for the texts of the program itself, however they part
// the names ("Setup, ", "Setup | ", "Setup > "). It reads source and documents only: no build, database or window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NoHqTests {
	[TestClass]
	public class DocsMenuPathTests {
		///<summary>Menus that were removed and that a guide may name only as history ("These were in Setup > OpenPMS API > ... in 0.2").</summary>
		private static readonly string[] _arrayRemovedMenus=new string[] { "OpenPMS API" };
		private const string SEGMENT=@"(?:\*\*[^*\n]+?\*\*|Forms and Notes|Users and Security|[A-Za-z][\w'/&-]*(?:(?: / | - | )[A-Z][\w'/&-]*)*)";
		///<summary>"Setup" (plain or bold) followed by " > segment" at least once; not a Setup that is itself a later segment of a path.</summary>
		private static readonly Regex _regexPath=new Regex(@"(?<!> ?\**)(?:\*\*Setup\*\*|\*\*Setup|\bSetup)((?: ?> ?"+SEGMENT+")+)");

		///<summary>A menu: its items by text. An item is null when it opens a window instead of a submenu.</summary>
		private class MenuNode {
			public Dictionary<string,MenuNode> DictItems=new Dictionary<string,MenuNode>(StringComparer.Ordinal);
		}

		[TestMethod]
		public void MenuTree_IsReadFromTheSource() {
			MenuNode menuNodeSetup=ReadSetupMenu();
			Assert.IsNull(menuNodeSetup.DictItems["Manage"].DictItems["E-mail"]);
			Assert.IsTrue(menuNodeSetup.DictItems["Family / Insurance"].DictItems.ContainsKey("Payer IDs"));
			Assert.IsTrue(menuNodeSetup.DictItems["Advanced Setup"].DictItems.ContainsKey("Scheduled Processes"));
			Assert.IsTrue(menuNodeSetup.DictItems["Users and Security"].DictItems.ContainsKey("Security"));
			Assert.IsTrue(menuNodeSetup.DictItems["Forms and Notes"].DictItems.ContainsKey("eForms"));
			Assert.IsTrue(menuNodeSetup.DictItems.Count<=15,"A new entry goes into a submenu (ui-organization.md, U2): "+string.Join(", ",menuNodeSetup.DictItems.Keys));
			Assert.IsTrue(menuNodeSetup.DictItems.ContainsKey("CRM"));
			Assert.IsTrue(menuNodeSetup.DictItems["Preferences"].DictItems["Main Window - General"].DictItems.ContainsKey("Miscellaneous"));
			Assert.IsTrue(menuNodeSetup.DictItems["Preferences"].DictItems.ContainsKey("Family - General"));
			Assert.IsFalse(menuNodeSetup.DictItems.ContainsKey("Update Setup"),"Update Setup is Help > Update > Setup.");
		}

		[TestMethod]
		public void PathRule_ReadsPathsInTextAndChecksThem() {
			CollectionAssert.AreEqual(new[] { "Manage","E-mail" },
				GetPaths("1. **Setup** > **Manage** > **E-mail** (the Email Addresses window), then **Add**.").Single());
			CollectionAssert.AreEqual(new[] { "Family / Insurance","Payer IDs" },GetPaths("**Setup > Family / Insurance > Payer IDs** opens it").Single());
			CollectionAssert.AreEqual(new[] { "Preferences","Main Window - General","Miscellaneous" },
				GetPaths("alerts (Setup > Preferences > Main Window - General > Miscellaneous, \"Check alert interval\").").Single());
			CollectionAssert.AreEqual(new[] { "Forms and Notes","eForms" },GetPaths("In **Setup > Forms and Notes > eForms** and in Setup, press").Single());
			CollectionAssert.AreEqual(new[] { "Definitions" },GetPaths("Setup > Definitions and the list").Single());
			Assert.AreEqual(0,GetPaths("In **Help > Update** > **Setup** (Update Setup), set").Count);
			MenuNode menuNodeSetup=ReadSetupMenu();
			Assert.AreEqual("",CheckPath(menuNodeSetup,new[] { "Manage","E-mail" }));
			Assert.AreEqual("",CheckPath(menuNodeSetup,new[] { "Program Links","Gmail API" }),"A window's own parts are not checked.");
			Assert.AreEqual("",CheckPath(menuNodeSetup,new[] { "OpenPMS API","Practice settings" }),"A removed menu, named as history.");
			Assert.AreNotEqual("",CheckPath(menuNodeSetup,new[] { "Email","Email Addresses" }));
			Assert.AreNotEqual("",CheckPath(menuNodeSetup,new[] { "Family/Insurance","Payer IDs" }));
			Assert.AreNotEqual("",CheckPath(menuNodeSetup,new[] { "Preferences","Chart - Procedures" }));
			Assert.AreNotEqual("",CheckPath(menuNodeSetup,new[] { "Account","Payments" }));
		}

		[TestMethod]
		public void HowTo_SetupMenuPaths_Exist() {
			MenuNode menuNodeSetup=ReadSetupMenu();
			string pathRoot=RemovedAssembliesTests.GetRepositoryRoot();
			List<string> listFiles=Directory.GetFiles(Path.Combine(pathRoot,"docs","how-to"),"*.md").OrderBy(x => x,StringComparer.Ordinal).ToList();
			Assert.IsTrue(listFiles.Count>10,"Expected the how-to guides, found "+listFiles.Count+".");
			List<string> listProblems=new List<string>();
			int countPaths=0;
			foreach(string path in listFiles) {
				string[] arrayLines=File.ReadAllLines(path);
				for(int i=0;i<arrayLines.Length;i++) {
					foreach(string[] arrayParts in GetPaths(arrayLines[i])) {
						countPaths++;
						string problem=CheckPath(menuNodeSetup,arrayParts);
						if(problem!="") {
							listProblems.Add(Path.GetFileName(path)+":"+(i+1)+": Setup > "+string.Join(" > ",arrayParts)+": "+problem);
						}
					}
				}
			}
			Assert.IsTrue(countPaths>30,"Expected the guides' Setup paths, found "+countPaths+".");
			Assert.AreEqual(0,listProblems.Count,"Menu paths in docs/how-to that the program does not have:\r\n"+string.Join("\r\n",listProblems));
		}

		///<summary>What follows "Setup, " where it is the button or window of another part of the program, not the menu.</summary>
		private static readonly string[] _arrayOtherSetups=new string[] {
			"Export Now",//the wiki's Setup button
			"Jobs",//Workflow Setup's tab, a column of the Alerts window
		};
		private static readonly Regex _regexTextPath=new Regex(@"(?<![\w/])(?<![>|] )(?<!Advanced )Setup(?: ?(?:->|[>|]) ?|, )(?=[A-Z]|eForms)");
		private static readonly Regex _regexTextJoin=new Regex(@"""[ \t]*(?:\r?\n[ \t]*\+|\+[ \t]*\r?\n)[ \t]*""");
		private static readonly Regex _regexTextNext=new Regex(@"^(?: ?(?:->|[>|]) ?|, )(?=[A-Z]|eForms)");

		[TestMethod]
		public void TextRule_ReadsPathsHoweverTheyAreParted() {
			MenuNode menuNodeSetup=ReadSetupMenu();
			Assert.AreEqual("",CheckText(menuNodeSetup,"MsgBox.Show(\"Go to Setup | Preferences | Chart - General | Procedures.\");"));
			Assert.AreEqual("",CheckText(menuNodeSetup,"\"In Setup, Definitions, Image Categories, a category\""));
			Assert.AreEqual("",CheckText(menuNodeSetup,"\"in Setup > Manage, or\""));
			Assert.AreEqual("",CheckText(menuNodeSetup,"\"(Setup, Advanced Setup, Data Paths).\""));
			Assert.AreNotEqual("",CheckText(menuNodeSetup,"\"(Setup, Data Paths).\""));
			Assert.AreEqual("",CheckText(menuNodeSetup,"\"Accounting > Setup > QuickBooks Online\""));
			Assert.AreEqual("",CheckText(menuNodeSetup,"x=1;//Setup > Miscellaneous, as it was"),"not a text of the program");
			Assert.AreNotEqual("",CheckText(menuNodeSetup,"\"go to Setup > Miscellaneous.\""));
			Assert.AreNotEqual("",CheckText(menuNodeSetup,"\"In Setup, Security, give each one\""));
			Assert.AreNotEqual("",CheckText(menuNodeSetup,"\"Setup | Preferences | Chart - Procedures.\""));
			Assert.AreNotEqual("",CheckText(menuNodeSetup,"\"Further changes: Setup -> Images -> Imaging Quality\""));
			Assert.AreNotEqual("",CheckText(menuNodeSetup,"\"set in Setup->Tasks.\""));
			Assert.AreEqual("",CheckText(menuNodeSetup,"\"Setup -> Advanced Setup -> Show Features, or\""));
			string[] arrayLines=ReadLines("x=1;\r\ny=\"in Setup > \"\r\n\t+\"Family/Insurance > Clearinghouses.\";\r\nz=2;");
			Assert.AreEqual(4,arrayLines.Length,"A line keeps its number.");
			Assert.AreNotEqual("",CheckText(menuNodeSetup,arrayLines[1]),"A text written over two lines is read as one.");
			arrayLines=ReadLines("y=\"in Setup > Family / \"+\r\n\t\"Insurance > Clearinghouses.\";");
			Assert.AreEqual("",CheckText(menuNodeSetup,arrayLines[0]));
		}

		[TestMethod]
		public void ProgramTexts_SetupMenuPaths_Exist() {
			MenuNode menuNodeSetup=ReadSetupMenu();
			string pathRoot=RemovedAssembliesTests.GetRepositoryRoot();
			List<string> listProblems=new List<string>();
			int countPaths=0;
			foreach(string project in new[] { "OpenPmsDental","OpenPmsDentalBusiness","WpfControlsOD","ImagingCapture" }) {
				foreach(string path in Directory.EnumerateFiles(Path.Combine(pathRoot,project),"*.cs",SearchOption.AllDirectories)) {
					string pathRelative=Path.GetRelativePath(pathRoot,path).Replace('\\','/');
					if(Regex.IsMatch(pathRelative,"/(bin|obj|Generated)/")) {
						continue;
					}
					string[] arrayLines=ReadLines(File.ReadAllText(path));
					for(int i=0;i<arrayLines.Length;i++) {
						if(!_regexTextPath.IsMatch(arrayLines[i])) {
							continue;
						}
						countPaths++;
						string problem=CheckText(menuNodeSetup,arrayLines[i]);
						if(problem!="") {
							listProblems.Add(pathRelative+":"+(i+1)+": "+problem);
						}
					}
				}
			}
			Assert.IsTrue(countPaths>100,"Expected the program's texts with a Setup path, found "+countPaths+".");
			Assert.AreEqual(0,listProblems.Count,"Texts of the program that name a menu path it does not have:\r\n"+string.Join("\r\n",listProblems));
		}

		///<summary>The lines of the source; a text written over several lines ("..." + "...") is whole on its first line, the others are empty.</summary>
		private static string[] ReadLines(string source) {
			List<string> listLines=new List<string>();
			foreach(string line in _regexTextJoin.Replace(source,"\u0001").Split('\n')) {
				listLines.Add(line.Replace("\u0001",""));
				listLines.AddRange(Enumerable.Repeat("",line.Count(x => x=='\u0001')));
			}
			return listLines.ToArray();
		}

		///<summary>"" when each Setup path in the line's string literals exists, else what is missing. Comments are not checked.</summary>
		private static string CheckText(MenuNode menuNodeSetup,string line) {
			foreach(Match match in _regexTextPath.Matches(line)) {
				if(line.Substring(0,match.Index).Replace("\\\"","").Count(x => x=='"')%2==0) {
					continue;//not inside a string literal
				}
				string rest=line.Substring(match.Index+match.Length);
				if(_arrayOtherSetups.Any(x => rest.StartsWith(x,StringComparison.Ordinal))) {
					continue;
				}
				MenuNode menuNode=menuNodeSetup;
				string pathSoFar="Setup";
				while(menuNode!=null) {
					string item=menuNode.DictItems.Keys.Where(x => rest.StartsWith(x,StringComparison.Ordinal)).OrderByDescending(x => x.Length).FirstOrDefault();
					if(item==null) {
						return "nothing in "+pathSoFar+" is named as in '"+rest.Substring(0,Math.Min(40,rest.Length)).Trim()+"'";
					}
					pathSoFar+=" > "+item;
					menuNode=menuNode.DictItems[item];
					rest=rest.Substring(item.Length);
					Match matchNext=_regexTextNext.Match(rest);
					if(!matchNext.Success) {
						break;
					}
					rest=rest.Substring(matchNext.Length);
				}
			}
			return "";
		}

		///<summary>The segments after "Setup" of each path in the line, without bold and a closing full stop.</summary>
		private static List<string[]> GetPaths(string line) {
			List<string[]> listPaths=new List<string[]>();
			foreach(Match match in _regexPath.Matches(line)) {
				string[] arrayParts=Regex.Split(match.Groups[1].Value," ?> ?").Skip(1)
					.Select(x => x.Trim().Trim('*').Trim().TrimEnd('.')).Where(x => x!="").ToArray();
				if(arrayParts.Length>0) {
					listPaths.Add(arrayParts);
				}
			}
			return listPaths;
		}

		///<summary>"" when the path's menu items exist (up to the first one that opens a window), else what is missing.</summary>
		private static string CheckPath(MenuNode menuNodeSetup,string[] arrayParts) {
			if(_arrayRemovedMenus.Contains(arrayParts[0],StringComparer.Ordinal)) {
				return "";
			}
			MenuNode menuNode=menuNodeSetup;
			string pathSoFar="Setup";
			foreach(string part in arrayParts) {
				if(menuNode==null) {
					return "";
				}
				if(!menuNode.DictItems.TryGetValue(part,out MenuNode menuNodeNext)) {
					return "no '"+part+"' in "+pathSoFar+" (it has: "+string.Join(", ",menuNode.DictItems.Keys)+")";
				}
				pathSoFar+=" > "+part;
				menuNode=menuNodeNext;
			}
			return "";
		}

		///<summary>The Setup menu from FormOpenDentalMenus' layout methods, with Preferences' pages from FormPreferences as its submenu.</summary>
		private static MenuNode ReadSetupMenu() {
			string pathRoot=RemovedAssembliesTests.GetRepositoryRoot();
			string sourceMenus=File.ReadAllText(Path.Combine(pathRoot,"OpenPmsDental","Main Modules","FormOpenDentalMenus.cs"));
			Dictionary<string,Match> dictMethods=new Dictionary<string,Match>(StringComparer.Ordinal);
			foreach(Match match in Regex.Matches(sourceMenus,@"private void (Layout\w+)\(MenuItemOD (\w+)\)\s*\{(.*?)\n\t\t\}",RegexOptions.Singleline)) {
				dictMethods[match.Groups[1].Value]=match;
			}
			Assert.IsTrue(dictMethods.ContainsKey("LayoutMenuSetup"),"LayoutMenuSetup is read.");
			MenuNode menuNodeSetup=ReadMenu(dictMethods,"LayoutMenuSetup");
			MenuNode menuNodePreferences=new MenuNode();
			MenuNode menuNodePage=null;
			string sourcePreferences=File.ReadAllText(Path.Combine(pathRoot,"OpenPmsDental","Forms","FormPreferences.cs"));
			foreach(Match match in Regex.Matches(sourcePreferences,@"(treeNodeParent|treeNodeChild)=new TreeNode\(""([^""]+)""\)")) {
				if(match.Groups[1].Value=="treeNodeParent") {
					menuNodePage=new MenuNode();
					menuNodePreferences.DictItems[match.Groups[2].Value]=menuNodePage;
				}
				else {
					menuNodePage.DictItems[match.Groups[2].Value]=null;
				}
			}
			Assert.IsTrue(menuNodeSetup.DictItems.ContainsKey("Preferences"));
			menuNodeSetup.DictItems["Preferences"]=menuNodePreferences;
			return menuNodeSetup;
		}

		///<summary>The items one layout method adds to its menu: Add("text",...) and Add(variable) of a new MenuItemOD("text"), whose submenu is the
		///layout method called with that variable. Comment lines are skipped.</summary>
		private static MenuNode ReadMenu(Dictionary<string,Match> dictMethods,string method) {
			Match matchMethod=dictMethods[method];
			string param=matchMethod.Groups[2].Value;
			Dictionary<string,string> dictVarText=new Dictionary<string,string>(StringComparer.Ordinal);
			Dictionary<string,string> dictVarMethod=new Dictionary<string,string>(StringComparer.Ordinal);
			List<KeyValuePair<string,string>> listItems=new List<KeyValuePair<string,string>>();//text, variable ("" for Add("text",...))
			foreach(string lineRaw in matchMethod.Groups[3].Value.Split('\n')) {
				string line=lineRaw.Trim();
				if(line.StartsWith("//",StringComparison.Ordinal)) {
					continue;
				}
				Match match=Regex.Match(line,@"(\w+)\s*=\s*new MenuItemOD\(""([^""]+)""");
				if(match.Success) {
					dictVarText[match.Groups[1].Value]=match.Groups[2].Value.Replace("&","");
				}
				match=Regex.Match(line,@"(Layout\w+)\((\w+)\)");
				if(match.Success && dictMethods.ContainsKey(match.Groups[1].Value)) {
					dictVarMethod[match.Groups[2].Value]=match.Groups[1].Value;
				}
				match=Regex.Match(line,@"\b"+param+@"\.Add\(""([^""]+)""");
				if(match.Success) {
					listItems.Add(new KeyValuePair<string,string>(match.Groups[1].Value.Replace("&",""),""));
				}
				match=Regex.Match(line,@"\b"+param+@"\.Add\((\w+)\)");
				if(match.Success && dictVarText.ContainsKey(match.Groups[1].Value)) {
					listItems.Add(new KeyValuePair<string,string>(dictVarText[match.Groups[1].Value],match.Groups[1].Value));
				}
			}
			MenuNode menuNode=new MenuNode();
			foreach(KeyValuePair<string,string> item in listItems) {
				menuNode.DictItems[item.Key]=dictVarMethod.ContainsKey(item.Value) ? ReadMenu(dictMethods,dictVarMethod[item.Value]) : null;
			}
			return menuNode;
		}
	}
}

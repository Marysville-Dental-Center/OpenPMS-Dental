// UI-ORG-1 (docs/specs/ui-organization.md, section 6.2): the program's entry points against the menus and toolbars, as phone-places.tsv is for click to
// call. entry-points.tsv lists every element the program adds (feature, part, kind, path, what it opens, when it is shown, the design, the source);
// od-elements.tsv freezes Open Dental's own elements of the main menu, the main toolbar, the module bar and the Manage module's Daily group, in their
// order. Read from the source as the code lays them out (ToolBarSources), with no window and no database:
// - an element of those places in neither list fails (an unlisted program element), and so does an Open Dental element that moved, was renamed, was
//   reordered or is gone (U11);
// - a feature with two daily homes, two setup homes or two shortcuts (but for an exception the owner made) fails (U1, U5), and so do more than three
//   program counts on the main toolbar, or counts that are not together after the program links' buttons (U4);
// - an element shown by the API address is not also hidden by a permission or a background check (U8): its visibility column says "api-address".
// Right-click items and module toolbar buttons are checked by their text in their source file.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Toolbars;

namespace UiRefreshTests.UiEntryPoints {
	///<summary>A row of entry-points.tsv.</summary>
	public class EntryPoint {
		public string Feature;
		///<summary>daily, setup, count, shortcut, value-action, status, user.</summary>
		public string Part;
		///<summary>menu-item, module, module-button, toolbar-button, module-toolbar-button, right-click-item, window-button.</summary>
		public string Kind;
		public string Path;
		public string Opens;
		///<summary>always, api-address, api-address+alert-check, softphone-on.</summary>
		public string Visibility;
		public string Design;
		///<summary>The source file that adds it (relative to the repository root), or the method for a main toolbar count.</summary>
		public string Source;
		///<summary>"" or why a rule does not hold for it (the owner's exception).</summary>
		public string Exception;
	}

	[TestClass]
	public class UiEntryPointTests {
		public const string FOLDER=@"tests\UiRefreshTests\UiEntryPoints";
		private const string FILE_MENUS=@"OpenPmsDental\Main Modules\FormOpenDentalMenus.cs";
		private const string FILE_MAIN=@"OpenPmsDental\Main Modules\FormOpenDental.cs";
		private const string FILE_MODULE_BAR=@"OpenPmsDental\UI\ModuleBar.cs";
		private const string FILE_MANAGE_DESIGNER=@"OpenPmsDental\Main Modules\ControlManage.designer.cs";
		private static readonly string[] _arrayKindsPlaces={ "menu-item","module","module-button","toolbar-button" };
		///<summary>Local facts only (U8), and "dictation-on": the practice's own switch for dictation and the user's Dictate permission, read once after the
		///sign-in and kept for it (scribe-1-dictation.md, section 5). (Setup > OpenPMS API and its hidden Practice settings were removed by API-SET-1.)</summary>
		private static readonly string[] _arrayVisibilities={ "always","api-address","api-address+alert-check","softphone-on","dictation-on" };

		public static List<EntryPoint> ReadEntryPoints() {
			List<EntryPoint> list=new List<EntryPoint>();
			foreach(string line in File.ReadAllLines(System.IO.Path.Combine(Scan.RepoPaths.Root(),FOLDER,"entry-points.tsv")).Skip(1)) {
				if(line.Trim()=="" || line.StartsWith("#",StringComparison.Ordinal)) {
					continue;
				}
				string[] arrayFields=line.Split('\t');
				Assert.IsTrue(arrayFields.Length==8 || arrayFields.Length==9,"entry-points.tsv: eight fields, and the exception when there is one, in "+line);
				list.Add(new EntryPoint { Feature=arrayFields[0],Part=arrayFields[1],Kind=arrayFields[2],Path=arrayFields[3],Opens=arrayFields[4],
					Visibility=arrayFields[5],Design=arrayFields[6],Source=arrayFields[7],Exception=arrayFields.Length>8 ? arrayFields[8] : "" });
			}
			return list;
		}

		///<summary>Open Dental's frozen elements: place, path, in order.</summary>
		public static List<Tuple<string,string>> ReadOdElements() {
			return File.ReadAllLines(System.IO.Path.Combine(Scan.RepoPaths.Root(),FOLDER,"od-elements.tsv")).Skip(1).Where(x => x.Trim()!="")
				.Select(x => x.Split('\t')).Select(x => Tuple.Create(x[0],x[1])).ToList();
		}

		///<summary>What the code lays out, by place (menu, toolbar, module-bar, manage-daily), each place's paths in order.</summary>
		public static Dictionary<string,List<string>> ReadPlaces(string root) {
			Dictionary<string,List<string>> dict=new Dictionary<string,List<string>>();
			dict["menu"]=ReadMenuTree(root);
			dict["toolbar"]=ReadMainToolBar(root);
			dict["module-bar"]=Regex.Matches(File.ReadAllText(System.IO.Path.Combine(root,FILE_MODULE_BAR)),@"new\s+ModuleBarButton\(EnumModuleType\.\w+,""(?<text>[^""]+)""")
				.Cast<Match>().Select(x => "Module bar > "+x.Groups["text"].Value).ToList();
			dict["manage-daily"]=ReadManageDaily(root);
			return dict;
		}

		#region Reading the source
		///<summary>Every item of the main menu, as "File > User Password", in the order the code adds them (also those added under a condition).</summary>
		public static List<string> ReadMenuTree(string root) {
			string text=ToolBarSources.RemoveComments(File.ReadAllText(System.IO.Path.Combine(root,FILE_MENUS)));
			List<string> list=new List<string>();
			ReadMenuMethod(text,"LayoutMenu","",null,list);
			return list;
		}

		private static void ReadMenuMethod(string text,string method,string pathRoot,string varRoot,List<string> list) {
			//An object initializer after a constructor ("new MenuItemOD(...) { Available=false };") would split the statement at its braces.
			string body=Regex.Replace(ToolBarSources.GetMethodBody(text,method),@"\)\s*\{[^{}]*\}\s*;",");");
			Dictionary<string,string> dictPaths=new Dictionary<string,string>();//a variable's menu path once it is added
			Dictionary<string,string> dictPending=new Dictionary<string,string>();//a variable's text before it is added
			Dictionary<string,List<string>> dictChildren=new Dictionary<string,List<string>>();//items added to a submenu before it is added
			if(varRoot!=null) {
				dictPaths[varRoot]=pathRoot;
			}
			dictPaths["menuMain"]="";
			foreach(ToolBarSources.Statement statement in ToolBarSources.SplitStatements(body)) {
				string s=statement.Text.Trim();
				Match match=Regex.Match(s,@"^(MenuItemOD\s+)?(?<var>[\w\.]+)\s*=\s*new\s+MenuItemOD\((?<args>.*)\)(\s*\{.*\})?$",RegexOptions.Singleline);
				if(match.Success) {
					dictPending[match.Groups["var"].Value]=ToolBarSources.GetText(ToolBarSources.SplitArgs(match.Groups["args"].Value)[0]);
					continue;
				}
				match=Regex.Match(s,@"^(?<parent>[\w\.]+)\.Add\((?<args>.*)\)$",RegexOptions.Singleline);
				if(match.Success && dictPending.ContainsKey(match.Groups["parent"].Value) && !dictPaths.ContainsKey(match.Groups["parent"].Value)) {
					//An item added to a submenu before the submenu is added to its menu: kept until then.
					string textChild=ToolBarSources.GetText(ToolBarSources.SplitArgs(match.Groups["args"].Value)[0]);
					if(textChild!=null) {
						if(!dictChildren.ContainsKey(match.Groups["parent"].Value)) {
							dictChildren[match.Groups["parent"].Value]=new List<string>();
						}
						dictChildren[match.Groups["parent"].Value].Add(textChild);
					}
					continue;
				}
				if(match.Success && dictPaths.ContainsKey(match.Groups["parent"].Value)) {
					string pathParent=dictPaths[match.Groups["parent"].Value];
					List<string> listArgs=ToolBarSources.SplitArgs(match.Groups["args"].Value);
					string arg=listArgs[0].Trim();
					string textItem;
					Match matchNew=Regex.Match(arg,@"^new\s+MenuItemOD\((?<args>.*)\)$",RegexOptions.Singleline);
					if(matchNew.Success) {
						textItem=ToolBarSources.GetText(ToolBarSources.SplitArgs(matchNew.Groups["args"].Value)[0]);
					}
					else if(dictPending.ContainsKey(arg)) {
						textItem=dictPending[arg];
						dictPaths[arg]=Join(pathParent,textItem);
					}
					else {
						textItem=ToolBarSources.GetText(arg);
					}
					if(textItem==null) {
						continue;//a dynamic item (a custom report, a favourite)
					}
					list.Add(Join(pathParent,textItem.Replace("&","")));
					if(dictChildren.ContainsKey(arg)) {
						list.AddRange(dictChildren[arg].Select(x => Join(Join(pathParent,textItem),x)));
					}
					continue;
				}
				match=Regex.Match(s,@"^(?<method>Layout(Sub)?Menu\w+)\((?<arg>[\w\.]+)\)$");
				if(match.Success && dictPaths.ContainsKey(match.Groups["arg"].Value)) {
					string methodSub=match.Groups["method"].Value;
					string parameter=Regex.Match(text,@"\bvoid\s+"+Regex.Escape(methodSub)+@"\s*\(\s*MenuItemOD\s+(?<p>\w+)\s*\)").Groups["p"].Value;
					ReadMenuMethod(text,methodSub,dictPaths[match.Groups["arg"].Value],parameter,list);
				}
			}
		}

		private static string Join(string pathParent,string text) {
			return (pathParent=="" ? "" : pathParent+" > ")+text.Replace("&","");
		}

		///<summary>The main toolbar: Open Dental's buttons as ToolBarSources reads them, then "(program links)" where ProgramL.LoadToolBar adds them, and
		///each program count method (Add...Button) where it is called, as "Main toolbar > call:AddCrmInboxButton".</summary>
		public static List<string> ReadMainToolBar(string root) {
			string body=ToolBarSources.RemoveComments(ToolBarSources.GetMethodBody(File.ReadAllText(System.IO.Path.Combine(root,FILE_MAIN)),"LayoutToolBar"));
			ToolBarSource toolBarSource=new ToolBarSource { Id="main",Field="ToolBarMain" };
			List<string> list=new List<string>();
			foreach(ToolBarSources.Statement statement in ToolBarSources.SplitStatements(body)) {
				string s=statement.Text.Trim();
				Match match=Regex.Match(s,@"^(Add\w+Button)\(\)$");
				if(match.Success) {
					list.Add("Main toolbar > call:"+match.Groups[1].Value);
					continue;
				}
				if(Regex.IsMatch(s,@"\bProgramL\.LoadToolBar\(")) {
					list.Add("Main toolbar > (program links)");
					continue;
				}
				match=Regex.Match(s,@"new\s+ODToolBarButton\((?<args>.*)\)",RegexOptions.Singleline);
				if(match.Success) {
					string textButton=ToolBarSources.GetText(ToolBarSources.SplitArgs(match.Groups["args"].Value)[0]);
					if(textButton!=null && !list.Contains("Main toolbar > "+textButton)) {
						list.Add("Main toolbar > "+textButton);
					}
				}
			}
			return list;
		}

		///<summary>The Manage module's Daily group: its buttons' texts, row by row (top to bottom, left to right), as the designer places them.</summary>
		public static List<string> ReadManageDaily(string root) {
			string text=File.ReadAllText(System.IO.Path.Combine(root,FILE_MANAGE_DESIGNER));
			List<Tuple<int,int,string>> list=new List<Tuple<int,int,string>>();
			foreach(Match match in Regex.Matches(text,@"this\.groupBox3\.Controls\.Add\(this\.(?<name>\w+)\)")) {
				string name=match.Groups["name"].Value;
				Match matchLocation=Regex.Match(text,@"this\."+name+@"\.Location\s*=\s*new\s+System\.Drawing\.Point\((?<x>\d+),\s*(?<y>\d+)\)");
				Match matchText=Regex.Match(text,@"this\."+name+@"\.Text\s*=\s*""(?<t>[^""]*)""");
				list.Add(Tuple.Create(int.Parse(matchLocation.Groups["y"].Value),int.Parse(matchLocation.Groups["x"].Value),matchText.Groups["t"].Value));
			}
			return list.OrderBy(x => x.Item1).ThenBy(x => x.Item2).Select(x => "Manage module > Daily > "+x.Item3).ToList();
		}
		#endregion Reading the source

		///<summary>The place a fork row of the four places belongs to.</summary>
		private static string GetPlace(EntryPoint entryPoint) {
			switch(entryPoint.Kind) {
				case "module":
					return "module-bar";
				case "module-button":
					return "manage-daily";
				case "toolbar-button":
					return "toolbar";
			}
			return "menu";
		}

		///<summary>The path as the reader sees it: a main toolbar count by the method that adds it.</summary>
		private static string GetReadPath(EntryPoint entryPoint) {
			return entryPoint.Kind=="toolbar-button" ? "Main toolbar > call:"+entryPoint.Source : entryPoint.Path;
		}

		[TestMethod]
		public void EveryElement_IsOpenDentalsInItsPlace_OrAListedEntryPoint() {
			Dictionary<string,List<string>> dictPlaces=ReadPlaces(Scan.RepoPaths.Root());
			List<EntryPoint> listEntryPoints=ReadEntryPoints();
			List<Tuple<string,string>> listOd=ReadOdElements();
			string write=Environment.GetEnvironmentVariable("OPMS_ENTRYPOINTS_WRITE_OD");
			List<string> listProblems=new List<string>();
			List<string> listOdFound=new List<string> { "place\tpath" };
			foreach(KeyValuePair<string,List<string>> keyValuePair in dictPlaces) {
				HashSet<string> hashSetFork=new HashSet<string>(listEntryPoints.Where(x => _arrayKindsPlaces.Contains(x.Kind) && GetPlace(x)==keyValuePair.Key)
					.Select(GetReadPath),StringComparer.Ordinal);
				foreach(string path in hashSetFork) {
					if(!keyValuePair.Value.Contains(path)) {
						listProblems.Add("Listed but not in the code: "+path);
					}
				}
				List<string> listOdHere=keyValuePair.Value.Where(x => !hashSetFork.Contains(x)).ToList();
				listOdFound.AddRange(listOdHere.Select(x => keyValuePair.Key+"\t"+x));
				List<string> listFrozen=listOd.Where(x => x.Item1==keyValuePair.Key).Select(x => x.Item2).ToList();
				foreach(string path in listOdHere.Where(x => !listFrozen.Contains(x))) {
					listProblems.Add("Not Open Dental's and not in entry-points.tsv (an unlisted program element, or an Open Dental element renamed or moved): "
						+path);
				}
				foreach(string path in listFrozen.Where(x => !listOdHere.Contains(x))) {
					listProblems.Add("Open Dental's element is gone or renamed (U11): "+path);
				}
				List<string> listCommon=listOdHere.Where(listFrozen.Contains).ToList();
				if(!listCommon.SequenceEqual(listFrozen.Where(listCommon.Contains))) {
					listProblems.Add("Open Dental's elements are reordered in "+keyValuePair.Key+" (U11).");
				}
			}
			if(write=="1") {
				File.WriteAllLines(System.IO.Path.Combine(Scan.RepoPaths.Root(),FOLDER,"od-elements.tsv"),listOdFound);
			}
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" problem(s): "+string.Join(" | ",listProblems));
			}
		}

		///<summary>U1 and U5: one daily and one setup home per feature, at most one in-context shortcut per part unless the owner made an exception.
		///</summary>
		[TestMethod]
		public void EachFeature_HasOneDailyHome_OneSetupHome_OneShortcut() {
			List<EntryPoint> listEntryPoints=ReadEntryPoints();
			List<string> listProblems=new List<string>();
			foreach(IGrouping<string,EntryPoint> grouping in listEntryPoints.GroupBy(x => x.Feature)) {
				foreach(string part in new[] { "daily","setup","shortcut" }) {
					int count=grouping.Count(x => x.Part==part && x.Exception=="");
					if(count>1) {
						listProblems.Add(grouping.Key+": "+count+" "+part+" entries ("+string.Join("; ",grouping.Where(x => x.Part==part).Select(x => x.Path))+")");
					}
				}
			}
			foreach(EntryPoint entryPoint in listEntryPoints) {
				if(!_arrayVisibilities.Contains(entryPoint.Visibility)) {
					listProblems.Add(entryPoint.Path+": visibility "+entryPoint.Visibility+" is not a local fact (U8)");
				}
				if(entryPoint.Design=="" || entryPoint.Opens=="") {
					listProblems.Add(entryPoint.Path+": names no design or nothing it opens");
				}
			}
			if(listProblems.Count>0) {
				Assert.Fail(string.Join(" | ",listProblems));
			}
		}

		///<summary>U4: the program's counts on the main toolbar, three at most, together, after Open Dental's buttons and the program links' buttons.</summary>
		[TestMethod]
		public void MainToolBar_ProgramCounts_AtMostThree_TogetherAfterTheProgramLinks() {
			List<string> listToolBar=ReadMainToolBar(Scan.RepoPaths.Root());
			List<EntryPoint> listCounts=ReadEntryPoints().Where(x => x.Kind=="toolbar-button").ToList();
			Assert.IsTrue(listCounts.Count<=3,"At most three program buttons on the main toolbar (U4): "+listCounts.Count);
			Assert.IsTrue(listCounts.All(x => x.Part=="count"),"The main toolbar takes counts only (U4).");
			int indexLinks=listToolBar.IndexOf("Main toolbar > (program links)");
			Assert.IsTrue(indexLinks>=0,"ProgramL.LoadToolBar is called.");
			List<int> listIndexes=listCounts.Select(x => listToolBar.IndexOf(GetReadPath(x))).OrderBy(x => x).ToList();
			Assert.IsTrue(listIndexes.All(x => x>indexLinks),"The counts come after the program links' buttons: "+string.Join(", ",listToolBar));
			for(int i=1;i<listIndexes.Count;i++) {
				Assert.AreEqual(listIndexes[i-1]+1,listIndexes[i],"The counts are together: "+string.Join(", ",listToolBar));
			}
		}

		///<summary>#23: Supply Usage takes its alphabetical place in Reports > Standard's Lists, Open Dental's reports keeping their order; at the end when
		///nothing sorts after it.</summary>
		[TestMethod]
		public void SupplyUsage_TakesItsAlphabeticalPlace() {
			List<string> listLists=new List<string> { "Active Patients","Referred Proc Tracking","Treatment Finder","Web Sched Appointments" };
			Assert.AreEqual(2,OpenPmsDentalBusiness.ForkStandardReports.GetIndex(listLists,OpenPmsDentalBusiness.ForkStandardReports.SupplyUsage));
			Assert.AreEqual(1,OpenPmsDentalBusiness.ForkStandardReports.GetIndex(new List<string> { "Active Patients","treatment finder" },"Supply Usage"),
				"Case does not matter.");
			Assert.AreEqual(2,OpenPmsDentalBusiness.ForkStandardReports.GetIndex(new List<string> { "A","B" },"Supply Usage"));
			Assert.AreEqual(0,OpenPmsDentalBusiness.ForkStandardReports.GetIndex(new List<string>(),"Supply Usage"));
		}

		///<summary>Right-click items, module toolbar buttons and window buttons: their text in the source file that adds them.</summary>
		[TestMethod]
		public void OtherEntryPoints_AreInTheirSourceFiles() {
			List<string> listProblems=new List<string>();
			foreach(EntryPoint entryPoint in ReadEntryPoints().Where(x => !_arrayKindsPlaces.Contains(x.Kind))) {
				string path=System.IO.Path.Combine(Scan.RepoPaths.Root(),entryPoint.Source.Replace('/','\\'));
				if(!File.Exists(path)) {
					listProblems.Add(entryPoint.Path+": no file "+entryPoint.Source);
					continue;
				}
				string text=entryPoint.Path.Split(new[] { " > " },StringSplitOptions.None).Last();
				if(!File.ReadAllText(path).Contains("\""+text+"\"")) {
					listProblems.Add(entryPoint.Path+": \""+text+"\" is not in "+entryPoint.Source);
				}
			}
			if(listProblems.Count>0) {
				Assert.Fail(string.Join(" | ",listProblems));
			}
		}
	}
}

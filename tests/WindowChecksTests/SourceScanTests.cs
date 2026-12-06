// Source checks behind two rows of the stage 3b coverage table (docs/port-notes/WINCHK-HEADLESS.md, WINCHK-5 section 3), without the opt-in
// and without starting anything: "ImageLists created in code" (.NET 8 made Depth32Bit the default ColorDepth of an ImageList made without a
// stream; the .NET Framework's was Depth8Bit), and "the WPF Frm calendar pop-up" (D6 shows WindowMonthCalendar below a combo box because no
// production Frm has a DatePicker). Each test reads the product's .cs and .xaml files of the worktree.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WindowChecksTests {
	[TestClass]
	public class SourceScanTests {
		///<summary>The product's source folders: every top-level folder of the repository but tests, the legacy UnitTests, docs, tools and the
		///hidden ones.</summary>
		private static List<string> ProductFiles(string pattern) {
			string root=WinChkEnv.RepoRoot;
			string[] arrayExcluded=new[] { "tests","UnitTests","docs","tools","packages","db" };
			return Directory.GetDirectories(root).Where(x => !Path.GetFileName(x).StartsWith(".") && !arrayExcluded.Contains(Path.GetFileName(x),StringComparer.OrdinalIgnoreCase))
				.SelectMany(x => Directory.GetFiles(x,pattern,SearchOption.AllDirectories))
				.Where(x => !x.Split(Path.DirectorySeparatorChar).Any(y => y.Equals("bin",StringComparison.OrdinalIgnoreCase) || y.Equals("obj",StringComparison.OrdinalIgnoreCase)))
				.ToList();
		}

		private static bool IsDesignerFile(string path) {
			return Path.GetFileName(path).EndsWith(".designer.cs",StringComparison.OrdinalIgnoreCase);
		}

		///<summary>An ImageList made outside a designer's InitializeComponent is made only by the one icon factory (UI-9b, docs/port-notes/UI-9b.md:
		///CodeBase's UiIcons.GetImageList, which OpenPmsDental's IconLibrary.GetImageList and ToolBarOD.SetImageListIcons call), and sets its
		///ColorDepth right after it is made; every designer ImageList either loads an ImageStream (the stream carries the images at the
		///depth they were stored with) or sets ColorDepth itself. So no ImageList of the program takes the default
		///ColorDepth that .NET 8 changed: the icon edges of the toolbars and trees are as on the .NET Framework (the pairs of the B and C checks show
		///them).</summary>
		[TestMethod]
		public void ImageLists_TakeTheirDepthFromAStreamOrSetIt() {
			Regex regexNew=new Regex(@"new\s+(System\.Windows\.Forms\.)?ImageList\s*\(");
			Regex regexField=new Regex(@"this\.(\w+)\s*=\s*new\s+System\.Windows\.Forms\.ImageList\s*\(");
			Regex regexCode=new Regex(@"(\w+)\s*=\s*new\s+(System\.Windows\.Forms\.)?ImageList\s*\(\s*\)\s*;");
			List<string> listOutsideDesigners=new List<string>();
			//The one icon factory (UI-9b): the only file outside the designers that makes an ImageList.
			string pathFactory=Path.Combine("CodeBase","UI","Icons","UiIcons.ImageList.cs");
			int countFactory=0;
			List<string> listWithoutDepth=new List<string>();
			int countStream=0;
			int countDepth=0;
			foreach(string path in ProductFiles("*.cs")) {
				string text=File.ReadAllText(path);
				if(!regexNew.IsMatch(text)) {
					continue;
				}
				string pathShown=path.Substring(WinChkEnv.RepoRoot.Length+1);
				if(!IsDesignerFile(path)) {
					//Each one (comment lines aside) is assigned to a variable whose ColorDepth the next statement sets; anything else is listed.
					string code=string.Join("\n",text.Split('\n').Where(x => !x.TrimStart().StartsWith("//")));
					int countNew=regexNew.Matches(code).Count;
					List<Match> listMatches=regexCode.Matches(code).Cast<Match>().ToList();
					bool isEachSet=listMatches.Count==countNew && listMatches.All(x => Regex.IsMatch(code.Substring(x.Index+x.Length),
						@"^\s*"+Regex.Escape(x.Groups[1].Value)+@"\.ColorDepth\s*=\s*ColorDepth\.\w+\s*;"));
					if(!isEachSet || !pathShown.Equals(pathFactory,StringComparison.OrdinalIgnoreCase)) {
						listOutsideDesigners.Add(pathShown);
					}
					else {
						countFactory++;
					}
					continue;
				}
				foreach(Match match in regexField.Matches(text)) {
					string name=match.Groups[1].Value;
					if(text.Contains("this."+name+".ImageStream")) {
						countStream++;
					}
					else if(text.Contains("this."+name+".ColorDepth")) {
						countDepth++;
					}
					else {
						listWithoutDepth.Add(pathShown+": "+name);
					}
				}
			}
			Console.WriteLine("Designer ImageLists: "+countStream+" with an ImageStream, "+countDepth+" with an explicit ColorDepth");
			Assert.AreEqual("",string.Join(", ",listOutsideDesigners),"ImageLists made outside a designer by anything but the icon factory "+pathFactory
				+" (IconLibrary.GetImageList), or without setting ColorDepth right after (they take .NET 8's Depth32Bit default)");
			Assert.AreEqual(1,countFactory,"The icon factory "+pathFactory+" makes the ImageLists made in code.");
			Assert.AreEqual("",string.Join(", ",listWithoutDepth),"Designer ImageLists with neither an ImageStream nor a ColorDepth");
			Assert.IsTrue(countStream+countDepth>0,"The scan found the designer ImageLists");
		}

		///<summary>UI-9b-4, the closing check of UI-9b (docs/port-notes/UI-9b.md, section 6): the designers that still load an ImageList stream are only
		///the lists that hold the office's content, and no toolbar button of the program takes a bitmap picture of a list by number or a bitmap of its own
		///outside the allow list. The program's other lists are made by the icon factory (the test above) and its toolbars give their buttons an EnumIcons.</summary>
		[TestMethod]
		public void DesignerStreams_AreOnlyTheKeptLists_AndToolbarPicturesAreIcons() {
			//Kept by decision (plan 4.5): the procedure buttons' lists hold database pictures (the stream gave the list its size and depth) and
			//the procedure button picker holds the seven default pictures an office stores as a button's picture.
			string[] arrayKeptStreams=new[] { "ControlChart.designer.cs","FormProcButtons.designer.cs","FormProcButtonEdit.designer.cs" };
			List<string> listStreams=new List<string>();
			foreach(string path in ProductFiles("*.cs").Where(x => IsDesignerFile(x))) {
				if(File.ReadAllText(path).Contains("ImageListStreamer")) {
					listStreams.Add(Path.GetFileName(path));
				}
			}
			CollectionAssert.AreEquivalent(arrayKeptStreams,listStreams.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),"Designers that load an ImageList stream: "+string.Join(", ",listStreams));
			//A button that takes a picture of its toolbar's list by number: only FormErx (its list is empty, as in the original: the buttons show
			//no picture) and the example in ToolBarOD's comment. A bitmap button picture: only the imaging module's colour swatch (content).
			Regex regexIndex=new Regex(@"new\s+ODToolBarButton\((?:[^,()\r\n]|\([^()\r\n]*\))*,\s*\d+\s*,");
			string[] arrayAllowedIndex=new[] { "FormErx.cs" };
			List<string> listIndex=new List<string>();
			foreach(string path in ProductFiles("*.cs")) {
				string code=string.Join("\n",File.ReadAllText(path).Split('\n').Where(x => !x.TrimStart().StartsWith("//")));
				if(regexIndex.IsMatch(code) && !arrayAllowedIndex.Contains(Path.GetFileName(path),StringComparer.OrdinalIgnoreCase) && !path.EndsWith("ToolBarOD.cs")) {
					listIndex.Add(path.Substring(WinChkEnv.RepoRoot.Length+1));
				}
			}
			Assert.AreEqual("",string.Join(", ",listIndex),"Toolbar buttons that take a picture of a list by number outside the allow list: give them an EnumIcons.");
		}

		///<summary>WpfControls.UI.DatePicker (whose drop-down is WindowMonthCalendar) is used by no production Frm, only by the developer test Frms
		///FrmTestAllControls and FrmTestCombos. When a Frm gets one, D6 should open the calendar from that Frm's DatePicker.</summary>
		[TestMethod]
		public void WpfDatePicker_IsInNoProductionFrm() {
			List<string> listFrms=ProductFiles("*.xaml").Where(x => File.ReadAllText(x).Contains("<ui:DatePicker"))
				.Select(x => Path.GetFileNameWithoutExtension(x)).OrderBy(x => x).ToList();
			CollectionAssert.AreEqual(new[] { "FrmTestAllControls","FrmTestCombos" },listFrms,"Frms with a DatePicker: "+string.Join(", ",listFrms));
		}
	}
}

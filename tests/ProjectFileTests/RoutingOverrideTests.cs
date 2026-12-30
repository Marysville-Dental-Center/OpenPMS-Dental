// API-TRIAL (docs/specs/api-trial.md, section 6): an area that is not switched on in this build (ApiRouting.AreasInThisBuild) is switched on only by a test, through
// ApiRouting.FuncIsRoutedOverride, and the lists of areas are replaced only by the tests (tests/Shared/TestAreas.cs). No file of the program assigns it, so there is no setting, switch or file by which a practice could switch an area on by itself.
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
	public class RoutingOverrideTests {
		///<summary>The tool that watches a test run for questions to the database: it reads which areas a test has switched on, and no program loads it.</summary>
		private const string FILE_WATCH="tools/NoDatabaseWatch/KnownProgram.cs";
		private static readonly string[] _arrayFoldersOfTests=new[] { "tests","UnitTests","UnitTestsCore","NoHqTests" };
		private static readonly Regex _regexCommentLine=new Regex(@"^\s*//.*$",RegexOptions.Compiled|RegexOptions.Multiline);
		///<summary>An assignment by its full name, a way to assign it without that name, or its name as a text (reflection).</summary>
		private static readonly Regex _regexAssignment=new Regex(@"\bApiRouting\s*\.\s*(?:FuncIsRoutedOverride|AreasInThisBuildOverride|AreasReadInThisBuildOverride)\s*(?:\?\?|\+)?=(?![=>])|\busing\s+static\s+[\w.]*\bApiRouting\s*;|""(?:FuncIsRoutedOverride|AreasInThisBuildOverride|AreasReadInThisBuildOverride)""",
			RegexOptions.Compiled);
		///<summary>Within the class itself the short name is enough.</summary>
		private static readonly Regex _regexAssignmentInClass=new Regex(@"(?<!\.\s*)\b(?:FuncIsRoutedOverride|AreasInThisBuildOverride|AreasReadInThisBuildOverride)\s*(?:\?\?|\+)?=(?![=>])",RegexOptions.Compiled);

		private static bool IsAssigning(string fileName,string text) {
			text=_regexCommentLine.Replace(text,"");
			return _regexAssignment.IsMatch(text) || (fileName=="ApiRouting.cs" && _regexAssignmentInClass.IsMatch(text));
		}

		[TestMethod]
		public void OnlyTests_SwitchAnAreaOnThatIsOff() {
			string root=FixtureFolder.RepoRoot();
			List<string> listProblems=new List<string>();
			int countFiles=0;
			foreach(string folder in Directory.GetDirectories(root).Where(x => !Path.GetFileName(x).StartsWith(".",StringComparison.Ordinal) && Path.GetFileName(x)!="third-party"
				&& !_arrayFoldersOfTests.Contains(Path.GetFileName(x))))
			{
				foreach(string path in Directory.GetFiles(folder,"*.cs",SearchOption.AllDirectories)) {
					string pathRelative=path.Substring(root.Length+1).Replace('\\','/');
					if(Regex.IsMatch(pathRelative,"/(bin|obj)/")) {
						continue;
					}
					countFiles++;
					if(pathRelative!=FILE_WATCH && IsAssigning(Path.GetFileName(path),File.ReadAllText(path))) {
						listProblems.Add(pathRelative);
					}
				}
			}
			Assert.IsTrue(countFiles>3000,"The program's source was not found: "+countFiles+" files.");
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems),"ApiRouting.FuncIsRoutedOverride is for tests only: an area is switched on by a release, in ApiRouting.AreasOfRelease.");
		}

		[TestMethod]
		public void AnAssignment_IsSeen_AReadIsNot() {
			foreach(string text in new[] { "ApiRouting.FuncIsRoutedOverride=x => true;","Api.ApiRouting . FuncIsRoutedOverride = null;","ApiRouting.FuncIsRoutedOverride??=x => true;",
				"ApiRouting.AreasInThisBuildOverride=new[] { ApiArea.Ledger };","ApiRouting.AreasReadInThisBuildOverride = null;",
				"using static OpenPmsDentalBusiness.Api.ApiRouting;","type.GetProperty(\"FuncIsRoutedOverride\")" })
			{
				Assert.IsTrue(IsAssigning("A.cs",text),text);
			}
			foreach(string text in new[] { "if(ApiRouting.FuncIsRoutedOverride!=null) {","ApiRouting.FuncIsRoutedOverride==null","return ApiRouting.FuncIsRoutedOverride(ApiArea.Claims);",
				"\t\t//ApiRouting.FuncIsRoutedOverride=x => true;","new CommOptOutEdit { PatNum=patNum,FuncIsRoutedOverride=funcIsRoutedOverride };" })
			{
				Assert.IsFalse(IsAssigning("A.cs",text),text);
			}
			Assert.IsTrue(IsAssigning("ApiRouting.cs","static ApiRouting() { FuncIsRoutedOverride=x => true; }"));
			Assert.IsFalse(IsAssigning("ApiRouting.cs","public static Func<ApiArea,bool>? FuncIsRoutedOverride { get; set; }"));
		}
	}
}

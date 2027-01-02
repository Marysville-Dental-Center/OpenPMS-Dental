// DAYCARE-REMOVE (docs/specs/daycare-removal.md): Open Dental's daycare left the program. No file of it comes back, nothing asks for its tables, its preference or its permission, and nothing sends or
// follows its signal. Read from the source, without a window and a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class DaycareGoneTests {
		private static readonly Regex _regexComment=new Regex(@"^\s*//[^\n]*$|^\s*/\*.*?\*/",RegexOptions.Multiline|RegexOptions.Singleline);
		private static readonly Regex _regexFile=new Regex(@"^(?:Frm|Form)?Child(?:ren|CareMap|CheckIn|Edit|MapLog|Parent|Room|Teacher|Crud)?\w*\.(?:cs|xaml)",RegexOptions.IgnoreCase);
		private static readonly Regex _regexUse=new Regex(@"(?i)\b(?:FROM|INTO|UPDATE|JOIN|TABLE)\s+`?child(?:parent|parentlink|room|roomlog)?\b|\bInvalidType\.Children\b|\bPrefName\.ChildDaycare\b|\bEnumPermType\.ChildDaycareEdit\b|\bbutDaycare\w*");

		///<summary>Every source file of the program but the steps of old versions, without its comments.</summary>
		private static IEnumerable<(string name,string text)> ReadProgram() {
			string root=FixtureFolder.RepoRoot();
			string separator=Path.DirectorySeparatorChar.ToString();
			return new[] { "OpenPmsDental","WpfControlsOD","OpenPmsDentalBusiness","CodeBase" }.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.*",SearchOption.AllDirectories))
				.Where(x => x.EndsWith(".cs",StringComparison.Ordinal) || x.EndsWith(".xaml",StringComparison.Ordinal))
				.Where(x => !x.Contains(separator+"obj"+separator) && !x.Contains(separator+"bin"+separator)).Select(x => (Path.GetFileName(x),x))
				.Where(x => !x.Item1.StartsWith("ConvertDatabases",StringComparison.Ordinal)).Select(x => (x.Item1,_regexComment.Replace(File.ReadAllText(x.Item2),"")));
		}

		///<summary>The preference and the permission may be stored: with nothing that asks for them, "on" has no effect. GroupPermissions names the permission once, among those without an audit trail.</summary>
		[TestMethod]
		public void NoFileOfTheDaycare_AndNothingAsksForIt() {
			List<string> listFound=new List<string>();
			int count=0;
			foreach((string name,string text) in ReadProgram()) {
				count++;
				if(_regexFile.IsMatch(name)) {
					listFound.Add(name);
				}
				listFound.AddRange(_regexUse.Matches(text).Select(x => name+": "+x.Value));
			}
			Assert.IsTrue(count>2000,"The program's files were not found: "+count);
			Assert.AreEqual("GroupPermissions.cs: EnumPermType.ChildDaycareEdit",string.Join(Environment.NewLine,listFound),"The daycare is no longer in the program.");
		}

		[TestMethod]
		public void TheScan_KnowsWhatWasThere() {
			foreach(string name in new[] { "FrmChildCareMap.xaml.cs","FrmChildren.xaml","Child.cs","ChildRoomLogs.cs","ChildParentLinkCrud.cs","Children.cs" }) {
				Assert.IsTrue(_regexFile.IsMatch(name),name);
			}
			foreach(string name in new[] { "EFormFieldChildren.cs","FrmEFormFieldChildren.xaml","EhrRenderChild.cs" }) {
				Assert.IsFalse(_regexFile.IsMatch(name),name);
			}
			foreach(string text in new[] { "SELECT * FROM childroomlog","PrefC.GetBoolSilent(PrefName.ChildDaycare,false)","Signalods.SetInvalid(InvalidType.Children)" }) {
				Assert.IsTrue(_regexUse.IsMatch(text),text);
			}
		}
	}
}

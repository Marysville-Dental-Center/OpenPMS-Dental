// READS-G10 (docs/port-notes/READS-G10.md): no read that the OpenPMS API can answer is left out of the trial that compares both ways. Source scan only: no database, no build output.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class ReadTrialTests {
		///<summary>The second asks without waiting: a window's own switch, or that of a class that several windows ask.</summary>
		private static readonly string[] _arrayRouted=new[] { "IsReadRouted(","IsReadInThisBuild(" };
		private const string HINT="Each method with a line ApiRouting.IsReadRouted needs a read in tests/ApiTrialTests/Reads whose Covers names it, \"Class.Method\", and each place with ApiRouting.IsReadInThisBuild a line in "
			+"WindowSwitches.cs there (tests/ApiTrialTests/README.md, \"Add a read\").";
		///<summary>A line of WindowSwitches.cs.</summary>
		private static readonly Regex _regexSwitch=new Regex(@"^\s*\[""(\w+\.\w+)""\]=",RegexOptions.Multiline);

		private static IEnumerable<string> GetSourceFiles(string folder) {
			return Directory.GetFiles(Path.Combine(FixtureFolder.RepoRoot(),folder),"*.cs",SearchOption.AllDirectories)
				.Where(x => !x.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar) && !x.Contains(Path.DirectorySeparatorChar+"bin"+Path.DirectorySeparatorChar));
		}

		///<summary>#region and the like: from the name of a region with a bracket in it SourceMethods would take a word for the name of the method below.</summary>
		private static readonly Regex _regexDirective=new Regex(@"^[ \t]*#[^\r\n]*",RegexOptions.Multiline);

		///<summary>The methods of a source text that ask whether a read is routed. The switch itself is none of them.</summary>
		private static IEnumerable<string> FindRouted(string text) {
			return !_arrayRouted.Any(text.Contains) ? Enumerable.Empty<string>()
				: SourceMethods.Read(_regexDirective.Replace(text,""),false).Where(x => _arrayRouted.Any(x.Text.Contains) && x.Class!="ApiRouting").Select(x => x.FullName);
		}

		private static List<string> FindMissing(IEnumerable<string> methodsRouted,string textReads) {
			return methodsRouted.Distinct().Where(x => !textReads.Contains("\""+x+"\"")).OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		[TestMethod]
		public void EveryRoutedRead_IsInTheTrial() {
			List<string> listRouted=new[] { "OpenPmsDentalBusiness","OpenPmsDental","WpfControlsOD" }.SelectMany(GetSourceFiles).SelectMany(x => FindRouted(File.ReadAllText(x))).Distinct().ToList();
			Assert.IsTrue(listRouted.Count>=9,"The routed reads were not found: "+string.Join(", ",listRouted));
			string textReads=string.Join("\n",GetSourceFiles(Path.Combine("tests","ApiTrialTests","Reads")).Select(File.ReadAllText));
			Assert.AreEqual("",string.Join(Environment.NewLine,FindMissing(listRouted,textReads)),HINT);
			List<string> listSwitches=_regexSwitch.Matches(File.ReadAllText(Path.Combine(FixtureFolder.RepoRoot(),"tests","ApiTrialTests","Reads","WindowSwitches.cs"))).Select(x => x.Groups[1].Value).ToList();
			Assert.IsTrue(listSwitches.Count>0,"WindowSwitches.cs has no line that this test can read.");
			Assert.AreEqual("",string.Join(Environment.NewLine,listSwitches.Except(listRouted)),"These lines of WindowSwitches.cs name a place that no longer asks: take them out.");
		}

		[TestMethod]
		public void ARoutedReadThatNoTrialNames_IsFound() {
			const string text=@"namespace OpenPmsDentalBusiness {
	public class Samples {
		public static DataTable GetTable(long num) {
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Appointments)) {
				return null;
			}
			return Db.GetTable("""");
		}

		///<summary>IsReadRouted( in a comment or a text is none.</summary>
		public static string GetText() {
			return ""IsReadRouted("";
		}
	}
}";
			CollectionAssert.AreEqual(new[] { "Samples.GetTable" },FindRouted(text).ToArray());
			CollectionAssert.AreEqual(new[] { "Samples.GetTable" },FindRouted(text.Replace("ApiRouting.IsReadRouted(","ApiRouting.IsReadInThisBuild(")).ToArray(),"a window's own switch");
			CollectionAssert.AreEqual(new[] { "Samples.IsOn" },FindRouted("namespace OpenPmsDental {\r\n\tpublic class Samples {\r\n\t\tprivate static bool IsOn => ApiRouting.IsReadInThisBuild(ApiArea.Images);\r\n\t}\r\n}").ToArray(),"a property");
			CollectionAssert.AreEqual(new[] { "Samples.GetTable" },FindRouted(text.Replace("static DataTable GetTable","static (List<string> listOne,(long num,string text) two) GetTable")).ToArray(),"an answer of several parts");
			CollectionAssert.AreEqual(new[] { "Samples.GetTable" },FindRouted(text.Replace("\t\tpublic static DataTable","\t\t#region Rules (no database)\r\n\t\t#endregion Rules (no database)\r\n\t\tpublic static DataTable")).ToArray(),
				"below a region with a bracket in its name");
			CollectionAssert.AreEqual(new[] { "Samples.GetTable" },FindMissing(FindRouted(text),"Covers=new[] { \"Samples.GetTableOther\" }"));
			Assert.AreEqual(0,FindMissing(FindRouted(text),"Covers=new[] { \"Samples.GetTable\" }").Count);
		}
	}
}

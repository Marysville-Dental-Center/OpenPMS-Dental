// READS-G10 (docs/port-notes/READS-G10.md): no read that the OpenPMS API can answer is left out of the trial that compares both ways. Source scan only: no database, no build output.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class ReadTrialTests {
		private const string ROUTED="IsReadRouted(";
		private const string HINT="Each method with a line ApiRouting.IsReadRouted needs a read in tests/ApiTrialTests/Reads whose Covers names it: \"Class.Method\" (tests/ApiTrialTests/README.md, \"Add a read\").";

		private static IEnumerable<string> GetSourceFiles(string folder) {
			return Directory.GetFiles(Path.Combine(FixtureFolder.RepoRoot(),folder),"*.cs",SearchOption.AllDirectories)
				.Where(x => !x.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar) && !x.Contains(Path.DirectorySeparatorChar+"bin"+Path.DirectorySeparatorChar));
		}

		///<summary>The methods of a source text that ask whether a read is routed. The switch itself is none of them.</summary>
		private static IEnumerable<string> FindRouted(string text) {
			return !text.Contains(ROUTED) ? Enumerable.Empty<string>() : SourceMethods.Read(text,false).Where(x => x.Text.Contains(ROUTED) && x.Class!="ApiRouting").Select(x => x.FullName);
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
			CollectionAssert.AreEqual(new[] { "Samples.GetTable" },FindRouted(text.Replace("static DataTable GetTable","static (List<string> listOne,(long num,string text) two) GetTable")).ToArray(),"an answer of several parts");
			CollectionAssert.AreEqual(new[] { "Samples.GetTable" },FindMissing(FindRouted(text),"Covers=new[] { \"Samples.GetTableOther\" }"));
			Assert.AreEqual(0,FindMissing(FindRouted(text),"Covers=new[] { \"Samples.GetTable\" }").Count);
		}
	}
}

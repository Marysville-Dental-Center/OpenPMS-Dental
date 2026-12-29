// Adjustments of the same date have no order of their own for the database server: a list by date alone can come back in another order each time it is read. So every list of adjustments
// by date has a second key, the number of the adjustment.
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
	public class AdjustmentOrderTests {
		private static readonly Regex _regexOrder=new Regex("ORDER BY[^\";]*\\bAdjDate\\b[^\";]*",RegexOptions.IgnoreCase);

		[TestMethod]
		public void ListsOfAdjustmentsByDate_HaveASecondKey() {
			string root=FixtureFolder.RepoRoot();
			int countLists=0;
			List<string> listProblems=new List<string>();
			foreach(string path in Directory.EnumerateFiles(Path.Combine(root,"OpenPmsDentalBusiness"),"*.cs",SearchOption.AllDirectories).Where(x => !Regex.IsMatch(x,@"[\\/](obj|bin)[\\/]"))) {
				string text=File.ReadAllText(path);
				foreach(Match match in _regexOrder.Matches(text)) {
					if(IsOfSums(text,match.Index)) {
						continue;//one row for a day
					}
					countLists++;
					if(!match.Value.Contains("AdjNum")) {
						listProblems.Add(Path.GetFileName(path)+": "+match.Value);
					}
				}
			}
			Assert.IsTrue(countLists>5,"The lists were not found: "+countLists);
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
			//The daily Production and Income names its columns, so AdjDate is not in its order.
			Assert.AreEqual(1,Regex.Matches(File.ReadAllText(Path.Combine(root,"OpenPmsDentalBusiness","Reports","RpProdInc.cs")),"ORDER BY Date,namelf,AdjNum").Count);
		}

		private static bool IsOfSums(string text,int index) {
			return text.Substring(Math.Max(0,index-250),Math.Min(250,index)).Contains("GROUP BY");
		}
	}
}

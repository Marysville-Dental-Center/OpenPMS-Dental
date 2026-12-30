// The columns that the save of a whole window sends of a table, and compares with what somebody else changed, come from the generated descriptions (ApiRowColumn.Uses). When the specification dropped the plain
// saves of 21 tables, these would have been empty without a word: a window would have sent less, and written over somebody else's change. tools/api-client/saved.txt has them since.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiRowSavedColumnsTests {
		private static string[] ReadLines(string name) {
			return File.ReadAllLines(Path.Combine(ApiAreaTests.FindRepoRoot(),"tools","api-client",name)).Select(x => x.Split('#')[0].Trim()).Where(x => x!="").ToArray();
		}

		[TestMethod]
		public void EveryTableThatIsNotReadOnly_HasColumnsToSave() {//or is one whose rows are only deleted plainly (FormPat, FeeSchedGroup, ClaimForm)
			HashSet<string> hashSetReadOnly=ReadLines("rows.txt").Where(x => x.Contains("!save ")).Select(x => x.Split('!')[0]).ToHashSet();
			Assert.IsTrue(hashSetReadOnly.Count>0);
			string[] arrayWithout=ApiRowTables.All.Where(x => !hashSetReadOnly.Contains(x.TypeRow.Name) && x.Columns.All(y => y.Uses==ApiRowUse.None)
				&& !(x.Create==null && x.Update==null && x.Delete!=null)).Select(x => x.TypeRow.Name).ToArray();
			Assert.AreEqual("",string.Join(", ",arrayWithout),"No save of a window sends or compares anything of these tables. Either tools/api-client/saved.txt says which columns it does, or rows.txt says that they are only read.");
		}

		///<summary>What the windows save is as the file says, column by column.</summary>
		[TestMethod]
		public void TheColumnsOfSavedTxt_AreThoseOfTheProgram() {
			string[] arrayLines=ReadLines("saved.txt");
			Assert.IsTrue(arrayLines.Length>200,"The 21 tables of 2026-12-29 and those since.");
			List<string> listDifferences=new List<string>();
			foreach(string line in arrayLines) {
				string[] arrayParts=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
				string[] arrayNames=arrayParts[0].Split('.');
				ApiRowColumn? apiRowColumn=ApiRowTables.All.SingleOrDefault(x => x.TypeRow.Name==arrayNames[0])?.Columns.SingleOrDefault(x => x.Name==arrayNames[1]);
				ApiRowUse apiRowUse=arrayParts[1].Split(',').Select(x => Enum.Parse<ApiRowUse>(x)).Aggregate((x,y) => x|y);
				if(apiRowColumn==null || (apiRowColumn.Uses & (ApiRowUse.Create|ApiRowUse.Update))!=apiRowUse) {
					listDifferences.Add(line+", the program: "+(apiRowColumn==null ? "not there" : apiRowColumn.Uses.ToString()));
				}
			}
			Assert.AreEqual("",string.Join("; ",listDifferences));
		}
	}
}

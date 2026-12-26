// EMPTY-DATES (docs/port-notes/EMPTY-DATES.md): the program writes 0001-01-01 for no date, but rows of earlier versions hold 0000-00-00, which a comparison with 0001-01-01 leaves out while the
// program's objects read both alike. This finds the next such comparison in SQL: DbHelper.IsDateEmpty is the right way. Source scan only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class EmptyDateTests {
		///<summary>A comparison that treats 0001-01-01 and 0000-00-00 differently: =, not equal, from it on, a CASE for it or a list with it. Later than it, or up to it, is right for both. An assignment
		///looks the same, so those are in the list below.</summary>
		private static readonly Regex _regexExact=new Regex(@"(?:(?<![<=])=|<>|!=|\bWHEN\b|\bIN\s*\()\s*(?:DATE\(\s*)?(?:'0001|(?:""\s*\+\s*|\{)POut\.DateT?\(\s*(?:DateTime\.MinValue|new DateTime\(1,\s*1,\s*1\)))",
			RegexOptions.Compiled|RegexOptions.IgnoreCase);
		///<summary>Right as it is: a file, what the line holds, why.</summary>
		private static readonly string[][] _arrayRight=new[] {
			new[] { "OpenPmsDental/Forms Reports/FormRpLaserLabels.cs","SUBSTRING(Birthdate,1,4) <> '0001'","with a zero date the month and day before it are 00-00, which no range of birthdays has" },
			new[] { "OpenPmsDentalBusiness/Data Interface/ClaimPayments.cs","DateInsFinalized='0001-01-01' ","writes the empty date" },
			new[] { "OpenPmsDentalBusiness/Data Interface/ClaimProcs.cs","DateInsFinalized='0001-01-01' ","writes the empty date" },
			new[] { "OpenPmsDentalBusiness/Data Interface/ClaimProcs.cs","CASE DateInsFinalized WHEN '0001-01-01'","to be fixed with the insurance payments of the API trial; take this row out then" },
			new[] { "OpenPmsDentalBusiness/Data Interface/CreditCards.cs","DateStart={POut.Date(DateTime.MinValue)},DateStop={POut.Date(DateTime.MinValue)}","writes the empty date" },
			new[] { "OpenPmsDentalBusiness/Data Interface/DatabaseMaintenances.cs","DateTL=DATE('0001-01-01')","writes the empty date" },
			new[] { "OpenPmsDentalBusiness/Data Interface/InsVerifies.cs","SET insverify.DateLastAssigned='0001-01-01'","writes the empty date" },
			new[] { "OpenPmsDentalBusiness/Data Interface/Procedures.cs","command+=\", DateComplete=\"+POut.Date(DateTime.MinValue)","writes the empty date" },
			new[] { "OpenPmsDentalBusiness/Data Interface/SupplyCountLines.cs","DateExpiry=\"+POut.Date(DateTime.MinValue)","writes the empty date" },
			new[] { "OpenPmsDentalBusiness/Data Interface/SupplyCounts.cs","DateTimeClosed=\"+POut.DateT(DateTime.MinValue)","writes the empty date" },
		};

		///<summary>The lines with such a comparison, without the comments.</summary>
		private static List<string> GetLines(string text) {
			text=Regex.Replace(text,@"^[ \t]*/\*.*?\*/",x => new string('\n',x.Value.Count(y => y=='\n')),RegexOptions.Singleline|RegexOptions.Multiline);
			List<string> listLines=text.Split('\n').Select(x => x.Trim()).Where(x => !x.StartsWith("//",StringComparison.Ordinal)).ToList();
			return listLines.Where(x => _regexExact.IsMatch(x)).ToList();
		}

		[TestMethod]
		public void NoSql_ComparesWithTheEmptyDateAlone() {
			string root=FixtureFolder.RepoRoot();
			List<string> listProblems=new List<string>();
			HashSet<string[]> hashSetUsed=new HashSet<string[]>();
			foreach(string path in new[] { "OpenPmsDental","OpenPmsDentalBusiness","WpfControlsOD","CodeBase","DataConnectionBase" }
				.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories)))
			{
				string pathRelative=path.Substring(root.Length+1).Replace('\\','/');
				if(Regex.IsMatch(pathRelative,@"/(bin|obj|Crud|ForkMigrations)/|/ConvertDatabases\w*\.cs$",RegexOptions.IgnoreCase)) {//what past versions did to a database stays as it was
					continue;
				}
				foreach(string line in GetLines(File.ReadAllText(path))) {
					string[] arrayRight=_arrayRight.FirstOrDefault(x => x[0]==pathRelative && line.Contains(x[1]));
					if(arrayRight==null) {
						listProblems.Add(pathRelative+": "+line);
					}
					else {
						hashSetUsed.Add(arrayRight);
					}
				}
			}
			listProblems.AddRange(_arrayRight.Where(x => !hashSetUsed.Contains(x)).Select(x => x[0]+": nothing any more with "+x[1]+"; take its row out of the list."));
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems),"An old row can hold 0000-00-00 for no date: use DbHelper.IsDateEmpty(column), or DbHelper.IsDate(column,date) for a date that can be "
				+"empty; a full list needs no date at all (docs/port-notes/EMPTY-DATES.md). An assignment, or right as it is: a row in the list of this test.");
		}

		///<summary>What was wrong in the places of EMPTY-DATES is found, and the right way is not.</summary>
		[TestMethod]
		public void TheScan_FindsTheFault_AndNotTheRightWay() {
			foreach(string line in new[] {
				"+\"AND (DateTerm='0001-01-01' OR \"+POut.Date(date)+\"<=DateTerm)\";",
				"+\"DateSentOrig=(CASE WHEN DateSentOrig = '0001-01-01' THEN \"",
				"+\"DateSentOrig=(CASE DateSentOrig WHEN '0001-01-01' THEN \"",
				"WHERE registrationkey.DateDisabled='0001-01-01'",
				"command+=\"AND DateProcComplete=\"+POut.Date(DateTime.MinValue)+\" \";",
				"WHERE (DateTimeDisabled>\"+POut.DateT(DateTime.Now)+\" OR DateTimeDisabled=\"+POut.DateT(DateTime.MinValue)+@\")",
				"+\"AND task.DateTimeFinished=\"+POut.DateT(new DateTime(1,1,1))+\" \"",
				"+$\"WHERE DateStop={POut.Date(DateTime.MinValue)}\"",
				"string command=\"SELECT * FROM labcase WHERE DateTStamp>=\"+POut.DateT(DateTime.MinValue)+\" \";",
				"+\"AND DateStop <> '0001-01-01' \"",
				"+\"AND DateStop IN ('0001-01-01','2026-01-01') \"",
				"OR YEAR(patient.Birthdate) = '0001') \";//minval year",
			}) {
				Assert.AreEqual(1,GetLines("{\r\n\t\t\t"+line+"\r\n}").Count,line);
				Assert.AreEqual(0,GetLines("{\r\n\t\t\t//"+line+"\r\n}").Count,"A comment: "+line);
				Assert.AreEqual(0,GetLines("{\r\n\t\t\t/*\r\n"+line+"\r\n*/\r\n}").Count,"A comment: "+line);
			}
			foreach(string line in new[] {
				"+\"AND (\"+DbHelper.IsDateEmpty(\"DateTerm\")+\" OR \"+POut.Date(date)+\"<=DateTerm)\";",
				"WHERE insverify.DateLastAssigned>'0001-01-01'",
				"+\"AND DateStop<='0001-01-01' \"",
				"COALESCE(MAX(statement.DateSent),'0001-01-01') AS lastStatement",
				"DateTest date NOT NULL DEFAULT '0001-01-01',",
			}) {
				Assert.AreEqual(0,GetLines(line).Count,line);
			}
		}
	}
}

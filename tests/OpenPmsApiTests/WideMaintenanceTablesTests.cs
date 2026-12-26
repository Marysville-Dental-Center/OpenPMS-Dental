// Database Maintenance's checks over every table (docs/port-notes/MA-ROUTE-TASKS.md, "Checks and tools over every table"; docs/specs/api-chart-clinical.md, section 9, number 88):
// the tables an area leaves to the API are the tables the program writes there (tests/ProjectFileTests/DirectWriters.tsv), so that a table routed later is not forgotten.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class WideMaintenanceTablesTests {
		///<summary>The tables of a track that no area leaves to the API, and why. One that is routed after all fails the test too.</summary>
		private static readonly Dictionary<string,string> _dictLeft=new Dictionary<string,string>(StringComparer.Ordinal) {
			["cdcrec cvx hcpcs icd10 loinc rxnorm snomed sop ucum codesystem"]="lists of codes that only the program's importer writes; they have no date and no note",
			["oidexternal"]="the identifiers of patients, appointments, procedures and medical labs are still written by HL7",
			["clinicerx ehrmeasure hiequeue orthochartlog"]="no save of the chart's area writes them",
			["custrefentry custreference"]="the customer references: the program writes them itself, and of the API only Merge Patients",
			["glidewellacct glidewellmsg"]="of the laboratory interface, which writes them itself",
			["documentmisc eformimportrule"]="stay direct: neither is of the images' area's saves (MA-ROUTE-FORMS)",
			["carecreditwebresponse payconnectresponseweb xwebresponse"]="of the card companies' web forms, whose answers the program writes itself",
			["dashboardar"]="the aging of a day, no save of the accounting area",
			["preference clinicpref"]="saved by name, each value checked by its own rule: no check over every table looks at them",
			["securitylog securityloghash entrylog dbmlog"]="only the Audit Trail's own reader and writers touch them; a zero date in them stays as it is (DatabaseMaintenances.DatesNoZeros)",
			["activeinstance databasemaintenance forkreleasepart loginattempt terminalactive updatehistory"]="what a running program keeps of itself",
			["centralconnection connectiongroup conngroupattach"]="the Central Manager's, which this program does not write",
			["hl7msg"]="queued inside other areas' saves and by the HL7 service; of the setup lists only its note",
			["wikilisthist wikipage wikipagehist"]="the wiki is not routed: it goes (docs/specs/wiki-removal.md)",
		};

		[TestMethod]
		public void EveryTableAnAreaWrites_IsLeftToTheApi() {
			Dictionary<string,ApiArea[]> dictTracks=new Dictionary<string,ApiArea[]> { ["M-B"]=new[] { ApiArea.Procedures },["M-C"]=new[] { ApiArea.Patients },["M-D"]=new[] { ApiArea.Appointments },
				["M-G"]=new[] { ApiArea.Clinical,ApiArea.Images },["M-H"]=new[] { ApiArea.Images },["M-I"]=new[] { ApiArea.TasksCommlog },["M-J"]=new[] { ApiArea.Ledger },
				["M-L"]=new[] { ApiArea.Accounting,ApiArea.Supplies,ApiArea.TimeClock },["M-A"]=new[] { ApiArea.SetupLists },["M-E"]=new[] { ApiArea.TreatmentPlans },
				["M-F"]=new ApiArea[0],["M-K"]=new[] { ApiArea.Security },["routed"]=new[] { ApiArea.Email,ApiArea.Appointments,ApiArea.Ledger,ApiArea.SetupLists } };
			//Of these the operations look at the tables with a date alone. Insurance setup and claims have lists of their own (M-F, routed).
			string[] arrayTracksDatesOnly={ "M-A","M-E","M-F","M-K","routed" };
			HashSet<string> hashSetWithDate=GetTablesWithDate();
			Assert.IsTrue(hashSetWithDate.Count>200 && hashSetWithDate.Contains("recall") && !hashSetWithDate.Contains("emailattach"));
			Func<ApiArea,bool>? funcWas=ApiRouting.FuncIsRoutedOverride;
			ApiRouting.FuncIsRoutedOverride=x => true;
			List<WideArea> listWideAreas;
			try {
				listWideAreas=WideMaintenance.GetAreas(DbmMode.Fix);
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=funcWas;
			}
			HashSet<string> hashSetLeft=_dictLeft.Keys.SelectMany(x => x.Split(' ')).ToHashSet(StringComparer.Ordinal);
			List<string> listMissing=new List<string>();
			List<string> listNoGap=new List<string>();
			HashSet<string> hashSetWritten=new HashSet<string>(StringComparer.Ordinal);
			foreach(string[] arrayFields in File.ReadAllLines(Path.Combine(ApiAreaTests.FindRepoRoot(),"tests","ProjectFileTests","DirectWriters.tsv"))
				.Where(x => x!="" && x[0]!='#').Select(x => x.Split('\t')))
			{
				hashSetWritten.Add(arrayFields[1]);
				if(!dictTracks.TryGetValue(arrayFields[0],out ApiArea[]? arrayAreas)) {
					continue;
				}
				bool isThere=listWideAreas.Any(x => arrayAreas.Contains(x.Area) && x.HasTable(arrayFields[1]))
					|| ((arrayFields[0]=="M-F" || arrayFields[0]=="routed") && (InsuranceMaintenance.IsAreaTable(arrayFields[1]) || ClaimsMaintenanceRouted.IsAreaTable(arrayFields[1])));
				if(arrayTracksDatesOnly.Contains(arrayFields[0]) && !hashSetWithDate.Contains(arrayFields[1])) {
					continue;
				}
				if(!isThere && !hashSetLeft.Contains(arrayFields[1])) {
					listMissing.Add(arrayFields[0]+" "+arrayFields[1]);
				}
				if(isThere && hashSetLeft.Contains(arrayFields[1])) {
					listNoGap.Add(arrayFields[1]);
				}
			}
			Assert.AreEqual("",string.Join(", ",listMissing),"Routed, but the program's own check would still write them (Api/WideMaintenance.cs).");
			Assert.AreEqual("",string.Join(", ",listNoGap),"Named as a gap, and there.");
			Assert.AreEqual("",string.Join(", ",hashSetLeft.Where(x => !hashSetWritten.Contains(x))),"No longer in DirectWriters.tsv.");
			Assert.AreEqual("",string.Join(", ",listWideAreas.SelectMany(x => x.Tables).GroupBy(x => x).Where(x => x.Count()>1).Select(x => x.Key)),"One writer for each table.");
			Assert.AreEqual("",string.Join(", ",listWideAreas.SelectMany(x => x.Tables).Where(x => InsuranceMaintenance.IsAreaTable(x) || ClaimsMaintenanceRouted.IsAreaTable(x))),
				"One writer for each table.");
			Assert.AreEqual("",string.Join(", ",new[] { "insbluebooklog" }.Where(x => InsuranceMaintenance.IsAreaTable(x) || !ClaimsMaintenanceRouted.IsAreaTable(x))),"Written with an estimate: the claims'.");
		}

		///<summary>The tables with a date, a time or a time stamp, by the script of a new database.</summary>
		private static HashSet<string> GetTablesWithDate() {
			HashSet<string> hashSetTables=new HashSet<string>(StringComparer.Ordinal);
			string tableName="";
			foreach(string line in File.ReadLines(Path.Combine(ApiAreaTests.FindRepoRoot(),"db","init","new-database.sql"))) {
				Match match=Regex.Match(line,@"^CREATE TABLE (?:IF NOT EXISTS )?`(\w+)`");
				if(match.Success) {
					tableName=match.Groups[1].Value;
				}
				else if(Regex.IsMatch(line,@"^\s+`\w+` (date|datetime|timestamp)\b")) {
					hashSetTables.Add(tableName);
				}
			}
			return hashSetTables;
		}
	}
}

// READS-G10: the letters (docs/port-notes/READS-TP.md, "Letters"): what a letter merge writes of a patient, and a chart letter as it is stored.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using DbDocument=OpenPmsDentalBusiness.Document;
using DbLetterMerge=OpenPmsDentalBusiness.LetterMerge;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace ApiTrialTests.Reads {
	public static class LetterReads {
		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Letter Merge, what a letter says of a patient") { Operations=new[] { ApiOperations.GetLetterMergeData },
				Rights=new[] { EnumPermType.AppointmentsModule,EnumPermType.FamilyModule,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ChartModule,EnumPermType.ImagingModule,EnumPermType.ManageModule },
				Cases=x => GetPatNums(x).Select(y => new ReadCase("PatNum "+y,() => ShowLetter(y),() => ShowLetter(y))) };
			yield return new ReadTrial("Chart letter, as it is stored now") { Operations=new[] { ApiOperations.GetChartLetter },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => x.GetNums("SELECT DocNum FROM document INNER JOIN patient ON patient.PatNum=document.PatNum WHERE ChartLetterStatus>0 AND patient.PatStatus!="+(int)PatientStatus.Archived+" ORDER BY DocNum LIMIT 12")
					.Select(y => new ReadCase("DocNum "+y,() => ShowChartLetter(Documents.GetByNum(y,doReturnNullIfNotFound:true)),() => ShowChartLetter(ChartLetterSaves.Get(y)))) };
			yield return new ReadTrial("Chart letters, the hashes of a patient's") { Covers=new[] { "ChartLetters.GetHashTableForPatient" },Operations=new[] { ApiOperations.ListChartLetters },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => x.GetNums("SELECT document.PatNum FROM document INNER JOIN patient ON patient.PatNum=document.PatNum WHERE ChartLetterStatus>0 AND patient.PatStatus!="+(int)PatientStatus.Archived
						+" GROUP BY document.PatNum ORDER BY COUNT(*) DESC,document.PatNum LIMIT 5")
					.Select(y => new ReadCase("PatNum "+y,() => ChartLetters.GetHashTableForPatient(y)) { Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } }) };
			yield return new ReadTrial("ProcLingualClassVs.GetProcNumsForProcs") { Operations=new[] { ApiRowTables.Get<DbProcedure>().List! },
				Rights=new[] { EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AppointmentsModule,EnumPermType.AccountModule },
				Cases=x => new[] { new ReadCase("lingual surfaces",() => ShowNums(ProcLingualClassVs.GetProcNumsForProcs(x.GetNums("(SELECT ProcNum FROM proclingualclassv ORDER BY ProcNum DESC LIMIT 20) UNION "
					+"(SELECT ProcNum FROM procedurelog WHERE Surf LIKE '%L%' AND ProcStatus!="+(int)ProcStat.D+" ORDER BY ProcNum DESC LIMIT 20)").ToList()))) } };
			yield return new ReadTrial("The links of a group note") { Operations=new[] { ApiOperations.GetProcedureGroupNote },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => ChartReads.GetGroupNums(x).Select(y => new ReadCase("ProcNum "+y,() => ShowLinks(y))) };
		}

		///<summary>Who came from a referral, has a saved plan, insurance, a recall that is due, a scheduled or a planned appointment, a race; and one with nothing.</summary>
		private static List<long> GetPatNums(ReadData readData) {
			List<long> listPatNums=new List<long>();
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			Add("SELECT DISTINCT PatNum FROM refattach WHERE RefType="+(int)ReferralType.RefFrom+" ORDER BY PatNum LIMIT 4");
			Add("SELECT PatNum FROM treatplan WHERE TPStatus="+(int)TreatPlanStatus.Saved+" GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 4");
			Add("SELECT DISTINCT PatNum FROM patplan WHERE Ordinal=1 ORDER BY PatNum LIMIT 4");
			Add("SELECT DISTINCT PatNum FROM recall WHERE DateDue>'1880-01-01' ORDER BY PatNum LIMIT 4");
			Add("SELECT DISTINCT PatNum FROM appointment WHERE AptStatus="+(int)ApptStatus.Planned+" ORDER BY PatNum LIMIT 3");
			Add("SELECT DISTINCT PatNum FROM patientrace ORDER BY PatNum LIMIT 3");
			Add("SELECT PatNum FROM patient WHERE NOT EXISTS(SELECT 1 FROM patplan WHERE patplan.PatNum=patient.PatNum) AND NOT EXISTS(SELECT 1 FROM refattach WHERE refattach.PatNum=patient.PatNum) ORDER BY PatNum LIMIT 1");
			HashSet<long> hashSetShown=new HashSet<long>(readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus!="+(int)PatientStatus.Archived));
			return listPatNums.Distinct().Where(x => hashSetShown.Contains(x)).ToList();
		}

		///<summary>As it is written: by the letter of the made-up rows that has every field.</summary>
		private static DataTable ShowLetter(long patNum) {
			DbLetterMerge letterMerge=LetterMerges.GetWhere(x => x.Fields.Contains("NextSchedAppt")).OrderBy(x => x.LetterMergeNum).First();
			DataTable table=FormQuery.MakeReadable(LetterMergesQueries.GetLetterMergeInfo(new DbPatient { PatNum=patNum },letterMerge),null,false);
			DataTable tableFields=new DataTable("Fields");
			tableFields.Columns.Add("Field",typeof(object));
			tableFields.Columns.Add("Text",typeof(object));
			foreach(KeyValuePair<string,string> pair in LetterMergesQueries.GetMergeValues(letterMerge,table)) {
				tableFields.Rows.Add(pair.Key,pair.Value);
			}
			return tableFields;
		}

		private static DataTable ShowNums(IEnumerable<long> enumerableNums) {
			DataTable table=new DataTable("Numbers");
			table.Columns.Add("Num",typeof(long));
			enumerableNums.OrderBy(x => x).ToList().ForEach(x => table.Rows.Add(x));
			return table;
		}

		///<summary>In their order, which is that of a signature's text.</summary>
		private static DataTable ShowLinks(long groupNum) {
			DataTable table=new DataTable("Links");
			table.Columns.Add("ProcGroupItemNum",typeof(long));
			table.Columns.Add("ProcNum",typeof(long));
			ProcGroupItems.GetForGroup(groupNum).ForEach(x => table.Rows.Add(x.ProcGroupItemNum,x.ProcNum));
			return table;
		}

		private static DataTable ShowChartLetter(DbDocument? document) {
			DataTable table=new DataTable("Letter");
			foreach(string column in new[] { "DocNum","PatNum","DateCreated","Description","ProvNum","UserNum","FileName","Status","Hash" }) {
				table.Columns.Add(column,typeof(object));
			}
			if(document!=null) {
				table.Rows.Add(document.DocNum,document.PatNum,document.DateCreated,document.Description,document.ProvNum,document.UserNum,document.FileName,ChartLetters.GetStatus(document),document.ChartLetterHash);
			}
			return table;
		}
	}
}

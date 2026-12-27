// The queries that take the server several milliseconds although they return few rows, each beside the same question asked another way: the
// time, and how many temporary tables the server wrote to its disk for it. A temporary table with a text column (a note) cannot stay in memory.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;

namespace PerfTests {
	[TestClass]
	public class PerfQueryTests {
		[TestMethod]
		public void CompareQueries() {
			PerfEnv.RequireOn();
			using PerfDb perfDb=new PerfDb();
			using MySqlConnection connection=PerfDb.Open(perfDb.Name);
			const string FAMILY="(2599,2600,2601)";
			const string SUBS="SELECT InsSubNum FROM inssub WHERE Subscriber IN "+FAMILY+" UNION SELECT InsSubNum FROM patplan WHERE PatNum IN "+FAMILY;
			string subNums=GetNumbers(connection,SUBS);
			string procNums=GetNumbers(connection,"SELECT ProcNum FROM procedurelog p INNER JOIN appointment a ON a.AptNum=p.AptNum WHERE DATE(a.AptDateTime)=CURDATE()");
			const string DAY="AdjDate=CURDATE() AND PatNum IN(SELECT PatNum FROM appointment WHERE AptDateTime BETWEEN CURDATE() AND DATE_ADD(CURDATE(),INTERVAL 1 DAY) "
				+"AND AptStatus IN (1,2,5,7,8) AND Op IN(8,7,6,5,4,3,2,1))";
			const string SCHEDULE="FROM schedule LEFT JOIN scheduleop ON schedule.ScheduleNum=scheduleop.ScheduleNum WHERE SchedDate=CURDATE() "
				+"AND (scheduleop.OperatoryNum IN (8,7,6,5,4,3,2,1) OR scheduleop.OperatoryNum IS NULL)";
			List<(string Name,string Sql)> listQueries=new List<(string,string)> {
				("InsSubs.RefreshForFam: as it is","SELECT D.* FROM inssub D,((SELECT A.InsSubNum FROM inssub A WHERE A.Subscriber IN "+FAMILY+") UNION (SELECT B.InsSubNum "
					+"FROM inssub B,patplan P WHERE B.InsSubNum=P.InsSubNum AND P.PatNum IN "+FAMILY+")) C WHERE D.InsSubNum=C.InsSubNum ORDER BY DateEffective"),
				("InsSubs.RefreshForFam: sorted by the program","SELECT D.* FROM inssub D,((SELECT A.InsSubNum FROM inssub A WHERE A.Subscriber IN "+FAMILY+") UNION (SELECT B.InsSubNum "
					+"FROM inssub B,patplan P WHERE B.InsSubNum=P.InsSubNum AND P.PatNum IN "+FAMILY+")) C WHERE D.InsSubNum=C.InsSubNum"),
				("InsSubs.RefreshForFam: by number","SELECT * FROM inssub WHERE InsSubNum IN ("+subNums+") ORDER BY DateEffective"),
				("Adjustments of the day: as it is","SELECT * FROM adjustment WHERE "+DAY+" UNION SELECT * FROM adjustment WHERE ProcNum IN("+procNums+")"),
				("Adjustments of the day: OR","SELECT * FROM adjustment WHERE ("+DAY+") OR ProcNum IN("+procNums+")"),
				("Adjustments of the day: UNION of numbers","SELECT * FROM adjustment WHERE AdjNum IN (SELECT AdjNum FROM (SELECT AdjNum FROM adjustment WHERE "+DAY
					+" UNION SELECT AdjNum FROM adjustment WHERE ProcNum IN("+procNums+")) n)"),
				("Schedules.GetPeriodSchedule: as it is","SELECT schedule.ScheduleNum,StartTime,Note,GROUP_CONCAT(DISTINCT scheduleop.OperatoryNum SEPARATOR ',') Ops "
					+SCHEDULE+" GROUP BY ScheduleNum ORDER BY StartTime"),
				("Schedules.GetPeriodSchedule: grouped by the program","SELECT schedule.ScheduleNum,StartTime,Note,scheduleop.OperatoryNum "+SCHEDULE),
			};
			StringBuilder stringBuilder=new StringBuilder("query\trows\tmedianMs\tminMs\ttempTables\ttempTablesOnDisk\r\n");
			foreach((string name,string sql) in listQueries) {
				List<double> listMs=new List<double>();
				int rows=0;
				(long all,long onDisk)=GetTempTables(connection);
				const int COUNT=21;
				for(int i=0;i<COUNT;i++) {
					Stopwatch stopwatch=Stopwatch.StartNew();
					rows=0;
					using(MySqlCommand command=new MySqlCommand(sql,connection)) {
						using MySqlDataReader reader=command.ExecuteReader();
						while(reader.Read()) {
							rows++;
						}
					}
					listMs.Add(stopwatch.Elapsed.TotalMilliseconds);
				}
				(long allAfter,long onDiskAfter)=GetTempTables(connection);
				listMs.Sort();
				stringBuilder.Append(string.Join("\t",name,rows,listMs[COUNT/2].ToString("0.00",CultureInfo.InvariantCulture),listMs[0].ToString("0.00",CultureInfo.InvariantCulture),
					((allAfter-all)/(double)COUNT).ToString("0.0",CultureInfo.InvariantCulture),((onDiskAfter-onDisk)/(double)COUNT).ToString("0.0",CultureInfo.InvariantCulture))+"\r\n");
			}
			File.WriteAllText(PerfEnv.GetOutFile("compare-queries.tsv"),stringBuilder.ToString());
		}

		private static string GetNumbers(MySqlConnection connection,string sql) {
			List<string> listNumbers=new List<string>();
			using MySqlCommand command=new MySqlCommand(sql,connection);
			using MySqlDataReader reader=command.ExecuteReader();
			while(reader.Read()) {
				listNumbers.Add(Convert.ToInt64(reader.GetValue(0),CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
			}
			return listNumbers.Count==0 ? "0" : string.Join(",",listNumbers);
		}

		///<summary>The session's counts: temporary tables, and those of them on the server's disk. SHOW itself makes one in memory.</summary>
		private static (long All,long OnDisk) GetTempTables(MySqlConnection connection) {
			Dictionary<string,long> dictValues=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
			using MySqlCommand command=new MySqlCommand("SHOW SESSION STATUS LIKE 'Created_tmp%tables'",connection);
			using MySqlDataReader reader=command.ExecuteReader();
			while(reader.Read()) {
				dictValues[reader.GetString(0)]=long.Parse(reader.GetString(1),CultureInfo.InvariantCulture);
			}
			return (dictValues["Created_tmp_tables"],dictValues["Created_tmp_disk_tables"]);
		}
	}
}

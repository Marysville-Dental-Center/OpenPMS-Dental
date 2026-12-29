// READS-G10: the Audit Trail and the audit buttons of the windows of one record (docs/port-notes/READS-AUDIT.md; docs/specs/api-reads.md, section 3.5).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests.Reads {
	public static class AuditReads {
		private const int COUNT=3;

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Audit Trail") { Covers=new[] { "AuditTrails.GetTrail" },Operations=new[] { ApiOperations.GetAuditTrail },Rights=new[] { EnumPermType.AuditTrail },Writes=new[] { EnumPermType.AuditTrail },
				Cases=x => GetFilters(x).Select(y => new ReadCase(y.name,() => Open(y.filter)) { Rules=GetRules() }) };
			yield return MakeRecord(AuditRecordKind.Appointment,"appointment","AptNum",EnumPermType.ViewAppointmentAuditTrail);
			yield return MakeRecord(AuditRecordKind.Prescription,"rxpat","RxNum",EnumPermType.ChartModule);
			yield return MakeRecord(AuditRecordKind.ChartLetter,"document","DocNum",EnumPermType.ChartModule);
			yield return MakeRecord(AuditRecordKind.OrthoChart,"patient","PatNum",EnumPermType.ChartModule,EnumPermType.AppointmentsModule);
			yield return MakeRecord(AuditRecordKind.Document,"document","DocNum",EnumPermType.ImagingModule,EnumPermType.ChartModule);
			yield return MakeRecord(AuditRecordKind.ProcedureCode,"procedurecode","CodeNum",EnumPermType.ProcCodeEdit);
			yield return MakeRecord(AuditRecordKind.EhrMeasureEvent,"","",EnumPermType.EhrMeasureEventEdit);
		}

		///<summary>A line has no number of its own. Those of one second come in any order.</summary>
		private static ReadRules GetRules() {
			return new ReadRules { OrderColumns={ [ReadResult.NAME]=nameof(AuditLine.LogDateTime) } };
		}

		///<summary>As the menu opens the window: the line "Audit Trail" is the program's own, or the API's.</summary>
		private static List<AuditLine> Open(AuditTrailFilter auditTrailFilter) {
			List<AuditLine> listAuditLines=AuditTrails.GetTrail(auditTrailFilter);
			if(!AuditTrails.IsOpeningRecordedByApi()) {
				SecurityLogs.MakeLogEntry(EnumPermType.AuditTrail,0,"Audit Trail");
			}
			return listAuditLines;
		}

		///<summary>To yesterday, as the trial itself adds lines today. The newest 500, and all of a patient, a user, a permission, a source, and with the time of the last edit.</summary>
		private static IEnumerable<(string name,AuditTrailFilter filter)> GetFilters(ReadData readData) {
			DateTime dateTo=readData.Now.Date.AddDays(-1);
			string where=" FROM securitylog WHERE LogDateTime>='1880-01-01' AND LogDateTime<'"+dateTo.AddDays(1).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"'";
			AuditTrailFilter Make() => new AuditTrailFilter { DateFrom=new DateTime(1990,1,1),DateTo=dateTo };
			AuditTrailFilter auditTrailFilter=Make();
			auditTrailFilter.Rows=500;
			yield return ("the newest 500",auditTrailFilter);
			foreach(DateTime date in readData.GetDates("SELECT DATE(LogDateTime)"+where+" GROUP BY DATE(LogDateTime) ORDER BY COUNT(*) DESC,DATE(LogDateTime) LIMIT "+COUNT)) {
				yield return ("the day "+date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),new AuditTrailFilter { DateFrom=date,DateTo=date });
			}
			foreach(long patNum in readData.GetNums("SELECT PatNum"+where+" AND PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+COUNT)) {
				auditTrailFilter=Make();
				auditTrailFilter.PatNum=patNum;
				yield return ("PatNum "+patNum,auditTrailFilter);
			}
			foreach(long userNum in readData.GetNums("SELECT UserNum"+where+" GROUP BY UserNum ORDER BY COUNT(*) DESC,UserNum LIMIT "+COUNT).Append(0).Distinct()) {
				auditTrailFilter=Make();
				auditTrailFilter.UserNum=userNum;
				yield return ("UserNum "+userNum,auditTrailFilter);
			}
			foreach(long permType in readData.GetNums("SELECT PermType"+where+" GROUP BY PermType ORDER BY COUNT(*) DESC,PermType LIMIT "+COUNT).Where(x => x!=0 && Enum.IsDefined((EnumPermType)x))) {
				auditTrailFilter=Make();
				auditTrailFilter.PermType=(EnumPermType)permType;
				yield return ("PermType "+(EnumPermType)permType,auditTrailFilter);
			}
			foreach(LogSources logSources in new[] { LogSources.None,LogSources.WebSched }) {
				auditTrailFilter=Make();
				auditTrailFilter.LogSource=logSources;
				yield return ("LogSource "+logSources,auditTrailFilter);
			}
			auditTrailFilter=Make();
			auditTrailFilter.DatePreviousFrom=new DateTime(1990,1,1);
			auditTrailFilter.DatePreviousTo=dateTo;
			yield return ("with a last edit",auditTrailFilter);
		}

		///<summary>The records with the most lines, and the table's first two, which may have none. table: "" for the kind that is not of one record.</summary>
		private static ReadTrial MakeRecord(AuditRecordKind auditRecordKind,string table,string columnKey,params EnumPermType[] arrayRights) {
			return new ReadTrial("Audit of one record, "+auditRecordKind) { Covers=new[] { "AuditTrails.GetRecord" },Operations=new[] { ApiOperations.GetRecordAuditTrail },Rights=arrayRights,
				Cases=x => {
					if(table=="") {
						return new[] { new ReadCase("all",() => AuditTrails.GetRecord(auditRecordKind,0,0)) { Rules=GetRules() } };
					}
					string columnLog=auditRecordKind==AuditRecordKind.OrthoChart ? "PatNum" : "FKey";
					return x.GetNums("SELECT "+columnLog+" FROM securitylog WHERE "+columnLog+">0 AND PermType IN ("+string.Join(",",AuditTrails.GetPermissions(auditRecordKind).Select(y => (int)y))+")"
							+" GROUP BY "+columnLog+" ORDER BY COUNT(*) DESC,"+columnLog+" LIMIT "+COUNT)
						.Concat(x.GetNums("SELECT "+columnKey+" FROM "+table+" ORDER BY "+columnKey+" LIMIT 2")).Distinct().Select(key => {
							long patNum=0;
							if(auditRecordKind==AuditRecordKind.OrthoChart) {
								patNum=key;
							}
							else if(auditRecordKind==AuditRecordKind.Appointment || auditRecordKind==AuditRecordKind.Prescription || auditRecordKind==AuditRecordKind.ChartLetter) {
								patNum=x.GetNums("SELECT PatNum FROM "+table+" WHERE "+columnKey+"="+key).FirstOrDefault();//0: the record is deleted, and no window can ask for its lines
							}
							return (key,patNum);
						}).Where(y => y.patNum>0 || auditRecordKind==AuditRecordKind.Document || auditRecordKind==AuditRecordKind.ProcedureCode)
						.Select(y => new ReadCase(columnKey+" "+y.key,() => AuditTrails.GetRecord(auditRecordKind,y.patNum,auditRecordKind==AuditRecordKind.OrthoChart ? 0 : y.key)) { Rules=GetRules() });
				} };
		}
	}
}

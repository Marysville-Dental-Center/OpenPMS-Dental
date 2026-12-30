// The lines of the audit trail that the Audit Trail and the audit buttons of seven windows show (docs/specs/api-reads.md, section 3.5): from the OpenPMS API (getAuditTrail,
// getRecordAuditTrail) when the area is read through it, from the database as before when it is not.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDentalBusiness {
	///<summary>One line as the windows show it, in words: the API may name a permission or a source that this program does not know.</summary>
	public class AuditLine {
		public DateTime LogDateTime;
		///<summary>The permission's name (EnumPermType).</summary>
		public string PermName="";
		///<summary>As this user may see it (AuditTrailText).</summary>
		public string LogText="";
		///<summary>0 for no user.</summary>
		public long UserNum;
		///<summary>Null when no user is known: each window has its own word for it.</summary>
		public string? UserName;
		///<summary>PatNum-Name; blank for no patient.</summary>
		public string PatientText="";
		public string CompName="";
		///<summary>The source's name (LogSources).</summary>
		public string SourceName="";
		///<summary>MinValue for none.</summary>
		public DateTime DateTPrevious;
		///<summary>Of a line of the ortho chart (OrthoChartEditFull), the date of service that its text names. MinValue for none.</summary>
		public DateTime DateService;
	}

	///<summary>The filters of the Audit Trail.</summary>
	public class AuditTrailFilter {
		public DateTime DateFrom;
		public DateTime DateTo;
		///<summary>MinValue: not filtered.</summary>
		public DateTime DatePreviousFrom;
		///<summary>Null: not filtered.</summary>
		public DateTime? DatePreviousTo;
		///<summary>None: all.</summary>
		public EnumPermType PermType;
		///<summary>0: all.</summary>
		public long PatNum;
		///<summary>Null: all. 0: the lines without a user.</summary>
		public long? UserNum;
		///<summary>Null: all. None: the lines without a source.</summary>
		public LogSources? LogSource;
		///<summary>How many lines at most, the newest. 0: all.</summary>
		public int Rows;
	}

	///<summary>What a record is whose lines a window's audit button shows.</summary>
	public enum AuditRecordKind {
		///<summary>Of a patient, by AptNum.</summary>
		Appointment,
		///<summary>Of a patient, by RxNum.</summary>
		Prescription,
		///<summary>Of a patient, by DocNum.</summary>
		ChartLetter,
		///<summary>The whole ortho chart of a patient, with the patient's fields.</summary>
		OrthoChart,
		///<summary>By DocNum.</summary>
		Document,
		///<summary>By CodeNum.</summary>
		ProcedureCode,
		///<summary>All changed measure events.</summary>
		EhrMeasureEvent,
	}

	public static class AuditTrails {
		///<summary>The most lines of one answer.</summary>
		public const int ROWS_PER_CALL=1000;

		#region The Audit Trail
		///<summary>Whether opening the Audit Trail is recorded by the API, which writes "Audit Trail" into the log before it answers. False: the program writes it. Asks nothing.</summary>
		public static bool IsOpeningRecordedByApi() {
			return ApiRouting.FuncIsReadRoutedOverride!=null ? ApiRouting.FuncIsReadRoutedOverride(ApiArea.Security) : ApiRouting.AreasReadInThisBuild.Contains(ApiArea.Security);
		}

		///<summary>The lines for the filters, oldest first. Throws ApiException, or as SecurityLogs.Refresh.</summary>
		public static List<AuditLine> GetTrail(AuditTrailFilter filter) {
			if(ApiRouting.IsReadRouted(ApiArea.Security)) {
				List<(string name,string value)> listQuery=new List<(string name,string value)>();
				listQuery.Add(("DateFrom",ToText(filter.DateFrom)));
				listQuery.Add(("DateTo",ToText(filter.DateTo)));
				if(filter.DatePreviousFrom.Year>=1880) {
					listQuery.Add(("DatePreviousFrom",ToText(filter.DatePreviousFrom)));
				}
				if(filter.DatePreviousTo!=null) {
					listQuery.Add(("DatePreviousTo",ToText(filter.DatePreviousTo.Value)));
				}
				if(filter.PatNum!=0) {
					listQuery.Add(("PatNum",ToText(filter.PatNum)));
				}
				if(filter.PermType!=EnumPermType.None) {
					listQuery.Add(("PermType",filter.PermType.ToString()));
				}
				if(filter.UserNum!=null) {
					listQuery.Add(("UserNum",ToText(filter.UserNum.Value)));
				}
				if(filter.LogSource!=null) {
					listQuery.Add(("LogSource",filter.LogSource.Value.ToString()));
				}
				return ReadLines(ApiOperations.GetAuditTrail,listQuery,filter.Rows);
			}
			SecurityLog[] arraySecurityLogs=ReportsComplex.RunFuncOnReportServer(() => SecurityLogs.Refresh(filter.DateFrom,filter.DateTo,filter.PermType,filter.PatNum,filter.DatePreviousFrom,
				filter.DatePreviousTo??DateTime.Today,filter.Rows,filter.UserNum??-1,filter.LogSource==null ? -1 : (int)filter.LogSource.Value),
				Prefs.GetBoolNoCache(PrefName.AuditTrailUseReportingServer));
			return arraySecurityLogs.Select(FromDatabase).ToList();
		}
		#endregion The Audit Trail

		#region One record
		///<summary>The permissions whose lines the kind's window shows.</summary>
		public static List<EnumPermType> GetPermissions(AuditRecordKind auditRecordKind) {
			switch(auditRecordKind) {
				case AuditRecordKind.Appointment:
					return new List<EnumPermType> { EnumPermType.AppointmentCreate,EnumPermType.AppointmentEdit,EnumPermType.AppointmentMove,EnumPermType.AppointmentCompleteEdit,
						EnumPermType.ApptConfirmStatusEdit };
				case AuditRecordKind.Prescription:
					return new List<EnumPermType> { EnumPermType.RxCreate,EnumPermType.RxEdit };
				case AuditRecordKind.ChartLetter:
					return new List<EnumPermType> { EnumPermType.ImageCreate,EnumPermType.ImageEdit,EnumPermType.ImageDelete };
				case AuditRecordKind.OrthoChart:
					return new List<EnumPermType> { EnumPermType.OrthoChartEditFull,EnumPermType.PatientFieldEdit };
				case AuditRecordKind.Document:
					return new List<EnumPermType> { EnumPermType.ImageEdit,EnumPermType.ImageDelete,EnumPermType.ImageCreate,EnumPermType.ImageExport,EnumPermType.ImageSignatureCreate,
						EnumPermType.SignedImageEdit };
				case AuditRecordKind.ProcedureCode:
					return new List<EnumPermType> { EnumPermType.ProcFeeEdit };
				case AuditRecordKind.EhrMeasureEvent:
					return new List<EnumPermType> { EnumPermType.EhrMeasureEventEdit };
				default:
					throw new ArgumentOutOfRangeException(nameof(auditRecordKind));
			}
		}

		///<summary>Whether the kind's lines are those of one patient.</summary>
		private static bool HasPatNum(AuditRecordKind auditRecordKind) {
			return auditRecordKind==AuditRecordKind.Appointment || auditRecordKind==AuditRecordKind.Prescription || auditRecordKind==AuditRecordKind.ChartLetter
				|| auditRecordKind==AuditRecordKind.OrthoChart;
		}

		///<summary>Whether the kind's lines are those of one record's number.</summary>
		private static bool HasKey(AuditRecordKind auditRecordKind) {
			return auditRecordKind!=AuditRecordKind.OrthoChart && auditRecordKind!=AuditRecordKind.EhrMeasureEvent;
		}

		///<summary>The lines of one record, oldest first. patNum and key are 0 for a kind that has none. Throws ApiException, or as SecurityLogs.Refresh.</summary>
		public static List<AuditLine> GetRecord(AuditRecordKind auditRecordKind,long patNum,long key) {
			if(ApiRouting.IsReadRouted(ApiArea.Security)) {
				List<(string name,string value)> listQuery=new List<(string name,string value)> { ("Kind",auditRecordKind.ToString()) };
				if(HasPatNum(auditRecordKind)) {
					if(patNum==0) {
						return new List<AuditLine>();
					}
					listQuery.Add(("PatNum",ToText(patNum)));
				}
				if(HasKey(auditRecordKind)) {
					if(key==0) {//Not saved yet: it has no lines.
						return new List<AuditLine>();
					}
					listQuery.Add(("Key",ToText(key)));
				}
				return ReadLines(ApiOperations.GetRecordAuditTrail,listQuery,0);
			}
			if(auditRecordKind==AuditRecordKind.OrthoChart) {
				return SecurityLogs.Refresh(patNum,new List<EnumPermType> { EnumPermType.OrthoChartEditFull },null)
					.Concat(SecurityLogs.Refresh(new DateTime(1,1,1),DateTime.Today,EnumPermType.PatientFieldEdit,patNum,DateTime.MinValue,DateTime.Today))
					.Select(FromDatabase).ToList();
			}
			return SecurityLogs.Refresh(patNum,GetPermissions(auditRecordKind),key).Select(FromDatabase).ToList();
		}
		#endregion One record

		#region Lines
		private static AuditLine FromDatabase(SecurityLog securityLog) {
			AuditLine auditLine=FromLog(securityLog);
			auditLine.UserName=Userods.GetUser(securityLog.UserNum)?.UserName;//Null for a line that no user made (Web Sched), and from old bugs.
			return auditLine;
		}

		///<summary>A row of the database in words, but for the user's name, which is in no row.</summary>
		public static AuditLine FromLog(SecurityLog securityLog) {
			AuditLine auditLine=new AuditLine();
			auditLine.LogDateTime=securityLog.LogDateTime;
			auditLine.PermName=securityLog.PermType.ToString();
			auditLine.LogText=AuditTrailText.GetShown(securityLog);
			auditLine.UserNum=securityLog.UserNum;
			auditLine.PatientText=securityLog.PatientName??"";
			auditLine.CompName=securityLog.CompName??"";
			auditLine.SourceName=securityLog.LogSource.ToString();
			auditLine.DateTPrevious=securityLog.DateTPrevious;
			if(securityLog.PermType==EnumPermType.OrthoChartEditFull) {
				auditLine.DateService=OrthoCharts.GetOrthoDateFromLog(securityLog);
			}
			return auditLine;
		}

		private static AuditLine FromApi(AuditTrailLine auditTrailLine) {
			AuditLine auditLine=new AuditLine();
			auditLine.LogDateTime=PracticeClock.FromApi(auditTrailLine.LogDateTime);
			auditLine.PermName=auditTrailLine.PermType??"";
			auditLine.LogText=AuditTrailText.GetShown(auditLine.PermName,auditTrailLine.LogText);
			auditLine.UserNum=auditTrailLine.UserNum??0;
			auditLine.UserName=auditTrailLine.UserName;
			if((auditTrailLine.PatNum??0)!=0) {
				auditLine.PatientText=ToText(auditTrailLine.PatNum!.Value)+"-"+(auditTrailLine.PatientName??"");
			}
			auditLine.CompName=auditTrailLine.CompName??"";
			auditLine.SourceName=auditTrailLine.LogSource??"";
			auditLine.DateTPrevious=PracticeClock.FromApi(auditTrailLine.DateTPrevious);
			if(auditTrailLine.DateService!=null) {
				auditLine.DateService=auditTrailLine.DateService.Value.ToDateTime(TimeOnly.MinValue);
			}
			return auditLine;
		}

		///<summary>Page by page until there are rows of them, or all for 0. The API answers the newest first; oldest first here, as the windows show them. Nothing of it is kept.</summary>
		private static List<AuditLine> ReadLines(ApiOperation apiOperation,List<(string name,string value)> listQuery,int rows) {
			List<AuditLine> listAuditLines=new List<AuditLine>();
			string after="";
			while(true) {
				List<(string name,string value)> listQueryPage=new List<(string name,string value)>(listQuery);
				listQueryPage.Add(("Limit",ToText(rows==0 ? ROWS_PER_CALL : Math.Min(ROWS_PER_CALL,rows-listAuditLines.Count))));
				if(after!="") {
					listQueryPage.Add(("After",after));
				}
				Api.AuditTrailLines auditTrailLines=SecurityCalls.Read<Api.AuditTrailLines>(apiOperation,null,listQueryPage.ToArray()).Value!;
				listAuditLines.AddRange(auditTrailLines.Items.Select(FromApi));
				string next=auditTrailLines.Next??"";
				if(next=="" || next==after || (rows!=0 && listAuditLines.Count>=rows)) {
					break;
				}
				after=next;
			}
			listAuditLines.Reverse();
			return listAuditLines;
		}

		private static string ToText(DateTime date) {
			return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		private static string ToText(long number) {
			return number.ToString(CultureInfo.InvariantCulture);
		}
		#endregion Lines
	}
}

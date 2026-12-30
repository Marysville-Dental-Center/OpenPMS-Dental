// READS-G10: the reads of the ortho windows (READS-ORTHO, docs/port-notes/READS-ORTHO.md): Automatic Ortho Claims, Edit Ortho Case and the Ortho Chart.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Procs;
using DbOrthoCase=OpenPmsDentalBusiness.OrthoCase;
using DbOrthoChart=OpenPmsDentalBusiness.OrthoChart;
using DbOrthoChartRow=OpenPmsDentalBusiness.OrthoChartRow;
using DbOrthoSchedule=OpenPmsDentalBusiness.OrthoSchedule;
using DbPatField=OpenPmsDentalBusiness.PatField;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace ApiTrialTests.Reads {
	public static class OrthoReads {
		public const string CLAIMS="Automatic Ortho Claims";
		public const string CASE="Edit Ortho Case";
		public const string CHART="Ortho Chart";
		private const string TABLE=ReadResult.NAME+".";

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(CLAIMS) { Operations=new[] { ApiOperations.ListOrthoAutoClaims },Rights=new[] { EnumPermType.ClaimView },Cases=GetClaims };
			yield return new ReadTrial(CASE) { Operations=new[] { ApiOperations.GetOrthoCaseEdit },Rights=new[] { EnumPermType.AccountModule },
				Cases=x => x.GetNums("SELECT OrthoCaseNum FROM orthocase ORDER BY IsActive DESC,OrthoCaseNum LIMIT 20").Append(999999999).Select(MakeCase) };//the last is gone
			yield return new ReadTrial(CHART) { Operations=new[] { ApiOperations.GetOrthoChartWindow },Rights=new[] { EnumPermType.ChartModule },Cases=GetCharts };
		}

		private static DataTable MakeFacts() {
			return new DataTable("Facts") { Columns={ { "Fact",typeof(string) },{ "Value",typeof(object) } } };
		}

		#region Automatic Ortho Claims
		///<summary>Of all clinics, and of each: the window has the rows of the clinic chosen by the clinic of the banding.</summary>
		private static IEnumerable<ReadCase> GetClaims(ReadData readData) {
			foreach(long clinicNum in readData.GetClinicNums()) {
				long? clinicNumAsked=clinicNum==0 ? (long?)null : clinicNum;
				yield return new ReadCase("ClinicNum "+clinicNum,() => ShowClaims(PatPlans.GetOutstandingOrtho(),clinicNumAsked),() => ShowClaims(ReadClaims(OrthoAutoClaimReads.Ask(clinicNumAsked)),null))
					{ Rules=new ReadRules { Keys={ [ReadResult.NAME]="PatPlanNum" },OrderColumns={ [ReadResult.NAME]="Patient,PatNum" } } };//a patient's two coverages are sorted alike
			}
		}

		///<summary>All its pages, as the window reads them.</summary>
		private static DataTable ReadClaims(ApiListQuestion apiListQuestion) {
			return System.Threading.Tasks.Task.Run(() => ApiScreenReads.ReadAsync(apiListQuestion.MakeCall(),new ApiScreenQuestion(false,ApiScreenWhy.Opened),x => OrthoAutoClaimReads.Read(x),System.Threading.CancellationToken.None,
				apiListQuestion.MakeCall)).GetAwaiter().GetResult().Body!;
		}

		///<summary>What the window and the claims take of each row, read as they read it: an empty cell is 0 or no date.</summary>
		private static DataTable ShowClaims(DataTable table,long? clinicNum) {
			string[] arrayDates={ "OrthoAutoNextClaimDate","LastSent","DateBanding" };
			string[] arrayNums={ "PatNum","MonthsTreat","NumSent","AutoCodeNum","ProvNum","ClinicNum","PatPlanNum","InsSubNum","PlanNum" };
			DataTable tableShown=new DataTable("Claims") { Columns={ { "Patient",typeof(string) },{ "CarrierName",typeof(string) } } };
			arrayDates.ToList().ForEach(x => tableShown.Columns.Add(x,typeof(DateTime)));
			arrayNums.ToList().ForEach(x => tableShown.Columns.Add(x,typeof(long)));
			foreach(DataRow row in table.Rows.Cast<DataRow>().Where(x => clinicNum==null || PIn.Long(x["ClinicNum"].ToString())==clinicNum)) {
				DataRow rowShown=tableShown.NewRow();
				rowShown["Patient"]=row["Patient"].ToString();
				rowShown["CarrierName"]=row["CarrierName"].ToString();
				arrayDates.ToList().ForEach(x => rowShown[x]=PIn.Date(row[x].ToString()));
				arrayNums.ToList().ForEach(x => rowShown[x]=PIn.Long(row[x].ToString()));
				tableShown.Rows.Add(rowShown);
			}
			return tableShown;
		}
		#endregion Automatic Ortho Claims

		#region Edit Ortho Case
		private static ReadCase MakeCase(long orthoCaseNum) {
			return new ReadCase("OrthoCaseNum "+orthoCaseNum,() => ShowCaseDirect(orthoCaseNum),() => {
				OrthoCaseEditData? orthoCaseEditData=OrthoCaseReads.Get(orthoCaseNum);
				return orthoCaseEditData==null ? ShowCase(null,null,Array.Empty<(OrthoProcLink,DbProcedure)>(),0,false)
					: ShowCase(orthoCaseEditData.OrthoCase,orthoCaseEditData.OrthoSchedule,orthoCaseEditData.Procedures.Select(x => (x.Link,x.Procedure)),orthoCaseEditData.PayPlanNum,orthoCaseEditData.HasSecondaryInsurance);
			}) { Rules=new ReadRules { Keys={ [TABLE+"Procedures"]="OrthoProcLinkNum",[TABLE+"Facts"]="Fact" } } };
		}

		///<summary>As the window reads it (FormOrthoCase.FillFromDatabase), with what is attached by the number of the attachment. A procedure that is gone is not shown. A case without a
		///schedule, which the window makes none of and cannot open from the database, is shown as through the API: with an empty one.</summary>
		private static DataSet ShowCaseDirect(long orthoCaseNum) {
			DbOrthoCase? orthoCase=OrthoCases.GetOne(orthoCaseNum);
			if(orthoCase==null) {
				return ShowCase(null,null,Array.Empty<(OrthoProcLink,DbProcedure)>(),0,false);
			}
			OrthoPlanLink? orthoPlanLinkSchedule=OrthoPlanLinks.GetOneForOrthoCaseByType(orthoCaseNum,OrthoPlanLinkType.OrthoSchedule);
			return ShowCase(orthoCase,orthoPlanLinkSchedule==null ? new DbOrthoSchedule() : OrthoSchedules.GetOne(orthoPlanLinkSchedule.FKey)??new DbOrthoSchedule(),//gone: the window has an empty one
				OrthoProcLinks.GetManyByOrthoCase(orthoCaseNum).OrderBy(x => x.OrthoProcLinkNum).Select(x => (x,Procedures.GetOneProc(x.ProcNum,false))).Where(x => x.Item2.ProcNum!=0),
				OrthoPlanLinks.GetOneForOrthoCaseByType(orthoCaseNum,OrthoPlanLinkType.PatPayPlan)?.FKey??0,PatPlans.GetPatPlansForPat(orthoCase.PatNum).Count>1);
		}

		private static DataSet ShowCase(DbOrthoCase? orthoCase,DbOrthoSchedule? orthoSchedule,IEnumerable<(OrthoProcLink link,DbProcedure procedure)> listProcedures,long payPlanNum,bool hasSecondaryInsurance) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("OrthoCase",new[] { orthoCase },nameof(DbOrthoCase.OrthoCaseNum),nameof(DbOrthoCase.PatNum),nameof(DbOrthoCase.ProvNum),nameof(DbOrthoCase.ClinicNum),nameof(DbOrthoCase.Fee),
				nameof(DbOrthoCase.FeeInsPrimary),nameof(DbOrthoCase.FeeInsSecondary),nameof(DbOrthoCase.FeePat),nameof(DbOrthoCase.BandingDate),nameof(DbOrthoCase.DebondDate),nameof(DbOrthoCase.DebondDateExpected),
				nameof(DbOrthoCase.IsTransfer),nameof(DbOrthoCase.OrthoType),nameof(DbOrthoCase.IsActive)));
			dataSet.Tables.Add(FamilyReads.MakeRows("Schedule",new[] { orthoSchedule },nameof(DbOrthoSchedule.OrthoScheduleNum),nameof(DbOrthoSchedule.BandingAmount),nameof(DbOrthoSchedule.VisitAmount),
				nameof(DbOrthoSchedule.DebondAmount),nameof(DbOrthoSchedule.BandingDateOverride),nameof(DbOrthoSchedule.DebondDateOverride),nameof(DbOrthoSchedule.IsActive)));
			DataTable tableProcedures=new DataTable("Procedures") { Columns={ { "OrthoProcLinkNum",typeof(long) },{ "ProcLinkType",typeof(string) },{ "ProcNum",typeof(long) },{ "CodeNum",typeof(long) },{ "ProcDate",typeof(DateTime) },
				{ "ProcStatus",typeof(string) },{ "AptNum",typeof(long) },{ "Fee",typeof(decimal) } } };
			foreach((OrthoProcLink link,DbProcedure procedure) in listProcedures) {
				tableProcedures.Rows.Add(link.OrthoProcLinkNum,link.ProcLinkType.ToString(),procedure.ProcNum,procedure.CodeNum,procedure.ProcDate,procedure.ProcStatus.ToString(),procedure.AptNum,(decimal)procedure.ProcFeeTotal);
			}
			dataSet.Tables.Add(tableProcedures);
			DataTable tableFacts=MakeFacts();
			tableFacts.Rows.Add("PayPlanNum",payPlanNum);
			tableFacts.Rows.Add("HasSecondaryInsurance",hasSecondaryInsurance);
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}
		#endregion Edit Ortho Case

		#region Ortho Chart
		///<summary>Those with the most rows, one that somebody holds, and one without any row; each with and without the figures of the treatment. Only patients who have their row of notes: the program's own way makes one
		///that is missing.</summary>
		private static IEnumerable<ReadCase> GetCharts(ReadData readData) {
			List<long> listPatNums=new[] { "SELECT orthochartrow.PatNum FROM orthochartrow INNER JOIN patientnote USING (PatNum) INNER JOIN patient USING (PatNum) GROUP BY orthochartrow.PatNum ORDER BY COUNT(*) DESC,orthochartrow.PatNum LIMIT 10",
					"SELECT PatNum FROM patientnote INNER JOIN patient USING (PatNum) WHERE UserNumOrthoLocked!=0 ORDER BY PatNum LIMIT 2",
					"SELECT PatNum FROM patientnote INNER JOIN patient USING (PatNum) WHERE NOT EXISTS(SELECT 1 FROM orthochartrow WHERE orthochartrow.PatNum=patientnote.PatNum) ORDER BY PatNum DESC LIMIT 1" }
				.SelectMany(readData.GetNums).Distinct().ToList();
			return listPatNums.SelectMany(x => new[] { true,false }.Select(y => new ReadCase("PatNum "+x+(y ? ", with the treatment" : ""),() => ShowChartDirect(x,y),() => ShowChart(OrthoChartReads.Read(new OrthoChartQuestion(x,y))!))
				{ Rules=new ReadRules { Keys={ [TABLE+"Rows"]="OrthoChartRowNum",[TABLE+"Cells"]="OrthoChartNum",[TABLE+"PatFields"]="PatFieldNum",[TABLE+"Facts"]="Fact" },
					TablesWithoutOrder=new[] { TABLE+"PatFields" } } }));//the window shows them in the order of their definitions
		}

		private static DataSet ShowChartDirect(long patNum,bool hasOrtho) {
			Patient patient=Patients.GetPat(patNum);
			PatientNote patientNote=PatientNotes.Refresh(patNum,patNum);
			return ShowChart(OrthoChartRows.GetInOrder(OrthoChartRows.GetAllForPatient(patNum)),PatientNotes.GetUserNumOrthoLocked(patNum),patient.PatStatus,PatientLinks.WasPatientMerged(patNum),PatFields.Refresh(patNum),
				hasOrtho ? Procedures.GetFirstOrthoProcDate(patientNote) : DateTime.MinValue,
				!hasOrtho ? 0 : patientNote.OrthoMonthsTreatOverride==-1 ? PrefC.GetByte(PrefName.OrthoDefaultMonthsTreat) : patientNote.OrthoMonthsTreatOverride);
		}

		private static DataSet ShowChart(OrthoChartData orthoChartData) {
			return ShowChart(orthoChartData.CopyRows(),orthoChartData.UserNumLocked,orthoChartData.PatStatus,orthoChartData.IsMerged,orthoChartData.PatFields,orthoChartData.DateFirstOrthoProc,orthoChartData.MonthsTotal);
		}

		private static DataSet ShowChart(List<DbOrthoChartRow> listOrthoChartRows,long userNumLocked,PatientStatus patientStatus,bool isMerged,IEnumerable<DbPatField> listPatFields,DateTime dateFirstOrthoProc,int monthsTotal) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Rows",listOrthoChartRows,nameof(DbOrthoChartRow.OrthoChartRowNum),nameof(DbOrthoChartRow.PatNum),nameof(DbOrthoChartRow.DateTimeService),nameof(DbOrthoChartRow.UserNum),
				nameof(DbOrthoChartRow.ProvNum),nameof(DbOrthoChartRow.Signature)));
			dataSet.Tables.Add(FamilyReads.MakeRows("Cells",listOrthoChartRows.SelectMany(x => x.ListOrthoCharts),nameof(DbOrthoChart.OrthoChartNum),nameof(DbOrthoChart.OrthoChartRowNum),nameof(DbOrthoChart.FieldName),
				nameof(DbOrthoChart.FieldValue)));
			dataSet.Tables.Add(FamilyReads.MakeRows("PatFields",listPatFields));
			DataTable tableFacts=MakeFacts();
			tableFacts.Rows.Add("UserNumLocked",userNumLocked);
			tableFacts.Rows.Add("PatStatus",patientStatus.ToString());
			tableFacts.Rows.Add("IsMerged",isMerged);
			tableFacts.Rows.Add("DateFirstOrthoProc",dateFirstOrthoProc);
			tableFacts.Rows.Add("MonthsTotal",monthsTotal);
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}
		#endregion Ortho Chart
	}
}

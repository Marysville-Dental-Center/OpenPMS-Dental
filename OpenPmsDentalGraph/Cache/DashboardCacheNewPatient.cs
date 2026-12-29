using System;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Data;

namespace OpenPmsDentalGraph.Cache {
	public class DashboardCacheNewPatient:DashboardCacheWithQuery<NewPatient> {
		protected override string GetCommand(DashboardFilter filter) {
			string where="ProcStatus="+POut.Int((int)ProcStat.C);
			//The clinic and the provider are those of the patient's first procedure in the practice.
			string cmd=
				"SELECT PatNum, MIN(ProcDate) FirstProc, "
				+"SUBSTRING_INDEX(GROUP_CONCAT(ClinicNum ORDER BY ProcDate,ProcNum),',',1) ClinicNum, "
				+"SUBSTRING_INDEX(GROUP_CONCAT(ProvNum ORDER BY ProcDate,ProcNum),',',1) ProvNum "
				+"FROM procedurelog USE INDEX(indexPNPSCN) "
				+"INNER JOIN procedurecode ON procedurecode.CodeNum = procedurelog.CodeNum "
												+"AND procedurecode.ProcCode NOT IN ('D9986','D9987') "
				+"WHERE "+where+" "
				+"GROUP BY PatNum";
			//Applied to the result: who saw another provider or clinic first is no new patient of this one.
			string sqlClinics=Clinics.GetAndInClinics("firstproc.ClinicNum",filter.ListClinicNums);
			if(filter.UseProvFilter || sqlClinics!="") {
				cmd="SELECT * FROM ("+cmd+") firstproc WHERE "+(filter.UseProvFilter ? "firstproc.ProvNum="+POut.Long(filter.ProvNum) : "TRUE")+sqlClinics;
			}
			return cmd;
		}

		protected override string Report { get { return "Graph.NewPatients"; } }

		protected override NewPatient GetInstanceFromAnswer(ReportAnswerRow x) {
			return new NewPatient { Val=0,Count=x.GetNum("Count"),SeriesName="All" };
		}

		protected override NewPatient GetInstanceFromDataRow(DataRow x) {
			return new NewPatient() {
				DateStamp=PIn.DateT(x["FirstProc"].ToString()),
				Count=1, //Each row counts as 1.
				Val=0, //there are no fees
				SeriesName="All", //Only 1 series.
				ProvNum=PIn.Long(x["ProvNum"].ToString()),
				ClinicNum=PIn.Long(x["ClinicNum"].ToString()),
			};
		}

		protected override bool AllowQueryDateFilter() {
			return false;
		}
	}

	public class NewPatient:GraphQuantityOverTime.GraphDataPointClinic { }
}
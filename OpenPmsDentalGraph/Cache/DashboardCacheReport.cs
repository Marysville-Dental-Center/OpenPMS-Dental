// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md, section 12): the rows of a graphic report through the OpenPMS API, for the caches of the graphs (DashboardCacheWithQuery, DashboardCacheAR).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsDentalGraph.Cache {
	public static class DashboardCacheReport {
		///<summary>Earlier than anything a graph shows (RemoveBadData), and later than any entry.</summary>
		private static readonly DateOnly _dateFirst=new DateOnly(1880,1,1);
		private static readonly DateOnly _dateLast=new DateOnly(2199,12,31);

		///<summary>On the thread of the cache, which may wait. The clinics are left out: the service takes those of the user, as DashboardFilter.ListClinicNums has them.</summary>
		private static ReportAnswerTable Read(string report,string table,DashboardFilter dashboardFilter,bool useDateFilter) {
			ReportRunRequest reportRunRequest=new ReportRunRequest {
				DateFrom=useDateFilter ? DateOnly.FromDateTime(dashboardFilter.DateFrom) : _dateFirst,
				DateTo=useDateFilter ? DateOnly.FromDateTime(dashboardFilter.DateTo) : _dateLast,
				ProvNums=dashboardFilter.UseProvFilter ? new List<long> { dashboardFilter.ProvNum } : null,
			};
			return new ReportRuns().Run(report,reportRunRequest).GetTable(table);
		}

		///<summary>A point for each row, with its day, provider and clinic; makePoint gives what else the graph has.</summary>
		public static List<T> ReadDays<T>(string report,DashboardFilter dashboardFilter,Func<ReportAnswerRow,T> makePoint) where T:GraphQuantityOverTime.GraphPointBase {
			ReportAnswerTable reportAnswerTable=Read(report,"Days",dashboardFilter,dashboardFilter.UseDateFilter);
			bool hasClinics=reportAnswerTable.HasColumn("ClinicNum");
			return reportAnswerTable.Rows.Select(x => {
				T point=makePoint(x);
				point.DateStamp=x.GetDate("Date");
				if(point is GraphQuantityOverTime.GraphDataPointClinic graphDataPointClinic) {
					graphDataPointClinic.ProvNum=x.GetNum("ProvNum");
					graphDataPointClinic.ClinicNum=hasClinics ? x.GetNum("ClinicNum") : 0;
				}
				return point;
			}).ToList();
		}

		///<summary>What is owed at the end of each month. The answer begins with the practice's first entry; the months before it are 0, as they are when the program works them out.</summary>
		public static List<DashboardAR> ReadMonths(string report,DashboardFilter dashboardFilter) {
			List<DashboardAR> listDashboardARs=Read(report,"Months",dashboardFilter,useDateFilter:true).Rows.Select(x => new DashboardAR {
				DateCalc=x.GetDate("Date"),
				BalTotal=(double)x.GetMoney("Balance"),
				InsEst=(double)x.GetMoney("InsEst"),
			}).ToList();
			DateTime dateFirstOfMonth=new DateTime(dashboardFilter.DateFrom.Year,dashboardFilter.DateFrom.Month,1);
			bool IsBefore(DateTime date) => listDashboardARs.Count==0 ? date<=dashboardFilter.DateTo : date.AddMonths(1)<=listDashboardARs[0].DateCalc;
			List<DashboardAR> listDashboardARsBefore=new List<DashboardAR>();
			for(DateTime date=dateFirstOfMonth;IsBefore(date);date=date.AddMonths(1)) {
				listDashboardARsBefore.Add(new DashboardAR { DateCalc=date.AddMonths(1).AddDays(-1) });
			}
			return listDashboardARsBefore.Concat(listDashboardARs).ToList();
		}
	}
}

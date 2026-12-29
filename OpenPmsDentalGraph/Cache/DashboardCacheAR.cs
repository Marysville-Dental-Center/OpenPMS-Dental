using System;
using System.Collections.Generic;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsDentalGraph.Cache {
	public class DashboardCacheAR:DashboardCacheBase<DashboardAR> {
		protected override List<DashboardAR> GetCache(DashboardFilter filter) {
			if(!DashboardCache.IsForWholePractice(filter)) {
				return new List<DashboardAR>();//one sum for the whole practice
			}
			DateTime firstOfMonth = new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
			filter.DateTo=filter.DateTo < firstOfMonth ? filter.DateTo : firstOfMonth;
			filter.DateFrom=new DateTime(filter.DateFrom.Year,filter.DateFrom.Month,1);
			if(ReportRuns.IsByApi("Graph.AccountsReceivable")) {
				return DashboardCacheReport.ReadMonths("Graph.AccountsReceivable",filter);
			}
			return DashboardQueries.GetAR(filter.DateFrom,filter.DateTo,DashboardARs.Refresh(filter.DateFrom));
		}

		protected override bool AllowQueryDateFilter() {
			return false;
		}
	}
}
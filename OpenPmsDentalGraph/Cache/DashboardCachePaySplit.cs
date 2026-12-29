using System;
using System.Collections.Generic;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Data;

namespace OpenPmsDentalGraph.Cache {
	public class DashboardCachePaySplit:DashboardCacheWithQuery<PaySplit> {
		protected override string GetCommand(DashboardFilter filter) {
			string where="";
			if(filter.UseDateFilter) {
				where="DatePay BETWEEN "+POut.Date(filter.DateFrom)+" AND "+POut.Date(filter.DateTo)+" AND ";
			}
			if(filter.UseProvFilter) {
				where+="ProvNum="+POut.Long(filter.ProvNum)+" AND ";
			}
			List<long> listHiddenUnearnedTypes=PaySplits.GetHiddenUnearnedDefNums();
			if(listHiddenUnearnedTypes.Count>0) {//as in Production and Income
				where+="UnearnedType NOT IN ("+string.Join(",",listHiddenUnearnedTypes)+") AND ";
			}
			return
				"SELECT ProvNum,DatePay,SUM(SplitAmt) AS GrossSplit,ClinicNum "
				+"FROM paysplit "
				+"WHERE "+where+"IsDiscount=0 "+Clinics.GetAndInClinics("ClinicNum",filter.ListClinicNums)
				+"GROUP BY ProvNum,DatePay,ClinicNum ";
		}

		protected override string Report { get { return "Graph.PatientPayments"; } }

		protected override PaySplit GetInstanceFromAnswer(ReportAnswerRow x) {
			return new PaySplit { Val=(double)x.GetMoney("Amount"),Count=0 };
		}

		protected override PaySplit GetInstanceFromDataRow(DataRow x) {
			//long provNum=x.Field<long>("ProvNum");
			//string seriesName=DashboardCache.Providers.GetProvName(provNum);
			return new PaySplit() {
				ProvNum=PIn.Long(x["ProvNum"].ToString()),
				DateStamp=PIn.DateT(x["DatePay"].ToString()),
				Val=PIn.Double(x["GrossSplit"].ToString()),
				Count=0, //counting paysplits is not useful
								 //SeriesName=seriesName,
				ClinicNum=PIn.Long(x["ClinicNum"].ToString()),
			};
		}
	}

	public class PaySplit:GraphQuantityOverTime.GraphDataPointClinic { }
}